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
            if(!closed()&&!HubPerformanceTrace.CancelRequested)await TraceScroll(dialog);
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
