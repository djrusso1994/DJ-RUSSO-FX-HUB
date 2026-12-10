using System.Linq;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private static string Test2BuildSuffix => HubBuildIdentity.IsTest?" · "+HubBuildIdentity.Label:LegacyBuildSuffix;
    private static string LegacyBuildSuffix =>
#if HUB_049_TEST39 || HUB_049_TEST38 || HUB_049_TEST37 || HUB_049_TEST36 || HUB_049_TEST35
        "";
#elif HUB_049_TEST34
        " TEST 34";
#elif HUB_049_TEST33
        " TEST 33";
#elif HUB_049_TEST32
        " TEST 32";
#elif HUB_049_TEST31
        " TEST 31";
#elif HUB_049_TEST30
        " TEST 30";
#elif HUB_049_TEST29
        " TEST 29";
#elif HUB_049_TEST28
        " TEST 28";
#elif HUB_049_TEST27
        " TEST 27";
#elif HUB_049_TEST26
        " TEST 26";
#elif HUB_049_TEST25
        " TEST 25";
#elif HUB_049_TEST24
        " TEST 24";
#elif HUB_049_TEST23
        " TEST 23";
#elif HUB_049_TEST22
        " TEST 22";
#elif HUB_049_TEST21
        " TEST 21";
#elif HUB_049_TEST20
        " TEST 20";
#elif HUB_049_TEST19
        " TEST 19";
#elif HUB_049_TEST18
        " TEST 18";
#elif HUB_049_TEST17
        " TEST 17";
#elif HUB_049_TEST16
        " TEST 16";
#elif HUB_049_TEST15
        " TEST 15";
#elif HUB_049_TEST14
        " TEST 14";
#elif HUB_049_TEST13
        " TEST 13";
#elif HUB_049_TEST12
        " TEST 12";
#elif HUB_049_TEST11
        " TEST 11";
#elif HUB_049_TEST10
        " TEST 10";
#elif HUB_049_TEST9
        " TEST 9";
#elif HUB_049_TEST8
        " TEST 8";
#elif HUB_049_TEST7
        " TEST 7";
#elif HUB_049_TEST6
        " TEST 6";
#elif HUB_049_TEST5
        " TEST 5";
#elif HUB_049_TEST4
        " TEST 4";
#elif HUB_049_TEST3
        " TEST 3";
#elif HUB_049_TEST2
        " TEST 2";
#elif HUB_049_TEST1
        " TEST 1";
#elif HUB_048_TEST20
        " TEST 20";
#elif HUB_048_TEST19
        " TEST 19";
#elif HUB_048_TEST18
        " TEST 18";
#elif HUB_048_TEST17
        " TEST 17";
#elif HUB_048_TEST16
        " TEST 16";
#elif HUB_048_TEST15
        " TEST 15";
#elif HUB_048_TEST14
        " TEST 14";
#elif HUB_048_TEST13
        " TEST 13";
#elif HUB_048_TEST12
        " TEST 12";
#elif HUB_048_TEST11
        " TEST 11";
#elif HUB_048_TEST10
        " TEST 10";
#elif HUB_048_TEST8
        " TEST 8";
#elif HUB_048_TEST7
        " TEST 7";
#elif HUB_048_TEST6
        " TEST 6";
#elif HUB_048_TEST5
        " TEST 5";
#elif HUB_048_TEST4
        " TEST 4";
#elif HUB_048_TEST3
        " TEST 3";
#elif HUB_048_TEST2
        " TEST 2";
#elif HUB_048_TEST1
        " TEST 1";
#elif HUB_TEST11
        " TEST 11";
#elif HUB_TEST10
        " TEST 10";
#elif HUB_TEST9
        " TEST 9";
#elif HUB_TEST8
        " TEST 8";
#elif HUB_TEST7
        " TEST 7";
#elif HUB_TEST6
        " TEST 6";
#elif HUB_TEST5
        " TEST 5";
#elif HUB_TEST4
        " TEST 4";
