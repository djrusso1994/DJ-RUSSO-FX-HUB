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
                var brush=new SolidColorBrush(color){Opacity=active ? .045 : .025};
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
    private ParticleSlider? glassSlider;
    private TextBlock? glassLabel,glassValue,appearanceHeading,behaviorHeading,closeBehaviorLabel;
    private Button? glassReset;
    private string GlassPath=>Path.Combine(Path.GetDirectoryName(PrefPath)!,"glass-settings.txt");
    private void InitializeTest4(){
        try{if(double.TryParse(File.ReadAllText(GlassPath),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var g)&&double.IsFinite(g))glassIntensity=Math.Clamp(g,0,100);}catch{}
        FontFamily=new FontFamily("Segoe UI");
        void Adapt(){DetailColumn.Width=new GridLength(ActualWidth<1150?250:310);}
        SizeChanged+=(_,_)=>Adapt();Loaded+=(_,_)=>Adapt();
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ToolTip),System.Windows.Controls.ToolTip.OpenedEvent,new RoutedEventHandler((sender,_)=>{
            if(sender is not ToolTip tip || Application.Current.MainWindow is not MainWindow hub)return;
            tip.FontFamily=hub.FontFamily;tip.FontWeight=FontWeights.SemiBold;tip.FontSize=12;
            tip.Background=(Brush)hub.FindResource("PanelBrush");tip.Foreground=(Brush)hub.FindResource("FgBrush");tip.BorderBrush=(Brush)hub.FindResource("AccentBrush");tip.BorderThickness=new Thickness(1);tip.Padding=new Thickness(10,6,10,6);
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
            int musicIndex=settings.Children.IndexOf(StartupMusicCheck);
            settings.Children.Insert(musicIndex,row);settings.Children.Insert(musicIndex+1,behaviorHeading);
            if(closeModeBox?.Parent is StackPanel trayPanel){closeBehaviorLabel=new TextBlock{Margin=new Thickness(0,7,0,5),FontWeight=FontWeights.SemiBold};trayPanel.Children.Insert(trayPanel.Children.IndexOf(closeModeBox),closeBehaviorLabel);}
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
        UpdateGlassValue();
    }
    private void ApplyGlass(){
        if(GlassRoot==null)return;
        var neon=theme=="neon";double level=neon?glassIntensity/100:0;
        if(neon){
            Resources["PanelBrush"]=new SolidColorBrush(Color.FromArgb((byte)(255-70*level),21,26,48));
            Resources["SidebarBrush"]=new SolidColorBrush(Color.FromArgb((byte)(255-58*level),16,17,39));
            Resources["CardFillBrush"]=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(Color.FromArgb((byte)(255-65*level),20,21,45),0),
                new GradientStop(Color.FromArgb((byte)(255-75*level),17,19,41),.6),
                new GradientStop(Color.FromArgb((byte)(255-60*level),26,12,45),1)},new Point(0,0),new Point(1,1));
            Resources["HeaderFillBrush"]=new LinearGradientBrush(new GradientStopCollection{
                new GradientStop(Color.FromArgb((byte)(255-52*level),8,11,30),0),new GradientStop(Color.FromArgb((byte)(255-52*level),22,17,43),.55),new GradientStop(Color.FromArgb((byte)(255-52*level),8,11,30),1)},new Point(0,0),new Point(1,0));
        }
        if(level<=0){GlassRoot.Background=null;return;}
        var group=new DrawingGroup();
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(9,12,25)),null,new RectangleGeometry(new Rect(0,0,1000,600))));
        void Wave(string data,Color a,Color b){
            var fill=new LinearGradientBrush(a,b,25){Opacity=level*.48};
            group.Children.Add(new GeometryDrawing(fill,null,Geometry.Parse(data)));
        }
        Wave("M0,475 C210,330 350,530 575,300 C750,115 850,60 1000,0 L1000,120 C850,170 790,240 640,380 C360,590 200,410 0,580 Z",Color.FromRgb(20,190,224),Color.FromRgb(94,35,177));
        Wave("M0,600 C240,405 435,570 655,440 C830,330 900,250 1000,170 L1000,270 C870,340 825,470 650,520 C415,650 240,500 120,600 Z",Color.FromRgb(134,49,220),Color.FromRgb(222,50,174));
        group.Freeze();
        GlassRoot.Background=new DrawingBrush(group){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,1000,600),Stretch=Stretch.Fill};
    }
}
