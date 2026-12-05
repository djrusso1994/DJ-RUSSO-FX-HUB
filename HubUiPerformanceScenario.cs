using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DJRussoFXHub;

public partial class MainWindow
{
    // Explicit, read-only scenario. Never synthesize desktop input, press
    // installation buttons, modify plugins, open browsers or change preferences.
    private static IEnumerable<T> TraceVisuals<T>(DependencyObject root) where T:DependencyObject
    {
        if(root is T match)yield return match;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var child in TraceVisuals<T>(VisualTreeHelper.GetChild(root,i)))yield return child;
    }

    private async void RunUiPerformanceScenario()
    {
        try
        {
            await Task.Delay(6000);
            if(HubPerformanceTrace.Mode=="ui-mouse-opt-sliders"){
                await TraceModal("optimizer.sliders",()=>Settings_Click(this,new RoutedEventArgs()),true);
                HubPerformanceTrace.Mark(HubPerformanceTrace.CancelRequested?"ui.cancelled":"ui.complete");return;
            }
            if(HubPerformanceTrace.Mode.StartsWith("ui-mouse-opt-",StringComparison.Ordinal)){
                var fields=HubPerformanceTrace.Mode.Split('-');
                if(fields.Length<8||!int.TryParse(fields[4],out int profile)||!int.TryParse(fields[5],out int glass)||!int.TryParse(fields[6],out int particles)||!int.TryParse(fields[7],out int seasonal))throw new InvalidOperationException("Invalid optimizer configuration");
                await TraceStage("optimizer.configure",async ()=>{
                    ApplyDiagnosticGraphics(fields[3],profile,glass,particles,seasonal);
                    await Task.Delay(1400);
                    HubPerformanceTrace.Mark("optimizer.configuration.applied");
                });
                await TraceStage("optimizer.mouse.a",()=>TraceRapidMouse(this,6,8));
                await TraceStage("optimizer.mouse.b",()=>TraceRapidMouse(this,6,8));
                HubPerformanceTrace.Mark(HubPerformanceTrace.CancelRequested?"ui.cancelled":"ui.complete");return;
            }
            if(HubPerformanceTrace.MouseStress){
                if(HubPerformanceTrace.Mode=="ui-mouse-no-glow"){
                    foreach(var control in TraceVisuals<FrameworkElement>(this))if(control.Effect is System.Windows.Media.Effects.DropShadowEffect)control.Effect=null;
                    HubPerformanceTrace.Mark("diagnostic.glow.disabled");
                }
                HubPerformanceTrace.Mark("ui.cycle.1.begin");
                await TraceStage("mouse.idle",()=>Task.Delay(3000));
                await TraceStage("mouse.stress.60",()=>TraceRapidMouse(this,6,16));
                await TraceStage("mouse.stress.125",()=>TraceRapidMouse(this,6,8));
                await TraceStage("mouse.stress.250",()=>TraceRapidMouse(this,6,4));
                await TraceStage("mouse.stress.500",()=>TraceRapidMouse(this,6,2));
                await TraceStage("mouse.stress.1000",()=>TraceRapidMouse(this,6,1));
                await TraceStage("mouse.recovery",()=>Task.Delay(2000));
                HubPerformanceTrace.Mark("ui.cycle.1.end");HubPerformanceTrace.Mark(HubPerformanceTrace.CancelRequested?"ui.cancelled":"ui.complete");return;
            }
            if(HubPerformanceTrace.Mode.StartsWith("ui-install-",StringComparison.Ordinal)){
                HubPerformanceTrace.Mark("ui.cycle.1.begin");await TraceStage("install.simulation",()=>{TraceInstallSimulation();return Task.CompletedTask;});HubPerformanceTrace.Mark("ui.cycle.1.end");HubPerformanceTrace.Mark(HubPerformanceTrace.CancelRequested?"ui.cancelled":"ui.complete");return;
            }
            for(int cycle=1;cycle<=2&&!HubPerformanceTrace.CancelRequested;cycle++)
            {
                HubPerformanceTrace.Mark("ui.cycle."+cycle+".begin");
                await TraceStage("catalog",async ()=>{
                    ProductSearch.Text="X";await Task.Delay(400);
                    ProductSearch.Clear();await Task.Delay(400);
                    var cards=TraceVisuals<RoundedProductBorder>(PluginList).Where(c=>c.IsVisible).Take(5).ToArray();
                    HubPerformanceTrace.Metric("ui.cards.tested",cards.Length);
                    foreach(var card in cards)
                    {
                        if(HubPerformanceTrace.CancelRequested)break;
                        card.BringIntoView();await Task.Delay(100);
                        // Same selection, bounce, particles and reflection code as normal interaction.
                        var args=new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left);
                        ProductCard_Click(card,args);ClickParticles.Hover(card);
                        LiquidHover.DiagnosticMove(card,.15);
                        await Task.Delay(80);LiquidHover.DiagnosticMove(card,.85);
                        await Task.Delay(130);LiquidHover.DiagnosticLeave(card);
                    }
                    await TraceScroll(PluginList);
                });
                await TraceStage("mouse.rapid.home",()=>TraceRapidMouse(this,6));
                await TraceModal("settings",()=>Settings_Click(this,new RoutedEventArgs()),true);
                await TraceModal("guide",()=>Guide_Click(this,new RoutedEventArgs()));
                if(cycle==1)
                {
                    await TraceModal("diagnostics",()=>Diagnostics_Click(this,new RoutedEventArgs()));
                    await TraceModal("detect-vst",()=>ShowAuxiliaryWindow(AuxiliaryPanel.Scan));
                    await TraceModal("extras",()=>Extras_Click(this,new RoutedEventArgs()));
                    await TraceModal("versions",()=>VersionManager_Click(this,new RoutedEventArgs()));
                }
                // Rest intervals allow natural allocation/GC trends to be compared.
                await Task.Delay(1500);
                HubPerformanceTrace.Mark("ui.cycle."+cycle+".end");
            }
            HubPerformanceTrace.Mark(HubPerformanceTrace.CancelRequested?"ui.cancelled":"ui.complete");
        }
        catch(Exception ex){HubPerformanceTrace.Error("ui.scenario",ex);}
        finally
        {
            HubPerformanceTrace.NextModalDriver=null;
            if(IsVisible&&!OperationBusy&&auxiliaryWindow==null){HubPerformanceTrace.Mark("auto.close");allowExit=true;Close();}
        }
    }

    private static async Task TraceStage(string name,Func<Task> run)
    {
        if(HubPerformanceTrace.CancelRequested)return;
        HubPerformanceTrace.Mark("ui."+name+".begin");
        try{await run();}
        catch(Exception ex){HubPerformanceTrace.Error("ui."+name,ex);}
        finally{HubPerformanceTrace.Mark("ui."+name+".end");}
        await Task.Delay(250);
    }

    private async Task TraceModal(string name,Action open,bool settings=false)
    {
        await TraceStage(name,async ()=>{
            bool opened=false,closed=false;
            Task? driver=null;
            HubPerformanceTrace.NextModalDriver=dialog=>{
                opened=true;
                dialog.Closed+=(_,_)=>closed=true;
                driver=DriveTraceModal(dialog,settings,()=>closed);
            };
            try{open();}
            finally{HubPerformanceTrace.NextModalDriver=null;}
            if(driver!=null)await driver;
            if(!opened)HubPerformanceTrace.Mark("ui."+name+".not-opened");
            else if(closed)HubPerformanceTrace.Mark("ui."+name+".closed");
        });
    }

    private async Task DriveTraceModal(Window dialog,bool settings,Func<bool> closed)
    {
        try
        {
            await Task.Delay(550);
            if(settings)
                foreach(var expand in settingsDiagnosticActions)
                {
                    if(closed()||HubPerformanceTrace.CancelRequested)break;
                    expand();await Task.Delay(200);
                }
            if(!closed()&&!HubPerformanceTrace.CancelRequested){
                await TraceScroll(dialog);
                if(settings&&HubPerformanceTrace.Mode=="ui-mouse-opt-sliders"){
                    foreach(var name in new[]{"neon","dark","light"}){
                        if(closed()||HubPerformanceTrace.CancelRequested)break;
                        await TraceStage("optimizer.theme."+name,async ()=>{
                            ApplyDiagnosticGraphics(name,2,100,20,80);await Task.Delay(250);
                            foreach(int profile in new[]{0,1,2}){if(HubPerformanceTrace.CancelRequested)break;if(graphicsProfileBox!=null)graphicsProfileBox.SelectedIndex=profile;await Task.Delay(180);}
                        });
                    }
                    ApplyDiagnosticGraphics("neon",2,100,20,80);
                    foreach(var pair in new[]{("glass",glassSlider),("particles",particleSlider),("seasonal",christmasSlider)}){
                        if(pair.Item2==null){HubPerformanceTrace.Mark("optimizer.slider.missing."+pair.Item1);continue;}
                        var slider=pair.Item2;
                        await TraceStage("optimizer.slider."+pair.Item1,async ()=>{
                            foreach(int value in new[]{0,25,50,75,100,75,50,25,0,100}){
                                if(closed()||HubPerformanceTrace.CancelRequested)break;
                                slider.Value=value;ClickParticles.Hover(slider);await Task.Delay(190);
                            }
                        });
                    }
                    ApplyDiagnosticGraphics("neon",2,100,20,80);
                }
                if(settings)await TraceStage("mouse.rapid.settings",()=>TraceRapidMouse(dialog,3));
            }
        }
        catch(Exception ex){HubPerformanceTrace.Error("ui.modal.drive",ex);}
        finally
        {
            // Diagnostics / Detect VST may veto closure while read-only checks run.
            // Respect that veto; never force-close a process or bypass its checks.
            for(int attempt=0;attempt<80&&!closed();attempt++)
            {
                try{dialog.Close();}
                catch(InvalidOperationException){if(!closed())HubPerformanceTrace.Mark("ui.modal.close-retry");}
                if(!closed())await Task.Delay(250);
            }
            if(!closed())HubPerformanceTrace.Mark("ui.modal.close-timeout");
        }
    }

    private void ApplyDiagnosticGraphics(string name,int profile,int glass,int particles,int seasonal){
        if(!HubPerformanceTrace.Auto)return;
        if(name is not ("neon" or "dark" or "light"))throw new InvalidOperationException("Unknown theme");
        int idx=name=="dark"?1:name=="light"?2:0;
        if(SettingsThemeBox.SelectedIndex!=idx)SettingsThemeBox.SelectedIndex=idx;
        if(theme!=name){theme=name;ApplyTheme();Refresh(false);RefreshTest4Labels();ApplyGlass();}
        if(graphicsProfileBox==null||glassSlider==null||particleSlider==null||christmasSlider==null)throw new InvalidOperationException("Graphics controls unavailable");
        graphicsProfileBox.SelectedIndex=Math.Clamp(profile,0,2);
        glassSlider.Value=Math.Clamp(glass,0,100);particleSlider.Value=Math.Clamp(particles,0,100);christmasSlider.Value=Math.Clamp(seasonal,0,100);
        ApplyGlass();SyncSeasonalWindows();
        HubPerformanceTrace.Mark("optimizer.theme.applied."+theme);
        HubPerformanceTrace.Metric("optimizer.profile",GraphicsProfile);
        HubPerformanceTrace.Metric("optimizer.glass",glassIntensity);
        HubPerformanceTrace.Metric("optimizer.particles",ClickParticles.Intensity);
        HubPerformanceTrace.Metric("optimizer.seasonal",snowIntensity);
    }

    // Controlled pointer-like activity, not OS-wide mouse injection.
    private static async Task TraceRapidMouse(Window window,int seconds,int interval=8){
        // Resolve local points from the real visual tree. Cross the space between
        // controls as a fast pointer sweep and resolve each hit through WPF.
        var points=new List<Point>();
        foreach(var el in TraceVisuals<FrameworkElement>(window).Where(e=>e.IsVisible&&e.IsEnabled&&e.ActualWidth>20&&e.ActualHeight>10&&(LiquidHover.GetEnabled(e)||e is RoundedProductBorder)).Take(100)){
            try{
                var transform=el.TransformToAncestor(window);
                foreach(var fraction in new[]{.22,.78}){
                    var point=transform.Transform(new Point(el.ActualWidth*fraction,el.ActualHeight*.45));
                    if(point.X>=0&&point.Y>=0&&point.X<window.ActualWidth&&point.Y<window.ActualHeight)points.Add(point);
                }
            }catch(InvalidOperationException){}
        }
        if(points.Count==0){HubPerformanceTrace.Mark("mouse.synthetic.no-target");return;}
        var sw=System.Diagnostics.Stopwatch.StartNew();int ticks=0,transitions=0,hits=0;FrameworkElement? previous=null;double last=sw.Elapsed.TotalMilliseconds;
        HubPerformanceTrace.Metric("mouse.synthetic.target.hz",1000d/interval);
        try{
            while(sw.Elapsed.TotalSeconds<seconds&&!HubPerformanceTrace.CancelRequested&&window.IsVisible){
                double now=sw.Elapsed.TotalMilliseconds;
                HubPerformanceTrace.Metric("mouse.synthetic.interval.ms",now-last);last=now;
                HubPerformanceTrace.PointerObserved();
                // Time-based movement keeps the sweep speed consistent even when frames are missed.
                double position=now/32;int segment=(int)position%points.Count;double f=position-Math.Floor(position);
                var point=points[segment]+(points[(segment+1)%points.Count]-points[segment])*f;
                FrameworkElement? el=null;
                using(HubPerformanceTrace.Measure("mouse.synthetic.hit-test")){
                    var hit=window.InputHitTest(point) as DependencyObject;
                    while(hit!=null&&hit is Visual){
                        if(hit is FrameworkElement candidate&&candidate.IsEnabled&&candidate.IsVisible&&(LiquidHover.GetEnabled(candidate)||candidate is RoundedProductBorder)){el=candidate;break;}
                        hit=VisualTreeHelper.GetParent(hit);
                    }
                }
                using(HubPerformanceTrace.Measure("mouse.synthetic.dispatch")){
                    if(!ReferenceEquals(previous,el)){
                        if(previous!=null)LiquidHover.DiagnosticLeave(previous);
                        previous=el;transitions++;
                        if(el!=null){ClickParticles.Hover(el);LiquidHover.DiagnosticEnter(el,window.TranslatePoint(point,el));}
                    }
                    if(el!=null){hits++;LiquidHover.DiagnosticMoveAt(el,window.TranslatePoint(point,el));}
                }
                ticks++;await Task.Delay(interval);
            }
        }finally{
            if(previous!=null)LiquidHover.DiagnosticLeave(previous);
            HubPerformanceTrace.Metric("mouse.synthetic.updates",ticks);HubPerformanceTrace.Metric("mouse.synthetic.hits",hits);HubPerformanceTrace.Metric("mouse.synthetic.transitions",transitions);HubPerformanceTrace.Metric("mouse.synthetic.updates.per.second",ticks/Math.Max(.001,sw.Elapsed.TotalSeconds));
        }
    }
    private void TraceInstallSimulation(){
        var packages=new[]{("FX SHELL",ShellInstaller.PayloadPath),("REVERB X",ReverbInstaller.PayloadPath),("DELAY X",DelayInstaller.PayloadPath),("COMPRESSOR X",CompressorInstaller.PayloadPath),("EQ X",EqInstaller.PayloadPath),("DRIVE X",DriveInstaller.PayloadPath),("STEREO X",StereoInstaller.PayloadPath),("AUTO MASTER X",AutoMasterInstaller.PayloadPath),("TRANSIENT X",TransientInstaller.PayloadPath),("PITCH X",PitchInstaller.PayloadPath),("METER X",BundledMeterPath)};
        var temp=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"DJRusso-Analyzer-"+Guid.NewGuid().ToString("N"));bool success=true;
        try{
            System.IO.Directory.CreateDirectory(temp);
            RunBulkProgress(false,step=>{
                foreach(var (name,source) in packages){
                    if(HubPerformanceTrace.CancelRequested){success=false;break;}
                    step(name);
                    var target=System.IO.Path.Combine(temp,Guid.NewGuid().ToString("N")+".bin");
                    try{
                        byte[] expected,actual;
                        using(HubPerformanceTrace.Measure("install.sim.sha.source"))using(var stream=System.IO.File.OpenRead(source)){expected=System.Security.Cryptography.SHA256.HashData(stream);HubPerformanceTrace.Metric("install.sim.bytes",stream.Length);}
                        using(HubPerformanceTrace.Measure("install.sim.copy"))System.IO.File.Copy(source,target,false);
                        using(HubPerformanceTrace.Measure("install.sim.sha.copy"))using(var stream=System.IO.File.OpenRead(target))actual=System.Security.Cryptography.SHA256.HashData(stream);
                        if(!expected.SequenceEqual(actual))throw new System.IO.IOException("Simulation hash mismatch");
                    }catch(Exception ex){success=false;HubPerformanceTrace.Error("install.simulation",ex);}
                    finally{try{System.IO.File.Delete(target);}catch(Exception ex){HubPerformanceTrace.Error("install.sim.cleanup",ex);}}
                }
            },()=>success,simulation:true);
            HubPerformanceTrace.Metric("install.sim.success",success?1:0);
        }finally{try{System.IO.Directory.Delete(temp,true);}catch(Exception ex){HubPerformanceTrace.Error("install.sim.cleanup",ex);}}
    }
    private static async Task TraceScroll(DependencyObject target)
    {
        ScrollViewer? scroll=null;
        if(target is ItemsControl)
            for(DependencyObject? p=VisualTreeHelper.GetParent(target);p!=null;p=VisualTreeHelper.GetParent(p))
                if(p is ScrollViewer s){scroll=s;break;}
        scroll??=TraceVisuals<ScrollViewer>(target).Where(s=>s.IsVisible).OrderByDescending(s=>s.ScrollableHeight).FirstOrDefault();
        if(scroll==null||scroll.ScrollableHeight<=0){HubPerformanceTrace.Mark("ui.scroll.no-overflow");return;}
        HubPerformanceTrace.Mark("ui.scroll.begin");
        for(int i=0;i<=10&&!HubPerformanceTrace.CancelRequested;i++)
        {
            if(!scroll.IsVisible)break;
            scroll.ScrollToVerticalOffset(scroll.ScrollableHeight*i/10d);
            await Task.Delay(55);
        }
        for(int i=10;i>=0&&!HubPerformanceTrace.CancelRequested;i--)
        {
            if(!scroll.IsVisible)break;
            scroll.ScrollToVerticalOffset(scroll.ScrollableHeight*i/10d);
            await Task.Delay(55);
        }
        HubPerformanceTrace.Mark("ui.scroll.end");
    }
}
