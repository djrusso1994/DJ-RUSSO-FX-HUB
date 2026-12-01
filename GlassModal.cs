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
        public CacheMode? PreviousCache;
        public BitmapCache? LiveCache;
        public BlurEffect Blur=null!;
        public int Count;
        public int Generation;
        public bool Applied;
        public double TargetRadius=-1;
        public DispatcherOperation? Pending;
        public EventHandler? Closed;
        public DispatcherTimer? Monitor;
        public long LastSample;
        public int SlowSamples;
        public int QualityStep;
        public bool SoftOnly;
        public int LastProfile=-1;
    }
    private sealed class Lease:IDisposable
    {
        private Action? release;
        public Lease(Action? release){this.release=release;}
        public void Dispose(){var action=release;release=null;action?.Invoke();}
    }
    private static readonly Dictionary<Window,State> states=new();
    private static readonly List<Window> modals=new();
    private static MainWindow? Hub=>Application.Current?.MainWindow as MainWindow;
    private static int Tier=>RenderCapability.Tier>>16;
    private static int AdaptiveStep;
    // Runtime-only safety budget; do not overwrite a user's saved graphics profile.
    internal static bool IsBackgroundBlurred(Window owner)=>states.TryGetValue(owner,out var state)&&state.Count>0&&state.Applied;
    internal static int BackgroundFrameInterval(Window owner)=>IsBackgroundBlurred(owner)?(Tier<2||AdaptiveStep>0?100:67):0;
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
    public static IDisposable Blur(Window? owner)
    {
        if(owner==null||!owner.IsLoaded||!owner.IsVisible||owner.WindowState==WindowState.Minimized||owner.Content is not UIElement root)
            return new Lease(null);
        if(!states.TryGetValue(owner,out var state))
        {
            // RenderingBias.Performance + Box filter avoids the more expensive
            // Gaussian kernel on a large, continuously changing surface.
            state=new State{Root=root,Previous=root.Effect,PreviousCache=root.CacheMode,QualityStep=AdaptiveStep,
                Blur=new BlurEffect{Radius=0,RenderingBias=RenderingBias.Performance,KernelType=KernelType.Box}};
            states[owner]=state;
            state.Closed=(_,_)=>Remove(owner,state);
            owner.Closed+=state.Closed;
        }
        state.Count++;state.Generation++;
        QueueApply(owner,state);
        return new Lease(()=>{
            if(state.Count<=0)return;
            if(--state.Count>0)return;
            int generation=++state.Generation;
            state.Pending?.Abort();state.Pending=null;
            StopMonitor(state);
            if(!state.Applied||!owner.IsVisible||owner.WindowState==WindowState.Minimized||Hub?.GraphicsProfile==0||state.SoftOnly||Tier<2||state.QualityStep>0){Remove(owner,state);return;}
            // Keep the existing live cache until the short reveal has completed.
            var fade=new DoubleAnimation(0,TimeSpan.FromMilliseconds(145)){
                EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut}};
            fade.Completed+=(_,_)=>{if(state.Count==0&&state.Generation==generation)Remove(owner,state);};
            state.TargetRadius=-1;
            state.Blur.BeginAnimation(BlurEffect.RadiusProperty,fade,HandoffBehavior.SnapshotAndReplace);
        });
    }
    private static double CacheScale(Window owner,State state)
    {
        var dpi=VisualTreeHelper.GetDpi(owner);
        double width=Math.Max(1,owner.ActualWidth*dpi.DpiScaleX),height=Math.Max(1,owner.ActualHeight*dpi.DpiScaleY);
        bool ultra=Hub?.GraphicsProfile==2;
        // A live render cache, not a frozen screenshot. WPF invalidates it
        // whenever an animated child changes. Limit the backing pixel budget.
        double maxPixels=ultra?1_100_000:600_000;
        if(Tier==1)maxPixels=Math.Min(maxPixels,350_000);
        if(Tier==0)maxPixels=Math.Min(maxPixels,180_000);
        maxPixels/=Math.Pow(1.75,state.QualityStep);
        // Software rendering uses inexpensive live downsampling instead of a full-window pixel shader.
        if(state.SoftOnly)maxPixels=Math.Min(maxPixels,90_000);
        return Math.Clamp(Math.Sqrt(maxPixels/(width*height)),.09,1);
    }
    private static void QueueApply(Window owner,State state)
    {
        if(state.Pending?.Status==DispatcherOperationStatus.Pending)return;
        // Allow the owned window's first layout/render to proceed before
        // allocating the blurred owner surface. Avoid two expensive first frames together.
        state.Pending=owner.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
            state.Pending=null;
            if(state.Count>0&&states.TryGetValue(owner,out var current)&&ReferenceEquals(current,state))
                UpdateRadius(owner,state);
        }));
    }
    private static void StopMonitor(State state)
    {
        state.Monitor?.Stop();state.Monitor=null;state.SlowSamples=0;
    }
    private static void StartMonitor(Window owner,State state)
    {
        if(state.Monitor!=null||state.Count==0||state.SoftOnly||Hub?.GraphicsProfile==0)return;
        state.LastSample=Environment.TickCount64;
        var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(180)};
        state.Monitor=timer;
        timer.Tick+=(_,_)=>{
            long now=Environment.TickCount64,elapsed=now-state.LastSample;state.LastSample=now;
            if(state.Count==0||!owner.IsVisible||owner.WindowState==WindowState.Minimized){StopMonitor(state);return;}
            // Measure UI dispatcher responsiveness, not GPU FPS. Ignore isolated stalls.
            if(elapsed>300)state.SlowSamples++;else state.SlowSamples=0;
            if(state.SlowSamples<2)return;
            state.SlowSamples=0;
            if(state.QualityStep<2){state.QualityStep++;AdaptiveStep=Math.Max(AdaptiveStep,state.QualityStep);UpdateRadius(owner,state);}
            else StopMonitor(state);
        };
        timer.Start();
    }
    private static void RestoreSurface(State state)
    {
        StopMonitor(state);
        state.Blur.BeginAnimation(BlurEffect.RadiusProperty,null);
        if(ReferenceEquals(state.Root.Effect,state.Blur))state.Root.SetCurrentValue(UIElement.EffectProperty,state.Previous);
        if(state.LiveCache!=null&&ReferenceEquals(state.Root.CacheMode,state.LiveCache))
            state.Root.SetCurrentValue(UIElement.CacheModeProperty,state.PreviousCache);
        state.LiveCache=null;state.Applied=false;state.TargetRadius=-1;state.SoftOnly=false;
    }
    private static void Remove(Window owner,State state)
    {
        state.Pending?.Abort();state.Pending=null;
        if(state.Closed!=null)owner.Closed-=state.Closed;
        RestoreSurface(state);
        if(states.TryGetValue(owner,out var current)&&ReferenceEquals(current,state))states.Remove(owner);
    }
    private static void UpdateRadius(Window owner,State state)
    {
        int profile=Hub?.GraphicsProfile??1;
        if(profile==0){if(state.Applied)RestoreSurface(state);state.LastProfile=profile;return;}
        if(state.LastProfile!=profile){state.LastProfile=profile;state.QualityStep=AdaptiveStep;}
        // Tier 0 or repeated UI stalls: live low-resolution smoothing, no expensive shader.
        bool softOnly=Tier==0||state.QualityStep>=2;
        bool modeChanged=state.SoftOnly!=softOnly;
        state.SoftOnly=softOnly;
        double scale=CacheScale(owner,state);
        double radius=profile==2?10:7;
        if(Tier==1)radius=Math.Min(radius,5);
        if(state.QualityStep>0)radius=Math.Max(3,radius-3*state.QualityStep);
        if(!state.Applied)
        {
            state.LiveCache=new BitmapCache(scale){EnableClearType=false,SnapsToDevicePixels=false};
            state.Root.SetCurrentValue(UIElement.CacheModeProperty,state.LiveCache);
            state.Applied=true;
        }
        else if(state.LiveCache!=null&&Math.Abs(state.LiveCache.RenderAtScale-scale)>.04)
            state.LiveCache.RenderAtScale=scale;
        if(softOnly)
        {
            state.Blur.BeginAnimation(BlurEffect.RadiusProperty,null);
            if(ReferenceEquals(state.Root.Effect,state.Blur))state.Root.SetCurrentValue(UIElement.EffectProperty,state.Previous);
            state.TargetRadius=-1;
            StopMonitor(state);
            return;
        }
        bool newEffect=!ReferenceEquals(state.Root.Effect,state.Blur);
        if(newEffect){state.Blur.Radius=0;state.Root.SetCurrentValue(UIElement.EffectProperty,state.Blur);}
        if(modeChanged||newEffect||state.TargetRadius!=radius)
        {
            state.TargetRadius=radius;
            if(Tier<2||state.QualityStep>0||profile==1)
            {
                // A fixed small kernel avoids reprocessing a different radius on every animation frame.
                state.Blur.BeginAnimation(BlurEffect.RadiusProperty,null);
                state.Blur.Radius=radius;
            }
            else state.Blur.BeginAnimation(BlurEffect.RadiusProperty,new DoubleAnimation(radius,TimeSpan.FromMilliseconds(150)){
                EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut}},HandoffBehavior.SnapshotAndReplace);
        }
        StartMonitor(owner,state);
    }
    public static void RefreshProfile()
    {
        foreach(var pair in states)if(pair.Value.Count>0)QueueApply(pair.Key,pair.Value);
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
        double start=Tier<2||AdaptiveStep>0?.78:.45;
        int duration=Tier<2||AdaptiveStep>0?110:170;
        content.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(start,1,TimeSpan.FromMilliseconds(duration)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
    }
    public static bool? ShowDialog(Window dialog,bool animate=true)
    {
        var owner=CurrentOwner(dialog.Owner);
        if(owner!=null&&!ReferenceEquals(owner,dialog)){dialog.Owner=owner;Fit(dialog,owner);}
        using var blur=Blur(owner);
        modals.Add(dialog);
        RoutedEventHandler opened=(_,_)=>{if(animate)FadeIn(dialog);};
        dialog.Loaded+=opened;
        try{return dialog.ShowDialog();}
        finally{dialog.Loaded-=opened;modals.Remove(dialog);}
    }
    public static void Attach(Window dialog,bool animate=true)
    {
        // For existing modeless progress and informational toasts.
        var lease=Blur(CurrentOwner(dialog.Owner));
        dialog.Closed+=(_,_)=>lease.Dispose();
        if(animate)dialog.Loaded+=(_,_)=>FadeIn(dialog);
    }
    public static void StyleClose(Button button,Window owner)
    {
        bool light=owner.TryFindResource("BgBrush") is SolidColorBrush bg&&bg.Color.R>150;
        var color=light?Color.FromRgb(180,32,55):Color.FromRgb(255,87,111);
        var ink=new SolidColorBrush(color);
        var surface=new SolidColorBrush(Color.FromArgb(30,color.R,color.G,color.B));
        var stroke=new SolidColorBrush(Color.FromArgb(155,color.R,color.G,color.B));
        var glyph=new System.Windows.Shapes.Path{Data=Geometry.Parse("M3,3 L15,15 M15,3 L3,15"),Width=16,Height=16,Stretch=Stretch.Uniform,Stroke=ink,StrokeThickness=2.2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,IsHitTestVisible=false};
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
