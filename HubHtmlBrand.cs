using System;
using System.IO;
using System.Windows;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
namespace DJRussoFXHub;
internal static class HubHtmlBrand {
 private static readonly Lazy<string> IconTag=new(()=>{
  var resource=Application.GetResourceStream(new Uri("pack://application:,,,/Assets/hub.ico",UriKind.Absolute)) ?? throw new InvalidOperationException("Official HUB icon resource missing.");
  using var stream=resource.Stream; using var memory=new MemoryStream();stream.CopyTo(memory);
  return "<link rel='icon' type='image/x-icon' href='data:image/x-icon;base64,"+Convert.ToBase64String(memory.ToArray())+"'>";
 });
 internal static string Favicon=>IconTag.Value;
 private static readonly Regex Head=new(@"<head\b[^>]*>",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 private static readonly Regex IconLink=new(@"<link\b(?=[^>]*\brel\s*=\s*(?:""[^""]*\bicon\b[^""]*""|'[^']*\bicon\b[^']*'|icon\b))[^>]*>",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 internal static string Normalize(string html){
  if(!Head.IsMatch(html))throw new InvalidDataException("HTML document has no head.");
  var clean=IconLink.Replace(html,"");
  return Head.Replace(clean,m=>m.Value+Favicon,1);
 }
 internal static void RefreshCachedManuals(string settingsRoot,IEnumerable<string> productIds){
  string root=Path.Combine(settingsRoot,"Manuals");
  if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return;
  var ids=new HashSet<string>(productIds,StringComparer.OrdinalIgnoreCase){"fx-shell"};
  foreach(var locale in new[]{"en","it","es","fr","de"}){
   string folder=Path.Combine(root,locale);
   if(!Directory.Exists(folder)||(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)continue;
   foreach(var file in Directory.EnumerateFiles(folder,"*.html",SearchOption.TopDirectoryOnly)){
    if(!ids.Contains(Path.GetFileNameWithoutExtension(file)))continue;
    try{
     if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0||new FileInfo(file).Length>16*1024*1024)continue;
     var before=File.ReadAllText(file);
     if(!before.Contains("DJ RUSSO FX HUB",StringComparison.OrdinalIgnoreCase)||!Head.IsMatch(before))continue;
     var after=Normalize(before);if(before==after)continue;
     string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
     try{File.WriteAllText(temp,after,new UTF8Encoding(false));File.Move(temp,file,true);}
     finally{if(File.Exists(temp))File.Delete(temp);}
    }catch(Exception ex){HubPerformanceTrace.Error("html.branding",ex);}
   }
  }
 }
 internal static void VerifyMigration(){
  var original="<!doctype html><html><head><link rel='shortcut icon' href='old.ico'><title>DJ RUSSO FX HUB</title></head><body>Unchanged</body></html>";
  var result=Normalize(original);
  if(!result.Contains(Favicon,StringComparison.Ordinal)||result.Contains("old.ico",StringComparison.Ordinal)||Normalize(result)!=result||!result.Contains("<body>Unchanged</body>",StringComparison.Ordinal))throw new InvalidDataException("HTML favicon migration failed");
  string root=Path.Combine(Path.GetTempPath(),"DJRussoHtmlCheck-"+Guid.NewGuid().ToString("N"));
  try{
   string folder=Path.Combine(root,"Manuals","it");Directory.CreateDirectory(folder);
   string file=Path.Combine(folder,"meter-x.html"),other=Path.Combine(folder,"personal.html");
   File.WriteAllText(file,original);File.WriteAllText(other,original);
   RefreshCachedManuals(root,new[]{"meter-x"});
   if(File.ReadAllText(file)!=result||File.ReadAllText(other)!=original)throw new InvalidDataException("Cached manual migration failed");
  }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
 }
}
