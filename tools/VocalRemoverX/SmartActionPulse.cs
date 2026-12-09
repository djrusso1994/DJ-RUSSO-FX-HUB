using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace VocalRemoverX;
public partial class MainWindow{
 private bool smartActionPending,smartActionAnimating;
 private string? lastSmartHint;
 private string SmartReady=>T("Ready","Pronto","Listo","Pronto");
 private string SmartHint=>T("Start separation","Avvia la separazione","Inicia la separación","Iniciar a separação");
 private void RefreshSmartAction(){
  if(SmartPulseBorder==null||SmartActionArrow==null||StartButton==null||Status==null||SettingsOverlay==null)return;
  // Never replace an actual error, completion or process status with a suggestion.
  bool statusReady=Status.Text==SmartReady||Status.Text==lastSmartHint;
  bool guide=smartActionPending&&StartButton.IsEnabled&&!isBusy&&!loadingWave&&!preparingExport&&!analyzerRunning&&SettingsOverlay.Visibility!=Visibility.Visible&&statusReady;
  if(guide){
   string hint=SmartHint;if(Status.Text!=hint)Status.Text=hint;lastSmartHint=hint;
  }else if(lastSmartHint!=null&&Status.Text==lastSmartHint){Status.Text=SmartReady;lastSmartHint=null;}
  var arrowVisibility=guide?Visibility.Visible:Visibility.Collapsed;
  if(SmartActionArrow.Visibility!=arrowVisibility)SmartActionArrow.Visibility=arrowVisibility;
  bool pulse=guide&&GraphicsProfile!=0&&glassIntensity>0&&GraphicsMotionActive&&Surface.Effect==null;
  if(pulse){if(!smartActionAnimating)StartSmartActionMotion();}
  else if(smartActionAnimating)StopSmartActionMotion();
 }
 private static DoubleAnimation SmartDouble(double from,double to){
  var a=new DoubleAnimation(from,to,TimeSpan.FromSeconds(1.2)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
  Timeline.SetDesiredFrameRate(a,20);return a;
 }
 private void StartSmartActionMotion(){
  if(smartActionAnimating)return;smartActionAnimating=true;SmartPulseBorder.Visibility=Visibility.Visible;
  SmartPulseBorder.BeginAnimation(UIElement.OpacityProperty,SmartDouble(.25,.95));
  if(SmartPulseBorder.BorderBrush is SolidColorBrush brush){
   if(brush.IsFrozen){brush=brush.Clone();SmartPulseBorder.BorderBrush=brush;}
   var a=new ColorAnimation(Color.FromRgb(163,106,255),Color.FromRgb(125,239,255),TimeSpan.FromSeconds(1.2)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
   Timeline.SetDesiredFrameRate(a,20);brush.BeginAnimation(SolidColorBrush.ColorProperty,a);
  }
  SmartActionArrow.BeginAnimation(UIElement.OpacityProperty,SmartDouble(.55,1));
  if(SmartActionArrow.RenderTransform is TranslateTransform transform)transform.BeginAnimation(TranslateTransform.XProperty,SmartDouble(0,-4));
  HubPerformanceTrace.Mark("smart.action.pulse.start");
 }
 private void StopSmartActionMotion(){
  if(!smartActionAnimating)return;smartActionAnimating=false;
  SmartPulseBorder.BeginAnimation(UIElement.OpacityProperty,null);
  if(SmartPulseBorder.BorderBrush is SolidColorBrush brush&&!brush.IsFrozen)brush.BeginAnimation(SolidColorBrush.ColorProperty,null);
  SmartActionArrow.BeginAnimation(UIElement.OpacityProperty,null);
  if(SmartActionArrow.RenderTransform is TranslateTransform transform&&!transform.IsFrozen)transform.BeginAnimation(TranslateTransform.XProperty,null);
  SmartPulseBorder.Visibility=Visibility.Collapsed;SmartActionArrow.Opacity=1;
  HubPerformanceTrace.Mark("smart.action.pulse.stop");
 }
}
