using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace DJRussoFXHub;

// Observe only the HWNDs in the current HUB modal chain. No desktop-wide hook,
// mouse polling, click interception, input logging or new modal window.
internal sealed class GlassFocusFeedback:IDisposable
{
    private readonly Window dialog;
    private readonly bool canClose;
    private readonly SubclassProc callback;
    private readonly UIntPtr subclassId;
    private readonly List<IntPtr> windows=new();
    private static long nextId;
    private FocusAdorner? adorner;
    private AdornerLayer? layer;
    private long lastSignal=-10000;
    private bool disposed;
    private DispatcherOperation? pending;
    private delegate IntPtr SubclassProc(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp,UIntPtr id,UIntPtr data);
    [DllImport("comctl32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(IntPtr hwnd,SubclassProc proc,UIntPtr id,UIntPtr data);
    [DllImport("comctl32.dll")]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(IntPtr hwnd,SubclassProc proc,UIntPtr id);
    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr hwnd);

    public GlassFocusFeedback(Window dialog,bool canClose)
    {
        this.dialog=dialog;this.canClose=canClose;callback=OnMessage;
        subclassId=new UIntPtr((ulong)Interlocked.Increment(ref nextId));
        dialog.Loaded+=OnLoaded;
        dialog.Closed+=OnClosed;
    }
    private void OnLoaded(object sender,RoutedEventArgs e)
    {
        if(disposed||windows.Count>0)return;
        for(Window? w=dialog;w!=null;w=w.Owner)
        {
            var hwnd=new WindowInteropHelper(w).Handle;
            if(hwnd!=IntPtr.Zero&&SetWindowSubclass(hwnd,callback,subclassId,UIntPtr.Zero))windows.Add(hwnd);
        }
    }
    private static bool Down(int message)=>message is 0x0201 or 0x0203 or 0x0204 or 0x0206 or 0x0207 or 0x0209 or 0x020B or 0x020D or 0x00A1 or 0x00A3 or 0x00A4 or 0x00A6 or 0x00A7 or 0x00A9 or 0x00AB or 0x00AD;
    private IntPtr OnMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp,UIntPtr id,UIntPtr data)
    {
        try{
            long bits=lp.ToInt64();
            int hit=unchecked((short)(bits&0xffff)),mouse=(int)((bits>>16)&0xffff);
            // DefWindowProc handles HTERROR + button down with its normal
            // Windows beep. Observe the same message without consuming it.
            bool blocked=msg==0x0020&&hit==-2&&Down(mouse);
            // Some window chrome paths deliver WM_MOUSEACTIVATE to the disabled owner.
            if(msg==0x0021&&Down(mouse)&&hwnd!=new WindowInteropHelper(dialog).Handle&&!IsWindowEnabled(hwnd))blocked=true;
            if(blocked&&GlassModal.IsTopModal(dialog))Signal();
        }catch{/* Never interrupt native window dispatch. */}
        return DefSubclassProc(hwnd,msg,wp,lp);
    }
    private void Signal()
    {
        long now=Environment.TickCount64;
        if(disposed||now-lastSignal<500||pending?.Status==DispatcherOperationStatus.Pending)return;
        lastSignal=now;
        pending=dialog.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{
            pending=null;
            if(disposed||!dialog.IsVisible||!GlassModal.IsTopModal(dialog)||dialog.Content is not UIElement root)return;
            if(adorner==null){
                layer=AdornerLayer.GetAdornerLayer(root);
                if(layer==null)return;
                adorner=new FocusAdorner(root,dialog,canClose);layer.Add(adorner);
            }
            adorner.Start();
        }));
    }
    private void OnClosed(object? sender,EventArgs e)=>Dispose();
    public void Dispose()
    {
        if(disposed)return;disposed=true;
        pending?.Abort();pending=null;
        dialog.Loaded-=OnLoaded;dialog.Closed-=OnClosed;
        foreach(var hwnd in windows)RemoveWindowSubclass(hwnd,callback,subclassId);
        windows.Clear();
        if(adorner!=null){adorner.Stop();layer?.Remove(adorner);adorner=null;}
        layer=null;
    }

    private sealed class FocusAdorner:Adorner
    {
        private readonly Window dialog;
        private readonly bool canClose;
        private readonly DispatcherTimer timer=new(DispatcherPriority.Render);
        private readonly Stopwatch clock=new();
        private int profile;
        private bool light;
        private Pen[] core=Array.Empty<Pen>(),halo=Array.Empty<Pen>();
        private Brush[] dots=Array.Empty<Brush>();
        private Pen? pulse;
        private Brush? hintBackground,hintForeground;
        private FormattedText? hint;
        private static SolidColorBrush Ink(Color c,double alpha=1){
            var b=new SolidColorBrush(c){Opacity=alpha};b.Freeze();return b;
        }
        private static Pen Line(Color color,double opacity,double width){
            var p=new Pen(Ink(color,opacity),width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};p.Freeze();return p;
        }
        public FocusAdorner(UIElement element,Window dialog,bool canClose):base(element)
        {
            this.dialog=dialog;this.canClose=canClose;IsHitTestVisible=false;Focusable=false;
            timer.Tick+=(_,_)=>{
                if(!dialog.IsVisible||clock.ElapsedMilliseconds>=2350){Stop();return;}
                if(clock.ElapsedMilliseconds>1350&&timer.Interval.TotalMilliseconds<90)timer.Interval=TimeSpan.FromMilliseconds(100);
                InvalidateVisual();
            };
        }
        public void Start()
        {
            var hub=Application.Current?.MainWindow as MainWindow;
            profile=hub?.GraphicsProfile??1;
            var bg=dialog.TryFindResource("BgBrush") as SolidColorBrush??hub?.TryFindResource("BgBrush") as SolidColorBrush;
            light=bg!=null&&(bg.Color.R+bg.Color.G+bg.Color.B)>480;
            Color a=light?Color.FromRgb(0,116,146):Color.FromRgb(102,238,255);
            Color b=light?Color.FromRgb(111,63,180):Color.FromRgb(193,149,255);
            Color c=light?Color.FromRgb(163,49,139):Color.FromRgb(238,117,245);
            core=new Pen[26];halo=new Pen[26];
            for(int i=0;i<26;i++){
                double t=(i+1)/26d;
                Color x=t<.5?a:b,y=t<.5?b:c;double f=t<.5?t*2:(t-.5)*2;
                Color mix=Color.FromRgb((byte)(x.R+(y.R-x.R)*f),(byte)(x.G+(y.G-x.G)*f),(byte)(x.B+(y.B-x.B)*f));
                core[i]=Line(mix,Math.Pow(t,.8),profile==2?2.5:2);
                halo[i]=Line(mix,t*(profile==2?.20:.09),profile==2?7:4);
            }
            dots=new[]{Ink(a),Ink(b),Ink(c)};
            pulse=Line(b,.9,2);
            hintBackground=Ink(light?Color.FromRgb(246,246,253):Color.FromRgb(29,23,48),.98);
            hintForeground=Ink(light?Color.FromRgb(65,40,111):Color.FromRgb(231,213,255));
            int lang=hub?.DialogLanguageIndex??0;
            string message=canClose?
                new[]{"Close the active window to continue","Chiudi la finestra attiva per continuare","Cierra la ventana activa para continuar","Fermez la fenêtre active pour continuer","Aktives Fenster schließen, um fortzufahren"}[lang]:
                new[]{"Wait for the operation to finish","Attendi il completamento dell’operazione","Espera a que termine la operación","Attendez la fin de l’opération","Warte, bis der Vorgang abgeschlossen ist"}[lang];
            hint=new FormattedText(message,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                new Typeface(hub?.FontFamily??new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),13,hintForeground,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            // Never queue overlapping effects; a rapid second click leaves
            // the existing circuit running. No timer is active while idle.
            if(timer.IsEnabled&&clock.ElapsedMilliseconds<1350)return;
            timer.Interval=TimeSpan.FromMilliseconds(profile==2&&(RenderCapability.Tier>>16)==2?16:33);
            clock.Restart();timer.Start();InvalidateVisual();
        }
        public void Stop(){timer.Stop();clock.Reset();InvalidateVisual();}
        private static Point Along(Rect r,double radius,double distance)
        {
            double h=r.Width-2*radius,v=r.Height-2*radius,q=Math.PI*radius/2;
            if(distance<=h)return new Point(r.Left+radius+distance,r.Top);
            distance-=h;if(distance<=q)return Arc(r.Right-radius,r.Top+radius,-Math.PI/2+distance/radius,radius);
            distance-=q;if(distance<=v)return new Point(r.Right,r.Top+radius+distance);
            distance-=v;if(distance<=q)return Arc(r.Right-radius,r.Bottom-radius,distance/radius,radius);
            distance-=q;if(distance<=h)return new Point(r.Right-radius-distance,r.Bottom);
            distance-=h;if(distance<=q)return Arc(r.Left+radius,r.Bottom-radius,Math.PI/2+distance/radius,radius);
            distance-=q;if(distance<=v)return new Point(r.Left,r.Bottom-radius-distance);
            distance-=v;return Arc(r.Left+radius,r.Top+radius,Math.PI+Math.Min(q,distance)/radius,radius);
        }
        private static Point Arc(double x,double y,double angle,double radius)=>new(x+radius*Math.Cos(angle),y+radius*Math.Sin(angle));
        protected override void OnRender(DrawingContext dc)
        {
            if(!clock.IsRunning||RenderSize.Width<30||RenderSize.Height<30)return;
            double t=clock.Elapsed.TotalMilliseconds/1350;
            var r=new Rect(3,3,RenderSize.Width-6,RenderSize.Height-6);
            double radius=Math.Min(11,Math.Min(r.Width,r.Height)/3);
            double length=2*(r.Width+r.Height-4*radius)+2*Math.PI*radius;
            if(t<1){
                double fade=Math.Min(1,t*9)*Math.Min(1,(1-t)*5);
                dc.PushOpacity(fade);
                if(profile==0){if(pulse!=null)dc.DrawRoundedRectangle(null,pulse,r,radius,radius);}
                else{
                    double tail=length*.19,head=t*(length+tail);
                    for(int i=0;i<26;i++){
                        double a=head-tail+i*tail/26,b=head-tail+(i+1)*tail/26;
                        if(b<0||a>length)continue;
                        var p=Along(r,radius,Math.Clamp(a,0,length));var q=Along(r,radius,Math.Clamp(b,0,length));
                        dc.DrawLine(halo[i],p,q);dc.DrawLine(core[i],p,q);
                    }
                    int count=profile==2?16:6;
                    for(int i=0;i<count;i++){
                        double d=head-12-i*7;if(d<0||d>length-1)continue;
                        Point p=Along(r,radius,d),q=Along(r,radius,d+1);
                        Vector tangent=q-p;if(tangent.Length<.001)continue;tangent.Normalize();
                        double offset=(3+i%4*2.1)*(1+Math.Sin(t*9+i)*.3);
                        Point point=p+new Vector(-tangent.Y,tangent.X)*offset;
                        double size=i%4==0?1.9:1.15;
                        dc.PushOpacity((1-i/(double)(count+2))*.95);
                        dc.DrawEllipse(dots[i%3],null,point,size,size);dc.Pop();
                    }
                }
                dc.Pop();
            }
            if(hint!=null&&hintBackground!=null){
                hint.MaxTextWidth=Math.Max(20,r.Width-46);
                double w=Math.Min(r.Width-14,hint.Width+24),h=hint.Height+12;
                double x=(RenderSize.Width-w)/2,y=r.Bottom-h-7;
                if(y>r.Top){
                    dc.PushOpacity(Math.Min(1,Math.Max(0,(2350-clock.Elapsed.TotalMilliseconds)/220)));
                    dc.DrawRoundedRectangle(hintBackground,pulse,new Rect(x,y,w,h),8,8);
                    dc.DrawText(hint,new Point(x+12,y+6));dc.Pop();
                }
            }
        }
    }
}
