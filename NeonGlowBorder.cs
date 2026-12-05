using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace DJRussoFXHub;

// Keep the neon halo around large containers without a pixel shader over
// every descendant (including animated scroll, text and particles).
public sealed class NeonGlowBorder:Border{
    public Color GlowColor{get;set;}=Colors.MediumPurple;
    public double GlowRadius{get;set;}=14;
    public double GlowOpacity{get;set;}=.5;
    public bool BottomOnly{get;set;}
    private Pen[]? pens;
    private (Color,double,double) key;
    public NeonGlowBorder(){
        Loaded+=(_,_)=>{
            if(HubPerformanceTrace.Auto&&HubPerformanceTrace.Mode=="ui-mouse-glow-legacy"){
                Effect=new DropShadowEffect{Color=GlowColor,BlurRadius=GlowRadius,Opacity=GlowOpacity,ShadowDepth=0};
            }
        };
    }
    protected override void OnRender(DrawingContext dc){
        if(!HubPerformanceTrace.Skip("glow")&&!(HubPerformanceTrace.Auto&&HubPerformanceTrace.Mode=="ui-mouse-glow-legacy")&&ActualWidth>2&&ActualHeight>2){
            var k=(GlowColor,GlowRadius,GlowOpacity);
            if(pens==null||key!=k){
                key=k;pens=new Pen[8];
                for(int i=0;i<pens.Length;i++){
                    double t=(i+1d)/pens.Length;
                    var brush=new SolidColorBrush(GlowColor){Opacity=GlowOpacity*.18*Math.Exp(-3*t*t)};
                    brush.Freeze();var pen=new Pen(brush,Math.Max(1,GlowRadius*2*t));pen.Freeze();pens[i]=pen;
                }
            }
            for(int i=pens.Length-1;i>=0;i--){
                if(BottomOnly)dc.DrawLine(pens[i],new Point(0,ActualHeight-1),new Point(ActualWidth,ActualHeight-1));
                else dc.DrawRoundedRectangle(null,pens[i],new Rect(.5,.5,ActualWidth-1,ActualHeight-1),CornerRadius.TopLeft,CornerRadius.TopLeft);
            }
        }
        base.OnRender(dc);
    }
}