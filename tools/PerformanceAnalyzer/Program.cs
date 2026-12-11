using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Drawing;
using System.Windows.Forms;

internal static class Program
{
    [STAThread] static void Main(string[] args){ApplicationConfiguration.Initialize();Application.Run(new Analyzer(args));}
}
internal sealed partial class Analyzer:Form
{
    private readonly TextBox path=new();
    private readonly Panel viewport=new();
    private readonly NeonViewport scrollHost=new();
    private readonly NeonSummary summary=new();
    private readonly AnalyzerHero hero=new();
    private readonly Label recommendation=new(){AutoSize=false};
    private bool quietMotion,layoutCheck;
    private readonly Panel header=new();
    private readonly Label titleLabel=new(){AutoSize=false};
    private readonly NeonActionButton minimize=new("minus"),closeWindow=new("close"),restoreGraphics=new("restart");
    private readonly NeonStatusStrip statusStrip=new();
    private bool automaticRun,completedAll;
    private int completedCount,expectedCount,errorCount;
    private string elapsedText="00:00";
    private readonly Label remaining=new(){AutoSize=false};
    private bool layoutBusy,chromeLayoutBusy,finishedView,showDetails;
    private readonly NeonActionButton details=new("list");
    private readonly Label section=new(){AutoSize=false};
    private const int AutomaticPhases=41,ManualSeconds=600;
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    private int displayedPercent;
    private readonly NeonActionButton saveZip=new("download"){Enabled=false},finish=new("restart"){Enabled=false};
    private string? testedExe;
    private bool reportReady;
    private readonly NeonLog log=new(){Font=new Font("Segoe UI",9.5f)};
    private readonly NeonActionButton auto=new("pulse"){AutoSize=true},manual=new("record"){AutoSize=true},browse=new("folder"){AutoSize=true},open=new("folder"){AutoSize=true,Enabled=false},stop=new("export"){AutoSize=true,Enabled=false},copy=new("copy"){AutoSize=true,Enabled=false},mark=new("flag"){AutoSize=true,Enabled=false};
    private readonly NeonActionButton language=new("globe"){AutoSize=false,Width=125};
    private readonly Label heading=new(){AutoSize=true,Font=new Font("Segoe UI",15,FontStyle.Bold)},intro=new(){AutoSize=true,MaximumSize=Size.Empty};
    private bool it,running,cancelRun;private int waitPid;private string? runOnShown;
    private readonly NeonProgress progress=new(){Height=48};
    private string? output,zipPath,stopFile,markerFile;
    private int markerCount;
    private string L(string en,string italian)=>it?italian:en;
    private readonly Color bg=Color.FromArgb(9,12,25),panel=Color.FromArgb(21,26,48),fg=Color.FromArgb(242,245,255),accent=Color.FromArgb(163,106,255),cyan=Color.FromArgb(125,239,255);
    public Analyzer(string[] args){
        for(int i=0;i+1<args.Length;i+=2){
            switch(args[i]){case "--hub":path.Text=args[i+1];break;case "--lang":it=args[i+1]=="it";break;case "--wait-pid":int.TryParse(args[i+1],out waitPid);break;case "--run":runOnShown=args[i+1];break;
                case "--motion":quietMotion=args[i+1]=="off";break;
                case "--layout-check":layoutCheck=args[i+1]=="on";break;
                case "--theme":if(args[i+1]=="light"){bg=Color.FromArgb(237,241,248);panel=Color.White;fg=Color.FromArgb(20,36,58);accent=Color.FromArgb(52,118,215);cyan=Color.FromArgb(23,75,128);}else if(args[i+1]=="dark"){bg=Color.FromArgb(17,20,27);panel=Color.FromArgb(34,41,54);fg=Color.FromArgb(242,245,255);accent=Color.FromArgb(115,151,206);cyan=Color.FromArgb(156,230,239);}break;}
        }
        Text="DJ RUSSO HUB • Performance Analyzer";FormBorderStyle=FormBorderStyle.None;MaximizeBox=false;MinimizeBox=true;AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(760,620);
        Font=new Font("Segoe UI",10);BackColor=bg;ForeColor=fg;DoubleBuffered=true;
        hero.SetPalette(bg,panel,fg,accent,cyan);recommendation.ForeColor=cyan;recommendation.BackColor=panel;recommendation.Padding=new Padding(12);
        try{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);ShowIcon=true;}catch{}
        heading.ForeColor=cyan;remaining.ForeColor=cyan;remaining.Font=new Font("Segoe UI",11,FontStyle.Bold);progress.Font=new Font("Segoe UI",12,FontStyle.Bold);section.ForeColor=cyan;section.Font=new Font("Segoe UI",11,FontStyle.Bold);
        intro.AutoSize=false;intro.MaximumSize=Size.Empty;
        language.Text=it?"Italiano":"English";
        language.Accent=accent;language.Highlight=cyan;language.QuietMotion=quietMotion;language.MinimumSize=Size.Empty;
        var languages=new NeonLanguageMenu(panel,fg,accent,cyan);
        foreach(var locale in new[]{"English","Italiano"}){
            var item=new ToolStripMenuItem(locale){Tag=locale=="Italiano",BackColor=panel,ForeColor=fg,AutoSize=false};
            item.Click+=(_,_)=>{it=locale=="Italiano";language.Text=locale;Labels();LayoutAnalyzer();};
            languages.Items.Add(item);
        }
        language.Click+=(_,_)=>{
            if(languages.Visible){languages.Close();return;}
            languages.Prepare(language.Width,DeviceDpi,it);
            languages.Show(language,new Point(0,language.Height+Math.Max(2,DeviceDpi/32)));
        };
        languages.Opened+=(_,_)=>{language.MenuOpen=true;language.Invalidate();};
        languages.Closed+=(_,_)=>{language.MenuOpen=false;language.Invalidate();};
        Disposed+=(_,_)=>languages.Dispose();
        foreach(var c in new Control[]{hero,heading,language,intro,path,browse,auto,manual,mark,stop,open,copy,saveZip,finish,details,section,progress,remaining,log,summary,restoreGraphics,statusStrip,recommendation})viewport.Controls.Add(c);
        viewport.BackColor=bg;scrollHost.BackColor=bg;scrollHost.Accent=accent;scrollHost.Attach(viewport);scrollHost.Dock=DockStyle.None;scrollHost.Anchor=AnchorStyles.Top|AnchorStyles.Left;Controls.Add(scrollHost);
        header.BackColor=panel;header.Height=46;titleLabel.Text="DJ RUSSO  /  PERFORMANCE ANALYZER";titleLabel.Font=new Font("Segoe UI",10,FontStyle.Bold);titleLabel.ForeColor=cyan;titleLabel.TextAlign=ContentAlignment.MiddleLeft;titleLabel.AutoEllipsis=false;
        header.Controls.AddRange(new Control[]{titleLabel,minimize,closeWindow});Controls.Add(header);header.BringToFront();
        Resize+=(_,_)=>LayoutChrome();
        LayoutChrome();
        minimize.Click+=(_,_)=>WindowState=FormWindowState.Minimized;closeWindow.Click+=(_,_)=>Close();
        restoreGraphics.Click+=(_,_)=>RestoreOptimizerPreferences();
        header.Paint+=(_,e)=>{var g=e.Graphics;/* Outer chrome owns the border. */g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;float z=DeviceDpi/96f;using var pen=new Pen(cyan,1.8f*z){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round};g.DrawLines(pen,new[]{new PointF(10*z,23*z),new PointF(16*z,23*z),new PointF(20*z,15*z),new PointF(25*z,31*z),new PointF(30*z,23*z),new PointF(35*z,23*z)});};
        Point? drag=null;
        foreach(var c in new Control[]{header,titleLabel}){c.MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Left){drag=new Point(Cursor.Position.X-Left,Cursor.Position.Y-Top);c.Capture=true;}};c.MouseMove+=(_,_)=>{if(drag.HasValue)Location=new Point(Cursor.Position.X-drag.Value.X,Cursor.Position.Y-drag.Value.Y);};c.MouseUp+=(_,_)=>{drag=null;c.Capture=false;};c.MouseCaptureChanged+=(_,_)=>drag=null;}
        scrollHost.Resize+=(_,_)=>LayoutAnalyzer();
        DpiChanged+=(_,_)=>BeginInvoke(new Action(()=>{FitToScreen(false);LayoutChrome();}));
        foreach(var b in new[]{auto,manual,browse,open,stop,copy,mark,saveZip,finish,details,minimize,closeWindow,restoreGraphics}){b.AutoSize=false;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=accent;b.BackColor=panel;b.ForeColor=fg;b.Padding=new Padding(8,5,8,5);b.Margin=new Padding(0,0,8,6);b.Accent=accent;b.Highlight=cyan;b.QuietMotion=quietMotion;}
        auto.Primary=saveZip.Primary=finish.Primary=true;language.BackColor=panel;language.ForeColor=fg;progress.QuietMotion=quietMotion;summary.QuietMotion=quietMotion;
        minimize.MinimumSize=closeWindow.MinimumSize=Size.Empty;minimize.Padding=closeWindow.Padding=Padding.Empty;minimize.AccessibleName=L("Minimize","Riduci a icona");closeWindow.AccessibleName=L("Close analyzer","Chiudi Analyzer");
        foreach(var c in new Control[]{path,log,language}){c.BackColor=panel;c.ForeColor=fg;}
        path.BorderStyle=BorderStyle.FixedSingle;log.Accent=accent;summary.SetPalette(bg,panel,fg,accent,cyan);
        if(string.IsNullOrEmpty(path.Text)){
            var local=Path.Combine(AppContext.BaseDirectory,"DJRussoFXHub.exe");
            var installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DJ RUSSO FX HUB","DJRussoFXHub.exe");
            if(File.Exists(local))path.Text=local;else if(File.Exists(installed))path.Text=installed;
        }
        Labels();
        browse.Click+=(_,_)=>{using var d=new OpenFileDialog{Filter="DJ RUSSO FX HUB|DJRussoFXHub.exe",CheckFileExists=true};if(d.ShowDialog(this)==DialogResult.OK)path.Text=d.FileName;};
        auto.Click+=async (_,_)=>await Run(true);manual.Click+=async (_,_)=>await Run(false);
        stop.Click+=(_,_)=>{cancelRun=true;if(stopFile!=null)try{File.WriteAllText(stopFile,"stop");stop.Enabled=false;Say(L("Finishing recording…","Termine registrazione…"));}catch(Exception){Say(L("Unable to signal stop; recording ends automatically.","Impossibile fermare; la registrazione termina automaticamente."));}};
        mark.Click+=(_,_)=>{if(markerFile!=null)try{File.WriteAllText(markerFile,(++markerCount).ToString(CultureInfo.InvariantCulture));Say(L("Issue marked: ","Problema segnato: ")+markerCount);}catch{Say(L("Unable to mark issue.","Impossibile segnare il problema."));}};
        open.Click+=(_,_)=>{if(output!=null)Process.Start(new ProcessStartInfo(output){UseShellExecute=true});};
        copy.Click+=(_,_)=>{if(zipPath!=null)try{var files=new System.Collections.Specialized.StringCollection();files.Add(zipPath);Clipboard.SetFileDropList(files);Say(L("ZIP copied to clipboard.","ZIP copiato negli appunti."));}catch{Say(L("Clipboard unavailable.","Appunti non disponibili."));}};
        saveZip.Click+=(_,_)=>SaveReportCopy();
        finish.Click+=(_,_)=>ReopenHubAndClose();
        details.Click+=(_,_)=>{showDetails=!showDetails;details.Text=showDetails?L("Hide details","Nascondi dettagli"):L("Show details","Mostra dettagli");FitToScreen(false);LayoutChrome();};
        FormClosing+=(_,e)=>{
            if(running){e.Cancel=true;Say(L("Finish the recording before closing.","Termina la registrazione prima di chiudere."));}
        };

        progress.SetPalette(bg,panel,fg,accent,cyan);
        Shown+=async (_,_)=>{try{int dark=bg.GetBrightness()<.5?1:0;if(DwmSetWindowAttribute(Handle,20,ref dark,4)!=0)DwmSetWindowAttribute(Handle,19,ref dark,4);}catch{}FitToScreen(true);LayoutChrome();if(layoutCheck){RunLayoutCheck();return;}if(runOnShown is "auto" or "manual"){var mode=runOnShown;runOnShown=null;await Run(mode=="auto");}};
    }
    private void RunLayoutCheck(){
        // CI-only layout validation: never start HUB, collect diagnostics or write a report.
        try{
            void Check(){
                if(header.Bottom!=scrollHost.Top||scrollHost.Bottom>ClientSize.Height||ClientSize.Height-scrollHost.Bottom>Math.Max(1,(int)Math.Round(7*DeviceDpi/96d))||header.Bounds.IntersectsWith(scrollHost.Bounds))
                    throw new InvalidOperationException("Analyzer chrome overlaps body.");
                scrollHost.ScrollTop();
                if(hero.Top<0||hero.Bottom>scrollHost.ClientSize.Height||hero.Width<=0)
                    throw new InvalidOperationException("Analyzer hero not visible.");
                var actual=RectangleToClient(hero.RectangleToScreen(hero.ClientRectangle));
                if(actual.Top<header.Bottom||actual.Right>ClientSize.Width)
                    throw new InvalidOperationException("Analyzer hero intersects window chrome.");
            }
            Check();
            // Verify that the two setup choices and the language selector fit at the standard size.
            if(scrollHost.ClientSize.Height>=400*DeviceDpi/96d&&scrollHost.ContentWidth>=600*DeviceDpi/96d&&(auto.Bottom>scrollHost.ClientSize.Height||manual.Bottom>scrollHost.ClientSize.Height||language.Bottom>scrollHost.ClientSize.Height))throw new InvalidOperationException("Analyzer setup actions clipped.");
            finishedView=true;reportReady=true;completedAll=true;summary.SetResult("00:23",1,1,0,it,true);
            summary.SetMetrics("10%","35%","400 MB","42 ms");
            FitToScreen(false);LayoutChrome();Check();
            finishedView=false;reportReady=false;completedAll=false;running=true;
            LayoutChrome();Check();running=false;
            Environment.ExitCode=0;
        }catch{running=false;Environment.ExitCode=1;}
        Close();
    }
    private void ReopenHubAndClose(){
        if(running)return;
        try{
            if(!HubRunning()){
                var exe=testedExe??path.Text.Trim();
                if(!File.Exists(exe))throw new FileNotFoundException();
                using var reopened=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Path.GetFullPath(exe))!})??throw new InvalidOperationException();
            }
            Close();
        }catch(Exception){MessageBox.Show(this,L("HUB could not be reopened. Launch it manually or retry.","Impossibile riaprire l'HUB. Avvialo manualmente o riprova."),Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    private void LayoutChrome(){
        if(chromeLayoutBusy||ClientSize.Width<80||ClientSize.Height<80)return;
        chromeLayoutBusy=true;
        try{
            int S(int n)=>Math.Max(1,(int)Math.Round(n*DeviceDpi/96d));
            int h=S(46),b=S(38),g=S(5);
            int edge=S(7);header.Bounds=new Rectangle(edge,edge,Math.Max(1,ClientSize.Width-2*edge),h);
            closeWindow.Bounds=new Rectangle(header.Width-b-g,g,b,h-2*g);closeWindow.BackColor=NeonGlass.Mix(panel,Color.FromArgb(130,42,75),.26f);
            minimize.Bounds=new Rectangle(header.Width-2*b-2*g,g,b,h-2*g);
            titleLabel.Bounds=new Rectangle(S(45),0,Math.Max(1,header.Width-2*b-S(60)),h);
            // Separate non-overlapping rectangles, independent of WinForms docking/z-order.
            scrollHost.Bounds=new Rectangle(edge,h+edge,Math.Max(1,ClientSize.Width-2*edge),Math.Max(1,ClientSize.Height-h-2*edge));
            header.BringToFront();
        }finally{chromeLayoutBusy=false;}
        LayoutAnalyzer();Invalidate();
    }
    private void FitToScreen(bool center){
        var work=Screen.FromControl(this).WorkingArea;
        int pad=Math.Max(8,DeviceDpi/12);
        var max=new Size(Math.Max(200,work.Width-2*pad),Math.Max(200,work.Height-2*pad));
        MinimumSize=Size.Empty;MaximumSize=Size.Empty;
        Size=new Size(Math.Min((int)Math.Round(760*DeviceDpi/96d),max.Width),Math.Min((int)Math.Round((!running&&!finishedView?(OptimizerBackupAvailable?530:480):finishedView&&showDetails?810:700)*DeviceDpi/96d),max.Height));
        MinimumSize=MaximumSize=Size;
        int radius=Math.Max(8,(int)Math.Round(15*DeviceDpi/96d));using var shape=RoundedWindow(radius);var previous=Region;Region=new Region(shape);previous?.Dispose();Invalidate();
        if(center)Location=new Point(work.Left+(work.Width-Width)/2,work.Top+(work.Height-Height)/2);
        else Location=new Point(Math.Clamp(Left,work.Left,Math.Max(work.Left,work.Right-Width)),Math.Clamp(Top,work.Top,Math.Max(work.Top,work.Bottom-Height)));
    }
    private void LayoutAnalyzer(){
        if(layoutBusy||chromeLayoutBusy||scrollHost.ClientSize.Width<80)return;
        layoutBusy=true;viewport.SuspendLayout();
        try{
            int S(int n)=>Math.Max(1,(int)Math.Round(n*DeviceDpi/96d));
            int pad=S(14),gap=S(6),w=Math.Max(1,scrollHost.ContentWidth-2*pad);
            int x=pad,y=pad;
            bool setup=!running&&!finishedView;
            heading.Visible=false;section.Visible=true;hero.Visible=true;language.Visible=setup;intro.Visible=!running;
            path.Visible=browse.Visible=setup;
            auto.Visible=manual.Visible=setup||finishedView&&!reportReady;
            mark.Visible=running&&!automaticRun;stop.Visible=running;
            saveZip.Visible=open.Visible=copy.Visible=finishedView&&reportReady;
            finish.Visible=finishedView;details.Visible=finishedView;
            log.Visible=running||finishedView&&showDetails;
            progress.Visible=running||finishedView&&!completedAll;
            remaining.Visible=running||finishedView&&!completedAll;
            summary.Visible=finishedView&&reportReady;
            recommendation.Visible=finishedView&&!string.IsNullOrEmpty(optimizationMessage);
            heading.AutoSize=false;heading.AutoEllipsis=true;
            heading.Text=setup?"PERFORMANCE ANALYZER":running?L("Analysis in progress","Analisi in corso"):completedAll?L("Analysis complete","Analisi completata"):L("Analysis finished","Analisi terminata");
            hero.SetCopy(heading.Text,L("DJ RUSSO FX · Local performance diagnostics","DJ RUSSO FX · Diagnostica prestazioni locale"),setup?L("41 automatic phases  /  manual recording","41 fasi automatiche  /  registrazione manuale"):running?L("Live test · measurements in progress","Test live · misurazioni in corso"):L("Report & export","Report ed esportazione"));
            hero.Bounds=new Rectangle(x,y,w,S(90));y+=hero.Height+gap;
            if(setup){language.Bounds=new Rectangle(x,y,Math.Min(w,S(164)),S(36));y+=language.Height+gap;}
            if(summary.Visible){summary.Bounds=new Rectangle(x,y,w,S(218));y+=summary.Height+gap;}
            if(progress.Visible){progress.Bounds=new Rectangle(x,y,w,S(104));y+=progress.Height+gap;}
            if(remaining.Visible){remaining.Bounds=new Rectangle(x,y,w,S(40));y+=remaining.Height+gap;}
            statusStrip.Visible=running;statusStrip.SetState(it,automaticRun,panel,fg,cyan);
            if(running){statusStrip.Bounds=new Rectangle(x,y,w,S(w<=S(420)?70:36));y+=statusStrip.Height+gap;}
            restoreGraphics.Visible=!running&&OptimizerBackupAvailable;
            section.Text=setup?L("Choose a diagnostic mode","Scegli una modalità di analisi"):running?L("Live diagnostic log","Registro diagnostico"):L("Report & export","Report ed esportazione");
            section.Bounds=new Rectangle(x,y,w,S(26));y+=section.Height+gap;
            if(!running){
                int ih=Math.Max(S(36),TextRenderer.MeasureText(intro.Text,intro.Font,new Size(w,S(1000)),TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl).Height+S(8));
                intro.Bounds=new Rectangle(x,y,w,ih);y+=ih+gap;
            }
            if(recommendation.Visible){recommendation.Text=L("Graphics recommendation","Suggerimento grafico")+Environment.NewLine+optimizationMessage;int rh=Math.Max(S(62),TextRenderer.MeasureText(recommendation.Text,recommendation.Font,new Size(Math.Max(1,w-S(24)),S(1000)),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+S(24));recommendation.Bounds=new Rectangle(x,y,w,rh);y+=rh+gap;}
            if(setup){int bh=S(40),bw=Math.Min(S(125),w/3);path.Bounds=new Rectangle(x,y+(bh-path.PreferredHeight)/2,Math.Max(1,w-bw-gap),path.PreferredHeight);browse.Bounds=new Rectangle(x+w-bw,y,bw,bh);y+=bh+gap;}
            var actions=setup?new[]{auto,manual}:running?(automaticRun?new[]{stop}:new[]{mark,stop}):reportReady?new[]{saveZip,open,copy,details,finish}:new[]{auto,manual,details,finish};
            if(restoreGraphics.Visible)actions=actions.Concat(new[]{restoreGraphics}).ToArray();
            int cols=w>=S(440)?2:1,cell=(w-(cols-1)*gap)/cols,h=S(setup?64:43),idx=0;
            foreach(var button in actions){
                button.MinimumSize=Size.Empty;
                bool full=ReferenceEquals(button,saveZip)||actions.Length==1;
                if(full&&idx%cols!=0)idx+=cols-idx%cols;
                button.Bounds=new Rectangle(x+(idx%cols)*(cell+gap),y+(idx/cols)*(h+gap),full?w:cell,h);
                idx+=full?cols:1;
            }
            y+=((idx+cols-1)/cols)*(h+gap);
            if(log.Visible){int lh=Math.Max(S(90),scrollHost.ClientSize.Height-y-pad);log.Bounds=new Rectangle(x,y,w,lh);y+=lh;}
            scrollHost.SetExtent(y+pad);
        }finally{viewport.ResumeLayout(false);layoutBusy=false;}
    }
    // The Region only clips the outer silhouette; it never doubles as the painted stroke.
    // Header and body are inset far enough that their child HWNDs cannot erase the frame.
    private System.Drawing.Drawing2D.GraphicsPath RoundedWindow(int radius,float inset=0){
        float w=Math.Max(1,ClientSize.Width-2*inset),h=Math.Max(1,ClientSize.Height-2*inset);
        return NeonGlass.Rounded(new RectangleF(inset,inset,w,h),Math.Max(1,radius-inset));
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(ClientSize.Width<20||ClientSize.Height<20)return;
        float z=DeviceDpi/96f, inset=2.5f*z;
        using var shape=RoundedWindow(Math.Max(8,(int)Math.Round(15*z)),inset);
        using var pen=new Pen(NeonGlass.Mix(bg,accent,.88f),Math.Max(1,1.25f*z)){LineJoin=System.Drawing.Drawing2D.LineJoin.Round};
        e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        e.Graphics.DrawPath(pen,shape);
    }
    private string PhaseName(string mode)=>mode.StartsWith("ui-mouse-opt-",StringComparison.Ordinal)?OptimizerPhaseName(mode):mode switch{
        "full"=>L("Startup · Ultra","Avvio · Ultra"),"no-wave"=>L("Startup · without wave","Avvio · senza onda"),"no-bounce"=>L("Startup · without bounce","Avvio · senza rimbalzo"),"no-particles"=>L("Startup · without particles","Avvio · senza particelle"),"no-fade"=>L("Startup · without fade","Avvio · senza dissolvenze"),"no-seasonal"=>L("Startup · without seasonal effects","Avvio · senza effetti stagionali"),"eco"=>L("Startup · Eco","Avvio · Eco"),"full-repeat"=>L("Startup · repeat Ultra","Avvio · ripetizione Ultra"),"ui-ultra"=>L("UI and mouse · Ultra","Interfaccia e mouse · Ultra"),"ui-balanced"=>L("UI and mouse · Balanced","Interfaccia e mouse · Bilanciato"),"ui-eco"=>L("UI and mouse · Eco","Interfaccia e mouse · Eco"),"ui-no-reflection"=>L("UI · without reflections","Interfaccia · senza riflessi"),"ui-no-blur"=>L("UI · without blur","Interfaccia · senza sfocatura"),"ui-no-seasonal"=>L("UI · without seasonal effects","Interfaccia · senza effetti stagionali"),"ui-ultra-repeat"=>L("UI and mouse · repeat Ultra","Interfaccia e mouse · ripetizione Ultra"),"ui-install-sim"=>L("Installation simulation · Ultra","Simulazione installazione · Ultra"),"ui-install-eco"=>L("Installation simulation · Eco","Simulazione installazione · Eco"),"ui-mouse-ultra"=>L("Mouse stress · Ultra","Stress mouse · Ultra"),"ui-mouse-eco"=>L("Mouse stress · Eco","Stress mouse · Eco"),"ui-mouse-no-reflection"=>L("Mouse stress · no reflections","Stress mouse · senza riflessi"),"ui-mouse-no-particles"=>L("Mouse stress · no particles","Stress mouse · senza particelle"),"ui-mouse-no-seasonal"=>L("Mouse stress · no seasonal effects","Stress mouse · senza effetti stagionali"),"ui-mouse-ultra-repeat"=>L("Mouse stress · repeat Ultra","Stress mouse · ripetizione Ultra"),"ui-mouse-snow-legacy"=>L("Mouse stress · previous snow renderer","Stress mouse · motore neve precedente"),"ui-mouse-snow-batch"=>L("Mouse stress · previous batched snow","Stress mouse · neve raggruppata precedente"),"ui-mouse-no-glow"=>L("Mouse stress · without glow","Stress mouse · senza glow"),"ui-mouse-glow-legacy"=>L("Mouse stress · original shader glow","Stress mouse · glow shader originale"),_=>L("Manual recording / installation","Registrazione manuale / installazione")};
    private void UpdateProgress(int percent,string stage,string time){
        displayedPercent=Math.Clamp(percent,0,100);
        progress.SetProgress(displayedPercent,stage);
        if(remaining.Text!=time)remaining.Text=time;
    }
    private static string Duration(double seconds){
        var t=TimeSpan.FromSeconds(Math.Max(0,Math.Ceiling(seconds)));
        return t.TotalHours>=1?$"{(int)t.TotalHours:D2}:{t.Minutes:D2}:{t.Seconds:D2}":$"{(int)t.TotalMinutes:D2}:{t.Seconds:D2}";
    }
    private void Labels(){
        heading.Text="PERFORMANCE ANALYZER";
        if(!running&&!reportReady)remaining.Text=L("Ready for analysis","Pronto per l’analisi");
        intro.Text=L("Automatic: 41 phases, silent HUB restarts and verified graphics optimization. Manual: record an issue without changing settings.","Automatico: 41 fasi, riavvii silenziosi e ottimizzazione grafica verificata. Manuale: registra un problema senza cambiare impostazioni.");
        restoreGraphics.Text=L("Restore previous graphics","Ripristina grafica precedente");
        auto.Text=L("Complete automatic check","Controllo automatico completo");manual.Text=L("Record issue / installation","Registra problema / installazione");details.Text=L("Show details","Mostra dettagli");stop.Text=L("Stop & export","Termina ed esporta");mark.Text=L("Mark issue","Segna problema");browse.Text=L("Browse…","Sfoglia…");open.Text=L("Open report folder","Apri cartella report");copy.Text=L("Copy ZIP","Copia ZIP");saveZip.Text=L("Save ZIP as…","Salva ZIP come…");finish.Text=L("Close & reopen HUB","Chiudi e riapri HUB");
    }
    private void SaveReportCopy(){
        if(zipPath==null||!File.Exists(zipPath))return;
        using var picker=new SaveFileDialog{Filter="ZIP (*.zip)|*.zip",DefaultExt="zip",AddExtension=true,OverwritePrompt=true,FileName="DJ_RUSSO_HUB_Performance_Report.zip",InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)};
        if(picker.ShowDialog(this)!=DialogResult.OK)return;
        try{
            if(!string.Equals(Path.GetFullPath(zipPath),Path.GetFullPath(picker.FileName),StringComparison.OrdinalIgnoreCase))File.Copy(zipPath,picker.FileName,true);
            Say(L("ZIP saved. Attach it in the support chat or email it manually: ","ZIP salvato. Allegalo nella chat di assistenza o invialo manualmente via email: ")+picker.FileName);
        }catch(Exception ex){Say(L("Unable to save ZIP: ","Impossibile salvare ZIP: ")+ex.GetType().Name);}
    }
    private void ShowCompletion(List<Result> results,int expected,bool automatic,bool interrupted,double elapsed){
        int complete=results.Count(r=>r.Complete&&(!automatic||r.ExitCode==0&&(!r.Mode.StartsWith("ui-",StringComparison.Ordinal)||r.Rows.Any(x=>x.Name=="ui.complete"))));
        int errors=results.Sum(r=>r.Rows.Count(x=>x.Kind=="error"));
        bool all=!interrupted&&complete==expected;
        bool hasZip=zipPath!=null&&File.Exists(zipPath);
        reportReady=hasZip;finishedView=true;showDetails=false;completedAll=all&&hasZip;completedCount=complete;expectedCount=expected;errorCount=errors;elapsedText=Duration(elapsed);details.Text=L("Show details","Mostra dettagli");
        if(results.Count==0&&!hasZip){auto.Text=L("Retry automatic analysis","Riprova analisi automatica");manual.Text=L("Retry manual recording","Riprova registrazione manuale");}
        string status=results.Count==0&&!hasZip?L("Analysis not started","Analisi non avviata"):all&&hasZip?L("Done — report ready","Fatto — report pronto"):hasZip?L("Finished — partial report","Terminato — report parziale"):L("Finished — ZIP unavailable","Terminato — ZIP non disponibile");
        string metrics=L("Elapsed: ","Tempo impiegato: ")+Duration(elapsed)+"  •  "+L("Completed: ","Fasi completate: ")+complete+"/"+expected+"  •  "+L("Errors: ","Errori: ")+errors;
        UpdateProgress(all&&hasZip?100:Math.Min(98,displayedPercent),status,metrics);
        string checkedItems=results.Count==0&&!hasZip?L("No tests were run. Check the log, close HUB completely and retry.","Nessun test eseguito. Controlla il registro, chiudi completamente l’HUB e riprova."):automatic?L("Startup, CPU/GPU, memory, rapid mouse movement, menus, scrolling, effects and simulated installation.","Avvio, CPU/GPU, RAM, mouse rapido, menu, scorrimento, effetti e installazione simulata."):L("Manual recording: UI, CPU/GPU, memory and marked issues.","Registrazione manuale: UI, CPU/GPU, RAM e problemi segnati.");
        summary.SetResult(elapsedText,completedCount,expectedCount,errorCount,it,completedAll);
        var completeResults=results.Where(r=>r.Complete).ToArray();
        double Peak(IEnumerable<double> values)=>values.Where(double.IsFinite).DefaultIfEmpty(double.NaN).Max();
        var ram=Peak(completeResults.SelectMany(r=>r.Rows.Where(x=>x.Name=="memory.private.mb").Select(x=>x.Value)));
        var frame=Peak(completeResults.Select(r=>r.P95));
        var cpu=Peak(completeResults.SelectMany(r=>r.Rows.Where(x=>x.Name=="cpu.percent.total").Select(x=>x.Value)));
        double ReadGpuPeak(Result r){try{return output==null?double.NaN:Peak(Read(Path.Combine(output,"data",r.Mode+".gpu.tsv")).Where(x=>x.Kind=="metric"&&x.Name=="gpu.busiest.engine.percent").Select(x=>x.Value));}catch{return double.NaN;}}
        var gpu=Peak(completeResults.Select(ReadGpuPeak));
        string Metric(double v,string unit)=>double.IsFinite(v)?v.ToString("0.0",CultureInfo.CurrentCulture)+unit:"—";
        summary.SetMetrics(Metric(cpu,"%"),Metric(gpu,"%"),Metric(ram," MB"),Metric(frame," ms"));
        intro.Text=(completedAll?L("Diagnostic ZIP ready. Save it or copy it to share. X closes only the Analyzer.","ZIP diagnostico pronto. Salvalo o copialo per condividerlo. La X chiude solo l’Analyzer."):checkedItems+"\r\n"+(hasZip?L("Save or copy the ZIP and attach it in your support chat. Closing with X does not restart HUB.","Salva o copia lo ZIP e allegalo nella chat di assistenza. La X chiude solo l’Analyzer."):L("Check the log and retry if needed.","Controlla il registro e riprova se necessario.")));
        // Recommendation is presented in its own card, not repeated in the introduction.
        saveZip.Enabled=hasZip;finish.Enabled=true;
        Say(status+" | "+metrics);
        FitToScreen(false);LayoutChrome();scrollHost.ScrollTop();if(completedAll)summary.AnimateComplete();
    }
    private void Say(string s)=>log.AppendText(s+Environment.NewLine);
    private sealed record Row(double Time,string Kind,string Name,double Value);
    private sealed record Result(string Mode,List<Row> Rows,bool Complete,double P95,double Slow,double Queue95,int Frames,double First,int? ExitCode);
    private static double Percentile(IEnumerable<double> source,double q){var a=source.OrderBy(x=>x).ToArray();return a.Length==0?double.NaN:a[(int)Math.Clamp(Math.Ceiling(q*a.Length)-1,0,a.Length-1)];}
    private static List<Row> Read(string file){
        var rows=new List<Row>();if(!File.Exists(file))return rows;
        using var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);using var reader=new StreamReader(fs);reader.ReadLine();string? line;
        while((line=reader.ReadLine())!=null){var p=line.Split('\t');if(p.Length==4&&double.TryParse(p[0],NumberStyles.Float,CultureInfo.InvariantCulture,out var t)&&double.TryParse(p[3],NumberStyles.Float,CultureInfo.InvariantCulture,out var v))rows.Add(new(t,p[1],p[2],v));}return rows;
    }
    private static Result Analyze(string mode,List<Row> rows,int? exitCode){
        var first=rows.FirstOrDefault(x=>x.Name=="window.content-rendered")?.Time??double.NaN;
        bool ui=mode.StartsWith("ui-",StringComparison.Ordinal);
        var end=mode=="manual"||ui?double.PositiveInfinity:first+5000;
        var start=mode=="manual"?0:ui?rows.FirstOrDefault(x=>x.Name=="ui.cycle.1.begin"||x.Name=="ui.optimizer.mouse.a.begin"||x.Name=="ui.optimizer.sliders.begin")?.Time??double.PositiveInfinity:first;
        if(mode.StartsWith("ui-mouse-opt-",StringComparison.Ordinal)&&mode!="ui-mouse-opt-sliders")end=rows.LastOrDefault(x=>x.Name=="ui.optimizer.mouse.b.end")?.Time??end;
        var frames=rows.Where(x=>x.Kind=="frame"&&x.Time-x.Value>=start&&x.Time<=end).Select(x=>x.Value).ToArray();
        var queue=rows.Where(x=>x.Kind=="dispatch"&&x.Time>=start&&x.Time<=end).Select(x=>x.Value);
        return new(mode,rows,rows.Any(x=>x.Name=="trace.end"),Percentile(frames,.95),frames.Length==0?double.NaN:100d*frames.Count(x=>x>33.3)/frames.Length,Percentile(queue,.95),frames.Length,first,exitCode);
    }
    private static string N(double n)=>double.IsFinite(n)?n.ToString("F1",CultureInfo.InvariantCulture):"n/a";
    private static bool HubRunning(){
        var ps=Process.GetProcessesByName("DJRussoFXHub");
        using var self=Process.GetCurrentProcess();int session=self.SessionId;
        try{foreach(var proc in ps){try{if(!proc.HasExited&&proc.SessionId==session)return true;}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){return true;}}return false;}
        finally{foreach(var proc in ps)proc.Dispose();}
    }
    private async Task<bool> WaitForHubExit(){
        var clock=Stopwatch.StartNew();
        stop.Enabled=true;
        while(!cancelRun&&clock.Elapsed.TotalSeconds<30){
            bool priorRunning=false;
            if(waitPid>0){try{using var prior=Process.GetProcessById(waitPid);priorRunning=!prior.HasExited;}catch(ArgumentException){}catch(InvalidOperationException){}}
            if(!priorRunning&&!HubRunning()){waitPid=0;return true;}
            UpdateProgress(0,L("Waiting for HUB to close","Attendo la chiusura dell’HUB"),L("Close any remaining HUB window or tray icon","Chiudi eventuali finestre HUB o l’icona nell’area di notifica")+" · "+Duration(30-clock.Elapsed.TotalSeconds));
            await Task.Delay(250);
        }
        return false;
    }
    private async Task Run(bool automatic){
        if(running)return;
        optimizationMessage="";log.ClearLog();
        auto.Text=L("Complete automatic check","Controllo automatico completo");manual.Text=L("Record issue / installation","Registra problema / installazione");
        var exe=path.Text.Trim();if(!File.Exists(exe)){Say(L("Select DJRussoFXHub.exe from this build.","Seleziona DJRussoFXHub.exe di questa versione."));return;}
        testedExe=Path.GetFullPath(exe);var session=Stopwatch.StartNew();int expected=automatic?AutomaticPhases:1;bool interrupted=true;
        reportReady=false;finishedView=false;showDetails=false;completedAll=false;automaticRun=automatic;saveZip.Enabled=finish.Enabled=false;Labels();running=true;cancelRun=false;auto.Enabled=manual.Enabled=browse.Enabled=path.Enabled=language.Enabled=false;open.Enabled=copy.Enabled=false;TopMost=automatic;if(automatic){WindowState=FormWindowState.Normal;Activate();scrollHost.ScrollTop();}
        Say(automatic?L("Automatic analysis: repeated HUB restarts; input locked; silent mode.","Analisi automatica: riavvii ripetuti HUB, interazione bloccata, modalità silenziosa."):L("Manual recording: interact normally; audio temporarily muted.","Registrazione manuale: usa normalmente l’HUB; audio temporaneamente in muto."));
        UpdateProgress(0,L("Preparing","Preparazione"),L("Estimating remaining time…","Stima del tempo rimanente…"));FitToScreen(false);LayoutChrome();scrollHost.ScrollTop();
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","PerformanceReports",DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
        var data=Path.Combine(root,"data");var results=new List<Result>();output=null;zipPath=null;
        try{
            if(!await WaitForHubExit()){
                Say(L("Analysis not started: HUB is still running or the wait was cancelled. Exit HUB and press retry.","Analisi non avviata: HUB ancora attivo oppure attesa annullata. Esci dall’HUB e riprova."));return;
            }
            Directory.CreateDirectory(data);output=root;
            SaveInventory(data,exe,"before");
            string[] modes=automatic?new[]{"full","no-wave","no-bounce","no-particles","no-fade","no-seasonal","eco","full-repeat",
                "ui-ultra","ui-balanced","ui-eco","ui-no-reflection","ui-no-blur","ui-no-seasonal","ui-ultra-repeat","ui-install-sim","ui-install-eco","ui-mouse-ultra","ui-mouse-eco","ui-mouse-no-reflection","ui-mouse-no-particles","ui-mouse-no-seasonal","ui-mouse-ultra-repeat","ui-mouse-snow-legacy","ui-mouse-snow-batch","ui-mouse-no-glow","ui-mouse-glow-legacy"}:new[]{"manual"};
            if(automatic){optimizerOriginal=ReadGraphics();modes=modes.Concat(OptimizerModes(optimizerOriginal)).ToArray();expected=modes.Length;}
            int completed=0;
            var startupDurations=new List<double>();var uiDurations=new List<double>();
            foreach(string mode in modes){
                if(cancelRun)break;
                if(HubRunning()){Say(L("HUB still running; comparison stopped safely.","HUB ancora aperto: confronto interrotto per sicurezza."));break;}
                Say((completed+1)+"/"+modes.Length+" • "+PhaseName(mode));
                string stage=(completed+1)+"/"+modes.Length+" • "+PhaseName(mode);
                UpdateProgress(Math.Max(displayedPercent,Math.Min(98,98*completed/modes.Length)),stage,L("Estimating remaining time…","Stima del tempo rimanente…"));
                string file=Path.Combine(data,mode+".tsv");
                var psi=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Path.GetFullPath(exe))!};
                psi.Environment["DJR_HUB_TRACE_FILE"]=file;psi.Environment["DJR_HUB_TRACE_MODE"]=mode;
                using var proc=Process.Start(psi)??throw new InvalidOperationException("HUB launch failed.");
                var deadline=Stopwatch.StartNew();
                stopFile=file+".stop";stop.Enabled=true;
                if(!automatic){markerFile=file+".mark";markerCount=0;mark.Enabled=true;}
                using var gpuCancel=new CancellationTokenSource();
                var dwmTask=DwmSampler.RecordAsync(Path.Combine(data,mode+".dwm.tsv"),gpuCancel.Token);
                var gpuTask=GpuSampler.RecordAsync(proc.Id,Path.Combine(data,mode+".gpu.tsv"),gpuCancel.Token,mode.StartsWith("ui-mouse-")||mode=="manual"?500:1000);
                try{
                    int timeout=automatic?(mode.StartsWith("ui-",StringComparison.Ordinal)?125:45):ManualSeconds+5;
                    while(!proc.HasExited&&!File.Exists(file+".done")&&deadline.Elapsed.TotalSeconds<timeout)
                    {
                        if(cancelRun&&automatic&&!File.Exists(file+".stop"))File.WriteAllText(file+".stop","stop");
                        double elapsed=deadline.Elapsed.TotalSeconds;
                        if(cancelRun)UpdateProgress(displayedPercent,L("Finishing recording…","Termine registrazione…"),L("Saving partial results","Salvataggio risultati parziali"));
                        else if(!automatic)
                            UpdateProgress(Math.Min(98,(int)(98*elapsed/(ManualSeconds+5))),stage,L("Maximum recording time left: ","Tempo massimo di registrazione: ")+Duration(ManualSeconds+5-elapsed));
                        else if(startupDurations.Count==0)
                            UpdateProgress(displayedPercent,stage,L("Estimating remaining time…","Stima del tempo rimanente…"));
                        else{
                            double startup=Math.Max(1,startupDurations.Average());
                            double ui=uiDurations.Count>0?Math.Max(1,uiDurations.Average()):Math.Clamp(startup*3,20,110);
                            bool currentUi=mode.StartsWith("ui-",StringComparison.Ordinal);
                            double current=currentUi?ui:startup;
                            double eta=Math.Max(0,current-elapsed)+modes.Skip(completed+1).Sum(m=>m.StartsWith("ui-",StringComparison.Ordinal)?ui:startup);
                            int percent=(int)(98*(completed+Math.Min(.95,elapsed/current))/modes.Length);
                            UpdateProgress(Math.Max(displayedPercent,percent),stage,L("Estimated remaining: ","Tempo rimanente stimato: ")+Duration(eta)+(uiDurations.Count==0?L(" (preliminary)"," (preliminare)"):""));
                        }
                        await Task.Delay(200);
                    }
                }finally{gpuCancel.Cancel();await Task.WhenAll(gpuTask,dwmTask);}
                stop.Enabled=mark.Enabled=false;stopFile=markerFile=null;
                if(automatic&&!proc.HasExited)await Task.WhenAny(proc.WaitForExitAsync(),Task.Delay(3000));
                var rows=Read(file);var result=Analyze(mode,rows,proc.HasExited?proc.ExitCode:null);results.Add(result);
                Say($"p95 {N(result.P95)} ms  |  >33 ms {N(result.Slow)}%  |  UI p95 {N(result.Queue95)} ms  |  {L("errors","errori")} {rows.Count(x=>x.Kind=="error")}");
                if(rows.Count==0){Say(L("No telemetry. Verify that the matching HUB build is installed.","Telemetria assente: verifica la versione HUB installata."));break;}
                if(automatic&&(!proc.HasExited||!result.Complete||proc.ExitCode!=0)){Say(L("Incomplete/crashed test: partial report saved. HUB will not be force-closed.","Test incompleto/crash: report parziale salvato. Nessuna chiusura forzata dell'HUB."));break;}
                if(automatic)(mode.StartsWith("ui-",StringComparison.Ordinal)?uiDurations:startupDurations).Add(deadline.Elapsed.TotalSeconds);
                completed++;UpdateProgress(Math.Max(displayedPercent,Math.Min(98,98*completed/modes.Length)),stage,L("Phase complete","Fase completata"));
                if(cancelRun)break;
                if(automatic)await Task.Delay(750);
            }
            UpdateProgress(displayedPercent,L("Exporting report…","Esportazione report…"),L("Creating ZIP","Creazione ZIP"));
            SaveInventory(data,exe,"after");
            interrupted=(automatic&&cancelRun)||completed<modes.Length;
            if(automatic&&!interrupted&&!HubRunning())OptimizeGraphics(data,results);
            Export(data,root,results,automatic);
        }catch(Exception ex){
            Say(L("Diagnostic error: ","Errore diagnostico: ")+ex.GetType().Name);
            try{if(Directory.Exists(data))Export(data,root,results,automatic);}catch{Say(L("ZIP export failed.","Esportazione ZIP fallita."));}
        }finally{TopMost=false;stopFile=markerFile=null;running=false;stop.Enabled=mark.Enabled=false;auto.Enabled=manual.Enabled=browse.Enabled=path.Enabled=language.Enabled=true;ShowCompletion(results,expected,automatic,interrupted,session.Elapsed.TotalSeconds);}
    }
    private void Export(string data,string root,List<Result> results,bool automatic){
        SaveSummary(data,results,automatic);
        // Only generated report data; no personal folders, memory dumps or arbitrary logs.
        zipPath=Path.Combine(root,"DJ_RUSSO_HUB_Performance_Report.zip");
        if(File.Exists(zipPath))File.Delete(zipPath);
        using(var archive=ZipFile.Open(zipPath,ZipArchiveMode.Create)){
            foreach(var file in Directory.EnumerateFiles(data).Where(p=>p.EndsWith(".tsv",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))){
                using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
                using var target=archive.CreateEntry(Path.GetFileName(file),CompressionLevel.Optimal).Open();stream.CopyTo(target);
            }
        }
        Say(L("ZIP report ready: ","Report ZIP pronto: ")+zipPath);open.Enabled=copy.Enabled=true;
    }
    private void SaveInventory(string folder,string exe,string phase){
        // Read-only inventory of known HUB components, not user VST collections or paths.
        var sb=new StringBuilder("HUB component inventory ("+phase+")\r\n");
        try{
            sb.AppendLine("HUB file version: "+FileVersionInfo.GetVersionInfo(exe).FileVersion);
            var app=Path.GetDirectoryName(Path.GetFullPath(exe))!;
            foreach(var name in new[]{"plugins.json","effect-packages.json","plugin-updates.json","DJRussoHubPerformanceAnalyzer.exe"})
                sb.AppendLine(name+": "+(File.Exists(Path.Combine(app,name))?"present":"missing"));
            var vst=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),"VST3");
            foreach(var id in new[]{"FX SHELL","SIDECHAIN X","REVERSE FX","STUTTER FX","VOCAL FX","REVERB X","DELAY X","COMPRESSOR X","EQ X","DRIVE X","STEREO X","AUTO MASTER X","TRANSIENT X","PITCH X","SYNTH X"}){
                string name="DJ RUSSO "+id+".vst3";
                string candidate=Path.Combine(vst,name);
                sb.AppendLine(id+" | installed name: "+(File.Exists(candidate)||Directory.Exists(candidate)?"present":"not found")+" | bundled name: "+(File.Exists(Path.Combine(app,"Payload",name))?"present":"not found"));
            }
            sb.AppendLine("METER X installed name: "+(File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","FXHub","MeterX","DJ RUSSO METER X.exe"))?"present":"not found"));
            sb.AppendLine("Presence is not a binary integrity or DAW compatibility test.");
            using var cpu=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            sb.AppendLine("CPU model: "+(cpu?.GetValue("ProcessorNameString") as string??"unavailable"));
            using var adapters=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if(adapters!=null)foreach(string key in adapters.GetSubKeyNames().Where(x=>x.Length==4&&x.All(char.IsDigit))){
                using var adapter=adapters.OpenSubKey(key);
                if(adapter?.GetValue("DriverDesc") is string desc)sb.AppendLine("Display adapter: "+desc+" | driver: "+(adapter.GetValue("DriverVersion") as string??"unknown"));
            }
        }catch(Exception ex){sb.AppendLine("Inventory incomplete: "+ex.GetType().Name);}
        File.WriteAllText(Path.Combine(folder,"INVENTORY_"+phase+".txt"),sb.ToString(),Encoding.UTF8);
    }
    private void AppendExtendedSummary(StringBuilder sb,Result r,string folder)
    {
        foreach(var begin in r.Rows.Where(x=>x.Kind=="event"&&(x.Name.StartsWith("ui.")||x.Name.StartsWith("operation."))&&x.Name.EndsWith(".begin")))
        {
            var prefix=begin.Name[..^6];var end=r.Rows.FirstOrDefault(x=>x.Name==prefix+".end"&&x.Time>=begin.Time);
            if(end==null)continue;
            var frames=r.Rows.Where(x=>x.Kind=="frame"&&x.Time-x.Value>=begin.Time&&x.Time<=end.Time).Select(x=>x.Value).ToArray();
            var dispatch=r.Rows.Where(x=>x.Kind=="dispatch"&&x.Time>=begin.Time&&x.Time<=end.Time).Select(x=>x.Value).ToArray();
            var p95=Percentile(frames,.95);var worst=frames.Length==0?double.NaN:frames.Max();
            string severity=frames.Length==0?"n/a":worst>=100?L("HIGH","ALTA"):p95>=33.3?L("MEDIUM","MEDIA"):L("LOW","BASSA");
            sb.AppendLine($"  {prefix} | {N(end.Time-begin.Time)} ms | p95 {N(p95)} ms | max {N(worst)} ms | dispatcher p95 {N(Percentile(dispatch,.95))} ms | n={frames.Length} | {severity}");
        }
        foreach(string metric in new[]{"memory.private.mb","memory.managed.mb","process.handles"})
        {
            var values=r.Rows.Where(x=>x.Name==metric).OrderBy(x=>x.Time).ToArray();
            if(values.Length>=3)sb.AppendLine($"  {metric} first/last/change: {N(values[0].Value)} / {N(values[^1].Value)} / {N(values[^1].Value-values[0].Value)} (trend, not proof of leak)");
        }
        var gpu=Read(Path.Combine(folder,r.Mode+".gpu.tsv"));
        foreach(var group in gpu.Where(x=>x.Kind=="metric").GroupBy(x=>x.Name))
            sb.AppendLine($"  {group.Key}: avg={N(group.Average(x=>x.Value))} max={N(group.Max(x=>x.Value))} samples={group.Count()}");
        if(!gpu.Any(x=>x.Kind=="metric"))sb.AppendLine(L("  GPU process counters unavailable on this system.","  Contatori GPU del processo non disponibili su questo sistema."));
        foreach(var evt in gpu.Where(x=>x.Kind=="event").Select(x=>x.Name).Distinct())sb.AppendLine("  GPU: "+evt);
        var stalls=r.Rows.Where(x=>x.Kind=="dispatch"&&x.Value>=100).ToArray();
        if(stalls.Length>0)sb.AppendLine($"  UI queue stalls >=100 ms: {stalls.Length}, worst {N(stalls.Max(x=>x.Value))} ms");
    }
    private void SaveSummary(string folder,List<Result> results,bool automatic){
        var sb=new StringBuilder("DJ RUSSO HUB Performance Analyzer • v0.8.49\r\n");
        sb.AppendLine(L("Local technical data; WPF callback intervals are not GPU present times. Scopes measure CPU-side elapsed time. Instrumentation has overhead.","Dati tecnici locali; gli intervalli WPF non misurano la presentazione GPU. Le scope misurano tempi lato CPU. La diagnostica introduce carico."));
        sb.AppendLine(L("Automatic: Ultra 100/20/80; Eco as control. First five seconds after ContentRendered, plus a separate first 1.3-second window; two baselines.","Automatico: Ultra 100/20/80; Eco come controllo. Primi cinque secondi dopo ContentRendered e finestra separata di 1,3 secondi; due baseline."));
        sb.AppendLine("OS: "+Environment.OSVersion.Version+" | logical CPU: "+Environment.ProcessorCount+" | x64 OS: "+Environment.Is64BitOperatingSystem);
        foreach(var r in results){
            sb.AppendLine($"\r\n{r.Mode} | complete: {r.Complete} | exit: {r.ExitCode?.ToString()??"running/unknown"} | first render {N(r.First)} ms | frame p95 {N(r.P95)} ms | >33.3ms {N(r.Slow)}% | dispatcher p95 {N(r.Queue95)} ms | frames {r.Frames}");
            var early=r.Rows.Where(x=>x.Kind=="frame"&&x.Time-x.Value>=r.First&&x.Time<=r.First+1300).Select(x=>x.Value).ToArray();
            if(early.Length>0)sb.AppendLine($"  first 1.3 s: n={early.Length} >33.3ms={N(100d*early.Count(x=>x>33.3)/early.Length)}% p95={N(Percentile(early,.95))}ms");
            foreach(var g in r.Rows.Where(x=>x.Kind=="scope").GroupBy(x=>x.Name).OrderByDescending(g=>g.Sum(x=>x.Value)))sb.AppendLine($"  {g.Key}: n={g.Count()} total={N(g.Sum(x=>x.Value))} ms p95={N(Percentile(g.Select(x=>x.Value),.95))} ms max={N(g.Max(x=>x.Value))} ms");
            foreach(var g in r.Rows.Where(x=>x.Kind=="metric").GroupBy(x=>x.Name))sb.AppendLine($"  {g.Key}: avg={N(g.Average(x=>x.Value))} max={N(g.Max(x=>x.Value))}");
            AppendExtendedSummary(sb,r,folder);
            foreach(var m in r.Rows.Where(x=>x.Name=="user.issue.marker"))sb.AppendLine($"  USER ISSUE #{m.Value:F0} at {N(m.Time)} ms");
            sb.AppendLine(L("Errors (type and HResult only):","Errori (solo tipo e HResult):"));
            foreach(var err in r.Rows.Where(x=>x.Kind=="error").Take(100))sb.AppendLine($"  t={N(err.Time)} ms {err.Name} 0x{unchecked((uint)(int)err.Value):X8}");
            sb.AppendLine(L("Worst frame intervals and nearby activity (correlation, not causation):","Peggiori intervalli e attività vicine (correlazione, non causalità):"));
            foreach(var frame in r.Rows.Where(x=>x.Kind=="frame").OrderByDescending(x=>x.Value).Take(12)){
                var nearby=r.Rows.Where(x=>(x.Kind=="scope"||x.Kind=="event")&&x.Time>=frame.Time-frame.Value-20&&x.Time<=frame.Time+20).Select(x=>x.Name).Distinct().Take(8);
                sb.AppendLine($"  t={N(frame.Time)} ms duration={N(frame.Value)} ms: {string.Join(", ",nearby)}");
            }
        }
        var baseline=results.Where(r=>(r.Mode=="full"||r.Mode=="full-repeat")&&r.Complete&&r.Frames>=30&&r.ExitCode==0).ToArray();
        if(automatic&&baseline.Length==2){
            double slow=baseline.Average(x=>x.Slow),p95=baseline.Average(x=>x.P95);
            sb.AppendLine("\r\n"+L("A/B CANDIDATES (not proven causes):","INDIZI A/B (non cause certe):"));
            sb.AppendLine($"Baseline variation: {N(Math.Abs(baseline[0].Slow-baseline[1].Slow))} pp | p95 delta {N(Math.Abs(baseline[0].P95-baseline[1].P95))} ms");
            foreach(var r in results.Where(x=>x.Mode.StartsWith("no-")&&x.Complete&&x.Frames>=30&&x.ExitCode==0).OrderByDescending(x=>slow-x.Slow))sb.AppendLine($"{r.Mode}: {N(slow-r.Slow)} pp | {N(p95-r.P95)} ms p95 improvement");
        }else if(automatic)sb.AppendLine(L("Incomplete comparison: no reliable ranking.","Confronto incompleto: classifica non affidabile."));
        var uiBase=results.Where(r=>(r.Mode=="ui-ultra"||r.Mode=="ui-ultra-repeat")&&r.Complete&&r.ExitCode==0&&r.Rows.Any(x=>x.Name=="ui.complete")&&r.Frames>=30).ToArray();
        if(uiBase.Length==2){
            sb.AppendLine("\r\n"+L("UI A/B CANDIDATES (not proven causes):","INDIZI A/B INTERFACCIA (non cause certe):"));
            var p95=uiBase.Average(x=>x.P95);var slow=uiBase.Average(x=>x.Slow);
            sb.AppendLine($"Ultra baseline variation: {N(Math.Abs(uiBase[0].P95-uiBase[1].P95))} ms / {N(Math.Abs(uiBase[0].Slow-uiBase[1].Slow))} pp");
            foreach(var r in results.Where(x=>x.Mode.StartsWith("ui-")&&!x.Mode.StartsWith("ui-install-")&&!x.Mode.StartsWith("ui-mouse-")&&x.Mode!="ui-ultra"&&x.Mode!="ui-ultra-repeat"&&x.Complete&&x.ExitCode==0&&x.Rows.Any(y=>y.Name=="ui.complete")&&x.Frames>=30).OrderByDescending(x=>slow-x.Slow))
                sb.AppendLine($"{r.Mode}: {N(slow-r.Slow)} pp | {N(p95-r.P95)} ms p95 improvement");
        }
        sb.AppendLine("\r\n"+L("Mouse simulation uses local hit-tests and hover rendering; actual hardware pointer input is recorded only in manual mode. I/O counters measure process transfers, not physical disk utilization.","La simulazione del mouse usa hit-test locali e rendering hover; l’input reale viene registrato solo in modalità manuale. I contatori I/O misurano i trasferimenti del processo, non l’utilizzo fisico del disco."));
        foreach(var r in results.Where(x=>x.Mode.StartsWith("ui-install-"))){var bytes=r.Rows.Where(x=>x.Name=="install.sim.bytes").Sum(x=>x.Value);var success=r.Rows.Where(x=>x.Name=="install.sim.success").Select(x=>x.Value).DefaultIfEmpty(double.NaN).Last();sb.AppendLine($"{r.Mode}: simulated bytes={N(bytes)}, success={N(success)}");}
        sb.AppendLine("\r\n"+L("DEDICATED MOUSE STRESS / MANUAL INPUT","STRESS MOUSE DEDICATO / INPUT MANUALE"));
        sb.AppendLine(L("Requested rates are targets, not measured hardware polling. Native message age and next WPF callback latency do not measure screen presentation.","Le frequenze richieste sono obiettivi, non polling hardware misurato. L'età dei messaggi nativi e la latenza fino al callback WPF non misurano la presentazione sul display."));
        foreach(var r in results.Where(x=>x.Mode.StartsWith("ui-mouse-")||x.Mode=="manual")){
            sb.AppendLine(r.Mode);
            foreach(var group in r.Rows.Where(x=>x.Kind=="input"||x.Name=="input.queue.fast"||x.Name=="mouse.real.route"||x.Name=="mouse.synthetic.interval.ms"||x.Name=="mouse.events.per.render").GroupBy(x=>x.Name)){
                var values=group.Select(x=>x.Value).ToArray();
                sb.AppendLine($"  {group.Key}: n={values.Length} p50={N(Percentile(values,.5))} p95={N(Percentile(values,.95))} p99={N(Percentile(values,.99))} max={N(values.Max())}");
            }
            foreach(var begin in r.Rows.Where(x=>x.Kind=="event"&&x.Name.StartsWith("ui.mouse.stress.")&&x.Name.EndsWith(".begin"))){
                var end=r.Rows.FirstOrDefault(x=>x.Name==begin.Name[..^6]+".end"&&x.Time>=begin.Time);
                if(end==null)continue;
                var slice=r.Rows.Where(x=>x.Time>=begin.Time&&x.Time<=end.Time).ToArray();
                var frames=slice.Where(x=>x.Kind=="frame").Select(x=>x.Value).ToArray();
                var updates=slice.Where(x=>x.Name=="mouse.synthetic.updates").Sum(x=>x.Value);
                var rate=updates/Math.Max(.001,(end.Time-begin.Time)/1000d);
                sb.AppendLine($"  {begin.Name[..^6]}: actual Hz={N(rate)}, p99 frame ms={N(Percentile(frames,.99))}, >33.3ms={N(frames.Length==0?double.NaN:100d*frames.Count(x=>x>33.3)/frames.Length)}%, >50ms={frames.Count(x=>x>50)}, >100ms={frames.Count(x=>x>100)}");
                foreach(var group in slice.Where(x=>x.Kind=="scope"||x.Kind=="input"||x.Kind=="dispatch").GroupBy(x=>x.Name).OrderByDescending(x=>x.Sum(y=>y.Value)).Take(15))
                    sb.AppendLine($"    {group.Key}: n={group.Count()} p95={N(Percentile(group.Select(x=>x.Value),.95))} max={N(group.Max(x=>x.Value))}");
            }
        }
        sb.AppendLine("\r\n"+L("DWM: global desktop compositor timing, not per-HUB presentation. Raw samples are included when the API is available.","DWM: tempi del compositore desktop globale, non presentazione per singolo HUB. Campioni inclusi se l’API è disponibile."));
        foreach(var r in results){
            var dwm=Read(Path.Combine(folder,r.Mode+".dwm.tsv"));
            foreach(var group in dwm.Where(x=>x.Kind=="metric").GroupBy(x=>x.Name))
                sb.AppendLine($"  {r.Mode} {group.Key}: avg={N(group.Average(x=>x.Value))} max={N(group.Max(x=>x.Value))}");
            if(dwm.Any(x=>x.Name=="dwm.unavailable"))sb.AppendLine("  "+r.Mode+": DWM unavailable");
        }
        sb.AppendLine("\r\n"+L("Input comparison: real mouse and synthetic sweeps use the same callback latency metric. Do not equate synthetic target Hz with device polling.","Confronto input: mouse reale e simulazione usano la stessa misura di latenza fino al callback. Le frequenze obiettivo non equivalgono al polling del dispositivo."));
        foreach(var r in results.Where(x=>x.Mode=="manual"||x.Mode.StartsWith("ui-mouse-"))){var samples=r.Rows.Where(x=>x.Name=="mouse.to.render.callback").Select(x=>x.Value).ToArray();sb.AppendLine($"  {r.Mode}: samples={samples.Length}, p95={N(Percentile(samples,.95))}ms, p99={N(Percentile(samples,.99))}ms, >50ms={samples.Count(x=>x>50)}, >100ms={samples.Count(x=>x>100)}");}
        File.WriteAllText(Path.Combine(folder,"REPORT.txt"),sb.ToString(),Encoding.UTF8);
    }
}
