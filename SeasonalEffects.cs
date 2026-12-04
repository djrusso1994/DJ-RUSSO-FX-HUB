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
    private double snowIntensity=65;
    private ParticleSlider? christmasSlider;
    private TextBlock? christmasHeading,christmasValue,christmasLabel,christmasStatus;
    private DispatcherTimer? seasonalCheck,seasonalFrames,seasonalSave;
    private bool seasonalEnding;
    private readonly Dictionary<Window,ChristmasSnow> seasonalLayers=new();
    private readonly List<Window> seasonalRemove=new();
    private string SeasonalPrefs=>System.IO.Path.Combine(System.IO.Path.GetDirectoryName(PrefPath)!,"seasonal-effects.txt");
    internal static bool IsChristmasSeason(DateTime localDate)=>localDate.Month==12||(localDate.Month==1&&localDate.Day<=8);
    private enum Season {None,Christmas,NewYear,Valentine,Easter,Summer,Halloween}
    private static DateTime EasterSunday(int year){
        // Gregorian computus (Meeus/Jones/Butcher).
        int a=year%19,b=year/100,c=year%100,d=b/4,e=b%4,f=(b+8)/25,g=(b-f+1)/3;
        int h=(19*a+b-d-g+15)%30,i=c/4,k=c%4,l=(32+2*e+2*i-h-k)%7,m=(a+11*h+22*l)/451;
        int n=h+l-7*m+114;return new DateTime(year,n/31,n%31+1);
    }
    private static Season SeasonFor(DateTime date){
        date=date.Date;
        if((date.Month==12&&date.Day==31)||(date.Month==1&&date.Day==1))return Season.NewYear;
        if(IsChristmasSeason(date))return Season.Christmas;
        if((date.Month==10&&date.Day>=27)||(date.Month==11&&date.Day<=2))return Season.Halloween;
        if(date.Month==2&&date.Day>=13&&date.Day<=15)return Season.Valentine;
        if(date.Month==3||date.Month==4){
            var easter=EasterSunday(date.Year);if(date>=easter.AddDays(-3)&&date<=easter.AddDays(1))return Season.Easter;
        }
        if(date.Month==8&&date.Day>=15)return Season.Summer;
        return Season.None;
    }
    private Season currentSeason;
#if HUB_SEASONAL_PREVIEW
    // Session only: never write the simulated event to preferences.
    private Season? previewSeason;
#endif
    private Season EffectiveSeason(){
#if HUB_SEASONAL_PREVIEW
        if(previewSeason.HasValue)return previewSeason.Value;
#endif
        return SeasonFor(DateTime.Now);
    }
