using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private bool christmasAuto=true;
    private double snowIntensity=65;
    private CheckBox? christmasCheck;
    private ParticleSlider? christmasSlider;
    private TextBlock? christmasHeading,christmasValue,christmasLabel,christmasStatus;
    private DispatcherTimer? seasonalCheck,seasonalFrames,seasonalSave;
    private bool seasonalEnding;
    private readonly Dictionary<Window,ChristmasSnow> seasonalLayers=new();
    private string SeasonalPrefs=>System.IO.Path.Combine(System.IO.Path.GetDirectoryName(PrefPath)!,"seasonal-effects.txt");
    internal static bool IsChristmasSeason(DateTime localDate)=>localDate.Month==12||(localDate.Month==1&&localDate.Day<=8);
    private void ReadSeasonalPrefs(){
        try{
            var fields=File.ReadAllText(SeasonalPrefs).Split('|');
            christmasAuto=fields[0]!="0";
            if(fields.Length>1&&double.TryParse(fields[1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double value)&&double.IsFinite(value))snowIntensity=Math.Clamp(value,0,100);
        }catch{}
    }
    private void SaveSeasonalPrefs(){
        try{Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SeasonalPrefs)!);
            File.WriteAllText(SeasonalPrefs,(christmasAuto?"1":"0")+"|"+snowIntensity.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }catch{}
    }
    private FrameworkElement CreateSeasonalSettings(){
        ReadSeasonalPrefs();
        var body=new StackPanel{Margin=new Thickness(0,16,0,0)};
        christmasHeading=new TextBlock{FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)};
        christmasHeading.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
        body.Children.Add(christmasHeading);
        christmasCheck=new CheckBox{IsChecked=christmasAuto,Margin=new Thickness(0,4,0,5)};
        christmasCheck.SetResourceReference(Control.ForegroundProperty,"FgBrush");StyleRememberCheck(christmasCheck);
        LiquidHover.SetEnabled(christmasCheck,true);body.Children.Add(christmasCheck);
        var row=new DockPanel{Margin=new Thickness(0,6,0,0)};
        christmasValue=new TextBlock{FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Right};
        christmasValue.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");DockPanel.SetDock(christmasValue,Dock.Right);row.Children.Add(christmasValue);
        christmasLabel=new TextBlock{FontWeight=FontWeights.SemiBold};row.Children.Add(christmasLabel);body.Children.Add(row);
        christmasSlider=new ParticleSlider{Minimum=0,Maximum=100,Value=snowIntensity,HorizontalAlignment=HorizontalAlignment.Stretch,Style=(Style)FindResource("NeonSliderStyle")};
        body.Children.Add(christmasSlider);
        christmasStatus=new TextBlock{FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};
        christmasStatus.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");body.Children.Add(christmasStatus);
        seasonalSave=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(350)};
        seasonalSave.Tick+=(_,_)=>{seasonalSave.Stop();SaveSeasonalPrefs();};
        void Changed(){christmasAuto=christmasCheck.IsChecked==true;snowIntensity=christmasSlider.Value;RefreshSeasonalLabels();SyncSeasonalWindows();seasonalSave.Stop();seasonalSave.Start();}
        christmasCheck.Checked+=(_,_)=>Changed();christmasCheck.Unchecked+=(_,_)=>Changed();
        christmasSlider.ValueChanged+=(_,_)=>Changed();
        RefreshSeasonalLabels();
        return new Border{Child=body,Padding=new Thickness(10,0,10,10),CornerRadius=new CornerRadius(10)};
    }
    private void RefreshSeasonalLabels(){
        if(christmasHeading==null)return;
        christmasHeading.Text=T2("Seasonal effects","Effetti stagionali","Efectos estacionales","Effets saisonniers","Saisonale Effekte");
        christmasCheck!.Content=T2("Automatic Christmas mode","Modalità natalizia automatica","Modo navideño automático","Mode Noël automatique","Automatischer Weihnachtsmodus");
        christmasLabel!.Text=T2("Snow intensity","Intensità neve","Intensidad de nieve","Intensité de la neige","Schneeintensität");
        christmasValue!.Text=Math.Round(snowIntensity)+"%";
        christmasSlider!.IsEnabled=christmasAuto;
        christmasStatus!.Text=!christmasAuto?T2("Disabled","Disattivata","Desactivado","Désactivé","Deaktiviert"):
            !IsChristmasSeason(DateTime.Now)?T2("Seasonal mode on standby","Modalità stagionale in attesa","Modo estacional en espera","Mode saisonnier en veille","Saisonmodus im Standby"):
            GraphicsProfile==0?T2("Season active · snow paused in Eco","Periodo attivo · neve sospesa in Eco","Temporada activa · nieve pausada en Eco","Saison active · neige suspendue en Éco","Saison aktiv · Schnee im Eco-Modus pausiert"):
            snowIntensity<=0?T2("Season active · snow at 0%","Periodo attivo · neve allo 0%","Temporada activa · nieve al 0%","Saison active · neige à 0 %","Saison aktiv · Schnee bei 0 %"):
            T2("Christmas mode active","Modalità natalizia attiva","Modo navideño activo","Mode Noël actif","Weihnachtsmodus aktiv");
    }
    private void InitializeSeasonalEffects(){
        // One scheduler for all HUB windows. No timers run for individual flakes.
        seasonalCheck=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
        seasonalFrames=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(50)};
        seasonalCheck.Tick+=(_,_)=>{RefreshSeasonalLabels();SyncSeasonalWindows();};
        seasonalFrames.Tick+=(_,_)=>{
            foreach(var pair in seasonalLayers.ToArray()){
                if(!pair.Key.IsVisible||pair.Key.WindowState==WindowState.Minimized||GlassModal.IsBlurred(pair.Key)){
                    pair.Value.Detach();seasonalLayers.Remove(pair.Key);continue;
                }
                if(seasonalEnding){
                    if(pair.Value.FadeStep()){pair.Value.Detach();seasonalLayers.Remove(pair.Key);}
                }else pair.Value.Advance(snowIntensity,GraphicsProfile,LiquidHoverLightTheme);
            }
            if(seasonalLayers.Count==0)seasonalFrames.Stop();
        };
        GraphicsProfileChanged+=()=>{RefreshSeasonalLabels();SyncSeasonalWindows();};
        Loaded+=(_,_)=>{seasonalCheck.Start();SyncSeasonalWindows();};
        Closed+=(_,_)=>{seasonalCheck.Stop();seasonalFrames.Stop();seasonalSave?.Stop();SaveSeasonalPrefs();ClearSeasonalLayers();};
    }
    private void ClearSeasonalLayers(){foreach(var layer in seasonalLayers.Values)layer.Detach();seasonalLayers.Clear();}
    private static AdornerDecorator? FindSeasonalDecorator(DependencyObject root){
        if(root is AdornerDecorator decorator&&decorator.Child is FrameworkElement)return decorator;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var found=FindSeasonalDecorator(VisualTreeHelper.GetChild(root,i));if(found!=null)return found;
        }return null;
    }
    private void SyncSeasonalWindows(){
        if(seasonalFrames==null)return;
        bool active=christmasAuto&&snowIntensity>0&&GraphicsProfile>0&&IsChristmasSeason(DateTime.Now)&&GraphicsActive;
        if(!active){
            if(GraphicsProfile==0||!GraphicsActive){seasonalFrames.Stop();ClearSeasonalLayers();seasonalEnding=false;return;}
            // Keep the existing visual alive for the exit dissolve, then remove it.
            seasonalEnding=true;
            if(seasonalLayers.Count>0&&!seasonalFrames.IsEnabled)seasonalFrames.Start();
            return;
        }
        seasonalEnding=false;
        var visible=System.Windows.Application.Current.Windows.Cast<Window>()
            .Where(w=>w.IsLoaded&&w.IsVisible&&w.WindowState!=WindowState.Minimized&&!GlassModal.IsBlurred(w)&&(ReferenceEquals(w,this)||IsHubOwned(w))).ToHashSet();
        bool IsHubOwned(Window w){for(var owner=w.Owner;owner!=null;owner=owner.Owner)if(ReferenceEquals(owner,this))return true;return false;}
        foreach(var pair in seasonalLayers.ToArray())if(!visible.Contains(pair.Key)){pair.Value.Detach();seasonalLayers.Remove(pair.Key);}
        foreach(var w in visible){
            if(seasonalLayers.ContainsKey(w))continue;
            var decorator=FindSeasonalDecorator(w);
            if(decorator?.Child is not FrameworkElement surface)continue;
            var layer=decorator.AdornerLayer;if(layer==null)continue;
            var snow=new ChristmasSnow(surface,layer);layer.Add(snow);seasonalLayers.Add(w,snow);
            snow.Advance(snowIntensity,GraphicsProfile,LiquidHoverLightTheme);
        }
        var interval=TimeSpan.FromMilliseconds(GraphicsProfile==2?33:50);
        if(seasonalFrames.Interval!=interval)seasonalFrames.Interval=interval;
        if(seasonalLayers.Count>0){if(!seasonalFrames.IsEnabled)seasonalFrames.Start();}else seasonalFrames.Stop();
    }

    private sealed class ChristmasSnow:Adorner
    {
        private readonly AdornerLayer layer;
        private readonly Flake[] flakes=new Flake[320];
        private readonly double[] banks=new double[48];
        private double settleTime,bankCycle,bankAlpha=1;
        private StreamGeometry? bankShape;
        private double shapeWidth,shapeHeight;
        private bool bankDirty=true;
        private long lastFrame=Environment.TickCount64;
        private double intensity;
        private int profile;
        private bool light;
        private struct Flake{public double X,Y,Speed,Size,Phase,Drift;}
        private static readonly Brush[] Night=MakeBrushes(false),Day=MakeBrushes(true);
        private static readonly Brush BankNight=MakeBankBrush(false),BankDay=MakeBankBrush(true);
        private static Brush MakeBankBrush(bool light){
            var b=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            b.GradientStops.Add(new GradientStop(light?Color.FromArgb(190,243,250,255):Color.FromArgb(210,232,248,255),0));
            b.GradientStops.Add(new GradientStop(light?Color.FromArgb(145,165,201,235):Color.FromArgb(155,146,193,248),.72));
            b.GradientStops.Add(new GradientStop(light?Color.FromArgb(105,129,161,205):Color.FromArgb(120,119,135,234),1));
            b.Freeze();return b;
        }
        private static Brush[] MakeBrushes(bool light){
            var brushes=new Brush[4];
            for(int i=0;i<brushes.Length;i++){var b=new SolidColorBrush(light?Color.FromArgb((byte)(25+i*14),65,110,165):Color.FromArgb((byte)(42+i*24),220,242,255));b.Freeze();brushes[i]=b;}return brushes;
        }
        public ChristmasSnow(FrameworkElement surface,AdornerLayer layer):base(surface){
            this.layer=layer;IsHitTestVisible=false;Focusable=false;ClipToBounds=true;
            for(int i=0;i<flakes.Length;i++)flakes[i]=NewFlake(Random.Shared.NextDouble());
        }
        private static Flake NewFlake(double y)=>new(){X=Random.Shared.NextDouble(),Y=y,Speed=18+Random.Shared.NextDouble()*42,Size=.7+Random.Shared.NextDouble()*1.9,Phase=Random.Shared.NextDouble()*6.28,Drift=Random.Shared.NextDouble()*2-1};
        public void Detach(){try{layer.Remove(this);}catch{}}
        public bool FadeStep(){
            long now=Environment.TickCount64;double dt=Math.Clamp((now-lastFrame)/1000d,0,.1);lastFrame=now;
            Opacity=Math.Max(0,Opacity-dt/.9);
            return Opacity<=.001;
        }
        public void Advance(double amount,int quality,bool lightTheme){
            intensity=amount;profile=quality;light=lightTheme;
            long now=Environment.TickCount64;double dt=Math.Clamp((now-lastFrame)/1000d,0,.1);lastFrame=now;
            double height=Math.Max(100,AdornedElement.RenderSize.Height),width=Math.Max(100,AdornedElement.RenderSize.Width);
            int count=Count(width,height);
            Opacity=Math.Min(1,Opacity+dt/.6);
            double cap=BankCap(height);
            // Build for 42 seconds, hold for 12, then dissolve over 14 seconds.
            // Reset the bank only when it is completely transparent.
            bankCycle+=dt;
            if(bankCycle>=68){
                bankCycle=0;Array.Clear(banks,0,banks.Length);bankDirty=true;
            }
            double fade=Math.Clamp((bankCycle-54)/14,0,1);
            bankAlpha=1-fade*fade*(3-2*fade);
            bool melting=bankCycle>=54;
            settleTime+=dt;
            for(int i=0;i<count;i++){
                ref var f=ref flakes[i];f.Phase+=dt*.75;f.Y+=f.Speed*dt/height;f.X+=(Math.Sin(f.Phase)*7+f.Drift*4)*dt/width;
                int bin=Math.Clamp((int)(f.X*banks.Length),0,banks.Length-1);
                if(f.Y*height>=height-banks[bin]*bankAlpha){
                    double deposit=.24+f.Size*.17;
                    for(int offset=-1;offset<=1;offset++){
                        int index=bin+offset;if(index<0||index>=banks.Length)continue;
                        double limit=BankLimit(index,cap);
                        if(!melting)banks[index]=Math.Min(limit,banks[index]+deposit*(offset==0?1:.4));
                    }
                    bankDirty=true;f=NewFlake(-.015);
                }
                if(f.X<-.015)f.X=1.015;else if(f.X>1.015)f.X=-.015;
            }
            // Gradual accumulation with a low, bounded edge and slightly fuller corners.
            // Reuse a single geometry and update only a few times per second.
            if(settleTime>=.25){
                double elapsed=settleTime;settleTime=0;
                for(int i=0;i<banks.Length;i++){
                    double limit=BankLimit(i,cap);
                    double next=melting?banks[i]:Math.Min(limit,banks[i]+elapsed*limit*.021);
                    if(Math.Abs(next-banks[i])>.001){banks[i]=next;bankDirty=true;}
                }
            }
            InvalidateVisual();
        }
        private int Count(double w,double h)=>Math.Clamp((int)(Math.Clamp(w*h/6100,28,320)*(profile==2?1:.72)*intensity/100),1,flakes.Length);
        private double BankCap(double height)=>Math.Min(profile==2?12:9,height*.016)*Math.Sqrt(intensity/100);
        private double BankLimit(int index,double cap){
            double x=index/(double)(banks.Length-1);
            double corner=Math.Max(0,1-Math.Min(x,1-x)*9);
            return cap*(.55+.45*corner+.08*Math.Sin(x*32));
        }
        private StreamGeometry BankGeometry(double w,double h){
            if(bankShape!=null&&!bankDirty&&shapeWidth==w&&shapeHeight==h)return bankShape;
            var geometry=new StreamGeometry();
            double step=w/(banks.Length-1);
            using(var g=geometry.Open()){
                g.BeginFigure(new Point(0,h),true,true);
                g.LineTo(new Point(0,h-banks[0]),true,false);
                for(int i=0;i<banks.Length-1;i++){
                    var a=new Point(i*step,h-banks[i]);
                    var b=new Point((i+1)*step,h-banks[i+1]);
                    g.BezierTo(new Point(a.X+step*.45,a.Y),new Point(b.X-step*.45,b.Y),b,true,false);
                }
                g.LineTo(new Point(w,h),true,false);
            }
            geometry.Freeze();bankShape=geometry;bankDirty=false;shapeWidth=w;shapeHeight=h;return geometry;
        }
        protected override void OnRender(DrawingContext dc){
            double w=AdornedElement.RenderSize.Width,h=AdornedElement.RenderSize.Height;if(w<2||h<2)return;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            var colors=light?Day:Night;
            for(int i=0;i<Count(w,h);i++){var f=flakes[i];double size=f.Size*(profile==2?1:.86);dc.DrawEllipse(colors[i%4],null,new Point(f.X*w,f.Y*h),size,size);}
            if(bankAlpha>.001){
                dc.PushOpacity(bankAlpha);
                dc.DrawGeometry(light?BankDay:BankNight,null,BankGeometry(w,h));
                dc.Pop();
            }
            dc.Pop();
        }
    }
}
