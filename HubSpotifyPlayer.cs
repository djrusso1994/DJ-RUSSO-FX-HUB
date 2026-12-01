using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private const string SpotifyArtistUrl = "https://open.spotify.com/artist/28SM1PdeOuqBvbv9VMPg8S";
    private const string SpotifyEmbedUrl = "https://open.spotify.com/embed/artist/28SM1PdeOuqBvbv9VMPg8S";
    private const string YouTubeChannelUrl = "https://www.youtube.com/channel/UC1y_SO9kqFkQrTOY0KWahGA";
    private const string YouTubeEmbedUrl = "https://www.youtube.com/embed/videoseries?list=UU1y_SO9kqFkQrTOY0KWahGA&autoplay=0&playsinline=1";
    private const string YouTubeReferrer = "https://github.com/djrusso1994/DJ-RUSSO-FX-HUB";
    private enum SocialKind { Spotify, YouTube, Beatport, TikTok, AppleMusic }
    private const string SocialHost="djrussofxhub.example";
    private readonly System.Collections.Generic.Dictionary<SocialKind,Func<System.Threading.Tasks.Task>> closeSocial=new();
    private bool switchingSocial,closingSocial;
    private readonly System.Collections.Generic.Dictionary<SocialKind,Window> socialPlayers=new();
    private readonly System.Collections.Generic.HashSet<SocialKind> playingSocial=new();
    private bool ExternalAudioPlaying=>playingSocial.Count>0;
    private void SetSocialAudioPlaying(SocialKind kind,bool playing)
    {
        if(!playing){playingSocial.Remove(kind);return;}
        playingSocial.Add(kind);
        foreach(var pair in new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<SocialKind,Window>>(socialPlayers))
            if(pair.Key!=kind)pair.Value.Close();
        if(!startupFinished)FinishIntro(false);
        chipPlayer.Pause();chipTimer.Stop();chipPaused=true;SetChipPlaying(false);
    }
    private void InitializeSpotifyHover()
    {
        LoadSocialPositions();
        AttachSocialHover(SpotifySocialButton,SocialKind.Spotify);
        AttachSocialHover(YouTubeSocialButton,SocialKind.YouTube);
        AttachSocialHover(BeatportSocialButton,SocialKind.Beatport);
        AttachSocialHover(TikTokSocialButton,SocialKind.TikTok);
        AttachSocialHover(AppleMusicSocialButton,SocialKind.AppleMusic);
        Closing+=(_,_)=>closingSocial=true;
    }
    private void AttachSocialHover(Button button,SocialKind kind)
    {
        bool Exists()=>socialPlayers.ContainsKey(kind);
        var hover=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(550)};
        hover.Tick+=async (_,_)=>{hover.Stop();if(button.IsMouseOver&&IsVisible&&WindowState!=WindowState.Minimized&&!Exists())await SwitchSocialPlayer(kind,button);};
        button.MouseEnter+=(_,_)=>{if(!Exists())hover.Start();};
        button.MouseLeave+=(_,_)=>hover.Stop();
        button.PreviewMouseLeftButtonDown+=(_,_)=>hover.Stop();
        Closed+=(_,_)=>{hover.Stop();if(socialPlayers.TryGetValue(kind,out var window))window.Close();};
    }
    private async System.Threading.Tasks.Task SwitchSocialPlayer(SocialKind kind,Button button)
    {
        if(switchingSocial||closingSocial)return;
        switchingSocial=true;
        try
        {
            foreach(var close in new System.Collections.Generic.List<Func<System.Threading.Tasks.Task>>(closeSocial.Values))await close();
            if(!closingSocial&&button.IsMouseOver&&IsVisible&&WindowState!=WindowState.Minimized)OpenSocialPlayer(kind,button);
        }
        finally{switchingSocial=false;}
    }
    private static bool IsSocialUrl(string url,SocialKind kind)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!=Uri.UriSchemeHttps)return false;
        string host=uri.Host;
        string domain=kind switch{SocialKind.Spotify=>"spotify.com",SocialKind.Beatport=>"beatport.com",SocialKind.TikTok=>"tiktok.com",SocialKind.AppleMusic=>"apple.com",_=>"youtube.com"};
        return host.Equals(domain,StringComparison.OrdinalIgnoreCase)||host.EndsWith("."+domain,StringComparison.OrdinalIgnoreCase)||((kind==SocialKind.YouTube)&&host.Equals("youtu.be",StringComparison.OrdinalIgnoreCase));
    }
    private static void OpenSocialBrowser(string url,SocialKind kind)
    {
        if(!IsSocialUrl(url,kind))return;
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{}
    }
    private Button SpotifyChromeButton(object content,Brush foreground,Brush background,Brush stroke)
    {
        var button=new Button{Content=content,Foreground=foreground,Background=background,BorderBrush=stroke,BorderThickness=new Thickness(1),FontFamily=FontFamily,FontSize=14,FontWeight=FontWeights.SemiBold,Cursor=System.Windows.Input.Cursors.Hand};
        var template=new ControlTemplate(typeof(Button));
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        border.AppendChild(presenter);template.VisualTree=border;button.Template=template;
        button.MouseEnter+=(_,_)=>button.BorderBrush=foreground;
        button.MouseLeave+=(_,_)=>button.BorderBrush=stroke;
        LiquidHover.SetEnabled(button,true);
        return button;
    }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct SocialGlassMargins { public int Left,Right,Top,Bottom; }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll",EntryPoint="DwmSetWindowAttribute")]
    private static extern int SocialDwmAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll",EntryPoint="DwmExtendFrameIntoClientArea")]
    private static extern int SocialDwmExtend(IntPtr hwnd,ref SocialGlassMargins margins);
    private string SocialPositionsPath=>System.IO.Path.Combine(System.IO.Path.GetDirectoryName(PrefPath)!,"social-positions.json");
    private readonly System.Collections.Generic.Dictionary<string,double[]> socialPositions=new();
    private void LoadSocialPositions(){
        try{var saved=System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string,double[]>>(File.ReadAllText(SocialPositionsPath));if(saved!=null)foreach(var p in saved)if(p.Value is {Length:2}&&double.IsFinite(p.Value[0])&&double.IsFinite(p.Value[1]))socialPositions[p.Key]=p.Value;}catch{}
    }
    private void StoreSocialPosition(SocialKind kind,Window player){
        socialPositions[kind.ToString()]=new[]{player.Left,player.Top};
        try{Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SocialPositionsPath)!);File.WriteAllText(SocialPositionsPath,System.Text.Json.JsonSerializer.Serialize(socialPositions));}catch{}
    }
    private void EnableSocialAcrylic(Window player,LinearGradientBrush glass)
    {
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))return;
        try
        {
            var handle=new System.Windows.Interop.WindowInteropHelper(player).Handle;
            var source=System.Windows.Interop.HwndSource.FromHwnd(handle);
            if(source?.CompositionTarget==null)return;
            int dark=theme=="light"?0:1,backdrop=3,rounded=2; // The compositor alone owns the outer shape.
            SocialDwmAttribute(handle,20,ref dark,sizeof(int));
            SocialDwmAttribute(handle,33,ref rounded,sizeof(int));
            if(TryFindResource("AccentBrush") is SolidColorBrush accent){var c=accent.Color;int border=c.R|(c.G<<8)|(c.B<<16);SocialDwmAttribute(handle,34,ref border,sizeof(int));}
            if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22621)||SystemParameters.HighContrast||GraphicsProfile==0)return;
            if(SocialDwmAttribute(handle,38,ref backdrop,sizeof(int))!=0)return;
            var margins=new SocialGlassMargins{Left=-1,Right=-1,Top=-1,Bottom=-1};
            if(SocialDwmExtend(handle,ref margins)!=0)return;
            source.CompositionTarget.BackgroundColor=Colors.Transparent;
            player.Background=Brushes.Transparent;
            foreach(var stop in glass.GradientStops)
            {
                var c=stop.Color;stop.Color=Color.FromArgb((byte)(theme=="light"?244:GraphicsProfile==2?229:237),c.R,c.G,c.B);
            }
        }
        catch { /* Older or restricted systems keep the opaque themed glass. */ }
    }
    private async void OpenSocialPlayer(SocialKind kind,Button anchorButton)
    {
        if(socialPlayers.ContainsKey(kind))return;
        bool youtube=kind==SocialKind.YouTube, beatport=kind==SocialKind.Beatport, tiktok=kind==SocialKind.TikTok, apple=kind==SocialKind.AppleMusic;
        string name=kind switch{SocialKind.YouTube=>"YouTube",SocialKind.Beatport=>"Beatport",SocialKind.TikTok=>"TikTok",SocialKind.AppleMusic=>"Apple Music",_=>"Spotify"};
        string channel=youtube?YouTubeChannelUrl:anchorButton.Tag?.ToString()??SpotifyArtistUrl;
        double desiredWidth=youtube?560:beatport?590:tiktok?520:apple?510:420;
        double desiredHeight=youtube?425:beatport?385:tiktok?520:apple?440:490;
        var player = new Window
        {
            Owner = this, Title = name+" — DJ RUSSO", ShowInTaskbar = false, ShowActivated = false,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.Manual, Width = desiredWidth, Height = desiredHeight,
            FontFamily = FontFamily, UseLayoutRounding = true, SnapsToDevicePixels = true,
            Background = OpaquePanelBrush()
        };
        // A thin native glass frame keeps the standard DWM rounding path available.
        if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))System.Windows.Shell.WindowChrome.SetWindowChrome(player,new System.Windows.Shell.WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(0),GlassFrameThickness=new Thickness(1),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
        socialPlayers[kind]=player;
        player.Resources.MergedDictionaries.Add(Resources);
        var frame = new Border { Padding = new Thickness(12), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Background = OpaquePanelBrush() };
        frame.BorderBrush = (Brush)FindResource("AccentBrush");
        var dock = new DockPanel { LastChildFill = true };
        var brandColor=kind switch{SocialKind.YouTube=>Color.FromRgb(255,66,79),SocialKind.Beatport=>Color.FromRgb(151,207,16),SocialKind.TikTok=>Color.FromRgb(37,190,185),SocialKind.AppleMusic=>Color.FromRgb(250,82,108),_=>Color.FromRgb(30,215,96)};
        var green=new SolidColorBrush(brandColor);
        var fg=(Brush)FindResource("FgBrush");
        var accent=(Brush)FindResource("AccentBrush");
        var panelColor=(OpaquePanelBrush() as SolidColorBrush)?.Color??Color.FromRgb(25,28,47);
        var glass=new LinearGradientBrush{StartPoint=new Point(.14,0),EndPoint=new Point(.86,1)};
        Color Blend(Color c,double k)=>Color.FromRgb((byte)(panelColor.R*(1-k)+c.R*k),(byte)(panelColor.G*(1-k)+c.G*k),(byte)(panelColor.B*(1-k)+c.B*k));
        glass.GradientStops.Add(new GradientStop(Blend(Colors.White,theme=="light"?.08:.065),0));
        glass.GradientStops.Add(new GradientStop(Blend(brandColor,.075),.14));
        glass.GradientStops.Add(new GradientStop(panelColor,.55));
        glass.GradientStops.Add(new GradientStop(Blend((accent as SolidColorBrush)?.Color??brandColor,.09),1));
        // Fill the whole client area: no exposed wedges between WPF and the DWM edge.
        frame.Background=glass;frame.CornerRadius=new CornerRadius(0);frame.BorderThickness=new Thickness(0);
        frame.Child=dock;player.Content=new System.Windows.Documents.AdornerDecorator{Child=frame};
        // Do not paint a second, independently rounded hover rim around the native window.
        var heading = new DockPanel { Margin = new Thickness(0,0,0,10) };
        DockPanel.SetDock(heading, Dock.Top); dock.Children.Add(heading);
        var closeColor=theme=="light"?Color.FromRgb(180,32,55):Color.FromRgb(255,87,111);
        var closeInk=new SolidColorBrush(closeColor);
        var closeStroke=new SolidColorBrush(Color.FromArgb(155,closeColor.R,closeColor.G,closeColor.B));
        var closeFill=new SolidColorBrush(Color.FromArgb(28,closeColor.R,closeColor.G,closeColor.B));
        var closeGlyph=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 3,3 L 15,15 M 15,3 L 3,15"),Stroke=closeInk,StrokeThickness=2.4,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=16,Height=16,Stretch=Stretch.Uniform,IsHitTestVisible=false};
        var close = SpotifyChromeButton(closeGlyph,closeInk,closeFill,closeStroke);close.Width=36;close.Height=34;close.ToolTip=T2("Close","Chiudi","Cerrar","Fermer","Schließen");
        System.Windows.Automation.AutomationProperties.SetName(close,(string)close.ToolTip);
        close.MouseEnter+=(_,_)=>{close.Background=new SolidColorBrush(Color.FromArgb(60,closeColor.R,closeColor.G,closeColor.B));if(GraphicsProfile!=0&&GraphicsMotionActive)closeGlyph.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=closeColor,BlurRadius=8,ShadowDepth=0,Opacity=.48};};
        close.MouseLeave+=(_,_)=>{close.Background=closeFill;closeGlyph.Effect=null;};
        close.Click += async (_, _) => {if(closeSocial.TryGetValue(kind,out var hide))await hide();}; DockPanel.SetDock(close, Dock.Right); heading.Children.Add(close);
        var compactButton=SpotifyChromeButton("−",fg,OpaquePanelBrush(),accent);compactButton.Width=36;compactButton.Height=34;compactButton.FontSize=22;compactButton.Margin=new Thickness(0,0,6,0);compactButton.ToolTip=T2("Compact player","Player compatto","Reproductor compacto","Lecteur compact","Kompakter Player");DockPanel.SetDock(compactButton,Dock.Right);heading.Children.Add(compactButton);
        var brand=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var logo=new Canvas{Width=28,Height=28,Margin=new Thickness(0,0,10,0)};
        if(youtube){var rect=new Rectangle{Width=28,Height=20,RadiusX=6,RadiusY=6,Fill=green};Canvas.SetTop(rect,4);logo.Children.Add(rect);logo.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M 11,9 L 21,14 L 11,19 Z"),Fill=Brushes.White});}
        else if(apple){logo.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M 10,6 L 24,3 V 19 C 24,24 16,26 15,21 C 14,17 19,16 21,17 V 8 L 13,10 V 23 C 13,28 5,29 4,24 C 3,20 7,18 10,19 Z"),Fill=green});}
        else if(beatport||tiktok)
        {
            var icon=new Viewbox{Width=28,Height=28,Stretch=Stretch.Uniform};
            if(beatport)icon.Child=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 9,44 C 2,30 11,11 29,8 C 45,5 59,18 58,36 M 17,40 C 12,29 19,19 31,18 C 44,17 50,26 49,36 M 26,36 C 24,30 28,25 34,25 C 40,25 43,30 42,35"),Stroke=green,StrokeThickness=6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
            else icon.Child=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 33,10 L 41,10 C 42,20 48,24 56,25 L 56,34 C 49,34 43,32 39,28 L 39,46 C 39,56 30,62 21,60 C 8,57 6,40 17,34 C 21,31 26,31 29,32 L 29,41 C 23,39 18,43 19,48 C 20,53 28,54 31,48 L 33,10 Z"),Fill=green};
            logo.Children.Add(icon);
        }
        else{
        logo.Children.Add(new Ellipse{Width=28,Height=28,Fill=green});
        foreach(var data in new[]{"M 6,10 Q 14,6 22,12","M 7,15 Q 14,11 21,16","M 9,19 Q 14,16 19,20"})
            logo.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Stroke=new SolidColorBrush(Color.FromRgb(13,28,21)),StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        }
        brand.Children.Add(logo);
        var labels=new StackPanel();
        labels.Children.Add(new TextBlock{Text=name.ToUpperInvariant(),FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=fg});
        labels.Children.Add(new TextBlock{Text="DJ RUSSO · "+T2("Official artist","Artista ufficiale","Artista oficial","Artiste officiel","Offizieller Künstler"),FontSize=12,Foreground=(Brush)FindResource("SecondaryBrush")});
        brand.Children.Add(labels);heading.Children.Add(brand);
        var open=SpotifyChromeButton("↗  "+T2("Open in "+name,"Apri su "+name,"Abrir en "+name,"Ouvrir sur "+name,"In "+name+" öffnen"),green,new SolidColorBrush(Color.FromArgb(30,brandColor.R,brandColor.G,brandColor.B)),new SolidColorBrush(Color.FromArgb(145,brandColor.R,brandColor.G,brandColor.B)));
        open.Margin=new Thickness(0,12,0,0);open.MinHeight=40;
        open.Click += (_, _) => OpenSocialBrowser(channel,kind);
        DockPanel.SetDock(open, Dock.Bottom); dock.Children.Add(open);
        ComboBox? trackPicker=null;
        string[] beatportIds={"20663141","18993413","17221724","16172658"};
        if(beatport||apple)
        {
            trackPicker=new ComboBox{FontFamily=FontFamily,FontSize=14,MinHeight=34,Margin=new Thickness(0,0,0,9),Foreground=fg,Background=OpaquePanelBrush()};
            trackPicker.Style=(Style)FindResource(typeof(ComboBox));
            trackPicker.ItemContainerStyle=(Style)FindResource(typeof(ComboBoxItem));
            trackPicker.SetResourceReference(Control.BackgroundProperty,"ComboSurfaceBrush");
            trackPicker.SetResourceReference(Control.ForegroundProperty,"ComboTextBrush");
            trackPicker.BorderBrush=green;
            foreach(string title in apple?new[]{"Party No Stop","Mine","Alone With You (DJ Línnik3r Remix)"}:new[]{"Gen Z","Live","In Voice (Vocal Mix)","Never (feat. E.m.m.a)"})trackPicker.Items.Add(title);
            trackPicker.SelectedIndex=0;
            DockPanel.SetDock(trackPicker,Dock.Top);dock.Children.Add(trackPicker);
        }
        var host = new Grid(); dock.Children.Add(host);
        var status = new TextBlock { Text = T2("Loading "+name+"…","Caricamento "+name+"…","Cargando "+name+"…","Chargement de "+name+"…",name+" wird geladen…"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center, Margin = new Thickness(10), Foreground = (Brush)FindResource("FgBrush") };
        host.Children.Add(status);
        WebView2? browser = null;
        bool closed = false, hiding=false;
        closeSocial[kind]=async ()=>{
            if(closed)return;if(hiding){while(!closed)await System.Threading.Tasks.Task.Delay(25);return;}hiding=true;
            try{if(browser?.CoreWebView2!=null)browser.CoreWebView2.IsMuted=true;}catch{}
            if(browser!=null)browser.Visibility=Visibility.Hidden;
            SetSocialAudioPlaying(kind,false);
            frame.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(200)));
            player.BeginAnimation(Window.TopProperty,new DoubleAnimation(player.Top,player.Top+6,TimeSpan.FromMilliseconds(200)));
            await System.Threading.Tasks.Task.Delay(205);
            if(!closed)player.Close();
        };
        bool manuallyPlaced=false, placementQueued=false, compact=false, resizingCompact=false;
        void FitManual(bool snap){
            var dpi=VisualTreeHelper.GetDpi(player);
            var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)((player.Left+player.Width/2)*dpi.DpiScaleX),(int)((player.Top+player.Height/2)*dpi.DpiScaleY))).WorkingArea;
            double l=area.Left/dpi.DpiScaleX,t=area.Top/dpi.DpiScaleY,r=area.Right/dpi.DpiScaleX,b=area.Bottom/dpi.DpiScaleY;
            double x=Math.Clamp(player.Left,l,Math.Max(l,r-player.Width)),y=Math.Clamp(player.Top,t,Math.Max(t,b-player.Height));
            if(snap){const double gap=18;if(Math.Abs(x-l)<gap)x=l;else if(Math.Abs(x+player.Width-r)<gap)x=Math.Max(l,r-player.Width);if(Math.Abs(y-t)<gap)y=t;else if(Math.Abs(y+player.Height-b)<gap)y=Math.Max(t,b-player.Height);}
            player.Left=x;player.Top=y;
        }
        double fullHeight=desiredHeight;
        compactButton.Click+=async (_,_)=>{
            if(closed||hiding||resizingCompact)return;
            resizingCompact=true;compactButton.IsEnabled=false;
            try{
                compact=!compact;
                if(compact){fullHeight=player.Height;host.Visibility=Visibility.Collapsed;open.Visibility=Visibility.Collapsed;if(trackPicker!=null)trackPicker.Visibility=Visibility.Collapsed;heading.Margin=new Thickness(0);compactButton.Content="+";}
                double target=compact?66:fullHeight;
                var area=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(player).Handle).WorkingArea;
                var scale=VisualTreeHelper.GetDpi(player);
                target=Math.Min(target,Math.Max(66,area.Height/scale.DpiScaleY-16));
                if(GraphicsProfile!=0&&GraphicsActive){
                    double current=player.Height;player.Height=target;
                    player.BeginAnimation(Window.HeightProperty,new DoubleAnimation(current,target,TimeSpan.FromMilliseconds(280)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop});
                    await System.Threading.Tasks.Task.Delay(290);
                }else player.Height=target;
                if(closed||hiding)return;
                player.BeginAnimation(Window.HeightProperty,null);player.Height=target;
                if(!compact){host.Visibility=Visibility.Visible;open.Visibility=Visibility.Visible;if(trackPicker!=null)trackPicker.Visibility=Visibility.Visible;heading.Margin=new Thickness(0,0,0,10);compactButton.Content="−";}
                if(manuallyPlaced)FitManual(false);else SchedulePosition();
            }finally{resizingCompact=false;if(!closed)compactButton.IsEnabled=true;}
        };
        double monitorTop=0;
        // Anchor to the social button until the user drags the header.
        void PositionPlayer()
        {
            if(closed||hiding||manuallyPlaced||!IsVisible||!anchorButton.IsVisible||WindowState==WindowState.Minimized)return;
            var anchor=anchorButton.PointToScreen(new Point(anchorButton.ActualWidth,0));
            var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)anchor.X,(int)anchor.Y)).WorkingArea;
            var dpi=VisualTreeHelper.GetDpi(this);
            double left=area.Left/dpi.DpiScaleX,top=area.Top/dpi.DpiScaleY,right=area.Right/dpi.DpiScaleX,bottom=area.Bottom/dpi.DpiScaleY;
            monitorTop=top;
            player.Width=Math.Min(desiredWidth,Math.Max(1,right-left-16));
            player.Height=Math.Min(compact?66:desiredHeight,Math.Max(1,bottom-top-16));
            double x=anchor.X/dpi.DpiScaleX+8;
            player.BeginAnimation(Window.TopProperty,null);
            player.Left=Math.Clamp(x,left,Math.Max(left,right-player.Width));
            player.Top=Math.Clamp(anchor.Y/dpi.DpiScaleY-12,top,Math.Max(top,bottom-player.Height));
        }
        void SchedulePosition()
        {
            if(closed||hiding||manuallyPlaced||placementQueued||resizingCompact)return;
            placementQueued=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                placementQueued=false;
                PositionPlayer();
            }));
        }
        SizeChangedEventHandler ownerSize=(_,_)=>SchedulePosition();
        EventHandler ownerMoved=(_,_)=>SchedulePosition();
        SizeChangedEventHandler anchorSize=(_,_)=>SchedulePosition();
        SizeChanged+=ownerSize;
        LocationChanged+=ownerMoved;
        StateChanged+=ownerMoved;
        anchorButton.SizeChanged+=anchorSize;
        heading.Background=Brushes.Transparent;
        heading.Cursor=System.Windows.Input.Cursors.SizeAll;
        heading.MouseLeftButtonDown+=(_,e)=>{
            if(closed||hiding||e.ChangedButton!=System.Windows.Input.MouseButton.Left)return;
            // Do not steal input from the close button.
            if(close.IsMouseOver||compactButton.IsMouseOver)return;
            double currentTop=player.Top;
            player.BeginAnimation(Window.TopProperty,null);
            player.Top=currentTop;
            manuallyPlaced=true;
            e.Handled=true;
            try{player.DragMove();if(!closed){FitManual(true);StoreSocialPosition(kind,player);}}catch(InvalidOperationException){}
        };
        player.Closed += (_, _) =>
        {
            closed=true;closeSocial.Remove(kind);socialPlayers.Remove(kind);SetSocialAudioPlaying(kind,false);
            SizeChanged-=ownerSize;LocationChanged-=ownerMoved;StateChanged-=ownerMoved;anchorButton.SizeChanged-=anchorSize;
            try { browser?.Dispose(); } catch { }
        };
        PositionPlayer();
        if(socialPositions.TryGetValue(kind.ToString(),out var remembered)){player.Left=remembered[0];player.Top=remembered[1];manuallyPlaced=true;}
        double finalTop=player.Top;
        frame.Opacity=1;
        player.SourceInitialized+=(_,_)=>EnableSocialAcrylic(player,glass);
        player.Loaded+=(_,_)=>EnableSocialAcrylic(player,glass);
        player.Show();
        if(manuallyPlaced){FitManual(false);finalTop=player.Top;monitorTop=player.Top-8;}
        if(GraphicsProfile!=0&&GraphicsActive){
        frame.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(280)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
        player.BeginAnimation(Window.TopProperty,new DoubleAnimation(Math.Max(monitorTop,finalTop-8),finalTop,TimeSpan.FromMilliseconds(280)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        }
        try
        {
            browser = new WebView2 { Visibility = Visibility.Hidden };
            host.Children.Add(browser);
            var folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(PrefPath)!, "SpotifyWebView");
            var environment = await CoreWebView2Environment.CreateAsync(null, folder);
            if (closed||hiding) return;
            await browser.EnsureCoreWebView2Async(environment);
            if (closed||hiding) return;
            var core = browser.CoreWebView2;
            core.IsDocumentPlayingAudioChanged += (_, _) => { if (!closed&&!hiding) SetSocialAudioPlaying(kind,core.IsDocumentPlayingAudio); };
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.NavigationStarting += (_, e) =>
            {
                if(e.Uri.StartsWith("https://"+SocialHost+"/",StringComparison.OrdinalIgnoreCase))return;
                if(apple&&e.Uri.StartsWith("https://embed.music.apple.com/",StringComparison.OrdinalIgnoreCase))return;
                if(youtube&&e.Uri.StartsWith("https://www.youtube.com/embed/",StringComparison.OrdinalIgnoreCase))return;
                if(kind==SocialKind.Spotify&&e.Uri.StartsWith("https://open.spotify.com/embed/",StringComparison.OrdinalIgnoreCase))return;
                if(beatport&&e.Uri.StartsWith("https://embed.beatport.com/",StringComparison.OrdinalIgnoreCase))return;
                e.Cancel=true;OpenSocialBrowser(e.Uri,kind);
            };
            core.NewWindowRequested += (_, e) => { e.Handled = true; OpenSocialBrowser(e.Uri,kind); };
            core.PermissionRequested += (_, e) => { e.State = CoreWebView2PermissionState.Deny; };
            core.NavigationCompleted += (_, e) =>
            {
                if (closed||hiding) return;
                if (e.IsSuccess) { status.Visibility = Visibility.Collapsed; browser.Visibility = Visibility.Visible; }
                else { browser.Visibility = Visibility.Hidden; status.Visibility = Visibility.Visible; status.Text = T2(name+" unavailable. Open it in your browser.",name+" non disponibile. Aprilo nel browser.",name+" no disponible. Ábrelo en el navegador.",name+" indisponible. Ouvrez-le dans le navigateur.",name+" nicht verfügbar. Im Browser öffnen."); }
            };
            void NavigateLocal(string html)
            {
                string local=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(PrefPath)!,"SocialEmbedPages");
                Directory.CreateDirectory(local);
                string file=kind.ToString()+".html";
                File.WriteAllText(System.IO.Path.Combine(local,file),html);
                core.SetVirtualHostNameToFolderMapping(SocialHost,local,CoreWebView2HostResourceAccessKind.DenyCors);
                core.Navigate("https://"+SocialHost+"/"+file);
            }
            if(youtube)
            {
                string playlist="UU1y_SO9kqFkQrTOY0KWahGA";
                string origin="https://"+SocialHost;
                core.AddWebResourceRequestedFilter("https://www.youtube.com/embed/*",CoreWebView2WebResourceContext.Document);
                core.WebResourceRequested+=(_,e)=>{if(e.Request.Uri.StartsWith("https://www.youtube.com/embed/",StringComparison.OrdinalIgnoreCase))e.Request.Headers.SetHeader("Referer",origin+"/");};
                NavigateLocal("<!doctype html><html><head><meta charset='utf-8'><meta name='referrer' content='strict-origin-when-cross-origin'><style>html,body,iframe{margin:0;width:100%;height:100%;border:0;background:#111;overflow:hidden}</style></head><body><iframe title='DJ Russo YouTube' referrerpolicy='strict-origin-when-cross-origin' allow='encrypted-media; picture-in-picture; fullscreen' allowfullscreen src='https://www.youtube.com/embed/videoseries?list="+playlist+"&amp;autoplay=0&amp;playsinline=1&amp;origin="+Uri.EscapeDataString(origin)+"'></iframe></body></html>");
            }
            else if(beatport||apple)
            {
                string[] appleIds={"1864553602","1828915070","6785644995"};
                if(beatport)browser.ZoomFactor=.85;
                void SelectTrack()
                {
                    if(closed||hiding||trackPicker==null||trackPicker.SelectedIndex<0)return;
                    int i=trackPicker.SelectedIndex;
                    core.Navigate(apple?"https://embed.music.apple.com/us/album/"+appleIds[i]:"https://embed.beatport.com/?id="+beatportIds[i]+"&type=track");
                }
                trackPicker!.SelectionChanged+=(_,_)=>SelectTrack();
                SelectTrack();
            }
            else if(tiktok)
            {
                NavigateLocal("<!doctype html><html><head><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'><meta name='referrer' content='strict-origin-when-cross-origin'><style>body{margin:0;background:#171b28;display:flex;justify-content:center}blockquote{margin:0;width:100%}</style></head><body><blockquote class='tiktok-embed' cite='https://www.tiktok.com/@djrusso_' data-unique-id='djrusso_' data-embed-type='creator' style='max-width:720px;min-width:288px;'><section><a target='_blank' href='https://www.tiktok.com/@djrusso_'>@djrusso_</a></section></blockquote><script async src='https://www.tiktok.com/embed.js'></script></body></html>");
            }
            else core.Navigate(SpotifyEmbedUrl);
        }
        catch
        {
            if (closed||hiding) return;
            SetSocialAudioPlaying(kind,false);
            if (browser != null) { host.Children.Remove(browser); try { browser.Dispose(); } catch { } browser = null; }
            status.Text = T2(name+" player unavailable. Open it in your browser.","Player "+name+" non disponibile. Aprilo nel browser.","Reproductor "+name+" no disponible. Ábrelo en el navegador.","Lecteur "+name+" indisponible. Ouvrez-le dans le navigateur.",name+"-Player nicht verfügbar. Im Browser öffnen.");
        }
    }
}
