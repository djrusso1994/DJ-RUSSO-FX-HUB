using System.Diagnostics;
using System.IO;
using System.Globalization;
namespace VocalRemoverX;
internal static class StemExportEngine{
 internal static string Target(string source,string format,int quantize){
  if(format=="wav")return source;
  return Path.Combine(Path.GetDirectoryName(source)!,"exports",format=="mid"?"midi-ai-v1":format,Path.GetFileNameWithoutExtension(source)+(format=="mid"&&quantize>0?"-Q"+quantize:"")+"."+format);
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
 internal static async Task<string> ConvertAsync(string root,string source,string format,int quantize,CancellationToken token){
  token.ThrowIfCancellationRequested();
  if(Ready(source,format,quantize,out string target))return target;
  if(format=="wav")throw new FileNotFoundException("WAV stem missing.");
  Directory.CreateDirectory(Path.GetDirectoryName(target)!);
  string temp=Path.Combine(Path.GetDirectoryName(target)!,Guid.NewGuid().ToString("N")+"."+format);
  try{
   bool midi=format=="mid";
   string exe=midi?Path.Combine(root,"midi-engine","python.exe"):ResolveFFmpeg(root);
   if(!File.Exists(exe))throw new FileNotFoundException("Export engine missing: "+format);
   var si=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,WorkingDirectory=root};
   if(midi){
    string script=Path.Combine(root,"midi_ai.py");if(!File.Exists(script))throw new FileNotFoundException("MIDI script missing.");
    si.Environment["PYTHONUTF8"]="1";si.Environment["NUMBA_CACHE_DIR"]=Path.Combine(Path.GetTempPath(),"DJRussoVocalMIDI","numba");Directory.CreateDirectory(si.Environment["NUMBA_CACHE_DIR"]!);
    foreach(var a in new[]{script,source,temp,quantize.ToString(CultureInfo.InvariantCulture)})si.ArgumentList.Add(a);
   }else{
    foreach(var a in new[]{"-nostdin","-hide_banner","-v","error","-y","-threads","1","-i",source,"-map","0:a:0","-vn","-c:a",format=="mp3"?"libmp3lame":"flac"})si.ArgumentList.Add(a);
    if(format=="mp3"){si.ArgumentList.Add("-b:a");si.ArgumentList.Add("320k");}
    si.ArgumentList.Add(temp);
   }
   using var proc=Process.Start(si)??throw new InvalidOperationException("Export process unavailable");
   try{proc.PriorityClass=ProcessPriorityClass.BelowNormal;}catch{}
   using var reg=token.Register(()=>{try{if(!proc.HasExited)proc.Kill(true);}catch{}});
   var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
   await proc.WaitForExitAsync(token).ConfigureAwait(false);await stdout.ConfigureAwait(false);var err=await stderr.ConfigureAwait(false);token.ThrowIfCancellationRequested();
   if(proc.ExitCode!=0||!File.Exists(temp)||new FileInfo(temp).Length<=22)throw new InvalidOperationException("Export "+format+" failed ("+proc.ExitCode+"): "+err);
   if(midi){if(!File.Exists(temp+".json"))throw new InvalidOperationException("MIDI metadata unavailable");File.Move(temp+".json",target+".json",true);}
   File.Move(temp,target,true);
   if(!Ready(source,format,quantize,out _))throw new IOException("Converted file validation failed.");
   return target;
  }finally{try{if(File.Exists(temp))File.Delete(temp);if(File.Exists(temp+".json"))File.Delete(temp+".json");}catch{}}
 }
}