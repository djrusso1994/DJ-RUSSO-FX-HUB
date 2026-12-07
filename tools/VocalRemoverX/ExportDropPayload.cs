using System.IO;
using System.Windows;
namespace VocalRemoverX;
internal static class ExportDropPayload{
 internal static DataObject Create(IEnumerable<string> paths){
  var files=paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  if(files.Length==0||files.Any(p=>!File.Exists(p)))throw new IOException("Invalid export files.");
  var data=new DataObject();data.SetData(DataFormats.FileDrop,files,true);
  return data;
 }
}