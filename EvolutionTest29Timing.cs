using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;

namespace DJRussoFXHub;
public partial class MainWindow{
    private DispatcherTimer? timingTimer;
    private readonly Stopwatch operationClock=new(),productClock=new(),phaseClock=new();
    private readonly Dictionary<string,double> timingHistory=new(StringComparer.Ordinal);
    private readonly List<string> timingQueue=new();
    private int timingQueueIndex;
    private string? ActiveTimingProduct;
    private string? timingKey,phaseKey;
    private double? phaseEstimate,phaseSpeed;
    private double phaseEstimateAt;
    private long phasePreviousBytes;
    private bool timingSuccess,timingPaused,timingHadPause;
    private string TimingHistoryPath=>Path.Combine(HubBuildIdentity.SettingsRoot,"operation-timing.json");
    private void InitializeOperationTiming(){
        try{var saved=JsonSerializer.Deserialize<Dictionary<string,double>>(File.ReadAllText(TimingHistoryPath));if(saved!=null)foreach(var p in saved.Take(200))if(double.IsFinite(p.Value)&&p.Value>=1&&p.Value<=172800)timingHistory[p.Key]=p.Value;}catch{}
        timingTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
        timingTimer.Tick+=(_,_)=>SyncOperationTiming(progressPanelActive);
        Closed+=(_,_)=>timingTimer?.Stop();
    }
    private string OperationTimingKey(string mode,string id){
        string version=id==VocalPreview.ProductId?(mode=="remove"?VocalUiVersion:AvailableVocalVersion):ModularReleaseFor(id)?.version??plugins.FirstOrDefault(p=>p.id==id)?.version??"unknown";
        if(mode=="remove"&&ModularReleaseFor(id) is { } r)version=ManagedPackageReceipt(r)?.version??version;
        return mode+"|"+id+"|"+version;
    }
    private void BeginTimingQueue(bool remove,ModularPackageService.Release[] queue,bool vocal){
        timingQueue.Clear();timingQueueIndex=0;
        foreach(var r in queue)timingQueue.Add(OperationTimingKey(remove?"remove":ManagedPackageReceipt(r)!=null?"update":"install",r.productId));
        if(vocal)timingQueue.Add(OperationTimingKey(remove?"remove":VocalUiManaged?"update":"install",VocalPreview.ProductId));
        operationClock.Restart();
    }
    private void BeginTimingProduct(string mode,string id){
        if(!bulkBusy){timingQueue.Clear();timingQueueIndex=0;operationClock.Restart();}
        ActiveTimingProduct=string.IsNullOrEmpty(id)?null:id;timingKey=ActiveTimingProduct==null?null:OperationTimingKey(mode,id);
        productClock.Restart();phaseClock.Reset();phaseKey=null;phaseEstimate=phaseSpeed=null;phasePreviousBytes=0;timingSuccess=false;timingPaused=false;timingHadPause=false;
    }
    private void FinishTimingProduct(){timingQueueIndex++;timingKey=null;ActiveTimingProduct=null;phaseEstimate=null;phaseKey=null;}
    private void MarkTimingSuccess(){
        if(timingSuccess||timingHadPause||timingKey==null)return;
        timingSuccess=true;double seconds=productClock.Elapsed.TotalSeconds;
        if(seconds<1||seconds>172800)return;
        timingHistory[timingKey]=timingHistory.TryGetValue(timingKey,out double old)?old*.4+seconds*.6:seconds;
        try{Directory.CreateDirectory(HubBuildIdentity.SettingsRoot);File.WriteAllText(TimingHistoryPath,JsonSerializer.Serialize(timingHistory.TakeLast(200).ToDictionary(p=>p.Key,p=>p.Value)));}catch{}
    }
    private void ObserveOperationPhase(ModularPackageService.ProgressInfo p){
        string key=p.phase+"|"+p.component+"|"+p.total;
        if(key!=phaseKey||p.bytes<phasePreviousBytes){phaseKey=key;phaseClock.Restart();phaseEstimate=phaseSpeed=null;}
        phasePreviousBytes=p.bytes;
        if(p.total<=0||p.bytes>=p.total){phaseEstimate=null;return;}
        if(p.filesTotal>0&&p.filesDone>0&&p.filesDone<p.filesTotal&&p.elapsedSeconds>=1){SetPhaseEstimate(p.elapsedSeconds*(p.filesTotal-p.filesDone)/p.filesDone);}
        else if(p.bytesPerSecond>0&&double.IsFinite(p.bytesPerSecond)&&p.bytes>0){
            phaseSpeed=phaseSpeed.HasValue?phaseSpeed.Value*.75+p.bytesPerSecond*.25:p.bytesPerSecond;
            SetPhaseEstimate((p.total-p.bytes)/Math.Max(1,phaseSpeed.Value));
        }
    }
    private void ObserveRemovalPhase(ModularPackageService.RemovalProgress p){
        string key="remove|"+p.phase;
        if(key!=phaseKey){phaseKey=key;phaseClock.Restart();phaseEstimate=null;}
        if(p.done>0&&p.total>p.done&&p.elapsed>=1&&p.phase!="cleanup")SetPhaseEstimate(p.elapsed*(p.total-p.done)/p.done);else phaseEstimate=null;
    }
    private void SetPhaseEstimate(double seconds){
        if(!double.IsFinite(seconds)||seconds<0||seconds>172800){phaseEstimate=null;return;}
        phaseEstimate=seconds;phaseEstimateAt=phaseClock.Elapsed.TotalSeconds;
    }
    private string FormatDuration(double seconds){var t=TimeSpan.FromSeconds(Math.Clamp(seconds,0,172800));return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";}
    private string EstimatingTime=>T2("Estimating…","Calcolo…","Calculando…","Estimation…","Berechnung…");
    private string FormatRemaining(double? seconds)=>seconds.HasValue? "~ "+FormatDuration(seconds.Value):EstimatingTime;
    private double? RemainingPhase(){
        if(!phaseEstimate.HasValue)return null;
        double age=phaseClock.Elapsed.TotalSeconds-phaseEstimateAt;
        // A stale transfer measurement cannot describe an unreported stall.
        if(age>10)return null;
        return Math.Max(0,phaseEstimate.Value-age);
    }
    private double? RemainingProduct(){
        var phase=RemainingPhase();
        if(timingKey==null)return null;
        if(timingKey.StartsWith("download|",StringComparison.Ordinal))return phase;
        if(!timingHistory.TryGetValue(timingKey,out double total)){
            if(timingKey.StartsWith("install|vocal-remover-x|",StringComparison.Ordinal)&&VocalReference() is { } reference)total=reference.coldSeconds;
            else return null;
        }
        double remaining=total-productClock.Elapsed.TotalSeconds;
        if(remaining<=0)return null;
        return Math.Max(remaining,phase??0);
    }
    private double? RemainingQueue(){
        var current=RemainingProduct();if(!current.HasValue)return null;
        double sum=current.Value;
        foreach(var key in timingQueue.Skip(timingQueueIndex+1)){
            if(!timingHistory.TryGetValue(key,out double seconds)){
                if(key.StartsWith("install|vocal-remover-x|",StringComparison.Ordinal)&&VocalReference() is { } reference)seconds=reference.coldSeconds;
                else return null;
            }
            sum+=seconds;
        }
        return sum<=172800?sum:null;
    }
    private void SyncOperationTiming(bool active){
        if(timingTimer==null)return;
        if(!active){timingTimer.Stop();if(!pluginDownloadInProgress){operationClock.Reset();productClock.Reset();ActiveTimingProduct=null;timingKey=null;phaseEstimate=null;timingQueue.Clear();timingPaused=false;}GlobalOperationTiming.Text=GlobalQueueTiming.Text="";return;}
        if(!operationClock.IsRunning&&!timingPaused)operationClock.Start();
        if(!productClock.IsRunning&&!timingPaused)productClock.Start();
        if(!timingTimer.IsEnabled)timingTimer.Start();
        bool paused=modularTransfer?.IsPaused==true;
        if(paused!=timingPaused){timingPaused=paused;if(paused){timingHadPause=true;operationClock.Stop();productClock.Stop();phaseClock.Stop();}else{operationClock.Start();productClock.Start();phaseClock.Start();phaseEstimate=null;}}
        string elapsed=T2("Elapsed","Trascorso","Transcurrido","Écoulé","Vergangen");
        string left=T2("Product remaining","Rimanente prodotto","Restante producto","Restant produit","Produkt-Restzeit");
        string phase=T2("Phase remaining","Rimanente fase","Restante fase","Restant phase","Phasen-Restzeit");
        string pause=T2("Paused","In pausa","En pausa","En pause","Pausiert");
        bool referenceEstimate=timingKey!=null&&!timingHistory.ContainsKey(timingKey)&&timingKey.StartsWith("install|vocal-remover-x|",StringComparison.Ordinal)&&VocalReference()!=null;
        string referenceLabel=referenceEstimate?" ("+T2("reference","indicativo","orientativo","indicatif","Richtwert")+")":"";
        GlobalOperationTiming.Text=elapsed+" "+FormatDuration(productClock.Elapsed.TotalSeconds)+" · "+left+" "+(paused?pause:FormatRemaining(RemainingProduct())+referenceLabel)+" · "+phase+" "+(paused?pause:FormatRemaining(RemainingPhase()));
        GlobalQueueTiming.Text=T2("Queue elapsed","Tempo coda","Tiempo de cola","Temps de file","Warteschlangenzeit")+" "+FormatDuration(operationClock.Elapsed.TotalSeconds)+" · "+T2("Total remaining","Rimanente complessivo","Restante total","Restant total","Gesamtrestzeit")+" "+(paused?pause:FormatRemaining(RemainingQueue()));
    }
    private string LocalizedComponent(string component){
        var slash=component.IndexOf(" / ",StringComparison.Ordinal);if(slash>0)return LocalizedComponent(component[..slash])+component[slash..];
        return component switch{
            "Application"=>T2("Application","Applicazione","Aplicación","Application","Anwendung"),
            "Runtime"=>T2("Runtime","Runtime","Entorno de ejecución","Environnement d’exécution","Laufzeitumgebung"),
            "Installer"=>T2("Installer","Programma di installazione","Instalador","Installateur","Installationsprogramm"),
            "AI engine"=>T2("AI engine","Motore AI","Motor IA","Moteur IA","KI-Engine"),
            "MIDI engine"=>T2("MIDI engine","Motore MIDI","Motor MIDI","Moteur MIDI","MIDI-Engine"),
            "manifest"=>T2("Package manifest","Manifest del pacchetto","Manifiesto del paquete","Manifeste du paquet","Paketmanifest"),
            _=>component};
    }
    private string TransferDetail(ModularPackageService.ProgressInfo p){
        if(p.phase!="download"&&p.phase!="copy"&&p.phase!="extract")return "";
        string size=p.total>0?" · "+FormatTransferSize(p.bytes)+" / "+FormatTransferSize(p.total):p.bytes>0?" · "+FormatTransferSize(p.bytes):"";
        return size+(p.bytesPerSecond>0&&double.IsFinite(p.bytesPerSecond)?" · "+(p.bytesPerSecond/1048576d).ToString("F1")+" MB/s":"");
    }
}
