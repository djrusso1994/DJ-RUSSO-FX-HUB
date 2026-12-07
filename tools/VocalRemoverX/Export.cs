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
 private void RefreshExportLabel(){if(ExportStatus==null||Stems==null||Stems.Items.Count==0)return;if(SelectedExport=="wav")ExportStatus.Text=T("WAV ready","WAV pronti","WAV listos","WAV prontos");else if(SelectedExport=="mid"&&!MidiInstalled)ExportStatus.Text=T("Install offline MIDI AI module","Installa il modulo MIDI AI offline","Instala el módulo MIDI IA offline","Instale o módulo MIDI IA offline");else if(!preparingExport)ExportStatus.Text=exportFiles.Count+"/"+Stems.Items.Count+" "+T("ready","pronti","listos","prontos");}
 private void ExportChanged(object s,SelectionChangedEventArgs e){if(settingsReady&&ReferenceEquals(e.Source,ExportFormat))RefreshExport();}
 private bool TryExportPath(StemItem item,out string path){
  path="";return !isBusy&&StemExportEngine.Ready(item.FullName,SelectedExport,midiQuantize,out path);
 }
 private string WaitExportText()=>T("Preparing selected format…","Preparazione formato selezionato…","Preparando formato seleccionado…","Preparando formato escolhido…");
 private bool CanDragAll(){if(isBusy||preparingExport||Stems==null)return false;var items=Stems.Items.OfType<StemItem>().ToArray();return items.Length>0&&items.All(i=>TryExportPath(i,out _));}
 private void UpdateExportButtons(){if(SaveStem==null||DragAll==null||Stems==null)return;bool ready=!isBusy&&Stems.SelectedItem is StemItem item&&TryExportPath(item,out _);SaveStem.IsEnabled=ready;DragAll.IsEnabled=CanDragAll();foreach(var stem in Stems.Items.OfType<StemItem>()){stem.ExportReady=TryExportPath(stem,out var path);stem.ExportName=stem.ExportReady?Path.GetFileName(path):Path.GetFileName(StemExportEngine.Target(stem.FullName,SelectedExport,midiQuantize));stem.DragTip=stem.ExportReady?T("Drag file to DAW or folder","Trascina il file nella DAW o in una cartella","Arrastra el archivo a la DAW o carpeta","Arraste o ficheiro para a DAW ou pasta"):preparingExport?WaitExportText():T("Export not ready","Esportazione non pronta","Exportación no lista","Exportação não pronta");}if(MidiPreviewButton!=null){MidiPreviewButton.Visibility=SelectedExport=="mid"?Visibility.Visible:Visibility.Collapsed;MidiPreviewButton.IsEnabled=ready&&SelectedExport=="mid";}}
 private async void RefreshExport(){
  if(ExportFormat==null||ExportStatus==null||Stems==null)return;
  exportCts?.Cancel();exportCts=null;exportFiles.Clear();preparingExport=false;lastExportError=null;ExportStatus.ToolTip=null;ResetExportGesture();
  var items=Stems.Items.OfType<StemItem>().ToArray();var format=SelectedExport;
  if(items.Length==0||isBusy){ExportStatus.Text="";UpdateExportButtons();return;}
  if(format=="mid"&&!MidiInstalled){RefreshExportLabel();UpdateExportButtons();return;}
  if(format=="wav"){foreach(var item in items)if(File.Exists(item.FullName))exportFiles[item.FullName]=item.FullName;ExportStatus.Text=T("WAV ready","WAV pronti","WAV listos","WAV prontos");UpdateExportButtons();return;}
  var cts=new CancellationTokenSource();exportCts=cts;preparingExport=true;UpdateExportButtons();
  int quantize=midiQuantize;int total=items.Count(i=>Eligible(i,format)),done=0,failed=0;
  try{
   foreach(var item in items.Where(i=>Eligible(i,format))){
    cts.Token.ThrowIfCancellationRequested();
    ExportStatus.Text=T("Preparing ","Preparazione ","Preparando ","Preparando ")+format.ToUpperInvariant()+" · "+(done+failed+1)+"/"+total;
    try{var file=await Task.Run(()=>ConvertStem(item.FullName,format,quantize,cts.Token),cts.Token);if(cts.IsCancellationRequested||exportCts!=cts)return;exportFiles[item.FullName]=file;done++;UpdateExportButtons();}
    catch(OperationCanceledException){throw;}catch(Exception ex){if(cts.IsCancellationRequested||exportCts!=cts)return;failed++;LogExportError(ex,format);ExportStatus.ToolTip=lastExportError;}
   }
   if(!cts.IsCancellationRequested&&exportCts==cts){ExportStatus.Text=done+"/"+total+" "+T("ready","pronti","listos","prontos")+(format=="mid"?" · MIDI AI":"")+(failed>0?T(" · some failed"," · alcuni non riusciti"," · algunos fallaron"," · alguns falharam"):"");}
  }catch(OperationCanceledException){}finally{if(exportCts==cts){exportCts=null;preparingExport=false;UpdateExportButtons();}cts.Dispose();}
 }
 private static Task<string> ConvertStem(string source,string format,int quantize,CancellationToken token)=>StemExportEngine.ConvertAsync(AppContext.BaseDirectory,source,format,quantize,token);
 private string? lastExportError;
 private void LogExportError(Exception ex,string format){
  Debug.WriteLine(ex);lastExportError=ex.Message;
  try{var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJ Russo","Vocal Remover X");Directory.CreateDirectory(dir);var log=Path.Combine(dir,"export-errors.log");if(File.Exists(log)&&new FileInfo(log).Length>262144)File.Delete(log);File.AppendAllText(log,DateTime.Now.ToString("s")+" "+format+" "+ex+Environment.NewLine);}catch{}
 }
 private void DragExport(DependencyObject source,StemItem[] items){
  if(isBusy||items.Length==0)return;
  var paths=new List<string>();
  foreach(var item in items){if(!TryExportPath(item,out var file)){ExportStatus.Text=T("Wait for the selected export format","Attendi il completamento del formato scelto","Espera al formato elegido","Aguarde o formato escolhido");return;}paths.Add(file);}
  DragFiles(source,paths.ToArray());
 }
 private void SaveStemClick(object s,RoutedEventArgs e){
  if(Stems.SelectedItem is not StemItem item||!TryExportPath(item,out var file))return;
  var ext=Path.GetExtension(file);var d=new SaveFileDialog{FileName=Path.GetFileName(file),DefaultExt=ext,Filter=ext.TrimStart('.').ToUpperInvariant()+"|*"+ext,AddExtension=true,OverwritePrompt=true};
  if(d.ShowDialog()!=true)return;try{if(!string.Equals(Path.GetFullPath(d.FileName),Path.GetFullPath(file),StringComparison.OrdinalIgnoreCase))File.Copy(file,d.FileName,true);ClickParticles.Completion(SaveStem);}catch(Exception ex){Debug.WriteLine(ex);ExportStatus.Text=T("Export failed","Esportazione non riuscita","Error de exportación","Falha na exportação");}
 }
}
