using System;
using System.Linq;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shell;

namespace DJRussoFXHub;
public partial class MainWindow{
    private Popup? vocalGearPopup;
    private bool polishReady,progressPanelActive;
    private string? lastGlobalCancelLabel,lastGlobalSkipLabel,lastGlobalProduct;
    private void LoadApprovedHeader(){
        // Prefer the approved transparent artwork. Keep the legacy banner as a safe fallback.
        // Preserve the application icon, header proportions and all other window controls.
        foreach (string asset in new[] { "hub-header-evolution.png", "hub-header-official.png" })
        {
            System.Windows.Media.Imaging.BitmapImage image;
            try
            {
                image = new System.Windows.Media.Imaging.BitmapImage();
                image.BeginInit();
                string external = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", asset);
                image.UriSource = System.IO.File.Exists(external) ? new Uri(external) : new Uri("pack://application:,,,/Assets/" + asset);
                image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                image.EndInit();
                image.Freeze();
            }
            catch { continue; }
            if (asset == "hub-header-evolution.png")
            {
                // The PNG already contains its own alpha and transparent safety margins.
                // Applying the old mask a second time would fade the monogram and glow.
                OfficialHeaderBanner.OpacityMask = null;
                OfficialHeaderBanner.Source = image;
            }
            else
            {
                try { OfficialHeaderBanner.Source = FeatherHeaderPlate(image); }
                catch { OfficialHeaderBanner.Source = image; }
            }
            OfficialHeaderBanner.Visibility = Visibility.Visible;
            LegacyHeaderTitle.Visibility = Visibility.Collapsed;
            return;
        }
    }
    private static System.Windows.Media.Imaging.BitmapSource FeatherHeaderPlate(System.Windows.Media.Imaging.BitmapSource source){
        var input=new System.Windows.Media.Imaging.FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
        int width=input.PixelWidth,height=input.PixelHeight,stride=checked(width*4);
        var pixels=new byte[checked(stride*height)];input.CopyPixels(pixels,stride,0);
        static double Smooth(double a,double b,double v){double t=Math.Clamp((v-a)/(b-a),0,1);return t*t*(3-2*t);}
        for(int y=0;y<height;y++)for(int x=0;x<width;x++){
            int i=y*stride+x*4;if(pixels[i+3]==0)continue;
            double nx=Math.Abs((x+.5)/width-.5)*2,ny=Math.Abs((y+.5)/height-.5)*2;
            double peripheral=Math.Max(Smooth(.65,.97,nx),Smooth(.53,.98,ny));
            double light=Math.Max(pixels[i],Math.Max(pixels[i+1],pixels[i+2]))/255d;
            double keep=1-peripheral*(1-Smooth(.12,.48,light));
            pixels[i+3]=(byte)Math.Round(pixels[i+3]*keep);
        }
        var result=System.Windows.Media.Imaging.BitmapSource.Create(width,height,source.DpiX,source.DpiY,PixelFormats.Bgra32,null,pixels,stride);
        result.Freeze();return result;
    }
    private void InitializeEvolutionPolish(){
        if(!HubBuildIdentity.IsTest)return;
        TaskbarItemInfo=new TaskbarItemInfo();
        void Observe(DependencyProperty property,DependencyObject target){
            DependencyPropertyDescriptor.FromProperty(property,target.GetType())?.AddValueChanged(target,(_,_)=>SyncEvolutionProgress());
        }
        foreach(var bar in new[]{PluginDownloadProgress,EvolutionBulkProgress}){
            Observe(UIElement.VisibilityProperty,bar);Observe(RangeBase.ValueProperty,bar);Observe(ProgressBar.IsIndeterminateProperty,bar);
        }
        Observe(TextBlock.TextProperty,InlineProgressStatus);Observe(TextBlock.TextProperty,ShellSectionStatus);
        InitializeOperationTiming();polishReady=true;SyncEvolutionProgress();
        ContentRendered+=(_,_)=>ScheduleSizeMetadata();
    }
    private string OfficialProductName(string id)=>id=="fx-shell"?"FX SHELL":plugins.FirstOrDefault(p=>p.id==id)?.name??id.Replace('-',' ').ToUpperInvariant();
    private void SyncEvolutionProgress(){
        if(!polishReady)return;
        bool active=PluginDownloadProgress.Visibility==Visibility.Visible||EvolutionBulkProgress.Visibility==Visibility.Visible;
        bool cancel=pluginDownloadInProgress&&pluginDownloadCanStop&&!pluginDownloadUserStopped;
        if(active&&!progressPanelActive)GlobalOperationProgress.ResetAppearance();
        if(!active&&progressPanelActive)InvalidateInstalledSizes();
        progressPanelActive=active;
        GlobalOperationPanel.Visibility=active?Visibility.Visible:Visibility.Collapsed;
        var product=OfficialProductName(ActiveTimingProduct??selectedProductId);InlineProgressProduct.Text=product;
        if(active&&lastGlobalProduct!=product){lastGlobalProduct=product;GlobalOperationIcon.Content=NeonDialog.CreateProductIcon(product,(Brush)FindResource("PanelBrush"),(Brush)FindResource("SecondaryBrush"));}
        double queueValue=EvolutionBulkProgress.Value;
        if(bulkBusy&&focusActive.Count>0&&focusBulkTotal>0&&!PluginDownloadProgress.IsIndeterminate)queueValue=Math.Clamp(queueValue+PluginDownloadProgress.Value/focusBulkTotal,0,100);
        GlobalQueueVisualProgress.Value=queueValue;
        GlobalQueueLabel.Text=T2("Queue progress","Avanzamento complessivo","Progreso total","Progression globale","Gesamtfortschritt")+" · "+queueValue.ToString("F0")+"%";
        var detail=InlineProgressStatus.Text;
        ShellSectionStatus.Visibility=active?Visibility.Collapsed:Visibility.Visible;
        ShellSectionHint.Visibility=active?Visibility.Collapsed:Visibility.Visible;
        var activeName=bulkBusy?ShellSectionStatus.Text:OfficialProductName(ActiveTimingProduct??selectedProductId)+(string.IsNullOrEmpty(focusMode)?"":" · "+FocusVerb(focusMode));
        GlobalOperationStatus.Text=active?(detail.StartsWith(activeName,StringComparison.Ordinal)?detail:activeName+"\n"+detail):"";
        SyncOperationTiming(active);
        SyncOperationFocus();
        GlobalOperationProgress.IsIndeterminate=PluginDownloadProgress.IsIndeterminate;
        GlobalOperationProgress.Value=PluginDownloadProgress.Value;
        GlobalCancelButton.Visibility=active&&pluginDownloadInProgress?Visibility.Visible:Visibility.Collapsed;
        GlobalCancelButton.IsEnabled=cancel||(bulkBusy&&removalCommitActive&&bulkQueueCancellation?.IsCancellationRequested==false);
        GlobalSkipButton.Visibility=active&&bulkBusy?Visibility.Visible:Visibility.Collapsed;
        GlobalSkipButton.IsEnabled=cancel&&!bulkSkipRequested;
        string cancelLabel=bulkBusy&&bulkQueueCancellation?.IsCancellationRequested==true?T2("STOPPING…","ARRESTO IN CORSO…","DETENIENDO…","ARRÊT…","ABBRUCH…"):bulkBusy?T2("CANCEL ALL","ANNULLA TUTTO","CANCELAR TODO","TOUT ANNULER","ALLES ABBRECHEN"):T2("CANCEL","ANNULLA","CANCELAR","ANNULER","ABBRECHEN");
        string skipLabel=T2("SKIP PRODUCT","SALTA PRODOTTO","OMITIR PRODUCTO","IGNORER PRODUIT","PRODUKT ÜBERSPRINGEN");
        if(lastGlobalCancelLabel!=cancelLabel){lastGlobalCancelLabel=cancelLabel;GlobalCancelButton.Content=cancelLabel;ApplyExtraActionIcon(GlobalCancelButton,"M4,4 L16,16 M16,4 L4,16");}
        if(lastGlobalSkipLabel!=skipLabel){lastGlobalSkipLabel=skipLabel;GlobalSkipButton.Content=skipLabel;ApplyExtraActionIcon(GlobalSkipButton,"M4,3 L14,10 L4,17 Z M16,3 V17");}
        ShellInstallButton.Visibility=GlobalCancelButton.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        ShellRemoveButton.Visibility=GlobalCancelButton.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        if(TaskbarItemInfo==null)return;
        var source=bulkBusy?EvolutionBulkProgress:PluginDownloadProgress;
        TaskbarItemInfo.ProgressValue=Math.Clamp((bulkBusy?queueValue:source.Value)/Math.Max(1,source.Maximum),0,1);
        TaskbarItemInfo.ProgressState=!active?TaskbarItemProgressState.None:modularTransfer?.IsPaused==true?TaskbarItemProgressState.Paused:source.IsIndeterminate?TaskbarItemProgressState.Indeterminate:TaskbarItemProgressState.Normal;
    }
    private void SharedOperationError(){if(TaskbarItemInfo!=null&&progressPanelActive)TaskbarItemInfo.ProgressState=TaskbarItemProgressState.Error;}
    private async Task CompleteSharedOperationAsync(){
        MarkTimingSuccess();
        PluginDownloadProgress.IsIndeterminate=false;
        PluginDownloadProgress.Value=100;
        SyncEvolutionProgress();
        await Task.WhenAll(CompleteNeonProgress(PluginDownloadProgress),CompleteNeonProgress(GlobalOperationProgress));
    }
    private void GlobalSkipButton_Click(object sender,RoutedEventArgs e){
        if(!bulkBusy||!pluginDownloadCanStop||pluginDownloadUserStopped||bulkQueueCancellation==null||pluginDownloadCancellation==null)return;
        bulkSkipRequested=true;pluginDownloadUserStopped=true;pluginDownloadCancellation.Cancel();modularTransfer?.Resume();UpdatePluginDownloadStop();
    }
    private void VocalGearButton_Click(object sender,RoutedEventArgs e){
        if(OperationBusy||selectedProductId!=VocalPreview.ProductId)return;
        if(vocalGearPopup?.IsOpen==true){vocalGearPopup.IsOpen=false;return;}
        var body=new StackPanel();
        var menu=new Popup{PlacementTarget=VocalGearButton,Placement=PlacementMode.Bottom,AllowsTransparency=true,PopupAnimation=GraphicsProfile==0?PopupAnimation.None:PopupAnimation.Fade,StaysOpen=false};
        if(VocalUiManaged){
            body.Children.Add(ExtraAction(T2("Repair installation","Ripara installazione","Reparar instalación","Réparer l’installation","Installation reparieren"),"M3,17 L12,8 M11,3 Q15,1 18,4 L14,8 L12,8 M3,17 L5,19",(_,_)=>{menu.IsOpen=false;InstallVocalPackages(false);}));
        }
        body.Children.Add(ExtraAction(T2("Open folder","Apri cartella","Abrir carpeta","Ouvrir le dossier","Ordner öffnen"),"M3,5 H8 L10,7 H17 V17 H3 Z",(_,_)=>{menu.IsOpen=false;ProductFolder_Click(this,new RoutedEventArgs());}));
        body.Children.Add(ExtraAction(VocalUiManaged?T2("Uninstall","Disinstalla","Desinstalar","Désinstaller","Deinstallieren"):T2("Unlink","Scollega","Desvincular","Délier","Verknüpfung lösen"),"M4,5 H16 M7,5 V2 H13 V5 M6,5 L7,18 H13 L14,5",(_,_)=>{menu.IsOpen=false;RemoveVocalInstallation();}));
        var frame=ExtraCard(body);frame.Width=240;frame.Margin=new Thickness(0);frame.Padding=new Thickness(8);menu.Child=frame;vocalGearPopup=menu;menu.IsOpen=true;
    }
}
