using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Globalization;
using System.Windows.Media;

namespace VocalRemoverX;
public partial class MainWindow{
 [StructLayout(LayoutKind.Sequential)] private struct P{public int X,Y;}
 [StructLayout(LayoutKind.Sequential)] private struct R{public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo{public int Size;public R Monitor,Work;public uint Flags;}
 [StructLayout(LayoutKind.Sequential)] private struct MinMax{public P Reserved,MaxSize,MaxPosition,MinTrack,MaxTrack;}
 [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Auto)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
 [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool EnableWindow(IntPtr hwnd,bool enabled);
 private bool resizingWindow,transitioningWindow;private readonly System.Windows.Threading.DispatcherTimer transitionTimer=new(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(180)};private string? measuredHistoryLabel;private double measuredHistoryWidth;
 private void ConfigureNativeWindow(){
  transitionTimer.Tick+=(_,_)=>{transitionTimer.Stop();transitioningWindow=false;UpdateResponsiveLayout();ApplyEffects();HubPerformanceTrace.Mark("window.transition.settled");};Closed+=(_,_)=>transitionTimer.Stop();
  SourceInitialized+=(_,_)=>{var source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);source?.AddHook(WindowMessage);};
  StateChanged+=(_,_)=>{BeginWindowTransition();if(System.Windows.Shell.WindowChrome.GetWindowChrome(this) is { } chrome){var radius=WindowState==WindowState.Maximized?new CornerRadius(0):new CornerRadius(14);if(chrome.CornerRadius!=radius)chrome.CornerRadius=radius;}UpdateResponsiveLayout();if(MaxButton!=null)MaxButton.ToolTip=WindowState==WindowState.Maximized?T("Restore","Ripristina","Restaurar","Restaurar"):T("Maximize","Massimizza","Maximizar","Maximizar");};
 }
 private void BeginWindowTransition(){
  transitionTimer.Stop();if(!transitioningWindow){transitioningWindow=true;HubPerformanceTrace.Mark("window.transition.begin");LiquidHover.ClearAll(this);ClickParticles.ClearTransient();ApplyEffects();}transitionTimer.Start();
 }
 private IntPtr WindowMessage(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
  if(message==0x231)SetResizeMode(true);else if(message==0x232)SetResizeMode(false);
  if(message==0x24){var monitor=MonitorFromWindow(hwnd,2);var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
   if(monitor!=IntPtr.Zero&&GetMonitorInfo(monitor,ref info)){var data=Marshal.PtrToStructure<MinMax>(lp);
    data.MaxPosition=new P{X=info.Work.Left-info.Monitor.Left,Y=info.Work.Top-info.Monitor.Top};
    data.MaxSize=new P{X=info.Work.Right-info.Work.Left,Y=info.Work.Bottom-info.Work.Top};
    data.MinTrack=new P{X=Math.Min(data.MinTrack.X,data.MaxSize.X),Y=Math.Min(data.MinTrack.Y,data.MaxSize.Y)};
    Marshal.StructureToPtr(data,lp,false);handled=true;}
  }return IntPtr.Zero;
 }
 internal void SetResizeMode(bool active){if(resizingWindow==active)return;resizingWindow=active;HubPerformanceTrace.Mark(active?"resize.begin":"resize.end");Wave.SetInteractiveResize(active);if(active){LiquidHover.ClearAll(this);ClickParticles.ClearTransient();}else UpdateResponsiveLayout();ApplyEffects();}
 private void UpdateResponsiveLayout(){
  using var trace=HubPerformanceTrace.Measure("resize.layout");
  if(StemRow==null||HeaderLogo==null||Stems==null||ProcessPanel==null||ImportPanel==null)return;
  double h=ActualHeight,w=ActualWidth;UpdateHistoryWidth();HubPerformanceTrace.Metric("resize.width",w);HubPerformanceTrace.Metric("resize.height",h);
  double logoHeight=h>880?88:h>760?76:h>700?58:45;
  if(HeaderLogo.Height!=logoHeight)HeaderLogo.Height=logoHeight;
  var padding=new Thickness(h<760?8:12);if(ImportPanel.Padding!=padding)ImportPanel.Padding=padding;
  var margin=new Thickness(0,h<760?4:8,0,h<760?4:8);if(ProcessPanel.Margin!=margin)ProcessPanel.Margin=margin;
  double modeWidth=w<920?250:310,deviceWidth=w<920?172:205;if(Mode.Width!=modeWidth)Mode.Width=modeWidth;if(Device.Width!=deviceWidth)Device.Width=deviceWidth;
  if(TransportGrid!=null&&MasterVolumePanel!=null){
   bool compact=w<950;int rows=compact?2:1;if(TransportGrid.Rows!=rows)TransportGrid.Rows=rows;
   var dock=compact?Dock.Bottom:Dock.Right;if(DockPanel.GetDock(MasterVolumePanel)!=dock)DockPanel.SetDock(MasterVolumePanel,dock);
   var volumeMargin=compact?new Thickness(0,6,0,0):new Thickness(16,0,0,0);if(MasterVolumePanel.Margin!=volumeMargin)MasterVolumePanel.Margin=volumeMargin;
   var alignment=compact?HorizontalAlignment.Right:HorizontalAlignment.Stretch;if(MasterVolumePanel.HorizontalAlignment!=alignment)MasterVolumePanel.HorizontalAlignment=alignment;
  }
  int count=Stems.Items.Count;double desired=count<=2?124:248;
  double budget=Math.Max(124,h-(w<950?555:465)-(SeparationProgressPanel.Visibility==Visibility.Visible?36:0)-(ExportProgressPanel.Visibility==Visibility.Visible?34:0));
  double height=count<=2?124:Math.Min(desired,budget);
  var stemHeight=count==0?new GridLength(0):new GridLength(height);if(StemRow.Height!=stemHeight)StemRow.Height=stemHeight;if(StemRow.MaxHeight!=248)StemRow.MaxHeight=248;
  if(Stems.MaxHeight!=248)Stems.MaxHeight=248;
  var scrollbar=count<=2||height>=desired?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;if(ScrollViewer.GetVerticalScrollBarVisibility(Stems)!=scrollbar)ScrollViewer.SetVerticalScrollBarVisibility(Stems,scrollbar);
  var visibility=count==0?Visibility.Collapsed:Visibility.Visible;if(Stems.Visibility!=visibility)Stems.Visibility=visibility;
 }
 private void UpdateHistoryWidth(){
  if(History==null||HistoryDock==null)return;
  string label=(History.SelectedItem as StemSession)?.Label??"";
  if(measuredHistoryLabel!=label){measuredHistoryLabel=label;var text=new FormattedText(label,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(History.FontFamily,History.FontStyle,History.FontWeight,History.FontStretch),12,Brushes.White,VisualTreeHelper.GetDpi(this).PixelsPerDip);measuredHistoryWidth=text.WidthIncludingTrailingWhitespace;}
  double available=HistoryHeader.ActualWidth>0?HistoryHeader.ActualWidth:Math.Max(0,ActualWidth-100);
  double maximum=Math.Max(190,Math.Min(450,available-170));
  double width=Math.Clamp(Math.Ceiling(measuredHistoryWidth+48),190,maximum);
  if(Math.Abs(History.Width-width)>.5)History.Width=width;
  string tip=string.IsNullOrEmpty(label)?T("Previous separations","Separazioni precedenti","Separaciones anteriores","Separações anteriores"):label;if(!Equals(History.ToolTip,tip))History.ToolTip=tip;
 }
 internal void LockAnalyzerOwner(bool locked,bool blur){
  if(!IsLoaded)return;Surface.Effect=locked&&blur?new System.Windows.Media.Effects.BlurEffect{Radius=6}:null;
  Surface.IsHitTestVisible=!locked;AllowDrop=!locked;
  if(locked){LiquidHover.ClearAll(this);ClickParticles.ClearTransient();}
  EnableWindow(new WindowInteropHelper(this).Handle,!locked);
  ApplyEffects();
 }
}