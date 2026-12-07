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
    public MainWindow() { InitializeComponent(); LoadPreferences(); Closed += (_,_) => { CancelProcess(); player.Close(); }; }
    private void Pick(string path) { if(running != null || !File.Exists(path) || !new[]{".wav",".mp3",".flac"}.Contains(Path.GetExtension(path).ToLowerInvariant())) return; input=path; InputLabel.Text=Path.GetFileName(path); }
    private void ImportClick(object s,RoutedEventArgs e) { var d=new OpenFileDialog{Filter="Audio|*.wav;*.mp3;*.flac"}; if(d.ShowDialog()==true) Pick(d.FileName); }
    private void FileDragOver(object s,DragEventArgs e) { e.Effects=running==null&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true; }
    private void FileDrop(object s,DragEventArgs e) { if(e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length>0) Pick(f[0]); }
    private void SetBusy(bool busy) { StartButton.IsEnabled=ImportButton.IsEnabled=Mode.IsEnabled=Device.IsEnabled=!busy; CancelButton.IsEnabled=busy; Progress.IsIndeterminate=busy; }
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
        player.Close(); Stems.Items.Clear(); output=null; cancelled=false; Progress.Value=0; SetBusy(true); Status.Text=T("Separating audio…","Separazione audio…","Separando audio…","Separando áudio…");
        var log=new System.Text.StringBuilder();
        try {
            Directory.CreateDirectory(folder);
            using var p=new Process{StartInfo=info};
            p.ErrorDataReceived+=(_,a)=>{if(a.Data!=null)lock(log){if(log.Length>16000)log.Remove(0,8000);log.AppendLine(a.Data);}};
            p.OutputDataReceived+=(_,a)=>{if(a.Data!=null)lock(log){if(log.Length>16000)log.Remove(0,8000);log.AppendLine(a.Data);}};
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
            Stems.SelectedIndex=0;output=folder;Progress.Value=100;Status.Text=T("Done · ","Completato · ","Listo · ","Concluído · ")+results.Length+" STEM";
        } catch(Exception ex){Status.Text=ex.Message;}
        finally{running=null;SetBusy(false);}
    }
    private void CancelProcess(){cancelled=true;try{if(running is {HasExited:false})running.Kill(entireProcessTree:true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
    private void CancelClick(object s,RoutedEventArgs e)=>CancelProcess();
    private void PreviewClick(object s,RoutedEventArgs e){if(Stems.SelectedItem is FileInfo f){player.Open(new Uri(f.FullName));player.Play();}}
    private void StopClick(object s,RoutedEventArgs e)=>player.Stop();
    private void OpenOutputClick(object s,RoutedEventArgs e){if(output!=null)Process.Start(new ProcessStartInfo(output){UseShellExecute=true});}
    private void StemDown(object s,MouseButtonEventArgs e)=>dragOrigin=e.GetPosition(Stems);
    private void StemMove(object s,MouseEventArgs e){if(e.LeftButton!=MouseButtonState.Pressed||Stems.SelectedItem is not FileInfo f)return;var p=e.GetPosition(Stems);if(Math.Abs(p.X-dragOrigin.X)>SystemParameters.MinimumHorizontalDragDistance||Math.Abs(p.Y-dragOrigin.Y)>SystemParameters.MinimumVerticalDragDistance)DragDrop.DoDragDrop(Stems,new DataObject(DataFormats.FileDrop,new[]{f.FullName}),DragDropEffects.Copy);}

    private int lang;
    internal int GraphicsProfile => Graphics?.SelectedIndex is int n && n>=0?n:1;
    internal double LiquidHoverIntensity => GraphicsProfile==0?0:GraphicsProfile==2?.5:.25;
    internal bool LiquidHoverLightTheme=>false;
    internal void NoteSeasonalHover(){}
    private string T(string en,string it,string es,string pt)=>new[]{en,it,es,pt}[Math.Clamp(lang,0,3)];
    private static string Preferences=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJ Russo","Vocal Remover X","settings.txt");
    private void LoadPreferences(){try{var p=File.ReadAllLines(Preferences);LanguageSelector.SelectedIndex=Math.Clamp(int.Parse(p[0]),0,3);Graphics.SelectedIndex=Math.Clamp(int.Parse(p[1]),0,2);}catch{} ApplyLanguage();}
    private void SavePreferences(){try{Directory.CreateDirectory(Path.GetDirectoryName(Preferences)!);File.WriteAllLines(Preferences,new[]{lang.ToString(),GraphicsProfile.ToString()});}catch{}}
    private void LanguageChanged(object s,SelectionChangedEventArgs e){if(LanguageSelector==null||SettingsClose==null)return;lang=Math.Max(0,LanguageSelector.SelectedIndex);ApplyLanguage();SavePreferences();}
    private void ApplyLanguage(){if(SettingsClose==null)return;lang=Math.Max(0,LanguageSelector.SelectedIndex);
      Tagline.Text=T("LOCAL AI STEM SEPARATION","SEPARAZIONE STEM AI LOCALE","SEPARACIÓN STEM IA LOCAL","SEPARAÇÃO STEM IA LOCAL")+" / v0.1.3 TEST 2.2";
      ImportButton.Content=T("IMPORT AUDIO","IMPORTA AUDIO","IMPORTAR AUDIO","IMPORTAR ÁUDIO");
      if(input==null)InputLabel.Text=T("Drop WAV, MP3 or FLAC here","Trascina WAV, MP3 o FLAC","Suelta WAV, MP3 o FLAC","Solte WAV, MP3 ou FLAC");
      ModeLabel.Text="STEMS";DeviceLabel.Text=T("DEVICE","DISPOSITIVO","DISPOSITIVO","DISPOSITIVO");
      ((ComboBoxItem)Mode.Items[0]).Content=T("2 · Vocal / Instrumental","2 · Voce / Strumentale","2 · Voz / Instrumental","2 · Voz / Instrumental");
      ((ComboBoxItem)Mode.Items[1]).Content=T("4 · Full separation","4 · Separazione completa","4 · Separación completa","4 · Separação completa");
      StartButton.Content=T("SEPARATE AUDIO","SEPARA AUDIO","SEPARAR AUDIO","SEPARAR ÁUDIO");CancelButton.Content=T("CANCEL","ANNULLA","CANCELAR","CANCELAR");
      OutputLabel.Text=T("OUTPUT STEMS · SELECT TO PREVIEW","STEM GENERATI · SELEZIONA PER ASCOLTARE","STEMS · SELECCIONAR PARA ESCUCHAR","STEMS · SELECIONE PARA OUVIR");
      PlayButton.Content=T("PLAY","ASCOLTA","ESCUCHAR","OUVIR");StopButton.Content="STOP";OutputButton.Content=T("OPEN OUTPUT","APRI CARTELLA","ABRIR CARPETA","ABRIR PASTA");
      SettingsTitle.Text=T("SETTINGS","IMPOSTAZIONI","AJUSTES","CONFIGURAÇÕES");LanguageLabel.Text=T("Language","Lingua","Idioma","Idioma");EffectsLabel.Text=T("Graphics profile","Profilo grafico","Perfil gráfico","Perfil gráfico");SettingsClose.Content=T("DONE","FATTO","LISTO","CONCLUÍDO");if(running==null)Status.Text=T("Ready","Pronto","Listo","Pronto");
    }
    private void GraphicsChanged(object s,SelectionChangedEventArgs e){if(Particles==null||Graphics==null||SettingsClose==null)return;Particles.Profile=GraphicsProfile;SavePreferences();}
    private void SettingsClick(object s,RoutedEventArgs e){SettingsOverlay.Visibility=Visibility.Visible;Surface.IsEnabled=false;Surface.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=GraphicsProfile==0?0:8};Particles.Paused=true; var a=new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames();foreach(var pair in new[]{(0,.92),(140,1.035),(260,.99),(360,1.0)})a.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(pair.Item2,System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(pair.Item1))));SettingsScale.BeginAnimation(ScaleTransform.ScaleXProperty,a);SettingsScale.BeginAnimation(ScaleTransform.ScaleYProperty,a);}
    private void SettingsCloseClick(object s,RoutedEventArgs e){SettingsOverlay.Visibility=Visibility.Collapsed;Surface.IsEnabled=true;Surface.Effect=null;Particles.Paused=false;SavePreferences();}
    private void TitleDrag(object s,MouseButtonEventArgs e){if(e.OriginalSource is DependencyObject d){for(var p=d;p!=null;p=VisualTreeHelper.GetParent(p)){if(p is Button)return;if(p is DockPanel)break;}}if(e.ClickCount==2){MaxClick(s,e);return;}if(e.LeftButton==MouseButtonState.Pressed&&WindowState==WindowState.Normal)DragMove();}
    private void MinClick(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    private void MaxClick(object s,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    private void CloseClick(object s,RoutedEventArgs e)=>Close();
}
