using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private bool startupWavePlayed;
    private readonly System.Threading.Tasks.TaskCompletionSource<bool> startupWaveFinished=new(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
    private void StartPluginWelcomeWave(object? sender, EventArgs e)
    {
        if(startupWavePlayed)return;
        startupWavePlayed=true;
        ContentRendered-=StartPluginWelcomeWave;
        if(!welcomeWaveEnabled||!GraphicsActive||HubPerformanceTrace.Skip("wave")){startupWaveFinished.TrySetResult(true);return;}
        using var trace=HubPerformanceTrace.Measure("wave.prepare");
        var cards=new List<RoundedProductBorder>();
        void Visit(DependencyObject node)
        {
            if(node is RoundedProductBorder card && card.IsVisible){cards.Add(card);return;}
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)Visit(VisualTreeHelper.GetChild(node,i));
        }
        Visit(PluginList);
        HubPerformanceTrace.Metric("wave.cards",cards.Count);if(cards.Count==0){startupWaveFinished.TrySetResult(true);return;}
        HubPerformanceTrace.Mark("wave.start");
        int index=0;
        var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(85)};
        EventHandler stop=(_,_)=>{timer.Stop();startupWaveFinished.TrySetResult(true);};
        Closed+=stop;
        timer.Tick+=(_,_)=>{
            if(index>=cards.Count || !GraphicsActive || WindowState==WindowState.Minimized || GlassModal.IsBlurred(this))
            {timer.Stop();Closed-=stop;HubPerformanceTrace.Mark("wave.dispatched");var finish=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(440)};finish.Tick+=(_,_)=>{finish.Stop();startupWaveFinished.TrySetResult(true);};finish.Start();return;}
            using var tickTrace=HubPerformanceTrace.Measure("wave.card.schedule");
            var card=cards[index++];HubPerformanceTrace.Metric("wave.card.index",index);
            if(!card.IsLoaded||!card.IsVisible)return;
            var fade=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(.72,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            fade.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420))));
            Timeline.SetDesiredFrameRate(fade,GraphicsProfile==2?60:30);
            if(!HubPerformanceTrace.Skip("fade"))card.BeginAnimation(UIElement.OpacityProperty,fade);
            if(GraphicsProfile!=0&&GraphicsMotionActive){if(!HubPerformanceTrace.Skip("particles"))ClickParticles.Hover(card);if(!HubPerformanceTrace.Skip("bounce"))BounceProductCard(card,false);}
        };
        timer.Start();
    }
}
