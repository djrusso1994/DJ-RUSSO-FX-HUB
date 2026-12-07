using System.Diagnostics;using System.Runtime.CompilerServices;using System.Windows;using System.Windows.Controls;using System.Windows.Controls.Primitives;using System.Windows.Documents;using System.Windows.Input;using System.Windows.Media;
namespace VocalRemoverX;
internal static class ClickParticles
{
    private static bool registered;private static long lastBurst;
    private static readonly ConditionalWeakTable<FrameworkElement,HoverStamp> stamps=new();
    internal static double Intensity=20;
    private sealed class HoverStamp{public long Last; }
    public static void Register(){
        if(registered)return;registered=true;
        var handler=new MouseEventHandler(OnEnter);
        foreach(var type in new[]{typeof(ButtonBase),typeof(Border),typeof(ComboBox),typeof(ComboBoxItem),typeof(ListBoxItem),typeof(MenuItem),typeof(Slider),typeof(TextBox),typeof(TabItem)})
            EventManager.RegisterClassHandler(type,Mouse.MouseEnterEvent,handler,true);
    }
    private static void OnEnter(object sender,MouseEventArgs e){
        if(sender is not FrameworkElement el || !el.IsEnabled || !el.IsVisible || !el.IsMouseOver)return;
        if(el is Border && el.Cursor!=Cursors.Hand)return;
        if(el is Thumb || el is RepeatButton)return;
        Hover(el);
    }
    internal static void Hover(FrameworkElement el){
        using var trace=HubPerformanceTrace.Measure("particles.hover.schedule");
        var window=Window.GetWindow(el);
        if(Application.Current.MainWindow is MainWindow hub && (hub.GraphicsProfile==0||!hub.GraphicsActive||(ReferenceEquals(window,hub)&&!hub.GraphicsMotionActive)))return;
        if(window!=null&&GlassModal.IsBlurred(window))return;
        if(Intensity<=0 || window?.WindowState==WindowState.Minimized || !el.IsVisible || !el.IsEnabled || el.ActualWidth<8 || el.ActualHeight<5)return;
        var stamp=stamps.GetValue(el,_=>new HoverStamp());long now=Environment.TickCount64;
        if(now-stamp.Last<(Application.Current.MainWindow is MainWindow m&&m.IsSeparating?650:350)||now-lastBurst<100)return;stamp.Last=now;lastBurst=now;
        (Application.Current.MainWindow as MainWindow)?.NoteSeasonalHover();
        var layer=AdornerLayer.GetAdornerLayer(el);if(layer==null)return;
        try{
            var owner=window??Application.Current.MainWindow;
            var a=(owner?.TryFindResource("SecondaryBrush") as SolidColorBrush)?.Color??Color.FromRgb(125,239,255);
            var b=(owner?.TryFindResource("AccentBrush") as SolidColorBrush)?.Color??Color.FromRgb(163,106,255);
            var sparkle=new PerimeterSpark(el,layer,a,b);layer.Add(sparkle);sparkle.Start();
        }catch{}
    }
    private static SolidColorBrush FrozenParticleBrush(Color color,double opacity){
        var brush=new SolidColorBrush(color){Opacity=opacity};brush.Freeze();return brush;
    }
    private static Pen FrozenParticlePen(Color color,double opacity,double width){
        var pen=new Pen(FrozenParticleBrush(color,opacity),width);pen.Freeze();return pen;
    }
    private static readonly Brush ParticleCore=FrozenParticleBrush(Colors.White,.8);
    // Keep the same line/glow colors and fade, without a separate opacity group
    // for every moving particle. Quantize only alpha to 32 levels.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Pen,Pen?[]> fadedPens=new();
    private static readonly Brush[] fadedCores=Enumerable.Range(0,33).Select(i=>(Brush)FrozenParticleBrush(Colors.White,.8*i/32d)).ToArray();
    private static Pen FadedPen(Pen original,int alpha){
        var cache=fadedPens.GetValue(original,_=>new Pen?[33]);
        if(cache[alpha]!=null)return cache[alpha]!;
        var brush=(SolidColorBrush)original.Brush.Clone();brush.Opacity*=alpha/32d;brush.Freeze();
        var pen=new Pen(brush,original.Thickness);pen.Freeze();cache[alpha]=pen;return pen;
    }
    // Reuse the same frozen pens across hover bursts instead of allocating
    // two brushes and two pens for every particle on each pointer entry.
    private static (Color A,Color B) paletteKey;
    private static (Pen Glow,Pen Line)[,]? palettePens;
    private static (Pen Glow,Pen Line)[,] Pens(Color a,Color b){
        if(palettePens!=null&&paletteKey==(a,b))return palettePens;
        var colors=new[]{Colors.White,a,b};
        var pens=new (Pen Glow,Pen Line)[3,13];
        for(int c=0;c<3;c++)for(int i=0;i<13;i++){
            double radius=.8+i*1.6/12;
            pens[c,i]=(FrozenParticlePen(colors[c],.16,radius*4),FrozenParticlePen(colors[c],.9,radius));
        }
        paletteKey=(a,b);palettePens=pens;return pens;
    }
    private static readonly System.Collections.Generic.List<PerimeterSpark> activeSparks=new();internal static void ClearTransient(){foreach(var spark in activeSparks.ToArray())spark.Stop();}
    private static void TrackSpark(PerimeterSpark spark){
        // Keep the latest full-quality effects; prevent a rapid traversal
        // of a menu from leaving an unbounded trail of obsolete animations.
        int same=0;
        for(int i=activeSparks.Count-1;i>=0;i--)
            if(ReferenceEquals(activeSparks[i].Owner,spark.Owner)&&++same>=2)activeSparks[i].Stop();
        activeSparks.Add(spark);
    }
    private sealed class PerimeterSpark:AnimatedDrawingAdorner{
        private readonly AdornerLayer layer;
        private readonly (Point start,Vector direction,double radius,Pen glow,Pen line,double life)[] dots;
        private readonly Stopwatch clock=new();
        private IDisposable? motion;
        internal Window? Owner {get;}
        private bool stopped;
        public PerimeterSpark(FrameworkElement el,AdornerLayer layer,Color a,Color b):base(el){
            this.layer=layer;IsHitTestVisible=false;Owner=Window.GetWindow(el);
            var pens=Pens(a,b);
            double w=el.ActualWidth,h=el.ActualHeight;int n=Math.Max(1,(int)(Math.Clamp((int)((w+h)/6),16,76)*Intensity/100*(Application.Current.MainWindow is MainWindow hub&&hub.GraphicsProfile==2?1:.6)));
            dots=new (Point,Vector,double,Pen,Pen,double)[n];
            for(int i=0;i<n;i++){
                double u=Random.Shared.NextDouble(),v=Random.Shared.NextDouble(),speed=10+v*27;
                var point=(i%4) switch{0=>new Point(u*w,0),1=>new Point(w,u*h),2=>new Point(u*w,h),_=>new Point(0,u*h)};
                var direction=(i%4) switch{0=>new Vector((v-.5)*24,-speed),1=>new Vector(speed,(v-.5)*24),2=>new Vector((v-.5)*24,speed),_=>new Vector(-speed,(v-.5)*24)};
                if(i%3==0){point=new Point(u*w,v*h);direction=new Vector((u-.5)*25,(v-.5)*25);}
                double radius=.8+v*1.6;
                var pen=pens[i%4==0?0:i%3==0?2:1,Math.Clamp((int)Math.Round(v*12),0,12)];
                dots[i]=(point,direction,radius,pen.Glow,pen.Line,.65+u*.58);
            }
        }
        private void Step(){
            if(clock.Elapsed.TotalSeconds>=1.25||!AdornedElement.IsVisible||Owner?.WindowState==WindowState.Minimized||(Owner!=null&&GlassModal.IsBlurred(Owner))||Application.Current.MainWindow is MainWindow hub&&hub.GraphicsProfile==0)Stop();
            else Redraw();
        }
        internal void Stop(){
            if(stopped)return;stopped=true;
            motion?.Dispose();motion=null;activeSparks.Remove(this);layer.Remove(this);
        }
        public void Start(){TrackSpark(this);clock.Start();motion=UiAnimationClock.Start(Step,33);Redraw();}
        protected override void DrawFrame(DrawingContext dc){
            using var trace=HubPerformanceTrace.Measure("particles.draw");
            double t=clock.Elapsed.TotalSeconds;
            foreach(var p in dots){
                double alpha=Math.Max(0,1-t/p.life);if(alpha<=0)continue;
                Point q=p.start+p.direction*t;Point tail=q-p.direction*.15;
                int opacity=Math.Clamp((int)Math.Round(alpha*32),0,32);if(opacity==0)continue;
                dc.DrawLine(FadedPen(p.glow,opacity),tail,q);
                dc.DrawLine(FadedPen(p.line,opacity),tail,q);
                dc.DrawEllipse(fadedCores[opacity],null,q,p.radius*.5,p.radius*.5);
            }
        }
    }
    internal static void Completion(FrameworkElement target){
        if(Application.Current.MainWindow is MainWindow hub && (!hub.GraphicsActive||hub.GraphicsProfile==0))return;
        var layer=AdornerLayer.GetAdornerLayer(target);
        if(layer==null)return;
        try{var burst=new Burst(target,layer,new Point(target.ActualWidth*.5,target.ActualHeight*.5),Color.FromRgb(65,235,150),Color.FromRgb(174,255,218));layer.Add(burst);burst.Start();}catch{}
    }
    private sealed class Burst:AnimatedDrawingAdorner{
        private readonly AdornerLayer layer;private readonly Point origin;
        private readonly (double angle,double speed,double radius,Brush glow,Brush core)[] particles=new (double,double,double,Brush,Brush)[20];
        private readonly Stopwatch clock=new();
        private IDisposable? motion;
        public Burst(UIElement adorned,AdornerLayer layer,Point origin,Color a,Color b):base(adorned){
            this.layer=layer;this.origin=origin;IsHitTestVisible=false;
            var aGlow=FrozenParticleBrush(a,.32);var bGlow=FrozenParticleBrush(b,.32);
            var aCore=FrozenParticleBrush(a,1);var bCore=FrozenParticleBrush(b,1);
            for(int i=0;i<particles.Length;i++)particles[i]=(i*Math.PI*2/particles.Length+Random.Shared.NextDouble()*.35,24+Random.Shared.NextDouble()*53,1.5+Random.Shared.NextDouble()*2.2,i%3==0?bGlow:aGlow,i%3==0?bCore:aCore);
        }
        private void Step(){
            if(clock.ElapsedMilliseconds>=850||!IsVisible||Window.GetWindow(AdornedElement)?.WindowState==WindowState.Minimized){motion?.Dispose();motion=null;layer.Remove(this);}
            else Redraw();
        }
        public void Start(){clock.Start();motion=UiAnimationClock.Start(Step,16);Redraw();}
        protected override void DrawFrame(DrawingContext dc){
            double t=Math.Clamp(clock.Elapsed.TotalMilliseconds/850.0,0,1),distance=1-Math.Pow(1-t,2);
            foreach(var p in particles){
                var point=new Point(origin.X+Math.Cos(p.angle)*p.speed*distance,origin.Y+Math.Sin(p.angle)*p.speed*distance);
                double opacity=(1-t)*(1-t),size=p.radius*(1-.55*t);
                dc.PushOpacity(opacity);
                dc.DrawEllipse(p.glow,null,point,size*3.2,size*3.2);
                dc.DrawEllipse(p.core,null,point,size,size);
                dc.Pop();
            }
        }
    }
}