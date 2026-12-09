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
 internal const string Version="0.1.41";
 internal const string Build="TEST 2.37";
 internal const string Executable="DJRussoVocalRemoverX.exe";
 internal static string DefaultFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","FXHub","VocalRemoverX");
 internal static string LinkFile=>Path.Combine(HubBuildIdentity.SettingsRoot,"vocal-preview-path.txt");
 internal static string ManifestFile=>Path.Combine(AppContext.BaseDirectory,"vocal-preview.json");
 internal static readonly string[] Components={"engine/python.exe","model-cache","midi-engine/READY.txt","export-tools/ffmpeg.exe","run_demucs.py","midi_ai.py"};
 internal static bool HasComponent(string folder,string relative)=>relative=="model-cache"?Directory.Exists(Path.Combine(folder,relative))&&Directory.EnumerateFiles(Path.Combine(folder,relative),"*.th",SearchOption.TopDirectoryOnly).Any()||relative=="model-cache"&&Directory.Exists(Path.Combine(folder,relative,"hub","checkpoints"))&&Directory.EnumerateFiles(Path.Combine(folder,relative,"hub","checkpoints"),"*.th",SearchOption.TopDirectoryOnly).Any():File.Exists(Path.Combine(folder,relative));
 internal static bool Detect(string? folder){
  try{if(string.IsNullOrWhiteSpace(folder)||!File.Exists(ManifestFile))return false;
   var exe=Path.Combine(folder,Executable);if(!File.Exists(exe))return false;
   var v=FileVersionInfo.GetVersionInfo(exe);return v.FileMajorPart==0&&v.FileMinorPart==1&&v.FileBuildPart==41&&Components.All(q=>HasComponent(folder,q));
  }catch{return false;}
 }
 internal static void Verify(string folder){
  if(!Detect(folder))throw new InvalidDataException("Expected TEST 2.37 / v0.1.41 and all local runtime components.");
  using var doc=JsonDocument.Parse(File.ReadAllText(ManifestFile));
  var root=doc.RootElement;if(root.GetProperty("version").GetString()!=Version||root.GetProperty("build").GetString()!=Build)throw new InvalidDataException("Test manifest mismatch.");
  using var stream=File.OpenRead(Path.Combine(folder,Executable));
  if(stream.Length!=root.GetProperty("sizeBytes").GetInt64()||!Convert.ToHexString(SHA256.HashData(stream)).Equals(root.GetProperty("sha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Vocal Remover X executable SHA-256 mismatch.");
 }
 internal static void SaveLink(string? folder){Directory.CreateDirectory(HubBuildIdentity.SettingsRoot);File.WriteAllText(LinkFile,folder??"");}
}

public partial class MainWindow{
 private string? vocalPreviewFolder;
 private bool VocalPreviewDetected=>VocalPreview.Detect(vocalPreviewFolder);
 private string VocalPreviewBadgeTip=>VocalPreviewDetected?T2("RC detected; application hash checked at launch","RC rilevata; hash applicazione verificato all’avvio","RC detectada; hash al iniciar","RC détectée ; hash au lancement","RC erkannt; Hash beim Start"):T2("Release candidate — link existing installation","Release Candidate — collega installazione esistente","Versión candidata — vincular instalación","Version candidate — lier l’installation","Release Candidate — Installation verknüpfen");
 private void InitializeVocalPreview(){
  if(!HubBuildIdentity.IsTest)return;
  try{vocalPreviewFolder=File.Exists(VocalPreview.LinkFile)?File.ReadAllText(VocalPreview.LinkFile).Trim():VocalPreview.DefaultFolder;}catch{vocalPreviewFolder=VocalPreview.DefaultFolder;}
 }
 private void UpdateVocalPreviewPanel(string name){
  bool found=VocalPreviewDetected;
  ProductPanelTitle.Text=name;ProductPanelVersion.Text="v"+VocalPreview.Version+" · "+VocalPreview.Build+" · RC";
  ProductPanelLogo.Source=Asset("vocal-remover-x-banner")??Asset("vocal-remover-x");
  ProductPanelLogo.Height=132;ProductPanelLogo.Width=double.NaN;ProductPanelLogo.Visibility=Visibility.Visible;
  ProductPanelDescription.Text="Separate. Convert. Create.\n100% Free · 100% Local\n\n"+T2("AI stem separation & MIDI extraction. 2/4 stems, CPU/NVIDIA CUDA, waveform, MIDI piano roll and quantization. WAV / MP3 / FLAC / MIDI.","Separazione stem AI e conversione MIDI. 2/4 stem, CPU/NVIDIA CUDA, waveform, piano roll e quantizzazione. WAV / MP3 / FLAC / MIDI.","Separación de pistas IA y extracción MIDI. 2/4 pistas, CPU/NVIDIA CUDA, forma de onda y cuantización.","Séparation IA et extraction MIDI. 2/4 pistes, CPU/NVIDIA CUDA, forme d’onde et quantification.","KI-Stem-Trennung und MIDI-Extraktion. 2/4 Stems, CPU/NVIDIA CUDA, Wellenform und Quantisierung.")+"\n\n"+T2("Test channel: reuse your existing complete RC; online package delivery is not enabled yet.","Canale test: riutilizza la RC completa già installata; download online non ancora attivo.","Canal de prueba: reutiliza la RC existente; descarga en línea pendiente.","Canal test : réutilisez la RC existante ; téléchargement en ligne en attente.","Testkanal: vorhandene RC wiederverwenden; Online-Download noch nicht aktiv.");
  ProductGuideButton.Visibility=Visibility.Visible;ProductGuideButton.ToolTip=T2("RC test guide","Guida test RC","Guía de prueba","Guide de test","RC-Testanleitung");
  PluginDownloadButton.Visibility=PluginUpdatesButton.Visibility=Visibility.Collapsed;
  MeterPanelInstallButton.Visibility=Visibility.Visible;MeterPanelInstallButton.IsEnabled=!OperationBusy&&File.Exists(VocalPreview.ManifestFile);
  MeterPanelInstallButton.Content=T2("LINK INSTALLATION","COLLEGA INSTALLAZIONE","VINCULAR INSTALACIÓN","LIER L’INSTALLATION","INSTALLATION VERKNÜPFEN");
  MeterPanelLaunchButton.Visibility=Visibility.Visible;MeterPanelLaunchButton.IsEnabled=found&&!OperationBusy;
  MeterPanelLaunchButton.Content=T2("LAUNCH","AVVIA","INICIAR","LANCER","STARTEN");
  MeterPanelRemoveButton.Visibility=Visibility.Visible;MeterPanelRemoveButton.IsEnabled=found&&!OperationBusy;
  MeterPanelRemoveButton.Content=T2("UNLINK","SCOLLEGA","DESVINCULAR","DÉLIER","VERKNÜPFUNG LÖSEN");
  MeterPanelState.Text=VocalPreviewBadgeTip;
  VocalComponents.Visibility=Visibility.Visible;VocalComponents.Header=T2("Components · local detection","Componenti · rilevamento locale","Componentes locales","Composants locaux","Lokale Komponenten");
  var folder=vocalPreviewFolder??"";
  string Check(string relative){try{return !string.IsNullOrWhiteSpace(folder)&&VocalPreview.HasComponent(folder,relative)?"✓":"—";}catch{return "—";}}
  VocalComponentsText.Text=(found?"✓":"—")+" APP · v"+VocalPreview.Version+"\n"+Check("engine/python.exe")+" AI Engine\n"+Check("model-cache")+" AI Models\n"+Check("midi-engine/READY.txt")+" MIDI Engine\n"+Check("export-tools/ffmpeg.exe")+" Export Tools";
  VocalLocationText.Text=string.IsNullOrWhiteSpace(folder)?VocalPreview.DefaultFolder:folder;
 }
 private async void LinkVocalPreview(){
  var picker=new OpenFileDialog{FileName=VocalPreview.Executable,Filter="Vocal Remover X (DJRussoVocalRemoverX.exe)|DJRussoVocalRemoverX.exe",CheckFileExists=true,Multiselect=false,Title=T2("Select the existing TEST 2.37 EXE","Seleziona l’EXE TEST 2.37 esistente","Selecciona el EXE existente","Sélectionnez l’EXE existant","Vorhandene TEST-EXE wählen")};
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
  try{await Task.Run(()=>VocalPreview.Verify(folder));action();}
  catch(Exception ex){NeonDialog.Show(this,ex.Message,"VOCAL REMOVER X",MessageBoxButton.OK,MessageBoxImage.Warning);}
  finally{pluginCheckBusy=false;PluginDownloadProgress.IsIndeterminate=false;PluginDownloadProgress.Visibility=Visibility.Collapsed;Refresh();}
 }
 private void UnlinkVocalPreview(){
  if(NeonDialog.Show(this,T2("Unlink only? No files will be deleted.","Scollegare soltanto? Nessun file verrà eliminato.","¿Desvincular sin borrar archivos?","Délier sans supprimer les fichiers ?","Nur Verknüpfung lösen? Keine Dateien werden gelöscht."),"VOCAL REMOVER X",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
  try{VocalPreview.SaveLink(null);vocalPreviewFolder=null;Refresh();}catch(Exception ex){NeonDialog.Show(this,ex.Message,"VOCAL REMOVER X");}
 }
 private void OpenVocalPreviewGuide(){
  NeonDialog.Show(this,T2("RC TEST 2.37: link the existing complete installation, then Launch. Import WAV/MP3/FLAC, choose 2 or 4 stems and CPU/Auto/CUDA, separate, preview or mix stems. Export WAV/MP3/FLAC/MIDI; MIDI estimates notes, tempo and key, drum extraction is heuristic. The full localized manual and online installer are still pending.","RC TEST 2.37: collega l’installazione completa già presente, poi Avvia. Importa WAV/MP3/FLAC, scegli 2/4 stem e CPU/Auto/CUDA, separa, ascolta o miscela gli stem. Esporta WAV/MP3/FLAC/MIDI; MIDI stima note, BPM e tonalità, batteria euristica. Manuale completo localizzato e installer online ancora da completare.","RC TEST 2.37: vincula la instalación existente e inicia. Importa WAV/MP3/FLAC, separa 2/4 pistas y exporta WAV/MP3/FLAC/MIDI. Manual completo e instalador pendientes.","RC TEST 2.37 : liez l’installation existante et lancez. Importez WAV/MP3/FLAC, séparez 2/4 pistes, exportez WAV/MP3/FLAC/MIDI. Manuel complet et installateur à venir.","RC TEST 2.37: vorhandene Installation verknüpfen und starten. WAV/MP3/FLAC importieren, 2/4 Stems trennen, WAV/MP3/FLAC/MIDI exportieren. Vollständiges Handbuch und Installer folgen."),"VOCAL REMOVER X");
 }
 private string EvolutionNewsRead=>Path.Combine(HubBuildIdentity.SettingsRoot,"news-evolution-test1.read");
 private void RefreshEvolutionBell(){
  if(EvolutionBell==null||EvolutionBadge==null)return;
  EvolutionBell.Visibility=HubBuildIdentity.IsTest?Visibility.Visible:Visibility.Collapsed;
  EvolutionBadge.Visibility=File.Exists(EvolutionNewsRead)?Visibility.Collapsed:Visibility.Visible;
  EvolutionBell.ToolTip=T2("Evolution Update news","Novità Evolution Update","Noticias Evolution Update","Actualités Evolution Update","Evolution Update Neuigkeiten");
 }
 private void EvolutionBell_Click(object sender,RoutedEventArgs e){
  NeonDialog.Show(this,"Evolution Update\nNew architecture. New possibilities.\n\n"+T2("TEST 1 — 30-product catalog and Vocal Remover X release candidate integration. Stable release remains Winter Update. Independent catalogs, modular downloads and deep uninstall are still in development.","TEST 1 — catalogo di 30 prodotti e integrazione Release Candidate Vocal Remover X. Winter Update resta stabile. Cataloghi indipendenti, download modulari e disinstallazione approfondita ancora in sviluppo.","TEST 1 — catálogo de 30 productos e integración RC de Vocal Remover X. Winter Update sigue estable. Descargas modulares pendientes.","TEST 1 — catalogue de 30 produits et intégration RC Vocal Remover X. Winter Update reste stable. Téléchargements modulaires à venir.","TEST 1 — Katalog mit 30 Produkten und Vocal Remover X RC. Winter Update bleibt stabil. Modulare Downloads folgen."),"DJ RUSSO FX HUB");
  try{Directory.CreateDirectory(HubBuildIdentity.SettingsRoot);File.WriteAllText(EvolutionNewsRead,"read");}catch{}RefreshEvolutionBell();
 }
}
