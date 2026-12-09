using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace VocalRemoverX;

// A non-interactive, clipped reflection layer. No layout or control template changes.
public static class LiquidHover
{
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(LiquidHover), new PropertyMetadata(false, Changed));
    public static void SetEnabled(DependencyObject target, bool value) => target.SetValue(EnabledProperty,value);
    public static bool GetEnabled(DependencyObject target) => (bool)target.GetValue(EnabledProperty);
    private static readonly System.Collections.Generic.List<Reflection> activeReflections=new();internal static bool LegacyLargeSurface{get;set;}
    private sealed class MoveStamp{internal long Last;}private static long lastEnter;private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement,MoveStamp> moveStamps=new();
    private static readonly DependencyProperty ReflectionProperty = DependencyProperty.RegisterAttached(
        "Reflection", typeof(Reflection), typeof(LiquidHover), new PropertyMetadata(null));

    private static void Changed(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if(d is not FrameworkElement element)return;
        if((bool)e.NewValue)
        {
            element.MouseEnter+=Enter; element.MouseMove+=Move; element.MouseLeave+=Leave; element.Unloaded+=Unloaded;
        }
        else
        {
            element.MouseEnter-=Enter; element.MouseMove-=Move; element.MouseLeave-=Leave; element.Unloaded-=Unloaded;
            Remove(element);
        }
    }
    private static void Enter(object sender, MouseEventArgs e)
    {
        if(sender is not FrameworkElement element || !element.IsEnabled)return;
        if(!OwnsPointer(element,e.OriginalSource as DependencyObject))return;
        EnterAt(element,e.GetPosition(element));
    }
    private static bool OwnsPointer(FrameworkElement owner,DependencyObject? source){for(var p=source;p!=null;){if(ReferenceEquals(p,owner))return true;if(p is FrameworkElement f&&GetEnabled(f))return false;p=p is Visual or System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(p):LogicalTreeHelper.GetParent(p);}return false;}
    private static void EnterAt(FrameworkElement element,Point point)
    {
        if(Window.GetWindow(element) is Window owner&&GlassModal.IsBlurred(owner))return;
        var hub=Window.GetWindow(element) as MainWindow ?? Application.Current?.MainWindow as MainWindow;
        double intensity=hub?.LiquidHoverIntensity ?? .25;if(hub!=null&&!hub.GraphicsMotionActive)return;
        if(intensity<=0)return;
        hub?.NoteSeasonalHover();
        var reflection=element.GetValue(ReflectionProperty) as Reflection;
        if(reflection==null)
        {
            long now=Environment.TickCount64;if(!HubPerformanceTrace.UiScenario&&now-lastEnter<55)return;lastEnter=now;
            if(!HubPerformanceTrace.UiScenario){var ownerWindow=Window.GetWindow(element);for(int i=activeReflections.Count-1;i>=0;i--){var old=activeReflections[i];if(ReferenceEquals(old.Owner,ownerWindow)&&old.AdornedElement is FrameworkElement stale)Remove(stale);}}
            var layer=AdornerLayer.GetAdornerLayer(element);
            if(layer==null)return;
            reflection=new Reflection(element,layer);
            element.SetValue(ReflectionProperty,reflection);layer.Add(reflection);activeReflections.Add(reflection);
        }
        reflection.Update(point,intensity,hub?.LiquidHoverLightTheme==true);
        HubPerformanceTrace.Mark("hover.glass.enter");reflection.FadeIn();
        // Bound only obsolete fading overlays, never the active pointer highlight.
        int fading=0;var window=Window.GetWindow(element);
        for(int i=activeReflections.Count-1;i>=0;i--){var old=activeReflections[i];if(!old.Fading||!ReferenceEquals(old.Owner,window))continue;if(++fading>4&&old.AdornedElement is FrameworkElement stale){Remove(stale);HubPerformanceTrace.Mark("hover.glass.retire-stale");}}
    }
    internal static void DiagnosticMove(FrameworkElement element,double fraction)
        =>DiagnosticMoveAt(element,new Point(element.ActualWidth*fraction,element.ActualHeight*.45));
    internal static void DiagnosticEnter(FrameworkElement element,Point point){
        if(HubPerformanceTrace.UiScenario&&element.IsVisible&&element.IsEnabled&&GetEnabled(element))EnterAt(element,point);
    }
    internal static void DiagnosticMoveAt(FrameworkElement element,Point point){
        using var trace=HubPerformanceTrace.Measure("mouse.glass.synthetic");
        if(!HubPerformanceTrace.UiScenario||!element.IsVisible||!element.IsEnabled||!GetEnabled(element))return;
        if(element.GetValue(ReflectionProperty) is Reflection reflection){
            var hub=Application.Current?.MainWindow as MainWindow;
            reflection.Update(point,hub?.LiquidHoverIntensity??0,hub?.LiquidHoverLightTheme==true);
        }else EnterAt(element,point);
    }
    internal static void DiagnosticLeave(FrameworkElement element)
    {
        if(!HubPerformanceTrace.UiScenario)return;
        if(element.GetValue(ReflectionProperty) is Reflection reflection)
            reflection.FadeOut(()=>{if(ReferenceEquals(element.GetValue(ReflectionProperty),reflection))Remove(element);});
    }
    private static void Move(object sender, MouseEventArgs e)
    {
        if(sender is not FrameworkElement element || !element.IsEnabled || !element.IsMouseOver)return;
        var stamp=moveStamps.GetValue(element,_=>new MoveStamp());long now=Environment.TickCount64;if(now-stamp.Last<16)return;stamp.Last=now;using var trace=HubPerformanceTrace.Measure("mouse.glass.move");
        if(!OwnsPointer(element,e.OriginalSource as DependencyObject)){if(element.GetValue(ReflectionProperty) is Reflection parent)parent.FadeOut(()=>{if(ReferenceEquals(element.GetValue(ReflectionProperty),parent))Remove(element);});return;}
        if(element.GetValue(ReflectionProperty) is not Reflection reflection){
            Enter(sender,e);return;
        }
        if(reflection.Fading)reflection.FadeIn();
        // The owner is stable until Unloaded removes the adorner. Avoid walking
        // the visual tree twice per routed mouse event.
        var owner=reflection.Owner;
        if(owner!=null&&GlassModal.IsBlurred(owner)){Remove(element);return;}
        var hub=owner as MainWindow??Application.Current?.MainWindow as MainWindow;
        double intensity=hub?.LiquidHoverIntensity??.25;
        hub?.NoteSeasonalHover();
        if(hub!=null&&!hub.GraphicsMotionActive){Remove(element);return;}
        if(intensity<=0){Remove(element);return;}
        reflection.Update(e.GetPosition(element),intensity,hub?.LiquidHoverLightTheme==true);
    }
    private static void Leave(object sender, MouseEventArgs e)
    {
        if(sender is FrameworkElement element && element.GetValue(ReflectionProperty) is Reflection reflection)
            reflection.FadeOut(()=>{if(!element.IsMouseOver && ReferenceEquals(element.GetValue(ReflectionProperty),reflection))Remove(element);});
    }
    private static void Unloaded(object sender, RoutedEventArgs e){if(sender is FrameworkElement element)Remove(element);}
    internal static void ClearAll(Window owner){foreach(var r in activeReflections.ToArray())if(ReferenceEquals(r.Owner,owner)&&r.AdornedElement is FrameworkElement e)Remove(e);}
    private static void Remove(FrameworkElement element)
    {
        if(element.GetValue(ReflectionProperty) is not Reflection reflection)return;
        element.ClearValue(ReflectionProperty);activeReflections.Remove(reflection);
        reflection.Stop();
        reflection.Layer.Remove(reflection);
    }

    private sealed class Reflection : AnimatedDrawingAdorner
    {
        public AdornerLayer Layer {get;}
        public Window? Owner {get;}
        public bool Fading {get;private set;}
        private int fadeGeneration;
        private Point flowPoint=new(.5,.5);
        private double strength=.25;
        private bool light;
        private Point target=new Point(.5,.5);
        private IDisposable? motion;
        private long paletteChecked;
        private double lastInputStrength=-1;
        private bool inputLight;
        private bool targetPending;
        private Point pendingPoint;
        private double pendingIntensity;
        private bool pendingLight;
        private IDisposable? pendingFrame;
        private void StopMotion(){motion?.Dispose();motion=null;}
        private long lastFrame;
        public void Stop(){fadeGeneration++;StopMotion();pendingFrame?.Dispose();pendingFrame=null;targetPending=false;BeginAnimation(UIElement.OpacityProperty,null);}
        private void StepMotion()
        {
            ApplyPending();
            if(!AdornedElement.IsVisible || Owner?.WindowState==WindowState.Minimized){StopMotion();return;}
            if(Owner is Window owner&&GlassModal.IsBlurred(owner)){StopMotion();return;}
            long now=Environment.TickCount64;
            double dt=Math.Clamp(now-lastFrame,1,80);
            lastFrame=now;
            var current=flowPoint;
            var delta=target-current;
            if(delta.Length<.0015){flowPoint=target;Redraw();StopMotion();return;}
            // Frame-rate-independent viscous follow; ~800 ms to settle.
            flowPoint=current+delta*(1-Math.Exp(-dt/190.0));Redraw();
        }
        // Shared, frozen specular textures: the gradient itself never changes
        // shape, only its position and opacity. Keep the 60 Hz Ultra motion.
        private static ImageSource? darkSpecular,lightSpecular;
        private static ImageSource SpecularTexture(bool lightTheme)
        {
            var cached=lightTheme?lightSpecular:darkSpecular;
            if(cached!=null)return cached;
            const int size=256;
            var color=lightTheme?Colors.White:Color.FromRgb(228,239,255);
            Color At(double alpha)=>Color.FromArgb((byte)(alpha*.65),color.R,color.G,color.B);
            var brush=new RadialGradientBrush{Center=new Point(.5,.5),GradientOrigin=new Point(.5,.5),RadiusX=.5,RadiusY=.5};
            brush.GradientStops.Add(new GradientStop(At(lightTheme?16:25),0));
            brush.GradientStops.Add(new GradientStop(At(lightTheme?5:7),.55));
            brush.GradientStops.Add(new GradientStop(Colors.Transparent,1));
            brush.Freeze();
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())dc.DrawRectangle(brush,null,new Rect(0,0,size,size));
            var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
            bitmap.Render(visual);bitmap.Freeze();
            if(lightTheme)lightSpecular=bitmap;else darkSpecular=bitmap;
            return bitmap;
        }
        private Color tint=Color.FromRgb(117,212,239);
        private GradientStopCollection? skinStops,rimStops;
        private Pen? innerPen;
        private RectangleGeometry? outerClip,viewportClip;
        private void PreparePalette(){
            if(skinStops!=null&&rimStops!=null&&innerPen!=null)return;
            var highlight=light?Colors.White:Color.FromRgb(228,239,255);
            var shadow=light?Color.FromRgb(48,73,109):Color.FromRgb(7,12,30);
            skinStops=new GradientStopCollection{
                new GradientStop(Tone(highlight,light?20:24),0),
                new GradientStop(Tone(tint,light?5:7),.48),
                new GradientStop(Tone(shadow,light?14:22),1)};
            rimStops=new GradientStopCollection{
                new GradientStop(Tone(highlight,light?108:125),0),
                new GradientStop(Tone(highlight,32),.34),
                new GradientStop(Tone(shadow,75),.7),
                new GradientStop(Tone(highlight,70),1)};
            var inner=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            inner.GradientStops.Add(new GradientStop(Tone(highlight,48),0));
            inner.GradientStops.Add(new GradientStop(Tone(highlight,0),.15));
            inner.GradientStops.Add(new GradientStop(Tone(shadow,0),.83));
            inner.GradientStops.Add(new GradientStop(Tone(shadow,44),1));
            skinStops.Freeze();rimStops.Freeze();inner.Freeze();
            innerPen=new Pen(inner,.65);innerPen.Freeze();
        }
        private RectangleGeometry ClipFor(ref RectangleGeometry? cached,Rect rect,double radius){
            if(cached==null||cached.Rect!=rect||cached.RadiusX!=radius){
                cached=new RectangleGeometry(rect,radius,radius);cached.Freeze();
            }
            return cached;
        }
        public Reflection(FrameworkElement element,AdornerLayer layer):base(element)
        {
            Layer=layer;Owner=Window.GetWindow(element);IsHitTestVisible=false;Focusable=false;Opacity=0;

        }
        public void Update(Point point,double intensity,bool lightTheme){
            pendingPoint=point;pendingIntensity=intensity;pendingLight=lightTheme;targetPending=true;
            // Keep the latest pointer position; expensive palette/animation setup
            // runs at the visual cadence, not at every mouse report.
            if(motion!=null||pendingFrame!=null)return;
            pendingFrame=UiAnimationClock.Start(()=>{
                pendingFrame?.Dispose();pendingFrame=null;ApplyPending();
            },33);
        }
        private void ApplyPending(){
            if(!targetPending)return;
            targetPending=false;ApplyTarget(pendingPoint,pendingIntensity,pendingLight);
        }
        private void ApplyTarget(Point point,double intensity,bool lightTheme)
        {
            double w=Math.Max(1,AdornedElement.RenderSize.Width),h=Math.Max(1,AdornedElement.RenderSize.Height);
            target=new Point(Math.Clamp(point.X/w,0,1),Math.Clamp(point.Y/h,0,1));
            // Keep the normal 25% setting visibly liquid, without making text hazy.
            long now=Environment.TickCount64;
            // The latest pointer target above is always retained; palette work
            // need not be repeated at the mouse hardware reporting rate.
            if(lastInputStrength==intensity&&inputLight==lightTheme&&paletteChecked!=0&&now-paletteChecked<100&&motion!=null)return;
            lastInputStrength=intensity;inputLight=lightTheme;
            double nextStrength=Math.Sqrt(Math.Clamp(intensity,0,1));
            // Do not traverse resource dictionaries for every raw mouse report.
            var nextTint=tint;
            if(paletteChecked==0||light!=lightTheme||now-paletteChecked>=100){
                paletteChecked=now;
                nextTint=((AdornedElement as FrameworkElement)?.TryFindResource("AccentBrush") as SolidColorBrush)?.Color ?? Color.FromRgb(117,212,239);
            }
            bool appearanceChanged=strength!=nextStrength||light!=lightTheme||tint!=nextTint;
            strength=nextStrength;light=lightTheme;tint=nextTint;
            if(motion==null&& (target-flowPoint).Length>=.0015){
                var hub=Application.Current?.MainWindow as MainWindow;
                lastFrame=now;
                motion=UiAnimationClock.Start(StepMotion,hub?.GraphicsProfile==2&&!hub.IsSeparating&&(LegacyLargeSurface||AdornedElement.RenderSize.Height<180)?16:33);
            }
            // Raw mouse events only update the target. Draw directly on the retained visual.
            if(appearanceChanged){skinStops=null;rimStops=null;innerPen=null;Redraw();}
        }
        private Color Tone(Color color,double alpha)
            =>Color.FromArgb((byte)Math.Clamp(alpha*strength*.65,0,255),color.R,color.G,color.B);
        private static StreamGeometry Surface(Rect r,double tl,double tr,double br,double bl)
        {
            double l=r.Left,t=r.Top,rr=r.Right,bb=r.Bottom;
            var shape=new StreamGeometry();
            using(var g=shape.Open())
            {
                g.BeginFigure(new Point(l+tl,t),true,true);
                g.LineTo(new Point(rr-tr,t),true,false);
                g.QuadraticBezierTo(new Point(rr,t),new Point(rr,t+tr),true,false);
                g.LineTo(new Point(rr,bb-br),true,false);
                g.QuadraticBezierTo(new Point(rr,bb),new Point(rr-br,bb),true,false);
                g.LineTo(new Point(l+bl,bb),true,false);
                g.QuadraticBezierTo(new Point(l,bb),new Point(l,bb-bl),true,false);
                g.LineTo(new Point(l,t+tl),true,false);
                g.QuadraticBezierTo(new Point(l,t),new Point(l+tl,t),true,false);
            }
            shape.Freeze();return shape;
        }
        public void FadeIn(){if(!Fading&&Opacity>=.99)return;Fading=false;fadeGeneration++;BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(460)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut}},HandoffBehavior.SnapshotAndReplace);}
        public void FadeOut(Action completed)
        {
            // Keep the full fade; the pointer has left, so the old highlight need not chase it.
            if(Fading)return;Fading=true;int generation=++fadeGeneration;StopMotion();pendingFrame?.Dispose();pendingFrame=null;targetPending=false;
            var animation=new DoubleAnimation(0,TimeSpan.FromMilliseconds(780)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut}};
            animation.Completed+=(_,_)=>{if(generation==fadeGeneration&&Fading)completed();};
            BeginAnimation(UIElement.OpacityProperty,animation,HandoffBehavior.SnapshotAndReplace);
        }
        protected override void DrawFrame(DrawingContext dc)
        {
            using var trace=HubPerformanceTrace.Measure("glass.reflection.draw");
            double w=AdornedElement.RenderSize.Width,h=AdornedElement.RenderSize.Height;
            if(w<2||h<2)return;
            // Do not paint over neighboring cards or outside a scrolling viewport.
            var bounds=new Rect(0,0,w,h);
            var visible=bounds;
            for(DependencyObject? p=VisualTreeHelper.GetParent(AdornedElement);p!=null;p=VisualTreeHelper.GetParent(p))
            {
                if(p is ScrollContentPresenter viewport)
                {
                    try
                    {
                        var clip=viewport.TransformToVisual(AdornedElement).TransformBounds(new Rect(viewport.RenderSize));
                        visible.Intersect(clip);
                        if(visible.IsEmpty)return;
                    }catch(InvalidOperationException){}
                }
            }
            double radius=AdornedElement is Border border?border.CornerRadius.TopLeft:AdornedElement is ComboBox?Math.Min(11,h/2):AdornedElement is ComboBoxItem?Math.Min(8,h/2):AdornedElement is System.Windows.Controls.Button?Math.Min(11,h/2):Math.Min(12,h/3);
            if(strength<=0)return;
            var point=flowPoint;
            double nx=point.X*2-1,ny=point.Y*2-1;
            // Wide panels retain a liquid highlight, but never regenerate a full-panel gradient mesh.
            // Clip a small cached specular texture to the stable panel; controls retain the original liquid effect.
            if(!LegacyLargeSurface&&w*h>=70000&&h>=90){
                dc.PushClip(ClipFor(ref viewportClip,visible,0));dc.PushClip(ClipFor(ref outerClip,bounds,radius));
                double size=Math.Min(330,Math.Max(160,h*.85));
                var spot=new Rect(point.X*w-size*.5,point.Y*h-size*.5,size,size);
                dc.PushOpacity(strength*.9);dc.DrawImage(SpecularTexture(light),spot);dc.Pop();dc.Pop();dc.Pop();return;
            }
            // Move the glass skin, not the control, text, or native window.
            // Its outline remains inside the stable outer corner mask.
            double inset=2.6;
            double travel=Math.Min(1.9,Math.Min(w,h)*.07)*(.6+.4*strength);
            double dx=nx*travel,dy=ny*travel;
            double stretchX=Math.Abs(nx)*.45,stretchY=Math.Abs(ny)*.45;
            var glass=new Rect(inset+dx-stretchX,inset+dy-stretchY,Math.Max(0,w-2*inset+2*stretchX),Math.Max(0,h-2*inset+2*stretchY));
            if(glass.Width<2||glass.Height<2)return;
            double maxRadius=Math.Min(glass.Width,glass.Height)*.48;
            double corner(double delta)=>Math.Clamp(radius+delta,Math.Min(2,maxRadius),maxRadius);
            double tl=corner(-nx*.65-ny*.45),tr=corner(nx*.65-ny*.45),br=corner(nx*.65+ny*.45),bl=corner(-nx*.65+ny*.45);
            var shape=Surface(glass,tl,tr,br,bl);
            // Preserve the exact moving geometry and gradient endpoints.
            // Reuse immutable color stops, inner pen and stable clip shapes.
            PreparePalette();
            var from=new Point(.5+nx*.42,.16+ny*.13);
            var to=new Point(.5-nx*.38,.84+ny*.13);
            var skin=new LinearGradientBrush{StartPoint=from,EndPoint=to,GradientStops=skinStops!};
            var rim=new LinearGradientBrush{StartPoint=from,EndPoint=to,GradientStops=rimStops!};
            skin.Freeze();rim.Freeze();
            var rimPen=new Pen(rim,1.05);rimPen.Freeze();
            dc.PushClip(ClipFor(ref viewportClip,visible,0));
            dc.PushClip(ClipFor(ref outerClip,bounds,radius));
            dc.DrawGeometry(skin,rimPen,shape);
            // Broad moving specular highlight, not a hard traveling stripe.
            var specular=new ImageBrush(SpecularTexture(light)){
                ViewportUnits=BrushMappingMode.RelativeToBoundingBox,
                Viewport=new Rect(.5+nx*.38-.7,.5+ny*.38-.85,1.4,1.7),
                Stretch=Stretch.Fill,TileMode=TileMode.None,Opacity=strength
            };
            specular.Freeze();dc.DrawGeometry(specular,null,shape);
            if(glass.Width>6&&glass.Height>6)
            {
                var inside=glass;inside.Inflate(-1.6,-1.6);
                dc.DrawGeometry(null,innerPen,Surface(inside,Math.Max(0,tl-1.6),Math.Max(0,tr-1.6),Math.Max(0,br-1.6),Math.Max(0,bl-1.6)));
            }
            dc.Pop();dc.Pop();
        }
    }
}
