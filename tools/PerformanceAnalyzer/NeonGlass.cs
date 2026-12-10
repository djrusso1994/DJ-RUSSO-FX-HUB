using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal static class NeonGlass
{
    internal static Color Mix(Color a,Color b,float t)
    {
        t=Math.Clamp(t,0,1);
        return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    }
    internal static GraphicsPath Rounded(RectangleF r,float radius)
    {
        var p=new GraphicsPath();
        float d=Math.Max(1,Math.Min(radius*2,Math.Min(r.Width,r.Height)));
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();
        return p;
    }
    internal static void Card(Graphics g,Rectangle r,Color panel,Color accent,Color cyan,int radius)
    {
        if(r.Width<4||r.Height<4)return;
        using var shape=Rounded(r,radius);
        using var fill=new LinearGradientBrush(r,Mix(panel,cyan,.16f),Mix(panel,accent,.09f),90f);fill.InterpolationColors=new ColorBlend{Colors=new[]{Mix(panel,cyan,.18f),Mix(panel,accent,.12f),panel,Mix(panel,accent,.13f)},Positions=new[]{0f,.16f,.60f,1f}};
        g.FillPath(fill,shape);
        using var stroke=new Pen(Mix(panel,accent,.58f),1f);g.DrawPath(stroke,shape);
        if(r.Width>radius*3){using var shine=new Pen(Mix(panel,cyan,.38f),1f);g.DrawLine(shine,r.Left+radius,r.Top+2,r.Right-radius,r.Top+2);}
    }
}

internal sealed class AnalyzerHero:Control
{
    private Color bg,panel,fg,accent,cyan;
    private string title="",subtitle="",tag="";
    internal AnalyzerHero(){DoubleBuffered=true;TabStop=false;}
    internal void SetPalette(Color b,Color p,Color f,Color a,Color c){bg=b;panel=p;fg=f;accent=a;cyan=c;Invalidate();}
    internal void SetCopy(string t,string s,string badge){title=t;subtitle=s;tag=badge;Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;g.Clear(bg);if(Width<60||Height<30)return;
        int S(int n)=>Math.Max(1,(int)Math.Round(n*DeviceDpi/96d));
        g.SmoothingMode=SmoothingMode.AntiAlias;NeonGlass.Card(g,new Rectangle(1,1,Width-3,Height-3),panel,accent,cyan,S(13));
        int d=S(46),x=S(15),y=(Height-d)/2;
        using(var path=NeonGlass.Rounded(new RectangleF(x,y,d,d),S(12)))
        using(var fill=new LinearGradientBrush(new Rectangle(x,y,d,d),NeonGlass.Mix(panel,accent,.35f),panel,45f))
        {g.FillPath(fill,path);using var border=new Pen(accent);g.DrawPath(border,path);}
        using(var pen=new Pen(cyan,S(2)){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})
        {g.DrawLines(pen,new[]{new PointF(x+S(7),y+S(24)),new PointF(x+S(14),y+S(24)),new PointF(x+S(20),y+S(12)),new PointF(x+S(28),y+S(34)),new PointF(x+S(34),y+S(24)),new PointF(x+S(39),y+S(24))});}
        using var titleFont=new Font(Font.FontFamily,15,FontStyle.Bold);
        using var subFont=new Font(Font.FontFamily,9);
        int left=x+d+S(14),w=Math.Max(1,Width-left-S(12));
        TextRenderer.DrawText(g,title,titleFont,new Rectangle(left,S(9),w,S(31)),fg,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g,subtitle,subFont,new Rectangle(left,S(39),w,S(22)),cyan,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g,tag,subFont,new Rectangle(left,S(61),w,S(20)),NeonGlass.Mix(fg,cyan,.28f),TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
}
