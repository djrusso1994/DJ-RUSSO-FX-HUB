using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DJRussoFXHub;
using M=DJRussoFXHub.ModularPackageService;

if(args.Length==4&&args[0]=="--vocal-delivery"){
    string bundle=Path.GetFullPath(args[1]),script=File.ReadAllText(args[2]),settings=Path.GetFullPath(args[3]);
    var descriptor=File.ReadAllBytes(Path.Combine(bundle,"vocal-delivery.json"));
    var progress=new Progress<M.ProgressInfo>(q=>{if(q.phase=="commit"||q.phase=="repair-result"||q.bytes==q.total)Console.WriteLine(q.phase+" "+q.component+" "+q.bytes+"/"+q.total);});
    var coldClock=System.Diagnostics.Stopwatch.StartNew();
    string folder=await M.InstallVocalDeliveryAsync(descriptor,null,bundle,settings,script,progress,CancellationToken.None);
    coldClock.Stop();
    M.VerifyExecutable(folder,"vocal-remover-x","DJRussoVocalRemoverX.exe");
    var check=M.CheckInstalledIntegrity(folder,"vocal-remover-x",CancellationToken.None);
    if(check.invalid!=0||check.total<1000)throw new Exception("Vocal integrity check failed");
    Console.WriteLine("Installed Vocal runtime: "+check.valid+"/"+check.total);
    var delivery=M.ParseVocalDelivery(descriptor);
    var cache=Path.Combine(M.ProductRoot(settings,"vocal-remover-x"),"cache");
    long cached=Directory.EnumerateFiles(cache,"*",SearchOption.AllDirectories).Where(p=>!p.EndsWith(".partial",StringComparison.OrdinalIgnoreCase)).Sum(p=>new FileInfo(p).Length);
    // The portable includes the application and lock; only the runtime comes from the network.
    long download=checked(cached-delivery.app.sizeBytes-delivery.@lock.sizeBytes);
    long installed=M.MeasureManagedFiles(folder,"vocal-remover-x",CancellationToken.None)??throw new Exception("Missing measured installation");
    if(download<=0||installed<=0)throw new Exception("Missing measured package sizes");
    File.WriteAllText(Path.Combine(settings,"vocal-size-metadata.json"),JsonSerializer.Serialize(new{version=delivery.version,lockSha256=delivery.@lock.sha256,downloadBytes=download,installedBytes=installed,coldSeconds=coldClock.Elapsed.TotalSeconds}));
    var timestamp=File.GetLastWriteTimeUtc(Path.Combine(folder,"DJRussoVocalRemoverX.exe"));
    await M.InstallVocalDeliveryAsync(descriptor,null,bundle,settings,script,progress,CancellationToken.None);
    if(timestamp!=File.GetLastWriteTimeUtc(Path.Combine(folder,"DJRussoVocalRemoverX.exe")))throw new Exception("Healthy repair overwrote the application");
    Console.WriteLine("Vocal installation and healthy repair passed.");
    return;
}

