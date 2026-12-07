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
    private Point dragOrigin;
    private static string Engine => Path.Combine(AppContext.BaseDirectory,"engine","python.exe");
    private static string Cache => Path.Combine(AppContext.BaseDirectory,"model-cache");
    public MainWindow() { InitializeComponent(); LoadPreferences(); player.Volume=.8; player.MediaOpened+=(_,_)=>{mediaReady=true; if(player.NaturalDuration.HasTimeSpan)Wave.Duration=player.NaturalDuration.TimeSpan.TotalSeconds;}; player.MediaEnded+=(_,_)=>{player.Stop();}; player.MediaFailed+=(_,a)=>{Status.Text=a.ErrorException.Message;}; clock.Tick+=(_,_)=>TickUi(); clock.Start(); Closed += (_,_) => { clock.Stop(); CancelProcess(); previewCts?.Cancel(); player.Close(); }; }
    private void Pick(string path) { if(running != null || !File.Exists(path) || !new[]{".wav",".mp3",".flac"}.Contains(Path.GetExtension(path).ToLowerInvariant())) return; input=path; InputLabel.Text=Path.GetFileName(path); Stems.Items.Clear(); output=null; SelectPreview(path); }
    private void ImportClick(object s,RoutedEventArgs e) { var d=new OpenFileDialog{Filter="Audio|*.wav;*.mp3;*.flac"}; if(d.ShowDialog()==true) Pick(d.FileName); }
    private void FileDragOver(object s,DragEventArgs e) { e.Effects=running==null&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true; }
    private void FileDrop(object s,DragEventArgs e) { if(e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length>0) Pick(f[0]); }
    private void SetBusy(bool busy) { StartButton.IsEnabled=ImportButton.IsEnabled=Mode.IsEnabled=Device.IsEnabled=!busy; CancelButton.IsEnabled=busy; Progress.IsIndeterminate=false; Wave.Processing=busy; if(busy){processClock.Restart(); phaseClock.Reset(); phase="loading"; progressValue=0; Percent.Text="0%"; LiveDevice.Text="AI …";}else{processClock.Stop();Wave.Processing=false;} }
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
        player.Stop(); Stems.Items.Clear(); SelectPreview(input); output=null; cancelled=false; Progress.Value=0; SetBusy(true); Status.Text=T("Separating audio…","Separazione audio…","Separando audio…","Separando áudio…");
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
            foreach(var f in results)Stems.Items.Add(new FileInfo(f!));
            Stems.SelectedIndex=0;output=folder;Progress.Value=100;progressValue=100;Percent.Text="100%";Wave.Complete();Status.Text=T("Done · ","Completato · ","Listo · ","Concluído · ")+results.Length+" STEM";
        } catch(Exception ex){Status.Text=ex.Message;}
        finally{running=null;SetBusy(false);}
    }
    private void CancelProcess(){cancelled=true;try{if(running is {HasExited:false})running.Kill(entireProcessTree:true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
    private void CancelClick(object s,RoutedEventArgs e)=>CancelProcess();
    private void PreviewClick(object s,RoutedEventArgs e){if(previewPath!=null)player.Play();}
    private void StopClick(object s,RoutedEventArgs e)=>player.Stop();
    private void OpenOutputClick(object s,RoutedEventArgs e){if(output!=null)Process.Start(new ProcessStartInfo(output){UseShellExecute=true});}
    private void StemDown(object s,MouseButtonEventArgs e)=>dragOrigin=e.GetPosition(Stems);
    private void StemMove(object s,MouseEventArgs e){if(e.LeftButton!=MouseButtonState.Pressed||Stems.SelectedItem is not FileInfo f)return;var p=e.GetPosition(Stems);if(Math.Abs(p.X-dragOrigin.X)>SystemParameters.MinimumHorizontalDragDistance||Math.Abs(p.Y-dragOrigin.Y)>SystemParameters.MinimumVerticalDragDistance)DragDrop.DoDragDrop(Stems,new DataObject(DataFormats.FileDrop,new[]{f.FullName}),DragDropEffects.Copy);}

    private int lang;
    internal int GraphicsProfile => Graphics?.SelectedIndex is int n && n>=0?n:1;
    internal double LiquidHoverIntensity => GraphicsProfile==0?0:GraphicsProfile==2?.85:.58;
    internal bool LiquidHoverLightTheme=>false;
    internal void NoteSeasonalHover(){}
    private string T(string en,string it,string es,string pt)=>new[]{en,it,es,pt}[Math.Clamp(lang,0,3)];
    private static string Preferences=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJ Russo","Vocal Remover X","settings.txt");
    private void LoadPreferences(){try{var p=File.ReadAllLines(Preferences);LanguageSelector.SelectedIndex=Math.Clamp(int.Parse(p[0]),0,3);Graphics.SelectedIndex=Math.Clamp(int.Parse(p[1]),0,2);}catch{} ApplyLanguage();Particles.Profile=GraphicsProfile;Wave.Profile=GraphicsProfile;}
    private void SavePreferences(){try{Directory.CreateDirectory(Path.GetDirectoryName(Preferences)!);File.WriteAllLines(Preferences,new[]{lang.ToString(),GraphicsProfile.ToString()});}catch{}}
    private void LanguageChanged(object s,SelectionChangedEventArgs e){if(LanguageSelector==null||SettingsClose==null)return;lang=Math.Max(0,LanguageSelector.SelectedIndex);ApplyLanguage();SavePreferences();}
    private void ApplyLanguage(){if(SettingsClose==null)return;lang=Math.Max(0,LanguageSelector.SelectedIndex);
      Tagline.Text=T("LOCAL AI STEM SEPARATION","SEPARAZIONE STEM AI LOCALE","SEPARACIÓN STEM IA LOCAL","SEPARAÇÃO STEM IA LOCAL")+" / v0.1.4 TEST 2.3";
      ImportButton.Content=T("IMPORT AUDIO","IMPORTA AUDIO","IMPORTAR AUDIO","IMPORTAR ÁUDIO");
      if(input==null)InputLabel.Text=T("Drop WAV, MP3 or FLAC here","Trascina WAV, MP3 o FLAC","Suelta WAV, MP3 o FLAC","Solte WAV, MP3 ou FLAC");
      ModeLabel.Text="STEMS";DeviceLabel.Text=T("DEVICE","DISPOSITIVO","DISPOSITIVO","DISPOSITIVO");
      ((ComboBoxItem)Mode.Items[0]).Content=T("2 · Vocal / Instrumental","2 · Voce / Strumentale","2 · Voz / Instrumental","2 · Voz / Instrumental");
      ((ComboBoxItem)Mode.Items[1]).Content=T("4 · Full separation","4 · Separazione completa","4 · Separación completa","4 · Separação completa");
      StartButton.Content=T("SEPARATE AUDIO","SEPARA AUDIO","SEPARAR AUDIO","SEPARAR ÁUDIO");CancelButton.Content=T("CANCEL","ANNULLA","CANCELAR","CANCELAR");
      OutputLabel.Text=T("OUTPUT STEMS · SELECT TO PREVIEW","STEM GENERATI · SELEZIONA PER ASCOLTARE","STEMS · SELECCIONAR PARA ESCUCHAR","STEMS · SELECIONE PARA OUVIR");
      PlayButton.Content=T("PLAY","ASCOLTA","ESCUCHAR","OUVIR");PauseButton.Content=T("PAUSE","PAUSA","PAUSA","PAUSA");OriginalButton.Content=T("ORIGINAL","ORIGINALE","ORIGINAL","ORIGINAL");SettingsButton.ToolTip=T("Settings","Impostazioni","Ajustes","Configurações");StopButton.Content="STOP";OutputButton.Content=T("OPEN OUTPUT","APRI CARTELLA","ABRIR CARPETA","ABRIR PASTA");
      SettingsTitle.Text=T("SETTINGS","IMPOSTAZIONI","AJUSTES","CONFIGURAÇÕES");LanguageLabel.Text=T("Language","Lingua","Idioma","Idioma");EffectsLabel.Text=T("Graphics profile","Profilo grafico","Perfil gráfico","Perfil gráfico");SettingsClose.Content=T("DONE","FATTO","LISTO","CONCLUÍDO");if(running==null&&progressValue==0)Status.Text=T("Ready","Pronto","Listo","Pronto");
    }
    private void GraphicsChanged(object s,SelectionChangedEventArgs e){if(Particles==null||Graphics==null||SettingsClose==null)return;Particles.Profile=GraphicsProfile;Wave.Profile=GraphicsProfile;SavePreferences();}
    private void SettingsClick(object s,RoutedEventArgs e){SettingsOverlay.Visibility=Visibility.Visible;Surface.IsEnabled=false;Surface.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=GraphicsProfile==0?0:8};Particles.Paused=true; var a=new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames();foreach(var pair in new[]{(0,.92),(140,1.035),(260,.99),(360,1.0)})a.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(pair.Item2,System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(pair.Item1))));SettingsScale.BeginAnimation(ScaleTransform.ScaleXProperty,a);SettingsScale.BeginAnimation(ScaleTransform.ScaleYProperty,a);}
    private void SettingsCloseClick(object s,RoutedEventArgs e){SettingsOverlay.Visibility=Visibility.Collapsed;Surface.IsEnabled=true;Surface.Effect=null;Particles.Paused=false;SavePreferences();}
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
    private void TickUi(){
      if(processClock.IsRunning){string eta=phase=="separating"&&progressValue>=5&&progressValue<99?TimeText(phaseClock.Elapsed.TotalSeconds*(100-progressValue)/progressValue):"—";TimerLabel.Text=T("Elapsed ","Trascorso ","Transcurrido ","Decorrido ")+TimeText(processClock.Elapsed.TotalSeconds)+"  ·  "+T("Remaining ","Rimanente ","Restante ","Restante ")+eta;}
      if(mediaReady&&player.NaturalDuration.HasTimeSpan){var d=player.NaturalDuration.TimeSpan.TotalSeconds;var pos=player.Position.TotalSeconds;Wave.Playhead=d>0?Math.Clamp(pos/d,0,1):0;PlaybackTime.Text=TimeText(pos)+" / "+TimeText(d);}
    }
    private void StemSelected(object s,SelectionChangedEventArgs e){if(Stems.SelectedItem is FileInfo f)SelectPreview(f.FullName);}
    private void OriginalClick(object s,RoutedEventArgs e){if(input!=null){Stems.SelectedIndex=-1;SelectPreview(input);}}
    private void PauseClick(object s,RoutedEventArgs e)=>player.Pause();
    private void VolumeChanged(object s,RoutedPropertyChangedEventArgs<double> e)=>player.Volume=e.NewValue;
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
}
