using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DJRussoFXHub;
public partial class MainWindow{
    private string focusMode="";
    private readonly Dictionary<string,int> focusQueue=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,string> focusDone=new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> focusActive=new(StringComparer.OrdinalIgnoreCase);
    private int focusBulkTotal;
    private bool removalCommitActive;
    private string FocusVerb(string mode)=>mode switch{
        "remove"=>T2("Uninstalling","Disinstallazione","Desinstalación","Désinstallation","Deinstallation"),
        "update"=>T2("Updating","Aggiornamento","Actualización","Mise à jour","Aktualisierung"),
        "download"=>T2("Downloading","Download","Descargando","Téléchargement","Download"),
        "repair"=>T2("Repairing","Riparazione","Reparación","Réparation","Reparatur"),
        _=>T2("Installing","Installazione","Instalación","Installation","Installation")};
    private void StartOperationFocus(string mode,string id){
        BeginTimingProduct(mode,id);focusMode=mode;focusQueue.Clear();focusDone.Clear();focusActive.Clear();focusActive.Add(id);focusBulkTotal=0;
    }
    private void BeginBulkFocus(bool remove,ModularPackageService.Release[] queue,bool vocal){
        StartOperationFocus(remove?"remove":"install","");
        focusBulkTotal=queue.Length+(vocal?1:0);
        BeginTimingQueue(remove,queue,vocal);
        for(int i=0;i<queue.Length;i++)foreach(var id in FocusIds(queue[i]))focusQueue[id]=i+1;
        if(vocal)focusQueue[VocalPreview.ProductId]=focusBulkTotal;
    }
    private static IEnumerable<string> FocusIds(ModularPackageService.Release r)=>new[]{r.productId}.Concat(r.effectIds??Array.Empty<string>());
    private void SetBulkFocus(string mode,IEnumerable<string> ids){
        var list=ids.ToArray();BeginTimingProduct(mode,list.FirstOrDefault()??"");focusMode=mode;focusActive.Clear();foreach(var id in list)focusActive.Add(id);SyncOperationFocus();
    }
    private void FinishBulkFocus(string status){
        FinishTimingProduct();foreach(var id in focusActive)focusDone[id]=status;
        focusActive.Clear();SyncOperationFocus();
    }
    private void SyncOperationFocus(){
        if(!polishReady)return;
        bool active=pluginDownloadInProgress&&(PluginDownloadProgress.Visibility==Visibility.Visible||EvolutionBulkProgress.Visibility==Visibility.Visible);
        if(!active){
            foreach(var c in catalogCards)c.SetOperation("","",0,false);
            if(!pluginDownloadInProgress){focusMode="";focusQueue.Clear();focusDone.Clear();focusActive.Clear();focusBulkTotal=0;}
            return;
        }
        if(string.IsNullOrEmpty(focusMode))return;
        foreach(var c in catalogCards){
            if(focusDone.TryGetValue(c.Id,out var done)){c.SetOperation(done=="ok"?"done":"warning",done=="ok"?T2("Completed","Completato","Completado","Terminé","Abgeschlossen"):done=="skip"?T2("Skipped","Saltato","Omitido","Ignoré","Übersprungen"):T2("Not completed","Non completato","No completado","Non terminé","Nicht abgeschlossen"),0,false);continue;}
            if(focusActive.Contains(c.Id)){
                var label=FocusVerb(focusMode)+(PluginDownloadProgress.IsIndeterminate?"":" · "+PluginDownloadProgress.Value.ToString("F0")+"%");
                c.SetOperation(focusMode=="remove"?"remove":"active",label,PluginDownloadProgress.Value,PluginDownloadProgress.IsIndeterminate);
            }else if(focusQueue.TryGetValue(c.Id,out var index))c.SetOperation("queued",T2("Queued","In coda","En cola","En attente","Warteschlange")+" · "+index+"/"+focusBulkTotal,0,false);
            else c.SetOperation("quiet","",0,false);
        }
    }
    private async Task<long> RemoveManagedWithProgressAsync(string id,string kind,CancellationTokenSource cts){
        removalCommitActive=false;pluginDownloadCanStop=true;UpdatePluginDownloadStop();
        // Synchronous dispatch only at the irreversible boundary. Progress reports are throttled by the worker.
        var progress=new Progress<ModularPackageService.RemovalProgress>(p=>{
            if(!ReferenceEquals(pluginDownloadCancellation,cts))return;
            ObserveRemovalPhase(p);
            var phase=p.phase=="inventory"?T2("Reading inventory","Lettura inventario","Leyendo inventario","Lecture de l’inventaire","Inventar lesen"):p.phase=="cleanup"?T2("Cleaning folders","Pulizia cartelle","Limpiando carpetas","Nettoyage des dossiers","Ordner bereinigen"):T2("Verifying and removing","Verifica e rimozione","Verificación y eliminación","Vérification et suppression","Prüfen und entfernen");
            PluginDownloadProgress.IsIndeterminate=p.total<=0||p.phase=="cleanup";
            PluginDownloadProgress.Value=p.phase=="complete"?100:p.total>0?Math.Clamp(p.done*100d/p.total,0,99):0;
            string eta=p.done>0&&p.total>p.done? " · ~"+TimeSpan.FromSeconds(Math.Clamp(p.elapsed*(p.total-p.done)/p.done,0,172800)).ToString(@"hh\:mm\:ss"):"";
            InlineProgressStatus.Text=(p.phase=="complete"?T2("Removal completed","Rimozione completata","Eliminación completada","Suppression terminée","Entfernung abgeschlossen"):phase)+(string.IsNullOrEmpty(p.component)?"":" · "+p.component)+(p.total>0?" · "+p.done+"/"+p.total+" · "+PluginDownloadProgress.Value.ToString("F0")+"%":"")+"\n"+T2("Freed","Liberati","Liberados","Libérés","Freigegeben")+" "+(p.freed/1048576d).ToString("F1")+" MB · "+(p.read/1048576d/Math.Max(.1,p.elapsed)).ToString("F1")+" MB/s";
            if(bulkQueueCancellation?.IsCancellationRequested==true&&removalCommitActive)InlineProgressStatus.Text+=" · "+T2("Stopping after this product","Arresto dopo questo prodotto","Detener tras este producto","Arrêt après ce produit","Stopp nach diesem Produkt");
        });
        try{
            return await Task.Run(()=>ModularPackageService.RemoveManagedPayload(HubBuildIdentity.SettingsRoot,id,kind,progress,cts.Token,()=>Dispatcher.Invoke(()=>{
                cts.Token.ThrowIfCancellationRequested();removalCommitActive=true;pluginDownloadCanStop=false;UpdatePluginDownloadStop();
            })));
        }finally{removalCommitActive=false;pluginDownloadCanStop=false;UpdatePluginDownloadStop();}
    }
}
