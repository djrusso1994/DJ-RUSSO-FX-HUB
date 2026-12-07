using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace VocalRemoverX;
public sealed class FitText:TextBlock{
 private double preferred;
 private bool pending;
 private readonly DependencyPropertyDescriptor descriptor=DependencyPropertyDescriptor.FromProperty(TextProperty,typeof(TextBlock));
 public FitText(){
  Loaded+=(_,_)=>{if(preferred<=0)preferred=FontSize;descriptor.AddValueChanged(this,TextChanged);Schedule();};
  Unloaded+=(_,_)=>descriptor.RemoveValueChanged(this,TextChanged);
  SizeChanged+=(_,_)=>Schedule();
 }
 private void TextChanged(object? sender,EventArgs args)=>Schedule();
 private void Schedule(){
  if(!IsLoaded||pending)return;pending=true;
  Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
   pending=false;if(!IsLoaded||ActualWidth<=1||preferred<=0)return;
   var ft=new FormattedText(Text??"",CultureInfo.CurrentUICulture,FlowDirection,new Typeface(FontFamily,FontStyle,FontWeight,FontStretch),preferred,Brushes.White,VisualTreeHelper.GetDpi(this).PixelsPerDip);
   double next=Math.Max(10,Math.Min(preferred,preferred*ActualWidth/Math.Max(1,ft.WidthIncludingTrailingWhitespace)));
   if(Math.Abs(FontSize-next)>.15)SetCurrentValue(FontSizeProperty,next);
  }));
 }
}