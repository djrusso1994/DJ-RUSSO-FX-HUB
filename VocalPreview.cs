using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
namespace DJRussoFXHub;

internal static class VocalPreview{
 internal const string Version="0.1.42";
 internal const string Build="TEST 3.1 SCNET";
 internal const string Executable="DJRussoVocalRemoverX.exe";
 internal static string DefaultFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","FXHub","VocalRemoverX");
 internal static string LinkFile=>Path.Combine(HubBuildIdentity.SettingsRoot,"vocal-preview-path.txt");
 internal static string ManifestFile=>Path.Combine(AppContext.BaseDirectory,"vocal-preview.json");
 internal const string ProductId="vocal-remover-x";
 internal static string ManagedFolder=>ModularPackageService.CurrentFolder(HubBuildIdentity.SettingsRoot,ProductId);
 internal static string LocalPackageManifest=>Path.Combine(AppContext.BaseDirectory,"vocal-remover-x-test-manifest.json");
 // This identity is for the verified, owner-only SCNet review draft. It grants no online distribution permission.
 internal const string OwnerReviewManifestSha256="2a66adacd61ab5de768d0abb55affac182ead3ac99fc06328f7be15b9f568f7a";
 internal const int OwnerReviewManifestSize=4856;
 internal static string OwnerManifestCache=>Path.Combine(ModularPackageService.ProductRoot(HubBuildIdentity.SettingsRoot,ProductId),"cache","owner-review-manifest.json");
 internal static bool CanRepairOwner(string? folder)=>IsManagedFolder(folder)&&InstalledVersion(folder)==Version;
 internal static bool MatchOwnerReviewManifest(string path){
  try{if(new FileInfo(path).Length!=OwnerReviewManifestSize)return false;using var stream=File.OpenRead(path);return string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)),OwnerReviewManifestSha256,StringComparison.OrdinalIgnoreCase);}catch{return false;}
 }
 internal static bool IsManagedFolder(string? folder){
  try{return !string.IsNullOrWhiteSpace(folder)&&string.Equals(Path.GetFullPath(folder),Path.GetFullPath(ManagedFolder),StringComparison.OrdinalIgnoreCase)&&ModularPackageService.ReadReceipt(folder,ProductId)!=null;}catch{return false;}
 }
 internal static string InstalledVersion(string? folder)=>IsManagedFolder(folder)?ModularPackageService.ReadReceipt(folder!,ProductId)?.version??Version:Version;
 internal static readonly string[] Components={"engine/python.exe","engine/scnet-source/scnet/SCNet.py","model-cache/scnet-large/scnet-large.th","model-cache/scnet-large/config.yaml","model-cache/scnet-large/identity.json","midi-engine/READY.txt","export-tools/ffmpeg.exe","run_scnet.py","midi_ai.py","THIRD-PARTY-NOTICES.md"};
 internal static bool HasComponent(string folder,string relative)=>File.Exists(Path.Combine(folder,relative));
 internal static bool Detect(string? folder){
  try{if(string.IsNullOrWhiteSpace(folder))return false;
   var exe=Path.Combine(folder,Executable);if(!File.Exists(exe))return false;
   if(!IsManagedFolder(folder)&&!File.Exists(ManifestFile))return false;
   var expected=System.Version.Parse(InstalledVersion(folder));if(expected<System.Version.Parse(Version))return false;var v=FileVersionInfo.GetVersionInfo(exe);
   return v.FileMajorPart==expected.Major&&v.FileMinorPart==expected.Minor&&v.FileBuildPart==expected.Build&&Components.All(q=>HasComponent(folder,q));
  }catch{return false;}
 }
 internal static void Verify(string folder){
  if(!Detect(folder))throw new InvalidDataException("Expected a compatible application version and all local runtime components.");
  if(IsManagedFolder(folder)){ModularPackageService.VerifyExecutable(folder,ProductId,Executable);return;}
  using var doc=JsonDocument.Parse(File.ReadAllText(ManifestFile));
  var root=doc.RootElement;if(root.GetProperty("version").GetString()!=Version||root.GetProperty("build").GetString()!=Build)throw new InvalidDataException("Test manifest mismatch.");
  using var stream=File.OpenRead(Path.Combine(folder,Executable));
  if(stream.Length!=root.GetProperty("sizeBytes").GetInt64()||!Convert.ToHexString(SHA256.HashData(stream)).Equals(root.GetProperty("sha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Vocal Remover X executable SHA-256 mismatch.");
 }
 internal static void SaveLink(string? folder){Directory.CreateDirectory(HubBuildIdentity.SettingsRoot);File.WriteAllText(LinkFile,folder??"");}
}

public partial class MainWindow{
 private string? vocalPreviewFolder;
 private sealed record VocalUiSnapshot(string? Folder,bool Managed,string Version,bool ExecutableValid);
 private VocalUiSnapshot vocalUi=new(null,false,VocalPreview.Version,false);
 private bool vocalUiReady;
 private bool VocalUiManaged=>vocalUiReady&&string.Equals(vocalUi.Folder,vocalPreviewFolder,StringComparison.OrdinalIgnoreCase)&&vocalUi.Managed;
 private string VocalUiVersion=>VocalUiManaged?vocalUi.Version:VocalPreview.Version;
 private bool VocalUiOwnerRepair=>VocalUiManaged&&VocalUiVersion==VocalPreview.Version;
 private bool VocalPreviewDetected=>vocalUiReady&&string.Equals(vocalUi.Folder,vocalPreviewFolder,StringComparison.OrdinalIgnoreCase)&&vocalUi.ExecutableValid&&vocalPreviewFolder is { } folder&&File.Exists(Path.Combine(folder,VocalPreview.Executable))&&VocalPreview.Components.All(c=>VocalPreview.HasComponent(folder,c));
 private bool VocalPreviewIncomplete=>VocalUiManaged&&!VocalPreviewDetected;
 private async Task RefreshVocalUiStateAsync(){
  if(!HubBuildIdentity.IsTest)return;
  var folder=vocalPreviewFolder;
  var next=await Task.Run(()=>{
   using var trace=HubPerformanceTrace.Measure("vocal.status.background");
   try{
    if(string.IsNullOrWhiteSpace(folder))return new VocalUiSnapshot(folder,false,VocalPreview.Version,false);
    var managed=string.Equals(Path.GetFullPath(folder),Path.GetFullPath(VocalPreview.ManagedFolder),StringComparison.OrdinalIgnoreCase)?ModularPackageService.ReadReceipt(folder,VocalPreview.ProductId):null;
    string version=managed?.version??VocalPreview.Version;
    var exe=Path.Combine(folder,VocalPreview.Executable);
    bool valid=false;
    if((managed!=null||File.Exists(VocalPreview.ManifestFile))&&File.Exists(exe)&&System.Version.TryParse(version,out var expected)&&expected>=System.Version.Parse(VocalPreview.Version)){
     var info=FileVersionInfo.GetVersionInfo(exe);valid=info.FileMajorPart==expected.Major&&info.FileMinorPart==expected.Minor&&info.FileBuildPart==expected.Build;
    }
    return new VocalUiSnapshot(folder,managed!=null,version,valid);
   }catch{return new VocalUiSnapshot(folder,false,VocalPreview.Version,false);}
  });
  if(!string.Equals(folder,vocalPreviewFolder,StringComparison.OrdinalIgnoreCase))return;
  vocalUi=next;vocalUiReady=true;
 }
 private string VocalPreviewBadgeTip=>VocalPreviewDetected?T2("Detected · executable verified at launch","Rilevato · verifica eseguibile all’avvio","Detectado · verificación al iniciar","Détecté · vérification au lancement","Erkannt · Prüfung beim Start"):VocalPreviewIncomplete?T2("Incomplete installation — repair required","Installazione incompleta — riparazione necessaria","Instalación incompleta — reparación necesaria","Installation incomplète — réparation nécessaire","Unvollständige Installation — Reparatur erforderlich"):T2("Not installed","Non installato","No instalado","Non installé","Nicht installiert");
 private ModularPackageService.Release? VocalOnlineRelease(){
  var release=ModularReleaseFor(VocalPreview.ProductId);
  return release!=null&&release.executable==VocalPreview.Executable&&System.Version.TryParse(release.version,out var candidate)&&candidate>=System.Version.Parse(VocalPreview.Version)?release:null;
 }
 private void InitializeVocalPreview(){
  if(!HubBuildIdentity.IsTest)return;
  try{vocalPreviewFolder=File.Exists(Path.Combine(VocalPreview.ManagedFolder,".hub-package-receipt.json"))?VocalPreview.ManagedFolder:File.Exists(VocalPreview.LinkFile)?File.ReadAllText(VocalPreview.LinkFile).Trim():VocalPreview.DefaultFolder;}catch{vocalPreviewFolder=VocalPreview.DefaultFolder;}
 }
 private void UpdateVocalPreviewPanel(string name){
  bool found=VocalPreviewDetected,managed=VocalUiManaged;
  var release=VocalOnlineRelease();
  var installed=VocalUiVersion;
  var available=AvailableVocalVersion;
  bool ownerRepair=VocalUiOwnerRepair;
  bool update=managed&&VocalDownloadAvailable&&System.Version.TryParse(available,out var av)&&System.Version.TryParse(installed,out var iv)&&av>iv;
  bool older=managed&&System.Version.TryParse(available,out var previous)&&System.Version.TryParse(installed,out var current)&&previous<current;
  ProductPanelTitle.Text=name;ProductPanelVersion.Text=(found||managed)?"v"+installed+(update?" → v"+available:""):"v"+available;
  ProductPanelLogo.Source=catalogCards.FirstOrDefault(c=>c.Id==VocalPreview.ProductId)?.Logo??CardLogo(VocalPreview.ProductId,Asset("vocal-remover-x-banner"),true);
  ProductPanelLogo.Height=132;ProductPanelLogo.Width=double.NaN;ProductPanelLogo.Stretch=System.Windows.Media.Stretch.Uniform;ProductPanelLogo.Visibility=ProductPanelLogo.Source==null?Visibility.Collapsed:Visibility.Visible;
  ProductPanelDescription.Text=T2("Separate. Convert. Create.\n100% Free · 100% Local · SCNet-large · 2/4 stems · CPU/CUDA\nMIDI · Piano roll · Waveform","Separa. Converti. Crea.\n100% gratuito · 100% locale · SCNet-large · 2/4 stem · CPU/CUDA\nMIDI · Piano roll · Forma d’onda","Separa. Convierte. Crea.\n100% gratis · 100% local · SCNet-large · 2/4 pistas · CPU/CUDA\nMIDI · Piano roll · Forma de onda","Séparez. Convertissez. Créez.\n100% gratuit · 100% local\nSCNet-large · 2/4 pistes · CPU/CUDA\nMIDI · Piano roll · Forme d’onde","Trennen. Konvertieren. Erstellen.\n100% kostenlos · 100% lokal · SCNet-large · 2/4 Stems · CPU/CUDA\nMIDI · Piano Roll · Wellenform")+"\nWAV / MP3 / FLAC / MIDI";
  ProductGuideButton.Visibility=Visibility.Visible;ProductGuideButton.ToolTip=T2("User manual","Manuale utente","Manual de usuario","Manuel utilisateur","Benutzerhandbuch");
  PluginDownloadButton.Visibility=Visibility.Collapsed;PluginUpdatesButton.Visibility=Visibility.Visible;PluginUpdatesButton.IsEnabled=!OperationBusy;
  MeterPanelInstallButton.Visibility=Visibility.Visible;MeterPanelInstallButton.IsEnabled=vocalUiReady&&!OperationBusy&&!older&&(VocalDownloadAvailable||ownerRepair);
  MeterPanelInstallButton.Content=update?T2("UPDATE","AGGIORNA","ACTUALIZAR","METTRE À JOUR","AKTUALISIEREN"):managed?T2("REPAIR","RIPARA","REPARAR","RÉPARER","REPARIEREN"):T2("DOWNLOAD","SCARICA","DESCARGAR","TÉLÉCHARGER","HERUNTERLADEN");
  ApplyExtraActionIcon(MeterPanelInstallButton,"M10,2 V13 M5,8 L10,13 L15,8 M3,13 V18 H17 V13");
  MeterPanelLaunchButton.Visibility=Visibility.Visible;MeterPanelLaunchButton.IsEnabled=found&&!OperationBusy;
  MeterPanelLaunchButton.Content=T2("LAUNCH","AVVIA","INICIAR","LANCER","STARTEN");ApplyExtraActionIcon(MeterPanelLaunchButton,"M5,3 L17,10 L5,17 Z");
  MeterPanelRemoveButton.Visibility=(found||managed)?Visibility.Visible:Visibility.Collapsed;MeterPanelRemoveButton.IsEnabled=(found||managed)&&!OperationBusy;
  MeterPanelRemoveButton.Content=managed?T2("UNINSTALL","DISINSTALLA","DESINSTALAR","DÉSINSTALLER","DEINSTALLIEREN"):T2("UNLINK","SCOLLEGA","DESVINCULAR","DÉLIER","VERKNÜPFUNG LÖSEN");
  ApplyExtraActionIcon(MeterPanelRemoveButton,"M4,5 H16 M7,5 V2 H13 V5 M6,5 L7,18 H13 L14,5");
  MeterPanelState.Text=(!vocalUiReady?T2("Checking local installation…","Verifica installazione locale…","Verificando instalación local…","Vérification locale…","Lokale Installation prüfen…"):VocalPreviewBadgeTip)+(VocalDownloadAvailable?"\n"+T2("Automatic installation · official dependency sources","Installazione automatica · fonti originali dei componenti","Instalación automática · fuentes oficiales","Installation automatique · sources officielles","Automatische Installation · offizielle Quellen"):"\n"+T2("Online package unavailable","Pacchetto online non disponibile","Paquete en línea no disponible","Paquet en ligne indisponible","Online-Paket nicht verfügbar"));
  VocalComponents.Visibility=Visibility.Visible;
  VocalImportButton.Visibility=Visibility.Collapsed;
  VocalLinkButton.Visibility=File.Exists(VocalPreview.ManifestFile)&&!managed?Visibility.Visible:Visibility.Collapsed;
  VocalImportButton.Content=T2("IMPORT LOCAL PACKAGES","IMPORTA PACCHETTI LOCALI","IMPORTAR PAQUETES LOCALES","IMPORTER PAQUETS LOCAUX","LOKALE PAKETE IMPORTIEREN");VocalImportButton.IsEnabled=!OperationBusy;
  ApplyExtraActionIcon(VocalImportButton,"M3,5 H8 L10,7 H17 V17 H3 Z");
  VocalLinkButton.Content=T2("LINK INSTALLATION","COLLEGA INSTALLAZIONE","VINCULAR INSTALACIÓN","LIER INSTALLATION","INSTALLATION VERKNÜPFEN");VocalLinkButton.IsEnabled=!OperationBusy&&File.Exists(VocalPreview.ManifestFile)&&!managed;
  ApplyExtraActionIcon(VocalLinkButton,"M8,5 L11,2 Q16,0 18,5 Q19,8 15,11 L12,14 M8,6 L5,9 Q1,12 3,16 Q6,20 10,17 L13,14 M7,13 L13,7");
  var folder=vocalPreviewFolder??"";
  bool Present(params string[] files){try{return !string.IsNullOrWhiteSpace(folder)&&files.All(file=>VocalPreview.HasComponent(folder,file));}catch{return false;}}
  var components=new[]{
   (Present(VocalPreview.Executable,"run_scnet.py","midi_ai.py","THIRD-PARTY-NOTICES.md"),T2("Application","Applicazione","Aplicación","Application","Anwendung")),
   (Present("engine/python.exe","engine/scnet-source/scnet/SCNet.py"),T2("AI engine","Motore AI","Motor IA","Moteur IA","KI-Engine")),
   (Present("model-cache/scnet-large/scnet-large.th","model-cache/scnet-large/config.yaml","model-cache/scnet-large/identity.json"),T2("AI models","Modelli AI","Modelos IA","Modèles IA","KI-Modelle")),
   (Present("midi-engine/READY.txt"),T2("MIDI engine","Motore MIDI","Motor MIDI","Moteur MIDI","MIDI-Engine")),
   (Present("export-tools/ffmpeg.exe"),T2("Export tools","Strumenti di esportazione","Herramientas de exportación","Outils d’exportation","Exportwerkzeuge"))
  };
  VocalComponents.Header=T2("Components","Componenti","Componentes","Composants","Komponenten")+" · "+components.Count(c=>c.Item1)+"/5";
  VocalComponentsText.Text=string.Join("\n",components.Select(c=>(c.Item1?"✓ ":"— ")+c.Item2));
  VocalLocationText.Text=string.IsNullOrWhiteSpace(folder)?VocalPreview.DefaultFolder:folder;
  RefreshProductFolder();
  VocalGearButton.Visibility=(managed||found)?Visibility.Visible:Visibility.Collapsed;VocalGearButton.IsEnabled=!OperationBusy;VocalGearButton.ToolTip=T2("Product settings","Impostazioni prodotto","Ajustes del producto","Paramètres du produit","Produkteinstellungen");
  if(managed||found){MeterPanelRemoveButton.Visibility=Visibility.Collapsed;if(managed&&!update)MeterPanelInstallButton.Visibility=Visibility.Collapsed;ProductFolderButton.Visibility=Visibility.Collapsed;}
  UpdatePluginDownloadStop();
 }
 private void VocalImport_Click(object sender,RoutedEventArgs e)=>InstallVocalPackages(true);
 private void VocalLink_Click(object sender,RoutedEventArgs e)=>LinkVocalPreview();
 private static bool VocalProcessRunning(){
  var processes=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(VocalPreview.Executable));
  try{return processes.Length>0;}finally{foreach(var p in processes)p.Dispose();}
 }
 private async void InstallVocalPackages(bool local)
 {
  if(OperationBusy||!HubBuildIdentity.IsTest)return;
  if(!local&&HasVocalDelivery){RunVocalDelivery();return;}
  if(!WaitForPackageClosure(VocalProtectionTarget()))return;
  var release=local?null:VocalOnlineRelease();bool repair=!local&&release==null&&VocalUiOwnerRepair;
  if(repair)local=true;
  if(!local&&release==null)return;
  string? source=null;byte[]? pinned=null;
  try{
   if(local){
    if(!repair&&NeonDialog.Show(this,T2("Import the verified original local packages? The files must already be on this computer.","Importare i pacchetti locali originali verificati? I file devono essere già presenti su questo computer.","¿Importar los paquetes locales originales verificados?","Importer les paquets locaux originaux vérifiés ?","Geprüfte lokale Originalpakete importieren?"),"VOCAL REMOVER X",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
    string manifestPath=VocalPreview.OwnerManifestCache;
    if(!repair||!VocalPreview.MatchOwnerReviewManifest(manifestPath)){
     var picker=new OpenFileDialog{FileName="vocal-remover-x-test-manifest.json",Filter="Package manifest (*.json)|*.json",CheckFileExists=true,Multiselect=false,Title=T2("Choose the original package manifest — no download","Seleziona il manifest originale dei pacchetti — nessun download","Elige el manifiesto original — sin descarga","Choisissez le manifeste original — sans téléchargement","Original-Paketmanifest wählen — kein Download")};
     if(picker.ShowDialog(this)!=true)return;
     manifestPath=picker.FileName;
    }
    if(!VocalPreview.MatchOwnerReviewManifest(manifestPath))throw new InvalidDataException("Manifest does not match the owner review SCNet v0.1.42 candidate.");
    pinned=File.ReadAllBytes(manifestPath);
    if(pinned.Length!=VocalPreview.OwnerReviewManifestSize||!string.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pinned)),VocalPreview.OwnerReviewManifestSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Manifest changed while reading.");
    source=Path.GetDirectoryName(manifestPath)!;
    if(!repair&&VocalUiManaged&&System.Version.Parse(VocalUiVersion)>System.Version.Parse(VocalPreview.Version))throw new InvalidDataException("Local package is older than the installed version.");
   }else if(release==null)return;
  }catch(Exception ex){NeonDialog.Show(this,ProtectionError(ex),"VOCAL REMOVER X",MessageBoxButton.OK,MessageBoxImage.Warning);return;}
  StartOperationFocus(VocalUiManaged?(HasEvolutionUpdate(VocalPreview.ProductId)?"update":"repair"):"install",VocalPreview.ProductId);
  pluginDownloadInProgress=true;pluginDownloadCanStop=true;pluginDownloadUserStopped=false;
  using var cancellation=new System.Threading.CancellationTokenSource();pluginDownloadCancellation=cancellation;
  var transfer=new ModularPackageService.TransferControl();modularTransfer=transfer;modularTransferPhase=true;
  PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.Value=0;PluginDownloadProgress.IsIndeterminate=true;PluginDownloadProgress.Visibility=Visibility.Visible;
  InlineProgressStatus.Text=T2("Preparing packages…","Preparazione pacchetti…","Preparando paquetes…","Préparation des paquets…","Pakete vorbereiten…");UpdateSelectedProductPanel();
  int repairedFiles=-1;
  var progress=new Progress<ModularPackageService.ProgressInfo>(p=>{
   if(p.phase=="repair-result"){repairedFiles=p.filesDone;return;}
   if(!ReferenceEquals(pluginDownloadCancellation,cancellation)||pluginDownloadUserStopped||transfer.IsPaused)return;
   ObserveOperationPhase(p);
   bool downloading=p.phase=="download"||p.phase=="copy";if(downloading!=modularTransferPhase){modularTransferPhase=downloading;UpdatePluginDownloadStop();}
   if(p.phase=="commit"){pluginDownloadCanStop=false;UpdatePluginDownloadStop();}
   PluginDownloadProgress.IsIndeterminate=p.total<=0;PluginDownloadProgress.Value=Math.Clamp(p.bytes*100d/Math.Max(1,p.total),0,100);
   string phase=p.phase switch{
    "verify"=>T2("Verifying files","Verifica file","Verificando archivos","Vérification des fichiers","Dateien prüfen"),
    "inventory"=>T2("Reading inventory","Lettura inventario","Leyendo inventario","Lecture de l’inventaire","Inventar lesen"),
    "download"=>T2("Download","Download","Descarga","Téléchargement","Download"),
    "copy"=>T2("Import","Importazione","Importación","Importation","Import"),
    "extract"=>T2("Extract and verify","Estrazione e verifica","Extracción y verificación","Extraction et vérification","Entpacken und prüfen"),
    "reuse"=>T2("Reuse verified files","Riutilizzo file verificati","Reutilizar archivos verificados","Réutiliser les fichiers vérifiés","Geprüfte Dateien wiederverwenden"),
    _=>T2("Installing","Installazione","Instalación","Installation","Installation")};
   var detail=TransferDetail(p);
   InlineProgressStatus.Text=phase+" · "+LocalizedComponent(p.component)+(p.total>0?" · "+PluginDownloadProgress.Value.ToString("F0")+"%":"")+detail+VerificationDetails(p);
  });
  try{
   var cache=Path.Combine(ModularPackageService.ProductRoot(HubBuildIdentity.SettingsRoot,VocalPreview.ProductId),"cache");
   byte[] manifest=pinned??await Task.Run(()=>ModularPackageService.FetchManifestAsync(release!,cache,progress,cancellation.Token,transfer));
   var hub=typeof(MainWindow).Assembly.GetName().Version??new System.Version(0,9,0);
   string version=release?.version??VocalPreview.Version;
   var parsed=ModularPackageService.ParseManifest(manifest,VocalPreview.ProductId,version,hub);
   var size=parsed.totalDownloadBytes/1073741824d;
   var confirm=T2("Install verified modules in the managed folder? Unchanged verified components are reused. Existing external installations are not changed.","Installare i moduli verificati nella cartella gestita? I componenti invariati e verificati vengono riutilizzati. Le installazioni esterne non vengono modificate.","¿Instalar módulos verificados en la carpeta gestionada? Se reutilizan componentes verificados sin cambios. No se modifican instalaciones externas.","Installer les modules vérifiés dans le dossier géré ? Les modules inchangés sont réutilisés ; les installations externes sont préservées.","Geprüfte Module im verwalteten Ordner installieren? Unveränderte Module werden wiederverwendet; externe Installationen bleiben unverändert.");
   if(local)confirm=T2("Verify local components and restore damaged modules from the existing cache or original packages? No internet download. A local staging copy and backup require disk space.","Verificare i componenti locali e ripristinare quelli danneggiati dalla cache o dai pacchetti originali? Nessun download Internet. Servono spazio per la copia temporanea e il backup.","¿Verificar los componentes y reparar desde la caché o paquetes originales? Sin descarga de Internet. Se requiere espacio local.","Vérifier et réparer depuis le cache ou les paquets originaux ? Aucun téléchargement. Espace disque requis.","Komponenten prüfen und aus Cache oder Originalpaketen reparieren? Kein Internet-Download. Lokaler Speicherplatz erforderlich.");
   if(NeonDialog.Show(this,confirm+"\n\nv"+parsed.version+" · "+(local?"0 MB Internet":size.ToString("F2")+" GB (max)")+"\n"+VocalPreview.ManagedFolder,"VOCAL REMOVER X",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   modularTransferPhase=false;UpdatePluginDownloadStop();
   var folder=await Task.Run(()=>ModularPackageService.InstallAsync(manifest,VocalPreview.ProductId,version,VocalPreview.Executable,hub,HubBuildIdentity.SettingsRoot,release,source,progress,cancellation.Token,transfer));
   await Task.Run(()=>VocalPreview.Verify(folder));
   if(local&&pinned!=null){
    try{Directory.CreateDirectory(Path.GetDirectoryName(VocalPreview.OwnerManifestCache)!);File.WriteAllBytes(VocalPreview.OwnerManifestCache+".tmp",pinned);File.Move(VocalPreview.OwnerManifestCache+".tmp",VocalPreview.OwnerManifestCache,true);}
    catch(Exception ex){HubPerformanceTrace.Error("vocal.manifest.cache",ex);}
   }
   VocalPreview.SaveLink(folder);vocalPreviewFolder=folder;await RefreshVocalUiStateAsync();
   if(VocalPreviewDetected){var repairId="vocal-repair@"+VocalUiVersion;evolutionRead.Remove(repairId);evolutionReadDates.Remove(repairId);evolutionDismissed.Remove(repairId);SaveEvolutionRead();}
   PluginDownloadProgress.IsIndeterminate=false;PluginDownloadProgress.Value=100;
   InlineProgressStatus.Text="100%";pluginDownloadCanStop=false;UpdatePluginDownloadStop();await CompleteSharedOperationAsync();
   NeonToast.Show(this,repair&&repairedFiles==0?T2("No repair needed — all files verified","Nessuna riparazione necessaria — tutti i file verificati","No se necesita reparar — archivos verificados","Aucune réparation nécessaire — fichiers vérifiés","Keine Reparatur nötig — Dateien geprüft"):repair?T2("Repair verified","Riparazione verificata","Reparación verificada","Réparation vérifiée","Reparatur geprüft")+(repairedFiles>0?" · "+repairedFiles+" "+T2("files restored","file ripristinati","archivos restaurados","fichiers restaurés","Dateien wiederhergestellt"):""):T2("Installation verified","Installazione verificata","Instalación verificada","Installation vérifiée","Installation geprüft"),product:"VOCAL REMOVER X · v"+parsed.version,operation:repair?"repair":"install");
  }catch(OperationCanceledException){NeonToast.Show(this,T2("Operation canceled; previous installation preserved.","Operazione annullata; installazione precedente conservata.","Operación cancelada; instalación anterior conservada.","Opération annulée ; installation précédente conservée.","Abgebrochen; vorherige Installation bleibt erhalten."));}
  catch(Exception ex){HubPerformanceTrace.Error("vocal.modular.install",ex);SharedOperationError();NeonDialog.Show(this,ProtectionError(ex),"VOCAL REMOVER X",MessageBoxButton.OK,MessageBoxImage.Warning);}
  finally{pluginDownloadInProgress=false;pluginDownloadCanStop=false;pluginDownloadUserStopped=false;pluginDownloadCancellation=null;modularTransfer=null;modularTransferPhase=false;PluginDownloadProgress.IsIndeterminate=false;PluginDownloadProgress.Visibility=Visibility.Collapsed;UpdatePluginDownloadStop();Refresh();}
 }
 private async void RemoveVocalInstallation(){
  if(!VocalPreview.IsManagedFolder(vocalPreviewFolder)){UnlinkVocalPreview();return;}
  if(!WaitForPackageClosure(VocalProtectionTarget()))return;
  if(OperationBusy)return;
  if(NeonDialog.Show(this,T2("Uninstall Vocal and remove verified program files, downloads and backups? Modified or personal files are preserved.","Disinstallare Vocal ed eliminare i file verificati del programma, i download e i backup? I file modificati o personali saranno conservati.","¿Desinstalar Vocal y eliminar archivos verificados, descargas y copias? Se conservan archivos personales.","Désinstaller Vocal et supprimer les fichiers vérifiés, téléchargements et sauvegardes ? Les fichiers personnels sont conservés.","Vocal deinstallieren und geprüfte Dateien, Downloads und Sicherungen entfernen? Persönliche Dateien bleiben erhalten."),"VOCAL REMOVER X",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove",productVersion:VocalUiVersion)!=MessageBoxResult.Yes)return;
  StartOperationFocus("remove",VocalPreview.ProductId);using var removalCts=new System.Threading.CancellationTokenSource();pluginDownloadCancellation=removalCts;pluginDownloadUserStopped=false;
  pluginDownloadInProgress=true;pluginDownloadCanStop=true;PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.IsIndeterminate=true;PluginDownloadProgress.Visibility=Visibility.Visible;InlineProgressStatus.Text=T2("Removing verified files…","Rimozione file verificati…","Eliminando archivos…","Suppression des fichiers…","Dateien werden entfernt…");UpdateSelectedProductPanel();
  try{long bytes=await RemoveManagedWithProgressAsync(VocalPreview.ProductId,"standalone",removalCts);VocalPreview.SaveLink(null);vocalPreviewFolder=null;await RefreshVocalUiStateAsync();await CompleteSharedOperationAsync();NeonToast.Show(this,T2("Removed · ","Rimosso · ","Eliminado · ","Supprimé · ","Entfernt · ")+(bytes/1073741824d).ToString("F2")+" GB",product:"VOCAL REMOVER X",operation:"remove");}
  catch(OperationCanceledException){NeonToast.Show(this,T2("Removal canceled before file changes.","Rimozione annullata prima delle modifiche.","Eliminación cancelada antes de cambios.","Suppression annulée avant modification.","Entfernung vor Änderungen abgebrochen."));}
  catch(Exception ex){NeonDialog.Show(this,ProtectionError(ex),"VOCAL REMOVER X",MessageBoxButton.OK,MessageBoxImage.Warning);}
  finally{pluginDownloadInProgress=false;pluginDownloadCanStop=false;pluginDownloadUserStopped=false;pluginDownloadCancellation=null;PluginDownloadProgress.Visibility=Visibility.Collapsed;PluginDownloadProgress.IsIndeterminate=false;UpdatePluginDownloadStop();await RefreshVocalUiStateAsync();Refresh();}
 }
 private async void LinkVocalPreview(){
  var picker=new OpenFileDialog{FileName=VocalPreview.Executable,Filter="Vocal Remover X (DJRussoVocalRemoverX.exe)|DJRussoVocalRemoverX.exe",CheckFileExists=true,Multiselect=false,Title=T2("Select the existing Vocal Remover X EXE","Seleziona l’EXE di Vocal Remover X esistente","Selecciona el EXE existente","Sélectionnez l’EXE existant","Vorhandene Vocal Remover X-EXE wählen")};
  if(picker.ShowDialog(this)!=true)return;
  if(!Path.GetFileName(picker.FileName).Equals(VocalPreview.Executable,StringComparison.OrdinalIgnoreCase))return;
  var folder=Path.GetDirectoryName(picker.FileName)!;
  await WithVocalVerification(folder,()=>{VocalPreview.SaveLink(folder);vocalPreviewFolder=folder;});
 }
 private async void LaunchVocalPreview(){
  var folder=vocalPreviewFolder;if(string.IsNullOrWhiteSpace(folder))return;
  await WithVocalVerification(folder,()=>Process.Start(new ProcessStartInfo(Path.Combine(folder,VocalPreview.Executable)){WorkingDirectory=folder,UseShellExecute=true}));
 }
 private async Task WithVocalVerification(string folder,Action action){
  if(OperationBusy)return;pluginCheckBusy=true;PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.IsIndeterminate=true;PluginDownloadProgress.Visibility=Visibility.Visible;InlineProgressStatus.Text=T2("Verifying application…","Verifica applicazione…","Verificando aplicación…","Vérification…","Anwendung prüfen…");UpdateSelectedProductPanel();
  try{await Task.Run(()=>VocalPreview.Verify(folder));action();await RefreshVocalUiStateAsync();}
  catch(Exception ex){NeonDialog.Show(this,ProtectionError(ex),"VOCAL REMOVER X",MessageBoxButton.OK,MessageBoxImage.Warning);}
  finally{pluginCheckBusy=false;PluginDownloadProgress.IsIndeterminate=false;PluginDownloadProgress.Visibility=Visibility.Collapsed;Refresh();}
 }
 private async void UnlinkVocalPreview(){
  if(NeonDialog.Show(this,T2("Unlink only? No files will be deleted.","Scollegare soltanto? Nessun file verrà eliminato.","¿Desvincular sin borrar archivos?","Délier sans supprimer les fichiers ?","Nur Verknüpfung lösen? Keine Dateien werden gelöscht."),"VOCAL REMOVER X",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
  try{VocalPreview.SaveLink(null);vocalPreviewFolder=null;await RefreshVocalUiStateAsync();Refresh();}catch(Exception ex){NeonDialog.Show(this,ProtectionError(ex),"VOCAL REMOVER X");}
 }
 private void OpenVocalPreviewGuide()=>OpenProductManual(VocalPreview.ProductId,"VOCAL REMOVER X");
 private System.Windows.Controls.Primitives.Popup? evolutionPopup;
 private void RefreshEvolutionBell(){
  if(EvolutionBell==null||EvolutionBadge==null)return;
  EvolutionBell.Visibility=HubBuildIdentity.IsTest?Visibility.Visible:Visibility.Collapsed;
  var news=EvolutionNewsItems();var count=news.Count(n=>!EvolutionIsRead(n.id));
  AnimateNewNotifications(news);
  EvolutionBadge.Visibility=count==0?Visibility.Collapsed:Visibility.Visible;
  if(EvolutionBadge.Child is System.Windows.Controls.TextBlock text){text.Text=count>99?"99+":count.ToString();EvolutionBadge.Width=count>9?23:14;}
  EvolutionBell.ToolTip=count==0?T2("Notifications","Notifiche","Notificaciones","Notifications","Benachrichtigungen"):count+" · "+T2("New notifications — open the bell","Nuove notifiche — apri la campanella","Nuevas notificaciones — abre la campana","Nouvelles notifications — ouvrez la cloche","Neue Meldungen — Glocke öffnen");
 }
 private void EvolutionBell_Click(object sender,RoutedEventArgs e){
  CloseEvolutionHint();StopBellSwing();
  if(evolutionPopup?.IsOpen==true){evolutionPopup.IsOpen=false;return;}
  BuildEvolutionPopup();
 }
 private void BuildEvolutionPopup(){
  var root=new System.Windows.Controls.DockPanel{Width=Math.Min(420,GlassModal.AvailableWorkArea(this).Width-20),Margin=new Thickness(8)};
  var heading=ExtraText(T2("Notification center","Centro notifiche","Centro de notificaciones","Centre de notifications","Benachrichtigungen"),true);heading.Margin=new Thickness(4,2,4,8);
  var news=EvolutionNewsItems();
  var header=new System.Windows.Controls.DockPanel();
  var trash=ExtraAction("", "M4,5 H16 M7,5 V2 H13 V5 M6,5 L7,18 H13 L14,5 M9,8 V15 M11,8 V15",(_,_)=>{
    if(NeonDialog.Show(this,T2("Clear all notifications? Release history is preserved.","Cancellare tutte le notifiche? La cronologia resta invariata.","¿Borrar todas las notificaciones? Se conserva el historial.","Effacer toutes les notifications ? Historique conservé.","Alle Meldungen löschen? Verlauf bleibt erhalten."),"DJ RUSSO FX HUB",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
    DismissNews(EvolutionNewsItems());RefreshEvolutionBell();BuildEvolutionPopup();
  });
  // Icon-only control: no invisible label or horizontal text/icon gap.
  trash.Style=(Style)FindResource("WindowControlButton");
  trash.ContentTemplate=null;
  var trashInk=(System.Windows.Media.Brush)FindResource("SecondaryBrush");
  trash.Content=GlassModal.VectorGlyph("M3,5 H15 M6,5 V3 H12 V5 M5,5 L6,15 H12 L13,5 M8,8 V12 M10,8 V12",trashInk,17);
  trash.Width=34;trash.MinWidth=34;trash.Height=34;trash.MinHeight=34;trash.Padding=new Thickness(0);trash.Margin=new Thickness(8,0,2,6);
  trash.HorizontalContentAlignment=HorizontalAlignment.Center;trash.VerticalContentAlignment=VerticalAlignment.Center;trash.VerticalAlignment=VerticalAlignment.Center;
  trash.Background=GlassModal.ReadableSurface(this,true);trash.BorderBrush=(System.Windows.Media.Brush)FindResource("AccentBrush");trash.BorderThickness=new Thickness(1);
  trash.IsEnabled=news.Count>0;trash.Opacity=trash.IsEnabled?1:.45;
  heading.VerticalAlignment=VerticalAlignment.Center;
  trash.ToolTip=T2("Clear all","Cancella tutte","Borrar todas","Tout effacer","Alle löschen");
  System.Windows.Controls.DockPanel.SetDock(trash,System.Windows.Controls.Dock.Right);header.Children.Add(trash);header.Children.Add(heading);
  System.Windows.Controls.DockPanel.SetDock(header,System.Windows.Controls.Dock.Top);root.Children.Add(header);
  var mark=ExtraAction(T2("Mark all as read","Segna tutte come lette","Marcar como leídas","Tout marquer comme lu","Alles als gelesen markieren"),"M2,10 L6,14 L13,5 M10,13 L12,15 L19,6",(_,_)=>{foreach(var item in news)MarkEvolutionRead(item.id,false);SaveEvolutionRead();RefreshEvolutionBell();BuildEvolutionPopup();});
  mark.MinHeight=28;mark.Height=32;mark.FontSize=12;mark.Margin=new Thickness(0,6,0,0);mark.IsEnabled=EvolutionUnreadCount>0;
  System.Windows.Controls.DockPanel.SetDock(mark,System.Windows.Controls.Dock.Bottom);root.Children.Add(mark);
  var rows=new System.Windows.Controls.StackPanel();
  if(news.Count==0)rows.Children.Add(ExtraText(T2("No notifications","Nessuna notifica","Sin notificaciones","Aucune notification","Keine Meldungen")));
  var groups=new System.Collections.Generic.List<EvolutionNews[]>();
  foreach(var item in news.Where(x=>!x.id.StartsWith("theme-",StringComparison.Ordinal)))groups.Add(new[]{item});
  var themes=news.Where(x=>x.id.StartsWith("theme-",StringComparison.Ordinal)).ToArray();if(themes.Length>0)groups.Add(themes);
  foreach(var group in groups){
   var item=group[0];bool unread=group.Any(x=>!EvolutionIsRead(x.id));bool isTheme=item.id.StartsWith("theme-",StringComparison.Ordinal);
   var title=isTheme?group.Length+" "+T2("FL Studio themes","temi FL Studio","temas FL Studio","thèmes FL Studio","FL-Studio-Themes"):item.title[Index];
   var description=isTheme?item.text[Index].Split('\n')[0]+"\n"+string.Join(" · ",group.Select(x=>x.title[Index])):item.text[Index];
   string? notesScope=isTheme?"themes":item.action.StartsWith("product:",StringComparison.Ordinal)?item.action.Substring(8):(item.id.StartsWith("evolution-",StringComparison.Ordinal)||item.id.StartsWith("notes-hub-",StringComparison.Ordinal))?"hub":item.id=="vocal-license-review"?"vocal-remover-x":null;
   bool hasNotes=notesScope!=null&&ReleaseNotesFor(notesScope).Any();
   var row=new System.Windows.Controls.Grid();row.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition{Width=GridLength.Auto});row.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition{Width=GridLength.Auto});
   var icon=NeonDialog.CreateProductIcon(isTheme?"FL Studio":"@info",(System.Windows.Media.Brush)FindResource("PanelBrush"),(System.Windows.Media.Brush)FindResource("SecondaryBrush"));icon.Width=24;icon.Height=24;icon.Margin=new Thickness(0,0,6,0);row.Children.Add(icon);
   var labels=new System.Windows.Controls.StackPanel();
   var titleText=ExtraText((unread?"●  ":"")+title,true);titleText.FontSize=13;titleText.FontStyle=FontStyles.Normal;titleText.Margin=new Thickness(0,0,0,2);labels.Children.Add(titleText);
   var descriptionText=ExtraText(description);descriptionText.FontSize=12;descriptionText.FontStyle=FontStyles.Normal;descriptionText.FontWeight=FontWeights.Normal;descriptionText.TextWrapping=TextWrapping.Wrap;descriptionText.TextTrimming=TextTrimming.None;descriptionText.Margin=new Thickness(0);labels.Children.Add(descriptionText);
   System.Windows.Controls.Grid.SetColumn(labels,1);row.Children.Add(labels);
   var arrow=new System.Windows.Shapes.Path{Data=System.Windows.Media.Geometry.Parse("M5,3 L11,9 L5,15"),Stroke=(System.Windows.Media.Brush)FindResource("SecondaryBrush"),StrokeThickness=1.6,Width=9,Height=15,Stretch=System.Windows.Media.Stretch.Uniform,Margin=new Thickness(6,0,0,0),VerticalAlignment=VerticalAlignment.Center};
   System.Windows.Controls.Grid.SetColumn(arrow,2);row.Children.Add(arrow);
   var button=new System.Windows.Controls.Button{Content=row,Style=(Style)FindResource("NeonStableActionButton"),MinHeight=42,Height=double.NaN,MaxHeight=double.PositiveInfinity,Padding=new Thickness(7,5,7,5),Margin=new Thickness(0,0,0,4),HorizontalContentAlignment=HorizontalAlignment.Stretch,ToolTip=description};
   button.Click+=(_,_)=>{
    foreach(var x in group)MarkEvolutionRead(x.id,false);SaveEvolutionRead();RefreshEvolutionBell();evolutionPopup!.IsOpen=false;
    if(hasNotes&&!item.action.StartsWith("product:",StringComparison.Ordinal)&&!item.action.StartsWith("extra:",StringComparison.Ordinal)&&!item.action.StartsWith("remix:",StringComparison.Ordinal)){ShowReleaseNotes(notesScope);return;}
    if(OperationBusy){NeonDialog.Show(this,description,title,MessageBoxButton.OK,MessageBoxImage.Information);return;}
    if(item.action=="themes")OpenExtrasTarget(0,null);else if(item.action.StartsWith("remix:",StringComparison.Ordinal))OpenExtrasTarget(5,item.action.Substring(6));else if(item.action.StartsWith("extra:",StringComparison.Ordinal))OpenRemoteExtra(item.action.Substring(6));else if(item.action.StartsWith("product:",StringComparison.Ordinal))NavigateToCatalogProduct(item.action.Substring(8));else ShowDocumentation(null);
   };
   if(hasNotes&&!item.action.StartsWith("product:",StringComparison.Ordinal))button.ToolTip=NotesLabel+" · "+title;
   button.Background=GlassModal.ReadableSurface(this,true);button.Opacity=unread?1:.88;
   LiquidHover.SetEnabled(button,true);EnableExtrasMotion(button,button);rows.Children.Add(button);
  }
  var scroll=new System.Windows.Controls.ScrollViewer{MaxHeight=Math.Max(100,GlassModal.AvailableWorkArea(this).Height-180),VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Disabled,Content=rows};
  root.Children.Add(scroll);
  var frame=new System.Windows.Controls.Border{Background=GlassModal.ReadableSurface(this),BorderBrush=(System.Windows.Media.Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1.5),CornerRadius=new CornerRadius(10),Child=root};
  if(evolutionPopup?.IsOpen==true){evolutionPopup.Child=frame;return;}
  evolutionPopup=new System.Windows.Controls.Primitives.Popup{PlacementTarget=EvolutionBell,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,HorizontalOffset=40-root.Width,StaysOpen=true,AllowsTransparency=true,PopupAnimation=GraphicsProfile==0?System.Windows.Controls.Primitives.PopupAnimation.None:System.Windows.Controls.Primitives.PopupAnimation.Fade,Child=frame};
  // Do not let mouse capture dismiss the popup before the bell's Click can toggle it.
  var openedPopup=evolutionPopup;
  System.Windows.Input.MouseButtonEventHandler outsideClick=(_,args)=>{
   if(!EvolutionBell.IsMouseOver&&openedPopup.Child?.IsMouseOver!=true)openedPopup.IsOpen=false;
  };
  System.Windows.Input.KeyEventHandler escape=(_,args)=>{
   if(args.Key==System.Windows.Input.Key.Escape){openedPopup.IsOpen=false;args.Handled=true;}
  };
  EventHandler deactivate=(_,_)=>openedPopup.IsOpen=false;
  AddHandler(System.Windows.Input.Mouse.PreviewMouseDownEvent,outsideClick,true);
  AddHandler(System.Windows.Input.Keyboard.PreviewKeyDownEvent,escape,true);
  frame.PreviewKeyDown+=escape;
  Deactivated+=deactivate;
  openedPopup.Closed+=(_,_)=>{
   RemoveHandler(System.Windows.Input.Mouse.PreviewMouseDownEvent,outsideClick);
   RemoveHandler(System.Windows.Input.Keyboard.PreviewKeyDownEvent,escape);
   Deactivated-=deactivate;
  };
  evolutionPopup.Closed+=(_,_)=>{EvolutionBell.Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(32,40,67));EvolutionBell.BorderBrush=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(77,100,136));EvolutionBell.Effect=null;};
  EvolutionBell.Background=(System.Windows.Media.Brush)FindResource("CardFillBrush");EvolutionBell.BorderBrush=(System.Windows.Media.Brush)FindResource("NeonCyanBrush");
  if(GraphicsProfile!=0)EvolutionBell.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=System.Windows.Media.Color.FromRgb(90,230,255),BlurRadius=12,ShadowDepth=0,Opacity=.65};
  evolutionPopup.IsOpen=true;
 }
}
