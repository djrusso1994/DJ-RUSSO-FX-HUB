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
    private static bool session;
    internal static bool Auto=>session&&Mode!="manual";
    internal static bool UiScenario=>Auto&&Mode.StartsWith("ui-",StringComparison.Ordinal);
    internal static bool Skip(string effect)=>Auto&&(Mode=="no-"+effect||Mode=="ui-no-"+effect||Mode=="ui-mouse-no-"+effect);
    internal static bool MouseStress=>UiScenario&&Mode.StartsWith("ui-mouse-",StringComparison.Ordinal);
    internal static bool CancelRequested=>tracePath!=null&&File.Exists(tracePath+".stop");
    internal static Action<Window>? NextModalDriver;
    internal static Action<Window>? TakeModalDriver(){var driver=NextModalDriver;NextModalDriver=null;return driver;}
    private static volatile bool enabled;
    internal static bool Enabled=>enabled;
    internal static bool Silent=>Enabled||Auto;
    internal static event Action? ManualRecordingEnded;
    private static readonly Stopwatch clock=new();
    private static readonly ConcurrentQueue<(double t,string kind,string name,double value)> queue=new();
    private static readonly object gate=new();
    private static StreamWriter? writer;
    private static Timer? timer,fastProbe;
    private static int fastPending,nativeMoves,pointerPending;
    private static long firstPointerStamp;
    private static System.Windows.Interop.HwndSource? mouseSource;
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int GetMessageTime();
    private static Dispatcher? dispatcher;
    private static int pending,count,layoutCount,mouseMoves;
    private static long inputStarted;
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct IoCounters { public ulong ReadOperations,WriteOperations,OtherOperations,ReadBytes,WriteBytes,OtherBytes; }
    [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)]
    [return:System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GetProcessIoCounters(IntPtr processHandle,out IoCounters counters);
    private static IoCounters? previousIo;
    private static long lastRender=-1;
    private static double lastRenderMs;
    private static long lastCpuMs;
    private static double lastSampleTime;
    private static Process? process;
    private static int gc0,gc1,gc2;
    private static long allocated;
    private static string? tracePath;
    private static int lastMarker;
    private static readonly System.Collections.Generic.Dictionary<int,double> threadCpu=new();
    internal static void Start()
    {
        var path=Environment.GetEnvironmentVariable("DJR_HUB_TRACE_FILE");
        if(string.IsNullOrWhiteSpace(path)||string.IsNullOrWhiteSpace(Mode))return;
        try{
            writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new System.Text.UTF8Encoding(false));
            writer.WriteLine("t_ms\tkind\tname\tvalue");writer.Flush();
            dispatcher=Dispatcher.CurrentDispatcher;
            process=Process.GetCurrentProcess();
            tracePath=path;clock.Start();enabled=true;session=true;
            lastCpuMs=(long)process.TotalProcessorTime.TotalMilliseconds;
            allocated=GC.GetTotalAllocatedBytes(false);
            gc0=GC.CollectionCount(0);gc1=GC.CollectionCount(1);gc2=GC.CollectionCount(2);
            Mark("app.start");
            Metric("wpf.tier",RenderCapability.Tier>>16);
            Metric("logical.cores",Environment.ProcessorCount);
            Mark("build."+typeof(MainWindow).Assembly.GetName().Version?.ToString(3));
            Mark("trace.mode."+Mode);
            timer=new Timer(_=>Pulse(),null,100,100);
            if(MouseStress||Mode=="manual")fastProbe=new Timer(_=>FastProbe(),null,25,25);
        }catch{enabled=false;try{writer?.Dispose();}catch{}}
    }
    private static void Add(string kind,string name,double value)
    {
        if(!enabled)return;
        int n=Interlocked.Increment(ref count);
        if(n==500001)queue.Enqueue((clock.Elapsed.TotalMilliseconds,"event","trace.limit.reached",0));
        if(n>500000&&name!="trace.end")return;
        queue.Enqueue((clock.Elapsed.TotalMilliseconds,kind,name,value));
    }
    internal static void Mark(string name)=>Add("event",name,0);
    internal static void Metric(string name,double value)=>Add("metric",name,value);
    // Never include exception messages, paths, arguments or full stack traces.
    internal static void Error(string area,Exception ex)
    {
        if(!Enabled)return;
        try{
            Add("error",area+"."+ex.GetType().Name,ex.HResult);
            var frames=new StackTrace(ex,false).GetFrames();
            int n=0;
            if(frames!=null)foreach(var frame in frames){
                var method=frame.GetMethod();
                if(method?.DeclaringType?.Assembly!=typeof(MainWindow).Assembly)continue;
                Mark("error.frame."+method.DeclaringType.Name+"."+method.Name);
                if(++n>=6)break;
            }
        }catch{}
    }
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
        if(Mode=="manual")hub.SourceInitialized+=(_,_)=>{mouseSource=PresentationSource.FromVisual(hub) as System.Windows.Interop.HwndSource;mouseSource?.AddHook(MouseMessage);};
        hub.LayoutUpdated+=(_,_)=>Interlocked.Increment(ref layoutCount);
        hub.StateChanged+=(_,_)=>Mark("window.state."+hub.WindowState);
        // Only control names/types, never text, key values, coordinates, filenames or input contents.
        EventManager.RegisterClassHandler(typeof(ButtonBase),ButtonBase.ClickEvent,new RoutedEventHandler((sender,_)=>{
            if(sender is FrameworkElement el)Mark("click."+(string.IsNullOrEmpty(el.Name)?el.GetType().Name:el.Name));
        }),true);
        EventManager.RegisterClassHandler(typeof(Window),Mouse.PreviewMouseWheelEvent,new MouseWheelEventHandler((_,_)=>Mark("input.wheel")),true);
        EventManager.RegisterClassHandler(typeof(Window),Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler((_,_)=>Mark("input.pointer")),true);
        EventManager.RegisterClassHandler(typeof(Window),Mouse.PreviewMouseMoveEvent,new MouseEventHandler((_,_)=>{Interlocked.Increment(ref mouseMoves);PointerObserved();}),true);
        InputManager.Current.PreProcessInput+=MeasureInputBegin;InputManager.Current.PostProcessInput+=MeasureInputEnd;
        if(Auto){
            InputManager.Current.PreProcessInput+=BlockAutomaticInput;
            EventManager.RegisterClassHandler(typeof(Window),FrameworkElement.LoadedEvent,new RoutedEventHandler((sender,_)=>{if(sender is Window w)ProtectDiagnosticWindow(w);}),true);
            hub.SourceInitialized+=(_,_)=>ProtectDiagnosticWindow(hub);
            Mark("diagnostic.input.lock.enabled");
        }
        Mark("diagnostic.audio.silent");
        CompositionTarget.Rendering+=Rendering;
        hub.Closed+=(_,_)=>{if(mouseSource!=null){try{mouseSource.RemoveHook(MouseMessage);}catch(InvalidOperationException){}mouseSource=null;}CompositionTarget.Rendering-=Rendering;InputManager.Current.PreProcessInput-=BlockAutomaticInput;InputManager.Current.PreProcessInput-=MeasureInputBegin;InputManager.Current.PostProcessInput-=MeasureInputEnd;};
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<System.Windows.Interop.HwndSource,object> protectedWindows=new();
    private static void ProtectDiagnosticWindow(Window window){
        if(!Auto)return;
        var source=PresentationSource.FromVisual(window) as System.Windows.Interop.HwndSource;
        if(source==null||protectedWindows.TryGetValue(source,out _))return;
        protectedWindows.Add(source,new object());source.AddHook(BlockNativeInput);
    }
    private static IntPtr BlockNativeInput(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(!Auto)return IntPtr.Zero;
        // Block physical mouse/key input and system move/resize/minimize/close
        // commands without disabling controls used by the internal read-only test.
        if((msg>=0x0200&&msg<=0x020E)||(msg>=0x0100&&msg<=0x0109)||(msg>=0x00A0&&msg<=0x00AD)||msg==0x0246||msg==0x0247||msg==0x0245||msg==0x0240||msg==0x0112){
            handled=true;return IntPtr.Zero;
        }
        return IntPtr.Zero;
    }
    // Native message age is an estimate of OS-message delivery delay, not hardware latency.
    // The hook observes only HUB window messages and records no positions or button data.
    private static IntPtr MouseMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(!Enabled||msg!=0x0200)return IntPtr.Zero;
        Interlocked.Increment(ref nativeMoves);
        uint age=unchecked((uint)(Environment.TickCount-GetMessageTime()));
        if(age<10000)Add("input","mouse.native.message.age",age);
        return IntPtr.Zero;
    }
    internal static void PointerObserved(){
        if(!Enabled||!(MouseStress||Mode=="manual"))return;
        if(pointerPending++==0)firstPointerStamp=Stopwatch.GetTimestamp();
    }
    private static void FastProbe(){
        if(!Enabled||dispatcher==null||dispatcher.HasShutdownStarted||Interlocked.Exchange(ref fastPending,1)!=0)return;
        long posted=Stopwatch.GetTimestamp();
        try{dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
            try{Add("dispatch","input.queue.fast",Stopwatch.GetElapsedTime(posted).TotalMilliseconds);}
            finally{Interlocked.Exchange(ref fastPending,0);}
        }));}catch{Interlocked.Exchange(ref fastPending,0);}
    }
    private static void MeasureInputBegin(object sender,PreProcessInputEventArgs e){if(!Auto&&e.StagingItem.Input is MouseEventArgs m&&m.RoutedEvent==Mouse.PreviewMouseMoveEvent)inputStarted=Stopwatch.GetTimestamp();}
    private static void MeasureInputEnd(object sender,ProcessInputEventArgs e){if(!Auto&&inputStarted!=0&&e.StagingItem.Input is MouseEventArgs m&&m.RoutedEvent==Mouse.PreviewMouseMoveEvent){var start=inputStarted;inputStarted=0;Add("scope","mouse.real.route",Stopwatch.GetElapsedTime(start).TotalMilliseconds);}}
    private static void BlockAutomaticInput(object sender,PreProcessInputEventArgs e)
    {
        // Automatic tests must not be mixed with menu/hover interaction.
        if(Auto&&(e.StagingItem.Input is MouseEventArgs||e.StagingItem.Input is KeyboardEventArgs||e.StagingItem.Input is TextCompositionEventArgs))e.Cancel();
    }
    private static void Rendering(object? sender,EventArgs e)
    {
        if(!Enabled||e is not RenderingEventArgs r||r.RenderingTime.Ticks==lastRender)return;
        lastRender=r.RenderingTime.Ticks;
        double now=clock.Elapsed.TotalMilliseconds;
        if(lastRenderMs>0)Add("frame","wpf.callback",now-lastRenderMs);
        lastRenderMs=now;
        if(pointerPending>0){Add("input","mouse.to.render.callback",Stopwatch.GetElapsedTime(firstPointerStamp).TotalMilliseconds);Metric("mouse.events.per.render",pointerPending);pointerPending=0;}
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
                    Metric("memory.managed.mb",GC.GetTotalMemory(false)/1048576d);
                    Metric("memory.gc.heap.mb",GC.GetGCMemoryInfo().HeapSizeBytes/1048576d);
                    Metric("process.handles",process.HandleCount);
                    Metric("threads",process.Threads.Count);
                    double busiest=0;var seen=new System.Collections.Generic.HashSet<int>();
                    foreach(ProcessThread thread in process.Threads){
                        using(thread)try{
                            int id=thread.Id;double current=thread.TotalProcessorTime.TotalMilliseconds;seen.Add(id);
                            if(threadCpu.TryGetValue(id,out double previous))busiest=Math.Max(busiest,(current-previous)*100/(now-lastSampleTime));
                            threadCpu[id]=current;
                        }catch{}
                    }
                    foreach(int id in System.Linq.Enumerable.ToArray(threadCpu.Keys))if(!seen.Contains(id))threadCpu.Remove(id);
                    Metric("cpu.busiest.thread.percent",busiest);
                    long bytes=GC.GetTotalAllocatedBytes(false);
                    Metric("allocation.mb.per.second",(bytes-allocated)/1048576d*1000/(now-lastSampleTime));
                    Metric("gc.gen0",GC.CollectionCount(0)-gc0);Metric("gc.gen1",GC.CollectionCount(1)-gc1);Metric("gc.gen2",GC.CollectionCount(2)-gc2);
                    Metric("layout.events",Interlocked.Exchange(ref layoutCount,0));
                    Metric("mouse.real.moves",Interlocked.Exchange(ref mouseMoves,0));
                    Metric("mouse.native.messages",Interlocked.Exchange(ref nativeMoves,0));
                    if(GetProcessIoCounters(process.Handle,out var io)){
                        if(previousIo is IoCounters prior){double dt=Math.Max(1,now-lastSampleTime)/1000d;Metric("io.process.read.mb.s",((double)io.ReadBytes-prior.ReadBytes)/1048576d/dt);Metric("io.process.write.mb.s",((double)io.WriteBytes-prior.WriteBytes)/1048576d/dt);Metric("io.process.read.ops.s",((double)io.ReadOperations-prior.ReadOperations)/dt);Metric("io.process.write.ops.s",((double)io.WriteOperations-prior.WriteOperations)/dt);}
                        previousIo=io;
                    }
                    lastSampleTime=now;lastCpuMs=cpu;allocated=bytes;
                    gc0=GC.CollectionCount(0);gc1=GC.CollectionCount(1);gc2=GC.CollectionCount(2);
                }
                if(Mode=="manual"&&tracePath!=null&&File.Exists(tracePath+".mark")){
                    try{if(int.TryParse(File.ReadAllText(tracePath+".mark"),out int mark)&&mark>lastMarker){lastMarker=mark;Metric("user.issue.marker",mark);}}catch{}
                }
                Drain();
                if(now>=(Mode=="manual"?600000:UiScenario?120000:45000)||(Mode=="manual"&&tracePath!=null&&File.Exists(tracePath+".stop")))Stop();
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
            if(Mode=="manual"&&dispatcher!=null&&!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>ManualRecordingEnded?.Invoke()));
            try{timer?.Dispose();fastProbe?.Dispose();Drain();writer?.Dispose();process?.Dispose();}catch{}
            writer=null;
            try{if(tracePath!=null)File.WriteAllText(tracePath+".done","complete");}catch{}
        }
    }
}
