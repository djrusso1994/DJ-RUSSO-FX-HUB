using System.Windows;using System.Windows.Media;using System.Windows.Threading;using System.Windows.Media.Imaging;
namespace VocalRemoverX;
public sealed class WaveDisplay:FrameworkElement{
 private readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(50)};private float[] peaks=Array.Empty<float>();private bool processing;private double playhead,scan,completeUntil;private int profile=1;private StreamGeometry? cachedWave;private BitmapSource? waveBitmap,playedBitmap,resizePreview,resizePlayedPreview;private double bitmapDpiX,bitmapDpiY;private int rasterGeneration;private bool rasterPending;private CancellationTokenSource? rasterCancel;private Size cachedSize;private bool completionActive;private bool? diagnosticBitmap;private readonly DispatcherTimer rasterDelay=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(180)};private bool interactiveResize,workerRunning,settled,geometryInteractive,zoomPreviewRequested;private long gestureAt;private const double TimelineHeight=28;private static readonly Typeface UiFace=new("Segoe UI");private static readonly Typeface TimelineFace=new(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);private readonly System.Windows.Controls.ToolTip waveTip=new();private long hoverStamp;internal string HoverHint{get;set;}="Mouse wheel: zoom · Double-click: reset";private double zoom=1,offset; private double duration;private readonly DrawingVisual playbackLayer=new();private DrawingGroup? timeline;private double timelineDuration=-1,timelineZoom=-1,timelineOffset=-1,timelineDpi=-1;private Size timelineSize;
 private string placeholder="WAVEFORM";public string Placeholder{get=>placeholder;set{if(placeholder==value)return;placeholder=value;InvalidateVisual();}}
 public bool HasPeaks=>peaks.Length>0;public double Duration{get=>duration;set{if(Math.Abs(duration-value)<.00001)return;duration=value;timeline=null;InvalidateVisual();}} public double FractionAt(double x)=>Math.Clamp(offset+Math.Clamp(x/Math.Max(1,ActualWidth),0,1)/zoom,0,1); internal (double Zoom,double Offset) Viewport=>(zoom,offset);internal event Action? ViewportChanged;
 internal bool Interacting=>interactiveResize||Environment.TickCount64-gestureAt<180;
 internal void RestoreViewport(double z,double o){double nz=Math.Clamp(z,1,16),no=Math.Clamp(o,0,1-1/nz);if(nz==zoom&&no==offset)return;zoom=nz;offset=no;ClearResizePreview();cachedWave=null;InvalidateRaster();InvalidateVisual();ViewportChanged?.Invoke();}
 public void ResetZoom()=>RestoreViewport(1,0);
 internal void ZoomAt(double u,int delta){if(peaks.Length==0)return;using var trace=HubPerformanceTrace.Measure("wave.zoom.input");u=Math.Clamp(u,0,1);double anchor=offset+u/zoom;double next=Math.Clamp(zoom*Math.Pow(1.35,delta/120d),1,16);if(Math.Abs(next-zoom)<.00001)return;zoom=next;offset=Math.Clamp(anchor-u/zoom,0,1-1/zoom);gestureAt=Environment.TickCount64;ClearResizePreview();zoomPreviewRequested=true;cachedWave=null;InvalidateRaster();InvalidateVisual();ViewportChanged?.Invoke();}
 internal void PanTo(double start){
  if(peaks.Length==0||zoom<=1||!double.IsFinite(start))return;
  double next=Math.Clamp(start,0,1-1/zoom);if(Math.Abs(next-offset)<1e-8)return;
  using var trace=HubPerformanceTrace.Measure("wave.pan.input");
  offset=next;gestureAt=Environment.TickCount64;ClearResizePreview();zoomPreviewRequested=true;cachedWave=null;InvalidateRaster();InvalidateVisual();ViewportChanged?.Invoke();
 }
 internal void SetInteractiveResize(bool active){
  if(interactiveResize==active)return;interactiveResize=active;HubPerformanceTrace.Mark(active?"resize.wave.begin":"resize.wave.end");
  if(active){
   // A raster of the same source and viewport is valid at any preview size.
   // Keep in-flight work too: its result is a useful snapshot for the gesture.
   rasterDelay.Stop();
   HubPerformanceTrace.Mark(waveBitmap!=null||resizePreview!=null?"wave.resize.snapshot.reuse":"wave.resize.snapshot.request");
  }else{
   RetainSizePreview();
   cachedWave=null;InvalidateRaster();
  }
  InvalidateVisual();
 }
 private void ClearResizePreview(){resizePreview=null;resizePlayedPreview=null;zoomPreviewRequested=false;}
 private void RetainSizePreview(){if(waveBitmap==null)return;resizePreview=waveBitmap;resizePlayedPreview=playedBitmap;HubPerformanceTrace.Mark("wave.size.snapshot.retained");}
 protected override void OnMouseWheel(System.Windows.Input.MouseWheelEventArgs e){if(peaks.Length==0)return;ZoomAt(e.GetPosition(this).X/Math.Max(1,ActualWidth),e.Delta);e.Handled=true;}public int Profile{get=>profile;set{if(profile==value)return;profile=value;InvalidateVisual();}}
 public bool Processing{get=>processing;set{if(processing==value)return;processing=value;if(value&&IsLoaded)timer.Start();else if(!completionActive)timer.Stop();InvalidateVisual();}}public double ScanProgress{get;set;}
 public double Playhead{get=>playhead;set{if(Math.Abs(playhead-value)>.00005){playhead=value;DrawPlayback();}}}
 protected override int VisualChildrenCount=>1;protected override Visual GetVisualChild(int index)=>index==0?playbackLayer:throw new ArgumentOutOfRangeException(nameof(index));public WaveDisplay(){AddVisualChild(playbackLayer);ToolTip=waveTip;waveTip.Content=HoverHint;ToolTipOpening+=(_,_)=>RefreshHoverTip();rasterDelay.Tick+=(_,_)=>{rasterDelay.Stop();if(!IsLoaded||interactiveResize)return;settled=true;InvalidateVisual();};timer.Tick+=(_,_)=>{if((processing||completionActive)&&IsVisible&&Window.GetWindow(this)?.WindowState!=WindowState.Minimized){scan=(scan+.018)%1;if(completionActive&&Environment.TickCount64>=completeUntil)completionActive=false;InvalidateVisual();if(!processing&&!completionActive)timer.Stop();}};Loaded+=(_,_)=>{if(processing||completionActive)timer.Start();};Unloaded+=(_,_)=>{timer.Stop();ClearResizePreview();InvalidateRaster();rasterDelay.Stop();};ClipToBounds=true;}
 public void SetPeaks(float[] data){peaks=data;ClearResizePreview();cachedWave=null;InvalidateRaster();InvalidateVisual();ViewportChanged?.Invoke();}public void Complete(){completeUntil=Environment.TickCount64+1400;completionActive=true;if(IsLoaded)timer.Start();InvalidateVisual();}
 private void RefreshHoverTip(){string next=duration>0&&HasPeaks?WaveTimeline.Format(FractionAt(System.Windows.Input.Mouse.GetPosition(this).X)*duration,3)+"\n"+HoverHint:HoverHint;if(!Equals(waveTip.Content,next))waveTip.Content=next;}
 protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e){base.OnMouseMove(e);if(!waveTip.IsOpen)return;long now=Environment.TickCount64;if(now-hoverStamp<100)return;hoverStamp=now;RefreshHoverTip();}
 private static Brush B(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;b.Freeze();return b;}
 private static readonly Brush cyan=B("#7CEFFF"),violet=B("#AF75FF"),dim=B("#6072A0"),grid=B("#243051"),glow=B("#337CEFFF"),white=B("#EAFBFF"),stampBrush=B("#E022304D"),timelineInk=B("#B7C7E9");
 private static Pen MakePen(Brush b,double width){var p=new Pen(b,width);p.Freeze();return p;}
 private static Brush Gradient(){var b=new LinearGradientBrush(Color.FromRgb(177,111,255),Color.FromRgb(87,224,255),new Point(0,.5),new Point(1,.5));b.Freeze();return b;} private static readonly Pen WavePen=MakePen(Gradient(),1.7),PlayedPen=MakePen(cyan,1.7),GridPen=MakePen(grid,.6),MidPen=MakePen(dim,.7),CursorPen=MakePen(white,1.3);
 protected override void OnRender(DrawingContext dc){using var trace=HubPerformanceTrace.Measure("wave.render");double w=ActualWidth,h=Math.Max(1,ActualHeight-TimelineHeight);double head=(playhead-offset)*zoom;if(w<2||h<2)return;dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));DrawTimeline(dc,w,h);dc.DrawLine(MidPen,new Point(0,h/2),new Point(w,h/2));if(peaks.Length>0){
  if(zoomPreviewRequested)BuildZoomPreview(w,h);
  if(!interactiveResize&&Interacting&&cachedWave==null&&resizePreview!=null){
   // The preview is rasterized for the actual new viewport, not a misleading stretched old viewport.
   ReportRasterPath(true);dc.DrawImage(resizePreview,new Rect(0,0,w,h));
  }else if(interactiveResize){
   // No dimension-dependent raster invalidation or geometry regeneration per resize frame.
   if(waveBitmap==null&&resizePreview==null)RequestRaster(w,h);
   var image=waveBitmap??resizePreview;
   if(image!=null){ReportRasterPath(true);dc.DrawImage(image,new Rect(0,0,w,h));}
   else{if(cachedWave==null)BuildGeometry(w,h);ReportRasterPath(false);DrawCachedGeometry(dc,WavePen,w,h);}
  }else{
   if(cachedWave==null||cachedSize!=new Size(w,h)||geometryInteractive!=Interacting){if(cachedWave!=null&&cachedSize!=new Size(w,h))RetainSizePreview();BuildGeometry(w,h);InvalidateRaster();}
   EnsureBitmaps(w,h);
   var image=waveBitmap??resizePreview;ReportRasterPath(image!=null);
   if(image!=null)dc.DrawImage(image,new Rect(0,0,w,h));else dc.DrawGeometry(null,WavePen,cachedWave);
  }}else{var text=new FormattedText(placeholder,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,UiFace,13,dim,VisualTreeHelper.GetDpi(this).PixelsPerDip);dc.DrawText(text,new Point((w-text.Width)/2,(h-text.Height)/2));}
 if(processing&&profile!=0){double x=scan*w;var g=new LinearGradientBrush(Color.FromArgb(0,115,235,255),Color.FromArgb(90,115,235,255),new Point(0,0),new Point(1,0));dc.DrawRectangle(g,null,new Rect(Math.Max(0,x-45),0,Math.Min(45,x),h));dc.DrawLine(new Pen(cyan,2),new Point(x,0),new Point(x,h));if(profile==2)dc.DrawLine(new Pen(glow,9),new Point(x,0),new Point(x,h));for(int i=0;i<14;i++){double px=(x+i*41.7)%w,py=(i*23.7+scan*h)%h;dc.DrawEllipse(i%2==0?cyan:violet,null,new Point(px,py),.9,.9);}}
 if(Environment.TickCount64<completeUntil&&profile!=0){double fade=(completeUntil-Environment.TickCount64)/1400d;var b=new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(fade,0,1)*80),124,239,255));dc.DrawRectangle(b,null,new Rect(0,0,w,h));}
 dc.DrawLine(GridPen,new Point(0,h),new Point(w,h));DrawPlayback();}

 private void BuildZoomPreview(double width,double height){
  zoomPreviewRequested=false;
  if(peaks.Length==0||width<2||height<2)return;
  // Bounded pixel budget: avoid submitting hundreds of vector strokes to WPF's compositor per wheel step.
  // Preview and played layer use identical current viewport coordinates and colors.
  int pw=Math.Clamp((int)Math.Ceiling(width),1,1536),ph=Math.Clamp((int)Math.Ceiling(height),1,128);
  try{
   var images=Rasterize(peaks,zoom,offset,width,height,pw,ph,CancellationToken.None,true);
   resizePreview=images.Item1;resizePlayedPreview=images.Item2;HubPerformanceTrace.Mark("wave.zoom.preview.ready");
  }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.GetType().Name);HubPerformanceTrace.Mark("wave.zoom.preview.failed");}
 }
 private void BuildGeometry(double w,double h){using var geometryTrace=HubPerformanceTrace.Measure("wave.geometry.ui");cachedSize=new Size(w,h);geometryInteractive=Interacting;var g=new StreamGeometry();using(var ctx=g.Open()){int first=Math.Clamp((int)(offset*peaks.Length),0,peaks.Length-1),last=Math.Clamp((int)Math.Ceiling((offset+1/zoom)*peaks.Length),first+1,peaks.Length),count=last-first;int n=Math.Max(1,Math.Min(count,Math.Min(Interacting?320:1600,(int)(w/2.5))));for(int i=0;i<n;i++){int a=first+i*count/n,b=Math.Max(a+1,first+(i+1)*count/n);float peak=0;for(int j=a;j<b;j++)peak=Math.Max(peak,peaks[j]);double xx=(i+.5)*w/n,yy=Math.Max(1,peak*h*.43);ctx.BeginFigure(new Point(xx,h/2-yy),false,false);ctx.LineTo(new Point(xx,h/2+yy),true,false);}}g.Freeze();cachedWave=g;
 }
 private void ReportRasterPath(bool bitmap){if(diagnosticBitmap!=bitmap){diagnosticBitmap=bitmap;HubPerformanceTrace.Mark(bitmap?"wave.path.bitmap":"wave.path.vector");}}
 private void DrawCachedGeometry(DrawingContext dc,Pen pen,double width,double height){
  if(cachedWave==null||cachedSize.Width<=0||cachedSize.Height<=0)return;
  if(cachedSize.Width==width&&cachedSize.Height==height){dc.DrawGeometry(null,pen,cachedWave);return;}
  var scale=new ScaleTransform(width/cachedSize.Width,height/cachedSize.Height);scale.Freeze();
  dc.PushTransform(scale);dc.DrawGeometry(null,pen,cachedWave);dc.Pop();
 }
 private void DrawTimeline(DrawingContext dc,double w,double h){
  if(duration<=0){for(int i=1;i<8;i++)dc.DrawLine(GridPen,new Point(w*i/8,0),new Point(w*i/8,h));return;}
  double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
  if(timeline==null||timelineSize!=new Size(w,h)||timelineDuration!=duration||timelineZoom!=zoom||timelineOffset!=offset||timelineDpi!=dpi){
   using var trace=HubPerformanceTrace.Measure("wave.timeline.labels");
   timelineSize=new Size(w,h);timelineDuration=duration;timelineZoom=zoom;timelineOffset=offset;timelineDpi=dpi;
   var layout=WaveTimeline.Build(duration,zoom,offset,w);var labels=new DrawingGroup();
   using(var ctx=labels.Open()){
    double lastRight=double.NegativeInfinity;int decimals=layout.Step<.1?2:layout.Step<1?1:0;
    foreach(var tick in layout.Ticks){
     double x=tick.Fraction*w;
     if(x>1&&x<w-1)ctx.DrawLine(GridPen,new Point(x,0),new Point(x,h));
     ctx.DrawLine(GridPen,new Point(x,h),new Point(x,h+4));
     var label=new FormattedText(WaveTimeline.Format(tick.Seconds,decimals),System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,TimelineFace,12,timelineInk,dpi);
     double left=Math.Clamp(x-label.Width/2,4,Math.Max(4,w-label.Width-4));
     if(left<lastRight+6||left+label.Width>w-2)continue;
     ctx.DrawText(label,new Point(left,h+6));lastRight=left+label.Width;
    }
   }
   labels.Freeze();timeline=labels;
  }
  dc.DrawDrawing(timeline);
 }
 private void InvalidateRaster(){
  rasterGeneration++;rasterPending=false;waveBitmap=null;playedBitmap=null;settled=false;
  var old=rasterCancel;rasterCancel=null;old?.Cancel();rasterDelay.Stop();if(IsLoaded&&!interactiveResize)rasterDelay.Start();
 }
 private void EnsureBitmaps(double width,double height){
  if(cachedWave==null||peaks.Length==0)return;var dpi=VisualTreeHelper.GetDpi(this);
  if(bitmapDpiX!=dpi.DpiScaleX||bitmapDpiY!=dpi.DpiScaleY){RetainSizePreview();InvalidateRaster();bitmapDpiX=dpi.DpiScaleX;bitmapDpiY=dpi.DpiScaleY;}
  if(waveBitmap!=null||rasterPending||workerRunning||!settled||Interacting||!IsLoaded)return;
  RequestRaster(width,height);
 }
 private void RequestRaster(double width,double height){
  if(waveBitmap!=null||rasterPending||workerRunning||!IsLoaded||peaks.Length==0||width<2||height<2)return;
  var dpi=VisualTreeHelper.GetDpi(this);var source=peaks;double z=zoom,o=offset;
  int pw=Math.Clamp((int)Math.Ceiling(width*dpi.DpiScaleX),1,4096),ph=Math.Clamp((int)Math.Ceiling(height*dpi.DpiScaleY),1,2048);
  // Bound memory bandwidth at 4K. Vector geometry remains sharp while interaction is active.
  double scale=Math.Min(1,Math.Sqrt(1600000d/(pw*(double)ph)));pw=Math.Max(1,(int)(pw*scale));ph=Math.Max(1,(int)(ph*scale));
  int generation=rasterGeneration;var cts=new CancellationTokenSource();rasterCancel=cts;rasterPending=true;workerRunning=true;HubPerformanceTrace.Mark("wave.raster.start");
  _=BuildRasterAsync(source,z,o,width,height,pw,ph,generation,cts);
 }
 private async Task BuildRasterAsync(float[] source,double z,double o,double width,double height,int pw,int ph,int generation,CancellationTokenSource cts){
  try{
   var images=await Task.Run(()=>Rasterize(source,z,o,width,height,pw,ph,cts.Token),cts.Token);
   if(generation!=rasterGeneration||cts.IsCancellationRequested)return;
   waveBitmap=images.Item1;playedBitmap=images.Item2;if(interactiveResize)HubPerformanceTrace.Mark("wave.resize.snapshot.ready");else{if(resizePreview!=null)HubPerformanceTrace.Mark("wave.resize.final.ready");ClearResizePreview();}HubPerformanceTrace.Mark("wave.raster.complete");InvalidateVisual();
  }catch(OperationCanceledException){HubPerformanceTrace.Mark("wave.raster.cancel");}catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex.GetType().Name);}
  finally{workerRunning=false;if(generation==rasterGeneration){rasterPending=false;if(ReferenceEquals(rasterCancel,cts))rasterCancel=null;}else if(IsLoaded&&((settled&&!Interacting)||(interactiveResize&&waveBitmap==null&&resizePreview==null)))InvalidateVisual();cts.Dispose();}
 }
 private static (BitmapSource,BitmapSource) Rasterize(float[] source,double z,double o,double width,double height,int pw,int ph,CancellationToken token,bool preview=false){
  using var trace=HubPerformanceTrace.Measure(preview?"wave.zoom.preview.ui":"wave.rasterize.background");
  int stride=pw*4;var original=new byte[stride*ph];var played=new byte[stride*ph];
  double sx=pw/width,sy=ph/height,halfStroke=.85*sx;
  int first=Math.Clamp((int)(o*source.Length),0,source.Length-1),last=Math.Clamp((int)Math.Ceiling((o+1/z)*source.Length),first+1,source.Length),count=last-first;
  int n=Math.Max(1,Math.Min(count,(int)(width/2.5)));
  for(int i=0;i<n;i++){
   if((i&31)==0)token.ThrowIfCancellationRequested();
   int a=first+i*count/n,b=Math.Max(a+1,first+(i+1)*count/n);float peak=0;for(int j=a;j<b;j++)peak=Math.Max(peak,source[j]);
   double center=(i+.5)*pw/n,dy=Math.Max(1,peak*height*.43)*sy,top=ph*.5-dy,bottom=ph*.5+dy;
   double f=(i+.5)/n;int r=(int)Math.Round(177+(87-177)*f),g=(int)Math.Round(111+(224-111)*f),bl=255;
   int x0=Math.Max(0,(int)Math.Floor(center-halfStroke)),x1=Math.Min(pw-1,(int)Math.Ceiling(center+halfStroke)),y0=Math.Max(0,(int)Math.Floor(top)),y1=Math.Min(ph-1,(int)Math.Ceiling(bottom));
   for(int xx=x0;xx<=x1;xx++){
    double coverageX=Math.Clamp(Math.Min(xx+1,center+halfStroke)-Math.Max(xx,center-halfStroke),0,1);
    if(coverageX<=0)continue;
    for(int yy=y0;yy<=y1;yy++){
     double coverageY=Math.Clamp(Math.Min(yy+1,bottom)-Math.Max(yy,top),0,1);
     int alpha=(int)Math.Round(255*coverageX*coverageY);if(alpha==0)continue;
     int k=yy*stride+xx*4;if(alpha<original[k+3])continue;
     original[k]=(byte)(bl*alpha/255);original[k+1]=(byte)(g*alpha/255);original[k+2]=(byte)(r*alpha/255);original[k+3]=(byte)alpha;
     played[k]=(byte)alpha;played[k+1]=(byte)(239*alpha/255);played[k+2]=(byte)(124*alpha/255);played[k+3]=(byte)alpha;
    }
   }
  }
  token.ThrowIfCancellationRequested();
  BitmapSource Build(byte[] pixels){var image=BitmapSource.Create(pw,ph,pw*96/width,ph*96/height,PixelFormats.Pbgra32,null,pixels,stride);image.Freeze();return image;}
  return(Build(original),Build(played));
 }
 protected override HitTestResult HitTestCore(PointHitTestParameters p)=>new PointHitTestResult(this,p.HitPoint);
 private void DrawPlayback(){
  using var trace=HubPerformanceTrace.Measure("wave.cursor");
  using var dc=playbackLayer.RenderOpen();double width=ActualWidth,height=Math.Max(1,ActualHeight-TimelineHeight);double head=(playhead-offset)*zoom;
  if(width<2||height<2||peaks.Length==0)return;
  var playedImage=playedBitmap??resizePlayedPreview;if(cachedWave==null&&playedImage==null)return;
  if(head>0){var clip=new RectangleGeometry(new Rect(0,0,width*Math.Min(1,head),height));clip.Freeze();dc.PushClip(clip);if(playedImage!=null)dc.DrawImage(playedImage,new Rect(0,0,width,height));else DrawCachedGeometry(dc,PlayedPen,width,height);dc.Pop();}
  if(head>=0&&head<=1){double pos=head*width;dc.DrawLine(CursorPen,new Point(pos,0),new Point(pos,height));var marker=new StreamGeometry();using(var g=marker.Open()){g.BeginFigure(new Point(pos-5,0),true,true);g.LineTo(new Point(pos+5,0),true,false);g.LineTo(new Point(pos,7),true,false);g.BeginFigure(new Point(pos-5,height),true,true);g.LineTo(new Point(pos+5,height),true,false);g.LineTo(new Point(pos,height-7),true,false);}marker.Freeze();dc.DrawGeometry(cyan,null,marker);if(duration>0){string stamp=WaveTimeline.Format(Math.Clamp(playhead,0,1)*duration,3);var ft=new FormattedText(stamp,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,TimelineFace,12,white,VisualTreeHelper.GetDpi(this).PixelsPerDip);double xx=Math.Clamp(pos+8,0,Math.Max(0,width-ft.Width-8));dc.DrawRoundedRectangle(stampBrush,GridPen,new Rect(xx,5,ft.Width+7,ft.Height+4),3,3);dc.DrawText(ft,new Point(xx+3,7));}}
 }
}