#elif HUB_TEST3
        " TEST 3";
#elif HUB_TEST2
        " TEST 2";
#else
        "";
#endif
    private Forms.NotifyIcon? trayIcon;
    private System.Drawing.Icon? trayArtwork;
    private bool allowExit, minimizeToTray, traySettingsLoading, bulkBusy;
    private int closePreference;
    private ComboBox? closeModeBox;
    private CheckBox? minimizeCheck, maximizeStartupCheck, welcomeWaveCheck;
    private bool maximizeOnStartup=true, welcomeWaveEnabled=true;
    private string StartupPrefsPath => Path.Combine(Path.GetDirectoryName(PrefPath)!, "startup-display.txt");
    private void SaveStartupDisplay(){if(HubPerformanceTrace.Auto)return;try{Directory.CreateDirectory(Path.GetDirectoryName(StartupPrefsPath)!);File.WriteAllText(StartupPrefsPath,(maximizeOnStartup?"1":"0")+"|"+(welcomeWaveEnabled?"1":"0"));}catch{}}
    private string TrayPath => Path.Combine(Path.GetDirectoryName(PrefPath)!, "tray-settings.txt");
    private string T2(params string[] values) => values[Index];

    private void InitializeTest2(){
        try{
            var v=File.ReadAllText(TrayPath).Split('|');
            if(v.Length==2 && int.TryParse(v[0],out int p) && p>=0 && p<=2){closePreference=p;minimizeToTray=v[1]=="1";}
        }catch{}
        try{
            var display=File.ReadAllText(StartupPrefsPath).Split('|');
            if(display.Length==2){maximizeOnStartup=display[0]!="0";welcomeWaveEnabled=display[1]!="0";}
        }catch{}
        ClickParticles.Register();
        if(SettingsPanel.Child is StackPanel settings){
            var panel=new StackPanel{Margin=new Thickness(0,12,0,0)};
            minimizeCheck=new CheckBox{IsChecked=minimizeToTray,Margin=new Thickness(0,0,0,8)};
            minimizeCheck.SetResourceReference(Control.ForegroundProperty,"FgBrush");
            minimizeCheck.Checked+=(_,_)=>SaveTrayControls();
            minimizeCheck.Unchecked+=(_,_)=>SaveTrayControls();
            closeModeBox=new ComboBox{Width=280,HorizontalAlignment=HorizontalAlignment.Left};
            closeModeBox.SelectionChanged+=(_,_)=>SaveTrayControls();
            maximizeStartupCheck=new CheckBox{IsChecked=maximizeOnStartup,Margin=new Thickness(0,0,0,12)};
            welcomeWaveCheck=new CheckBox{IsChecked=welcomeWaveEnabled,Margin=new Thickness(0,0,0,12)};
            foreach(var check in new[]{maximizeStartupCheck,welcomeWaveCheck}){
                StyleRememberCheck(check);
                check.SetResourceReference(Control.ForegroundProperty,"FgBrush");
                check.Checked+=(_,_)=>{maximizeOnStartup=maximizeStartupCheck.IsChecked==true;welcomeWaveEnabled=welcomeWaveCheck.IsChecked==true;SaveStartupDisplay();};
                check.Unchecked+=(_,_)=>{maximizeOnStartup=maximizeStartupCheck.IsChecked==true;welcomeWaveEnabled=welcomeWaveCheck.IsChecked==true;SaveStartupDisplay();};
                panel.Children.Add(check);
            }
            panel.Children.Add(minimizeCheck);panel.Children.Add(closeModeBox);
            settings.Children.Insert(Math.Min(3,settings.Children.Count),panel);
            RefreshTrayPreferences();
        }
        try{
            trayArtwork=System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ??
                (System.Drawing.Icon)System.Drawing.SystemIcons.Application.Clone();
            trayIcon=new Forms.NotifyIcon{Icon=trayArtwork,Text="DJ RUSSO FX HUB",Visible=false};
            trayIcon.DoubleClick+=(_,_)=>Dispatcher.BeginInvoke(new Action(RestoreFromTray));
            var menu=new Forms.ContextMenuStrip();
            var restore=new Forms.ToolStripMenuItem();var exit=new Forms.ToolStripMenuItem();
            menu.Items.Add(restore);menu.Items.Add(exit);
            menu.Opening+=(_,_)=>{
                restore.Text=T2("Open FX HUB","Apri FX HUB","Abrir FX HUB","Ouvrir FX HUB","FX HUB öffnen");
                exit.Text=T2("Exit","Esci","Salir","Quitter","Beenden");
            };
            restore.Click+=(_,_)=>Dispatcher.BeginInvoke(new Action(RestoreFromTray));
            exit.Click+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(OperationBusy){RestoreFromTray();NotifyBusyIfNeeded();return;}allowExit=true;Close();}));
            trayIcon.ContextMenuStrip=menu;
        }catch{trayIcon?.Dispose();trayIcon=null;trayArtwork?.Dispose();trayArtwork=null;}
        Closing+=Test2Closing;
        StateChanged+=(_,_)=>{if(trayIcon!=null && minimizeToTray && WindowState==WindowState.Minimized && !bulkBusy)Dispatcher.BeginInvoke(new Action(HideInTray));};
        Closed+=(_,_)=>{if(trayIcon!=null){trayIcon.Visible=false;trayIcon.ContextMenuStrip?.Dispose();trayIcon.Dispose();}trayArtwork?.Dispose();};
    }
    private void SaveTrayControls(){
        if(traySettingsLoading || minimizeCheck==null || closeModeBox==null || closeModeBox.SelectedIndex<0)return;
        minimizeToTray=minimizeCheck.IsChecked==true;closePreference=closeModeBox.SelectedIndex;SaveTrayPreference();
    }
    private void SaveTrayPreference(){
        if(HubPerformanceTrace.Auto)return;
        try{Directory.CreateDirectory(Path.GetDirectoryName(TrayPath)!);File.WriteAllText(TrayPath,closePreference+"|"+(minimizeToTray?"1":"0"));}catch{}
    }
    private void RefreshTrayPreferences(){
        if(minimizeCheck==null || closeModeBox==null)return;
        traySettingsLoading=true;
        try{
            if(maximizeStartupCheck!=null)maximizeStartupCheck.Content=T2("Start HUB maximized","Avvia HUB massimizzato","Iniciar HUB maximizado","Démarrer HUB maximisé","HUB maximiert starten");
            if(welcomeWaveCheck!=null)welcomeWaveCheck.Content=T2("Startup card animation","Animazione iniziale dei riquadri","Animación inicial de tarjetas","Animation des cartes au démarrage","Kartenanimation beim Start");
            minimizeCheck.Content=T2("Minimize to notification area","Minimizza nell’area di notifica","Minimizar a la bandeja","Réduire dans la zone de notification","In den Infobereich minimieren");
            closeModeBox.ItemsSource=new[]{
                T2("On close: ask every time","Chiedi sempre","Al cerrar: preguntar","À la fermeture : demander","Beim Schließen: fragen"),
                T2("On close: keep in tray","Riduci nell’area di notifica","Al cerrar: mantener en bandeja","À la fermeture : garder en notification","Beim Schließen: im Infobereich behalten"),
                T2("On close: exit","Chiudi completamente","Al cerrar: salir","À la fermeture : quitter","Beim Schließen: beenden")};
            closeModeBox.SelectedIndex=closePreference;minimizeCheck.IsChecked=minimizeToTray;
        }finally{traySettingsLoading=false;}
    }
    private void HideInTray(){
        if((bulkBusy&&!HubBuildIdentity.IsTest)||HubPerformanceTrace.Auto)return;
        if(trayIcon==null){WindowState=WindowState.Minimized;return;}
        trayIcon.Visible=true;Hide();
    }
    private void RestoreFromTray(){Show();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;Activate();if(trayIcon!=null)trayIcon.Visible=false;}
    private void Test2Closing(object? sender,CancelEventArgs e){
        if(HubPerformanceTrace.Auto&&!allowExit){e.Cancel=true;return;}
        if(OperationBusy){e.Cancel=true;NotifyBusyIfNeeded();return;}
        if(allowExit || trayIcon==null || closePreference==2)return;
        int choice=closePreference;
        if(choice==0){
            var dlg=Test2Window(T2("Close FX HUB","Chiudi FX HUB","Cerrar FX HUB","Fermer FX HUB","FX HUB schließen"),560);
            var stack=new StackPanel{Margin=new Thickness(22)};
            stack.Children.Add(Test2Text(T2("Keep FX HUB in the notification area or exit?","Mantieni FX HUB nella system tray o esci completamente?","¿Mantener FX HUB en la bandeja o salir?","Garder FX HUB dans la zone de notification ou quitter ?","FX HUB im Infobereich behalten oder beenden?"),18,true));
            var remember=new CheckBox{Content=T2("Remember my choice","Ricorda la mia scelta","Recordar mi elección","Mémoriser mon choix","Auswahl merken"),Margin=new Thickness(0,15,0,10),Foreground=(Brush)FindResource("FgBrush")};
            StyleRememberCheck(remember);
            stack.Children.Add(remember);
            var buttons=new UniformGrid{Columns=3};
            void Add(string label,int selected){
                var b=TrayActionButton(label,selected);
                b.Click+=async (_,_)=>{if(!buttons.IsEnabled)return;buttons.IsEnabled=false;choice=selected;await FadeClose(dlg);};
                buttons.Children.Add(b);
            }
            Add(T2("Keep in tray","Riduci nella tray","Mantener en bandeja","Garder en notification","Im Infobereich behalten"),1);
            Add(T2("Exit","Esci","Salir","Quitter","Beenden"),2);
            Add(T2("Cancel","Annulla","Cancelar","Annuler","Abbrechen"),0);
            stack.Children.Add(buttons);dlg.Content=Test2Frame(stack);GlassModal.ShowDialog(dlg);
            if(choice!=0 && remember.IsChecked==true){closePreference=choice;SaveTrayPreference();RefreshTrayPreferences();}
        }
        if(choice==2)return;
        e.Cancel=true;if(choice==1)Dispatcher.BeginInvoke(new Action(HideInTray));
    }
    private Window Test2Window(string title,double width){var dialog=new Window{Title=title,Owner=this,Width=width,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,AllowsTransparency=true,Background=Brushes.Transparent,FontFamily=FontFamily,UseLayoutRounding=true,SnapsToDevicePixels=true};dialog.Resources.MergedDictionaries.Add(Resources);return dialog;}
    private Border Test2Frame(UIElement child)=>new Border{Child=new System.Windows.Documents.AdornerDecorator{Child=child},Background=GlassModal.ReadableSurface(this),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1.5),CornerRadius=new CornerRadius(12)};
    private TextBlock Test2Text(string text,double size,bool heading=false)=>new TextBlock{Text=text,FontFamily=(FontFamily)System.Windows.Application.Current.FindResource("HubUiFont"),FontSize=size,TextWrapping=TextWrapping.Wrap,FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,Foreground=(Brush)FindResource(heading?"SecondaryBrush":"FgBrush")};
    private Button Test2Button(string label)=>new Button{Content=label,Style=(Style)FindResource("WindowControlButton"),MinHeight=36,Padding=new Thickness(11,5,11,5),Margin=new Thickness(0,5,8,0),Foreground=(Brush)FindResource("FgBrush"),Background=(Brush)FindResource("CardFillBrush"),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1),Cursor=Cursors.Hand};
    // Eleven physical packages, thirteen tools. No simulated progress.
    private void RunBulkProgress(bool removal,Action<Action<string>> operation,Func<bool> allSuccessful,bool simulation=false){
        using var trace=HubPerformanceTrace.Measure(simulation?"operation.bulk.simulated.total":removal?"operation.bulk.remove.total":"operation.bulk.install.total");
        string traceName=simulation?"operation.bulk.simulated":removal?"operation.bulk.remove":"operation.bulk.install";HubPerformanceTrace.Mark(traceName+".begin");
        if(bulkBusy)throw new InvalidOperationException("Bulk operation already running.");
        bulkBusy=true;
        try{
            var title=removal?T2("Removing packages","Rimozione in corso","Eliminando paquetes","Suppression en cours","Pakete werden entfernt"):T2("Installing packages","Installazione in corso","Instalando paquetes","Installation en cours","Pakete werden installiert");
            if(simulation)title="DIAGNOSTIC • SIMULATION";
            var dlg=Test2Window(title,470);
            var stack=new StackPanel{Margin=new Thickness(24)};
            stack.Children.Add(Test2Text(title,20,true));
            var percent=Test2Text("0%",36,true);percent.Margin=new Thickness(0,12,0,8);percent.TextAlignment=TextAlignment.Center;stack.Children.Add(percent);
            var bar=new NeonProgressBar{Minimum=0,Maximum=11,Value=0,Height=12,Margin=new Thickness(0,0,0,16),Background=(Brush)FindResource("SidebarBrush"),Foreground=new LinearGradientBrush(((SolidColorBrush)FindResource("SecondaryBrush")).Color,((SolidColorBrush)FindResource("AccentBrush")).Color,0)};
            stack.Children.Add(bar);
            void UpdateBar(double value){
                double from=bar.Value;
                bar.BeginAnimation(ProgressBar.ValueProperty,null);
                bar.Value=value;
                bar.BeginAnimation(ProgressBar.ValueProperty,new System.Windows.Media.Animation.DoubleAnimation(from,value,TimeSpan.FromMilliseconds(160)){
                    FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop,
                    EasingFunction=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut}});
            }
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            var current=Test2Text(T2("Preparing…","Preparazione…","Preparando…","Préparation…","Vorbereitung…"),16,true);
            var icon=new ContentControl{Margin=new Thickness(0,0,10,0)};row.Children.Add(icon);row.Children.Add(current);stack.Children.Add(row);
            var count=Test2Text("0 / 11",12);count.Margin=new Thickness(0,10,0,0);stack.Children.Add(count);
            stack.Children.Add(Test2Text(T2("Processed packages • see final report for results","Pacchetti elaborati • gli esiti saranno nel riepilogo","Paquetes procesados • consulte el informe final","Paquets traités • voir le rapport final","Bearbeitete Pakete • Ergebnisse im Abschlussbericht"),12));
            dlg.Content=Test2Frame(stack);
            bool finished=false;Exception? failure=null;int started=0;string? lastPackage=null;
            dlg.Closing+=(_,e)=>{if(!finished)e.Cancel=true;};
            dlg.Loaded+=async (_,_)=>{
                try{
                    await Task.Run(()=>{
                        try{operation(name=>{
                            if(lastPackage!=null)HubPerformanceTrace.Mark(lastPackage+".end");
                            lastPackage="operation.package."+name.ToLowerInvariant().Replace(" ","-");HubPerformanceTrace.Mark(lastPackage+".begin");
                            Dispatcher.Invoke(()=>{
                        using var progressTrace=HubPerformanceTrace.Measure("operation.bulk.progress.ui");
                        int done=started++;HubPerformanceTrace.Metric("operation.bulk.step",done+1);
                        UpdateBar(done);percent.Text=(done*100/11)+"%";count.Text=done+" / 11";current.Text=name;
                        icon.Content=NeonDialog.CreateProductIcon(name.StartsWith("VST3",StringComparison.Ordinal)?"FX SHELL":name,(Brush)FindResource("BgBrush"),(Brush)FindResource("SecondaryBrush"));
                            });
                        });}finally{if(lastPackage!=null)HubPerformanceTrace.Mark(lastPackage+".end");}
                    });
                    UpdateBar(11);percent.Text="100%";count.Text="11 / 11";
                    current.Text=T2("Processing complete","Elaborazione completata","Procesamiento completo","Traitement terminé","Bearbeitung abgeschlossen");
                    if(allSuccessful())await CompleteNeonProgress(bar);else await Task.Delay(350);
                }catch(Exception ex){failure=ex;}
                finally{finished=true;dlg.Close();}
            };
            GlassModal.ShowDialog(dlg,canClose:false);if(failure!=null)throw failure;
        }finally{bulkBusy=false;HubPerformanceTrace.Mark(traceName+".end");}
    }
}

