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
 private void ExportChanged(object s,SelectionChangedEventArgs e){if(settingsReady)RefreshExport();}
 private bool TryExportPath(StemItem item,out string path){
  path="";
  if(isBusy)return false;
  // WAV is already a finished stem: do not require a separate conversion cache entry.
  if(SelectedExport=="wav"){if(File.Exists(item.FullName)){path=item.FullName;return true;}return false;}
  if(exportFiles.TryGetValue(item.FullName,out var file)&&File.Exists(file)&&Path.GetExtension(file).Equals("."+SelectedExport,StringComparison.OrdinalIgnoreCase)){path=file;return true;}
  return false;
 }
 private bool CanDragAll(){if(isBusy||preparingExport||Stems==null)return false;var items=Stems.Items.OfType<StemItem>().ToArray();return items.Length>0&&items.All(i=>TryExportPath(i,out _));}
 private void UpdateExportButtons(){if(SaveStem==null||DragAll==null||Stems==null)return;bool ready=!isBusy&&Stems.SelectedItem is StemItem item&&TryExportPath(item,out _);SaveStem.IsEnabled=ready;DragAll.IsEnabled=CanDragAll();if(MidiPreviewButton!=null){MidiPreviewButton.Visibility=SelectedExport=="mid"?Visibility.Visible:Visibility.Collapsed;MidiPreviewButton.IsEnabled=ready&&SelectedExport=="mid";}}
 private async void RefreshExport(){
  if(ExportFormat==null||ExportStatus==null||Stems==null)return;
  exportCts?.Cancel();exportCts=null;exportFiles.Clear();preparingExport=false;
  var items=Stems.Items.OfType<StemItem>().ToArray();var format=SelectedExport;
  if(format=="mid"&&!MidiInstalled){RefreshExportLabel();UpdateExportButtons();return;}
  if(items.Length==0||isBusy){ExportStatus.Text="";UpdateExportButtons();return;}
  if(format=="wav"){foreach(var item in items)if(File.Exists(item.FullName))exportFiles[item.FullName]=item.FullName;ExportStatus.Text=T("WAV ready","WAV pronti","WAV listos","WAV prontos");UpdateExportButtons();return;}
  var cts=new CancellationTokenSource();exportCts=cts;preparingExport=true;UpdateExportButtons();
  int total=items.Count(i=>Eligible(i,format)),done=0,failed=0;
  try{
   foreach(var item in items.Where(i=>Eligible(i,format))){
    cts.Token.ThrowIfCancellationRequested();
    ExportStatus.Text=T("Preparing ","Preparazione ","Preparando ","Preparando ")+format.ToUpperInvariant()+" · "+(done+failed+1)+"/"+total;
    try{var file=await ConvertStem(item.FullName,format,midiQuantize,cts.Token);if(cts.IsCancellationRequested)return;exportFiles[item.FullName]=file;done++;UpdateExportButtons();}
    catch(OperationCanceledException){throw;}catch(Exception ex){failed++;Debug.WriteLine(ex);}
   }
   if(!cts.IsCancellationRequested){ExportStatus.Text=done+"/"+total+" "+T("ready","pronti","listos","prontos")+(format=="mid"?" · MIDI AI":"")+(failed>0?T(" · some failed"," · alcuni non riusciti"," · algunos fallaron"," · alguns falharam"):"");}
  }catch(OperationCanceledException){}finally{if(exportCts==cts){exportCts=null;preparingExport=false;UpdateExportButtons();}cts.Dispose();}
 }
 private static async Task<string> ConvertStem(string source,string format,int quantize,CancellationToken token){
  var folder=Path.Combine(Path.GetDirectoryName(source)!,"exports",format=="mid"?"midi-ai-v1":format);Directory.CreateDirectory(folder);
  string target=Path.Combine(folder,Path.GetFileNameWithoutExtension(source)+(format=="mid"&&quantize>0?"-Q"+quantize:"")+"."+format);
  if(File.Exists(target)&&new FileInfo(target).Length>22&&File.GetLastWriteTimeUtc(target)>=File.GetLastWriteTimeUtc(source)&&(format!="mid"||File.Exists(target+".json")))return target;
  string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+"."+format);
  try{
   string ff=Directory.GetFiles(Path.Combine(AppContext.BaseDirectory,"engine","Lib","site-packages","imageio_ffmpeg","binaries"),"*.exe").First();
   var si=new ProcessStartInfo(format=="mid"?MidiEngine:ff){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
   if(format=="mid"){foreach(var a in new[]{Path.Combine(AppContext.BaseDirectory,"midi_ai.py"),source,temp,quantize.ToString(System.Globalization.CultureInfo.InvariantCulture)})si.ArgumentList.Add(a);}
   else{foreach(var a in new[]{"-nostdin","-v","error","-y","-i",source,"-vn","-c:a",format=="mp3"?"libmp3lame":"flac"})si.ArgumentList.Add(a);if(format=="mp3"){si.ArgumentList.Add("-b:a");si.ArgumentList.Add("320k");}si.ArgumentList.Add(temp);}
   using var proc=Process.Start(si)??throw new InvalidOperationException("Export engine unavailable");try{proc.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
   using var reg=token.Register(()=>{try{if(!proc.HasExited)proc.Kill(true);}catch{}});
   var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
   await proc.WaitForExitAsync(token);await stdout;var err=await stderr;token.ThrowIfCancellationRequested();
   if(proc.ExitCode!=0||!File.Exists(temp)||new FileInfo(temp).Length<=22)throw new InvalidOperationException("Export failed: "+err);
   if(format=="mid"){if(!File.Exists(temp+".json"))throw new InvalidOperationException("MIDI metadata unavailable");File.Move(temp+".json",target+".json",true);}File.Move(temp,target,true);return target;
  }finally{try{if(File.Exists(temp))File.Delete(temp);if(File.Exists(temp+".json"))File.Delete(temp+".json");}catch{}}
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
