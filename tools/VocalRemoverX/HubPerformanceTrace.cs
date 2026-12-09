using System.Diagnostics;
using System.Collections.Concurrent;
namespace VocalRemoverX;
internal static class HubPerformanceTrace{
 private sealed class Bucket{
  internal readonly ConcurrentQueue<double> Values=new();private int count;
  internal void Add(double n){if(Interlocked.Increment(ref count)<=4000)Values.Enqueue(n);}
 }
 internal sealed record TracePoint(long Ticks,string Name,string Kind,double Value,int ManagedThread);
 private sealed class Timeline {
  internal readonly ConcurrentQueue<TracePoint> Events=new();private int count;
  internal void Add(string name,string kind,double value){if(Interlocked.Increment(ref count)<=16000)Events.Enqueue(new(Stopwatch.GetTimestamp(),name,kind,value,Environment.CurrentManagedThreadId));}
 }
 private static Timeline? timeline;
 internal static TracePoint[] LastTimeline{get;private set;}=Array.Empty<TracePoint>();
 private static ConcurrentDictionary<string,Bucket>? data;
 internal static bool UiScenario{get;set;}
 internal static void Begin(){LastTimeline=Array.Empty<TracePoint>();Volatile.Write(ref timeline,new Timeline());Volatile.Write(ref data,new());UiScenario=true;}
 internal static Dictionary<string,double[]> End(){UiScenario=false;var d=Interlocked.Exchange(ref data,null);var tl=Interlocked.Exchange(ref timeline,null);LastTimeline=tl?.Events.ToArray()??Array.Empty<TracePoint>();return d?.ToDictionary(k=>k.Key,v=>v.Value.Values.ToArray())??new();}
 internal static void Mark(string s){Metric(s,1);if(s!="mouse.real.sample")Volatile.Read(ref timeline)?.Add(s,"event",1);}
 internal static void Metric(string s,double n){var d=System.Threading.Volatile.Read(ref data);if(d!=null)d.GetOrAdd(s,_=>new()).Add(n);}
 internal static IDisposable Measure(string s){var d=System.Threading.Volatile.Read(ref data);return d==null?Empty.Instance:new Scope(s,d,Volatile.Read(ref timeline));}
 private sealed class Empty:IDisposable{internal static readonly Empty Instance=new();public void Dispose(){}}
 private sealed class Scope(string name,ConcurrentDictionary<string,Bucket> target,Timeline? tl):IDisposable{
  private readonly long start=Stopwatch.GetTimestamp();
  public void Dispose(){double ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds;target.GetOrAdd(name,_=>new()).Add(ms);if(ms>=4||name=="wave.zoom.input"||name=="resize.layout"||name=="wave.rasterize.background")tl?.Add(name,"duration_ms",ms);}
 }
}