internal static class ClickParticles
{
    private static bool registered;
    private static readonly ConditionalWeakTable<FrameworkElement,HoverStamp> stamps=new();
    internal static double Intensity=20;
    private sealed class HoverStamp{public long Last; }
    public static void Register(){
        if(registered)return;registered=true;
        var handler=new MouseEventHandler(OnEnter);
        foreach(var type in new[]{typeof(ButtonBase),typeof(Border),typeof(ComboBox),typeof(ComboBoxItem),typeof(ListBoxItem),typeof(MenuItem),typeof(Slider),typeof(TextBox),typeof(TabItem)})
            EventManager.RegisterClassHandler(type,Mouse.MouseEnterEvent,handler,true);
    }
    private static void OnEnter(object sender,MouseEventArgs e){
        if(sender is not FrameworkElement el || !el.IsEnabled || !el.IsVisible || !el.IsMouseOver)return;
        if(el is Border && el.Cursor!=Cursors.Hand)return;
        if(el is Thumb || el is RepeatButton)return;
        Hover(el);
    }
    internal static void Hover(FrameworkElement el){
        using var trace=HubPerformanceTrace.Measure("particles.hover.schedule");
        var window=Window.GetWindow(el);
        if(Application.Current.MainWindow is MainWindow hub && (hub.GraphicsProfile==0||!hub.GraphicsActive||(ReferenceEquals(window,hub)&&!hub.GraphicsMotionActive)))return;
        if(window!=null&&GlassModal.IsBlurred(window))return;
        if(Intensity<=0 || window?.WindowState==WindowState.Minimized || !el.IsVisible || !el.IsEnabled || el.ActualWidth<8 || el.ActualHeight<5)return;
        var stamp=stamps.GetValue(el,_=>new HoverStamp());long now=Environment.TickCount64;
        if(now-stamp.Last<350)return;stamp.Last=now;
        (Application.Current.MainWindow as MainWindow)?.NoteSeasonalHover();
        var layer=AdornerLayer.GetAdornerLayer(el);if(layer==null)return;
        try{
            var owner=window??Application.Current.MainWindow;
            var a=(owner?.TryFindResource("SecondaryBrush") as SolidColorBrush)?.Color??Color.FromRgb(125,239,255);
            var b=(owner?.TryFindResource("AccentBrush") as SolidColorBrush)?.Color??Color.FromRgb(163,106,255);
            var sparkle=new PerimeterSpark(el,layer,a,b);layer.Add(sparkle);sparkle.Start();
        }catch{}
    }
    private static SolidColorBrush FrozenParticleBrush(Color color,double opacity){
        var brush=new SolidColorBrush(color){Opacity=opacity};brush.Freeze();return brush;
    }
    private static Pen FrozenParticlePen(Color color,double opacity,double width){
        var pen=new Pen(FrozenParticleBrush(color,opacity),width);pen.Freeze();return pen;
    }
    private static readonly Brush ParticleCore=FrozenParticleBrush(Colors.White,.8);
    // Keep the same line/glow colors and fade, without a separate opacity group
    // for every moving particle. Quantize only alpha to 32 levels.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pen,Pen?[]> fadedPens=new();
    private static readonly Brush[] fadedCores=Enumerable.Range(0,33).Select(i=>(Brush)FrozenParticleBrush(Colors.White,.8*i/32d)).ToArray();
    private static Pen FadedPen(Pen original,int alpha){
        var cache=fadedPens.GetValue(original,_=>new Pen?[33]);
        if(cache[alpha]!=null)return cache[alpha]!;
        var brush=(SolidColorBrush)original.Brush.Clone();brush.Opacity*=alpha/32d;brush.Freeze();
        var pen=new Pen(brush,original.Thickness);pen.Freeze();cache[alpha]=pen;return pen;
    }
    // Reuse the same frozen pens across hover bursts instead of allocating
    // two brushes and two pens for every particle on each pointer entry.
    private static (Color A,Color B) paletteKey;
    private static (Pen Glow,Pen Line)[,]? palettePens;
    private static (Pen Glow,Pen Line)[,] Pens(Color a,Color b){
        if(palettePens!=null&&paletteKey==(a,b))return palettePens;
        var colors=new[]{Colors.White,a,b};
        var pens=new (Pen Glow,Pen Line)[3,13];
        for(int c=0;c<3;c++)for(int i=0;i<13;i++){
            double radius=.8+i*1.6/12;
            pens[c,i]=(FrozenParticlePen(colors[c],.16,radius*4),FrozenParticlePen(colors[c],.9,radius));
        }
        paletteKey=(a,b);palettePens=pens;return pens;
    }
    private static readonly System.Collections.Generic.List<PerimeterSpark> activeSparks=new();
    private static void TrackSpark(PerimeterSpark spark){
        // Keep the latest full-quality effects; prevent a rapid traversal
        // of a menu from leaving an unbounded trail of obsolete animations.
        int same=0;
        for(int i=activeSparks.Count-1;i>=0;i--)
            if(ReferenceEquals(activeSparks[i].Owner,spark.Owner)&&++same>=4)activeSparks[i].Stop();
        activeSparks.Add(spark);
    }
    private sealed class PerimeterSpark:AnimatedDrawingAdorner{
        private readonly AdornerLayer layer;
        private readonly (Point start,Vector direction,double radius,Pen glow,Pen line,double life)[] dots;
        private readonly Stopwatch clock=new();
        private IDisposable? motion;
        internal Window? Owner {get;}
        private bool stopped;
        public PerimeterSpark(FrameworkElement el,AdornerLayer layer,Color a,Color b):base(el){
            this.layer=layer;IsHitTestVisible=false;Owner=Window.GetWindow(el);
            var pens=Pens(a,b);
            double w=el.ActualWidth,h=el.ActualHeight;int n=Math.Max(1,(int)(Math.Clamp((int)((w+h)/6),16,76)*Intensity/100*(Application.Current.MainWindow is MainWindow hub&&hub.GraphicsProfile==2?1:.6)));
            dots=new (Point,Vector,double,Pen,Pen,double)[n];
            for(int i=0;i<n;i++){
                double u=Random.Shared.NextDouble(),v=Random.Shared.NextDouble(),speed=10+v*27;
                var point=(i%4) switch{0=>new Point(u*w,0),1=>new Point(w,u*h),2=>new Point(u*w,h),_=>new Point(0,u*h)};
                var direction=(i%4) switch{0=>new Vector((v-.5)*24,-speed),1=>new Vector(speed,(v-.5)*24),2=>new Vector((v-.5)*24,speed),_=>new Vector(-speed,(v-.5)*24)};
                if(i%3==0){point=new Point(u*w,v*h);direction=new Vector((u-.5)*25,(v-.5)*25);}
                double radius=.8+v*1.6;
                var pen=pens[i%4==0?0:i%3==0?2:1,Math.Clamp((int)Math.Round(v*12),0,12)];
                dots[i]=(point,direction,radius,pen.Glow,pen.Line,.65+u*.58);
            }
        }
        private void Step(){
            if(clock.Elapsed.TotalSeconds>=1.25||!AdornedElement.IsVisible||Owner?.WindowState==WindowState.Minimized||(Owner!=null&&GlassModal.IsBlurred(Owner))||Application.Current.MainWindow is MainWindow hub&&hub.GraphicsProfile==0)Stop();
            else Redraw();
        }
        internal void Stop(){
            if(stopped)return;stopped=true;
            motion?.Dispose();motion=null;activeSparks.Remove(this);layer.Remove(this);
        }
        public void Start(){TrackSpark(this);clock.Start();motion=UiAnimationClock.Start(Step,33);Redraw();}
        protected override void DrawFrame(DrawingContext dc){
            using var trace=HubPerformanceTrace.Measure("particles.draw");
            double t=clock.Elapsed.TotalSeconds;
            foreach(var p in dots){
                double alpha=Math.Max(0,1-t/p.life);if(alpha<=0)continue;
                Point q=p.start+p.direction*t;Point tail=q-p.direction*.15;
                int opacity=Math.Clamp((int)Math.Round(alpha*32),0,32);if(opacity==0)continue;
                dc.DrawLine(FadedPen(p.glow,opacity),tail,q);
                dc.DrawLine(FadedPen(p.line,opacity),tail,q);
                dc.DrawEllipse(fadedCores[opacity],null,q,p.radius*.5,p.radius*.5);
            }
        }
    }
    internal static void Completion(FrameworkElement target){
        if(Application.Current.MainWindow is MainWindow hub && (!hub.GraphicsActive||hub.GraphicsProfile==0))return;
        var layer=AdornerLayer.GetAdornerLayer(target);
        if(layer==null)return;
        try{var burst=new Burst(target,layer,new Point(target.ActualWidth*.5,target.ActualHeight*.5),Color.FromRgb(65,235,150),Color.FromRgb(174,255,218));layer.Add(burst);burst.Start();}catch{}
    }
    private sealed class Burst:AnimatedDrawingAdorner{
        private readonly AdornerLayer layer;private readonly Point origin;
        private readonly (double angle,double speed,double radius,Brush glow,Brush core)[] particles=new (double,double,double,Brush,Brush)[20];
        private readonly Stopwatch clock=new();
        private IDisposable? motion;
        public Burst(UIElement adorned,AdornerLayer layer,Point origin,Color a,Color b):base(adorned){
            this.layer=layer;this.origin=origin;IsHitTestVisible=false;
            var aGlow=FrozenParticleBrush(a,.32);var bGlow=FrozenParticleBrush(b,.32);
            var aCore=FrozenParticleBrush(a,1);var bCore=FrozenParticleBrush(b,1);
            for(int i=0;i<particles.Length;i++)particles[i]=(i*Math.PI*2/particles.Length+Random.Shared.NextDouble()*.35,24+Random.Shared.NextDouble()*53,1.5+Random.Shared.NextDouble()*2.2,i%3==0?bGlow:aGlow,i%3==0?bCore:aCore);
        }
        private void Step(){
            if(clock.ElapsedMilliseconds>=850||!IsVisible||Window.GetWindow(AdornedElement)?.WindowState==WindowState.Minimized){motion?.Dispose();motion=null;layer.Remove(this);}
            else Redraw();
        }
        public void Start(){clock.Start();motion=UiAnimationClock.Start(Step,16);Redraw();}
        protected override void DrawFrame(DrawingContext dc){
            double t=Math.Clamp(clock.Elapsed.TotalMilliseconds/850.0,0,1),distance=1-Math.Pow(1-t,2);
            foreach(var p in particles){
                var point=new Point(origin.X+Math.Cos(p.angle)*p.speed*distance,origin.Y+Math.Sin(p.angle)*p.speed*distance);
                double opacity=(1-t)*(1-t),size=p.radius*(1-.55*t);
                dc.PushOpacity(opacity);
                dc.DrawEllipse(p.glow,null,point,size*3.2,size*3.2);
                dc.DrawEllipse(p.core,null,point,size,size);
                dc.Pop();
            }
        }
    }
}
