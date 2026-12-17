using System;
using System.IO;
using System.Linq;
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
 private sealed record XpEntry(string id,string name,string version,string fileName,long sizeBytes,string url,string sha256,int presetCount,string? coverUrl=null,string? coverSha256=null,long coverSizeBytes=0);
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
 private static bool XpReparse(string path)=>(File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;
 private static void XpRemove(XpEntry x){
  // Move installed packs out of the scan root, preserving unknown contents and shared samples.
  Directory.CreateDirectory(XpRoot);
  if(XpReparse(XpRoot))throw new IOException("XP root is a reparse point");
  using var guard=new FileStream(Path.Combine(XpRoot,"xp-install.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
  var active=Path.Combine(XpRoot,"Expansions");var dir=Path.Combine(active,x.id);
  var archive=Path.Combine(XpRoot,"RemovedExpansions");var downloads=Path.Combine(XpRoot,"Downloads");
  if(XpReparse(active)||XpReparse(dir)||XpReparse(archive)||XpReparse(downloads))throw new IOException("XP path is a reparse point");
  if(x.sizeBytes>0)foreach(var ext in new[]{".hubpack",".partial"})if(XpReparse(XpPath(x,ext)))throw new IOException("XP download path is a reparse point");
  if(Directory.Exists(dir)){
   var marker=Path.Combine(dir,".sx-installed.json");
   if(!File.Exists(marker)||XpReparse(marker))throw new IOException("XP ownership not verified");
   using var doc=JsonDocument.Parse(File.ReadAllBytes(marker));
   if(doc.RootElement.GetProperty("id").GetString()!=x.id)throw new IOException("XP ownership not verified");
   Directory.CreateDirectory(archive);
   Directory.Move(dir,Path.Combine(archive,x.id+"-"+Guid.NewGuid().ToString("N")));
  }
  if(x.sizeBytes>0)foreach(var ext in new[]{".hubpack",".partial"}){var f=XpPath(x,ext);if(File.Exists(f))File.Delete(f);}
 }
 private async Task<System.Windows.Media.Imaging.BitmapImage?> XpCover(XpEntry x,CancellationToken stop){
  if(x.coverUrl==null||x.coverSha256==null||x.coverSizeBytes<=0||x.coverSizeBytes>8*1024*1024||
     !Regex.IsMatch(x.coverSha256,@"\A[0-9a-f]{64}\z")||
     !Regex.IsMatch(x.coverUrl,@"\Ahttps://github\.com/djrusso1994/DJ-RUSSO-FX-HUB/releases/download/[\w.-]+/[\w.-]+\.png\z"))return null;
  try{
   using var response=await XpHttp.GetAsync(x.coverUrl,HttpCompletionOption.ResponseHeadersRead,stop);
   response.EnsureSuccessStatusCode();
   await using var input=await response.Content.ReadAsStreamAsync(stop);
   using var buffer=new MemoryStream();var chunk=new byte[32768];
   while(true){int n=await input.ReadAsync(chunk.AsMemory(),stop);if(n==0)break;if(buffer.Length+n>x.coverSizeBytes)return null;buffer.Write(chunk,0,n);}
   var data=buffer.ToArray();
   if(data.LongLength!=x.coverSizeBytes||data.Length<24||Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant()!=x.coverSha256)return null;
   if(data[0]!=137||data[1]!=80||data[2]!=78||data[3]!=71)return null;
   int w=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16,4)),h=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20,4));
   if(w<1||h<1||w>8192||h>8192)return null;
   using var stream=new MemoryStream(data);var image=new System.Windows.Media.Imaging.BitmapImage();
   image.BeginInit();image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;image.DecodePixelWidth=Math.Min(256,w);image.StreamSource=stream;image.EndInit();image.Freeze();return image;
  }catch(OperationCanceledException){return null;}catch(Exception){return null;}
 }
 private System.Windows.Media.Imaging.BitmapImage? SynthArt(string name){
  try{var bmp=new System.Windows.Media.Imaging.BitmapImage();bmp.BeginInit();bmp.UriSource=new Uri("pack://application:,,,/Assets/"+name,UriKind.Absolute);bmp.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=512;bmp.EndInit();bmp.Freeze();return bmp;}catch{return null;}
 }
 private ImageSource SkinPreview(string accent,string background,string header,string panel,string lower){
  Brush B(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));
  var a=B(accent);var bg=B(background);var head=B(header);var fill=B(panel);var lo=B(lower);var frame=new Pen(a,.7);var dg=new DrawingGroup();
  using(var d=dg.Open()){
   d.DrawRoundedRectangle(bg,frame,new Rect(0,0,320,225),6,6);
   d.DrawRoundedRectangle(head,null,new Rect(6,5,308,22),3,3);
   for(int i=0;i<6;i++)d.DrawRoundedRectangle(i==0?a:lo,null,new Rect(126+i*25,10,22,12),2,2);
   d.DrawRoundedRectangle(fill,frame,new Rect(6,33,66,158),4,4);
   d.DrawRoundedRectangle(fill,frame,new Rect(76,33,162,158),4,4);
   d.DrawRoundedRectangle(fill,frame,new Rect(242,33,72,158),4,4);
   for(int i=0;i<5;i++){d.DrawRoundedRectangle(lo,null,new Rect(12,40+i*24,53,19),2,2);d.DrawRectangle(a,null,new Rect(15,46+i*24,4,8));}
   for(int i=0;i<10;i++){d.DrawRoundedRectangle(i==2?head:lo,null,new Rect(82,40+i*14,150,12),2,2);d.DrawRectangle(a,null,new Rect(86,45+i*14,35+(i%4)*19,2));}
   for(int i=0;i<6;i++){double x=260+(i%2)*34,y=54+(i/2)*45;d.DrawEllipse(lo,frame,new Point(x,y),12,12);d.DrawLine(new Pen(a,2),new Point(x,y),new Point(x+4,y-8));}
   d.DrawRectangle(a,null,new Rect(8,195,304,3));for(int i=0;i<28;i++)d.DrawRectangle(new SolidColorBrush(Color.FromRgb(213,225,235)),new Pen(lo,.55),new Rect(8+i*10.85,200,10.85,20));
   for(int i=0;i<27;i++)if(i%7!=2&&i%7!=6)d.DrawRectangle(lo,null,new Rect(15+i*10.85,200,6,12));
  }
  dg.Freeze();return new DrawingImage(dg);
 }
 private void ShowSynthXp()=>ShowSynthXp(false);
 private void ShowSynthXp(bool startSkins){
  var body=new UI.StackPanel();
  var win=ExtrasWindow("Synth X · "+T2("Library","Libreria","Biblioteca","Bibliothèque","Bibliothek"),body,true);
  win.Width=760;win.MaxHeight=GlassModal.AvailableWorkArea(this).Height;
  var ribbon=new UI.StackPanel{Margin=new Thickness(0,0,0,10)};
  var logo=SynthArt("synth-x.png");if(logo!=null)ribbon.Children.Add(new UI.Image{Source=logo,Height=88,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center});body.Children.Add(ribbon);
  var tabs=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,0,0,8)};body.Children.Add(tabs);
  var xpTab=ExtraAction(T2("Preset Expansion","Espansioni preset","Expansiones","Extensions","Erweiterungen"),"M4,2 V18 M10,2 V18 M16,2 V18 M1,6 H7 M7,13 H13 M13,8 H19",(_,_)=>{});tabs.Children.Add(xpTab);
  var skinTab=ExtraAction(T2("Skins & Themes","Skin e temi","Temas y skins","Thèmes et skins","Skins und Themes"),"M2,6 L10,2 L18,6 L10,10 Z M2,10 L10,14 L18,10 M2,14 L10,18 L18,14",(_,_)=>{});tabs.Children.Add(skinTab);
  var status=ExtraText(T2("Loading…","Caricamento…","Cargando…","Chargement…","Laden…"));body.Children.Add(status);
  var xpPanel=new UI.StackPanel();var skinPanel=new UI.StackPanel();body.Children.Add(xpPanel);body.Children.Add(skinPanel);
  void SelectTab(bool skins){xpPanel.Visibility=skins?Visibility.Collapsed:Visibility.Visible;skinPanel.Visibility=skins?Visibility.Visible:Visibility.Collapsed;xpTab.BorderBrush=(Brush)FindResource(skins?"CardStrokeBrush":"SecondaryBrush");skinTab.BorderBrush=(Brush)FindResource(skins?"SecondaryBrush":"CardStrokeBrush");}
  xpTab.Click+=(_,_)=>SelectTab(false);skinTab.Click+=(_,_)=>SelectTab(true);SelectTab(startSkins);
  var bar=new NeonProgressBar{Height=7,Minimum=0,Maximum=100,Margin=new Thickness(0,0,0,10),Visibility=Visibility.Collapsed};xpPanel.Children.Add(bar);
  var list=new UI.StackPanel{Margin=new Thickness(0,8,0,0)};xpPanel.Children.Add(list);
  var skinHeading=ExtraText(T2("Synth X skins","Skin Synth X","Temas Synth X","Thèmes Synth X","Synth X Skins"),true);skinPanel.Children.Add(skinHeading);
  var skinHint=ExtraText(T2("Save a skin, then drag it into Synth X or open System > Themes > Import skin.","Salva una skin, poi trascinala in Synth X oppure usa Sistema > Temi > Importa skin.","Guarda un tema e impórtalo en Synth X.","Enregistrez puis importez le thème dans Synth X.","Skin speichern und in Synth X importieren."));skinPanel.Children.Add(skinHint);
  foreach(var skin in new[]{(id:"cobalt-glass",name:"Cobalt Glass",accent:"ff57b8ff",background:"ff101c30",header:"ff263f60",panel:"ff243b56",lower:"ff112238"),(id:"champagne-metal",name:"Champagne Metal",accent:"fff3bf72",background:"ff24201a",header:"ff494038",panel:"ff4b4134",lower:"ff29241e")}){
   var skinCard=new UI.StackPanel();
   skinCard.Children.Add(new UI.Image{Source=SkinPreview(skin.accent,skin.background,skin.header,skin.panel,skin.lower),Height=205,Stretch=Stretch.Uniform,Margin=new Thickness(0,4,0,9)});
   skinCard.Children.Add(ExtraText(skin.name,true));
   skinCard.Children.Add(ExtraText(T2("Colour preview","Anteprima colori","Vista previa de colores","Aperçu des couleurs","Farbvorschau")));
   var save=ExtraAction(T2("Save skin","Salva skin","Guardar tema","Enregistrer","Speichern"),"M10,2 V13 M5,8 L10,13 L15,8 M3,15 V18 H17 V15",(_,_)=>{});
   skinCard.Children.Add(save);skinPanel.Children.Add(ExtraCard(skinCard));
   save.Click+=(_,_)=>{var dlg=new Microsoft.Win32.SaveFileDialog{FileName=skin.id+".sxskin",Filter="Synth X skin (*.sxskin)|*.sxskin",AddExtension=true,DefaultExt=".sxskin"};if(dlg.ShowDialog(win)==true)try{File.WriteAllText(dlg.FileName,JsonSerializer.Serialize(new{format="SYNTH-X-SKIN/1",id=skin.id,name=skin.name,accent=skin.accent,background=skin.background,header=skin.header,panel=skin.panel,panelLower=skin.lower}));status.Text=T2("Skin saved","Skin salvata","Tema guardado","Thème enregistré","Skin gespeichert");}catch(Exception ex){status.Text=ex.Message;}};
  }
  var localHeading=ExtraText(T2("Installed local expansions","Espansioni locali installate","Expansiones locales instaladas","Extensions locales installées","Lokal installierte Erweiterungen"),true);xpPanel.Children.Add(localHeading);
  var localList=new UI.StackPanel();xpPanel.Children.Add(localList);
  var remoteIds=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var remoteRefresh=new System.Collections.Generic.List<Action>();
  string localStamp="";
  void RefreshLocal(){
   try{
    foreach(var refresh in remoteRefresh)refresh();
    var active=Path.Combine(XpRoot,"Expansions");
    var locals=new System.Collections.Generic.List<(XpEntry entry,string dir)>();
    if(Directory.Exists(active)&&!XpReparse(XpRoot)&&!XpReparse(active)){
     foreach(var dir in Directory.EnumerateDirectories(active)){
      var id=Path.GetFileName(dir);var marker=Path.Combine(dir,".sx-installed.json");
      if(remoteIds.Contains(id)||!Regex.IsMatch(id,@"\Asynth-x-xp-[a-z0-9-]+\z")||XpReparse(dir)||!File.Exists(marker)||XpReparse(marker)||new FileInfo(marker).Length>4096)continue;
      try{
       using var receipt=JsonDocument.Parse(File.ReadAllBytes(marker));
       if(receipt.RootElement.GetProperty("id").GetString()!=id||!Version.TryParse(receipt.RootElement.GetProperty("version").GetString(),out var version))continue;
       var name=id=="synth-x-xp-factory"?"Factory Library":id=="synth-x-xp-artist-series"?"DJ RUSSO Artist Series XP":id=="synth-x-xp-reference"?"Evolution Reference Library":id.Substring(11).Replace('-',' ');
       int count=Directory.GetFiles(dir,"*.synthx",SearchOption.TopDirectoryOnly).Length;
       locals.Add((new XpEntry(id,name,version.ToString(),"",0,"",new string('0',64),count),dir));
      }catch(Exception){}
     }
    }
    var stamp=string.Join("|",locals.Select(q=>q.entry.id+":"+q.entry.version+":"+q.entry.presetCount));
    if(stamp==localStamp)return;localStamp=stamp;localList.Children.Clear();localHeading.Visibility=locals.Count>0?Visibility.Visible:Visibility.Collapsed;
    foreach(var pair in locals){
     var x=pair.entry;
     var row=new UI.DockPanel{Margin=new Thickness(10)};
     localList.Children.Add(new UI.Border{Child=row,Background=(Brush)FindResource("CardFillBrush"),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Margin=new Thickness(0,4,0,4)});
     var remove=new UI.Button{Width=172,Height=38,Style=(Style)FindResource("NeonStableActionButton"),Content=T2("Remove","Rimuovi","Eliminar","Retirer","Entfernen")};
     UI.DockPanel.SetDock(remove,UI.Dock.Right);row.Children.Add(remove);
     var coverPath=Path.Combine(pair.dir,"cover.png");
     var fallback=new UI.Image{Source=x.id=="synth-x-xp-reference"?(SynthArt("reference-cover.png")??SynthArt("synth-x.png")):SynthArt("synth-x.png"),Width=110,Height=110,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,12,0)};UI.DockPanel.SetDock(fallback,UI.Dock.Left);row.Children.Add(fallback);
     if(File.Exists(coverPath)&&!XpReparse(coverPath))try{
      var art=new System.Windows.Media.Imaging.BitmapImage();art.BeginInit();art.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;art.DecodePixelWidth=256;art.UriSource=new Uri(coverPath);art.EndInit();art.Freeze();
      fallback.Source=art;
     }catch(Exception){}
     row.Children.Add(new UI.TextBlock{Text=x.name+"\n"+x.presetCount+" preset",Foreground=(Brush)FindResource("FgBrush"),FontSize=14});
     remove.Click+=(_,_)=>{if(NeonDialog.Show(win,T2("Archive this installed XP? Close the DAW first. Shared samples and personal presets are preserved.","Archiviare questo XP? Chiudi prima la DAW. Campioni condivisi e preset personali restano intatti.","¿Archivar XP? Cierra la DAW primero.","Archiver cette XP ? Fermez la STAN.","XP archivieren? DAW vorher schließen."),x.name,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;try{XpRemove(x);RefreshLocal();}catch(Exception ex){status.Text=ex.Message;}};
    }
   }catch(Exception ex){status.Text=ex.Message;}
  }
  localStamp="!";RefreshLocal();
  var xpTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
  xpTimer.Tick+=(_,_)=>RefreshLocal();xpTimer.Start();win.Closed+=(_,_)=>xpTimer.Stop();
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
     status.Text="";remoteIds.Add(x.id);
     var row=new UI.DockPanel{Margin=new Thickness(10)};list.Children.Add(new UI.Border{Child=row,Background=(Brush)FindResource("CardFillBrush"),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Margin=new Thickness(0,4,0,4)});
     var button=new UI.Button{Width=172,Height=38,Style=(Style)FindResource("NeonStableActionButton"),Foreground=(Brush)FindResource("FgBrush"),Background=(Brush)FindResource("CardFillBrush"),BorderBrush=(Brush)FindResource("AccentBrush")};LiquidHover.SetEnabled(button,true);
     var actions=new UI.StackPanel{Orientation=UI.Orientation.Vertical,Margin=new Thickness(10,0,0,0)};
     UI.DockPanel.SetDock(actions,UI.Dock.Right);row.Children.Add(actions);actions.Children.Add(button);
     var remove=new UI.Button{Height=30,Margin=new Thickness(0,5,0,0),Style=(Style)FindResource("NeonStableActionButton"),Content=T2("Remove","Rimuovi","Eliminar","Retirer","Entfernen")};
     ApplyExtraActionIcon(remove,"M3,5 H17 M7,5 V3 H13 V5 M5,5 L6,18 H14 L15,5 M8,8 V15 M12,8 V15");actions.Children.Add(remove);
     var image=new UI.Image{Width=132,Height=132,Margin=new Thickness(0,0,12,0),Stretch=Stretch.Uniform,Source=SynthArt("reference-cover.png")??SynthArt("synth-x.png")};
     UI.DockPanel.SetDock(image,UI.Dock.Left);row.Children.Add(image);
     async Task FillCover(){var cover=await XpCover(x,token);if(cover!=null&&!token.IsCancellationRequested){image.Source=cover;image.Visibility=Visibility.Visible;}}
     _=FillCover();
     var details=new UI.TextBlock{Foreground=(Brush)FindResource("FgBrush"),FontSize=14};row.Children.Add(details);
     void RefreshXp(){
      bool current=XpCurrent(x),queued=File.Exists(XpPath(x,".hubpack"));
      var installedDir=Path.Combine(XpRoot,"Expansions",x.id);bool previous=File.Exists(Path.Combine(installedDir,".sx-installed.json"));int count=x.presetCount;if(previous&&!XpReparse(installedDir))try{count=Directory.GetFiles(installedDir,"*.synthx",SearchOption.TopDirectoryOnly).Length;}catch(IOException){}details.Text=x.name+"\n"+count+" preset   ·   "+(x.sizeBytes/1000000d).ToString("0.#")+" MB";
      button.IsEnabled=!current&&!queued;remove.IsEnabled=previous||queued||File.Exists(XpPath(x,".partial"));
      button.Content=current?T2("Installed","Installato","Instalado","Installé","Installiert"):queued?T2("Ready","Pronto","Listo","Prêt","Bereit"):previous?T2("Update","Aggiorna","Actualizar","Mettre à jour","Aktualisieren"):T2("Install","Installa","Instalar","Installer","Installieren");
     }
     remoteRefresh.Add(RefreshXp);RefreshXp();
     remove.Click+=(_,_)=>{if(NeonDialog.Show(win,T2("Remove this XP from the active library? Close the DAW first. Installed files are archived for recovery; pending downloads are deleted.","Rimuovere questo XP dalla libreria attiva? Chiudi prima la DAW. I file installati vengono archiviati per il recupero; i download in attesa vengono eliminati.","¿Retirar este XP? Cierra la DAW primero. Se archivan los archivos instalados; se eliminan las descargas pendientes.","Retirer cette XP ? Fermez la STAN. Les fichiers installés sont archivés et les téléchargements en attente supprimés.","XP entfernen? DAW vorher schließen. Installierte Dateien werden archiviert, wartende Downloads gelöscht."),x.name,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;try{XpRemove(x);RefreshXp();}catch(Exception ex){status.Text=ex.Message;}};
     button.Click+=async (_,_)=>{
      list.IsEnabled=false;bar.Visibility=Visibility.Visible;bar.Value=0;status.Text=x.name;
      try{
       await XpFetch(x,data,new Progress<double>(p=>{bar.Value=p;status.Text=x.name+"   "+p.ToString("0")+"%";}),token);
       RefreshXp();status.Text=x.name;
      }catch(OperationCanceledException){}catch(Exception ex){status.Text=ex.Message;}finally{list.IsEnabled=true;bar.Visibility=Visibility.Collapsed;}
     };
    }
    RefreshLocal();
   }catch(OperationCanceledException){}catch(Exception ex){status.Text=ex.Message;}
  };
  GlassModal.ShowDialog(win);
 }
}
