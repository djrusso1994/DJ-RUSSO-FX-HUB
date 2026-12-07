using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace VocalRemoverX;
public partial class MainWindow{
 private bool analyzerRunning;
 private PerformanceAnalyzer? analyzer;
 private void AnalyzerClick(object s,RoutedEventArgs e){
  if(isBusy||analyzerRunning||loadingWave||preparingExport){Status.Text=T("Finish current operation first.","Attendi la fine dell'operazione.","Finaliza la operación.","Conclua a operação.");return;}
  if(analyzer!=null){analyzer.Activate();return;}
  SettingsCloseClick(s,e);analyzer=new PerformanceAnalyzer(this,lang){Owner=this};
  analyzer.Closed+=(_,_)=>{LockAnalyzerOwner(false,false);analyzer=null;Activate();};LockAnalyzerOwner(true,true);try{analyzer.Show();}catch{LockAnalyzerOwner(false,false);analyzer=null;throw;}
 }
 internal string CaptureState()=>"profile="+GraphicsProfile+";glass="+glassIntensity+";particles="+particleIntensity+";loading="+loadingWave+";stems="+Stems.Items.Count+";wave="+Wave.HasPeaks+";waveSize="+Wave.ActualWidth.ToString("0")+"x"+Wave.ActualHeight.ToString("0")+";panelSize="+WavePanel.ActualWidth.ToString("0")+"x"+WavePanel.ActualHeight.ToString("0");
 internal bool AnalysisReady=>Wave.HasPeaks&&!isBusy&&!loadingWave&&!preparingExport;
 internal record GraphicsSnapshot(int Profile,double Glass,double Particle,double Head,Visibility WaveVisibility);
 internal GraphicsSnapshot BeginAnalysis(){
  if(!AnalysisReady||analyzerRunning)throw new InvalidOperationException("Import a track and finish loading first.");
  var old=new GraphicsSnapshot(GraphicsProfile,glassIntensity,particleIntensity,Wave.Playhead,Wave.Visibility);
  analyzerRunning=true;StopPlayback();LockAnalyzerOwner(true,false);return old;
 }
 internal void AnalysisProfile(int profile,double glass,double particles,bool legacy,bool hideWave){
  LiquidHover.ClearAll(this);ClickParticles.ClearTransient();LiquidHover.LegacyLargeSurface=legacy;
  Graphics.SelectedIndex=profile;GlassAmount.Value=glass;ParticleAmount.Value=particles;Wave.Visibility=hideWave?Visibility.Hidden:Visibility.Visible;ApplyEffects();
 }
 internal void AnalysisSweep(double fraction,bool withCursor,bool hover,bool sparkle){
  if(withCursor)Wave.Playhead=fraction;
  if(hover){
   LiquidHover.DiagnosticMoveAt(WavePanel,new Point(WavePanel.ActualWidth*fraction,WavePanel.ActualHeight*.45));
   LiquidHover.DiagnosticMoveAt(ImportButton,new Point(ImportButton.ActualWidth*fraction,ImportButton.ActualHeight*.45));
  }
  if(sparkle)ClickParticles.Hover(ImportButton);if(hover||sparkle)NoteSeasonalHover();
 }
 internal void EndAnalysis(GraphicsSnapshot old){
  try{LiquidHover.ClearAll(this);ClickParticles.ClearTransient();LiquidHover.LegacyLargeSurface=false;Graphics.SelectedIndex=old.Profile;GlassAmount.Value=old.Glass;ParticleAmount.Value=old.Particle;Wave.Visibility=old.WaveVisibility;Wave.Playhead=old.Head;ApplyEffects();}
  finally{analyzerRunning=false;LockAnalyzerOwner(true,true);}
 }
}
public partial class PerformanceAnalyzer:Window{
 private readonly MainWindow hub;private readonly int lang;private CancellationTokenSource? active;private string? reportDir;private bool closing;
 private string L(string en,string it,string es,string pt)=>new[]{en,it,es,pt}[Math.Clamp(lang,0,3)];
 private sealed record Scenario(string Name,int Profile,double Glass,double Particle,bool Legacy,bool HideWave,bool Sweep);
 private sealed record Result(string Name,int Profile,double Glass,double Particle,bool Legacy,int Samples,double QueueP95,double QueueMax,double CallbackP95,double SlowPercent,double CpuPercent,double RamMB,Dictionary<string,double[]> Timings);
 public PerformanceAnalyzer(MainWindow owner,int language){hub=owner;lang=language;InitializeComponent();AnalyzerTitle.Text=L("PERFORMANCE ANALYZER","ANALISI PRESTAZIONI","ANALIZADOR DE RENDIMIENTO","ANALISADOR DE DESEMPENHO");Title="VOCAL REMOVER X · "+AnalyzerTitle.Text;PhaseLabel.Text=L("Ready","Pronto","Listo","Pronto");Loaded+=(_,_)=>{var anim=new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames();foreach(var pair in new[]{(0,.94),(140,1.025),(260,.99),(360,1.0)})anim.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(pair.Item2,System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(pair.Item1))));AnalyzerScale.BeginAnimation(ScaleTransform.ScaleXProperty,anim);AnalyzerScale.BeginAnimation(ScaleTransform.ScaleYProperty,anim);};
  Intro.Text=L("Automatic comparison using the loaded waveform. Audio is stopped and controls are locked during analysis.","Confronto automatico sulla waveform caricata. Audio fermo e controlli bloccati durante l'analisi.","Comparación automática de la onda cargada. Audio detenido y controles bloqueados.","Comparação automática da onda carregada. Áudio parado e controles bloqueados.");
  PrivacyLabel.Text=L("Local report only: technical timings, CPU/GPU/RAM. No audio, file names, screenshots or automatic upload.","Report solo locale: tempi tecnici, CPU/GPU/RAM. Nessun audio, nome file, screenshot o invio automatico.","Informe local: tiempos, CPU/GPU/RAM. Sin audio, nombres, capturas ni envío automático.","Relatório local: tempos, CPU/GPU/RAM. Sem áudio, nomes, imagens ou envio automático.");
  RunButton.Content=L("AUTO TEST","TEST AUTO","TEST AUTO","TESTE AUTO");ManualButton.Content=L("RECORD LAG","REGISTRA LAG","GRABAR LAG","GRAVAR LAG");ManualButton.ToolTip=L("Record actual import and mouse activity for 30 seconds","Registra importazione e mouse reali per 30 secondi","Graba importación y ratón durante 30 segundos","Grava importação e rato por 30 segundos");SaveButton.Content=L("EXPORT ZIP","ESPORTA ZIP","EXPORTAR ZIP","EXPORTAR ZIP");CloseButton.Content=L("CLOSE","CHIUDI","CERRAR","FECHAR");
  SummaryLabel.Text=L("Load a track first, then run all comparisons.","Carica prima una traccia, poi avvia tutti i confronti.","Carga una pista y ejecuta las comparaciones.","Carregue uma faixa e execute as comparações.");
  Closing+=(_,e)=>{if(active!=null){e.Cancel=true;closing=true;active.Cancel();}};
 }
 private static double P95(IEnumerable<double> values){var a=values.OrderBy(v=>v).ToArray();return a.Length==0?double.NaN:a[(int)Math.Ceiling(.95*a.Length)-1];}
 private static string N(double d)=>double.IsFinite(d)?d.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture):"n/a";
 private static async Task Probe(Dispatcher dispatcher,List<double> values,CancellationToken token){
  while(!token.IsCancellationRequested){try{await Task.Delay(40,token).ConfigureAwait(false);long at=Stopwatch.GetTimestamp();await dispatcher.InvokeAsync(()=>{lock(values)values.Add(Stopwatch.GetElapsedTime(at).TotalMilliseconds);},DispatcherPriority.Input,token).Task.ConfigureAwait(false);}catch(OperationCanceledException){break;}}
 }
 private async void RunClick(object s,RoutedEventArgs e){
  if(active!=null)return;
  if(!hub.AnalysisReady){SummaryLabel.Text=L("Load a track and wait for its waveform, then retry.","Carica una traccia e attendi la waveform, poi riprova.","Carga una pista y espera la onda.","Carregue uma faixa e aguarde a onda.");return;}
  var cts=new CancellationTokenSource();active=cts;RunButton.IsEnabled=false;ManualButton.IsEnabled=false;SaveButton.IsEnabled=false;CloseButton.Content=L("CANCEL","ANNULLA","CANCELAR","CANCELAR");
  var results=new List<Result>();MainWindow.GraphicsSnapshot? old=null;Task? gpu=null;CancellationTokenSource? gpuCts=null;var total=Stopwatch.StartNew();
  try{
   old=hub.BeginAnalysis();reportDir=Path.Combine(Path.GetTempPath(),"DJRussoVocalAnalyzer",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(reportDir);
   gpuCts=CancellationTokenSource.CreateLinkedTokenSource(cts.Token);gpu=GpuSampler.RecordAsync(Environment.ProcessId,Path.Combine(reportDir,"gpu.tsv"),gpuCts.Token);
   var scenarios=new[]{new Scenario(L("Eco · no waveform","Eco · senza waveform","Eco · sin onda","Eco · sem onda"),0,0,0,false,true,true),new Scenario(L("Eco · waveform","Eco · con waveform","Eco · con onda","Eco · com onda"),0,0,0,false,false,true),new Scenario(L("Ultra · Glass only (legacy)","Ultra · solo Glass originale","Ultra · solo Glass original","Ultra · só Glass original"),2,100,0,true,false,true),new Scenario(L("Ultra · Particular only","Ultra · solo Particular","Ultra · solo Particular","Ultra · só Particular"),2,0,20,false,false,true),new Scenario(L("Ultra · original effects","Ultra · effetti originali","Ultra · efectos originales","Ultra · efeitos originais"),2,100,20,true,false,true),new Scenario(L("Ultra · optimized effects","Ultra · effetti ottimizzati","Ultra · efectos optimizados","Ultra · efeitos otimizados"),2,100,20,false,false,true),new Scenario(L("Balanced · optimized effects","Bilanciato · effetti ottimizzati","Equilibrado · efectos optimizados","Equilibrado · efeitos otimizados"),1,100,20,false,false,true),new Scenario(L("Ultra · idle","Ultra · a riposo","Ultra · reposo","Ultra · em repouso"),2,100,20,false,false,false)};
   using var proc=Process.GetCurrentProcess();
   for(int i=0;i<scenarios.Length;i++){
    cts.Token.ThrowIfCancellationRequested();var q=scenarios[i];PhaseLabel.Text=$"{i+1}/{scenarios.Length} · {q.Name}";hub.AnalysisProfile(q.Profile,q.Glass,q.Particle,q.Legacy,q.HideWave);await Task.Delay(650,cts.Token);
    var queue=new List<double>();var frames=new List<double>();var watch=Stopwatch.StartNew();var startCpu=proc.TotalProcessorTime;long last=0;
    EventHandler rendering=(_,_)=>{long now=Stopwatch.GetTimestamp();if(last!=0)frames.Add(Stopwatch.GetElapsedTime(last,now).TotalMilliseconds);last=now;};
    using var phase=CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
    HubPerformanceTrace.Begin();CompositionTarget.Rendering+=rendering;var probe=Task.Run(()=>Probe(Dispatcher,queue,phase.Token));
    Dictionary<string,double[]> timings;
    try{int step=0;while(watch.Elapsed.TotalSeconds<4){cts.Token.ThrowIfCancellationRequested();double f=.5+.46*Math.Sin(watch.Elapsed.TotalSeconds*5);if(q.Sweep)hub.AnalysisSweep(f,!q.HideWave,q.Glass>0,q.Particle>0&&step%12==0);if(step++%10==0){double progress=100*(i+Math.Min(1,watch.Elapsed.TotalSeconds/4))/scenarios.Length;Bar.Value=progress;PercentLabel.Text=$"{progress:0}%";TimeLabel.Text=total.Elapsed.ToString(@"mm\:ss")+" · ~"+TimeSpan.FromSeconds(Math.Max(0,(scenarios.Length-i)*4.65-watch.Elapsed.TotalSeconds)).ToString(@"mm\:ss");}await Task.Delay(32,cts.Token);}}
    finally{CompositionTarget.Rendering-=rendering;phase.Cancel();timings=HubPerformanceTrace.End();await probe;}
    proc.Refresh();double elapsed=watch.Elapsed.TotalSeconds;double cpu=100*(proc.TotalProcessorTime-startCpu).TotalSeconds/(Math.Max(.001,elapsed)*Environment.ProcessorCount);double[] waits;lock(queue)waits=queue.ToArray();
    results.Add(new Result(q.Name,q.Profile,q.Glass,q.Particle,q.Legacy,waits.Length,P95(waits),waits.Length>0?waits.Max():double.NaN,P95(frames),frames.Count>0?100d*frames.Count(f=>f>33.3)/frames.Count:double.NaN,cpu,proc.WorkingSet64/1048576d,timings));
    ResultsLabel.Text=string.Join("\n",results.Select(r=>r.Name+" · UI p95 "+N(r.QueueP95)+" ms · render p95 "+N(r.CallbackP95)+" ms"));
   }
   Bar.Value=100;PercentLabel.Text="100%";PhaseLabel.Text=L("Analysis complete","Analisi completata","Análisis completo","Análise concluída");TimeLabel.Text=L("Total: ","Totale: ","Total: ","Total: ")+total.Elapsed.ToString(@"mm\:ss");SummaryLabel.Text=L("Export the ZIP for a detailed comparison. Settings restored.","Esporta lo ZIP per il confronto dettagliato. Impostazioni ripristinate.","Exporta el ZIP. Ajustes restaurados.","Exporte o ZIP. Configurações restauradas.");
  }catch(OperationCanceledException){PhaseLabel.Text=L("Cancelled","Annullato","Cancelado","Cancelado");SummaryLabel.Text=L("Partial report available if any test finished.","Report parziale disponibile se un test è terminato.","Informe parcial si terminó alguna prueba.","Relatório parcial se algum teste terminou.");}
  catch(Exception ex){PhaseLabel.Text=L("Analysis error","Errore analisi","Error de análisis","Erro de análise");SummaryLabel.Text=ex.GetType().Name;}
  finally{
   if(old!=null)hub.EndAnalysis(old);gpuCts?.Cancel();if(gpu!=null)try{await gpu;}catch{}gpuCts?.Dispose();
   if(reportDir!=null&&results.Count>0){try{
    var options=new JsonSerializerOptions{WriteIndented=true,NumberHandling=System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals};
    File.WriteAllText(Path.Combine(reportDir,"results.json"),JsonSerializer.Serialize(results,options));
    var sb=new StringBuilder("VOCAL REMOVER X PERFORMANCE ANALYZER\nWPF tier: "+(RenderCapability.Tier>>16)+"\nLogical CPU: "+Environment.ProcessorCount+"\nOS: "+Environment.OSVersion.Version+"\nElapsed seconds: "+total.Elapsed.TotalSeconds.ToString("0.0")+"\nScenarios completed: "+results.Count+"/8\nRendering callbacks are not physical display FPS. GPU counter may be unavailable. No audio or file paths recorded.\n\n");
    foreach(var r in results){sb.AppendLine(r.Name+" | UI queue p95 "+N(r.QueueP95)+"ms | max "+N(r.QueueMax)+"ms | render callback p95 "+N(r.CallbackP95)+"ms | >33ms "+N(r.SlowPercent)+"% | CPU "+N(r.CpuPercent)+"% | RAM "+N(r.RamMB)+"MB | queue samples "+r.Samples);foreach(var t in r.Timings.OrderBy(a=>a.Key))sb.AppendLine("  "+t.Key+" n="+t.Value.Length+" p95="+N(P95(t.Value)));}
    File.WriteAllText(Path.Combine(reportDir,"REPORT.txt"),sb.ToString());SaveButton.IsEnabled=true;
   }catch{SummaryLabel.Text=L("Could not write report.","Impossibile scrivere il report.","No se pudo escribir el informe.","Não foi possível gravar o relatório.");}}
   active=null;cts.Dispose();RunButton.IsEnabled=true;ManualButton.IsEnabled=true;CloseButton.Content=L("CLOSE","CHIUDI","CERRAR","FECHAR");if(closing)Close();
  }
 }
 private async void ManualClick(object s,RoutedEventArgs e){
  if(active!=null)return;var cts=new CancellationTokenSource();active=cts;RunButton.IsEnabled=false;ManualButton.IsEnabled=false;SaveButton.IsEnabled=false;
  CloseButton.Content=L("STOP","TERMINA","PARAR","PARAR");PhaseLabel.Text=L("Recording real activity","Registrazione attività reale","Grabando actividad","Gravando atividade");
  SummaryLabel.Text=L("Switch to Vocal Remover X, import audio and move the mouse. Do not separate stems yet.","Torna a Vocal Remover X, importa l'audio e muovi il mouse. Non separare ancora gli stem.","Vuelve a Vocal Remover X, importa audio y mueve el ratón. No separes aún.","Volte ao Vocal Remover X, importe áudio e mova o rato. Não separe ainda.");
  ResultsLabel.Text="";Bar.Value=0;PercentLabel.Text="0%";
  var states=new List<string>();var queue=new List<double>();var frames=new List<double>();var watch=Stopwatch.StartNew();long last=0;
  EventHandler rendering=(_,_)=>{long now=Stopwatch.GetTimestamp();if(last!=0)frames.Add(Stopwatch.GetElapsedTime(last,now).TotalMilliseconds);last=now;};
  using var proc=Process.GetCurrentProcess();var cpuStart=proc.TotalProcessorTime;
  Task? gpu=null,probe=null;bool tracing=false;Dictionary<string,double[]> timings=new();
  try{
   reportDir=Path.Combine(Path.GetTempPath(),"DJRussoVocalAnalyzer",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(reportDir);
   gpu=GpuSampler.RecordAsync(Environment.ProcessId,Path.Combine(reportDir,"gpu.tsv"),cts.Token);
   HubPerformanceTrace.Begin();HubPerformanceTrace.UiScenario=false;tracing=true;CompositionTarget.Rendering+=rendering;
   probe=Task.Run(()=>Probe(Dispatcher,queue,cts.Token));hub.LockAnalyzerOwner(false,false);hub.Activate();
   while(watch.Elapsed.TotalSeconds<30){cts.Token.ThrowIfCancellationRequested();proc.Refresh();states.Add(watch.Elapsed.TotalSeconds.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+"s | "+hub.CaptureState()+";ramMB="+(proc.WorkingSet64/1048576));double progress=Math.Min(100,watch.Elapsed.TotalSeconds/30*100);Bar.Value=progress;PercentLabel.Text=$"{progress:0}%";TimeLabel.Text=watch.Elapsed.ToString(@"mm\:ss")+" / 00:30";await Task.Delay(250,cts.Token);}
  }catch(OperationCanceledException){}catch(Exception ex){SummaryLabel.Text=ex.GetType().Name;}
  finally{
   CompositionTarget.Rendering-=rendering;if(tracing)timings=HubPerformanceTrace.End();cts.Cancel();if(probe!=null)try{await probe;}catch{}if(gpu!=null)try{await gpu;}catch{}
   if(reportDir!=null&&tracing){try{
    var options=new JsonSerializerOptions{WriteIndented=true,NumberHandling=System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals};
    double[] waits;lock(queue)waits=queue.ToArray();double elapsed=watch.Elapsed.TotalSeconds;double cpu=100*(proc.TotalProcessorTime-cpuStart).TotalSeconds/(Math.Max(.001,elapsed)*Environment.ProcessorCount);
    File.WriteAllText(Path.Combine(reportDir,"manual.json"),JsonSerializer.Serialize(new{elapsed,cpu,queue=waits,frames,states,timings},options));
    var sb=new StringBuilder("VOCAL REMOVER X – MANUAL IMPORT / MOUSE TRACE\nWPF tier: "+(RenderCapability.Tier>>16)+"\nElapsed seconds: "+N(elapsed)+"\nUI queue p95: "+N(P95(waits))+" ms\nUI queue max: "+N(waits.Length>0?waits.Max():double.NaN)+" ms\nRender callback p95: "+N(P95(frames))+" ms\nCPU: "+N(cpu)+"%\nRender callbacks are not physical display FPS. No file names or audio recorded.\n\n");
    foreach(var t in timings.OrderBy(i=>i.Key))sb.AppendLine(t.Key+" n="+t.Value.Length+" p95="+N(P95(t.Value))+" max="+N(t.Value.Length>0?t.Value.Max():double.NaN));
    sb.AppendLine("\nSTATE TIMELINE");foreach(var state in states)sb.AppendLine(state);File.WriteAllText(Path.Combine(reportDir,"REPORT.txt"),sb.ToString());
    ResultsLabel.Text="UI p95: "+N(P95(waits))+" ms · "+L("peak","picco","pico","pico")+": "+N(waits.Length>0?waits.Max():double.NaN)+" ms\n"+L("Mouse samples: ","Campioni mouse: ","Muestras ratón: ","Amostras rato: ")+(timings.TryGetValue("mouse.real.sample",out var moves)?moves.Length:0);
    SaveButton.IsEnabled=true;PhaseLabel.Text=L("Recording finished","Registrazione conclusa","Grabación finalizada","Gravação concluída");SummaryLabel.Text=L("Export ZIP and share the report.","Esporta lo ZIP e inviami il report.","Exporta el ZIP y comparte el informe.","Exporte o ZIP e partilhe o relatório.");
   }catch(Exception ex){SummaryLabel.Text=ex.GetType().Name;}}
   hub.LockAnalyzerOwner(true,true);active=null;cts.Dispose();RunButton.IsEnabled=true;ManualButton.IsEnabled=true;CloseButton.Content=L("CLOSE","CHIUDI","CERRAR","FECHAR");if(closing)Close();else Activate();
  }
 }
 private void SaveClick(object s,RoutedEventArgs e){if(reportDir==null)return;var d=new SaveFileDialog{FileName="VocalRemoverX_Performance_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".zip",Filter="ZIP|*.zip",AddExtension=true,OverwritePrompt=true};if(d.ShowDialog()!=true)return;try{string temp=d.FileName+"."+Guid.NewGuid().ToString("N")+".tmp";try{ZipFile.CreateFromDirectory(reportDir,temp);File.Move(temp,d.FileName,true);}finally{if(File.Exists(temp))File.Delete(temp);}SummaryLabel.Text=L("ZIP exported.","ZIP esportato.","ZIP exportado.","ZIP exportado.");}catch(Exception ex){SummaryLabel.Text=ex.GetType().Name;}}
 private void CloseClick(object s,RoutedEventArgs e){if(active!=null)active.Cancel();else Close();}
}