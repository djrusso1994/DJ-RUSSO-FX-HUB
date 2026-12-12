using System;
using System.IO;
using System.Windows;
namespace DJRussoFXHub;
internal static class HubHtmlBrand {
 private static readonly Lazy<string> IconTag=new(()=>{
  var resource=Application.GetResourceStream(new Uri("pack://application:,,,/Assets/hub.ico",UriKind.Absolute)) ?? throw new InvalidOperationException("Official HUB icon resource missing.");
  using var stream=resource.Stream; using var memory=new MemoryStream();stream.CopyTo(memory);
  return "<link rel='icon' type='image/x-icon' href='data:image/x-icon;base64,"+Convert.ToBase64String(memory.ToArray())+"'>";
 });
 internal static string Favicon=>IconTag.Value;
}
