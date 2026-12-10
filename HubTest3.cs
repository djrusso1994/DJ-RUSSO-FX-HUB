using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace DJRussoFXHub;

public sealed class NeonProgressBar : ProgressBar
{
    private readonly DispatcherTimer frames=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
    private readonly System.Diagnostics.Stopwatch clock=new();
    private double displayed;
    private bool completed;
    public NeonProgressBar(){
        Template=new ControlTemplate(typeof(ProgressBar));
        SnapsToDevicePixels=true;
        Loaded+=(_,_)=>UpdateActivity();
        Unloaded+=(_,_)=>{frames.Stop();clock.Stop();};
        IsVisibleChanged+=(_,_)=>UpdateActivity();
        frames.Tick+=(_,_)=>{if(Window.GetWindow(this) is Window window&&(window.WindowState==WindowState.Minimized||GlassModal.IsBlurred(window))||Application.Current.MainWindow?.WindowState==WindowState.Minimized)return;double target=Fraction;bool eco=Application.Current.MainWindow is MainWindow hub&&hub.GraphicsProfile==0;displayed+= (target-displayed)*(eco?1:.28);if(Math.Abs(target-displayed)<.002)displayed=target;InvalidateVisual();};
    }
    private double Fraction=>Maximum>Minimum?Math.Clamp((Value-Minimum)/(Maximum-Minimum),0,1):0;
    private void UpdateActivity(){
        if(IsLoaded&&IsVisible){if(!frames.IsEnabled){clock.Restart();displayed=Fraction;frames.Start();}InvalidateVisual();}
        else{frames.Stop();clock.Stop();}
    }
    public void ResetAppearance(){completed=false;displayed=0;InvalidateVisual();}
    public void MarkSuccess(){completed=true;displayed=1;InvalidateVisual();}
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;
        if(w<2||h<2)return;
        var owner=Application.Current?.MainWindow;
        Color R(string key,Color fallback)=>(owner?.TryFindResource(key) as SolidColorBrush)?.Color??fallback;
        var a=R("SecondaryBrush",Color.FromRgb(57,216,237));
        var b=R("AccentBrush",Color.FromRgb(163,106,255));
        var c=R("NeonPinkBrush",Color.FromRgb(230,110,255));
        var track=R("BgBrush",Color.FromRgb(9,12,25));
        double t=clock.Elapsed.TotalSeconds;
        var rect=new Rect(.5,.5,w-1,h-1);double radius=h/2;
        dc.DrawRoundedRectangle(new SolidColorBrush(track),new Pen(new SolidColorBrush(b){Opacity=.75},1),rect,radius,radius);
        double length=completed?w-2:Math.Max(0,(w-2)*displayed),start=1;
        if(IsIndeterminate&&!completed){length=(w-2)*.28;start=1+Math.Max(0,w-2-length)*(.5-.5*Math.Cos(t*4));}
        if(length<=0)return;
        var fillRect=new Rect(start,1,length,Math.Max(1,h-2));
        if(completed){a=Color.FromRgb(36,193,119);b=Color.FromRgb(113,247,171);c=b;}
        var fill=new LinearGradientBrush();fill.StartPoint=new Point(0,.5);fill.EndPoint=new Point(1,.5);
        fill.GradientStops.Add(new GradientStop(a,0));fill.GradientStops.Add(new GradientStop(b,.6));fill.GradientStops.Add(new GradientStop(c,1));
        dc.PushClip(new RectangleGeometry(rect,radius,radius));
        dc.DrawRoundedRectangle(fill,null,fillRect,radius,radius);
        var glow=new LinearGradientBrush();glow.StartPoint=new Point(0,0);glow.EndPoint=new Point(1,0);
        glow.GradientStops.Add(new GradientStop(Colors.Transparent,0));glow.GradientStops.Add(new GradientStop(Color.FromArgb(180,255,255,255),.5));glow.GradientStops.Add(new GradientStop(Colors.Transparent,1));
        dc.PushClip(new RectangleGeometry(fillRect,radius,radius));
        double shineWidth=Math.Max(18,length*.42);
        double sweep=(t%1.35)/1.35*(length+shineWidth)-shineWidth;
        dc.DrawRectangle(glow,null,new Rect(start+sweep,1,shineWidth,h-2));
        double head=Math.Min(5,length);
        dc.DrawRoundedRectangle(new SolidColorBrush(Colors.White){Opacity=completed ? .45 : .9},null,new Rect(start+length-head,2,head,Math.Max(1,h-4)),2,2);
        dc.Pop();dc.Pop();
    }
}

