using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace VocalRemoverX;
public partial class MainWindow : Window
{
    private string? input, output;
    private Process? running;
    private bool cancelled;
    private readonly MediaPlayer player = new();
    private Point dragOrigin, allOrigin; private StemItem? draggedStem; private bool isBusy, internalDrag; private readonly List<StemSession> sessions=new(); private bool switchingHistory; private double lastVolume=.8;
    private static string Engine => Path.Combine(AppContext.BaseDirectory,"engine","python.exe");
    private static string Cache => Path.Combine(AppContext.BaseDirectory,"model-cache");
    public MainWindow() { InitializeComponent(); ClickParticles.Register(); ControlBounce.Register(); LoadPreferences(); player.Volume=.8; player.MediaOpened+=(_,_)=>{mediaReady=true; if(player.NaturalDuration.HasTimeSpan)Wave.Duration=player.NaturalDuration.TimeSpan.TotalSeconds;}; player.MediaEnded+=(_,_)=>{player.Stop();}; player.MediaFailed+=(_,a)=>{Status.Text=a.ErrorException.Message;}; clock.Tick+=(_,_)=>TickUi(); clock.Start(); Closed += (_,_) => { clock.Stop(); CancelProcess(); previewCts?.Cancel(); player.Close(); }; }
    private void Pick(string path) { if(running != null || !File.Exists(path) || !new[]{".wav",".mp3",".flac"}.Contains(Path.GetExtension(path).ToLowerInvariant())) return; input=path; InputLabel.Text=Path.GetFileName(path); Progress.Value=0;progressValue=0;Percent.Text="0%";TimerLabel.Text="";Status.Text=T("Ready","Pronto","Listo","Pronto");Stems.SelectedIndex=-1;SelectPreview(path); }
    private void ImportClick(object s,RoutedEventArgs e) { var d=new OpenFileDialog{Filter="Audio|*.wav;*.mp3;*.flac"}; if(d.ShowDialog()==true) Pick(d.FileName); }
    private void FileDragOver(object s,DragEventArgs e) { e.Effects=!internalDrag&&running==null&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true; }
    private void FileDrop(object s,DragEventArgs e) { e.Handled=true;if(internalDrag)return;if(e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length>0&&!sessions.SelectMany(q=>q.Paths).Any(p=>string.Equals(p,f[0],StringComparison.OrdinalIgnoreCase))) Pick(f[0]); }
    private void SetBusy(bool busy) { StartButton.IsEnabled=ImportButton.IsEnabled=Mode.IsEnabled=Device.IsEnabled=!busy; isBusy=busy;CancelButton.IsEnabled=busy;CancelButton.Visibility=busy?Visibility.Visible:Visibility.Collapsed;DragAll.IsEnabled=!busy&&Stems.Items.Count>0;History.IsEnabled=!busy;Progress.IsIndeterminate=false; Wave.Processing=busy; Particles.Paused=busy||SettingsOverlay.Visibility==Visibility.Visible; Wave.Profile=busy?Math.Min(GraphicsProfile,1):GraphicsProfile; if(busy)LiquidHover.ClearAll(this);ClickParticles.Intensity=busy?8:20; if(busy){processClock.Restart(); phaseClock.Reset(); phase="loading"; progressValue=0; Percent.Text="0%"; LiveDevice.Text="AI …";}else{processClock.Stop();Wave.Processing=false;TimerLabel.Text=(progressValue==100?T("Total time: ","Tempo totale: ","Tiempo total: ","Tempo total: "):T("Elapsed: ","Trascorso: ","Transcurrido: ","Decorrido: "))+TimeText(processClock.Elapsed.TotalSeconds);} }
    private async void StartClick(object s,RoutedEventArgs e)
    {
        if(running!=null) return;
        if(input==null){Status.Text=T("Import audio first.","Importa prima un audio.","Importa audio primero.","Importe áudio primeiro.");return;}
        if(!File.Exists(Engine)){Status.Text=T("Engine missing. Extract the full ZIP.","Motore mancante. Estrai tutto lo ZIP.","Motor ausente. Extrae todo el ZIP.","Motor ausente. Extraia todo o ZIP.");return;}
        string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"DJ RUSSO","Vocal Remover X",Path.GetFileNameWithoutExtension(input)+"_"+Guid.NewGuid().ToString("N")[..8]);
        bool two=Mode.SelectedIndex==0;
        var info=new ProcessStartInfo(Engine){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=AppContext.BaseDirectory};
        info.Environment["TORCH_HOME"]=Cache; info.Environment["PATH"]=Path.Combine(AppContext.BaseDirectory,"engine")+Path.PathSeparator+Environment.GetEnvironmentVariable("PATH"); info.Environment["PYTHONUTF8"]="1";
        foreach(var arg in new[]{Path.Combine(AppContext.BaseDirectory,"engine","run_demucs.py"),"-n","htdemucs","-o",folder})info.ArgumentList.Add(arg);
        if(two){info.ArgumentList.Add("--two-stems");info.ArgumentList.Add("vocals");}
        if(Device.SelectedIndex>0){info.ArgumentList.Add("-d");info.ArgumentList.Add(Device.SelectedIndex==1?"cpu":"cuda");}
        info.ArgumentList.Add("--");info.ArgumentList.Add(input);
        player.Stop(); Stems.SelectedIndex=-1; SelectPreview(input); cancelled=false; Progress.Value=0; SetBusy(true); Status.Text=T("Separating audio…","Separazione audio…","Separando audio…","Separando áudio…");
        var log=new System.Text.StringBuilder();
        try {
            Directory.CreateDirectory(folder);
            using var p=new Process{StartInfo=info};
            p.ErrorDataReceived+=(_,a)=>{if(a.Data!=null){lock(log){if(log.Length>16000)log.Remove(0,8000);log.AppendLine(a.Data);}var line=a.Data;Dispatcher.BeginInvoke(new Action(()=>HandleEngine(line,p)));}};
            p.OutputDataReceived+=(_,a)=>{if(a.Data!=null){lock(log){if(log.Length>16000)log.Remove(0,8000);log.AppendLine(a.Data);}var line=a.Data;Dispatcher.BeginInvoke(new Action(()=>HandleEngine(line,p)));}};
            if(!p.Start())throw new InvalidOperationException("AI engine could not start.");
            running=p;p.BeginOutputReadLine();p.BeginErrorReadLine();
            await p.WaitForExitAsync();p.WaitForExit();
            if(cancelled){Status.Text=T("Cancelled.","Annullato.","Cancelado.","Cancelado.");return;}
            if(p.ExitCode!=0){lock(log)File.WriteAllText(Path.Combine(folder,"engine.log"),log.ToString());throw new InvalidOperationException("AI engine failed. See engine.log in "+folder);}
            string[] names=two?new[]{"vocals","no_vocals"}:new[]{"vocals","drums","bass","other"};
            var files=Directory.GetFiles(folder,"*.wav",SearchOption.AllDirectories);
            var results=names.Select(n=>files.FirstOrDefault(f=>Path.GetFileNameWithoutExtension(f).Equals(n,StringComparison.OrdinalIgnoreCase))).ToArray();
            if(results.Any(f=>f==null||new FileInfo(f).Length<=44))throw new InvalidOperationException("Expected stems missing.");
            var session=new StemSession(folder,results.Select(f=>f!).ToArray(),DateTime.Now.ToString("HH:mm:ss")+" · "+results.Length+" STEM");sessions.Add(session);History.Items.Add(session);History.Visibility=Visibility.Visible;History.SelectedItem=session;ShowSession(session);Progress.Value=100;progressValue=100;Percent.Text="100%";Wave.Complete();ClickParticles.Completion(Wave);Status.Text=T("Done · ","Completato · ","Listo · ","Concluído · ")+results.Length+" STEM";
        } catch(Exception ex){Status.Text=ex.Message;}
        finally{running=null;SetBusy(false);}
    }
    private void CancelProcess(){cancelled=true;try{if(running is {HasExited:false})running.Kill(entireProcessTree:true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
    private void CancelClick(object s,RoutedEventArgs e)=>CancelProcess();
    private void PreviewClick(object s,RoutedEventArgs e){if(previewPath!=null)player.Play();}
    private void StopClick(object s,RoutedEventArgs e)=>player.Stop();
    private void OpenOutputClick(object s,RoutedEventArgs e){if(output!=null)Process.Start(new ProcessStartInfo(output){UseShellExecute=true});}
    private void StemDown(object s,MouseButtonEventArgs e){dragOrigin=e.GetPosition(Stems);draggedStem=null;for(DependencyObject? p=e.OriginalSource as DependencyObject;p!=null;p=VisualTreeHelper.GetParent(p)){if(p is ListBoxItem item){draggedStem=item.Content as StemItem;break;}if(p==Stems)break;}}
    private void StemMove(object s,MouseEventArgs e){if(e.LeftButton!=MouseButtonState.Pressed||draggedStem is not StemItem f)return;var p=e.GetPosition(Stems);if(Math.Abs(p.X-dragOrigin.X)>SystemParameters.MinimumHorizontalDragDistance||Math.Abs(p.Y-dragOrigin.Y)>SystemParameters.MinimumVerticalDragDistance){draggedStem=null;DragFiles(Stems,new[]{f.FullName});}}

    private int lang;
    internal int GraphicsProfile => Graphics?.SelectedIndex is int n && n>=0?n:1;
    internal bool GraphicsActive=>IsVisible&&WindowState!=WindowState.Minimized; internal bool GraphicsMotionActive=>GraphicsActive; internal bool IsSeparating=>isBusy; internal double LiquidHoverIntensity => GraphicsProfile==0?0:isBusy?.12:GraphicsProfile==2?.85:.58;
    internal bool LiquidHoverLightTheme=>false;
    internal void NoteSeasonalHover(){}
    private string T(string en,string it,string es,string pt)=>new[]{en,it,es,pt}[Math.Clamp(lang,0,3)];
    private static string Preferences=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJ Russo","Vocal Remover X","settings.txt");
    private void LoadPreferences(){try{var p=File.ReadAllLines(Preferences);LanguageSelector.SelectedIndex=Math.Clamp(int.Parse(p[0]),0,3);Graphics.SelectedIndex=Math.Clamp(int.Parse(p[1]),0,2);}catch{} ApplyLanguage();Particles.Profile=GraphicsProfile;Wave.Profile=GraphicsProfile;}
    private void SavePreferences(){try{Directory.CreateDirectory(Path.GetDirectoryName(Preferences)!);File.WriteAllLines(Preferences,new[]{lang.ToString(),GraphicsProfile.ToString()});}catch{}}
    private void LanguageChanged(object s,SelectionChangedEventArgs e){if(LanguageSelector==null||SettingsClose==null)return;lang=Math.Max(0,LanguageSelector.SelectedIndex);ApplyLanguage();SavePreferences();}
    private void ApplyLanguage(){if(SettingsClose==null)return;lang=Math.Max(0,LanguageSelector.SelectedIndex);
      Tagline.Text=T("LOCAL AI STEM SEPARATION","SEPARAZIONE STEM AI LOCALE","SEPARACIÓN STEM IA LOCAL","SEPARAÇÃO STEM IA LOCAL");
      ImportButton.Content=T("IMPORT AUDIO","IMPORTA AUDIO","IMPORTAR AUDIO","IMPORTAR ÁUDIO");
      if(input==null)InputLabel.Text=T("Drop WAV, MP3 or FLAC here","Trascina WAV, MP3 o FLAC","Suelta WAV, MP3 o FLAC","Solte WAV, MP3 ou FLAC");
      ModeLabel.Text=T("MODE","MODALITÀ","MODO","MODO");DeviceLabel.Text=T("DEVICE","DISPOSITIVO","DISPOSITIVO","DISPOSITIVO");
      ((ComboBoxItem)Mode.Items[0]).Content=T("2 · Vocals + instrumental","2 · Voce e strumentale","2 · Voz e instrumental","2 · Voz e instrumental");
      ((ComboBoxItem)Mode.Items[1]).Content=T("4 · Multitrack separation","4 · Separazione multitraccia","4 · Separación multipista","4 · Separação multipista");
      StartButton.Content=T("SEPARATE AUDIO","SEPARA AUDIO","SEPARAR AUDIO","SEPARAR ÁUDIO");CancelButton.Content=T("CANCEL","ANNULLA","CANCELAR","CANCELAR");
      OutputLabel.Text=T("EXTRACTED STEMS","STEM ESTRATTI","PISTAS EXTRAÍDAS","FAIXAS EXTRAÍDAS"); DragHint.Text=T("Click to preview · Drag WAV to DAW, desktop or folder","Clicca per ascoltare · Trascina i WAV nella DAW, sul desktop o in una cartella","Pulsa para escuchar · Arrastra WAV a DAW, escritorio o carpeta","Clique para ouvir · Arraste WAV para DAW, área de trabalho ou pasta"); DragAll.Content=T("DRAG ALL","TRASCINA TUTTI","ARRASTRAR TODO","ARRASTAR TUDO");History.ToolTip=T("Previous separations","Separazioni precedenti","Separaciones anteriores","Separações anteriores");MuteButton.ToolTip=T("Mute / unmute","Attiva / disattiva audio","Silenciar / activar","Silenciar / ativar");Volume.ToolTip=T("Volume","Volume","Volumen","Volume");UpdateHints();var old=Stems.SelectedIndex;for(int i=0;i<Stems.Items.Count;i++){if(Stems.Items[i] is StemItem si)Stems.Items[i]=MakeStem(si.FullName);}Stems.SelectedIndex=old;
      PlayButton.Content=T("PLAY","ASCOLTA","ESCUCHAR","OUVIR");PauseButton.Content=T("PAUSE","PAUSA","PAUSA","PAUSA");OriginalButton.Content=T("ORIGINAL","ORIGINALE","ORIGINAL","ORIGINAL");SettingsButton.ToolTip=T("Settings","Impostazioni","Ajustes","Configurações");StopButton.Content="STOP";OutputButton.Content=T("FOLDER","CARTELLA","CARPETA","PASTA");
      SettingsTitle.Text=T("SETTINGS","IMPOSTAZIONI","AJUSTES","CONFIGURAÇÕES");LanguageLabel.Text=T("Language","Lingua","Idioma","Idioma");EffectsLabel.Text=T("Graphics profile","Profilo grafico","Perfil gráfico","Perfil gráfico");SettingsClose.Content=T("DONE","FATTO","LISTO","CONCLUÍDO");if(running==null&&progressValue==0)Status.Text=T("Ready","Pronto","Listo","Pronto");
    }
    private void GraphicsChanged(object s,SelectionChangedEventArgs e){if(Particles==null||Graphics==null||SettingsClose==null)return;Particles.Profile=GraphicsProfile;Wave.Profile=isBusy?Math.Min(GraphicsProfile,1):GraphicsProfile;SavePreferences();}
    private void SettingsClick(object s,RoutedEventArgs e){SettingsOverlay.Visibility=Visibility.Visible;Surface.IsEnabled=false;Surface.Effect=GraphicsProfile==0||isBusy?null:new System.Windows.Media.Effects.BlurEffect{Radius=6};Particles.Paused=true; var a=new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames();foreach(var pair in new[]{(0,.92),(140,1.035),(260,.99),(360,1.0)})a.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(pair.Item2,System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(pair.Item1))));SettingsScale.BeginAnimation(ScaleTransform.ScaleXProperty,a);SettingsScale.BeginAnimation(ScaleTransform.ScaleYProperty,a);}
    private void SettingsCloseClick(object s,RoutedEventArgs e){SettingsOverlay.Visibility=Visibility.Collapsed;Surface.IsEnabled=true;Surface.Effect=null;Particles.Paused=isBusy;SavePreferences();}
    private void TitleDrag(object s,MouseButtonEventArgs e){if(e.OriginalSource is DependencyObject d){for(var p=d;p!=null;p=VisualTreeHelper.GetParent(p)){if(p is Button)return;if(p is DockPanel)break;}}if(e.ClickCount==2){MaxClick(s,e);return;}if(e.LeftButton==MouseButtonState.Pressed&&WindowState==WindowState.Normal)DragMove();}
    private void MinClick(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    private void MaxClick(object s,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    private void CloseClick(object s,RoutedEventArgs e)=>Close();

    private readonly System.Windows.Threading.DispatcherTimer clock=new(){Interval=TimeSpan.FromMilliseconds(100)};
    private readonly Stopwatch processClock=new(),phaseClock=new();
    private double progressValue; private string phase=""; private string? previewPath; private bool mediaReady; private CancellationTokenSource? previewCts;
    private void HandleEngine(string line,Process owner){
      if(running!=owner||cancelled)return;
      if(line.StartsWith("VX:DEVICE:")){LiveDevice.Text=line[10..].ToUpperInvariant();return;}
      if(line.StartsWith("VX:STAGE:")){phase=line[9..]; if(phase=="separating")phaseClock.Restart(); Status.Text=phase switch{"decode"=>T("Decoding audio…","Decodifica audio…","Decodificando audio…","Decodificando áudio…"),"model"=>T("Loading AI model…","Caricamento modello AI…","Cargando modelo IA…","Carregando modelo IA…"),"separating"=>T("Separating stems…","Separazione stem…","Separando stems…","Separando stems…"),"saving"=>T("Saving output…","Salvataggio tracce…","Guardando pistas…","Salvando faixas…"),_=>T("Preparing AI…","Preparazione AI…","Preparando IA…","Preparando IA…")};return;}
      if(phase!="separating")return;var m=System.Text.RegularExpressions.Regex.Match(line,@"(?:^|\s)(\d{1,3})%\|");if(m.Success&&int.TryParse(m.Groups[1].Value,out int n)){progressValue=Math.Max(progressValue,Math.Clamp(n,0,99));Progress.Value=progressValue;Percent.Text=$"{progressValue:0}%";Wave.ScanProgress=progressValue/100;}
    }
    private static string TimeText(double seconds)=>TimeSpan.FromSeconds(Math.Clamp(seconds,0,359999)).ToString(seconds>=3600?@"hh\:mm\:ss":@"mm\:ss");
    private void TickUi(){if(WindowState==WindowState.Minimized)return;
      if(processClock.IsRunning){string eta=phase=="separating"&&progressValue>=5&&progressValue<99?"~"+TimeText(phaseClock.Elapsed.TotalSeconds*(100-progressValue)/progressValue):T("estimating…","stima…","estimando…","estimando…");TimerLabel.Text=T("Elapsed ","Trascorso ","Transcurrido ","Decorrido ")+TimeText(processClock.Elapsed.TotalSeconds)+"  ·  "+T("Remaining ","Rimanente ","Restante ","Restante ")+eta;}
      if(mediaReady&&player.NaturalDuration.HasTimeSpan){var d=player.NaturalDuration.TimeSpan.TotalSeconds;var pos=player.Position.TotalSeconds;Wave.Playhead=d>0?Math.Clamp(pos/d,0,1):0;PlaybackTime.Text=TimeText(pos)+" / "+TimeText(d);}
    }
    private void StemSelected(object s,SelectionChangedEventArgs e){if(Stems.SelectedItem is StemItem f)SelectPreview(f.FullName);}
    private void OriginalClick(object s,RoutedEventArgs e){if(input!=null){Stems.SelectedIndex=-1;SelectPreview(input);}}
    private void PauseClick(object s,RoutedEventArgs e)=>player.Pause();
    private void VolumeChanged(object s,RoutedPropertyChangedEventArgs<double> e){player.Volume=e.NewValue;if(VolumeText!=null)VolumeText.Text=$"{e.NewValue:P0}";if(VolumeGlyph!=null)VolumeGlyph.Data=(Geometry)FindResource(e.NewValue==0?"MuteGeometry":"VolumeGeometry");}
    private void SeekWave(object s,MouseButtonEventArgs e){if(mediaReady&&player.NaturalDuration.HasTimeSpan&&Wave.ActualWidth>0)player.Position=TimeSpan.FromSeconds(Math.Clamp(e.GetPosition(Wave).X/Wave.ActualWidth,0,1)*player.NaturalDuration.TimeSpan.TotalSeconds);}
    private async void SelectPreview(string path){
      if(path==previewPath)return; previewPath=path;mediaReady=false;player.Close();player.Open(new Uri(path));WaveTitle.Text=Path.GetFileName(path);Wave.SetPeaks(Array.Empty<float>());Wave.Playhead=0;PlaybackTime.Text="00:00 / 00:00";
      previewCts?.Cancel();var cts=new CancellationTokenSource();previewCts=cts;
      try{var peaks=await Task.Run(()=>ReadPeaks(path,cts.Token));if(!cts.IsCancellationRequested&&previewPath==path)Wave.SetPeaks(peaks);}catch(OperationCanceledException){}catch(Exception ex){if(!cts.IsCancellationRequested&&running==null)Status.Text=ex.Message;}finally{if(previewCts==cts)previewCts=null;cts.Dispose();}
    }
    private static async Task<float[]> ReadPeaks(string path,CancellationToken token){
      string bin=Path.Combine(AppContext.BaseDirectory,"engine","Lib","site-packages","imageio_ffmpeg","binaries");string ff=Directory.GetFiles(bin,"*.exe").First();var si=new ProcessStartInfo(ff){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(string a in new[]{"-nostdin","-v","error","-i",path,"-ac","1","-ar","8000","-f","s16le","pipe:1"})si.ArgumentList.Add(a);
      using var p=Process.Start(si)??throw new InvalidOperationException("Waveform decoder unavailable");using var registration=token.Register(()=>{try{if(!p.HasExited)p.Kill(true);}catch{}});var errors=p.StandardError.ReadToEndAsync();var stream=p.StandardOutput.BaseStream;var buf=new byte[4096];var blocks=new List<float>();int count=0;float max=0;int pending=-1;
      while(true){int n=await stream.ReadAsync(buf.AsMemory(),token);if(n==0)break;for(int i=0;i<n;i++){if(pending<0){pending=buf[i];continue;}short sample=unchecked((short)(pending|(buf[i]<<8)));pending=-1;max=Math.Max(max,Math.Abs((int)sample)/32768f);if(++count==400){blocks.Add(max);count=0;max=0;}}}
      if(count>0)blocks.Add(max);await p.WaitForExitAsync(token);if(p.ExitCode!=0)throw new InvalidOperationException(await errors);if(blocks.Count<=1200)return blocks.ToArray();var result=new float[1200];for(int i=0;i<blocks.Count;i++){int j=(int)((long)i*1200/blocks.Count);result[j]=Math.Max(result[j],blocks[i]);}return result;
    }

    public sealed record StemItem(string FullName,string Name,string Label,Geometry Glyph,Brush Ink);
    private StemItem MakeStem(string path){string n=Path.GetFileNameWithoutExtension(path);var (label,shape,color)=n switch{
      "vocals"=>(T("Vocals","Voce","Voz","Voz"),"M9,3 Q12,0 15,3 V12 Q12,16 9,12 Z M5,10 V12 Q12,23 19,12 V10 M12,19 V23 M8,23 H16","#C68AFF"),
      "drums"=>(T("Drums","Batteria","Batería","Bateria"),"M3,7 A9,4 0 1 0 21,7 A9,4 0 1 0 3,7 M3,7 V17 Q12,24 21,17 V7 M5,1 L18,7 M19,1 L6,7","#78EDFF"),
      "bass"=>(T("Bass","Basso","Bajo","Baixo"),"M4,14 Q0,18 5,22 Q10,24 13,18 L12,14 22,4 19,1 9,11 Q7,9 4,14 Z M7,16 L10,19","#72E5AF"),
      "no_vocals"=>(T("Instrumental","Strumentale","Instrumental","Instrumental"),"M8,3 V18 Q1,16 2,21 Q5,24 8,20 M8,3 L21,1 V15 Q14,13 15,18 Q18,21 21,17","#7EEAFF"),
      _=>(T("Other instruments","Altri strumenti","Otros instrumentos","Outros instrumentos"),"M2,3 H22 V21 H2 Z M7,3 V21 M12,3 V21 M17,3 V21 M5,3 V12 M10,3 V12 M15,3 V12","#F3CF84")};
      var g=Geometry.Parse(shape);g.Freeze();var b=(SolidColorBrush)new BrushConverter().ConvertFromString(color)!;b.Freeze();return new(path,Path.GetFileName(path),label,g,b);
    }
    private void AllDown(object s,MouseButtonEventArgs e)=>allOrigin=e.GetPosition(DragAll);
    private void AllMove(object s,MouseEventArgs e){if(e.LeftButton!=MouseButtonState.Pressed||isBusy)return;var p=e.GetPosition(DragAll);if(Math.Abs(p.X-allOrigin.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(p.Y-allOrigin.Y)<SystemParameters.MinimumVerticalDragDistance)return;var paths=Stems.Items.OfType<StemItem>().Select(f=>f.FullName).ToArray();if(paths.Length>0)DragFiles(DragAll,paths);}
    private void MuteClick(object s,RoutedEventArgs e){if(Volume.Value>0){lastVolume=Volume.Value;Volume.Value=0;}else Volume.Value=lastVolume>0?lastVolume:.8;}
    private void ModeChanged(object s,SelectionChangedEventArgs e)=>UpdateHints();
    private void UpdateHints(){if(ModeHint==null||DeviceHint==null||Mode==null||Device==null)return;
      ModeHint.Text=Mode.SelectedIndex==1?T("4 WAV files: vocals, drums, bass and other instruments. Ideal for remixes.","4 file WAV: voce, batteria, basso e altri strumenti. Ideale per remix.","4 WAV: voz, batería, bajo y otros instrumentos. Ideal para remixes.","4 WAV: voz, bateria, baixo e outros instrumentos. Ideal para remixes."):T("2 WAV files: isolated vocals and instrumental backing. Ideal for acapella and karaoke.","2 file WAV: voce isolata e base musicale. Ideale per acapella e karaoke.","2 WAV: voz aislada y base instrumental. Ideal para acapella y karaoke.","2 WAV: voz isolada e base instrumental. Ideal para acapella e karaokê.");
      DeviceHint.Text=Device.SelectedIndex switch{1=>T("CPU: processor only; may take longer.","CPU: solo processore; può richiedere più tempo.","CPU: solo procesador; puede tardar más.","CPU: apenas processador; pode demorar mais."),2=>T("NVIDIA CUDA: compatible NVIDIA GPU required.","NVIDIA CUDA: richiede una GPU NVIDIA compatibile.","NVIDIA CUDA: requiere GPU NVIDIA compatible.","NVIDIA CUDA: requer GPU NVIDIA compatível."),_=>T("Auto: NVIDIA CUDA when available, otherwise CPU.","Auto: NVIDIA CUDA se disponibile, altrimenti CPU.","Auto: NVIDIA CUDA si disponible, de lo contrario CPU.","Auto: NVIDIA CUDA quando disponível, senão CPU.")};}

    private sealed record StemSession(string Folder,string[] Paths,string Label);
    private void HistoryChanged(object s,SelectionChangedEventArgs e){if(!switchingHistory&&History.SelectedItem is StemSession q)ShowSession(q);}
    private void ShowSession(StemSession q){switchingHistory=true;try{Stems.Items.Clear();foreach(var path in q.Paths)if(File.Exists(path))Stems.Items.Add(MakeStem(path));output=q.Folder;Stems.SelectedIndex=Stems.Items.Count>0?0:-1;DragAll.IsEnabled=!isBusy&&Stems.Items.Count>0;}finally{switchingHistory=false;}}
    private void DragFiles(DependencyObject source,string[] paths){if(internalDrag||paths.Length==0)return;internalDrag=true;try{DragDrop.DoDragDrop(source,new DataObject(DataFormats.FileDrop,paths),DragDropEffects.Copy);}finally{internalDrag=false;}}
}
