using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class NeonActionButton:Button
{
    private readonly string glyph;
    private bool over,down;
    internal bool Primary,QuietMotion,MenuOpen;
    internal Color Accent=Color.FromArgb(163,106,255),Highlight=Color.FromArgb(125,239,255);
    public NeonActionButton(string glyph)
    {
        this.glyph=glyph;DoubleBuffered=true;MinimumSize=new Size(110,43);Cursor=Cursors.Hand;
        Padding=new Padding(10,6,10,6);
    }
    public override Size GetPreferredSize(Size proposed)
    {
        var s=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);return new Size(Math.Max(110,s.Width+52),Math.Max(43,s.Height+16));
    }
    private static GraphicsPath Rounded(RectangleF r,float radius)
    {
        var p=new GraphicsPath();radius=Math.Min(radius,Math.Min(r.Width,r.Height)/2);float d=Math.Max(1,radius*2);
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
        if(Width<4||Height<4)return;
        var rect=new RectangleF(1,1,Width-3,Height-3);using var shape=Rounded(rect,11);
        var top=Primary&&Enabled?NeonGlass.Mix(BackColor,Accent,.23f):NeonGlass.Mix(BackColor,Highlight,over&&Enabled ? .13f : .055f);
        if(down)top=ControlPaint.Dark(top,.1f);
        using var fill=new LinearGradientBrush(rect,top,BackColor,90f);g.FillPath(fill,shape);
        // The gradient supplies the highlight; avoid isolated bright lines.
        using var border=new Pen(!Enabled?Color.FromArgb(110,Accent):over||Focused||MenuOpen?Highlight:Color.FromArgb(Primary?220:120,Accent),1.2f);
        g.DrawPath(border,shape);
        var textColor=Enabled?ForeColor:Color.FromArgb(125,ForeColor);
        using var pen=new Pen(Enabled?Highlight:textColor,1.6f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        float unit=DeviceDpi/96f;var transform=g.Save();g.ScaleTransform(unit,unit);float x=string.IsNullOrEmpty(Text)?Width/(2*unit)-8:12,y=Height/(2*unit)-8-(over&&Enabled&&!QuietMotion?2:0);
        PointF P(float a,float b)=>new(x+a,y+b);
        switch(glyph){
            case "globe":g.DrawEllipse(pen,x+1,y+1,14,14);g.DrawEllipse(pen,x+5,y+1,6,14);g.DrawLine(pen,P(1,8),P(15,8));break;
            case "minus":g.DrawLine(pen,P(2,8),P(14,8));break;
            case "close":g.DrawLine(pen,P(3,3),P(13,13));g.DrawLine(pen,P(13,3),P(3,13));break;
            case "download":g.DrawLines(pen,new[]{P(8,1),P(8,11),P(4,7)});g.DrawLine(pen,P(8,11),P(12,7));g.DrawLines(pen,new[]{P(1,11),P(1,15),P(15,15),P(15,11)});break;
            case "restart":g.DrawArc(pen,x+2,y+2,12,12,35,285);g.DrawLines(pen,new[]{P(1,2),P(2,8),P(8,7)});break;
            case "list":for(int i=0;i<3;i++){g.DrawEllipse(pen,x+1,y+2+i*5,1.5f,1.5f);g.DrawLine(pen,P(5,3+i*5),P(15,3+i*5));}break;
            case "pulse":g.DrawLines(pen,new[]{P(0,8),P(4,8),P(7,1),P(11,15),P(14,8),P(17,8)});break;
            case "record":g.DrawEllipse(pen,x+1,y+1,14,14);g.DrawEllipse(pen,x+5,y+5,6,6);break;
            case "stop":g.DrawRectangle(pen,x+2,y+2,12,12);break;
            case "export":g.DrawLines(pen,new[]{P(3,14),P(3,2),P(9,2),P(13,6),P(13,8)});g.DrawLines(pen,new[]{P(9,2),P(9,6),P(13,6)});g.DrawLines(pen,new[]{P(10,9),P(10,15),P(7,12)});g.DrawLine(pen,P(10,15),P(13,12));break;
            case "copy":g.DrawRectangle(pen,x+5,y+5,11,11);g.DrawLines(pen,new[]{P(1,11),P(1,1),P(12,1),P(12,3)});break;
            case "flag":g.DrawLines(pen,new[]{P(2,16),P(2,1),P(15,1),P(12,6),P(15,10),P(2,10)});break;
            default:g.DrawLines(pen,new[]{P(1,15),P(1,2),P(7,2),P(9,5),P(16,5),P(16,15),P(1,15)});break;
        }
        if(glyph=="globe"){float ax=Width/unit-17,ay=Height/(2*unit);float dy=MenuOpen?-1:1;g.DrawLines(pen,new[]{new PointF(ax-4,ay-2*dy),new PointF(ax,ay+2*dy),new PointF(ax+4,ay-2*dy)});}
        g.Restore(transform);int left=(int)Math.Ceiling(36*unit),right=(int)((glyph=="globe"?28:9)*unit);if(!string.IsNullOrEmpty(Text))TextRenderer.DrawText(g,Text,Font,new Rectangle(left,0,Math.Max(0,Width-left-right),Height),textColor,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis);
    }
}

