using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
namespace DJRussoFXHub;

public partial class MainWindow{
 private record EvolutionTheme(string id,string name,string version,string[] palette);
 private record EvolutionNews(string id,string action,string[] title,string[] text);
 private record EvolutionManual(string install,string[] body);
 private record EvolutionFeed(int schemaVersion,string channel,int revision,List<EvolutionTheme> themes,List<EvolutionNews> news,Dictionary<string,Dictionary<string,EvolutionManual>> manuals,List<PluginInfo>? products=null);
 private record ThemeReceipt(string version,string path,string sha256);
 private EvolutionFeed? evolutionFeed;
 private List<PluginInfo>? bundledProductCatalog;
 // Remote additions are metadata only until a compatible verified installer is available.
 private void ApplyEvolutionProducts(){
  if(bundledProductCatalog==null)return;
  var additions=evolutionFeed?.products??new List<PluginInfo>();
  var reserved=bundledProductCatalog.Select(p=>p.id).ToHashSet(StringComparer.OrdinalIgnoreCase);
  plugins=bundledProductCatalog.Concat(additions.Where(p=>!reserved.Contains(p.id))).ToList();
 }
 private readonly HashSet<string> evolutionRead=new(StringComparer.Ordinal);
 private Popup? evolutionHint;
 private DispatcherTimer? evolutionHintTimer;
 private const string EvolutionContentUrl="https://raw.githubusercontent.com/djrusso1994/DJ-RUSSO-FX-HUB/develop/v0.8.50-content-manager/evolution-content.json";
 private string EvolutionCache=>Path.Combine(HubBuildIdentity.SettingsRoot,"evolution-content-cache.json");
 private string EvolutionReadFile=>Path.Combine(HubBuildIdentity.SettingsRoot,"evolution-read.json");
 private static bool SafeId(string? id)=>id!=null&&Regex.IsMatch(id,@"\A[a-z0-9][a-z0-9-]{0,63}\z");
 private static bool SafeText(string? s,int max)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=max;
 private static EvolutionFeed ParseEvolutionFeed(string raw){
  if(raw.Length>262144)throw new InvalidDataException("Content catalog too large.");
  var x=JsonSerializer.Deserialize<EvolutionFeed>(raw)??throw new InvalidDataException("Content catalog missing.");
  if(x.schemaVersion!=1||x.channel!="test"||x.revision<1||x.themes==null||x.news==null||x.manuals==null||x.themes.Count>100||x.news.Count>100||x.manuals.Count>60)throw new InvalidDataException("Unsupported content catalog.");
  if(x.themes.Select(t=>t.id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=x.themes.Count||x.news.Select(n=>n.id).Distinct(StringComparer.Ordinal).Count()!=x.news.Count)throw new InvalidDataException("Duplicate content ID.");
  foreach(var t in x.themes)if(!SafeId(t.id)||!SafeText(t.name,64)||!Regex.IsMatch(t.name,@"\A[A-Za-z0-9][A-Za-z0-9 _-]{0,63}\z")||!Version.TryParse(t.version,out _)||t.palette==null||t.palette.Length!=7||t.palette.Any(c=>c==null||!Regex.IsMatch(c,@"\A#[0-9a-fA-F]{6}\z")))throw new InvalidDataException("Invalid theme.");
  foreach(var n in x.news)if(!SafeId(n.id)||(n.action!="guide"&&n.action!="themes")||n.title==null||n.title.Length!=5||n.title.Any(s=>!SafeText(s,120))||n.text==null||n.text.Length!=5||n.text.Any(s=>!SafeText(s,1000)))throw new InvalidDataException("Invalid news.");
  foreach(var p in x.manuals){if(!SafeId(p.Key)||p.Value==null||p.Value.Count>5)throw new InvalidDataException("Invalid manual.");foreach(var l in p.Value){if(!new[]{"en","it","es","fr","de"}.Contains(l.Key)||l.Value==null||!SafeText(l.Value.install,2500)||l.Value.body==null||l.Value.body.Length!=4||l.Value.body.Any(s=>!SafeText(s,6000)))throw new InvalidDataException("Invalid manual section.");}}
  if(x.products!=null){
   if(x.products.Count>100)throw new InvalidDataException("Too many product entries.");
   foreach(var p in x.products){
    if(p==null||!SafeId(p.id)||!SafeText(p.name,80)||!SafeText(p.category,40)||p.status!="Planned"||(p.kind!="vst3"&&p.kind!="standalone")||p.detector!=null||(p.logo!=null&&!SafeId(p.logo))||(p.version!=null&&!Version.TryParse(p.version,out _)))throw new InvalidDataException("Unsupported remote product entry.");
   }
   if(x.products.Select(p=>p.id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=x.products.Count)throw new InvalidDataException("Duplicate remote product ID.");
  }
  return x;
 }
 private void InitializeEvolutionFeed(){
  if(!HubBuildIdentity.IsTest)return;
  bundledProductCatalog=plugins.ToList();
  try{evolutionFeed=ParseEvolutionFeed(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"evolution-content.json")));}catch(Exception ex){HubPerformanceTrace.Error("evolution.feed.bundled",ex);}
  try{var cached=ParseEvolutionFeed(File.ReadAllText(EvolutionCache));if(evolutionFeed==null||cached.revision>=evolutionFeed.revision)evolutionFeed=cached;}catch{}
  try{foreach(var id in JsonSerializer.Deserialize<string[]>(File.ReadAllText(EvolutionReadFile))??Array.Empty<string>())if(id.Length<=160)evolutionRead.Add(id);}catch{}
  ApplyEvolutionProducts();
  if(!HubPerformanceTrace.Auto)Loaded+=async (_,_)=>{await RefreshEvolutionFeedAsync();ShowEvolutionHint();};
 }
 private async Task RefreshEvolutionFeedAsync(){
  try{
   using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
   using var http=new HttpClient();http.DefaultRequestHeaders.UserAgent.ParseAdd("DJRussoFXHub/Evolution");
   using var response=await http.GetAsync(EvolutionContentUrl,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
   response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>262144)throw new InvalidDataException("Content catalog too large.");
   await using var stream=await response.Content.ReadAsStreamAsync(timeout.Token);using var memory=new MemoryStream();var buffer=new byte[8192];
   while(true){int read=await stream.ReadAsync(buffer.AsMemory(),timeout.Token);if(read==0)break;if(memory.Length+read>262144)throw new InvalidDataException("Content catalog too large.");memory.Write(buffer,0,read);}
   var raw=Encoding.UTF8.GetString(memory.ToArray());var next=ParseEvolutionFeed(raw);
   if(evolutionFeed!=null&&next.revision<evolutionFeed.revision)return;
   Directory.CreateDirectory(HubBuildIdentity.SettingsRoot);File.WriteAllText(EvolutionCache+".tmp",raw,new UTF8Encoding(false));File.Move(EvolutionCache+".tmp",EvolutionCache,true);evolutionFeed=next;
   ApplyEvolutionProducts();if(ready)Refresh(false);
  }catch(Exception ex){HubPerformanceTrace.Error("evolution.feed.refresh",ex);}
  finally{RefreshEvolutionBell();}
 }
 private EvolutionManual? RemoteManual(string id){
  if(evolutionFeed is not { } feed || !feed.manuals.TryGetValue(id,out var local) || local is null)return null;
  var locale=new[]{"en","it","es","fr","de"}[Index];return local.TryGetValue(locale,out var translated)?translated:local.TryGetValue("en",out var english)?english:null;
 }
 private List<EvolutionNews> EvolutionNewsItems(){
  var list=evolutionFeed?.news.ToList()??new List<EvolutionNews>();
  foreach(var t in evolutionFeed?.themes??new List<EvolutionTheme>())list.Add(new EvolutionNews("theme-"+t.id+"@"+t.version,"themes",new[]{t.name,t.name,t.name,t.name,t.name},new[]{"FL Studio theme · test v"+t.version,"Tema FL Studio · test v"+t.version,"Tema FL Studio · prueba v"+t.version,"Thème FL Studio · test v"+t.version,"FL Studio Theme · Test v"+t.version}));
  return list;
 }
 private int EvolutionUnreadCount=>EvolutionNewsItems().Count(n=>!EvolutionIsRead(n.id));
 private bool EvolutionIsRead(string id)=>evolutionRead.Contains(id);
 private void MarkEvolutionRead(string id,bool save=true){evolutionRead.Add(id);if(save){SaveEvolutionRead();RefreshEvolutionBell();}}
 private void SaveEvolutionRead(){try{Directory.CreateDirectory(HubBuildIdentity.SettingsRoot);File.WriteAllText(EvolutionReadFile+".tmp",JsonSerializer.Serialize(evolutionRead));File.Move(EvolutionReadFile+".tmp",EvolutionReadFile,true);}catch(Exception ex){HubPerformanceTrace.Error("evolution.news.read",ex);}}
 private void ShowEvolutionHint(){
  if(!IsLoaded||!IsVisible||WindowState==WindowState.Minimized||EvolutionUnreadCount==0||evolutionPopup?.IsOpen==true)return;
  CloseEvolutionHint();
  var text=new TextBlock{Text=T2("New content — open the bell above","Nuovi contenuti — apri la campanella in alto","Nuevo contenido — abre la campana","Nouveau contenu — ouvrez la cloche","Neue Inhalte — Glocke oben öffnen"),TextWrapping=TextWrapping.Wrap,MaxWidth=290,Foreground=(Brush)FindResource("FgBrush"),Padding=new Thickness(10)};
  evolutionHint=new Popup{PlacementTarget=EvolutionBell,Placement=PlacementMode.Bottom,HorizontalOffset=-220,StaysOpen=true,AllowsTransparency=true,IsHitTestVisible=false,Child=new Border{Child=text,Background=(Brush)FindResource("BgBrush"),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8)}};
  evolutionHint.IsOpen=true;evolutionHintTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};evolutionHintTimer.Tick+=(_,_)=>CloseEvolutionHint();evolutionHintTimer.Start();
  Closed+=(_,_)=>CloseEvolutionHint();
 }
 private void CloseEvolutionHint(){evolutionHintTimer?.Stop();evolutionHintTimer=null;if(evolutionHint!=null)evolutionHint.IsOpen=false;evolutionHint=null;}
 private static string HashThemeFile(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
 private string ThemeFile(EvolutionTheme t,string path)=>Path.Combine(path,"Evolution Themes",t.name+".flstheme");
 private string ThemeReceiptFile(EvolutionTheme t,string path)=>Path.Combine(HubBuildIdentity.SettingsRoot,"theme-receipts",t.id+"-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())))+".json");
 private ThemeReceipt? ReadThemeReceipt(EvolutionTheme t,string path){try{return JsonSerializer.Deserialize<ThemeReceipt>(File.ReadAllText(ThemeReceiptFile(t,path)));}catch{return null;}}
 private static bool NoReparse(string path){try{for(var p=Path.GetFullPath(path);!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){if((File.Exists(p)||Directory.Exists(p))&&File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))return false;if(p==Path.GetPathRoot(p))break;}return true;}catch{return false;}}
 private bool OwnedTheme(EvolutionTheme t,string path){try{var dest=ThemeFile(t,path);var receipt=ReadThemeReceipt(t,path);return receipt!=null&&File.Exists(dest)&&NoReparse(dest)&&string.Equals(receipt.path,dest,StringComparison.OrdinalIgnoreCase)&&string.Equals(receipt.sha256,HashThemeFile(dest),StringComparison.OrdinalIgnoreCase);}catch{return false;}}
 private static string VariantThemeText(EvolutionTheme t){
  var values=BuildNeonTheme().TrimStart('\uFEFF').Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split('=',2)).Where(a=>a.Length==2).ToDictionary(a=>a[0],a=>a[1],StringComparer.Ordinal);
  int Bgr(string hex){var c=(Color)ColorConverter.ConvertFromString(hex);return unchecked((int)(0xFF000000u|((uint)c.B<<16)|((uint)c.G<<8)|c.R));}
  void Set(string key,string color)=>values[key]=Bgr(color).ToString(System.Globalization.CultureInfo.InvariantCulture);
  var p=t.palette;values["BackMode"]="0";values.Remove("BackPicFilename");values.Remove("BackHTMLFileName");Set("BackColor",p[0]);Set("TextColor",p[4]);Set("Selected",p[2]);Set("Highlight",p[3]);Set("Mute",p[5]);Set("Option",p[5]);Set("StepEven",p[1]);Set("StepOdd",p[6]);
  foreach(var prefix in new[]{"PR","PL","EE"})values[prefix+"Gridback"]=(Bgr(p[6])&0xFFFFFF).ToString(System.Globalization.CultureInfo.InvariantCulture);
  for(int i=0;i<6;i++)Set("Meter"+i,new[]{p[5],p[2],p[3],p[4],"#E0B56D","#F27686"}[i]);
  for(int i=0;i<16;i++)Set("NoteColor"+i,new[]{p[2],p[3],p[5],p[4],"#87B9DC","#8ED7B4","#D4A8EC","#DAB18E"}[i%8]);
  return "\uFEFF"+string.Join("\r\n",values.Select(kv=>kv.Key+"="+kv.Value))+"\r\n";
 }
 private void InstallEvolutionTheme(EvolutionTheme t,string path){
  if(!IsFlThemesFolder(path)||Directory.GetParent(path)?.Parent?.Exists!=true||!NoReparse(path))throw new IOException("Invalid FL Studio Themes folder.");
  var dest=ThemeFile(t,path);var pack=Path.GetDirectoryName(dest)!;if(!NoReparse(pack)||!NoReparse(dest))throw new IOException("Unsafe theme path.");
  var exists=File.Exists(dest);if(exists&&!OwnedTheme(t,path))throw new IOException("Existing unverified theme will not be overwritten.");
  Directory.CreateDirectory(pack);var indexFile=Path.Combine(path,"Evolution Themes.ini");if(!NoReparse(indexFile))throw new IOException("Unsafe theme index.");
  if(!File.Exists(indexFile)){using var stream=new FileStream(indexFile,FileMode.CreateNew);var bytes=Encoding.UTF8.GetBytes("[Ini]\r\nVersion=1\r\n");stream.Write(bytes);}
  var receiptPath=ThemeReceiptFile(t,path);Directory.CreateDirectory(Path.GetDirectoryName(receiptPath)!);
  string? backup=null;var temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";bool moved=false;
  try{if(exists){var backupRoot=Path.Combine(HubBuildIdentity.SettingsRoot,"ThemeBackups",DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(backupRoot);backup=Path.Combine(backupRoot,Path.GetFileName(dest));File.Copy(dest,backup,false);}
   File.WriteAllText(temp,VariantThemeText(t),new UTF8Encoding(false));var hash=HashThemeFile(temp);
   if(exists&&!OwnedTheme(t,path))throw new IOException("Theme changed during update.");
   File.Move(temp,dest,exists);moved=true;
   File.WriteAllText(receiptPath+".tmp",JsonSerializer.Serialize(new ThemeReceipt(t.version,dest,hash)));File.Move(receiptPath+".tmp",receiptPath,true);
  }catch{if(moved){try{if(backup!=null)File.Copy(backup,dest,true);else File.Delete(dest);}catch{}}throw;}
  finally{try{File.Delete(temp);}catch{}}
 }
 private Action AppendEvolutionThemes(StackPanel panel,Window dialog,Func<string> currentPath){
  panel.Children.Add(ExtraText(T2("FL Studio theme collection · test","Collezione temi FL Studio · test","Colección FL Studio · prueba","Collection FL Studio · test","FL Studio Themes · Test"),true));
  panel.Children.Add(ExtraText(T2("Palette previews, no branding. Select the theme manually in FL Studio. Compatibility still needs testing.","Anteprime delle palette, senza marchio. Seleziona il tema manualmente in FL Studio. Compatibilità da collaudare.","Vistas de paletas sin marca. Selecciona el tema manualmente en FL Studio. Compatibilidad por probar.","Aperçus des palettes sans marque. Sélectionnez le thème dans FL Studio. Compatibilité à tester.","Farbvorschau ohne Branding. Theme in FL Studio manuell auswählen. Kompatibilität noch zu testen.")));
  var grid=new UniformGrid{Columns=2};panel.Children.Add(grid);var refresh=new List<Action>();
  foreach(var t in evolutionFeed?.themes??new List<EvolutionTheme>()){
   var card=new StackPanel();card.Children.Add(ExtraText(t.name+" · v"+t.version,true));
   var swatches=new UniformGrid{Columns=7,Height=30,Margin=new Thickness(0,0,0,8)};
   foreach(var color in t.palette)swatches.Children.Add(new Border{Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),CornerRadius=new CornerRadius(3),Margin=new Thickness(1)});
   card.Children.Add(swatches);var status=ExtraText("");card.Children.Add(status);
   Button? remove=null;Button? install=null;
   void Update(){string p=currentPath();bool owned=OwnedTheme(t,p);var receipt=ReadThemeReceipt(t,p);bool present=File.Exists(ThemeFile(t,p));status.Text=owned?T2("Installed","Installato","Instalado","Installé","Installiert")+" · v"+receipt!.version:present?T2("External / modified","Esterno / modificato","Externo / modificado","Externe / modifié","Extern / verändert"):T2("Not installed","Non installato","No instalado","Non installé","Nicht installiert");if(install!=null){install.Content=owned?T2("Update / reinstall","Aggiorna / reinstalla","Actualizar / reinstalar","Mettre à jour / réinstaller","Aktualisieren / neu installieren"):T2("Install","Installa","Instalar","Installer","Installieren");install.IsEnabled=!present||owned;}if(remove!=null)remove.IsEnabled=owned;}
   install=ExtraAction(T2("Install","Installa","Instalar","Installer","Installieren"),(_,_)=>{if(NeonDialog.Show(dialog,t.name+"\n"+currentPath(),dialog.Title,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;try{InstallEvolutionTheme(t,currentPath());Update();}catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}});
   remove=ExtraAction(T2("Remove","Rimuovi","Eliminar","Supprimer","Entfernen"),(_,_)=>{string p=currentPath();if(!OwnedTheme(t,p)||NeonDialog.Show(dialog,t.name+"\n"+ThemeFile(t,p),dialog.Title,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;try{if(!OwnedTheme(t,p))throw new IOException("Theme changed.");File.Delete(ThemeFile(t,p));File.Delete(ThemeReceiptFile(t,p));Update();}catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}});
   card.Children.Add(install);card.Children.Add(remove);grid.Children.Add(ExtraCard(card));refresh.Add(Update);Update();
  }
  return ()=>{foreach(var action in refresh)action();};
 }
}
