using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DJRussoFXHub;

// Opt-in, local-only instrumentation; normal launches never attach observers.
internal static class HubPerformanceTrace
{
    internal static readonly string Mode=Environment.GetEnvironmentVariable("DJR_HUB_TRACE_MODE")??"";
    internal static bool Auto=>Enabled&&Mode!="manual";
    internal static bool Skip(string effect)=>Auto&&Mode=="no-"+effect;
    private static volatile bool enabled;
    internal static bool Enabled=>enabled;
    private static readonly Stopwatch clock=new();
    private static readonly ConcurrentQueue<(double t,string kind,string name,double value)> queue=new();
    private static readonly object gate=new();
    private static StreamWriter? writer;
    private static Timer? timer;
    private static Dispatcher? dispatcher;
    private static int pending,count,layoutCount;
    private static long lastRender=-1;
    private static double lastRenderMs;
    private static long lastCpuMs;
    private static double lastSampleTime;
    private static Process? process;
    private static int gc0,gc1,gc2;
    private static long allocated;
    internal static void Start()
    {
        var path=Environment.GetEnvironmentVariable("DJR_HUB_TRACE_FILE");
        if(string.IsNullOrWhiteSpace(path)||string.IsNullOrWhiteSpace(Mode))return;
        try{
            writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new System.Text.UTF8Encoding(false));
            writer.WriteLine("t_ms\tkind\tname\tvalue");writer.Flush();
            dispatcher=Dispatcher.CurrentDispatcher;
            process=Process.GetCurrentProcess();
            clock.Start();enabled=true;
            lastCpuMs=(long)process.TotalProcessorTime.TotalMilliseconds;
            allocated=GC.GetTotalAllocatedBytes(false);
            gc0=GC.CollectionCount(0);gc1=GC.CollectionCount(1);gc2=GC.CollectionCount(2);
            Mark("app.start");
            Metric("wpf.tier",RenderCapability.Tier>>16);
            Metric("logical.cores",Environment.ProcessorCount);
            timer=new Timer(_=>Pulse(),null,100,100);
        }catch{enabled=false;try{writer?.Dispose();}catch{}}
    }
    private static void Add(string kind,string name,double value)
    {
        if(!enabled)return;
        if(Interlocked.Increment(ref count)>150000)return;
        queue.Enqueue((clock.Elapsed.TotalMilliseconds,kind,name,value));
    }
    internal static void Mark(string name)=>Add("event",name,0);
    internal static void Metric(string name,double value)=>Add("metric",name,value);
    internal readonly struct Span:IDisposable
    {
        private readonly string? name;
        private readonly long start;
        internal Span(string name){this.name=Enabled?name:null;start=this.name==null?0:Stopwatch.GetTimestamp();}
        public void Dispose(){if(name!=null)Add("scope",name,Stopwatch.GetElapsedTime(start).TotalMilliseconds);}
    }
    internal static Span Measure(string name)=>new(name);
    internal static void Attach(MainWindow hub)
    {
        if(!Enabled)return;
        hub.Loaded+=(_,_)=>{Mark("window.loaded");var dpi=VisualTreeHelper.GetDpi(hub);Metric("dpi.scale",dpi.DpiScaleX);Metric("window.width.dip",hub.ActualWidth);Metric("window.height.dip",hub.ActualHeight);};
        hub.ContentRendered+=(_,_)=>Mark("window.content-rendered");
        hub.LayoutUpdated+=(_,_)=>Interlocked.Increment(ref layoutCount);
        hub.StateChanged+=(_,_)=>Mark("window.state."+hub.WindowState);
        // Only control names/types, never text, key values, coordinates, filenames or input contents.
        EventManager.RegisterClassHandler(typeof(ButtonBase),ButtonBase.ClickEvent,new RoutedEventHandler((sender,_)=>{
            if(sender is FrameworkElement el)Mark("click."+(string.IsNullOrEmpty(el.Name)?el.GetType().Name:el.Name));
        }),true);
        EventManager.RegisterClassHandler(typeof(Window),Mouse.PreviewMouseWheelEvent,new MouseWheelEventHandler((_,_)=>Mark("input.wheel")),true);
        EventManager.RegisterClassHandler(typeof(Window),Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler((_,_)=>Mark("input.pointer")),true);
        CompositionTarget.Rendering+=Rendering;
        hub.Closed+=(_,_)=>CompositionTarget.Rendering-=Rendering;
    }
    private static void Rendering(object? sender,EventArgs e)
    {
        if(!Enabled||e is not RenderingEventArgs r||r.RenderingTime.Ticks==lastRender)return;
        lastRender=r.RenderingTime.Ticks;
        double now=clock.Elapsed.TotalMilliseconds;
        if(lastRenderMs>0)Add("frame","wpf.callback",now-lastRenderMs);
        lastRenderMs=now;
    }
    private static void Pulse()
    {
        if(!Enabled)return;
        try{
            // A background clock queues at most one probe. Its delay exposes blocked UI.
            if(dispatcher!=null&&!dispatcher.HasShutdownStarted&&Interlocked.Exchange(ref pending,1)==0){
                long posted=Stopwatch.GetTimestamp();
                dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
                    Add("dispatch","input.queue",Stopwatch.GetElapsedTime(posted).TotalMilliseconds);
                    Interlocked.Exchange(ref pending,0);
                }));
            }
            lock(gate){
                if(!Enabled||writer==null)return;
                double now=clock.Elapsed.TotalMilliseconds;
                if(now-lastSampleTime>=1000&&process!=null){
                    process.Refresh();
                    long cpu=(long)process.TotalProcessorTime.TotalMilliseconds;
                    Metric("cpu.percent.total",(cpu-lastCpuMs)/(now-lastSampleTime)*100/Environment.ProcessorCount);
                    Metric("memory.working.mb",process.WorkingSet64/1048576d);
                    Metric("memory.private.mb",process.PrivateMemorySize64/1048576d);
                    Metric("threads",process.Threads.Count);
                    long bytes=GC.GetTotalAllocatedBytes(false);
                    Metric("allocation.mb.per.second",(bytes-allocated)/1048576d*1000/(now-lastSampleTime));
                    Metric("gc.gen0",GC.CollectionCount(0)-gc0);Metric("gc.gen1",GC.CollectionCount(1)-gc1);Metric("gc.gen2",GC.CollectionCount(2)-gc2);
                    Metric("layout.events",Interlocked.Exchange(ref layoutCount,0));
                    lastSampleTime=now;lastCpuMs=cpu;allocated=bytes;
                    gc0=GC.CollectionCount(0);gc1=GC.CollectionCount(1);gc2=GC.CollectionCount(2);
                }
                Drain();
                if(now>=(Mode=="manual"?65000:45000))Stop();
            }
        }catch{}
    }
    private static void Drain()
    {
        if(writer==null)return;
        while(queue.TryDequeue(out var row))
            writer.WriteLine(FormattableString.Invariant($"{row.t:F3}\t{row.kind}\t{row.name}\t{row.value:F3}"));
        writer.Flush();
    }
    internal static void Stop()
    {
        lock(gate){
            if(!Enabled)return;
            Mark("trace.end");enabled=false;
            try{timer?.Dispose();Drain();writer?.Dispose();process?.Dispose();}catch{}
            writer=null;
        }
    }
}
