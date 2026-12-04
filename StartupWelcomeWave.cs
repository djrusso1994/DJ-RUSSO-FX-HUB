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
    private void StartPluginWelcomeWave(object? sender, EventArgs e)
    {
        if(startupWavePlayed)return;
        startupWavePlayed=true;
        ContentRendered-=StartPluginWelcomeWave;
        if(!welcomeWaveEnabled||!GraphicsActive)return;
        var cards=new List<RoundedProductBorder>();
        void Visit(DependencyObject node)
        {
            if(node is RoundedProductBorder card && card.IsVisible){cards.Add(card);return;}
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)Visit(VisualTreeHelper.GetChild(node,i));
        }
        Visit(PluginList);
        if(cards.Count==0)return;
        int index=0;
        var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(85)};
        EventHandler stop=(_,_)=>timer.Stop();
        Closed+=stop;
        timer.Tick+=(_,_)=>{
            if(index>=cards.Count || !GraphicsActive || WindowState==WindowState.Minimized || GlassModal.IsBlurred(this))
            {timer.Stop();Closed-=stop;return;}
            var card=cards[index++];
            if(!card.IsLoaded||!card.IsVisible)return;
            var fade=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(.72,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            fade.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420))));
            Timeline.SetDesiredFrameRate(fade,30);
            card.BeginAnimation(UIElement.OpacityProperty,fade);
            if(GraphicsProfile!=0&&GraphicsMotionActive){ClickParticles.Hover(card);BounceProductCard(card,false);}
        };
        timer.Start();
    }
}
