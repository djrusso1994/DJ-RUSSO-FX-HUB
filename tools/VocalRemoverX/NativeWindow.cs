using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;

namespace VocalRemoverX;
public partial class MainWindow{
 [StructLayout(LayoutKind.Sequential)] private struct P{public int X,Y;}
 [StructLayout(LayoutKind.Sequential)] private struct R{public int Left,Top,Right,Bottom;}
 [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo{public int Size;public R Monitor,Work;public uint Flags;}
 [StructLayout(LayoutKind.Sequential)] private struct MinMax{public P Reserved,MaxSize,MaxPosition,MinTrack,MaxTrack;}
 [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Auto)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
 [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool EnableWindow(IntPtr hwnd,bool enabled);
 private void ConfigureNativeWindow(){
  SourceInitialized+=(_,_)=>{var source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);source?.AddHook(WindowMessage);};
  StateChanged+=(_,_)=>{UpdateResponsiveLayout();if(MaxButton!=null)MaxButton.ToolTip=WindowState==WindowState.Maximized?T("Restore","Ripristina","Restaurar","Restaurar"):T("Maximize","Massimizza","Maximizar","Maximizar");};
 }
 private IntPtr WindowMessage(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
  if(message==0x24){var monitor=MonitorFromWindow(hwnd,2);var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
   if(monitor!=IntPtr.Zero&&GetMonitorInfo(monitor,ref info)){var data=Marshal.PtrToStructure<MinMax>(lp);
    data.MaxPosition=new P{X=info.Work.Left-info.Monitor.Left,Y=info.Work.Top-info.Monitor.Top};
    data.MaxSize=new P{X=info.Work.Right-info.Work.Left,Y=info.Work.Bottom-info.Work.Top};
    data.MinTrack=new P{X=Math.Min(data.MinTrack.X,data.MaxSize.X),Y=Math.Min(data.MinTrack.Y,data.MaxSize.Y)};
    Marshal.StructureToPtr(data,lp,false);handled=true;}
  }return IntPtr.Zero;
 }
 private void UpdateResponsiveLayout(){
  if(StemRow==null||HeaderLogo==null||Stems==null||ProcessPanel==null||ImportPanel==null)return;
  double h=ActualHeight;
  HeaderLogo.Height=h>880?88:h>760?76:h>680?58:45;
  ImportPanel.Padding=new Thickness(h<760?8:12);
  ProcessPanel.Margin=new Thickness(0,h<760?4:8,0,h<760?4:8);
  int count=Stems.Items.Count;double desired=count<=2?98:198;double available=Math.Max(88,h-(h>760?585:490));StemRow.Height=count==0?new GridLength(0):new GridLength(Math.Min(desired,available));
  StemRow.MaxHeight=count<=2?110:220;
  Stems.Visibility=count==0?Visibility.Collapsed:Visibility.Visible;
 }
 internal void LockAnalyzerOwner(bool locked,bool blur){
  if(!IsLoaded)return;Surface.Effect=locked&&blur?new System.Windows.Media.Effects.BlurEffect{Radius=6}:null;
  Surface.IsHitTestVisible=!locked;AllowDrop=!locked;
  if(locked){LiquidHover.ClearAll(this);ClickParticles.ClearTransient();}
  EnableWindow(new WindowInteropHelper(this).Handle,!locked);
  ApplyEffects();
 }
}