using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Shell;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace DJRussoFXHub;

// Dedicated, non-layered window using the same public WebView2 control as Social.
// Native renderer failures are isolated from the main HUB process.
internal sealed class RemixPreviewWindow:Window{
    private readonly string id,language;
    private readonly int parentId;
    private readonly long parentStart;
    private readonly TextBlock status;
    private readonly Grid playerArea;
    private readonly DispatcherTimer parentWatch=new(){Interval=TimeSpan.FromMilliseconds(500)};
    private WebView2? browser;
    private bool closed;
    private const string Host="djrussofxhub.example";
    private const double FrameRadius=12;
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    private void ApplyNativeFrame(Color background){
        // Keep a normal opaque HWND for the proven classic WebView2 renderer.
        // On Windows 11 suppress the default bright DWM border; the WPF frame
        // supplies the only visible outline. Older Windows uses WindowChrome.
        try{
            var hwnd=new WindowInteropHelper(this).Handle;
            int dark=1;
            if(DwmSetWindowAttribute(hwnd,20,ref dark,4)!=0)DwmSetWindowAttribute(hwnd,19,ref dark,4);
            if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)){
                int none=unchecked((int)0xFFFFFFFE);
                DwmSetWindowAttribute(hwnd,34,ref none,4);
                int caption=background.R|(background.G<<8)|(background.B<<16);
                DwmSetWindowAttribute(hwnd,35,ref caption,4);
                // WindowChrome supplies the single DPI-aware native rounded region.
                // Do not ask DWM to apply a second, differently sized corner mask.
                int corners=1;
                DwmSetWindowAttribute(hwnd,33,ref corners,4);
            }
        }catch{}
    }
    private string L(string en,string it,string es,string fr,string de)=>language switch{"it"=>it,"es"=>es,"fr"=>fr,"de"=>de,_=>en};
    private static string LogFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","FXHub");
    private static void Log(string message){try{Directory.CreateDirectory(LogFolder);File.WriteAllText(Path.Combine(LogFolder,"remix-player-last-error.txt"),DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture)+" "+message);}catch{}}
    internal static bool TryOpen(string[] args){
        if(args.Length!=7||!Regex.IsMatch(args[1],@"\A[A-Za-z0-9_-]{11}\z")||args[2].Length>250||!int.TryParse(args[5],out int pid)||pid<=0||!long.TryParse(args[6],out long started))return false;
        try{
            var window=new RemixPreviewWindow(args[1],args[2],args[3],args[4],pid,started);
            if(!window.ParentAlive())return false;
            Application.Current.MainWindow=window;window.Show();return true;
        }catch(Exception ex){Log(ex.GetType().Name+" startup");return false;}
    }
    private bool ParentAlive(){
        try{using var p=Process.GetProcessById(parentId);return !p.HasExited&&p.StartTime.ToUniversalTime().Ticks==parentStart;}catch{return false;}
    }
    private RemixPreviewWindow(string videoId,string track,string lang,string theme,int pid,long started){
        id=videoId;language=lang;parentId=pid;parentStart=started;
        Color bg=theme=="light"?Color.FromRgb(237,241,248):theme=="dark"?Color.FromRgb(17,20,27):Color.FromRgb(9,12,25);
        Color panel=theme=="light"?Colors.White:theme=="dark"?Color.FromRgb(34,41,54):Color.FromRgb(21,26,48);
        Color fg=theme=="light"?Color.FromRgb(20,36,58):Color.FromRgb(242,245,255);
        Color accent=theme=="light"?Color.FromRgb(52,118,215):Color.FromRgb(163,106,255);
        Color cyan=theme=="light"?Color.FromRgb(23,75,128):Color.FromRgb(125,239,255);
        Title="DJ RUSSO · YouTube";Width=620;Height=435;MinWidth=380;MinHeight=300;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;WindowStyle=WindowStyle.None;
        AllowsTransparency=false;ResizeMode=ResizeMode.CanResize;ShowInTaskbar=true;
        Background=new SolidColorBrush(bg);Foreground=new SolidColorBrush(fg);
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(FrameRadius),UseAeroCaptionButtons=false});
        SourceInitialized+=(_,_)=>ApplyNativeFrame(bg);
        Loaded+=(_,_)=>ApplyNativeFrame(bg);
        UseLayoutRounding=true;SnapsToDevicePixels=true;
        // Match the WPF outline to the same radius used by the native HWND.
        // The standard WebView2 is an HWND child: WPF Clip alone cannot round it.
        // Keep the entire video surface inset from the native rounded frame.
        var outer=new Border{CornerRadius=new CornerRadius(FrameRadius),BorderBrush=new SolidColorBrush(accent),BorderThickness=new Thickness(1),Padding=new Thickness(14),Background=new SolidColorBrush(bg),SnapsToDevicePixels=true};
        var root=new DockPanel();outer.Child=root;Content=outer;
        var header=new DockPanel{Background=new SolidColorBrush(panel)};
        var headerFrame=new Border{CornerRadius=new CornerRadius(7),Background=new SolidColorBrush(panel),Margin=new Thickness(0,0,0,12),Child=header};
        header.Background=Brushes.Transparent;
        DockPanel.SetDock(headerFrame,Dock.Top);root.Children.Add(headerFrame);
        var close=new Button{Width=36,Height=34,Margin=new Thickness(8,3,3,3),Background=new SolidColorBrush(panel),Foreground=new SolidColorBrush(cyan),BorderBrush=new SolidColorBrush(accent),Content=new System.Windows.Shapes.Path{Data=Geometry.Parse("M3,3 L15,15 M15,3 L3,15"),Stroke=new SolidColorBrush(cyan),StrokeThickness=2,Width=16,Height=16,Stretch=Stretch.Uniform},ToolTip=L("Close player","Chiudi player","Cerrar reproductor","Fermer le lecteur","Player schließen")};
        LiquidHover.SetEnabled(close,false);close.Click+=(_,_)=>Close();DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
        var heading=new TextBlock{Text="DJ RUSSO · "+track,TextWrapping=TextWrapping.Wrap,FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=new SolidColorBrush(cyan),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,6,6,6)};
        // Last-child-fill creates a full-width drag target, including blank
        // space after the title. Close is outside the drag surface; video input
        // and resize edges remain independent.
        var dragSurface=new Border{Background=Brushes.Transparent,Child=heading,MinHeight=42};
        header.Children.Add(dragSurface);
        dragSurface.MouseLeftButtonDown+=(_,e)=>{
            if(e.ChangedButton!=System.Windows.Input.MouseButton.Left||e.ButtonState!=System.Windows.Input.MouseButtonState.Pressed)return;
            e.Handled=true;
            try{DragMove();}catch(InvalidOperationException){}
        };
        status=new TextBlock{Text=L("Loading YouTube…","Caricamento YouTube…","Cargando YouTube…","Chargement YouTube…","YouTube wird geladen…"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,8),Foreground=new SolidColorBrush(cyan)};
        DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);
        playerArea=new Grid{Background=Brushes.Black,MinHeight=200};
        var videoFrame=new Border{BorderBrush=new SolidColorBrush(accent){Opacity=.32},BorderThickness=new Thickness(1),Background=Brushes.Black,Padding=new Thickness(1),Child=playerArea,SnapsToDevicePixels=true};
        root.Children.Add(videoFrame);
        parentWatch.Tick+=(_,_)=>{if(!ParentAlive())Close();};
        Loaded+=async (_,_)=>{parentWatch.Start();await InitializePlayer();};
        Closed+=(_,_)=>{closed=true;parentWatch.Stop();var old=browser;browser=null;try{old?.Dispose();}catch{}};
    }
    private void Fail(string reason){
        Log(reason);if(closed)return;
        status.Text=L("YouTube player unavailable. Close and reopen the player.","Player YouTube non disponibile. Chiudi e riapri il player.","Reproductor YouTube no disponible. Cierra y vuelve a abrir.","Lecteur YouTube indisponible. Fermez et rouvrez.","YouTube-Player nicht verfügbar. Schließen und erneut öffnen.");
        status.Visibility=Visibility.Visible;
    }
    private async System.Threading.Tasks.Task InitializePlayer(){
        try{
            if(closed)return;
            var web=new WebView2{DefaultBackgroundColor=System.Drawing.Color.Black};browser=web;playerArea.Children.Add(web);
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(LogFolder,"RemixYouTubeClassic"));
            if(closed)return;
            await web.EnsureCoreWebView2Async(env);if(closed)return;
            var core=web.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;
            core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.NewWindowRequested+=(_,e)=>e.Handled=true;
            string origin="https://"+Host,file="remix-"+id+".html",page=origin+"/"+file;
            core.NavigationStarting+=(_,e)=>{if(e.Uri!=page)e.Cancel=true;};
            core.ProcessFailed+=(_,e)=>{string reason="WebView2 "+e.ProcessFailedKind;Dispatcher.BeginInvoke(new Action(()=>Fail(reason)));};
            core.NavigationCompleted+=(_,e)=>{if(closed)return;if(e.IsSuccess)status.Visibility=Visibility.Collapsed;else Fail("Navigation "+e.WebErrorStatus);};
            string local=Path.Combine(LogFolder,"RemixPlayerClassicPage");Directory.CreateDirectory(local);
            string html="<!doctype html><html><head><meta charset='utf-8'><meta name='referrer' content='strict-origin-when-cross-origin'><style>html,body,iframe{margin:0;width:100%;height:100%;border:0;background:#000;overflow:hidden}</style></head><body><iframe title='DJ Russo original track' referrerpolicy='strict-origin-when-cross-origin' allow='encrypted-media; picture-in-picture; fullscreen' allowfullscreen src='https://www.youtube.com/embed/"+id+"?autoplay=0&amp;playsinline=1&amp;origin="+Uri.EscapeDataString(origin)+"'></iframe></body></html>";
            File.WriteAllText(Path.Combine(local,file),html,Encoding.UTF8);
            core.SetVirtualHostNameToFolderMapping(Host,local,CoreWebView2HostResourceAccessKind.DenyCors);
            core.AddWebResourceRequestedFilter("https://www.youtube.com/embed/*",CoreWebView2WebResourceContext.Document);
            core.WebResourceRequested+=(_,e)=>{if(e.Request.Uri.StartsWith("https://www.youtube.com/embed/",StringComparison.OrdinalIgnoreCase))e.Request.Headers.SetHeader("Referer",origin+"/");};
            core.Navigate(page);
        }catch(Exception ex){Fail(ex.GetType().Name+" initialization");}
    }
}
