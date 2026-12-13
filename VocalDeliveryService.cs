using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;

namespace DJRussoFXHub;

internal static partial class ModularPackageService
{
    internal record VocalDelivery(int schemaVersion,string productId,string version,string architecture,Asset app,Asset @lock);
    private const string VocalId="vocal-remover-x", VocalExe="DJRussoVocalRemoverX.exe";
    internal static VocalDelivery ParseVocalDelivery(byte[] bytes,string? expectedVersion=null){
        if(bytes.Length==0||bytes.Length>512*1024)throw new InvalidDataException("Invalid application descriptor.");
        var d=JsonSerializer.Deserialize<VocalDelivery>(bytes,Json)??throw new InvalidDataException("Application descriptor missing.");
        if(d.schemaVersion!=1||d.productId!=VocalId||d.architecture!="win-x64"||!Version.TryParse(d.version,out var v)||v<new Version(0,1,42)||(expectedVersion!=null&&d.version!=expectedVersion))throw new InvalidDataException("Unsupported application descriptor.");
        CheckAsset(d.app,MaxPart);CheckAsset(d.@lock,512*1024);
        if(!d.app.fileName.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)||!d.@lock.fileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase)||Same(d.app.fileName,d.@lock.fileName))throw new InvalidDataException("Invalid application assets.");
        return d;
    }
    private static void ExtractTrustedZip(string zipPath,string dest,CancellationToken ct){
        using var zip=ZipFile.OpenRead(zipPath);
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
        foreach(var e in zip.Entries){
            ct.ThrowIfCancellationRequested();
            string relative=e.FullName.TrimEnd('/');
            if(!ValidRelative(relative)||((e.ExternalAttributes>>16)&0xf000)==0xa000||(e.ExternalAttributes&(int)FileAttributes.ReparsePoint)!=0||!seen.Add(relative))throw new InvalidDataException("Invalid application ZIP entry.");
            string target=Inside(dest,relative);SafeTree(target);
            if(e.FullName.EndsWith('/')){Directory.CreateDirectory(target);continue;}
            total=checked(total+e.Length);if(total>MaxInstalled)throw new InvalidDataException("ZIP exceeds size limit.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var src=e.Open();using var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write);
            var buffer=new byte[128*1024];int n;long written=0;
            while((n=src.Read(buffer,0,buffer.Length))>0){ct.ThrowIfCancellationRequested();written+=n;if(written>e.Length)throw new InvalidDataException("Invalid ZIP entry size.");output.Write(buffer,0,n);}
            if(written!=e.Length)throw new InvalidDataException("Incomplete ZIP entry.");
        }
    }
    internal static async Task<string> InstallVocalDeliveryAsync(byte[] descriptor,Release? release,string? local,string settings,string script,IProgress<ProgressInfo>? progress,CancellationToken ct){
        var d=ParseVocalDelivery(descriptor,release?.version);
        if(release!=null){ValidateRelease(release);if(release.productId!=VocalId||release.executable!=VocalExe||descriptor.Length!=release.manifestSizeBytes||!Same(Convert.ToHexString(SHA256.HashData(descriptor)),release.manifestSha256))throw new InvalidDataException("Remote descriptor identity mismatch.");}
        else if(local==null)throw new InvalidOperationException("Application source unavailable.");
        string root=ProductRoot(settings,VocalId),current=CurrentFolder(settings,VocalId),cache=Path.Combine(root,"cache"),stage=Path.Combine(root,"stage-"+Guid.NewGuid().ToString("N")[..12]),work=Path.Combine(root,"bootstrap-"+Guid.NewGuid().ToString("N")[..12]),backups=Path.Combine(root,"backups");
        SafeTree(root);SafeTree(current);SafeTree(cache);SafeTree(backups);Directory.CreateDirectory(root);
        var old=ReadReceipt(current,VocalId);
        if(Directory.Exists(current)&&old==null)throw new IOException("An unverified installation will not be overwritten.");
        if(old!=null&&Version.Parse(old.version)>Version.Parse(d.version))throw new InvalidOperationException("An older application cannot replace the installed version.");
        if(old!=null&&old.version==d.version){
            int valid=0,invalid=0;var timer=Stopwatch.StartNew();
            foreach(var file in old.files){
                ct.ThrowIfCancellationRequested();
                try{if(Same(HashFile(Inside(current,file.Key),ct),file.Value))valid++;else invalid++;}
                catch(OperationCanceledException){throw;}catch{invalid++;}
                if((valid+invalid)%100==0||valid+invalid==old.files.Count)progress?.Report(new("verify","VOCAL REMOVER X",valid+invalid,old.files.Count,0,valid+invalid,old.files.Count,timer.Elapsed.TotalSeconds));
            }
            if(invalid==0){progress?.Report(new("repair-result","VOCAL REMOVER X",1,1,0,0,old.files.Count));return current;}
        }
        // Keep verified input artifacts in a dedicated cache; never overwrite existing files until commit.
        if(new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace<12L*1024*1024*1024)throw new IOException("At least 12 GB free space is required for installation.");
        Directory.CreateDirectory(cache);Directory.CreateDirectory(stage);Directory.CreateDirectory(work);
        try{
            var app=await GetAssetAsync(d.app,cache,release,local,progress,"Application",ct);
            var lockPath=await GetAssetAsync(d.@lock,cache,release,local,progress,"Runtime",ct);
            using var lockDoc=JsonDocument.Parse(await File.ReadAllBytesAsync(lockPath,ct));
            var py=lockDoc.RootElement.GetProperty("python");
            const string pythonUrl="https://www.python.org/ftp/python/3.11.9/python-3.11.9-embed-amd64.zip";
            const string pythonHash="009d6bf7e3b2ddca3d784fa09f90fe54336d5b60f0e0f305c37f400bf83cfd3b";
            if(py.GetProperty("url").GetString()!=pythonUrl||!Same(py.GetProperty("sha256").GetString(),pythonHash))throw new InvalidDataException("Unsupported Python runtime identity.");
            string pythonZip=Path.Combine(cache,pythonHash+"-python.zip");SafeTree(pythonZip);
            if(!File.Exists(pythonZip)||!Same(HashFile(pythonZip,ct),pythonHash)){
                var tmp=pythonZip+".partial";SafeTree(tmp);
                try{
                    using var response=await Http.GetAsync(pythonUrl,HttpCompletionOption.ResponseHeadersRead,ct);response.EnsureSuccessStatusCode();
                    long total=response.Content.Headers.ContentLength??0;
                    if(total<=0||total>64*1024*1024)throw new InvalidDataException("Unexpected Python archive size.");
                    using(var input=await response.Content.ReadAsStreamAsync(ct))
                    using(var output=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None,1024*1024,true))
                        await CopyBoundedAsync(input,output,0,total,progress,"download","Python",ct);
                    if(!Same(HashFile(tmp,ct),pythonHash))throw new InvalidDataException("Python archive SHA-256 mismatch.");
                    File.Move(tmp,pythonZip,true);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
            progress?.Report(new("extract","Application",0,0,0));
            ExtractTrustedZip(app,stage,ct);ExtractTrustedZip(pythonZip,work,ct);
            File.WriteAllText(Path.Combine(work,"python311._pth"),"python311.zip\n.\nLib/site-packages\nimport site\n");
            string helper=Path.Combine(work,"prepare_client.py");File.WriteAllText(helper,script);
            string upstreamCache=Path.Combine(cache,"upstream");Directory.CreateDirectory(upstreamCache);SafeTree(upstreamCache);
            var start=new ProcessStartInfo(Path.Combine(work,"python.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=work};
            foreach(var arg in new[]{"-u",helper,"--lock",lockPath,"--stage",stage,"--cache",upstreamCache,"--python-zip",pythonZip})start.ArgumentList.Add(arg);
            using(var process=Process.Start(start)??throw new IOException("Could not start runtime installer.")){
                void Kill(){try{if(!process.HasExited)process.Kill(true);}catch{}}
                using var registration=ct.Register(Kill);
                try{
                    var errors=process.StandardError.ReadToEndAsync(ct);
                    string? line;
                    while((line=await process.StandardOutput.ReadLineAsync(ct))!=null){
                        if(!line.StartsWith("VXPROGRESS ",StringComparison.Ordinal))continue;
                        try{var p=JsonSerializer.Deserialize<ProgressInfo>(line[11..],Json);if(p!=null)progress?.Report(p);}catch(JsonException){}
                    }
                    await process.WaitForExitAsync(ct);var err=await errors;ct.ThrowIfCancellationRequested();
                    if(process.ExitCode!=0){
                        // Preserve the full technical error locally, not as product rows in the UI.
                        string code=err.Contains("CERTIFICATE_VERIFY_FAILED",StringComparison.OrdinalIgnoreCase)||err.Contains("certificate verify failed",StringComparison.OrdinalIgnoreCase)?"TLS_CERTIFICATE":err.Contains("DOWNLOAD_FAILED",StringComparison.OrdinalIgnoreCase)?"DOWNLOAD_FAILED":"RUNTIME_FAILED";
                        try{
                            string log=Path.Combine(root,"last-install-error.txt");SafeTree(log);
                            File.WriteAllText(log,DateTime.UtcNow.ToString("O")+" | "+code+Environment.NewLine+(err.Length>65536?err[^65536..]:err));
                        }catch{}
                        throw new IOException("VOCAL_"+code);
                    }
                }finally{Kill();}
            }
            var required=new[]{VocalExe,"run_scnet.py","midi_ai.py","THIRD-PARTY-NOTICES.md","engine/python.exe","engine/scnet-source/scnet/SCNet.py","model-cache/scnet-large/scnet-large.th","model-cache/scnet-large/config.yaml","model-cache/scnet-large/identity.json","midi-engine/READY.txt","export-tools/ffmpeg.exe"};
            if(required.Any(p=>!File.Exists(Inside(stage,p))))throw new InvalidDataException("One or more required runtime files are missing.");
            var info=FileVersionInfo.GetVersionInfo(Inside(stage,VocalExe));var version=Version.Parse(d.version);
            if(info.FileMajorPart!=version.Major||info.FileMinorPart!=version.Minor||info.FileBuildPart!=version.Build)throw new InvalidDataException("Application version mismatch.");
            var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var paths=Directory.EnumerateFiles(stage,"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=false}).ToArray();
            if(paths.Length>150000)throw new InvalidDataException("Runtime inventory too large.");
            var watch=Stopwatch.StartNew();int done=0;
            foreach(var path in paths){
                ct.ThrowIfCancellationRequested();string rel=Path.GetRelativePath(stage,path).Replace('\\','/');
                if(!ValidRelative(rel)||!files.TryAdd(rel,HashFile(path,ct)))throw new InvalidDataException("Invalid installed runtime path.");
                done++;if(done%100==0||done==paths.Length)progress?.Report(new("verify","Runtime",done,paths.Length,0,done,paths.Length,watch.Elapsed.TotalSeconds));
            }
            PreserveUserFiles(current,stage,old,files,ct);
            var receipt=new Receipt(VocalId,d.version,VocalExe,files[VocalExe],new Dictionary<string,string>{{"delivery",Convert.ToHexString(SHA256.HashData(descriptor))},{"app",d.app.sha256},{"runtime",d.@lock.sha256}},files);
            File.WriteAllBytes(Path.Combine(stage,ReceiptName),JsonSerializer.SerializeToUtf8Bytes(receipt,Json));
            ct.ThrowIfCancellationRequested();RequirePackageClosed(current,VocalExe,"standalone");ct.ThrowIfCancellationRequested();progress?.Report(new("commit","VOCAL REMOVER X",1,1,0));
            string? backup=null;
            if(Directory.Exists(current)){Directory.CreateDirectory(backups);backup=Path.Combine(backups,DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N"));Directory.Move(current,backup);}
            try{Directory.Move(stage,current);}catch{if(backup!=null&&!Directory.Exists(current))Directory.Move(backup,current);throw;}
            return current;
        }finally{
            foreach(var path in new[]{stage,work})if(Directory.Exists(path)){try{SafeTree(path);Directory.Delete(path,true);}catch{}}
        }
    }
}
