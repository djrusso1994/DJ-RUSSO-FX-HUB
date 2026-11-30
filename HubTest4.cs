using System.Linq;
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
    protected override void OnRender(DrawingContext dc){
        if(ActualWidth>2&&ActualHeight>2){
            var color=(BorderBrush as SolidColorBrush)?.Color??Color.FromRgb(125,239,255);
            bool active=IsMouseOver||BorderThickness.Left>2;
            for(int i=active?6:2;i>=1;i--){
                var brush=new SolidColorBrush(color){Opacity=active ? .032 : .018};
                dc.DrawRoundedRectangle(null,new Pen(brush,i*2),new Rect(1,1,ActualWidth-2,ActualHeight-2),CornerRadius.TopLeft,CornerRadius.TopLeft);
            }
        }
        base.OnRender(dc);
    }
    public RoundedProductBorder(){MouseEnter+=(_,_)=>InvalidateVisual();MouseLeave+=(_,_)=>InvalidateVisual();}
}
public sealed class ParticleSlider:Slider{
    public ParticleSlider(){PreviewMouseMove+=(_,e)=>{if(e.LeftButton==MouseButtonState.Pressed && IsMouseCaptureWithin)ClickParticles.Hover(this);};}
}
public partial class MainWindow{
    private double glassIntensity=25;
    private ParticleSlider? particleSlider;
    private TextBlock? particleLabel,particleValue;
    private string VisualPrefs=>Path.Combine(Path.GetDirectoryName(PrefPath)!,"visual-prefs.txt");
    private ParticleSlider? glassSlider;
    private TextBlock? glassLabel,glassValue,appearanceHeading,behaviorHeading,closeBehaviorLabel;
    private Button? glassReset;
    private string GlassPath=>Path.Combine(Path.GetDirectoryName(PrefPath)!,"glass-settings.txt");
    private void InitializeTest4(){
        try{if(double.TryParse(File.ReadAllText(GlassPath),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var g)&&double.IsFinite(g))glassIntensity=Math.Clamp(g,0,100);}catch{}
        FontFamily=new FontFamily("Segoe UI");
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
                if(plugins.Exists(x=>x.id==p[5])){selectedProductId=p[5];Refresh();}
            }
        }catch{}
        void SaveVisual(){
            try{
                var r=RestoreBounds;if(r.IsEmpty)return;
                var ci=System.Globalization.CultureInfo.InvariantCulture;
                File.WriteAllLines(VisualPrefs,new[]{ClickParticles.Intensity.ToString(ci),r.Left.ToString(ci),r.Top.ToString(ci),r.Width.ToString(ci),r.Height.ToString(ci),selectedProductId});
            }catch{}
        }
        Closed+=(_,_)=>SaveVisual();
        void Adapt(){DetailColumn.Width=new GridLength(ActualWidth<1150?250:310);}
        SizeChanged+=(_,_)=>Adapt();Loaded+=(_,_)=>Adapt();
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ToolTip),System.Windows.Controls.ToolTip.OpenedEvent,new RoutedEventHandler((sender,_)=>{
            if(sender is not ToolTip tip || Application.Current.MainWindow is not MainWindow hub)return;
            tip.FontFamily=hub.FontFamily;tip.FontWeight=FontWeights.SemiBold;tip.FontSize=12;
            tip.Background=hub.OpaquePanelBrush();tip.Foreground=(Brush)hub.FindResource("FgBrush");tip.BorderBrush=(Brush)hub.FindResource("AccentBrush");tip.BorderThickness=new Thickness(1);tip.Padding=new Thickness(10,6,10,6);
            if(tip.Content is string s && s=="Music volume")tip.Content=hub.T2("Music volume","Volume musica","Volumen de música","Volume de la musique","Musiklautstärke");
            var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));frame.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));frame.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Control.BorderThicknessProperty));frame.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));frame.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            tip.Template=new ControlTemplate(typeof(ToolTip)){VisualTree=frame};
        }),true);
        if(SettingsPanel.Child is StackPanel settings){
            TextBlock Heading()=>new TextBlock{FontFamily=FontFamily,FontWeight=FontWeights.SemiBold,FontSize=14,Margin=new Thickness(0,10,0,7)};
            appearanceHeading=Heading();appearanceHeading.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
            behaviorHeading=Heading();behaviorHeading.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
            settings.Children.Insert(1,appearanceHeading);
            var row=new StackPanel{Margin=new Thickness(0,10,0,2),MaxWidth=480,HorizontalAlignment=HorizontalAlignment.Left};
            var labels=new DockPanel();glassValue=new TextBlock{FontWeight=FontWeights.Bold,TextAlignment=TextAlignment.Right};glassValue.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");DockPanel.SetDock(glassValue,Dock.Right);labels.Children.Add(glassValue);
            glassLabel=new TextBlock{FontWeight=FontWeights.SemiBold};labels.Children.Add(glassLabel);row.Children.Add(labels);
            glassSlider=new ParticleSlider{Minimum=0,Maximum=100,Value=glassIntensity,Width=280,HorizontalAlignment=HorizontalAlignment.Left,Style=(Style)FindResource("NeonSliderStyle")};
            glassSlider.ValueChanged+=(_,_)=>{glassIntensity=glassSlider.Value;UpdateGlassValue();ApplyGlass();};
            glassSlider.PreviewMouseLeftButtonUp+=(_,_)=>SaveGlass();glassSlider.LostMouseCapture+=(_,_)=>SaveGlass();glassSlider.LostKeyboardFocus+=(_,_)=>SaveGlass();
            row.Children.Add(glassSlider);
            glassReset=Test2Button("Reset");glassReset.MinWidth=145;glassReset.HorizontalAlignment=HorizontalAlignment.Left;glassReset.Click+=(_,_)=>{glassSlider.Value=25;SaveGlass();};row.Children.Add(glassReset);
            particleLabel=new TextBlock{FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,8,0,0)};row.Children.Add(particleLabel);
            particleSlider=new ParticleSlider{Minimum=0,Maximum=100,Value=ClickParticles.Intensity,Width=280,HorizontalAlignment=HorizontalAlignment.Left,Style=(Style)FindResource("NeonSliderStyle")};row.Children.Add(particleSlider);
            particleValue=new TextBlock{Text=Math.Round(ClickParticles.Intensity)+"%"};row.Children.Add(particleValue);
            particleSlider.ValueChanged+=(_,_)=>{ClickParticles.Intensity=particleSlider.Value;particleValue.Text=Math.Round(particleSlider.Value)+"%";};
            particleSlider.LostMouseCapture+=(_,_)=>SaveVisual();
            int musicIndex=settings.Children.IndexOf(StartupMusicCheck);
            settings.Children.Insert(musicIndex,row);settings.Children.Insert(musicIndex+1,behaviorHeading);
            if(closeModeBox?.Parent is StackPanel trayPanel){closeBehaviorLabel=new TextBlock{Margin=new Thickness(0,7,0,5),FontWeight=FontWeights.SemiBold};trayPanel.Children.Insert(trayPanel.Children.IndexOf(closeModeBox),closeBehaviorLabel);}
            // Reparent existing controls without replacing bindings or handlers.
            var tray=minimizeCheck?.Parent as StackPanel;
            var language=settings.Children.OfType<WrapPanel>().FirstOrDefault();
            var columns=new WrapPanel{Margin=new Thickness(0,0,0,4)};
            var left=new StackPanel{Width=300,Margin=new Thickness(0,0,16,0)};
            var right=new StackPanel{Width=300};
            void Move(UIElement? item,StackPanel dest){if(item==null)return;settings.Children.Remove(item);dest.Children.Add(item);}
            Move(appearanceHeading,left);Move(language,left);Move(row,left);
            Move(behaviorHeading,right);Move(StartupMusicCheck,right);Move(tray,right);
            StartupMusicCheck.HorizontalAlignment=HorizontalAlignment.Left;
            if(minimizeCheck!=null)minimizeCheck.HorizontalAlignment=HorizontalAlignment.Left;
            columns.Children.Add(left);columns.Children.Add(right);settings.Children.Insert(1,columns);
        }
        SettingsThemeBox.SelectionChanged+=(_,_)=>{RefreshTest4Labels();ApplyGlass();};
        Closed+=(_,_)=>SaveGlass();
        RefreshTest4Labels();ApplyGlass();
    }
    private void SaveGlass(){try{Directory.CreateDirectory(Path.GetDirectoryName(GlassPath)!);File.WriteAllText(GlassPath,glassIntensity.ToString(System.Globalization.CultureInfo.InvariantCulture));}catch{}}
    private void UpdateGlassValue(){if(glassValue!=null)glassValue.Text=Math.Round(glassIntensity)+"%";}
    private void RefreshTest4Labels(){
        if(glassLabel==null)return;
        appearanceHeading!.Text=T2("Appearance and personalization","Aspetto e personalizzazione","Aspecto y personalización","Apparence et personnalisation","Darstellung und Personalisierung");
        behaviorHeading!.Text=T2("Startup and behavior","Avvio e comportamento","Inicio y comportamiento","Démarrage et comportement","Start und Verhalten");
        glassLabel.Text=T2("Glass background intensity","Intensità sfondo Glass","Intensidad del fondo Glass","Intensité du fond Glass","Glass-Hintergrundintensität");
        if(closeBehaviorLabel!=null)closeBehaviorLabel.Text=T2("On closing","Comportamento alla chiusura","Al cerrar","À la fermeture","Beim Schließen");
        glassReset!.Content=T2("Reset default","Ripristina predefinito","Restablecer valor","Rétablir par défaut","Standard wiederherstellen");
        glassSlider!.IsEnabled=theme=="neon";glassReset.IsEnabled=theme=="neon";
        StyleRememberCheck(StartupMusicCheck);if(minimizeCheck!=null)StyleRememberCheck(minimizeCheck);
        if(particleLabel!=null)particleLabel.Text=T2("Particle intensity","Intensità particelle","Intensidad de partículas","Intensité des particules","Partikelintensität");
        UpdateGlassValue();
    }
    private Brush OpaquePanelBrush(){
        var c=(FindResource("PanelBrush") as SolidColorBrush)?.Color??Color.FromRgb(21,26,48);
        c.A=255;return new SolidColorBrush(c);
    }
    private void ApplyGlass(){
        if(GlassRoot==null)return;
        var neon=theme=="neon";double level=neon?glassIntensity/100:0;
        if(neon){
            Resources["PanelBrush"]=new SolidColorBrush(Color.FromArgb((byte)(255-35*level),21,26,48));
            Resources["SidebarBrush"]=new SolidColorBrush(Color.FromArgb((byte)(255-58*level),16,17,39));
            Resources["CardFillBrush"]=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(Color.FromArgb((byte)(255-40*level),20,21,45),0),
                new GradientStop(Color.FromArgb((byte)(255-45*level),17,19,41),.6),
                new GradientStop(Color.FromArgb((byte)(255-60*level),26,12,45),1)},new Point(0,0),new Point(1,1));
            Resources["HeaderFillBrush"]=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(Color.FromArgb((byte)(255-52*level),8,11,30),0),new GradientStop(Color.FromArgb((byte)(255-52*level),22,17,43),.55),new GradientStop(Color.FromArgb((byte)(255-52*level),8,11,30),1)},new Point(0,0),new Point(1,0));
        }
        if(level<=0){GlassRoot.Background=null;return;}
        var group=new DrawingGroup();
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(9,12,25)),null,new RectangleGeometry(new Rect(0,0,1000,600))));
        void Ambient(double x,double y,double rx,double ry,Color color){
            var fill=new RadialGradientBrush(color,Color.FromArgb(0,color.R,color.G,color.B)){Opacity=level*.40};
            group.Children.Add(new GeometryDrawing(fill,null,new EllipseGeometry(new Point(x,y),rx,ry)));
        }
        Ambient(170,110,620,430,Color.FromRgb(28,125,155));
        Ambient(810,450,620,450,Color.FromRgb(105,55,168));
        Ambient(560,30,480,300,Color.FromRgb(73,52,124));
        group.Freeze();
        GlassRoot.Background=new DrawingBrush(group){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,1000,600),Stretch=Stretch.Fill};
    }
}
