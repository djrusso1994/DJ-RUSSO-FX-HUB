using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DJRussoFXHub;
public partial class MainWindow{
    private record PackageSizes(string identity,long? download,long? installedTarget,bool partial=false);
    private record VocalMeasuredSize(string version,string lockSha256,long downloadBytes,long installedBytes,double coldSeconds);
    private static readonly Lazy<VocalMeasuredSize?> bundledVocalMeasured=new(()=>{try{return System.Text.Json.JsonSerializer.Deserialize<VocalMeasuredSize>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"vocal-size-metadata.json")));}catch{return null;}});
    private VocalMeasuredSize? VocalReference(){var d=BundledVocalDelivery.Value;var m=bundledVocalMeasured.Value;return RemoteVocalDelivery==null&&d!=null&&m!=null&&m.version==d.version&&string.Equals(m.lockSha256,d.@lock.sha256,StringComparison.OrdinalIgnoreCase)&&m.downloadBytes>0&&m.installedBytes>0&&double.IsFinite(m.coldSeconds)&&m.coldSeconds>=1&&m.coldSeconds<=172800?m:null;}
    private readonly Dictionary<string,PackageSizes> packageSizes=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,long?> installedSizes=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,long> sizeRetryAfter=new(StringComparer.OrdinalIgnoreCase);
    private static readonly Lazy<Dictionary<string,(string version,long bytes)>> bundledBinarySizes=new(()=>{
        var result=new Dictionary<string,(string,long)>(StringComparer.OrdinalIgnoreCase);
        try{using var json=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"plugin-updates.json")));foreach(var item in json.RootElement.GetProperty("packages").EnumerateArray()){var bytes=item.GetProperty("download").GetProperty("sizeBytes").GetInt64();if(bytes>0&&item.GetProperty("id").GetString() is { } id&&item.GetProperty("version").GetString() is { } version)result[id]=(version,bytes);}}catch{}return result;
    });
    private bool sizeMetadataBusy,installedSizeBusy;
    private CancellationTokenSource? sizeLifetime;
    private string FormatTransferSize(long bytes){
        double n=Math.Max(0,bytes);string[] units={"B","KB","MB","GB","TB"};int i=0;
        while(n>=1024&&i<units.Length-1){n/=1024;i++;}
        return n.ToString(i==0?"F0":n>=100?"F0":n>=10?"F1":"F2")+" "+units[i];
    }
    private string SizeKey(string id)=>IsShellProduct(id)?"fx-shell":id;
    private string SizeIdentity(string id)=>id==VocalPreview.ProductId?(RemoteVocalDelivery?.manifestSha256??BundledVocalDelivery.Value?.@lock.sha256??""):(ModularReleaseFor(id)?.manifestSha256??"");
    private string CardSizeLabel(string id){
        string key=SizeKey(id);
        if(key==VocalPreview.ProductId&&VocalReference() is { } measured)return T2("Download","Download","Descarga","Téléchargement","Download")+": "+FormatTransferSize(measured.downloadBytes);
        if(!packageSizes.TryGetValue(key,out var s)||s.identity!=SizeIdentity(key)||!s.download.HasValue){
            if(bundledBinarySizes.Value.TryGetValue(key,out var binary)&&string.Equals(binary.version,ModularReleaseFor(key)?.version??plugins.FirstOrDefault(p=>p.id==key)?.version,StringComparison.Ordinal))return T2("Binary","File","Archivo","Fichier","Datei")+": "+FormatTransferSize(binary.bytes);
            return "";
        }
        return (s.partial?T2("App package","Pacchetto app","Paquete app","Paquet app","App-Paket"):T2("Download","Download","Descarga","Téléchargement","Download"))+": "+FormatTransferSize(s.download.Value);
    }
    private void ApplySizeLabels(){foreach(var card in catalogCards)card.SetSize(CardSizeLabel(card.Id));}
    private void RefreshSelectedSize(string id){
        string key=SizeKey(id);string text=CardSizeLabel(id);
        if(key==VocalPreview.ProductId&&VocalReference() is { } measured)text+="\n"+T2("Package unpacked","Pacchetto estratto","Paquete extraído","Paquet extrait","Entpacktes Paket")+": "+FormatTransferSize(measured.installedBytes);
        else if(packageSizes.TryGetValue(key,out var s)&&s.identity==SizeIdentity(key)){
            if(s.partial)text+=" · "+T2("runtime download size unavailable","dimensione runtime non disponibile","tamaño de runtime no disponible","taille du runtime indisponible","Laufzeitgröße nicht verfügbar");
            if(s.installedTarget.HasValue)text+="\n"+T2("Package unpacked","Pacchetto estratto","Paquete extraído","Paquet extrait","Entpacktes Paket")+": "+FormatTransferSize(s.installedTarget.Value);
        }
        if(installedSizes.TryGetValue(key,out var actual)&&actual.HasValue)text+=(text.Length>0?"\n":"")+T2("Installed files","File installati","Archivos instalados","Fichiers installés","Installierte Dateien")+": "+FormatTransferSize(actual.Value);
        ProductSizeDetails.Text=text;ProductSizeDetails.Visibility=string.IsNullOrEmpty(text)?Visibility.Collapsed:Visibility.Visible;
        if(IsLoaded&&!OperationBusy&&!HubPerformanceTrace.Auto){ScheduleSizeMetadata();ScheduleInstalledSize(key);}
    }
    private CancellationToken SizeToken(){
        if(sizeLifetime==null){sizeLifetime=new CancellationTokenSource();Closed+=(_,_)=>sizeLifetime?.Cancel();}
        return sizeLifetime.Token;
    }
    private async void ScheduleSizeMetadata(){
        if(sizeMetadataBusy||!IsLoaded||OperationBusy||HubPerformanceTrace.Auto||!HubBuildIdentity.IsTest||!startupWaveFinished.Task.IsCompleted)return;
        var releases=AllModularReleases(evolutionFeed).Where(r=>r.productId!=VocalPreview.ProductId).ToArray();
        var pending=releases.Where(r=>(!packageSizes.TryGetValue(r.productId,out var s)||s.identity!=r.manifestSha256||!s.download.HasValue)&&(!sizeRetryAfter.TryGetValue(r.productId,out var retry)||Environment.TickCount64>=retry)).ToArray();
        string vocalIdentity=SizeIdentity(VocalPreview.ProductId);
        bool needVocal=!string.IsNullOrEmpty(vocalIdentity)&&(!packageSizes.TryGetValue(VocalPreview.ProductId,out var v)||v.identity!=vocalIdentity);
        if(needVocal&&VocalReference() is { } reference){packageSizes[VocalPreview.ProductId]=new PackageSizes(vocalIdentity,reference.downloadBytes,reference.installedBytes);needVocal=false;ApplySizeLabels();}
        if(pending.Length==0&&!needVocal)return;
        sizeMetadataBusy=true;var token=SizeToken();
        try{
            foreach(var r in pending){
                if(OperationBusy||token.IsCancellationRequested)break;
                try{
                    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(12));
                    var sizes=await Task.Run(async ()=>{
                        string cache=Path.Combine(HubBuildIdentity.SettingsRoot,"size-metadata",r.productId);
                        var bytes=await ModularPackageService.FetchManifestAsync(r,cache,null,timeout.Token);
                        var m=ModularPackageService.ParseManifest(bytes,r.productId,r.version,typeof(MainWindow).Assembly.GetName().Version??new Version(0,9,0));
                        return new PackageSizes(r.manifestSha256,m.totalDownloadBytes,m.totalInstalledBytes);
                    });
                    packageSizes[r.productId]=sizes;
                }catch{packageSizes[r.productId]=new PackageSizes(r.manifestSha256,null,null);sizeRetryAfter[r.productId]=Environment.TickCount64+60000;}
                if(token.IsCancellationRequested)return;
                ApplySizeLabels();RefreshSelectedSize(selectedProductId);
            }
            if(needVocal&&!OperationBusy&&!token.IsCancellationRequested){
                var d=BundledVocalDelivery.Value;
                if(RemoteVocalDelivery is { } r){
                    try{using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(12));var bytes=await Task.Run(()=>ModularPackageService.FetchManifestAsync(r,Path.Combine(HubBuildIdentity.SettingsRoot,"size-metadata",r.productId),null,timeout.Token));d=ModularPackageService.ParseVocalDelivery(bytes,r.version);}catch{d=null;}
                }
                var measured=VocalReference();
                packageSizes[VocalPreview.ProductId]=measured!=null?new PackageSizes(vocalIdentity,measured.downloadBytes,measured.installedBytes):new PackageSizes(vocalIdentity,d==null?null:checked(d.app.sizeBytes+d.@lock.sizeBytes),null,true);
                if(!token.IsCancellationRequested){ApplySizeLabels();RefreshSelectedSize(selectedProductId);}
            }
        }finally{sizeMetadataBusy=false;}
    }
    private async void ScheduleInstalledSize(string id){
        if(installedSizeBusy||installedSizes.ContainsKey(id)||OperationBusy||HubPerformanceTrace.Auto)return;
        var r=ModularReleaseFor(id);
        string? folder=id==VocalPreview.ProductId&&VocalUiManaged?vocalPreviewFolder:r!=null?ManagedPackageFolder(r):null;
        if(string.IsNullOrEmpty(folder))return;
        installedSizeBusy=true;var token=SizeToken();string path=folder;
        try{long? size=await Task.Run(()=>ModularPackageService.MeasureManagedFiles(path,id,token),token);installedSizes[id]=size;}
        catch{installedSizes[id]=null;}
        finally{installedSizeBusy=false;if(!token.IsCancellationRequested&&SizeKey(selectedProductId)==id)RefreshSelectedSize(selectedProductId);}
    }
    private void InvalidateInstalledSizes(){installedSizes.Clear();}
}
