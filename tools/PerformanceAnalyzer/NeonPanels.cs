using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class NeonViewport:Panel{
    private Panel? content;private int extent,offset;
    internal Color Accent=Color.MediumPurple;
    internal int ContentWidth=>Math.Max(1,ClientSize.Width-Math.Max(9,DeviceDpi/10));
    internal NeonViewport(){DoubleBuffered=true;AutoScroll=false;TabStop=false;}
    internal void Attach(Panel panel){
        content=panel;panel.AutoScroll=false;Controls.Add(panel);
        panel.MouseWheel+=Wheel;
        foreach(Control c in panel.Controls)if(c is not NeonLog&&c is not ComboBox)c.MouseWheel+=Wheel;
    }
    internal void SetExtent(int height){extent=Math.Max(0,height);Reposition();}
    internal void ScrollTop(){offset=0;Reposition();}
    private int MaxOffset=>Math.Max(0,extent-ClientSize.Height);
    private void Reposition(){if(content==null)return;offset=Math.Clamp(offset,0,MaxOffset);content.Bounds=new Rectangle(0,-offset,ContentWidth,Math.Max(extent,ClientSize.Height));Invalidate();}
    protected override void OnResize(EventArgs e){base.OnResize(e);Reposition();}
    private void Wheel(object? sender,MouseEventArgs e){offset-=e.Delta*Math.Max(1,DeviceDpi/3)/120;Reposition();}
    protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);Wheel(this,e);}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.X>=ContentWidth&&MaxOffset>0){offset=(int)(MaxOffset*Math.Clamp(e.Y/(double)Math.Max(1,Height),0,1));Reposition();Capture=true;}}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(Capture&&e.Button==MouseButtons.Left){offset=(int)(MaxOffset*Math.Clamp(e.Y/(double)Math.Max(1,Height),0,1));Reposition();}}
    protected override void OnMouseUp(MouseEventArgs e){Capture=false;base.OnMouseUp(e);}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(MaxOffset<=0)return;int h=Math.Max(22,Height*Height/Math.Max(1,extent));int y=(Height-h)*offset/MaxOffset;using var pen=new Pen(Color.FromArgb(160,Accent),Math.Max(2,DeviceDpi/48f)){StartCap=LineCap.Round,EndCap=LineCap.Round};int x=(ContentWidth+Width)/2;e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.DrawLine(pen,x,y+3,x,y+h-3);}
}
internal sealed class NeonLog:Control{
    private readonly List<string> lines=new(),wrapped=new();private int first;private bool follow=true;
    internal Color Accent=Color.MediumPurple;
    internal NeonLog(){DoubleBuffered=true;TabStop=true;AccessibleName="Diagnostic log";}
    internal void AppendText(string text){foreach(var line in text.TrimEnd('\r','\n').Split('\n'))lines.Add(line.TrimEnd('\r'));if(lines.Count>2000)lines.RemoveRange(0,lines.Count-2000);Rewrap();}
    private int RowHeight=>Math.Max(14,Font.Height+Math.Max(4,DeviceDpi/24));
    private int VisibleCount=>Math.Max(1,(Height-16)/RowHeight);
    private int MaxFirst=>Math.Max(0,wrapped.Count-VisibleCount);
    private void Rewrap(){wrapped.Clear();int width=Math.Max(20,Width-29);foreach(string line in lines){if(line.Length==0){wrapped.Add("");continue;}string remaining=line;while(remaining.Length>0){int length=remaining.Length;if(TextRenderer.MeasureText(remaining,Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine).Width>width){int lo=1,hi=remaining.Length;while(lo<hi){int mid=(lo+hi+1)/2;if(TextRenderer.MeasureText(remaining[..mid],Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine).Width<=width)lo=mid;else hi=mid-1;}length=lo;int space=remaining.LastIndexOf(' ',length-1);if(space>length/2)length=space+1;}wrapped.Add(remaining[..length].TrimEnd());remaining=remaining[length..].TrimStart();}}first=follow?MaxFirst:Math.Min(first,MaxFirst);Invalidate();}
    protected override void OnResize(EventArgs e){base.OnResize(e);Rewrap();}
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);}
    protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);first=Math.Clamp(first-e.Delta/120*3,0,MaxFirst);follow=first==MaxFirst;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.X>Width-14&&MaxFirst>0){first=(int)(MaxFirst*Math.Clamp(e.Y/(double)Math.Max(1,Height),0,1));follow=first==MaxFirst;Invalidate();}}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(BackColor);if(Width<4||Height<4)return;
        using var border=new Pen(Color.FromArgb(140,Accent));g.DrawRectangle(border,0,0,Width-1,Height-1);
        int row=RowHeight,pad=8,shown=VisibleCount;
        for(int i=0;i<shown&&first+i<wrapped.Count;i++){
            string line=wrapped[first+i];Color ink=ForeColor;
            TextRenderer.DrawText(g,line,Font,new Rectangle(pad,pad+i*row,Math.Max(1,Width-2*pad-9),row),ink,TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter);
        }
        if(MaxFirst>0){int h=Math.Max(16,Height*shown/Math.Max(1,wrapped.Count));int y=(Height-h)*first/MaxFirst;using var p=new Pen(Color.FromArgb(180,Accent),3){StartCap=LineCap.Round,EndCap=LineCap.Round};g.SmoothingMode=SmoothingMode.AntiAlias;g.DrawLine(p,Width-6,y+3,Width-6,y+h-3);}
    }
}
internal sealed class NeonSummary:Control{
    private Color bg,panel,fg,accent,cyan;private string elapsed="00:00";private int count,expected,errors;private bool italian,complete;
    private double reveal=1;private readonly System.Windows.Forms.Timer animation=new(){Interval=25};
    internal NeonSummary(){DoubleBuffered=true;animation.Tick+=(_,_)=>{reveal=Math.Min(1,reveal+.12);Invalidate();if(reveal>=1)animation.Stop();};}
    internal void SetPalette(Color b,Color p,Color f,Color a,Color c){bg=b;panel=p;fg=f;accent=a;cyan=c;Invalidate();}
    internal void SetResult(string duration,int done,int total,int issues,bool it,bool all){elapsed=duration;count=done;expected=total;errors=issues;italian=it;complete=all;Invalidate();}
    internal void AnimateComplete(){reveal=0;animation.Start();Invalidate();}
    protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(bg);if(Width<10||Height<10)return;g.SmoothingMode=SmoothingMode.AntiAlias;
        int S(int x)=>Math.Max(1,(int)Math.Round(x*DeviceDpi/96d));
        using var strong=new Font(Font.FontFamily,12,FontStyle.Bold);using var small=new Font(Font.FontFamily,9);
        Color green=Color.FromArgb(85,225,164);
        using(var pen=new Pen(green,S(2)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
            g.DrawEllipse(pen,S(7),S(4),S(28),S(28));
            var a=new PointF(S(14),S(18));var b=new PointF(S(20),S(24));var c=new PointF(S(29),S(13));
            if(reveal<=.4)g.DrawLine(pen,a,new PointF(a.X+(b.X-a.X)*(float)(reveal/.4),a.Y+(b.Y-a.Y)*(float)(reveal/.4)));
            else{g.DrawLine(pen,a,b);float f=(float)((reveal-.4)/.6);g.DrawLine(pen,b,new PointF(b.X+(c.X-b.X)*f,b.Y+(c.Y-b.Y)*f));}
        }
        TextRenderer.DrawText(g,italian?"Report pronto":"Report ready",strong,new Rectangle(S(44),0,Math.Max(1,Width-S(144)),S(38)),fg,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g,"100%",strong,new Rectangle(Math.Max(0,Width-S(94)),0,S(90),S(38)),cyan,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
        var track=new Rectangle(S(3),S(40),Math.Max(1,Width-S(6)),S(7));using(var brush=new LinearGradientBrush(track,cyan,accent,0f))g.FillRectangle(brush,track);
        var vals=new[]{elapsed,count+"/"+expected,errors.ToString()};var names=italian?new[]{"Durata","Fasi","Errori"}:new[]{"Duration","Phases","Errors"};
        int gap=S(7),cw=Math.Max(1,(Width-gap*2)/3);
        for(int i=0;i<3;i++){
            var rect=new Rectangle(i*(cw+gap),S(58),cw,Math.Max(1,Height-S(62)));
            using var brush=new SolidBrush(panel);g.FillRectangle(brush,rect);using var pen=new Pen(Color.FromArgb(140,accent));g.DrawRectangle(pen,rect);
            TextRenderer.DrawText(g,vals[i],strong,new Rectangle(rect.X,rect.Y+S(8),rect.Width,S(26)),i==2&&errors==0?green:fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g,names[i],small,new Rectangle(rect.X,rect.Y+S(36),rect.Width,S(24)),cyan,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
    }
}
internal sealed class NeonStatusStrip:Control{
    private bool it,automatic;private Color panel,fg,cyan;
    internal NeonStatusStrip(){DoubleBuffered=true;}
    internal void SetState(bool italian,bool auto,Color p,Color f,Color c){it=italian;automatic=auto;panel=p;fg=f;cyan=c;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Parent?.BackColor??BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
        string[] labels=automatic?(it?new[]{"HUB bloccato","Audio in muto","Riavvii auto"}:new[]{"HUB locked","Audio muted","Auto restarts"}):(it?new[]{"Registrazione","Audio in muto"}:new[]{"Recording","Audio muted"});
        int gap=6,cols=Width>420*DeviceDpi/96?labels.Length:2,rows=(labels.Length+cols-1)/cols,cell=Math.Max(1,(Width-gap*(cols-1))/cols),h=Math.Max(1,(Height-gap*(rows-1))/rows);
        for(int i=0;i<labels.Length;i++){
            int x=(i%cols)*(cell+gap),y=(i/cols)*(h+gap);
            var r=new Rectangle(x,y,cell-1,h-1);using var brush=new SolidBrush(panel);g.FillRectangle(brush,r);using var border=new Pen(Color.FromArgb(110,cyan));g.DrawRectangle(border,r);
            using var pen=new Pen(cyan,1.6f){StartCap=LineCap.Round,EndCap=LineCap.Round};
            float a=x+9,b=y+h/2f-7;
            if(i==1){g.DrawLines(pen,new[]{new PointF(a,b+5),new PointF(a+4,b+5),new PointF(a+9,b+1),new PointF(a+9,b+13),new PointF(a+4,b+9),new PointF(a,b+9),new PointF(a,b+5)});g.DrawLine(pen,a+12,b+4,a+17,b+10);g.DrawLine(pen,a+17,b+4,a+12,b+10);}
            else if(i==2){g.DrawArc(pen,a,b,15,15,25,285);g.DrawLines(pen,new[]{new PointF(a,b),new PointF(a,b+6),new PointF(a+6,b+6)});}
            else if(automatic){g.DrawRectangle(pen,a,b+6,13,9);g.DrawArc(pen,a+3,b,7,10,180,180);}
            else{g.DrawEllipse(pen,a,b,14,14);g.DrawEllipse(pen,a+4,b+4,6,6);}
            TextRenderer.DrawText(g,labels[i],Font,new Rectangle(x+31,y,Math.Max(1,cell-36),h),fg,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
    }
}