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
    private string? input, output, processingOutput;
    private Process? running;
    private bool cancelled;
    private readonly MediaPlayer player = new();
    private bool syncingWavePan;private long lastMouseSample;private long lastHoverWake;private StemItem? draggedStem; private bool isBusy, internalDrag; private readonly List<StemSession> sessions=new(); private bool switchingHistory; private double lastVolume=.8; private bool playing,mixMode,loadingWave,settingsReady,playerOpened;private double pendingSeek;private readonly Dictionary<string,double> durations=new(StringComparer.OrdinalIgnoreCase); private double particleIntensity=40,glassIntensity=100; private StemMixer? mixer; private CancellationTokenSource? tilesCts; private readonly Dictionary<string,float[]> peakCache=new(StringComparer.OrdinalIgnoreCase);
    private static string Engine => Path.Combine(AppContext.BaseDirectory,"engine","python.exe");
    private static string Cache => Path.Combine(AppContext.BaseDirectory,"model-cache","scnet-large");
    public MainWindow() { InitializeComponent(); BuildVersionLabel.Text=BuildIdentity.Display; Title="DJ RUSSO · VOCAL REMOVER X · "+BuildIdentity.Display; ConfigureNativeWindow(); ConfigureExportDrag(); Wave.ViewportChanged+=SyncWavePan;SyncWavePan(); Wave.LostMouseCapture+=(_,_)=>waveSeeking=false; SizeChanged+=(_,_)=>UpdateResponsiveLayout(); ((System.Collections.Specialized.INotifyCollectionChanged)Stems.Items).CollectionChanged+=(_,_)=>UpdateResponsiveLayout(); Loaded+=(_,_)=>UpdateResponsiveLayout(); Surface.PreviewMouseMove+=(_,_)=>{long now=Environment.TickCount64;if(now-lastMouseSample>=16){lastMouseSample=now;HubPerformanceTrace.Mark("mouse.real.sample");NoteSeasonalHover();}}; ClickParticles.Register(); ControlBounce.Register(); LoadPreferences();settingsReady=true;SavePreferences();LoadHistory();RefreshExport();RefreshActionAvailability(); player.Volume=.8; player.MediaOpened+=(_,_)=>{if(!playerOpened||mixMode)return;mediaReady=true;if(player.NaturalDuration.HasTimeSpan){Wave.Duration=player.NaturalDuration.TimeSpan.TotalSeconds;player.Position=TimeSpan.FromSeconds(Math.Clamp(pendingSeek,0,Wave.Duration));}if(playing)player.Play();else player.Pause();RefreshActionAvailability();}; player.MediaEnded+=(_,_)=>{player.Stop();playing=false;pendingSeek=0;Wave.Playhead=0;RefreshPlay();}; player.MediaFailed+=(_,a)=>{playing=false;playerOpened=false;mediaReady=false;RefreshPlay();Status.Text=a.ErrorException.Message;}; clock.Tick+=(_,_)=>TickUi(); clock.Start(); Closing+=ConfirmProgramExit; Closed += (_,_) => { StopSmartActionMotion();SavePreferences();clock.Stop(); CancelProcess(); previewCts?.Cancel();tilesCts?.Cancel();exportCts?.Cancel();mixer?.Dispose(); player.Close(); }; }
    private void Pick(string path) { using var trace=HubPerformanceTrace.Measure("import.ui");if(analyzerRunning||isBusy||preparingExport||running != null || !File.Exists(path) || !new[]{".wav",".mp3",".flac"}.Contains(Path.GetExtension(path).ToLowerInvariant())) return; HubPerformanceTrace.Mark("import.begin");ClearVisibleSession();input=path;smartActionPending=true;InputLabel.Text=Path.GetFileName(path); Progress.Value=0;progressValue=0;Percent.Text="0%";TimerLabel.Text="";Status.Text=T("Ready","Pronto","Listo","Pronto");Stems.SelectedIndex=-1;SelectPreview(path); }
    private void ImportClick(object s,RoutedEventArgs e) { if(isBusy||preparingExport||analyzerRunning)return;var d=new OpenFileDialog{Title=T("Import audio","Importa audio","Importar audio","Importar áudio"),Filter=T("Audio files","File audio","Archivos de audio","Ficheiros de áudio")+"|*.wav;*.mp3;*.flac"}; if(d.ShowDialog()==true) Pick(d.FileName); }
    private void FileDragOver(object s,DragEventArgs e) { e.Effects=!analyzerRunning&&!isBusy&&!preparingExport&&!internalDrag&&running==null&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true; }
    private void FileDrop(object s,DragEventArgs e) { e.Handled=true;if(internalDrag)return;if(e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length>0&&!sessions.SelectMany(q=>q.Paths).Any(p=>string.Equals(p,f[0],StringComparison.OrdinalIgnoreCase))) Pick(f[0]); }
    private void SetBusy(bool busy) { isBusy=busy;RefreshActionAvailability();UpdateExportButtons();Progress.IsIndeterminate=false; Wave.Processing=busy; Particles.Paused=busy||SettingsOverlay.Visibility==Visibility.Visible; Wave.Profile=busy?Math.Min(GraphicsProfile,1):GraphicsProfile; if(busy){LiquidHover.ClearAll(this);tilesCts?.Cancel();var pending=exportCts;exportCts=null;pending?.Cancel();preparingExport=false;SetExportProgress(0,0,false);ExportStatus.Text="";UpdateExportButtons();}ApplyEffects(); if(busy){processClock.Restart();phaseClock.Reset();phase="loading";progressValue=0;Progress.Value=0;Percent.Text="0%";lastActualDevice=null;ShowProgressPanel(SeparationProgressPanel);ShowProgressPanel(TimerLabel);RefreshDeviceStatus();RefreshSeparationTimer();RefreshTaskbarProgress();}else{processClock.Stop();Wave.Processing=false;RefreshSeparationTimer();RefreshDeviceStatus();if(progressValue==100){FadeCompletedProgress(SeparationProgressPanel);FadeCompletedProgress(TimerLabel);}else{HideProgressPanel(SeparationProgressPanel);HideProgressPanel(TimerLabel);}} }
    private async void StartClick(object s,RoutedEventArgs e)
    {
        if(analyzerRunning||isBusy||preparingExport||running!=null) return;
        smartActionPending=false;RefreshSmartAction();
        if(input==null){Status.Text=T("Import audio first.","Importa prima un audio.","Importa audio primero.","Importe áudio primeiro.");return;}
        if(!File.Exists(Engine)||!File.Exists(Path.Combine(AppContext.BaseDirectory,"run_scnet.py"))||!File.Exists(Path.Combine(Cache,"identity.json"))||!File.Exists(Path.Combine(Cache,"scnet-large.th"))||!File.Exists(Path.Combine(Cache,"config.yaml"))||!File.Exists(Path.Combine(AppContext.BaseDirectory,"engine","scnet-source","scnet","SCNet.py"))){Status.Text=T("Verified SCNet engine or model is missing.","Motore SCNet o modello verificato mancante.","Motor SCNet o modelo verificado ausente.","Motor SCNet ou modelo verificado em falta.");return;}
        string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"DJ RUSSO","Vocal Remover X",Path.GetFileNameWithoutExtension(input)+"_"+Guid.NewGuid().ToString("N")[..8]);
        bool two=Mode.SelectedIndex==0;
        var info=new ProcessStartInfo(Engine){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=AppContext.BaseDirectory};
        info.Environment["PATH"]=Path.Combine(AppContext.BaseDirectory,"engine")+Path.PathSeparator+Environment.GetEnvironmentVariable("PATH"); info.Environment["PYTHONUTF8"]="1";
        foreach(var arg in new[]{Path.Combine(AppContext.BaseDirectory,"run_scnet.py"),"--model-dir",Cache,"--source-dir",Path.Combine(AppContext.BaseDirectory,"engine","scnet-source"),"-o",folder})info.ArgumentList.Add(arg);
        if(two){info.ArgumentList.Add("--two-stems");info.ArgumentList.Add("vocals");}
        if(Device.SelectedIndex>0){info.ArgumentList.Add("-d");info.ArgumentList.Add(Device.SelectedIndex==1?"cpu":"cuda");}
        info.ArgumentList.Add("--");info.ArgumentList.Add(input);
        StopPlayback(); Stems.SelectedIndex=-1; SelectPreview(input); cancelled=false; Progress.Value=0; SetBusy(true); Status.Text=T("Separating audio…","Separazione audio…","Separando audio…","Separando áudio…");
        var log=new System.Text.StringBuilder();
        try {
            Directory.CreateDirectory(folder);processingOutput=folder;RefreshActionAvailability();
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
            var session=new StemSession(folder,results.Select(f=>f!).ToArray(),Path.GetFileNameWithoutExtension(input)+" · "+results.Length+" STEM",input);sessions.Add(session);SaveHistory();History.Items.Add(session);History.Visibility=Visibility.Visible;switchingHistory=true;try{History.SelectedItem=session;}finally{switchingHistory=false;}ShowSession(session);Progress.Value=100;progressValue=100;Percent.Text="100%";Wave.Complete();ClickParticles.Completion(Wave);Status.Text=CompletedText(results.Length);
        } catch(Exception ex){Status.Text=ex.Message;}
        finally{running=null;processingOutput=null;SetBusy(false);if(Stems.Items.Count>0)LoadTilePeaks();RefreshExport();}
    }
    private void CancelProcess(){cancelled=true;try{if(running is {HasExited:false})running.Kill(entireProcessTree:true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
    private void CancelClick(object s,RoutedEventArgs e){CancelProcess();RefreshActionAvailability();}
    private void PreviewClick(object s,RoutedEventArgs e){try{if(playing){if(mixMode)mixer?.Pause();else player.Pause();playing=false;}else if(mixMode&&mixer!=null){mixer.Play();playing=true;}else if(previewPath!=null){playing=true;if(!playerOpened){playerOpened=true;mediaReady=false;player.Open(new Uri(previewPath));}else if(mediaReady)player.Play();}RefreshPlay();}catch(Exception ex){playing=false;RefreshPlay();Status.Text=ex.Message;}}
    private void StopClick(object s,RoutedEventArgs e)=>StopPlayback();
    private string? ActiveOutput=>isBusy?processingOutput:output;
    private void OpenOutputClick(object s,RoutedEventArgs e){var folder=ActiveOutput;if(folder==null||!Directory.Exists(folder))return;try{Process.Start(new ProcessStartInfo(folder){UseShellExecute=true});}catch(Exception ex){Status.Text=ex.Message;}}



    private int lang;
    internal int GraphicsProfile => Graphics?.SelectedIndex is int n && n>=0?n:2;
    internal bool GraphicsActive=>IsVisible&&WindowState!=WindowState.Minimized; internal bool GraphicsMotionActive=>GraphicsActive&&!loadingWave&&!resizingWindow&&!(Wave?.Interacting??false); internal bool IsSeparating=>isBusy; internal double LiquidHoverIntensity => GraphicsProfile==0?0:Math.Clamp(glassIntensity/100*(isBusy||loadingWave?.12:GraphicsProfile==2?.85:.58),0,1);
    internal bool LiquidHoverLightTheme=>false;
    internal void NoteSeasonalHover(){long now=Environment.TickCount64;if(now-lastHoverWake<50)return;lastHoverWake=now;if(!loadingWave&&!isBusy&&GraphicsProfile!=0&&particleIntensity>0)Particles?.Wake();}
    private string CompletedText(int count)=>T("Done · ","Completato · ","Listo · ","Concluído · ")+count+T(" stems"," stem"," pistas"," faixas");
    private string T(string en,string it,string es,string pt)=>new[]{en,it,es,pt}[Math.Clamp(lang,0,3)];
    private static string Preferences=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJ Russo","Vocal Remover X","settings.txt");
    private void LoadPreferences(){
      var prefs=UserPreferences.Load(Preferences);
      LanguageSelector.SelectedIndex=prefs.Language;lang=prefs.Language;Graphics.SelectedIndex=prefs.Graphics;
      ParticleAmount.Value=prefs.Particles;GlassAmount.Value=prefs.Glass;
      particleIntensity=ParticleAmount.Value;glassIntensity=GlassAmount.Value;
      ApplyEffects();ApplyLanguage();Particles.Profile=GraphicsProfile;Wave.Profile=GraphicsProfile;
    }
    private void SavePreferences(){if(!settingsReady||analyzerRunning)return;try{new UserPreferences(lang,GraphicsProfile,particleIntensity,glassIntensity).Save(Preferences);}catch(Exception ex){Debug.WriteLine(ex);}}
    private void LanguageChanged(object s,SelectionChangedEventArgs e){if(LanguageSelector==null||SettingsClose==null)return;lang=Math.Max(0,LanguageSelector.SelectedIndex);ApplyLanguage();SavePreferences();}
    private void ApplyLanguage(){if(SettingsClose==null)return;lang=Math.Max(0,LanguageSelector.SelectedIndex);
      Tagline.Text=T("LOCAL AI STEM SEPARATION","SEPARAZIONE STEM AI LOCALE","SEPARACIÓN STEM IA LOCAL","SEPARAÇÃO STEM IA LOCAL");
      ImportButton.Content=T("IMPORT AUDIO","IMPORTA AUDIO","IMPORTAR AUDIO","IMPORTAR ÁUDIO");
      if(input==null)InputLabel.Text=T("Drop WAV, MP3 or FLAC here","Trascina WAV, MP3 o FLAC","Suelta WAV, MP3 o FLAC","Solte WAV, MP3 ou FLAC");
      ModeLabel.Text=T("MODE","MODALITÀ","MODO","MODO");DeviceLabel.Text=T("DEVICE","DISPOSITIVO","DISPOSITIVO","DISPOSITIVO");
      ((ComboBoxItem)Mode.Items[0]).Content=T("2 · Vocals + instrumental","2 · Voce e strumentale","2 · Voz e instrumental","2 · Voz e instrumental");
      ((ComboBoxItem)Mode.Items[1]).Content=T("4 · Multitrack separation","4 · Separazione multitraccia","4 · Separación multipista","4 · Separação multipista");
      StartButton.Content=T("SEPARATE AUDIO","SEPARA AUDIO","SEPARAR AUDIO","SEPARAR ÁUDIO");CancelButton.Content=T("CANCEL","ANNULLA","CANCELAR","CANCELAR");
      OutputLabel.Text=T("EXTRACTED STEMS","STEM ESTRATTI","PISTAS EXTRAÍDAS","FAIXAS EXTRAÍDAS"); DragHint.Text=T("Click to preview · Drag to DAW or folder","Clicca per ascoltare · Trascina nella DAW o in una cartella","Pulsa para escuchar · Arrastra a DAW o carpeta","Clique para ouvir · Arraste para DAW ou pasta"); DragAll.Content=T("DRAG ALL","TRASCINA TUTTI","ARRASTRAR TODO","ARRASTAR TUDO");History.ToolTip=T("Previous separations","Separazioni precedenti","Separaciones anteriores","Separações anteriores");MuteButton.ToolTip=T("Mute / unmute","Attiva / disattiva audio","Silenciar / activar","Silenciar / ativar");Volume.ToolTip=T("Volume","Volume","Volumen","Volume");UpdateHints();foreach(var si in Stems.Items.OfType<StemItem>()){si.Label=MakeStem(si.FullName).Label;TranslateStem(si);}
      RefreshPlay();ExportLabel.Text=T("FORMAT","FORMATO","FORMATO","FORMATO");SaveStem.Content=T("SAVE","SALVA","GUARDAR","SALVAR");ExportFormat.ToolTip=T("Choose WAV, MP3, FLAC or offline MIDI AI.","Scegli WAV, MP3, FLAC o MIDI AI offline.","Elige WAV, MP3, FLAC o MIDI IA sin conexión.","Escolha WAV, MP3, FLAC ou MIDI IA offline.");RemoveInput.ToolTip=T("Remove imported audio","Rimuovi audio importato","Quitar audio importado","Remover áudio importado");MixButton.ToolTip=T("Play all stems together","Ascolta tutti gli stem insieme","Escuchar todas las pistas juntas","Ouvir todas as faixas juntas");ZoomReset.ToolTip=T("Reset zoom","Ripristina zoom","Restablecer zoom","Redefinir zoom");Wave.HoverHint=T("Mouse wheel: zoom · Double-click: reset","Rotellina: zoom · Doppio clic: ripristina","Rueda: zoom · Doble clic: restablecer","Roda: zoom · Duplo clique: redefinir");if(WavePanBar!=null){var panTip=T("Scroll the zoomed waveform","Scorri la waveform ingrandita","Desplazar la onda ampliada","Percorrer a onda ampliada");WavePanBar.ToolTip=panTip;System.Windows.Automation.AutomationProperties.SetName(WavePanBar,panTip);}OriginalButton.Content=T("PLAY ORIGINAL","ASCOLTA ORIGINALE","OÍR ORIGINAL","OUVIR ORIGINAL");OriginalButton.ToolTip=T("Return to the unseparated original audio","Torna alla traccia originale non separata","Volver al audio original sin separar","Voltar ao áudio original sem separar");SettingsButton.ToolTip=T("Settings","Impostazioni","Ajustes","Configurações");StopButton.Content=T("STOP","STOP","DETENER","PARAR");OutputButton.Content=T("OUTPUT FOLDER","CARTELLA OUTPUT","CARPETA DE SALIDA","PASTA DE SAÍDA");OutputButton.ToolTip=T("Open output folder","Apri cartella output","Abrir carpeta de salida","Abrir pasta de saída");SaveStem.ToolTip=T("Save selected stem in chosen format","Salva lo stem selezionato nel formato scelto","Guardar pista en el formato elegido","Salvar faixa no formato escolhido");DragAll.ToolTip=T("Drag all prepared stems","Trascina tutti gli stem pronti","Arrastrar todas las pistas listas","Arrastar todas as faixas prontas");AiGlyph.ToolTip=T("Local AI processing","Elaborazione AI locale","Procesamiento IA local","Processamento IA local");RefreshSource();
      AnalyzerButton.Content=T("PERFORMANCE ANALYZER","ANALISI PRESTAZIONI","ANALIZADOR DE RENDIMIENTO","ANALISADOR DE DESEMPENHO");AnalyzerButton.ToolTip=T("Measure waveform and graphics lag","Misura i lag di waveform ed effetti","Mide la latencia de onda y efectos","Mede a latência da onda e efeitos");((ComboBoxItem)Graphics.Items[1]).Content=T("Balanced Liquid Glass","Liquid Glass bilanciato","Liquid Glass equilibrado","Liquid Glass equilibrado");((ComboBoxItem)Graphics.Items[2]).Content=T("Ultra Liquid Glass","Liquid Glass Ultra","Liquid Glass Ultra","Liquid Glass Ultra");((ComboBoxItem)Device.Items[0]).Content=T("Auto","Auto","Automático","Automático");((ComboBoxItem)ExportFormat.Items[3]).Content=T("MIDI AI","MIDI AI","MIDI IA","MIDI IA");MidiPreviewButton.ToolTip=T("Preview MIDI notes, tempo and quantization","Anteprima note MIDI, tempo e quantizzazione","Vista previa MIDI, tempo y cuantización","Prévia MIDI, tempo e quantização");Wave.Placeholder=T("WAVEFORM","FORMA D’ONDA","FORMA DE ONDA","FORMA DE ONDA");RefreshDeviceStatus();WaveTitle.Text=mixMode?T("Stem mix · reference waveform","Mix degli stem · waveform di riferimento","Mezcla · onda de referencia","Mix · onda de referência"):Stems.SelectedItem is StemItem current?current.Label:T("Original audio","Audio originale","Audio original","Áudio original");MixButton.Content=T("MIX","MIX","MEZCLA","MIX");UpdateResponsiveLayout();if(settingsReady&&!preparingExport)RefreshExportLabel();SettingsTitle.Text=T("SETTINGS","IMPOSTAZIONI","AJUSTES","CONFIGURAÇÕES");LanguageLabel.Text=T("Language","Lingua","Idioma","Idioma");EffectsLabel.Text=T("Graphics profile","Profilo grafico","Perfil gráfico","Perfil gráfico");SettingsClose.Content=T("DONE","FATTO","LISTO","CONCLUÍDO");if(running==null&&progressValue==0)Status.Text=T("Ready","Pronto","Listo","Pronto");else if(!isBusy&&progressValue==100){Status.Text=CompletedText(Stems.Items.Count);RefreshSeparationTimer();}
    }
    private void GraphicsChanged(object s,SelectionChangedEventArgs e){if(Particles==null||Graphics==null||SettingsClose==null)return;Particles.Profile=GraphicsProfile;Wave.Profile=isBusy?Math.Min(GraphicsProfile,1):GraphicsProfile;RefreshSmartAction();SavePreferences();}
    private void SettingsClick(object s,RoutedEventArgs e){if(analyzerRunning)return;SettingsOverlay.Visibility=Visibility.Visible;Surface.IsEnabled=false;RefreshSmartAction();Surface.Effect=GraphicsProfile==0||isBusy?null:new System.Windows.Media.Effects.BlurEffect{Radius=6};Particles.Paused=true; var a=new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames();foreach(var pair in new[]{(0,.92),(140,1.035),(260,.99),(360,1.0)})a.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(pair.Item2,System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(pair.Item1))));SettingsScale.BeginAnimation(ScaleTransform.ScaleXProperty,a);SettingsScale.BeginAnimation(ScaleTransform.ScaleYProperty,a);}
    private void SettingsCloseClick(object s,RoutedEventArgs e){SettingsOverlay.Visibility=Visibility.Collapsed;Surface.IsEnabled=true;Surface.Effect=null;ApplyEffects();SavePreferences();}
    private void TitleDrag(object s,MouseButtonEventArgs e){if(e.OriginalSource is DependencyObject d){for(var p=d;p!=null;p=VisualTreeHelper.GetParent(p)){if(p is Button)return;if(p is DockPanel)break;}}if(e.ClickCount==2){MaxClick(s,e);return;}if(e.LeftButton==MouseButtonState.Pressed&&WindowState==WindowState.Normal)DragMove();}
    private void MinClick(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    private void MaxClick(object s,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    private void CloseClick(object s,RoutedEventArgs e)=>Close();

    private readonly System.Windows.Threading.DispatcherTimer clock=new(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(100)};
    private readonly Stopwatch processClock=new(),phaseClock=new();
    private double progressValue; private string phase=""; private string? previewPath; private bool mediaReady; private CancellationTokenSource? previewCts;
    private void HandleEngine(string line,Process owner){
      if(running!=owner||cancelled)return;
      if(line.StartsWith("VX:DEVICE:")){lastActualDevice=line[10..].Trim().ToUpperInvariant();RefreshDeviceStatus();return;}
      if(line.StartsWith("VX:STAGE:")){var next=line[9..].Trim();if(next=="separating"&&!phaseClock.IsRunning)phaseClock.Restart();phase=next;Status.Text=phase switch{"decode"=>T("Decoding audio…","Decodifica audio…","Decodificando audio…","Decodificando áudio…"),"model"=>T("Loading AI model…","Caricamento modello AI…","Cargando modelo IA…","Carregando modelo IA…"),"separating"=>T("Separating stems…","Separazione stem…","Separando stems…","Separando stems…"),"saving"=>T("Saving output…","Salvataggio tracce…","Guardando pistas…","Salvando faixas…"),_=>T("Preparing AI…","Preparazione AI…","Preparando IA…","Preparando IA…")};RefreshTaskbarProgress();RefreshSeparationTimer();return;}
      // SCNet emits per-window percentage progress.
      var m=System.Text.RegularExpressions.Regex.Match(line,@"(\d{1,3})\s*%\s*\|");
      if(m.Success&&int.TryParse(m.Groups[1].Value,out int value)){
        if(!phaseClock.IsRunning)phaseClock.Restart();phase="separating";
        progressValue=Math.Max(progressValue,Math.Clamp(value,0,99));Progress.Value=progressValue;Percent.Text=$"{progressValue:0}%";Wave.ScanProgress=progressValue/100;
        RefreshTaskbarProgress();RefreshSeparationTimer();
      }
    }
    private static string TimeText(double seconds)=>TimeSpan.FromSeconds(Math.Clamp(seconds,0,359999)).ToString(seconds>=3600?@"hh\:mm\:ss":@"mm\:ss");
    private void TickUi(){using var trace=HubPerformanceTrace.Measure("player.ui.tick");RefreshSmartAction();if(WindowState==WindowState.Minimized)return;
      if(processClock.IsRunning)RefreshSeparationTimer();if(preparingExport)RefreshExportTimer();
      if(!playing||waveSeeking)return;if(mixMode&&mixer!=null){var d=mixer.Duration;var pos=mixer.Position;Wave.Playhead=d>0?Math.Clamp(pos/d,0,1):0;SetText(PlaybackTime,TimeText(pos)+" / "+TimeText(d));if(playing&&!mixer.Playing){playing=false;RefreshPlay();}}else if(mediaReady&&player.NaturalDuration.HasTimeSpan){var d=player.NaturalDuration.TimeSpan.TotalSeconds;var pos=player.Position.TotalSeconds;Wave.Playhead=d>0?Math.Clamp(pos/d,0,1):0;SetText(PlaybackTime,TimeText(pos)+" / "+TimeText(d));}
    }
    private void StemSelected(object s,SelectionChangedEventArgs e){if(Stems.SelectedItem is StemItem f)SelectPreview(f.FullName);UpdateExportButtons();RefreshActionAvailability();}
    private void OriginalClick(object s,RoutedEventArgs e){var original=input??(History.SelectedItem as StemSession)?.Original;if(original==null||!File.Exists(original))return;Stems.SelectedIndex=-1;SelectPreview(original);if(!playing)PreviewClick(s,e);RefreshSource();}
    
    private void VolumeChanged(object s,RoutedPropertyChangedEventArgs<double> e){player.Volume=e.NewValue;if(mixer!=null)mixer.Master=(float)e.NewValue;if(VolumeText!=null)VolumeText.Text=$"{e.NewValue:P0}";if(VolumeGlyph!=null)VolumeGlyph.Data=(Geometry)FindResource(e.NewValue==0?"MuteGeometry":"VolumeGeometry");}
    private bool waveSeeking;
    private void SeekWave(object s,MouseButtonEventArgs e){if(isBusy||Wave.ActualWidth<=0||!Wave.HasPeaks)return;if(e.ClickCount==2){Wave.ResetZoom();return;}waveSeeking=true;Wave.CaptureMouse();SeekWavePosition(e.GetPosition(Wave).X);e.Handled=true;}
    private void SeekWaveMove(object s,MouseEventArgs e){if(waveSeeking&&e.LeftButton==MouseButtonState.Pressed)SeekWavePosition(e.GetPosition(Wave).X);}
    private void SeekWaveUp(object s,MouseButtonEventArgs e){if(!waveSeeking)return;SeekWavePosition(e.GetPosition(Wave).X);waveSeeking=false;Wave.ReleaseMouseCapture();e.Handled=true;}
    private void SeekWavePosition(double x){double fraction=Wave.FractionAt(x);if(mixMode&&mixer!=null)mixer.Seek(fraction*mixer.Duration);else if(previewPath!=null){pendingSeek=fraction*Wave.Duration;if(mediaReady)player.Position=TimeSpan.FromSeconds(pendingSeek);}Wave.Playhead=fraction;SetText(PlaybackTime,TimeText(fraction*Wave.Duration)+" / "+TimeText(Wave.Duration));RefreshActionAvailability();}

    private async void SelectPreview(string path){
      if(path==previewPath&&!mixMode)return;StopPlayback();mixMode=false;previewPath=path;mediaReady=false;playerOpened=false;pendingSeek=0;player.Close();WaveTitle.Text=string.Equals(input,path,StringComparison.OrdinalIgnoreCase)?T("Original audio","Audio originale","Audio original","Áudio original"):Stems.Items.OfType<StemItem>().FirstOrDefault(f=>f.FullName==path)?.Label??Path.GetFileName(path);Wave.SetPeaks(Array.Empty<float>());Wave.Duration=0;Wave.ResetZoom();Wave.Playhead=0;PlaybackTime.Text="00:00 / 00:00";RefreshSource();
      previewCts?.Cancel();if(peakCache.TryGetValue(path,out var cached)){Wave.SetPeaks(cached);RefreshActionAvailability();if(durations.TryGetValue(path,out double d)){Wave.Duration=d;SetText(PlaybackTime,"00:00 / "+TimeText(d));}loadingWave=false;ApplyEffects();RefreshActionAvailability();return;}var cts=new CancellationTokenSource();previewCts=cts;loadingWave=true;RefreshActionAvailability();HubPerformanceTrace.Mark("wave.load.begin");LiquidHover.ClearAll(this);ClickParticles.ClearTransient();ApplyEffects();
      try{var peaks=await Task.Run(()=>ReadPeaks(path,cts.Token));if(!cts.IsCancellationRequested&&previewPath==path&&!mixMode){HubPerformanceTrace.Mark("wave.load.complete");CachePeaks(path,peaks.Peaks);durations[path]=peaks.Duration;Wave.SetPeaks(peaks.Peaks);RefreshActionAvailability();Wave.Duration=peaks.Duration;SetText(PlaybackTime,"00:00 / "+TimeText(peaks.Duration));}}catch(OperationCanceledException){}catch(Exception ex){if(!cts.IsCancellationRequested&&running==null)Status.Text=ex.Message;}finally{if(previewCts==cts){previewCts=null;loadingWave=false;ApplyEffects();RefreshActionAvailability();}cts.Dispose();}
    }
    private sealed record PeakData(float[] Peaks,double Duration);
    private static readonly SemaphoreSlim DecoderGate=new(1,1);
    private static async Task<PeakData> ReadPeaks(string path,CancellationToken token){using var trace=HubPerformanceTrace.Measure("wave.decode");
      await DecoderGate.WaitAsync(token).ConfigureAwait(false);try{string bin=Path.Combine(AppContext.BaseDirectory,"engine","Lib","site-packages","imageio_ffmpeg","binaries");string ff=Directory.GetFiles(bin,"*.exe").First();var si=new ProcessStartInfo(ff){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(string a in new[]{"-nostdin","-v","error","-threads","1","-i",path,"-ac","1","-ar","8000","-f","s16le","pipe:1"})si.ArgumentList.Add(a);
      using var p=Process.Start(si)??throw new InvalidOperationException("Waveform decoder unavailable");try{p.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}using var registration=token.Register(()=>{try{if(!p.HasExited)p.Kill(true);}catch{}});var errors=p.StandardError.ReadToEndAsync();var stream=p.StandardOutput.BaseStream;var buf=new byte[32768];var blocks=new List<float>();int count=0;float max=0;int pending=-1;
      while(true){int n=await stream.ReadAsync(buf.AsMemory(),token).ConfigureAwait(false);if(n==0)break;for(int i=0;i<n;i++){if(pending<0){pending=buf[i];continue;}short sample=unchecked((short)(pending|(buf[i]<<8)));pending=-1;max=Math.Max(max,Math.Abs((int)sample)/32768f);if(++count==100){blocks.Add(max);count=0;max=0;}}}
      double duration=(blocks.Count*100d+count)/8000;if(count>0)blocks.Add(max);await p.WaitForExitAsync(token).ConfigureAwait(false);if(p.ExitCode!=0)throw new InvalidOperationException(await errors.ConfigureAwait(false));if(blocks.Count<=12000)return new PeakData(blocks.ToArray(),duration);var result=new float[12000];for(int i=0;i<blocks.Count;i++){int j=(int)((long)i*12000/blocks.Count);result[j]=Math.Max(result[j],blocks[i]);}return new PeakData(result,duration);}finally{DecoderGate.Release();}
    }

    public sealed class StemItem:System.ComponentModel.INotifyPropertyChanged{public string FullName{get;}public string Name{get;}public Geometry Glyph{get;}public Brush Ink{get;}private string label;private float[] peaks=Array.Empty<float>();private double gain=1;private bool solo,muted;public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;private void Notify([System.Runtime.CompilerServices.CallerMemberName]string? n=null)=>PropertyChanged?.Invoke(this,new(n));public string Label{get=>label;set{label=value;Notify();}}public float[] Peaks{get=>peaks;set{peaks=value;Notify();}}private bool exportReady;private string exportName="";public bool ExportReady{get=>exportReady;set{if(exportReady==value)return;exportReady=value;Notify();}}public string ExportName{get=>string.IsNullOrEmpty(exportName)?Name:exportName;set{if(exportName==value)return;exportName=value;Notify();}}private string soloTip="Solo",muteTip="Mute",gainTip="Stem volume",dragTip="Drag file to DAW or folder";public string DragTip{get=>dragTip;set{dragTip=value;Notify();}}public string SoloTip{get=>soloTip;set{soloTip=value;Notify();}}public string MuteTip{get=>muteTip;set{muteTip=value;Notify();}}public string GainTip{get=>gainTip;set{gainTip=value;Notify();}}public string GainText=>gain.ToString("P0",System.Globalization.CultureInfo.CurrentCulture);public double Gain{get=>gain;set{gain=value;Notify();Notify(nameof(GainText));}}public bool Solo{get=>solo;set{solo=value;Notify();}}public bool Muted{get=>muted;set{muted=value;Notify();}}public StemItem(string path,string name,string text,Geometry glyph,Brush ink){FullName=path;Name=name;label=text;Glyph=glyph;Ink=ink;}}
    private StemItem MakeStem(string path){string n=Path.GetFileNameWithoutExtension(path);var (label,shape,color)=n switch{
      "vocals"=>(T("Vocals","Voce","Voz","Voz"),"M9,3 Q12,0 15,3 V12 Q12,16 9,12 Z M5,10 V12 Q12,23 19,12 V10 M12,19 V23 M8,23 H16","#C68AFF"),
      "drums"=>(T("Drums","Batteria","Batería","Bateria"),"M3,7 A9,4 0 1 0 21,7 A9,4 0 1 0 3,7 M3,7 V17 Q12,24 21,17 V7 M5,1 L18,7 M19,1 L6,7","#78EDFF"),
      "bass"=>(T("Bass","Basso","Bajo","Baixo"),"M4,14 Q0,18 5,22 Q10,24 13,18 L12,14 22,4 19,1 9,11 Q7,9 4,14 Z M7,16 L10,19","#72E5AF"),
      "no_vocals"=>(T("Instrumental","Strumentale","Instrumental","Instrumental"),"M8,3 V18 Q1,16 2,21 Q5,24 8,20 M8,3 L21,1 V15 Q14,13 15,18 Q18,21 21,17","#7EEAFF"),
      _=>(T("Other instruments","Altri strumenti","Otros instrumentos","Outros instrumentos"),"M2,3 H22 V21 H2 Z M7,3 V21 M12,3 V21 M17,3 V21 M5,3 V12 M10,3 V12 M15,3 V12","#F3CF84")};
      var g=Geometry.Parse(shape);g.Freeze();var b=(SolidColorBrush)new BrushConverter().ConvertFromString(color)!;b.Freeze();var item=new StemItem(path,Path.GetFileName(path),label,g,b);TranslateStem(item);return item;
    }


    private void MuteClick(object s,RoutedEventArgs e){if(Volume.Value>0){lastVolume=Volume.Value;Volume.Value=0;}else Volume.Value=lastVolume>0?lastVolume:.8;}
    private void ModeChanged(object s,SelectionChangedEventArgs e)=>UpdateHints();
    private void UpdateHints(){if(ModeHint==null||DeviceHint==null||Mode==null||Device==null)return;
      ModeHint.Text=Mode.SelectedIndex==1?T("4 WAV files: vocals, drums, bass and other instruments. Ideal for remixes.","4 file WAV: voce, batteria, basso e altri strumenti. Ideale per remix.","4 WAV: voz, batería, bajo y otros instrumentos. Ideal para remixes.","4 WAV: voz, bateria, baixo e outros instrumentos. Ideal para remixes."):T("2 WAV files: isolated vocals and instrumental backing. Ideal for acapella and karaoke.","2 file WAV: voce isolata e base musicale. Ideale per acapella e karaoke.","2 WAV: voz aislada y base instrumental. Ideal para acapella y karaoke.","2 WAV: voz isolada e base instrumental. Ideal para acapella e karaokê.");
      DeviceHint.Text=Device.SelectedIndex switch{1=>T("CPU: processor only; may take longer.","CPU: solo processore; può richiedere più tempo.","CPU: solo procesador; puede tardar más.","CPU: apenas processador; pode demorar mais."),2=>T("NVIDIA CUDA: compatible NVIDIA GPU required.","NVIDIA CUDA: richiede una GPU NVIDIA compatibile.","NVIDIA CUDA: requiere GPU NVIDIA compatible.","NVIDIA CUDA: requer GPU NVIDIA compatível."),_=>T("Auto: NVIDIA CUDA when available, otherwise CPU.","Auto: NVIDIA CUDA se disponibile, altrimenti CPU.","Auto: NVIDIA CUDA si disponible, de lo contrario CPU.","Auto: NVIDIA CUDA quando disponível, senão CPU.")};Mode.ToolTip=ModeInfo.ToolTip=ModeHint.Text;Device.ToolTip=DeviceInfo.ToolTip=DeviceHint.Text;}

    public sealed record StemSession(string Folder,string[] Paths,string Label,string? Original=null);
    private void HistoryChanged(object s,SelectionChangedEventArgs e){if(!ReferenceEquals(e.Source,History))return;UpdateHistoryWidth();if(!switchingHistory&&!isBusy&&!preparingExport&&History.SelectedItem is StemSession q)ShowSession(q);}
    private void ShowSession(StemSession q){smartActionPending=false;RefreshSmartAction();switchingHistory=true;try{StopPlayback();mixer?.Dispose();mixer=null;mixMode=false;input=q.Original!=null&&File.Exists(q.Original)?q.Original:null;InputLabel.Text=input!=null?Path.GetFileName(input):T("Original file unavailable","File originale non disponibile","Archivo original no disponible","Arquivo original indisponível");Stems.Items.Clear();foreach(var path in q.Paths)if(File.Exists(path))Stems.Items.Add(MakeStem(path));output=q.Folder;Stems.SelectedIndex=Stems.Items.Count>0?0:-1;UpdateExportButtons();RefreshActionAvailability();DragHint.Visibility=Visibility.Collapsed;if(!isBusy)LoadTilePeaks();}finally{switchingHistory=false;}if(!isBusy)RefreshExport();}


    private void RefreshPlay(){if(PlayButton==null)return;RefreshActionAvailability();PlayButton.Tag=playing?"Pause":"Play";PlayButton.Content=playing?T("PAUSE","PAUSA","PAUSA","PAUSA"):T("PLAY","ASCOLTA","ESCUCHAR","OUVIR");if(WavePlayGlyph!=null&&WavePlayButton!=null){WavePlayGlyph.Data=(Geometry)FindResource(playing?"PauseGeometry":"PlayGeometry");var tip=playing?T("Pause","Pausa","Pausa","Pausa"):T("Play","Riproduci","Reproducir","Reproduzir");WavePlayButton.ToolTip=tip;System.Windows.Automation.AutomationProperties.SetName(WavePlayButton,tip);}}
    private void StopPlayback(){if(playerOpened)player.Stop();mixer?.Stop();playing=false;pendingSeek=0;Wave.Playhead=0;RefreshPlay();SetText(PlaybackTime,"00:00 / "+TimeText(Wave.Duration));}
    private void RemoveClick(object s,RoutedEventArgs e){if(isBusy||preparingExport||analyzerRunning)return;ClearVisibleSession();}
    private void ClearVisibleSession(){smartActionPending=false;RefreshSmartAction();using var trace=HubPerformanceTrace.Measure("session.clear");
      switchingHistory=true;
      try{
        StopPlayback();mixer?.Dispose();mixer=null;mixMode=false;
        var pendingPreview=previewCts;previewCts=null;pendingPreview?.Cancel();
        var pendingTiles=tilesCts;tilesCts=null;pendingTiles?.Cancel();
        var pendingExport=exportCts;exportCts=null;pendingExport?.Cancel();
        loadingWave=false;preparingExport=false;exportFiles.Clear();SetExportProgress(0,0,false);
        previewPath=null;input=null;output=null;mediaReady=false;playerOpened=false;pendingSeek=0;player.Close();
        ResetExportGesture();History.SelectedIndex=-1;Stems.SelectedIndex=-1;Stems.Items.Clear();
        RefreshActionAvailability();
        InputLabel.Text=T("Drop WAV, MP3 or FLAC here","Trascina WAV, MP3 o FLAC","Suelta WAV, MP3 o FLAC","Solte WAV, MP3 ou FLAC");
        Wave.SetPeaks(Array.Empty<float>());Wave.ResetZoom();Wave.Playhead=0;Wave.Duration=0;
        WaveTitle.Text=T("Original audio","Audio originale","Audio original","Áudio original");
        PlaybackTime.Text="00:00 / 00:00";Progress.Value=progressValue=0;Percent.Text="0%";processClock.Reset();phaseClock.Reset();lastActualDevice=null;HideProgressPanel(SeparationProgressPanel);HideProgressPanel(TimerLabel);TimerLabel.Text="";ExportStatus.Text="";
        LiveDevice.Text=T("LOCAL AI","AI LOCALE","IA LOCAL","IA LOCAL");Status.Text=T("Ready","Pronto","Listo","Pronto");
        UpdateExportButtons();RefreshSource();ApplyEffects();
      }finally{switchingHistory=false;}
    }
    private void ResetZoomClick(object s,RoutedEventArgs e)=>Wave.ResetZoom();
    private void SyncWavePan(){
      if(WavePanBar==null||Wave==null||syncingWavePan)return;
      syncingWavePan=true;try{
        var v=Wave.Viewport;double span=1/v.Zoom;
        var visibility=Wave.HasPeaks&&v.Zoom>1.00001?Visibility.Visible:Visibility.Collapsed;
        if(WavePanBar.Visibility!=visibility)WavePanBar.Visibility=visibility;
        if(MainWaveRow!=null){double minimum=visibility==Visibility.Visible?90:76;if(MainWaveRow.MinHeight!=minimum)MainWaveRow.MinHeight=minimum;}
        if(WavePanBar.ViewportSize!=span)WavePanBar.ViewportSize=span;
        double max=Math.Max(0,1-span);
        if(WavePanBar.Maximum!=max)WavePanBar.Maximum=max;
        WavePanBar.SmallChange=span*.05;WavePanBar.LargeChange=span*.85;
        if(Math.Abs(WavePanBar.Value-v.Offset)>1e-8)WavePanBar.Value=v.Offset;
      }finally{syncingWavePan=false;}
    }
    private void WavePanChanged(object s,RoutedPropertyChangedEventArgs<double> e){if(!syncingWavePan&&Wave!=null&&!isBusy&&!analyzerRunning&&WavePanBar?.Visibility==Visibility.Visible)Wave.PanTo(e.NewValue);}

    private void CachePeaks(string path,float[] data){if(peakCache.Count>=24&&!peakCache.ContainsKey(path)){var key=peakCache.Keys.First();peakCache.Remove(key);durations.Remove(key);}peakCache[path]=data;}
    private async void LoadTilePeaks(){tilesCts?.Cancel();var cts=new CancellationTokenSource();tilesCts=cts;var items=Stems.Items.OfType<StemItem>().ToArray();try{foreach(var item in items){if(cts.IsCancellationRequested)break;if(!peakCache.TryGetValue(item.FullName,out var a)){var decoded=await Task.Run(()=>ReadPeaks(item.FullName,cts.Token));if(cts.IsCancellationRequested)break;a=decoded.Peaks;CachePeaks(item.FullName,a);durations[item.FullName]=decoded.Duration;}item.Peaks=a;}}catch(OperationCanceledException){}catch{}finally{if(tilesCts==cts)tilesCts=null;cts.Dispose();}}
    private void MixClick(object s,RoutedEventArgs e){try{if(isBusy||Stems.Items.Count==0)return;StopPlayback();previewCts?.Cancel();mixer?.Dispose();mixer=new StemMixer(Stems.Items.OfType<StemItem>().ToArray());mixer.Master=(float)Volume.Value;mixMode=true;mediaReady=false;previewPath=null;playerOpened=false;player.Close();Stems.SelectedIndex=-1;RefreshSource();WaveTitle.Text=T("Stem mix · reference waveform","Mix degli stem · waveform di riferimento","Mezcla · onda de referencia","Mix · onda de referência");Wave.Duration=mixer.Duration;Wave.ResetZoom();var original=(History.SelectedItem as StemSession)?.Original;Wave.SetPeaks(original!=null&&peakCache.TryGetValue(original,out var reference)?reference:Array.Empty<float>());mixer.Play();playing=true;RefreshPlay();}catch(Exception ex){mixMode=false;playing=false;RefreshPlay();Status.Text=ex.Message;}}
    private void StemDoubleClick(object s,MouseButtonEventArgs e){if(e.OriginalSource is DependencyObject d){for(var p=d;p!=null;p=VisualTreeHelper.GetParent(p)){if(p is System.Windows.Controls.Primitives.ButtonBase or Slider)return;if(p is ListBoxItem)break;}}if(Stems.SelectedItem is StemItem f){SelectPreview(f.FullName);if(!playing)PreviewClick(s,e);}}
    private void MixControlChanged(object s,RoutedEventArgs e){}
    private void MixGainChanged(object s,RoutedPropertyChangedEventArgs<double> e){}
    private void EffectsChanged(object s,RoutedPropertyChangedEventArgs<double> e){if(ParticleAmount==null||GlassAmount==null||ParticleValue==null||GlassValue==null)return;particleIntensity=ParticleAmount.Value;glassIntensity=GlassAmount.Value;ApplyEffects();SavePreferences();}
    private void ApplyEffects(){ClickParticles.Intensity=particleIntensity*(isBusy||loadingWave?.4:1);if(ParticleValue!=null)ParticleValue.Text=$"{particleIntensity:0}%";if(GlassValue!=null)GlassValue.Text=$"{glassIntensity:0}%";if(Particles!=null){Particles.Intensity=particleIntensity;Particles.Reduced=isBusy||loadingWave||preparingExport||resizingWindow;Particles.Paused=resizingWindow||SettingsOverlay.Visibility==Visibility.Visible||Surface.Effect!=null;if(!Particles.Paused&&GraphicsProfile!=0&&particleIntensity>0)Particles.Wake();}RefreshSmartAction();}
    private static string HistoryPath=>Path.Combine(Path.GetDirectoryName(Preferences)!,"history.json");
    private void SaveHistory(){try{Directory.CreateDirectory(Path.GetDirectoryName(HistoryPath)!);var temp=HistoryPath+".tmp";File.WriteAllText(temp,System.Text.Json.JsonSerializer.Serialize(sessions.TakeLast(100)));File.Move(temp,HistoryPath,true);}catch{}}
    private void LoadHistory(){try{var a=System.Text.Json.JsonSerializer.Deserialize<List<StemSession>>(File.ReadAllText(HistoryPath));if(a==null)return;foreach(var q in a.Where(s=>s.Paths.Any(File.Exists)).TakeLast(100)){sessions.Add(q);History.Items.Add(q);}History.Visibility=sessions.Count>0?Visibility.Visible:Visibility.Collapsed;}catch{}}

    private static void SetText(TextBlock target,string text){if(target.Text!=text)target.Text=text;}
    private void TranslateStem(StemItem item){item.DragTip=T("Drag file to DAW or folder","Trascina il file nella DAW o in una cartella","Arrastra el archivo a la DAW o carpeta","Arraste o ficheiro para a DAW ou pasta");item.SoloTip=T("Solo this stem","Ascolta solo questo stem","Escuchar solo esta pista","Ouvir só esta faixa");item.MuteTip=T("Mute this stem","Silenzia questo stem","Silenciar esta pista","Silenciar esta faixa");item.GainTip=T("Stem volume","Volume dello stem","Volumen de pista","Volume da faixa");}
    private void RefreshActionAvailability(){
      if(StartButton==null||PlayButton==null||StopButton==null||Wave==null||ZoomReset==null||ExportFormat==null||Stems==null||OutputButton==null||AnalyzerButton==null||SettingsClose==null)return;
      bool idle=!isBusy&&!preparingExport, hasInput=input!=null&&File.Exists(input), hasStems=Stems.Items.Count>0;
      bool source=playing||(mixMode&&mixer!=null)||(previewPath!=null&&File.Exists(previewPath));
      ImportButton.IsEnabled=Mode.IsEnabled=Device.IsEnabled=idle;
      StartButton.IsEnabled=idle&&hasInput;RemoveInput.IsEnabled=idle&&(hasInput||hasStems);
      CancelButton.IsEnabled=isBusy&&!cancelled;CancelButton.Visibility=isBusy?Visibility.Visible:Visibility.Collapsed;
      History.IsEnabled=idle&&History.Items.Count>0;Stems.IsEnabled=!isBusy;
      MixButton.IsEnabled=!isBusy&&hasStems;ExportFormat.IsEnabled=!isBusy&&hasStems;
      PlayButton.IsEnabled=!isBusy&&source;StopButton.IsEnabled=!isBusy&&source&&(playing||Wave.Playhead>0||pendingSeek>0);
      var original=input??(History.SelectedItem as StemSession)?.Original;
      OriginalButton.IsEnabled=!isBusy&&original!=null&&File.Exists(original);
      ZoomReset.IsEnabled=!isBusy&&Wave.HasPeaks;AnalyzerButton.IsEnabled=idle&&!loadingWave&&!analyzerRunning;
      var folder=ActiveOutput;OutputButton.IsEnabled=folder!=null&&Directory.Exists(folder);
      RefreshTaskbarProgress();RefreshSmartAction();
    }
    private void RefreshTaskbarProgress(){
      var bar=TaskbarItemInfo;if(bar==null)return;
      if(isBusy){bar.ProgressState=progressValue>0?System.Windows.Shell.TaskbarItemProgressState.Normal:System.Windows.Shell.TaskbarItemProgressState.Indeterminate;bar.ProgressValue=Math.Clamp(progressValue/100,0,1);}
      else if(preparingExport){bar.ProgressState=exportTotal>0?System.Windows.Shell.TaskbarItemProgressState.Normal:System.Windows.Shell.TaskbarItemProgressState.Indeterminate;bar.ProgressValue=exportTotal>0?Math.Clamp((double)exportProcessed/exportTotal,0,1):0;}
      else {bar.ProgressState=System.Windows.Shell.TaskbarItemProgressState.None;bar.ProgressValue=0;}
    }
    private void RefreshSource(){if(OriginalButton==null)return;RefreshActionAvailability();var original=input??(History?.SelectedItem as StemSession)?.Original;bool active=!mixMode&&previewPath!=null&&string.Equals(previewPath,original,StringComparison.OrdinalIgnoreCase);OriginalButton.BorderBrush=(Brush)FindResource(active?"SecondaryBrush":"CardStrokeBrush");}
}
