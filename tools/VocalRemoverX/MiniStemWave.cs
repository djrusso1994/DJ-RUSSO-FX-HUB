using System.Windows;using System.Windows.Media;
namespace VocalRemoverX;
public sealed class MiniStemWave:FrameworkElement{
 private MainWindow.StemItem? item;private StreamGeometry? geometry;private float[]? cached;private Pen? pen;private const double ReferenceWidth=480,ReferenceHeight=28;
 public MiniStemWave(){DataContextChanged+=(_,_)=>Attach();Loaded+=(_,_)=>Attach();Unloaded+=(_,_)=>Detach();}
 private void Attach(){Detach();if(!IsLoaded)return;item=DataContext as MainWindow.StemItem;if(item!=null)item.PropertyChanged+=Changed;InvalidateVisual();}
 private void Detach(){if(item!=null)item.PropertyChanged-=Changed;item=null;geometry=null;cached=null;pen=null;}
 private void Changed(object? sender,System.ComponentModel.PropertyChangedEventArgs e){if(e.PropertyName=="Peaks"){geometry=null;cached=null;InvalidateVisual();}}
 private static readonly Brush BackgroundInk=CreateBackground();private static Brush CreateBackground(){var b=new SolidColorBrush(Color.FromRgb(12,17,34));b.Freeze();return b;}
 protected override void OnRender(DrawingContext dc){using var trace=HubPerformanceTrace.Measure("wave.mini.render");double w=ActualWidth,h=ActualHeight;if(w<2||h<2)return;dc.DrawRoundedRectangle(BackgroundInk,null,new Rect(0,0,w,h),5,5);if(item?.Peaks is not {Length:>0} a)return;
  if(geometry==null||!ReferenceEquals(a,cached)){using var build=HubPerformanceTrace.Measure("wave.mini.geometry");var g=new StreamGeometry();using(var ctx=g.Open()){int n=Math.Min(a.Length,240);for(int i=0;i<n;i++){int start=i*a.Length/n,end=Math.Max(start+1,(i+1)*a.Length/n);float peak=0;for(int j=start;j<end;j++)peak=Math.Max(peak,a[j]);double xx=(i+.5)*ReferenceWidth/n,yy=Math.Max(.6,peak*ReferenceHeight*.44);ctx.BeginFigure(new Point(xx,ReferenceHeight/2-yy),false,false);ctx.LineTo(new Point(xx,ReferenceHeight/2+yy),true,false);}}g.Freeze();geometry=g;cached=a;pen=new Pen(item!.Ink,1.35);if(pen.CanFreeze)pen.Freeze();}
  dc.PushTransform(new ScaleTransform(w/ReferenceWidth,h/ReferenceHeight));dc.DrawGeometry(null,pen,geometry);dc.Pop();
 }
}