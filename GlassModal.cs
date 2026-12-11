using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Input;
using System.Windows.Threading;

namespace DJRussoFXHub;

// Live WPF owner blur. Never snapshot, block the dispatcher or pause audio.
// Ref-counted scopes keep the correct background blurred for nested dialogs.
internal static class GlassModal
{
    private sealed class State
    {
        public UIElement Root=null!;
        public Effect? Previous;
        public UIElement? CacheSurface;
        public BitmapCache? ModalCache;
        public CacheMode? PreviousCache;
        public BlurEffect Blur=null!;
        public int Count;
        public bool PendingActivation;
        public int Generation;
        public double TargetRadius=-1;
        public EventHandler? Closed;
    }
    private sealed class Lease:IDisposable
    {
        private Action? release;
        public Lease(Action? release){this.release=release;}
        public void Dispose(){var action=release;release=null;action?.Invoke();}
    }
    private static readonly Dictionary<Window,State> states=new();
    private static readonly List<Window> modals=new();
    internal static event Action<Window>? OwnerBlurChanged;
    internal static bool IsBlurred(Window owner)=>states.TryGetValue(owner,out var state)&&state.Count>0;
    private static MainWindow? Hub=>Application.Current?.MainWindow as MainWindow;
    public static Window? CurrentOwner(Window? owner)
    {
        if(owner==null)return null;
        for(int i=modals.Count-1;i>=0;i--)
        {
            var candidate=modals[i];
            if(!candidate.IsVisible)continue;
            for(Window? p=candidate;p!=null;p=p.Owner)
                if(ReferenceEquals(p,owner))return candidate;
        }
        return owner;
    }
    // Keep the live Gaussian blur, radius and duration. Limit only the
    // expensive full-window transition, not the active Ultra UI cadence.
    private const int FrameBudget=30;
    private static int PopupFrameBudget=>(RenderCapability.Tier>>16)==0?30:60;
    private static DoubleAnimation Transition(double from,double to,int milliseconds)
    {
        var animation=new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(milliseconds)){
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut}};
        Timeline.SetDesiredFrameRate(animation,FrameBudget);
        return animation;
    }
    // Cache the owner's inner visual, not the outer animated blur effect.
    // WPF invalidates this live cache when content changes; no screenshot.
    private static void EnableOwnerCache(Window owner,State state){
        if(state.ModalCache!=null||Hub?.GraphicsProfile==0||HubPerformanceTrace.Skip("blur")||(RenderCapability.Tier>>16)==0)return;
        // Reuse the same inner-surface cache for nested menus/dialogs as well.
        // Never cache the outer animated blur itself.
        UIElement? surface=state.Root switch{
            Grid host when host.Children.Count==1=>host.Children[0],
            System.Windows.Documents.AdornerDecorator decorator=>decorator.Child,
            _=>null
        };
        if(surface==null)return;
        var dpi=VisualTreeHelper.GetDpi(surface);
        var size=surface.RenderSize;
        if(size.Width<=0||size.Height<=0||size.Width*dpi.DpiScaleX>4096||size.Height*dpi.DpiScaleY>4096)return;
        if(surface.CacheMode!=null)return;
        state.CacheSurface=surface;state.PreviousCache=surface.CacheMode;
        // The cached owner is already blurred. Bound its physical pixel area
        // on 4K displays while keeping the foreground popup at native DPI.
        double pixels=size.Width*dpi.DpiScaleX*size.Height*dpi.DpiScaleY;
        double scale=pixels>4_000_000?Math.Max(.60,Math.Sqrt(3_200_000/pixels)):1;
        state.ModalCache=new BitmapCache{RenderAtScale=scale,SnapsToDevicePixels=true,EnableClearType=false};
        HubPerformanceTrace.Metric("modal.cache.scale",scale);
        surface.SetCurrentValue(UIElement.CacheModeProperty,state.ModalCache);
    }
    private static void DisableOwnerCache(State state){
        if(state.CacheSurface!=null&&ReferenceEquals(state.CacheSurface.CacheMode,state.ModalCache))
            state.CacheSurface.SetCurrentValue(UIElement.CacheModeProperty,state.PreviousCache);
        state.CacheSurface=null;state.ModalCache=null;state.PreviousCache=null;
    }
    private static void Restore(Window owner,State state)
    {
        state.Blur.BeginAnimation(BlurEffect.RadiusProperty,null);
        if(ReferenceEquals(state.Root.Effect,state.Blur))state.Root.SetCurrentValue(UIElement.EffectProperty,state.Previous);
        DisableOwnerCache(state);
        if(state.Closed!=null)owner.Closed-=state.Closed;
        state.Count=0;
        if(states.TryGetValue(owner,out var active)&&ReferenceEquals(active,state))states.Remove(owner);
        OwnerBlurChanged?.Invoke(owner);
    }
    public static IDisposable Blur(Window? owner,bool deferActivation=false)
    {
        if(owner==null||!owner.IsLoaded||!owner.IsVisible||owner.WindowState==WindowState.Minimized||owner.Content is not UIElement root)
            return new Lease(null);
        if(!states.TryGetValue(owner,out var state))
        {
            state=new State{Root=root,Previous=root.Effect,
                Blur=new BlurEffect{Radius=0,RenderingBias=RenderingBias.Performance,KernelType=KernelType.Gaussian}};
            states[owner]=state;
            state.Closed=(_,_)=>Restore(owner,state);owner.Closed+=state.Closed;
        }
        bool reopening=state.Count==0;
        state.Count++;
        if(reopening){
            state.Generation++;state.TargetRadius=-1;
            // Do not defer a reversal of a still-visible closing blur.
            state.PendingActivation=deferActivation&&!ReferenceEquals(state.Root.Effect,state.Blur);
        }
        // Suspend hidden decorative work immediately, even while blur is pending.
        if(reopening)OwnerBlurChanged?.Invoke(owner);
        if(!deferActivation||!state.PendingActivation)Activate(owner,state);
        return new Lease(()=>{
            if(state.Count<=0||--state.Count>0)return;
            int generation=++state.Generation;
            if(!owner.IsVisible||owner.WindowState==WindowState.Minimized||!ReferenceEquals(state.Root.Effect,state.Blur)){
                Restore(owner,state);return;
            }
            double from=state.Blur.Radius;
            if(from<=.01){Restore(owner,state);return;}
            var fade=Transition(from,0,230);
            fade.Completed+=(_,_)=>{if(state.Count==0&&state.Generation==generation)Restore(owner,state);};
            state.Blur.BeginAnimation(BlurEffect.RadiusProperty,fade,HandoffBehavior.SnapshotAndReplace);
        });
    }
    private static void Activate(Window owner,State state){
        using var trace=HubPerformanceTrace.Measure("modal.blur.activate");
        if(state.Count<=0)return;
        state.PendingActivation=false;
        EnableOwnerCache(owner,state);
        UpdateRadius(state);
    }
    private static void ActivatePending(Window? owner){
        if(owner!=null&&states.TryGetValue(owner,out var state)&&state.PendingActivation)
            Activate(owner,state);
    }
    private static void UpdateRadius(State state)
    {
        double radius=Hub?.GraphicsProfile==0||HubPerformanceTrace.Skip("blur")?0:Hub?.GraphicsProfile==2?10:7;
        if(state.TargetRadius==radius)return;
        state.TargetRadius=radius;
        int generation=++state.Generation;
        bool active=ReferenceEquals(state.Root.Effect,state.Blur);
        if(!active&&radius==0)return;
        if(!active){state.Blur.Radius=0;state.Root.SetCurrentValue(UIElement.EffectProperty,state.Blur);}
        double from=state.Blur.Radius;
        var transition=Transition(from,radius,240);
        transition.Completed+=(_,_)=>{
            if(state.Count<=0||state.Generation!=generation)return;
            // Keep the final value, not an indefinitely attached animation clock.
            state.Blur.Radius=radius;
            state.Blur.BeginAnimation(BlurEffect.RadiusProperty,null);
            if(radius==0){
                if(ReferenceEquals(state.Root.Effect,state.Blur))state.Root.SetCurrentValue(UIElement.EffectProperty,state.Previous);
                DisableOwnerCache(state);
            }
        };
        state.Blur.BeginAnimation(BlurEffect.RadiusProperty,transition,HandoffBehavior.SnapshotAndReplace);
    }
    public static void RefreshProfile(){foreach(var pair in states)if(pair.Value.Count>0&&!pair.Value.PendingActivation){if(Hub?.GraphicsProfile!=0)EnableOwnerCache(pair.Key,pair.Value);UpdateRadius(pair.Value);}}
    internal static Size AvailableWorkArea(Window owner){
        var handle=new System.Windows.Interop.WindowInteropHelper(owner).Handle;
        var work=System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
        var dpi=VisualTreeHelper.GetDpi(owner);
        return new Size(Math.Max(280,work.Width/dpi.DpiScaleX-36),Math.Max(220,work.Height/dpi.DpiScaleY-36));
    }
    public static void Fit(Window dialog,Window owner)
    {
        var handle=new System.Windows.Interop.WindowInteropHelper(owner).Handle;
        var work=System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
        var dpi=VisualTreeHelper.GetDpi(owner);
        double w=Math.Max(280,work.Width/dpi.DpiScaleX-36),h=Math.Max(220,work.Height/dpi.DpiScaleY-36);
        dialog.MinWidth=Math.Min(dialog.MinWidth,w);dialog.MinHeight=Math.Min(dialog.MinHeight,h);
        dialog.MaxWidth=Math.Min(dialog.MaxWidth,w);dialog.MaxHeight=Math.Min(dialog.MaxHeight,h);
        if(double.IsFinite(dialog.Width))dialog.Width=Math.Min(dialog.Width,w);
        if(double.IsFinite(dialog.Height))dialog.Height=Math.Min(dialog.Height,h);
    }
    public static void FadeIn(Window dialog)
    {
        if(Hub?.GraphicsProfile==0||dialog.Content is not UIElement content)return;
        var fade=new DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(260)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        Timeline.SetDesiredFrameRate(fade,PopupFrameBudget);
        content.BeginAnimation(UIElement.OpacityProperty,fade,HandoffBehavior.SnapshotAndReplace);
    }
    internal static bool IsTopModal(Window dialog)=>modals.Count>0&&ReferenceEquals(modals[modals.Count-1],dialog);
    public static bool? ShowDialog(Window dialog,bool animate=true,bool canClose=true)
    {
        HubPerformanceTrace.Mark("modal.open.request");
        var diagnosticDriver=HubPerformanceTrace.TakeModalDriver();
        var owner=CurrentOwner(dialog.Owner);
        if(owner!=null&&!ReferenceEquals(owner,dialog)){dialog.Owner=owner;Fit(dialog,owner);}
        using var bounds=ModalWorkArea.Track(dialog,owner);
        using var blur=Blur(owner,deferActivation:animate);
        modals.Add(dialog);
        using var feedback=new GlassFocusFeedback(dialog,canClose);
        // Do not run the opacity animation during initial measure/arrange.
        // Hold the original starting opacity until the first content render.
        UIElement? openingContent=animate&&Hub?.GraphicsProfile!=0?dialog.Content as UIElement:null;
        if(openingContent!=null)
            openingContent.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.25,.25,TimeSpan.Zero),HandoffBehavior.SnapshotAndReplace);
        // Stagger the first layout and full-window blur allocation.
        // Keep the popup's 60 Hz fade and the original blur radius/duration.
        var startBlur=new DispatcherTimer(DispatcherPriority.Background,dialog.Dispatcher){Interval=TimeSpan.FromMilliseconds(70)};
        startBlur.Tick+=(_,_)=>{
            startBlur.Stop();
            if(dialog.IsVisible)ActivatePending(owner);
        };
        // Sample only the opening animation, not an always-on frame counter.
        // Stopwatch intervals between WPF Rendering callbacks are a proxy, not GPU present times.
        var openClock=System.Diagnostics.Stopwatch.StartNew();
        var sampleClock=new System.Diagnostics.Stopwatch();
        var sampleTimer=new DispatcherTimer(DispatcherPriority.Background,dialog.Dispatcher){Interval=TimeSpan.FromMilliseconds(520)};
        var intervals=new List<double>(40);
        double firstRenderMs=-1,lastFrameMs=-1;
        TimeSpan lastRender=TimeSpan.MinValue;
        bool sampling=false;
        EventHandler frame=(_,e)=>{
            if(e is not RenderingEventArgs rendering||rendering.RenderingTime==lastRender)return;
            lastRender=rendering.RenderingTime;
            double now=sampleClock.Elapsed.TotalMilliseconds;
            if(lastFrameMs>=0)intervals.Add(now-lastFrameMs);
            lastFrameMs=now;
        };
        void StopSample(){
            sampleTimer.Stop();
            if(sampling){CompositionTarget.Rendering-=frame;sampling=false;sampleClock.Stop();}
        }
        sampleTimer.Tick+=(_,_)=>StopSample();
        EventHandler? opened=null;
        opened=(_,_)=>{
            dialog.ContentRendered-=opened;
            firstRenderMs=openClock.Elapsed.TotalMilliseconds;HubPerformanceTrace.Metric("modal.first-render.ms",firstRenderMs);HubPerformanceTrace.Mark("modal.rendered");
            if(openingContent!=null){
                sampleClock.Start();sampling=true;CompositionTarget.Rendering+=frame;sampleTimer.Start();
                FadeIn(dialog);
            }
            if(animate&&owner!=null&&states.TryGetValue(owner,out var state)&&state.PendingActivation)startBlur.Start();
            if(diagnosticDriver!=null)diagnosticDriver(dialog);
        };
        dialog.ContentRendered+=opened;
        try{return dialog.ShowDialog();}
        finally{
            HubPerformanceTrace.Mark("modal.closed");startBlur.Stop();StopSample();
            dialog.ContentRendered-=opened;
            if(openingContent!=null)openingContent.BeginAnimation(UIElement.OpacityProperty,null);
            modals.Remove(dialog);
            if(firstRenderMs>=0&&animate){
                try{
                    double max=0;int over25=0,over50=0;
                    foreach(double ms in intervals){max=Math.Max(max,ms);if(ms>25)over25++;if(ms>50)over50++;}
                    var directory=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","FXHub");
                    System.IO.Directory.CreateDirectory(directory);
                    var report=FormattableString.Invariant($"Performance | First render: {firstRenderMs:F1} ms | Frame intervals: {intervals.Count} | Max interval: {max:F1} ms | Over 25 ms: {over25} | Over 50 ms: {over50} | WPF tier: {RenderCapability.Tier>>16}");
                    // A single bounded local log; no titles, paths or diagnostic report data.
                    var path=System.IO.Path.Combine(directory,"modal-timing.txt");
                    if(System.IO.File.Exists(path)&&new System.IO.FileInfo(path).Length>32768)System.IO.File.Delete(path);
                    System.IO.File.AppendAllText(path,report+Environment.NewLine);
                }catch(Exception){/* Optional performance measurement. */}
            }
        }
    }
    public static void Attach(Window dialog,bool animate=true)
    {
        // For modeless progress dialogs only. NeonToast owns its positioning and never blurs the owner.
        var owner=CurrentOwner(dialog.Owner);var lease=Blur(owner);
        if(owner!=null)Fit(dialog,owner);
        var bounds=ModalWorkArea.Track(dialog,owner);
        dialog.Closed+=(_,_)=>{bounds.Dispose();lease.Dispose();};
        if(animate)dialog.Loaded+=(_,_)=>FadeIn(dialog);
    }
    // Shared readable glass: retain theme hue and highlights, never expose underlying text.
    internal static Brush ReadableSurface(Window owner,bool card=false)
    {
        var bg=owner.TryFindResource("BgBrush") as SolidColorBrush;
        var source=owner.TryFindResource(card?"CardFillBrush":"HeaderFillBrush") as Brush;
        byte alpha=(byte)(Hub?.GraphicsProfile==0?255:card?255:248);
        Color Solid(Color c){c.A=alpha;return c;}
        if(source is LinearGradientBrush linear){
            var brush=linear.CloneCurrentValue();brush.Opacity=1;
            foreach(var stop in brush.GradientStops)stop.Color=Solid(stop.Color);
            brush.Freeze();return brush;
        }
        var color=(source as SolidColorBrush)?.Color??bg?.Color??Color.FromRgb(21,26,48);
        var solid=new SolidColorBrush(Solid(color));solid.Freeze();return solid;
    }
    internal static System.Windows.Shapes.Path VectorGlyph(string data,Brush ink,double size=18)
    {
        return new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Width=size,Height=size,Stretch=Stretch.Uniform,Stroke=ink,StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,IsHitTestVisible=false};
    }
    internal const string CloseGlyph="M3,3 L15,15 M15,3 L3,15";
    public static void StyleClose(Button button,Window owner)
    {
        bool light=owner.TryFindResource("BgBrush") is SolidColorBrush bg&&bg.Color.R>150;
        var color=light?Color.FromRgb(180,32,55):Color.FromRgb(255,87,111);
        var ink=new SolidColorBrush(color);
        var surface=new SolidColorBrush(Color.FromArgb(30,color.R,color.G,color.B));
        var stroke=new SolidColorBrush(Color.FromArgb(155,color.R,color.G,color.B));
        var glyph=VectorGlyph(CloseGlyph,ink,18);
        button.Content=glyph;button.Width=42;button.Height=34;button.Foreground=ink;button.Background=surface;button.BorderBrush=stroke;button.BorderThickness=new Thickness(1);
        var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        foreach(var pair in new[]{(Border.BackgroundProperty,Control.BackgroundProperty),(Border.BorderBrushProperty,Control.BorderBrushProperty),(Border.BorderThicknessProperty,Control.BorderThicknessProperty)})
            frame.SetValue(pair.Item1,new TemplateBindingExtension(pair.Item2));
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);frame.AppendChild(presenter);
        button.Template=new ControlTemplate(typeof(Button)){VisualTree=frame};
        if(button.Tag as string!="GlassModalClose"){
            button.Tag="GlassModalClose";
            button.MouseEnter+=(_,_)=>{if(button.Foreground is SolidColorBrush b){var c=b.Color;button.BorderBrush=b;button.Background=new SolidColorBrush(Color.FromArgb(55,c.R,c.G,c.B));}};
            button.MouseLeave+=(_,_)=>{if(button.Foreground is SolidColorBrush b){var c=b.Color;button.BorderBrush=new SolidColorBrush(Color.FromArgb(155,c.R,c.G,c.B));button.Background=new SolidColorBrush(Color.FromArgb(30,c.R,c.G,c.B));}};
        }
    }
}
