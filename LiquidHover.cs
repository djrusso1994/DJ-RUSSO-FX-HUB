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
        private readonly RadialGradientBrush fill=new(){MappingMode=BrushMappingMode.RelativeToBoundingBox};
        private readonly RadialGradientBrush rim=new(){MappingMode=BrushMappingMode.RelativeToBoundingBox};
        private readonly Pen pen;
        private double lastStrength=-1;
        private bool lastLight;
        public Reflection(FrameworkElement element,AdornerLayer layer):base(element)
        {
            Layer=layer;IsHitTestVisible=false;Focusable=false;Opacity=0;
            foreach(var brush in new[]{fill,rim})
            {
                brush.GradientStops.Add(new GradientStop(Colors.Transparent,0));
                brush.GradientStops.Add(new GradientStop(Colors.Transparent,.36));
                brush.GradientStops.Add(new GradientStop(Colors.Transparent,1));
            }
            pen=new Pen(rim,1.35);
        }
        public void Update(Point point,double strength,bool light)
        {
            double w=Math.Max(1,AdornedElement.RenderSize.Width),h=Math.Max(1,AdornedElement.RenderSize.Height);
            var center=new Point(Math.Clamp(point.X/w,0,1),Math.Clamp(point.Y/h,0,1));
            foreach(var brush in new[]{fill,rim})
            {
                brush.Center=center;brush.GradientOrigin=center;
                brush.RadiusX=Math.Min(1.2,110/w);brush.RadiusY=Math.Min(1.6,80/h);
            }
            if(lastStrength!=strength || lastLight!=light)
            {
                lastStrength=strength;lastLight=light;
                var accent=(AdornedElement as FrameworkElement)?.TryFindResource("AccentBrush") as SolidColorBrush;
                var tint=accent?.Color ?? Color.FromRgb(117,212,239);
                var highlight=light?Color.FromRgb(94,145,192):Colors.White;
                byte A(double a)=>(byte)Math.Clamp(a*strength,0,255);
                fill.GradientStops[0].Color=Color.FromArgb(A(light?60:92),highlight.R,highlight.G,highlight.B);
                fill.GradientStops[1].Color=Color.FromArgb(A(42),tint.R,tint.G,tint.B);
                rim.GradientStops[0].Color=Color.FromArgb(A(light?155:230),highlight.R,highlight.G,highlight.B);
                rim.GradientStops[1].Color=Color.FromArgb(A(135),tint.R,tint.G,tint.B);
            }
            InvalidateVisual();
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
            dc.PushClip(new RectangleGeometry(visible));
            dc.DrawRoundedRectangle(fill,pen,new Rect(.8,.8,Math.Max(0,w-1.6),Math.Max(0,h-1.6)),radius,radius);
            dc.Pop();
        }
    }
}
