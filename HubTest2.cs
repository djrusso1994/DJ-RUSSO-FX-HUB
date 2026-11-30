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
    private static string Test2BuildSuffix =>
#if HUB_TEST3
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
    private CheckBox? minimizeCheck;
    private string TrayPath => Path.Combine(Path.GetDirectoryName(PrefPath)!, "tray-settings.txt");
    private string T2(params string[] values) => values[Index];

    private void InitializeTest2(){
        try{
            var v=File.ReadAllText(TrayPath).Split('|');
            if(v.Length==2 && int.TryParse(v[0],out int p) && p>=0 && p<=2){closePreference=p;minimizeToTray=v[1]=="1";}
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
            exit.Click+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{allowExit=true;Close();}));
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
        try{Directory.CreateDirectory(Path.GetDirectoryName(TrayPath)!);File.WriteAllText(TrayPath,closePreference+"|"+(minimizeToTray?"1":"0"));}catch{}
    }
    private void RefreshTrayPreferences(){
        if(minimizeCheck==null || closeModeBox==null)return;
        traySettingsLoading=true;
        try{
            minimizeCheck.Content=T2("Minimize to notification area","Riduci nella system tray","Minimizar a la bandeja","Réduire dans la zone de notification","In den Infobereich minimieren");
            closeModeBox.ItemsSource=new[]{
                T2("On close: ask every time","Alla chiusura: chiedi sempre","Al cerrar: preguntar","À la fermeture : demander","Beim Schließen: fragen"),
                T2("On close: keep in tray","Alla chiusura: riduci nella tray","Al cerrar: mantener en bandeja","À la fermeture : garder en notification","Beim Schließen: im Infobereich behalten"),
                T2("On close: exit","Alla chiusura: esci","Al cerrar: salir","À la fermeture : quitter","Beim Schließen: beenden")};
            closeModeBox.SelectedIndex=closePreference;minimizeCheck.IsChecked=minimizeToTray;
        }finally{traySettingsLoading=false;}
    }
    private void HideInTray(){
        if(bulkBusy)return;
        if(trayIcon==null){WindowState=WindowState.Minimized;return;}
        trayIcon.Visible=true;Hide();
    }
    private void RestoreFromTray(){Show();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;Activate();if(trayIcon!=null)trayIcon.Visible=false;}
    private void Test2Closing(object? sender,CancelEventArgs e){
        if(OperationBusy&&!allowExit){e.Cancel=true;return;}
        if(allowExit || trayIcon==null || closePreference==2)return;
        int choice=closePreference;
        if(choice==0){
            var dlg=Test2Window(T2("Close FX HUB","Chiudi FX HUB","Cerrar FX HUB","Fermer FX HUB","FX HUB schließen"),560);
            var stack=new StackPanel{Margin=new Thickness(22)};
            stack.Children.Add(Test2Text(T2("Keep FX HUB in the notification area or exit?","Mantieni FX HUB nella system tray o esci completamente?","¿Mantener FX HUB en la bandeja o salir?","Garder FX HUB dans la zone de notification ou quitter ?","FX HUB im Infobereich behalten oder beenden?"),17,true));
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
            stack.Children.Add(buttons);dlg.Content=Test2Frame(stack);FadeOpen(dlg);dlg.ShowDialog();
            if(choice!=0 && remember.IsChecked==true){closePreference=choice;SaveTrayPreference();RefreshTrayPreferences();}
        }
        if(choice==2)return;
        e.Cancel=true;if(choice==1)Dispatcher.BeginInvoke(new Action(HideInTray));
    }
    private Window Test2Window(string title,double width)=>new Window{Title=title,Owner=this,Width=width,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,AllowsTransparency=true,Background=Brushes.Transparent};
    private Border Test2Frame(UIElement child)=>new Border{Child=child,Background=(Brush)FindResource("PanelBrush"),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1.5),CornerRadius=new CornerRadius(12)};
    private TextBlock Test2Text(string text,double size,bool heading=false)=>new TextBlock{Text=text,FontSize=size,TextWrapping=TextWrapping.Wrap,FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,Foreground=(Brush)FindResource(heading?"SecondaryBrush":"FgBrush")};
    private Button Test2Button(string label)=>new Button{Content=label,Style=(Style)FindResource("WindowControlButton"),MinHeight=36,Padding=new Thickness(11,5,11,5),Margin=new Thickness(0,5,8,0),Foreground=(Brush)FindResource("FgBrush"),Background=(Brush)FindResource("CardFillBrush"),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1),Cursor=Cursors.Hand};
    // Ten physical packages, twelve tools. No simulated progress.
    private void RunBulkProgress(bool removal,Action<Action<string>> operation,Func<bool> allSuccessful){
        if(bulkBusy)throw new InvalidOperationException("Bulk operation already running.");
        bulkBusy=true;
        try{
            var title=removal?T2("Removing packages","Rimozione in corso","Eliminando paquetes","Suppression en cours","Pakete werden entfernt"):T2("Installing packages","Installazione in corso","Instalando paquetes","Installation en cours","Pakete werden installiert");
            var dlg=Test2Window(title,470);
            var stack=new StackPanel{Margin=new Thickness(24)};
            stack.Children.Add(Test2Text(title,19,true));
            var percent=Test2Text("0%",36,true);percent.Margin=new Thickness(0,12,0,8);percent.TextAlignment=TextAlignment.Center;stack.Children.Add(percent);
            var bar=new NeonProgressBar{Minimum=0,Maximum=10,Value=0,Height=12,Margin=new Thickness(0,0,0,16),Background=(Brush)FindResource("SidebarBrush"),Foreground=new LinearGradientBrush(((SolidColorBrush)FindResource("SecondaryBrush")).Color,((SolidColorBrush)FindResource("AccentBrush")).Color,0)};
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
            var current=Test2Text(T2("Preparing…","Preparazione…","Preparando…","Préparation…","Vorbereitung…"),15,true);
            var icon=new ContentControl{Margin=new Thickness(0,0,10,0)};row.Children.Add(icon);row.Children.Add(current);stack.Children.Add(row);
            var count=Test2Text("0 / 10",12);count.Margin=new Thickness(0,10,0,0);stack.Children.Add(count);
            stack.Children.Add(Test2Text(T2("Processed packages • see final report for results","Pacchetti elaborati • gli esiti saranno nel riepilogo","Paquetes procesados • consulte el informe final","Paquets traités • voir le rapport final","Bearbeitete Pakete • Ergebnisse im Abschlussbericht"),12));
            dlg.Content=Test2Frame(stack);
            bool finished=false;Exception? failure=null;int started=0;
            dlg.Closing+=(_,e)=>{if(!finished)e.Cancel=true;};
            dlg.Loaded+=async (_,_)=>{
                try{
                    await Task.Run(()=>operation(name=>Dispatcher.Invoke(()=>{
                        int done=started++;
                        UpdateBar(done);percent.Text=(done*10)+"%";count.Text=done+" / 10";current.Text=name;
                        icon.Content=NeonDialog.CreateProductIcon(name,(Brush)FindResource("BgBrush"),(Brush)FindResource("SecondaryBrush"));
                    })));
                    UpdateBar(10);percent.Text="100%";count.Text="10 / 10";
                    current.Text=T2("Processing complete","Elaborazione completata","Procesamiento completo","Traitement terminé","Bearbeitung abgeschlossen");
                    if(allSuccessful())await CompleteNeonProgress(bar);else await Task.Delay(350);
                }catch(Exception ex){failure=ex;}
                finally{finished=true;dlg.Close();}
            };
            dlg.ShowDialog();if(failure!=null)throw failure;
        }finally{bulkBusy=false;}
    }
}

