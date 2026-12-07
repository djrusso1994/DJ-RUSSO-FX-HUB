using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace VocalRemoverX;
public sealed class FitText:TextBlock{
 private double preferred=0;
 protected override Size MeasureOverride(Size constraint){
  if(preferred<=0)preferred=FontSize;
  if(double.IsFinite(constraint.Width)&&constraint.Width>0&&!string.IsNullOrEmpty(Text)){
   var ft=new FormattedText(Text,CultureInfo.CurrentUICulture,FlowDirection,new Typeface(FontFamily,FontStyle,FontWeight,FontStretch),preferred,Brushes.White,VisualTreeHelper.GetDpi(this).PixelsPerDip);
   double next=Math.Max(10,Math.Min(preferred,preferred*constraint.Width/Math.Max(1,ft.WidthIncludingTrailingWhitespace)));
   if(Math.Abs(FontSize-next)>.15)SetCurrentValue(FontSizeProperty,next);
  }
  return base.MeasureOverride(constraint);
 }
}