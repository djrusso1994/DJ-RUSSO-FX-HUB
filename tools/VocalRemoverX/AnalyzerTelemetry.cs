using System.Diagnostics;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
namespace VocalRemoverX;

// Diagnostic-only; all expensive process queries run off the dispatcher.
internal sealed class AnalyzerTelemetry {
 internal sealed record QueuePoint(long EnqueuedTicks,long ExecutedTicks,double DelayMs);
 internal sealed record FramePoint(long Ticks,double IntervalMs);
 internal sealed record StatePoint(long Ticks,string State);
 internal sealed record ThreadCpu(int Id,double DeltaMs);
 internal sealed record SystemPoint(long Ticks,double IntervalMs,double ProcessCpuMs,long WorkingSetBytes,long PrivateBytes,long ManagedBytes,long AllocatedBytes,int Gen0,int Gen1,int Gen2,int ThreadCount,int HandleCount,double? UiThreadCpuMs,ThreadCpu[] TopThreads);
 [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
 internal long OriginTicks{get;}=Stopwatch.GetTimestamp();
 internal int UiThreadId{get;}=unchecked((int)GetCurrentThreadId());
 private readonly ConcurrentQueue<QueuePoint> queue=new();
 private readonly List<FramePoint> frames=new();
 private readonly List<StatePoint> states=new();
 private readonly List<SystemPoint> system=new();
 internal void Queue(long start,long end){if(queue.Count<16000)queue.Enqueue(new(start,end,Stopwatch.GetElapsedTime(start,end).TotalMilliseconds));}
 internal void Frame(long tick,double ms){if(frames.Count<16000)frames.Add(new(tick,ms));}
 internal void State(string value){if(states.Count<2000)states.Add(new(Stopwatch.GetTimestamp(),value));}
 internal Task SampleAsync(CancellationToken token)=>Task.Run(async ()=>{
  using var proc=Process.GetCurrentProcess();
  long last=0;double previousCpu=0;var previousThreads=new Dictionary<int,double>();
  while(!token.IsCancellationRequested){
   try{
    proc.Refresh();long now=Stopwatch.GetTimestamp();double cpu=proc.TotalProcessorTime.TotalMilliseconds;
    var current=new Dictionary<int,double>();int count=0;
    foreach(ProcessThread thread in proc.Threads){using(thread){count++;try{current[thread.Id]=thread.TotalProcessorTime.TotalMilliseconds;}catch{}}}
    var deltas=current.Where(k=>previousThreads.TryGetValue(k.Key,out var old)&&k.Value>=old).Select(k=>new ThreadCpu(k.Key,k.Value-previousThreads[k.Key])).OrderByDescending(k=>k.DeltaMs).ToArray();
    double? ui=deltas.FirstOrDefault(k=>k.Id==UiThreadId)?.DeltaMs;
    if(system.Count<400)system.Add(new(now,last==0?0:Stopwatch.GetElapsedTime(last,now).TotalMilliseconds,last==0?0:Math.Max(0,cpu-previousCpu),proc.WorkingSet64,proc.PrivateMemorySize64,GC.GetTotalMemory(false),GC.GetTotalAllocatedBytes(false),GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2),count,proc.HandleCount,ui,deltas.Take(5).ToArray()));
    previousThreads=current;previousCpu=cpu;last=now;
   }catch(Exception ex){if(ex is OperationCanceledException)break;}
   try{await Task.Delay(1000,token).ConfigureAwait(false);}catch(OperationCanceledException){break;}
  }
 });
 internal object Export(string name,HubPerformanceTrace.TracePoint[] events)=>new{
  name,originTicks=OriginTicks,stopwatchFrequency=Stopwatch.Frequency,uiNativeThreadId=UiThreadId,
  queue=queue.ToArray(),frames=frames.ToArray(),states=states.ToArray(),system=system.ToArray(),events,
  worstQueue=queue.OrderByDescending(q=>q.DelayMs).Take(12).ToArray(),
  notes="Times are monotonic Stopwatch ticks; subtract originTicks and divide by stopwatchFrequency for seconds. Thread CPU is sampled, not a call stack. Frame intervals are WPF callbacks, not display FPS. Missing counters do not imply zero load."
 };
}