internal static class ClickParticles
{
    private static bool registered;
    private static readonly ConditionalWeakTable<MouseButtonEventArgs,object> handled=new();
    private static readonly object marker=new();
    public static void Register(){
        if(registered)return;registered=true;
        var handler=new MouseButtonEventHandler(OnPress);
        foreach(var type in new[]{typeof(Window),typeof(ButtonBase),typeof(ComboBox),typeof(ComboBoxItem),typeof(ListBoxItem),typeof(MenuItem)})
            EventManager.RegisterClassHandler(type,Mouse.PreviewMouseDownEvent,handler,true);
    }
    private static DependencyObject? Parent(DependencyObject node)=>node is Visual || node is System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(node):node is FrameworkContentElement content?content.Parent:LogicalTreeHelper.GetParent(node);
    private static void OnPress(object sender,MouseButtonEventArgs e){
        if(e.ChangedButton!=MouseButton.Left || handled.TryGetValue(e,out _) || e.OriginalSource is not DependencyObject source)return;
        FrameworkElement? target=null;
        for(var node=source;node!=null;node=Parent(node)){
            if(node is FrameworkElement el && el.IsEnabled && (el is ButtonBase || el is ComboBox || el is ComboBoxItem || el is ListBoxItem || el is MenuItem || el.Cursor==Cursors.Hand)){target=el;break;}
            if(node is Hyperlink link && link.Parent is FrameworkElement parent){target=parent;break;}
        }
        if(target==null || !target.IsVisible)return;
        var root=Window.GetWindow(target)?.Content as UIElement;
        var layer=root!=null?AdornerLayer.GetAdornerLayer(root):null;
        if(layer==null || root==null || PresentationSource.FromVisual(root)!=PresentationSource.FromVisual(target)){
            root=target;layer=AdornerLayer.GetAdornerLayer(target);
            if(layer!=null){
                // Use the popup decorator's content so particles can extend beyond the clicked item.
                for(var node=Parent(target);node!=null;node=Parent(node)){
                    if(node is AdornerDecorator decorator && decorator.Child is UIElement child){root=child;break;}
                }
            }
        }
        if(layer==null || root==null)return;
        try{
            var theme=Window.GetWindow(target)??Application.Current.MainWindow;
            var a=(theme?.TryFindResource("SecondaryBrush") as SolidColorBrush)?.Color??Color.FromRgb(125,239,255);
            var b=(theme?.TryFindResource("AccentBrush") as SolidColorBrush)?.Color??Color.FromRgb(163,106,255);
            var burst=new Burst(root,layer,e.GetPosition(root),a,b);
            layer.Add(burst);handled.Add(e,marker);burst.Start();
        }catch{}
    }
    internal static void Completion(FrameworkElement target){
        var layer=AdornerLayer.GetAdornerLayer(target);
        if(layer==null)return;
        try{var burst=new Burst(target,layer,new Point(target.ActualWidth*.5,target.ActualHeight*.5),Color.FromRgb(65,235,150),Color.FromRgb(174,255,218));layer.Add(burst);burst.Start();}catch{}
    }
    private sealed class Burst:Adorner{
        private readonly AdornerLayer layer;private readonly Point origin;
        private readonly (double angle,double speed,double radius,Color color)[] particles=new (double,double,double,Color)[20];
        private readonly Stopwatch clock=new();
        private readonly DispatcherTimer timer=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};
        public Burst(UIElement adorned,AdornerLayer layer,Point origin,Color a,Color b):base(adorned){
            this.layer=layer;this.origin=origin;IsHitTestVisible=false;
            for(int i=0;i<particles.Length;i++)particles[i]=(i*Math.PI*2/particles.Length+Random.Shared.NextDouble()*.35,24+Random.Shared.NextDouble()*53,1.5+Random.Shared.NextDouble()*2.2,i%3==0?b:a);
            timer.Tick+=(_,_)=>{if(clock.ElapsedMilliseconds>=850 || !IsVisible){timer.Stop();layer.Remove(this);}else InvalidateVisual();};
        }
        public void Start(){clock.Start();timer.Start();InvalidateVisual();}
        protected override void OnRender(DrawingContext dc){
            double t=Math.Clamp(clock.Elapsed.TotalMilliseconds/850.0,0,1),distance=1-Math.Pow(1-t,2);
            foreach(var p in particles){
                var point=new Point(origin.X+Math.Cos(p.angle)*p.speed*distance,origin.Y+Math.Sin(p.angle)*p.speed*distance);
                double opacity=(1-t)*(1-t),size=p.radius*(1-.55*t);
                dc.DrawEllipse(new SolidColorBrush(p.color){Opacity=opacity*.32},null,point,size*3.2,size*3.2);
                dc.DrawEllipse(new SolidColorBrush(p.color){Opacity=opacity},null,point,size,size);
            }
        }
    }
}
