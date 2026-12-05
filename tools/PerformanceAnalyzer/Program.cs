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
internal sealed class Analyzer:Form
{
    private readonly TextBox path=new(){Dock=DockStyle.Fill};
    private readonly TextBox log=new(){Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Font=new Font("Consolas",10)};
    private readonly Button auto=new(){AutoSize=true},manual=new(){AutoSize=true},browse=new(){AutoSize=true},open=new(){AutoSize=true,Enabled=false},stop=new(){AutoSize=true,Enabled=false},copy=new(){AutoSize=true,Enabled=false},mark=new(){AutoSize=true,Enabled=false};
    private readonly ComboBox language=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=125};
    private readonly Label heading=new(){AutoSize=true,Font=new Font("Segoe UI",15,FontStyle.Bold)},intro=new(){AutoSize=true,MaximumSize=new Size(780,0)};
    private bool it,running;private int waitPid;
    private string? output,zipPath,stopFile,markerFile;
    private int markerCount;
    private string L(string en,string italian)=>it?italian:en;
    private readonly Color bg=Color.FromArgb(13,16,30),panel=Color.FromArgb(26,31,53),fg=Color.FromArgb(237,241,255),accent=Color.FromArgb(163,106,255),cyan=Color.FromArgb(125,239,255);
    public Analyzer(string[] args){
        for(int i=0;i+1<args.Length;i+=2){
            switch(args[i]){case "--hub":path.Text=args[i+1];break;case "--lang":it=args[i+1]=="it";break;case "--wait-pid":int.TryParse(args[i+1],out waitPid);break;}
        }
        Text="DJ RUSSO HUB • Performance Analyzer";Width=870;Height=625;MinimumSize=new Size(650,470);StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",10);BackColor=bg;ForeColor=fg;
        var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(18)};
        for(int i=0;i<4;i++)grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var top=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true};heading.ForeColor=cyan;top.Controls.Add(heading);language.Items.AddRange(new object[]{"English","Italiano"});language.SelectedIndex=it?1:0;top.Controls.Add(language);grid.Controls.Add(top);
        intro.Margin=new Padding(0,6,0,14);grid.Controls.Add(intro);
        var picker=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=2};picker.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));picker.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));picker.Controls.Add(path);picker.Controls.Add(browse);grid.Controls.Add(picker);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true,Padding=new Padding(0,8,0,8)};buttons.Controls.AddRange(new Control[]{auto,manual,mark,stop,open,copy});grid.Controls.Add(buttons);grid.Controls.Add(log);Controls.Add(grid);
        foreach(var b in new[]{auto,manual,browse,open,stop,copy,mark}){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=accent;b.BackColor=panel;b.ForeColor=fg;b.Padding=new Padding(8,5,8,5);b.Margin=new Padding(0,0,8,6);}
        foreach(var c in new Control[]{path,log,language}){c.BackColor=panel;c.ForeColor=fg;}
        if(string.IsNullOrEmpty(path.Text)){
            var local=Path.Combine(AppContext.BaseDirectory,"DJRussoFXHub.exe");
            var installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DJ RUSSO FX HUB","DJRussoFXHub.exe");
            if(File.Exists(local))path.Text=local;else if(File.Exists(installed))path.Text=installed;
        }
        language.SelectedIndexChanged+=(_,_)=>{it=language.SelectedIndex==1;Labels();};
        Labels();
        browse.Click+=(_,_)=>{using var d=new OpenFileDialog{Filter="DJ RUSSO FX HUB|DJRussoFXHub.exe",CheckFileExists=true};if(d.ShowDialog(this)==DialogResult.OK)path.Text=d.FileName;};
        auto.Click+=async (_,_)=>await Run(true);manual.Click+=async (_,_)=>await Run(false);
        stop.Click+=(_,_)=>{if(stopFile!=null)try{File.WriteAllText(stopFile,"stop");stop.Enabled=false;Say(L("Finishing recording…","Termine registrazione…"));}catch(Exception){Say(L("Unable to signal stop; recording ends automatically.","Impossibile fermare; la registrazione termina automaticamente."));}};
        mark.Click+=(_,_)=>{if(markerFile!=null)try{File.WriteAllText(markerFile,(++markerCount).ToString(CultureInfo.InvariantCulture));Say(L("Issue marked: ","Problema segnato: ")+markerCount);}catch{Say(L("Unable to mark issue.","Impossibile segnare il problema."));}};
        open.Click+=(_,_)=>{if(output!=null)Process.Start(new ProcessStartInfo(output){UseShellExecute=true});};
        copy.Click+=(_,_)=>{if(zipPath!=null)try{var files=new System.Collections.Specialized.StringCollection();files.Add(zipPath);Clipboard.SetFileDropList(files);Say(L("ZIP copied to clipboard.","ZIP copiato negli appunti."));}catch{Say(L("Clipboard unavailable.","Appunti non disponibili."));}};
        FormClosing+=(_,e)=>{if(running){e.Cancel=true;Say(L("Finish the recording before closing.","Termina la registrazione prima di chiudere."));}};
        Say(L("Automatic: do not interact with the HUB. The test isolates startup effects.","Automatico: non interagire con l'HUB. Il test isola gli effetti di avvio."));
        Say(L("Manual: reproduce a performance issue or bug, then stop and export; maximum 180 seconds.","Manuale: riproduci un rallentamento o bug, poi termina ed esporta; massimo 180 secondi."));
    }
    private void Labels(){
        heading.Text="PERFORMANCE ANALYZER";
        intro.Text=L("Local-only diagnostic recording. No automatic uploads. Close HUB before testing; automatic mode restarts it several times. Review the ZIP before sharing.","Registrazione diagnostica solo locale. Nessun invio automatico. Chiudi l'HUB prima del test; la modalità automatica lo riavvia più volte. Controlla lo ZIP prima di condividerlo.");
        auto.Text=L("Automatic startup test","Test automatico avvio");manual.Text=L("Record issue / bug","Registra problema / bug");stop.Text=L("Stop & export","Termina ed esporta");mark.Text=L("Mark issue","Segna problema");browse.Text=L("Browse…","Sfoglia…");open.Text=L("Open report folder","Apri cartella report");copy.Text=L("Copy ZIP","Copia ZIP");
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
        var end=mode=="manual"?double.PositiveInfinity:first+5000;var start=mode=="manual"?0:first;
        var frames=rows.Where(x=>x.Kind=="frame"&&x.Time-x.Value>=start&&x.Time<=end).Select(x=>x.Value).ToArray();
        var queue=rows.Where(x=>x.Kind=="dispatch"&&x.Time>=start&&x.Time<=end).Select(x=>x.Value);
        return new(mode,rows,rows.Any(x=>x.Name=="trace.end"),Percentile(frames,.95),frames.Length==0?double.NaN:100d*frames.Count(x=>x>33.3)/frames.Length,Percentile(queue,.95),frames.Length,first,exitCode);
    }
    private static string N(double n)=>double.IsFinite(n)?n.ToString("F1",CultureInfo.InvariantCulture):"n/a";
    private static bool HubRunning(){var ps=Process.GetProcessesByName("DJRussoFXHub");try{return ps.Length>0;}finally{foreach(var p in ps)p.Dispose();}}
    private async Task Run(bool automatic){
        if(running)return;
        var exe=path.Text.Trim();if(!File.Exists(exe)){Say(L("Select DJRussoFXHub.exe from this build.","Seleziona DJRussoFXHub.exe di questa versione."));return;}
        running=true;auto.Enabled=manual.Enabled=browse.Enabled=path.Enabled=language.Enabled=false;open.Enabled=copy.Enabled=false;
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","PerformanceReports",DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
        var data=Path.Combine(root,"data");var results=new List<Result>();output=null;zipPath=null;
        try{
            if(waitPid>0){try{using var prior=Process.GetProcessById(waitPid);await Task.WhenAny(prior.WaitForExitAsync(),Task.Delay(5000));}catch(ArgumentException){}waitPid=0;}
            if(HubRunning()){Say(L("Close HUB completely, including its tray icon, and retry.","Chiudi completamente l'HUB, anche dall'area di notifica, e riprova."));return;}
            Directory.CreateDirectory(data);output=root;
            SaveInventory(data,exe,"before");
            string[] modes=automatic?new[]{"full","no-wave","no-bounce","no-particles","no-fade","no-seasonal","eco","full-repeat"}:new[]{"manual"};
            foreach(string mode in modes){
                if(HubRunning()){Say(L("HUB still running; comparison stopped safely.","HUB ancora aperto: confronto interrotto per sicurezza."));break;}
                Say(L("Launching: ","Avvio: ")+mode);
                string file=Path.Combine(data,mode+".tsv");
                var psi=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Path.GetFullPath(exe))!};
                psi.Environment["DJR_HUB_TRACE_FILE"]=file;psi.Environment["DJR_HUB_TRACE_MODE"]=mode;
                using var proc=Process.Start(psi)??throw new InvalidOperationException("HUB launch failed.");
                var deadline=Stopwatch.StartNew();
                if(!automatic){stopFile=file+".stop";markerFile=file+".mark";markerCount=0;stop.Enabled=mark.Enabled=true;}
                while(!proc.HasExited&&!File.Exists(file+".done")&&deadline.Elapsed.TotalSeconds<(automatic?45:185))await Task.Delay(200);
                stop.Enabled=mark.Enabled=false;stopFile=markerFile=null;
                if(automatic&&!proc.HasExited)await Task.WhenAny(proc.WaitForExitAsync(),Task.Delay(3000));
                var rows=Read(file);var result=Analyze(mode,rows,proc.HasExited?proc.ExitCode:null);results.Add(result);
                Say($"{mode}: p95 {N(result.P95)} ms | >33 ms {N(result.Slow)}% | UI p95 {N(result.Queue95)} ms | {L("errors","errori")} {rows.Count(x=>x.Kind=="error")}");
                if(rows.Count==0){Say(L("No telemetry. Verify that the matching HUB build is installed.","Telemetria assente: verifica la versione HUB installata."));break;}
                if(automatic&&(!proc.HasExited||!result.Complete||proc.ExitCode!=0)){Say(L("Incomplete/crashed test: partial report saved. HUB will not be force-closed.","Test incompleto/crash: report parziale salvato. Nessuna chiusura forzata dell'HUB."));break;}
                if(automatic)await Task.Delay(750);
            }
            SaveInventory(data,exe,"after");
            Export(data,root,results,automatic);
        }catch(Exception ex){
            Say(L("Diagnostic error: ","Errore diagnostico: ")+ex.GetType().Name);
            try{if(Directory.Exists(data))Export(data,root,results,automatic);}catch{Say(L("ZIP export failed.","Esportazione ZIP fallita."));}
        }finally{stopFile=markerFile=null;running=false;stop.Enabled=mark.Enabled=false;auto.Enabled=manual.Enabled=browse.Enabled=path.Enabled=language.Enabled=true;}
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
    private void SaveSummary(string folder,List<Result> results,bool automatic){
        var sb=new StringBuilder("DJ RUSSO HUB Performance Analyzer • TEST 22\r\n");
        sb.AppendLine(L("Local technical data; WPF callback intervals are not GPU present times. Scopes measure CPU-side elapsed time. Instrumentation has overhead.","Dati tecnici locali; gli intervalli WPF non misurano la presentazione GPU. Le scope misurano tempi lato CPU. La diagnostica introduce carico."));
        sb.AppendLine(L("Automatic: Ultra 100/20/80; Eco as control. First five seconds after ContentRendered, plus a separate first 1.3-second window; two baselines.","Automatico: Ultra 100/20/80; Eco come controllo. Primi cinque secondi dopo ContentRendered e finestra separata di 1,3 secondi; due baseline."));
        sb.AppendLine("OS: "+Environment.OSVersion.Version+" | logical CPU: "+Environment.ProcessorCount+" | x64 OS: "+Environment.Is64BitOperatingSystem);
        foreach(var r in results){
            sb.AppendLine($"\r\n{r.Mode} | complete: {r.Complete} | exit: {r.ExitCode?.ToString()??"running/unknown"} | first render {N(r.First)} ms | frame p95 {N(r.P95)} ms | >33.3ms {N(r.Slow)}% | dispatcher p95 {N(r.Queue95)} ms | frames {r.Frames}");
            var early=r.Rows.Where(x=>x.Kind=="frame"&&x.Time-x.Value>=r.First&&x.Time<=r.First+1300).Select(x=>x.Value).ToArray();
            if(early.Length>0)sb.AppendLine($"  first 1.3 s: n={early.Length} >33.3ms={N(100d*early.Count(x=>x>33.3)/early.Length)}% p95={N(Percentile(early,.95))}ms");
            foreach(var g in r.Rows.Where(x=>x.Kind=="scope").GroupBy(x=>x.Name).OrderByDescending(g=>g.Sum(x=>x.Value)))sb.AppendLine($"  {g.Key}: n={g.Count()} total={N(g.Sum(x=>x.Value))} ms p95={N(Percentile(g.Select(x=>x.Value),.95))} ms max={N(g.Max(x=>x.Value))} ms");
            foreach(var g in r.Rows.Where(x=>x.Kind=="metric").GroupBy(x=>x.Name))sb.AppendLine($"  {g.Key}: avg={N(g.Average(x=>x.Value))} max={N(g.Max(x=>x.Value))}");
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
        File.WriteAllText(Path.Combine(folder,"REPORT.txt"),sb.ToString(),Encoding.UTF8);
    }
}
