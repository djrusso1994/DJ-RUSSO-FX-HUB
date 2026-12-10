using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DJRussoFXHub;
public partial class MainWindow{
    private CancellationTokenSource? bulkQueueCancellation;
    private bool bulkSkipRequested;
    private ModularPackageService.Release[] BulkReleases()=>AllModularReleases(evolutionFeed).GroupBy(x=>x.productId,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToArray();
    private ModularPackageService.Release[] BulkTargets(bool remove){
        return BulkReleases().Where(r=>{
            var receipt=ManagedPackageReceipt(r);
            if(remove)return ModularPackageService.ReadReceipt(ManagedPackageFolder(r),r.productId)!=null;
            return receipt==null||Version.Parse(receipt.version)<Version.Parse(r.version);
        }).ToArray();
    }
    private void UpdateEvolutionBulkAvailability(){
        if(!HubBuildIdentity.IsTest)return;
        var available=BulkTargets(false);
        var installed=BulkTargets(true);
        bool localVocal=VocalUiManaged&&!installed.Any(x=>x.productId==VocalPreview.ProductId);
        bool installVocal=HasVocalDelivery&&!available.Any(x=>x.productId==VocalPreview.ProductId)&&(!VocalUiManaged||HasEvolutionUpdate(VocalPreview.ProductId)||VocalPreviewIncomplete);
        ShellInstallButton.IsEnabled=!OperationBusy&&(available.Length>0||installVocal);
        ShellRemoveButton.IsEnabled=!OperationBusy&&(installed.Length>0||localVocal);
        ShellSectionHint.Text=T2("Install available products. Removal deletes verified program files and downloads.","Installa i prodotti disponibili. La rimozione elimina file verificati e download.","Instala productos disponibles. Elimina archivos verificados.","Installez les produits disponibles. Suppression des fichiers vérifiés.","Verfügbare Produkte installieren. Geprüfte Dateien werden entfernt.");
        if(!bulkBusy)ShellSectionStatus.Text=T2("Available","Disponibili","Disponibles","Disponibles","Verfügbar")+": "+(available.Length+(installVocal?1:0))+" · "+T2("Managed","Gestiti","Gestionados","Gérés","Verwaltet")+": "+(installed.Length+(localVocal?1:0));
        ShellInstallButton.ToolTip=ShellRemoveButton.ToolTip=ShellSectionHint.Text;
    }
    private static bool ProcessRunning(string name){var all=Process.GetProcessesByName(name);try{return all.Length>0;}finally{foreach(var p in all)p.Dispose();}}
    private void SelectBulkProduct(string id,string[]? effects){
        var product=plugins.FirstOrDefault(x=>x.id==id||(effects?.Contains(x.id)==true));
        if(product==null)return;
        selectedProductId=product.id;foreach(var card in catalogCards)card.IsSelected=card.Id==selectedProductId;
        ProductDetailsScroll.ScrollToTop();UpdateSelectedProductPanel();FollowActiveCatalogCard(product.id);
    }
    private async void RunEvolutionBulk(bool remove){
        if(!HubBuildIdentity.IsTest||NotifyBusyIfNeeded())return;
        var order=plugins.Select((p,i)=>(p.id,i)).ToDictionary(p=>p.id,p=>p.i,StringComparer.OrdinalIgnoreCase);
        var queue=BulkTargets(remove).OrderBy(r=>FocusIds(r).Where(order.ContainsKey).Select(id=>order[id]).DefaultIfEmpty(int.MaxValue).Min()).ToArray();
        bool localVocal=!queue.Any(r=>r.productId==VocalPreview.ProductId)&&(remove?VocalUiManaged:HasVocalDelivery&&(!VocalUiManaged||HasEvolutionUpdate(VocalPreview.ProductId)||VocalPreviewIncomplete));
        int total=queue.Length+(localVocal?1:0);if(total==0)return;
        if(queue.Any(r=>r.kind=="vst3")&&(ProcessRunning("FL64")||ProcessRunning("FL"))){
            NeonDialog.Show(this,T2("Close FL Studio before modifying VST3s.","Chiudi FL Studio prima di modificare i VST3.","Cierra FL Studio antes de modificar VST3.","Fermez FL Studio avant de modifier les VST3.","FL Studio vor VST3-Änderungen schließen."),"Evolution");return;
        }
        var displayNames=queue.Select(r=>OfficialProductName(r.productId)+" · v"+(remove?ManagedPackageReceipt(r)?.version??r.version:r.version)).Concat(localVocal?new[]{"VOCAL REMOVER X · v"+(remove?VocalUiVersion:AvailableVocalVersion)}:Array.Empty<string>()).ToArray();
        if(NeonDialog.Show(this,(remove?T2("Remove verified managed files and downloads? Stable products and personal files are preserved.","Eliminare i file verificati e i download dei prodotti gestiti? Prodotti stabili e file personali conservati.","¿Eliminar archivos verificados y descargas?","Supprimer les fichiers vérifiés et téléchargements ?","Geprüfte Dateien und Downloads entfernen?"):T2("Download and install available modular products? Existing stable files are preserved.","Scaricare e installare i prodotti modulari disponibili? I file stabili restano invariati.","¿Descargar e instalar productos modulares?","Télécharger et installer les produits modulaires ?","Verfügbare modulare Produkte herunterladen und installieren?"))+"\n\n"+T2("Packages: ","Pacchetti: ","Paquetes: ","Paquets : ","Pakete: ")+total,"DJ RUSSO FX HUB",MessageBoxButton.YesNo,remove?MessageBoxImage.Warning:MessageBoxImage.Question,operation:remove?"remove":"install",productNames:displayNames)!=MessageBoxResult.Yes)return;
        var outcomes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);long removedBytes=0;int completed=0;string previous=selectedProductId;
        string success=remove?T2("Removed","Rimosso","Eliminado","Supprimé","Entfernt"):T2("Installed","Installato","Instalado","Installé","Installiert");
        string skipped=T2("Skipped","Saltato","Omitido","Ignoré","Übersprungen"),cancelled=T2("Canceled","Annullato","Cancelado","Annulé","Abgebrochen"),pending=T2("Not processed","Non eseguito","No procesado","Non traité","Nicht ausgeführt");
        BeginBulkFocus(remove,queue,localVocal);
        bulkBusy=true;pluginDownloadInProgress=true;pluginDownloadCanStop=true;pluginDownloadUserStopped=false;
        using var queueCts=new CancellationTokenSource();bulkQueueCancellation=queueCts;pluginDownloadCancellation=queueCts;
        var control=new ModularPackageService.TransferControl();modularTransfer=remove?null:control;modularTransferPhase=false;
        EvolutionBulkProgress.ResetAppearance();EvolutionBulkProgress.Value=0;EvolutionBulkProgress.Visibility=Visibility.Visible;
        PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.Visibility=Visibility.Visible;PluginDownloadProgress.IsIndeterminate=true;
        UpdateEvolutionBulkAvailability();UpdatePluginDownloadStop();
        try{
            foreach(var r in queue){
                queueCts.Token.ThrowIfCancellationRequested();using var cts=CancellationTokenSource.CreateLinkedTokenSource(queueCts.Token);pluginDownloadCancellation=cts;bulkSkipRequested=false;pluginDownloadUserStopped=false;SelectBulkProduct(r.productId,r.effectIds);SetBulkFocus(remove?"remove":ManagedPackageReceipt(r)!=null?"update":"install",FocusIds(r));
                string heading=(completed+1)+"/"+total+" · "+OfficialProductName(r.productId);
                ShellSectionStatus.Text=heading+" · "+FocusVerb(focusMode);InlineProgressStatus.Text=T2("Preparing…","Preparazione…","Preparando…","Préparation…","Vorbereitung…");
                GlobalOperationProgress.ResetAppearance();PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.Value=0;PluginDownloadProgress.IsIndeterminate=true;pluginDownloadCanStop=true;UpdatePluginDownloadStop();
                var progress=new Progress<ModularPackageService.ProgressInfo>(q=>{
                    if(!ReferenceEquals(pluginDownloadCancellation,cts)||pluginDownloadUserStopped||control.IsPaused||q.phase=="repair-result")return;
                    modularTransferPhase=q.phase=="download"||q.phase=="copy";
                    if(q.phase=="commit")pluginDownloadCanStop=false;
                    UpdatePluginDownloadStop();
                    PluginDownloadProgress.IsIndeterminate=q.total<=0;
                    PluginDownloadProgress.Value=Math.Clamp(q.bytes*100d/Math.Max(1,q.total),0,100);
                    string phase=q.phase switch{
                        "download"=>T2("Download","Download","Descarga","Téléchargement","Download"),
                        "verify"=>T2("Verify","Verifica","Verificar","Vérifier","Prüfen"),
                        "extract"=>T2("Extract","Estrazione","Extracción","Extraction","Entpacken"),
                        "reuse"=>T2("Reuse","Riutilizzo","Reutilizar","Réutiliser","Wiederverwenden"),
                        _=>T2("Processing","Elaborazione","Procesando","Traitement","Bearbeitung")};
                    InlineProgressStatus.Text=phase+" · "+q.component+(q.total>0?" · "+PluginDownloadProgress.Value.ToString("F0")+"%":"")+(q.bytesPerSecond>0?" · "+(q.bytesPerSecond/1048576d).ToString("F1")+" MB/s · ~"+TimeSpan.FromSeconds(Math.Clamp((q.total-q.bytes)/q.bytesPerSecond,0,172800)).ToString(@"hh\:mm\:ss"):"")+VerificationDetails(q);
                });
                try{
                    if(r.kind=="vst3"&&(ProcessRunning("FL64")||ProcessRunning("FL")))throw new IOException("FL Studio is running.");
                    if(r.kind=="standalone"&&ProcessRunning(Path.GetFileNameWithoutExtension(r.executable)))throw new IOException("Application is running.");
                    if(remove){
                        var bytesRemoved=await RemoveManagedWithProgressAsync(r.productId,r.kind,cts);
                        removedBytes=checked(removedBytes+bytesRemoved);
                        if(r.productId==VocalPreview.ProductId){VocalPreview.SaveLink(null);vocalPreviewFolder=null;await RefreshVocalUiStateAsync();}
                    }else{
                        string cache=Path.Combine(ModularPackageService.ProductRoot(HubBuildIdentity.SettingsRoot,r.productId),"cache");
                        var hub=typeof(MainWindow).Assembly.GetName().Version??new Version(0,9,0);
                        var manifest=await Task.Run(()=>ModularPackageService.FetchManifestAsync(r,cache,progress,cts.Token,control));
                        string installed=await Task.Run(()=>ModularPackageService.InstallAsync(manifest,r.productId,r.version,r.executable,hub,HubBuildIdentity.SettingsRoot,r,null,progress,cts.Token,control));
                        await Task.Run(()=>ModularPackageService.VerifyExecutable(installed,r.productId,r.executable));
                        if(r.productId==VocalPreview.ProductId){VocalPreview.SaveLink(installed);vocalPreviewFolder=installed;await RefreshVocalUiStateAsync();}
                    }
                    pluginDownloadCanStop=false;UpdatePluginDownloadStop();await CompleteSharedOperationAsync();outcomes[r.productId]=success;
                }catch(OperationCanceledException){outcomes[r.productId]=bulkSkipRequested&&!queueCts.IsCancellationRequested?skipped:cancelled;if(queueCts.IsCancellationRequested)throw;}catch(Exception ex){HubPerformanceTrace.Error("bulk.modular",ex);SharedOperationError();outcomes[r.productId]=T2("Failed","Errore","Error","Échec","Fehler")+" — "+ex.Message;}
                FinishBulkFocus(outcomes.TryGetValue(r.productId,out var outcome)&&outcome==success?"ok":outcome==skipped?"skip":"error");
                completed++;EvolutionBulkProgress.Value=100d*completed/total;
            }
            if(localVocal){
                queueCts.Token.ThrowIfCancellationRequested();using var cts=CancellationTokenSource.CreateLinkedTokenSource(queueCts.Token);pluginDownloadCancellation=cts;bulkSkipRequested=false;pluginDownloadUserStopped=false;SelectBulkProduct(VocalPreview.ProductId,null);SetBulkFocus(remove?"remove":VocalUiManaged?"update":"install",new[]{VocalPreview.ProductId});
                ShellSectionStatus.Text=(completed+1)+"/"+total+" · VOCAL REMOVER X · "+FocusVerb(focusMode);InlineProgressStatus.Text=T2("Preparing…","Preparazione…","Preparando…","Préparation…","Vorbereitung…");
                GlobalOperationProgress.ResetAppearance();PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.Value=0;PluginDownloadProgress.IsIndeterminate=true;pluginDownloadCanStop=true;modularTransfer=null;modularTransferPhase=false;UpdatePluginDownloadStop();
                try{
                    if(VocalProcessRunning())throw new IOException("Vocal Remover X is running.");
                    if(remove){
                        var bytesRemoved=await RemoveManagedWithProgressAsync(VocalPreview.ProductId,"standalone",cts);removedBytes=checked(removedBytes+bytesRemoved);
                        VocalPreview.SaveLink(null);vocalPreviewFolder=null;await RefreshVocalUiStateAsync();
                    }else{
                        await InstallCurrentVocalDeliveryAsync(CreateVocalDeliveryProgress(cts),cts.Token);
                    }
                    pluginDownloadCanStop=false;UpdatePluginDownloadStop();await CompleteSharedOperationAsync();outcomes[VocalPreview.ProductId]=success;
                }catch(OperationCanceledException){outcomes[VocalPreview.ProductId]=bulkSkipRequested&&!queueCts.IsCancellationRequested?skipped:cancelled;if(queueCts.IsCancellationRequested)throw;}catch(Exception ex){HubPerformanceTrace.Error("bulk.vocal",ex);SharedOperationError();outcomes[VocalPreview.ProductId]=T2("Failed","Errore","Error","Échec","Fehler")+" — "+ex.Message;}
                FinishBulkFocus(outcomes.TryGetValue(VocalPreview.ProductId,out var vocalOutcome)&&vocalOutcome==success?"ok":vocalOutcome==skipped?"skip":"error");
                completed++;EvolutionBulkProgress.Value=100d*completed/total;
            }
        }catch(OperationCanceledException){}
        finally{
            bulkQueueCancellation=null;bulkSkipRequested=false;bulkBusy=false;pluginDownloadInProgress=false;pluginDownloadCanStop=false;pluginDownloadUserStopped=false;pluginDownloadCancellation=null;modularTransfer=null;modularTransferPhase=false;
            EvolutionBulkProgress.Visibility=Visibility.Collapsed;PluginDownloadProgress.Visibility=Visibility.Collapsed;PluginDownloadProgress.IsIndeterminate=false;
            selectedProductId=previous;UpdatePluginDownloadStop();Refresh();
        }
        var ids=queue.Select(r=>r.productId).Concat(localVocal?new[]{VocalPreview.ProductId}:Array.Empty<string>()).ToArray();
        var rows=ids.Select(id=>OfficialProductName(id)+": "+(outcomes.TryGetValue(id,out var status)?status:pending)).ToArray();
        bool allOk=ids.All(id=>outcomes.TryGetValue(id,out var result)&&result==success);
        if(rows.Length>0)NeonDialog.Show(this,string.Join("\n",rows)+(remove?"\n"+T2("Verified files removed","File verificati rimossi","Archivos verificados eliminados","Fichiers vérifiés supprimés","Geprüfte Dateien entfernt")+" · "+(removedBytes/1073741824d).ToString("F2")+" GB":""),"DJ RUSSO FX HUB",MessageBoxButton.OK,allOk?MessageBoxImage.Information:MessageBoxImage.Warning,operation:remove?"remove":"install",successfulStatuses:new[]{success},neutralStatuses:new[]{skipped,pending},warningStatuses:new[]{cancelled});
    }
}
