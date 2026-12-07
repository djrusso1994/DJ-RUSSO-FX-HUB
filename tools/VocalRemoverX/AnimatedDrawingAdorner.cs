using System;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace VocalRemoverX;

// Keep the adorner layout stable. Frame updates replace drawing commands on a
// dedicated DrawingVisual, rather than invalidating arrange/render on a
// FrameworkElement. The normal layout pass still refreshes resized/clipped art.
internal abstract class AnimatedDrawingAdorner : Adorner
{
    private readonly DrawingVisual drawing = new();
    private Visual? behind;
    protected AnimatedDrawingAdorner(UIElement element) : base(element)
    {
        AddVisualChild(drawing);
        IsHitTestVisible = false;
        Focusable = false;
    }
    protected void AddBehind(Visual visual){
        if(behind!=null)throw new InvalidOperationException("Behind visual already assigned");
        behind=visual;AddVisualChild(visual);
    }
    protected override int VisualChildrenCount => (drawing==null?0:1)+(behind==null?0:1);
    protected override Visual GetVisualChild(int index){
        if(behind!=null){if(index==0)return behind;index--;}
        return index==0&&drawing!=null?drawing:throw new ArgumentOutOfRangeException(nameof(index));
    }
    protected void Redraw()
    {
        using var trace=HubPerformanceTrace.Measure(GetType().Name switch{"Reflection"=>"glass.reflection.draw","ChristmasSnow"=>"seasonal.draw","PerimeterSpark"=>"particles.hover.draw","Burst"=>"particles.completion.draw",_=>"adorner.draw"});
        using var dc = drawing.RenderOpen();
        DrawFrame(dc);
    }
    protected override void OnRender(DrawingContext dc) => Redraw();
    protected abstract void DrawFrame(DrawingContext dc);
}
