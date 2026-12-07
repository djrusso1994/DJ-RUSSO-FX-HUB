using System.Windows;using System.Windows.Media;using System.Windows.Threading;
namespace VocalRemoverX;
public sealed class ParticularSurface:FrameworkElement {
 private readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(50)};
 private readonly (double x,double y,double speed,double r)[] dots;
 private readonly Brush[] brushes;
 private double t;private int profile=1;public int Profile{get=>profile;set{profile=value;InvalidateVisual();}}private double intensity=20;public double Intensity{get=>intensity;set{intensity=Math.Clamp(value,0,100);InvalidateVisual();}}public bool Paused{get;set;}
 public ParticularSurface(){var random=new Random(31);dots=Enumerable.Range(0,52).Select(_=>(random.NextDouble(),random.NextDouble(),.008+random.NextDouble()*.022,.7+random.NextDouble()*1.7)).ToArray();brushes=new Brush[]{new SolidColorBrush(Color.FromArgb(110,125,239,255)),new SolidColorBrush(Color.FromArgb(100,163,106,255)),new SolidColorBrush(Color.FromArgb(65,243,58,255))};foreach(var b in brushes)b.Freeze();timer.Tick+=(_,_)=>{if(Paused||Profile==0||Intensity<=0||Window.GetWindow(this)?.WindowState==WindowState.Minimized)return;t+=.05;InvalidateVisual();};Loaded+=(_,_)=>timer.Start();Unloaded+=(_,_)=>timer.Stop();}
 protected override void OnRender(DrawingContext dc){if(Profile==0||Intensity<=0)return;int n=Math.Clamp((int)Math.Round((Profile==2?52:24)*Intensity/20),1,52);for(int i=0;i<n;i++){var d=dots[i];double y=(d.y-t*d.speed)%1;if(y<0)y+=1;var p=new Point((d.x+.012*Math.Sin(t+d.y*20))*ActualWidth,y*ActualHeight);dc.DrawEllipse(brushes[i%3],null,p,d.r*.55,d.r*.55);dc.DrawEllipse(brushes[i%3],null,p,d.r*1.35,d.r*.16);}}
}
internal static class GlassModal{internal static bool IsBlurred(Window w)=>w is MainWindow m&&m.Surface.Effect!=null;}
internal static class HubPerformanceTrace{internal static bool UiScenario=>false;internal static void Mark(string s){} internal static void Metric(string s,double n){} internal static IDisposable Measure(string s)=>new Scope();private sealed class Scope:IDisposable{public void Dispose(){}}}
