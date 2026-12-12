using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private ModularPackageService.Release? GenericRelease(string id)
        =>HubBuildIdentity.IsTest&&id!=VocalPreview.ProductId?ModularReleaseFor(id):null;

    private string ManagedPackageFolder(ModularPackageService.Release r)
        =>ModularPackageService.InstalledFolder(HubBuildIdentity.SettingsRoot,r.productId,r.kind);
    private ModularPackageService.Receipt? ManagedPackageReceipt(ModularPackageService.Release r)
    {
        var folder=ManagedPackageFolder(r);
        var receipt=ModularPackageService.ReadReceipt(folder,r.productId);
        return receipt!=null&&receipt.executable==r.executable&&File.Exists(Path.Combine(folder,r.executable))?receipt:null;
    }
    private bool GenericDetected(string id)=>GenericRelease(id) is { } r&&ManagedPackageReceipt(r)!=null;
    private string? GenericInstalledVersion(string id)=>GenericRelease(id) is { } r?ManagedPackageReceipt(r)?.version:null;
    private string? GenericInstalledPath(string id)=>GenericRelease(id) is { } r&&ManagedPackageReceipt(r)!=null?Path.Combine(ManagedPackageFolder(r),r.executable):null;
    private bool GenericVerified(string id){
        try{
            var r=GenericRelease(id);if(r==null||ManagedPackageReceipt(r)==null)return false;
            ModularPackageService.VerifyExecutable(ManagedPackageFolder(r),r.productId,r.executable);return true;
        }catch{return false;}
    }
    private void ApplyGenericPanel(ModularPackageService.Release r,bool legacyPresent)
    {
        var receipt=ManagedPackageReceipt(r);
        bool has=receipt!=null;
        bool newer=has&&Version.TryParse(r.version,out var remote)&&Version.TryParse(receipt!.version,out var local)&&remote>local;
        bool older=has&&Version.TryParse(r.version,out var available)&&Version.TryParse(receipt!.version,out var installed)&&available<installed;
        ProductPanelVersion.Text=has?"v"+receipt!.version+(newer?" → v"+r.version:""):"v"+r.version;
        ProductGuideButton.Visibility=Visibility.Visible;
        PluginDownloadButton.Visibility=Visibility.Collapsed;
        PluginUpdatesButton.Visibility=Visibility.Visible;PluginUpdatesButton.IsEnabled=!OperationBusy;
        MeterPanelInstallButton.Visibility=Visibility.Visible;MeterPanelInstallButton.IsEnabled=!OperationBusy&&!older;
        MeterPanelInstallButton.Content=newer?T2("UPDATE","AGGIORNA","ACTUALIZAR","METTRE À JOUR","AKTUALISIEREN"):has?T2("REPAIR","RIPARA","REPARAR","RÉPARER","REPARIEREN"):T2("DOWNLOAD / INSTALL","SCARICA / INSTALLA","DESCARGAR / INSTALAR","TÉLÉCHARGER / INSTALLER","LADEN / INSTALLIEREN");
        ApplyExtraActionIcon(MeterPanelInstallButton,"M10,2 V13 M5,8 L10,13 L15,8 M3,13 V18 H17 V13");
        MeterPanelRemoveButton.Visibility=Visibility.Visible;MeterPanelRemoveButton.IsEnabled=has&&!OperationBusy;
        MeterPanelRemoveButton.Content=T2("UNINSTALL","DISINSTALLA","DESINSTALAR","DÉSINSTALLER","DEINSTALLIEREN");
        ApplyExtraActionIcon(MeterPanelRemoveButton,"M4,5 H16 M7,5 V2 H13 V5 M6,5 L7,18 H13 L14,5");
        MeterPanelLaunchButton.Visibility=r.kind=="standalone"?Visibility.Visible:Visibility.Collapsed;
        MeterPanelLaunchButton.IsEnabled=has&&!OperationBusy;
        MeterPanelLaunchButton.Content=T2("LAUNCH","AVVIA","INICIAR","LANCER","STARTEN");ApplyExtraActionIcon(MeterPanelLaunchButton,"M5,3 L17,10 L5,17 Z");
        MeterPanelState.Text=has?T2("Managed installation","Installazione gestita","Instalación gestionada","Installation gérée","Verwaltete Installation"):
            legacyPresent?T2("Existing stable installation preserved","Installazione stabile esistente preservata","Instalación estable existente conservada","Installation stable existante préservée","Vorhandene stabile Installation bleibt erhalten"):
            T2("Not installed","Non installato","No instalado","Non installé","Nicht installiert");
        if(r.kind=="vst3")MeterPanelState.Text+="\n"+T2("FL Studio scan folder: ","Cartella di scansione FL Studio: ","Carpeta de escaneo FL Studio: ","Dossier de scan FL Studio : ","FL-Studio-Scanordner: ")+ModularPackageService.VstTestRoot(HubBuildIdentity.SettingsRoot);
        RefreshProductFolder();UpdatePluginDownloadStop();
    }

    private async void InstallGenericPackage(ModularPackageService.Release release)
    {
        if(OperationBusy||!HubBuildIdentity.IsTest)return;
        var folder=ManagedPackageFolder(release);
        if(release.kind=="vst3"){
            var daws=Process.GetProcessesByName("FL64");var daws32=Process.GetProcessesByName("FL");
            try{if(daws.Length+daws32.Length>0){NeonDialog.Show(this,T2("Close FL Studio before installing or updating a VST3.","Chiudi FL Studio prima di installare o aggiornare un VST3.","Cierra FL Studio antes de instalar o actualizar un VST3.","Fermez FL Studio avant d’installer ou de mettre à jour un VST3.","FL Studio vor Installation oder Update schließen."),"Evolution");return;}}
            finally{foreach(var p in daws)p.Dispose();foreach(var p in daws32)p.Dispose();}
        }else{
            var running=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(release.executable));
            try{if(running.Length>0){NeonDialog.Show(this,T2("Close the application first.","Chiudi prima il programma.","Cierra primero el programa.","Fermez d’abord l’application.","Zuerst die Anwendung schließen."),"Evolution");return;}}
            finally{foreach(var p in running)p.Dispose();}
        }
        var previous=ManagedPackageReceipt(release);
        if(previous!=null&&Version.Parse(previous.version)>Version.Parse(release.version))return;
        if(NeonDialog.Show(this,T2("Install or update the verified package in the managed folder? Stable files are not changed.","Installare o aggiornare il pacchetto verificato nella cartella gestita? I file stabili non verranno modificati.","¿Instalar o actualizar el paquete verificado en la carpeta gestionada? No se cambian archivos estables.","Installer ou mettre à jour le paquet vérifié dans le dossier géré ? Les fichiers stables sont préservés.","Geprüftes Paket im verwalteten Ordner installieren oder aktualisieren? Stabile Dateien bleiben unverändert.")+"\n\n"+OfficialProductName(release.productId)+" · v"+release.version+"\n"+folder,OfficialProductName(release.productId),MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install",productVersion:release.version)!=MessageBoxResult.Yes)return;
        StartOperationFocus(previous==null?"install":previous.version==release.version?"repair":"update",release.productId);
        pluginDownloadInProgress=true;pluginDownloadCanStop=true;pluginDownloadUserStopped=false;
        using var cancellation=new CancellationTokenSource();pluginDownloadCancellation=cancellation;
        var transfer=new ModularPackageService.TransferControl();modularTransfer=transfer;modularTransferPhase=true;
        PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.Value=0;PluginDownloadProgress.IsIndeterminate=true;PluginDownloadProgress.Visibility=Visibility.Visible;
        InlineProgressStatus.Text=T2("Preparing packages…","Preparazione pacchetti…","Preparando paquetes…","Préparation des paquets…","Pakete vorbereiten…");
        UpdateSelectedProductPanel();
        var progress=new Progress<ModularPackageService.ProgressInfo>(p=>{
            if(!ReferenceEquals(pluginDownloadCancellation,cancellation)||pluginDownloadUserStopped||transfer.IsPaused||p.phase=="repair-result")return;
            ObserveOperationPhase(p);
            bool downloading=p.phase=="download"||p.phase=="copy";
            if(modularTransferPhase!=downloading){modularTransferPhase=downloading;UpdatePluginDownloadStop();}
            if(p.phase=="commit"){pluginDownloadCanStop=false;UpdatePluginDownloadStop();}
            PluginDownloadProgress.IsIndeterminate=p.total<=0;PluginDownloadProgress.Value=Math.Clamp(p.bytes*100d/Math.Max(1,p.total),0,100);
            string phase=p.phase switch{
              "verify"=>T2("Verifying files","Verifica file","Verificando archivos","Vérification des fichiers","Dateien prüfen"),
              "inventory"=>T2("Reading inventory","Lettura inventario","Leyendo inventario","Lecture de l’inventaire","Inventar lesen"),
              "download"=>T2("Download","Download","Descarga","Téléchargement","Download"),
              "extract"=>T2("Extract and verify","Estrazione e verifica","Extracción y verificación","Extraction et vérification","Entpacken und prüfen"),
              "reuse"=>T2("Reuse verified files","Riutilizzo file verificati","Reutilizar archivos verificados","Réutiliser les fichiers vérifiés","Geprüfte Dateien wiederverwenden"),
              _=>T2("Installing","Installazione","Instalación","Installation","Installation")};
            string eta=TransferDetail(p);
            InlineProgressStatus.Text=phase+" · "+LocalizedComponent(p.component)+(p.total>0?" · "+PluginDownloadProgress.Value.ToString("F0")+"%":"")+eta+VerificationDetails(p);
        });
        try{
            var cache=Path.Combine(ModularPackageService.ProductRoot(HubBuildIdentity.SettingsRoot,release.productId),"cache");
            byte[] manifest=await Task.Run(()=>ModularPackageService.FetchManifestAsync(release,cache,progress,cancellation.Token,transfer));
            var hub=typeof(MainWindow).Assembly.GetName().Version??new Version(0,8,56);
            string installed=await Task.Run(()=>ModularPackageService.InstallAsync(manifest,release.productId,release.version,release.executable,hub,HubBuildIdentity.SettingsRoot,release,null,progress,cancellation.Token,transfer));
            await Task.Run(()=>ModularPackageService.VerifyExecutable(installed,release.productId,release.executable));
            lastDownloadedFolder=installed;pluginDownloadCanStop=false;UpdatePluginDownloadStop();PluginDownloadProgress.Value=100;InlineProgressStatus.Text="100%";await CompleteSharedOperationAsync();
            NeonToast.Show(this,previous!=null&&previous.version!=release.version?T2("Update verified","Aggiornamento verificato","Actualización verificada","Mise à jour vérifiée","Update geprüft"):previous!=null?T2("Repair verified","Riparazione verificata","Reparación verificada","Réparation vérifiée","Reparatur geprüft"):T2("Installation verified","Installazione verificata","Instalación verificada","Installation vérifiée","Installation geprüft"),product:OfficialProductName(release.productId)+" · v"+release.version,operation:previous!=null&&previous.version!=release.version?"update":"install");
        }catch(OperationCanceledException){NeonToast.Show(this,T2("Canceled; previous installation preserved.","Annullato; installazione precedente conservata.","Cancelado; instalación anterior conservada.","Annulé ; installation précédente conservée.","Abgebrochen; vorherige Installation bleibt erhalten."));}
        catch(Exception ex){HubPerformanceTrace.Error("modular.install",ex);SharedOperationError();NeonDialog.Show(this,ex.Message,OfficialProductName(release.productId),MessageBoxButton.OK,MessageBoxImage.Warning);}
        finally{
            pluginDownloadInProgress=false;pluginDownloadCanStop=false;pluginDownloadUserStopped=false;pluginDownloadCancellation=null;modularTransfer=null;modularTransferPhase=false;
            PluginDownloadProgress.IsIndeterminate=false;PluginDownloadProgress.Visibility=Visibility.Collapsed;UpdatePluginDownloadStop();Refresh();
        }
    }

    private async void RemoveGenericPackage(ModularPackageService.Release r)
    {
        if(OperationBusy||ManagedPackageReceipt(r)==null)return;
        if((r.kind=="vst3"&&(ProcessRunning("FL64")||ProcessRunning("FL")))||(r.kind=="standalone"&&ProcessRunning(Path.GetFileNameWithoutExtension(r.executable)))){NeonDialog.Show(this,T2("Close the application first.","Chiudi prima il programma.","Cierra el programa.","Fermez le programme.","Programm zuerst schließen."),OfficialProductName(r.productId));return;}
        if(NeonDialog.Show(this,T2("Remove verified package files and downloads? Personal and modified files are preserved.","Rimuovere i file verificati e i download? I file personali e modificati saranno conservati.","¿Eliminar archivos verificados y descargas?","Supprimer les fichiers vérifiés et téléchargements ?","Geprüfte Dateien und Downloads entfernen?"),OfficialProductName(r.productId),MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove",productVersion:ManagedPackageReceipt(r)?.version)!=MessageBoxResult.Yes)return;
        StartOperationFocus("remove",r.productId);using var removalCts=new CancellationTokenSource();pluginDownloadCancellation=removalCts;pluginDownloadUserStopped=false;
        pluginDownloadInProgress=true;pluginDownloadCanStop=true;PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.IsIndeterminate=true;PluginDownloadProgress.Visibility=Visibility.Visible;InlineProgressStatus.Text=T2("Removing verified files…","Rimozione file verificati…","Eliminando archivos…","Suppression des fichiers…","Dateien werden entfernt…");UpdateSelectedProductPanel();
        try{var bytes=await RemoveManagedWithProgressAsync(r.productId,r.kind,removalCts);await CompleteSharedOperationAsync();NeonToast.Show(this,T2("Removed · freed ","Rimosso · liberati ","Eliminado · liberados ","Supprimé · libérés ","Entfernt · freigegeben ")+(bytes/1048576d).ToString("F1")+" MB",product:OfficialProductName(r.productId),operation:"remove");}
        catch(OperationCanceledException){NeonToast.Show(this,T2("Removal canceled before file changes.","Rimozione annullata prima delle modifiche.","Eliminación cancelada antes de cambios.","Suppression annulée avant modification.","Entfernung vor Änderungen abgebrochen."));}
        catch(Exception ex){NeonDialog.Show(this,ex.Message,OfficialProductName(r.productId),MessageBoxButton.OK,MessageBoxImage.Warning);}
        finally{pluginDownloadInProgress=false;pluginDownloadCanStop=false;pluginDownloadUserStopped=false;pluginDownloadCancellation=null;PluginDownloadProgress.Visibility=Visibility.Collapsed;PluginDownloadProgress.IsIndeterminate=false;UpdatePluginDownloadStop();Refresh();}
    }
    private async void LaunchGenericPackage(ModularPackageService.Release r)
    {
        if(OperationBusy||r.kind!="standalone"||ManagedPackageReceipt(r)==null)return;
        pluginCheckBusy=true;UpdateSelectedProductPanel();
        try{
            var folder=ManagedPackageFolder(r);await Task.Run(()=>ModularPackageService.VerifyExecutable(folder,r.productId,r.executable));
            Process.Start(new ProcessStartInfo(Path.Combine(folder,r.executable)){WorkingDirectory=folder,UseShellExecute=true});
        }catch(Exception ex){NeonDialog.Show(this,ex.Message,"Evolution",MessageBoxButton.OK,MessageBoxImage.Warning);}
        finally{pluginCheckBusy=false;Refresh();}
    }

    private async Task CheckEvolutionPluginUpdatesAsync()
    {
        if(OperationBusy)return;
        string requestedId=selectedProductId;
        pluginCheckBusy=true;PluginUpdatesButton.IsEnabled=false;
        PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.IsIndeterminate=true;PluginDownloadProgress.Visibility=Visibility.Visible;
        InlineProgressStatus.Text=T2("Checking selected product…","Controllo prodotto selezionato…","Comprobando producto…","Vérification du produit…","Produkt wird geprüft…");
        bool online=false;
        try{online=await RefreshEvolutionFeedAsync();}
        finally{pluginCheckBusy=false;PluginDownloadProgress.IsIndeterminate=false;PluginDownloadProgress.Visibility=Visibility.Collapsed;UpdateSelectedProductPanel();}
        if(!online&&!VocalUiManaged){
            NeonDialog.Show(this,T2("Online check failed. Cached catalog preserved; current availability could not be verified.","Controllo online non riuscito. Catalogo locale conservato; disponibilità attuale non verificata.","No se pudo verificar en línea. Se conserva el catálogo local.","Vérification en ligne impossible. Catalogue local conservé.","Online-Prüfung fehlgeschlagen. Lokaler Katalog bleibt erhalten."),"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Warning);return;
        }
        var available=AllModularReleases(evolutionFeed).Where(r=>r.productId==requestedId||r.effectIds?.Contains(requestedId)==true).ToArray();
        var updates=available.Where(r=>HasEvolutionUpdate(r.productId)).ToArray();
        bool extraVocal=requestedId==VocalPreview.ProductId&&HasVocalDelivery&&!available.Any(r=>r.productId==VocalPreview.ProductId);
        int updateCount=updates.Length+(extraVocal&&HasEvolutionUpdate(VocalPreview.ProductId)?1:0);
        var installed=available.Count(r=>KnownInstalledVersion(r.productId)!=null)+(extraVocal&&VocalUiManaged?1:0);
        var body=new StackPanel();
        var dialog=ExtrasWindow(T2("Product updates","Aggiornamenti prodotto","Actualizaciones del producto","Mises à jour du produit","Produkt-Updates")+" · "+OfficialProductName(requestedId),body);
        body.Children.Add(ExtraText(online?T2("Catalog checked successfully","Catalogo verificato","Catálogo verificado","Catalogue vérifié","Katalog geprüft"):T2("Offline — cached catalog; local repair available","Offline — catalogo in cache; riparazione locale disponibile","Sin conexión — catálogo en caché","Hors ligne — catalogue en cache","Offline — lokaler Katalog"),true));
        body.Children.Add(ExtraText(T2("Installed packages detected: ","Pacchetti installati rilevati: ","Paquetes instalados detectados: ","Paquets installés détectés : ","Installierte Pakete erkannt: ")+installed+" / "+(available.Length+(extraVocal?1:0))));
        body.Children.Add(ExtraText(updateCount==0?(installed==0?T2("No recognized installations in the online catalog.","Nessuna installazione riconosciuta nel catalogo online.","No hay instalaciones reconocidas.","Aucune installation reconnue.","Keine erkannten Installationen."):T2("All recognized installed packages are up to date.","Tutti i pacchetti installati riconosciuti sono aggiornati.","Todos los paquetes reconocidos están actualizados.","Tous les paquets reconnus sont à jour.","Alle erkannten Pakete sind aktuell.")):T2("Updates available: ","Aggiornamenti disponibili: ","Actualizaciones disponibles: ","Mises à jour disponibles : ","Updates verfügbar: ")+updateCount,true));
        foreach(var release in updates){
            var product=plugins.FirstOrDefault(p=>p.id==release.productId||release.effectIds?.Contains(p.id)==true);
            if(product==null)continue;
            var card=new StackPanel();card.Children.Add(ExtraText(NoteProductName(requestedId)+" · v"+KnownInstalledVersion(release.productId)+" → v"+release.version,true));
            if(ReleaseNotesFor(release.productId).Any())card.Children.Add(MakeReleaseNotesButton(release.productId,dialog));
            card.Children.Add(ExtraAction(T2("Open product","Apri prodotto","Abrir producto","Ouvrir le produit","Produkt öffnen"),"M5,3 L13,10 L5,17",(_,_)=>{dialog.Close();NavigateToCatalogProduct(product.id);}));
            body.Children.Add(ExtraCard(card));
        }
        if(requestedId==VocalPreview.ProductId&&(VocalUiManaged||extraVocal)){
            var localCard=new StackPanel();
            localCard.Children.Add(ExtraText("VOCAL REMOVER X · v"+(VocalUiManaged?VocalUiVersion:AvailableVocalVersion)+(HasEvolutionUpdate(VocalPreview.ProductId)?" → v"+AvailableVocalVersion:""),true));
            localCard.Children.Add(ExtraText(VocalPreviewBadgeTip));
            if(VocalDownloadAvailable||VocalUiOwnerRepair)localCard.Children.Add(ExtraAction(HasEvolutionUpdate(VocalPreview.ProductId)?T2("Update","Aggiorna","Actualizar","Mettre à jour","Aktualisieren"):VocalUiManaged?T2("Repair","Ripara","Reparar","Réparer","Reparieren"):T2("Download","Scarica","Descargar","Télécharger","Herunterladen"),"M5,3 L13,10 L5,17",(_,_)=>{dialog.Close();selectedProductId=VocalPreview.ProductId;foreach(var item in catalogCards)item.IsSelected=item.Id==selectedProductId;UpdateSelectedProductPanel();InstallVocalPackages(false);}));
            body.Children.Add(ExtraCard(localCard));
        }
        body.Children.Add(ExtraText(T2("Managed installations are separate; existing installations remain unchanged.","Le installazioni gestite sono separate; le installazioni esistenti restano invariate.","Las instalaciones gestionadas están separadas.","Les installations gérées sont séparées.","Verwaltete Installationen sind getrennt.")));
        GlassModal.ShowDialog(dialog);
    }
}
