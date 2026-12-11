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
        ObserveOperationPhase(q);
        if(q.phase=="commit")pluginDownloadCanStop=false;
        UpdatePluginDownloadStop();
        PluginDownloadProgress.IsIndeterminate=q.total<=0;
        PluginDownloadProgress.Value=Math.Clamp(q.bytes*100d/Math.Max(1,q.total),0,100);
        string phase=q.phase switch{
            "retry"=>T2("Retrying secure download","Nuovo tentativo di download sicuro","Reintentando descarga segura","Nouvelle tentative sécurisée","Sicherer Download wird wiederholt"),
            "download"=>T2("Download","Download","Descarga","Téléchargement","Download"),
            "verify"=>T2("Verification","Verifica","Verificación","Vérification","Prüfung"),
            "extract"=>T2("Installation","Installazione","Instalación","Installation","Installation"),
            "reuse"=>T2("Verified cache","Cache verificata","Caché verificada","Cache vérifié","Geprüfter Cache"),
            _=>T2("Processing","Elaborazione","Procesando","Traitement","Bearbeitung")};
        var speed=TransferDetail(q);
        InlineProgressStatus.Text=phase+" · "+LocalizedComponent(q.component)+(q.total>0?" · "+PluginDownloadProgress.Value.ToString("F0")+"%":"")+speed+VerificationDetails(q);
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
    private string VocalInstallError(Exception ex){
        string message=ex.ToString();
        string detail=message.Contains("TLS_CERTIFICATE",StringComparison.OrdinalIgnoreCase)||message.Contains("CERTIFICATE_VERIFY_FAILED",StringComparison.OrdinalIgnoreCase)
            ?T2("The download server certificate could not be verified. Secure retries failed. Check the Windows trust store or network proxy, then repair.","Impossibile verificare il certificato del server. I tentativi sicuri non sono riusciti. Verifica i certificati Windows o il proxy di rete, poi ripara.","No se pudo verificar el certificado del servidor. Fallaron los reintentos seguros. Comprueba los certificados de Windows o el proxy y repara.","Le certificat du serveur n’a pas pu être vérifié. Les tentatives sécurisées ont échoué. Vérifiez les certificats Windows ou le proxy, puis réparez.","Serverzertifikat konnte nicht geprüft werden. Sichere Wiederholungen fehlgeschlagen. Windows-Zertifikate oder Proxy prüfen, dann reparieren.")
            :message.Contains("DOWNLOAD_FAILED",StringComparison.OrdinalIgnoreCase)
            ?T2("Component download failed after automatic retries. Repair reuses verified downloads.","Download del componente non riuscito dopo i tentativi automatici. Ripara riutilizza i file verificati.","Falló la descarga tras los reintentos automáticos. Reparar reutiliza las descargas verificadas.","Échec du téléchargement après les nouvelles tentatives. Réparer réutilise les fichiers vérifiés.","Komponentendownload nach Wiederholungen fehlgeschlagen. Reparatur nutzt geprüfte Downloads erneut.")
            :message.Contains("VOCAL_RUNTIME_FAILED",StringComparison.OrdinalIgnoreCase)
            ?T2("Runtime installation failed. See the local diagnostic log.","Installazione del runtime non riuscita. Consulta il log diagnostico locale.","Falló la instalación del entorno. Consulta el registro local.","Échec de l’installation du runtime. Consultez le journal local.","Laufzeitinstallation fehlgeschlagen. Lokales Diagnoseprotokoll prüfen.")
            :string.Join(" ",ex.Message.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries));
        return detail;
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
        catch(Exception ex){HubPerformanceTrace.Error("vocal.delivery",ex);SharedOperationError();NeonDialog.Show(this,T2("Installation could not be completed.","Installazione non completata.","Instalación no completada.","Installation non terminée.","Installation nicht abgeschlossen.")+"\n"+VocalInstallError(ex),"VOCAL REMOVER X",MessageBoxButton.OK,MessageBoxImage.Warning);}
        finally{
            pluginDownloadInProgress=false;pluginDownloadCanStop=false;pluginDownloadUserStopped=false;pluginDownloadCancellation=null;modularTransfer=null;modularTransferPhase=false;
            PluginDownloadProgress.Visibility=Visibility.Collapsed;PluginDownloadProgress.IsIndeterminate=false;UpdatePluginDownloadStop();Refresh();
        }
    }
}
