using System.Diagnostics;
using System.IO;
using System.Globalization;
namespace VocalRemoverX;
internal static class StemExportEngine{
 internal static string Target(string source,string format,int quantize){
  if(format=="wav")return source;
  return Path.Combine(Path.GetDirectoryName(source)!,"exports",format=="mid"?"midi-ai-v2":format,Path.GetFileNameWithoutExtension(source)+(format=="mid"&&quantize>0?"-Q"+quantize:"")+"."+format);
 }
 internal static bool Ready(string source,string format,int quantize,out string path){
  path=Target(source,format,quantize);
  try{
   if(!File.Exists(source)||!File.Exists(path)||new FileInfo(path).Length<=(format=="wav"?44:22))return false;
   if(format=="wav")return true;
   return File.GetLastWriteTimeUtc(path)>=File.GetLastWriteTimeUtc(source)&&(format!="mid"||(File.Exists(path+".json")&&new FileInfo(path+".json").Length>20&&File.GetLastWriteTimeUtc(path+".json")>=File.GetLastWriteTimeUtc(source)));
  }catch{return false;}
 }
 internal static string ResolveFFmpeg(string root){
  string dedicated=Path.Combine(root,"export-tools","ffmpeg.exe");
  if(File.Exists(dedicated))return dedicated;
  string legacy=Path.Combine(root,"engine","Lib","site-packages","imageio_ffmpeg","binaries");
  if(Directory.Exists(legacy)){var ff=Directory.EnumerateFiles(legacy,"ffmpeg*.exe").FirstOrDefault();if(ff!=null)return ff;}
  throw new FileNotFoundException("FFmpeg export runtime missing.");
 }
 internal static ProcessStartInfo MidiStartInfo(string root){
  root=Path.GetFullPath(root);string runtime=Path.Combine(root,"midi-engine"),exe=Path.Combine(runtime,"python.exe"),script=Path.Combine(root,"midi_ai.py");
  if(!File.Exists(exe)||!File.Exists(script)||!File.Exists(Path.Combine(runtime,"READY.txt")))throw new FileNotFoundException("MIDI runtime incomplete. Extract the complete update.");
  var si=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,WorkingDirectory=root};
  si.Environment.Remove("PYTHONHOME");si.Environment.Remove("PYTHONPATH");si.Environment.Remove("NUMBA_CACHE_DIR");
  si.Environment["PYTHONUTF8"]="1";si.Environment["PYTHONNOUSERSITE"]="1";
  si.Environment["PATH"]=runtime+Path.PathSeparator+Path.Combine(runtime,"Lib","site-packages","onnxruntime","capi")+Path.PathSeparator+Environment.GetEnvironmentVariable("PATH");
  string cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJ Russo","Vocal Remover X","midi-cache-102");Directory.CreateDirectory(cache);si.Environment["NUMBA_CACHE_DIR"]=cache;
  si.ArgumentList.Add(script);return si;
 }
 internal static async Task CheckMidiAsync(string root,CancellationToken token){
  var si=MidiStartInfo(root);si.ArgumentList.Add("--health");
  await RunAsync(si,token,null).ConfigureAwait(false);
 }
 private static async Task<string> RunAsync(ProcessStartInfo si,CancellationToken token,Action<string>? stage){
  using var proc=Process.Start(si)??throw new InvalidOperationException("Export process unavailable");
  try{proc.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
  using var reg=token.Register(()=>{try{if(!proc.HasExited)proc.Kill(true);}catch{}});
  var stderr=proc.StandardError.ReadToEndAsync();
  async Task<string> ReadOutput(){var log=new System.Text.StringBuilder();while(await proc.StandardOutput.ReadLineAsync().ConfigureAwait(false) is string line){if(log.Length<12000)log.AppendLine(line);if(line.StartsWith("VX:MIDI:",StringComparison.Ordinal))stage?.Invoke(line.Substring(8));}return log.ToString();}
  var stdout=ReadOutput();await proc.WaitForExitAsync(token).ConfigureAwait(false);var output=await stdout.ConfigureAwait(false);var err=await stderr.ConfigureAwait(false);token.ThrowIfCancellationRequested();
  if(proc.ExitCode!=0)throw new InvalidOperationException("Export failed ("+proc.ExitCode+"): "+err+"\n"+output);
  return output;
 }
 internal static async Task<string> ConvertAsync(string root,string source,string format,int quantize,CancellationToken token,Action<string>? stage=null){
  token.ThrowIfCancellationRequested();
  if(Ready(source,format,quantize,out string target))return target;
  if(format=="wav")throw new FileNotFoundException("WAV stem missing.");
  Directory.CreateDirectory(Path.GetDirectoryName(target)!);
  string temp=Path.Combine(Path.GetDirectoryName(target)!,Guid.NewGuid().ToString("N")+"."+format);
  try{
   bool midi=format=="mid";
   var si=midi?MidiStartInfo(root):new ProcessStartInfo(ResolveFFmpeg(root)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,WorkingDirectory=root};
   if(midi){
    if(quantize>0){string original=await ConvertAsync(root,source,"mid",0,token,stage).ConfigureAwait(false);foreach(var a in new[]{"--quantize",Path.GetFullPath(original),Path.GetFullPath(temp),quantize.ToString(CultureInfo.InvariantCulture)})si.ArgumentList.Add(a);}
    else foreach(var a in new[]{Path.GetFullPath(source),Path.GetFullPath(temp),"0"})si.ArgumentList.Add(a);
   }else{
    foreach(var a in new[]{"-nostdin","-hide_banner","-v","error","-y","-threads","1","-i",source,"-map","0:a:0","-vn","-c:a",format=="mp3"?"libmp3lame":"flac"})si.ArgumentList.Add(a);
    if(format=="mp3"){si.ArgumentList.Add("-b:a");si.ArgumentList.Add("320k");}
    si.ArgumentList.Add(temp);
   }
   await RunAsync(si,token,stage).ConfigureAwait(false);token.ThrowIfCancellationRequested();
   if(!File.Exists(temp)||new FileInfo(temp).Length<=22)throw new IOException("Converted "+format+" file missing or invalid.");
   if(midi){if(!File.Exists(temp+".json"))throw new InvalidOperationException("MIDI metadata unavailable");File.Move(temp+".json",target+".json",true);}
   File.Move(temp,target,true);
   if(!Ready(source,format,quantize,out _))throw new IOException("Converted file validation failed.");
   return target;
  }finally{try{if(File.Exists(temp))File.Delete(temp);if(File.Exists(temp+".json"))File.Delete(temp+".json");}catch{}}
 }
}