var root=Path.Combine(Path.GetTempPath(),"hub-modular-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var source=Path.Combine(root,"packages");Directory.CreateDirectory(source);
    var settings=Path.Combine(root,"settings");
    string id="fixture-product";
    static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    static void Check(bool ok,string label){if(!ok)throw new Exception("FAILED: "+label);Console.WriteLine("PASS: "+label);}
    M.Asset Asset(string file)=>new(Path.GetFileName(file),new FileInfo(file).Length,Hash(file));
    M.Component Pack(string name,string version,string relative,string data)
    {
        byte[] bytes=Encoding.UTF8.GetBytes(data);
        var zip=Path.Combine(source,name+".zip");
        using(var archive=ZipFile.Open(zip,ZipArchiveMode.Create)){
            var entry=archive.CreateEntry(relative,CompressionLevel.Optimal);entry.LastWriteTime=new DateTimeOffset(2020,1,1,0,0,0,TimeSpan.Zero);
            using var stream=entry.Open();stream.Write(bytes);
        }
        var entryInfo=new M.Entry(relative,bytes.Length,Convert.ToHexString(SHA256.HashData(bytes)));
        var inventory=Path.Combine(source,name+".files.json");File.WriteAllBytes(inventory,JsonSerializer.SerializeToUtf8Bytes(new[]{entryInfo}));
        return new M.Component(name,version,"zip",new FileInfo(zip).Length,Hash(zip),bytes.Length,1,Asset(inventory),new[]{Asset(zip)});
    }
    byte[] Manifest(string version,params M.Component[] parts)=>JsonSerializer.SerializeToUtf8Bytes(new M.Manifest(1,"test",id,version,"win-x64","0.8.50",parts,parts.Sum(c=>c.archiveSizeBytes),parts.Sum(c=>c.uncompressedSizeBytes)));
    Task<string> Install(byte[] manifest,string version,IProgress<M.ProgressInfo>? progress=null)=>M.InstallAsync(manifest,id,version,"app.exe",new Version(0,8,55),settings,null,source,progress,CancellationToken.None);

    Check(M.IsInsidePackage(Path.Combine(root,"app"),Path.Combine(root,"app","engine","worker.exe")),"nested worker belongs to package");
    Check(!M.IsInsidePackage(Path.Combine(root,"app"),Path.Combine(root,"app-other","worker.exe")),"sibling is not part of package");
    Check(M.RunningPrograms().Length==0,"empty package target list");
    var transfer=new M.TransferControl();
    using(var cancel=new CancellationTokenSource()){
        var attempt=await transfer.BeginAsync(cancel.Token);
        Check(transfer.Pause()&&attempt.IsCancellationRequested&&transfer.IsPaused,"pause interrupts active stream");
        transfer.End(attempt);
        var resumed=transfer.BeginAsync(cancel.Token);
        Check(!resumed.IsCompleted,"paused worker waits without discarding partial data");
        transfer.Resume();
        var next=await resumed;
        Check(!next.IsCancellationRequested&&!transfer.IsPaused,"resume starts a fresh transfer token");
        Check(transfer.Pause(),"pause again");
        transfer.End(next);
        var canceled=transfer.BeginAsync(cancel.Token);
        cancel.Cancel();bool stopped=false;try{await canceled;}catch(OperationCanceledException){stopped=true;}
        Check(stopped,"cancel while paused");
    }
    var app=Pack("app","0.1.41","app.exe","first executable");
    var engine=Pack("engine","test2.2","engine/data.bin","immutable runtime");
    var current=await Install(Manifest("0.1.41",app,engine),"0.1.41");
    Check(File.ReadAllText(Path.Combine(current,"app.exe"))=="first executable","initial install");
    M.VerifyExecutable(current,id,"app.exe");
    File.WriteAllText(Path.Combine(current,"personal.txt"),"keep me");
    File.Delete(Path.Combine(source,"engine.zip"));
    foreach(var file in Directory.EnumerateFiles(Path.Combine(M.ProductRoot(settings,id),"cache"),"*-engine.zip"))File.Delete(file);
    File.Delete(Path.Combine(source,"app.zip"));
    var app2=Pack("app","0.1.42","app.exe","second executable");
    current=await Install(Manifest("0.1.42",app2,engine),"0.1.42");
    Check(File.ReadAllText(Path.Combine(current,"app.exe"))=="second executable","app-only update");
    Check(File.ReadAllText(Path.Combine(current,"engine","data.bin"))=="immutable runtime","unchanged engine reused without archive");
    Check(File.ReadAllText(Path.Combine(current,"personal.txt"))=="keep me","personal file preserved");
    Check(Directory.EnumerateDirectories(Path.Combine(M.ProductRoot(settings,id),"backups")).Any(),"previous generation backed up");

    File.Delete(Path.Combine(source,"app.zip"));
    var reports=new System.Collections.Concurrent.ConcurrentQueue<M.ProgressInfo>();
    var reporter=new CaptureProgress<M.ProgressInfo>(reports.Enqueue);
    current=await Install(Manifest("0.1.42",app2,engine),"0.1.42",reporter);
    Check(reports.Any(x=>x.phase=="verify"&&x.filesDone==x.filesTotal&&x.bytes==x.total),"verification reports complete byte and file counts");
    Check(reports.Any(x=>x.phase=="repair-result"&&x.filesDone==0),"healthy repair reports no work");
    var enginePath=Path.Combine(current,"engine","data.bin");
    var preservedStamp=new DateTime(2020,2,1,0,0,0,DateTimeKind.Utc);File.SetLastWriteTimeUtc(enginePath,preservedStamp);
    var preservedHandle=File.Open(enginePath,FileMode.Open,FileAccess.Read,FileShare.Read);
    File.Delete(Path.Combine(current,"app.exe"));
    reports.Clear();current=await Install(Manifest("0.1.42",app2,engine),"0.1.42",reporter);
    Check(reports.Any(x=>x.phase=="repair-result"&&x.filesDone==1),"one damaged file reported as restored");
    preservedHandle.Dispose();
    Check(File.GetLastWriteTimeUtc(enginePath)==preservedStamp,"selective repair leaves healthy runtime untouched");
    Check(File.ReadAllText(Path.Combine(current,"app.exe"))=="second executable","missing file repaired from verified cache without source archive");
    File.WriteAllText(Path.Combine(current,"app.exe"),"corrupt");
    current=await Install(Manifest("0.1.42",app2,engine),"0.1.42");
    Check(File.ReadAllText(Path.Combine(current,"app.exe"))=="second executable","corrupt file repaired from verified cache");
    Check(File.ReadAllText(Path.Combine(current,"personal.txt"))=="keep me","personal file preserved during repair");
    var app3=Pack("app","0.1.43","app.exe","third executable");
    var tampered=File.ReadAllBytes(Path.Combine(source,"app.zip"));tampered[0]^=0x40;File.WriteAllBytes(Path.Combine(source,"app.zip"),tampered);
    bool rejected=false;try{await Install(Manifest("0.1.43",app3,engine),"0.1.43");}catch(InvalidDataException){rejected=true;}
    Check(rejected,"tampered archive rejected");
    Check(File.ReadAllText(Path.Combine(current,"app.exe"))=="second executable","failed update preserves current installation");

    File.Delete(Path.Combine(source,"app.zip"));
    var malicious=Pack("app","0.1.44","../escaped.exe","must not escape");
    rejected=false;try{await Install(Manifest("0.1.44",malicious,engine),"0.1.44");}catch(InvalidDataException){rejected=true;}
    Check(rejected&&!File.Exists(Path.Combine(M.ProductRoot(settings,id),"escaped.exe")),"unsafe inventory path rejected");
    M.ArchiveInstallation(settings,id);
    Check(!Directory.Exists(current),"managed installation archived without destructive deletion");
    Check(Directory.EnumerateDirectories(Path.Combine(M.ProductRoot(settings,id),"backups"),"removed-*").Any(),"uninstall backup preserved");
    var removeApp=Pack("remove-app","0.1.42","app.exe","removal executable");
    var removeEngine=Pack("remove-engine","0.1.42","engine/data.bin","removal runtime");
    current=await Install(Manifest("0.1.42",removeApp,removeEngine),"0.1.42");
    File.WriteAllText(Path.Combine(current,"personal2.txt"),"keep this too");
    var external=Path.Combine(root,"external.txt");File.WriteAllText(external,"external file");
    var unknown=Path.Combine(M.ProductRoot(settings,id),"cache","personal.txt");File.WriteAllText(unknown,"personal cache file");
    using(var removeCancellation=new System.Threading.CancellationTokenSource()){
        removeCancellation.Cancel();
        bool removeCanceled=false;
        try{M.RemoveManagedPayload(settings,id,ct:removeCancellation.Token);}catch(OperationCanceledException){removeCanceled=true;}
        Check(removeCanceled&&File.Exists(Path.Combine(current,"app.exe"))&&File.Exists(Path.Combine(current,"personal2.txt")),"canceled uninstall leaves current files intact");
    }
    File.WriteAllText(Path.Combine(current,"engine","data.bin"),"user modified runtime");
    var removalReports=new List<M.RemovalProgress>();
    var bytesRemoved=M.RemoveManagedPayload(settings,id,progress:new CaptureProgress<M.RemovalProgress>(p=>removalReports.Add(p)));
    Check(removalReports.Any(p=>p.phase=="inventory")&&removalReports.Any(p=>p.phase=="remove")&&removalReports.Last().phase=="complete","uninstall emits inventory, actual removal and completion");
    Check(removalReports.Last().done==removalReports.Last().total&&removalReports.Last().freed==bytesRemoved,"uninstall progress reconciles bytes and processed files");
    Check(Directory.EnumerateFiles(M.ProductRoot(settings,id),"data.bin",SearchOption.AllDirectories).Any(p=>File.ReadAllText(p)=="user modified runtime"),"uninstall preserves modified managed files");
    Check(File.Exists(external)&&File.Exists(unknown),"complete uninstall protects unrelated and unknown cache files");
    Check(bytesRemoved>0&&!Directory.Exists(current),"complete uninstall releases managed payload");
    Check(Directory.EnumerateFiles(M.ProductRoot(settings,id),"personal2.txt",SearchOption.AllDirectories).Any(),"complete uninstall preserves unknown personal file");
}
finally{try{Directory.Delete(root,true);}catch{}}

sealed class CaptureProgress<T>(Action<T> report):IProgress<T>{public void Report(T value)=>report(value);}
