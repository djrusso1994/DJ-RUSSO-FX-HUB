using System.Diagnostics;
using System.Collections.Concurrent;
namespace VocalRemoverX;
internal static class HubPerformanceTrace{
 private static ConcurrentDictionary<string,ConcurrentQueue<double>>? data;
 internal static bool UiScenario{get;set;}
 internal static void Begin(){System.Threading.Volatile.Write(ref data,new());UiScenario=true;}
 internal static Dictionary<string,double[]> End(){UiScenario=false;var d=System.Threading.Interlocked.Exchange(ref data,null);return d?.ToDictionary(k=>k.Key,v=>v.Value.ToArray())??new();}
 internal static void Mark(string s)=>Metric(s,1);
 internal static void Metric(string s,double n){var d=System.Threading.Volatile.Read(ref data);if(d==null)return;var q=d.GetOrAdd(s,_=>new());if(q.Count<4000)q.Enqueue(n);}
 internal static IDisposable Measure(string s){var d=System.Threading.Volatile.Read(ref data);return d==null?Empty.Instance:new Scope(s,d);}
 private sealed class Empty:IDisposable{internal static readonly Empty Instance=new();public void Dispose(){}}
 private sealed class Scope(string name,ConcurrentDictionary<string,ConcurrentQueue<double>> target):IDisposable{
  private readonly long start=Stopwatch.GetTimestamp();
  public void Dispose(){var q=target.GetOrAdd(name,_=>new());if(q.Count<4000)q.Enqueue(Stopwatch.GetElapsedTime(start).TotalMilliseconds);}
 }
}