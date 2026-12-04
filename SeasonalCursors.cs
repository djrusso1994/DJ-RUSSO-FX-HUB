using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DJRussoFXHub;

public partial class MainWindow
{
    // Native .cur resources are generated only once per season, pointer type and DPI.
    // No mouse-following visual, per-frame animation, global cursor override or polling.
    private readonly Dictionary<(Season season,bool hand,int pixels),Cursor?> seasonalCursorCache=new();
    private readonly HashSet<(Season season,bool hand,int pixels)> pendingCursorBuilds=new();
    private static bool seasonalCursorHandlersRegistered;
    private bool seasonalCursorReady;
    private Season cursorSeason=Season.None;

    private void InitializeSeasonalCursors(){
        if(!seasonalCursorHandlersRegistered){
            EventManager.RegisterClassHandler(typeof(Window),Mouse.QueryCursorEvent,new QueryCursorEventHandler(OnSeasonalQueryCursor),true);
            EventManager.RegisterClassHandler(typeof(Popup),Mouse.QueryCursorEvent,new QueryCursorEventHandler(OnSeasonalQueryCursor),true);
            seasonalCursorHandlersRegistered=true;
        }
        seasonalCursorReady=true;
        Closed+=(_,_)=>{
            seasonalCursorReady=false;cursorSeason=Season.None;pendingCursorBuilds.Clear();
            foreach(var cursor in seasonalCursorCache.Values)cursor?.Dispose();
            seasonalCursorCache.Clear();
        };
    }

    private void SyncSeasonalCursor(){
        if(!seasonalCursorReady)return;
        // A static native cursor has no animation cost in Eco. Zero intensity
        // or no active event restores the ordinary application cursor.
        var next=snowIntensity>0&&GraphicsActive?currentSeason:Season.None;
        if(next==cursorSeason)return;
        cursorSeason=next;
        if(next!=Season.None&&IsLoaded){
            int pixels=CursorPixels(this);
            QueueCursor(next,false,pixels);
            QueueCursor(next,true,pixels);
        }
        Mouse.UpdateCursor();
    }

    private static int CursorPixels(Visual visual){
        double dpi=VisualTreeHelper.GetDpi(visual).DpiScaleX;
        return dpi>=1.75?64:dpi>=1.25?48:32;
    }

    private static void OnSeasonalQueryCursor(object sender,QueryCursorEventArgs e){
        if(Application.Current?.MainWindow is not MainWindow hub||!hub.seasonalCursorReady||hub.cursorSeason==Season.None)return;
        Window? window=sender as Window;
        if(window==null&&sender is Popup popup&&popup.PlacementTarget is DependencyObject target)
            window=Window.GetWindow(target);
        if(window==null)return;
        bool belongs=false;
        for(Window? p=window;p!=null;p=p.Owner)if(ReferenceEquals(p,hub)){belongs=true;break;}
        if(!belongs)return;
        // Respect resize, drag, text selection, wait, pen and all custom cursors.
        bool hand=e.Cursor==Cursors.Hand;
        if(!hand&&e.Cursor!=null&&e.Cursor!=Cursors.Arrow)return;
        int pixels=CursorPixels(window);
        var key=(hub.cursorSeason,hand,pixels);
        if(hub.seasonalCursorCache.TryGetValue(key,out var cursor)){
            if(cursor!=null){e.Cursor=cursor;e.Handled=true;}
        }else hub.QueueCursor(key.Item1,key.Item2,key.Item3);
    }

