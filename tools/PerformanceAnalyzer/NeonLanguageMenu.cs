using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class NeonLanguageMenu:ContextMenuStrip
{
    internal NeonLanguageMenu(Color panel,Color fg,Color accent,Color cyan){
        BackColor=panel;ForeColor=fg;ShowImageMargin=false;ShowCheckMargin=false;
        DropShadowEnabled=false;AutoSize=true;Renderer=new LanguageRenderer(panel,fg,accent,cyan);
    }
    internal void Prepare(int width,int dpi,string locale){
        int S(int n)=>Math.Max(1,(int)Math.Round(n*dpi/96d));
        Padding=new Padding(S(5));MinimumSize=new Size(width,0);
        foreach(ToolStripMenuItem item in Items){
            item.AutoSize=false;item.Margin=new Padding(0,S(2),0,S(2));
            item.Size=new Size(Math.Max(S(80),width-Padding.Horizontal-2),S(34));
            item.Checked=item.Tag is string value&&value==locale;
            item.AccessibleName=item.Text;
        }
    }
    protected override void OnSizeChanged(EventArgs e){
        base.OnSizeChanged(e);
        if(Width<4||Height<4)return;
        using var shape=NeonGlass.Rounded(new RectangleF(0,0,Width,Height),Math.Max(5,DeviceDpi/9f));
        var old=Region;Region=new Region(shape);old?.Dispose();
    }
    private sealed class LanguageRenderer:ToolStripProfessionalRenderer{
        private readonly Color panel,fg,accent,cyan;
        internal LanguageRenderer(Color p,Color f,Color a,Color c){panel=p;fg=f;accent=a;cyan=c;RoundedEdges=false;}
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){
            var r=e.ToolStrip.ClientRectangle;if(r.Width<2||r.Height<2)return;
            using var brush=new LinearGradientBrush(r,NeonGlass.Mix(panel,cyan,.07f),NeonGlass.Mix(panel,accent,.08f),90f);e.Graphics.FillRectangle(brush,r);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
            var r=e.ToolStrip.ClientRectangle;if(r.Width<4||r.Height<4)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using var path=NeonGlass.Rounded(new RectangleF(1,1,r.Width-3,r.Height-3),Math.Max(5,e.ToolStrip.DeviceDpi/9f));using var pen=new Pen(NeonGlass.Mix(panel,accent,.85f),1.2f);e.Graphics.DrawPath(pen,path);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            var g=e.Graphics;var item=e.Item;bool selected=item is ToolStripMenuItem m&&m.Checked;
            if(!item.Selected&&!selected)return;
            var r=new RectangleF(1,1,Math.Max(1,item.Width-3),Math.Max(1,item.Height-3));g.SmoothingMode=SmoothingMode.AntiAlias;
            using var shape=NeonGlass.Rounded(r,Math.Max(4,(e.ToolStrip?.DeviceDpi??e.Item.Owner?.DeviceDpi??96)/12f));
            using var brush=new SolidBrush(NeonGlass.Mix(panel,cyan,item.Selected?.20f:.12f));g.FillPath(brush,shape);
            using var border=new Pen(NeonGlass.Mix(panel,cyan,item.Selected?.85f:.38f));g.DrawPath(border,shape);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){ }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
            var g=e.Graphics;float z=(e.ToolStrip?.DeviceDpi??e.Item.Owner?.DeviceDpi??96)/96f;
            int S(int n)=>Math.Max(1,(int)Math.Round(n*z));
            string code=e.Item.Tag as string??"en";
            var flag=new Rectangle(S(8),(e.Item.Height-S(14))/2,S(22),S(14));
            DrawFlag(g,flag,code);
            TextRenderer.DrawText(g,e.Item.Text,e.TextFont,new Rectangle(S(38),0,Math.Max(1,e.Item.Width-S(63)),e.Item.Height),fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            if(e.Item is ToolStripMenuItem m&&m.Checked){
                float x=e.Item.Width-S(19),y=e.Item.Height/2f;
                g.SmoothingMode=SmoothingMode.AntiAlias;using var pen=new Pen(cyan,Math.Max(1,1.8f*z)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
                g.DrawLines(pen,new[]{new PointF(x-S(4),y),new PointF(x-S(1),y+S(3)),new PointF(x+S(5),y-S(4))});
            }
        }
        private static void DrawFlag(Graphics g,Rectangle r,string code){
            if(code=="es"){using var red=new SolidBrush(Color.FromArgb(190,30,45));using var gold=new SolidBrush(Color.FromArgb(248,202,55));g.FillRectangle(red,r);g.FillRectangle(gold,r.X,r.Y+r.Height/4,r.Width,r.Height/2);return;}
            if(code=="fr"){g.FillRectangle(Brushes.White,r);using var blue=new SolidBrush(Color.FromArgb(25,65,155));using var red=new SolidBrush(Color.FromArgb(210,35,55));g.FillRectangle(blue,r.X,r.Y,r.Width/3,r.Height);g.FillRectangle(red,r.Right-r.Width/3,r.Y,r.Width/3,r.Height);return;}
            if(code=="de"){g.FillRectangle(Brushes.Black,r);using var red=new SolidBrush(Color.FromArgb(205,35,38));using var gold=new SolidBrush(Color.FromArgb(255,195,40));g.FillRectangle(red,r.X,r.Y+r.Height/3,r.Width,r.Height/3);g.FillRectangle(gold,r.X,r.Y+2*r.Height/3,r.Width,r.Height-2*r.Height/3);return;}
            if(code=="it"){
                g.FillRectangle(Brushes.White,r);
                using var green=new SolidBrush(Color.FromArgb(0,146,70));using var red=new SolidBrush(Color.FromArgb(206,43,55));
                g.FillRectangle(green,r.X,r.Y,r.Width/3,r.Height);g.FillRectangle(red,r.Right-r.Width/3,r.Y,r.Width/3,r.Height);
            }else{
                using var blue=new SolidBrush(Color.FromArgb(25,48,105));using var white=new Pen(Color.White,Math.Max(2,r.Height*.22f));using var red=new Pen(Color.FromArgb(207,34,55),Math.Max(1,r.Height*.10f));
                var state=g.Save();g.SetClip(r);g.FillRectangle(blue,r);
                g.DrawLine(white,r.Left,r.Top,r.Right,r.Bottom);g.DrawLine(white,r.Left,r.Bottom,r.Right,r.Top);
                g.DrawLine(red,r.Left,r.Top,r.Right,r.Bottom);g.DrawLine(red,r.Left,r.Bottom,r.Right,r.Top);
                using var crossWhite=new Pen(Color.White,Math.Max(3,r.Height*.38f));using var crossRed=new Pen(Color.FromArgb(207,34,55),Math.Max(2,r.Height*.22f));
                g.DrawLine(crossWhite,r.Left,r.Top+r.Height/2,r.Right,r.Top+r.Height/2);g.DrawLine(crossWhite,r.Left+r.Width/2,r.Top,r.Left+r.Width/2,r.Bottom);
                g.DrawLine(crossRed,r.Left,r.Top+r.Height/2,r.Right,r.Top+r.Height/2);g.DrawLine(crossRed,r.Left+r.Width/2,r.Top,r.Left+r.Width/2,r.Bottom);g.Restore(state);
            }
        }
    }
}
