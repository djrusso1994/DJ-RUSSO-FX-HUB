using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DJRussoFXHub;

// Non-modal, auto-dismissed feedback for informational outcomes only.
// Important Yes/No confirmations and failures remain synchronous NeonDialog windows.
internal static class NeonToast
{
    private static readonly System.Collections.Generic.Dictionary<Window,Window> active=new();
    public static void Show(Window owner, string message, bool warning = false)
    {
        if (!owner.IsLoaded || !owner.IsVisible || owner.WindowState==WindowState.Minimized) return;
        if(active.TryGetValue(owner,out var previous))previous.Close();
        Brush From(string key, Brush fallback) => owner.TryFindResource(key) as Brush ?? fallback;
        var surface = From("PanelBrush", new SolidColorBrush(Color.FromRgb(21, 26, 48)));
        if(surface is SolidColorBrush solid){var c=solid.Color;c.A=242;surface=new SolidColorBrush(c);}
        var foreground = From("FgBrush", Brushes.White);
        var stroke = warning
            ? (Brush)new SolidColorBrush(Color.FromRgb(255, 183, 95))
            : From("SecondaryBrush", new SolidColorBrush(Color.FromRgb(86, 232, 255)));
        var window = new Window
        {
            Owner = owner,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowActivated = false,
            ShowInTaskbar = false,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            Width = 390,
            SizeToContent = SizeToContent.Height,
            Topmost = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            FontFamily = (FontFamily)System.Windows.Application.Current.FindResource("HubUiFont"),
            UseLayoutRounding = true,
            IsHitTestVisible = false
        };
        var border = new Border
        {
            Background = surface, BorderBrush = stroke, BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(11), Padding = new Thickness(16, 13, 16, 13),
            Margin = new Thickness(8),
            Effect = new DropShadowEffect
            {
                Color = Color.FromRgb(115, 86, 224),
                BlurRadius = 18,
                ShadowDepth = 0, Opacity = 0.30
            }
        };
        border.Child = new TextBlock
        {
            Text = (warning ? "⚠  " : "✓  ") + message,
            Foreground = foreground,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            MaxWidth = 340
        };
        var slide=new TranslateTransform(0,8);border.RenderTransform=slide;
        window.Content = border;
        active[owner]=window;
        // Keep the toast inside both the owning window and the usable desktop area.
        // WPF coordinates and SystemParameters.WorkArea are device-independent pixels.
        void Position()
        {
            var point=owner.PointToScreen(new Point(owner.ActualWidth/2,owner.ActualHeight/2));
            var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)point.X,(int)point.Y)).WorkingArea;
            var dpi=VisualTreeHelper.GetDpi(owner);
            var work=new Rect(area.Left/dpi.DpiScaleX,area.Top/dpi.DpiScaleY,area.Width/dpi.DpiScaleX,area.Height/dpi.DpiScaleY);
            const double inset = 12;
            const double gap = 16;
            double ownerLeft = owner.Left;
            double ownerTop = owner.Top;
            double ownerWidth = owner.ActualWidth;
            double ownerHeight = owner.ActualHeight;
            if (owner.WindowState == WindowState.Maximized)
            {
                ownerLeft = work.Left;
                ownerTop = work.Top;
                ownerWidth = work.Width;
                ownerHeight = work.Height;
            }
            double left = Math.Max(work.Left, ownerLeft);
            double right = Math.Min(work.Right, ownerLeft + ownerWidth);
            double top = Math.Max(work.Top, ownerTop);
            double bottom = Math.Min(work.Bottom, ownerTop + ownerHeight);
            if (right <= left || bottom <= top)
            {
                left = work.Left;
                right = work.Right;
                top = work.Top;
                bottom = work.Bottom;
            }
            window.Width = Math.Max(120, Math.Min(390, Math.Min(work.Width, right - left) - 2 * inset));
            window.UpdateLayout();
            double height = window.ActualHeight;
            double x = right - window.Width - inset;
            double y = bottom - height - gap;
            window.Left = Math.Max(work.Left, Math.Min(x, work.Right - window.Width));
            window.Top = Math.Max(work.Top, Math.Min(y, work.Bottom - height));
        }
        window.Loaded += (_, _) => Position();
        owner.LocationChanged += OwnerMoved;
        owner.SizeChanged += OwnerResized;
        owner.StateChanged += OwnerStateChanged;
        owner.Closed += OwnerClosed;
        void OwnerMoved(object? sender, EventArgs args) { if (window.IsVisible) Position(); }
        void OwnerResized(object? sender, SizeChangedEventArgs args) { if (window.IsVisible) Position(); }
        void OwnerStateChanged(object? sender, EventArgs args) { if(owner.WindowState==WindowState.Minimized)window.Close();else if(window.IsVisible)Position(); }
        void OwnerClosed(object? sender, EventArgs args) { if (window.IsVisible) window.Close(); }
        bool dismissed=false;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.5) };
        timer.Tick += (_, _) => { timer.Stop();
            if(owner is MainWindow hub && hub.GraphicsProfile==0){window.Close();return;}
            var fade=new DoubleAnimation(0,TimeSpan.FromMilliseconds(300));
            fade.Completed+=(_,_)=>{if(!dismissed)window.Close();};
            border.BeginAnimation(UIElement.OpacityProperty,fade);
            slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(8,TimeSpan.FromMilliseconds(300)));
        };
        window.Closed += (_, _) =>
        {
            dismissed=true;
            timer.Stop();
            border.BeginAnimation(UIElement.OpacityProperty,null);
            slide.BeginAnimation(TranslateTransform.YProperty,null);
            if(active.TryGetValue(owner,out var current)&&ReferenceEquals(current,window))active.Remove(owner);
            owner.LocationChanged -= OwnerMoved;
            owner.SizeChanged -= OwnerResized;
            owner.StateChanged -= OwnerStateChanged;
            owner.Closed -= OwnerClosed;
        };
        bool animate=(owner as MainWindow)?.GraphicsProfile!=0;
        if(animate)border.Opacity=0;else slide.Y=0;
        GlassModal.Attach(window,false);window.Show();
        if(animate){border.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(320)));slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(320)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});}
        timer.Start();
    }
}
