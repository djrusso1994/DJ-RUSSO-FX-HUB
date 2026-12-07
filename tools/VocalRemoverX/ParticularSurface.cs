using System.Windows;using System.Windows.Media;using System.Windows.Threading;
namespace VocalRemoverX;
public sealed class ParticularSurface:FrameworkElement{
 private readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(50)};
 private readonly (double x,double y,double speed,double r,double phase)[] dots;
 private readonly Brush[,] palette=new Brush[3,8];
 private readonly DrawingVisual particleVisual=new();private double t;private long last;
 private int profile=2;private double intensity=40;private bool paused,reduced;
 internal void Wake(){if(IsLoaded&&!paused&&profile!=0&&intensity>0&&Window.GetWindow(this)?.WindowState!=WindowState.Minimized){if(!timer.IsEnabled){last=Environment.TickCount64;timer.Start();}}}
 public int Profile{get=>profile;set{if(profile==value)return;profile=value;Redraw();Wake();}}
 public double Intensity{get=>intensity;set{double next=Math.Clamp(value,0,100);if(next==intensity)return;intensity=next;Redraw();Wake();}}
 public bool Paused{get=>paused;set{if(paused==value)return;paused=value;if(value)timer.Stop();else Wake();}}
 public bool Reduced{get=>reduced;set{if(reduced==value)return;reduced=value;timer.Interval=TimeSpan.FromMilliseconds(value?100:50);Redraw();Wake();}}
 protected override int VisualChildrenCount=>1;protected override Visual GetVisualChild(int index)=>index==0?particleVisual:throw new ArgumentOutOfRangeException(nameof(index));
 public ParticularSurface(){AddVisualChild(particleVisual);var random=new Random(31);dots=Enumerable.Range(0,180).Select(_=>(random.NextDouble(),random.NextDouble(),.015+random.NextDouble()*.035,.65+random.NextDouble()*1.75,random.NextDouble()*6.28)).ToArray();
  var colors=new[]{Color.FromRgb(125,239,255),Color.FromRgb(163,106,255),Color.FromRgb(243,100,230)};
  for(int i=0;i<3;i++)for(int j=0;j<8;j++){var color=colors[i];var brush=new SolidColorBrush(Color.FromArgb((byte)(25+j*17),color.R,color.G,color.B));brush.Freeze();palette[i,j]=brush;}
  timer.Tick+=(_,_)=>{if(paused||Profile==0||Intensity<=0||Window.GetWindow(this)?.WindowState==WindowState.Minimized){timer.Stop();return;}long now=Environment.TickCount64;t+=Math.Clamp((now-last)/1000d,0,.2);last=now;Redraw();};
  Loaded+=(_,_)=>Wake();Unloaded+=(_,_)=>timer.Stop();
 }
 protected override void OnRender(DrawingContext dc)=>Redraw();
 private void Redraw(){using var trace=HubPerformanceTrace.Measure("particles.ambient");using var dc=particleVisual.RenderOpen();if(Profile==0||Intensity<=0)return;int n=Math.Clamp((int)Math.Round((Profile==2?180:90)*Intensity/100*(reduced?.35:1)),1,dots.Length);
  for(int i=0;i<n;i++){var d=dots[i];double y=(d.y+t*d.speed)%1;double x=(d.x+.022*Math.Sin(t*.45+d.phase)+1)%1;double fade=Math.Min(1,Math.Min(y*12,(1-y)*12))*(.5+.5*Math.Sin(t*.65+d.phase));int shade=Math.Clamp((int)(fade*7),0,7);var p=new Point(x*ActualWidth,y*ActualHeight);dc.DrawEllipse(palette[i%3,shade],null,p,d.r,d.r);}
 }
}
internal static class GlassModal{internal static bool IsBlurred(Window w)=>w is MainWindow m&&m.Surface.Effect!=null;}