public partial class MainWindow
{
    private bool singleBusy,pluginCheckBusy;
    private bool OperationBusy=>singleBusy||bulkBusy||pluginDownloadInProgress||hubUpdateInProgress||pluginCheckBusy;
    private async Task<(int Code,Exception? Error)> RunSingleProgress(Func<int> work){
        if(OperationBusy)return (8,new InvalidOperationException("Operation already in progress."));
        singleBusy=true;
        var root=Content as UIElement;
        bool previous=root?.IsEnabled??true;
        using var glass=HubBuildIdentity.IsTest?null:GlassModal.Blur(this);
        Window? progressDialog=null;
        bool finished=false;
        try{
            var title=T2("Processing…","Operazione in corso…","Procesando…","Traitement en cours…","Bearbeitung läuft…");
            progressDialog=Test2Window(title,470);
            var stack=new StackPanel{Margin=new Thickness(24)};
            var status=Test2Text(title,18,true);stack.Children.Add(status);
            var bar=new NeonProgressBar{Minimum=0,Maximum=100,Value=0,Height=14,IsIndeterminate=true,Margin=new Thickness(0,16,0,8),Background=(Brush)FindResource("SidebarBrush"),Foreground=new LinearGradientBrush(((SolidColorBrush)FindResource("SecondaryBrush")).Color,((SolidColorBrush)FindResource("AccentBrush")).Color,0)};
            stack.Children.Add(bar);progressDialog.Content=Test2Frame(stack);
            progressDialog.Closing+=(_,e)=>{if(!finished)e.Cancel=true;};
            progressDialog.Loaded+=(_,_)=>GlassModal.FadeIn(progressDialog);
            // Operation remains asynchronous while the owner renders behind the popup.
            progressDialog.Show();
            if(root!=null&&!HubBuildIdentity.IsTest)root.IsEnabled=false;
            await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Render);
            int code=await Task.Run(work);HubPerformanceTrace.Metric("operation.exit.code",code);
            try{if(code==0){status.Text="100%";await CompleteNeonProgress(bar);}}
            finally{finished=true;progressDialog.Close();progressDialog=null;}
            if(code==0)NeonToast.Show(this,T2("Operation completed successfully","Operazione completata","Operación completada","Opération terminée","Vorgang abgeschlossen"));
            return (code,null);
        }catch(Exception ex){HubPerformanceTrace.Error("operation",ex);return (8,ex);}
        finally{
            finished=true;if(progressDialog!=null)progressDialog.Close();
            PluginDownloadProgress.Visibility=Visibility.Collapsed;PluginDownloadProgress.IsIndeterminate=false;
            if(root!=null)root.IsEnabled=previous;singleBusy=false;
        }
    }
    private static async Task CompleteNeonProgress(ProgressBar bar){
        bar.BeginAnimation(ProgressBar.ValueProperty,null);
        bar.IsIndeterminate=false;bar.Value=bar.Maximum;
        if(bar is NeonProgressBar neon)neon.MarkSuccess();
        if(Application.Current.MainWindow is MainWindow hub && (hub.GraphicsProfile==0||!hub.GraphicsActive))return;
        ClickParticles.Completion(bar);
        var fade=new DoubleAnimation(1,.05,TimeSpan.FromMilliseconds(180)){BeginTime=TimeSpan.FromMilliseconds(330),FillBehavior=FillBehavior.Stop};
        bar.BeginAnimation(UIElement.OpacityProperty,fade);
        await Task.Delay(520);
        bar.BeginAnimation(UIElement.OpacityProperty,null);
    }
    private string CollectionFooter(){
        // The existing VST manifest excludes the standalone METER X executable.
        var ids=manifest.packages.SelectMany(v=>v.effectIds).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int packages=manifest.packages.Count;
        if(!manifest.packages.Any(v=>v.id=="meter-x") && File.Exists(BundledMeterPath))packages++;
        if(File.Exists(BundledMeterPath))ids.Add("meter-x");
        int tools=ids.Count;
        return "DJ RUSSO FX COLLECTION  •  "+tools+" "+T2("tools","strumenti","herramientas","outils","Tools")+"  •  "+packages+" "+T2("packages","pacchetti","paquetes","paquets","Pakete")+"  •  Windows x64";
    }
    private void InitializeTest3(){
        var glow=new DropShadowEffect{ShadowDepth=0,BlurRadius=13,Opacity=.14};
        HeaderLogo.Effect=glow;
        void Sync(){
            glow.Color=(TryFindResource("AccentBrush") as SolidColorBrush)?.Color??Colors.MediumPurple;
            glow.BeginAnimation(DropShadowEffect.OpacityProperty,null);
            if(GraphicsMotionActive&&GraphicsProfile!=0&&!GlassModal.IsBlurred(this)){
                var pulse=new DoubleAnimation(.10,.30,TimeSpan.FromSeconds(2.2)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever};
                // Slow decorative pulse needs fewer updates than interactive motion.
                Timeline.SetDesiredFrameRate(pulse,GraphicsProfile==2?30:20);
                glow.BeginAnimation(DropShadowEffect.OpacityProperty,pulse);
            }
        }
        IsVisibleChanged+=(_,_)=>Sync();StateChanged+=(_,_)=>Sync();SettingsThemeBox.SelectionChanged+=(_,_)=>Sync();GraphicsProfileChanged+=Sync;GlassModal.OwnerBlurChanged+=OnBlurChanged;Closed+=(_,_)=>GlassModal.OwnerBlurChanged-=OnBlurChanged;Sync();
        void OnBlurChanged(Window owner){if(ReferenceEquals(owner,this))Sync();}
    }
    private static void AddTest3Bounce(Button b){
        var shift=new TranslateTransform();b.RenderTransform=shift;
        b.MouseEnter+=(_,_)=>shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimationUsingKeyFrames{
            KeyFrames=new DoubleKeyFrameCollection{new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)),new EasingDoubleKeyFrame(-3,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(95))),new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(230)))}});
        b.MouseLeave+=(_,_)=>{shift.BeginAnimation(TranslateTransform.YProperty,null);shift.Y=0;};
    }
    private Button TrayActionButton(string label,int action){
        var b=Test2Button(label);b.Height=72;b.Margin=new Thickness(4);b.Padding=new Thickness(8);
        var foreground=(Brush)FindResource("FgBrush");
        bool light=theme=="light";
        var accent=new SolidColorBrush(action==1?(light?Color.FromRgb(0,111,135):Color.FromRgb(100,233,247)):action==2?(light?Color.FromRgb(162,32,63):Color.FromRgb(255,123,164)):((SolidColorBrush)FindResource("AccentBrush")).Color);
        b.BorderBrush=accent;
        var stack=new StackPanel{Margin=new Thickness(5),VerticalAlignment=VerticalAlignment.Center};
        var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(action==1?"M2,2 H18 V18 H2 Z M5,13 H15":action==2?"M10,1 V10 M5,4 A8,8 0 1 0 15,4":"M3,3 L17,17 M17,3 L3,17"),Stroke=accent,StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=20,Height=20,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center};
        stack.Children.Add(icon);stack.Children.Add(new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,Foreground=foreground,FontSize=14,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,0,0)});
        b.Content=stack;AddTest3Bounce(b);return b;
    }
    private void StyleRememberCheck(CheckBox box){
        var root=new FrameworkElementFactory(typeof(StackPanel));root.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
        var square=new FrameworkElementFactory(typeof(Border));square.Name="CheckFrame";square.SetValue(Border.WidthProperty,20d);square.SetValue(Border.HeightProperty,20d);square.SetValue(Border.CornerRadiusProperty,new CornerRadius(5));square.SetValue(Border.BorderThicknessProperty,new Thickness(1.5));square.SetValue(Border.BorderBrushProperty,FindResource("AccentBrush"));square.SetValue(Border.BackgroundProperty,FindResource("CardFillBrush"));
        var mark=new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));mark.Name="Mark";mark.SetValue(System.Windows.Shapes.Path.DataProperty,Geometry.Parse("M2,8 L6,12 L14,3"));mark.SetValue(System.Windows.Shapes.Path.StrokeProperty,FindResource("SecondaryBrush"));mark.SetValue(System.Windows.Shapes.Path.StrokeThicknessProperty,2d);mark.SetValue(System.Windows.Shapes.Path.StrokeStartLineCapProperty,PenLineCap.Round);mark.SetValue(System.Windows.Shapes.Path.StrokeEndLineCapProperty,PenLineCap.Round);mark.SetValue(System.Windows.Shapes.Path.StretchProperty,Stretch.Uniform);mark.SetValue(FrameworkElement.WidthProperty,12d);mark.SetValue(FrameworkElement.HeightProperty,12d);mark.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);mark.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);mark.SetValue(UIElement.VisibilityProperty,Visibility.Hidden);square.AppendChild(mark);root.AppendChild(square);
        var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetValue(FrameworkElement.MarginProperty,new Thickness(9,0,0,0));content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);root.AppendChild(content);
        var template=new ControlTemplate(typeof(CheckBox)){VisualTree=root};
        var check=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};check.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Visible,"Mark"));template.Triggers.Add(check);box.Template=template;box.Cursor=Cursors.Hand;
    }
    private static void FadeOpen(Window dlg){
        dlg.Opacity=0;dlg.Loaded+=(_,_)=>dlg.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(170)));
    }
    private static async Task FadeClose(Window dlg){
        var fade=new DoubleAnimation(dlg.Opacity,0,TimeSpan.FromMilliseconds(130));
        Timeline.SetDesiredFrameRate(fade,(RenderCapability.Tier>>16)==0?30:60);
        dlg.BeginAnimation(UIElement.OpacityProperty,fade);
        await Task.Delay(140);dlg.Close();
    }
}
