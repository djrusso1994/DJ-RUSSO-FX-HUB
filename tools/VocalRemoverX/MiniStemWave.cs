using System.Windows;using System.Windows.Media;
namespace VocalRemoverX;
public sealed class MiniStemWave:FrameworkElement{
 public static readonly DependencyProperty SamplesProperty=DependencyProperty.Register(nameof(Samples),typeof(float[]),typeof(MiniStemWave),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
 public static readonly DependencyProperty InkProperty=DependencyProperty.Register(nameof(Ink),typeof(Brush),typeof(MiniStemWave),new FrameworkPropertyMetadata(Brushes.Cyan,FrameworkPropertyMetadataOptions.AffectsRender));
 public float[]? Samples{get=>(float[]?)GetValue(SamplesProperty);set=>SetValue(SamplesProperty,value);}public Brush Ink{get=>(Brush)GetValue(InkProperty);set=>SetValue(InkProperty,value);}
 private static readonly Brush BackgroundInk=new SolidColorBrush(Color.FromRgb(12,17,34));
 protected override void OnRender(DrawingContext dc){double w=ActualWidth,h=ActualHeight;if(w<2||h<2)return;dc.DrawRoundedRectangle(BackgroundInk,null,new Rect(0,0,w,h),5,5);if(Samples is not {Length:>0} a)return;var g=new StreamGeometry();using(var ctx=g.Open()){int n=Math.Max(1,Math.Min(a.Length,(int)(w/3)));for(int i=0;i<n;i++){int start=i*a.Length/n,end=Math.Max(start+1,(i+1)*a.Length/n);float peak=0;for(int j=start;j<end;j++)peak=Math.Max(peak,a[j]);double x=(i+.5)*w/n,y=Math.Max(.6,peak*h*.44);ctx.BeginFigure(new Point(x,h/2-y),false,false);ctx.LineTo(new Point(x,h/2+y),true,false);}}g.Freeze();dc.DrawGeometry(null,new Pen(Ink,1.35),g);}
}