#if HUB_SEASONAL_PREVIEW
    internal FrameworkElement CreateSeasonalDeveloperPreview(){
        var body=new StackPanel();
        var heading=ExtraText(T2("Seasonal effects · TEST preview","Effetti stagionali · anteprima TEST","Efectos estacionales · vista TEST","Effets saisonniers · aperçu TEST","Saisonale Effekte · TEST-Vorschau"),true);
        body.Children.Add(heading);
        body.Children.Add(ExtraText(T2("Choose an event to preview across the HUB. The preview stays active until you select the real calendar or restart. Eco pauses animation; use Balanced or Ultra and intensity above 0%.","Scegli una festività da provare in tutto l'HUB. L'anteprima resta attiva fino al ritorno al calendario reale o al riavvio. Eco sospende le animazioni: usa Bilanciato o Ultra e intensità superiore a 0%.","Elige un evento para probarlo en todo el HUB. La vista previa permanece hasta volver al calendario real o reiniciar. Eco pausa las animaciones: usa Equilibrado o Ultra y una intensidad superior al 0 %.","Choisissez un événement à tester dans tout le HUB. L’aperçu reste actif jusqu’au calendrier réel ou au redémarrage. Éco suspend les animations : utilisez Équilibré ou Ultra et une intensité supérieure à 0 %.","Ereignis für den gesamten HUB wählen. Vorschau bleibt bis zur Rückkehr zum echten Kalender oder Neustart aktiv. Eco pausiert Animationen: Ausgewogen oder Ultra und Intensität über 0 % nutzen.")));
        Season?[] choices={null,Season.None,Season.Christmas,Season.NewYear,Season.Valentine,Season.Easter,Season.Summer,Season.Halloween};
        string[] labels={
            T2("Real system calendar","Calendario reale del sistema","Calendario real del sistema","Calendrier système réel","Echter Systemkalender"),
            T2("Normal appearance","Grafica normale","Aspecto normal","Apparence normale","Normales Design"),
            T2("Christmas Edition","Edizione natalizia","Edición navideña","Édition de Noël","Weihnachtsedition"),
            T2("New Year Edition","Edizione Capodanno","Edición Año Nuevo","Édition Nouvel An","Neujahrsedition"),
            T2("Valentine Edition","Edizione San Valentino","Edición San Valentín","Édition Saint-Valentin","Valentinstag-Edition"),
            T2("Easter Edition","Edizione Pasqua","Edición de Pascua","Édition de Pâques","Osteredition"),
            T2("Summer Edition","Edizione estiva","Edición de verano","Édition estivale","Sommeredition"),
            T2("Halloween Edition","Edizione Halloween","Edición Halloween","Édition Halloween","Halloween-Edition")
        };
        var selector=new ComboBox{ItemsSource=labels,SelectedIndex=Array.IndexOf(choices,previewSeason),FontFamily=FontFamily,MinHeight=38,Margin=new Thickness(0,5,0,6),HorizontalAlignment=HorizontalAlignment.Stretch};
        if(TryFindResource(typeof(ComboBox)) is Style comboStyle)selector.Style=comboStyle;
        System.Windows.Automation.AutomationProperties.SetName(selector,heading.Text);
        LiquidHover.SetEnabled(selector,true);
        body.Children.Add(selector);
        selector.SelectionChanged+=(_,_)=>{
            int index=selector.SelectedIndex;if(index<0||index>=choices.Length)return;
            previewSeason=choices[index];
            RefreshSeasonalLabels();SyncSeasonalWindows();
        };
        return ExtraCard(body);
    }
