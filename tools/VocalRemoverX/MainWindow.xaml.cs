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
    private static string Engine => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJ Russo","Vocal Remover X","engine","Scripts","python.exe");
    public MainWindow() { InitializeComponent(); Closed += (_,_) => { CancelProcess(); player.Close(); }; }
    private void Pick(string path) { if(running != null || !File.Exists(path) || !new[]{".wav",".mp3",".flac"}.Contains(Path.GetExtension(path).ToLowerInvariant())) return; input=path; InputLabel.Text=Path.GetFileName(path); }
    private void ImportClick(object s,RoutedEventArgs e) { var d=new OpenFileDialog{Filter="Audio|*.wav;*.mp3;*.flac"}; if(d.ShowDialog()==true) Pick(d.FileName); }
    private void FileDragOver(object s,DragEventArgs e) { e.Effects=running==null&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true; }
    private void FileDrop(object s,DragEventArgs e) { if(e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length>0) Pick(f[0]); }
    private void SetupClick(object s,RoutedEventArgs e) { try { Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"Setup-AI.cmd")){UseShellExecute=true,WorkingDirectory=AppContext.BaseDirectory}); } catch(Exception ex){Status.Text=ex.Message;} }
    private void SetBusy(bool busy) { StartButton.IsEnabled=ImportButton.IsEnabled=SetupButton.IsEnabled=Mode.IsEnabled=Device.IsEnabled=!busy; CancelButton.IsEnabled=busy; Progress.IsIndeterminate=busy; }
    private async void StartClick(object s,RoutedEventArgs e)
    {
        if(running!=null) return;
        if(input==null){Status.Text="Import audio first.";return;}
        if(!File.Exists(Engine)){Status.Text="Run SETUP AI first.";return;}
        string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"DJ RUSSO","Vocal Remover X",Path.GetFileNameWithoutExtension(input)+"_"+Guid.NewGuid().ToString("N")[..8]);
        bool two=Mode.SelectedIndex==0;
        var info=new ProcessStartInfo(Engine){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var arg in new[]{"-m","demucs","-n","htdemucs","-o",folder})info.ArgumentList.Add(arg);
        if(two){info.ArgumentList.Add("--two-stems");info.ArgumentList.Add("vocals");}
        if(Device.SelectedIndex>0){info.ArgumentList.Add("-d");info.ArgumentList.Add(Device.SelectedIndex==1?"cpu":"cuda");}
        info.ArgumentList.Add("--");info.ArgumentList.Add(input);
        player.Close(); Stems.Items.Clear(); output=null; cancelled=false; Progress.Value=0; SetBusy(true); Status.Text="Loading model / separating…";
        var log=new System.Text.StringBuilder();
        try {
            Directory.CreateDirectory(folder);
            using var p=new Process{StartInfo=info};
            p.ErrorDataReceived+=(_,a)=>{if(a.Data!=null)lock(log){if(log.Length>16000)log.Remove(0,8000);log.AppendLine(a.Data);}};
            p.OutputDataReceived+=(_,a)=>{if(a.Data!=null)lock(log){if(log.Length>16000)log.Remove(0,8000);log.AppendLine(a.Data);}};
            if(!p.Start())throw new InvalidOperationException("AI engine could not start.");
            running=p;p.BeginOutputReadLine();p.BeginErrorReadLine();
            await p.WaitForExitAsync();p.WaitForExit();
            if(cancelled){Status.Text="Cancelled. Partial output not loaded.";return;}
            if(p.ExitCode!=0){lock(log)File.WriteAllText(Path.Combine(folder,"engine.log"),log.ToString());throw new InvalidOperationException("AI engine failed. See engine.log in "+folder);}
            string[] names=two?new[]{"vocals","no_vocals"}:new[]{"vocals","drums","bass","other"};
            var files=Directory.GetFiles(folder,"*.wav",SearchOption.AllDirectories);
            var results=names.Select(n=>files.FirstOrDefault(f=>Path.GetFileNameWithoutExtension(f).Equals(n,StringComparison.OrdinalIgnoreCase))).ToArray();
            if(results.Any(f=>f==null||new FileInfo(f).Length<=44))throw new InvalidOperationException("Expected stems missing.");
            foreach(var f in results)Stems.Items.Add(new FileInfo(f!));
            Stems.SelectedIndex=0;output=folder;Progress.Value=100;Status.Text="Done · "+results.Length+" stems saved.";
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
}