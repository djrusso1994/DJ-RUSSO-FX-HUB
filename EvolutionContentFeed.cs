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
 private record EvolutionTheme(string id,string name,string version,string[] palette,ThemeArtwork? artwork=null);
 private record EvolutionNews(string id,string action,string[] title,string[] text);
 private record EvolutionManual(string install,string[] body);
 private record EvolutionExtra(string id,string category,string version,string[] title,string[] description,string url,long bytes,string sha256);
 private record EvolutionFeed(int schemaVersion,string channel,int revision,List<EvolutionTheme> themes,List<EvolutionNews> news,Dictionary<string,Dictionary<string,EvolutionManual>> manuals,List<PluginInfo>? products=null,List<ModularPackageService.Release>? releases=null,List<ModularPackageService.Release>? productReleases=null,List<EvolutionReleaseNote>? releaseNotes=null,ModularPackageService.Release? vocalDelivery=null,List<EvolutionExtra>? extras=null);
 private record ThemeReceipt(string version,string path,string sha256,Dictionary<string,string>? files=null);
 private EvolutionFeed? evolutionFeed;
 private static IEnumerable<ModularPackageService.Release> AllModularReleases(EvolutionFeed? feed)=>(feed?.releases??new List<ModularPackageService.Release>()).Concat(feed?.productReleases??new List<ModularPackageService.Release>());
 private ModularPackageService.Release? ModularReleaseFor(string id)=>AllModularReleases(evolutionFeed).FirstOrDefault(r=>r.productId==id||r.effectIds?.Contains(id,StringComparer.OrdinalIgnoreCase)==true);
 private List<PluginInfo>? bundledProductCatalog;
 // Remote additions are metadata only until a compatible verified installer is available.
 private void ApplyEvolutionProducts(){
  if(bundledProductCatalog==null)return;
  var additions=evolutionFeed?.products??new List<PluginInfo>();
  var reserved=bundledProductCatalog.Select(p=>p.id).ToHashSet(StringComparer.OrdinalIgnoreCase);
  plugins=bundledProductCatalog.Concat(additions.Where(p=>!reserved.Contains(p.id))).Select(p=>p.status=="Planned"&&ModularReleaseFor(p.id) is { } r&&r.kind==p.kind?p with {status="ReleaseCandidate",version=r.version}:p).ToList();
 }
 private readonly HashSet<string> evolutionRead=new(StringComparer.Ordinal);
 private readonly Dictionary<string,DateTime> evolutionReadDates=new(StringComparer.Ordinal);
 private readonly HashSet<string> evolutionDismissed=new(StringComparer.Ordinal);
 private string EvolutionNewsStateFile=>Path.Combine(HubBuildIdentity.SettingsRoot,"evolution-news-state.json");
 private record NewsState(Dictionary<string,DateTime> read, string[] dismissed);
 private void LoadNewsState(){
  try{var state=JsonSerializer.Deserialize<NewsState>(File.ReadAllText(EvolutionNewsStateFile));if(state!=null){foreach(var p in state.read)evolutionReadDates[p.Key]=p.Value;foreach(var id in state.dismissed)evolutionDismissed.Add(id);}}catch{}
  foreach(var id in evolutionRead)if(!evolutionReadDates.ContainsKey(id))evolutionReadDates[id]=DateTime.UtcNow;
  foreach(var id in evolutionReadDates.Keys)evolutionRead.Add(id);
 }
 private bool ImportantNews(string id)=>id.StartsWith("vocal-repair@",StringComparison.Ordinal)||id.StartsWith("update-",StringComparison.Ordinal)||id.StartsWith("release-",StringComparison.Ordinal);
 private void DismissNews(IEnumerable<EvolutionNews> news){foreach(var n in news){evolutionDismissed.Add(n.id);MarkEvolutionRead(n.id,false);}SaveEvolutionRead();}
 private void SaveNewsState(){try{Directory.CreateDirectory(HubBuildIdentity.SettingsRoot);File.WriteAllText(EvolutionNewsStateFile+".tmp",JsonSerializer.Serialize(new NewsState(evolutionReadDates,evolutionDismissed.ToArray())));File.Move(EvolutionNewsStateFile+".tmp",EvolutionNewsStateFile,true);}catch(Exception ex){HubPerformanceTrace.Error("evolution.news.state",ex);}}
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
  foreach(var t in x.themes)if(!ValidThemeArtwork(t.artwork)||(IsOriginalTheme(t)&&t.name!=NeonThemeName))throw new InvalidDataException("Invalid theme artwork or original theme identity.");
  if(x.themes.Select(t=>t.name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=x.themes.Count)throw new InvalidDataException("Duplicate theme name.");
  foreach(var n in x.news)if(!SafeId(n.id)||(!ValidEvolutionAction(n.action))||n.title==null||n.title.Length!=5||n.title.Any(s=>!SafeText(s,120))||n.text==null||n.text.Length!=5||n.text.Any(s=>!SafeText(s,1000)))throw new InvalidDataException("Invalid news.");
  foreach(var p in x.manuals){if(!SafeId(p.Key)||p.Value==null||p.Value.Count>5)throw new InvalidDataException("Invalid manual.");foreach(var l in p.Value){if(!new[]{"en","it","es","fr","de"}.Contains(l.Key)||l.Value==null||!SafeText(l.Value.install,2500)||l.Value.body==null||l.Value.body.Length!=4||l.Value.body.Any(s=>!SafeText(s,6000)))throw new InvalidDataException("Invalid manual section.");}}
  if(x.products!=null){
   if(x.products.Count>100)throw new InvalidDataException("Too many product entries.");
   foreach(var p in x.products){
    if(p==null||!SafeId(p.id)||!SafeText(p.name,80)||!SafeText(p.category,40)||p.status!="Planned"||(p.kind!="vst3"&&p.kind!="standalone")||p.detector!=null||(p.logo!=null&&!SafeId(p.logo))||(p.version!=null&&!Version.TryParse(p.version,out _)))throw new InvalidDataException("Unsupported remote product entry.");
   }
   if(x.products.Select(p=>p.id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=x.products.Count)throw new InvalidDataException("Duplicate remote product ID.");
  }
  var allReleases=AllModularReleases(x).ToArray();
  if(allReleases.Length>50)throw new InvalidDataException("Too many modular releases.");
  foreach(var release in allReleases)ModularPackageService.ValidateRelease(release);
  if(x.vocalDelivery is { } delivery){ModularPackageService.ValidateRelease(delivery);if(delivery.productId!=VocalPreview.ProductId||delivery.executable!=VocalPreview.Executable||delivery.kind!="standalone"||allReleases.Any(r=>r.productId==delivery.productId))throw new InvalidDataException("Invalid Vocal application delivery.");}
  if(allReleases.Select(r=>r.productId).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=allReleases.Length)throw new InvalidDataException("Duplicate modular release.");
  var claimed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var r in allReleases)foreach(var id in new[]{r.productId}.Concat(r.effectIds??Array.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase))if(!claimed.Add(id))throw new InvalidDataException("Overlapping modular effect IDs.");
  ValidateReleaseNotes(x.releaseNotes);
  ValidateRemoteExtras(x.extras);
  return x;
 }
 private void InitializeEvolutionFeed(){
  if(!HubBuildIdentity.IsTest)return;
  bundledProductCatalog=plugins.ToList();
  try{evolutionFeed=ParseEvolutionFeed(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"evolution-content.json")));}catch(Exception ex){HubPerformanceTrace.Error("evolution.feed.bundled",ex);}
  try{var cached=ParseEvolutionFeed(File.ReadAllText(EvolutionCache));if(evolutionFeed==null||cached.revision>=evolutionFeed.revision)evolutionFeed=cached;}catch{}
  try{foreach(var id in JsonSerializer.Deserialize<string[]>(File.ReadAllText(EvolutionReadFile))??Array.Empty<string>())if(id.Length<=160)evolutionRead.Add(id);}catch{}
  LoadNewsState();SaveNewsState();
  ApplyEvolutionProducts();
  var newsClock=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMinutes(5)};newsClock.Tick+=async (_,_)=>{if(!HubPerformanceTrace.Auto&&!OperationBusy)await RefreshLiveNews();};newsClock.Start();Closed+=(_,_)=>newsClock.Stop();
  ContentRendered+=StartEvolutionCheckOnce;
 }
 private bool evolutionStartupChecked;
 private async void StartEvolutionCheckOnce(object? sender,EventArgs e){
  ContentRendered-=StartEvolutionCheckOnce;
  if(evolutionStartupChecked)return;evolutionStartupChecked=true;
  // Refresh() replaces ItemsSource and destroys the visual cards used by the welcome wave.
  await startupWaveFinished.Task;
  if(!IsLoaded)return;
  await RefreshVocalUiStateAsync();
  if(!IsLoaded)return;
  if(ready){if(VocalUiManaged||VocalPreviewDetected)RefreshEvolutionWhenIdle();else if(selectedProductId==VocalPreview.ProductId)UpdateSelectedProductPanel();}
  RefreshEvolutionBell();
  if(!HubPerformanceTrace.Auto){await RefreshLiveNews();ShowEvolutionHint();ScheduleSizeMetadata();}
 }
 // Local UI refresh only; this does not schedule another network request.
 private DispatcherTimer? evolutionUiRefresh;
 private void RefreshEvolutionWhenIdle(){
  if(!IsLoaded)return;
  if(!OperationBusy){evolutionUiRefresh?.Stop();Refresh(false);return;}
  if(evolutionUiRefresh==null){
   evolutionUiRefresh=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(350)};
   evolutionUiRefresh.Tick+=(_,_)=>{if(!OperationBusy){evolutionUiRefresh.Stop();if(IsLoaded)Refresh(false);}};
   Closed+=(_,_)=>evolutionUiRefresh.Stop();
  }
  evolutionUiRefresh.Start();
 }
 private bool liveNewsBusy;
 private bool? catalogOnline;
 private string LiveCatalogStatus()=>catalogOnline==true?T2("Catalog synchronized · automatic checks enabled","Catalogo sincronizzato · controlli automatici attivi","Catálogo sincronizado · controles automáticos activos","Catalogue synchronisé · contrôles automatiques actifs","Katalog synchronisiert · automatische Prüfungen aktiv"):catalogOnline==false?T2("Offline catalog · automatic retry enabled","Catalogo locale · nuovo tentativo automatico","Catálogo local · reintento automático","Catalogue local · nouvelle tentative automatique","Lokaler Katalog · automatische Wiederholung"):T2("Local catalog · automatic sync enabled","Catalogo locale · sincronizzazione automatica attiva","Catálogo local · sincronización automática activa","Catalogue local · synchronisation automatique active","Lokaler Katalog · automatische Synchronisierung aktiv");
 private async Task RefreshLiveNews(){
  if(liveNewsBusy||!IsLoaded)return;liveNewsBusy=true;
  try{var feed=RefreshEvolutionFeedAsync();await Task.WhenAll(feed,RefreshRemixNewsAsync());if(!IsLoaded)return;catalogOnline=await feed;if(!OperationBusy)StatusText.Text=LiveCatalogStatus();RefreshEvolutionBell();if(evolutionPopup?.IsOpen==true){BuildEvolutionPopup();ScheduleNotificationTypography();}ScheduleSizeMetadata();}
  finally{liveNewsBusy=false;}
 }
 private Task<bool>? evolutionRefreshTask;
 private Task<bool> RefreshEvolutionFeedAsync(){
  if(evolutionRefreshTask is { IsCompleted:false })return evolutionRefreshTask;
  return evolutionRefreshTask=RefreshEvolutionFeedCoreAsync();
 }
 private async Task<bool> RefreshEvolutionFeedCoreAsync(){
  try{
   using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
   using var http=new HttpClient();http.DefaultRequestHeaders.UserAgent.ParseAdd("DJRussoFXHub/Evolution");
   using var response=await http.GetAsync(EvolutionContentUrl+"?r="+DateTimeOffset.UtcNow.ToUnixTimeSeconds()/60,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
   response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>262144)throw new InvalidDataException("Content catalog too large.");
   await using var stream=await response.Content.ReadAsStreamAsync(timeout.Token);using var memory=new MemoryStream();var buffer=new byte[8192];
   while(true){int read=await stream.ReadAsync(buffer.AsMemory(),timeout.Token);if(read==0)break;if(memory.Length+read>262144)throw new InvalidDataException("Content catalog too large.");memory.Write(buffer,0,read);}
   var raw=Encoding.UTF8.GetString(memory.ToArray());var next=await Task.Run(()=>ParseEvolutionFeed(raw));
   if(evolutionFeed!=null&&next.revision<evolutionFeed.revision)return false;
   if(evolutionFeed!=null&&next.revision==evolutionFeed.revision)return true;
   await Task.Run(()=>{Directory.CreateDirectory(HubBuildIdentity.SettingsRoot);File.WriteAllText(EvolutionCache+".tmp",raw,new UTF8Encoding(false));File.Move(EvolutionCache+".tmp",EvolutionCache,true);});evolutionFeed=next;
   ApplyEvolutionProducts();if(ready)RefreshEvolutionWhenIdle();return true;
  }catch(Exception ex){HubPerformanceTrace.Error("evolution.feed.refresh",ex);return false;}
  finally{RefreshEvolutionBell();}
 }
 private EvolutionManual? RemoteManual(string id){
  if(evolutionFeed is not { } feed || !feed.manuals.TryGetValue(id,out var local) || local is null)return null;
  var locale=new[]{"en","it","es","fr","de"}[Index];return local.TryGetValue(locale,out var translated)?translated:local.TryGetValue("en",out var english)?english:null;
 }
 private string? KnownInstalledVersion(string id){
  if(id==VocalPreview.ProductId)return VocalPreviewDetected?VocalUiVersion:null;
  var managed=GenericInstalledVersion(id);if(managed!=null)return managed;
  // Legacy VST adapters only report a version when the pinned binary is detected.
  if(id=="meter-x"){
   try{if(File.Exists(MeterExePath)&&string.Equals(HashThemeFile(MeterExePath),HashThemeFile(BundledMeterPath),StringComparison.OrdinalIgnoreCase))return BundledVersion(id);}catch{}
   return null;
  }
  var known=id switch{
   "fx-shell" or "sidechain-x" or "reverse-fx" or "stutter-fx"=>ShellInstaller.GetState() is ShellInstaller.State.Managed or ShellInstaller.State.ExternalSameBinary,
   "reverb-x"=>ReverbInstaller.GetState() is ReverbInstaller.State.Managed or ReverbInstaller.State.ExternalSameBinary,
   "delay-x"=>DelayInstaller.GetState() is DelayInstaller.State.Managed or DelayInstaller.State.ExternalSameBinary,
   "compressor-x"=>CompressorInstaller.GetState() is CompressorInstaller.State.Managed or CompressorInstaller.State.ExternalSameBinary,
   "eq-x"=>EqInstaller.GetState() is EqInstaller.State.Managed or EqInstaller.State.ExternalSameBinary,
   "drive-x"=>DriveInstaller.GetState() is DriveInstaller.State.Managed or DriveInstaller.State.ExternalSameBinary,
   "stereo-x"=>StereoInstaller.GetState() is StereoInstaller.State.Managed or StereoInstaller.State.ExternalSameBinary,
   "auto-master-x"=>AutoMasterInstaller.GetState() is AutoMasterInstaller.State.Managed or AutoMasterInstaller.State.ExternalSameBinary,
   "transient-x"=>TransientInstaller.GetState() is TransientInstaller.State.Managed or TransientInstaller.State.ExternalSameBinary,
   "pitch-x"=>PitchInstaller.GetState() is PitchInstaller.State.Managed or PitchInstaller.State.ExternalSameBinary,
   _=>false};
  return known?BundledVersion(id):null;
 }
 private bool HasEvolutionUpdate(string id)=>id==VocalPreview.ProductId?VocalDownloadAvailable&&VocalUiManaged&&Version.Parse(AvailableVocalVersion)>Version.Parse(VocalUiVersion):ModularReleaseFor(id) is { } r&&Version.TryParse(r.version,out var remote)&&Version.TryParse(KnownInstalledVersion(id),out var local)&&remote>local;
 private string EvolutionUpdateLabel=>T2("Update available","Aggiornamento disponibile","Actualización disponible","Mise à jour disponible","Update verfügbar");
 private string EvolutionVersionLabel(PluginInfo p){
  var installed=KnownInstalledVersion(p.id);
  if(p.id==VocalPreview.ProductId&&VocalUiManaged)return "v"+VocalUiVersion+(HasEvolutionUpdate(p.id)?" → v"+AvailableVocalVersion:"");
  return installed!=null&&ModularReleaseFor(p.id) is { } r?"v"+installed+(HasEvolutionUpdate(p.id)?" → v"+r.version:""):CatalogVersion(p);
 }
 private string ReleaseNewsId(string id,string version,string? legacyNote=null){
  var key="release-"+id+"@"+version;
  var aliases=new[]{"update-"+id+"@"+version,"available-"+id+"@"+version,legacyNote??""};
  foreach(var old in aliases){if(evolutionRead.Contains(old)&&evolutionRead.Add(key))evolutionReadDates[key]=evolutionReadDates.TryGetValue(old,out var date)?date:DateTime.UtcNow;if(evolutionDismissed.Contains(old))evolutionDismissed.Add(key);}
  return key;
 }
 private List<EvolutionNews> EvolutionNewsItems(){
  var list=(evolutionFeed?.news??new List<EvolutionNews>()).Where(n=>!n.id.StartsWith("evolution-test",StringComparison.Ordinal)&&n.id!="vocal-license-review"&&n.id!="evolution-content-1"&&n.id!="theme-artwork-2").ToList();
  foreach(var note in ReleaseNotesFor(null).GroupBy(n=>n.productId,StringComparer.OrdinalIgnoreCase).Select(g=>g.First())){
   if(note.productId=="themes"||evolutionFeed?.themes.Any(t=>t.id==note.productId)==true)continue;
   var product=plugins.FirstOrDefault(p=>p.id==note.productId||ModularReleaseFor(note.productId)?.effectIds?.Contains(p.id)==true);
   if(note.productId!="hub"&&product==null)continue;
   if(product!=null&&HasEvolutionUpdate(product.id))continue; // one actionable update notification per release
   string action=note.productId=="hub"?"guide":"product:"+product!.id;
   var changes=note.sections.SelectMany(s=>s.lines).ToArray();if(changes.Length==0)continue;
   var summary=Enumerable.Range(0,5).Select(i=>string.Join("\n",changes.Take(3).Select(line=>"• "+line[i]))).ToArray();
   var title=note.title.Select(s=>s+" · v"+note.version).ToArray();
   list.Add(new EvolutionNews(note.productId=="hub"?"notes-"+note.id:ReleaseNewsId(note.productId,note.version,"notes-"+note.id),action,title,summary));
  }
  if(VocalPreviewIncomplete)list.Add(new EvolutionNews("vocal-repair@"+VocalUiVersion,"product:"+VocalPreview.ProductId,new[]{"VOCAL REMOVER X","VOCAL REMOVER X","VOCAL REMOVER X","VOCAL REMOVER X","VOCAL REMOVER X"},new[]{"Incomplete installation — repair required","Installazione incompleta — riparazione necessaria","Instalación incompleta — reparar","Installation incomplète — réparer","Unvollständige Installation — reparieren"}));
  foreach(var t in evolutionFeed?.themes??new List<EvolutionTheme>()){
   var note=ReleaseNotesFor(t.id).FirstOrDefault(n=>n.version==t.version);
   var changes=note?.sections.SelectMany(s=>s.lines).ToArray()??new[]{new[]{"Theme and wallpaper available","Tema e wallpaper disponibili","Tema y fondo disponibles","Thème et fond disponibles","Theme und Hintergrund verfügbar"}};
   list.Add(new EvolutionNews("theme-"+t.id+"@"+t.version,"themes",Enumerable.Repeat(t.name+" · v"+t.version,5).ToArray(),Enumerable.Range(0,5).Select(i=>string.Join("\n",changes.Select(line=>line[i]))).ToArray()));
  }
  foreach(var r in AllModularReleases(evolutionFeed)){
   if(!HasEvolutionUpdate(r.productId))continue;
   var product=plugins.FirstOrDefault(p=>p.id==r.productId||r.effectIds?.Contains(p.id)==true);
   if(product==null)continue;
   var name=r.productId=="fx-shell"?"FX SHELL":product.name;
   var change="v"+KnownInstalledVersion(r.productId)+" → v"+r.version;
   list.Add(new EvolutionNews(ReleaseNewsId(r.productId,r.version,ReleaseNotesFor(r.productId).FirstOrDefault(n=>n.version==r.version) is { } note?"notes-"+note.id:null),"product:"+product.id,new[]{name,name,name,name,name},
    UpdateNewsText(r.productId,r.version,change)));
  }
  if(HasEvolutionUpdate(VocalPreview.ProductId)&&!AllModularReleases(evolutionFeed).Any(r=>r.productId==VocalPreview.ProductId)){var change="v"+VocalUiVersion+" → v"+AvailableVocalVersion;list.Add(new EvolutionNews(ReleaseNewsId(VocalPreview.ProductId,AvailableVocalVersion,ReleaseNotesFor(VocalPreview.ProductId).FirstOrDefault(n=>n.version==AvailableVocalVersion) is { } vocalNote?"notes-"+vocalNote.id:null),"product:"+VocalPreview.ProductId,new[]{"VOCAL REMOVER X","VOCAL REMOVER X","VOCAL REMOVER X","VOCAL REMOVER X","VOCAL REMOVER X"},UpdateNewsText(VocalPreview.ProductId,AvailableVocalVersion,change)));}
  list.AddRange(BuildRemixNews(liveRemixItems,remixBaseline));
  list.AddRange(BuildExtraNews(evolutionFeed?.extras??new List<EvolutionExtra>()));
  foreach(var r in AllModularReleases(evolutionFeed)){
   if(HasEvolutionUpdate(r.productId)||ReleaseNotesFor(r.productId).Any(n=>n.version==r.version))continue;
   var p=plugins.FirstOrDefault(p=>p.id==r.productId||r.effectIds?.Contains(p.id)==true);if(p==null)continue;
   list.Add(new EvolutionNews(ReleaseNewsId(r.productId,r.version),"product:"+p.id,Enumerable.Repeat(p.name+" · v"+r.version,5).ToArray(),new[]{"Package available","Pacchetto disponibile","Paquete disponible","Paquet disponible","Paket verfügbar"}));
  }
  list=list.GroupBy(n=>n.id,StringComparer.Ordinal).Select(group=>group.First()).ToList();
  bool changed=false;
  foreach(var n in list)if(!ImportantNews(n.id)&&evolutionReadDates.TryGetValue(n.id,out var date)&&date<=DateTime.UtcNow.AddDays(-7))changed|=evolutionDismissed.Add(n.id);
  if(changed)SaveNewsState();
  return list.Where(n=>!evolutionDismissed.Contains(n.id)).ToList();
 }
 private int EvolutionUnreadCount=>EvolutionNewsItems().Count(n=>!EvolutionIsRead(n.id));
 private bool EvolutionIsRead(string id)=>evolutionRead.Contains(id);
 private void MarkEvolutionRead(string id,bool save=true){evolutionRead.Add(id);if(!evolutionReadDates.ContainsKey(id))evolutionReadDates[id]=DateTime.UtcNow;if(save){SaveEvolutionRead();RefreshEvolutionBell();}}
 private void SaveEvolutionRead(){try{Directory.CreateDirectory(HubBuildIdentity.SettingsRoot);File.WriteAllText(EvolutionReadFile+".tmp",JsonSerializer.Serialize(evolutionRead));File.Move(EvolutionReadFile+".tmp",EvolutionReadFile,true);SaveNewsState();}catch(Exception ex){HubPerformanceTrace.Error("evolution.news.read",ex);}}
 private void ShowEvolutionHint(){
  if(!IsLoaded||!IsVisible||WindowState==WindowState.Minimized||EvolutionUnreadCount==0||evolutionPopup?.IsOpen==true)return;
  CloseEvolutionHint();
  int count=EvolutionUnreadCount;
  var body=new DockPanel{Width=Math.Min(336,GlassModal.AvailableWorkArea(this).Width-20)};
  var glyph=GlassModal.VectorGlyph("M4,14 H20 L17,11 V7 A5,5 0 0 0 7,7 V11 Z M10,17 Q12,20 14,17",(Brush)FindResource("SecondaryBrush"),24);
  var plate=new Border{Child=glyph,Background=GlassModal.ReadableSurface(this,true),CornerRadius=new CornerRadius(8),Padding=new Thickness(9),Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(plate,Dock.Left);body.Children.Add(plate);
  var labels=new StackPanel();
  labels.Children.Add(new TextBlock{Text=T2("New content available","Nuovi contenuti disponibili","Nuevo contenido disponible","Nouveaux contenus disponibles","Neue Inhalte verfügbar"),Foreground=(Brush)FindResource("SecondaryBrush"),FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,FontSize=14});
  labels.Children.Add(new TextBlock{Text=count+" · "+T2("Unread notifications","Notifiche da leggere","Notificaciones sin leer","Notifications non lues","Ungelesene Meldungen"),Foreground=(Brush)FindResource("FgBrush"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0),FontSize=13});
  labels.Children.Add(new TextBlock{Text=T2("Open the bell to see what’s new.","Apri la campanella per scoprire le novità.","Abre la campana para ver las novedades.","Ouvrez la cloche pour voir les nouveautés.","Glocke öffnen, um Neuigkeiten zu sehen."),Foreground=(Brush)FindResource("InfoBrush"),TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,3,0,0)});
  var close=new Button{Width=24,Height=24,Padding=new Thickness(3),VerticalAlignment=VerticalAlignment.Top,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Cursor=System.Windows.Input.Cursors.Hand,ToolTip=T2("Close","Chiudi","Cerrar","Fermer","Schließen"),Content=GlassModal.VectorGlyph("M5,5 L19,19 M19,5 L5,19",(Brush)FindResource("FgBrush"),14)};
  close.Click+=(_,_)=>CloseEvolutionHint();
  DockPanel.SetDock(close,Dock.Right);body.Children.Add(close);
  body.Children.Add(labels);
  var frame=new Border{Child=body,Padding=new Thickness(11),Background=GlassModal.ReadableSurface(this),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12)};
  evolutionHint=new Popup{PlacementTarget=EvolutionBell,Placement=PlacementMode.Bottom,HorizontalOffset=40-body.Width-22,StaysOpen=true,AllowsTransparency=true,PopupAnimation=GraphicsProfile==0?PopupAnimation.None:PopupAnimation.Fade,IsHitTestVisible=true,Child=frame};
  evolutionHint.IsOpen=true;evolutionHintTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};evolutionHintTimer.Tick+=(_,_)=>CloseEvolutionHint();evolutionHintTimer.Start();
  Closed+=(_,_)=>CloseEvolutionHint();
 }
 private void CloseEvolutionHint(){evolutionHintTimer?.Stop();evolutionHintTimer=null;if(evolutionHint!=null)evolutionHint.IsOpen=false;evolutionHint=null;}
 private static string HashThemeFile(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
 private string ThemeFile(EvolutionTheme t,string path)=>IsOriginalTheme(t)?Path.Combine(path,"DJ RUSSO Themes",NeonThemeFile):Path.Combine(path,"Evolution Themes",t.name+".flstheme");
 private string ThemeReceiptFile(EvolutionTheme t,string path)=>Path.Combine(HubBuildIdentity.SettingsRoot,"theme-receipts",t.id+"-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())))+".json");
 private ThemeReceipt? ReadThemeReceipt(EvolutionTheme t,string path){
  try{
   var receipt=ThemeReceiptFile(t,path);
   if(File.Exists(receipt)){var data=JsonSerializer.Deserialize<ThemeReceipt>(File.ReadAllText(receipt));if(data!=null&&!string.IsNullOrEmpty(data.version)&&!string.IsNullOrEmpty(data.path))return data;}
   if(IsOriginalTheme(t)&&(OwnedNeonTheme(path)||RecognizeLegacyOriginalTheme(path))){
    var dest=ThemeFile(t,path);var pack=Path.GetDirectoryName(dest)!;
    return new ThemeReceipt("0.0.0",dest,HashThemeFile(dest),ThemeArtworkFiles(t).ToDictionary(n=>n,n=>HashThemeFile(Path.Combine(pack,n)),StringComparer.Ordinal));
   }
  }catch{}return null;
 }
 // Legacy stable installer used the exact same four names, embedded wallpaper and adaptive HTML.
 // Never infer ownership from a filename alone.
 private bool RecognizeLegacyOriginalTheme(string path){
  try{
   if(!IsFlThemesFolder(path))return false;
   var files=NeonManagedFiles(path);if(files.Any(p=>!NoReparse(p)||!File.Exists(p)))return false;
   if(new FileInfo(files[0]).Length>65536||new FileInfo(files[2]).Length>65536)return false;
   var theme=File.ReadAllText(files[0]).TrimStart('\uFEFF').Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries)
    .Select(line=>line.Split('=',2)).Where(parts=>parts.Length==2)
    .GroupBy(parts=>parts[0].Trim(),StringComparer.OrdinalIgnoreCase)
    .ToDictionary(g=>g.Key,g=>g.Last()[1].Trim(),StringComparer.OrdinalIgnoreCase);
   // FL Studio may save the same theme with reordered keys or user-adjusted colors.
   // Require the specific official background references AND original image identity below.
   if(!theme.TryGetValue("BackPicFilename",out var image)||!string.Equals(Path.GetFileName(image),NeonFlWallpaperFile,StringComparison.OrdinalIgnoreCase))return false;
   if(!theme.TryGetValue("BackHTMLFileName",out var html)||!string.Equals(Path.GetFileName(html),NeonFlHtmlFile,StringComparison.OrdinalIgnoreCase))return false;
   if(File.ReadAllText(files[2]).TrimStart('\uFEFF')!=BuildAdaptiveFlWallpaper())return false;
   using var original=OpenApprovedWallpaper();
   if(!string.Equals(Convert.ToHexString(SHA256.HashData(original)),HashThemeFile(files[1]),StringComparison.OrdinalIgnoreCase))return false;
   using var thumbnail=new MemoryStream();RenderNeonWallpaper(thumbnail,352,192);
   return string.Equals(Convert.ToHexString(SHA256.HashData(thumbnail.ToArray())),HashThemeFile(files[3]),StringComparison.OrdinalIgnoreCase);
  }catch{return false;}
 }
 private static bool NoReparse(string path){try{for(var p=Path.GetFullPath(path);!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){if((File.Exists(p)||Directory.Exists(p))&&File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))return false;if(p==Path.GetPathRoot(p))break;}return true;}catch{return false;}}
 private static string ThemeWallpaper(EvolutionTheme t)=>IsOriginalTheme(t)?NeonFlWallpaperFile:t.id+"-4k.jpg";
 private static string ThemeHtml(EvolutionTheme t)=>IsOriginalTheme(t)?NeonFlHtmlFile:t.id+"-background.html";
 private static string ThemeThumbnail(EvolutionTheme t)=>IsOriginalTheme(t)?NeonThumbnailFile:"thm"+t.name+".jpg";
 private static string[] ThemeArtworkFiles(EvolutionTheme t)=>new[]{ThemeWallpaper(t),ThemeHtml(t),ThemeThumbnail(t)};
 private bool OwnedTheme(EvolutionTheme t,string path){try{
  var dest=ThemeFile(t,path);var receipt=ReadThemeReceipt(t,path);
  if(receipt==null||!File.Exists(dest)||!NoReparse(dest)||!string.Equals(receipt.path,dest,StringComparison.OrdinalIgnoreCase)||!string.Equals(receipt.sha256,HashThemeFile(dest),StringComparison.OrdinalIgnoreCase))return false;
  if(receipt.files==null)return false;
  if(receipt.files.Count!=3||!ThemeArtworkFiles(t).All(receipt.files.ContainsKey))return false;
  var pack=Path.GetDirectoryName(dest)!;
  return receipt.files.All(kv=>{var p=Path.Combine(pack,kv.Key);return NoReparse(p)&&File.Exists(p)&&string.Equals(kv.Value,HashThemeFile(p),StringComparison.OrdinalIgnoreCase);});
 }catch{return false;}}
 private static string VariantThemeText(EvolutionTheme t){
  if(IsOriginalTheme(t))return BuildNeonTheme();
  var values=BuildNeonTheme().TrimStart('\uFEFF').Split(new[]{"\r\n","\n"},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split('=',2)).Where(a=>a.Length==2).ToDictionary(a=>a[0],a=>a[1],StringComparer.Ordinal);
  int Bgr(string hex){var c=(Color)ColorConverter.ConvertFromString(hex);return unchecked((int)(0xFF000000u|((uint)c.B<<16)|((uint)c.G<<8)|c.R));}
  void Set(string key,string color)=>values[key]=Bgr(color).ToString(System.Globalization.CultureInfo.InvariantCulture);
  var p=t.palette;values["BackMode"]="1";values["BackPicFilename"]=ThemeWallpaper(t);values["BackHTMLFileName"]=ThemeHtml(t);Set("BackColor",p[0]);Set("TextColor",p[4]);Set("Selected",p[2]);Set("Highlight",p[3]);Set("Mute",p[5]);Set("Option",p[5]);Set("StepEven",p[1]);Set("StepOdd",p[6]);
  foreach(var prefix in new[]{"PR","PL","EE"})values[prefix+"Gridback"]=(Bgr(p[6])&0xFFFFFF).ToString(System.Globalization.CultureInfo.InvariantCulture);
  for(int i=0;i<6;i++)Set("Meter"+i,new[]{p[5],p[2],p[3],p[4],"#E0B56D","#F27686"}[i]);
  for(int i=0;i<16;i++)Set("NoteColor"+i,new[]{p[2],p[3],p[5],p[4],"#87B9DC","#8ED7B4","#D4A8EC","#DAB18E"}[i%8]);
  return "\uFEFF"+string.Join("\r\n",values.Select(kv=>kv.Key+"="+kv.Value))+"\r\n";
 }
 private void InstallEvolutionTheme(EvolutionTheme t,string path,string? remoteWallpaper,string? remotePreview,bool recover=false){
  if(!IsFlThemesFolder(path)||Directory.GetParent(path)?.Parent?.Exists!=true||!NoReparse(path))throw new IOException("Invalid FL Studio Themes folder.");
  var dest=ThemeFile(t,path);var pack=Path.GetDirectoryName(dest)!;
  var files=new[]{Path.GetFileName(dest)}.Concat(ThemeArtworkFiles(t)).ToArray();
  if(!NoReparse(pack)||files.Any(x=>!NoReparse(Path.Combine(pack,x))||Directory.Exists(Path.Combine(pack,x))))throw new IOException("Unsafe theme path.");
  var exists=File.Exists(dest);var old=ReadThemeReceipt(t,path);
  if(exists&&!OwnedTheme(t,path)&&!recover)throw new IOException("Existing unverified theme will not be overwritten.");
  foreach(var name in ThemeArtworkFiles(t))if(!recover&&File.Exists(Path.Combine(pack,name))&&(!exists||old?.files?.ContainsKey(name)!=true))throw new IOException("Existing unverified artwork will not be overwritten: "+name);
  Directory.CreateDirectory(pack);var indexFile=Path.Combine(path,IsOriginalTheme(t)?"DJ RUSSO Themes.ini":"Evolution Themes.ini");if(!NoReparse(indexFile))throw new IOException("Unsafe theme index.");
  if(!File.Exists(indexFile)){using var stream=new FileStream(indexFile,FileMode.CreateNew);var bytes=Encoding.UTF8.GetBytes("[Ini]\r\nVersion=1\r\n");stream.Write(bytes);}
  var receiptPath=ThemeReceiptFile(t,path);Directory.CreateDirectory(Path.GetDirectoryName(receiptPath)!);
  var staging=Path.Combine(pack,".stage-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
  var backup=Path.Combine(HubBuildIdentity.SettingsRoot,"ThemeBackups",DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N"));
  var changed=new List<string>();
  try{
   File.WriteAllText(Path.Combine(staging,files[0]),VariantThemeText(t),new UTF8Encoding(false));
   using(var output=File.Create(Path.Combine(staging,ThemeWallpaper(t))))WriteThemeArtwork(t,output,3840,2160,remoteWallpaper);
   using(var output=File.Create(Path.Combine(staging,ThemeThumbnail(t))))WriteThemeArtwork(t,output,352,198,remotePreview);
   File.WriteAllText(Path.Combine(staging,ThemeHtml(t)),"<!doctype html><html><head>"+HubHtmlBrand.Favicon+"<meta http-equiv='X-UA-Compatible' content='IE=edge'><style>html,body{height:100%;margin:0;background:#090c12}body{background:url('"+ThemeWallpaper(t)+"') center center / contain no-repeat}</style></head><body></body></html>",Encoding.UTF8);
   var hashes=files.ToDictionary(x=>x,x=>HashThemeFile(Path.Combine(staging,x)),StringComparer.Ordinal);
   if(exists&&!OwnedTheme(t,path)&&!recover)throw new IOException("Theme changed during update.");
   if(!exists&&File.Exists(dest))throw new IOException("Theme appeared during installation.");
   Directory.CreateDirectory(backup);
   foreach(var name in files){var final=Path.Combine(pack,name);if(File.Exists(final)){
     if(!recover&&name!=files[0]&&old?.files?.ContainsKey(name)!=true)throw new IOException("Unverified artwork appeared.");
     if(!NoReparse(final))throw new IOException("Unsafe theme path.");
     File.Copy(final,Path.Combine(backup,name),false);
   }}
   foreach(var name in files){var final=Path.Combine(pack,name);File.Move(Path.Combine(staging,name),final,File.Exists(Path.Combine(backup,name)));changed.Add(name);}
   var extra=ThemeArtworkFiles(t).ToDictionary(x=>x,x=>hashes[x],StringComparer.Ordinal);
   File.WriteAllText(receiptPath+".tmp",JsonSerializer.Serialize(new ThemeReceipt(t.version,dest,hashes[files[0]],extra)));
   File.Move(receiptPath+".tmp",receiptPath,true);
  }catch{foreach(var name in changed.AsEnumerable().Reverse()){try{var final=Path.Combine(pack,name);var prev=Path.Combine(backup,name);if(File.Exists(prev))File.Copy(prev,final,true);else File.Delete(final);}catch{}}throw;}
  finally{try{Directory.Delete(staging,true);}catch{}}
 }
 private void RemoveEvolutionTheme(EvolutionTheme t,string path,bool recover=false){
  if(!IsFlThemesFolder(path)||!NoReparse(path)||(!recover&&!OwnedTheme(t,path)))throw new IOException("Theme or artwork changed.");
  var dest=ThemeFile(t,path);var pack=Path.GetDirectoryName(dest)!;
  var files=new[]{Path.GetFileName(dest)}.Concat(ThemeArtworkFiles(t)).ToArray();
  var backup=Path.Combine(HubBuildIdentity.SettingsRoot,"ThemeBackups",t.id+"-removed-"+Guid.NewGuid().ToString("N"));
  if(!NoReparse(backup))throw new IOException("Unsafe backup folder.");
  Directory.CreateDirectory(backup);
  if(files.Any(n=>!NoReparse(Path.Combine(pack,n))||Directory.Exists(Path.Combine(pack,n))))throw new IOException("Unsafe theme file.");
  files=files.Where(n=>File.Exists(Path.Combine(pack,n))).ToArray();
  foreach(var name in files)File.Copy(Path.Combine(pack,name),Path.Combine(backup,name),false);
  if((!recover&&!OwnedTheme(t,path))||files.Any(n=>!NoReparse(Path.Combine(pack,n))||!File.Exists(Path.Combine(pack,n))||HashThemeFile(Path.Combine(pack,n))!=HashThemeFile(Path.Combine(backup,n))))throw new IOException("Theme changed during backup.");
  var removed=new List<string>();
  try{
   foreach(var name in files){File.Delete(Path.Combine(pack,name));removed.Add(name);}
   File.Delete(ThemeReceiptFile(t,path));
  }catch{foreach(var name in removed)if(!File.Exists(Path.Combine(pack,name)))File.Copy(Path.Combine(backup,name),Path.Combine(pack,name),false);throw;}
  // Leave the shared FL Studio index and unrelated files untouched.
 }
 private string NeonReceiptPath(string path)=>Path.Combine(HubBuildIdentity.SettingsRoot,"theme-receipts","neon-ghost-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())))+".json");
 private string[] NeonManagedFiles(string path){
  var pack=Path.Combine(path,"DJ RUSSO Themes");
  return new[]{Path.Combine(pack,NeonThemeFile),Path.Combine(pack,NeonFlWallpaperFile),Path.Combine(pack,NeonFlHtmlFile),Path.Combine(pack,NeonThumbnailFile)};
 }
 private void SaveNeonThemeReceipt(string path){
  var files=NeonManagedFiles(path);
  if(files.Any(p=>!File.Exists(p)||!NoReparse(p)))return;
  var receipt=NeonReceiptPath(path);Directory.CreateDirectory(Path.GetDirectoryName(receipt)!);
  File.WriteAllText(receipt+".tmp",JsonSerializer.Serialize(files.ToDictionary(x=>x,x=>HashThemeFile(x),StringComparer.OrdinalIgnoreCase)));File.Move(receipt+".tmp",receipt,true);
 }
 private bool OwnedNeonTheme(string path){
  try{
   var hashes=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(NeonReceiptPath(path)));
   var files=NeonManagedFiles(path);
   return hashes!=null&&hashes.Count==files.Length&&files.All(p=>NoReparse(p)&&File.Exists(p)&&hashes.TryGetValue(p,out var hash)&&string.Equals(hash,HashThemeFile(p),StringComparison.OrdinalIgnoreCase));
  }catch{return false;}
 }
 private void ArchiveNeonTheme(string path){
  if(!OwnedNeonTheme(path))throw new IOException("Original theme is external or modified; no files were removed.");
  var backup=Path.Combine(HubBuildIdentity.SettingsRoot,"ThemeBackups","neon-ghost-removed-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(backup);var files=NeonManagedFiles(path);
  foreach(var file in files)File.Copy(file,Path.Combine(backup,Path.GetFileName(file)),false);
  if(!OwnedNeonTheme(path))throw new IOException("Theme changed during backup.");
  foreach(var file in files)File.Delete(file);
  File.Delete(NeonReceiptPath(path));
 }
 private Button MakeWallpaperSave(EvolutionTheme t,Window dialog){
  return ExtraAction(T2("Save wallpaper 4K","Salva wallpaper 4K","Guardar fondo 4K","Enregistrer le fond 4K","4K-Hintergrund speichern"),"M2,2 H18 V18 H2 Z M3,15 L8,9 L11,12 L14,8 L17,13 M5,6 H7",async (sender,_)=>{
    var picker=new Microsoft.Win32.SaveFileDialog{FileName=ThemeWallpaper(t),Filter="JPEG (*.jpg)|*.jpg",DefaultExt=".jpg",OverwritePrompt=true,AddExtension=true};
    if(picker.ShowDialog(dialog)!=true)return;
    var button=(Button)sender;button.IsEnabled=false;
    try{var remote=t.artwork is { } art?await GetThemeAssetAsync(art.wallpaper,false):null;using var memory=new MemoryStream();WriteThemeArtwork(t,memory,3840,2160,remote);File.WriteAllBytes(picker.FileName,memory.ToArray());}catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}finally{button.IsEnabled=true;}
   });
 }
 private void AppendEvolutionWallpaperGallery(StackPanel panel,Window dialog){
  var grid=new UniformGrid{Columns=2};panel.Children.Add(grid);
  if(evolutionFeed?.themes.Any(IsOriginalTheme)!=true){
  var original=new StackPanel();original.Children.Add(ExtraText("Neon Ghost",true));
  original.Children.Add(new Image{Source=ExtrasWallpaperPreview(),Height=110,Stretch=Stretch.Uniform,Margin=new Thickness(0,2,0,6)});
  original.Children.Add(ExtraAction(T2("Save wallpaper 4K","Salva wallpaper 4K","Guardar fondo 4K","Enregistrer le fond 4K","4K-Hintergrund speichern"),"M2,2 H18 V18 H2 Z M3,15 L8,9 L11,12 L14,8 L17,13 M5,6 H7",(_,_)=>{
   var picker=new Microsoft.Win32.SaveFileDialog{FileName=NeonWallpaperFile,Filter="JPEG (*.jpg)|*.jpg",DefaultExt=".jpg",OverwritePrompt=true,AddExtension=true};
   if(picker.ShowDialog(dialog)!=true)return;
   try{using var source=OpenApprovedWallpaper();using var output=File.Create(picker.FileName);source.CopyTo(output);}catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
  }));grid.Children.Add(ExtraCard(original));}
  foreach(var t in evolutionFeed?.themes??new List<EvolutionTheme>()){
   var card=new StackPanel();card.Children.Add(ExtraText(t.name,true));card.Children.Add(ThemeCardImage(t));
   card.Children.Add(MakeWallpaperSave(t,dialog));if(ReleaseNotesFor(t.id).Any())card.Children.Add(MakeReleaseNotesButton(t.id,dialog));grid.Children.Add(ExtraCard(card));
  }
 }
 private Action AppendEvolutionThemes(StackPanel panel,Window dialog,Func<string> currentPath,Button neonInstall,Button neonSave,TextBlock neonStatus){


  var grid=new UniformGrid{Columns=2};panel.Children.Add(grid);var refresh=new List<Action>();
  if(evolutionFeed?.themes.Any(IsOriginalTheme)!=true){
  var original=new StackPanel();original.Children.Add(ExtraText("Neon Ghost · Original",true));
  original.Children.Add(new Image{Source=ExtrasWallpaperPreview(),Height=110,Stretch=Stretch.Uniform,Margin=new Thickness(0,2,0,6)});
  var originalSwatches=new UniformGrid{Columns=7,Height=12,Margin=new Thickness(0,0,0,5)};
  foreach(var color in new[]{"#090C12","#191E28","#65548C","#719AB5","#F4F4F4","#9BA6B5","#364A60"})originalSwatches.Children.Add(new Border{Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),CornerRadius=new CornerRadius(3),Margin=new Thickness(1)});
  original.Children.Add(originalSwatches);original.Children.Add(neonStatus);
  var neonRemove=ExtraAction(T2("Remove","Rimuovi","Eliminar","Supprimer","Entfernen"),"M4,5 H16 M7,5 V2 H13 V5 M6,5 L7,18 H13 L14,5 M9,8 V15 M11,8 V15",(_,_)=>{
   var p=currentPath();if(!OwnedNeonTheme(p)||NeonDialog.Show(dialog,NeonThemeName+"\n"+p,dialog.Title,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   try{ArchiveNeonTheme(p);foreach(var action in refresh)action();}catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
  });
  var originalActions=new UniformGrid{Columns=2};neonInstall.Margin=new Thickness(0,0,3,4);neonRemove.Margin=new Thickness(3,0,0,4);originalActions.Children.Add(neonInstall);originalActions.Children.Add(neonRemove);
  original.Children.Add(originalActions);grid.Children.Add(ExtraCard(original));
  refresh.Add(()=>{
   var p=currentPath();bool present=File.Exists(Path.Combine(p,"DJ RUSSO Themes",NeonThemeFile));bool owned=OwnedNeonTheme(p);
   neonStatus.Text=present?T2("Installed","Installato","Instalado","Installé","Installiert"):T2("Not installed","Non installato","No instalado","Non installé","Nicht installiert");
   neonInstall.Content=present?T2("Update","Aggiorna","Actualizar","Mettre à jour","Aktualisieren"):T2("Install","Installa","Instalar","Installer","Installieren");neonRemove.IsEnabled=owned;
  });}
  foreach(var t in evolutionFeed?.themes??new List<EvolutionTheme>()){
   var card=new StackPanel();card.Children.Add(ExtraText(t.name+" · v"+t.version,true));
   card.Children.Add(ThemeCardImage(t));
   var swatches=new UniformGrid{Columns=7,Height=12,Margin=new Thickness(0,0,0,5)};
   foreach(var color in t.palette)swatches.Children.Add(new Border{Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),CornerRadius=new CornerRadius(3),Margin=new Thickness(1)});
   card.Children.Add(swatches);var status=ExtraText("");card.Children.Add(status);
   Button? remove=null;Button? install=null;bool busy=false;
   void Update(){
    string p=currentPath();var receipt=ReadThemeReceipt(t,p);bool owned=OwnedTheme(t,p);bool present=File.Exists(ThemeFile(t,p))||ThemeArtworkFiles(t).Any(n=>File.Exists(Path.Combine(Path.GetDirectoryName(ThemeFile(t,p))!,n)));
    bool legacy=owned&&receipt?.version=="0.0.0";
    bool newer=owned&&Version.TryParse(receipt?.version,out var local)&&Version.TryParse(t.version,out var remote)&&remote>local;
    status.Text=legacy?T2("Previous HUB theme · update available","Tema HUB precedente · aggiornamento disponibile","Tema HUB anterior · actualización disponible","Ancien thème HUB · mise à jour disponible","Älteres HUB-Theme · Update verfügbar"):
     owned?(newer?EvolutionUpdateLabel+" · v"+receipt!.version+" → v"+t.version:T2("Installed","Installato","Instalado","Installé","Installiert")+" · v"+receipt!.version):
     present?T2("Theme needs recovery","Tema da ripristinare","Tema por recuperar","Thème à restaurer","Theme wiederherstellen"):T2("Not installed","Non installato","No instalado","Non installé","Nicht installiert");
    status.Foreground=owned&&!newer?(Brush)FindResource("NeonGreenBrush"):(Brush)FindResource("FgBrush");
    if(install!=null){install.Content=newer?T2("Update","Aggiorna","Actualizar","Mettre à jour","Aktualisieren"):owned?T2("Reinstall","Reinstalla","Reinstalar","Réinstaller","Neu installieren"):present?T2("Repair","Ripara","Reparar","Réparer","Reparieren"):T2("Install","Installa","Instalar","Installer","Installieren");install.IsEnabled=!busy;}
    if(remove!=null)remove.IsEnabled=!busy&&present;
   }
   install=ExtraAction(T2("Install","Installa","Instalar","Installer","Installieren"),"M10,2 V13 M5,8 L10,13 L15,8 M3,13 V18 H17 V13",async (_,_)=>{
    if(busy)return;string p=currentPath();bool recover=!OwnedTheme(t,p)&&(File.Exists(ThemeFile(t,p))||ThemeArtworkFiles(t).Any(n=>File.Exists(Path.Combine(Path.GetDirectoryName(ThemeFile(t,p))!,n))));
    string files=string.Join("\n",new[]{ThemeFile(t,p)}.Concat(ThemeArtworkFiles(t).Select(n=>Path.Combine(Path.GetDirectoryName(ThemeFile(t,p))!,n))));
    if(NeonDialog.Show(dialog,t.name+"\n"+(recover?files:p)+"\n\n"+T2("Only these theme files will be backed up before replacement. Other themes are unchanged.","Solo questi file del tema saranno salvati prima della sostituzione. Gli altri temi restano invariati.","Solo se guardarán estos archivos antes de sustituirlos.","Seuls ces fichiers seront sauvegardés avant remplacement.","Nur diese Theme-Dateien werden vor dem Ersetzen gesichert."),t.name,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
    busy=true;Update();status.Text=T2("Preparing artwork…","Preparazione immagini…","Preparando imágenes…","Préparation des images…","Bilder werden vorbereitet…");
    try{var assets=await PrepareThemeArtworkAsync(t);if(!dialog.IsLoaded)return;InstallEvolutionTheme(t,p,assets.wallpaper,assets.preview,recover);}catch(Exception ex){if(dialog.IsLoaded)NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}finally{busy=false;Update();}
   });
   remove=ExtraAction(T2("Remove","Rimuovi","Eliminar","Supprimer","Entfernen"),"M4,5 H16 M7,5 V2 H13 V5 M6,5 L7,18 H13 L14,5 M9,8 V15 M11,8 V15",(_,_)=>{if(busy)return;string p=currentPath();string files=string.Join("\n",new[]{ThemeFile(t,p)}.Concat(ThemeArtworkFiles(t).Select(n=>Path.Combine(Path.GetDirectoryName(ThemeFile(t,p))!,n))));if(NeonDialog.Show(dialog,t.name+"\n"+files+"\n\n"+T2("Back up and remove only these theme files?","Salvare e rimuovere soltanto questi file del tema?","¿Guardar y eliminar solo estos archivos?","Sauvegarder et supprimer uniquement ces fichiers ?","Nur diese Theme-Dateien sichern und entfernen?"),t.name,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;try{RemoveEvolutionTheme(t,p,true);Update();}catch(Exception ex){NeonDialog.Show(dialog,ex.Message,t.name,MessageBoxButton.OK,MessageBoxImage.Warning);}});
   var actions=new UniformGrid{Columns=2};install.Margin=new Thickness(0,0,3,4);remove.Margin=new Thickness(3,0,0,4);actions.Children.Add(install);actions.Children.Add(remove);
   card.Children.Add(actions);if(ReleaseNotesFor(t.id).Any())card.Children.Add(MakeReleaseNotesButton(t.id,dialog));grid.Children.Add(ExtraCard(card));refresh.Add(Update);Update();
  }
  return ()=>{foreach(var action in refresh)action();};
 }
}