    private void QueueCursor(Season season,bool hand,int pixels){
        var key=(season,hand,pixels);
        if(seasonalCursorCache.ContainsKey(key)||!pendingCursorBuilds.Add(key))return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
            pendingCursorBuilds.Remove(key);
            if(!seasonalCursorReady)return;
            try{seasonalCursorCache[key]=CreateNativeSeasonalCursor(season,hand,pixels);}
            catch(Exception ex){
                // If a Windows cursor resource cannot be loaded, retain the native default.
                seasonalCursorCache[key]=null;
                System.Diagnostics.Debug.WriteLine("Seasonal cursor: "+ex.Message);
            }
            if(cursorSeason==season)Mouse.UpdateCursor();
        }));
    }

    private static Cursor CreateNativeSeasonalCursor(Season season,bool hand,int pixels){
        var (accent,symbol)=season switch{
            Season.Christmas=>(Color.FromRgb(128,217,255),"M25,3 V13 M20,8 H30 M21.5,4.5 L28.5,11.5 M21.5,11.5 L28.5,4.5"),
            Season.NewYear=>(Color.FromRgb(255,209,111),"M25,2 L26.5,6.5 L31,8 L26.5,9.5 L25,14 L23.5,9.5 L19,8 L23.5,6.5 Z"),
            Season.Valentine=>(Color.FromRgb(255,113,174),"M25,13 C22,11 19,8 19,5.5 C19,2.5 23,2 25,5 C27,2 31,2.5 31,5.5 C31,8 28,11 25,13 Z"),
            Season.Easter=>(Color.FromRgb(206,171,255),"M25,2 C28,2 30,7 30,10 C30,13 28,14 25,14 C22,14 20,13 20,10 C20,7 22,2 25,2 Z M21,9 L23,10.5 L25,8.5 L27,10.5 L29,9"),
            Season.Summer=>(Color.FromRgb(255,190,75),"M25,5 A3,3 0 1 1 24.99,5 Z M25,1.5 V3 M25,13 V14.5 M18.5,8 H20 M30,8 H31.5 M20.5,3.5 L22,5 M28,11 L29.5,12.5 M20.5,12.5 L22,11 M28,5 L29.5,3.5"),
            _=>(Color.FromRgb(255,140,60),"M19,4 Q22,4 23,7 L24,5 L25,7 L26,5 L27,7 Q29,4 31,4 Q29,7 29,11 Q27,9 25,13 Q23,9 21,11 Q21,7 19,4 Z")
        };
        var visual=new DrawingVisual();
        double scale=pixels/32d;
        using(var dc=visual.RenderOpen()){
            dc.PushTransform(new ScaleTransform(scale,scale));
            var pointer=Geometry.Parse(hand?
                "M10,17 V5 C10,1 15,1 15,5 V12 L18,10 Q21,10 21,13 Q24,11 26,15 Q29,15 29,19 L28,25 Q27,28 25,30 H14 Q11,28 9,25 L5,20 Q3,17 6,16 Q8,15 10,17 Z":
                "M3,2 L3,26 L10,20 L16,30 L21,27 L15,17 L25,17 Z");
            var dark=new SolidColorBrush(Color.FromRgb(18,23,37));
            Pen MakePen(Brush b,double width)=>new Pen(b,width){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            var accentBrush=new SolidColorBrush(accent);
            dc.DrawGeometry(null,MakePen(dark,3.2),pointer);
            dc.DrawGeometry(dark,MakePen(Brushes.White,2),pointer);
            dc.DrawGeometry(dark,MakePen(accentBrush,1.1),pointer);
            // Keep the decorative emblem clear of the active hot spot.
            dc.DrawEllipse(dark,MakePen(accentBrush,.75),new Point(25,8),6.2,6.2);
            dc.DrawGeometry(null,MakePen(accentBrush,1.25),Geometry.Parse(symbol));
            dc.Pop();
        }
        var bitmap=new RenderTargetBitmap(pixels,pixels,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var straight=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
        int stride=pixels*4,maskStride=((pixels+31)/32)*4;
        byte[] bgra=new byte[stride*pixels];straight.CopyPixels(bgra,stride,0);
        int imageBytes=40+(stride+maskStride)*pixels;
        using var stream=new MemoryStream(22+imageBytes);
        using var writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true);
        writer.Write((ushort)0);writer.Write((ushort)2);writer.Write((ushort)1); // ICONDIR, cursor
        writer.Write((byte)pixels);writer.Write((byte)pixels);writer.Write((byte)0);writer.Write((byte)0);
        writer.Write((ushort)Math.Round((hand?12:3)*scale));writer.Write((ushort)Math.Round(2*scale));
        writer.Write(imageBytes);writer.Write(22);
        writer.Write(40);writer.Write(pixels);writer.Write(pixels*2);
        writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(0);
        writer.Write(stride*pixels);writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);
        for(int y=pixels-1;y>=0;y--)writer.Write(bgra,y*stride,stride);
        var mask=new byte[maskStride];
        for(int y=pixels-1;y>=0;y--){
            Array.Clear(mask,0,mask.Length);
            for(int x=0;x<pixels;x++)if(bgra[y*stride+x*4+3]==0)mask[x/8]|=(byte)(0x80>>(x%8));
            writer.Write(mask);
        }
        writer.Flush();stream.Position=0;
        return new Cursor(stream);
    }
}
