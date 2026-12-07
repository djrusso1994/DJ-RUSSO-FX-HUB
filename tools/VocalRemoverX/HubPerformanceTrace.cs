using System.Diagnostics;
using System.Collections.Concurrent;
namespace VocalRemoverX;
internal static class HubPerformanceTrace{
 private sealed class Bucket{
  internal readonly ConcurrentQueue<double> Values=new();private int count;
  internal void Add(double n){if(Interlocked.Increment(ref count)<=4000)Values.Enqueue(n);}
 }
 private static ConcurrentDictionary<string,Bucket>? data;
 internal static bool UiScenario{get;set;}
 internal static void Begin(){System.Threading.Volatile.Write(ref data,new());UiScenario=true;}
 internal static Dictionary<string,double[]> End(){UiScenario=false;var d=Interlocked.Exchange(ref data,null);return d?.ToDictionary(k=>k.Key,v=>v.Value.Values.ToArray())??new();}
 internal static void Mark(string s)=>Metric(s,1);
 internal static void Metric(string s,double n){var d=System.Threading.Volatile.Read(ref data);if(d!=null)d.GetOrAdd(s,_=>new()).Add(n);}
 internal static IDisposable Measure(string s){var d=System.Threading.Volatile.Read(ref data);return d==null?Empty.Instance:new Scope(s,d);}
 private sealed class Empty:IDisposable{internal static readonly Empty Instance=new();public void Dispose(){}}
 private sealed class Scope(string name,ConcurrentDictionary<string,Bucket> target):IDisposable{
  private readonly long start=Stopwatch.GetTimestamp();
  public void Dispose()=>target.GetOrAdd(name,_=>new()).Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
 }
}