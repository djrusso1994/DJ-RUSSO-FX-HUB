using System;
using System.Windows;
using System.Windows.Media;

namespace DJRussoFXHub;

// One drawing surface replaces per-bar layout updates. The geometry, colors,
// envelope, opacity and smoothing are the same as the original Canvas bars.
internal sealed class MiniWaveSurface:FrameworkElement
{
    private readonly double[] heights;
    private readonly SolidColorBrush pink,cyan;
    private bool eco;
    public bool IsSettled{get;private set;}=true;
    public MiniWaveSurface(int count,bool light)
    {
        heights=new double[count];Array.Fill(heights,2d);
        pink=new SolidColorBrush(light?Color.FromRgb(157,42,159):Color.FromRgb(231,86,250));
        cyan=new SolidColorBrush(light?Color.FromRgb(8,125,154):Color.FromRgb(72,236,255));
        pink.Freeze();cyan.Freeze();
    }
    public void Update(double[] envelope,int center,bool playing,bool economical)
    {
        bool changed=eco!=economical;eco=economical;
        bool settled=true;
        for(int i=0;i<heights.Length;i++)
        {
            int sample=center+(i-heights.Length/2)*2;
            double amp=playing&&sample>=0&&sample<envelope.Length?envelope[sample]:.035;
            double target=Math.Max(2,Math.Min(44,amp*42));
            double h=heights[i]+(target-heights[i])*(eco?.7:.32);
            if(Math.Abs(target-h)<.12)h=target;
            if(h!=heights[i]){heights[i]=h;changed=true;}
            if(h>2.12)settled=false;
        }
        IsSettled=settled;
        if(changed)InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        for(int i=0;i<heights.Length;i++)
        {
            double h=heights[i];
            if(!eco)dc.PushOpacity(.5+.5*Math.Clamp(h/22,0,1));
            dc.DrawRoundedRectangle(i%3==0?pink:cyan,null,new Rect(i*5,(48-h)/2,2.7,h),1.3,1.3);
            if(!eco)dc.Pop();
        }
    }
}
