using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DJRussoFXHub;
public partial class MainWindow{
    private static readonly Lazy<ModularPackageService.VocalDelivery?> BundledVocalDelivery=new(()=>{
        try{var bytes=ReadDeliveryResource("DJRusso.VocalDelivery.json");return ModularPackageService.ParseVocalDelivery(bytes);}catch{return null;}
    });
    private static byte[] ReadDeliveryResource(string name){
        using var stream=typeof(MainWindow).Assembly.GetManifestResourceStream(name)??throw new InvalidDataException("Application installer resource missing.");
        using var buffer=new MemoryStream();stream.CopyTo(buffer);return buffer.ToArray();
    }
    private static string BundledVocalFolder=>Path.Combine(AppContext.BaseDirectory,"vocal-delivery");
    private bool BundledVocalAvailable=>BundledVocalDelivery.Value is { } d&&File.Exists(Path.Combine(BundledVocalFolder,d.app.fileName))&&File.Exists(Path.Combine(BundledVocalFolder,d.@lock.fileName));
    private ModularPackageService.Release? RemoteVocalDelivery=>evolutionFeed?.vocalDelivery is { } r&&System.Version.TryParse(r.version,out var version)&&version>=System.Version.Parse(BundledVocalDelivery.Value?.version??VocalPreview.Version)?r:null;
    private bool HasVocalDelivery=>HubBuildIdentity.IsTest&&(RemoteVocalDelivery!=null||BundledVocalAvailable);
    private bool VocalDownloadAvailable=>HasVocalDelivery||VocalOnlineRelease()!=null;
    private string AvailableVocalVersion=>RemoteVocalDelivery?.version??(BundledVocalAvailable?BundledVocalDelivery.Value?.version:null)??VocalOnlineRelease()?.version??VocalPreview.Version;
    private IProgress<ModularPackageService.ProgressInfo> CreateVocalDeliveryProgress(CancellationTokenSource cts)=>new Progress<ModularPackageService.ProgressInfo>(q=>{
        if(!ReferenceEquals(pluginDownloadCancellation,cts)||pluginDownloadUserStopped||q.phase=="repair-result")return;
        if(q.phase=="commit")pluginDownloadCanStop=false;
        UpdatePluginDownloadStop();
        PluginDownloadProgress.IsIndeterminate=q.total<=0;
        PluginDownloadProgress.Value=Math.Clamp(q.bytes*100d/Math.Max(1,q.total),0,100);
        string phase=q.phase switch{
            "download"=>T2("Download","Download","Descarga","Téléchargement","Download"),
            "verify"=>T2("Verification","Verifica","Verificación","Vérification","Prüfung"),
            "extract"=>T2("Installation","Installazione","Instalación","Installation","Installation"),
            "reuse"=>T2("Verified cache","Cache verificata","Caché verificada","Cache vérifié","Geprüfter Cache"),
            _=>T2("Processing","Elaborazione","Procesando","Traitement","Bearbeitung")};
        var speed=q.bytesPerSecond>0?" · "+(q.bytesPerSecond/1048576d).ToString("F1")+" MB/s · ~"+TimeSpan.FromSeconds(Math.Clamp((q.total-q.bytes)/q.bytesPerSecond,0,172800)).ToString(@"hh\:mm\:ss"):"";
        InlineProgressStatus.Text=phase+" · "+q.component+(q.total>0?" · "+PluginDownloadProgress.Value.ToString("F0")+"%":"")+speed+VerificationDetails(q);
    });
    private async Task InstallCurrentVocalDeliveryAsync(IProgress<ModularPackageService.ProgressInfo> progress,CancellationToken ct){
        var remote=RemoteVocalDelivery;
        var cache=Path.Combine(ModularPackageService.ProductRoot(HubBuildIdentity.SettingsRoot,VocalPreview.ProductId),"cache");
        var descriptor=remote!=null?await Task.Run(()=>ModularPackageService.FetchManifestAsync(remote,cache,progress,ct)):ReadDeliveryResource("DJRusso.VocalDelivery.json");
        var script=System.Text.Encoding.UTF8.GetString(ReadDeliveryResource("DJRusso.VocalInstaller.py"));
        string folder=await Task.Run(()=>ModularPackageService.InstallVocalDeliveryAsync(descriptor,remote,remote==null?BundledVocalFolder:null,HubBuildIdentity.SettingsRoot,script,progress,ct));
        await Task.Run(()=>VocalPreview.Verify(folder));
        VocalPreview.SaveLink(folder);vocalPreviewFolder=folder;await RefreshVocalUiStateAsync();
        if(VocalPreviewDetected){evolutionRead.Remove("vocal-repair@"+VocalUiVersion);SaveEvolutionRead();}
    }
    private async void RunVocalDelivery(){
        if(OperationBusy||!HasVocalDelivery)return;
        if(VocalProcessRunning()){NeonDialog.Show(this,T2("Close Vocal Remover X first.","Chiudi Vocal Remover X prima di continuare.","Cierra Vocal Remover X primero.","Fermez Vocal Remover X.","Vocal Remover X zuerst schließen."),"VOCAL REMOVER X");return;}
        StartOperationFocus(VocalUiManaged?(HasEvolutionUpdate(VocalPreview.ProductId)?"update":"repair"):"install",VocalPreview.ProductId);
        pluginDownloadInProgress=true;pluginDownloadCanStop=true;pluginDownloadUserStopped=false;
        using var cts=new CancellationTokenSource();pluginDownloadCancellation=cts;modularTransfer=null;modularTransferPhase=false;
        PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.Value=0;PluginDownloadProgress.IsIndeterminate=true;PluginDownloadProgress.Visibility=Visibility.Visible;
        InlineProgressStatus.Text=T2("Preparing components…","Preparazione componenti…","Preparando componentes…","Préparation des composants…","Komponenten vorbereiten…");
        UpdateSelectedProductPanel();UpdateEvolutionBulkAvailability();UpdatePluginDownloadStop();
        try{
            await InstallCurrentVocalDeliveryAsync(CreateVocalDeliveryProgress(cts),cts.Token);
            PluginDownloadProgress.IsIndeterminate=false;PluginDownloadProgress.Value=100;InlineProgressStatus.Text="100%";pluginDownloadCanStop=false;UpdatePluginDownloadStop();await CompleteSharedOperationAsync();
            NeonToast.Show(this,T2("Installation verified","Installazione verificata","Instalación verificada","Installation vérifiée","Installation geprüft"),product:"VOCAL REMOVER X · v"+AvailableVocalVersion,operation:"install");
        }catch(OperationCanceledException){NeonToast.Show(this,T2("Canceled; existing installation preserved.","Annullato; installazione esistente conservata.","Cancelado; instalación conservada.","Annulé ; installation conservée.","Abgebrochen; Installation erhalten."));}
        catch(Exception ex){HubPerformanceTrace.Error("vocal.delivery",ex);SharedOperationError();NeonDialog.Show(this,T2("Installation could not be completed.","Installazione non completata.","Instalación no completada.","Installation non terminée.","Installation nicht abgeschlossen.")+"\n"+ex.Message,"VOCAL REMOVER X",MessageBoxButton.OK,MessageBoxImage.Warning);}
        finally{
            pluginDownloadInProgress=false;pluginDownloadCanStop=false;pluginDownloadUserStopped=false;pluginDownloadCancellation=null;modularTransfer=null;modularTransferPhase=false;
            PluginDownloadProgress.Visibility=Visibility.Collapsed;PluginDownloadProgress.IsIndeterminate=false;UpdatePluginDownloadStop();Refresh();
        }
    }
}
