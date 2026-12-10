using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
namespace DJRussoFXHub;

public partial class MainWindow
{
    private DateTime lastBusyNotice=DateTime.MinValue;
    private void InitializeBusyGuard(){
        PreviewMouseDown+=BusyMouseDown;
        PreviewKeyDown+=BusyKeyDown;
    }
    private static DependencyObject? BusyParent(DependencyObject node){
        if(node is Visual||node is Visual3D)return VisualTreeHelper.GetParent(node);
        return node is FrameworkContentElement content?content.Parent:LogicalTreeHelper.GetParent(node);
    }
    private bool BusyAllowed(DependencyObject node)=>ReferenceEquals(node,ChipPlayButton)||ReferenceEquals(node,ChipNextButton)||ReferenceEquals(node,ChipMuteButton)||ReferenceEquals(node,ChipVolumeSlider)||ReferenceEquals(node,EvolutionBell)||ReferenceEquals(node,GuideButton)||ReferenceEquals(node,ProductGuideButton)||ReferenceEquals(node,MinimizeWindowButton)||ReferenceEquals(node,MaximizeWindowButton)||ReferenceEquals(node,PluginDownloadPauseButton)||ReferenceEquals(node,PluginDownloadStopButton)||ReferenceEquals(node,GlobalCancelButton)||ReferenceEquals(node,GlobalSkipButton);
    private bool BusyTargetBlocked(DependencyObject? node){
        bool actionable=false;
        for(var current=node;current!=null;current=BusyParent(current)){
            if(BusyAllowed(current))return false;
            if(current is ButtonBase||current is Slider||current is TextBoxBase||current is ComboBox||current is RoundedProductBorder||current is MenuItem)actionable=true;
            if(current is ScrollBar)return false;
        }
        return actionable;
    }
    private void BusyMouseDown(object sender,MouseButtonEventArgs e){
        if(!HubBuildIdentity.IsTest||!OperationBusy)return;
        // Visual hit testing also locates disabled action buttons, which normally
        // swallow input and give no explanation. Normal scrolling stays available.
        var source=e.OriginalSource as DependencyObject;
        for(var node=source;node!=null;node=BusyParent(node))if(BusyAllowed(node)||node is ScrollBar)return;
        DependencyObject? hit=null;
        VisualTreeHelper.HitTest(this,node=>node is UIElement element&&!element.IsHitTestVisible?HitTestFilterBehavior.ContinueSkipSelfAndChildren:HitTestFilterBehavior.Continue,
            result=>{hit=result.VisualHit;return HitTestResultBehavior.Stop;},new PointHitTestParameters(e.GetPosition(this)));
        if(BusyTargetBlocked(source)||BusyTargetBlocked(hit)){e.Handled=true;NotifyBusyIfNeeded();}
    }
    private void BusyKeyDown(object sender,KeyEventArgs e){
        if(!HubBuildIdentity.IsTest||!OperationBusy||e.Key==Key.Tab||e.Key==Key.Escape)return;
        if(BusyTargetBlocked(Keyboard.FocusedElement as DependencyObject)){e.Handled=true;NotifyBusyIfNeeded();}
    }
    private bool NotifyBusyIfNeeded(){
        if(!OperationBusy)return false;
        if((DateTime.UtcNow-lastBusyNotice).TotalSeconds<2.5)return true;
        lastBusyNotice=DateTime.UtcNow;
        string title=T2("HUB BUSY","HUB OCCUPATO","HUB OCUPADO","HUB OCCUPÉ","HUB BESCHÄFTIGT");
        string product=plugins.FirstOrDefault(x=>x.id==selectedProductId)?.name??"DJ RUSSO FX HUB";
        string phase=PluginDownloadProgress.Visibility==Visibility.Visible?InlineProgressStatus.Text:"";
        NeonToast.Show(this,title+"\n"+product+(string.IsNullOrWhiteSpace(phase)?"":"\n"+phase)+"\n"+T2("Finish the current operation before using this function.","Attendi il completamento dell’operazione prima di utilizzare questa funzione.","Espera a que termine la operación.","Attendez la fin de l’opération.","Warte auf den Abschluss des Vorgangs."),true);
        return true;
    }
    private string VerificationDetails(ModularPackageService.ProgressInfo p){
        if(p.phase!="verify")return "";
        return "\n"+p.filesDone.ToString("N0")+"/"+p.filesTotal.ToString("N0")+" "+T2("files","file","archivos","fichiers","Dateien")+" · "+T2("elapsed","trascorso","transcurrido","écoulé","vergangen")+" "+TimeSpan.FromSeconds(Math.Max(0,p.elapsedSeconds)).ToString(@"hh\:mm\:ss");
    }
}
