using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace DJRussoFXHub;
public partial class MainWindow{
    private long catalogManualUntil;
    private DispatcherTimer? catalogFollowTimer;
    private void CatalogManualScroll(object sender,MouseWheelEventArgs e){catalogManualUntil=Environment.TickCount64+2500;catalogFollowTimer?.Stop();}
    private void CatalogManualPointer(object sender,MouseButtonEventArgs e){
        for(var p=e.OriginalSource as DependencyObject;p!=null;p=BusyParent(p))if(p is ScrollBar){catalogManualUntil=Environment.TickCount64+2500;catalogFollowTimer?.Stop();break;}
    }
    private void FollowActiveCatalogCard(string id){
        catalogFollowTimer?.Stop();
        if(Environment.TickCount64<catalogManualUntil)return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            if(!bulkBusy||selectedProductId!=id||Environment.TickCount64<catalogManualUntil||!CatalogScroll.IsVisible)return;
            var item=PluginList.Items.Cast<PluginCard>().FirstOrDefault(c=>c.Id==id);
            if(item==null)return;
            PluginList.UpdateLayout();
            if(PluginList.ItemContainerGenerator.ContainerFromItem(item) is not FrameworkElement container)return;
            if(!CatalogScroll.IsAncestorOf(container))return;
            double y=container.TransformToAncestor(CatalogScroll).Transform(new Point(0,0)).Y;
            if(y>=0&&y+container.ActualHeight<=CatalogScroll.ViewportHeight)return;
            double start=CatalogScroll.VerticalOffset,target=Math.Clamp(start+y-(CatalogScroll.ViewportHeight-container.ActualHeight)/2,0,CatalogScroll.ScrollableHeight);
            if(GraphicsProfile==0){CatalogScroll.ScrollToVerticalOffset(target);return;}
            var clock=Stopwatch.StartNew();
            var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(GraphicsProfile==2?16:33)};
            catalogFollowTimer=timer;
            timer.Tick+=(_,_)=>{if(!bulkBusy||selectedProductId!=id||Environment.TickCount64<catalogManualUntil){timer.Stop();return;}double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/280);CatalogScroll.ScrollToVerticalOffset(start+(target-start)*(1-Math.Pow(1-t,3)));if(t>=1)timer.Stop();};
            timer.Start();
        }));
    }
    private string VocalScanPath(){
        string folder=!string.IsNullOrWhiteSpace(vocalPreviewFolder)?vocalPreviewFolder!:HubBuildIdentity.IsTest?ModularPackageService.InstalledFolder(HubBuildIdentity.SettingsRoot,VocalPreview.ProductId,"standalone"):VocalPreview.DefaultFolder;
        return Path.Combine(folder,VocalPreview.Executable);
    }
    private void PopulateScanPaths(string paths){
        ScanResultsPath.Text=paths;
        ScanPathRows.Children.Clear();
        foreach(var path in paths.Split('\n',StringSplitOptions.RemoveEmptyEntries).Append(VocalScanPath()).Select(p=>p.Trim()).Where(p=>!string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase)){
            var line=new DockPanel{Margin=new Thickness(0,0,0,5)};
            var copy=ExtraAction(T2("Copy","Copia","Copiar","Copier","Kopieren"),"M6,6 H18 V18 H6 Z M3,14 H2 V2 H14 V3",(_,_)=>{try{Clipboard.SetText(path);}catch{}});
            copy.MinHeight=28;copy.Height=32;copy.FontSize=11;copy.Padding=new Thickness(5,2,5,2);copy.Margin=new Thickness(4,0,0,0);DockPanel.SetDock(copy,Dock.Right);line.Children.Add(copy);
            var folder=Directory.Exists(path)?path:Path.GetDirectoryName(path);
            var open=ExtraAction(T2("Open","Apri","Abrir","Ouvrir","Öffnen"),"M2,5 H8 L10,7 H18 V17 H2 Z",(_,_)=>{try{if(Directory.Exists(folder))Process.Start(new ProcessStartInfo(folder!){UseShellExecute=true});}catch{}});
            open.IsEnabled=Directory.Exists(folder);open.MinHeight=28;open.Height=32;open.FontSize=11;open.Padding=new Thickness(5,2,5,2);open.Margin=new Thickness(4,0,0,0);DockPanel.SetDock(open,Dock.Right);line.Children.Add(open);
            var label=ExtraText((File.Exists(path)||Directory.Exists(path)?T2("Detected","Rilevato","Detectado","Détecté","Erkannt"):T2("Expected","Previsto","Previsto","Prévu","Vorgesehen"))+" · "+path);
            label.FontSize=11;label.Margin=new Thickness(0,2,0,2);line.Children.Add(label);ScanPathRows.Children.Add(line);
        }
    }
}