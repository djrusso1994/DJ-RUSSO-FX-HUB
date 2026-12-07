using System.Globalization;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace VocalRemoverX;
internal sealed class MidiRollView:FrameworkElement{
 private const double Keys=52,Ruler=25;
 private MidiPreviewNote[] notes;
 private double duration;private readonly double bpm;
 private int low,high;
 private double start,visible,playhead;
 private bool dirty=true,updating;
 private DrawingGroup? cached;
 private readonly ScrollBar bar;
 private readonly Typeface font;
 private readonly Brush dark,white,black,grid,ink,accent,muted;
 private readonly Pen thin,strong,playPen;
 internal event Action<double>? SeekRequested;
 internal MidiRollView(MidiPreviewNote[] source,double bpm,double duration,ScrollBar scroll,FontFamily family,Brush main,Brush secondary){
  notes=source.OrderBy(n=>n.Start).ToArray();this.duration=Math.Max(.1,duration);this.bpm=double.IsFinite(bpm)&&bpm>0?bpm:120;bar=scroll;font=new Typeface(family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
  int min=notes.Length>0?notes.Min(n=>n.Pitch):48,max=notes.Length>0?notes.Max(n=>n.Pitch):72;
  low=Math.Max(0,Math.Min(min-2,max-12));high=Math.Min(127,Math.Max(max+2,low+12));
  visible=Math.Min(this.duration,18);
  dark=Frozen(17,21,40);white=Frozen(79,87,111);black=Frozen(24,28,47);grid=Frozen(37,44,68);muted=Frozen(175,185,211);
  ink=main;accent=secondary;thin=new Pen(grid,1);thin.Freeze();strong=new Pen(Frozen(77,82,121),1);strong.Freeze();playPen=new Pen(Frozen(244,251,255),1.4);playPen.Freeze();
  Focusable=true;ClipToBounds=true;SnapsToDevicePixels=true;
  bar.ValueChanged+=(_,_)=>{if(updating)return;start=bar.Value;dirty=true;InvalidateVisual();};
  SizeChanged+=(_,_)=>{dirty=true;InvalidateVisual();};UpdateBar();
 }
 private static Brush Frozen(byte r,byte g,byte b){var bsh=new SolidColorBrush(Color.FromRgb(r,g,b));bsh.Freeze();return bsh;}
 private void UpdateBar(){updating=true;try{bar.Minimum=0;bar.Maximum=Math.Max(0,duration-visible);bar.ViewportSize=visible;bar.SmallChange=Math.Min(1,visible/8);bar.LargeChange=visible*.75;bar.Value=Math.Clamp(start,0,bar.Maximum);}finally{updating=false;}}
 private double PlotWidth=>Math.Max(1,ActualWidth-Keys);
 private double X(double time)=>Keys+(time-start)/visible*PlotWidth;
 private double Row=>Math.Max(1,(ActualHeight-Ruler)/(high-low+1));
 private string NoteName(int pitch)=>new[]{"C","C#","D","D#","E","F","F#","G","G#","A","A#","B"}[pitch%12]+(pitch/12-1);
 private void Label(DrawingContext dc,string text,double x,double y,double size,Brush color){
  var ft=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,font,size,color,VisualTreeHelper.GetDpi(this).PixelsPerDip);dc.DrawText(ft,new Point(x,y));
 }
 protected override void OnRender(DrawingContext dc){
  base.OnRender(dc);if(ActualWidth<=Keys+2||ActualHeight<=Ruler+2)return;
  if(dirty||cached==null){cached=new DrawingGroup();using(var draw=cached.Open()){
   draw.DrawRectangle(dark,null,new Rect(0,0,ActualWidth,ActualHeight));
   for(int pitch=low;pitch<=high;pitch++){
    double y=Ruler+(high-pitch)*Row;bool sharp=pitch%12 is 1 or 3 or 6 or 8 or 10;
    draw.DrawRectangle(sharp?black:white,null,new Rect(0,y,Keys-1,Row));
    if(!sharp)draw.DrawRectangle(Frozen(23,28,49),null,new Rect(Keys,y,PlotWidth,Row));
    draw.DrawLine(pitch%12==0?strong:thin,new Point(0,y),new Point(ActualWidth,y));
    if(Row>=10||pitch%12==0)Label(draw,NoteName(pitch),5,y+Math.Max(0,(Row-11)/2),Math.Clamp(Row,9,12),muted);
   }
   double beat=60/bpm,measure=beat*4;double step=PlotWidth*beat/visible>=11?beat:measure;
   while(PlotWidth*step/visible<30)step*=2;
   double first=Math.Floor(start/step)*step;
   for(double t=first;t<=start+visible+.001;t+=step){if(t<start)continue;double xx=X(t);bool barLine=Math.Abs(t/measure-Math.Round(t/measure))<.001;
    draw.DrawLine(barLine?strong:thin,new Point(xx,Ruler),new Point(xx,ActualHeight));
    if(barLine||step>=measure){int number=(int)Math.Floor(t/measure+.001)+1;Label(draw,number.ToString(CultureInfo.InvariantCulture),xx+3,4,11,muted);}
   }
   draw.PushClip(new RectangleGeometry(new Rect(Keys,Ruler,PlotWidth,ActualHeight-Ruler)));
   foreach(var n in notes){if(n.Start>start+visible)break;if(n.End<start||n.Pitch<low||n.Pitch>high)continue;
    double left=X(Math.Max(start,n.Start)),right=X(Math.Min(start+visible,n.End)),yy=Ruler+(high-n.Pitch)*Row;
    draw.DrawRoundedRectangle(n.Pitch%2==0?ink:accent,null,new Rect(left,yy+1,Math.Max(1.5,right-left),Math.Max(1,Row-2)),2,2);
   }
   draw.Pop();draw.DrawLine(strong,new Point(Keys,0),new Point(Keys,ActualHeight));draw.DrawLine(strong,new Point(0,Ruler),new Point(ActualWidth,Ruler));
   Label(draw,"MIDI",5,5,11,muted);
  }dirty=false;}
  dc.DrawDrawing(cached);
  if(playhead>=start&&playhead<=start+visible){double px=X(playhead);dc.DrawLine(playPen,new Point(px,Ruler),new Point(px,ActualHeight));var marker=new StreamGeometry();using(var g=marker.Open()){g.BeginFigure(new Point(px-5,Ruler-8),true,true);g.LineTo(new Point(px+5,Ruler-8),true,false);g.LineTo(new Point(px,Ruler),true,false);g.BeginFigure(new Point(px-5,ActualHeight),true,true);g.LineTo(new Point(px+5,ActualHeight),true,false);g.LineTo(new Point(px,ActualHeight-7),true,false);}marker.Freeze();dc.DrawGeometry(ink,null,marker);}
 }
 internal void SetPlayhead(double value,bool follow){
  playhead=Math.Clamp(value,0,duration);
  if(follow&&(playhead<start||playhead>start+visible*.94)){start=Math.Clamp(playhead-visible*.12,0,Math.Max(0,duration-visible));UpdateBar();dirty=true;}
  InvalidateVisual();
 }
 internal void ReplaceNotes(MidiPreviewNote[] source,double length){notes=source.OrderBy(n=>n.Start).ToArray();duration=Math.Max(.1,length);visible=Math.Clamp(visible,Math.Min(1,duration),duration);start=Math.Clamp(start,0,Math.Max(0,duration-visible));playhead=Math.Min(playhead,duration);dirty=true;UpdateBar();InvalidateVisual();}
 internal void ResetZoom(){start=0;visible=Math.Min(duration,18);UpdateBar();dirty=true;InvalidateVisual();}
 protected override void OnMouseWheel(MouseWheelEventArgs e){
  double factor=e.Delta>0?.78:1.28;double frac=Math.Clamp((e.GetPosition(this).X-Keys)/PlotWidth,0,1);double anchor=start+frac*visible;
  visible=Math.Clamp(visible*factor,Math.Min(1,duration),duration);start=Math.Clamp(anchor-frac*visible,0,Math.Max(0,duration-visible));UpdateBar();dirty=true;InvalidateVisual();e.Handled=true;
 }
 private bool seeking;
 private void SeekAt(Point p)=>SeekRequested?.Invoke(Math.Clamp(start+(p.X-Keys)/PlotWidth*visible,0,duration));
 protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){var p=e.GetPosition(this);if(p.X<Keys)return;seeking=true;CaptureMouse();SeekAt(p);e.Handled=true;}
 protected override void OnMouseMove(MouseEventArgs e){if(seeking&&e.LeftButton==MouseButtonState.Pressed)SeekAt(e.GetPosition(this));}
 protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){if(!seeking)return;seeking=false;ReleaseMouseCapture();SeekAt(e.GetPosition(this));e.Handled=true;}
 protected override void OnLostMouseCapture(MouseEventArgs e){seeking=false;base.OnLostMouseCapture(e);}
}