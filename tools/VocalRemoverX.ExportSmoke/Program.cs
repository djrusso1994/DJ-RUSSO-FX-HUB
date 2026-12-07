using System.IO;
using System.Windows;
using VocalRemoverX;
internal static class Program{
 [STAThread] static int Main(string[] args){
  try{
   StemExportEngine.CheckMidiAsync(args[0],CancellationToken.None).GetAwaiter().GetResult();Console.WriteLine("Relocated MIDI engine health passed");
   foreach(var format in new[]{"wav","mp3","flac","mid"}){
    var paths=new List<string>();
    foreach(var source in args.Skip(1)){
     var result=StemExportEngine.ConvertAsync(args[0],source,format,0,CancellationToken.None).GetAwaiter().GetResult();
     if(!StemExportEngine.Ready(source,format,0,out var verified)||result!=verified||Path.GetExtension(result)!="."+format)throw new Exception("Invalid export "+format);
     paths.Add(result);
    }
    foreach(var group in new[]{paths.Take(1).ToArray(),paths.ToArray()}){
     var data=ExportDropPayload.Create(group);
     if(data.GetData(DataFormats.FileDrop) is not string[] actual||!actual.SequenceEqual(group.Select(Path.GetFullPath)))throw new Exception("File drop mismatch "+format);
    }
    Console.WriteLine(format+" conversion and single/multi FileDrop payload passed");
   }
   return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}