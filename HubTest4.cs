using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Media.Animation;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Documents;
using System.Windows.Threading;

namespace DJRussoFXHub;
public sealed class RoundedProductBorder:Border{
    private Color glowColor;
    private bool glowPensReady,glowActive;
    private readonly Pen?[] glowPens=new Pen?[4];
    protected override void OnRender(DrawingContext dc){
        if(ActualWidth>2&&ActualHeight>2){
            var color=(BorderBrush as SolidColorBrush)?.Color??Color.FromRgb(125,239,255);
            bool active=IsMouseOver||BorderThickness.Left>2;
            var hub=Application.Current.MainWindow as MainWindow;
            int layers=hub?.GraphicsProfile==0?0:active?3:1;
            if(layers>0&&(!glowPensReady||glowColor!=color||glowActive!=active)){
                glowColor=color;glowActive=active;glowPensReady=true;
                var brush=new SolidColorBrush(color){Opacity=active ? .026 : .015};brush.Freeze();
                for(int i=1;i<=3;i++){var pen=new Pen(brush,i*1.5);pen.Freeze();glowPens[i]=pen;}
            }
            for(int i=layers;i>=1;i--)dc.DrawRoundedRectangle(null,glowPens[i],new Rect(1,1,ActualWidth-2,ActualHeight-2),CornerRadius.TopLeft,CornerRadius.TopLeft);
        }
        base.OnRender(dc);
    }
    public RoundedProductBorder(){MouseEnter+=(_,_)=>InvalidateVisual();MouseLeave+=(_,_)=>InvalidateVisual();}

}
public sealed class ParticleSlider:Slider{
    public ParticleSlider(){PreviewMouseMove+=(_,e)=>{if(e.LeftButton==MouseButtonState.Pressed && IsMouseCaptureWithin)ClickParticles.Hover(this);};}
}
public partial class MainWindow{
    private double glassIntensity=100;
    internal int GraphicsProfile {get;private set;}=2;
    private event Action? GraphicsProfileChanged;
    internal bool GraphicsActive=>IsVisible&&WindowState!=WindowState.Minimized;
    private bool graphicsIdle;
    internal bool GraphicsMotionActive=>GraphicsActive&&!graphicsIdle;
    private void InitializeAdaptiveGraphics(){
        long last=Environment.TickCount64;
        var idleTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(2)};
        void SetIdle(bool value){if(graphicsIdle==value)return;graphicsIdle=value;GraphicsProfileChanged?.Invoke();}
        void Activity(){last=Environment.TickCount64;SetIdle(false);}
        PreviewMouseMove+=(_,_)=>{Activity();NoteSeasonalHover();};PreviewMouseDown+=(_,_)=>Activity();PreviewKeyDown+=(_,_)=>Activity();
        idleTimer.Tick+=(_,_)=>SetIdle(!HubPerformanceTrace.UiScenario&&Environment.TickCount64-last>=15000);
        void Sync(){if(GraphicsActive){Activity();idleTimer.Start();}else{idleTimer.Stop();SetIdle(true);}}
        IsVisibleChanged+=(_,_)=>Sync();StateChanged+=(_,_)=>Sync();Closed+=(_,_)=>idleTimer.Stop();Sync();
    }
    internal double LiquidHoverIntensity=>GraphicsActive&&!HubPerformanceTrace.Skip("reflection")?Math.Clamp(glassIntensity/100*(GraphicsProfile==0?0:GraphicsProfile==2?1.35:1),0,1):0;
    private ComboBox? graphicsProfileBox;
    private TextBlock? graphicsProfileLabel;
    private string GraphicsProfilePath=>Path.Combine(Path.GetDirectoryName(PrefPath)!,"graphics-profile.txt");
    private void AnimateProductResults(){if(!GraphicsActive||GraphicsProfile==0)return;PluginList.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.78,1,TimeSpan.FromMilliseconds(300)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});}
    internal bool LiquidHoverLightTheme=>theme=="light";
    private ParticleSlider? particleSlider;
    private TextBlock? particleLabel,particleValue;
    private string VisualPrefs=>Path.Combine(Path.GetDirectoryName(PrefPath)!,"visual-prefs.txt");
    private ParticleSlider? glassSlider;
    private TextBlock? glassLabel,glassValue,appearanceHeading,behaviorHeading,closeBehaviorLabel;
    private Button? glassReset;
    private string GlassPath=>Path.Combine(Path.GetDirectoryName(PrefPath)!,"glass-settings.txt");
    private void InitializeTest4(){
        try{if(int.TryParse(File.ReadAllText(GraphicsProfilePath),out int profile))GraphicsProfile=Math.Clamp(profile,0,2);}catch{}
        try{if(double.TryParse(File.ReadAllText(GlassPath),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var g)&&double.IsFinite(g))glassIntensity=Math.Clamp(g,0,100);}catch{}
        FontFamily=(FontFamily)System.Windows.Application.Current.FindResource("HubUiFont");
        try{
            var p=File.ReadAllLines(VisualPrefs);
            if(p.Length>=6){
                var ci=System.Globalization.CultureInfo.InvariantCulture;
                double Parse(int i)=>double.Parse(p[i],ci);
                ClickParticles.Intensity=Math.Clamp(Parse(0),0,100);
                var r=new Rect(Parse(1),Parse(2),Parse(3),Parse(4));
                if(r.Width>=MinWidth && r.Height>=MinHeight && SystemParameters.VirtualScreenWidth>=r.Width && SystemParameters.VirtualScreenHeight>=r.Height && r.IntersectsWith(new Rect(SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenTop,SystemParameters.VirtualScreenWidth,SystemParameters.VirtualScreenHeight))){
                    WindowStartupLocation=WindowStartupLocation.Manual;Left=r.Left;Top=r.Top;Width=r.Width;Height=r.Height;
                }
                if(plugins.Exists(x=>x.id==p[5])&&selectedProductId!=p[5]){selectedProductId=p[5];foreach(var card in catalogCards)card.IsSelected=card.Id==selectedProductId;UpdateSelectedProductPanel();}
            }
        }catch{}
        try{var pending=Path.Combine(Path.GetDirectoryName(PrefPath)!,"optimizer-particles.txt");if(double.TryParse(File.ReadAllText(pending),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var amount)&&double.IsFinite(amount))ClickParticles.Intensity=Math.Clamp(amount,0,100);}catch{}
        if(HubPerformanceTrace.Auto){GraphicsProfile=HubPerformanceTrace.Mode is "eco" or "ui-eco" or "ui-install-eco" or "ui-mouse-eco"?0:HubPerformanceTrace.Mode=="ui-balanced"?1:2;glassIntensity=100;ClickParticles.Intensity=HubPerformanceTrace.Skip("particles")?0:20;}
        HubPerformanceTrace.Metric("graphics.profile",GraphicsProfile);HubPerformanceTrace.Metric("graphics.glass",glassIntensity);HubPerformanceTrace.Metric("graphics.particles",ClickParticles.Intensity);
        void SaveVisual(){
            if(HubPerformanceTrace.Auto)return;
            try{
                var r=RestoreBounds;if(r.IsEmpty)return;
                var ci=System.Globalization.CultureInfo.InvariantCulture;
                File.WriteAllLines(VisualPrefs,new[]{ClickParticles.Intensity.ToString(ci),r.Left.ToString(ci),r.Top.ToString(ci),r.Width.ToString(ci),r.Height.ToString(ci),selectedProductId});
                File.Delete(Path.Combine(Path.GetDirectoryName(PrefPath)!,"optimizer-particles.txt"));
            }catch{}
        }
        Closed+=(_,_)=>SaveVisual();
        void Adapt(){DetailColumn.Width=new GridLength(ActualWidth<1150?250:310);}
        SizeChanged+=(_,_)=>Adapt();Loaded+=(_,_)=>Adapt();
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ToolTip),System.Windows.Controls.ToolTip.OpenedEvent,new RoutedEventHandler((sender,_)=>{
            if(sender is not ToolTip tip || Application.Current.MainWindow is not MainWindow hub)return;
            tip.FontFamily=hub.FontFamily;tip.FontWeight=FontWeights.Normal;tip.FontSize=14;
            tip.Background=hub.OpaquePanelBrush();tip.Foreground=(Brush)hub.FindResource("FgBrush");tip.BorderBrush=(Brush)hub.FindResource("AccentBrush");tip.BorderThickness=new Thickness(1);tip.Padding=new Thickness(10,6,10,6);
            if(tip.Content is string s && s=="Music volume")tip.Content=hub.T2("Music volume","Volume musica","Volumen de música","Volume de la musique","Musiklautstärke");
            var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(12));frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));frame.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));frame.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Control.BorderThicknessProperty));frame.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));frame.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            tip.Template=new ControlTemplate(typeof(ToolTip)){VisualTree=frame};
            tip.BeginAnimation(UIElement.OpacityProperty,null);
            if(hub.GraphicsMotionActive&&hub.GraphicsProfile!=0)tip.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(240)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        }),true);
        if(SettingsPanel.Child is StackPanel settings){
            TextBlock Heading()=>new TextBlock{FontFamily=FontFamily,FontWeight=FontWeights.SemiBold,FontSize=16,Margin=new Thickness(0,10,0,7)};
            appearanceHeading=Heading();appearanceHeading.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
            behaviorHeading=Heading();behaviorHeading.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
            settings.Children.Insert(1,appearanceHeading);
            var row=new StackPanel{Margin=new Thickness(0,14,0,0)};
            var labels=new DockPanel();glassValue=new TextBlock{FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Right};glassValue.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");DockPanel.SetDock(glassValue,Dock.Right);labels.Children.Add(glassValue);
            glassLabel=new TextBlock{FontWeight=FontWeights.SemiBold};labels.Children.Add(glassLabel);row.Children.Add(labels);
            glassSlider=new ParticleSlider{Minimum=0,Maximum=100,Value=glassIntensity,HorizontalAlignment=HorizontalAlignment.Stretch,Style=(Style)FindResource("NeonSliderStyle")};
            var glassDebounce=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(120)};
            glassDebounce.Tick+=(_,_)=>{glassDebounce.Stop();ApplyGlass();};
            Closed+=(_,_)=>glassDebounce.Stop();
            glassSlider.ValueChanged+=(_,_)=>{glassIntensity=glassSlider.Value;UpdateGlassValue();glassDebounce.Stop();glassDebounce.Start();};
            glassSlider.PreviewMouseLeftButtonUp+=(_,_)=>SaveGlass();glassSlider.LostMouseCapture+=(_,_)=>SaveGlass();glassSlider.LostKeyboardFocus+=(_,_)=>SaveGlass();
            row.Children.Add(glassSlider);
            graphicsProfileLabel=new TextBlock{FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,14,0,5)};row.Children.Add(graphicsProfileLabel);
            graphicsProfileBox=new ComboBox{FontFamily=FontFamily,FontSize=14,MinHeight=34};
            graphicsProfileBox.Items.Add(new ComboBoxItem{ContentTemplate=(DataTemplate)FindResource("GraphicsEcoTemplate")});
            graphicsProfileBox.Items.Add(new ComboBoxItem{ContentTemplate=(DataTemplate)FindResource("GraphicsBalancedTemplate")});
            graphicsProfileBox.Items.Add(new ComboBoxItem{ContentTemplate=(DataTemplate)FindResource("GraphicsUltraTemplate")});
            graphicsProfileBox.SelectedIndex=GraphicsProfile;
            graphicsProfileBox.SelectionChanged+=(_,_)=>{if(graphicsProfileBox.SelectedIndex<0)return;GraphicsProfile=graphicsProfileBox.SelectedIndex;GraphicsProfileChanged?.Invoke();HubPerformanceTrace.Metric("graphics.profile",GraphicsProfile);if(HubPerformanceTrace.Auto)return;try{Directory.CreateDirectory(Path.GetDirectoryName(GraphicsProfilePath)!);File.WriteAllText(GraphicsProfilePath,GraphicsProfile.ToString());}catch{}};
            var profileRow=new DockPanel{LastChildFill=true};
            var profileHelp=CreateGraphicsProfileHelp();DockPanel.SetDock(profileHelp,Dock.Right);profileRow.Children.Add(profileHelp);profileRow.Children.Add(graphicsProfileBox);row.Children.Add(profileRow);
            graphicsProfileBox.SelectionChanged+=(_,_)=>RefreshGraphicsProfileHelp();
            glassReset=Test2Button("Reset");glassReset.MinWidth=145;glassReset.HorizontalAlignment=HorizontalAlignment.Left;glassReset.Click+=(_,_)=>{glassSlider.Value=100;if(particleSlider!=null)particleSlider.Value=20;if(graphicsProfileBox!=null)graphicsProfileBox.SelectedIndex=2;if(christmasSlider!=null)christmasSlider.Value=80;SaveGlass();SaveVisual();};
            var particleLabels=new DockPanel{Margin=new Thickness(0,12,0,0)};
            particleValue=new TextBlock{FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Right,Text=Math.Round(ClickParticles.Intensity)+"%"};particleValue.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");DockPanel.SetDock(particleValue,Dock.Right);particleLabels.Children.Add(particleValue);
            particleLabel=new TextBlock{FontWeight=FontWeights.SemiBold};particleLabels.Children.Add(particleLabel);row.Children.Add(particleLabels);
            particleSlider=new ParticleSlider{Minimum=0,Maximum=100,Value=ClickParticles.Intensity,HorizontalAlignment=HorizontalAlignment.Stretch,Style=(Style)FindResource("NeonSliderStyle")};row.Children.Add(particleSlider);
            glassReset.Margin=new Thickness(0,12,0,0);row.Children.Add(glassReset);
            row.Children.Add(CreateSeasonalSettings());
            particleSlider.ValueChanged+=(_,_)=>{ClickParticles.Intensity=particleSlider.Value;particleValue.Text=Math.Round(particleSlider.Value)+"%";};
            particleSlider.LostMouseCapture+=(_,_)=>SaveVisual();particleSlider.LostKeyboardFocus+=(_,_)=>SaveVisual();
            int musicIndex=settings.Children.IndexOf(StartupMusicCheck);
            settings.Children.Insert(musicIndex,row);settings.Children.Insert(musicIndex+1,behaviorHeading);
            if(closeModeBox?.Parent is StackPanel trayPanel){closeBehaviorLabel=new TextBlock{Margin=new Thickness(0,7,0,5),FontWeight=FontWeights.SemiBold};trayPanel.Children.Insert(trayPanel.Children.IndexOf(closeModeBox),closeBehaviorLabel);}
            // Reparent existing controls without replacing bindings or handlers.
            var tray=minimizeCheck?.Parent as StackPanel;
            var language=settings.Children.OfType<WrapPanel>().FirstOrDefault();
            var left=new StackPanel();var right=new StackPanel();
            void Move(UIElement? item,StackPanel dest){if(item==null)return;settings.Children.Remove(item);dest.Children.Add(item);}
            settings.Children.Remove(appearanceHeading);settings.Children.Remove(behaviorHeading);
            if(language!=null){
                settings.Children.Remove(language);language.Children.Clear();
                foreach(var label in new[]{SettingsHint,ThemeHint}){label.Margin=new Thickness(0,8,0,5);label.FontWeight=FontWeights.SemiBold;}
                foreach(var combo in new[]{SettingsLanguageBox,SettingsThemeBox}){combo.Width=double.NaN;combo.HorizontalAlignment=HorizontalAlignment.Stretch;combo.MinHeight=40;}
                left.Children.Add(SettingsHint);left.Children.Add(SettingsLanguageBox);left.Children.Add(ThemeHint);left.Children.Add(SettingsThemeBox);
            }
            Move(row,left);Move(StartupMusicCheck,right);Move(tray,right);
            StartupMusicCheck.HorizontalAlignment=HorizontalAlignment.Stretch;StartupMusicCheck.Margin=new Thickness(0,12,0,12);
            if(minimizeCheck!=null){minimizeCheck.HorizontalAlignment=HorizontalAlignment.Stretch;minimizeCheck.Margin=new Thickness(0,0,0,12);}
            if(tray!=null)tray.Margin=new Thickness(0);
            if(closeModeBox!=null){closeModeBox.Width=double.NaN;closeModeBox.HorizontalAlignment=HorizontalAlignment.Stretch;closeModeBox.MinHeight=40;}
            var security=(StackPanel)SecurityHeading.Parent;
            var securityFrame=(Border)security.Parent;
            security.Children.Remove(SecurityHeading);securityFrame.Child=null;settings.Children.Remove(securityFrame);
            var meters=CreateTest6Meters();
            var analyzerLink=ExtraAction("", "M2,10 H5 L8,3 L12,17 L15,10 H18",PerformanceAnalyzer_Click);
            analyzerLink.Margin=new Thickness(0,12,0,0);
            meters.Children.Add(analyzerLink);
            var support=CreateSupportCard();support.Margin=new Thickness(0);
            var indexPanel=BuildSettingsSections(settings,left,right,meters,security,support);
            settingsSectionLabels.Add(()=>analyzerLink.Content=T2("Open Performance Analyzer","Apri Performance Analyzer","Abrir Performance Analyzer","Ouvrir Performance Analyzer","Performance Analyzer öffnen"));
            RefreshSettingsSections();
            // Keep the heading visible; constrain the body to the actual content viewport.
            var header=settings.Children[0];
            settings.Children.RemoveAt(0);
            SettingsPanel.Child=null;
            // Keep a dedicated gutter between settings cards and the vertical scroll rail.
            var contentMargin=settings.Margin;
            settings.Margin=new Thickness(contentMargin.Left+4,contentMargin.Top+4,contentMargin.Right+14,contentMargin.Bottom+10);
            var scroll=new ScrollViewer{Content=settings,Margin=new Thickness(0,8,2,4),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,PanningMode=PanningMode.VerticalOnly};
            var layout=new DockPanel{LastChildFill=true};
            DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);layout.Children.Add(settingsNavigation!.Attach(scroll,indexPanel,bottom:true));
            SettingsPanel.Child=layout;
            void FitSettings(){
                if(SettingsPanel.Parent is StackPanel host && host.Parent is Grid viewport && viewport.ActualHeight>0){
                    double other=0;
                    foreach(UIElement child in host.Children)
                        if(child!=SettingsPanel && child.Visibility!=Visibility.Collapsed)other+=child.DesiredSize.Height;
                    double footer=0;
                    foreach(UIElement child in viewport.Children)
                        if(Grid.GetRow(child)==2 && child.Visibility!=Visibility.Collapsed)footer+=child.DesiredSize.Height;
                    SettingsPanel.MaxHeight=Math.Max(100,viewport.ActualHeight-other-footer-SettingsPanel.Margin.Top-SettingsPanel.Margin.Bottom-8);
                }
            }
            SizeChanged+=(_,_)=>FitSettings();
            SettingsPanel.IsVisibleChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(FitSettings));
            Loaded+=(_,_)=>FitSettings();
            if(SettingsPanel.Parent is StackPanel hostPanel && hostPanel.Parent is Grid contentViewport)
                contentViewport.SizeChanged+=(_,_)=>FitSettings();

        }
        SettingsThemeBox.SelectionChanged+=(_,_)=>{RefreshTest4Labels();ApplyGlass();};
        Closed+=(_,_)=>SaveGlass();
        GraphicsProfileChanged+=GlassModal.RefreshProfile;
        RefreshTest4Labels();ApplyGlass();InitializeAdaptiveGraphics();InitializeSeasonalEffects();
    }
    private void SaveGlass(){if(HubPerformanceTrace.Auto)return;try{Directory.CreateDirectory(Path.GetDirectoryName(GlassPath)!);File.WriteAllText(GlassPath,glassIntensity.ToString(System.Globalization.CultureInfo.InvariantCulture));}catch{}}
    private void UpdateGlassValue(){if(glassValue!=null)glassValue.Text=Math.Round(glassIntensity)+"%";}
    private void RefreshTest4Labels(){
        if(glassLabel==null)return;
        appearanceHeading!.Text=T2("Appearance and personalization","Aspetto e personalizzazione","Aspecto y personalización","Apparence et personnalisation","Darstellung und Personalisierung");
        behaviorHeading!.Text=T2("Startup and behavior","Avvio e comportamento","Inicio y comportamiento","Démarrage et comportement","Start und Verhalten");
        glassLabel.Text=T2("Glass background intensity","Intensità sfondo Glass","Intensidad del fondo Glass","Intensité du fond Glass","Glass-Hintergrundintensität");
        if(closeBehaviorLabel!=null)closeBehaviorLabel.Text=T2("On closing","Comportamento alla chiusura","Al cerrar","À la fermeture","Beim Schließen");
        glassReset!.Content=T2("Reset default","Ripristina predefinito","Restablecer valor","Rétablir par défaut","Standard wiederherstellen");
        glassSlider!.IsEnabled=theme=="neon";glassReset.IsEnabled=true;
        StyleRememberCheck(StartupMusicCheck);if(minimizeCheck!=null)StyleRememberCheck(minimizeCheck);
        if(particleLabel!=null)particleLabel.Text=T2("Particle intensity","Intensità particelle","Intensidad de partículas","Intensité des particules","Partikelintensität");
        if(graphicsProfileLabel!=null&&graphicsProfileBox!=null){graphicsProfileLabel.Text=T2("Graphics quality","Qualità grafica","Calidad gráfica","Qualité graphique","Grafikqualität");((ComboBoxItem)graphicsProfileBox.Items[0]).Content=T2("Eco","Eco","Eco","Éco","Eco");((ComboBoxItem)graphicsProfileBox.Items[1]).Content=T2("Balanced","Bilanciato","Equilibrado","Équilibré","Ausgewogen");((ComboBoxItem)graphicsProfileBox.Items[2]).Content="Ultra Liquid Glass";}
        RefreshGraphicsProfileHelp();RefreshSupportLabels();UpdateGlassValue();RefreshTest6MeterLabels();RefreshSettingsSections();RefreshSeasonalLabels();
    }
    private Brush OpaquePanelBrush(){
        var c=(FindResource("PanelBrush") as SolidColorBrush)?.Color??Color.FromRgb(21,26,48);
        c.A=255;return new SolidColorBrush(c);
    }
    private ImageBrush? ambientCache;
    private double ambientCacheLevel=-1;
    private double lastGlassLevel=-1;
    private string? lastGlassTheme;
    private void InvalidateGlassResources(){lastGlassTheme=null;}
    private void ApplyGlass(){
        using var trace=HubPerformanceTrace.Measure("glass.background.apply");
        if(GlassRoot==null)return;
        var neon=theme=="neon";double level=neon?glassIntensity/100:0;
        if(lastGlassTheme==theme&&lastGlassLevel==level)return;
        lastGlassTheme=theme;lastGlassLevel=level;
        if(!neon){GlassRoot.Background=null;ambientCache=null;ambientCacheLevel=-1;return;}
        byte Alpha(double amount)=>(byte)Math.Clamp(255-amount*level,0,255);
        LinearGradientBrush Glass(Color a,Color b,Color c,double highlight){
            // Highlight is part of the background, never painted over text or icons.
            var top=Color.FromArgb(a.A,(byte)Math.Clamp(a.R+(int)(highlight*level),0,255),(byte)Math.Clamp(a.G+(int)(highlight*level),0,255),(byte)Math.Clamp(a.B+(int)(highlight*level),0,255));
            var brush=new LinearGradientBrush(new GradientStopCollection{new GradientStop(top,0),new GradientStop(a,.12),new GradientStop(b,.56),new GradientStop(c,1)},new Point(.18,0),new Point(.82,1));
            brush.Freeze();return brush;
        }
        Resources["PanelBrush"]=new SolidColorBrush(Color.FromArgb(Alpha(106),17,22,42));
        Resources["SidebarBrush"]=new SolidColorBrush(Color.FromArgb(Alpha(90),12,16,34));
        Resources["LogoPlateBrush"]=new SolidColorBrush(Color.FromArgb(Alpha(72),13,20,44));
        Resources["CardFillBrush"]=Glass(Color.FromArgb(Alpha(97),(byte)(20+12*level),(byte)(23+14*level),(byte)(45+16*level)),Color.FromArgb(Alpha(112),17,20,41),Color.FromArgb(Alpha(92),(byte)(24+11*level),15,43),18);
        Resources["HeaderFillBrush"]=Glass(Color.FromArgb(Alpha(76),11,15,34),Color.FromArgb(Alpha(87),25,22,49),Color.FromArgb(Alpha(75),12,13,34),14);
        Resources["SocialSurfaceBrush"]=Glass(Color.FromArgb(Alpha(110),23,32,55),Color.FromArgb(Alpha(130),12,19,39),Color.FromArgb(Alpha(104),35,20,52),29);
        Resources["SocialButtonBrush"]=Glass(Color.FromArgb(Alpha(95),31,42,66),Color.FromArgb(Alpha(134),16,23,45),Color.FromArgb(Alpha(104),41,26,61),37);
        Resources["WaveSurfaceBrush"]=Glass(Color.FromArgb(Alpha(125),16,28,47),Color.FromArgb(Alpha(160),12,18,35),Color.FromArgb(Alpha(110),29,23,50),15);
        Resources["ChipSurfaceBrush"]=Resources["SocialSurfaceBrush"];
        Resources["ComboSurfaceBrush"]=new SolidColorBrush(Color.FromRgb((byte)(23+6*level),(byte)(27+7*level),(byte)(49+9*level)));
        Resources["CardStrokeBrush"]=new SolidColorBrush(Color.FromRgb((byte)(99+15*level),(byte)(104+16*level),(byte)(159+18*level)));
        if(level<=0){GlassRoot.Background=null;ambientCache=null;ambientCacheLevel=-1;return;}
        if(ambientCache!=null&&ambientCacheLevel==level){GlassRoot.Background=ambientCache;return;}
        // Retain only the current intensity, avoiding an unbounded bitmap cache.
        ambientCache=null;ambientCacheLevel=-1;
        var group=new DrawingGroup();
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(8,11,25)),null,new RectangleGeometry(new Rect(0,0,1000,600))));
        void Ambient(double x,double y,double rx,double ry,Color color,double strength){
            var fill=new RadialGradientBrush(new GradientStopCollection{new GradientStop(color,0),new GradientStop(Color.FromArgb(110,color.R,color.G,color.B),.42),new GradientStop(Color.FromArgb(0,color.R,color.G,color.B),1)}){Opacity=level*strength};
            group.Children.Add(new GeometryDrawing(fill,null,new EllipseGeometry(new Point(x,y),rx,ry)));
        }
        Ambient(170,150,560,420,Color.FromRgb(49,105,135),.57);
        Ambient(780,490,590,435,Color.FromRgb(96,65,136),.61);
        Ambient(850,60,440,340,Color.FromRgb(62,78,132),.43);
        Ambient(430,295,560,225,Color.FromRgb(123,163,190),.16);
        var sheen=new LinearGradientBrush(new GradientStopCollection{new GradientStop(Colors.Transparent,0),new GradientStop(Color.FromArgb(0,180,220,255),.12),new GradientStop(Color.FromArgb(34,180,220,255),.38),new GradientStop(Color.FromArgb(0,180,220,255),.78),new GradientStop(Colors.Transparent,1)},new Point(0,0),new Point(1,1)){Opacity=level};
        group.Children.Add(new GeometryDrawing(sheen,null,new RectangleGeometry(new Rect(0,0,1000,600))));
        group.Freeze();
        // Rasterize the static ambient layers once per intensity/theme change.
        // Keep the original colors, alpha and normalized geometry.
        var visual=new DrawingVisual();
        // Static soft gradients are rasterized at native monitor resolution,
        // not an unconditional 4K bitmap on a Full HD PC. Keep 4K on 4K displays.
        int width=3840,height=2304;
        try{
            var screens=System.Windows.Forms.Screen.AllScreens;
            width=Math.Clamp(screens.Max(x=>x.Bounds.Width),1280,7680);
            height=Math.Max(Math.Clamp(screens.Max(x=>x.Bounds.Height),720,4320),(int)Math.Ceiling(width*.6));
        }catch{}
        // Soft static ambient gradients need no native-resolution raster. UI text,
        // vector borders, logos and interactive highlights remain at native DPI.
        double rasterScale=Math.Min(1,1920d/Math.Max(width,height));
        width=Math.Max(1,(int)Math.Round(width*rasterScale));height=Math.Max(1,(int)Math.Round(height*rasterScale));
        HubPerformanceTrace.Metric("glass.background.pixel.count",(double)width*height);
        using(var dc=visual.RenderOpen()){
            dc.PushTransform(new ScaleTransform(width/1000d,height/600d));
            dc.DrawDrawing(group);
            dc.Pop();
        }
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);bitmap.Freeze();
        var background=new ImageBrush(bitmap){Stretch=Stretch.Fill};
        background.Freeze();ambientCache=background;ambientCacheLevel=level;GlassRoot.Background=background;
    }
}
