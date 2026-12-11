using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;

internal sealed partial class Analyzer{
    private sealed record GraphicsChoice(string Theme,int Profile,int Glass,int Particles,int Seasonal){
        internal string Mode=>"ui-mouse-opt-"+Theme+"-"+Profile+"-"+Glass+"-"+Particles+"-"+Seasonal;
        internal string Description=>$"{Theme} | {(Profile==2?"Ultra":Profile==1?"Balanced":"Eco")} | Glass {Glass}% | Particles {Particles}% | Seasonal {Seasonal}%";
        internal double Quality=>Profile*1000+Glass+Particles+Seasonal;
    }
    private sealed record GraphicsMeasure(GraphicsChoice Choice,double Latency,double Slow,double Queue,double Rate,double Score);
    private GraphicsChoice optimizerOriginal=new("neon",2,100,20,80);
    private string optimizationMessage="";
    private static string PreferencesFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","FXHub");
    private static string BackupFile=>Path.Combine(PreferencesFolder,"optimizer-backup.json");
    private static readonly string[] GraphicsFiles={"settings.json","graphics-profile.txt","glass-settings.txt","visual-prefs.txt","seasonal-effects.txt","optimizer-particles.txt"};
    private bool OptimizerBackupAvailable=>File.Exists(BackupFile);
    private static int Level(string? text,int fallback,int max=100)=>double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)?(int)Math.Round(Math.Clamp(n,0,max)):fallback;
    private static string? ReadPref(string name){try{return File.ReadAllText(Path.Combine(PreferencesFolder,name));}catch{return null;}}
    private static GraphicsChoice ReadGraphics(){
        string theme="neon";try{theme=JsonNode.Parse(ReadPref("settings.json")??"{}")?["theme"]?.GetValue<string>()??"neon";}catch{}
        if(theme is not ("neon" or "dark" or "light"))theme="neon";
        return new(theme,Level(ReadPref("graphics-profile.txt"),2,2),Level(ReadPref("glass-settings.txt"),100),
            Level(ReadPref("optimizer-particles.txt")??ReadPref("visual-prefs.txt")?.Split('\n').FirstOrDefault(),20),
            Level(ReadPref("seasonal-effects.txt")?.Split('|').ElementAtOrDefault(1),80));
    }
    private static string[] OptimizerModes(GraphicsChoice original){
        var modes=new List<string>();
        foreach(string theme in new[]{"neon","dark","light"})foreach(int profile in new[]{0,1,2})modes.Add(new GraphicsChoice(theme,profile,100,20,80).Mode);
        foreach(var c in new[]{new GraphicsChoice("neon",2,80,15,65),new GraphicsChoice("neon",2,65,10,50),new GraphicsChoice("neon",2,50,10,40)})modes.Add(c.Mode);
        modes.Add(original.Mode+"-baseline");modes.Add("ui-mouse-opt-sliders");return modes.ToArray();
    }
    private string OptimizerPhaseName(string mode){
        if(mode=="ui-mouse-opt-sliders")return L("Theme & slider sweep","Test temi e slider","Comparación de temas y deslizadores","Comparaison des thèmes et curseurs","Design- und Reglervergleich");
        var c=ParseChoice(mode);return c==null?mode:(mode.EndsWith("-baseline",StringComparison.Ordinal)?L("Original graphics · ","Grafica originale · ","Gráficos originales · ","Graphismes d’origine · ","Ursprüngliche Grafik · "):L("Graphics tuning · ","Ottimizzazione grafica · ","Ajuste gráfico · ","Réglage graphique · ","Grafikoptimierung · "))+c.Description;
    }
    private static GraphicsChoice? ParseChoice(string mode){
        var f=mode.Split('-');
        if(f.Length<8||f[3] is not ("neon" or "dark" or "light")||!int.TryParse(f[4],out int p)||!int.TryParse(f[5],out int g)||!int.TryParse(f[6],out int a)||!int.TryParse(f[7],out int s)||p<0||p>2||g<0||g>100||a<0||a>100||s<0||s>100)return null;
        return new(f[3],p,g,a,s);
    }
    private static GraphicsMeasure? MeasureGraphics(Result r){
        var c=ParseChoice(r.Mode);
        if(c==null||!r.Complete||r.ExitCode!=0||r.Rows.Any(x=>x.Kind=="error")||!r.Rows.Any(x=>x.Name=="optimizer.theme.applied."+c.Theme)||!r.Rows.Any(x=>x.Name=="optimizer.configuration.applied")||!r.Rows.Any(x=>x.Name=="ui.complete"))return null;
        foreach(var pair in new[]{("optimizer.profile",c.Profile),("optimizer.glass",c.Glass),("optimizer.particles",c.Particles),("optimizer.seasonal",c.Seasonal)})if(!r.Rows.Any(x=>x.Name==pair.Item1&&Math.Abs(x.Value-pair.Item2)<.01))return null;
        var values=new List<(double Latency,double Slow,double Queue,double Rate)>();
        foreach(string name in new[]{"a","b"}){
            var begin=r.Rows.FirstOrDefault(x=>x.Name=="ui.optimizer.mouse."+name+".begin");
            var end=r.Rows.FirstOrDefault(x=>x.Name=="ui.optimizer.mouse."+name+".end");
            if(begin==null||end==null||end.Time-begin.Time<5000)return null;
            var rows=r.Rows.Where(x=>x.Time>=begin.Time&&x.Time<=end.Time).ToArray();
            var frames=rows.Where(x=>x.Kind=="frame").Select(x=>x.Value).ToArray();
            var latency=rows.Where(x=>x.Name=="mouse.to.render.callback").Select(x=>x.Value).ToArray();
            var queue=rows.Where(x=>x.Name=="input.queue.fast").Select(x=>x.Value).ToArray();
            var rate=rows.Where(x=>x.Name=="mouse.synthetic.updates").Sum(x=>x.Value)/((end.Time-begin.Time)/1000d);
            if(frames.Length<30||latency.Length<30||queue.Length<20||rate<30)return null;
            values.Add((Percentile(latency,.95),100d*frames.Count(x=>x>33.3)/frames.Length,Percentile(queue,.95),rate));
        }
        // Worst of the two runs; high quality wins only among comparably responsive candidates.
        double l=values.Max(x=>x.Latency),s=values.Max(x=>x.Slow),q=values.Max(x=>x.Queue),hz=values.Min(x=>x.Rate);
        return new(c,l,s,q,hz,l+q*.5+s*2);
    }
    private void OptimizeGraphics(string data,List<Result> results){
        var sb=new StringBuilder("GRAPHICS AUTO OPTIMIZER\nTwo 6-second sweeps per configuration; worst p95 used. Callback timings are not display-present FPS.\n");
        void Done(string message){optimizationMessage=message;sb.AppendLine(message);File.WriteAllText(Path.Combine(data,"GRAPHICS_OPTIMIZER.txt"),sb.ToString());Say(message);}
        try{
            var baselineResult=results.FirstOrDefault(r=>r.Mode.EndsWith("-baseline",StringComparison.Ordinal));
            var baseline=baselineResult==null?null:MeasureGraphics(baselineResult);
            var measures=results.Where(r=>r.Mode.StartsWith("ui-mouse-opt-",StringComparison.Ordinal)&&!r.Mode.EndsWith("-baseline",StringComparison.Ordinal)).Select(MeasureGraphics).Where(x=>x!=null).Cast<GraphicsMeasure>().ToList();
            foreach(var x in measures)sb.AppendLine($"{x.Choice.Description}: latency p95 {N(x.Latency)} ms; slow callbacks {N(x.Slow)}%; input queue p95 {N(x.Queue)} ms; rate {N(x.Rate)} Hz");
            if(baseline==null||measures.Count<12||results.Any(r=>!r.Complete||r.ExitCode!=0||r.Rows.Any(x=>x.Kind=="error")||(r.Mode.StartsWith("ui-",StringComparison.Ordinal)&&!r.Rows.Any(x=>x.Name=="ui.complete")))||ReadGraphics()!=optimizerOriginal){
                Done(L("Graphics unchanged: incomplete or non-comparable optimization data.","Grafica invariata: dati di ottimizzazione incompleti o non confrontabili.","Gráficos sin cambios: datos de optimización incompletos o no comparables.","Graphismes inchangés : données d’optimisation incomplètes ou non comparables.","Grafik unverändert: unvollständige oder nicht vergleichbare Optimierungsdaten."));return;
            }
            sb.AppendLine($"Original: {baseline.Choice.Description}; p95 {N(baseline.Latency)} ms; slow {N(baseline.Slow)}%; score {N(baseline.Score)}");
            // Do not permanently disable effects or choose Eco. Prefer original theme
            // and then Ultra. Require an improvement in the combined score AND no
            // substantial regression in either p95 input latency or slow callbacks.
            var eligible=measures.Where(x=>x.Choice.Theme==optimizerOriginal.Theme&&x.Choice.Profile>0&&x.Choice.Glass>0&&x.Choice.Particles>0&&x.Choice.Seasonal>0&&
                x.Rate>=baseline.Rate*.80&&x.Latency<=baseline.Latency*1.10+1&&x.Slow<=baseline.Slow+1.5&&x.Score<=baseline.Score*.85)
                .OrderByDescending(x=>x.Choice.Theme==optimizerOriginal.Theme).ThenByDescending(x=>x.Choice.Quality).ThenBy(x=>x.Score).ToList();
            // If already smooth, keep the current preferences rather than degrading quality.
            if(baseline.Latency<=24&&baseline.Slow<=2&&baseline.Queue<=12){Done(L("Graphics unchanged: original settings already meet responsiveness targets.","Grafica invariata: impostazioni originali già entro gli obiettivi di reattività.","Gráficos sin cambios: los ajustes originales ya cumplen los objetivos de respuesta.","Graphismes inchangés : les paramètres d’origine satisfont déjà les objectifs de réactivité.","Grafik unverändert: ursprüngliche Einstellungen erfüllen bereits die Reaktionsziele."));return;}
            if(eligible.Count==0){Done(L("Graphics unchanged: no sufficiently reliable improvement with all effects enabled.","Grafica invariata: nessun miglioramento sufficientemente affidabile con tutti gli effetti attivi.","Gráficos sin cambios: no hay mejora suficientemente fiable con todos los efectos activos.","Graphismes inchangés : aucune amélioration suffisamment fiable avec tous les effets actifs.","Grafik unverändert: keine ausreichend zuverlässige Verbesserung bei allen aktiven Effekten."));return;}
            var best=eligible[0];if(best.Choice==optimizerOriginal){Done(L("Current configuration confirmed.","Configurazione attuale confermata.","Configuración actual confirmada.","Configuration actuelle confirmée.","Aktuelle Konfiguration bestätigt."));return;}
            if(HubRunning()){Done(L("Graphics unchanged: HUB is running.","Grafica invariata: HUB attivo.","Gráficos sin cambios: el HUB está abierto.","Graphismes inchangés : le HUB est actif.","Grafik unverändert: HUB läuft."));return;}
            ApplyGraphicsPreferences(best.Choice);
            Done(L("Graphics saved: ","Grafica salvata: ","Gráficos guardados: ","Graphismes enregistrés : ","Grafik gespeichert: ")+best.Choice.Description+L(" | measured score improvement "," | miglioramento indice misurato "," | mejora medida de la puntuación "," | amélioration mesurée du score "," | gemessene Score-Verbesserung ")+N((1-best.Score/Math.Max(.001,baseline.Score))*100)+"%"+L(" | backup available."," | backup disponibile."," | copia de seguridad disponible."," | sauvegarde disponible."," | Sicherung verfügbar."));
        }catch(Exception ex){Done(L("Optimization not applied: ","Ottimizzazione non applicata: ","Optimización no aplicada: ","Optimisation non appliquée : ","Optimierung nicht angewendet: ")+ex.GetType().Name);}
    }
    private static Dictionary<string,string?> SnapshotGraphics(){
        var values=new Dictionary<string,string?>(StringComparer.Ordinal);
        foreach(string name in GraphicsFiles){var file=Path.Combine(PreferencesFolder,name);values[name]=File.Exists(file)?Convert.ToBase64String(File.ReadAllBytes(file)):null;}return values;
    }
    private static void AtomicWrite(string file,byte[] bytes){
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(tmp,bytes);File.Move(tmp,file,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    private static void WritePref(string name,string value)=>AtomicWrite(Path.Combine(PreferencesFolder,name),Encoding.UTF8.GetBytes(value));
    private static void RestoreSnapshot(Dictionary<string,string?> snapshot){
        foreach(var name in GraphicsFiles){
            if(!snapshot.TryGetValue(name,out var value))throw new InvalidDataException("Incomplete optimizer backup");
            var path=Path.Combine(PreferencesFolder,name);
            if(value==null)File.Delete(path);else AtomicWrite(path,Convert.FromBase64String(value));
        }
    }
    private static void ApplyGraphicsPreferences(GraphicsChoice choice){
        var before=SnapshotGraphics();
        var settings=JsonNode.Parse(ReadPref("settings.json")??"{\"language\":\"en\",\"startupMusic\":true}") as JsonObject??throw new InvalidDataException();
        settings["theme"]=choice.Theme;
        var visual=ReadPref("visual-prefs.txt")?.Split('\n');
        AtomicWrite(BackupFile,JsonSerializer.SerializeToUtf8Bytes(before));
        try{
            WritePref("settings.json",settings.ToJsonString());
            WritePref("graphics-profile.txt",choice.Profile.ToString(CultureInfo.InvariantCulture));
            WritePref("glass-settings.txt",choice.Glass.ToString(CultureInfo.InvariantCulture));
            WritePref("seasonal-effects.txt","1|"+choice.Seasonal.ToString(CultureInfo.InvariantCulture));
            if(visual!=null&&visual.Length>=6){visual[0]=choice.Particles.ToString(CultureInfo.InvariantCulture);WritePref("visual-prefs.txt",string.Join("\n",visual));File.Delete(Path.Combine(PreferencesFolder,"optimizer-particles.txt"));}
            else WritePref("optimizer-particles.txt",choice.Particles.ToString(CultureInfo.InvariantCulture));
        }catch{RestoreSnapshot(before);throw;}
    }
    private void RestoreOptimizerPreferences(){
        if(running||!OptimizerBackupAvailable)return;
        if(HubRunning()){MessageBox.Show(this,L("Close HUB before restoring graphics.","Chiudi l'HUB prima di ripristinare la grafica.","Cierra el HUB antes de restaurar los gráficos.","Fermez le HUB avant de restaurer les graphismes.","HUB vor der Grafikwiederherstellung schließen."),Text);return;}
        if(MessageBox.Show(this,L("Restore the graphics settings from before the last optimization?","Ripristinare la grafica precedente all'ultima ottimizzazione?","¿Restaurar los ajustes gráficos anteriores a la última optimización?","Restaurer les paramètres graphiques antérieurs à la dernière optimisation ?","Grafikeinstellungen vor der letzten Optimierung wiederherstellen?"),Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        try{
            var saved=JsonSerializer.Deserialize<Dictionary<string,string?>>(File.ReadAllText(BackupFile))??throw new InvalidDataException();
            // Preserve all current non-graphics JSON properties and window position.
            var current=SnapshotGraphics();var merged=new Dictionary<string,string?>(saved);
            var nowSettings=JsonNode.Parse(ReadPref("settings.json")??"{\"language\":\"en\",\"startupMusic\":true}") as JsonObject??new JsonObject();
            var oldSettings=saved["settings.json"]==null?new JsonObject():JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(saved["settings.json"]!))) as JsonObject??new JsonObject();
            nowSettings["theme"]=oldSettings["theme"]?.GetValue<string>()??"neon";
            merged["settings.json"]=Convert.ToBase64String(Encoding.UTF8.GetBytes(nowSettings.ToJsonString()));
            var currentVisual=ReadPref("visual-prefs.txt")?.Split('\n');
            if(currentVisual!=null&&currentVisual.Length>=6){
                var oldVisual=saved["visual-prefs.txt"]==null?null:Encoding.UTF8.GetString(Convert.FromBase64String(saved["visual-prefs.txt"]!)).Split('\n');
                currentVisual[0]=oldVisual?.FirstOrDefault()??"20";
                merged["visual-prefs.txt"]=Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\n",currentVisual)));
            }
            try{RestoreSnapshot(merged);}catch{RestoreSnapshot(current);throw;}
            File.Delete(BackupFile);optimizationMessage=L("Previous graphics restored.","Grafica precedente ripristinata.","Gráficos anteriores restaurados.","Graphismes précédents restaurés.","Vorherige Grafik wiederhergestellt.");Say(optimizationMessage);
            intro.Text=optimizationMessage;MessageBox.Show(this,optimizationMessage,Text);LayoutAnalyzer();
        }catch(Exception ex){MessageBox.Show(this,L("Restore failed: ","Ripristino non riuscito: ","Error de restauración: ","Échec de la restauration : ","Wiederherstellung fehlgeschlagen: ")+ex.GetType().Name,Text);}
    }
}