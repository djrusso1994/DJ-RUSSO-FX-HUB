using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Color=System.Windows.Media.Color;
using Brushes=System.Windows.Media.Brushes;
using UI=System.Windows.Controls;
namespace DJRussoFXHub;
public partial class MainWindow {
 private sealed record XpEntry(string id,string name,string version,string fileName,long sizeBytes,string url,string sha256,int presetCount);
 private static readonly string XpRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"DJ RUSSO","Synth X");
 private static readonly HttpClient XpHttp=new(){Timeout=TimeSpan.FromMinutes(60)};
 private static string XpPath(XpEntry x,string ext)=>Path.Combine(XpRoot,"Downloads",x.id+"-"+x.version+"-"+x.sha256+ext);
 private static bool XpCurrent(XpEntry x){
  var marker=Path.Combine(XpRoot,"Expansions",x.id,".sx-installed.json");
  if(!File.Exists(marker))return false;
  try{using var doc=JsonDocument.Parse(File.ReadAllBytes(marker));
  return doc.RootElement.GetProperty("id").GetString()==x.id && Version.TryParse(doc.RootElement.GetProperty("version").GetString(),out var local)&&local>=Version.Parse(x.version);}catch(IOException){return false;}catch(JsonException){return false;}catch(System.Collections.Generic.KeyNotFoundException){return false;}
 }
 private static async Task<string> XpHash(string path,CancellationToken cancel){
  await using var stream=File.OpenRead(path);
  return Convert.ToHexString(await SHA256.HashDataAsync(stream,cancel)).ToLowerInvariant();
 }
 private async Task XpFetch(XpEntry x,byte[] catalog,IProgress<double> progress,CancellationToken stop){
  Directory.CreateDirectory(Path.Combine(XpRoot,"Downloads"));
  FileStream guard;
  try{guard=new FileStream(Path.Combine(XpRoot,"xp-install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
  catch(IOException){throw new IOException(T2("XP busy in Synth X or HUB","XP in uso in Synth X o HUB","XP en uso","XP occupé","XP in Verwendung"));}
  using(guard){
   if(XpCurrent(x))return;
   var part=XpPath(x,".partial");var ready=XpPath(x,".hubpack");
   if(File.Exists(ready)&&await XpHash(ready,stop)==x.sha256){var queuedCatalog=Path.Combine(XpRoot,"hub-catalog-reference-v402.json");await File.WriteAllBytesAsync(queuedCatalog+".tmp",catalog,stop);File.Move(queuedCatalog+".tmp",queuedCatalog,true);progress.Report(100);return;}
   long pos=File.Exists(part)?new FileInfo(part).Length:0;
   if(pos>x.sizeBytes){File.Delete(part);pos=0;}
   if(pos<x.sizeBytes){
    using var req=new HttpRequestMessage(HttpMethod.Get,x.url);
    req.Headers.AcceptEncoding.ParseAdd("identity");
    if(pos>0)req.Headers.Range=new RangeHeaderValue(pos,null);
    using var response=await XpHttp.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,stop);
    response.EnsureSuccessStatusCode();
    var range=response.Content.Headers.ContentRange;
    if(response.StatusCode==HttpStatusCode.OK)pos=0;
    else if(response.StatusCode!=HttpStatusCode.PartialContent||range==null||range.From!=pos||range.To!=x.sizeBytes-1||range.Length!=x.sizeBytes)throw new InvalidDataException("HTTP Range");
    await using var input=await response.Content.ReadAsStreamAsync(stop);
    await using var output=new FileStream(part,pos==0?FileMode.Create:FileMode.Append,FileAccess.Write,FileShare.None,131072,true);
    var buffer=new byte[131072];long checkpoint=pos;
    while(true){
     int n=await input.ReadAsync(buffer.AsMemory(),stop);if(n==0)break;
     if(pos+n>x.sizeBytes)throw new InvalidDataException("XP size");
     await output.WriteAsync(buffer.AsMemory(0,n),stop);pos+=n;
     if(pos-checkpoint>=1048576){progress.Report(100.0*pos/x.sizeBytes);checkpoint=pos;}
    }
    await output.FlushAsync(stop);
   }
   if(pos!=x.sizeBytes)throw new EndOfStreamException("XP");
   if(await XpHash(part,stop)!=x.sha256){File.Delete(part);throw new InvalidDataException("XP SHA-256");}
   var target=Path.Combine(XpRoot,"hub-catalog-reference-v402.json");
   await File.WriteAllBytesAsync(target+".tmp",catalog,stop);
   File.Move(target+".tmp",target,true);
   File.Move(part,ready,true);
   progress.Report(100);
  }
 }
 private void ShowSynthXp(){
  var body=new UI.StackPanel();
  var win=ExtrasWindow("Synth X · XP",body,true);
  win.Width=760;win.MaxHeight=GlassModal.AvailableWorkArea(this).Height;
  var status=ExtraText(T2("Loading…","Caricamento…","Cargando…","Chargement…","Laden…"));body.Children.Add(status);
  var bar=new NeonProgressBar{Height=7,Minimum=0,Maximum=100,Margin=new Thickness(0,0,0,10),Visibility=Visibility.Collapsed};body.Children.Add(bar);
  var list=new UI.StackPanel{Margin=new Thickness(0,8,0,0)};body.Children.Add(list);
  using var cancel=new CancellationTokenSource();var token=cancel.Token;
  win.Closing+=(_,_)=>cancel.Cancel();
  win.Loaded+=async (_,_)=>{
   try{
    byte[] data=await XpHttp.GetByteArrayAsync("https://raw.githubusercontent.com/djrusso1994/DJ-RUSSO-FX-HUB/test/evolution-45-synth-reference/content/synth-x/reference-v402.json",token);
    using var doc=JsonDocument.Parse(data);var root=doc.RootElement;
    if(root.GetProperty("productId").GetString()!="synth-x"||root.GetProperty("schemaVersion").GetInt32()!=1)throw new InvalidDataException("XP catalog");
    status.Text=T2("No expansions available yet.","Nessuna espansione ancora disponibile.","Aún no hay expansiones disponibles.","Aucune extension disponible.","Noch keine Erweiterungen verfügbar.");
    foreach(var item in root.GetProperty("packages").EnumerateArray()){
     if(item.TryGetProperty("downloadAvailable",out var available)&&available.ValueKind==JsonValueKind.False)continue;
     var x=item.Deserialize<XpEntry>()??throw new InvalidDataException("XP");
     if(!Regex.IsMatch(x.id,@"\Asynth-x-xp-[a-z0-9-]+\z")||!Regex.IsMatch(x.sha256,@"\A[0-9a-f]{64}\z")||!Regex.IsMatch(x.version,@"\A\d{1,6}\.\d{1,6}\.\d{1,6}\z")||!Regex.IsMatch(x.url,@"\Ahttps://github\.com/djrusso1994/DJ-RUSSO-FX-HUB/releases/download/[\w.-]+/[\w.-]+\.sxpack\z")||x.sizeBytes<=0||x.sizeBytes>3670016000L)throw new InvalidDataException("XP metadata");
     status.Text="";
     var row=new UI.DockPanel{Margin=new Thickness(10)};list.Children.Add(new UI.Border{Child=row,Background=(Brush)FindResource("CardFillBrush"),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Margin=new Thickness(0,4,0,4)});
     var button=new UI.Button{Width=172,Height=38,Style=(Style)FindResource("NeonStableActionButton"),Foreground=(Brush)FindResource("FgBrush"),Background=(Brush)FindResource("CardFillBrush"),BorderBrush=(Brush)FindResource("AccentBrush")};LiquidHover.SetEnabled(button,true);
     UI.DockPanel.SetDock(button,UI.Dock.Right);row.Children.Add(button);
     row.Children.Add(new UI.TextBlock{Text=x.name+"\n"+x.presetCount+" preset   ·   "+(x.sizeBytes/1000000d).ToString("0.#")+" MB",Foreground=(Brush)FindResource("FgBrush"),FontSize=14});
     void RefreshXp(){
      bool current=XpCurrent(x),queued=File.Exists(XpPath(x,".hubpack"));
      bool previous=File.Exists(Path.Combine(XpRoot,"Expansions",x.id,".sx-installed.json"));
      button.IsEnabled=!current&&!queued;
      button.Content=current?T2("Installed","Installato","Instalado","Installé","Installiert"):queued?T2("Ready","Pronto","Listo","Prêt","Bereit"):previous?T2("Update","Aggiorna","Actualizar","Mettre à jour","Aktualisieren"):T2("Install","Installa","Instalar","Installer","Installieren");
     }
     RefreshXp();
     button.Click+=async (_,_)=>{
      list.IsEnabled=false;bar.Visibility=Visibility.Visible;bar.Value=0;status.Text=x.name;
      try{
       await XpFetch(x,data,new Progress<double>(p=>{bar.Value=p;status.Text=x.name+"   "+p.ToString("0")+"%";}),token);
       RefreshXp();status.Text=x.name;
      }catch(OperationCanceledException){}catch(Exception ex){status.Text=ex.Message;}finally{list.IsEnabled=true;bar.Visibility=Visibility.Collapsed;}
     };
    }
   }catch(OperationCanceledException){}catch(Exception ex){status.Text=ex.Message;}
  };
  GlassModal.ShowDialog(win);
 }
}
