using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

internal static class GpuSampler
{
    private const uint MoreData=0x800007D2;
    private const uint DoubleFormat=0x00000200,NoCap=0x00008000;
    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem { public IntPtr Name; public uint Status; public double Value; }
    [DllImport("pdh.dll",CharSet=CharSet.Unicode,EntryPoint="PdhOpenQueryW")]
    private static extern uint OpenQuery(string? source,UIntPtr user,out IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode,EntryPoint="PdhAddEnglishCounterW")]
    private static extern uint AddCounter(IntPtr query,string path,UIntPtr user,out IntPtr counter);
    [DllImport("pdh.dll",EntryPoint="PdhCollectQueryData")]
    private static extern uint Collect(IntPtr query);
    [DllImport("pdh.dll",EntryPoint="PdhCloseQuery")]
    private static extern uint CloseQuery(IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode,EntryPoint="PdhGetFormattedCounterArrayW")]
    private static extern uint Array(IntPtr counter,uint format,ref uint bytes,out uint count,IntPtr buffer);
    private static double? Read(IntPtr counter,int pid,bool maximum)
    {
        if(counter==IntPtr.Zero)return null;
        uint bytes=0;
        if(Array(counter,DoubleFormat|NoCap,ref bytes,out _,IntPtr.Zero)!=MoreData||bytes==0||bytes>8*1024*1024)return null;
        IntPtr buffer=Marshal.AllocHGlobal((int)bytes);
        try{
            if(Array(counter,DoubleFormat|NoCap,ref bytes,out uint count,buffer)!=0)return null;
            int size=Marshal.SizeOf<CounterItem>();double value=0;bool found=false;
            if((long)count*size>bytes)return null;
            string prefix="pid_"+pid.ToString(CultureInfo.InvariantCulture)+"_";
            for(int i=0;i<count;i++){
                var item=Marshal.PtrToStructure<CounterItem>(IntPtr.Add(buffer,i*size));
                if(item.Status>1||!double.IsFinite(item.Value)||item.Value<0)continue;
                if(Marshal.PtrToStringUni(item.Name)?.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)!=true)continue;
                found=true;value=maximum?Math.Max(value,item.Value):value+item.Value;
            }
            return found?value:null;
        }finally{Marshal.FreeHGlobal(buffer);}
    }
    internal static Task RecordAsync(int pid,string path,CancellationToken cancel,int intervalMs=1000)=>Task.Run(async ()=>{
        IntPtr query=IntPtr.Zero;
        try{
            using var writer=new StreamWriter(path,false,new UTF8Encoding(false));
            writer.WriteLine("t_ms\tkind\tname\tvalue");
            var clock=Stopwatch.StartNew();
            void Event(string name)=>writer.WriteLine(FormattableString.Invariant($"{clock.Elapsed.TotalMilliseconds:F3}\tevent\t{name}\t0"));
            void Sample(string name,double? value){
                if(value.HasValue)writer.WriteLine(FormattableString.Invariant($"{clock.Elapsed.TotalMilliseconds:F3}\tmetric\t{name}\t{value.Value:F3}"));
            }
            if(OpenQuery(null,UIntPtr.Zero,out query)!=0){Event("query.unavailable");return;}
            IntPtr Add(string counterPath){
                if(AddCounter(query,counterPath,UIntPtr.Zero,out var counter)==0)return counter;
                return IntPtr.Zero;
            }
            var engine=Add(@"\GPU Engine(*)\Utilization Percentage");
            var dedicated=Add(@"\GPU Process Memory(*)\Dedicated Usage");
            var shared=Add(@"\GPU Process Memory(*)\Shared Usage");
            if(engine==IntPtr.Zero)Event("engine.counter.unavailable");
            if(dedicated==IntPtr.Zero)Event("dedicated.counter.unavailable");
            if(shared==IntPtr.Zero)Event("shared.counter.unavailable");
            if(engine==IntPtr.Zero&&dedicated==IntPtr.Zero&&shared==IntPtr.Zero)return;
            Collect(query);
            while(!cancel.IsCancellationRequested){
                await Task.Delay(intervalMs,cancel);
                if(Collect(query)!=0)continue;
                Sample("gpu.busiest.engine.percent",Read(engine,pid,true));
                Sample("gpu.dedicated.mb",Read(dedicated,pid,false)/1048576d);
                Sample("gpu.shared.mb",Read(shared,pid,false)/1048576d);
                writer.Flush();
            }
        }catch(OperationCanceledException){}catch(Exception ex){
            // No paths or driver error text, only exception type.
            try{File.AppendAllText(path,"0\tevent\t"+ex.GetType().Name+"\t0\n");}catch{}
        }finally{if(query!=IntPtr.Zero)CloseQuery(query);}
    });
}
