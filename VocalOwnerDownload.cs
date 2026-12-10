using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;

namespace DJRussoFXHub;

// Authenticated owner-only draft access through official GitHub CLI.
// No tokens in HUB, settings, command line or logs. Never publishes a release.
internal static class VocalOwnerDownload{
    private sealed record Asset(long id,string name,long size,string sha);
    private const string Repo="djrusso1994/DJ-RUSSO-FX-HUB";
    private const long ReleaseId=475659564;
    private static readonly Asset[] Assets={
        new(856747398L,"vocal-remover-x-test-manifest.json",4856L,"2a66adacd61ab5de768d0abb55affac182ead3ac99fc06328f7be15b9f568f7a"),
        new(856738532L,"ai-engine.files.json",4163723L,"30ef8c3269c3d3f9b051b753e51dd1e655583bf0fad6c31145abbcfe1b9071be"),
        new(856738864L,"ai-engine.zip.part001",1835008000L,"5da0783c0fcf2683d24296a529c230577317ef97d5646cfa797ce573ab925c97"),
        new(856741924L,"ai-engine.zip.part002",1728622092L,"cb21ab012c4672b9d31010ff3eea4844b7b73b9d5a9d0e47a033eb41311b9a09"),
        new(856745489L,"ai-models.files.json",684L,"62f522b391db7572409c9c9ec907d7bfecc0778cb7cd7122cf95157f9a75b19e"),
        new(856745554L,"ai-models.zip",156833824L,"2e1cceed1690c162ca1d6961310fb6170b99bfbbd947938986fd423f473715e0"),
        new(856746041L,"app.files.json",1546L,"1f3d5e8b9f95a73fa60cc6729f277c98f1986314b0b881528921cdc9547e449b"),
        new(856746192L,"app.zip",68593527L,"71a25bbc486e16305eaeffc68b64c2ce7242693e432a9c688048bf19a039e92c"),
        new(856746483L,"export-tools.files.json",164L,"03747f8b57c73f198c37ad78a84c3e8e885366133b5cc6d47680805fa1154032"),
        new(856746544L,"export-tools.zip",31108559L,"daa189b6d237e94556274d6bb846f8cc0319c4f7aaebc27a7b3b7f58d6a2dd2b"),
        new(856746735L,"midi-engine.files.json",2765468L,"423fe4ad57f64461c8b7225eac2ee9f96d8a3f8b5af40a1aeaddc00ce7f98437"),
        new(856746819L,"midi-engine.zip",227509076L,"e39edab97244d21027c07fb98a8d1dc9ac4755b8180bfbfe42587237eb4be4f2")
    };
    private static string GhPath(){
        string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GitHub CLI","gh.exe");
        if(File.Exists(installed))return installed;
        // GitHub CLI installed per user via winget can also be on PATH.
        foreach(var dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator)){
            try{if(!Path.IsPathFullyQualified(dir))continue;var file=Path.Combine(dir,"gh.exe");if(File.Exists(file))return file;}catch{}
        }
        throw new FileNotFoundException("GitHub CLI is required for the private owner test. Install from https://cli.github.com/ and run gh auth login --web.");
    }
    private static Process Start(string gh,string endpoint,bool binary){
        var info=new ProcessStartInfo(gh){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(gh)!};
        info.Environment["GH_PROMPT_DISABLED"]="1";
        foreach(var arg in new[]{"api","--method","GET",endpoint})info.ArgumentList.Add(arg);
        if(binary){info.ArgumentList.Add("-H");info.ArgumentList.Add("Accept: application/octet-stream");}
        return Process.Start(info)??throw new IOException("Unable to start GitHub CLI.");
    }
    private static void Stop(Process p){try{if(!p.HasExited)p.Kill(true);}catch{}}
    private static async Task<bool> ValidAsync(string file,Asset a,CancellationToken ct){
        try{
            if(!File.Exists(file)||new FileInfo(file).Length!=a.size||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return false;
            using var input=File.OpenRead(file);
            return string.Equals(Convert.ToHexString(await SHA256.HashDataAsync(input,ct)),a.sha,StringComparison.OrdinalIgnoreCase);
        }catch(OperationCanceledException){throw;}catch{return false;}
    }
    internal static async Task<byte[]> FetchAsync(string cache,IProgress<ModularPackageService.ProgressInfo>? progress,CancellationToken ct){
        string gh=GhPath();
        Directory.CreateDirectory(cache);
        if((File.GetAttributes(cache)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unexpected cache reparse point.");
        // Metadata is checked before accepting any draft asset. GitHub enforces repository authorization.
        using(var p=Start(gh,$"repos/{Repo}/releases/{ReleaseId}",false)){
            using var registration=ct.Register(()=>Stop(p));
            var stdout=p.StandardOutput.ReadToEndAsync(ct);var stderr=p.StandardError.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct);string raw=await stdout;await stderr;
            if(p.ExitCode!=0)throw new InvalidOperationException("Private GitHub draft unavailable. Sign in with an authorized account using gh auth login --web.");
            using var doc=JsonDocument.Parse(raw);var root=doc.RootElement;
            if(!root.GetProperty("draft").GetBoolean()||root.GetProperty("tag_name").GetString()!="vocal-remover-x-scnet-v0.1.42-review")throw new InvalidDataException("Owner draft identity changed.");
            var remote=root.GetProperty("assets").EnumerateArray().ToArray();
            if(remote.Length!=Assets.Length)throw new InvalidDataException("Unexpected owner asset inventory.");
            foreach(var a in Assets){
                var match=remote.Where(x=>x.GetProperty("name").GetString()==a.name).ToArray();
                if(match.Length!=1||match[0].GetProperty("id").GetInt64()!=a.id||match[0].GetProperty("size").GetInt64()!=a.size||!string.Equals(match[0].GetProperty("digest").GetString(),"sha256:"+a.sha,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Owner asset identity changed: "+a.name);
            }
        }
        long total=Assets.Sum(a=>a.size),done=0;var clock=Stopwatch.StartNew();
        foreach(var a in Assets){
            ct.ThrowIfCancellationRequested();
            string dest=Path.Combine(cache,a.sha.ToLowerInvariant()+"-"+a.name);
            if(await ValidAsync(dest,a,ct)){done+=a.size;progress?.Report(new("reuse",a.name,done,total,0));continue;}
            string temp=dest+"."+Guid.NewGuid().ToString("N")+".owner-partial";
            try{
                using var p=Start(gh,$"repos/{Repo}/releases/assets/{a.id}",true);
                using var registration=ct.Register(()=>Stop(p));
                var stderr=p.StandardError.ReadToEndAsync(ct);
                long count=0,last=-1000;var buffer=new byte[1024*1024];
                try{
                    using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,buffer.Length,true)){
                        using var stream=p.StandardOutput.BaseStream;int read;
                        while((read=await stream.ReadAsync(buffer.AsMemory(),ct))>0){
                            count+=read;if(count>a.size)throw new InvalidDataException("Asset too large: "+a.name);
                            await output.WriteAsync(buffer.AsMemory(0,read),ct);
                            if(clock.ElapsedMilliseconds-last>=150){last=clock.ElapsedMilliseconds;progress?.Report(new("owner-download",a.name,done+count,total,0));}
                        }
                    }
                    await p.WaitForExitAsync(ct);await stderr;
                    if(p.ExitCode!=0||!await ValidAsync(temp,a,ct))throw new InvalidDataException("Owner download failed or SHA-256 mismatch: "+a.name);
                    File.Move(temp,dest,true);done+=a.size;progress?.Report(new("owner-download",a.name,done,total,0));
                }finally{Stop(p);}
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        var manifest=Assets.First(a=>a.name=="vocal-remover-x-test-manifest.json");
        var bytes=await File.ReadAllBytesAsync(Path.Combine(cache,manifest.sha.ToLowerInvariant()+"-"+manifest.name),ct);
        if(bytes.Length!=VocalPreview.OwnerReviewManifestSize||!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)),VocalPreview.OwnerReviewManifestSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Owner manifest SHA-256 mismatch.");
        return bytes;
    }
}
