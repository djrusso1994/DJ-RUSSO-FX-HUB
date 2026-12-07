using System.Diagnostics;
using System.Windows;
using System.Windows.Media.Animation;
namespace VocalRemoverX;
public partial class MainWindow{
 private readonly Dictionary<FrameworkElement,int> progressGenerations=new();
 private string? lastActualDevice;
 private readonly Stopwatch exportClock=new();
 private int exportProcessed,exportTotal;
 private void HideProgressPanel(FrameworkElement? panel){
  if(panel==null)return;progressGenerations[panel]=progressGenerations.GetValueOrDefault(panel)+1;
  panel.BeginAnimation(OpacityProperty,null);panel.Opacity=1;panel.Visibility=Visibility.Collapsed;UpdateResponsiveLayout();
 }
 private void ShowProgressPanel(FrameworkElement? panel){
  if(panel==null)return;progressGenerations[panel]=progressGenerations.GetValueOrDefault(panel)+1;
  panel.BeginAnimation(OpacityProperty,null);panel.Opacity=1;panel.Visibility=Visibility.Visible;UpdateResponsiveLayout();
 }
 private async void FadeCompletedProgress(FrameworkElement? panel){
  if(panel==null||panel.Visibility!=Visibility.Visible)return;
  int ticket=progressGenerations.GetValueOrDefault(panel)+1;progressGenerations[panel]=ticket;
  await Task.Delay(3000);
  if(!IsLoaded||progressGenerations.GetValueOrDefault(panel)!=ticket)return;
  var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(240)){FillBehavior=FillBehavior.Stop};
  fade.Completed+=(_,_)=>{if(progressGenerations.GetValueOrDefault(panel)==ticket)HideProgressPanel(panel);};
  panel.BeginAnimation(OpacityProperty,fade);
 }
 private void RefreshDeviceStatus(){
  if(LiveDevice==null)return;
  string label=lastActualDevice??(isBusy?T("Detecting…","Rilevamento…","Detectando…","Detectando…"):T("LOCAL AI","AI LOCALE","IA LOCAL","IA LOCAL"));
  LiveDevice.ToolTip=T("Actual separation device, not CPU utilization","Dispositivo effettivo di separazione, non utilizzo CPU","Dispositivo de separación, no uso de CPU","Dispositivo de separação, não uso de CPU");
  SetText(LiveDevice,label);
 }
 private void RefreshSeparationTimer(){
  if(TimerLabel==null)return;
  if(!processClock.IsRunning){if(processClock.ElapsedMilliseconds>0)SetText(TimerLabel,(progressValue==100?T("Total time: ","Tempo totale: ","Tiempo total: ","Tempo total: "):T("Elapsed: ","Trascorso: ","Transcurrido: ","Decorrido: "))+TimeText(processClock.Elapsed.TotalSeconds));return;}
  string eta=phase=="saving"?T("saving…","salvataggio…","guardando…","gravando…"):phaseClock.IsRunning&&progressValue>0&&progressValue<99?"~"+TimeText(phaseClock.Elapsed.TotalSeconds*(100-progressValue)/progressValue):T("estimating…","stima…","estimando…","estimando…");
  SetText(TimerLabel,T("Elapsed ","Trascorso ","Transcurrido ","Decorrido ")+TimeText(processClock.Elapsed.TotalSeconds)+"  ·  "+T("Remaining ","Rimanente ","Restante ","Restante ")+eta);
 }
 private void RefreshExportTimer(){
  if(ExportTime==null||!exportClock.IsRunning)return;
  if(ExportTime.Visibility!=Visibility.Visible)ShowProgressPanel(ExportTime);
  string eta=exportProcessed>0&&exportTotal>exportProcessed?"~"+TimeText(Math.Max(0,exportClock.Elapsed.TotalSeconds*(exportTotal-exportProcessed)/exportProcessed)):T("estimating…","stima…","estimando…","estimando…");
  SetText(ExportTime,T("Elapsed ","Trascorso ","Transcurrido ","Decorrido ")+TimeText(exportClock.Elapsed.TotalSeconds)+" · "+T("Remaining ","Rimanente ","Restante ","Restante ")+eta);
 }
 private void FinishExportTimer(){
  exportClock.Stop();if(ExportTime==null)return;
  ExportTime.Visibility=Visibility.Visible;SetText(ExportTime,T("Total time: ","Tempo totale: ","Tiempo total: ","Tempo total: ")+TimeText(exportClock.Elapsed.TotalSeconds));
  FadeCompletedProgress(ExportProgressPanel);FadeCompletedProgress(ExportTime);
 }
}