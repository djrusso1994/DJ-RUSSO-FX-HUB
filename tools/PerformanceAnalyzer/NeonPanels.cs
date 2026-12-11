using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// The Analyzer uses the entire body width. No visible outer scrollbar.
 // On unusually small work areas, retain wheel/keyboard access as a safety fallback.
internal sealed class NeonViewport:Panel{
    private Panel? content;private int extent,offset;
    internal Color Accent=Color.MediumPurple;
    internal int ContentWidth=>Math.Max(1,ClientSize.Width);
    internal NeonViewport(){DoubleBuffered=true;AutoScroll=false;TabStop=false;}
    internal void Attach(Panel panel){
        content=panel;panel.AutoScroll=false;Controls.Add(panel);
        panel.MouseWheel+=Wheel;
        foreach(Control c in panel.Controls){
            if(c is not NeonLog&&c is not ComboBox)c.MouseWheel+=Wheel;
            c.Enter+=(_,_)=>EnsureVisible(c);
        }
    }
    internal void SetExtent(int height){extent=Math.Max(0,height);Reposition();}
    internal void ScrollTop(){offset=0;Reposition();}
    private int MaxOffset=>Math.Max(0,extent-ClientSize.Height);
    private void Reposition(){
        if(content==null)return;
        offset=Math.Clamp(offset,0,MaxOffset);
        content.Bounds=new Rectangle(0,-offset,ContentWidth,Math.Max(extent,ClientSize.Height));Invalidate();
    }
    private void EnsureVisible(Control c){
        if(MaxOffset==0||!c.Visible)return;
        if(c.Top<offset)offset=c.Top;
        else if(c.Bottom>offset+ClientSize.Height)offset=c.Bottom-ClientSize.Height;
        Reposition();
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);Reposition();}
    private void Wheel(object? sender,MouseEventArgs e){if(MaxOffset==0)return;offset-=e.Delta*Math.Max(1,DeviceDpi/3)/120;Reposition();}
    protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);Wheel(this,e);}
}
internal sealed class NeonLog:Control{
    private readonly List<string> lines=new(),wrapped=new();private int first;private bool follow=true;
    internal Color Accent=Color.MediumPurple;
    internal NeonLog(){DoubleBuffered=true;TabStop=true;AccessibleName="Diagnostic log";}
    private int Pad=>Math.Max(8,DeviceDpi/10);
    private int TextWidth=>Math.Max(1,Width-Pad*3);
    private int RowHeight=>Math.Max(14,Font.Height+Math.Max(4,DeviceDpi/24));
    private int VisibleCount=>Math.Max(1,(Height-Pad*2)/RowHeight);
    private int MaxFirst=>Math.Max(0,wrapped.Count-VisibleCount);
    private const TextFormatFlags Flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
    internal void ClearLog(){lines.Clear();wrapped.Clear();first=0;follow=true;Invalidate();}
    internal void AppendText(string text){
        foreach(var line in text.TrimEnd('\r','\n').Split('\n')){
            var item=line.TrimEnd('\r');lines.Add(item);WrapLine(item);
        }
        if(lines.Count>1000){lines.RemoveRange(0,lines.Count-1000);Rewrap();}
        if(follow)first=MaxFirst;else first=Math.Min(first,MaxFirst);Invalidate();
    }
    private void WrapLine(string line){
        if(line.Length==0){wrapped.Add("");return;}
        string tail=line;int width=Math.Max(1,TextWidth-4);
        while(tail.Length>0){
            int length=tail.Length;
            if(TextRenderer.MeasureText(tail,Font,Size.Empty,Flags).Width>width){
                int lo=1,hi=tail.Length;
                while(lo<hi){int mid=(lo+hi+1)/2;if(TextRenderer.MeasureText(tail[..mid],Font,Size.Empty,Flags).Width<=width)lo=mid;else hi=mid-1;}
                length=lo;int space=tail.LastIndexOf(' ',length-1);if(space>length/2)length=space+1;
            }
            wrapped.Add(tail[..length].TrimEnd());tail=tail[length..].TrimStart();
        }
    }
    private void Rewrap(){wrapped.Clear();foreach(var line in lines)WrapLine(line);first=follow?MaxFirst:Math.Min(first,MaxFirst);Invalidate();}
    protected override void OnResize(EventArgs e){base.OnResize(e);Rewrap();}
    protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);if(lines!=null)Rewrap();}
    protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);first=Math.Clamp(first-e.Delta/120*3,0,MaxFirst);follow=first==MaxFirst;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);Focus();if(e.X>Width-Pad&&MaxFirst>0){first=(int)(MaxFirst*Math.Clamp(e.Y/(double)Math.Max(1,Height),0,1));follow=first==MaxFirst;Invalidate();}}
    protected override bool IsInputKey(Keys keyData)=>keyData==Keys.Up||keyData==Keys.Down||keyData==Keys.PageUp||keyData==Keys.PageDown||base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);int delta=e.KeyCode switch{Keys.Up=>-1,Keys.Down=>1,Keys.PageUp=>-VisibleCount,Keys.PageDown=>VisibleCount,_=>0};if(delta!=0){first=Math.Clamp(first+delta,0,MaxFirst);follow=first==MaxFirst;Invalidate();e.Handled=true;}}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Parent?.BackColor??BackColor);if(Width<4||Height<4)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var outline=NeonGlass.Rounded(new RectangleF(1,1,Width-3,Height-3),Math.Max(5,DeviceDpi/12f));
        using var fill=new SolidBrush(BackColor);g.FillPath(fill,outline);
        using var border=new Pen(Color.FromArgb(140,Accent));g.DrawPath(border,outline);
        int row=RowHeight,pad=Pad,shown=VisibleCount;
        for(int i=0;i<shown&&first+i<wrapped.Count;i++)
            TextRenderer.DrawText(g,wrapped[first+i],Font,new Rectangle(pad,pad+i*row,TextWidth,row),ForeColor,Flags);
        if(MaxFirst>0){int h=Math.Max(16,Height*shown/Math.Max(1,wrapped.Count));int y=(Height-h)*first/MaxFirst;using var pen=new Pen(Color.FromArgb(180,Accent),3){StartCap=LineCap.Round,EndCap=LineCap.Round};g.SmoothingMode=SmoothingMode.AntiAlias;g.DrawLine(pen,Width-Pad/2,y+3,Width-Pad/2,y+h-3);}
    }
}
internal sealed class NeonSummary:Control{
    private Color bg,panel,fg,accent,cyan;private string elapsed="00:00";private int count,expected,errors;private string locale="en";private bool complete;
    private double reveal=1;
    internal bool QuietMotion;
    private string[] metrics={"—","—","—","—"};
    internal void SetMetrics(string cpu,string gpu,string ram,string frame){metrics=new[]{cpu,gpu,ram,frame};Invalidate();}private readonly System.Windows.Forms.Timer animation=new(){Interval=25};
    internal NeonSummary(){DoubleBuffered=true;animation.Tick+=(_,_)=>{reveal=Math.Min(1,reveal+.12);Invalidate();if(reveal>=1)animation.Stop();};}
    internal void SetPalette(Color b,Color p,Color f,Color a,Color c){bg=b;panel=p;fg=f;accent=a;cyan=c;Invalidate();}
    internal void SetResult(string duration,int done,int total,int issues,string code,bool all){elapsed=duration;count=done;expected=total;errors=issues;locale=code;complete=all;Invalidate();}
    internal void AnimateComplete(){if(QuietMotion){reveal=1;Invalidate();return;}reveal=0;animation.Start();Invalidate();}
    protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(bg);if(Width<10||Height<10)return;g.SmoothingMode=SmoothingMode.AntiAlias;
        int S(int x)=>Math.Max(1,(int)Math.Round(x*DeviceDpi/96d));
        using var strong=new Font(Font.FontFamily,12,FontStyle.Bold);using var small=new Font(Font.FontFamily,9);
        Color green=complete?Color.FromArgb(85,225,164):Color.FromArgb(225,181,96);
        using(var pen=new Pen(green,S(2)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
            g.DrawEllipse(pen,S(7),S(4),S(28),S(28));
            var a=new PointF(S(14),S(18));var b=new PointF(S(20),S(24));var c=new PointF(S(29),S(13));
            if(!complete){g.DrawLine(pen,S(21),S(12),S(21),S(20));g.DrawEllipse(pen,S(20),S(24),S(2),S(2));}
            else if(reveal<=.4)g.DrawLine(pen,a,new PointF(a.X+(b.X-a.X)*(float)(reveal/.4),a.Y+(b.Y-a.Y)*(float)(reveal/.4)));
            else{g.DrawLine(pen,a,b);float f=(float)((reveal-.4)/.6);g.DrawLine(pen,b,new PointF(b.X+(c.X-b.X)*f,b.Y+(c.Y-b.Y)*f));}
        }
        TextRenderer.DrawText(g,complete?AnalyzerLanguage.Pick(locale,"Report ready","Report pronto","Informe listo","Rapport prêt","Bericht bereit"):AnalyzerLanguage.Pick(locale,"Partial report","Report parziale","Informe parcial","Rapport partiel","Teilbericht"),strong,new Rectangle(S(44),0,Math.Max(1,Width-S(144)),S(38)),fg,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g,complete?"100%":count+"/"+expected,strong,new Rectangle(Math.Max(0,Width-S(94)),0,S(90),S(38)),cyan,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
        var track=new Rectangle(S(3),S(40),Math.Max(1,Width-S(6)),S(7));using(var brush=new LinearGradientBrush(track,cyan,accent,0f))g.FillRectangle(brush,new Rectangle(track.X,track.Y,(int)(track.Width*(complete?1:Math.Clamp(count/(double)Math.Max(1,expected),0,1))),track.Height));
        var vals=new[]{elapsed,count+"/"+expected,errors.ToString()};var names=new[]{AnalyzerLanguage.Pick(locale,"Duration","Durata","Duración","Durée","Dauer"),AnalyzerLanguage.Pick(locale,"Phases","Fasi","Fases","Phases","Phasen"),AnalyzerLanguage.Pick(locale,"Errors","Errori","Errores","Erreurs","Fehler")};
        int gap=S(7),cw=Math.Max(1,(Width-gap*2)/3);
        for(int i=0;i<3;i++){
            var rect=new Rectangle(i*(cw+gap),S(58),cw,S(65));
            NeonGlass.Card(g,rect,panel,accent,cyan,S(10));
            TextRenderer.DrawText(g,vals[i],strong,new Rectangle(rect.X,rect.Y+S(8),rect.Width,S(26)),i==2&&errors==0?green:fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g,names[i],small,new Rectangle(rect.X,rect.Y+S(36),rect.Width,S(24)),cyan,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
        var names2=new[]{AnalyzerLanguage.Pick(locale,"Peak CPU","CPU max","CPU máx.","CPU max","CPU max."),AnalyzerLanguage.Pick(locale,"Peak GPU engine","Motore GPU max","Motor GPU máx.","Moteur GPU max","GPU-Engine max."),AnalyzerLanguage.Pick(locale,"Peak private RAM","RAM privata max","RAM privada máx.","RAM privée max","Privater RAM max."),AnalyzerLanguage.Pick(locale,"Worst frame p95","Frame p95 max","Peor frame p95","Pire frame p95","Schlechtester Frame p95")};
        int cell=Math.Max(1,(Width-gap*3)/4);
        for(int i=0;i<4;i++){
            var rect=new Rectangle(i*(cell+gap),S(132),cell,S(65));
            NeonGlass.Card(g,rect,panel,accent,cyan,S(10));
            TextRenderer.DrawText(g,metrics[i],strong,new Rectangle(rect.X,rect.Y+S(5),rect.Width,S(26)),fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g,names2[i],small,new Rectangle(rect.X,rect.Y+S(31),rect.Width,S(30)),cyan,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
        }
        if(metrics.Any(m=>m=="—"))TextRenderer.DrawText(g,AnalyzerLanguage.Pick(locale,"— = metric unavailable","— = dato non disponibile","— = dato no disponible","— = mesure indisponible","— = Messwert nicht verfügbar"),small,new Rectangle(0,S(199),Width,S(18)),fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
    }
}
internal sealed class NeonStatusStrip:Control{
    private string locale="en";private bool automatic;private Color panel,fg,cyan;
    internal NeonStatusStrip(){DoubleBuffered=true;}
    internal void SetState(string code,bool auto,Color p,Color f,Color c){locale=code;automatic=auto;panel=p;fg=f;cyan=c;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Parent?.BackColor??BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
        string[] labels=automatic?new[]{AnalyzerLanguage.Pick(locale,"HUB locked","HUB bloccato","HUB bloqueado","HUB verrouillé","HUB gesperrt"),AnalyzerLanguage.Pick(locale,"Audio muted","Audio in muto","Audio silenciado","Audio coupé","Audio stumm"),AnalyzerLanguage.Pick(locale,"Auto restarts","Riavvii auto","Reinicios auto","Redémarrages auto","Auto-Neustarts")}:new[]{AnalyzerLanguage.Pick(locale,"Recording","Registrazione","Grabación","Enregistrement","Aufzeichnung"),AnalyzerLanguage.Pick(locale,"Audio muted","Audio in muto","Audio silenciado","Audio coupé","Audio stumm")};
        int gap=6,cols=Width>420*DeviceDpi/96?labels.Length:2,rows=(labels.Length+cols-1)/cols,cell=Math.Max(1,(Width-gap*(cols-1))/cols),h=Math.Max(1,(Height-gap*(rows-1))/rows);
        for(int i=0;i<labels.Length;i++){
            int x=(i%cols)*(cell+gap),y=(i/cols)*(h+gap);
            var r=new Rectangle(x,y,Math.Max(2,cell-2),Math.Max(2,h-2));int d=Math.Max(2,Math.Min(12,Math.Min(r.Width,r.Height)));using var shape=new GraphicsPath();shape.AddArc(r.Left,r.Top,d,d,180,90);shape.AddArc(r.Right-d,r.Top,d,d,270,90);shape.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);shape.AddArc(r.Left,r.Bottom-d,d,d,90,90);shape.CloseFigure();using var brush=new SolidBrush(panel);g.FillPath(brush,shape);using var border=new Pen(Color.FromArgb(110,cyan));g.DrawPath(border,shape);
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