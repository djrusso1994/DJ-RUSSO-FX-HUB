using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace VocalRemoverX;

// One background-priority clock for transient UI motion. Input is not queued
// behind a separate render-priority timer for every hovered control.
internal static class UiAnimationClock
{
    private sealed class Job : IDisposable
    {
        internal readonly Action Tick;
        internal readonly int Period;
        internal long Due;
        internal bool Active=true;
        internal Job(Action tick,int period){Tick=tick;Period=period;Due=Environment.TickCount64+period;}
        public void Dispose(){
            if(!Active)return;
            Active=false; jobs.Remove(this);
            if(jobs.Count==0)timer?.Stop();
        }
    }
    private static readonly List<Job> jobs=new();
    private static readonly List<Job> frame=new();
    private static DispatcherTimer? timer;
    internal static IDisposable Start(Action tick,int milliseconds){
        var job=new Job(tick,Math.Max(16,milliseconds));
        jobs.Add(job);
        if(timer==null){
            timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(16)};
            timer.Tick+=(_,_)=>Advance();
        }
        if(!timer.IsEnabled)timer.Start();
        return job;
    }
    private static void Advance(){
        using var trace=HubPerformanceTrace.Measure("animation.clock");
        long now=Environment.TickCount64;
        frame.Clear();frame.AddRange(jobs);
        HubPerformanceTrace.Metric("animation.jobs",frame.Count);
        try{
            foreach(var job in frame){
                if(!job.Active||now<job.Due)continue;
                // Skip missed deadlines rather than replaying obsolete frames.
                job.Due+=((now-job.Due)/job.Period+1)*job.Period;
                job.Tick();
            }
        }finally{frame.Clear();}
    }
}
