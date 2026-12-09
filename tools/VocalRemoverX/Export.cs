using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace VocalRemoverX;
public partial class MainWindow{
 private CancellationTokenSource? exportCts;
 private readonly Dictionary<string,string> exportFiles=new(StringComparer.OrdinalIgnoreCase);
 private bool preparingExport;
 private string SelectedExport=>ExportFormat?.SelectedIndex switch{1=>"mp3",2=>"flac",3=>"mid",_=>"wav"};
 private bool Eligible(StemItem s,string format)=>true;
 private static string MidiEngine=>Path.Combine(AppContext.BaseDirectory,"midi-engine","python.exe");
 private static bool MidiInstalled=>File.Exists(MidiEngine)&&File.Exists(Path.Combine(AppContext.BaseDirectory,"midi-engine","READY.txt"));
 private int midiQuantize=0;
 private readonly Dictionary<string,string> midiFailures=new(StringComparer.OrdinalIgnoreCase);
 private string? midiHealthRoot;
 private void RefreshExportLabel(){if(ExportStatus==null||Stems==null||Stems.Items.Count==0)return;if(SelectedExport=="wav")ExportStatus.Text=T("WAV ready","WAV pronti","WAV listos","WAV prontos");else if(SelectedExport=="mid"&&!MidiInstalled)ExportStatus.Text=T("Install offline MIDI AI module","Installa il modulo MIDI AI offline","Instala el módulo MIDI IA offline","Instale o módulo MIDI IA offline");else if(!preparingExport)ExportStatus.Text=exportFiles.Count+"/"+Stems.Items.Count+" "+T("ready","pronti","listos","prontos");}
 private void ExportChanged(object s,SelectionChangedEventArgs e){if(settingsReady&&ReferenceEquals(e.Source,ExportFormat))RefreshExport();}
 private bool TryExportPath(StemItem item,out string path){
  path="";return !isBusy&&!preparingExport&&StemExportEngine.Ready(item.FullName,SelectedExport,midiQuantize,out path);
 }
 private void SetExportProgress(int processed,int total,bool visible){
  if(ExportProgressPanel==null||ExportProgress==null||ExportPercent==null)return;
  if(!visible){HideProgressPanel(ExportProgressPanel);exportClock.Reset();exportProcessed=exportTotal=0;if(ExportTime!=null){HideProgressPanel(ExportTime);ExportTime.Text="";}}else{if(ExportProgressPanel.Visibility!=Visibility.Visible){ShowProgressPanel(ExportProgressPanel);exportClock.Restart();}exportProcessed=processed;exportTotal=total;RefreshExportTimer();}
  int percent=total<=0?0:Math.Clamp((int)(100L*processed/total),0,100);
  ExportProgress.Value=percent;ExportPercent.Text=percent+"%";
  RefreshTaskbarProgress();ExportProgressPanel.ToolTip=processed+"/"+total+" "+T("stems processed","stem elaborati","pistas procesadas","faixas processadas");
 }
 private string WaitExportText()=>T("Preparing selected format…","Preparazione formato selezionato…","Preparando formato seleccionado…","Preparando formato escolhido…");
 private bool CanDragAll(){if(isBusy||preparingExport||Stems==null)return false;var items=Stems.Items.OfType<StemItem>().ToArray();return items.Length>0&&(SelectedExport=="mid"?items.Any(i=>TryExportPath(i,out _)):items.All(i=>TryExportPath(i,out _)));}
 private void UpdateExportButtons(){if(SaveStem==null||DragAll==null||Stems==null)return;RefreshActionAvailability();bool ready=!isBusy&&Stems.SelectedItem is StemItem item&&TryExportPath(item,out _);SaveStem.IsEnabled=ready;DragAll.IsEnabled=CanDragAll();foreach(var stem in Stems.Items.OfType<StemItem>()){stem.ExportReady=TryExportPath(stem,out var path);stem.ExportName=stem.ExportReady?Path.GetFileName(path):Path.GetFileName(StemExportEngine.Target(stem.FullName,SelectedExport,midiQuantize));stem.DragTip=SelectedExport=="mid"&&midiFailures.TryGetValue(stem.FullName,out var problem)?problem:stem.ExportReady?T("Drag file to DAW or folder","Trascina il file nella DAW o in una cartella","Arrastra el archivo a la DAW o carpeta","Arraste o ficheiro para a DAW ou pasta"):preparingExport?WaitExportText():T("Export not ready","Esportazione non pronta","Exportación no lista","Exportação não pronta");}if(MidiRetryButton!=null){MidiRetryButton.Visibility=SelectedExport=="mid"?Visibility.Visible:Visibility.Collapsed;MidiRetryButton.IsEnabled=!isBusy&&!preparingExport&&Stems.Items.Count>0&&MidiInstalled;MidiRetryButton.ToolTip=T("Retry MIDI AI conversion","Riprova conversione MIDI AI","Reintentar conversión MIDI IA","Repetir conversão MIDI IA");}if(MidiPreviewButton!=null){MidiPreviewButton.Visibility=SelectedExport=="mid"?Visibility.Visible:Visibility.Collapsed;MidiPreviewButton.IsEnabled=ready&&SelectedExport=="mid";}}
 private async void RefreshExport(){
  if(ExportFormat==null||ExportStatus==null||Stems==null)return;
  exportCts?.Cancel();exportCts=null;exportFiles.Clear();preparingExport=false;SetExportProgress(0,0,false);lastExportError=null;midiFailures.Clear();ExportStatus.ToolTip=null;ResetExportGesture();
  var items=Stems.Items.OfType<StemItem>().ToArray();var format=SelectedExport;
  if(items.Length==0||isBusy){ExportStatus.Text="";UpdateExportButtons();return;}
  if(format=="mid"&&!MidiInstalled){LogExportError(new FileNotFoundException("MIDI runtime incomplete: python.exe or READY.txt missing in midi-engine."),format);RefreshExportLabel();ExportStatus.ToolTip=lastExportError;UpdateExportButtons();return;}
  if(format=="wav"){foreach(var item in items)if(File.Exists(item.FullName))exportFiles[item.FullName]=item.FullName;ExportStatus.Text=T("WAV ready","WAV pronti","WAV listos","WAV prontos");UpdateExportButtons();return;}
  var cts=new CancellationTokenSource();exportCts=cts;preparingExport=true;ApplyEffects();UpdateExportButtons();
  int quantize=midiQuantize;int total=items.Count(i=>Eligible(i,format)),done=0,failed=0;SetExportProgress(0,total,true);
  try{
   if(format=="mid"&&midiHealthRoot!=AppContext.BaseDirectory){ExportStatus.Text=T("Checking MIDI AI engine…","Verifica motore MIDI AI…","Comprobando motor MIDI IA…","Verificando motor MIDI IA…");await Task.Run(()=>StemExportEngine.CheckMidiAsync(AppContext.BaseDirectory,cts.Token),cts.Token);cts.Token.ThrowIfCancellationRequested();midiHealthRoot=AppContext.BaseDirectory;}
   foreach(var item in items.Where(i=>Eligible(i,format))){
    cts.Token.ThrowIfCancellationRequested();
    ExportStatus.Text=T("Preparing ","Preparazione ","Preparando ","Preparando ")+format.ToUpperInvariant()+" · "+(done+failed+1)+"/"+total;
    try{string caption=item.Label+" · "+(done+failed+1)+"/"+total;Action<string>? stage=format=="mid"?message=>Dispatcher.BeginInvoke(new Action(()=>{if(exportCts==cts&&!cts.IsCancellationRequested)ExportStatus.Text=caption+" · "+MidiStage(message);})):null;var file=await Task.Run(()=>StemExportEngine.ConvertAsync(AppContext.BaseDirectory,item.FullName,format,quantize,cts.Token,stage),cts.Token);if(cts.IsCancellationRequested||exportCts!=cts)return;exportFiles[item.FullName]=file;done++;SetExportProgress(done+failed,total,true);UpdateExportButtons();}
    catch(OperationCanceledException){throw;}catch(Exception ex){if(cts.IsCancellationRequested||exportCts!=cts)return;failed++;if(format=="mid")midiFailures[item.FullName]=ex.Message.Contains("VX:NO_NOTES")?T("No confident notes in this stem","Nessuna nota affidabile in questo stem","Sin notas fiables en esta pista","Sem notas confiáveis nesta faixa"):T("MIDI failed · see export status","MIDI non riuscito · vedi stato export","MIDI falló · ver estado","MIDI falhou · veja o estado");LogExportError(ex,format);ExportStatus.ToolTip=lastExportError;SetExportProgress(done+failed,total,true);UpdateExportButtons();}
   }
   if(!cts.IsCancellationRequested&&exportCts==cts){ExportStatus.Text=done+"/"+total+" "+T("ready","pronti","listos","prontos")+(format=="mid"?" · MIDI AI":"")+(failed>0?T(" · unavailable · click for details"," · non disponibili · clicca per dettagli"," · no disponibles · pulsa para detalles"," · indisponíveis · clique para detalhes"):"");}
  }catch(OperationCanceledException){}catch(Exception ex){if(exportCts==cts){midiHealthRoot=null;LogExportError(ex,format);ExportStatus.Text=T("MIDI AI engine error · click for details","Errore motore MIDI AI · clicca per dettagli","Error motor MIDI IA · pulsa para detalles","Erro motor MIDI IA · clique para detalhes");ExportStatus.ToolTip=lastExportError;}}finally{if(exportCts==cts){exportCts=null;preparingExport=false;FinishExportTimer();ApplyEffects();UpdateExportButtons();}cts.Dispose();}
 }
 private string MidiStage(string stage)=>stage switch{
 "READING"=>T("Reading audio","Lettura audio","Leyendo audio","Lendo áudio"),
 "TEMPO"=>T("Estimating tempo","Stima tempo","Estimando tempo","Estimando tempo"),
 "INFERENCE"=>T("AI note analysis","Analisi note AI","Análisis de notas IA","Análise de notas IA"),
 "DRUMS"=>T("Detecting drums","Rilevamento batteria","Detectando batería","Detectando bateria"),
 "RETRY_NOTES"=>T("Sensitive note analysis","Analisi note sensibile","Análisis sensible","Análise sensível"),
 "WRITING"=>T("Writing MIDI","Scrittura MIDI","Guardando MIDI","Gravando MIDI"),
 _=>T("Processing MIDI","Elaborazione MIDI","Procesando MIDI","Processando MIDI")};
 private void MidiRetryClick(object s,RoutedEventArgs args){if(isBusy||preparingExport)return;midiHealthRoot=null;RefreshExport();}
 private void ExportDetailsClick(object s,System.Windows.Input.MouseButtonEventArgs args){
  if(lastExportError==null)return;
  try{var log=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJ Russo","Vocal Remover X","export-errors.log");if(File.Exists(log)){Process.Start(new ProcessStartInfo("notepad.exe"){UseShellExecute=true,Arguments="\""+log+"\""});}else MessageBox.Show(this,lastExportError,"VOCAL REMOVER X",MessageBoxButton.OK,MessageBoxImage.Warning);}catch{MessageBox.Show(this,lastExportError,"VOCAL REMOVER X");}
 }
 private string? lastExportError;
 private void LogExportError(Exception ex,string format){
  Debug.WriteLine(ex);lastExportError=ex.Message;
  try{var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJ Russo","Vocal Remover X");Directory.CreateDirectory(dir);var log=Path.Combine(dir,"export-errors.log");if(File.Exists(log)&&new FileInfo(log).Length>262144)File.Delete(log);File.AppendAllText(log,DateTime.Now.ToString("s")+" "+format+" "+ex+Environment.NewLine);}catch{}
 }
 private void DragExport(DependencyObject source,StemItem[] items){
  if(isBusy||preparingExport||items.Length==0)return;
  var paths=new List<string>();
  foreach(var item in items){if(!TryExportPath(item,out var file)){if(SelectedExport=="mid"&&items.Length>1)continue;ExportStatus.Text=T("Wait for the selected export format","Attendi il completamento del formato scelto","Espera al formato elegido","Aguarde o formato escolhido");return;}paths.Add(file);}
  if(paths.Count>0)DragFiles(source,paths.ToArray());
 }
 private void SaveStemClick(object s,RoutedEventArgs e){
  if(Stems.SelectedItem is not StemItem item||!TryExportPath(item,out var file))return;
  var ext=Path.GetExtension(file);var d=new SaveFileDialog{FileName=Path.GetFileName(file),DefaultExt=ext,Filter=ext.TrimStart('.').ToUpperInvariant()+"|*"+ext,AddExtension=true,OverwritePrompt=true};
  if(d.ShowDialog()!=true)return;try{if(!string.Equals(Path.GetFullPath(d.FileName),Path.GetFullPath(file),StringComparison.OrdinalIgnoreCase))File.Copy(file,d.FileName,true);ClickParticles.Completion(SaveStem);}catch(Exception ex){Debug.WriteLine(ex);ExportStatus.Text=T("Export failed","Esportazione non riuscita","Error de exportación","Falha na exportação");}
 }
}
