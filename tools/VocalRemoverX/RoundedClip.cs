using System;
using System.Windows;
using System.Windows.Media;

namespace VocalRemoverX;
// Geometry is regenerated only when layout size or radius changes, never on an animation frame.
public static class RoundedClip
{
 public static readonly DependencyProperty RadiusProperty=DependencyProperty.RegisterAttached("Radius",typeof(double),typeof(RoundedClip),new PropertyMetadata(0d,OnRadiusChanged));
 public static double GetRadius(DependencyObject target)=>(double)target.GetValue(RadiusProperty);
 public static void SetRadius(DependencyObject target,double value)=>target.SetValue(RadiusProperty,value);
 private static void OnRadiusChanged(DependencyObject target,DependencyPropertyChangedEventArgs args){
  if(target is not FrameworkElement element)return;
  element.SizeChanged-=OnSizeChanged;
  if(GetRadius(element)>0){element.SizeChanged+=OnSizeChanged;Update(element);}
  else element.ClearValue(UIElement.ClipProperty);
 }
 private static void OnSizeChanged(object sender,SizeChangedEventArgs e){if(sender is FrameworkElement element)Update(element);}
 private static void Update(FrameworkElement element){
  double width=element.ActualWidth,height=element.ActualHeight;
  if(width<=0||height<=0)return;
  double radius=Math.Clamp(GetRadius(element),0,Math.Min(width,height)/2);
  var geometry=new RectangleGeometry(new Rect(0,0,width,height),radius,radius);geometry.Freeze();element.Clip=geometry;
 }
}