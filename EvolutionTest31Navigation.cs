using System;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace DJRussoFXHub;
public partial class MainWindow{
    private void NavigateToCatalogProduct(string id){
        if(OperationBusy)return;
        if(!catalogCards.Any(c=>c.Id==id))return;
        SetAuxiliaryPanel(AuxiliaryPanel.None);
        selectedProductId=id;
        if(!PluginList.Items.Cast<PluginCard>().Any(c=>c.Id==id)){
            ProductSearch.Clear();ProductFilter.SelectedIndex=0;searchDebounce.Stop();ApplyCatalogFilter();
        }
        foreach(var card in catalogCards)card.IsSelected=card.Id==id;
        ProductDetailsScroll.ScrollToTop();UpdateSelectedProductPanel();
        catalogFollowTimer?.Stop();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            if(!IsLoaded||selectedProductId!=id)return;
            var item=PluginList.Items.Cast<PluginCard>().FirstOrDefault(c=>c.Id==id);
            if(item==null)return;
            PluginList.UpdateLayout();
            if(PluginList.ItemContainerGenerator.ContainerFromItem(item) is not FrameworkElement container||!CatalogScroll.IsAncestorOf(container))return;
            double y=container.TransformToAncestor(CatalogScroll).Transform(new Point(0,0)).Y;
            double start=CatalogScroll.VerticalOffset;
            double target=Math.Clamp(start+y-(CatalogScroll.ViewportHeight-container.ActualHeight)/2,0,CatalogScroll.ScrollableHeight);
            FrameworkElement? visual=container;
            if(VisualTreeHelper.GetChildrenCount(container)>0&&VisualTreeHelper.GetChild(container,0) is FrameworkElement cardVisual)visual=cardVisual;
            void Highlight(){if(visual!=null)BounceProductCard(visual,true);}
            if(GraphicsProfile==0||Math.Abs(target-start)<2){CatalogScroll.ScrollToVerticalOffset(target);Highlight();return;}
            var clock=Stopwatch.StartNew();
            var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(GraphicsProfile==2?16:33)};
            catalogFollowTimer=timer;
            timer.Tick+=(_,_)=>{if(!IsLoaded||selectedProductId!=id){timer.Stop();return;}double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/350);CatalogScroll.ScrollToVerticalOffset(start+(target-start)*(1-Math.Pow(1-t,3)));if(t>=1){timer.Stop();Highlight();}};
            timer.Start();
        }));
    }
    // Loaded is a routed WPF event; DropDownOpened is a CLR event and cannot be an EventSetter.
    private void RegisterAdaptiveCombo(object sender,RoutedEventArgs e){
        if(sender is not ComboBox combo)return;
        combo.DropDownOpened-=FitComboDropDown;
        combo.DropDownOpened+=FitComboDropDown;
        FitComboDropDown(combo,EventArgs.Empty);
    }
    private void FitComboDropDown(object? sender,EventArgs e){
        if(sender is not ComboBox combo||!combo.IsLoaded)return;
        var p=combo.PointToScreen(new Point(0,0));var dpi=VisualTreeHelper.GetDpi(combo);
        var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)p.X,(int)p.Y)).WorkingArea;
        double above=(p.Y-area.Top)/dpi.DpiScaleY,below=(area.Bottom-p.Y)/dpi.DpiScaleY-combo.ActualHeight;
        combo.SetCurrentValue(ComboBox.MaxDropDownHeightProperty,Math.Max(80,Math.Max(above,below)-20));
    }
    private int extrasTargetCategory=-1;
    private string? extrasTargetId;
    private void OpenExtrasTarget(int category,string? id){
        if(OperationBusy)return;
        extrasTargetCategory=category;extrasTargetId=id;
        try{Extras_Click(this,new RoutedEventArgs());}finally{extrasTargetCategory=-1;extrasTargetId=null;}
    }
    private void OpenRemoteExtra(string id){
        var extra=evolutionFeed?.extras?.FirstOrDefault(x=>x.id==id);
        if(extra!=null)OpenExtrasTarget(extra.category=="preset"?4:extra.category=="sample"?2:3,id);
    }
}