internal sealed class NeonProgress:Control
{
    private Color bg=Color.FromArgb(13,16,30),panel=Color.FromArgb(26,31,53),fg=Color.White,accent=Color.MediumPurple,cyan=Color.Cyan;
    private int target;private double shown;private string caption="";
    internal bool QuietMotion;
    private readonly System.Windows.Forms.Timer timer=new(){Interval=25};
    public NeonProgress()
    {
        DoubleBuffered=true;
        timer.Tick+=(_,_)=>{shown+=(target-shown)*.35;if(Math.Abs(shown-target)<.2){shown=target;timer.Stop();}Invalidate();};
    }
    public void SetPalette(Color b,Color p,Color f,Color a,Color c){bg=b;panel=p;fg=f;accent=a;cyan=c;Invalidate();}
    public void SetProgress(int percent,string text){int next=Math.Clamp(percent,0,100);if(next==target&&caption==text)return;target=next;caption=text;if(target==100||QuietMotion){shown=target;timer.Stop();}else if(Math.Abs(shown-target)>.2)timer.Start();Invalidate();}
    protected override void Dispose(bool disposing){if(disposing)timer.Dispose();base.Dispose(disposing);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;g.Clear(bg);if(Width<4||Height<4)return;
        int S(int n)=>Math.Max(1,(int)Math.Round(n*DeviceDpi/96d));
        g.SmoothingMode=SmoothingMode.AntiAlias;
        NeonGlass.Card(g,new Rectangle(1,1,Width-3,Height-3),panel,accent,cyan,S(12));
        int ring=Math.Min(Height-S(22),S(78));
        if(ring<S(24))return;
        var dial=new Rectangle(S(12),(Height-ring)/2,ring,ring);
        using(var track=new Pen(NeonGlass.Mix(panel,accent,.25f),S(5)))g.DrawEllipse(track,dial);
        using(var pen=new Pen(cyan,S(5)){StartCap=LineCap.Round,EndCap=LineCap.Round})if(shown>0)g.DrawArc(pen,dial,-90,(float)(360*shown/100));
        using var percentFont=new Font(Font.FontFamily,12,FontStyle.Bold);
        TextRenderer.DrawText(g,target+"%",percentFont,dial,fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        int x=dial.Right+S(18),w=Math.Max(1,Width-x-S(16));
        TextRenderer.DrawText(g,caption,Font,new Rectangle(x,S(9),w,Math.Max(1,Height-S(31))),fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        var r=new Rectangle(x,Height-S(18),w,S(6));using var trackBrush=new SolidBrush(NeonGlass.Mix(panel,accent,.24f));g.FillRectangle(trackBrush,r);
        if(shown>0){using var fill=new LinearGradientBrush(r,cyan,accent,0f);var filled=new Rectangle(r.X,r.Y,Math.Max(1,(int)(r.Width*shown/100)),r.Height);using var shape=NeonGlass.Rounded(filled,Math.Max(1,r.Height/2f));g.FillPath(fill,shape);}
    }
}
