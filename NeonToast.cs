using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Interop;

namespace DJRussoFXHub;

// Non-modal, auto-dismissed feedback for informational outcomes only.
// Important Yes/No confirmations and failures remain synchronous NeonDialog windows.
internal static class NeonToast
{
    private static readonly System.Collections.Generic.Dictionary<Window,Window> active=new();
    private static readonly System.Collections.Generic.Dictionary<Window,System.Collections.Generic.Queue<(string message,bool warning,string? product,string? operation)>> pending=new();
    public static void Show(Window owner, string message, bool warning = false,string? product=null,string? operation=null)
    {
        if (!owner.IsLoaded || !owner.IsVisible || owner.WindowState==WindowState.Minimized) return;
        if(active.ContainsKey(owner)){
            if(!pending.TryGetValue(owner,out var queue))pending[owner]=queue=new();
            if(queue.Count<24)queue.Enqueue((message,warning,product,operation));
            return;
        }
        Brush From(string key, Brush fallback) => owner.TryFindResource(key) as Brush ?? fallback;
        var surface = GlassModal.ReadableSurface(owner);
        var foreground = From("FgBrush", Brushes.White);
        var stroke = warning
            ? (Brush)new SolidColorBrush(Color.FromRgb(255, 183, 95))
            : new SolidColorBrush(operation=="remove"?Color.FromRgb(197,153,246):operation=="update"?Color.FromRgb(103,221,245):Color.FromRgb(88,224,164));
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
            FontFamily = System.Windows.Application.Current?.TryFindResource("HubUiFont") as FontFamily ?? new FontFamily("Segoe UI"),
            UseLayoutRounding = true,
            IsHitTestVisible = true
        };
        var border = new Border
        {
            Background = surface, BorderBrush = stroke, BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(11), Padding = new Thickness(16, 13, 16, 13),
            Margin = new Thickness(8), Cursor=Cursors.Hand,
            Effect = new DropShadowEffect
            {
                Color = Color.FromRgb(115, 86, 224),
                BlurRadius = 18,
                ShadowDepth = 0, Opacity = 0.30
            }
        };
        var body=new StackPanel();
        var row=new DockPanel{LastChildFill=true};
        var close=new Button{Width=28,Height=28,Padding=new Thickness(0),Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Top,Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,Content=GlassModal.VectorGlyph(GlassModal.CloseGlyph,foreground,12),Cursor=Cursors.Hand};
        DockPanel.SetDock(close,Dock.Right);row.Children.Add(close);
        var icon=new Border{Width=34,Height=34,CornerRadius=new CornerRadius(10),BorderBrush=stroke,BorderThickness=new Thickness(1),Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Top,Child=GlassModal.VectorGlyph(warning?"M9,2 L16,15 H2 Z M9,6 V10 M9,12 V13":operation=="remove"?"M3,5 H15 M6,5 V2 H12 V5 M5,5 L6,16 H12 L13,5 M8,8 V13 M10,8 V13":operation=="update"?"M14,4 A6,6 0 1 0 15,12 M14,1 V6 H9":"M2,8 L6,12 L15,3",stroke,19)};
        DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
        var labels=new StackPanel();
        if(!string.IsNullOrWhiteSpace(product))labels.Children.Add(new TextBlock{Text=product,Foreground=stroke,FontWeight=FontWeights.SemiBold,FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,3)});
        labels.Children.Add(new TextBlock{Text=message,Foreground=foreground,TextWrapping=TextWrapping.Wrap,FontSize=14,FontWeight=FontWeights.SemiBold});
        row.Children.Add(labels);body.Children.Add(row);
        var lifetime=new ProgressBar{Minimum=0,Maximum=100,Value=100,Height=3,Margin=new Thickness(0,10,0,0),Foreground=stroke,Background=Brushes.Transparent,IsHitTestVisible=false};
        body.Children.Add(lifetime);border.Child=body;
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
        void OwnerStateChanged(object? sender, EventArgs args) { if(owner.WindowState==WindowState.Minimized){pending.Remove(owner);window.Close();}else if(window.IsVisible)Position(); }
        void OwnerClosed(object? sender, EventArgs args) { pending.Remove(owner);if (window.IsVisible) window.Close(); }
        bool dismissed=false,closing=false;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(warning?8:5) };
        HwndSource? ownerSource=PresentationSource.FromVisual(owner) as HwndSource,toastSource=null;
        HwndSourceHook ownerHook=(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled)=>{
            // Caption/title-bar mouse presses do not always reach routed WPF input.
            // Owner interaction does not discard a notification.
            return IntPtr.Zero;
        };
        HwndSourceHook toastHook=(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled)=>{
            if(msg==0x0021){handled=true;return new IntPtr(3);} // MA_NOACTIVATE
            return IntPtr.Zero;
        };
        void Dismiss(bool userClick){
            if(dismissed||closing)return;
            closing=true;timer.Stop();
            if((Application.Current?.MainWindow as MainWindow)?.GraphicsProfile==0){window.Close();return;}
            int duration=userClick?100:300;
            var fade=new DoubleAnimation(border.Opacity,0,TimeSpan.FromMilliseconds(duration));
            fade.Completed+=(_,_)=>{if(!dismissed)window.Close();};
            border.BeginAnimation(UIElement.OpacityProperty,fade,HandoffBehavior.SnapshotAndReplace);
            slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(userClick?3:8,TimeSpan.FromMilliseconds(duration)),HandoffBehavior.SnapshotAndReplace);
        }
        close.Click+=(_,_)=>Dismiss(true);
        MouseButtonEventHandler ownerClick=(_,_)=>{};
        MouseButtonEventHandler toastClick=(_,_)=>{};
        owner.AddHandler(Mouse.PreviewMouseDownEvent,ownerClick,true);
        window.AddHandler(Mouse.PreviewMouseDownEvent,toastClick,true);
        ownerSource?.AddHook(ownerHook);
        window.SourceInitialized+=(_,_)=>{toastSource=PresentationSource.FromVisual(window) as HwndSource;toastSource?.AddHook(toastHook);};
        timer.Tick += (_, _) => Dismiss(false);
        window.Closed += (_, _) =>
        {
            dismissed=true;
            timer.Stop();
            border.BeginAnimation(UIElement.OpacityProperty,null);
            slide.BeginAnimation(TranslateTransform.YProperty,null);
            if(active.TryGetValue(owner,out var current)&&ReferenceEquals(current,window))active.Remove(owner);
            owner.RemoveHandler(Mouse.PreviewMouseDownEvent,ownerClick);
            window.RemoveHandler(Mouse.PreviewMouseDownEvent,toastClick);
            if(ownerSource!=null&&!ownerSource.IsDisposed)ownerSource.RemoveHook(ownerHook);
            if(toastSource!=null&&!toastSource.IsDisposed)toastSource.RemoveHook(toastHook);
            owner.LocationChanged -= OwnerMoved;
            owner.SizeChanged -= OwnerResized;
            owner.StateChanged -= OwnerStateChanged;
            owner.Closed -= OwnerClosed;
            if(pending.TryGetValue(owner,out var queue)&&queue.Count>0){
                var next=queue.Dequeue();if(queue.Count==0)pending.Remove(owner);
                owner.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>Show(owner,next.message,next.warning,next.product,next.operation)));
            }else pending.Remove(owner);
        };
        bool animate=(owner as MainWindow)?.GraphicsProfile!=0;
        if(animate)border.Opacity=0;else slide.Y=0;
        // A toast is non-modal: its own Position() anchors it at the bottom right.
        // Never attach modal blur or adaptive-dialog centering to it.
        window.Show();
        if(window.IsVisible)Position();
        if(animate){border.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(320)));slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(320)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});}
        if(animate){var elapsed=new DoubleAnimation(100,0,timer.Interval);Timeline.SetDesiredFrameRate(elapsed,15);lifetime.BeginAnimation(ProgressBar.ValueProperty,elapsed);}
        timer.Start();
    }
}
