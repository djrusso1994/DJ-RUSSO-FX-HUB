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
            reflection.Update(e.GetPosition(element),hub?.LiquidHoverIntensity ?? .25,hub?.LiquidHoverLightTheme==true);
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
        reflection.BeginAnimation(UIElement.OpacityProperty,null);
        reflection.Layer.Remove(reflection);
    }

    private sealed class Reflection : Adorner
    {
        public AdornerLayer Layer {get;}
        private static readonly DependencyProperty FlowPointProperty=DependencyProperty.Register(
            "FlowPoint",typeof(Point),typeof(Reflection),new FrameworkPropertyMetadata(new Point(.5,.5),FrameworkPropertyMetadataOptions.AffectsRender));
        private double strength=.25;
        private bool light,initialized;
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
            if(!initialized){SetValue(FlowPointProperty,target);initialized=true;}
            else
            {
                var current=(Point)GetValue(FlowPointProperty);
                BeginAnimation(FlowPointProperty,new PointAnimation(current,target,TimeSpan.FromMilliseconds(115))
                {EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}},HandoffBehavior.SnapshotAndReplace);
            }
            InvalidateVisual();
        }
        private Color Tone(Color color,double alpha)
            =>Color.FromArgb((byte)Math.Clamp(alpha*Math.Sqrt(strength),0,255),color.R,color.G,color.B);
        private static StreamGeometry Ribbon(double x0,double x1,double y,double bow,double thickness)
        {
            double span=x1-x0;
            var shape=new StreamGeometry();
            using(var g=shape.Open())
            {
                g.BeginFigure(new Point(x0,y),true,true);
                g.BezierTo(new Point(x0+span*.23,y-bow),new Point(x0+span*.62,y+bow*.35),new Point(x1,y-thickness*.2),true,false);
                g.BezierTo(new Point(x0+span*.72,y+thickness+bow*.55),new Point(x0+span*.24,y+thickness-bow*.25),new Point(x0,y),true,false);
            }
            shape.Freeze();return shape;
        }
        private static StreamGeometry Curve(double x0,double x1,double y,double bow)
        {
            double span=x1-x0;
            var shape=new StreamGeometry();
            using(var g=shape.Open())
            {
                g.BeginFigure(new Point(x0,y),false,false);
                g.BezierTo(new Point(x0+span*.25,y-bow),new Point(x0+span*.65,y+bow*.45),new Point(x1,y),true,false);
            }
            shape.Freeze();return shape;
        }
        public void FadeIn()=>BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,TimeSpan.FromMilliseconds(140)),HandoffBehavior.SnapshotAndReplace);
        public void FadeOut(Action completed)
        {
            var animation=new DoubleAnimation(0,TimeSpan.FromMilliseconds(230));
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
            double x=point.X*w,y=point.Y*h;
            // Broad curved caustics, a soft inner meniscus and a counter-shaded rim.
            // These are drawn inside the control; text and input remain untouched.
            var glass=new Rect(.8,.8,Math.Max(0,w-1.6),Math.Max(0,h-1.6));
            var highlight=light?Color.FromRgb(255,255,255):Color.FromRgb(225,244,255);
            var shadow=light?Color.FromRgb(62,92,134):Color.FromRgb(7,12,30);
            double span=Math.Min(w*.94,Math.Max(70,Math.Min(230,w*.78)));
            double x0=x-span*.5,x1=x+span*.5;
            double bow=(point.X-.5)*Math.Min(25,h*.42)+(point.Y-.5)*Math.Min(12,h*.2);
            double thick=Math.Clamp(h*.22,5,21);
            double crest=Math.Clamp(y-thick*.7,2,Math.Max(2,h-3));
            var sheen=new LinearGradientBrush(Tone(highlight,light?42:36),Tone(tint,light?12:20),new Point(0,0),new Point(1,1));
            var band=new LinearGradientBrush(Tone(highlight,light?72:62),Tone(tint,light?18:24),new Point(0,0),new Point(.8,1));
            var depth=new LinearGradientBrush(Tone(shadow,light?46:65),Tone(shadow,0),new Point(0,0),new Point(0,1));
            var edge=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
            edge.GradientStops.Add(new GradientStop(Tone(highlight,0),0));
            edge.GradientStops.Add(new GradientStop(Tone(highlight,150),Math.Clamp(point.X,.05,.95)));
            edge.GradientStops.Add(new GradientStop(Tone(tint,0),1));
            dc.PushClip(new RectangleGeometry(visible));
            dc.PushClip(new RectangleGeometry(glass,radius,radius));
            dc.DrawRoundedRectangle(sheen,null,glass,radius,radius);
            dc.DrawGeometry(depth,null,Ribbon(x0-8,x1+8,crest+thick*.65,bow,thick*1.1));
            dc.DrawGeometry(band,null,Ribbon(x0,x1,crest,bow,thick));
            dc.DrawGeometry(null,new Pen(edge,1.3),Curve(x0,x1,crest,bow));
            // Thin bright lip on the nearest edge and darker opposite lip suggest depth.
            double lip=point.Y<.5?1.8:h-2.2;
            double lipBow=(point.Y<.5?-1:1)*Math.Min(6,h*.12);
            dc.DrawGeometry(null,new Pen(edge,1.8),Curve(x0,x1,lip,lipBow));
            dc.Pop();
            dc.DrawRoundedRectangle(null,new Pen(new SolidColorBrush(Tone(shadow,45)),1),glass,radius,radius);
            dc.Pop();
        }
    }
}
