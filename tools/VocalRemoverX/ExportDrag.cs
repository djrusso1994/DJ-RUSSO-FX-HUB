using System.IO;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace VocalRemoverX;
public partial class MainWindow{
 private Point exportOriginScreen;
 private bool exportAllArmed,exportGestureArmed,exportOwnCapture;
 private FrameworkElement? exportSource;
 private string? exportGestureFormat;
 internal bool ExportGestureActive=>exportGestureArmed||internalDrag;
 private void ConfigureExportDrag(){
  AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(ExportPointerDown),true);
  AddHandler(Mouse.PreviewMouseMoveEvent,new MouseEventHandler(ExportPointerMove),true);
  AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(ExportPointerUp),true);
  Deactivated+=(_,_)=>{if(!internalDrag)ResetExportGesture();};
  LostMouseCapture+=(_,_)=>{if(exportOwnCapture&&!internalDrag)ResetExportGesture();};
 }
 private static DependencyObject? DragParent(DependencyObject node)=>node is Visual or System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(node):node is FrameworkContentElement f?f.Parent:LogicalTreeHelper.GetParent(node);
 private void ExportPointerDown(object sender,MouseButtonEventArgs args){
  if(args.ChangedButton!=MouseButton.Left||internalDrag)return;
  ResetExportGesture();
  if(isBusy||analyzerRunning||SettingsOverlay.Visibility==Visibility.Visible)return;
  bool handle=false;StemItem? item=null;FrameworkElement? source=null;
  for(var node=args.OriginalSource as DependencyObject;node!=null;node=DragParent(node)){
   if(ReferenceEquals(node,DragAll)){source=DragAll;exportAllArmed=true;break;}
   if(node is Border border&&Equals(border.Tag,"StemDragHandle"))handle=true;
   if(node is Slider or Thumb or ScrollBar or ButtonBase)return;
   if(node is ListBoxItem tile&&ItemsControl.ItemsControlFromItemContainer(tile)==Stems){item=tile.Content as StemItem;source=tile;break;}
   if(ReferenceEquals(node,Stems)||ReferenceEquals(node,this))break;
  }
  if(source==null||(!exportAllArmed&&item==null))return;
  if(exportAllArmed?!CanDragAll():!TryExportPath(item!,out _)){ExportStatus.Text=preparingExport?WaitExportText():T("Export not ready","Esportazione non pronta","Exportación no lista","Exportação não pronta");if(lastExportError!=null)ExportStatus.ToolTip=lastExportError;ResetExportGesture();return;}
  draggedStem=item;exportSource=source;exportGestureFormat=SelectedExport;exportOriginScreen=PointToScreen(args.GetPosition(this));exportGestureArmed=true;
  // A dedicated handle captures the pointer even if it leaves the tile immediately.
  // Normal clicks on the tile continue to select/preview, and mixer controls are untouched.
  if(!exportAllArmed&&item!=null&&!handle){Stems.SelectedItem=item;if(args.ClickCount==2){ResetExportGesture();if(!playing)PreviewClick(sender,args);args.Handled=true;return;}}
  args.Handled=true;
  exportOwnCapture=Mouse.Capture(this,CaptureMode.SubTree);
 }
 private void ExportPointerMove(object sender,MouseEventArgs args){
  if(!exportGestureArmed||internalDrag)return;
  if(args.LeftButton!=MouseButtonState.Pressed||isBusy||analyzerRunning||exportGestureFormat!=SelectedExport){ResetExportGesture();return;}
  var point=PointToScreen(args.GetPosition(this));var dpi=VisualTreeHelper.GetDpi(this);
  if(Math.Abs(point.X-exportOriginScreen.X)<SystemParameters.MinimumHorizontalDragDistance*dpi.DpiScaleX&&Math.Abs(point.Y-exportOriginScreen.Y)<SystemParameters.MinimumVerticalDragDistance*dpi.DpiScaleY)return;
  var items=exportAllArmed?Stems.Items.OfType<StemItem>().Where(i=>SelectedExport!="mid"||TryExportPath(i,out _)).ToArray():draggedStem is StemItem item?new[]{item}:Array.Empty<StemItem>();
  ResetExportGesture();args.Handled=true;
  if(items.Length>0)DragExport(this,items);
 }
 private void ExportPointerUp(object sender,MouseButtonEventArgs args){if(args.ChangedButton==MouseButton.Left)ResetExportGesture();}
 private void ResetExportGesture(){
  var source=exportSource;bool release=exportOwnCapture;
  exportGestureArmed=false;exportAllArmed=false;exportOwnCapture=false;exportSource=null;exportGestureFormat=null;draggedStem=null;
  if(release&&ReferenceEquals(Mouse.Captured,this))Mouse.Capture(null);
 }
 private void DragFiles(DependencyObject source,string[] paths){
  if(internalDrag||paths.Length==0)return;
  var valid=paths.Where(File.Exists).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  if(valid.Length==0)return;
  var data=ExportDropPayload.Create(valid);
  internalDrag=true;
  try{
   LiquidHover.ClearAll(this);ClickParticles.ClearTransient();
   var effect=DragDrop.DoDragDrop(this,data,DragDropEffects.Copy);if(effect==DragDropEffects.None)System.Diagnostics.Debug.WriteLine("Export drag cancelled or rejected by target.");
  }catch(Exception ex){
   System.Diagnostics.Debug.WriteLine(ex);
   ExportStatus.Text=T("Drag failed. Try Save instead.","Trascinamento non riuscito. Prova Salva.","Error al arrastrar. Prueba Guardar.","Falha ao arrastar. Tente Salvar.");
  }finally{internalDrag=false;ResetExportGesture();}
 }
}