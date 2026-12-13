using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DJRussoFXHub;

// Shared, data-driven standalone package format. No product-specific file names
// or remote executable commands in the extraction engine.
internal static partial class ModularPackageService
{

    // Inspect only when an operation is requested or about to change installed files.
    // Unknown/elevated hosts may hide their modules: known DAWs are conservatively blocked.
    private static readonly HashSet<string> KnownAudioHosts=new(StringComparer.OrdinalIgnoreCase){
        "FL","FL64","FL64_scaled","FL Studio","Ableton Live","Cubase","Nuendo","reaper","Studio One","Studio One 7","Studio One 6","Studio One 5","Bitwig Studio","BitwigStudio","BitwigPluginHost64","BitwigPluginHost32","ProTools","Cakewalk","SONAR","Reason","Digital Performer","Waveform","Tracktion","Vienna Ensemble Pro","VSTHost","SAVIHost","PluginDoctor","Cantabile","AudioPluginHost","ilbridge","ilbridge64"
    };
    internal record RunningPackageTarget(string folder,string executable,string kind);
    internal sealed class PackageInUseException : IOException {
        internal string[] Programs {get;}
        internal PackageInUseException(string[] programs):base("Save open projects and close these programs before modifying the package: "+string.Join(", ",programs)){Programs=programs;}
    }
    internal static bool IsInsidePackage(string folder,string path){
        if(string.IsNullOrWhiteSpace(folder)||string.IsNullOrWhiteSpace(path))return false;
        try{
            string root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder))+Path.DirectorySeparatorChar;
            return Path.GetFullPath(path).StartsWith(root,OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal);
        }catch{return false;}
    }
    private static bool IsAudioHost(string name)=>KnownAudioHosts.Contains(name)
        ||name.StartsWith("Ableton Live ",StringComparison.OrdinalIgnoreCase)
        ||name.StartsWith("Cubase",StringComparison.OrdinalIgnoreCase)
        ||name.StartsWith("Nuendo",StringComparison.OrdinalIgnoreCase)
        ||name.StartsWith("Studio One",StringComparison.OrdinalIgnoreCase)
        ||name.StartsWith("BitwigPluginHost",StringComparison.OrdinalIgnoreCase);
    internal static string[] RunningPrograms(params RunningPackageTarget[] targets){
        if(targets.Length==0)return Array.Empty<string>();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool vst=targets.Any(t=>t.kind=="vst3");
        var processes=Process.GetProcesses();
        try{
            foreach(var p in processes){
                try{
                    if(p.Id==Environment.ProcessId||p.HasExited)continue;
                    string name=p.ProcessName;
                    bool match=targets.Any(t=>t.kind!="vst3"&&Same(Path.GetFileNameWithoutExtension(t.executable),name))||(vst&&IsAudioHost(name));
                    if(!match){
                        try{string? image=p.MainModule?.FileName;match=image!=null&&targets.Any(t=>IsInsidePackage(t.folder,image));}catch{}
                    }
                    if(!match&&vst&&OperatingSystem.IsWindows()){
                        try{
                            foreach(ProcessModule module in p.Modules){
                                if(targets.Any(t=>t.kind=="vst3"&&IsInsidePackage(t.folder,module.FileName))){match=true;break;}
                            }
                        }catch{}
                    }
                    if(match&&!p.HasExited)names.Add(name);
                }catch{}
            }
        }finally{foreach(var p in processes)p.Dispose();}
        return names.OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static void RequirePackageClosed(string folder,string executable,string kind){
        var running=RunningPrograms(new RunningPackageTarget(folder,executable,kind));
        if(running.Length>0)throw new PackageInUseException(running);
    }

    internal record Release(string productId,string version,string tag,string manifestFile,long manifestSizeBytes,string manifestSha256,string executable,string kind="standalone",string[]? effectIds=null);
    internal record Asset(string fileName,long sizeBytes,string sha256);
    internal record Component(string id,string version,string format,long archiveSizeBytes,string archiveSha256,long uncompressedSizeBytes,int fileCount,Asset inventory,Asset[] parts);
    internal record Manifest(int schemaVersion,string channel,string productId,string version,string architecture,string minHubVersion,Component[] components,long totalDownloadBytes,long totalInstalledBytes);
    internal record Entry(string path,long sizeBytes,string sha256);
    internal record Receipt(string productId,string version,string executable,string executableSha256,Dictionary<string,string> components,Dictionary<string,string> files);
    internal record ProgressInfo(string phase,string component,long bytes,long total,double bytesPerSecond,int filesDone=0,int filesTotal=0,double elapsedSeconds=0);
    // Pausing closes the active HTTP stream rather than holding a connection idle.
    // The verified cache and .partial file survive; resume requests the next byte.
    internal sealed class TransferControl
    {
        private readonly object sync=new();
        private CancellationTokenSource? active;
        private TaskCompletionSource<bool>? paused;
        internal bool IsPaused { get { lock(sync)return paused!=null; } }
        internal bool Pause(){
            lock(sync){
                if(paused!=null||active==null)return false;
                paused=new(TaskCreationOptions.RunContinuationsAsynchronously);
                active.Cancel();return true;
            }
        }
        internal void Resume(){
            TaskCompletionSource<bool>? signal;
            lock(sync){signal=paused;paused=null;}
            signal?.TrySetResult(true);
        }
        internal async Task<CancellationTokenSource> BeginAsync(CancellationToken ct){
            while(true){
                Task? wait;
                lock(sync){
                    if(paused==null){ct.ThrowIfCancellationRequested();active=CancellationTokenSource.CreateLinkedTokenSource(ct);return active;}
                    wait=paused.Task;
                }
                await wait.WaitAsync(ct).ConfigureAwait(false);
            }
        }
        internal void End(CancellationTokenSource attempt){lock(sync){if(ReferenceEquals(active,attempt))active=null;attempt.Dispose();}}
        internal async Task WaitAsync(CancellationToken ct){
            Task? wait;lock(sync)wait=paused?.Task;
            if(wait!=null)await wait.WaitAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
        }
    }
    private const long MaxPart=1750L*1024*1024, MaxInventory=48L*1024*1024, MaxInstalled=50L*1024*1024*1024;
    private const string ReceiptName=".hub-package-receipt.json";
    private const string ReleaseBase="https://github.com/djrusso1994/DJ-RUSSO-FX-HUB/releases/download/";
    private static readonly JsonSerializerOptions Json=new(){PropertyNameCaseInsensitive=false};

    internal static bool ValidId(string? s)=>s!=null&&Regex.IsMatch(s,@"\A[a-z0-9][a-z0-9-]{0,63}\z");
    private static bool ValidHash(string? s)=>s!=null&&Regex.IsMatch(s,@"\A[0-9a-fA-F]{64}\z");
    private static bool Same(string? a,string? b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    private static bool ValidName(string? s)=>s!=null&&s.Length<=150&&Regex.IsMatch(s,@"\A[A-Za-z0-9][A-Za-z0-9_.-]*\z")&&ValidSegment(s);
    private static bool ValidSegment(string s)
    {
        if(s.Length==0||s=="."||s==".."||s.EndsWith('.')||s.EndsWith(' ')||s.IndexOfAny(Path.GetInvalidFileNameChars())>=0||s.IndexOfAny(new[]{':','\\','/','<','>','"','|','?','*'})>=0||s.Any(char.IsControl))return false;
        string stem=s.Split('.')[0].ToUpperInvariant();
        return stem!="CON"&&stem!="PRN"&&stem!="AUX"&&stem!="NUL"&&!Regex.IsMatch(stem,@"\A(COM|LPT)[1-9]\z");
    }
    private static bool ValidBinary(string? s)=>s!=null&&s.Length<=150&&ValidSegment(s)&&Regex.IsMatch(s,@"\A[A-Za-z0-9][A-Za-z0-9_. -]*\z")&&(s.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||s.EndsWith(".vst3",StringComparison.OrdinalIgnoreCase));
    private static bool ValidRelative(string? s)=>s!=null&&s.Length<=480&&s.Split('/').All(ValidSegment)&&!Same(s.Split('/')[0],ReceiptName);
    private static string Inside(string root,string relative)
    {
        if(!ValidRelative(relative))throw new InvalidDataException("Unsafe package path: "+relative);
        string prefix=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))+Path.DirectorySeparatorChar;
        string path=Path.GetFullPath(Path.Combine(prefix,relative.Replace('/',Path.DirectorySeparatorChar)));
        if(!path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Package path escapes root.");
        return path;
    }
    private static void SafeTree(string path)
    {
        for(string? p=Path.GetFullPath(path);!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p))
        {
            if((File.Exists(p)||Directory.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Reparse point is not supported: "+p);
            if(p==Path.GetPathRoot(p))break;
        }
    }
    private static void CheckAsset(Asset? a,long max)
    {
        if(a==null||!ValidName(a.fileName)||a.sizeBytes<=0||a.sizeBytes>max||!ValidHash(a.sha256))throw new InvalidDataException("Invalid package asset.");
    }
    internal static void ValidateRelease(Release r)
    {
        if(r==null||!ValidId(r.productId)||!Version.TryParse(r.version,out _)||!ValidName(r.tag)||!ValidBinary(r.executable)||(r.kind!="standalone"&&r.kind!="vst3")||!r.executable.EndsWith(r.kind=="vst3"?".vst3":".exe",StringComparison.OrdinalIgnoreCase)||(r.effectIds!=null&&(r.effectIds.Length>20||r.effectIds.Any(x=>!ValidId(x))||r.effectIds.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=r.effectIds.Length)))throw new InvalidDataException("Invalid standalone release.");
        CheckAsset(new Asset(r.manifestFile,r.manifestSizeBytes,r.manifestSha256),512*1024);
    }
    internal static Manifest ParseManifest(byte[] bytes,string productId,string? version,Version hub)
    {
        if(bytes.Length==0||bytes.Length>512*1024)throw new InvalidDataException("Invalid package manifest size.");
        var m=JsonSerializer.Deserialize<Manifest>(bytes,Json)??throw new InvalidDataException("Package manifest missing.");
        if(m.schemaVersion!=1||m.channel!="test"||m.architecture!="win-x64"||m.productId!=productId||!ValidId(m.productId)||!Version.TryParse(m.version,out _)||(version!=null&&m.version!=version)||!Version.TryParse(m.minHubVersion,out var minimum)||hub<minimum||m.components==null||m.components.Length==0||m.components.Length>40||m.totalInstalledBytes<=0||m.totalInstalledBytes>MaxInstalled||m.totalDownloadBytes<=0||m.totalDownloadBytes>MaxInstalled)throw new InvalidDataException("Unsupported package manifest.");
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total=0,expanded=0;
        foreach(var c in m.components)
        {
            if(c==null||!ValidId(c.id)||!ids.Add(c.id)||!ValidName(c.version)||c.format!="zip"||!ValidHash(c.archiveSha256)||c.archiveSizeBytes<=0||c.archiveSizeBytes>MaxInstalled||c.uncompressedSizeBytes<=0||c.uncompressedSizeBytes>MaxInstalled||c.fileCount<=0||c.fileCount>150000||c.parts==null||c.parts.Length==0||c.parts.Length>32)throw new InvalidDataException("Invalid component.");
            CheckAsset(c.inventory,MaxInventory);
            if(!names.Add(c.inventory.fileName))throw new InvalidDataException("Duplicate package asset.");
            long partBytes=0;
            foreach(var part in c.parts){CheckAsset(part,MaxPart);if(!names.Add(part.fileName))throw new InvalidDataException("Duplicate package asset.");partBytes=checked(partBytes+part.sizeBytes);}
            if(partBytes!=c.archiveSizeBytes)throw new InvalidDataException("Component size mismatch.");
            total=checked(total+partBytes);expanded=checked(expanded+c.uncompressedSizeBytes);
        }
        if(total!=m.totalDownloadBytes||expanded!=m.totalInstalledBytes)throw new InvalidDataException("Manifest totals mismatch.");
        return m;
    }

    private static string HashFile(string path,CancellationToken ct,Action<int>? report=null)
    {
        SafeTree(path);
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,FileOptions.SequentialScan);
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer=System.Buffers.ArrayPool<byte>.Shared.Rent(1024*1024);
        try{int n;while((n=input.Read(buffer,0,1024*1024))>0){ct.ThrowIfCancellationRequested();hash.AppendData(buffer,0,n);report?.Invoke(n);}
        return Convert.ToHexString(hash.GetHashAndReset());}finally{System.Buffers.ArrayPool<byte>.Shared.Return(buffer);}
    }
    private static bool Verified(string path,long bytes,string sha,CancellationToken ct,Action<int>? report=null)
    {
        try{return File.Exists(path)&&new FileInfo(path).Length==bytes&&Same(HashFile(path,ct,report),sha);}
        catch(OperationCanceledException){throw;}catch{return false;}
    }
    internal static bool MatchManifest(string path,byte[] expected)
    {
        try{return new FileInfo(path).Length==expected.Length&&Same(HashFile(path,CancellationToken.None),Convert.ToHexString(SHA256.HashData(expected)));}
        catch{return false;}
    }
    private static string ReleaseUrl(Release r,string name)
    {
        ValidateRelease(r);
        if(!ValidName(name))throw new InvalidDataException("Invalid release asset name.");
        return ReleaseBase+Uri.EscapeDataString(r.tag)+"/"+Uri.EscapeDataString(name);
    }
    private static readonly HttpClient Http=new(){Timeout=TimeSpan.FromHours(2)};

    // Cache is SHA-addressed. A canceled remote transfer keeps its partial file;
    // a resumed server must answer with a matching 206 range, otherwise restart.
    private static async Task<string> GetAssetAsync(Asset asset,string cache,Release? release,string? local,IProgress<ProgressInfo>? progress,string component,CancellationToken ct,TransferControl? control=null)
    {
        Directory.CreateDirectory(cache);SafeTree(cache);
        string dest=Path.Combine(cache,asset.sha256.ToLowerInvariant()+"-"+asset.fileName);
        string partial=dest+".partial";SafeTree(dest);SafeTree(partial);
        if(Verified(dest,asset.sizeBytes,asset.sha256,ct))return dest;
        if(File.Exists(dest))File.Delete(dest);
        while(true){
            var attempt=control==null?CancellationTokenSource.CreateLinkedTokenSource(ct):await control.BeginAsync(ct).ConfigureAwait(false);
            var token=attempt.Token;
            try{
                long offset=File.Exists(partial)?new FileInfo(partial).Length:0;
                if(offset>asset.sizeBytes){File.Delete(partial);offset=0;}
                if(local!=null){
                    string from=Path.Combine(local,asset.fileName);SafeTree(from);
                    if(!File.Exists(from)||new FileInfo(from).Length!=asset.sizeBytes)throw new InvalidDataException("Local package asset missing or wrong size: "+asset.fileName);
                    if(offset<asset.sizeBytes){
                        using var src=File.OpenRead(from);src.Position=offset;
                        using var dst=new FileStream(partial,offset==0?FileMode.Create:FileMode.Append,FileAccess.Write,FileShare.None,1024*1024,true);
                        await CopyBoundedAsync(src,dst,offset,asset.sizeBytes,progress,"copy",component,token).ConfigureAwait(false);
                    }
                }else{
                    if(release==null)throw new InvalidOperationException("No approved online package source.");
                    if(offset<asset.sizeBytes){
                        using var request=new HttpRequestMessage(HttpMethod.Get,ReleaseUrl(release,asset.fileName));
                        if(offset>0)request.Headers.Range=new RangeHeaderValue(offset,null);
                        using var response=await Http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
                        response.EnsureSuccessStatusCode();
                        if(offset>0&&response.StatusCode==HttpStatusCode.PartialContent){
                            var range=response.Content.Headers.ContentRange;
                            if(range==null||range.From!=offset||range.To!=asset.sizeBytes-1||range.Length!=asset.sizeBytes)throw new InvalidDataException("Invalid resume range.");
                        }else if(response.StatusCode==HttpStatusCode.OK)offset=0;
                        else throw new InvalidDataException("Unexpected download response.");
                        using var src=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                        using var dst=new FileStream(partial,offset==0?FileMode.Create:FileMode.Append,FileAccess.Write,FileShare.None,1024*1024,true);
                        await CopyBoundedAsync(src,dst,offset,asset.sizeBytes,progress,"download",component,token).ConfigureAwait(false);
                    }
                }
                token.ThrowIfCancellationRequested();break;
            }catch(OperationCanceledException) when(!ct.IsCancellationRequested&&attempt.IsCancellationRequested&&control!=null){
                // Resume (even if clicked before cancellation reaches the worker) uses actual file length.
            }finally{if(control!=null)control.End(attempt);else attempt.Dispose();}
        }
        if(control!=null)await control.WaitAsync(ct).ConfigureAwait(false);
        if(!Verified(partial,asset.sizeBytes,asset.sha256,ct)){File.Delete(partial);throw new InvalidDataException("SHA-256 mismatch: "+asset.fileName);}
        File.Move(partial,dest,false);
        return dest;
    }

    private static async Task CopyBoundedAsync(Stream src,Stream dst,long offset,long total,IProgress<ProgressInfo>? progress,string phase,string component,CancellationToken ct)
    {
        byte[] buffer=new byte[1024*1024];long done=offset;
        var sw=Stopwatch.StartNew();long last=-1000;
        int n;
        while((n=await src.ReadAsync(buffer.AsMemory(),ct).ConfigureAwait(false))>0)
        {
            if(done+n>total)throw new InvalidDataException("Asset larger than declared.");
            await dst.WriteAsync(buffer.AsMemory(0,n),ct).ConfigureAwait(false);done+=n;
            if(sw.ElapsedMilliseconds-last>=150){last=sw.ElapsedMilliseconds;progress?.Report(new ProgressInfo(phase,component,done,total,(done-offset)/Math.Max(.1,sw.Elapsed.TotalSeconds)));}
        }
        if(done!=total)throw new EndOfStreamException("Incomplete package transfer.");
        progress?.Report(new ProgressInfo(phase,component,done,total,(done-offset)/Math.Max(.1,sw.Elapsed.TotalSeconds)));
    }

    internal static async Task<byte[]> FetchManifestAsync(Release release,string cache,IProgress<ProgressInfo>? progress,CancellationToken ct,TransferControl? control=null)
    {
        ValidateRelease(release);
        string file=await GetAssetAsync(new Asset(release.manifestFile,release.manifestSizeBytes,release.manifestSha256),cache,release,null,progress,"manifest",ct,control).ConfigureAwait(false);
        return await File.ReadAllBytesAsync(file,ct).ConfigureAwait(false);
    }

    private static Entry[] ReadInventory(string path,Component component)
    {
        var entries=JsonSerializer.Deserialize<Entry[]>(File.ReadAllBytes(path),Json)??throw new InvalidDataException("Inventory missing.");
        if(entries.Length!=component.fileCount)throw new InvalidDataException("Inventory count mismatch.");
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long size=0;
        foreach(var e in entries){if(e==null||!ValidRelative(e.path)||!names.Add(e.path)||e.sizeBytes<0||e.sizeBytes>MaxInstalled||!ValidHash(e.sha256))throw new InvalidDataException("Invalid inventory entry.");size=checked(size+e.sizeBytes);}
        if(size!=component.uncompressedSizeBytes)throw new InvalidDataException("Inventory size mismatch.");
        return entries;
    }
    internal static string ProductRoot(string settings,string id)
    {
        if(!ValidId(id))throw new InvalidDataException("Invalid product ID.");
        return Path.Combine(settings,"Products",id);
    }
    internal static string CurrentFolder(string settings,string id)=>Path.Combine(ProductRoot(settings,id),"current");
    internal static string VstTestRoot(string settings)=>Path.Combine(settings,"VST3");
    internal static string InstalledFolder(string settings,string id,string kind){if(!ValidId(id))throw new InvalidDataException("Invalid product ID.");return kind=="vst3"?Path.Combine(VstTestRoot(settings),id):CurrentFolder(settings,id);}
    internal static Receipt? ReadReceipt(string folder,string id)
    {
        try{
            SafeTree(folder);string path=Path.Combine(folder,ReceiptName);SafeTree(path);
            if(!File.Exists(path)||new FileInfo(path).Length>MaxInventory)return null;
            var r=JsonSerializer.Deserialize<Receipt>(File.ReadAllBytes(path),Json);
            if(r==null||r.productId!=id||!Version.TryParse(r.version,out _)||!ValidBinary(r.executable)||!ValidHash(r.executableSha256)||r.components==null||r.files==null||r.files.Count>150000||r.files.Any(p=>!ValidRelative(p.Key)||!ValidHash(p.Value))||!r.files.TryGetValue(r.executable,out var exeHash)||!Same(exeHash,r.executableSha256))return null;
            return r;
        }catch{return null;}
    }
    internal static long? MeasureManagedFiles(string folder,string id,CancellationToken ct){
        var receipt=ReadReceipt(folder,id);if(receipt==null)return null;
        long size=0;foreach(var relative in receipt.files.Keys){ct.ThrowIfCancellationRequested();var path=Inside(folder,relative);SafeTree(path);if(File.Exists(path))size=checked(size+new FileInfo(path).Length);}return size;
    }
    internal static (int valid,int invalid,int total) CheckInstalledIntegrity(string folder,string id,CancellationToken ct)
    {
        var receipt=ReadReceipt(folder,id)??throw new InvalidDataException("Managed package receipt missing.");
        int valid=0,invalid=0;
        foreach(var item in receipt.files){
            ct.ThrowIfCancellationRequested();
            try{if(Same(HashFile(Inside(folder,item.Key),ct),item.Value))valid++;else invalid++;}
            catch(OperationCanceledException){throw;}catch{invalid++;}
        }
        return (valid,invalid,receipt.files.Count);
    }
    internal static void VerifyExecutable(string folder,string id,string executable)
    {
        var r=ReadReceipt(folder,id)??throw new InvalidDataException("Managed package receipt missing.");
        if(!Same(r.executable,executable)||!Same(HashFile(Inside(folder,executable),CancellationToken.None),r.executableSha256))throw new InvalidDataException("Installed executable SHA-256 mismatch.");
    }

    private static async Task<string> JoinPartsAsync(Component component,string[] paths,string cache,CancellationToken ct)
    {
        if(paths.Length==1){if(!Verified(paths[0],component.archiveSizeBytes,component.archiveSha256,ct))throw new InvalidDataException("Archive hash mismatch.");return paths[0];}
        string archive=Path.Combine(cache,component.archiveSha256.ToLowerInvariant()+"-joined.zip");SafeTree(archive);
        if(Verified(archive,component.archiveSizeBytes,component.archiveSha256,ct))return archive;
        if(File.Exists(archive))File.Delete(archive);
        string temp=archive+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,1024*1024,true))
                foreach(var path in paths){using var input=File.OpenRead(path);await input.CopyToAsync(output,1024*1024,ct).ConfigureAwait(false);}
            if(!Verified(temp,component.archiveSizeBytes,component.archiveSha256,ct))throw new InvalidDataException("Joined archive SHA-256 mismatch.");
            File.Move(temp,archive,false);return archive;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }

    private static void Extract(string archive,string stage,Component component,Entry[] inventory,IProgress<ProgressInfo>? progress,CancellationToken ct,HashSet<string>? only=null)
    {
        var expected=inventory.ToDictionary(x=>x.path,StringComparer.OrdinalIgnoreCase);
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long done=0;var timer=Stopwatch.StartNew();long last=-1000;
        long extractTotal=only==null?component.uncompressedSizeBytes:inventory.Where(e=>only.Contains(e.path)).Sum(e=>e.sizeBytes);
        using var zip=ZipFile.OpenRead(archive);
        if(zip.Entries.Count!=inventory.Length)throw new InvalidDataException("ZIP entry count mismatch.");
        var buffer=new byte[1024*1024];
        foreach(var file in zip.Entries)
        {
            ct.ThrowIfCancellationRequested();
            if(!ValidRelative(file.FullName)||!expected.TryGetValue(file.FullName,out var spec)||!seen.Add(file.FullName)||file.Length!=spec.sizeBytes||((file.ExternalAttributes>>16)&0xf000)==0xa000||(file.ExternalAttributes&(int)FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Invalid ZIP entry: "+file.FullName);
            if(only!=null&&!only.Contains(spec.path))continue;
            string target=Inside(stage,spec.path);SafeTree(target);Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using(var src=file.Open())
            using(var dst=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                long count=0;int n;
                while((n=src.Read(buffer,0,buffer.Length))>0)
                {
                    ct.ThrowIfCancellationRequested();count+=n;done+=n;
                    if(count>spec.sizeBytes||done>component.uncompressedSizeBytes)throw new InvalidDataException("ZIP expanded beyond inventory.");
                    sha.AppendData(buffer,0,n);dst.Write(buffer,0,n);
                }
                if(count!=spec.sizeBytes||!Same(Convert.ToHexString(sha.GetHashAndReset()),spec.sha256))throw new InvalidDataException("Extracted file SHA-256 mismatch: "+spec.path);
            }
            if(timer.ElapsedMilliseconds-last>=150||done==extractTotal){last=timer.ElapsedMilliseconds;progress?.Report(new ProgressInfo("extract",component.id,done,extractTotal,done/Math.Max(.1,timer.Elapsed.TotalSeconds)));}
        }
        if(seen.Count!=inventory.Length||done!=extractTotal)throw new InvalidDataException("Incomplete extraction.");
    }

    private static bool CanReuse(string current,Component component,Entry[] entries,Receipt? old,CancellationToken ct)
    {
        if(old==null||!old.components.TryGetValue(component.id,out var hash)||!Same(hash,component.archiveSha256))return false;
        return entries.All(e=>Verified(Inside(current,e.path),e.sizeBytes,e.sha256,ct));
    }
    private static void Reuse(string current,string stage,Component component,Entry[] entries,IProgress<ProgressInfo>? progress,CancellationToken ct)
    {
        long done=0;var timer=Stopwatch.StartNew();long last=-1000;
        foreach(var entry in entries){
            ct.ThrowIfCancellationRequested();
            string src=Inside(current,entry.path),dst=Inside(stage,entry.path);SafeTree(src);SafeTree(dst);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);File.Copy(src,dst,false);
            if(!Verified(dst,entry.sizeBytes,entry.sha256,ct))throw new InvalidDataException("Component changed while being reused.");
            done+=entry.sizeBytes;if(timer.ElapsedMilliseconds-last>=150||done==component.uncompressedSizeBytes){last=timer.ElapsedMilliseconds;progress?.Report(new ProgressInfo("reuse",component.id,done,component.uncompressedSizeBytes,done/Math.Max(.1,timer.Elapsed.TotalSeconds)));}
        }
    }

    // Previous installations are never edited in place. Unknown user files remain
    // in the previous generation; copies that do not collide are carried forward.
    private static void PreserveUserFiles(string current,string stage,Receipt? receipt,Dictionary<string,string> next,CancellationToken ct)
    {
        if(receipt==null)return;
        var known=receipt.files.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var opts=new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false};
        foreach(var file in Directory.EnumerateFiles(current,"*",opts))
        {
            ct.ThrowIfCancellationRequested();string relative=Path.GetRelativePath(current,file).Replace('\\','/');
            if(Same(relative,ReceiptName)||known.Contains(relative)||next.ContainsKey(relative)||!ValidRelative(relative))continue;
            string target=Inside(stage,relative);SafeTree(file);SafeTree(target);
            if(File.Exists(target)||Directory.Exists(target))continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(file,target,false);
        }
    }

    // Same exact generation: restore only missing/corrupt files. Stage and verify
    // all replacements before commit; keep damaged originals in a repair backup.
    private static async Task<bool> TryRepairAsync(Manifest m,Receipt old,string current,string cache,string stage,string backups,Release? release,string? local,IProgress<ProgressInfo>? progress,CancellationToken ct,TransferControl? control)
    {
        if(!Same(old.version,m.version)||old.components.Count!=m.components.Length||m.components.Any(c=>!old.components.TryGetValue(c.id,out var h)||!Same(h,c.archiveSha256)))return false;
        var inventories=new List<(Component component,Entry[] entries)>();
        var all=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var c in m.components){
            progress?.Report(new ProgressInfo("inventory",c.id,0,0,0));
            var ip=await GetAssetAsync(c.inventory,cache,release,local,progress,c.id,ct,control).ConfigureAwait(false);
            var es=ReadInventory(ip,c);
            foreach(var e in es)if(!all.TryAdd(e.path,e.sha256))throw new InvalidDataException("Overlapping component file.");
            inventories.Add((c,es));
        }
        if(all.Count!=old.files.Count||all.Any(e=>!old.files.TryGetValue(e.Key,out var hash)||!Same(hash,e.Value)))return false;
        var damaged=new List<Entry>();
        var repairs=new List<(Component component,Entry[] entries,HashSet<string> bad)>();
        long checkedBytes=0,readBytes=0;int checkedFiles=0,totalFiles=inventories.Sum(x=>x.entries.Length);long totalBytes=m.totalInstalledBytes;
        var clock=Stopwatch.StartNew();long last=-1000;
        void Report(string component,long currentBytes,bool force=false){
            if(!force&&clock.ElapsedMilliseconds-last<180)return;
            last=clock.ElapsedMilliseconds;double elapsed=clock.Elapsed.TotalSeconds;
            // Rate measures completed verification work, not physical disk throughput.
            progress?.Report(new ProgressInfo("verify",component,Math.Min(totalBytes,currentBytes),totalBytes,elapsed>=1?currentBytes/elapsed:0,checkedFiles,totalFiles,elapsed));
        }
        foreach(var (c,es) in inventories){
            var bad=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Report(c.id,checkedBytes,true);
            foreach(var e in es){
                ct.ThrowIfCancellationRequested();readBytes=0;
                if(!Verified(Inside(current,e.path),e.sizeBytes,e.sha256,ct,n=>{readBytes+=n;Report(c.id,checkedBytes+Math.Min(readBytes,e.sizeBytes));})){bad.Add(e.path);damaged.Add(e);}
                checkedBytes+=e.sizeBytes;checkedFiles++;Report(c.id,checkedBytes);
            }
            Report(c.id,checkedBytes,true);
            if(bad.Count>0)repairs.Add((c,es,bad));
        }
        foreach(var (c,es,bad) in repairs){
            var parts=new List<string>();
            foreach(var part in c.parts)parts.Add(await GetAssetAsync(part,cache,release,local,progress,c.id,ct,control).ConfigureAwait(false));
            var zip=await JoinPartsAsync(c,parts.ToArray(),cache,ct).ConfigureAwait(false);
            Extract(zip,stage,c,es,progress,ct,bad);
        }
        if(control!=null)await control.WaitAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if(damaged.Count==0){progress?.Report(new ProgressInfo("repair-result","",1,1,0,0,totalFiles,clock.Elapsed.TotalSeconds));return true;}
        RequirePackageClosed(current,old.executable,release?.kind??"standalone");
        string backup=Path.Combine(backups,"repair-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N"));
        SafeTree(backup);Directory.CreateDirectory(backup);
        var moved=new List<(string target,string saved,bool hadOriginal,bool installed)>();
        progress?.Report(new ProgressInfo("commit","",1,1,0));
        try{
            foreach(var e in damaged){
                string target=Inside(current,e.path),replacement=Inside(stage,e.path),saved=Inside(backup,e.path);
                SafeTree(target);SafeTree(replacement);SafeTree(saved);
                if(!Verified(replacement,e.sizeBytes,e.sha256,CancellationToken.None))throw new InvalidDataException("Repair replacement changed.");
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                bool had=File.Exists(target);
                if(had){Directory.CreateDirectory(Path.GetDirectoryName(saved)!);File.Replace(replacement,target,saved);}
                else File.Move(replacement,target);
                moved.Add((target,saved,had,true));
            }
            progress?.Report(new ProgressInfo("repair-result","",1,1,0,damaged.Count,totalFiles,clock.Elapsed.TotalSeconds));return true;
        }catch{
            foreach(var x in moved.AsEnumerable().Reverse()){
                if(x.installed)File.Delete(x.target);
                if(x.hadOriginal)File.Move(x.saved,x.target);
            }
            throw;
        }
    }

    internal static async Task<string> InstallAsync(byte[] manifestBytes,string productId,string? expectedVersion,string executable,Version hub,string settings,Release? release,string? local,IProgress<ProgressInfo>? progress,CancellationToken ct,TransferControl? control=null)
    {
        if(!ValidBinary(executable))throw new InvalidDataException("Invalid executable name.");
        if(release!=null){ValidateRelease(release);if(release.productId!=productId||release.executable!=executable||!Same(Convert.ToHexString(SHA256.HashData(manifestBytes)),release.manifestSha256)||manifestBytes.Length!=release.manifestSizeBytes)throw new InvalidDataException("Release identity mismatch.");}
        else if(local==null)throw new InvalidOperationException("No package source.");
        var m=ParseManifest(manifestBytes,productId,expectedVersion,hub);
        string root=ProductRoot(settings,productId),current=InstalledFolder(settings,productId,release?.kind??"standalone");
        string cache=Path.Combine(root,"cache"),stage=Path.Combine(root,"stage-"+Guid.NewGuid().ToString("N")),backups=Path.Combine(root,"backups");
        SafeTree(root);SafeTree(current);SafeTree(cache);SafeTree(backups);Directory.CreateDirectory(root);Directory.CreateDirectory(Path.GetDirectoryName(current)!);
        var old=ReadReceipt(current,productId);
        if(Directory.Exists(current)&&old==null)throw new IOException("Existing unverified installation will not be overwritten.");
        var drive=new DriveInfo(Path.GetPathRoot(root)!);
        // Full generation staging requires the full-space check; same-version repairs stage only damaged files.
        Directory.CreateDirectory(cache);Directory.CreateDirectory(stage);
        var all=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var components=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        string? backup=null;
        try{
            if(old!=null&&Same(old.executable,executable)&&await TryRepairAsync(m,old,current,cache,stage,backups,release,local,progress,ct,control).ConfigureAwait(false))return current;
            if(drive.AvailableFreeSpace<checked(m.totalInstalledBytes+m.totalDownloadBytes+512L*1024*1024))throw new IOException("Insufficient disk space for verified staging and backup.");
            foreach(var c in m.components)
            {
                ct.ThrowIfCancellationRequested();
                var inventoryPath=await GetAssetAsync(c.inventory,cache,release,local,progress,c.id,ct,control).ConfigureAwait(false);
                var entries=ReadInventory(inventoryPath,c);
                foreach(var entry in entries)if(!all.TryAdd(entry.path,entry.sha256))throw new InvalidDataException("Overlapping component file: "+entry.path);
                if(CanReuse(current,c,entries,old,ct))Reuse(current,stage,c,entries,progress,ct);
                else{
                    var parts=new List<string>();
                    foreach(var part in c.parts)parts.Add(await GetAssetAsync(part,cache,release,local,progress,c.id,ct,control).ConfigureAwait(false));
                    var zip=await JoinPartsAsync(c,parts.ToArray(),cache,ct).ConfigureAwait(false);
                    Extract(zip,stage,c,entries,progress,ct);
                }
                components.Add(c.id,c.archiveSha256);
            }
            if(!all.TryGetValue(executable,out var exeHash)||!Same(HashFile(Inside(stage,executable),ct),exeHash))throw new InvalidDataException("Application executable missing or invalid.");
            PreserveUserFiles(current,stage,old,all,ct);
            var receipt=new Receipt(productId,m.version,executable,exeHash,components,all);
            File.WriteAllBytes(Path.Combine(stage,ReceiptName),JsonSerializer.SerializeToUtf8Bytes(receipt,Json));
            if(control!=null)await control.WaitAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            RequirePackageClosed(current,executable,release?.kind??"standalone");
            ct.ThrowIfCancellationRequested();
            progress?.Report(new ProgressInfo("commit","",1,1,0));
            if(Directory.Exists(current)){
                Directory.CreateDirectory(backups);backup=Path.Combine(backups,DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N"));
                Directory.Move(current,backup);
            }
            try{Directory.Move(stage,current);}
            catch{if(backup!=null&&!Directory.Exists(current))Directory.Move(backup,current);throw;}
            return current;
        }finally{if(Directory.Exists(stage)){try{SafeTree(stage);Directory.Delete(stage,true);}catch{}}}
    }

    internal record RemovalProgress(string phase,int done,int total,long read,long freed,double elapsed,string component="");
    internal static long RemoveManagedPayload(string settings,string productId,string kind="standalone",IProgress<RemovalProgress>? progress=null,CancellationToken ct=default,Action? beginCommit=null)
    {
        string root=ProductRoot(settings,productId),current=InstalledFolder(settings,productId,kind);
        var currentReceipt=ReadReceipt(current,productId)??throw new IOException("No verified managed installation.");
        var backups=Path.Combine(root,"backups");SafeTree(backups);
        var cache=Path.Combine(root,"cache");SafeTree(cache);
        var generations=new List<(string folder,Receipt receipt)>{(current,currentReceipt)};
        var watch=Stopwatch.StartNew();
        progress?.Report(new("inventory",0,0,0,0,0));
        if(Directory.Exists(backups))foreach(var generation in Directory.EnumerateDirectories(backups)){
            ct.ThrowIfCancellationRequested();
            if((File.GetAttributes(generation)&FileAttributes.ReparsePoint)!=0)continue;
            var receipt=ReadReceipt(generation,productId);
            if(receipt!=null)generations.Add((generation,receipt));
        }
        var cached=new List<(string path,string? hash)>();
        if(Directory.Exists(cache)){
            foreach(var file in Directory.EnumerateFiles(cache)){
                ct.ThrowIfCancellationRequested();
                if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
                var name=Path.GetFileName(file);
                if(Regex.IsMatch(name,@"\A[0-9a-fA-F]{64}-[A-Za-z0-9_.+\-]+\z"))cached.Add((file,name.EndsWith(".partial",StringComparison.OrdinalIgnoreCase)?null:name[..64]));
            }
            string upstream=Path.Combine(cache,"upstream");SafeTree(upstream);
            if(Directory.Exists(upstream))foreach(var dir in Directory.EnumerateDirectories(upstream)){
                ct.ThrowIfCancellationRequested();
                if(!ValidHash(Path.GetFileName(dir))||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
                foreach(var file in Directory.EnumerateFiles(dir)){
                    ct.ThrowIfCancellationRequested();
                    if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
                    cached.Add((file,Regex.IsMatch(Path.GetFileName(file),@"\A[A-Za-z0-9_.+\-]+\.partial\z")?null:Path.GetFileName(dir)));
                }
            }
        }
        // No changes before this checkpoint. Once the installation is archived, complete this product
        // atomically from the UI's perspective; a queued cancellation stops before the next product.
        ct.ThrowIfCancellationRequested();RequirePackageClosed(current,currentReceipt.executable,kind);ct.ThrowIfCancellationRequested();beginCommit?.Invoke();ct.ThrowIfCancellationRequested();
        Directory.CreateDirectory(backups);
        string archived=Path.Combine(backups,"removed-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N"));
        SafeTree(current);SafeTree(archived);Directory.Move(current,archived);
        generations[0]=(archived,currentReceipt);
        int total=generations.Sum(g=>g.receipt.files.Count)+cached.Count,done=0;
        long removed=0,read=0,lastReport=-1000;
        var gate=new object();
        void Report(string phase,bool force=false,string component=""){
            if(progress==null)return;
            lock(gate){
                long now=watch.ElapsedMilliseconds;
                if(!force&&now-lastReport<150)return;
                lastReport=now;progress.Report(new(phase,Volatile.Read(ref done),total,Interlocked.Read(ref read),Interlocked.Read(ref removed),watch.Elapsed.TotalSeconds,component));
            }
        }
        void DeleteKnown(string path){
            SafeTree(path);
            if(!File.Exists(path))return;
            long bytes=new FileInfo(path).Length;
            File.Delete(path);Interlocked.Add(ref removed,bytes);
        }
        void VerifyRemove(string file,string? expected){
            SafeTree(file);
            string component=Path.GetFileName(file);
            if(File.Exists(file)&&(expected==null||Same(HashFile(file,CancellationToken.None,n=>{Interlocked.Add(ref read,n);Report("remove",component:component);}),expected)))DeleteKnown(file);
            Interlocked.Increment(ref done);Report("remove",component:component);
        }
        void RemoveEmpty(string folder){
            SafeTree(folder);
            foreach(var sub in Directory.EnumerateDirectories(folder).ToArray()){
                if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)!=0)continue;
                RemoveEmpty(sub);
            }
            if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder,false);
        }
        Report("remove",true);
        // Bounded workers avoid excessive random I/O while overlapping hashing and filesystem latency.
        var options=new ParallelOptions{MaxDegreeOfParallelism=Math.Clamp(Environment.ProcessorCount/4,1,3)};
        foreach(var generation in generations){
            var files=generation.receipt.files.GroupBy(p=>Inside(generation.folder,p.Key),StringComparer.OrdinalIgnoreCase).ToArray();
            Parallel.ForEach(files,options,group=>{
                var first=group.First();
                if(group.All(x=>Same(x.Value,first.Value)))VerifyRemove(group.Key,first.Value);
                else {Interlocked.Increment(ref done);Report("remove");}
                if(group.Count()>1)Interlocked.Add(ref done,group.Count()-1);
            });
            DeleteKnown(Path.Combine(generation.folder,ReceiptName));RemoveEmpty(generation.folder);
        }
        Parallel.ForEach(cached,options,item=>VerifyRemove(item.path,item.hash));
        Report("cleanup",true);
        if(Directory.Exists(cache))RemoveEmpty(cache);
        if(Directory.Exists(backups))RemoveEmpty(backups);
        if(!Directory.EnumerateFileSystemEntries(root).Any())Directory.Delete(root,false);
        Report("complete",true);
        return removed;
    }
    internal static void ArchiveInstallation(string settings,string productId,string kind="standalone")
    {
        var root=ProductRoot(settings,productId);var current=InstalledFolder(settings,productId,kind);
        var receipt=ReadReceipt(current,productId)??throw new IOException("No verified managed installation.");
        RequirePackageClosed(current,receipt.executable,kind);
        var backups=Path.Combine(root,"backups");SafeTree(backups);Directory.CreateDirectory(backups);
        Directory.Move(current,Path.Combine(backups,"removed-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N")));
    }
}
