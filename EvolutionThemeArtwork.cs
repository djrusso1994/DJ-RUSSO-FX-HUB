using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DJRussoFXHub;

public partial class MainWindow
{
    // One procedural, unbranded visual system for any palette in the content feed.
    // Preview and full-resolution export share the same drawing coordinates.
    private static BitmapSource RenderEvolutionArtwork(EvolutionTheme theme, int width, int height)
    {
        Color C(int i) => (Color)ColorConverter.ConvertFromString(theme.palette[i]);
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            d.PushTransform(new ScaleTransform(width / 1920d, height / 1080d));
            var bounds = new Rect(0,0,1920,1080);
            var baseColor = C(0);
            var backdrop = new LinearGradientBrush(baseColor,Color.FromRgb(5,7,13),32);
            d.DrawRectangle(backdrop,null,bounds);
            var accent = C(2);
            var secondary = C(3);
            var glow = new RadialGradientBrush(Color.FromArgb(95,accent.R,accent.G,accent.B),Color.FromArgb(0,accent.R,accent.G,accent.B));
            d.DrawEllipse(glow,null,new Point(1320,540),910,570);
            var lowGlow = new RadialGradientBrush(Color.FromArgb(55,secondary.R,secondary.G,secondary.B),Color.FromArgb(0,secondary.R,secondary.G,secondary.B));
            d.DrawEllipse(lowGlow,null,new Point(230,920),800,360);
            int seed=17;foreach(char ch in theme.id)seed=unchecked(seed*31+ch);
            var random=new Random(seed);
            for(int i=0;i<80;i++)
            {
                double x=random.NextDouble()*1920,y=random.NextDouble()*1080;
                var star=new SolidColorBrush(Color.FromArgb((byte)random.Next(18,55),accent.R,accent.G,accent.B));
                d.DrawEllipse(star,null,new Point(x,y),1.0+random.NextDouble(),1.0+random.NextDouble());
            }
            // Fine, flowing neon ribbons along the lower edge leave the DAW center quiet.
            for(int i=0;i<13;i++)
            {
                var curve=new StreamGeometry();
                using(var ctx=curve.Open())
                {
                    ctx.BeginFigure(new Point(-70,890+i*10),false,false);
                    ctx.BezierTo(new Point(610,1100-i*22),new Point(1250,320+i*20),new Point(2010,440+i*23),true,false);
                }
                curve.Freeze();
                var color=i%3==0?secondary:accent;
                var brush=new SolidColorBrush(Color.FromArgb((byte)(i==4?180:30+i*6),color.R,color.G,color.B));
                d.DrawGeometry(null,new Pen(brush,i==4?3.2:1.15),curve);
            }
            // A second clean diagonal ribbon, deliberately without any branding or text.
            for(int i=0;i<5;i++)
            {
                var curve=new StreamGeometry();
                using(var ctx=curve.Open())
                {
                    ctx.BeginFigure(new Point(-50,180+i*13),false,false);
                    ctx.BezierTo(new Point(450,110+i*8),new Point(890,510+i*5),new Point(2010,-110+i*21),true,false);
                }
                curve.Freeze();
                d.DrawGeometry(null,new Pen(new SolidColorBrush(Color.FromArgb((byte)(32+i*12),secondary.R,secondary.G,secondary.B)),i==2?2.5:1),curve);
            }
            d.Pop();
        }
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);bitmap.Freeze();return bitmap;
    }

    private static void WriteEvolutionArtwork(EvolutionTheme theme, Stream output, int width, int height)
    {
        var encoder=new JpegBitmapEncoder{QualityLevel=93};
        encoder.Frames.Add(BitmapFrame.Create(RenderEvolutionArtwork(theme,width,height)));
        encoder.Save(output);
    }
}
