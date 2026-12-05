using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
internal static class DwmSampler{
    // Windows SDK DWM_TIMING_INFO. All frame counts and QPC_TIME are UINT64.
    [StructLayout(LayoutKind.Sequential)] private struct Ratio{public uint Numerator,Denominator;}
    [StructLayout(LayoutKind.Sequential, Pack=1)] private struct Timing{
        public uint Size;public Ratio Refresh;public ulong RefreshPeriod;public Ratio Compose;
        public ulong VBlank,RefreshCount;public uint DxRefresh;
        public ulong ComposeQpc,Frame;public uint DxPresent;
        public ulong RefreshFrame,Submitted;public uint DxSubmitted;
        public ulong Confirmed;public uint DxConfirmed;public ulong RefreshConfirmed;public uint DxRefreshConfirmed;
        public ulong Late;public uint Outstanding;public ulong Displayed,DisplayedQpc,RefreshDisplayed,Complete,CompleteQpc,Pending,PendingQpc;
        public ulong FramesDisplayed,FramesComplete,FramesPending,FramesAvailable,FramesDropped,FramesMissed,RefreshNextDisplayed,RefreshNextPresented,RefreshesDisplayed,RefreshesPresented,RefreshStarted,PixelsReceived,PixelsDrawn,BuffersEmpty;
    }
    [DllImport("dwmapi.dll")] private static extern int DwmGetCompositionTimingInfo(IntPtr hwnd,ref Timing timing);
    internal static Task RecordAsync(string path,CancellationToken cancel)=>Task.Run(async ()=>{
        try{
            using var writer=new StreamWriter(path,false,new UTF8Encoding(false));writer.WriteLine("t_ms\tkind\tname\tvalue");
            var watch=Stopwatch.StartNew();Timing? previous=null;
            void Metric(string name,double value)=>writer.WriteLine(FormattableString.Invariant($"{watch.Elapsed.TotalMilliseconds:F3}\tmetric\t{name}\t{value:F3}"));
            while(!cancel.IsCancellationRequested){
                var data=new Timing{Size=(uint)Marshal.SizeOf<Timing>()};
                int hr=DwmGetCompositionTimingInfo(IntPtr.Zero,ref data);
                if(hr!=0){writer.WriteLine("0\tevent\tdwm.unavailable\t"+hr.ToString(System.Globalization.CultureInfo.InvariantCulture));break;}
                if(data.Refresh.Denominator!=0)Metric("dwm.refresh.hz",(double)data.Refresh.Numerator/data.Refresh.Denominator);
                if(data.Compose.Denominator!=0)Metric("dwm.composition.hz",(double)data.Compose.Numerator/data.Compose.Denominator);
                Metric("dwm.outstanding",data.Outstanding);
                if(previous.HasValue){var old=previous.Value;
                    void Delta(string name,ulong now,ulong before){if(now>=before)Metric(name,now-before);}
                    Delta("dwm.displayed.delta",data.FramesDisplayed,old.FramesDisplayed);Delta("dwm.dropped.delta",data.FramesDropped,old.FramesDropped);Delta("dwm.missed.delta",data.FramesMissed,old.FramesMissed);
                }
                previous=data;writer.Flush();await Task.Delay(500,cancel);
            }
        }catch(OperationCanceledException){}catch{try{File.AppendAllText(path,"0\tevent\tdwm.unavailable\t0\n");}catch{}}
    });
}