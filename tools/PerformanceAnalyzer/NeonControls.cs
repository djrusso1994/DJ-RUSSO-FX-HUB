using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class NeonActionButton:Button
{
    private readonly string glyph;
    private bool over,down;
    internal Color Accent=Color.FromArgb(163,106,255),Highlight=Color.FromArgb(125,239,255);
    public NeonActionButton(string glyph)
    {
        this.glyph=glyph;DoubleBuffered=true;MinimumSize=new Size(110,43);Cursor=Cursors.Hand;
        Padding=new Padding(10,6,10,6);
    }
    public override Size GetPreferredSize(Size proposed)
    {
        var s=base.GetPreferredSize(proposed);return new Size(Math.Max(110,s.Width+25),Math.Max(43,s.Height));
    }
    private static GraphicsPath Rounded(RectangleF r,float radius)
    {
        var p=new GraphicsPath();float d=radius*2;
        p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=down=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent?.BackColor??BackColor);
        var rect=new RectangleF(1,1,Width-3,Height-3);using var shape=Rounded(rect,11);
        using var fill=new SolidBrush(down?ControlPaint.Dark(BackColor,.12f):BackColor);g.FillPath(fill,shape);
        using var border=new Pen(!Enabled?Color.FromArgb(110,Accent):over||Focused?Highlight:Accent,1.4f);
        g.DrawPath(border,shape);
        var textColor=Enabled?ForeColor:Color.FromArgb(125,ForeColor);
        using var pen=new Pen(Enabled?Highlight:textColor,1.6f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        float x=12,y=Height/2f-8;
        PointF P(float a,float b)=>new(x+a,y+b);
        switch(glyph){
            case "pulse":g.DrawLines(pen,new[]{P(0,8),P(4,8),P(7,1),P(11,15),P(14,8),P(17,8)});break;
            case "record":g.DrawEllipse(pen,x+1,y+1,14,14);g.DrawEllipse(pen,x+5,y+5,6,6);break;
            case "stop":g.DrawRectangle(pen,x+2,y+2,12,12);break;
            case "copy":g.DrawRectangle(pen,x+5,y+5,11,11);g.DrawLines(pen,new[]{P(1,11),P(1,1),P(12,1),P(12,3)});break;
            case "flag":g.DrawLines(pen,new[]{P(2,16),P(2,1),P(15,1),P(12,6),P(15,10),P(2,10)});break;
            default:g.DrawLines(pen,new[]{P(1,15),P(1,2),P(7,2),P(9,5),P(16,5),P(16,15),P(1,15)});break;
        }
        TextRenderer.DrawText(g,Text,Font,new Rectangle(36,0,Math.Max(0,Width-45),Height),textColor,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis);
    }
}

internal sealed class NeonProgress:Control
{
    private Color bg=Color.FromArgb(13,16,30),panel=Color.FromArgb(26,31,53),fg=Color.White,accent=Color.MediumPurple,cyan=Color.Cyan;
    private int target;private double shown;private string caption="";
    private readonly System.Windows.Forms.Timer timer=new(){Interval=25};
    public NeonProgress()
    {
        DoubleBuffered=true;
        timer.Tick+=(_,_)=>{shown+=(target-shown)*.35;if(Math.Abs(shown-target)<.2){shown=target;timer.Stop();}Invalidate();};
    }
    public void SetPalette(Color b,Color p,Color f,Color a,Color c){bg=b;panel=p;fg=f;accent=a;cyan=c;Invalidate();}
    public void SetProgress(int percent,string text){target=Math.Clamp(percent,0,100);caption=text;timer.Start();Invalidate();}
    protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;g.Clear(bg);if(Width<4||Height<4)return;
        var r=new Rectangle(1,1,Width-3,Height-3);
        using var track=new SolidBrush(panel);g.FillRectangle(track,r);
        int width=(int)(r.Width*shown/100);
        if(width>0){using var fill=new LinearGradientBrush(r,cyan,accent,0f);g.FillRectangle(fill,new Rectangle(r.X,r.Y,width,r.Height));}
        using var pen=new Pen(accent);g.DrawRectangle(pen,r);
        string label=caption+"  •  "+target+"%";
        TextRenderer.DrawText(g,label,Font,r,fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
    }
}
