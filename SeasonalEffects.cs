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
    private double snowIntensity=80;
    private ParticleSlider? christmasSlider;
    private TextBlock? christmasHeading,christmasValue,christmasLabel,christmasStatus;
    private DispatcherTimer? seasonalCheck,seasonalFrames,seasonalSave;
    private bool seasonalEnding,seasonalFirstRenderReady;
    private long lastSeasonalHover,seasonalInteractionUntil;
    internal void NoteSeasonalHover(){
        long now=Environment.TickCount64;
        if(lastSeasonalHover!=0&&now-lastSeasonalHover<150)seasonalInteractionUntil=now+450;
        lastSeasonalHover=now;
    }
    private void UpdateSeasonalCadence(){
        if(seasonalFrames==null)return;
        // Reserve headroom for pointer interaction and package progress. Retain all
        // particles, opacity and time-based motion; only background cadence changes.
        bool busy=OperationBusy||Environment.TickCount64<seasonalInteractionUntil;
        var dpi=VisualTreeHelper.GetDpi(this);
        bool large=ActualWidth*dpi.DpiScaleX*ActualHeight*dpi.DpiScaleY>4_000_000;
        int ms=GraphicsProfile==2&&RenderCapability.Tier>=0x20000?(busy?(large?48:40):33):50;
        var interval=TimeSpan.FromMilliseconds(ms);
        if(seasonalFrames.Interval!=interval){seasonalFrames.Interval=interval;HubPerformanceTrace.Metric("seasonal.interval.ms",ms);}
    }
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
        if(HubPerformanceTrace.Auto)return;
        try{Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SeasonalPrefs)!);
            File.WriteAllText(SeasonalPrefs,"1|"+snowIntensity.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }catch{}
    }
    private FrameworkElement CreateSeasonalSettings(){
        ReadSeasonalPrefs();if(HubPerformanceTrace.Auto)snowIntensity=80;HubPerformanceTrace.Metric("graphics.seasonal",snowIntensity);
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
        InitializeSeasonalCursors();
        // One scheduler for all HUB windows. No timers run for individual flakes.
        seasonalCheck=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
        seasonalFrames=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(50)};
        seasonalCheck.Tick+=(_,_)=>{RefreshSeasonalLabels();SyncSeasonalWindows();};
        seasonalFrames.Tick+=(_,_)=>{
            using var trace=HubPerformanceTrace.Measure("seasonal.tick");
            UpdateSeasonalCadence();seasonalRemove.Clear();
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
        // Resume the home overlay when the modal blur is released instead of waiting for the poll.
        bool syncQueued=false,closed=false;
        void QueueSeasonalSync(Window owner){
            if(closed||syncQueued||!IsLoaded)return;
            bool belongs=ReferenceEquals(owner,this);
            for(var p=owner.Owner;!belongs&&p!=null;p=p.Owner)belongs=ReferenceEquals(p,this);
            if(!belongs)return;
            syncQueued=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                syncQueued=false;if(!closed)SyncSeasonalWindows();
            }));
        }
        GlassModal.OwnerBlurChanged+=QueueSeasonalSync;
        Activated+=(_,_)=>QueueSeasonalSync(this);
        Loaded+=(_,_)=>seasonalCheck.Start();
        ContentRendered+=(_,_)=>{if(seasonalFirstRenderReady)return;seasonalFirstRenderReady=true;Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{if(!closed)SyncSeasonalWindows();}));};
        IsVisibleChanged+=(_,_)=>SyncSeasonalWindows();
        StateChanged+=(_,_)=>SyncSeasonalWindows();
        Closed+=(_,_)=>{closed=true;GlassModal.OwnerBlurChanged-=QueueSeasonalSync;seasonalCheck.Stop();seasonalFrames.Stop();seasonalSave?.Stop();SaveSeasonalPrefs();ClearSeasonalLayers();};
    }
    private void ClearSeasonalLayers(){foreach(var layer in seasonalLayers.Values)layer.Detach();seasonalLayers.Clear();}
    private static AdornerDecorator? FindSeasonalDecorator(DependencyObject root){
        if(root is AdornerDecorator decorator&&decorator.Child is FrameworkElement)return decorator;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var found=FindSeasonalDecorator(VisualTreeHelper.GetChild(root,i));if(found!=null)return found;
        }return null;
    }
    private void SyncSeasonalWindows(){
        using var trace=HubPerformanceTrace.Measure("seasonal.sync");
        if(seasonalFrames==null||!seasonalFirstRenderReady)return;
        currentSeason=EffectiveSeason();
        SyncSeasonalCursor();
        bool active=!HubPerformanceTrace.Skip("seasonal")&&snowIntensity>0&&GraphicsProfile>0&&currentSeason!=Season.None&&GraphicsActive;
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
        UpdateSeasonalCadence();
        if(seasonalLayers.Count>0){if(!seasonalFrames.IsEnabled)seasonalFrames.Start();}else seasonalFrames.Stop();
    }

    private sealed class ChristmasSnow:AnimatedDrawingAdorner
    {
        private readonly AdornerLayer layer;
        private readonly Flake[] flakes=new Flake[320];
        private readonly ContainerVisual winterVisuals=new(){Opacity=0};
        private readonly DrawingVisual[] winterParticles=new DrawingVisual[320];
        private readonly double[] winterRadii=new double[320];
        private readonly Vector[] winterOffsets=new Vector[320];
        private readonly bool[] winterPositionReady=new bool[320];
        private int winterVisible;
        private bool winterPaletteLight;
        private bool winterPaletteReady;
        private bool winterRetained=>!(HubPerformanceTrace.Auto&&(HubPerformanceTrace.Mode=="ui-mouse-snow-legacy"||HubPerformanceTrace.Mode=="ui-mouse-snow-batch"));
        private void HideRetainedWinter(){if(winterVisuals.Opacity!=0)winterVisuals.Opacity=0;}
        private void DrawRetainedWinter(double w,double h,int count){
            using var trace=HubPerformanceTrace.Measure("seasonal.winter.retained");
            var sprites=SnowSprites(light);
            bool paletteChanged=!winterPaletteReady||winterPaletteLight!=light;
            winterPaletteLight=light;winterPaletteReady=true;
            for(int i=0;i<count;i++){
                var f=flakes[i];double radius=f.Size*(profile==2?1:.86)*4/3;
                var visual=winterParticles[i];
                if(visual==null){
                    // Preallocated visual tree: normally created in the constructor.
                    continue;
                }
                if(paletteChanged||winterRadii[i]!=radius){
                    using var dc=visual.RenderOpen();
                    dc.DrawImage(sprites[i%4],new Rect(-radius,-radius,2*radius,2*radius));
                    winterRadii[i]=radius;
                }
                // Avoid issuing retained-visual property updates for subpixel changes.
                var next=new Vector(f.X*w,f.Y*h);var delta=next-winterOffsets[i];
                if(!winterPositionReady[i]||delta.LengthSquared>=.0225){visual.Offset=next;winterOffsets[i]=next;winterPositionReady[i]=true;}
                if(i>=winterVisible)visual.Opacity=1;
            }
            for(int i=count;i<winterVisible;i++)winterParticles[i].Opacity=0;
            winterVisible=count;
            if(winterVisuals.Opacity!=1)winterVisuals.Opacity=1;
        }
        private readonly double[] banks=new double[48];
        private double settleTime,bankCycle,bankAlpha=1;
        private StreamGeometry? bankShape;
        private double shapeWidth,shapeHeight;
        private bool bankDirty=true;
        private long bankGeometryAt;
        private const double CircleK=.5522847498307936;
        private long lastFrame=Environment.TickCount64;
        private double intensity;
        private int profile;
        private bool light;
        private Season mode=Season.None,pendingMode=Season.None;
        private double effectTime;
        private Rect clipBounds;
        private RectangleGeometry? clipGeometry;
        // Frozen vector artwork, no per-particle brushes, effects, bitmaps or controls.
        // Each icon has a fixed 32 DIP canvas and a small baked-in halo.
        private static Brush Tint(Color c,byte a){
            var b=new SolidColorBrush(Color.FromArgb(a,c.R,c.G,c.B));b.Freeze();return b;
        }
        private static Pen Stroke(Color c,byte a,double w){
            var p=new Pen(Tint(c,a),w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};p.Freeze();return p;
        }
        private static Brush[] Palette(params Color[] colors)=>colors.Select(c=>{var b=new SolidColorBrush(c);b.Freeze();return (Brush)b;}).ToArray();
        private static readonly Brush[] ValentineColors=Palette(Color.FromArgb(155,255,90,153),Color.FromArgb(145,236,108,222),Color.FromArgb(160,255,170,188));
        private static readonly Brush[] EasterColors=Palette(Color.FromArgb(155,177,244,198),Color.FromArgb(160,215,179,255),Color.FromArgb(150,255,217,141),Color.FromArgb(155,131,222,247));
        private static readonly Brush[] SummerColors=Palette(Color.FromArgb(165,255,185,69),Color.FromArgb(145,99,233,247),Color.FromArgb(145,255,235,174));
        private static readonly Brush[] HalloweenColors=Palette(Color.FromArgb(175,255,145,67),Color.FromArgb(165,172,105,245),Color.FromArgb(140,240,181,96));
        private static readonly Brush[] FireworkColors=Palette(Color.FromArgb(180,255,204,115),Color.FromArgb(165,121,221,255),Color.FromArgb(175,213,150,255));
        private static readonly Brush[] FireworkTrails=Palette(Color.FromArgb(60,255,204,115),Color.FromArgb(55,121,221,255),Color.FromArgb(60,213,150,255));
        private static DrawingImage Icon(string outline,Color color,string? detail=null,Color? detailColor=null,bool lightTheme=false,bool filled=true){
            var g=Geometry.Parse(outline);g.Freeze();
            var group=new DrawingGroup();
            using(var dc=group.Open()){
                dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,32,32));
                var halo=new RadialGradientBrush{Center=new Point(.5,.5),GradientOrigin=new Point(.5,.5),RadiusX=.5,RadiusY=.5};
                halo.GradientStops.Add(new GradientStop(Color.FromArgb(lightTheme?(byte)18:(byte)38,color.R,color.G,color.B),0));
                halo.GradientStops.Add(new GradientStop(Color.FromArgb(0,color.R,color.G,color.B),1));halo.Freeze();
                dc.DrawEllipse(halo,null,new Point(16,16),16,16);
                dc.DrawGeometry(null,Stroke(color,lightTheme?(byte)20:(byte)43,3.8),g);
                dc.DrawGeometry(filled?Tint(color,lightTheme?(byte)40:(byte)70):null,Stroke(color,lightTheme?(byte)210:(byte)218,1.35),g);
                if(detail!=null){
                    var d=Geometry.Parse(detail);d.Freeze();
                    dc.DrawGeometry(null,Stroke(detailColor??color,lightTheme?(byte)220:(byte)235,1.1),d);
                }
            }
            group.Freeze();var image=new DrawingImage(group);image.Freeze();return image;
        }
        private static DrawingImage[] ValentineSprites(bool light){
            var pink=light?Color.FromRgb(192,45,103):Color.FromRgb(255,111,170);
            var magenta=light?Color.FromRgb(158,55,165):Color.FromRgb(236,120,241);
            var rose=light?Color.FromRgb(199,55,70):Color.FromRgb(255,121,131);
            const string heart="M16,25 C13,22 5,17 5,11 C5,5 12,4 16,10 C20,4 27,5 27,11 C27,17 19,22 16,25 Z";
            return new[]{Icon(heart,pink,"M8,11 Q9,8 12,9",null,light),Icon(heart,magenta,null,null,light,false),
                Icon("M16,22 C12,19 8,15 8,11 C8,7 13,6 16,10 C19,6 24,7 24,11 C24,15 20,19 16,22 Z",rose,"M16,3 V6 M28,14 H30 M2,14 H4",null,light),
                Icon("M16,5 L18,13 L26,16 L18,19 L16,27 L14,19 L6,16 L14,13 Z",pink,null,null,light)};
        }
        private static DrawingImage[] EasterSprites(bool light){
            var lilac=light?Color.FromRgb(133,75,179):Color.FromRgb(211,174,255);
            var mint=light?Color.FromRgb(41,143,110):Color.FromRgb(167,247,202);
            var yellow=light?Color.FromRgb(175,119,23):Color.FromRgb(255,224,145);
            var pink=light?Color.FromRgb(191,83,139):Color.FromRgb(255,181,219);
            const string egg="M16,4 C21,4 26,15 26,21 C26,27 21,29 16,29 C10,29 6,26 6,21 C6,15 11,4 16,4 Z";
            return new[]{Icon(egg,lilac,"M8,16 L12,19 L16,15 L20,19 L24,16 M8,23 Q16,27 24,23",mint,light),
                Icon(egg,mint,"M10,13 Q16,16 22,13 M7,20 L12,22 L16,18 L20,22 L25,20",lilac,light),
                Icon("M16,11 C10,2 5,9 10,15 C0,17 7,26 14,21 C18,31 26,25 22,19 C32,15 26,7 20,12 C22,3 12,3 16,11 Z",pink,"M16,13 A3,3 0 1 1 15.9,13",yellow,light),
                Icon("M7,25 Q3,10 23,5 Q31,20 7,25 Z",yellow,"M8,24 Q17,15 23,8",mint,light),
                Icon("M16,9 C11,1 5,9 11,15 C2,21 10,28 16,21 C23,28 30,21 21,15 C27,7 20,2 16,9 Z",lilac,"M16,12 L16,20 M12,16 H20",yellow,light)};
        }
        private static DrawingImage[] SummerSprites(bool light){
            var gold=light?Color.FromRgb(190,124,10):Color.FromRgb(255,197,73);
            var aqua=light?Color.FromRgb(0,130,155):Color.FromRgb(102,238,255);
            var amber=light?Color.FromRgb(196,101,17):Color.FromRgb(255,156,62);
            const string sun="M16,9 A7,7 0 1 1 15.99,9 Z";
            const string rays="M16,3 V6 M16,26 V29 M3,16 H6 M26,16 H29 M7,7 L10,10 M22,22 L25,25 M7,25 L10,22 M22,10 L25,7";
            return new[]{Icon(sun,gold,rays,gold,light),Icon(sun,amber,rays,gold,light),
                Icon("M16,3 L19,13 L29,16 L19,19 L16,29 L13,19 L3,16 L13,13 Z",gold,null,null,light),
                Icon("M4,13 Q10,6 16,13 T28,13 M4,21 Q10,14 16,21 T28,21",aqua,null,null,light,false),
                Icon("M16,5 L18,13 L26,16 L18,19 L16,27 L14,19 L6,16 L14,13 Z",aqua,null,null,light)};
        }
        private static DrawingImage[] HalloweenSprites(bool light){
            var orange=light?Color.FromRgb(184,75,13):Color.FromRgb(255,150,56);
            var purple=light?Color.FromRgb(116,57,174):Color.FromRgb(192,124,255);
            var amber=light?Color.FromRgb(162,100,15):Color.FromRgb(255,197,86);
            const string bat="M2,9 Q8,7 12,13 L14,9 L16,12 L18,9 L20,13 Q24,7 30,9 Q26,13 26,21 Q22,17 20,23 Q17,20 16,25 Q15,20 12,23 Q10,17 6,21 Q6,13 2,9 Z";
            const string pumpkin="M16,10 C7,4 3,12 3,18 C3,26 10,29 16,26 C23,29 29,26 29,18 C29,12 25,4 16,10 Z";
            return new[]{Icon(bat,purple,"M13,14 L14,15 M18,15 L19,14",amber,light),
                Icon(pumpkin,orange,"M16,10 Q15,6 18,3 M8,16 L11,13 L13,16 Z M19,16 L21,13 L24,16 Z M9,21 L13,23 L16,20 L19,23 L23,21",amber,light),
                Icon("M7,25 V14 C7,4 25,4 25,14 V25 L21,21 L17,26 L13,21 Z",purple,"M12,14 L12,16 M20,14 L20,16 M14,20 Q16,18 18,20",amber,light),
                Icon(bat,orange,null,null,light,false),
                Icon("M16,4 L18,13 L27,16 L18,19 L16,28 L14,19 L5,16 L14,13 Z",amber,null,null,light)};
        }
        private static readonly DrawingImage[] ValentineDark=ValentineSprites(false),ValentineLight=ValentineSprites(true);
        private static readonly DrawingImage[] EasterDark=EasterSprites(false),EasterLight=EasterSprites(true);
        private static readonly DrawingImage[] SummerDark=SummerSprites(false),SummerLight=SummerSprites(true);
        private static readonly DrawingImage[] HalloweenDark=HalloweenSprites(false),HalloweenLight=HalloweenSprites(true);
        private DrawingImage[] EventSprites()=>mode switch{
            Season.Valentine=>light?ValentineLight:ValentineDark,
            Season.Easter=>light?EasterLight:EasterDark,
            Season.Summer=>light?SummerLight:SummerDark,
            _=>light?HalloweenLight:HalloweenDark
        };
        private static bool IsSymbol(int i)=>i%3!=2;
        private static int SymbolIndex(int i)=>i-i/3;
        private void SeedEvent(){
            // Scatter across the whole surface on the first frame; avoid long waits for
            // particles to drift into view. Keep the approved winter RNG untouched.
            for(int i=0;i<flakes.Length;i++){
                double x=(.5+i*.61803398875)%1,y=(.5+i*.41421356237)%1;
                var p=NewFlake(.06+y*.88);
                p.X=.04+x*.92;flakes[i]=p;
            }
        }
        private struct Flake{public double X,Y,Speed,Size,Phase,Drift;}
        private static readonly Brush[] Night=MakeBrushes(false),Day=MakeBrushes(true);
        private static ImageSource[]? snowNightSprites,snowDaySprites;
        private static ImageSource[] SnowSprites(bool light){
            var cached=light?snowDaySprites:snowNightSprites;if(cached!=null)return cached;
            var brushes=light?Day:Night;
            var sprites=new ImageSource[brushes.Length];
            // Bake the same translucent antialiased circle into a tiny frozen texture.
            // No per-flake gradient, geometry or bitmap allocation in the frame loop.
            for(int i=0;i<brushes.Length;i++){
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen())dc.DrawEllipse(brushes[i],null,new Point(16,16),12,12);
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(32,32,96,96,PixelFormats.Pbgra32);
                bitmap.Render(visual);bitmap.Freeze();sprites[i]=bitmap;
            }
            if(light)snowDaySprites=sprites;else snowNightSprites=sprites;return sprites;
        }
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
            if(winterRetained){
                AddBehind(winterVisuals);
                for(int i=0;i<winterParticles.Length;i++){
                    var particle=new DrawingVisual{Opacity=0};
                    winterParticles[i]=particle;winterVisuals.Children.Add(particle);
                }
            }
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
            if(mode==Season.None){mode=pendingMode;Opacity=0;if(!IsWinter(mode)){SeedEvent();Opacity=.32;}}
            if(mode!=pendingMode){
                if(IsWinter(mode)&&IsWinter(pendingMode)){mode=pendingMode;}
                else{
                    Opacity=Math.Max(0,Opacity-dt/.6);
                    if(Opacity>.001)return;
                    mode=pendingMode;effectTime=0;bankCycle=0;bankAlpha=1;
                    Array.Clear(banks,0,banks.Length);bankDirty=true;bankShape=null;
                    if(IsWinter(mode))for(int i=0;i<flakes.Length;i++)flakes[i]=NewFlake(Random.Shared.NextDouble());
                    else{SeedEvent();Opacity=.22;}
                }
            }
            if(Opacity<1)Opacity=Math.Min(1,Opacity+dt/(IsWinter(mode)?.6:.42));
            effectTime+=dt;
            int count=Count(width,height);
            if(!IsWinter(mode)){
                double padX=24/width,padY=24/height;
                for(int i=0;i<count;i++){
                    ref var f=ref flakes[i];
                    f.Phase+=dt*(mode==Season.Halloween?1.7:mode==Season.Summer?1.05:.75);
                    double sway=Math.Sin(f.Phase);
                    switch(mode){
                        case Season.Easter:
                            f.Y+=f.Speed*dt/height*.42;
                            f.X+=(sway*13+f.Drift*5)*dt/width;break;
                        case Season.Summer:
                            f.Y-=f.Speed*dt/height*.69;
                            f.X+=(sway*5+f.Drift*11)*dt/width;break;
                        case Season.Halloween:
                            if(IsSymbol(i)&&(SymbolIndex(i)%5==0||SymbolIndex(i)%5==3)){
                                f.X+=(f.Drift<0?-1:1)*(18+f.Speed*.40)*dt/width;
                                f.Y+=sway*17*dt/height;
                            }else{
                                f.Y-=f.Speed*dt/height*.36;
                                f.X+=(sway*12+f.Drift*7)*dt/width;
                            }break;
                        default:
                            f.Y-=f.Speed*dt/height*.39;
                            f.X+=(sway*9+f.Drift*4)*dt/width;break;
                    }
                    if(f.Y>1+padY)f=NewFlake(-padY);
                    if(f.Y<-padY)f=NewFlake(1+padY);
                    if(f.X<-padX)f.X=1+padX;else if(f.X>1+padX)f.X=-padX;
                }
                Redraw();return;
            }
            double cap=BankCap(height);
            // Build for 42 seconds, hold for 12, then dissolve over 14 seconds.
            // Reset the bank only when it is completely transparent.
            bankCycle+=dt;
            if(bankCycle>=68){
                bankCycle=0;Array.Clear(banks,0,banks.Length);bankDirty=true;bankShape=null;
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
            Redraw();
        }
        private int Count(double w,double h)=>IsWinter(mode)?Math.Clamp((int)(Math.Clamp(w*h/6100,28,320)*(profile==2?1:.72)*intensity/100),1,flakes.Length):Math.Clamp((int)(Math.Clamp(w*h/21500,20,78)*(profile==2?1:.82)*intensity/100),1,78);
        private double BankCap(double height)=>Math.Min(profile==2?12:9,height*.016)*Math.Sqrt(intensity/100);
        private double BankLimit(int index,double cap){
            double x=index/(double)(banks.Length-1);
            double corner=Math.Max(0,1-Math.Min(x,1-x)*9);
            return cap*(.55+.45*corner+.08*Math.Sin(x*32));
        }
        private StreamGeometry BankGeometry(double w,double h){
            long now=Environment.TickCount64;
            if(bankShape!=null&&shapeWidth==w&&shapeHeight==h&&(!bankDirty||now-bankGeometryAt<250))return bankShape;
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
            geometry.Freeze();bankShape=geometry;bankDirty=false;bankGeometryAt=now;shapeWidth=w;shapeHeight=h;return geometry;
        }
        // Four vector batches rather than hundreds of individually textured quads.
        // Overlapping flakes are rendered individually to preserve alpha blending
        // and original draw order. Only non-overlapping flakes enter the batches.
        private readonly bool[] overlaps=new bool[320];
        private readonly Rect[] winterBounds=new Rect[320];
        private readonly Dictionary<long,List<int>> winterCells=new();
        private readonly Stack<List<int>> cellPool=new();
        private void DrawWinterBatched(DrawingContext dc,double w,double h,int count){
            using var trace=HubPerformanceTrace.Measure("seasonal.winter.batch");
            var colors=light?Day:Night;
            Array.Clear(overlaps,0,count);
            foreach(var list in winterCells.Values){list.Clear();cellPool.Push(list);}winterCells.Clear();
            int collisions=0;
            // Each flake is under 6 DIP wide; use 8 DIP cells and adjacent cells
            // to find every overlap, including the antialiasing margin.
            for(int i=0;i<count;i++){
                var f=flakes[i];double radius=f.Size*(profile==2?1:.86);
                var rect=new Rect(f.X*w-radius-1,f.Y*h-radius-1,2*radius+2,2*radius+2);
                winterBounds[i]=rect;
                int cx=(int)Math.Floor((f.X*w)/8),cy=(int)Math.Floor((f.Y*h)/8);
                for(int yy=cy-1;yy<=cy+1;yy++)for(int xx=cx-1;xx<=cx+1;xx++){
                    long key=((long)xx<<32)|(uint)yy;
                    if(!winterCells.TryGetValue(key,out var neighbors))continue;
                    foreach(int j in neighbors)if(rect.IntersectsWith(winterBounds[j])){overlaps[i]=overlaps[j]=true;}
                }
                long center=((long)cx<<32)|(uint)cy;
                if(!winterCells.TryGetValue(center,out var items)){items=cellPool.Count>0?cellPool.Pop():new List<int>(4);winterCells.Add(center,items);}
                items.Add(i);
            }
            for(int c=0;c<4;c++){
                var geometry=new StreamGeometry{FillRule=FillRule.Nonzero};
                bool any=false;
                using(var ctx=geometry.Open()){
                    for(int i=c;i<count;i+=4){
                        if(overlaps[i])continue;
                        var f=flakes[i];double x=f.X*w,y=f.Y*h,r=f.Size*(profile==2?1:.86),k=r*CircleK;
                        ctx.BeginFigure(new Point(x+r,y),true,true);
                        ctx.BezierTo(new Point(x+r,y+k),new Point(x+k,y+r),new Point(x,y+r),true,false);
                        ctx.BezierTo(new Point(x-k,y+r),new Point(x-r,y+k),new Point(x-r,y),true,false);
                        ctx.BezierTo(new Point(x-r,y-k),new Point(x-k,y-r),new Point(x,y-r),true,false);
                        ctx.BezierTo(new Point(x+k,y-r),new Point(x+r,y-k),new Point(x+r,y),true,false);
                        any=true;
                    }
                }
                if(any){geometry.Freeze();dc.DrawGeometry(colors[c],null,geometry);}
            }
            var sprites=SnowSprites(light);
            for(int i=0;i<count;i++)if(overlaps[i]){
                var f=flakes[i];double size=f.Size*(profile==2?1:.86)*4/3;
                dc.DrawImage(sprites[i%4],new Rect(f.X*w-size,f.Y*h-size,size*2,size*2));collisions++;
            }
            HubPerformanceTrace.Metric("seasonal.winter.individual",collisions);
            HubPerformanceTrace.Metric("seasonal.winter.batched",count-collisions);
        }
        protected override void DrawFrame(DrawingContext dc){
            double w=AdornedElement.RenderSize.Width,h=AdornedElement.RenderSize.Height;if(w<2||h<2)return;
            var bounds=new Rect(0,0,w,h);
            if(clipGeometry==null||clipBounds!=bounds){clipBounds=bounds;clipGeometry=new RectangleGeometry(bounds);clipGeometry.Freeze();}
            dc.PushClip(clipGeometry);
            if(!IsWinter(mode)){
                HideRetainedWinter();
                var palette=mode switch{Season.Valentine=>ValentineColors,Season.Easter=>EasterColors,Season.Halloween=>HalloweenColors,_=>SummerColors};
                var sprites=EventSprites();
                int count=Count(w,h);
                // Prominent themed icons, not just colored dots. Density remains bounded;
                // intensity also controls opacity, including at the lowest settings.
                double amount=.78*Math.Sqrt(intensity/100);
                double windowScale=Math.Clamp(Math.Min(w,h)/420,.72,1.12);
                dc.PushOpacity(amount);
                for(int i=0;i<count;i++){
                    var f=flakes[i];var brush=palette[i%palette.Length];double x=f.X*w,y=f.Y*h;
                    if(IsSymbol(i)){
                        int index=SymbolIndex(i)%sprites.Length;
                        var sprite=sprites[index];
                        double size=(22+f.Size*6)*windowScale*(profile==2?1:.94);
                        double wave=Math.Sin(f.Phase);
                        double sx=mode==Season.Halloween&&(index==0||index==3)?1+wave*.12:1;
                        double sy=mode==Season.Halloween&&(index==0||index==3)?1-wave*.19:1;
                        if(mode==Season.Summer)size*=1+wave*.09;
                        if(mode==Season.Valentine)size*=1+wave*.05;
                        double sw=size*sx,sh=size*sy;
                        dc.DrawImage(sprite,new Rect(x-sw/2,y-sh/2,sw,sh));
                    }else{
                        double radius=(1.1+f.Size*.48)*windowScale;
                        dc.DrawEllipse(brush,null,new Point(x,y),radius,radius);
                    }
                }
                dc.Pop();
                dc.Pop();return;
            }
            int winterCount=Count(w,h);
            if(HubPerformanceTrace.Mode=="ui-mouse-snow-legacy"&&HubPerformanceTrace.Auto){
                var spritesWinter=SnowSprites(light);
                for(int i=0;i<winterCount;i++){var f=flakes[i];double size=f.Size*(profile==2?1:.86)*4/3;dc.DrawImage(spritesWinter[i%4],new Rect(f.X*w-size,f.Y*h-size,size*2,size*2));}
            }else if(HubPerformanceTrace.Auto&&HubPerformanceTrace.Mode=="ui-mouse-snow-batch")DrawWinterBatched(dc,w,h,winterCount);
            else DrawRetainedWinter(w,h,winterCount);
            if(bankAlpha>.001){
                if(bankAlpha<.999)dc.PushOpacity(bankAlpha);
                dc.DrawGeometry(light?BankDay:BankNight,null,BankGeometry(w,h));
                if(bankAlpha<.999)dc.Pop();
            }
            if(mode==Season.NewYear){
                // Small, slow bursts along the upper edge; keep the winter bank unchanged.
                int bursts=profile==2?3:2;
                double scale=Math.Clamp(Math.Min(w,h)/450,.65,1.1);
                for(int b=0;b<bursts;b++){
                    double phase=(effectTime+.38+b*1.9)%5.7;if(phase>2.6)continue;
                    double t=phase/2.6,alpha=.78*Math.Sin(Math.PI*Math.Sqrt(t))*Math.Sqrt(intensity/100);
                    if(alpha<=.005)continue;
                    double cx=w*(.22+b*.27),cy=h*(.14+(b%2)*.14);
                    dc.PushOpacity(alpha);
                    int rays=profile==2?18:14;
                    for(int j=0;j<rays;j++){
                        double angle=j*2*Math.PI/rays+b;
                        double radius=(10+Math.Sqrt(t)*(b%2==0?62:46))*scale;
                        double dx=Math.Cos(angle),dy=Math.Sin(angle);
                        var point=new Point(cx+dx*radius,cy+dy*radius+t*t*16*scale);
                        int color=(b+j/6)%FireworkColors.Length;
                        double size=(1.9-.6*t)*scale;
                        dc.DrawEllipse(FireworkTrails[color],null,new Point(point.X-dx*5*scale,point.Y-dy*5*scale),size*1.7,size*1.7);
                        dc.DrawEllipse(FireworkColors[color],null,point,size,size);
                    }
                    dc.Pop();
                }
            }
            dc.Pop();
        }
    }
}
