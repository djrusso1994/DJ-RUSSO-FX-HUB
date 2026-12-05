using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Windows.Forms;

internal static class Program
{
    [STAThread] static void Main(){ApplicationConfiguration.Initialize();Application.Run(new Analyzer());}
}
internal sealed class Analyzer:Form
{
    private readonly TextBox path=new(){Dock=DockStyle.Fill};
    private readonly TextBox log=new(){Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Font=new System.Drawing.Font("Consolas",10)};
    private readonly Button auto=new(){Text="Diagnosi automatica avvio",AutoSize=true};
    private readonly Button manual=new(){Text="Registra utilizzo normale (65 s)",AutoSize=true};
    private readonly Button browse=new(){Text="Sfoglia...",AutoSize=true};
    private readonly Button open=new(){Text="Apri cartella report",AutoSize=true,Enabled=false};
    private string? output;
    private bool running;
    public Analyzer(){
        Text="DJ RUSSO HUB Performance Analyzer • TEST 21";Width=850;Height=600;MinimumSize=new System.Drawing.Size(620,430);StartPosition=FormStartPosition.CenterScreen;
        var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(16)};
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        grid.Controls.Add(new Label{Text="Chiudi l'HUB prima di iniziare. Usa la build TEST 21. Nessun caricamento online.",AutoSize=true,Margin=new Padding(0,0,0,12)});
        var picker=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=2};picker.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));picker.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));picker.Controls.Add(path);picker.Controls.Add(browse);grid.Controls.Add(picker);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,WrapContents=true};buttons.Controls.AddRange(new Control[]{auto,manual,open});grid.Controls.Add(buttons);grid.Controls.Add(log);Controls.Add(grid);
        var installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DJ RUSSO FX HUB","DJRussoFXHub.exe");
        if(File.Exists(installed))path.Text=installed;
        browse.Click+=(_,_)=>{using var d=new OpenFileDialog{Filter="DJ RUSSO FX HUB|DJRussoFXHub.exe",CheckFileExists=true};if(d.ShowDialog(this)==DialogResult.OK)path.Text=d.FileName;};
        auto.Click+=async (_,_)=>await Run(true);manual.Click+=async (_,_)=>await Run(false);
        open.Click+=(_,_)=>{if(output!=null)Process.Start(new ProcessStartInfo(output){UseShellExecute=true});};
        FormClosing+=(_,e)=>{if(running){e.Cancel=true;Say("Registrazione in corso; la chiusura è disabilitata fino al salvataggio.");}};
        Say("Automatico: avvii ripetuti, confronto degli effetti senza modificare le preferenze grafiche.");
        Say("Manuale: usa normalmente l'HUB; prova impostazioni, popup, scorrimento e hover. Il tool esporta i dati dopo 65 secondi.");
    }
    private void Say(string s)=>log.AppendText(s+Environment.NewLine);
    private sealed record Row(double Time,string Kind,string Name,double Value);
    private sealed record Result(string Mode,List<Row> Rows,bool Complete,double P95,double Slow,double Queue95,int Frames,double First);
    private static double Percentile(IEnumerable<double> source,double q){
        var a=source.OrderBy(x=>x).ToArray();return a.Length==0?double.NaN:a[(int)Math.Clamp(Math.Ceiling(q*a.Length)-1,0,a.Length-1)];
    }
    private static List<Row> Read(string file){
        var rows=new List<Row>();
        if(!File.Exists(file))return rows;
        using var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
        using var reader=new StreamReader(fs);reader.ReadLine();string? line;
        while((line=reader.ReadLine())!=null){
            var p=line.Split('\t');
            if(p.Length==4&&double.TryParse(p[0],NumberStyles.Float,CultureInfo.InvariantCulture,out var t)&&double.TryParse(p[3],NumberStyles.Float,CultureInfo.InvariantCulture,out var v))rows.Add(new(t,p[1],p[2],v));
        }
        return rows;
    }
    private static Result Analyze(string mode,List<Row> rows){
        var first=rows.FirstOrDefault(x=>x.Name=="window.content-rendered")?.Time??double.NaN;
        var end=mode=="manual"?double.PositiveInfinity:first+5000;
        var start=mode=="manual"?0:first;
        var frames=rows.Where(x=>x.Kind=="frame"&&x.Time>=start&&x.Time<=end).Select(x=>x.Value).ToArray();
        var queue=rows.Where(x=>x.Kind=="dispatch"&&x.Time>=start&&x.Time<=end).Select(x=>x.Value);
        return new(mode,rows,rows.Any(x=>x.Name=="trace.end"),Percentile(frames,.95),frames.Length==0?double.NaN:100d*frames.Count(x=>x>33.3)/frames.Length,Percentile(queue,.95),frames.Length,first);
    }
    private static string N(double n)=>double.IsFinite(n)?n.ToString("F1",CultureInfo.InvariantCulture):"n/d";
    private async Task Run(bool automatic){
        if(running)return;
        var exe=path.Text.Trim();
        if(!File.Exists(exe)){Say("Seleziona DJRussoFXHub.exe della TEST 21.");return;}
        if(Process.GetProcessesByName("DJRussoFXHub").Length>0){Say("Chiudi completamente l'HUB, anche dall'area di notifica, e riprova.");return;}
        running=true;auto.Enabled=manual.Enabled=browse.Enabled=path.Enabled=false;open.Enabled=false;
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","PerformanceReports",DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
        var data=Path.Combine(root,"data");Directory.CreateDirectory(data);output=root;
        var results=new List<Result>();
        try{
            string[] modes=automatic?new[]{"full","no-wave","no-bounce","no-particles","no-fade","no-seasonal","eco","full-repeat"}:new[]{"manual"};
            foreach(string mode in modes){
                if(Process.GetProcessesByName("DJRussoFXHub").Length>0){Say("HUB ancora aperto: confronto interrotto per sicurezza.");break;}
                Say("Avvio: "+mode);
                string file=Path.Combine(data,mode+".tsv");
                var psi=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Path.GetFullPath(exe))!};
                psi.Environment["DJR_HUB_TRACE_FILE"]=file;psi.Environment["DJR_HUB_TRACE_MODE"]=mode;
                using var proc=Process.Start(psi)??throw new InvalidOperationException("Avvio HUB non riuscito.");
                var deadline=Task.Delay(TimeSpan.FromSeconds(automatic?40:67));
                var finished=await Task.WhenAny(proc.WaitForExitAsync(),deadline);
                var rows=Read(file);
                var result=Analyze(mode,rows);results.Add(result);
                Say($"{mode}: frame p95 {N(result.P95)} ms | oltre 33 ms {N(result.Slow)}% | coda UI p95 {N(result.Queue95)} ms | campioni {result.Frames}");
                if(rows.Count==0){Say("Nessuna telemetria: verifica che sia installata la TEST 21. Il tool non chiude forzatamente l'HUB.");break;}
                if(automatic&&!proc.HasExited){Say("Timeout: HUB ancora aperto. Nessuna terminazione forzata; report parziale.");break;}
                if(automatic)await Task.Delay(750);
            }
            SaveSummary(data,results,automatic);
            string zip=Path.Combine(root,"DJ_RUSSO_HUB_Performance_Report.zip");
            ZipFile.CreateFromDirectory(data,zip,CompressionLevel.Optimal,false);
            Say("Report pronto: "+zip);open.Enabled=true;
        }catch(Exception ex){Say("Errore: "+ex.Message);try{SaveSummary(data,results,automatic);open.Enabled=true;}catch{}}
        finally{running=false;auto.Enabled=manual.Enabled=browse.Enabled=path.Enabled=true;}
    }
    private static void SaveSummary(string folder,List<Result> results,bool automatic){
        var sb=new StringBuilder("DJ RUSSO HUB Performance Analyzer TEST 21\r\n");
        sb.AppendLine("Dati locali. WPF callback intervals are not GPU present times. Scopes measure CPU-side elapsed time, not GPU cost. Instrumentation has overhead.");
        sb.AppendLine("Automatico: Ultra 100/20/80 e wave attiva; Eco come controllo. Stessa finestra di 5 secondi dopo ContentRendered; due baseline per controllare variabilità/cache.");
        sb.AppendLine("OS: "+Environment.OSVersion.Version+" | CPU logiche: "+Environment.ProcessorCount);
        foreach(var r in results){
            sb.AppendLine($"\r\n{r.Mode} | trace completa: {r.Complete} | first render {N(r.First)} ms | frame p95 {N(r.P95)} ms | >33.3ms {N(r.Slow)}% | dispatcher p95 {N(r.Queue95)} ms | frames {r.Frames}");
            foreach(var group in r.Rows.Where(x=>x.Kind=="scope").GroupBy(x=>x.Name).OrderByDescending(g=>g.Sum(x=>x.Value)))
                sb.AppendLine($"  {group.Key}: n={group.Count()} totale={N(group.Sum(x=>x.Value))} ms p95={N(Percentile(group.Select(x=>x.Value),.95))} ms max={N(group.Max(x=>x.Value))} ms");
            foreach(var group in r.Rows.Where(x=>x.Kind=="metric").GroupBy(x=>x.Name))
                sb.AppendLine($"  {group.Key}: media={N(group.Average(x=>x.Value))} max={N(group.Max(x=>x.Value))}");
            sb.AppendLine("  Peggiori frame e attività misurate vicine (correlazione, non causalità):");
            foreach(var frame in r.Rows.Where(x=>x.Kind=="frame").OrderByDescending(x=>x.Value).Take(12)){
                var nearby=r.Rows.Where(x=>(x.Kind=="scope"||x.Kind=="event")&&x.Time>=frame.Time-frame.Value-20&&x.Time<=frame.Time+20).Select(x=>x.Name).Distinct().Take(8);
                sb.AppendLine($"  t={N(frame.Time)} ms durata={N(frame.Value)} ms: {string.Join(", ",nearby)}");
            }
        }
        var baseline=results.Where(r=>(r.Mode=="full"||r.Mode=="full-repeat")&&r.Complete&&r.Frames>=30).ToArray();
        if(automatic&&baseline.Length==2){
            double baseSlow=baseline.Average(x=>x.Slow),baseP95=baseline.Average(x=>x.P95);
            sb.AppendLine("\r\nINDIZI A/B (non diagnosi certa):");
            sb.AppendLine($"Variabilità baseline: {N(Math.Abs(baseline[0].Slow-baseline[1].Slow))} punti percentuali; p95 delta {N(Math.Abs(baseline[0].P95-baseline[1].P95))} ms.");
            foreach(var r in results.Where(x=>x.Mode.StartsWith("no-")&&x.Complete&&x.Frames>=30).OrderByDescending(x=>baseSlow-x.Slow))
                sb.AppendLine($"{r.Mode}: miglioramento {N(baseSlow-r.Slow)} punti percentuali di frame lenti, {N(baseP95-r.P95)} ms p95.");
            sb.AppendLine("Ripetere il confronto se le due baseline differiscono molto. Valori positivi suggeriscono un candidato da isolare; non provano il costo GPU.");
        }else if(automatic)sb.AppendLine("Confronto incompleto: non è possibile classificare con affidabilità i candidati.");
        File.WriteAllText(Path.Combine(folder,"LEGGIMI_REPORT.txt"),sb.ToString(),Encoding.UTF8);
    }
}
