using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private const string SpotifyArtistUrl = "https://open.spotify.com/artist/28SM1PdeOuqBvbv9VMPg8S";
    private const string SpotifyEmbedUrl = "https://open.spotify.com/embed/artist/28SM1PdeOuqBvbv9VMPg8S";
    private Window? spotifyPlayer;
    private bool spotifyAudioPlaying;
    private void SetSpotifyAudioPlaying(bool playing)
    {
        spotifyAudioPlaying=playing;
        if(!playing)return;
        if(!startupFinished)FinishIntro(false);
        chipPlayer.Pause();
        chipTimer.Stop();
        chipPaused=true;
        SetChipPlaying(false);
    }
    private void InitializeSpotifyHover()
    {
        var hover = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(550) };
        hover.Tick += (_, _) =>
        {
            hover.Stop();
            if (SpotifySocialButton.IsMouseOver && IsVisible && WindowState != WindowState.Minimized && spotifyPlayer == null)
                OpenSpotifyPlayer();
        };
        SpotifySocialButton.MouseEnter += (_, _) => { if (spotifyPlayer == null) hover.Start(); };
        SpotifySocialButton.MouseLeave += (_, _) => hover.Stop();
        SpotifySocialButton.PreviewMouseLeftButtonDown += (_, _) => hover.Stop();
        Closed += (_, _) => { hover.Stop(); spotifyPlayer?.Close(); };
    }
    private static bool IsSpotifyUrl(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
            (uri.Host.Equals("spotify.com", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".spotify.com", StringComparison.OrdinalIgnoreCase));
    }
    private static void OpenSpotifyBrowser(string url)
    {
        if (!IsSpotifyUrl(url)) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
    private async void OpenSpotifyPlayer()
    {
        if (spotifyPlayer != null) return;
        var player = new Window
        {
            Owner = this, Title = "Spotify — DJ RUSSO", ShowInTaskbar = false, ShowActivated = false,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.Manual, Width = 420, Height = 490,
            FontFamily = FontFamily, UseLayoutRounding = true, SnapsToDevicePixels = true,
            Background = OpaquePanelBrush()
        };
        spotifyPlayer = player;
        var frame = new Border { Padding = new Thickness(12), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Background = OpaquePanelBrush() };
        frame.BorderBrush = (Brush)FindResource("AccentBrush");
        var dock = new DockPanel { LastChildFill = true };
        frame.Child = dock; player.Content = frame;
        var heading = new DockPanel { Margin = new Thickness(0,0,0,10) };
        DockPanel.SetDock(heading, Dock.Top); dock.Children.Add(heading);
        var close = new Button { Content = "×", FontSize = 20, Width = 34, Height = 32, Margin = new Thickness(0), Padding = new Thickness(0), ToolTip = T2("Close","Chiudi","Cerrar","Fermer","Schließen") };
        close.Click += (_, _) => player.Close(); DockPanel.SetDock(close, Dock.Right); heading.Children.Add(close);
        heading.Children.Add(new TextBlock { Text = "SPOTIFY  •  DJ RUSSO", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(30,215,96)), VerticalAlignment = VerticalAlignment.Center });
        var open = new Button { Content = T2("Open in Spotify","Apri in Spotify","Abrir en Spotify","Ouvrir dans Spotify","In Spotify öffnen"), Margin = new Thickness(0,10,0,0), MinHeight = 34 };
        open.Click += (_, _) => OpenSpotifyBrowser(SpotifyArtistUrl);
        DockPanel.SetDock(open, Dock.Bottom); dock.Children.Add(open);
        var host = new Grid(); dock.Children.Add(host);
        var status = new TextBlock { Text = T2("Loading Spotify…","Caricamento Spotify…","Cargando Spotify…","Chargement de Spotify…","Spotify wird geladen…"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center, Margin = new Thickness(10), Foreground = (Brush)FindResource("FgBrush") };
        host.Children.Add(status);
        WebView2? browser = null;
        bool closed = false;
        player.Closed += (_, _) =>
        {
            closed = true; spotifyPlayer = null; SetSpotifyAudioPlaying(false);
            try { browser?.Dispose(); } catch { }
        };
        // Work in device-independent units and clamp to the monitor's work area.
        var anchor = SpotifySocialButton.PointToScreen(new Point(SpotifySocialButton.ActualWidth, 0));
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)anchor.X,(int)anchor.Y)).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(this);
        double left = screen.Left / dpi.DpiScaleX, top = screen.Top / dpi.DpiScaleY;
        double right = screen.Right / dpi.DpiScaleX, bottom = screen.Bottom / dpi.DpiScaleY;
        player.Width = Math.Min(420, Math.Max(1,right-left-16));
        player.Height = Math.Min(490, Math.Max(1,bottom-top-16));
        player.Left = Math.Clamp(anchor.X/dpi.DpiScaleX+8,left,Math.Max(left,right-player.Width));
        player.Top = Math.Clamp(anchor.Y/dpi.DpiScaleY-12,top,Math.Max(top,bottom-player.Height));
        player.Show();
        try
        {
            browser = new WebView2 { Visibility = Visibility.Hidden };
            host.Children.Add(browser);
            var folder = Path.Combine(Path.GetDirectoryName(PrefPath)!, "SpotifyWebView");
            var environment = await CoreWebView2Environment.CreateAsync(null, folder);
            if (closed) return;
            await browser.EnsureCoreWebView2Async(environment);
            if (closed) return;
            var core = browser.CoreWebView2;
            core.IsDocumentPlayingAudioChanged += (_, _) => { if (!closed) SetSpotifyAudioPlaying(core.IsDocumentPlayingAudio); };
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.NavigationStarting += (_, e) =>
            {
                if (e.Uri.StartsWith("https://open.spotify.com/embed/", StringComparison.OrdinalIgnoreCase)) return;
                e.Cancel = true; OpenSpotifyBrowser(e.Uri);
            };
            core.NewWindowRequested += (_, e) => { e.Handled = true; OpenSpotifyBrowser(e.Uri); };
            core.PermissionRequested += (_, e) => { e.State = CoreWebView2PermissionState.Deny; };
            core.NavigationCompleted += (_, e) =>
            {
                if (closed) return;
                if (e.IsSuccess) { status.Visibility = Visibility.Collapsed; browser.Visibility = Visibility.Visible; }
                else { browser.Visibility = Visibility.Hidden; status.Visibility = Visibility.Visible; status.Text = T2("Spotify unavailable. Open it in your browser.","Spotify non disponibile. Aprilo nel browser.","Spotify no disponible. Ábrelo en el navegador.","Spotify indisponible. Ouvrez-le dans le navigateur.","Spotify nicht verfügbar. Im Browser öffnen."); }
            };
            core.Navigate(SpotifyEmbedUrl);
        }
        catch
        {
            if (closed) return;
            SetSpotifyAudioPlaying(false);
            if (browser != null) { host.Children.Remove(browser); try { browser.Dispose(); } catch { } browser = null; }
            status.Text = T2("Spotify player unavailable. Open Spotify in your browser.","Player Spotify non disponibile. Apri Spotify nel browser.","Reproductor Spotify no disponible. Abre Spotify en el navegador.","Lecteur Spotify indisponible. Ouvrez Spotify dans le navigateur.","Spotify-Player nicht verfügbar. Spotify im Browser öffnen.");
        }
    }
}
