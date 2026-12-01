using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private const string PatreonUrl="https://patreon.com/DjRusso";
    private TextBlock? supportTitle,supportTagline,supportDescription,supportNote,supportThanks,supportAction;
    private Button? supportButton;
    private SupportHeart? supportHeart;

    private Border CreateSupportCard()
    {
        var stack=new StackPanel();
        TextBlock Text(double size,bool bold=false,string brush="FgBrush"){
            var t=new TextBlock{FontFamily=FontFamily,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,4,0,4)};
            t.SetResourceReference(TextBlock.ForegroundProperty,brush);return t;
        }
        supportHeart=new SupportHeart(this){Width=270,Height=160,HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false};
        stack.Children.Add(supportHeart);
        supportTitle=Text(22,true,"AccentBrush");stack.Children.Add(supportTitle);
        supportTagline=Text(13,true,"SecondaryBrush");stack.Children.Add(supportTagline);
        supportDescription=Text(14);supportDescription.MaxWidth=590;stack.Children.Add(supportDescription);
        var button=Test2Button("");
        button.Margin=new Thickness(0,16,0,10);button.Padding=new Thickness(20,12,20,12);button.MinHeight=52;
        button.HorizontalAlignment=HorizontalAlignment.Stretch;button.MaxWidth=380;
        button.SetResourceReference(Control.ForegroundProperty,"FgBrush");
        button.SetResourceReference(Control.BackgroundProperty,"CardFillBrush");
        button.SetResourceReference(Control.BorderBrushProperty,"AccentBrush");
        var content=new DockPanel{LastChildFill=true};
        var patreon=new System.Windows.Shapes.Path{Data=Geometry.Parse("M22,8 C22,12 18,13 15,15 C12,17 12,23 7,23 C2,23 -1,16 1,11 C3,5 7,1 13,1 C18,1 22,3 22,8 Z"),Width=25,Height=25,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};
        patreon.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"FgBrush");
        DockPanel.SetDock(patreon,Dock.Left);content.Children.Add(patreon);
        var external=new System.Windows.Shapes.Path{Data=Geometry.Parse("M10,2 H17 V9 M17,2 L8,11 M14,10 V16 H2 V4 H8"),Width=15,Height=15,Stretch=Stretch.Uniform,StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        external.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"SecondaryBrush");
        DockPanel.SetDock(external,Dock.Right);content.Children.Add(external);
        supportAction=Text(16,true);supportAction.Margin=new Thickness(0);supportAction.VerticalAlignment=VerticalAlignment.Center;
        content.Children.Add(supportAction);button.Content=content;supportButton=button;
        button.Click+=(_,_)=>{
            try{Process.Start(new ProcessStartInfo(PatreonUrl){UseShellExecute=true});}
            catch(Exception){NeonDialog.Show(Window.GetWindow(button),T2("Unable to open Patreon in your browser.","Impossibile aprire Patreon nel browser.","No se pudo abrir Patreon en el navegador.","Impossible d’ouvrir Patreon dans le navigateur.","Patreon konnte nicht im Browser geöffnet werden."),"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Warning);}
        };
        stack.Children.Add(button);
        supportNote=Text(12);supportNote.MaxWidth=580;stack.Children.Add(supportNote);
        supportThanks=Text(13,true,"SecondaryBrush");supportThanks.Margin=new Thickness(0,10,0,2);stack.Children.Add(supportThanks);
        var frame=new Border{Child=stack,CornerRadius=new CornerRadius(12),Padding=new Thickness(12,6,12,10),Margin=new Thickness(0)};
        // Brief, optional animation on hover only. No idle animation or network activity.
        frame.MouseEnter+=(_,_)=>supportHeart?.Play();
        frame.IsVisibleChanged+=(_,_)=>{if(!frame.IsVisible)supportHeart?.Stop();};
        GraphicsProfileChanged+=()=>{if(GraphicsProfile==0)supportHeart?.Stop();};
        RefreshSupportLabels();return frame;
    }
    private void RefreshSupportLabels()
    {
        if(supportTitle==null)return;
        supportTitle.Text="SUPPORT DJ RUSSO";
        supportTagline!.Text=T2("Free plugins. Unlimited creativity.","Plugin gratuiti. Creatività senza limiti.","Plugins gratuitos. Creatividad sin límites.","Plugins gratuits. Créativité sans limites.","Kostenlose Plugins. Grenzenlose Kreativität.");
        supportDescription!.Text=T2("If you enjoy DJ RUSSO FX HUB, you can support the development of new plugins and future updates on Patreon.","Se apprezzi DJ RUSSO FX HUB, puoi sostenere lo sviluppo di nuovi plugin e futuri aggiornamenti su Patreon.","Si disfrutas de DJ RUSSO FX HUB, puedes apoyar el desarrollo de nuevos plugins y futuras actualizaciones en Patreon.","Si vous appréciez DJ RUSSO FX HUB, vous pouvez soutenir le développement de nouveaux plugins et de futures mises à jour sur Patreon.","Wenn dir DJ RUSSO FX HUB gefällt, kannst du die Entwicklung neuer Plugins und künftiger Updates auf Patreon unterstützen.");
        supportAction!.Text=T2("Support on Patreon","Sostieni su Patreon","Apoya en Patreon","Soutenir sur Patreon","Auf Patreon unterstützen");
        supportNote!.Text=T2("Support is optional. All plugins remain free. Patreon opens in your browser.","Il sostegno è volontario. Tutti i plugin restano gratuiti. Patreon si apre nel browser.","El apoyo es voluntario. Todos los plugins siguen siendo gratuitos. Patreon se abre en el navegador.","Le soutien est facultatif. Tous les plugins restent gratuits. Patreon s’ouvre dans le navigateur.","Die Unterstützung ist freiwillig. Alle Plugins bleiben kostenlos. Patreon öffnet sich im Browser.");
        supportThanks!.Text=T2("Thank you for supporting independent development!","Grazie per sostenere lo sviluppo indipendente!","¡Gracias por apoyar el desarrollo independiente!","Merci de soutenir le développement indépendant !","Danke für die Unterstützung unabhängiger Entwicklung!");
        if(supportButton!=null)System.Windows.Automation.AutomationProperties.SetName(supportButton,supportAction.Text);
        supportHeart?.InvalidateVisual();
    }

    private sealed class SupportHeart:FrameworkElement
    {
        private readonly MainWindow hub;
        private readonly DispatcherTimer timer=new(DispatcherPriority.Render);
        private readonly Stopwatch clock=new();
        private static readonly Geometry Heart=Frozen("M58,94 C48,85 22,65 22,43 C22,22 44,15 58,34 C72,15 94,22 94,43 C94,65 68,85 58,94 Z");
        private static readonly Geometry Wave=Frozen("M14,53 H41 L48,39 L57,69 L67,44 L74,53 H102");
        private static Geometry Frozen(string path){var g=Geometry.Parse(path);g.Freeze();return g;}
        public SupportHeart(MainWindow hub)
        {
            this.hub=hub;
            timer.Tick+=(_,_)=>{if(!IsVisible||hub.GraphicsProfile==0||clock.ElapsedMilliseconds>=1250){Stop();return;}InvalidateVisual();};
            Unloaded+=(_,_)=>Stop();
        }
        public void Play()
        {
            if(!IsVisible||hub.GraphicsProfile==0||timer.IsEnabled)return;
            timer.Interval=TimeSpan.FromMilliseconds(hub.GraphicsProfile==2&&(RenderCapability.Tier>>16)==2?33:50);
            clock.Restart();timer.Start();InvalidateVisual();
        }
        public void Stop(){timer.Stop();clock.Reset();InvalidateVisual();}
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            var accent=hub.TryFindResource("AccentBrush") as SolidColorBrush;
            var secondary=hub.TryFindResource("SecondaryBrush") as SolidColorBrush;
            Color a=accent?.Color??Color.FromRgb(180,120,255),b=secondary?.Color??Color.FromRgb(92,230,255);
            double scale=Math.Min(ActualWidth/116,ActualHeight/116);if(scale<=0)return;
            dc.PushTransform(new TranslateTransform((ActualWidth-116*scale)/2,(ActualHeight-116*scale)/2));
            dc.PushTransform(new ScaleTransform(scale,scale));
            var gradient=new LinearGradientBrush(b,a,0);
            var outline=new Pen(gradient,2.0){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            var wavePen=new Pen(gradient,1.55){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            double t=clock.IsRunning?Math.Clamp(clock.Elapsed.TotalMilliseconds/1250,0,1):0;
            double pulse=clock.IsRunning?Math.Sin(t*Math.PI):0;
            if(hub.GraphicsProfile>0){
                var glow=new RadialGradientBrush(new GradientStopCollection{new GradientStop(Color.FromArgb(40,a.R,a.G,a.B),0),new GradientStop(Color.FromArgb(18,a.R,a.G,a.B),.55),new GradientStop(Color.FromArgb(0,a.R,a.G,a.B),1)});
                dc.DrawEllipse(glow,null,new Point(58,58),57,57);
                var orbit=new Pen(new SolidColorBrush(b){Opacity=.18},.55){DashStyle=DashStyles.Dot};
                dc.DrawEllipse(null,orbit,new Point(58,58),49,49);
                dc.DrawEllipse(null,new Pen(new SolidColorBrush(a){Opacity=.11},.55),new Point(58,58),55,55);
            }
            dc.PushTransform(new ScaleTransform(1+.045*pulse,1+.045*pulse,58,58));
            if(hub.GraphicsProfile>0){
                var halo=new SolidColorBrush(a){Opacity=.055+.06*pulse};
                dc.DrawGeometry(null,new Pen(halo,7),Heart);
            }
            dc.DrawGeometry(new SolidColorBrush(a){Opacity=.10},outline,Heart);
            dc.DrawGeometry(null,wavePen,Wave);
            dc.Pop();
            if(hub.GraphicsProfile>0){
                int count=hub.GraphicsProfile==2?22:12;
                double alpha=clock.IsRunning?.45+.35*pulse:.40;
                var first=new SolidColorBrush(a){Opacity=alpha};
                var second=new SolidColorBrush(b){Opacity=alpha};
                for(int i=0;i<count;i++){
                    double angle=2*Math.PI*i/count+t*.7;
                    double orbitRadius=43+(i%3)*3+5*t;
                    var point=new Point(58+Math.Cos(angle)*orbitRadius,58+Math.Sin(angle)*orbitRadius);
                    double radius=i%3==0?1.15:.65;
                    dc.DrawEllipse(i%2==0?first:second,null,point,radius,radius);
                }
            }
            dc.Pop();dc.Pop();
        }
    }
}