#endif
    private static bool IsWinter(Season s)=>s==Season.Christmas||s==Season.NewYear;
    private void ReadSeasonalPrefs(){
        try{
            var fields=File.ReadAllText(SeasonalPrefs).Split('|');
            if(fields.Length>1&&double.TryParse(fields[1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double value)&&double.IsFinite(value))snowIntensity=Math.Clamp(value,0,100);
        }catch{}
    }
    private void SaveSeasonalPrefs(){
        try{Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SeasonalPrefs)!);
            File.WriteAllText(SeasonalPrefs,"1|"+snowIntensity.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }catch{}
    }
    private FrameworkElement CreateSeasonalSettings(){
        ReadSeasonalPrefs();
        var body=new StackPanel{Margin=new Thickness(0,16,0,0)};
        christmasHeading=new TextBlock{FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)};
        christmasHeading.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
        body.Children.Add(christmasHeading);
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
        void Changed(){snowIntensity=christmasSlider.Value;RefreshSeasonalLabels();SyncSeasonalWindows();seasonalSave.Stop();seasonalSave.Start();}
        christmasSlider.ValueChanged+=(_,_)=>Changed();
        RefreshSeasonalLabels();
        return new Border{Child=body,Padding=new Thickness(10,0,10,10),CornerRadius=new CornerRadius(10)};
    }
    private void RefreshSeasonalLabels(){
        if(christmasHeading==null)return;
        christmasHeading.Text=T2("Seasonal effects","Effetti stagionali","Efectos estacionales","Effets saisonniers","Saisonale Effekte");
        christmasLabel!.Text=T2("Seasonal effects intensity","Intensità effetti stagionali","Intensidad de efectos estacionales","Intensité des effets saisonniers","Intensität saisonaler Effekte");
        christmasValue!.Text=Math.Round(snowIntensity)+"%";
        var season=EffectiveSeason();
        string name=season switch{
            Season.Christmas=>T2("Christmas Edition","Edizione natalizia","Edición navideña","Édition de Noël","Weihnachtsedition"),
            Season.NewYear=>T2("Christmas · New Year","Natale · Capodanno","Navidad · Año Nuevo","Noël · Nouvel An","Weihnachten · Neujahr"),
            Season.Valentine=>T2("Valentine Edition","Edizione San Valentino","Edición San Valentín","Édition Saint-Valentin","Valentinstag-Edition"),
            Season.Easter=>T2("Easter Edition","Edizione Pasqua","Edición de Pascua","Édition de Pâques","Osteredition"),
            Season.Summer=>T2("Summer Edition","Edizione estiva","Edición de verano","Édition estivale","Sommeredition"),
            Season.Halloween=>T2("Halloween Edition","Edizione Halloween","Edición Halloween","Édition Halloween","Halloween-Edition"),
            _=>T2("No seasonal event active","Nessun evento stagionale attivo","Ningún evento estacional activo","Aucun événement saisonnier actif","Kein saisonales Ereignis aktiv")
        };
        christmasStatus!.Text=season==Season.None?name:
            name+(GraphicsProfile==0?T2(" · paused in Eco"," · in pausa in Eco"," · en pausa en Eco"," · en pause en Éco"," · im Eco-Modus pausiert"):
            snowIntensity<=0?T2(" · intensity 0%"," · intensità 0%"," · intensidad 0%"," · intensité 0 %"," · Intensität 0 %"):"");
#if HUB_SEASONAL_PREVIEW
        if(previewSeason.HasValue)christmasStatus.Text=T2("TEST preview · ","Anteprima TEST · ","Vista TEST · ","Aperçu TEST · ","TEST-Vorschau · ")+christmasStatus.Text;
#endif
    }
    private void InitializeSeasonalEffects(){
        // One scheduler for all HUB windows. No timers run for individual flakes.
        seasonalCheck=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
        seasonalFrames=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(50)};
        seasonalCheck.Tick+=(_,_)=>{RefreshSeasonalLabels();SyncSeasonalWindows();};
        seasonalFrames.Tick+=(_,_)=>{
            seasonalRemove.Clear();
            foreach(var pair in seasonalLayers){
                if(!pair.Key.IsVisible||pair.Key.WindowState==WindowState.Minimized||GlassModal.IsBlurred(pair.Key)){
                    seasonalRemove.Add(pair.Key);continue;
                }
                if(seasonalEnding){
                    if(pair.Value.FadeStep())seasonalRemove.Add(pair.Key);
                }else pair.Value.Advance(snowIntensity,GraphicsProfile,LiquidHoverLightTheme,currentSeason);
            }
            foreach(var w in seasonalRemove){seasonalLayers[w].Detach();seasonalLayers.Remove(w);}
            seasonalRemove.Clear();
            if(seasonalLayers.Count==0)seasonalFrames.Stop();
        };
        GraphicsProfileChanged+=()=>{RefreshSeasonalLabels();SyncSeasonalWindows();};
        Loaded+=(_,_)=>{seasonalCheck.Start();SyncSeasonalWindows();};
        IsVisibleChanged+=(_,_)=>SyncSeasonalWindows();
        StateChanged+=(_,_)=>SyncSeasonalWindows();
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
        currentSeason=EffectiveSeason();
        bool active=snowIntensity>0&&GraphicsProfile>0&&currentSeason!=Season.None&&GraphicsActive;
        // Outside an event there is no render timer, and only a low-frequency date check.
        var checkInterval=TimeSpan.FromSeconds(active?1:30);
        if(seasonalCheck!=null&&seasonalCheck.Interval!=checkInterval)seasonalCheck.Interval=checkInterval;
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
            snow.Advance(snowIntensity,GraphicsProfile,LiquidHoverLightTheme,currentSeason);
        }
        var interval=TimeSpan.FromMilliseconds(GraphicsProfile==2&&RenderCapability.Tier>=0x20000?33:50);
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
        private Season mode=Season.None,pendingMode=Season.None;
        private double effectTime;
        private Rect clipBounds;
        private RectangleGeometry? clipGeometry;
        private static readonly Geometry Heart=FrozenGeometry("M0,1 C-5,-3 -4,-6 -1,-6 C1,-6 2,-4 2,-4 C4,-7 8,-6 8,-3 C8,0 5,3 2,5 Z");
        private static readonly Geometry Bat=FrozenGeometry("M-8,-2 Q-4,-5 -2,-1 L-1,-3 L0,-1 L1,-3 L2,-1 Q4,-5 8,-2 Q5,-1 4,3 Q2,1 0,4 Q-2,1 -4,3 Q-5,-1 -8,-2 Z");
        private static readonly Geometry Petal=FrozenGeometry("M0,-5 Q6,-2 2,3 Q0,6 -2,3 Q-5,-1 0,-5 Z");
        private static Geometry FrozenGeometry(string data){var g=Geometry.Parse(data);g.Freeze();return g;}
        private static Brush[] Palette(params Color[] colors)=>colors.Select(c=>{var b=new SolidColorBrush(c);b.Freeze();return (Brush)b;}).ToArray();
        private static readonly Brush[] ValentineColors=Palette(Color.FromArgb(150,255,90,153),Color.FromArgb(125,236,108,222),Color.FromArgb(160,255,170,188));
        private static readonly Brush[] EasterColors=Palette(Color.FromArgb(150,177,244,198),Color.FromArgb(155,215,179,255),Color.FromArgb(150,255,217,141),Color.FromArgb(150,131,222,247));
        private static readonly Brush[] SummerColors=Palette(Color.FromArgb(145,255,201,97),Color.FromArgb(125,99,233,247),Color.FromArgb(100,255,235,174));
        private static readonly Brush[] HalloweenColors=Palette(Color.FromArgb(155,255,145,67),Color.FromArgb(145,172,105,245),Color.FromArgb(125,240,181,96));
        private static readonly Brush[] FireworkColors=Palette(Color.FromArgb(180,255,204,115),Color.FromArgb(165,121,221,255),Color.FromArgb(175,213,150,255));
        private static DrawingImage[] Sprites(Geometry geometry,Brush[] palette)=>palette.Select(brush=>{
            var drawing=new GeometryDrawing(brush,null,geometry);drawing.Freeze();
            var image=new DrawingImage(drawing);image.Freeze();return image;
        }).ToArray();
        private static readonly DrawingImage[] Hearts=Sprites(Heart,ValentineColors),Bats=Sprites(Bat,HalloweenColors),Petals=Sprites(Petal,EasterColors);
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
        public void Advance(double amount,int quality,bool lightTheme,Season season){
            intensity=amount;profile=quality;light=lightTheme;
            pendingMode=season;
            long now=Environment.TickCount64;double dt=Math.Clamp((now-lastFrame)/1000d,0,.1);lastFrame=now;
            double height=Math.Max(100,AdornedElement.RenderSize.Height),width=Math.Max(100,AdornedElement.RenderSize.Width);
            if(mode==Season.None){mode=pendingMode;Opacity=0;}
            if(mode!=pendingMode){
                if(IsWinter(mode)&&IsWinter(pendingMode)){mode=pendingMode;}
                else{
                    Opacity=Math.Max(0,Opacity-dt/.6);
                    if(Opacity>.001)return;
                    mode=pendingMode;effectTime=0;bankCycle=0;bankAlpha=1;
                    Array.Clear(banks,0,banks.Length);bankDirty=true;
                    for(int i=0;i<flakes.Length;i++)flakes[i]=NewFlake(Random.Shared.NextDouble());
                }
            }
            Opacity=Math.Min(1,Opacity+dt/.6);
            effectTime+=dt;
            int count=Count(width,height);
            if(!IsWinter(mode)){
                for(int i=0;i<count;i++){
                    ref var f=ref flakes[i];f.Phase+=dt*.8;
                    double direction=mode==Season.Easter?1:-1;
                    f.Y+=direction*f.Speed*dt/height*.52;
                    f.X+=(Math.Sin(f.Phase)*10+f.Drift*7)*dt/width;
                    if(f.Y>1.025)f=NewFlake(-.025);
                    if(f.Y<-.025)f=NewFlake(1.025);
                    if(f.X<-.025)f.X=1.025;else if(f.X>1.025)f.X=-.025;
                }
                InvalidateVisual();return;
            }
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
                    if(!melting)bankDirty=true;f=NewFlake(-.015);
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
        private int Count(double w,double h)=>IsWinter(mode)?Math.Clamp((int)(Math.Clamp(w*h/6100,28,320)*(profile==2?1:.72)*intensity/100),1,flakes.Length):Math.Clamp((int)(Math.Clamp(w*h/22000,12,100)*(profile==2?1:.72)*intensity/100),1,100);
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
            var bounds=new Rect(0,0,w,h);
            if(clipGeometry==null||clipBounds!=bounds){clipBounds=bounds;clipGeometry=new RectangleGeometry(bounds);clipGeometry.Freeze();}
            dc.PushClip(clipGeometry);
            if(!IsWinter(mode)){
                var palette=mode switch{Season.Valentine=>ValentineColors,Season.Easter=>EasterColors,Season.Halloween=>HalloweenColors,_=>SummerColors};
                for(int i=0;i<Count(w,h);i++){
                    var f=flakes[i];var brush=palette[i%palette.Length];double x=f.X*w,y=f.Y*h;
                    if(i%4==0&&mode!=Season.Summer){
                        var sprites=mode==Season.Valentine?Hearts:mode==Season.Halloween?Bats:Petals;
                        var sprite=sprites[i%sprites.Length];
                        double scale=.6+f.Size*.22,sw=sprite.Width*scale,sh=sprite.Height*scale;
                        dc.DrawImage(sprite,new Rect(x-sw/2,y-sh/2,sw,sh));
                    }else dc.DrawEllipse(brush,null,new Point(x,y),f.Size,f.Size);
                }
                dc.Pop();return;
            }
            var colors=light?Day:Night;
            for(int i=0;i<Count(w,h);i++){var f=flakes[i];double size=f.Size*(profile==2?1:.86);dc.DrawEllipse(colors[i%4],null,new Point(f.X*w,f.Y*h),size,size);}
            if(bankAlpha>.001){
                dc.PushOpacity(bankAlpha);
                dc.DrawGeometry(light?BankDay:BankNight,null,BankGeometry(w,h));
                dc.Pop();
            }
            if(mode==Season.NewYear){
                // Small, slow bursts along the upper edge; keep the winter bank unchanged.
                int bursts=profile==2?3:2;
                for(int b=0;b<bursts;b++){
                    double phase=(effectTime+b*2.7)%7.5;if(phase>2.2)continue;
                    double t=phase/2.2,alpha=Math.Sin(Math.PI*t)*intensity/100;
                    if(alpha<=.005)continue;
                    double cx=w*(.22+b*.27),cy=h*(.12+(b%2)*.1);
                    dc.PushOpacity(alpha);
                    for(int j=0;j<12;j++){
                        double angle=j*Math.PI/6+b;double radius=12+t*35;
                        var point=new Point(cx+Math.Cos(angle)*radius,cy+Math.Sin(angle)*radius+t*t*12);
                        dc.DrawEllipse(FireworkColors[(b+j)%FireworkColors.Length],null,point,1.3,1.3);
                    }
                    dc.Pop();
                }
            }
            dc.Pop();
        }
    }
}
