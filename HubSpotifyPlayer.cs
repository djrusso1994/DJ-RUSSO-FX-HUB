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
    private Window? spotifyPlayer, youtubePlayer;
    private bool youtubeAudioPlaying;
    private bool ExternalAudioPlaying => spotifyAudioPlaying || youtubeAudioPlaying;
    private bool spotifyAudioPlaying;
    private void SetSocialAudioPlaying(bool youtube,bool playing)
    {
        if(youtube)youtubeAudioPlaying=playing;else spotifyAudioPlaying=playing;
        if(!playing)return;
        if(youtube)spotifyPlayer?.Close();else youtubePlayer?.Close();
        if(!startupFinished)FinishIntro(false);
        chipPlayer.Pause();
        chipTimer.Stop();
        chipPaused=true;
        SetChipPlaying(false);
    }
    private void InitializeSpotifyHover()
    {
        AttachSocialHover(SpotifySocialButton,false);
        AttachSocialHover(YouTubeSocialButton,true);
    }
    private void AttachSocialHover(Button button,bool youtube)
    {
        bool Exists()=>youtube?youtubePlayer!=null:spotifyPlayer!=null;
        var hover=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(550)};
        hover.Tick+=(_,_)=>{hover.Stop();if(button.IsMouseOver&&IsVisible&&WindowState!=WindowState.Minimized&&!Exists())OpenSocialPlayer(youtube);};
        button.MouseEnter+=(_,_)=>{if(!Exists())hover.Start();};
        button.MouseLeave+=(_,_)=>hover.Stop();
        button.PreviewMouseLeftButtonDown+=(_,_)=>hover.Stop();
        Closed+=(_,_)=>{hover.Stop();if(youtube)youtubePlayer?.Close();else spotifyPlayer?.Close();};
    }
    private static bool IsSocialUrl(string url,bool youtube)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!=Uri.UriSchemeHttps)return false;
        string host=uri.Host;
        string domain=youtube?"youtube.com":"spotify.com";
        return host.Equals(domain,StringComparison.OrdinalIgnoreCase)||host.EndsWith("."+domain,StringComparison.OrdinalIgnoreCase)||(youtube&&host.Equals("youtu.be",StringComparison.OrdinalIgnoreCase));
    }
    private static void OpenSocialBrowser(string url,bool youtube)
    {
        if(!IsSocialUrl(url,youtube))return;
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
        return button;
    }
    private async void OpenSocialPlayer(bool youtube)
    {
        if (youtube?youtubePlayer!=null:spotifyPlayer!=null) return;
        string name=youtube?"YouTube":"Spotify";
        string channel=youtube?YouTubeChannelUrl:SpotifyArtistUrl;
        var anchorButton=youtube?YouTubeSocialButton:SpotifySocialButton;
        double desiredWidth=youtube?560:420,desiredHeight=youtube?425:490;
        var player = new Window
        {
            Owner = this, Title = name+" — DJ RUSSO", ShowInTaskbar = false, ShowActivated = false,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.Manual, Width = desiredWidth, Height = desiredHeight,
            FontFamily = FontFamily, UseLayoutRounding = true, SnapsToDevicePixels = true,
            Background = OpaquePanelBrush()
        };
        if(youtube)youtubePlayer=player;else spotifyPlayer=player;
        var frame = new Border { Padding = new Thickness(12), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Background = OpaquePanelBrush() };
        frame.BorderBrush = (Brush)FindResource("AccentBrush");
        var dock = new DockPanel { LastChildFill = true };
        var brandColor=youtube?Color.FromRgb(255,66,79):Color.FromRgb(30,215,96);
        var green=new SolidColorBrush(brandColor);
        var fg=(Brush)FindResource("FgBrush");
        var accent=(Brush)FindResource("AccentBrush");
        frame.Child = dock; player.Content = frame;
        var heading = new DockPanel { Margin = new Thickness(0,0,0,10) };
        DockPanel.SetDock(heading, Dock.Top); dock.Children.Add(heading);
        var close = SpotifyChromeButton("×",fg,OpaquePanelBrush(),accent); close.FontSize=22;close.Width=36;close.Height=34;close.ToolTip=T2("Close","Chiudi","Cerrar","Fermer","Schließen");
        close.Click += (_, _) => player.Close(); DockPanel.SetDock(close, Dock.Right); heading.Children.Add(close);
        var brand=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var logo=new Canvas{Width=28,Height=28,Margin=new Thickness(0,0,10,0)};
        if(youtube){var rect=new Rectangle{Width=28,Height=20,RadiusX=6,RadiusY=6,Fill=green};Canvas.SetTop(rect,4);logo.Children.Add(rect);logo.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M 11,9 L 21,14 L 11,19 Z"),Fill=Brushes.White});}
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
        var open=SpotifyChromeButton("↗  "+(youtube?T2("Open on YouTube","Apri su YouTube","Abrir en YouTube","Ouvrir sur YouTube","Auf YouTube öffnen"):T2("Open in Spotify","Apri in Spotify","Abrir en Spotify","Ouvrir dans Spotify","In Spotify öffnen")),green,new SolidColorBrush(Color.FromArgb(30,brandColor.R,brandColor.G,brandColor.B)),new SolidColorBrush(Color.FromArgb(145,brandColor.R,brandColor.G,brandColor.B)));
        open.Margin=new Thickness(0,12,0,0);open.MinHeight=40;
        open.Click += (_, _) => OpenSocialBrowser(channel,youtube);
        DockPanel.SetDock(open, Dock.Bottom); dock.Children.Add(open);
        var host = new Grid(); dock.Children.Add(host);
        var status = new TextBlock { Text = T2("Loading "+name+"…","Caricamento "+name+"…","Cargando "+name+"…","Chargement de "+name+"…",name+" wird geladen…"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center, Margin = new Thickness(10), Foreground = (Brush)FindResource("FgBrush") };
        host.Children.Add(status);
        WebView2? browser = null;
        bool closed = false;
        player.Closed += (_, _) =>
        {
            closed=true;if(youtube)youtubePlayer=null;else spotifyPlayer=null;SetSocialAudioPlaying(youtube,false);
            try { browser?.Dispose(); } catch { }
        };
        // Work in device-independent units and clamp to the monitor's work area.
        var anchor = anchorButton.PointToScreen(new Point(anchorButton.ActualWidth, 0));
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)anchor.X,(int)anchor.Y)).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        double left = screen.Left / dpi.DpiScaleX, top = screen.Top / dpi.DpiScaleY;
        double right = screen.Right / dpi.DpiScaleX, bottom = screen.Bottom / dpi.DpiScaleY;
        player.Width = Math.Min(desiredWidth, Math.Max(1,right-left-16));
        player.Height = Math.Min(desiredHeight, Math.Max(1,bottom-top-16));
        player.Left = Math.Clamp(anchor.X/dpi.DpiScaleX+8,left,Math.Max(left,right-player.Width));
        player.Top = Math.Clamp(anchor.Y/dpi.DpiScaleY-12,top,Math.Max(top,bottom-player.Height));
        if(youtube&&spotifyPlayer!=null)player.Top=Math.Clamp(spotifyPlayer.Top+55,top,Math.Max(top,bottom-player.Height));
        player.Show();
        frame.Opacity=0;frame.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(220)));
        try
        {
            browser = new WebView2 { Visibility = Visibility.Hidden };
            host.Children.Add(browser);
            var folder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(PrefPath)!, "SpotifyWebView");
            var environment = await CoreWebView2Environment.CreateAsync(null, folder);
            if (closed) return;
            await browser.EnsureCoreWebView2Async(environment);
            if (closed) return;
            var core = browser.CoreWebView2;
            core.IsDocumentPlayingAudioChanged += (_, _) => { if (!closed) SetSocialAudioPlaying(youtube,core.IsDocumentPlayingAudio); };
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.NavigationStarting += (_, e) =>
            {
                if(e.Uri.StartsWith(youtube?"https://www.youtube.com/embed/":"https://open.spotify.com/embed/",StringComparison.OrdinalIgnoreCase))return;
                e.Cancel=true;OpenSocialBrowser(e.Uri,youtube);
            };
            core.NewWindowRequested += (_, e) => { e.Handled = true; OpenSocialBrowser(e.Uri,youtube); };
            core.PermissionRequested += (_, e) => { e.State = CoreWebView2PermissionState.Deny; };
            core.NavigationCompleted += (_, e) =>
            {
                if (closed) return;
                if (e.IsSuccess) { status.Visibility = Visibility.Collapsed; browser.Visibility = Visibility.Visible; }
                else { browser.Visibility = Visibility.Hidden; status.Visibility = Visibility.Visible; status.Text = T2(name+" unavailable. Open it in your browser.",name+" non disponibile. Aprilo nel browser.",name+" no disponible. Ábrelo en el navegador.",name+" indisponible. Ouvrez-le dans le navigateur.",name+" nicht verfügbar. Im Browser öffnen."); }
            };
            if(youtube)
            {
                // Identify the desktop app to the official embedded player, including the HTTP Referer.
                var request=environment.CreateWebResourceRequest(YouTubeEmbedUrl,"GET",null,"Referer: "+YouTubeReferrer+"\r\n");
                core.NavigateWithWebResourceRequest(request);
            }
            else core.Navigate(SpotifyEmbedUrl);
        }
        catch
        {
            if (closed) return;
            SetSocialAudioPlaying(youtube,false);
            if (browser != null) { host.Children.Remove(browser); try { browser.Dispose(); } catch { } browser = null; }
            status.Text = T2(name+" player unavailable. Open it in your browser.","Player "+name+" non disponibile. Aprilo nel browser.","Reproductor "+name+" no disponible. Ábrelo en el navegador.","Lecteur "+name+" indisponible. Ouvrez-le dans le navigateur.",name+"-Player nicht verfügbar. Im Browser öffnen.");
        }
    }
}
