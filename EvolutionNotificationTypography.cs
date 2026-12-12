using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DJRussoFXHub;

public partial class MainWindow
{
    // Transparent WPF popup: never force glyphs into a fixed-height line.
    private void ScheduleNotificationTypography()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            if(evolutionPopup?.IsOpen!=true||evolutionPopup.Child is not DependencyObject root)return;
            foreach(var button in NotificationVisuals<Button>(root))
            {
                button.ApplyTemplate();
                var labels=NotificationVisuals<TextBlock>(button).ToArray();
                var title=button.Content as string??string.Join(" ",labels.Select(t=>t.Text));
                if(IsMarkAllReadLabel(title)||labels.Any(t=>IsMarkAllReadLabel(t.Text)))ApplyNotificationTypography(button,labels);
            }
        }));
    }
    private static IEnumerable<T> NotificationVisuals<T>(DependencyObject root) where T:DependencyObject
    {
        if(root is T match)yield return match;
        if(root is not Visual && root is not System.Windows.Media.Media3D.Visual3D)yield break;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var child in NotificationVisuals<T>(VisualTreeHelper.GetChild(root,i)))yield return child;
    }
    private static bool IsMarkAllReadLabel(string? title)
    {
        if(string.IsNullOrWhiteSpace(title))return false;
        string t=title.Trim().ToLowerInvariant();
        return (t.Contains("mark")&&t.Contains("all")&&t.Contains("read"))||
            (t.Contains("segna")&&t.Contains("tutt")&&t.Contains("lett"))||
            (t.Contains("marcar")&&t.Contains("tod")&&(t.Contains("leíd")||t.Contains("leid")))||
            (t.Contains("marquer")&&t.Contains("tout")&&t.Contains("lu"))||
            (t.Contains("alle")&&t.Contains("gelesen")&&t.Contains("mark"));
    }
    private static void ApplyNotificationTypography(Button button,IEnumerable<TextBlock> labels)
    {
        button.SetCurrentValue(FrameworkElement.HeightProperty,double.NaN);
        button.SetCurrentValue(FrameworkElement.MaxHeightProperty,double.PositiveInfinity);
        button.SetCurrentValue(FrameworkElement.MinHeightProperty,Math.Max(48,button.FontSize*1.65+22));
        button.SetCurrentValue(Control.PaddingProperty,new Thickness(12,9,12,10));
        button.SetCurrentValue(Control.VerticalContentAlignmentProperty,VerticalAlignment.Center);
        button.SetCurrentValue(UIElement.ClipToBoundsProperty,false);
        TextOptions.SetTextFormattingMode(button,TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(button,TextRenderingMode.Grayscale);
        foreach(var label in labels)
        {
            label.SetCurrentValue(FrameworkElement.HeightProperty,double.NaN);
            label.SetCurrentValue(FrameworkElement.MaxHeightProperty,double.PositiveInfinity);
            label.SetCurrentValue(TextBlock.LineHeightProperty,double.NaN);
            label.SetCurrentValue(TextBlock.LineStackingStrategyProperty,LineStackingStrategy.MaxHeight);
            label.SetCurrentValue(TextBlock.PaddingProperty,new Thickness(0,1,0,3));
            label.SetCurrentValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            label.SetCurrentValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
            label.SetCurrentValue(UIElement.ClipToBoundsProperty,false);
            TextOptions.SetTextFormattingMode(label,TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(label,TextRenderingMode.Grayscale);
        }
        button.InvalidateMeasure();
    }
    internal static void VerifyNotificationTypography()
    {
        foreach(string value in new[]{"Mark all as read","Segna tutte come lette","Marcar todo como leído","Tout marquer comme lu","Alle als gelesen markieren"})
        {
            if(!IsMarkAllReadLabel(value))throw new InvalidOperationException("Notification label identity: "+value);
            foreach(double scale in new[]{1d,1.25,1.5,2d})
            {
                var label=new TextBlock{Text=value,FontFamily=new FontFamily("Segoe UI"),FontSize=14*scale,Height=12,LineHeight=12};
                var button=new Button{Content=label,FontSize=14*scale,Height=25,Padding=new Thickness(0)};
                ApplyNotificationTypography(button,new[]{label});
                button.Measure(new Size(650,double.PositiveInfinity));
                button.Arrange(new Rect(0,0,650,button.DesiredSize.Height));
                label.Measure(new Size(600,double.PositiveInfinity));
                var formatted=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(label.FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),label.FontSize,Brushes.White,scale);
                if(!double.IsNaN(label.LineHeight)||!double.IsNaN(button.Height)||label.DesiredSize.Height+0.5<formatted.Height||button.DesiredSize.Height+0.5<label.DesiredSize.Height+button.Padding.Top+button.Padding.Bottom)
                    throw new InvalidOperationException("Notification text height: "+value+" at "+scale);
            }
        }
    }
}
