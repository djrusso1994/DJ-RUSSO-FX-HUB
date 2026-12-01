using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DJRussoFXHub;

// A non-interactive, clipped reflection layer. No layout or control template changes.
public static class LiquidHover
{
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(LiquidHover), new PropertyMetadata(false, Changed));
    public static void SetEnabled(DependencyObject target, bool value) => target.SetValue(EnabledProperty,value);
    public static bool GetEnabled(DependencyObject target) => (bool)target.GetValue(EnabledProperty);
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
        var hub=Window.GetWindow(element) as MainWindow ?? Application.Current?.MainWindow as MainWindow;
        double intensity=hub?.LiquidHoverIntensity ?? .25;
        if(intensity<=0)return;
        var reflection=element.GetValue(ReflectionProperty) as Reflection;
        if(reflection==null)
        {
            var layer=AdornerLayer.GetAdornerLayer(element);
            if(layer==null)return;
            reflection=new Reflection(element,layer);
            element.SetValue(ReflectionProperty,reflection);layer.Add(reflection);
        }
        reflection.Update(e.GetPosition(element),intensity,hub?.LiquidHoverLightTheme==true);
        reflection.FadeIn();
    }
    private static void Move(object sender, MouseEventArgs e)
    {
        if(sender is FrameworkElement element && element.GetValue(ReflectionProperty) is Reflection reflection)
        {
            var hub=Window.GetWindow(element) as MainWindow ?? Application.Current?.MainWindow as MainWindow;
            double intensity=hub?.LiquidHoverIntensity ?? .25;
            if(intensity<=0){Remove(element);return;}
            reflection.Update(e.GetPosition(element),intensity,hub?.LiquidHoverLightTheme==true);
        }
    }
    private static void Leave(object sender, MouseEventArgs e)
    {
        if(sender is FrameworkElement element && element.GetValue(ReflectionProperty) is Reflection reflection)
            reflection.FadeOut(()=>{if(!element.IsMouseOver && ReferenceEquals(element.GetValue(ReflectionProperty),reflection))Remove(element);});
    }
    private static void Unloaded(object sender, RoutedEventArgs e){if(sender is FrameworkElement element)Remove(element);}
    private static void Remove(FrameworkElement element)
    {
        if(element.GetValue(ReflectionProperty) is not Reflection reflection)return;
        element.ClearValue(ReflectionProperty);
        reflection.Stop();
        reflection.Layer.Remove(reflection);
    }

    private sealed class Reflection : Adorner
    {
        public AdornerLayer Layer {get;}
        private static readonly DependencyProperty FlowPointProperty=DependencyProperty.Register(
            "FlowPoint",typeof(Point),typeof(Reflection),new FrameworkPropertyMetadata(new Point(.5,.5),FrameworkPropertyMetadataOptions.AffectsRender));
        private double strength=.25;
        private bool light,initialized;
        private Point lastTarget;
        private long lastTargetTick;
        public void Stop(){BeginAnimation(UIElement.OpacityProperty,null);BeginAnimation(FlowPointProperty,null);}
        private Color tint=Color.FromRgb(117,212,239);
        public Reflection(FrameworkElement element,AdornerLayer layer):base(element)
        {
            Layer=layer;IsHitTestVisible=false;Focusable=false;Opacity=0;
        }
        public void Update(Point point,double intensity,bool lightTheme)
        {
            double w=Math.Max(1,AdornedElement.RenderSize.Width),h=Math.Max(1,AdornedElement.RenderSize.Height);
            var target=new Point(Math.Clamp(point.X/w,0,1),Math.Clamp(point.Y/h,0,1));
            strength=Math.Clamp(intensity,0,1);light=lightTheme;
            tint=((AdornedElement as FrameworkElement)?.TryFindResource("AccentBrush") as SolidColorBrush)?.Color ?? Color.FromRgb(117,212,239);
            if(!initialized){SetValue(FlowPointProperty,target);initialized=true;lastTarget=target;lastTargetTick=Environment.TickCount64;}
            else
            {
                // Ignore subpixel target changes, not the current interpolated point.
                if((target-lastTarget).Length<.003)return;
                long now=Environment.TickCount64;
                if(now-lastTargetTick<16)return;
                var current=(Point)GetValue(FlowPointProperty);
                lastTarget=target;lastTargetTick=now;
                SetValue(FlowPointProperty,target);
                BeginAnimation(FlowPointProperty,new PointAnimation(current,target,TimeSpan.FromMilliseconds(800))
                {EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop},HandoffBehavior.SnapshotAndReplace);
            }
            InvalidateVisual();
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
        public void FadeIn()=>BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(460)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut}},HandoffBehavior.SnapshotAndReplace);
        public void FadeOut(Action completed)
        {
            var animation=new DoubleAnimation(0,TimeSpan.FromMilliseconds(780)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseOut}};
            animation.Completed+=(_,_)=>completed();
            BeginAnimation(UIElement.OpacityProperty,animation,HandoffBehavior.SnapshotAndReplace);
        }
        protected override void OnRender(DrawingContext dc)
        {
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
            double radius=AdornedElement is Border border?border.CornerRadius.TopLeft:AdornedElement is ComboBox or ComboBoxItem?8:Math.Min(12,h/3);
            if(strength<=0)return;
            var point=(Point)GetValue(FlowPointProperty);
            double nx=point.X*2-1,ny=point.Y*2-1;
            // The entire glass skin flexes; no moving spot, ribbon or internal line.
            // Keep the original hit target and typography fixed, and clip to the control.
            double inset=1.6;
            var glass=new Rect(inset,inset,Math.Max(0,w-2*inset),Math.Max(0,h-2*inset));
            if(glass.Width<2||glass.Height<2)return;
            double maxRadius=Math.Min(glass.Width,glass.Height)*.48;
            double corner(double delta)=>Math.Clamp(radius+delta,Math.Min(2,maxRadius),maxRadius);
            var shape=Surface(glass,corner(0),corner(0),corner(0),corner(0));
            var highlight=light?Colors.White:Color.FromRgb(228,239,255);
            var shadow=light?Color.FromRgb(48,73,109):Color.FromRgb(7,12,30);
            // A stable vertical gradient never flips direction at the center.
            var from=new Point(.5+nx*.32,.08+ny*.06);
            var to=new Point(.5-nx*.25,.92+ny*.06);
            var skin=new LinearGradientBrush{StartPoint=from,EndPoint=to};
            skin.GradientStops.Add(new GradientStop(Tone(highlight,light?20:24),0));
            skin.GradientStops.Add(new GradientStop(Tone(tint,light?5:7),.48));
            skin.GradientStops.Add(new GradientStop(Tone(shadow,light?14:22),1));
            var rim=new LinearGradientBrush{StartPoint=from,EndPoint=to};
            rim.GradientStops.Add(new GradientStop(Tone(highlight,light?90:96),0));
            rim.GradientStops.Add(new GradientStop(Tone(highlight,32),.34));
            rim.GradientStops.Add(new GradientStop(Tone(shadow,75),.7));
            rim.GradientStops.Add(new GradientStop(Tone(highlight,46),1));
            var inner=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            inner.GradientStops.Add(new GradientStop(Tone(highlight,48),0));
            inner.GradientStops.Add(new GradientStop(Tone(highlight,0),.15));
            inner.GradientStops.Add(new GradientStop(Tone(shadow,0),.83));
            inner.GradientStops.Add(new GradientStop(Tone(shadow,44),1));
            dc.PushClip(new RectangleGeometry(visible));
            dc.PushClip(new RectangleGeometry(bounds,radius,radius));
            dc.DrawGeometry(skin,new Pen(rim,.9),shape);
            if(glass.Width>6&&glass.Height>6)
            {
                var inside=glass;inside.Inflate(-1.6,-1.6);
                dc.DrawGeometry(null,new Pen(inner,.65),Surface(inside,Math.Max(0,corner(0)-1.6),Math.Max(0,corner(0)-1.6),Math.Max(0,corner(0)-1.6),Math.Max(0,corner(0)-1.6)));
            }
            dc.Pop();dc.Pop();
        }
    }
}
