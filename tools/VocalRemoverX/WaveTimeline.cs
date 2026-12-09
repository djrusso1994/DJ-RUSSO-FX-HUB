using System.Globalization;
namespace VocalRemoverX;
internal static class WaveTimeline{
 internal readonly record struct Tick(double Seconds,double Fraction,bool Endpoint);
 private static readonly double[] Steps={.01,.02,.05,.1,.2,.5,1,2,5,10,15,30,60,120,300,600,900,1800,3600,7200,18000,36000,86400};
 internal static (double Step,Tick[] Ticks) Build(double duration,double zoom,double offset,double width){
  if(!double.IsFinite(duration)||duration<=0||!double.IsFinite(width)||width<2)return(1,Array.Empty<Tick>());
  zoom=Math.Clamp(zoom,1,16);offset=Math.Clamp(offset,0,1-1/zoom);
  double span=duration/zoom,start=duration*offset,end=Math.Min(duration,start+span);
  double minSpacing=duration>=3600?125:105;
  double target=span/Math.Max(1,Math.Min(12,width/minSpacing));
  double step=Steps.FirstOrDefault(v=>v>=target);if(step<=0)step=Math.Max(target,Steps[^1]);
  var list=new List<Tick>();
  double first=Math.Ceiling((start-1e-8)/step)*step;
  for(double s=first;s<=end+1e-8&&list.Count<20;s+=step){
   if(s>=start-1e-8)list.Add(new(Math.Clamp(s,start,end),Math.Clamp((s-start)/span,0,1),false));
  }
  // Reserve space for track start/end only at the actual track edges, never label overlapping times.
  if(start<1e-7&&(list.Count==0||list[0].Fraction*width>=minSpacing*.7))list.Insert(0,new(0,0,true));
  if(duration-end<1e-7&&(list.Count==0||(1-list[^1].Fraction)*width>=minSpacing*.7))list.Add(new(duration,1,true));
  if(list.Count==0)list.Add(new(start,0,true));
  return(step,list.ToArray());
 }
 internal static string Format(double seconds,int decimals=0){
  if(!double.IsFinite(seconds))seconds=0;
  decimals=Math.Clamp(decimals,0,3);
  long ms=(long)Math.Round(Math.Clamp(seconds,0,3153600000d)*1000,MidpointRounding.AwayFromZero);
  long total=ms/1000;long h=total/3600,m=total/60%60,s=total%60;
  string core=h>0?FormattableString.Invariant($"{h:00}:{m:00}:{s:00}"):FormattableString.Invariant($"{m:00}:{s:00}");
  return decimals==0?core:core+"."+(ms%1000).ToString("000",CultureInfo.InvariantCulture)[..decimals];
 }
}
