using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DJRussoFXHub;

public sealed class HubUsageRing : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty=DependencyProperty.Register(nameof(Value),typeof(double),typeof(HubUsageRing),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    public double Value {get=>(double)GetValue(ValueProperty);set=>SetValue(ValueProperty,value);}
    public bool Memory {get;set;}
    protected override void OnRender(DrawingContext dc){
        base.OnRender(dc);
        double r=Math.Min(ActualWidth,ActualHeight)/2-8;if(r<=0)return;
        var c=new Point(ActualWidth/2,ActualHeight/2);
        var rail=TryFindResource("ScrollRailBrush") as Brush??Brushes.DimGray;
        var accent=TryFindResource(Memory?"AccentBrush":"SecondaryBrush") as Brush??Brushes.Cyan;
        dc.DrawEllipse(null,new Pen(rail,7),c,r,r);
        double v=Math.Clamp(Value,0,100);
        if(v>=99.99){dc.DrawEllipse(null,new Pen(accent,7),c,r,r);return;}
        if(v<=0)return;
        double angle=(v/100)*Math.PI*2-Math.PI/2;
        var geometry=new StreamGeometry();
        using(var g=geometry.Open()){g.BeginFigure(new Point(c.X,c.Y-r),false,false);g.ArcTo(new Point(c.X+r*Math.Cos(angle),c.Y+r*Math.Sin(angle)),new Size(r,r),0,v>50,SweepDirection.Clockwise,true,false);}
        geometry.Freeze();
        var pen=new Pen(accent,7){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        dc.DrawGeometry(null,new Pen(accent.Clone(),11){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,Brush= new SolidColorBrush((accent as SolidColorBrush)?.Color ?? Colors.Cyan){Opacity=.12}},geometry);
        dc.DrawGeometry(null,pen,geometry);
    }
    public void ShowValue(double value){
        double target=Math.Clamp(value,0,100);
        if(Math.Abs(Value-target)<.5){BeginAnimation(ValueProperty,null);Value=target;return;}
        var animation=new DoubleAnimation(Value,target,TimeSpan.FromMilliseconds(280)){FillBehavior=FillBehavior.Stop};
        Timeline.SetDesiredFrameRate(animation,30);
        BeginAnimation(ValueProperty,animation);
        Value=target;
    }
}

public partial class MainWindow
{
    private TextBlock? usageRender;
    private long renderCount,renderStart;
    private TimeSpan lastRender=TimeSpan.MinValue;
    private bool renderSubscribed;
    private void CountRender(object? sender,EventArgs e){if(e is RenderingEventArgs frame&&frame.RenderingTime!=lastRender){lastRender=frame.RenderingTime;renderCount++;}}
    private void TrackRender(bool active){if(active==renderSubscribed)return;renderSubscribed=active;if(active){renderCount=0;renderStart=Stopwatch.GetTimestamp();lastRender=TimeSpan.MinValue;CompositionTarget.Rendering+=CountRender;}else{CompositionTarget.Rendering-=CountRender;}}
    private TextBlock? usageTitle,usageCpu,usageRam,usageHub,usageCpuValue,usageRamValue,usageHubValue,usageRamDetail;
    private HubUsageRing? cpuRing,ramRing;
    private DispatcherTimer? usageTimer;
    private Process? usageProcess;
    private ulong prevIdle,prevKernel,prevUser;
    private TimeSpan prevProcessCpu;
    private long prevStamp;
    private bool usageBaseline;

    [StructLayout(LayoutKind.Sequential)] private struct UsageFileTime{public uint Low,High;public ulong Ticks=>((ulong)High<<32)|Low;}
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetSystemTimes(out UsageFileTime idle,out UsageFileTime kernel,out UsageFileTime user);
    [StructLayout(LayoutKind.Sequential)] private struct UsageMemory{public uint Length,Load;public ulong Total,Available,TotalPage,AvailablePage,TotalVirtual,AvailableVirtual,ExtendedVirtual;}
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GlobalMemoryStatusEx(ref UsageMemory memory);

    private Border Test6SettingsCard(UIElement child){
        var b=new Border{Child=child,CornerRadius=new CornerRadius(16),Padding=new Thickness(16),BorderThickness=new Thickness(1)};
        b.SetResourceReference(Border.BackgroundProperty,"CardFillBrush");b.SetResourceReference(Border.BorderBrushProperty,"CardStrokeBrush");return b;
    }
    private TextBlock UsageText(double size, bool bold=false){
        var t=new TextBlock{FontFamily=(FontFamily)System.Windows.Application.Current.FindResource("HubUiFont"),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
        t.SetResourceReference(TextBlock.ForegroundProperty,"FgBrush");return t;
    }
    private StackPanel CreateTest6Meters(){
        var body=new StackPanel();
        usageTitle=UsageText(18,true);usageTitle.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,10,0,4)};
        body.Children.Add(grid);
        grid.SizeChanged+=(_,e)=>{int cols=e.NewSize.Width<380?1:2;if(grid.Columns!=cols)grid.Columns=cols;};
        Border Make(bool ram,out HubUsageRing ring,out TextBlock label,out TextBlock value,out TextBlock detail){
            var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Stretch};label=UsageText(14,true);label.TextAlignment=TextAlignment.Center;stack.Children.Add(label);
            var circle=new Grid{Width=136,Height=136,Margin=new Thickness(0,6,0,4),HorizontalAlignment=HorizontalAlignment.Center};
            stack.SizeChanged+=(_,e)=>{double size=Math.Clamp(e.NewSize.Width-8,72,136);if(Math.Abs(circle.Width-size)>1){circle.Width=size;circle.Height=size;}};
            ring=new HubUsageRing{Memory=ram};circle.Children.Add(ring);
            value=UsageText(28,true);value.Text="—";value.HorizontalAlignment=HorizontalAlignment.Center;value.VerticalAlignment=VerticalAlignment.Center;circle.Children.Add(value);stack.Children.Add(circle);
            detail=UsageText(12);detail.TextAlignment=TextAlignment.Center;stack.Children.Add(detail);
            var card=Test6SettingsCard(stack);card.Margin=new Thickness(4);return card;
        }
        grid.Children.Add(Make(false,out var cr,out var cl,out var cv,out _));cpuRing=cr;usageCpu=cl;usageCpuValue=cv;
        grid.Children.Add(Make(true,out var rr,out var rl,out var rv,out var rd));ramRing=rr;usageRam=rl;usageRamValue=rv;usageRamDetail=rd;
        usageHub=UsageText(14,true);usageHub.Margin=new Thickness(4,8,4,3);body.Children.Add(usageHub);
        usageHubValue=UsageText(14);usageHubValue.Margin=new Thickness(4,0,4,0);usageHubValue.Text="—";body.Children.Add(usageHubValue);
        usageRender=UsageText(13);usageRender.Margin=new Thickness(4,8,4,0);body.Children.Add(usageRender);
        usageTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
        // IsVisible alone does not detect content clipped by a ScrollViewer.
        bool InViewport(){
            if(!body.IsVisible||!SettingsPanel.IsVisible||!IsVisible||WindowState==WindowState.Minimized||body.RenderSize.Width<=0||body.RenderSize.Height<=0)return false;
            var owner=Window.GetWindow(body);
            if(owner==null||GlassModal.IsBlurred(owner))return false;
            for(DependencyObject? p=VisualTreeHelper.GetParent(body);p!=null;p=VisualTreeHelper.GetParent(p)){
                if(p is ScrollContentPresenter viewport){
                    try{
                        var rect=body.TransformToVisual(viewport).TransformBounds(new Rect(body.RenderSize));
                        rect.Intersect(new Rect(viewport.RenderSize));
                        if(rect.IsEmpty||rect.Width<=0||rect.Height<=0)return false;
                    }catch(InvalidOperationException){return false;}
                }
            }
            return true;
        }
        usageTimer.Tick+=(_,_)=>{
            if(!InViewport()){TrackRender(false);usageBaseline=false;return;}
            if(!renderSubscribed){TrackRender(true);usageBaseline=false;ReadTest6Usage();return;}
            ReadTest6Usage();long now=Stopwatch.GetTimestamp();double seconds=(now-renderStart)/(double)Stopwatch.Frequency;double fps=seconds>0?renderCount/seconds:0;usageRender!.Text=T2("WPF frame cadence (estimate)","Cadenza fotogrammi WPF (stima)","Cadencia WPF (estimada)","Cadence WPF (estimation)","WPF-Bildrate (Schätzung)")+$": {fps:F0} FPS • "+(fps>0?$"{1000/fps:F1} ms":"—")+$" • WPF GPU Tier {RenderCapability.Tier>>16}";renderCount=0;renderStart=now;};
        void Sync(){
            if(body.IsVisible&&SettingsPanel.IsVisible&&IsVisible&&WindowState!=WindowState.Minimized){
                if(!usageTimer.IsEnabled){usageBaseline=false;usageProcess??=Process.GetCurrentProcess();if(InViewport()){TrackRender(true);ReadTest6Usage();}usageTimer.Start();}
            }else{usageTimer.Stop();TrackRender(false);usageBaseline=false;}
        }
        body.IsVisibleChanged+=(_,_)=>Sync();SettingsPanel.IsVisibleChanged+=(_,_)=>Sync();IsVisibleChanged+=(_,_)=>Sync();StateChanged+=(_,_)=>Sync();
        SettingsThemeBox.SelectionChanged+=(_,_)=>{cpuRing?.InvalidateVisual();ramRing?.InvalidateVisual();};
        Closed+=(_,_)=>{usageTimer.Stop();TrackRender(false);usageProcess?.Dispose();usageProcess=null;};
        RefreshTest6MeterLabels();Sync();return body;
    }
    private void RefreshTest6MeterLabels(){
        if(usageTitle==null)return;
        usageTitle.Text=T2("Performance monitor","Monitoraggio prestazioni","Monitor de rendimiento","Suivi des performances","Leistungsmonitor");
        usageCpu!.Text=T2("System CPU","CPU di sistema","CPU del sistema","CPU système","System-CPU");
        usageRam!.Text=T2("System RAM","RAM di sistema","RAM del sistema","RAM système","System-RAM");
        usageHub!.Text=T2("DJ RUSSO FX HUB usage","Consumo DJ RUSSO FX HUB","Uso de DJ RUSSO FX HUB","Utilisation de DJ RUSSO FX HUB","DJ RUSSO FX HUB Nutzung");
    }
    private void ReadTest6Usage(){
        try{
            var memory=new UsageMemory{Length=(uint)Marshal.SizeOf<UsageMemory>()};
            if(GlobalMemoryStatusEx(ref memory)&&memory.Total>0&&memory.Available<=memory.Total){
                double used=memory.Total-memory.Available,percent=100*used/memory.Total;
                ramRing!.ShowValue(percent);usageRamValue!.Text=$"{percent:F0}%";usageRamDetail!.Text=$"{used/1073741824d:F1} / {memory.Total/1073741824d:F1} GB";
            }
            if(usageProcess==null||!GetSystemTimes(out var idle,out var kernel,out var user))return;
            usageProcess.Refresh();var proc=usageProcess.TotalProcessorTime;long stamp=Stopwatch.GetTimestamp();
            if(usageBaseline&&kernel.Ticks>=prevKernel&&user.Ticks>=prevUser&&idle.Ticks>=prevIdle){
                double total=(kernel.Ticks-prevKernel)+(user.Ticks-prevUser),elapsed=(stamp-prevStamp)/(double)Stopwatch.Frequency;
                if(total>0&&elapsed>0){
                    double cpu=Math.Clamp(100*(total-(idle.Ticks-prevIdle))/total,0,100);
                    double hub=Math.Clamp(100*(proc-prevProcessCpu).TotalSeconds/elapsed/Environment.ProcessorCount,0,100);
                    cpuRing!.ShowValue(cpu);usageCpuValue!.Text=$"{cpu:F0}%";
                    usageHubValue!.Text=$"CPU {hub:F1}%   •   RAM {usageProcess.WorkingSet64/1048576d:F0} MB";
                }
            }
            prevIdle=idle.Ticks;prevKernel=kernel.Ticks;prevUser=user.Ticks;prevProcessCpu=proc;prevStamp=stamp;usageBaseline=true;
        }catch{usageCpuValue!.Text="—";usageHubValue!.Text="—";usageBaseline=false;}
    }
}
