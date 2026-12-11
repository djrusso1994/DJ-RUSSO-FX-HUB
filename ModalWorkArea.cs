using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
namespace DJRussoFXHub;

// Keep dialog geometry in native screen pixels, so mixed-DPI monitors and the
// taskbar are respected. WPF still owns measurement and internal scrolling.
internal sealed class ModalWorkArea:IDisposable{
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect{public int left,top,right,bottom;}
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPos(IntPtr hwnd,IntPtr insertAfter,int x,int y,int cx,int cy,uint flags);
    private readonly Window dialog;
    private readonly Window? owner;
    private readonly double originalMaxWidth,originalMaxHeight;
    private bool disposed,pending;
    private bool adaptive;
    private ModalWorkArea(Window dialog,Window? owner){
        this.dialog=dialog;this.owner=owner;originalMaxWidth=dialog.MaxWidth;originalMaxHeight=dialog.MaxHeight;
        adaptive=dialog.SizeToContent!=SizeToContent.Manual;
        dialog.SourceInitialized+=SourceReady;dialog.SizeChanged+=SizeChanged;dialog.ContentRendered+=Rendered;dialog.Closed+=Closed;
        Schedule();
    }
    internal static ModalWorkArea Track(Window dialog,Window? owner)=>new(dialog,owner);
    private void SourceReady(object? sender,EventArgs e)=>Schedule();
    private void SizeChanged(object sender,SizeChangedEventArgs e)=>Schedule();
    private void Rendered(object? sender,EventArgs e)=>Schedule();
    private void Closed(object? sender,EventArgs e)=>Dispose();
    private void Schedule(){
        if(disposed||pending||dialog.Dispatcher.HasShutdownStarted)return;
        pending=true;
        dialog.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            pending=false;if(!disposed)FitAndPosition();
        }));
    }
    private void FitAndPosition(){
        if(!dialog.IsVisible)return;
        try{
            var hwnd=new WindowInteropHelper(dialog).Handle;if(hwnd==IntPtr.Zero||!GetWindowRect(hwnd,out var rect))return;
            var ownerHandle=owner==null?IntPtr.Zero:new WindowInteropHelper(owner).Handle;
            var screen=System.Windows.Forms.Screen.FromHandle(ownerHandle!=IntPtr.Zero?ownerHandle:hwnd);
            var work=screen.WorkingArea;var dpi=VisualTreeHelper.GetDpi(dialog);
            int pad=Math.Max(8,(int)Math.Round(12*dpi.DpiScaleY));
            int left=work.Left+pad,top=work.Top+pad,right=work.Right-pad,bottom=work.Bottom-pad;
            int usableWidth=Math.Max(1,right-left),usableHeight=Math.Max(1,bottom-top);
            double maxW=Math.Min(originalMaxWidth,usableWidth/dpi.DpiScaleX),maxH=Math.Min(originalMaxHeight,usableHeight/dpi.DpiScaleY);
            dialog.MinWidth=Math.Min(dialog.MinWidth,maxW);dialog.MinHeight=Math.Min(dialog.MinHeight,maxH);
            if(Math.Abs(dialog.MaxWidth-maxW)>.5)dialog.MaxWidth=maxW;
            if(Math.Abs(dialog.MaxHeight-maxH)>.5)dialog.MaxHeight=maxH;
            // Keep the content's measurement finite even when SizeToContent requests infinite height.
            if(adaptive&&dialog.Content is FrameworkElement root){
                if(double.IsPositiveInfinity(root.MaxHeight)||root.MaxHeight>maxH)root.MaxHeight=maxH;
                if(double.IsPositiveInfinity(root.MaxWidth)||root.MaxWidth>maxW)root.MaxWidth=maxW;
            }
            int width=Math.Min(usableWidth,Math.Max(1,rect.right-rect.left)),height=Math.Min(usableHeight,Math.Max(1,rect.bottom-rect.top));
            int x=rect.left,y=rect.top;
            if(adaptive){
                var anchor=work;
                if(ownerHandle!=IntPtr.Zero&&GetWindowRect(ownerHandle,out var parent)&&parent.right>parent.left&&parent.bottom>parent.top)
                    anchor=System.Drawing.Rectangle.FromLTRB(parent.left,parent.top,parent.right,parent.bottom);
                x=anchor.Left+(anchor.Width-width)/2;y=anchor.Top+(anchor.Height-height)/2;
            }
            x=Math.Clamp(x,left,right-width);y=Math.Clamp(y,top,bottom-height);
            bool resize=width!=rect.right-rect.left||height!=rect.bottom-rect.top;
            if(resize||x!=rect.left||y!=rect.top)SetWindowPos(hwnd,IntPtr.Zero,x,y,width,height,0x0010u|0x0004u|0x0200u|(resize?0u:0x0001u));
        }catch(InvalidOperationException ex){HubPerformanceTrace.Error("modal.bounds",ex);}
        catch(System.ComponentModel.Win32Exception ex){HubPerformanceTrace.Error("modal.bounds",ex);}
    }
    public void Dispose(){
        if(disposed)return;disposed=true;dialog.SourceInitialized-=SourceReady;dialog.SizeChanged-=SizeChanged;dialog.ContentRendered-=Rendered;dialog.Closed-=Closed;
    }
}
