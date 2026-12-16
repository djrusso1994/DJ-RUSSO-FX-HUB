using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Input;
using Microsoft.Win32;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
namespace DJRussoFXHub;
public partial class MainWindow : Window
{
 internal int DialogLanguageIndex => Index;
 private void SetNavIcon(Button button,string label,string geometry){
  System.Windows.Automation.AutomationProperties.SetName(button,label);
  var grid=new Grid{VerticalAlignment=VerticalAlignment.Center};
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  var glyph=new System.Windows.Shapes.Path{Data=Geometry.Parse(geometry),Width=17,Height=17,Stretch=Stretch.Uniform,StrokeThickness=1.5,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
  glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"SecondaryBrush");
  var text=new TextBlock{Text=label,TextWrapping=TextWrapping.NoWrap,TextAlignment=TextAlignment.Center,FontFamily=button.FontFamily,FontSize=14,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
  text.SetResourceReference(TextBlock.ForegroundProperty,"FgBrush");
  grid.Children.Add(glyph);var fit=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=text};Grid.SetColumn(fit,1);grid.Children.Add(fit);
  button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Content=grid;
 }


 private record PluginInfo(string id,string name,string category,string status,string? kind=null,string? version=null,string? logo=null,string? detector=null);
 private sealed class PluginCard : System.ComponentModel.INotifyPropertyChanged { public string Id {get;set;}=""; private bool isSelected; public bool IsSelected {get=>isSelected;set{if(isSelected==value)return;isSelected=value;PropertyChanged?.Invoke(this,new System.ComponentModel.PropertyChangedEventArgs(nameof(IsSelected)));}} public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
 public string SizeLabel {get;private set;}="";
 public Visibility SizeVisibility=>string.IsNullOrEmpty(SizeLabel)?Visibility.Collapsed:Visibility.Visible;
 public void SetSize(string label){if(SizeLabel==label)return;SizeLabel=label;PropertyChanged?.Invoke(this,new System.ComponentModel.PropertyChangedEventArgs(nameof(SizeLabel)));PropertyChanged?.Invoke(this,new System.ComponentModel.PropertyChangedEventArgs(nameof(SizeVisibility)));}
 public string OperationState {get;private set;}="";
 public string OperationLabel {get;private set;}="";
 public double OperationValue {get;private set;}
 public bool OperationIndeterminate {get;private set;}
 public Visibility OperationVisibility=>OperationState is "active" or "remove" or "queued" or "done" or "warning"?Visibility.Visible:Visibility.Collapsed;
 public Visibility NormalFooterVisibility=>OperationVisibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
 public Visibility OperationBarVisibility=>OperationState is "active" or "remove"?Visibility.Visible:Visibility.Collapsed;
 public System.Windows.Media.Brush OperationBrush=>OperationState switch{"remove"=>System.Windows.Media.Brushes.LightPink,"queued" or "warning"=>System.Windows.Media.Brushes.Khaki,"done"=>System.Windows.Media.Brushes.LightGreen,_=>System.Windows.Media.Brushes.PaleTurquoise};
 public void SetOperation(string state,string label,double value,bool indeterminate){
  if(OperationState==state&&OperationLabel==label&&OperationValue==value&&OperationIndeterminate==indeterminate)return;
  OperationState=state;OperationLabel=label;OperationValue=value;OperationIndeterminate=indeterminate;
  foreach(var name in new[]{nameof(OperationState),nameof(OperationLabel),nameof(OperationValue),nameof(OperationIndeterminate),nameof(OperationVisibility),nameof(NormalFooterVisibility),nameof(OperationBarVisibility),nameof(OperationBrush)})PropertyChanged?.Invoke(this,new System.ComponentModel.PropertyChangedEventArgs(name));
 }
 public bool IsReady {get;set;} public string ActionLabel {get;set;}=""; public string RemoveLabel {get;set;}=""; public Visibility ActionVisibility => IsReady ? Visibility.Visible : Visibility.Collapsed; public string FallbackName {get;set;}=""; public int LogoHeight {get;set;}=78; public int LogoMaxWidth {get;set;}=150; public BitmapSource? Logo {get;set;} public string Category {get;set;}=""; public string Footer {get;set;}=""; public Visibility MeterVisibility {get;set;}=Visibility.Collapsed; public bool MeterReady {get;set;} public bool MeterInstallReady {get;set;} public string MeterImportLabel {get;set;}=""; public string MeterLaunchLabel {get;set;}=""; public string MeterRemoveLabel {get;set;}=""; public string BadgeSymbol {get;set;}="✕"; public Geometry BadgeGeometry=>Geometry.Parse(BadgeSymbol switch{"✓"=>"M2,8 L6,12 L14,3","…"=>"M3,8 L4,8 M8,8 L9,8 M13,8 L14,8","!"=>"M8,2 V10 M8,13 V14",_=>"M3,3 L13,13 M13,3 L3,13"}); public System.Windows.Media.Brush BadgeBrush {get;set;}=System.Windows.Media.Brushes.IndianRed; public string BadgeTip {get;set;}=""; public string SelectTip {get;set;}=""; }
 private record EffectPackage(string id,string detector,List<string> effectIds);
 private record EffectManifest(int schemaVersion,List<EffectPackage> packages);
 private EffectManifest manifest=new(1,new());
 private void LoadManifest(){try{var file=Path.Combine(AppContext.BaseDirectory,"effect-packages.json");var m=JsonSerializer.Deserialize<EffectManifest>(File.ReadAllText(file),new JsonSerializerOptions{PropertyNameCaseInsensitive=true});if(m?.schemaVersion==1 && m.packages!=null)manifest=m;else HubPerformanceTrace.Mark("manifest.invalid");}catch(Exception ex){HubPerformanceTrace.Error("manifest.load",ex);}}
 private string selectedProductId="meter-x"; private List<PluginInfo> plugins=new(); private string lang="en"; private string theme="neon"; private bool ready;
 private readonly Dictionary<string,string[]> translations=new() {
  ["guide"]=["GUIDE / README","GUIDA / LEGGIMI","GUÍA / LÉEME","GUIDE / LISEZ-MOI","HILFE / LIESMICH"],

  ["shellTitle"]=["FX SHELL • 3 EFFECTS","FX SHELL • 3 EFFETTI","FX SHELL • 3 EFECTOS","FX SHELL • 3 EFFETS","FX SHELL • 3 EFFEKTE"],
  ["shellHint"]=["One VST3 file provides Sidechain X, Reverse FX and Stutter FX • bundled build v3.0.3","Un solo VST3 contiene Sidechain X, Reverse FX e Stutter FX • build inclusa v3.0.3","Un VST3 incluye Sidechain X, Reverse FX y Stutter FX • compilación v3.0.3","Un VST3 contient Sidechain X, Reverse FX et Stutter FX • version v3.0.3","Eine VST3-Datei enthält Sidechain X, Reverse FX und Stutter FX • Build v3.0.3"],
  ["shellInstall"]=["INSTALL FX SHELL","INSTALLA FX SHELL","INSTALAR FX SHELL","INSTALLER FX SHELL","FX SHELL INSTALLIEREN"],
  ["shellRemove"]=["UNINSTALL FX SHELL","DISINSTALLA FX SHELL","DESINSTALAR FX SHELL","DÉSINSTALLER FX SHELL","FX SHELL DEINSTALLIEREN"],
  ["shellMissing"]=["NOT INSTALLED IN STANDARD VST3 FOLDER","NON INSTALLATA NELLA CARTELLA VST3 STANDARD","NO INSTALADA EN LA CARPETA VST3 ESTÁNDAR","NON INSTALLÉE DANS LE DOSSIER VST3 STANDARD","NICHT IM STANDARD-VST3-ORDNER INSTALLIERT"],
  ["shellManaged"]=["FILE INSTALLED BY HUB • verify in FL Studio","FILE INSTALLATO DALL'HUB • verifica in FL Studio","ARCHIVO INSTALADO POR HUB • comprobar en FL Studio","FICHIER INSTALLÉ PAR HUB • vérifier dans FL Studio","DATEI VOM HUB INSTALLIERT • in FL Studio prüfen"],
  ["shellExternal"]=["FILE ALREADY PRESENT • not managed by HUB","FILE GIÀ PRESENTE • non gestito dall'HUB","ARCHIVO YA PRESENTE • no gestionado por HUB","FICHIER DÉJÀ PRÉSENT • non géré par HUB","DATEI SCHON VORHANDEN • nicht vom HUB verwaltet"],
  ["shellOther"]=["DIFFERENT PLUGIN AT DESTINATION • left unchanged","PLUGIN DIVERSO NELLA DESTINAZIONE • non modificato","OTRO PLUGIN EN EL DESTINO • sin cambios","AUTRE PLUGIN À DESTINATION • inchangé","ANDERES PLUGIN AM ZIEL • unverändert"],
  ["shellModified"]=["INSTALLED FILE HAS CHANGED • uninstall disabled","FILE INSTALLATO MODIFICATO • disinstallazione disattivata","ARCHIVO INSTALADO MODIFICADO • desinstalación desactivada","FICHIER INSTALLÉ MODIFIÉ • désinstallation désactivée","INSTALLIERTE DATEI VERÄNDERT • Deinstallation deaktiviert"],
  ["shellInstallConfirm"]=["Install ONE FX SHELL VST3 for all three effects?\nClose FL Studio first. Windows will request administrator permission.","Installare UN solo VST3 FX SHELL per tutti e tre gli effetti?\nChiudi prima FL Studio. Windows chiederà l'autorizzazione amministratore.","¿Instalar UN VST3 FX SHELL para los tres efectos?\nCierra FL Studio. Windows pedirá permisos de administrador.","Installer UN seul VST3 FX SHELL pour les trois effets ?\nFermez FL Studio. Windows demandera l'autorisation administrateur.","EINE FX SHELL VST3-Datei für alle drei Effekte installieren?\nFL Studio schließen. Windows fordert Administratorrechte."],
  ["shellRemoveConfirm"]=["Remove the HUB-managed FX SHELL file? ALL THREE effects will disappear after rescan. Close FL Studio first.","Rimuovere FX SHELL installata dall'HUB? TUTTI E TRE gli effetti spariranno dopo la scansione. Chiudi prima FL Studio.","¿Eliminar FX SHELL instalada por HUB? Los TRES efectos desaparecerán tras escanear. Cierra FL Studio.","Supprimer FX SHELL géré par HUB ? Les TROIS effets disparaîtront après analyse. Fermez FL Studio.","FX SHELL vom HUB entfernen? ALLE DREI Effekte verschwinden nach neuem Scan. FL Studio schließen."],
  ["shellInstalled"]=["FX SHELL file installed successfully. Open FL Studio > Plugin Manager > Find installed plugins + Verify plugins. Test all three effects.","File FX SHELL installato. Apri FL Studio > Gestione plugin > Cerca plugin installati + Verifica plugin. Prova tutti e tre gli effetti.","Archivo FX SHELL instalado. Abre FL Studio > Administrador de plugins > Buscar y verificar plugins. Prueba los tres efectos.","Fichier FX SHELL installé. Ouvrez le gestionnaire de plugins de FL Studio, lancez une recherche et testez les trois effets.","FX SHELL installiert. In FL Studio Plugin-Manager neu scannen und alle drei Effekte testen."],
  ["shellRemoved"]=["FX SHELL file removed. Rescan plugins in FL Studio; all three effects should disappear.","File FX SHELL rimosso. Ripeti la scansione in FL Studio: i tre effetti dovrebbero scomparire.","FX SHELL eliminada. Vuelve a escanear en FL Studio: los tres efectos deberían desaparecer.","FX SHELL supprimée. Relancez le scan FL Studio : les trois effets devraient disparaître.","FX SHELL entfernt. FL Studio erneut scannen: die drei Effekte sollten verschwinden."],
  ["payloadBad"]=["Packaged FX SHELL binary missing or SHA-256/PE x64 verification failed.","Binario FX SHELL assente o verifica SHA-256/PE x64 non superata.","Binario FX SHELL ausente o fallo de verificación SHA-256/PE x64.","Binaire FX SHELL absent ou vérification SHA-256/PE x64 échouée.","FX SHELL-Binärdatei fehlt oder SHA-256/PE x64-Prüfung fehlgeschlagen."],
  ["shellConflict"]=["A VST3 with this name already exists. HUB will not overwrite it; back it up and inspect it manually.","Esiste già un VST3 con questo nome. L'HUB non lo sovrascrive: verifica e salva una copia manualmente.","Ya existe un VST3 con este nombre. HUB no lo sobrescribirá.","Un VST3 de ce nom existe déjà. HUB ne l'écrasera pas.","Eine VST3-Datei dieses Namens existiert bereits. HUB überschreibt sie nicht."],
  ["shellChanged"]=["File changed or not owned by this HUB. It was not deleted.","File modificato o non gestito da questo HUB. Non è stato eliminato.","Archivo modificado o no gestionado por HUB. No se eliminó.","Fichier modifié ou non géré par HUB. Aucune suppression.","Datei geändert oder nicht vom HUB verwaltet. Nicht gelöscht."],
  ["notManaged"]=["No unmodified HUB-managed FX SHELL installation found; no file removed.","Nessuna FX SHELL integra installata dall'HUB: nessun file eliminato.","No se encontró una FX SHELL gestionada e intacta; no se eliminó nada.","Pas de FX SHELL intacte gérée par HUB ; aucun fichier supprimé.","Keine unveränderte HUB-Installation gefunden; nichts entfernt."],
  ["permissionError"]=["Windows access denied. Close FL Studio and retry with administrator permission.","Accesso Windows negato. Chiudi FL Studio e riprova autorizzando l'amministratore.","Acceso denegado. Cierra FL Studio y acepta los permisos de administrador.","Accès refusé. Fermez FL Studio et autorisez l'administrateur.","Zugriff verweigert. FL Studio schließen und Administratorrechte gewähren."],
  ["ioError"]=["Windows file operation failed. Close FL Studio, check destination and retry.","Operazione file Windows non riuscita. Chiudi FL Studio, controlla la destinazione e riprova.","Error en operación de archivo. Cierra FL Studio y revisa la ruta.","Échec de l'opération sur le fichier. Fermez FL Studio et vérifiez le chemin.","Dateioperation fehlgeschlagen. FL Studio schließen, Ziel prüfen."],
  ["cancelled"]=["Windows administrator prompt canceled. No change made.","Richiesta amministratore annullata. Nessuna modifica effettuata.","Permiso de administrador cancelado. Sin cambios.","Autorisation administrateur annulée. Aucun changement.","Administratorabfrage abgebrochen. Keine Änderung."],
  ["unknownError"]=["Install/uninstall failed. The current installation was not intentionally changed.","Installazione/disinstallazione non riuscita. Nessuna modifica intenzionale ai file esistenti.","Instalación/desinstalación fallida. No se modificaron archivos existentes intencionalmente.","Installation/désinstallation échouée. Aucun fichier existant modifié volontairement.","Installation/Deinstallation fehlgeschlagen. Bestehende Dateien wurden nicht absichtlich geändert."],
  ["receiptFailed"]=["The file was installed but HUB could not save its ownership record. Uninstall from HUB is disabled until this is resolved.","Il file è installato ma l'HUB non ha potuto salvare la registrazione. Disinstallazione dall'HUB disattivata finché non viene risolto.","Archivo instalado pero no se pudo guardar el registro de propiedad.","Fichier installé mais impossible d'enregistrer sa gestion.","Datei installiert, aber HUB konnte den Besitznachweis nicht speichern."],

  ["searchProducts"]=["SEARCH PRODUCTS","CERCA PRODOTTI","BUSCAR PRODUCTOS","RECHERCHER DES PRODUITS","PRODUKTE SUCHEN"],
  ["filterProducts"]=["FILTER PRODUCTS","FILTRA PRODOTTI","FILTRAR PRODUCTOS","FILTRER LES PRODUITS","PRODUKTE FILTERN"],
  ["searchTip"]=["Search by product name or category","Cerca per nome o categoria","Buscar por nombre o categoría","Rechercher par nom ou catégorie","Nach Name oder Kategorie suchen"],
  ["filterTip"]=["Show products by availability","Mostra i prodotti per disponibilità","Mostrar productos por disponibilidad","Afficher les produits selon leur disponibilité","Produkte nach Verfügbarkeit anzeigen"],
  ["diagnostics"]=["DIAGNOSTICS","DIAGNOSTICA","DIAGNÓSTICO","DIAGNOSTIC","DIAGNOSE"],
  ["backup"]=["CREATE BACKUP","CREA BACKUP","CREAR COPIA DE SEGURIDAD","CRÉER UNE SAUVEGARDE","BACKUP ERSTELLEN"],
  ["products"]=["Products","Prodotti","Productos","Produits","Produkte"],
  ["installedShort"]=["Installed","Installati","Instalados","Installés","Installiert"],
  ["comingSoonShort"]=["Coming soon","In arrivo","Próximamente","Prochainement","Demnächst"],
  ["theme"]=["Theme","Tema","Tema","Thème","Design"],
  ["neon"]=["Cyberpunk Neon","Cyberpunk Neon","Cyberpunk Neón","Cyberpunk Néon","Cyberpunk Neon"],
  ["dark"]=["Dark Professional","Scuro professionale","Oscuro profesional","Sombre professionnel","Dunkel professionell"],
  ["light"]=["Light Modern","Chiaro moderno","Claro moderno","Clair moderne","Hell modern"],
  ["install"]=["INSTALL LOCAL","INSTALLA LOCALE","INSTALAR LOCAL","INSTALLER LOCAL","LOKAL INSTALLIEREN"],
  ["remove"]=["UNINSTALL","DISINSTALLA","DESINSTALAR","DÉSINSTALLER","DEINSTALLIEREN"],
  ["choose"]=["Choose a verified VST3 package for this effect. A combined FX SHELL package cannot be assigned to three separate plugin IDs.","Seleziona un pacchetto VST3 verificato per questo effetto. Una FX SHELL unica non equivale a tre plugin distinti.","Selecciona un VST3 verificado para este efecto. FX SHELL no equivale a tres plugins.","Choisissez un VST3 vérifié pour cet effet. FX SHELL n'est pas trois plugins distincts.","Wähle ein geprüftes VST3 für diesen Effekt. FX SHELL ist nicht drei separate Plugins."],
  ["confirm"]=["Install or replace the selected VST3? Close your DAW first.","Installare o sostituire il VST3 selezionato? Chiudi prima la DAW.","¿Instalar o reemplazar el VST3? Cierra la DAW.","Installer ou remplacer le VST3 ? Fermez la DAW.","VST3 installieren oder ersetzen? DAW zuerst schließen."],
  ["confirmremove"]=["Remove the managed plugin installation? Close your DAW first.","Rimuovere il plugin installato tramite HUB? Chiudi prima la DAW.","¿Eliminar el plugin gestionado? Cierra la DAW.","Supprimer le plugin géré ? Fermez la DAW.","Verwaltetes Plugin entfernen? DAW zuerst schließen."],
  ["noinstall"]=["No HUB-managed installation was found.","Nessuna installazione gestita dall'HUB trovata.","No hay instalación gestionada por HUB.","Aucune installation gérée par HUB.","Keine HUB-verwaltete Installation gefunden."],
  ["completed"]=["Operation completed. Restart your DAW to rescan plugins.","Operazione completata. Riavvia la DAW per rilevare i plugin.","Operación completada. Reinicia la DAW.","Opération terminée. Redémarrez la DAW.","Fertig. DAW für Plugin-Scan neu starten."],
  ["settings"]=["SETTINGS","IMPOSTAZIONI","AJUSTES","PARAMÈTRES","EINSTELLUNGEN"],
  ["settingshint"]=["Interface language","Lingua dell'interfaccia","Idioma de la interfaz","Langue de l’interface","Sprache der Oberfläche"],
  ["source"]=["Update source: official GitHub Releases","Fonte aggiornamenti: GitHub Releases ufficiali","Fuente de actualizaciones: versiones oficiales de GitHub","Source des mises à jour : versions officielles GitHub","Updatequelle: offizielle GitHub-Releases"],
  ["shellfound"]=["FX SHELL detected; individual effects not verified","FX SHELL rilevato; singoli effetti non verificati","FX SHELL detectado; efectos individuales sin verificar","FX SHELL détecté ; effets individuels non vérifiés","FX SHELL erkannt; einzelne Effekte nicht geprüft"],
  ["subtitle"]=["14 PLUGINS • ONE CREATIVE ECOSYSTEM","14 PLUGIN • UN UNICO ECOSISTEMA CREATIVO","14 PLUGINS • UN ECOSISTEMA CREATIVO","14 PLUGINS • UN ÉCOSYSTÈME CRÉATIF","14 PLUGINS • EIN KREATIVES ÖKOSYSTEM"],
  ["updates"]=["FX HUB UPDATES","AGGIORNAMENTI FX HUB","ACTUALIZACIONES FX HUB","MISES À JOUR FX HUB","FX HUB UPDATES"],
  ["folder"]=["OPEN VST3 FOLDER","APRI CARTELLA VST3","ABRIR CARPETA VST3","OUVRIR DOSSIER VST3","VST3-ORDNER ÖFFNEN"],
  ["scan"]=["DETECT INSTALLED VSTs","RILEVA VST INSTALLATI","DETECTAR VST INSTALADOS","DÉTECTER LES VST INSTALLÉS","INSTALLIERTE VST ERKENNEN"],
  ["language"]=["Language","Lingua","Idioma","Langue","Sprache"],
  ["ready"]=["Ready • Local FX SHELL install available; GitHub release check enabled.","Pronto • Installazione locale FX SHELL disponibile; controllo aggiornamenti GitHub attivo.","Listo • Instalación local de FX SHELL disponible; comprobación de versiones de GitHub activa.","Prêt • Installation locale de FX SHELL disponible ; vérification des versions GitHub active.","Bereit • Lokale FX SHELL-Installation verfügbar; GitHub-Versionsprüfung aktiv."],
  ["planned"]=["COMING SOON","IN ARRIVO","PRÓXIMAMENTE","PROCHAINEMENT","DEMNÄCHST"],
  ["available"]=["AVAILABLE","DISPONIBILE","DISPONIBLE","DISPONIBLE","VERFÜGBAR"],
  ["installed"]=["INSTALLED (FILE FOUND)","INSTALLATO (FILE TROVATO)","INSTALADO (ARCHIVO ENCONTRADO)","INSTALLÉ (FICHIER TROUVÉ)","INSTALLIERT (DATEI GEFUNDEN)"],
  ["notfound"]=["NOT DETECTED","NON RILEVATO","NO DETECTADO","NON DÉTECTÉ","NICHT GEFUNDEN"],
  ["unavailable"]=["Automatic updates are not configured. Verified release packages and a signed manifest are required.","Aggiornamenti automatici non configurati. Servono pacchetti verificati e un manifesto firmato.","Actualizaciones automáticas no configuradas. Se requieren paquetes verificados y un manifiesto firmado.","Mises à jour automatiques non configurées. Des paquets vérifiés et un manifeste signé sont requis.","Automatische Updates nicht eingerichtet. Verifizierte Pakete und ein signiertes Manifest sind erforderlich."],
  ["missingfolder"]=["VST3 folder not found: ","Cartella VST3 non trovata: ","Carpeta VST3 no encontrada: ","Dossier VST3 introuvable : ","VST3-Ordner nicht gefunden: "],
  ["dynamics"]=["Dynamics","Dinamica","Dinámica","Dynamique","Dynamik"],
  ["creative"]=["Creative FX","Effetti creativi","Efectos creativos","Effets créatifs","Kreative Effekte"],
  ["analysis"]=["Analysis","Analisi","Análisis","Analyse","Analyse"],
  ["mastering"]=["Mastering","Mastering","Masterización","Mastering","Mastering"],
  ["vocal"]=["Vocal","Voce","Voz","Voix","Gesang"],
  ["eq"]=["EQ","EQ","EQ","EQ","EQ"],
  ["spatial"]=["Spatial","Spaziale","Espacial","Spatial","Raumklang"],
  ["saturation"]=["Saturation","Saturazione","Saturación","Saturation","Sättigung"],
  ["ai"]=["AI Offline","IA offline","IA sin conexión","IA hors ligne","Offline-KI"],
  ["shellBlocked"]=["Installation/removal disabled: an existing different or unmanaged VST3 must be checked manually.","Installazione/rimozione disattivata: è presente un VST3 diverso o non gestito, da controllare manualmente.","Instalación/eliminación desactivada: hay un VST3 diferente o no gestionado.","Installation/suppression désactivée : un VST3 différent ou non géré est présent.","Installation/Entfernung deaktiviert: eine andere oder nicht verwaltete VST3-Datei ist vorhanden."],
  ["diagTitle"]=["Diagnostics","Diagnostica","Diagnóstico","Diagnostic","Diagnose"],
  ["diagVstFolder"]=["VST3 folder","Cartella VST3","Carpeta VST3","Dossier VST3","VST3-Ordner"],
  ["diagVstFound"]=["FOUND","TROVATA","ENCONTRADA","TROUVÉ","GEFUNDEN"],
  ["diagVstMissing"]=["NOT FOUND","NON TROVATA","NO ENCONTRADA","INTROUVABLE","NICHT GEFUNDEN"],
  ["diagMeterFound"]=["FOUND","PRESENTE","DETECTADO","DÉTECTÉ","GEFUNDEN"],
  ["diagMeterMissing"]=["NOT FOUND","MANCANTE","NO DETECTADO","INTROUVABLE","NICHT GEFUNDEN"],
  ["diagFlLocations"]=["Standard FL Studio paths","Percorsi standard FL Studio","Rutas estándar de FL Studio","Emplacements standard de FL Studio","FL Studio-Standardpfade"],
  ["diagFlFound"]=["FOUND","TROVATI","ENCONTRADAS","TROUVÉS","GEFUNDEN"],
  ["diagFlMissing"]=["NOT FOUND","NON TROVATI","NO ENCONTRADAS","INTROUVABLES","NICHT GEFUNDEN"],
  ["diagPackage"]=["Bundled FX SHELL","Pacchetto FX SHELL","Paquete FX SHELL","Paquet FX SHELL","FX SHELL-Paket"],
  ["diagPackageValid"]=["VALID","VALIDO","VÁLIDO","VALIDE","GÜLTIG"],
  ["diagPackageInvalid"]=["INVALID OR MISSING","NON VALIDO O MANCANTE","NO VÁLIDO O AUSENTE","INVALIDE OU MANQUANT","UNGÜLTIG ODER FEHLT"],
  ["diagShellMissing"]=["NOT INSTALLED","NON INSTALLATO","NO INSTALADO","NON INSTALLÉ","NICHT INSTALLIERT"],
  ["diagShellManaged"]=["INSTALLED BY HUB","INSTALLATO DALL'HUB","INSTALADO POR HUB","INSTALLÉ PAR LE HUB","VOM HUB INSTALLIERT"],
  ["diagShellExternal"]=["PRESENT (NOT MANAGED BY HUB)","PRESENTE (NON GESTITO DALL'HUB)","PRESENTE (NO GESTIONADO POR HUB)","PRÉSENT (NON GÉRÉ PAR LE HUB)","VORHANDEN (NICHT VOM HUB VERWALTET)"],
  ["diagShellConflict"]=["DIFFERENT VST3 FILE DETECTED","RILEVATO UN VST3 DIFFERENTE","SE DETECTÓ UN VST3 DIFERENTE","UN AUTRE FICHIER VST3 EST DÉTECTÉ","ANDERE VST3-DATEI GEFUNDEN"],
  ["diagShellModified"]=["HUB-INSTALLED FILE MODIFIED","FILE INSTALLATO DALL'HUB MODIFICATO","ARCHIVO DEL HUB MODIFICADO","FICHIER INSTALLÉ PAR LE HUB MODIFIÉ","VOM HUB INSTALLIERTE DATEI VERÄNDERT"],
  ["diagShellUnknown"]=["UNKNOWN STATUS","STATO SCONOSCIUTO","ESTADO DESCONOCIDO","ÉTAT INCONNU","STATUS UNBEKANNT"],
  ["diagReadOnly"]=["Read-only diagnostic. It cannot confirm that the plugins load correctly in FL Studio.","Diagnostica di sola lettura. Non può confermare il caricamento corretto dei plugin in FL Studio.","Diagnóstico de solo lectura. No confirma que los plugins se carguen correctamente en FL Studio.","Diagnostic en lecture seule. Il ne confirme pas le chargement correct des plugins dans FL Studio.","Diagnose ohne Änderungen. Das korrekte Laden der Plugins in FL Studio kann nicht bestätigt werden."],

 };
 private int Index => lang switch {"it"=>1,"es"=>2,"fr"=>3,"de"=>4,_=>0};
 private string T(string key)=>translations.TryGetValue(key,out var values)?values[Index]:key;
 private string ManagedPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","FXHub","managed.json");
 private string VstDir=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),"VST3");
 private string languageInstallId="";
 private string PrefPath=>Path.Combine(HubBuildIdentity.SettingsRoot,"settings.json");
 public MainWindow(){using var initTrace=HubPerformanceTrace.Measure("startup.constructor");searchDebounce.Tick+=ApplySearchDebounce;Closed+=(_,_)=>searchDebounce.Stop();HubPerformanceTrace.Mark("startup.xaml.begin");InitializeComponent();EvolutionBell.Click+=(_,_)=>ScheduleNotificationTypography();InitializeBusyGuard();InitializeEvolutionPolish();HubPerformanceTrace.Mark("startup.xaml.end");HubPerformanceTrace.Attach(this);InitializeSecurityActions();InitializeResizeRendering();HeaderLogo.Source=CardLogo("header-hub",Asset("hub"),true)??HeaderLogo.Source;LoadApprovedHeader();ConfigureMaximizedWorkArea();var assemblyVersion=typeof(MainWindow).Assembly.GetName().Version?.ToString(3)??"0.8.48";ApplyUpdateHeader(assemblyVersion);Title="DJ RUSSO FX HUB — v"+assemblyVersion+Test2BuildSuffix;try {var doc=JsonDocument.Parse(File.ReadAllText(PrefPath));lang=doc.RootElement.GetProperty("language").GetString()??"en";if(doc.RootElement.TryGetProperty("languageInstallId",out var installId)&&installId.ValueKind==JsonValueKind.String)languageInstallId=installId.GetString()??""; if(doc.RootElement.TryGetProperty("theme",out var th))theme=th.GetString()??"neon";if(doc.RootElement.TryGetProperty("startupMusic",out var sm)&&sm.ValueKind is JsonValueKind.True or JsonValueKind.False)startupMusic=sm.GetBoolean();}catch{} try{var installId=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"language-install-id.txt")).Trim();if(installId.Length>0&&installId!=languageInstallId){languageInstallId=installId;lang="en";SavePrefs();}}catch{} var index=lang switch {"it"=>1,"es"=>2,"fr"=>3,"de"=>4,_=>0};SettingsLanguageBox.SelectedIndex=index;SettingsThemeBox.SelectedIndex=theme=="dark"?1:theme=="light"?2:0;StartupMusicCheck.IsChecked=startupMusic;HubPerformanceTrace.Mark("startup.catalog.begin");LoadPlugins();LoadManifest();InitializeVocalPreview();InitializeEvolutionFeed();HubPerformanceTrace.Mark("startup.catalog.end");if(HubPerformanceTrace.Auto)theme="neon";ready=true;ApplyTheme();Refresh();InitChipPlayer();InitializeTest2();if(HubPerformanceTrace.Auto)welcomeWaveEnabled=true;InitializeTest3();ContentRendered+=StartPluginWelcomeWave;InitializeTest4();if(maximizeOnStartup)WindowState=WindowState.Maximized;InitializeVectorChrome();StateChanged+=(_,_)=>RefreshMaximizeGlyph();InitializeScanViewport();InitializeSpotifyHover();Loaded+=async (_,_)=>{if(!HubPerformanceTrace.Auto&&!HubBuildIdentity.IsTest)await CheckHubReleaseAsync(false);};if(HubPerformanceTrace.Auto)ContentRendered+=StartTraceAutoClose;}
 private void StartTraceAutoClose(object? sender,EventArgs e){ContentRendered-=StartTraceAutoClose;if(HubPerformanceTrace.UiScenario){RunUiPerformanceScenario();return;}var timer=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(10)};timer.Tick+=(_,_)=>{timer.Stop();if(!OperationBusy){HubPerformanceTrace.Mark("auto.close");allowExit=true;Close();}};Closed+=(_,_)=>timer.Stop();timer.Start();}
 // Temporarily favor speed while Windows is actively resizing/maximizing,
 // then restore high-quality antialiasing after layout has settled.
 // This cannot replace or override the native DWM maximize transition.
 private readonly System.Windows.Threading.DispatcherTimer resizeQualityTimer=new(){
  Interval=TimeSpan.FromMilliseconds(180)
 };
 private bool resizingFastMode=false;
 private void InitializeResizeRendering(){
  resizeQualityTimer.Tick+=(_,_)=>{
   resizeQualityTimer.Stop();
   resizingFastMode=false;
   RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.Fant);
   RenderOptions.SetBitmapScalingMode(ProductPanelLogo,BitmapScalingMode.Fant);
  };
  SizeChanged+=(_,_)=>{
   if(!IsLoaded)return;
   if(!resizingFastMode){
    resizingFastMode=true;
    RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.Fant);
    RenderOptions.SetBitmapScalingMode(ProductPanelLogo,BitmapScalingMode.Fant);
   }
   resizeQualityTimer.Stop();
   resizeQualityTimer.Start();
  };
  Closed+=(_,_)=>resizeQualityTimer.Stop();
 }
 private void Header_MouseLeftButtonDown(object sender,System.Windows.Input.MouseButtonEventArgs e){
   if(e.ChangedButton!=System.Windows.Input.MouseButton.Left)return;
   // Never drag from a control: window buttons retain their own click handling.
   if(e.OriginalSource is System.Windows.DependencyObject origin){
     for(var element=origin;element!=null;element=System.Windows.Media.VisualTreeHelper.GetParent(element)){
       if(element is Button || element is System.Windows.Controls.Primitives.ButtonBase)return;
       if(ReferenceEquals(element,sender))break;
     }
   }
   if(e.ClickCount==2){ToggleWindowMaximized();e.Handled=true;return;}
   try{DragMove();}catch(System.InvalidOperationException){}
 }
 // Keep a borderless maximized window inside the current monitor's working area
 // (taskbar excluded), including on multi-monitor and mixed-DPI systems.
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 private struct NativePoint { public int X,Y; }
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 private struct NativeRect { public int Left,Top,Right,Bottom; }
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 private struct NativeMinMaxInfo {
   public NativePoint Reserved,MaxSize,MaxPosition,MinTrackSize,MaxTrackSize;
 }
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential,CharSet=System.Runtime.InteropServices.CharSet.Auto)]
 private struct NativeMonitorInfo {
   public int Size;
   public NativeRect Monitor,Work;
   public uint Flags;
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 private static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Auto)]
 [return:System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
 private static extern bool GetMonitorInfo(IntPtr monitor,ref NativeMonitorInfo info);
 private void ConfigureMaximizedWorkArea(){
   SourceInitialized+=(_,_)=>{
     if(System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle) is { } source)
       source.AddHook(MaximizeWorkAreaHook);
   };
 }
 private IntPtr MaximizeWorkAreaHook(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled){
   const int WM_GETMINMAXINFO=0x0024;
   if(message!=WM_GETMINMAXINFO)return IntPtr.Zero;
   var monitor=MonitorFromWindow(hwnd,2);
   if(monitor==IntPtr.Zero)return IntPtr.Zero;
   var info=new NativeMonitorInfo{Size=System.Runtime.InteropServices.Marshal.SizeOf<NativeMonitorInfo>()};
   if(!GetMonitorInfo(monitor,ref info))return IntPtr.Zero;
   var limits=System.Runtime.InteropServices.Marshal.PtrToStructure<NativeMinMaxInfo>(lParam);
   limits.MaxPosition.X=Math.Abs(info.Work.Left-info.Monitor.Left);
   limits.MaxPosition.Y=Math.Abs(info.Work.Top-info.Monitor.Top);
   limits.MaxSize.X=info.Work.Right-info.Work.Left;
   limits.MaxSize.Y=info.Work.Bottom-info.Work.Top;
   System.Runtime.InteropServices.Marshal.StructureToPtr(limits,lParam,false);
   handled=true;
   return IntPtr.Zero;
 }
 private void ToggleWindowMaximized(){
   WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
   RefreshMaximizeGlyph();
 }
 private void MinimizeWindow_Click(object sender,RoutedEventArgs e){if(minimizeToTray)HideInTray();else WindowState=WindowState.Minimized;}
 private void MaximizeWindow_Click(object sender,RoutedEventArgs e)=>ToggleWindowMaximized();
 private void CloseWindow_Click(object sender,RoutedEventArgs e)=>Close();
 private void Social_Click(object sender,RoutedEventArgs e){if(sender is Button b && b.Tag is string url){try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);NeonDialog.Show(ex.Message,"DJ RUSSO FX HUB");}}}
 private void LoadPlugins(){try {var path=Path.Combine(AppContext.BaseDirectory,"plugins.json");plugins=JsonSerializer.Deserialize<List<PluginInfo>>(File.ReadAllText(path),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??new();}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);StatusText.Text=ex.Message;}}
 // Frozen, shared WPF bitmaps avoid repeated decoding and per-card allocations.
 private static readonly Dictionary<string,BitmapImage?> assetCache=new(StringComparer.OrdinalIgnoreCase);
 private static BitmapImage? Asset(string name){
   lock(assetCache){
     if(assetCache.TryGetValue(name,out var cached))return cached;
     try{
       var bitmap=new BitmapImage();
       bitmap.BeginInit();
       bitmap.UriSource=new Uri("pack://application:,,,/Assets/"+name+".png");
       bitmap.CacheOption=BitmapCacheOption.OnLoad;
       bitmap.DecodePixelWidth=720;
       bitmap.EndInit();
       bitmap.Freeze();
       return assetCache[name]=bitmap;
     }catch{return assetCache[name]=null;}
   }
 }
 // Normalize the *visible* bounds of the original transparent PNGs on coming-soon cards.
 // Preserves each artist logo and keeps the bundled source assets unchanged.
 private static readonly Dictionary<string,BitmapSource?> cardLogoCache=new(StringComparer.OrdinalIgnoreCase);
 private static BitmapSource? CardLogo(string id,BitmapImage? source,bool planned){
   if(source==null || !planned)return source;
   lock(cardLogoCache){
     if(cardLogoCache.TryGetValue(id,out var cached))return cached;
     BitmapSource chosen=source;
     try{
       BitmapSource argb=source.Format==PixelFormats.Bgra32
         ? source : new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
       int w=argb.PixelWidth,h=argb.PixelHeight;
       if(w>0 && h>0 && (long)w*h<5000000){
         var stride=checked(w*4);
         var pixels=new byte[checked(stride*h)];
         argb.CopyPixels(pixels,stride,0);
         int left=w,right=-1,top=h,bottom=-1;
         // Alpha threshold avoids antialiasing/glow specks from inflating the crop.
         for(int y=0;y<h;y++)
           for(int x=0;x<w;x++)
             if(pixels[y*stride+x*4+3]>=30){
               if(x<left)left=x;if(x>right)right=x;
               if(y<top)top=y;if(y>bottom)bottom=y;
             }
         if(right>=left && bottom>=top){
           int cw=right-left+1,ch=bottom-top+1;
           int pad=Math.Max(id=="header-hub"?2:6,(int)(Math.Max(cw,ch)*(id=="header-hub"?0.015:0.045)));
           int x0=Math.Max(0,left-pad),y0=Math.Max(0,top-pad);
           int x1=Math.Min(w,right+pad+1),y1=Math.Min(h,bottom+pad+1);
           // Ignore near-full-frame PNGs; do not accidentally cut full-bleed artwork.
           if(x1-x0<w*0.94 || y1-y0<h*0.94){
             var cropped=new CroppedBitmap(source,new Int32Rect(x0,y0,x1-x0,y1-y0));
             cropped.Freeze();
             chosen=cropped;
           }
         }
       }
     }catch{chosen=source;} // Malformed/opaque assets fall back to the unmodified source.
     return cardLogoCache[id]=chosen;
   }
 }
 // Debounce search so filesystem checks, SHA-256 validation and WPF cards are not rebuilt for each keystroke.
 private readonly System.Windows.Threading.DispatcherTimer searchDebounce=new(){Interval=TimeSpan.FromMilliseconds(250)};
 private List<PluginCard> catalogCards=new();
 private void ApplyCatalogFilter(){
  using var trace=HubPerformanceTrace.Measure("catalog.filter");
  var term=ProductSearch?.Text?.Trim()??"";
  var filter=ProductFilter?.SelectedIndex??0;
  var visible=catalogCards.Where(card=>(term.Length==0 || plugins.Any(p=>p.id==card.Id && (p.name.Contains(term,StringComparison.OrdinalIgnoreCase)||p.category.Contains(term,StringComparison.OrdinalIgnoreCase)))) && (filter==0 || (filter==1 && card.BadgeSymbol=="✓") || (filter==2 && card.BadgeSymbol=="✕") || (filter==3 && card.BadgeSymbol=="…"))).ToList();
  foreach(var card in visible)card.IsSelected=card.Id==selectedProductId;
  if(!PluginList.Items.Cast<PluginCard>().SequenceEqual(visible))PluginList.ItemsSource=visible;
 }
 private void ApplySearchDebounce(object? sender,EventArgs e){searchDebounce.Stop();if(ready){ApplyCatalogFilter();AnimateProductResults();}}

 private readonly System.Collections.Generic.Dictionary<string,(long Length,long Stamp,bool Good)> payloadUiCache=new(StringComparer.OrdinalIgnoreCase);
 // Cache only the availability hint in the UI. Actual installation and elevated
 // worker continue to validate the payload and target with their original checks.
 private readonly HashSet<string> payloadUiPending=new(StringComparer.OrdinalIgnoreCase);
 private readonly System.Threading.SemaphoreSlim payloadUiGate=new(1,1);
 private bool payloadUiRefreshQueued;
 private async System.Threading.Tasks.Task VerifyUiPayloadAsync(string file,long length,long stamp,Func<bool> verify){
  bool good=false;
  await payloadUiGate.WaitAsync().ConfigureAwait(false);
  try{
   good=await System.Threading.Tasks.Task.Run(()=>{using var trace=HubPerformanceTrace.Measure("payload.ui.verify.worker");return verify();}).ConfigureAwait(false);
  }catch(Exception ex){HubPerformanceTrace.Error("payload.ui.verify",ex);}
  finally{payloadUiGate.Release();}
  if(Dispatcher.HasShutdownStarted)return;
  await Dispatcher.InvokeAsync(()=>{
   payloadUiPending.Remove(file);
   payloadUiCache[file]=(length,stamp,good);
   if(payloadUiRefreshQueued||payloadUiPending.Count!=0)return;
   payloadUiRefreshQueued=true;
   Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
    payloadUiRefreshQueued=false;if(!ready||Dispatcher.HasShutdownStarted)return;
    UpdateBulkInstallAvailability();UpdateSelectedProductPanel();
   }));
  },System.Windows.Threading.DispatcherPriority.Background);
 }
 private bool UiPayload(string file,Func<bool> verify){
  try{
   var info=new FileInfo(file);if(!info.Exists)return false;
   long length=info.Length,stamp=info.LastWriteTimeUtc.Ticks;
   if(payloadUiCache.TryGetValue(file,out var cached)&&cached.Length==length&&cached.Stamp==stamp)return cached.Good;
   if(payloadUiPending.Add(file))_=VerifyUiPayloadAsync(file,length,stamp,verify);
   return false;
  }catch{return false;}
 }
 private void UpdateBulkInstallAvailability(){
     if(HubBuildIdentity.IsTest){UpdateEvolutionBulkAvailability();return;}
     var shellState=ShellInstaller.GetState();
     ShellInstallButton.IsEnabled=(shellState==ShellInstaller.State.Missing && UiPayload(ShellInstaller.PayloadPath,ShellInstaller.HasExpectedPayload)) || (ReverbInstaller.GetState()==ReverbInstaller.State.Missing && UiPayload(ReverbInstaller.PayloadPath,ReverbInstaller.HasExpectedPayload)) || (DelayInstaller.GetState()==DelayInstaller.State.Missing && UiPayload(DelayInstaller.PayloadPath,DelayInstaller.HasExpectedPayload)) || (CompressorInstaller.GetState()==CompressorInstaller.State.Missing && UiPayload(CompressorInstaller.PayloadPath,CompressorInstaller.HasExpectedPayload)) || (EqInstaller.GetState()==EqInstaller.State.Missing && UiPayload(EqInstaller.PayloadPath,EqInstaller.HasExpectedPayload)) || (DriveInstaller.GetState()==DriveInstaller.State.Missing && UiPayload(DriveInstaller.PayloadPath,DriveInstaller.HasExpectedPayload)) || (StereoInstaller.GetState()==StereoInstaller.State.Missing && UiPayload(StereoInstaller.PayloadPath,StereoInstaller.HasExpectedPayload)) || (AutoMasterInstaller.GetState()==AutoMasterInstaller.State.Missing && UiPayload(AutoMasterInstaller.PayloadPath,AutoMasterInstaller.HasExpectedPayload)) || (TransientInstaller.GetState()==TransientInstaller.State.Missing && UiPayload(TransientInstaller.PayloadPath,TransientInstaller.HasExpectedPayload)) || (PitchInstaller.GetState()==PitchInstaller.State.Missing && UiPayload(PitchInstaller.PayloadPath,PitchInstaller.HasExpectedPayload)) || (!File.Exists(MeterExePath) && File.Exists(BundledMeterPath));
 }
 private void Refresh(bool refreshLabels=true)
 {
  using var trace=HubPerformanceTrace.Measure("catalog.refresh");
     if(refreshLabels){
     RefreshEvolutionBell();SetNavIcon(PerformanceAnalyzerButton,T2("PERFORMANCE ANALYZER","ANALISI PRESTAZIONI","ANÁLISIS DE RENDIMIENTO","ANALYSE DES PERFORMANCES","LEISTUNGSANALYSE"),"M2,15 H5 L8,6 L12,17 L15,9 H18 M2,2 V18 H19");PerformanceAnalyzerButton.ToolTip=T2("Record issues and export a ZIP report","Registra problemi ed esporta un report ZIP","Registra problemas y exporta un informe ZIP","Enregistrer les problèmes et exporter un rapport ZIP","Probleme aufzeichnen und ZIP-Bericht exportieren");
     SetNavIcon(SettingsButton,T("settings"),"M9,1 H15 L15.6,4.2 L17.5,5.3 L20.6,4.3 L23.6,9.5 L21.2,11.7 V12.3 L23.6,14.5 L20.6,19.7 L17.5,18.7 L15.6,19.8 L15,23 H9 L8.4,19.8 L6.5,18.7 L3.4,19.7 L0.4,14.5 L2.8,12.3 V11.7 L0.4,9.5 L3.4,4.3 L6.5,5.3 L8.4,4.2 Z M12,8 A4,4 0 1 1 12,16 A4,4 0 1 1 12,8 Z"); SetNavIcon(GuideButton,T("guide"),"M2,3 H7 Q10,3 10,6 Q10,3 13,3 H18 V16 H13 Q10,16 10,18 Q10,16 7,16 H2 Z M10,6 V18");
     RefreshTrayPreferences();RefreshTest4Labels();ThemeHint.Text=T2("Theme","Tema grafico","Tema gráfico","Thème graphique","Design");SettingsHint.Text=T2("Language","Lingua","Idioma","Langue","Sprache");StartupMusicCheck.Content=T2("Play startup music · Wave Pt. II","Riproduci musica all’avvio · Wave Pt. II","Reproducir música al iniciar · Wave Pt. II","Musique au démarrage · Wave Pt. II","Startmusik abspielen · Wave Pt. II");
     SearchCaption.Text=T("searchProducts");FilterCaption.Text=T("filterProducts");
     ProductSearch.ToolTip=T("searchTip");ProductFilter.ToolTip=T("filterTip");
     Language=System.Windows.Markup.XmlLanguage.GetLanguage(lang switch {"it"=>"it-IT","es"=>"es-ES","fr"=>"fr-FR","de"=>"de-DE",_=>"en-US"});
     var searchMenu=new ContextMenu();
     void SearchAction(string[] labels,System.Windows.Input.RoutedUICommand command){searchMenu.Items.Add(new MenuItem{Header=labels[Index],Command=command,CommandTarget=ProductSearch});}
     SearchAction(new[]{"Undo","Annulla","Deshacer","Annuler","Rückgängig"},System.Windows.Input.ApplicationCommands.Undo);
     SearchAction(new[]{"Redo","Ripristina","Rehacer","Rétablir","Wiederholen"},System.Windows.Input.ApplicationCommands.Redo);
     searchMenu.Items.Add(new Separator());
     SearchAction(new[]{"Cut","Taglia","Cortar","Couper","Ausschneiden"},System.Windows.Input.ApplicationCommands.Cut);
     SearchAction(new[]{"Copy","Copia","Copiar","Copier","Kopieren"},System.Windows.Input.ApplicationCommands.Copy);
     SearchAction(new[]{"Paste","Incolla","Pegar","Coller","Einfügen"},System.Windows.Input.ApplicationCommands.Paste);
     SearchAction(new[]{"Delete","Elimina","Eliminar","Supprimer","Löschen"},System.Windows.Input.ApplicationCommands.Delete);
     SearchAction(new[]{"Select all","Seleziona tutto","Seleccionar todo","Tout sélectionner","Alles auswählen"},System.Windows.Input.ApplicationCommands.SelectAll);
     StyleNeonContextMenu(searchMenu);
     ProductSearch.ContextMenu=searchMenu;
     MinimizeWindowButton.ToolTip=new[]{"Minimize","Riduci a icona","Minimizar","Réduire","Minimieren"}[Index];
     MaximizeWindowButton.ToolTip=new[]{"Maximize / Restore","Ingrandisci / Ripristina","Maximizar / Restaurar","Agrandir / Restaurer","Maximieren / Wiederherstellen"}[Index];
     CloseWindowButton.ToolTip=new[]{"Close","Chiudi","Cerrar","Fermer","Schließen"}[Index];
     CloseScanButton.ToolTip=CloseWindowButton.ToolTip;
     CloseSettingsButton.ToolTip=CloseWindowButton.ToolTip;
     SettingsPanelHeading.Text=T("settings");
     ChipPlayButton.ToolTip=new[]{"Play / Pause","Riproduci / Pausa","Reproducir / Pausa","Lecture / Pause","Wiedergabe / Pause"}[Index];
     ChipNextButton.ToolTip=new[]{"Next track","Traccia successiva","Siguiente pista","Piste suivante","Nächster Titel"}[Index];
     ChipVolumeSlider.ToolTip=T2("Music volume","Volume musica","Volumen de música","Volume de la musique","Musiklautstärke");
     ChipMuteButton.ToolTip=new[]{"Mute","Silenzia","Silenciar","Muet","Stummschalten"}[Index];
     // Keep filter captions synchronized with the selected UI language.
     string[][] filterLabels = {
         new[] { "All products", "Installed", "Available", "Coming soon" },
         new[] { "Tutti i prodotti", "Installati", "Disponibili", "In arrivo" },
         new[] { "Todos los productos", "Instalados", "Disponibles", "Próximamente" },
         new[] { "Tous les produits", "Installés", "Disponibles", "Prochainement" },
         new[] { "Alle Produkte", "Installiert", "Verfügbar", "Demnächst" }
     };
     for (int i = 0; i < 4; i++)
         if (ProductFilter.Items[i] is ComboBoxItem filterItem)
             filterItem.Content = filterLabels[Index][i];

     GitHubProjectButton.ToolTip=new[]{"Open the official GitHub repository","Apri il repository ufficiale GitHub","Abrir el repositorio oficial en GitHub","Ouvrir le dépôt GitHub officiel","Offizielles GitHub-Repository öffnen"}[Index];
     SecurityHeading.Text=T2("Security and integrity","Sicurezza e integrità","Seguridad e integridad","Sécurité et intégrité","Sicherheit und Integrität");
     SecurityExplanation.Text=T2("Select a local installer or plugin to look up its hash on VirusTotal. No files are uploaded automatically; a hash is not a malware verdict.","Seleziona un installer o plugin locale per cercare il suo hash su VirusTotal. Nessun caricamento automatico; l’hash non è un verdetto antivirus.","Selecciona un instalador o plugin local para buscar su hash en VirusTotal. No se suben archivos automáticamente.","Choisissez un installateur ou plugin local pour rechercher son empreinte sur VirusTotal. Aucun envoi automatique.","Lokalen Installer oder Plugin wählen und Hash auf VirusTotal suchen. Kein automatischer Upload.");
     VirusTotalReportButton.Content=T2("Check local file","Verifica file locale","Comprobar archivo","Vérifier un fichier","Lokale Datei prüfen");
     VirusTotalUploadButton.Content=T2("Open report","Apri rapporto","Abrir informe","Ouvrir le rapport","Bericht öffnen");
      VirusTotalManualButton.Content=T2("Manual upload","Caricamento manuale","Subida manual","Envoi manuel","Manuell hochladen");
      VirusTotalHubButton.Content=T2("Check HUB","Verifica HUB","Comprobar HUB","Vérifier HUB","HUB prüfen");
     CopyInstallerHashButton.Content=new[]{"Copy SHA-256","Copia SHA-256","Copiar SHA-256","Copier SHA-256","SHA-256 kopieren"}[Index];
     SourceText.Text=HubBuildIdentity.IsTest?T2("Update services · Official GitHub","Servizi di aggiornamento · GitHub ufficiale","Servicios de actualización · GitHub oficial","Services de mise à jour · GitHub officiel","Update-Dienste · Offizielles GitHub"):T("source");Subtitle.Text=T("subtitle");ApplyExtrasLabels();
     SetNavIcon(UpdatesButton,T("updates"),"M17,8 A7,7 0 0 0 4,6 M17,3 V8 H12 M3,12 A7,7 0 0 0 16,14 M3,17 V12 H8"); SetNavIcon(DiagnosticsButton,T("diagnostics"),"M1,10 H5 L8,3 L12,17 L15,10 H19");SetNavIcon(BackupButton,T("backup"),"M3,2 H14 L17,5 V18 H3 Z M6,2 V8 H14 V2 M6,18 V12 H14 V18");SetNavIcon(OpenBackupFolderButton,new[]{"OPEN BACKUPS","APRI BACKUP","ABRIR COPIAS","OUVRIR SAUVEGARDES","BACKUPS ÖFFNEN"}[Index],"M2,5 H7 L9,7 H18 V9 M2,5 V17 H16 L19,9 H5 L2,17");OpenBackupFolderButton.ToolTip=new[]{"Open the most recent backup folder","Apri la cartella dell'ultimo backup","Abrir la carpeta de la última copia","Ouvrir le dossier de la dernière sauvegarde","Letzten Backup-Ordner öffnen"}[Index];SetNavIcon(FolderButton,T("folder"),"M2,4 H7 L9,7 H18 V17 H2 Z M2,7 H9");SetNavIcon(ScanButton,T("scan"),"M8,2 A6,6 0 1 1 7.99,2 Z M12,12 L18,18");
     PluginUpdatesButton.Content=new[]{"PLUGIN UPDATES","AGGIORNAMENTI PLUGIN","ACTUALIZAR PLUGINS","MAJ PLUGINS","PLUGIN-UPDATES"}[Index];
      PluginUpdatesButton.ToolTip=new[]{"Check for plugin updates","Controlla aggiornamenti plugin","Buscar actualizaciones de plugins","Vérifier les mises à jour des plugins","Plugin-Updates prüfen"}[Index];
      ShellSectionTitle.Text=BulkTitleLabels[Index];ShellSectionHint.Text=CollectionFooter();
     ShellInstallButton.Content=BulkInstallLabels[Index]; ShellRemoveButton.Content=BulkRemoveLabels[Index];
     ApplyExtraActionIcon(ShellInstallButton,"M10,2 V13 M5,8 L10,13 L15,8 M3,13 V18 H17 V13");ApplyExtraActionIcon(ShellRemoveButton,"M4,5 H16 M7,5 V2 H13 V5 M6,5 L7,18 H13 L14,5");
     StatusText.Text=HubBuildIdentity.IsTest?LiveCatalogStatus():T("ready");
     ((ComboBoxItem)SettingsThemeBox.Items[0]).Content=T("neon");((ComboBoxItem)SettingsThemeBox.Items[1]).Content=T("dark");((ComboBoxItem)SettingsThemeBox.Items[2]).Content=T("light");
     }
     var shellState=ShellInstaller.GetState();
     var shellStatusKey=shellState switch {
         ShellInstaller.State.Managed=>"shellManaged",
         ShellInstaller.State.ExternalSameBinary=>"shellExternal",
         ShellInstaller.State.Conflict=>"shellOther",
         ShellInstaller.State.ModifiedManaged=>"shellModified",
         _=>"shellMissing"};
     if(!HubBuildIdentity.IsTest)ShellSectionStatus.Text=T(shellStatusKey);
     // A conflicting VST3 must never be overwritten or removed automatically.
     // Explain disabled actions in the selected language.
     ShellInstallButton.ToolTip=BulkHintLabels[Index];
     ShellRemoveButton.ToolTip=BulkHintLabels[Index];
     UpdateBulkInstallAvailability();
     if(!HubBuildIdentity.IsTest)ShellRemoveButton.IsEnabled=(shellState==ShellInstaller.State.Managed || ReverbInstaller.GetState()==ReverbInstaller.State.Managed || DelayInstaller.GetState()==DelayInstaller.State.Managed || CompressorInstaller.GetState()==CompressorInstaller.State.Managed || EqInstaller.GetState()==EqInstaller.State.Managed || DriveInstaller.GetState()==DriveInstaller.State.Managed || StereoInstaller.GetState()==StereoInstaller.State.Managed || AutoMasterInstaller.GetState()==AutoMasterInstaller.State.Managed || TransientInstaller.GetState()==TransientInstaller.State.Managed || PitchInstaller.GetState()==PitchInstaller.State.Managed || File.Exists(MeterExePath));
     // Selected-product controls are updated after the card list is rebuilt.
     bool shellVerified=shellState is ShellInstaller.State.Managed or ShellInstaller.State.ExternalSameBinary;
     var verifiedIds=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
     if(shellVerified)
       foreach(var pkg in manifest.packages)
         if(pkg.id=="fx-shell" && pkg.detector=="bundled-shell-sha256")
           foreach(var id in pkg.effectIds)verifiedIds.Add(id);
     var cards=new List<PluginCard>();
     foreach(var fx in plugins)
     {
         bool planned=fx.status=="Planned" && fx.id!="meter-x";
         var logo=fx.logo!=null?Asset(fx.logo):fx.id switch {"sidechain-x"=>Asset("sidechain"),"reverse-fx"=>Asset(theme=="light"?"reverse_light":"reverse"),"stutter-fx"=>Asset("stutter"),"meter-x"=>Asset("meter-x"),"reverb-x"=>Asset("logo-reverb-x"),"delay-x"=>Asset("logo-delay-x"),"compressor-x"=>Asset("logo-compressor-x"),"eq-x"=>Asset("eq-x"),_=>Asset(fx.id)};
         var category=fx.category switch {"Dynamics"=>"dynamics","Creative FX"=>"creative","Analysis"=>"analysis","Mastering"=>"mastering","Vocal"=>"vocal","EQ"=>"eq","Spatial"=>"spatial","Saturation"=>"saturation","AI Offline"=>"ai",_=>"creative"};
         bool installed=fx.id=="vocal-remover-x" ? VocalPreviewDetected : fx.id=="meter-x" ? File.Exists(MeterExePath) : fx.id=="reverb-x" ? ReverbInstaller.GetState() is ReverbInstaller.State.Managed or ReverbInstaller.State.ExternalSameBinary : fx.id=="delay-x" ? DelayInstaller.GetState() is DelayInstaller.State.Managed or DelayInstaller.State.ExternalSameBinary : fx.id=="compressor-x" ? CompressorInstaller.GetState() is CompressorInstaller.State.Managed or CompressorInstaller.State.ExternalSameBinary :fx.id=="eq-x" ? EqInstaller.GetState() is EqInstaller.State.Managed or EqInstaller.State.ExternalSameBinary :fx.id=="drive-x" ? DriveInstaller.GetState() is DriveInstaller.State.Managed or DriveInstaller.State.ExternalSameBinary :fx.id=="stereo-x" ? StereoInstaller.GetState() is StereoInstaller.State.Managed or StereoInstaller.State.ExternalSameBinary :fx.id=="auto-master-x" ? AutoMasterInstaller.GetState() is AutoMasterInstaller.State.Managed or AutoMasterInstaller.State.ExternalSameBinary : fx.id=="transient-x" ? TransientInstaller.GetState() is TransientInstaller.State.Managed or TransientInstaller.State.ExternalSameBinary : fx.id=="pitch-x" ? PitchInstaller.GetState() is PitchInstaller.State.Managed or PitchInstaller.State.ExternalSameBinary : (!planned && verifiedIds.Contains(fx.id));
         bool managed=GenericDetected(fx.id);installed=installed||managed;
         bool updateAvailable=HubBuildIdentity.IsTest&&HasEvolutionUpdate(fx.id);
         bool conflict=!managed&&VstConflict(fx.id),external=!managed&&VstExternal(fx.id);
         cards.Add(new PluginCard {SelectTip=T2("Select product","Seleziona prodotto","Seleccionar producto","Sélectionner le produit","Produkt auswählen"),
             Id=fx.id,IsSelected=fx.id==selectedProductId,IsReady=false,
             BadgeSymbol=conflict?"!":installed?"✓":planned?"…":"✕",
             BadgeBrush=conflict||updateAvailable?System.Windows.Media.Brushes.Orange:installed?System.Windows.Media.Brushes.LimeGreen:planned?System.Windows.Media.Brushes.MediumPurple:System.Windows.Media.Brushes.IndianRed,
             BadgeTip=updateAvailable?EvolutionUpdateLabel+" · "+EvolutionVersionLabel(fx):fx.id=="vocal-remover-x"?VocalPreviewBadgeTip:managed?T2("Managed installation","Installazione gestita","Instalación gestionada","Installation gérée","Verwaltete Installation"):conflict?ConflictLabel:external?ExternalLabel:installed?(new[]{"Installed and verified","Installato e verificato","Instalado y verificado","Installé et vérifié","Installiert und geprüft"}[Index]):
                 (planned?(new[]{"Not released yet","Non ancora rilasciato","Aún no publicado","Pas encore publié","Noch nicht veröffentlicht"}[Index]):(new[]{"Not installed","Non installato","No instalado","Non installé","Nicht installiert"}[Index])),
             FallbackName=logo==null?fx.name:"",MeterVisibility=fx.id=="meter-x"?Visibility.Visible:Visibility.Collapsed,MeterReady=fx.id=="meter-x" && File.Exists(MeterExePath),MeterInstallReady=!HubBuildIdentity.IsTest && fx.id=="meter-x" && !File.Exists(MeterExePath) && File.Exists(BundledMeterPath),MeterImportLabel=MeterInstallLabels[Index],MeterLaunchLabel=MeterLaunchLabels[Index],MeterRemoveLabel=MeterRemoveLabels[Index],Logo=CardLogo(fx.id,logo,fx.id=="synth-x"||planned||fx.logo!=null),LogoHeight=planned?103:77,LogoMaxWidth=planned?165:150,Category=fx.category=="Instrument"?T2("Instrument","Strumento","Instrumento","Instrument","Instrument"):fx.category=="Restoration"?T2("Restoration","Restauro audio","Restauración","Restauration","Audiorestaurierung"):T(category),
             Footer=updateAvailable?EvolutionUpdateLabel+"\n"+EvolutionVersionLabel(fx):fx.id=="meter-x"? (CatalogVersion(fx)+" • " + (installed?MeterText("installed"):MeterText("missing"))) : planned?T("planned"):(conflict?ConflictLabel.ToUpperInvariant():external?ExternalLabel.ToUpperInvariant():installed?new[]{"INSTALLED","INSTALLATO","INSTALADO","INSTALLÉ","INSTALLIERT"}[Index]:new[]{"NOT INSTALLED","NON INSTALLATO","NO INSTALADO","NON INSTALLÉ","NICHT INSTALLIERT"}[Index])+"\n"+CatalogVersion(fx)
         });
     }
     catalogCards=cards;
     ApplySizeLabels();
     ApplyCatalogFilter();
     SyncOperationFocus();
     if(DashboardText!=null)DashboardText.Text=$"{T("products")}: {cards.Count}    •    {T("installedShort")}: {cards.Count(q=>q.BadgeSymbol=="✓")}    •    {T("comingSoonShort")}: {cards.Count(q=>q.BadgeSymbol=="…")}";
     UpdateSelectedProductPanel();
     UpdateMeterUi();
 }
 private void SettingsLanguageBox_SelectionChanged(object sender,SelectionChangedEventArgs e){if(!ready||SettingsLanguageBox.SelectedItem is not ComboBoxItem item)return;lang=item.Tag?.ToString()??"en";SavePrefs();Refresh();}

 private void SettingsThemeBox_SelectionChanged(object sender,SelectionChangedEventArgs e){
  if(!ready)return;var next=SettingsThemeBox.SelectedIndex switch {1=>"dark",2=>"light",_=>"neon"};if(next==theme)return;theme=next;
  SavePrefs();ApplyTheme();Refresh(false);
 }
 private void SavePrefs(){if(HubPerformanceTrace.Auto)return;try{Directory.CreateDirectory(Path.GetDirectoryName(PrefPath)!);File.WriteAllText(PrefPath,JsonSerializer.Serialize(new{language=lang,theme,startupMusic,languageInstallId}));}catch{}}
 private void ApplyTheme(){
  using var trace=HubPerformanceTrace.Measure("theme.apply");
  InvalidateGlassResources();
  var light=theme=="light"; var dark=theme=="dark";
  var bg=light?"#EDF1F8":dark?"#11141B":"#090C19";
  var panel=light?"#FFFFFF":dark?"#222936":"#151A30";
  var fg=light?"#14243A":"#F2F5FF";
  var accent=light?"#3476D7":dark?"#7397CE":"#A36AFF";
  var secondary=light?"#174B80":dark?"#9CE6EF":"#7DEFFF";
  var logoPlate=light?"#FFFFFF":dark?"#111B30":"#0D142C";
  var info=light?"#253957":dark?"#E0E9F8":"#CAD5F1";
  foreach(var (key,value) in new[]{("BgBrush",bg),("PanelBrush",panel),("FgBrush",fg),("AccentBrush",accent),("SecondaryBrush",secondary),("LogoPlateBrush",logoPlate),("InfoBrush",info)})
   Resources[key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
  var neonCyan=light?"#007D9A":dark?"#6CAFC8":"#00EFFF";
  var neonPink=light?"#8A4FA6":dark?"#9B6CC4":"#F33AFF";
  var neonGreen=light?"#18834C":dark?"#52BA88":"#24EF85";
  var cardStroke=light?"#9CB1D6":dark?"#55627F":"#7864DD";
  var sideBg=light?"#F0F4FC":dark?"#191E2B":"#101127";
  Resources["NavSelectedBrush"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(light ? "#DDEBFF" : dark ? "#263B55" : "#213352"));
  foreach(var (key,value) in new[]{("NeonCyanBrush",neonCyan),("NeonPinkBrush",neonPink),("NeonGreenBrush",neonGreen),("CardStrokeBrush",cardStroke),("SidebarBrush",sideBg)})
   Resources[key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
  var cardStops=light?new[]{"#FFFFFF","#F1F6FE","#EBF1FD"}:dark?new[]{"#242A39","#1B2231","#242036"}:new[]{"#14152D","#111329","#1A0C2D"};
  Resources["CardFillBrush"]=new LinearGradientBrush(new GradientStopCollection{
   new GradientStop((Color)ColorConverter.ConvertFromString(cardStops[0]),0),
   new GradientStop((Color)ColorConverter.ConvertFromString(cardStops[1]),0.6),
   new GradientStop((Color)ColorConverter.ConvertFromString(cardStops[2]),1)},new Point(0,0),new Point(1,1));
  var headerStops=light?new[]{"#EDF3FC","#E8EAFB","#EDF3FC"}:dark?new[]{"#161A27","#222239","#161A27"}:new[]{"#080B1E","#16112B","#080B1E"};
  Resources["HeaderFillBrush"]=new LinearGradientBrush(new GradientStopCollection{
   new GradientStop((Color)ColorConverter.ConvertFromString(headerStops[0]),0),
   new GradientStop((Color)ColorConverter.ConvertFromString(headerStops[1]),0.55),
   new GradientStop((Color)ColorConverter.ConvertFromString(headerStops[2]),1)},new Point(0,0),new Point(1,0));
  // v0.8.38: themed WPF ComboBox popup and selected item in all three modes.
  foreach(var (key,value) in new[]{
   ("ComboSurfaceBrush",light?"#FFFFFF":dark?"#252D40":"#171B35"),
   ("ComboTextBrush",light?"#15213A":"#F5F7FF"),
   ("ComboHoverBrush",light?"#D8E8FF":dark?"#34415C":"#303A60"),
   ("ComboSelectedBrush",light?"#C2DAFB":dark?"#3B4B6D":"#40335F"),
   ("ComboBorderBrush",light?"#8061BA":dark?"#7586B9":"#946BDE"),
   ("ComboFocusBrush",light?"#3076BC":"#52E9FF")
  })Resources[key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
  // Theme-aware Social and scrollbar surfaces; keep official brand icon colors unchanged.
  foreach(var (key,value) in new[]{
   ("SocialSurfaceBrush",light?"#F0F4FC":dark?"#202634":"#0B1027"),
   ("SocialButtonBrush",light?"#FFFFFF":dark?"#2A3242":"#12172D"),
   ("SocialBorderBrush",light?"#879BC1":dark?"#647695":"#A15DFF"),
   ("SocialLabelBrush",light?"#174B80":dark?"#B6D7E8":"#86F4FF"),
   ("WaveSurfaceBrush",light?"#E2EAF7":dark?"#151C2A":"#0D132A"),
   ("ScrollRailBrush",light?"#DCE5F4":dark?"#222C3C":"#141B35"),
   ("ScrollThumbBrush",light?"#718CB9":dark?"#7189AB":"#8154C8"),
   ("GitHubGlyphBrush",light?"#1F2B42":"#F7F8FF"),
   ("ChipSurfaceBrush",light?"#E4EDFA":dark?"#202A3A":"#11132B"),
   ("ChipTitleBrush",light?"#135B7B":dark?"#B7EBF4":"#7DEFFF"),
   ("ChipTrackBrush",light?"#693DA1":dark?"#D8B7F4":"#D58BFF"),
   ("ChipIconBrush",light?"#146B8A":dark?"#8FE6EE":"#7DEFFF")
  })Resources[key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
  foreach(var (key,value) in new[]{
   ("ChipBorderBrush",light?"#879BC1":dark?"#647695":"#A36AFF"),
   ("PluginUpdateSurfaceBrush",light?"#E3F7FB":dark?"#243548":"#112A40"),
   ("PluginUpdateBorderBrush",light?"#17788B":dark?"#7A9CB7":"#3FEFFF"),
   ("PluginUpdateTextBrush",light?"#164D59":"#FFFFFF")
  })Resources[key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
  var installBg=light?"#E2F8EA":dark?"#18372C":"#0D3729";
  var removeBg=light?"#F9E4F7":dark?"#392B40":"#392044";
  var launchBg=light?"#E3F7FB":dark?"#1B3841":"#0C3846";
  foreach(var b in new[]{ShellInstallButton,MeterPanelInstallButton}){b.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(installBg));b.BorderBrush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(light?"#16804D":dark?"#669F7F":"#24E977"));b.Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(light?"#173B2A":"#FFFFFF"));}
  foreach(var b in new[]{ShellRemoveButton,MeterPanelRemoveButton}){b.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(removeBg));b.BorderBrush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(light?"#9D3A96":dark?"#96749B":"#E13AF5"));b.Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(light?"#50254D":"#FFFFFF"));}
  MeterPanelLaunchButton.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(launchBg));
  MeterPanelLaunchButton.BorderBrush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(light?"#17788B":dark?"#789EAD":"#3FEFFF"));
  MeterPanelLaunchButton.Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(light?"#164D59":"#FFFFFF"));
  if(MiniWaveCanvas!=null)BuildMiniWave();
  Resources["HeadingBrush"] = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(light?"#065C91":"#71F4FF"),(Color)ColorConverter.ConvertFromString(light?"#7A3CC9":"#D58BFF"),0);
  ApplyGlass();
 }

 private string BulkStatus(string key)=>key switch{
  "installed"=>new[]{"Installed","Installato","Instalado","Installé","Installiert"}[Index],
  "already"=>new[]{"Already installed","Già installato","Ya instalado","Déjà installé","Bereits installiert"}[Index],
  "removed"=>new[]{"Removed","Rimosso","Eliminado","Supprimé","Entfernt"}[Index],
  "notInstalled"=>new[]{"Not installed","Non installato","No instalado","Non installé","Nicht installiert"}[Index],
  "notManaged"=>new[]{"Not managed by HUB","Non gestito dall'HUB","No gestionado por HUB","Non géré par HUB","Nicht von HUB verwaltet"}[Index],
  "missing"=>new[]{"Package missing","Pacchetto mancante","Paquete ausente","Paquet manquant","Paket fehlt"}[Index],
  "conflict"=>new[]{"Unmanaged file or conflict","File non gestito o conflitto","Archivo no gestionado o conflicto","Fichier non géré ou conflit","Nicht verwaltete Datei oder Konflikt"}[Index],
  _=>key
 };
 private static readonly string[] BulkInstallLabels={"INSTALL ALL","INSTALLA TUTTO","INSTALAR TODO","TOUT INSTALLER","ALLES INSTALLIEREN"};
 private static readonly string[] BulkRemoveLabels={"REMOVE ALL","RIMUOVI TUTTO","ELIMINAR TODO","TOUT SUPPRIMER","ALLES ENTFERNEN"};
 private static readonly string[] BulkTitleLabels={"SOFTWARE MANAGEMENT","GESTIONE SOFTWARE","GESTIÓN DE SOFTWARE","GESTION DES LOGICIELS","SOFTWAREVERWALTUNG"};
 private static readonly string[] BulkHintLabels={"Install bundled FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X and METER X.","Installa FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X e METER X inclusi.","Instala FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X y METER X incluidos.","Installez FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X et METER X inclus.","FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X und METER X installieren."};
 private static readonly string[] MeterInstallLabels={"INSTALL","INSTALLA","INSTALAR","INSTALLER","INSTALLIEREN"};
 private string BundledMeterPath=>Path.Combine(AppContext.BaseDirectory,"Payload","DJ RUSSO METER X.exe");
 private bool InstallMeterFile(out string detail){
  using var trace=HubPerformanceTrace.Measure("install.meter.total");
  detail="";
  if(File.Exists(MeterExePath)){detail="METER X: "+BulkStatus("already");return true;}
  if(!File.Exists(BundledMeterPath)){detail="METER X: "+BulkStatus("missing");return false;}
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(MeterExePath)!);
   using(HubPerformanceTrace.Measure("install.meter.copy"))File.Copy(BundledMeterPath,MeterExePath,false);
   detail="METER X: "+BulkStatus("installed");return true;
  }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);detail="METER X: "+ex.Message;return false;}
 }
 private void InstallShell_Click(object sender,RoutedEventArgs e){
  if(NotifyBusyIfNeeded())return;
  if(HubBuildIdentity.IsTest){RunEvolutionBulk(false);return;}
  if(NeonDialog.Show(this,new[]{
     "Install available FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X and METER X? VST3 installation requires administrator approval. Close FL Studio first.",
     "Installare FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X e METER X disponibili? I VST3 richiedono autorizzazione amministratore. Chiudi prima FL Studio.",
     "¿Instalar FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X y METER X disponibles? Los VST3 requieren permisos de administrador. Cierra FL Studio primero.",
     "Installer FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X et METER X disponibles ? Les VST3 nécessitent les droits administrateur. Fermez FL Studio.",
     "Verfügbare FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X und METER X installieren? VST3 benötigen Administratorrechte. FL Studio zuerst schließen."
     }[Index],
     "DJ RUSSO FX HUB",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var messages=new List<string>();
  try{RunBulkProgress(false,step=>{
  // Preflight under the original user identity. Do not select external or changed files.
  int requested=0;var outcomes=new string?[10];
  ShellInstaller.InvalidateStateCache();var state0=ShellInstaller.GetState();
  if(state0==ShellInstaller.State.Missing){if(ShellInstaller.HasExpectedPayload())requested|=1<<0;else outcomes[0]="FX SHELL: "+T("payloadBad");}
  else if(state0 is ShellInstaller.State.Managed or ShellInstaller.State.ExternalSameBinary)outcomes[0]="FX SHELL: "+BulkStatus("already");
  else outcomes[0]="FX SHELL: "+T("shellConflict");
  ReverbInstaller.InvalidateStateCache();var state1=ReverbInstaller.GetState();
  if(state1==ReverbInstaller.State.Missing){if(ReverbInstaller.HasExpectedPayload())requested|=1<<1;else outcomes[1]="REVERB X: "+T("payloadBad");}
  else if(state1 is ReverbInstaller.State.Managed or ReverbInstaller.State.ExternalSameBinary)outcomes[1]="REVERB X: "+BulkStatus("already");
  else outcomes[1]="REVERB X: "+BulkStatus("conflict");
  DelayInstaller.InvalidateStateCache();var state2=DelayInstaller.GetState();
  if(state2==DelayInstaller.State.Missing){if(DelayInstaller.HasExpectedPayload())requested|=1<<2;else outcomes[2]="DELAY X: "+T("payloadBad");}
  else if(state2 is DelayInstaller.State.Managed or DelayInstaller.State.ExternalSameBinary)outcomes[2]="DELAY X: "+BulkStatus("already");
  else outcomes[2]="DELAY X: "+BulkStatus("conflict");
  CompressorInstaller.InvalidateStateCache();var state3=CompressorInstaller.GetState();
  if(state3==CompressorInstaller.State.Missing){if(CompressorInstaller.HasExpectedPayload())requested|=1<<3;else outcomes[3]="COMPRESSOR X: "+T("payloadBad");}
  else if(state3 is CompressorInstaller.State.Managed or CompressorInstaller.State.ExternalSameBinary)outcomes[3]="COMPRESSOR X: "+BulkStatus("already");
  else outcomes[3]="COMPRESSOR X: "+BulkStatus("conflict");
  EqInstaller.InvalidateStateCache();var state4=EqInstaller.GetState();
  if(state4==EqInstaller.State.Missing){if(EqInstaller.HasExpectedPayload())requested|=1<<4;else outcomes[4]="EQ X: "+T("payloadBad");}
  else if(state4 is EqInstaller.State.Managed or EqInstaller.State.ExternalSameBinary)outcomes[4]="EQ X: "+BulkStatus("already");
  else outcomes[4]="EQ X: "+BulkStatus("conflict");
  DriveInstaller.InvalidateStateCache();var state5=DriveInstaller.GetState();
  if(state5==DriveInstaller.State.Missing){if(DriveInstaller.HasExpectedPayload())requested|=1<<5;else outcomes[5]="DRIVE X: "+T("payloadBad");}
  else if(state5 is DriveInstaller.State.Managed or DriveInstaller.State.ExternalSameBinary)outcomes[5]="DRIVE X: "+BulkStatus("already");
  else outcomes[5]="DRIVE X: "+BulkStatus("conflict");
  StereoInstaller.InvalidateStateCache();var state6=StereoInstaller.GetState();
  if(state6==StereoInstaller.State.Missing){if(StereoInstaller.HasExpectedPayload())requested|=1<<6;else outcomes[6]="STEREO X: "+T("payloadBad");}
  else if(state6 is StereoInstaller.State.Managed or StereoInstaller.State.ExternalSameBinary)outcomes[6]="STEREO X: "+BulkStatus("already");
  else outcomes[6]="STEREO X: "+BulkStatus("conflict");
  AutoMasterInstaller.InvalidateStateCache();var state7=AutoMasterInstaller.GetState();
  if(state7==AutoMasterInstaller.State.Missing){if(AutoMasterInstaller.HasExpectedPayload())requested|=1<<7;else outcomes[7]="AUTO MASTER X: "+T("payloadBad");}
  else if(state7 is AutoMasterInstaller.State.Managed or AutoMasterInstaller.State.ExternalSameBinary)outcomes[7]="AUTO MASTER X: "+BulkStatus("already");
  else outcomes[7]="AUTO MASTER X: "+BulkStatus("conflict");
  TransientInstaller.InvalidateStateCache();var state8=TransientInstaller.GetState();
  if(state8==TransientInstaller.State.Missing){if(TransientInstaller.HasExpectedPayload())requested|=1<<8;else outcomes[8]="TRANSIENT X: "+T("payloadBad");}
  else if(state8 is TransientInstaller.State.Managed or TransientInstaller.State.ExternalSameBinary)outcomes[8]="TRANSIENT X: "+BulkStatus("already");
  else outcomes[8]="TRANSIENT X: "+BulkStatus("conflict");
  PitchInstaller.InvalidateStateCache();var state9=PitchInstaller.GetState();
  if(state9==PitchInstaller.State.Missing){if(PitchInstaller.HasExpectedPayload())requested|=1<<9;else outcomes[9]="PITCH X: "+T("payloadBad");}
  else if(state9 is PitchInstaller.State.Managed or PitchInstaller.State.ExternalSameBinary)outcomes[9]="PITCH X: "+BulkStatus("already");
  else outcomes[9]="PITCH X: "+BulkStatus("conflict");
  int batchExit=RunBulkElevated(BulkVstWorker.Install,requested,step);
  HubPerformanceTrace.Metric("operation.bulk.requested",System.Numerics.BitOperations.PopCount((uint)requested));
  if((requested&(1<<0))!=0){
   int code=BulkVstWorker.Decode(batchExit,0);
   if(code==0){try{ShellInstaller.SaveReceipt();outcomes[0]="FX SHELL: "+BulkStatus("installed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[0]="FX SHELL: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[0]="FX SHELL: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[0]??"FX SHELL: "+T("ioError"));
  if((requested&(1<<1))!=0){
   int code=BulkVstWorker.Decode(batchExit,1);
   if(code==0){try{ReverbInstaller.SaveReceipt();outcomes[1]="REVERB X: "+BulkStatus("installed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[1]="REVERB X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[1]="REVERB X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[1]??"REVERB X: "+T("ioError"));
  if((requested&(1<<2))!=0){
   int code=BulkVstWorker.Decode(batchExit,2);
   if(code==0){try{DelayInstaller.SaveReceipt();outcomes[2]="DELAY X: "+BulkStatus("installed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[2]="DELAY X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[2]="DELAY X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[2]??"DELAY X: "+T("ioError"));
  if((requested&(1<<3))!=0){
   int code=BulkVstWorker.Decode(batchExit,3);
   if(code==0){try{CompressorInstaller.SaveReceipt();outcomes[3]="COMPRESSOR X: "+BulkStatus("installed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[3]="COMPRESSOR X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[3]="COMPRESSOR X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[3]??"COMPRESSOR X: "+T("ioError"));
  if((requested&(1<<4))!=0){
   int code=BulkVstWorker.Decode(batchExit,4);
   if(code==0){try{EqInstaller.SaveReceipt();outcomes[4]="EQ X: "+BulkStatus("installed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[4]="EQ X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[4]="EQ X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[4]??"EQ X: "+T("ioError"));
  if((requested&(1<<5))!=0){
   int code=BulkVstWorker.Decode(batchExit,5);
   if(code==0){try{DriveInstaller.SaveReceipt();outcomes[5]="DRIVE X: "+BulkStatus("installed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[5]="DRIVE X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[5]="DRIVE X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[5]??"DRIVE X: "+T("ioError"));
  if((requested&(1<<6))!=0){
   int code=BulkVstWorker.Decode(batchExit,6);
   if(code==0){try{StereoInstaller.SaveReceipt();outcomes[6]="STEREO X: "+BulkStatus("installed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[6]="STEREO X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[6]="STEREO X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[6]??"STEREO X: "+T("ioError"));
  if((requested&(1<<7))!=0){
   int code=BulkVstWorker.Decode(batchExit,7);
   if(code==0){try{AutoMasterInstaller.SaveReceipt();outcomes[7]="AUTO MASTER X: "+BulkStatus("installed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[7]="AUTO MASTER X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[7]="AUTO MASTER X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[7]??"AUTO MASTER X: "+T("ioError"));
  if((requested&(1<<8))!=0){
   int code=BulkVstWorker.Decode(batchExit,8);
   if(code==0){try{TransientInstaller.SaveReceipt();outcomes[8]="TRANSIENT X: "+BulkStatus("installed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[8]="TRANSIENT X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[8]="TRANSIENT X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[8]??"TRANSIENT X: "+T("ioError"));
  if((requested&(1<<9))!=0){
   int code=BulkVstWorker.Decode(batchExit,9);
   if(code==0){try{PitchInstaller.SaveReceipt();outcomes[9]="PITCH X: "+BulkStatus("installed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[9]="PITCH X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[9]="PITCH X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[9]??"PITCH X: "+T("ioError"));
  step("METER X");
  InstallMeterFile(out var meterDetail);messages.Add(meterDetail);
  },()=>messages.All(s=>s.EndsWith(": "+BulkStatus("installed"),StringComparison.Ordinal)||s.EndsWith(": "+BulkStatus("already"),StringComparison.Ordinal)));}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);messages.Add("HUB: "+ex.Message);}
  // Present the completed operation before rebuilding the product cards.
  try{
  NeonDialog.Show(this,string.Join("\n",messages),"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Information,operation:"install",successfulStatuses:new[]{BulkStatus("installed"),BulkStatus("already")});
  }finally{Refresh(false);}
 }
 private void RemoveShell_Click(object sender,RoutedEventArgs e){
  if(NotifyBusyIfNeeded())return;
  if(HubBuildIdentity.IsTest){RunEvolutionBulk(true);return;}
  if(NeonDialog.Show(this,new[]{
     "Remove HUB-managed FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X and METER X? External files are untouched. Close FL Studio and METER X.",
     "Rimuovere FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X e METER X gestiti dall'HUB? I file esterni non saranno toccati. Chiudi FL Studio e METER X.",
     "¿Eliminar FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X y METER X gestionados por el HUB? No se modifican archivos externos. Cierra FL Studio y METER X.",
     "Supprimer FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X et METER X gérés par le HUB ? Les fichiers externes restent intacts. Fermez FL Studio et METER X.",
     "Vom HUB verwaltete FX SHELL, REVERB X, DELAY X, COMPRESSOR X, EQ X, DRIVE X, STEREO X, AUTO MASTER X, TRANSIENT X, PITCH X und METER X entfernen? Externe Dateien bleiben unverändert. FL Studio und METER X schließen."
     }[Index],
     "DJ RUSSO FX HUB",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var messages=new List<string>();
  try{RunBulkProgress(true,step=>{
  // Preflight under the original user identity. Do not select external or changed files.
  int requested=0;var outcomes=new string?[10];
  ShellInstaller.InvalidateStateCache();var state0=ShellInstaller.GetState();
  if(state0==ShellInstaller.State.Managed)requested|=1<<0;else outcomes[0]="FX SHELL: "+BulkStatus("notManaged");
  ReverbInstaller.InvalidateStateCache();var state1=ReverbInstaller.GetState();
  if(state1==ReverbInstaller.State.Managed)requested|=1<<1;else outcomes[1]="REVERB X: "+BulkStatus("notManaged");
  DelayInstaller.InvalidateStateCache();var state2=DelayInstaller.GetState();
  if(state2==DelayInstaller.State.Managed)requested|=1<<2;else outcomes[2]="DELAY X: "+BulkStatus("notManaged");
  CompressorInstaller.InvalidateStateCache();var state3=CompressorInstaller.GetState();
  if(state3==CompressorInstaller.State.Managed)requested|=1<<3;else outcomes[3]="COMPRESSOR X: "+BulkStatus("notManaged");
  EqInstaller.InvalidateStateCache();var state4=EqInstaller.GetState();
  if(state4==EqInstaller.State.Managed)requested|=1<<4;else outcomes[4]="EQ X: "+BulkStatus("notManaged");
  DriveInstaller.InvalidateStateCache();var state5=DriveInstaller.GetState();
  if(state5==DriveInstaller.State.Managed)requested|=1<<5;else outcomes[5]="DRIVE X: "+BulkStatus("notManaged");
  StereoInstaller.InvalidateStateCache();var state6=StereoInstaller.GetState();
  if(state6==StereoInstaller.State.Managed)requested|=1<<6;else outcomes[6]="STEREO X: "+BulkStatus("notManaged");
  AutoMasterInstaller.InvalidateStateCache();var state7=AutoMasterInstaller.GetState();
  if(state7==AutoMasterInstaller.State.Managed)requested|=1<<7;else outcomes[7]="AUTO MASTER X: "+BulkStatus("notManaged");
  TransientInstaller.InvalidateStateCache();var state8=TransientInstaller.GetState();
  if(state8==TransientInstaller.State.Managed)requested|=1<<8;else outcomes[8]="TRANSIENT X: "+BulkStatus("notManaged");
  PitchInstaller.InvalidateStateCache();var state9=PitchInstaller.GetState();
  if(state9==PitchInstaller.State.Managed)requested|=1<<9;else outcomes[9]="PITCH X: "+BulkStatus("notManaged");
  int batchExit=RunBulkElevated(BulkVstWorker.Remove,requested,step);
  HubPerformanceTrace.Metric("operation.bulk.requested",System.Numerics.BitOperations.PopCount((uint)requested));
  if((requested&(1<<0))!=0){
   int code=BulkVstWorker.Decode(batchExit,0);
   if(code==0){try{ShellInstaller.DeleteReceipt();outcomes[0]="FX SHELL: "+BulkStatus("removed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[0]="FX SHELL: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[0]="FX SHELL: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[0]??"FX SHELL: "+T("ioError"));
  if((requested&(1<<1))!=0){
   int code=BulkVstWorker.Decode(batchExit,1);
   if(code==0){try{ReverbInstaller.DeleteReceipt();outcomes[1]="REVERB X: "+BulkStatus("removed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[1]="REVERB X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[1]="REVERB X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[1]??"REVERB X: "+T("ioError"));
  if((requested&(1<<2))!=0){
   int code=BulkVstWorker.Decode(batchExit,2);
   if(code==0){try{DelayInstaller.DeleteReceipt();outcomes[2]="DELAY X: "+BulkStatus("removed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[2]="DELAY X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[2]="DELAY X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[2]??"DELAY X: "+T("ioError"));
  if((requested&(1<<3))!=0){
   int code=BulkVstWorker.Decode(batchExit,3);
   if(code==0){try{CompressorInstaller.DeleteReceipt();outcomes[3]="COMPRESSOR X: "+BulkStatus("removed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[3]="COMPRESSOR X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[3]="COMPRESSOR X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[3]??"COMPRESSOR X: "+T("ioError"));
  if((requested&(1<<4))!=0){
   int code=BulkVstWorker.Decode(batchExit,4);
   if(code==0){try{EqInstaller.DeleteReceipt();outcomes[4]="EQ X: "+BulkStatus("removed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[4]="EQ X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[4]="EQ X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[4]??"EQ X: "+T("ioError"));
  if((requested&(1<<5))!=0){
   int code=BulkVstWorker.Decode(batchExit,5);
   if(code==0){try{DriveInstaller.DeleteReceipt();outcomes[5]="DRIVE X: "+BulkStatus("removed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[5]="DRIVE X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[5]="DRIVE X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[5]??"DRIVE X: "+T("ioError"));
  if((requested&(1<<6))!=0){
   int code=BulkVstWorker.Decode(batchExit,6);
   if(code==0){try{StereoInstaller.DeleteReceipt();outcomes[6]="STEREO X: "+BulkStatus("removed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[6]="STEREO X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[6]="STEREO X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[6]??"STEREO X: "+T("ioError"));
  if((requested&(1<<7))!=0){
   int code=BulkVstWorker.Decode(batchExit,7);
   if(code==0){try{AutoMasterInstaller.DeleteReceipt();outcomes[7]="AUTO MASTER X: "+BulkStatus("removed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[7]="AUTO MASTER X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[7]="AUTO MASTER X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[7]??"AUTO MASTER X: "+T("ioError"));
  if((requested&(1<<8))!=0){
   int code=BulkVstWorker.Decode(batchExit,8);
   if(code==0){try{TransientInstaller.DeleteReceipt();outcomes[8]="TRANSIENT X: "+BulkStatus("removed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[8]="TRANSIENT X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[8]="TRANSIENT X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[8]??"TRANSIENT X: "+T("ioError"));
  if((requested&(1<<9))!=0){
   int code=BulkVstWorker.Decode(batchExit,9);
   if(code==0){try{PitchInstaller.DeleteReceipt();outcomes[9]="PITCH X: "+BulkStatus("removed");}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);outcomes[9]="PITCH X: "+new[]{"Receipt error","Errore registrazione","Error de registro","Erreur d’enregistrement","Registrierungsfehler"}[Index]+": "+ex.Message;}}
   else outcomes[9]="PITCH X: "+T(code==9?"cancelled":"ioError")+" ("+code+")";
  }
  messages.Add(outcomes[9]??"PITCH X: "+T("ioError"));
  step("METER X");
  if(File.Exists(MeterExePath)){
   try{File.Delete(MeterExePath);messages.Add("METER X: "+BulkStatus("removed"));}
   catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);messages.Add("METER X: "+ex.Message);}
  }else messages.Add("METER X: "+BulkStatus("notInstalled"));
  },()=>messages.All(s=>s.EndsWith(": "+BulkStatus("removed"),StringComparison.Ordinal)||s.EndsWith(": "+BulkStatus("notManaged"),StringComparison.Ordinal)||s.EndsWith(": "+BulkStatus("notInstalled"),StringComparison.Ordinal)));}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);messages.Add("HUB: "+ex.Message);}
  // Present the completed operation before rebuilding the product cards.
  try{
  NeonDialog.Show(this,string.Join("\n",messages),"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Information,operation:"remove",successfulStatuses:new[]{BulkStatus("removed")});
  }finally{Refresh(false);}
 }
 private int RunBulkElevated(string verb,int mask,Action<string> step){
     string[] names={"FX SHELL","REVERB X","DELAY X","COMPRESSOR X","EQ X","DRIVE X","STEREO X","AUTO MASTER X","TRANSIENT X","PITCH X"};
     if(mask==0){foreach(var name in names)step(name);return BulkVstWorker.ResultFlag;}
     string token=Guid.NewGuid().ToString("N");
     using var server=new System.IO.Pipes.NamedPipeServerStream("DJRussoBulkProgress-"+token,System.IO.Pipes.PipeDirection.In,1,System.IO.Pipes.PipeTransmissionMode.Byte,System.IO.Pipes.PipeOptions.Asynchronous);
     using var cancel=new System.Threading.CancellationTokenSource();
     int next=0;
     void ShowThrough(int index){while(next<=index&&next<names.Length){step(names[next++]);System.Threading.Thread.Sleep(85);}}
     async Task Receive(){
         try{
             await server.WaitForConnectionAsync(cancel.Token);
             using var reader=new StreamReader(server);
             while(await reader.ReadLineAsync(cancel.Token) is string line){
                 if(int.TryParse(line,out int index)&&index>=next&&index<names.Length)ShowThrough(index);
             }
         }catch(OperationCanceledException){}catch(System.IO.IOException){}
     }
     var receiving=Task.Run(Receive);
     int result;
     try{result=RunElevated(verb+" "+mask.ToString(System.Globalization.CultureInfo.InvariantCulture)+" "+token);}
     finally{cancel.CancelAfter(1500);receiving.GetAwaiter().GetResult();}
     ShowThrough(names.Length-1);return result;
 }
 private int RunElevated(string operation)
 {
     using var trace=HubPerformanceTrace.Measure("operation.elevated.total");
     try
     {
         var exe=Environment.ProcessPath;
         if(string.IsNullOrWhiteSpace(exe)) return 8;
         var psi=new ProcessStartInfo(exe){Arguments=operation,UseShellExecute=true,Verb="runas",WorkingDirectory=AppContext.BaseDirectory};
         using var worker=Process.Start(psi);
         if(worker==null)return 8;
         worker.WaitForExit();
         HubPerformanceTrace.Metric("operation.elevated.exit",worker.ExitCode);
         return worker.ExitCode;
     }
     catch(System.ComponentModel.Win32Exception ex) when(ex.NativeErrorCode == 1223) { return 9; }
     catch { return 8; }
 }
 private void ShowInstallResult(int code)
 {
     var key=code switch {2=>"payloadBad",3=>"shellConflict",4=>"shellChanged",5=>"permissionError",6=>"ioError",7=>"notManaged",9=>"cancelled",_=>"unknownError"};
     NeonDialog.Show(T(key),"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Warning);
 }
 private void ProductSearch_Changed(object sender,System.Windows.Controls.TextChangedEventArgs e){if(ready){searchDebounce.Stop();searchDebounce.Start();}}
 private void ProductFilter_Changed(object sender,SelectionChangedEventArgs e){if(ready){searchDebounce.Stop();ApplyCatalogFilter();AnimateProductResults();}}
 private string BackupDir=>Path.Combine(HubBuildIdentity.SettingsRoot,"Backups");
 private void Backup_Click(object sender,RoutedEventArgs e){
  // Preserve the existing snapshot contents. Only its destination is selected by the user.
  try{
   var preferenceDirectory=HubBuildIdentity.SettingsRoot;
   var lastDestinationFile=Path.Combine(preferenceDirectory,"last-backup-folder.txt");
   string destination=BackupDir;
   try{
    if(File.Exists(lastDestinationFile)){
     var saved=File.ReadAllText(lastDestinationFile).Trim();
     if(Directory.Exists(saved))destination=saved;
    }
   }catch{}
   var picker=new Microsoft.Win32.OpenFolderDialog{
    Title=new[]{"Choose where to save the backup","Scegli la cartella in cui creare il backup","Elige dónde guardar la copia de seguridad","Choisissez où enregistrer la sauvegarde","Speicherort für die Sicherung wählen"}[Index],
    InitialDirectory=Directory.Exists(destination)?destination:Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
    Multiselect=false
   };
   using(var glass=GlassModal.Blur(GlassModal.CurrentOwner(this))){if(picker.ShowDialog(GlassModal.CurrentOwner(this)??this)!=true)return;}
   var selected=picker.FolderName;
   if(!Directory.Exists(selected))throw new DirectoryNotFoundException(selected);
   var dir=Path.Combine(selected,"DJ_RUSSO_FX_HUB_Backup_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
   // Do not reuse or overwrite an existing backup folder.
   if(Directory.Exists(dir))throw new IOException("Backup folder already exists: "+dir);
   Directory.CreateDirectory(dir);
   foreach(var source in new[]{PrefPath,ManagedPath,MeterExePath})
    if(File.Exists(source)){
     var name=source==MeterExePath?"METER_X.exe":Path.GetFileName(source);
     File.Copy(source,Path.Combine(dir,name),false);
    }
   File.WriteAllText(Path.Combine(dir,"README.txt"),"DJ RUSSO FX HUB local snapshot. Do not copy files to protected VST3 locations manually. FX SHELL binary is not included; installer receipt is informational only.");
   try{Directory.CreateDirectory(preferenceDirectory);File.WriteAllText(lastDestinationFile,selected);File.WriteAllText(Path.Combine(preferenceDirectory,"last-backup-created.txt"),dir);}catch{}
   NeonDialog.Show(this,(new[]{"Backup created:\n","Backup creato:\n","Copia de seguridad creada:\n","Sauvegarde créée :\n","Sicherung erstellt:\n"}[Index])+dir,"FX HUB",MessageBoxButton.OK,MessageBoxImage.Information);
  }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);NeonDialog.Show(this,ex.Message,"Backup",MessageBoxButton.OK,MessageBoxImage.Warning);}
 }
 private void OpenBackupFolder_Click(object sender,RoutedEventArgs e){
  try{
   // Always open Explorer, even before the first snapshot has been created.
   var configDir=HubBuildIdentity.SettingsRoot;
   var lastCreated=Path.Combine(configDir,"last-backup-created.txt");
   var lastSelected=Path.Combine(configDir,"last-backup-folder.txt");
   string? folder=null;
   if(File.Exists(lastCreated)){
    var path=File.ReadAllText(lastCreated).Trim();
    if(Directory.Exists(path))folder=path;
   }
   if(folder==null && File.Exists(lastSelected)){
    var path=File.ReadAllText(lastSelected).Trim();
    if(Directory.Exists(path))folder=path;
   }
   folder??=BackupDir;
   Directory.CreateDirectory(folder);
   // Use Explorer explicitly to avoid ambiguity in the shell association for folders.
   Process.Start(new ProcessStartInfo{
    FileName="explorer.exe",
    Arguments="\"" + folder + "\"",
    UseShellExecute=true
   });
  }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);NeonDialog.Show(this,ex.Message,"Backup",MessageBoxButton.OK,MessageBoxImage.Warning);}
 }
 private static string BundledVersion(string id){
  if(id=="vocal-remover-x")return VocalPreview.Version;
  if(id=="reverb-x")return ReverbInstaller.VersionLabel;
  if(id=="delay-x")return DelayInstaller.VersionLabel;
  if(id=="compressor-x")return CompressorInstaller.VersionLabel;
  if(id=="eq-x")return EqInstaller.VersionLabel;
  if(id=="drive-x")return DriveInstaller.VersionLabel;
  if(id=="stereo-x")return StereoInstaller.VersionLabel;
  if(id=="auto-master-x")return AutoMasterInstaller.VersionLabel;
  if(id=="transient-x")return TransientInstaller.VersionLabel;
  if(id=="pitch-x")return PitchInstaller.VersionLabel;
  if(id!="meter-x")return ShellInstaller.VersionLabel;
  try{
   using var catalog=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"plugin-updates.json")));
   foreach(var package in catalog.RootElement.GetProperty("packages").EnumerateArray())
    if(package.GetProperty("id").GetString()=="meter-x"){
     var version=package.GetProperty("version").GetString();
     if(!string.IsNullOrWhiteSpace(version))return version;
    }
  }catch{}
  return "1.2.6";
 }
 private static string VersionDisplay(string id)=>"v"+BundledVersion(id).TrimStart('v','V');
 private string CatalogVersion(PluginInfo p)=>p.id==VocalPreview.ProductId?"v"+AvailableVocalVersion:ModularReleaseFor(p.id) is { } release?"v"+release.version:p.status=="Planned"&&string.IsNullOrWhiteSpace(p.version)?"—":string.IsNullOrWhiteSpace(p.version)?VersionDisplay(p.id):"v"+p.version.TrimStart('v','V');
 private IEnumerable<PluginInfo> ActiveCatalog()=>plugins.Where(p=>p.status=="Released"||(HubBuildIdentity.IsTest&&p.status=="ReleaseCandidate"));
 private IEnumerable<PluginInfo> StandaloneCatalog()=>ActiveCatalog().Where(p=>p.kind=="standalone"||p.id=="meter-x");
 private IEnumerable<PluginInfo> VstCatalog()=>ActiveCatalog().Where(p=>p.kind!="standalone"&&p.id!="meter-x");
 private bool StandaloneDetected(PluginInfo p)=>GenericDetected(p.id)|| (p.detector switch{"vocal-preview"=>VocalPreviewDetected,"meter-exe"=>File.Exists(MeterExePath),_=>p.id=="meter-x"&&File.Exists(MeterExePath)});
 private string StandalonePath(PluginInfo p)=>p.id==VocalPreview.ProductId?(vocalPreviewFolder??(HubBuildIdentity.IsTest?ModularPackageService.InstalledFolder(HubBuildIdentity.SettingsRoot,VocalPreview.ProductId,"standalone"):VocalPreview.DefaultFolder)):GenericInstalledPath(p.id)??(p.detector switch{"vocal-preview"=>vocalPreviewFolder??VocalPreview.DefaultFolder,"meter-exe"=>MeterExePath,_=>p.id=="meter-x"?MeterExePath:""});
 private string CatalogStandaloneReport(Func<string,string> readable)=>string.Join("\n",StandaloneCatalog().Select(p=>{
   var path=StandalonePath(p);
   var status=p.name+" "+(GenericInstalledVersion(p.id) is { } installedVersion?"v"+installedVersion:p.detector=="vocal-preview"&&StandaloneDetected(p)?"v"+VocalUiVersion:CatalogVersion(p))+": "+readable(T(StandaloneDetected(p)?"diagMeterFound":"diagMeterMissing"));
   var detail=status;
   if(!string.IsNullOrWhiteSpace(path))detail+="\n  @path|"+path;
   if(p.detector=="vocal-preview"){
    bool Present(string file){try{return !string.IsNullOrWhiteSpace(path)&&VocalPreview.HasComponent(path,file);}catch{return false;}}
    void Check(string icon,string label,params string[] files){detail+="\n  "+icon+"|"+label+": "+readable(T(files.All(Present)?"diagMeterFound":"diagMeterMissing"));}
    Check("@monitor",T2("Application","Applicazione","Aplicación","Application","Anwendung"),VocalPreview.Executable,"run_scnet.py","midi_ai.py","THIRD-PARTY-NOTICES.md");
    Check("@cpu",T2("AI engine","Motore AI","Motor IA","Moteur IA","KI-Engine"),"engine/python.exe","engine/scnet-source/scnet/SCNet.py");
    Check("@models",T2("AI models","Modelli AI","Modelos IA","Modèles IA","KI-Modelle"),"model-cache/scnet-large/scnet-large.th","model-cache/scnet-large/config.yaml","model-cache/scnet-large/identity.json");
    Check("@midi",T2("MIDI engine","Motore MIDI","Motor MIDI","Moteur MIDI","MIDI-Engine"),"midi-engine/READY.txt");
    Check("@export",T2("Export tools","Strumenti di esportazione","Herramientas de exportación","Outils d’exportation","Exportwerkzeuge"),"export-tools/ffmpeg.exe");
    if(StandaloneDetected(p)){
     bool verified=false;try{VocalPreview.Verify(path);verified=true;}catch{}
     detail+="\n  @security|"+T2("Executable SHA-256","SHA-256 eseguibile","SHA-256 ejecutable","SHA-256 exécutable","EXE SHA-256")+": "+readable(T(verified?"diagPackageValid":"diagPackageInvalid"));
    }
   }
   return detail;
  }));

 private void Diagnostics_Click(object sender,RoutedEventArgs e){
  if(!DiagnosticsButton.IsEnabled||OperationBusy)return;
  DiagnosticsButton.IsEnabled=false;
  try{
  NeonDialog.ShowDiagnostics(this,"DJ RUSSO • "+T("diagTitle"),()=>System.Threading.Tasks.Task.Run(()=>{
  using var trace=HubPerformanceTrace.Measure("diagnostics.readonly.worker");
  // Display only localized text; the underlying tests remain read-only and unchanged.
  var vst=VstDir;
  var flPaths=new[]{"2024","2025","2026"}.Select(y=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Image-Line","FL Studio "+y));
  var shellState=ShellInstaller.GetState();
  var localizedShellState=shellState switch{
   ShellInstaller.State.Missing=>T("diagShellMissing"),
   ShellInstaller.State.Managed=>T("diagShellManaged"),
   ShellInstaller.State.ExternalSameBinary=>T("diagShellExternal"),
   ShellInstaller.State.Conflict=>T("diagShellConflict"),
   ShellInstaller.State.ModifiedManaged=>T("diagShellModified"),
   _=>T("diagShellUnknown")
  };
  var vstStatus=Directory.Exists(vst)?T("diagVstFound"):T("diagVstMissing");
  var meterStatus=File.Exists(MeterExePath)?T("diagMeterFound"):T("diagMeterMissing");
  var reverbState=ReverbInstaller.GetState();
  var localizedReverbState=reverbState switch{
   ReverbInstaller.State.Missing=>T("diagShellMissing"),
   ReverbInstaller.State.Managed=>T("diagShellManaged"),
   ReverbInstaller.State.ExternalSameBinary=>T("diagShellExternal"),
   ReverbInstaller.State.Conflict=>T("diagShellConflict"),
   ReverbInstaller.State.ModifiedManaged=>T("diagShellModified"),
   _=>T("diagShellUnknown")
  };
  var reverbPackageStatus=ReverbInstaller.HasExpectedPayload()?T("diagPackageValid"):T("diagPackageInvalid");
  var delayState=DelayInstaller.GetState();
  var localizedDelayState=delayState switch{
   DelayInstaller.State.Missing=>T("diagShellMissing"),
   DelayInstaller.State.Managed=>T("diagShellManaged"),
   DelayInstaller.State.ExternalSameBinary=>T("diagShellExternal"),
   DelayInstaller.State.Conflict=>T("diagShellConflict"),
   DelayInstaller.State.ModifiedManaged=>T("diagShellModified"),
   _=>T("diagShellUnknown")
  };
  var delayPackageStatus=DelayInstaller.HasExpectedPayload()?T("diagPackageValid"):T("diagPackageInvalid");
  var compressorState=CompressorInstaller.GetState();
  var localizedCompressorState=compressorState switch{
   CompressorInstaller.State.Missing=>T("diagShellMissing"),
   CompressorInstaller.State.Managed=>T("diagShellManaged"),
   CompressorInstaller.State.ExternalSameBinary=>T("diagShellExternal"),
   CompressorInstaller.State.Conflict=>T("diagShellConflict"),
   CompressorInstaller.State.ModifiedManaged=>T("diagShellModified"),
   _=>T("diagShellUnknown")
  };
  var compressorPackageStatus=CompressorInstaller.HasExpectedPayload()?T("diagPackageValid"):T("diagPackageInvalid");
  var eqState=EqInstaller.GetState();
  var localizedEqState=eqState switch{
   EqInstaller.State.Missing=>T("diagShellMissing"),
   EqInstaller.State.Managed=>T("diagShellManaged"),
   EqInstaller.State.ExternalSameBinary=>T("diagShellExternal"),
   EqInstaller.State.Conflict=>T("diagShellConflict"),
   EqInstaller.State.ModifiedManaged=>T("diagShellModified"),
   _=>T("diagShellUnknown")
  };
  var eqPackageStatus=EqInstaller.HasExpectedPayload()?T("diagPackageValid"):T("diagPackageInvalid");
  var driveState=DriveInstaller.GetState();
  var localizedDriveState=driveState switch{
   DriveInstaller.State.Missing=>T("diagShellMissing"),
   DriveInstaller.State.Managed=>T("diagShellManaged"),
   DriveInstaller.State.ExternalSameBinary=>T("diagShellExternal"),
   DriveInstaller.State.Conflict=>T("diagShellConflict"),
   DriveInstaller.State.ModifiedManaged=>T("diagShellModified"),
   _=>T("diagShellUnknown")
  };
  var drivePackageStatus=DriveInstaller.HasExpectedPayload()?T("diagPackageValid"):T("diagPackageInvalid");
  var stereoState=StereoInstaller.GetState();
  var localizedStereoState=stereoState switch{
   StereoInstaller.State.Missing=>T("diagShellMissing"),
   StereoInstaller.State.Managed=>T("diagShellManaged"),
   StereoInstaller.State.ExternalSameBinary=>T("diagShellExternal"),
   StereoInstaller.State.Conflict=>T("diagShellConflict"),
   StereoInstaller.State.ModifiedManaged=>T("diagShellModified"),
   _=>T("diagShellUnknown")
  };
  var stereoPackageStatus=StereoInstaller.HasExpectedPayload()?T("diagPackageValid"):T("diagPackageInvalid");
  var autoMasterState=AutoMasterInstaller.GetState();
  var localizedAutoMasterState=autoMasterState switch{
   AutoMasterInstaller.State.Missing=>T("diagShellMissing"),
   AutoMasterInstaller.State.Managed=>T("diagShellManaged"),
   AutoMasterInstaller.State.ExternalSameBinary=>T("diagShellExternal"),
   AutoMasterInstaller.State.Conflict=>T("diagShellConflict"),
   AutoMasterInstaller.State.ModifiedManaged=>T("diagShellModified"),
   _=>T("diagShellUnknown")
  };
  var autoMasterPackageStatus=AutoMasterInstaller.HasExpectedPayload()?T("diagPackageValid"):T("diagPackageInvalid");
  var transientState=TransientInstaller.GetState();
  var localizedTransientState=transientState switch{
   TransientInstaller.State.Missing=>T("diagShellMissing"),
   TransientInstaller.State.Managed=>T("diagShellManaged"),
   TransientInstaller.State.ExternalSameBinary=>T("diagShellExternal"),
   TransientInstaller.State.Conflict=>T("diagShellConflict"),
   TransientInstaller.State.ModifiedManaged=>T("diagShellModified"),
   _=>T("diagShellUnknown")
  };
  var transientPackageStatus=TransientInstaller.HasExpectedPayload()?T("diagPackageValid"):T("diagPackageInvalid");
  var pitchState=PitchInstaller.GetState();
  var localizedPitchState=pitchState switch{
   PitchInstaller.State.Missing=>T("diagShellMissing"),
   PitchInstaller.State.Managed=>T("diagShellManaged"),
   PitchInstaller.State.ExternalSameBinary=>T("diagShellExternal"),
   PitchInstaller.State.Conflict=>T("diagShellConflict"),
   PitchInstaller.State.ModifiedManaged=>T("diagShellModified"),
   _=>T("diagShellUnknown")
  };
  var pitchPackageStatus=PitchInstaller.HasExpectedPayload()?T("diagPackageValid"):T("diagPackageInvalid");
  var packageStatus=ShellInstaller.HasExpectedPayload()?T("diagPackageValid"):T("diagPackageInvalid");
  var flStatus=flPaths.Any(Directory.Exists)?T("diagFlFound"):T("diagFlMissing");
  // Read-only detection of known standalone file names. Presence does not prove VST3 identity.
  var knownVst3Names=VstCatalog().Select(p=>"DJ RUSSO "+p.name+".vst3").Append("DJ RUSSO VOCAL FX.vst3").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  var foundStandalone=knownVst3Names.Where(name=>{
    var path=Path.Combine(vst,name);
    return File.Exists(path)||Directory.Exists(path);
  }).ToArray();
  var detectionHeading=new[]{"Standalone VST3 candidates (filename only)","Possibili VST3 indipendenti (solo nome file)","Posibles VST3 independientes (solo nombre)","VST3 indépendants possibles (nom uniquement)","Mögliche eigenständige VST3 (nur Dateiname)"}[Index];
  var detectionList=foundStandalone.Length==0?T2("No files detected","Nessun file rilevato","No se detectaron archivos","Aucun fichier détecté","Keine Dateien erkannt"):string.Join(", ",foundStandalone);
  // Consistent sentence-case statuses and aligned sections across all five UI languages.
  static string Readable(string value){
   if(string.IsNullOrWhiteSpace(value))return value;
   value=value.Trim();
   return value.Length==1?value.ToUpperInvariant():char.ToUpperInvariant(value[0])+value[1..].ToLowerInvariant();
  }
  var packageHeading=new[]{"FX SHELL package","Pacchetto FX SHELL","Paquete FX SHELL","Paquet FX SHELL","FX SHELL-Paket"}[Index];
  var reverbHeading=new[]{"REVERB X package","Pacchetto REVERB X","Paquete REVERB X","Paquet REVERB X","REVERB X-Paket"}[Index];
  var delayHeading=new[]{"DELAY X package","Pacchetto DELAY X","Paquete DELAY X","Paquet DELAY X","DELAY X-Paket"}[Index];
  var compressorHeading=new[]{"COMPRESSOR X package","Pacchetto COMPRESSOR X","Paquete COMPRESSOR X","Paquet COMPRESSOR X","COMPRESSOR X-Paket"}[Index];
  var eqHeading=new[]{"EQ X package","Pacchetto EQ X","Paquete EQ X","Paquet EQ X","EQ X-Paket"}[Index];
  var driveHeading=new[]{"DRIVE X package","Pacchetto DRIVE X","Paquete DRIVE X","Paquet DRIVE X","DRIVE X-Paket"}[Index];
  var stereoHeading=new[]{"STEREO X package","Pacchetto STEREO X","Paquete STEREO X","Paquet STEREO X","STEREO X-Paket"}[Index];
  var autoMasterHeading=new[]{"AUTO MASTER X package","Pacchetto AUTO MASTER X","Paquete AUTO MASTER X","Paquet AUTO MASTER X","AUTO MASTER X-Paket"}[Index];
  var transientHeading=new[]{"TRANSIENT X package","Pacchetto TRANSIENT X","Paquete TRANSIENT X","Paquet TRANSIENT X","TRANSIENT X-Paket"}[Index];
  var pitchHeading=new[]{"PITCH X package","Pacchetto PITCH X","Paquete PITCH X","Paquet PITCH X","PITCH X-Paket"}[Index];
  var installedHeading=new[]{"Installed components","Componenti installati","Componentes instalados","Composants installés","Installierte Komponenten"}[Index];
  var packageGroup=new[]{"Package integrity","Integrità dei pacchetti","Integridad de paquetes","Intégrité des paquets","Paketintegrität"}[Index];
   var knownChecks=new Dictionary<string,(string state,string package,string heading)>(StringComparer.OrdinalIgnoreCase){
    ["reverb-x"]=(localizedReverbState,reverbPackageStatus,reverbHeading),
    ["delay-x"]=(localizedDelayState,delayPackageStatus,delayHeading),
    ["compressor-x"]=(localizedCompressorState,compressorPackageStatus,compressorHeading),
    ["eq-x"]=(localizedEqState,eqPackageStatus,eqHeading),
    ["drive-x"]=(localizedDriveState,drivePackageStatus,driveHeading),
    ["stereo-x"]=(localizedStereoState,stereoPackageStatus,stereoHeading),
    ["auto-master-x"]=(localizedAutoMasterState,autoMasterPackageStatus,autoMasterHeading),
    ["transient-x"]=(localizedTransientState,transientPackageStatus,transientHeading),
    ["pitch-x"]=(localizedPitchState,pitchPackageStatus,pitchHeading)
   };
   var independentVsts=VstCatalog().Where(p=>!IsShellProduct(p.id)).ToArray();
   var installedReport=string.Join("\n",independentVsts.Select(p=>p.name+" "+(GenericInstalledVersion(p.id) is { } v?"v"+v:CatalogVersion(p))+": "+Readable(GenericDetected(p.id)?T("diagMeterFound"):knownChecks.TryGetValue(p.id,out var check)?check.state:T("diagShellUnknown"))));
   var integrityReport=string.Join("\n",independentVsts.Select(p=>p.name+": "+Readable(GenericDetected(p.id)?T(GenericVerified(p.id)?"diagPackageValid":"diagPackageInvalid"):knownChecks.TryGetValue(p.id,out var check)?check.package:T("diagShellUnknown"))));
  if(HubBuildIdentity.IsTest){
    var standaloneIntegrity=StandaloneCatalog().Select(p=>{
      string path=StandalonePath(p);
      if(p.id==VocalPreview.ProductId){
        var receipt=ModularPackageService.ReadReceipt(path,p.id);
        if(receipt==null)return p.name+": "+Readable(T(StandaloneDetected(p)?"diagShellUnknown":"diagMeterMissing"));
        var result=ModularPackageService.CheckInstalledIntegrity(path,p.id,System.Threading.CancellationToken.None);
        return p.name+": "+Readable(T(result.invalid==0?"diagPackageValid":"diagPackageInvalid"))+" · "+result.valid+"/"+result.total+" "+T2("files","file","archivos","fichiers","Dateien");
      }
      return p.name+": "+Readable(T(GenericDetected(p.id)?(GenericVerified(p.id)?"diagPackageValid":"diagPackageInvalid"):"diagMeterMissing"));
    });
    integrityReport+="\n"+string.Join("\n",standaloneIntegrity);
   }
  if(GenericRelease("synth-x") is { } sx){
    var fullPath=Path.Combine(ManagedPackageFolder(sx),sx.executable);
    installedReport+="\nSYNTH X · VST3 · "+fullPath;
    if(File.Exists(fullPath)&&!GenericDetected("synth-x"))integrityReport+="\nSYNTH X · "+Readable(T("diagPackageInvalid"));
    foreach(var item in new[]{("synth-x-xp-factory","Factory Library"),("synth-x-xp-artist-series","DJ RUSSO Artist Series XP")}){
      var marker=Path.Combine(XpRoot,"Expansions",item.Item1,".sx-installed.json");
      var state="diagMeterMissing";
      if(File.Exists(marker)){
        try{using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(marker));
          state=doc.RootElement.GetProperty("id").GetString()==item.Item1&&Version.TryParse(doc.RootElement.GetProperty("version").GetString(),out _)?"diagMeterFound":"diagPackageInvalid";
        }catch{state="diagPackageInvalid";}
      }
      installedReport+="\nSYNTH X · "+item.Item2+" · "+Readable(T(state));
    }
  }
  var report=$"{T("diagVstFolder")}: {Readable(vstStatus)}\n{vst}\n\n{installedHeading}\nFX SHELL {VersionDisplay("fx-shell")}: {Readable(localizedShellState)}\n{installedReport}\n{CatalogStandaloneReport(Readable)}\n\n{packageGroup}\n{packageHeading}: {Readable(packageStatus)}\n{integrityReport}\n\n{T("diagFlLocations")}: {Readable(flStatus)}\n\n{detectionHeading}: {detectionList}\n\n{T("diagReadOnly")}";
  return (report,caption:"DJ RUSSO • "+T("diagTitle"),
   good:new[]{"diagVstFound","diagMeterFound","diagShellManaged","diagShellExternal","diagPackageValid","diagFlFound"}.Select(k=>Readable(T(k))).ToArray(),
   neutral:new[]{"diagShellMissing","diagMeterMissing","diagShellUnknown"}.Select(k=>Readable(T(k))).ToArray(),
   warning:new[]{"diagShellConflict","diagShellModified","diagFlMissing"}.Select(k=>Readable(T(k))).ToArray(),
   bad:new[]{"diagVstMissing","diagPackageInvalid"}.Select(k=>Readable(T(k))).ToArray());
  }));
  }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);NeonDialog.Show(this,ex.Message,T("diagTitle"),MessageBoxButton.OK,MessageBoxImage.Warning);}
  finally{DiagnosticsButton.IsEnabled=true;}
 }
 private static readonly System.Net.Http.HttpClient UpdateClient = CreateUpdateClient();
 private static System.Net.Http.HttpClient CreateUpdateClient(){
   var c=new System.Net.Http.HttpClient{Timeout=TimeSpan.FromMinutes(5)};
   c.DefaultRequestHeaders.UserAgent.ParseAdd("DJRussoFXHub/0.8.49");
   c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
   return c;
 }
 private bool hubUpdateInProgress;
 private async void CheckUpdates_Click(object sender,RoutedEventArgs e){await CheckHubReleaseAsync(true);}
 private async System.Threading.Tasks.Task CheckHubReleaseAsync(bool interactive){
   if(HubBuildIdentity.IsTest){if(interactive)NeonDialog.Show(this,T2("HUB updates are managed separately from product updates.","Gli aggiornamenti HUB sono gestiti separatamente dagli aggiornamenti dei prodotti.","Las actualizaciones del HUB son independientes de los productos.","Les mises à jour du HUB sont indépendantes des produits.","HUB-Updates sind von Produktupdates getrennt."),"Evolution Update");return;}
   const string releasesUrl="https://github.com/djrusso1994/DJ-RUSSO-FX-HUB/releases";
   if(OperationBusy)return;
   try{
     using var metadataTimeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(15));
     using var response=await UpdateClient.GetAsync("https://api.github.com/repos/djrusso1994/DJ-RUSSO-FX-HUB/releases?per_page=30",metadataTimeout.Token);
     response.EnsureSuccessStatusCode();
     using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
     JsonElement root=default;
     Version? newest=null;
     foreach(var release in doc.RootElement.EnumerateArray()){
       if(release.TryGetProperty("draft",out var draft) && draft.GetBoolean())continue;
        // Do not offer preview builds through the stable updater.
        if(release.TryGetProperty("prerelease",out var prerelease) && prerelease.GetBoolean())continue;
       var tagName=release.GetProperty("tag_name").GetString()??"";
       if(!Version.TryParse(tagName.TrimStart('v','V'),out var parsed))continue;
       if(newest==null || parsed>newest){newest=parsed;root=release;}
     }
     if(newest==null){if(interactive)NeonDialog.Show(this,new[]{"No GitHub releases are available.","Nessuna versione pubblicata su GitHub.","No hay versiones publicadas en GitHub.","Aucune version publiée sur GitHub.","Keine GitHub-Releases verfügbar."}[Index],"DJ RUSSO FX HUB");return;}
     var tag=root.GetProperty("tag_name").GetString()??"";
     var page=root.GetProperty("html_url").GetString()??releasesUrl;
     if(!page.StartsWith(releasesUrl,StringComparison.OrdinalIgnoreCase))page=releasesUrl;
     var current=typeof(MainWindow).Assembly.GetName().Version??new Version(0,8,49);
     if(!Version.TryParse(tag.TrimStart('v','V'),out var available))return;
     if(available<=current){
       if(interactive){
         string[] upToDateMessages={
           "DJ RUSSO FX HUB is up to date. Installed version: v"+current.ToString(3)+".",
           "DJ RUSSO FX HUB è aggiornato. Versione installata: v"+current.ToString(3)+".",
           "DJ RUSSO FX HUB está actualizado. Versión instalada: v"+current.ToString(3)+".",
           "DJ RUSSO FX HUB est à jour. Version installée : v"+current.ToString(3)+".",
           "DJ RUSSO FX HUB ist aktuell. Installierte Version: v"+current.ToString(3)+"."
         };
         NeonDialog.Show(this,upToDateMessages[Index],"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Information);
       }
       return;
     }
     var expectedName="DJ_RUSSO_FX_HUB_Setup_v"+available.ToString(3)+".exe";
     string? assetUrl=null,sha256=null;
     if(root.TryGetProperty("assets",out var assets)){
       foreach(var asset in assets.EnumerateArray()){
         if(!string.Equals(asset.GetProperty("name").GetString(),expectedName,StringComparison.OrdinalIgnoreCase))continue;
         assetUrl=asset.GetProperty("browser_download_url").GetString();
         if(asset.TryGetProperty("digest",out var digest) && digest.ValueKind==JsonValueKind.String){
           var value=digest.GetString()??"";
           if(value.StartsWith("sha256:",StringComparison.OrdinalIgnoreCase))sha256=value.Substring(7);
         }
         break;
       }
     }
     // No unverified executable is ever launched. Older releases without a SHA-256 digest
     // remain available through the normal GitHub download page.
     if(assetUrl==null || sha256==null || sha256.Length!=64 ||
        !sha256.All(c=>Uri.IsHexDigit(c)) ||
        !Uri.TryCreate(assetUrl,UriKind.Absolute,out var assetUri) ||
        assetUri.Scheme!="https" || assetUri.Host!="github.com" ||
        !assetUri.AbsolutePath.StartsWith("/djrusso1994/DJ-RUSSO-FX-HUB/releases/download/",StringComparison.OrdinalIgnoreCase)){
       var prompt=new[]{$"Version {available} is available. This release requires manual download for security. Open GitHub?",$"È disponibile la v{available}. Per sicurezza questa Release richiede il download manuale da GitHub. Aprire la pagina?",$"Versión {available} disponible. Por seguridad, descarga manualmente desde GitHub. ¿Abrir la página?",$"Version {available} disponible. Pour la sécurité, téléchargement manuel depuis GitHub. Ouvrir la page ?",$"Version {available} verfügbar. Aus Sicherheitsgründen manuell von GitHub herunterladen. Seite öffnen?"}[Index];
       if(NeonDialog.Show(this,prompt,"DJ RUSSO FX HUB",MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes)
         Process.Start(new ProcessStartInfo(page){UseShellExecute=true});
       return;
     }
     var confirm=new[]{$"DJ RUSSO FX HUB v{available} available.\nDownload and verify the official installer, then launch the update?\nWindows may request administrator permission.",$"DJ RUSSO FX HUB v{available} disponibile.\nScaricare l'installer ufficiale, verificare SHA-256 e avviare l'aggiornamento?\nWindows potrebbe chiedere autorizzazione amministratore.",$"DJ RUSSO FX HUB v{available} disponible.\n¿Descargar y verificar el instalador oficial e iniciar la actualización?\nWindows puede solicitar permisos de administrador.",$"DJ RUSSO FX HUB v{available} disponible.\nTélécharger et vérifier l’installateur officiel, puis lancer la mise à jour ?\nWindows peut demander les droits administrateur.",$"DJ RUSSO FX HUB v{available} verfügbar.\nOffizielles Installationsprogramm herunterladen, prüfen und Update starten?\nWindows kann Administratorrechte anfordern."}[Index];
     if(NeonDialog.Show(this,confirm,"DJ RUSSO FX HUB",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
     hubUpdateInProgress=true;
     UpdatesButton.IsEnabled=false;
     var updateDir=Path.Combine(Path.GetTempPath(),"DJRussoFXHub","Updates");
     Directory.CreateDirectory(updateDir);
     var installer=Path.Combine(updateDir,expectedName);
     var partial=installer+".download";
     using var downloadCancel=new System.Threading.CancellationTokenSource();
     var (progressWindow,progressStatus,progressBar,progressDetails,cancelButton)=CreateUpdateProgressDialog(
       ()=>downloadCancel.Cancel(),()=>downloadCancel.IsCancellationRequested);
     GlassModal.Attach(progressWindow);progressWindow.Show();
     try{
       StatusText.Text=new[]{"Downloading update...","Download aggiornamento in corso...","Descargando actualización...","Téléchargement de la mise à jour...","Update wird heruntergeladen..."}[Index];
       using(var download=await UpdateClient.GetAsync(assetUri,System.Net.Http.HttpCompletionOption.ResponseHeadersRead,downloadCancel.Token)){
         download.EnsureSuccessStatusCode();
         var total=download.Content.Headers.ContentLength;
         progressBar.IsIndeterminate=!total.HasValue || total.Value<=0;
         await using var source=await download.Content.ReadAsStreamAsync();
         await using var target=new FileStream(partial,FileMode.Create,FileAccess.Write,FileShare.None,81920,true);
         var buffer=new byte[81920];
         long received=0;
         var timer=System.Diagnostics.Stopwatch.StartNew();
         long lastUiUpdateMs=-250;
         int count;
         while((count=await source.ReadAsync(buffer.AsMemory(0,buffer.Length),downloadCancel.Token))>0){
           await target.WriteAsync(buffer.AsMemory(0,count),downloadCancel.Token);
           received+=count;
           var mb=received/1048576.0;
           var speed=timer.Elapsed.TotalSeconds>0?mb/timer.Elapsed.TotalSeconds:0;
           // Limit WPF updates to ~4 per second instead of refreshing on every 80 KB chunk.
           if(timer.ElapsedMilliseconds-lastUiUpdateMs<250 && (!total.HasValue || received<total.Value))continue;
           lastUiUpdateMs=timer.ElapsedMilliseconds;
           if(total.HasValue && total.Value>0){
             var percent=Math.Min(100,received*100.0/total.Value);
             progressBar.Value=percent;
             progressStatus.Text=(new[]{"Downloading installer","Download installer","Descargando instalador","Téléchargement de l’installateur","Installationsprogramm wird heruntergeladen"}[Index])+" • "+percent.ToString("F0")+"%";
             progressDetails.Text=$"{mb:F1} / {total.Value/1048576.0:F1} MB   •   {speed:F1} MB/s"+(speed>0?"   •   ~"+TimeSpan.FromSeconds(Math.Clamp((total.Value-received)/1048576d/speed,0,86400)).ToString(@"hh\:mm\:ss"):"");
           }else{
             progressStatus.Text=new[]{"Downloading installer...","Download installer...","Descargando instalador...","Téléchargement de l’installateur...","Installationsprogramm wird heruntergeladen..."}[Index];
             progressDetails.Text=$"{mb:F1} MB   •   {speed:F1} MB/s";
           }
         }
       }
       cancelButton.IsEnabled=false;
       progressBar.IsIndeterminate=true;
       progressStatus.Text=new[]{"Verifying SHA-256...","Verifica sicurezza SHA-256...","Verificando SHA-256...","Vérification SHA-256...","SHA-256 wird geprüft..."}[Index];
       progressDetails.Text=new[]{"Download complete. Verifying installer.","Download completato. Verifica dell'installer.","Descarga completa. Verificando instalador.","Téléchargement terminé. Vérification de l’installateur.","Download abgeschlossen. Installationsprogramm wird geprüft."}[Index];
       await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
       string actual;
       using(var input=File.OpenRead(partial)){
         var hash=await System.Security.Cryptography.SHA256.HashDataAsync(input);
         actual=Convert.ToHexString(hash);
       }
       if(!string.Equals(actual,sha256,StringComparison.OrdinalIgnoreCase))
         throw new InvalidDataException("Installer SHA-256 verification failed.");
       File.Move(partial,installer,true);
       await CompleteNeonProgress(progressBar);
       progressStatus.Text=new[]{"Launching installer...","Avvio installazione...","Iniciando instalación...","Lancement de l’installation...","Installation wird gestartet..."}[Index];
       await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
       Process.Start(new ProcessStartInfo(installer){UseShellExecute=true,WorkingDirectory=updateDir});
       allowExit=true;Application.Current.Shutdown();
     }catch(OperationCanceledException){
       try{if(File.Exists(partial))File.Delete(partial);}catch{}
       StatusText.Text=new[]{"Download cancelled","Download annullato","Descarga cancelada","Téléchargement annulé","Download abgebrochen"}[Index];
     }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);
       try{if(File.Exists(partial))File.Delete(partial);}catch{}
       NeonDialog.Show(this,(new[]{"Update not completed: ","Aggiornamento non completato: ","Actualización incompleta: ","Mise à jour incomplète : ","Update nicht abgeschlossen: "}[Index])+ex.Message,"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Warning);
     }finally{
       // Allow programmatic closure after cancellation, error, or successful installation.
       cancelButton.IsEnabled=false;
       progressWindow.Close();
       hubUpdateInProgress=false;
       UpdatesButton.IsEnabled=true;
       StatusText.Text=T("ready");
     }
   }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);if(interactive)NeonDialog.Show(this,(new[]{"Could not check GitHub: ","Impossibile controllare GitHub: ","No se pudo consultar GitHub: ","Impossible de vérifier GitHub : ","GitHub konnte nicht geprüft werden: "}[Index])+ex.Message,"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Warning);}
 }
 private void OpenFolder_Click(object sender,RoutedEventArgs e){var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),"VST3");if(Directory.Exists(path))Process.Start(new ProcessStartInfo{FileName=path,UseShellExecute=true});else NeonDialog.Show(T("missingfolder")+path);}

 private static readonly string[] MeterImportLabels={"IMPORT EXE","IMPORTA EXE","IMPORTAR EXE","IMPORTER EXE","EXE IMPORTIEREN"};
 private static readonly string[] MeterLaunchLabels={"LAUNCH","AVVIA","ABRIR","LANCER","STARTEN"};
 private static readonly string[] MeterRemoveLabels={"REMOVE","RIMUOVI","ELIMINAR","SUPPRIMER","ENTFERNEN"};
 private static readonly string[] MeterMissingLabels={"METER X ready to install","METER X pronto da installare","METER X no importado","METER X non importé","METER X nicht importiert"};
 private static readonly string[] MeterInstalledLabels={"Portable EXE imported — ready to launch","EXE portable importato — pronto per l'avvio","EXE portable importado — listo","EXE portable importé — prêt","Portable EXE importiert — bereit"};
 private string MeterText(string state)=>state=="installed"?MeterInstalledLabels[Index]:MeterMissingLabels[Index];
 private string MeterExePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","FXHub","MeterX","DJ RUSSO METER X.exe");

 private bool IsShellProduct(string id)=>id=="sidechain-x" || id=="reverse-fx" || id=="stutter-fx";
 // Animate only the interacted card; do not rebuild all fifteen WPF cards on selection.
 private void ProductCard_MouseEnter(object sender,System.Windows.Input.MouseEventArgs e){
  if(sender is FrameworkElement card) BounceProductCard(card,false);
 }
 private void BounceProductCard(FrameworkElement card,bool clicked){
  using var trace=HubPerformanceTrace.Measure("card.bounce.schedule");
  if(!GraphicsActive || GraphicsProfile==0 || GlassModal.IsBlurred(this))return;
  if(card.RenderTransform is not TranslateTransform motion || motion.IsFrozen){
   motion=new TranslateTransform();card.RenderTransform=motion;
  }
  var animation=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
  animation.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
  animation.KeyFrames.Add(new EasingDoubleKeyFrame(clicked?-5:-4,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(115)),new SineEase{EasingMode=EasingMode.EaseOut}));
  animation.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(225)),new SineEase{EasingMode=EasingMode.EaseInOut}));
  animation.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(360)),new SineEase{EasingMode=EasingMode.EaseOut}));
  Timeline.SetDesiredFrameRate(animation,GraphicsProfile==2?60:30);
  motion.BeginAnimation(TranslateTransform.YProperty,animation,HandoffBehavior.SnapshotAndReplace);
 }
 private void ProductCard_Click(object sender,System.Windows.Input.MouseButtonEventArgs e){
  if(NotifyBusyIfNeeded())return;
  if(sender is FrameworkElement el && el.DataContext is PluginCard card){
   bool changed=selectedProductId!=card.Id;
   selectedProductId=card.Id;
   foreach(var visible in catalogCards) visible.IsSelected=visible.Id==selectedProductId;
   BounceProductCard(el,true);
   if(changed){ProductDetailsScroll.ScrollToTop();UpdateSelectedProductPanel();}
  }
 }
 private bool VstConflict(string id)=>id=="reverb-x"?ReverbInstaller.GetState() is ReverbInstaller.State.Conflict or ReverbInstaller.State.ModifiedManaged:id=="delay-x"?DelayInstaller.GetState() is DelayInstaller.State.Conflict or DelayInstaller.State.ModifiedManaged:id=="compressor-x"?CompressorInstaller.GetState() is CompressorInstaller.State.Conflict or CompressorInstaller.State.ModifiedManaged:id=="eq-x"?EqInstaller.GetState() is EqInstaller.State.Conflict or EqInstaller.State.ModifiedManaged:id=="drive-x"?DriveInstaller.GetState() is DriveInstaller.State.Conflict or DriveInstaller.State.ModifiedManaged:id=="stereo-x"?StereoInstaller.GetState() is StereoInstaller.State.Conflict or StereoInstaller.State.ModifiedManaged:id=="auto-master-x"?AutoMasterInstaller.GetState() is AutoMasterInstaller.State.Conflict or AutoMasterInstaller.State.ModifiedManaged:id=="transient-x"?TransientInstaller.GetState() is TransientInstaller.State.Conflict or TransientInstaller.State.ModifiedManaged:id=="pitch-x"?PitchInstaller.GetState() is PitchInstaller.State.Conflict or PitchInstaller.State.ModifiedManaged:IsShellProduct(id) && ShellInstaller.GetState() is ShellInstaller.State.Conflict or ShellInstaller.State.ModifiedManaged;
 private bool VstExternal(string id)=>id=="reverb-x"?ReverbInstaller.GetState()==ReverbInstaller.State.ExternalSameBinary:id=="delay-x"?DelayInstaller.GetState()==DelayInstaller.State.ExternalSameBinary:id=="compressor-x"?CompressorInstaller.GetState()==CompressorInstaller.State.ExternalSameBinary:id=="eq-x"?EqInstaller.GetState()==EqInstaller.State.ExternalSameBinary:id=="drive-x"?DriveInstaller.GetState()==DriveInstaller.State.ExternalSameBinary:id=="stereo-x"?StereoInstaller.GetState()==StereoInstaller.State.ExternalSameBinary:id=="auto-master-x"?AutoMasterInstaller.GetState()==AutoMasterInstaller.State.ExternalSameBinary:id=="transient-x"?TransientInstaller.GetState()==TransientInstaller.State.ExternalSameBinary:id=="pitch-x"?PitchInstaller.GetState()==PitchInstaller.State.ExternalSameBinary:IsShellProduct(id) && ShellInstaller.GetState()==ShellInstaller.State.ExternalSameBinary;
 private string ConflictLabel=>new[]{"VST3 conflict","Conflitto VST3","Conflicto VST3","Conflit VST3","VST3-Konflikt"}[Index];
 private string ExternalLabel=>new[]{"Installed externally","Installato esternamente","Instalado externamente","Installé séparément","Extern installiert"}[Index];
 private void ResolveVstConflict(){
  var message=new[]{
   "A different or modified VST3 already exists. Close your DAW, back up the existing plugin and move it outside the VST3 folder before retrying. No files will be changed automatically. Open the VST3 folder?",
   "È presente un VST3 differente o modificato. Chiudi la DAW, salva una copia del plugin e spostalo fuori dalla cartella VST3 prima di riprovare. Nessun file verrà modificato automaticamente. Aprire la cartella VST3?",
   "Existe un VST3 diferente o modificado. Cierra la DAW, guarda una copia y mueve el plugin fuera de la carpeta VST3 antes de reintentar. No se modificarán archivos automáticamente. ¿Abrir la carpeta VST3?",
   "Un VST3 différent ou modifié existe. Fermez la STAN, sauvegardez le plugin et déplacez-le hors du dossier VST3 avant de réessayer. Aucun fichier ne sera modifié automatiquement. Ouvrir le dossier VST3 ?",
   "Eine andere oder geänderte VST3-Datei ist vorhanden. DAW schließen, Plugin sichern und vor erneutem Versuch aus dem VST3-Ordner verschieben. Keine Dateien werden automatisch geändert. VST3-Ordner öffnen?"
  }[Index];
  if(NeonDialog.Show(this,message+"\n\n"+VstDir,ConflictLabel,MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes){
   try{Process.Start(new ProcessStartInfo(VstDir){UseShellExecute=true});}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);NeonDialog.Show(this,ex.Message,ConflictLabel);}
  }
 }
 private void UpdateSelectedProductPanel(){
  using var trace=HubPerformanceTrace.Measure("product.detail.refresh");
  var fx=plugins.FirstOrDefault(p=>p.id==selectedProductId);
  if(fx==null){selectedProductId="meter-x";fx=plugins.FirstOrDefault(p=>p.id=="meter-x");}
  if(fx==null)return;
  RefreshSelectedSize(fx.id);
  RefreshProductReleaseNotes(fx.id);
  VocalGearButton.Visibility=Visibility.Collapsed;if(vocalGearPopup!=null)vocalGearPopup.IsOpen=false;
  if(fx.id=="vocal-remover-x"&&HubBuildIdentity.IsTest){UpdateVocalPreviewPanel(fx.name);return;}
  VocalComponents.Visibility=Visibility.Collapsed;VocalImportButton.Visibility=Visibility.Collapsed;
  RefreshProductFolder();
  MeterPanelInstallButton.ContentTemplate=MeterPanelRemoveButton.ContentTemplate=MeterPanelLaunchButton.ContentTemplate=null;
  MeterPanelInstallButton.Visibility=Visibility.Visible;
  PluginUpdatesButton.Visibility=Visibility.Visible;
  bool meter=fx.id=="meter-x",shell=IsShellProduct(fx.id),reverb=fx.id=="reverb-x",delay=fx.id=="delay-x",compressor=fx.id=="compressor-x",equalizer=fx.id=="eq-x",drive=fx.id=="drive-x",stereo=fx.id=="stereo-x",autoMaster=fx.id=="auto-master-x",transient=fx.id=="transient-x",pitchTool=fx.id=="pitch-x";
  var shellState=ShellInstaller.GetState();
  bool installed=meter?File.Exists(MeterExePath):reverb ? ReverbInstaller.GetState() is ReverbInstaller.State.Managed or ReverbInstaller.State.ExternalSameBinary : delay ? DelayInstaller.GetState() is DelayInstaller.State.Managed or DelayInstaller.State.ExternalSameBinary : compressor ? CompressorInstaller.GetState() is CompressorInstaller.State.Managed or CompressorInstaller.State.ExternalSameBinary :equalizer ? EqInstaller.GetState() is EqInstaller.State.Managed or EqInstaller.State.ExternalSameBinary :drive ? DriveInstaller.GetState() is DriveInstaller.State.Managed or DriveInstaller.State.ExternalSameBinary :stereo ? StereoInstaller.GetState() is StereoInstaller.State.Managed or StereoInstaller.State.ExternalSameBinary :autoMaster ? AutoMasterInstaller.GetState() is AutoMasterInstaller.State.Managed or AutoMasterInstaller.State.ExternalSameBinary : transient ? TransientInstaller.GetState() is TransientInstaller.State.Managed or TransientInstaller.State.ExternalSameBinary :pitchTool ? PitchInstaller.GetState() is PitchInstaller.State.Managed or PitchInstaller.State.ExternalSameBinary : shell && shellState is ShellInstaller.State.Managed or ShellInstaller.State.ExternalSameBinary;
  ProductPanelTitle.Text=fx.name;
  var manualTip=T2("Open product guide","Apri guida del plugin","Abrir guía del producto","Ouvrir le guide du produit","Produktanleitung öffnen");
  ProductGuideButton.ToolTip=manualTip;
  System.Windows.Automation.AutomationProperties.SetName(ProductGuideButton,manualTip);
  ProductGuideButton.Visibility=fx.status=="Planned"?Visibility.Collapsed:Visibility.Visible;
  var productAsset=Asset(fx.id switch{"sidechain-x"=>"sidechain","reverse-fx"=>theme=="light"?"reverse_light":"reverse","stutter-fx"=>"stutter","reverb-x"=>"logo-reverb-x","delay-x"=>"logo-delay-x","compressor-x"=>"logo-compressor-x",_=>fx.id});
  var comingSoon=fx.id!="synth-x"&&!meter && !shell && !reverb && !delay && !compressor && !equalizer && !drive && !stereo && !autoMaster && !transient && !pitchTool;
  PluginDownloadButton.Visibility=comingSoon?Visibility.Collapsed:Visibility.Visible;
  PluginDownloadButton.IsEnabled=!pluginDownloadInProgress && !hubUpdateInProgress;
  UpdatePluginDownloadStop();
  PluginDownloadButton.Content=pluginDownloadInProgress?new[]{"DOWNLOADING…","DOWNLOAD IN CORSO…","DESCARGANDO…","TÉLÉCHARGEMENT…","DOWNLOAD LÄUFT…"}[Index]:new[]{"DOWNLOAD PACKAGE","SCARICA PACCHETTO","DESCARGAR PAQUETE","TÉLÉCHARGER LE PAQUET","PAKET HERUNTERLADEN"}[Index];
  PluginDownloadButton.ToolTip=new[]{"Download verified file only; does not install or overwrite.","Scarica il file verificato, senza installare o sovrascrivere.","Descarga el archivo verificado sin instalar ni sobrescribir.","Télécharge le fichier vérifié sans installer ni écraser.","Geprüfte Datei herunterladen, ohne Installation oder Überschreiben."}[Index];
  // Use the same cached transparent-pixel crop already used in the catalog.
  // This keeps the artwork itself legible, not merely its oversized PNG canvas.
  ProductPanelLogo.Source=(comingSoon||fx.id=="synth-x")?CardLogo(fx.id,productAsset,true):productAsset;
  ProductPanelLogo.Height=comingSoon?216:132;
  ProductPanelLogo.Visibility=productAsset==null?Visibility.Collapsed:Visibility.Visible;
  ProductPanelLogo.Width=comingSoon?240:double.NaN;
  ProductPanelLogo.Stretch=Stretch.Uniform;
  ProductPanelVersion.Text=meter?VersionDisplay("meter-x")+" • NEON GHOST":shell?VersionDisplay("fx-shell"):reverb?VersionDisplay("reverb-x")+" • NEON GHOST":delay?VersionDisplay("delay-x")+" • NEON GHOST":compressor?VersionDisplay("compressor-x")+" • NEON GHOST":equalizer?VersionDisplay("eq-x")+" • NEON GHOST":drive?VersionDisplay("drive-x")+" • NEON GHOST":stereo?VersionDisplay("stereo-x")+" • NEON GHOST":autoMaster?VersionDisplay("auto-master-x")+" • NEON GHOST":transient?VersionDisplay("transient-x")+" • NEON GHOST":pitchTool?VersionDisplay("pitch-x")+" • NEON GHOST":new[]{"COMING SOON","IN ARRIVO","PRÓXIMAMENTE","À VENIR","DEMNÄCHST"}[Index];
  ProductPanelDescription.Text=meter?
    "Spectrum · Waveform · Spectrogram · Loudness · Peak/RMS · Vectorscope · Frequency Bands · Correlation":
    shell?(new[]{"This effect is part of the FX SHELL VST3 package. Installing it installs all three effects.","Questo effetto è incluso nel pacchetto FX SHELL VST3. L'installazione riguarda tutti e tre gli effetti.","Este efecto pertenece al paquete FX SHELL VST3. Se instalan los tres efectos.","Cet effet fait partie du paquet FX SHELL VST3. Les trois effets sont installés ensemble.","Dieser Effekt gehört zum FX SHELL VST3-Paket. Alle drei Effekte werden installiert."}[Index]):
    reverb?(new[]{"Neon Ghost reverb v1.3 with presets, stereo meters and FL Studio automation.","Riverbero Neon Ghost v1.3 con preset, meter stereo e automazioni FL Studio.","Reverberación Neon Ghost v1.3 con presets, medidores estéreo y automatización en FL Studio.","Réverbération Neon Ghost v1.3 avec presets, vu-mètres stéréo et automation FL Studio.","Neon Ghost Hall v1.3 mit Presets, Stereo-Pegeln und FL-Studio-Automation."}[Index]):delay?new[]{"Neon Ghost delay v1.3 with tempo sync, presets, stereo meters and FL Studio automation.","Delay Neon Ghost v1.3 con sincronizzazione BPM, preset, meter stereo e automazioni FL Studio.","Delay Neon Ghost v1.3 con sincronización BPM, presets, medidores estéreo y automatización en FL Studio.","Delay Neon Ghost v1.3 avec synchronisation BPM, presets, vu-mètres stéréo et automation FL Studio.","Neon Ghost Delay v1.3 mit BPM-Synchronisation, Presets, Stereo-Pegeln und FL-Studio-Automation."}[Index]:compressor?new[]{"Neon Ghost compressor v2.2 with 60 presets, dynamic curve, Plasma Energy and advanced dynamics.","Compressore Neon Ghost v2.2 con 60 preset, curva dinamica, Plasma Energy e dinamica avanzata.","Compresor Neon Ghost v2.2 con 60 presets, curva dinámica, Plasma Energy y dinámica avanzada.","Compresseur Neon Ghost v2.2 avec 60 presets, courbe dynamique, Plasma Energy et dynamique avancée.","Neon Ghost Kompressor v2.2 mit 60 Presets, dynamischer Kurve, Plasma Energy und erweiterter Dynamik."}[Index]:equalizer?new[]{"Neon Ghost 16-band dynamic EQ with 48 presets, band solo and auto gain.","EQ dinamico Neon Ghost a 16 bande, 48 preset, solo banda e auto gain.","EQ dinámico Neon Ghost de 16 bandas, 48 presets, solo de banda y ganancia automática.","EQ dynamique Neon Ghost à 16 bandes, 48 presets, solo de bande et gain automatique.","Dynamischer Neon Ghost EQ mit 16 Bändern, 48 Presets, Band-Solo und Auto-Gain."}[Index]:drive?new[]{"Neon Ghost saturation with six algorithms, 48 presets and live spectrum.","Saturazione Neon Ghost con sei algoritmi, 48 preset e spettro in tempo reale.","Saturación Neon Ghost con seis algoritmos, 48 presets y espectro en tiempo real.","Saturation Neon Ghost avec six algorithmes, 48 presets et spectre en temps réel.","Neon Ghost Sättigung mit sechs Algorithmen, 48 Presets und Live-Spektrum."}[Index]:stereo?new[]{"Stereo imaging, width and balance, phase monitoring and FL Studio automation.","Imaging stereo, larghezza e bilanciamento, monitor di fase e automazioni FL Studio.","Imagen estéreo, anchura y balance, monitor de fase y automatización FL Studio.","Image stéréo, largeur et balance, contrôle de phase et automation FL Studio.","Stereo-Imaging, Breite und Balance, Phasenmonitor und FL-Studio-Automation."}[Index]:autoMaster?new[]{"Automatic mastering, seven-band adaptive EQ, reference matching and live audio analysis.","Mastering automatico, EQ adattivo a sette bande, confronto con riferimento e analisi audio in tempo reale.","Masterización automática, EQ adaptativo de siete bandas, referencia y análisis en directo.","Mastering automatique, EQ adaptatif à sept bandes, référence et analyse en temps réel.","Automatisches Mastering, adaptiver Siebenband-EQ, Referenzabgleich und Live-Analyse."}[Index]:transient?new[]{"Multiband transient shaper, 64 presets, smart detection and live waveform.","Transient shaper multibanda, 64 preset, rilevamento intelligente e forma d’onda in tempo reale.","Procesador de transitorios multibanda, 64 presets, detección inteligente y forma de onda en directo.","Processeur de transitoires multibande, 64 presets, détection intelligente et forme d’onde en temps réel.","Multiband-Transienten-Shaper, 64 Presets, intelligente Erkennung und Live-Wellenform."}[Index]:pitchTool?new[]{"Vocal pitch correction, Auto Correct, Graph Editor, formants and harmonies; 100 presets.","Correzione vocale, Auto Correct, Graph Editor, formanti e armonie; 100 preset.","Corrección vocal, Auto Correct, editor gráfico, formantes y armonías; 100 presets.","Correction vocale, Auto Correct, éditeur graphique, formants et harmonies ; 100 presets.","Gesangskorrektur, Auto Correct, Graph-Editor, Formanten und Harmonien; 100 Presets."}[Index]:(new[]{"Plugin in development. No installable package bundled.","Plugin in sviluppo. Nessun file installabile incluso.","Plugin en desarrollo. No incluye paquete instalable.","Plugin en développement. Aucun paquet installable inclus.","Plugin in Entwicklung. Kein installierbares Paket enthalten."}[Index]);
  if(fx.status=="Planned"){
   string? scope=fx.id switch{
    "limiter-x"=>T2("True peak limiting, lookahead and loudness.","Limiting True Peak, lookahead e loudness.","Limitación True Peak, lookahead y sonoridad.","Limitation True Peak, lookahead et sonie.","True-Peak-Limiter, Lookahead und Lautheit."),
    "de-esser-x"=>T2("Selective sibilance reduction.","Riduzione selettiva delle sibilanti.","Reducción selectiva de sibilancias.","Réduction sélective des sifflantes.","Selektive Reduktion von Zischlauten."),
    "clipper-x"=>T2("Soft/hard clipping and oversampling.","Soft/hard clipping e oversampling.","Clipping suave/duro y sobremuestreo.","Clipping doux/dur et suréchantillonnage.","Soft-/Hard-Clipping und Oversampling."),
    "multiband-x"=>T2("Multiband dynamics and adjustable crossovers.","Dinamica multibanda e crossover regolabili.","Dinámica multibanda y cruces ajustables.","Dynamique multibande et filtres de séparation réglables.","Multiband-Dynamik und einstellbare Frequenzweichen."),
    "modulation-x"=>T2("Chorus, flanger, phaser, tremolo and vibrato.","Chorus, flanger, phaser, tremolo e vibrato.","Chorus, flanger, phaser, trémolo y vibrato.","Chorus, flanger, phaser, trémolo et vibrato.","Chorus, Flanger, Phaser, Tremolo und Vibrato."),
    "denoise-x"=>T2("Noise reduction and audio restoration.","Riduzione del rumore e restauro audio.","Reducción de ruido y restauración de audio.","Réduction du bruit et restauration audio.","Rauschminderung und Audiorestaurierung."),
    "gate-x"=>T2("Noise gate and expander.","Noise gate ed expander.","Puerta de ruido y expansor.","Noise gate et expandeur.","Noise Gate und Expander."),
    "glitch-x"=>T2("Rhythmic glitch, bitcrusher and tape stop.","Glitch ritmico, bitcrusher e tape stop.","Glitch rítmico, bitcrusher y tape stop.","Glitch rythmique, bitcrusher et tape stop.","Rhythmischer Glitch, Bitcrusher und Tape Stop."),
    "kick-x"=>T2("Kick synthesis, layers and sound shaping.","Sintesi kick, layer e modellazione del suono.","Síntesis de bombos, capas y modelado.","Synthèse de kicks, couches et façonnage sonore.","Kick-Synthese, Layer und Klangformung."),
    "filter-x"=>T2("Multimode filters and tempo-synced modulation.","Filtri multimodo e modulazione sincronizzata.","Filtros multimodo y modulación sincronizada.","Filtres multimodes et modulation synchronisée.","Multimode-Filter und temposynchrone Modulation."),
    "exciter-x"=>T2("Selective harmonic enhancement.","Arricchimento armonico selettivo.","Realce armónico selectivo.","Enrichissement harmonique sélectif.","Selektive harmonische Anreicherung."),
    "sampler-x"=>T2("Sample import, mapping, slicing and looping.","Importazione campioni, mapping, slicing e loop.","Importación, mapeo, slicing y bucles de muestras.","Importation, mapping, découpage et boucles d’échantillons.","Sample-Import, Mapping, Slicing und Loops."),
    "morph-x"=>T2("Sound morphing and spectral transformation.","Morphing sonoro e trasformazione spettrale.","Morphing sonoro y transformación espectral.","Morphing sonore et transformation spectrale.","Sound-Morphing und spektrale Transformation."),
    "reference-x"=>T2("Level-matched reference comparison and mix analysis.","Confronto con riferimenti a volume compensato e analisi mix.","Comparación de referencias con nivel compensado y análisis de mezcla.","Comparaison de références à niveau égal et analyse du mix.","Pegelangepasster Referenzvergleich und Mixanalyse."),
    "vocal-chain-x"=>T2("Adaptive automatic vocal mixing and processing chain.","Mix vocale automatico adattivo e catena di trattamento.","Mezcla vocal automática adaptativa y cadena de procesamiento.","Mixage vocal automatique adaptatif et chaîne de traitement.","Adaptives automatisches Vocal-Mixing und Effektkette."),
    _=>null};
   if(scope!=null)ProductPanelDescription.Text=scope+"\n\n"+T2("Planned product — not available for download.","Prodotto in arrivo — non ancora scaricabile.","Producto previsto — aún no disponible.","Produit prévu — pas encore disponible.","Geplantes Produkt — noch nicht verfügbar.");
  }

  MeterPanelInstallButton.Content=meter?(new[]{"INSTALL METER X","INSTALLA METER X","INSTALAR METER X","INSTALLER METER X","METER X INSTALLIEREN"}[Index]):shell?(new[]{"INSTALL FX SHELL","INSTALLA FX SHELL","INSTALAR FX SHELL","INSTALLER FX SHELL","FX SHELL INSTALLIEREN"}[Index]):reverb?(new[]{"INSTALL REVERB X","INSTALLA REVERB X","INSTALAR REVERB X","INSTALLER REVERB X","REVERB X INSTALLIEREN"}[Index]):delay?new[]{"INSTALL DELAY X","INSTALLA DELAY X","INSTALAR DELAY X","INSTALLER DELAY X","DELAY X INSTALLIEREN"}[Index]:compressor?new[]{"INSTALL COMPRESSOR X","INSTALLA COMPRESSOR X","INSTALAR COMPRESSOR X","INSTALLER COMPRESSOR X","COMPRESSOR X INSTALLIEREN"}[Index]:equalizer?new[]{"INSTALL EQ X","INSTALLA EQ X","INSTALAR EQ X","INSTALLER EQ X","EQ X INSTALLIEREN"}[Index]:drive?new[]{"INSTALL DRIVE X","INSTALLA DRIVE X","INSTALAR DRIVE X","INSTALLER DRIVE X","DRIVE X INSTALLIEREN"}[Index]:stereo?new[]{"INSTALL STEREO X","INSTALLA STEREO X","INSTALAR STEREO X","INSTALLER STEREO X","STEREO X INSTALLIEREN"}[Index]:autoMaster?new[]{"INSTALL AUTO MASTER X","INSTALLA AUTO MASTER X","INSTALAR AUTO MASTER X","INSTALLER AUTO MASTER X","AUTO MASTER X INSTALLIEREN"}[Index]:transient?new[]{"INSTALL TRANSIENT X","INSTALLA TRANSIENT X","INSTALAR TRANSIENT X","INSTALLER TRANSIENT X","TRANSIENT X INSTALLIEREN"}[Index]:pitchTool?new[]{"INSTALL PITCH X","INSTALLA PITCH X","INSTALAR PITCH X","INSTALLER PITCH X","PITCH X INSTALLIEREN"}[Index]:(new[]{"COMING SOON","IN ARRIVO","PRÓXIMAMENTE","À VENIR","DEMNÄCHST"}[Index]);
  MeterPanelRemoveButton.Content=meter?(new[]{"REMOVE METER X","RIMUOVI METER X","ELIMINAR METER X","SUPPRIMER METER X","METER X ENTFERNEN"}[Index]):reverb?(new[]{"REMOVE REVERB X","RIMUOVI REVERB X","ELIMINAR REVERB X","SUPPRIMER REVERB X","REVERB X ENTFERNEN"}[Index]):delay?new[]{"REMOVE DELAY X","RIMUOVI DELAY X","ELIMINAR DELAY X","SUPPRIMER DELAY X","DELAY X ENTFERNEN"}[Index]:compressor?new[]{"REMOVE COMPRESSOR X","RIMUOVI COMPRESSOR X","ELIMINAR COMPRESSOR X","SUPPRIMER COMPRESSOR X","COMPRESSOR X ENTFERNEN"}[Index]:equalizer?new[]{"REMOVE EQ X","RIMUOVI EQ X","ELIMINAR EQ X","SUPPRIMER EQ X","EQ X ENTFERNEN"}[Index]:drive?new[]{"REMOVE DRIVE X","RIMUOVI DRIVE X","ELIMINAR DRIVE X","SUPPRIMER DRIVE X","DRIVE X ENTFERNEN"}[Index]:stereo?new[]{"REMOVE STEREO X","RIMUOVI STEREO X","ELIMINAR STEREO X","SUPPRIMER STEREO X","STEREO X ENTFERNEN"}[Index]:autoMaster?new[]{"REMOVE AUTO MASTER X","RIMUOVI AUTO MASTER X","ELIMINAR AUTO MASTER X","SUPPRIMER AUTO MASTER X","AUTO MASTER X ENTFERNEN"}[Index]:transient?new[]{"REMOVE TRANSIENT X","RIMUOVI TRANSIENT X","ELIMINAR TRANSIENT X","SUPPRIMER TRANSIENT X","TRANSIENT X ENTFERNEN"}[Index]:pitchTool?new[]{"REMOVE PITCH X","RIMUOVI PITCH X","ELIMINAR PITCH X","SUPPRIMER PITCH X","PITCH X ENTFERNEN"}[Index]:(new[]{"REMOVE FX SHELL","RIMUOVI FX SHELL","ELIMINAR FX SHELL","SUPPRIMER FX SHELL","FX SHELL ENTFERNEN"}[Index]);
  MeterPanelLaunchButton.Content=new[]{"▶  LAUNCH","▶  AVVIA","▶  INICIAR","▶  LANCER","▶  STARTEN"}[Index];
  MeterPanelInstallButton.IsEnabled=meter?(!installed && File.Exists(BundledMeterPath)):shell?(shellState==ShellInstaller.State.Missing && UiPayload(ShellInstaller.PayloadPath,ShellInstaller.HasExpectedPayload)):reverb?(ReverbInstaller.GetState()==ReverbInstaller.State.Missing && UiPayload(ReverbInstaller.PayloadPath,ReverbInstaller.HasExpectedPayload)):delay?(DelayInstaller.GetState()==DelayInstaller.State.Missing && UiPayload(DelayInstaller.PayloadPath,DelayInstaller.HasExpectedPayload)):compressor?(CompressorInstaller.GetState()==CompressorInstaller.State.Missing && UiPayload(CompressorInstaller.PayloadPath,CompressorInstaller.HasExpectedPayload)):equalizer?(EqInstaller.GetState()==EqInstaller.State.Missing && UiPayload(EqInstaller.PayloadPath,EqInstaller.HasExpectedPayload)):drive?(DriveInstaller.GetState()==DriveInstaller.State.Missing && UiPayload(DriveInstaller.PayloadPath,DriveInstaller.HasExpectedPayload)):stereo?(StereoInstaller.GetState()==StereoInstaller.State.Missing && UiPayload(StereoInstaller.PayloadPath,StereoInstaller.HasExpectedPayload)):autoMaster?(AutoMasterInstaller.GetState()==AutoMasterInstaller.State.Missing && UiPayload(AutoMasterInstaller.PayloadPath,AutoMasterInstaller.HasExpectedPayload)):transient?(TransientInstaller.GetState()==TransientInstaller.State.Missing && UiPayload(TransientInstaller.PayloadPath,TransientInstaller.HasExpectedPayload)):pitchTool?(PitchInstaller.GetState()==PitchInstaller.State.Missing && UiPayload(PitchInstaller.PayloadPath,PitchInstaller.HasExpectedPayload)):false;
  if(VstConflict(fx.id)){
   MeterPanelInstallButton.Content=new[]{"RESOLVE CONFLICT","RISOLVI CONFLITTO","RESOLVER CONFLICTO","RÉSOUDRE LE CONFLIT","KONFLIKT LÖSEN"}[Index];
   MeterPanelInstallButton.IsEnabled=true;
  }
  MeterPanelRemoveButton.IsEnabled=meter?installed:reverb?ReverbInstaller.GetState()==ReverbInstaller.State.Managed:delay?DelayInstaller.GetState()==DelayInstaller.State.Managed:compressor?CompressorInstaller.GetState()==CompressorInstaller.State.Managed:equalizer?EqInstaller.GetState()==EqInstaller.State.Managed:drive?DriveInstaller.GetState()==DriveInstaller.State.Managed:stereo?StereoInstaller.GetState()==StereoInstaller.State.Managed:autoMaster?AutoMasterInstaller.GetState()==AutoMasterInstaller.State.Managed:transient?TransientInstaller.GetState()==TransientInstaller.State.Managed:pitchTool?PitchInstaller.GetState()==PitchInstaller.State.Managed:shell && shellState==ShellInstaller.State.Managed;
  MeterPanelLaunchButton.Visibility=meter?Visibility.Visible:Visibility.Collapsed;
  MeterPanelLaunchButton.IsEnabled=meter && installed;
  MeterPanelRemoveButton.Visibility=meter||shell||reverb||delay||compressor||equalizer||drive||stereo||autoMaster||transient||pitchTool?Visibility.Visible:Visibility.Collapsed;
  if(HubBuildIdentity.IsTest){MeterPanelInstallButton.IsEnabled=false;MeterPanelRemoveButton.IsEnabled=false;}
  MeterPanelState.Text=VstConflict(fx.id)?"⚠ "+ConflictLabel:VstExternal(fx.id)?"● "+ExternalLabel:installed?new[]{"● Installed","● Installato","● Instalado","● Installé","● Installiert"}[Index]:meter||shell||reverb||delay||compressor||equalizer||drive||stereo||autoMaster||transient||pitchTool?new[]{"○ Not installed","○ Non installato","○ No instalado","○ Non installé","○ Nicht installiert"}[Index]:new[]{"◌ Coming soon","◌ In arrivo","◌ Próximamente","◌ À venir","◌ Demnächst"}[Index];
  if(GenericRelease(fx.id) is { } modular)ApplyGenericPanel(modular,installed);
 }
 private bool pluginDownloadInProgress;
 private System.Threading.CancellationTokenSource? pluginDownloadCancellation;
 private bool pluginDownloadUserStopped;
 private bool pluginDownloadCanStop;
 private ModularPackageService.TransferControl? modularTransfer;
 private bool modularTransferPhase;
 private string? lastDownloadedFolder;
 private void UpdatePluginDownloadStop(){
  if(PluginDownloadStopButton==null)return;
  if(PluginDownloadPauseButton!=null){
   bool paused=modularTransfer?.IsPaused==true;
   PluginDownloadPauseButton.Visibility=pluginDownloadInProgress&&modularTransfer!=null&&pluginDownloadCanStop?Visibility.Visible:Visibility.Collapsed;
   PluginDownloadPauseButton.IsEnabled=!pluginDownloadUserStopped&&(paused||modularTransferPhase);
   PluginDownloadPauseButton.Content=paused?T2("RESUME","RIPRENDI","REANUDAR","REPRENDRE","FORTSETZEN"):T2("PAUSE","PAUSA","PAUSA","PAUSE","PAUSE");
   ApplyExtraActionIcon(PluginDownloadPauseButton,paused?"M5,3 L17,10 L5,17 Z":"M6,3 V17 M14,3 V17");
  }
  PluginDownloadStopButton.Visibility=pluginDownloadInProgress&&pluginDownloadCanStop?Visibility.Visible:Visibility.Collapsed;
  PluginDownloadStopButton.IsEnabled=pluginDownloadCanStop&&!pluginDownloadUserStopped;
  string label=pluginDownloadUserStopped?T2("STOPPING…","ARRESTO IN CORSO…","DETENIENDO…","ARRÊT EN COURS…","WIRD ABGEBROCHEN…"):T2("CANCEL","ANNULLA","CANCELAR","ANNULER","ABBRECHEN");
  PluginDownloadStopButton.Content=label;
  ApplyExtraActionIcon(PluginDownloadStopButton,"M4,4 L16,16 M16,4 L4,16");
  PluginDownloadStopButton.ToolTip=label;
  System.Windows.Automation.AutomationProperties.SetName(PluginDownloadStopButton,label);
  SyncEvolutionProgress();
 }
 private void PluginDownloadPause_Click(object sender,RoutedEventArgs e){
  var control=modularTransfer;
  if(control==null||!pluginDownloadCanStop||pluginDownloadUserStopped)return;
  if(control.IsPaused){control.Resume();InlineProgressStatus.Text=T2("Resuming…","Ripresa in corso…","Reanudando…","Reprise…","Fortsetzen…");}
  else if(control.Pause())InlineProgressStatus.Text=T2("Paused · saved progress","In pausa · avanzamento salvato","En pausa · progreso guardado","En pause · progression conservée","Pausiert · Fortschritt gespeichert");
  UpdatePluginDownloadStop();
 }
 private string? SelectedProductFolder(){
  if(selectedProductId=="vocal-remover-x"&&HubBuildIdentity.IsTest)return vocalPreviewFolder;
  if(GenericInstalledPath(selectedProductId) is { } installed)return Path.GetDirectoryName(installed);
  if(selectedProductId=="meter-x"&&File.Exists(MeterExePath))return Path.GetDirectoryName(MeterExePath);
  if(lastDownloadedFolder!=null&&Directory.Exists(lastDownloadedFolder))return lastDownloadedFolder;
  return null;
 }
 private void RefreshProductFolder(){
  if(ProductFolderButton==null)return;
  var path=SelectedProductFolder();
  ProductFolderButton.Visibility=!string.IsNullOrWhiteSpace(path)&&Directory.Exists(path)?Visibility.Visible:Visibility.Collapsed;
  ProductFolderButton.IsEnabled=!OperationBusy;
  ProductFolderButton.Content=T2("OPEN FOLDER","APRI CARTELLA","ABRIR CARPETA","OUVRIR LE DOSSIER","ORDNER ÖFFNEN");
  ProductFolderButton.ToolTip=path;
  ApplyExtraActionIcon(ProductFolderButton,"M2,5 H8 L10,7 H18 V17 H2 Z");
 }
 private void ProductFolder_Click(object sender,RoutedEventArgs e){
  try{var path=SelectedProductFolder();if(!string.IsNullOrWhiteSpace(path)&&Directory.Exists(path))Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
  catch(Exception ex){NeonDialog.Show(this,ex.Message,"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Warning);}
 }
 private void PluginDownloadStop_Click(object sender,RoutedEventArgs e){
  if(bulkBusy&&removalCommitActive&&bulkQueueCancellation!=null){bulkQueueCancellation.Cancel();InlineProgressStatus.Text=T2("Finishing current removal; remaining queue canceled.","Completamento rimozione corrente; coda restante annullata.","Finalizando eliminación; cola restante cancelada.","Fin de la suppression; file restante annulée.","Laufende Entfernung abschließen; Warteschlange abgebrochen.");UpdatePluginDownloadStop();return;}
  if(!pluginDownloadCanStop||pluginDownloadCancellation==null||pluginDownloadUserStopped)return;
  if(bulkBusy&&bulkQueueCancellation!=null){bulkQueueCancellation.Cancel();}
  pluginDownloadUserStopped=true;UpdatePluginDownloadStop();
  InlineProgressStatus.Text=T2("Cancel requested…","Annullamento richiesto…","Cancelación solicitada…","Annulation demandée…","Abbruch angefordert…");
  pluginDownloadCancellation.Cancel();
  modularTransfer?.Resume();
 }
 private async void PluginDownload_Click(object sender,RoutedEventArgs e){
  if(OperationBusy)return;
  string id=IsShellProduct(selectedProductId)?"fx-shell":selectedProductId;
  StartOperationFocus("download",id);
  pluginDownloadInProgress=true;pluginDownloadUserStopped=false;pluginDownloadCanStop=true;
  PluginDownloadButton.IsEnabled=false;UpdatePluginDownloadStop();
  PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.Value=0;
  PluginDownloadProgress.Visibility=Visibility.Visible;
  PluginDownloadProgress.IsIndeterminate=true;
  InlineProgressStatus.Text=T2("Preparing download…","Preparazione download…","Preparando descarga…","Préparation du téléchargement…","Download wird vorbereitet…");
  using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(3));
  pluginDownloadCancellation=timeout;
  try{
   var package=await PluginDownload.ResolveAsync(id,timeout.Token);
   timeout.Token.ThrowIfCancellationRequested();
   var dialog=new SaveFileDialog{
    FileName=package.FileName,
    DefaultExt=Path.GetExtension(package.FileName),
    Filter=Path.GetExtension(package.FileName)==".vst3"?"VST3 (*.vst3)|*.vst3":"EXE (*.exe)|*.exe",
    AddExtension=true, OverwritePrompt=false,
    InitialDirectory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),
    Title=new[]{"Save verified package","Salva pacchetto verificato","Guardar paquete verificado","Enregistrer le paquet vérifié","Geprüftes Paket speichern"}[Index]+" — v"+package.Version
   };
   using(var glass=GlassModal.Blur(GlassModal.CurrentOwner(this))){if(dialog.ShowDialog(GlassModal.CurrentOwner(this)??this)!=true)return;}
   timeout.Token.ThrowIfCancellationRequested();
   if(!Path.GetExtension(dialog.FileName).Equals(Path.GetExtension(package.FileName),StringComparison.OrdinalIgnoreCase))
    throw new IOException("Invalid file extension.");
   PluginDownloadProgress.IsIndeterminate=false;
   var progress=new Progress<PluginDownload.TransferProgress>(p=>{if(pluginDownloadInProgress&&pluginDownloadCanStop&&!pluginDownloadUserStopped&&ReferenceEquals(pluginDownloadCancellation,timeout)){PluginDownloadProgress.Value=p.Percent;ObserveOperationPhase(new ModularPackageService.ProgressInfo("download",package.FileName,(long)(package.Size*p.Percent/100d),package.Size,p.MiBPerSecond*1048576d));InlineProgressStatus.Text=p.Percent+"%   •   "+FormatTransferSize((long)(package.Size*p.Percent/100d))+" / "+FormatTransferSize(package.Size)+" · "+p.MiBPerSecond.ToString("F1")+" MB/s";}});
   await PluginDownload.DownloadAsync(package,dialog.FileName,progress,timeout.Token);
   lastDownloadedFolder=Path.GetDirectoryName(dialog.FileName);
   pluginDownloadCanStop=false;UpdatePluginDownloadStop();
   PluginDownloadProgress.Value=100;InlineProgressStatus.Text="100%";MarkTimingSuccess();await CompleteNeonProgress(PluginDownloadProgress);
   PluginDownloadProgress.Visibility=Visibility.Collapsed;
   NeonDialog.Show(this,new[]{"Download verified (SHA-256). No installed files changed.","Download verificato (SHA-256). Nessun file installato modificato.","Descarga verificada (SHA-256). No se modificaron archivos instalados.","Téléchargement vérifié (SHA-256). Aucun fichier installé modifié.","Download geprüft (SHA-256). Keine installierten Dateien geändert."}[Index]+"\n\n"+dialog.FileName,"DJ RUSSO FX HUB");
  }catch(OperationCanceledException) when(pluginDownloadUserStopped){
   pluginDownloadCanStop=false;UpdatePluginDownloadStop();
   PluginDownloadProgress.Visibility=Visibility.Collapsed;
   NeonDialog.Show(this,T2("Download stopped. No installed files changed.","Download fermato. Nessun file installato modificato.","Descarga detenida. No se modificaron archivos instalados.","Téléchargement arrêté. Aucun fichier installé modifié.","Download gestoppt. Keine installierten Dateien geändert."),"DJ RUSSO FX HUB");
  }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);
   NeonDialog.Show(this,new[]{"Download failed: ","Download non riuscito: ","Error de descarga: ","Échec du téléchargement : ","Download fehlgeschlagen: "}[Index]+ex.Message,"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Warning);
  }finally{
   pluginDownloadInProgress=false;pluginDownloadCanStop=false;pluginDownloadCancellation=null;pluginDownloadUserStopped=false;UpdatePluginDownloadStop();
   PluginDownloadProgress.Visibility=Visibility.Collapsed;
   PluginDownloadProgress.IsIndeterminate=false;
   UpdateSelectedProductPanel();
  }
 }
 private async void CheckPluginUpdates_Click(object sender,RoutedEventArgs e){
   if(OperationBusy)return;
   if(HubBuildIdentity.IsTest){await CheckEvolutionPluginUpdatesAsync();return;}
   pluginCheckBusy=true;PluginDownloadProgress.ResetAppearance();PluginDownloadProgress.IsIndeterminate=true;PluginDownloadProgress.Visibility=Visibility.Visible;
   InlineProgressStatus.Text=T2("Checking catalog…","Controllo catalogo…","Consultando catálogo…","Vérification du catalogue…","Katalog wird geprüft…");
   PluginUpdatesButton.IsEnabled=false;
   try{
     var id=selectedProductId;
     var packageId=IsShellProduct(id)?"fx-shell":id;
     var installed=packageId=="fx-shell"
       ? ShellInstaller.GetState() is ShellInstaller.State.Managed or ShellInstaller.State.ExternalSameBinary
       : packageId=="reverb-x" ? ReverbInstaller.GetState() is ReverbInstaller.State.Managed or ReverbInstaller.State.ExternalSameBinary : packageId=="delay-x" ? DelayInstaller.GetState() is DelayInstaller.State.Managed or DelayInstaller.State.ExternalSameBinary : packageId=="compressor-x" ? CompressorInstaller.GetState() is CompressorInstaller.State.Managed or CompressorInstaller.State.ExternalSameBinary :packageId=="eq-x" ? EqInstaller.GetState() is EqInstaller.State.Managed or EqInstaller.State.ExternalSameBinary :packageId=="drive-x" ? DriveInstaller.GetState() is DriveInstaller.State.Managed or DriveInstaller.State.ExternalSameBinary :packageId=="stereo-x" ? StereoInstaller.GetState() is StereoInstaller.State.Managed or StereoInstaller.State.ExternalSameBinary :packageId=="auto-master-x" ? AutoMasterInstaller.GetState() is AutoMasterInstaller.State.Managed or AutoMasterInstaller.State.ExternalSameBinary : packageId=="transient-x" ? TransientInstaller.GetState() is TransientInstaller.State.Managed or TransientInstaller.State.ExternalSameBinary : packageId=="pitch-x" ? PitchInstaller.GetState() is PitchInstaller.State.Managed or PitchInstaller.State.ExternalSameBinary : packageId=="meter-x" && File.Exists(MeterExePath);
     if(!installed){
       NeonToast.Show(this,new[]{"This plugin is not installed.","Questo plugin non risulta installato.","Este plugin no está instalado.","Ce plugin n’est pas installé.","Dieses Plugin ist nicht installiert."}[Index],warning:true);
       return;
     }
     using var response=await UpdateClient.GetAsync("https://raw.githubusercontent.com/djrusso1994/DJ-RUSSO-FX-HUB/main/plugin-updates.json");
     response.EnsureSuccessStatusCode();
     using var document=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
     if(document.RootElement.GetProperty("schemaVersion").GetInt32()!=1)throw new InvalidDataException("Unsupported plugin catalog schema.");
     var entries=document.RootElement.GetProperty("packages").EnumerateArray();
     JsonElement found=default;
     foreach(var entry in entries){
       if(entry.GetProperty("id").GetString()==packageId){found=entry;break;}
     }
     if(found.ValueKind==JsonValueKind.Undefined){
       if(packageId=="pitch-x"){NeonToast.Show(this,T2("PITCH X v1.4.7 — Public catalog not yet published.","PITCH X v1.4.7 — Catalogo pubblico non ancora pubblicato.","PITCH X v1.4.7 — Catálogo público aún no publicado.","PITCH X v1.4.7 — Catalogue public non encore publié.","PITCH X v1.4.7 — Öffentlicher Katalog noch nicht veröffentlicht."));return;}
       if(packageId=="reverb-x"){
         var stagedNotice=new[]{
           "REVERB X v1.3\nThe public update catalog is not yet published.\nNo files were changed.",
           "REVERB X v1.3\nCatalogo aggiornamenti non ancora pubblicato.\nNessun file modificato.",
           "REVERB X v1.3\nCatálogo de actualizaciones aún no publicado.\nNo se modificaron archivos.",
           "REVERB X v1.3\nCatalogue des mises à jour non encore publié.\nAucun fichier modifié.",
           "REVERB X v1.3\nUpdate-Katalog noch nicht veröffentlicht.\nKeine Dateien geändert."
         }[Index];
         NeonToast.Show(this,stagedNotice);
         return;
       }
       if(packageId=="delay-x"){
         var stagedNotice=new[]{
           "DELAY X v1.3\nThe public update catalog is not yet published.\nNo files were changed.",
           "DELAY X v1.3\nCatalogo aggiornamenti non ancora pubblicato.\nNessun file modificato.",
           "DELAY X v1.3\nCatálogo de actualizaciones aún no publicado.\nNo se modificaron archivos.",
           "DELAY X v1.3\nCatalogue des mises à jour non encore publié.\nAucun fichier modifié.",
           "DELAY X v1.3\nUpdate-Katalog noch nicht veröffentlicht.\nKeine Dateien geändert."
         }[Index];
         NeonToast.Show(this,stagedNotice);
         return;
       }
       if(packageId=="compressor-x"){
         var stagedNotice=new[]{
           "COMPRESSOR X v2.2\nThe public update catalog is not yet published.\nNo files were changed.",
           "COMPRESSOR X v2.2\nCatalogo aggiornamenti non ancora pubblicato.\nNessun file modificato.",
           "COMPRESSOR X v2.2\nCatálogo de actualizaciones aún no publicado.\nNo se modificaron archivos.",
           "COMPRESSOR X v2.2\nCatalogue des mises à jour non encore publié.\nAucun fichier modifié.",
           "COMPRESSOR X v2.2\nUpdate-Katalog noch nicht veröffentlicht.\nKeine Dateien geändert."
         }[Index];
         NeonToast.Show(this,stagedNotice);
         return;
       }
       throw new InvalidDataException("Plugin not found in official catalog.");
     }
     var version=found.GetProperty("version").GetString()??"";
     var available=found.GetProperty("downloadAvailable").GetBoolean();
     var installedVersion=BundledVersion(packageId);
     var displayName=packageId switch {"fx-shell"=>"FX SHELL","meter-x"=>"METER X","reverb-x"=>"REVERB X","delay-x"=>"DELAY X","compressor-x"=>"COMPRESSOR X","eq-x"=>"EQ X","drive-x"=>"DRIVE X","stereo-x"=>"STEREO X","auto-master-x"=>"AUTO MASTER X","transient-x"=>"TRANSIENT X","pitch-x"=>"PITCH X",_=>packageId.ToUpperInvariant()};
     var labels=new[]{
       new[]{"Bundled","Catalog","Update published; automatic installation is not yet enabled.","Up to date. No files changed."},
       new[]{"Inclusa","Catalogo","Aggiornamento pubblicato; installazione automatica non ancora attiva.","Già aggiornato. Nessun file modificato."},
       new[]{"Incluida","Catálogo","Actualización publicada; instalación automática aún no activa.","Actualizado. Ningún archivo modificado."},
       new[]{"Incluse","Catalogue","Mise à jour publiée ; installation automatique non activée.","À jour. Aucun fichier modifié."},
       new[]{"Enthalten","Katalog","Update veröffentlicht; automatische Installation noch nicht aktiv.","Aktuell. Keine Dateien geändert."}
     }[Index];
     var newer=Version.TryParse(version,out var remoteVersion) && Version.TryParse(installedVersion,out var localVersion) && remoteVersion>localVersion;
     var downloadable=found.TryGetProperty("download",out _);
     var downloadNotice=new[]{"New package available: use Download package. Installation is manual.","Nuovo pacchetto disponibile: usa Scarica pacchetto. Installazione manuale.","Nuevo paquete disponible: usa Descargar paquete. Instalación manual.","Nouveau paquet disponible : utilisez Télécharger le paquet. Installation manuelle.","Neues Paket verfügbar: Paket herunterladen. Manuelle Installation."}[Index];
     var message=$"{displayName}\n{labels[0]}: v{installedVersion}  •  {labels[1]}: v{version}\n{(newer?(downloadable?downloadNotice:labels[2]):labels[3])}";
     NeonToast.Show(this,message);
   }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);
     NeonDialog.Show(this,(new[]{"Plugin update check failed: ","Controllo aggiornamenti plugin non riuscito: ","Error al buscar actualizaciones: ","Échec de la recherche de mises à jour : ","Plugin-Update-Prüfung fehlgeschlagen: "}[Index])+ex.Message,"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Warning);
   }finally{pluginCheckBusy=false;PluginDownloadProgress.Visibility=Visibility.Collapsed;PluginDownloadProgress.IsIndeterminate=false;PluginUpdatesButton.IsEnabled=true;}
 }
 private void SelectedProductInstall_Click(object sender,RoutedEventArgs e){
  if(OperationBusy)return;
  if(selectedProductId=="vocal-remover-x"&&HubBuildIdentity.IsTest){InstallVocalPackages(false);return;}
  if(GenericRelease(selectedProductId) is { } modular){InstallGenericPackage(modular);return;}
  if(HubBuildIdentity.IsTest)return;
  ShellInstaller.InvalidateStateCache();ReverbInstaller.InvalidateStateCache();DelayInstaller.InvalidateStateCache();CompressorInstaller.InvalidateStateCache();EqInstaller.InvalidateStateCache();DriveInstaller.InvalidateStateCache();StereoInstaller.InvalidateStateCache();AutoMasterInstaller.InvalidateStateCache();TransientInstaller.InvalidateStateCache();PitchInstaller.InvalidateStateCache();
  if(VstConflict(selectedProductId)){ResolveVstConflict();Refresh();return;}
  if(selectedProductId=="meter-x"){MeterImport_Click(sender,e);return;}
  if(IsShellProduct(selectedProductId)){InstallSelectedShell();return;}
  if(selectedProductId=="reverb-x"){InstallSelectedReverb();return;}
  if(selectedProductId=="delay-x"){InstallSelectedDelay();return;}
  if(selectedProductId=="compressor-x"){InstallSelectedCompressor();return;}
  if(selectedProductId=="eq-x"){InstallSelectedEq();return;}
  if(selectedProductId=="drive-x"){InstallSelectedDrive();return;}
  if(selectedProductId=="stereo-x"){InstallSelectedStereo();return;}
  if(selectedProductId=="auto-master-x"){InstallSelectedAutoMaster();return;}
  if(selectedProductId=="transient-x"){InstallSelectedTransient();return;}
  if(selectedProductId=="pitch-x"){InstallSelectedPitch();return;}
 }
 private async void InstallSelectedReverb(){
  if(ReverbInstaller.GetState()!=ReverbInstaller.State.Missing || !ReverbInstaller.HasExpectedPayload())return;
  if(NeonDialog.Show(this,new[]{"Install REVERB X v1.3? Close FL Studio.","Installare REVERB X v1.3? Chiudi FL Studio.","¿Instalar REVERB X v1.3? Cierra FL Studio.","Installer REVERB X v1.3 ? Fermez FL Studio.","REVERB X v1.3 installieren? FL Studio schließen."}[Index],"REVERB X",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(ReverbInstaller.InstallArgument);if(code==0)ReverbInstaller.SaveReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"REVERB X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"REVERB X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","REVERB X");
  Refresh();
 }
 private async void InstallSelectedDelay(){
  if(DelayInstaller.GetState()!=DelayInstaller.State.Missing || !DelayInstaller.HasExpectedPayload())return;
  if(NeonDialog.Show(this,new[]{"Install DELAY X v1.3? Close FL Studio.","Installare DELAY X v1.3? Chiudi FL Studio.","¿Instalar DELAY X v1.3? Cierra FL Studio.","Installer DELAY X v1.3 ? Fermez FL Studio.","DELAY X v1.3 installieren? FL Studio schließen."}[Index],"DELAY X",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(DelayInstaller.InstallArgument);if(code==0)DelayInstaller.SaveReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"DELAY X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"DELAY X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","DELAY X");
  Refresh();
 }
 private async void InstallSelectedCompressor(){
  if(CompressorInstaller.GetState()!=CompressorInstaller.State.Missing || !CompressorInstaller.HasExpectedPayload())return;
  if(NeonDialog.Show(this,new[]{"Install COMPRESSOR X v2.2? Close FL Studio.","Installare COMPRESSOR X v2.2? Chiudi FL Studio.","¿Instalar COMPRESSOR X v2.2? Cierra FL Studio.","Installer COMPRESSOR X v2.2 ? Fermez FL Studio.","COMPRESSOR X v2.2 installieren? FL Studio schließen."}[Index],"COMPRESSOR X",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(CompressorInstaller.InstallArgument);if(code==0)CompressorInstaller.SaveReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"COMPRESSOR X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"COMPRESSOR X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","COMPRESSOR X");
  Refresh();
 }
 private async void InstallSelectedEq(){
  if(EqInstaller.GetState()!=EqInstaller.State.Missing || !EqInstaller.HasExpectedPayload())return;
  if(NeonDialog.Show(this,new[]{"Install EQ X v1.1.1? Close FL Studio.","Installare EQ X v1.1.1? Chiudi FL Studio.","¿Instalar EQ X v1.1.1? Cierra FL Studio.","Installer EQ X v1.1.1 ? Fermez FL Studio.","EQ X v1.1.1 installieren? FL Studio schließen."}[Index],"EQ X",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(EqInstaller.InstallArgument);if(code==0)EqInstaller.SaveReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"EQ X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"EQ X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","EQ X");
  Refresh();
 }
 private async void InstallSelectedDrive(){
  if(DriveInstaller.GetState()!=DriveInstaller.State.Missing || !DriveInstaller.HasExpectedPayload())return;
  if(NeonDialog.Show(this,new[]{"Install DRIVE X v1.3.3? Close FL Studio.","Installare DRIVE X v1.3.3? Chiudi FL Studio.","¿Instalar DRIVE X v1.3.3? Cierra FL Studio.","Installer DRIVE X v1.3.3 ? Fermez FL Studio.","DRIVE X v1.3.3 installieren? FL Studio schließen."}[Index],"DRIVE X",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(DriveInstaller.InstallArgument);if(code==0)DriveInstaller.SaveReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"DRIVE X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"DRIVE X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","DRIVE X");
  Refresh();
 }
 private async void InstallSelectedStereo(){
  if(StereoInstaller.GetState()!=StereoInstaller.State.Missing || !StereoInstaller.HasExpectedPayload())return;
  if(NeonDialog.Show(this,new[]{"Install STEREO X v1.2.0? Close FL Studio.","Installare STEREO X v1.2.0? Chiudi FL Studio.","¿Instalar STEREO X v1.2.0? Cierra FL Studio.","Installer STEREO X v1.2.0 ? Fermez FL Studio.","STEREO X v1.2.0 installieren? FL Studio schließen."}[Index],"STEREO X",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(StereoInstaller.InstallArgument);if(code==0)StereoInstaller.SaveReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"STEREO X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"STEREO X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","STEREO X");
  Refresh();
 }
 private async void InstallSelectedAutoMaster(){
  if(AutoMasterInstaller.GetState()!=AutoMasterInstaller.State.Missing || !AutoMasterInstaller.HasExpectedPayload())return;
  if(NeonDialog.Show(this,new[]{"Install AUTO MASTER X v1.4.0? Close FL Studio.","Installare AUTO MASTER X v1.4.0? Chiudi FL Studio.","¿Instalar AUTO MASTER X v1.4.0? Cierra FL Studio.","Installer AUTO MASTER X v1.4.0 ? Fermez FL Studio.","AUTO MASTER X v1.4.0 installieren? FL Studio schließen."}[Index],"AUTO MASTER X",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(AutoMasterInstaller.InstallArgument);if(code==0)AutoMasterInstaller.SaveReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"AUTO MASTER X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"AUTO MASTER X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","AUTO MASTER X");
  Refresh();
 }
 private async void InstallSelectedTransient(){
  if(TransientInstaller.GetState()!=TransientInstaller.State.Missing || !TransientInstaller.HasExpectedPayload())return;
  if(NeonDialog.Show(this,new[]{"Install TRANSIENT X v1.2.2? Close FL Studio.","Installare TRANSIENT X v1.2.2? Chiudi FL Studio.","¿Instalar TRANSIENT X v1.2.2? Cierra FL Studio.","Installer TRANSIENT X v1.2.2 ? Fermez FL Studio.","TRANSIENT X v1.2.2 installieren? FL Studio schließen."}[Index],"TRANSIENT X",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(TransientInstaller.InstallArgument);if(code==0)TransientInstaller.SaveReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"TRANSIENT X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"TRANSIENT X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","TRANSIENT X");
  Refresh();
 }
 private async void InstallSelectedPitch(){
  if(PitchInstaller.GetState()!=PitchInstaller.State.Missing || !PitchInstaller.HasExpectedPayload())return;
  if(NeonDialog.Show(this,new[]{"Install PITCH X v1.4.7? Close FL Studio.","Installare PITCH X v1.4.7? Chiudi FL Studio.","¿Instalar PITCH X v1.4.7? Cierra FL Studio.","Installer PITCH X v1.4.7 ? Fermez FL Studio.","PITCH X v1.4.7 installieren? FL Studio schließen."}[Index],"PITCH X",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(PitchInstaller.InstallArgument);if(code==0)PitchInstaller.SaveReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"PITCH X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"PITCH X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","PITCH X");
  Refresh();
 }
 private async void InstallSelectedShell(){
  if(ShellInstaller.GetState()!=ShellInstaller.State.Missing || !ShellInstaller.HasExpectedPayload())return;
  if(NeonDialog.Show(this,new[]{"Install FX SHELL including Sidechain X, Reverse FX and Stutter FX? Close FL Studio.","Installare FX SHELL con Sidechain X, Reverse FX e Stutter FX? Chiudi FL Studio.","¿Instalar FX SHELL con Sidechain X, Reverse FX y Stutter FX? Cierra FL Studio.","Installer FX SHELL avec Sidechain X, Reverse FX et Stutter FX ? Fermez FL Studio.","FX SHELL mit Sidechain X, Reverse FX und Stutter FX installieren? FL Studio schließen."}[Index],"FX SHELL",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"install")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(ShellInstaller.InstallArgument);if(code==0)ShellInstaller.SaveReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"FX SHELL",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"FX SHELL: "+T(result==9?"cancelled":"ioError")+" ("+result+")","FX SHELL");
  Refresh();
 }
 private async void SelectedProductRemove_Click(object sender,RoutedEventArgs e){
  if(OperationBusy)return;
  if(selectedProductId=="vocal-remover-x"&&HubBuildIdentity.IsTest){RemoveVocalInstallation();return;}
  if(GenericRelease(selectedProductId) is { } modular){RemoveGenericPackage(modular);return;}
  if(HubBuildIdentity.IsTest)return;
  if(selectedProductId=="meter-x"){MeterRemove_Click(sender,e);return;}
  if(selectedProductId=="reverb-x"){RemoveSelectedReverb();return;}
  if(selectedProductId=="delay-x"){RemoveSelectedDelay();return;}
  if(selectedProductId=="compressor-x"){RemoveSelectedCompressor();return;}
  if(selectedProductId=="eq-x"){RemoveSelectedEq();return;}
  if(selectedProductId=="drive-x"){RemoveSelectedDrive();return;}
  if(selectedProductId=="stereo-x"){RemoveSelectedStereo();return;}
  if(selectedProductId=="auto-master-x"){RemoveSelectedAutoMaster();return;}
  if(selectedProductId=="transient-x"){RemoveSelectedTransient();return;}
  if(selectedProductId=="pitch-x"){RemoveSelectedPitch();return;}
  if(!IsShellProduct(selectedProductId) || ShellInstaller.GetState()!=ShellInstaller.State.Managed)return;
  if(NeonDialog.Show(this,new[]{"Remove FX SHELL? This removes Sidechain X, Reverse FX and Stutter FX. Close FL Studio.","Rimuovere FX SHELL? Verranno rimossi Sidechain X, Reverse FX e Stutter FX. Chiudi FL Studio.","¿Eliminar FX SHELL? Se eliminan los tres efectos. Cierra FL Studio.","Supprimer FX SHELL ? Les trois effets seront supprimés. Fermez FL Studio.","FX SHELL entfernen? Alle drei Effekte werden entfernt. FL Studio schließen."}[Index],"FX SHELL",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(ShellInstaller.RemoveArgument);if(code==0)ShellInstaller.DeleteReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"FX SHELL",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"FX SHELL: "+T(result==9?"cancelled":"ioError")+" ("+result+")","FX SHELL");
  Refresh();
 }
 private async void RemoveSelectedReverb(){
  if(ReverbInstaller.GetState()!=ReverbInstaller.State.Managed)return;
  if(NeonDialog.Show(this,new[]{"Remove HUB-managed REVERB X? Close FL Studio.","Rimuovere REVERB X installato dall\'HUB? Chiudi FL Studio.","¿Eliminar REVERB X gestionado por el HUB? Cierra FL Studio.","Supprimer REVERB X géré par le HUB ? Fermez FL Studio.","HUB-verwaltetes REVERB X entfernen? FL Studio schließen."}[Index],"REVERB X",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(ReverbInstaller.RemoveArgument);if(code==0)ReverbInstaller.DeleteReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"REVERB X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"REVERB X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","REVERB X");
  Refresh();
 }
 private async void RemoveSelectedDelay(){
  if(DelayInstaller.GetState()!=DelayInstaller.State.Managed)return;
  if(NeonDialog.Show(this,new[]{"Remove HUB-managed DELAY X? Close FL Studio.","Rimuovere DELAY X installato dall’HUB? Chiudi FL Studio.","¿Eliminar DELAY X gestionado por el HUB? Cierra FL Studio.","Supprimer DELAY X géré par le HUB ? Fermez FL Studio.","Vom HUB verwaltetes DELAY X entfernen? FL Studio schließen."}[Index],"DELAY X",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(DelayInstaller.RemoveArgument);if(code==0)DelayInstaller.DeleteReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"DELAY X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"DELAY X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","DELAY X");
  Refresh();
 }
 private async void RemoveSelectedCompressor(){
  if(CompressorInstaller.GetState()!=CompressorInstaller.State.Managed)return;
  if(NeonDialog.Show(this,new[]{"Remove HUB-managed COMPRESSOR X? Close FL Studio.","Rimuovere COMPRESSOR X installato dall’HUB? Chiudi FL Studio.","¿Eliminar COMPRESSOR X gestionado por el HUB? Cierra FL Studio.","Supprimer COMPRESSOR X géré par le HUB ? Fermez FL Studio.","Vom HUB verwaltetes COMPRESSOR X entfernen? FL Studio schließen."}[Index],"COMPRESSOR X",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(CompressorInstaller.RemoveArgument);if(code==0)CompressorInstaller.DeleteReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"COMPRESSOR X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"COMPRESSOR X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","COMPRESSOR X");
  Refresh();
 }
 private async void RemoveSelectedEq(){
  if(EqInstaller.GetState()!=EqInstaller.State.Managed)return;
  if(NeonDialog.Show(this,new[]{"Remove HUB-managed EQ X? Close FL Studio.","Rimuovere EQ X installato dall’HUB? Chiudi FL Studio.","¿Eliminar EQ X gestionado por el HUB? Cierra FL Studio.","Supprimer EQ X géré par le HUB ? Fermez FL Studio.","Vom HUB verwaltetes EQ X entfernen? FL Studio schließen."}[Index],"EQ X",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(EqInstaller.RemoveArgument);if(code==0)EqInstaller.DeleteReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"EQ X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"EQ X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","EQ X");
  Refresh();
 }
 private async void RemoveSelectedDrive(){
  if(DriveInstaller.GetState()!=DriveInstaller.State.Managed)return;
  if(NeonDialog.Show(this,new[]{"Remove HUB-managed DRIVE X? Close FL Studio.","Rimuovere DRIVE X installato dall’HUB? Chiudi FL Studio.","¿Eliminar DRIVE X gestionado por el HUB? Cierra FL Studio.","Supprimer DRIVE X géré par le HUB ? Fermez FL Studio.","Vom HUB verwaltetes DRIVE X entfernen? FL Studio schließen."}[Index],"DRIVE X",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(DriveInstaller.RemoveArgument);if(code==0)DriveInstaller.DeleteReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"DRIVE X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"DRIVE X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","DRIVE X");
  Refresh();
 }
 private async void RemoveSelectedStereo(){
  if(StereoInstaller.GetState()!=StereoInstaller.State.Managed)return;
  if(NeonDialog.Show(this,new[]{"Remove HUB-managed STEREO X? Close FL Studio.","Rimuovere STEREO X installato dall’HUB? Chiudi FL Studio.","¿Eliminar STEREO X gestionado por el HUB? Cierra FL Studio.","Supprimer STEREO X géré par le HUB ? Fermez FL Studio.","Vom HUB verwaltetes STEREO X entfernen? FL Studio schließen."}[Index],"STEREO X",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(StereoInstaller.RemoveArgument);if(code==0)StereoInstaller.DeleteReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"STEREO X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"STEREO X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","STEREO X");
  Refresh();
 }
 private async void RemoveSelectedAutoMaster(){
  if(AutoMasterInstaller.GetState()!=AutoMasterInstaller.State.Managed)return;
  if(NeonDialog.Show(this,new[]{"Remove HUB-managed AUTO MASTER X? Close FL Studio.","Rimuovere AUTO MASTER X installato dall’HUB? Chiudi FL Studio.","¿Eliminar AUTO MASTER X gestionado por el HUB? Cierra FL Studio.","Supprimer AUTO MASTER X géré par le HUB ? Fermez FL Studio.","Vom HUB verwaltetes AUTO MASTER X entfernen? FL Studio schließen."}[Index],"AUTO MASTER X",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(AutoMasterInstaller.RemoveArgument);if(code==0)AutoMasterInstaller.DeleteReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"AUTO MASTER X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"AUTO MASTER X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","AUTO MASTER X");
  Refresh();
 }
 private async void RemoveSelectedTransient(){
  if(TransientInstaller.GetState()!=TransientInstaller.State.Managed)return;
  if(NeonDialog.Show(this,new[]{"Remove HUB-managed TRANSIENT X? Close FL Studio.","Rimuovere TRANSIENT X installato dall’HUB? Chiudi FL Studio.","¿Eliminar TRANSIENT X gestionado por el HUB? Cierra FL Studio.","Supprimer TRANSIENT X géré par le HUB ? Fermez FL Studio.","Vom HUB verwaltetes TRANSIENT X entfernen? FL Studio schließen."}[Index],"TRANSIENT X",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(TransientInstaller.RemoveArgument);if(code==0)TransientInstaller.DeleteReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"TRANSIENT X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"TRANSIENT X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","TRANSIENT X");
  Refresh();
 }
 private async void RemoveSelectedPitch(){
  if(PitchInstaller.GetState()!=PitchInstaller.State.Managed)return;
  if(NeonDialog.Show(this,new[]{"Remove HUB-managed PITCH X? Close FL Studio.","Rimuovere PITCH X installato dall’HUB? Chiudi FL Studio.","¿Eliminar PITCH X gestionado por el HUB? Cierra FL Studio.","Supprimer PITCH X géré par le HUB ? Fermez FL Studio.","Vom HUB verwaltetes PITCH X entfernen? FL Studio schließen."}[Index],"PITCH X",MessageBoxButton.YesNo,MessageBoxImage.Warning,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{int code=RunElevated(PitchInstaller.RemoveArgument);if(code==0)PitchInstaller.DeleteReceipt();return code;});
  int result=outcome.Code;
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"PITCH X",MessageBoxButton.OK,MessageBoxImage.Warning);
  else if(result==0){}
  else NeonDialog.Show(this,"PITCH X: "+T(result==9?"cancelled":"ioError")+" ("+result+")","PITCH X");
  Refresh();
 }
 private void SelectedProductLaunch_Click(object sender,RoutedEventArgs e){
  if(selectedProductId=="synth-x"&&HubBuildIdentity.IsTest){ShowSynthXp();return;}
  if(selectedProductId=="vocal-remover-x"&&HubBuildIdentity.IsTest){LaunchVocalPreview();return;}
  if(GenericRelease(selectedProductId) is {kind:"standalone"} modular&&ManagedPackageReceipt(modular)!=null){LaunchGenericPackage(modular);return;}
  if(selectedProductId=="meter-x")MeterLaunch_Click(sender,e);
 }
 private void UpdateMeterUi(){ /* METER X controls live inside its existing card. */ }
 private async void MeterImport_Click(object sender,RoutedEventArgs e){
  if(OperationBusy||HubBuildIdentity.IsTest)return;
  if(File.Exists(MeterExePath)){NeonToast.Show(this,new[]{"METER X is already installed.","METER X è già installato.","METER X ya está instalado.","METER X est déjà installé.","METER X ist bereits installiert."}[Index]);return;}
  string detail="";var outcome=await RunSingleProgress(()=>InstallMeterFile(out detail)?0:6);
  if(outcome.Error!=null)detail=outcome.Error.Message;
  Refresh();
  NeonDialog.Show(this,detail,"METER X",MessageBoxButton.OK,MessageBoxImage.Information,operation:"install",successfulStatuses:new[]{BulkStatus("installed"),BulkStatus("already")});
 }
 private void MeterLaunch_Click(object sender,RoutedEventArgs e){
  try{if(File.Exists(MeterExePath))Process.Start(new ProcessStartInfo{FileName=MeterExePath,WorkingDirectory=Path.GetDirectoryName(MeterExePath)!,UseShellExecute=true});}
  catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);NeonDialog.Show(this,ex.Message,"METER X",MessageBoxButton.OK,MessageBoxImage.Warning);}
 }
 private async void MeterRemove_Click(object sender,RoutedEventArgs e){
  if(OperationBusy||HubBuildIdentity.IsTest)return;
  if(!File.Exists(MeterExePath))return;
  var msg=new[]{"Remove only the HUB-imported METER X copy?","Rimuovere solo la copia di METER X importata nell'HUB?","¿Eliminar solo la copia de METER X importada por el HUB?","Supprimer uniquement la copie de METER X importée par le HUB ?","Nur die vom HUB importierte METER X-Kopie entfernen?"}[Index];
  if(NeonDialog.Show(this,msg,"METER X",MessageBoxButton.YesNo,MessageBoxImage.Question,operation:"remove")!=MessageBoxResult.Yes)return;
  var outcome=await RunSingleProgress(()=>{File.Delete(MeterExePath);return 0;});
  if(outcome.Error!=null)NeonDialog.Show(this,outcome.Error.Message,"METER X",MessageBoxButton.OK,MessageBoxImage.Warning);
  Refresh();
 }

 private void CloseScan_Click(object sender,RoutedEventArgs e) => SetAuxiliaryPanel(AuxiliaryPanel.None);
 private void CloseSettings_Click(object sender,RoutedEventArgs e) => SetAuxiliaryPanel(AuxiliaryPanel.None);
 private static readonly string[] ChipNames = { "Neon Wobble", "Ghoststep Rising", "Arcade Drop", "Future Skyline", "Midnight Trance", "Laser Bounce", "Pixel Rush", "Melodic Echo", "Bass Reactor", "Neon Horizon", "Glitch Runner", "Cyber Dreams", "Violet Drop", "Electric City", "Chiptune Anthem", "Retro Rave", "Wobble Reactor", "Starlight Bass", "Digital Hearts", "Ghostly Arps", "Nightdrive X", "Crystal Drop", "Voltage Rush", "Final Level" , "Neon Ghost Theme", "Cyber City", "Pixel Adventure", "Midnight Drive", "Arcade Rush", "Digital Dreams", "Space Explorer", "Bass Pulse", "Crystal Melody", "Retro Racer", "Future World", "DJ Russo Intro", "Moonlit Circuit", "Prism Runner", "Quantum Sunset", "Electric Aurora"};
 private readonly System.Windows.Threading.DispatcherTimer waveTimer=new(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(50)};
 private MiniWaveSurface? waveSurface;
 private double[] waveEnvelope=Array.Empty<double>();
 private void MiniWave_SizeChanged(object sender,SizeChangedEventArgs e)=>BuildMiniWave();
 private void BuildMiniWave(){
  if(MiniWaveCanvas==null)return;
  MiniWaveCanvas.Children.Clear();
  int count=Math.Max(8,(int)(MiniWaveCanvas.ActualWidth/5));
  waveSurface=new MiniWaveSurface(count,theme=="light"){Width=Math.Max(1,MiniWaveCanvas.ActualWidth),Height=48,IsHitTestVisible=false};
  MiniWaveCanvas.Children.Add(waveSurface);
 }
 private void Test9LogoLoaded(object sender,RoutedEventArgs e){
   if(sender is not Image logo||logo.Tag is bool)return;logo.Tag=true;
   var scale=new ScaleTransform(1,1);var move=new TranslateTransform();var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(move);logo.RenderTransformOrigin=new Point(.5,.5);logo.RenderTransform=group;
   double tx=0,ty=0,tz=1;long last=0;IDisposable? motion=null;
   void Stop(){motion?.Dispose();motion=null;}
   void Step(){
     if(!logo.IsVisible||!GraphicsActive||GlassModal.IsBlurred(this)||GraphicsProfile==0){Stop();move.X=move.Y=0;scale.ScaleX=scale.ScaleY=1;return;}
     long now=Environment.TickCount64;double k=1-Math.Exp(-Math.Clamp(now-last,1,80)/95d);last=now;
     move.X+=(tx-move.X)*k;move.Y+=(ty-move.Y)*k;scale.ScaleX+=(tz-scale.ScaleX)*k;scale.ScaleY=scale.ScaleX;
     if(Math.Abs(tx-move.X)+Math.Abs(ty-move.Y)<.025&&Math.Abs(tz-scale.ScaleX)<.0005){move.X=tx;move.Y=ty;scale.ScaleX=scale.ScaleY=tz;Stop();}
   }
   void Animate(double x,double y,double z){tx=x;ty=y;tz=z;if(motion!=null)return;last=Environment.TickCount64;motion=UiAnimationClock.Start(Step,GraphicsProfile==2?16:33);}
   logo.Unloaded+=(_,_)=>Stop();
   logo.MouseMove+=(_,args)=>{if(!GraphicsMotionActive||GraphicsProfile==0||logo.ActualWidth<=0||logo.ActualHeight<=0)return;var pt=args.GetPosition(logo);double factor=GraphicsProfile==2?3:1.5;Animate((pt.X/logo.ActualWidth-.5)*factor,(pt.Y/logo.ActualHeight-.5)*factor,GraphicsProfile==2?1.035:1.018);};
   logo.MouseLeave+=(_,_)=>Animate(0,0,1);
 }
 private void UpdateMiniWave(){
  using var trace=HubPerformanceTrace.Measure("music.waveform");
  if(waveSurface==null)return;
  int center=(int)(chipPlayer.Position.TotalSeconds/.12);
  waveSurface.Update(waveEnvelope,center,!chipPaused&&!chipMuted,GraphicsProfile==0);
 }
 private void LoadWaveEnvelope(){
  try{var f=Path.Combine(AppContext.BaseDirectory,"ChipMusic",$"ghost-chip-{chipIndex+1:00}.json");waveEnvelope=JsonSerializer.Deserialize<double[]>(File.ReadAllText(f))??Array.Empty<double>();}
  catch{waveEnvelope=Array.Empty<double>();}
 }
 private readonly MediaPlayer chipPlayer=new();
 private readonly MediaPlayer startupPlayer=new();
 private bool startupMusic=true,startupPlaying=false,startupFinished=false;
 private readonly System.Windows.Threading.DispatcherTimer startupTimeout=new(){Interval=TimeSpan.FromSeconds(15)};
 private void StartIntro(){
  if(startupFinished)return;
  if(ExternalAudioPlaying){FinishIntro(false);return;}
  string file=Path.Combine(AppContext.BaseDirectory,"Assets","startup-wave.wav");
  if(!startupMusic||!File.Exists(file)){FinishIntro();return;}
  startupPlaying=true;startupPlayer.Volume=(chipMuted||HubPerformanceTrace.Silent)?0:0.30;
  ChipTrackLabel.Text="DJ RUSSO – Wave Pt. II";
  ChipTrackLabel.ToolTip="DJ RUSSO – Wave Pt. II";
  startupPlayer.MediaEnded+=(_,_)=>FinishIntro();
  startupPlayer.MediaFailed+=(_,_)=>FinishIntro();
  startupTimeout.Tick+=(_,_)=>FinishIntro();
  try{startupPlayer.Open(new Uri(file));startupPlayer.Play();startupTimeout.Start();}catch{FinishIntro();}
 }
 private void FinishIntro(bool startChip=true){
  if(startupFinished)return;
  startupFinished=true;startupPlaying=false;startupTimeout.Stop();startupPlayer.Close();ChipTrackLabel.ToolTip=null;
  if(startChip)PlayChip();
 }
 private void StartupMusic_Changed(object sender,RoutedEventArgs e){
  if(!ready)return;
  startupMusic=StartupMusicCheck.IsChecked==true;SavePrefs();
  if(!startupMusic&&startupPlaying)FinishIntro();
 }
 private readonly System.Windows.Threading.DispatcherTimer chipTimer=new();
 private int chipIndex=0; private bool chipPaused=false; private bool chipMuted=false; private bool chipHasTrack=false;
 private void SetChipPlaying(bool playing){ChipPauseIcon.Visibility=playing?Visibility.Visible:Visibility.Collapsed;ChipResumeIcon.Visibility=playing?Visibility.Collapsed:Visibility.Visible;}
 private void InitChipPlayer()
 {
   waveTimer.Tick+=(_,_)=>{if(!GraphicsActive)return;bool blurred=GlassModal.IsBlurred(this);var interval=TimeSpan.FromMilliseconds(blurred?200:!GraphicsMotionActive?160:GraphicsProfile==0?100:GraphicsProfile==2?33:50);if(waveTimer.Interval!=interval)waveTimer.Interval=interval;if(!blurred&&((!chipPaused&&!chipMuted)||waveSurface?.IsSettled==false))UpdateMiniWave();};
   StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized)waveTimer.Stop();else if(IsVisible)waveTimer.Start();};
   IsVisibleChanged+=(_,_)=>{if(IsVisible && WindowState!=WindowState.Minimized)waveTimer.Start();else waveTimer.Stop();};
   waveTimer.Start();BuildMiniWave();
   chipPlayer.MediaEnded += (_,_)=>NextChip();
   chipPlayer.MediaFailed += (_,_)=>{chipTimer.Stop();SetChipPlaying(false);};
   chipTimer.Interval=TimeSpan.FromMinutes(5); // MediaEnded advances at actual file duration; timer is a fallback.
   chipTimer.Tick += (_,_)=>NextChip();
   chipPlayer.Volume=HubPerformanceTrace.Silent?0:0.10;
   if(HubPerformanceTrace.Enabled)HubPerformanceTrace.ManualRecordingEnded+=()=>{startupPlayer.Volume=chipMuted?0:0.30;chipPlayer.Volume=chipMuted?0:ChipVolumeSlider.Value/100.0;};
   chipPaused=true;SetChipPlaying(false);Loaded+=(_,_)=>StartIntro();
   Closed += (_,_)=>{startupTimeout.Stop();startupPlayer.Close();waveTimer.Stop();chipTimer.Stop();chipPlayer.Stop();chipPlayer.Close();};
 }
 private void PlayChip()
 {
   if(ExternalAudioPlaying)return;
   if(!startupFinished)FinishIntro(false);
   string file=Path.Combine(AppContext.BaseDirectory,"ChipMusic",$"ghost-chip-{chipIndex+1:00}.wav");
   if(!File.Exists(file)){ChipTrackLabel.Text=T2("CHIP AUDIO UNAVAILABLE","AUDIO CHIP NON DISPONIBILE","AUDIO CHIP NO DISPONIBLE","AUDIO CHIP INDISPONIBLE","CHIP-AUDIO NICHT VERFÜGBAR");return;}
   LoadWaveEnvelope();chipPlayer.Open(new Uri(file));chipHasTrack=true;chipPlayer.Volume=(chipMuted||HubPerformanceTrace.Silent)?0:ChipVolumeSlider.Value/100.0;
   chipPlayer.Play();chipPaused=false;SetChipPlaying(true);
   ChipTrackLabel.Text=$"{ChipNames[chipIndex]}  •  {chipIndex+1:00}/{ChipNames.Length:00}";chipTimer.Stop();chipTimer.Start();
 }
 private void NextChip(){if(ExternalAudioPlaying)return;chipIndex=(chipIndex+1)%ChipNames.Length;PlayChip();}
 private void ChipNext_Click(object sender,RoutedEventArgs e)=>NextChip();
 private void ChipPlay_Click(object sender,RoutedEventArgs e)
 {
   if(ExternalAudioPlaying)return;
   if(!startupFinished){FinishIntro();return;}
   if(chipPaused&&!chipHasTrack){PlayChip();return;}
   if(chipPaused){chipPlayer.Play();chipTimer.Start();SetChipPlaying(true);}
   else{chipPlayer.Pause();chipTimer.Stop();SetChipPlaying(false);}
   chipPaused=!chipPaused;
 }
 private void ChipMute_Click(object sender,RoutedEventArgs e)
 {chipMuted=!chipMuted;startupPlayer.Volume=(chipMuted||HubPerformanceTrace.Silent)?0:0.30;chipPlayer.Volume=(chipMuted||HubPerformanceTrace.Silent)?0:ChipVolumeSlider.Value/100.0;ChipSoundWaves.Visibility=chipMuted?Visibility.Collapsed:Visibility.Visible;ChipMutedMark.Visibility=chipMuted?Visibility.Visible:Visibility.Collapsed;}
 private void ChipVolume_Changed(object sender,RoutedPropertyChangedEventArgs<double> e)
 {if(chipPlayer!=null)chipPlayer.Volume=(chipMuted||HubPerformanceTrace.Silent)?0:e.NewValue/100.0;}
 private void InitializeScanViewport()
 {
     if(ScanResultsPanel.Parent is not StackPanel host || host.Parent is not Grid viewport)return;
     foreach(var panel in new[]{ScanResultsPanel,SettingsPanel})
     {
         host.Children.Remove(panel);
         panel.MaxHeight=double.PositiveInfinity;
         panel.Margin=new Thickness(0,0,0,8);
         Grid.SetRow(panel,1);
         viewport.Children.Add(panel);
     }
     ScanRepeatButton.Style=(Style)FindResource("NeonActionButton");
     ScanRepeatButton.MinHeight=40;ScanRepeatButton.MinWidth=150;
     ScanRepeatButton.SetResourceReference(Control.ForegroundProperty,"FgBrush");
     ScanRepeatButton.SetResourceReference(Control.BackgroundProperty,"CardFillBrush");
     ScanRepeatButton.SetResourceReference(Control.BorderBrushProperty,"AccentBrush");
 }
 private static void FitScanColumns(System.Windows.Controls.Primitives.UniformGrid grid,double threshold)
 {
     void Fit(double width){int columns=width<threshold?1:2;if(grid.Columns!=columns)grid.Columns=columns;}
     grid.SizeChanged+=(_,e)=>Fit(e.NewSize.Width);
     grid.Loaded+=(_,_)=>Fit(grid.ActualWidth);
 }
 private async void Scan_Click(object sender,RoutedEventArgs e)
 {
     if(ReferenceEquals(sender,ScanButton)){ShowAuxiliaryWindow(AuxiliaryPanel.Scan);return;}
     await ScanCoreAsync(false);
 }
 private async System.Threading.Tasks.Task ScanCoreAsync(bool opening)
 {
     if(auxiliaryPanel!=AuxiliaryPanel.Scan||scanInProgress)return;
     using var trace=HubPerformanceTrace.Measure("scan.readonly.total");
     scanInProgress=true;ScanRepeatButton.IsEnabled=false;
     ScanResultsHeading.Text=new[]{"Detecting VST3 and METER X…","Rilevamento VST3 e METER X in corso…","Detectando VST3 y METER X…","Détection des VST3 et de METER X…","VST3 und METER X werden erkannt…"}[Index];
     ScanResultsDetails.Text="";
     ScanResultsDetails.Visibility=Visibility.Collapsed;
     ScanVisualResults.Children.Clear();
     ScanResultsScroll.ScrollToTop();
      ScanPathsExpander.IsExpanded=false;
     ScanPathsExpander.Header=new[]{"Installation paths","Percorsi di installazione","Rutas de instalación","Chemins d’installation","Installationspfade"}[Index];
     ScanRepeatButton.Content=new[]{"Scan again","Ripeti rilevamento","Repetir detección","Relancer la détection","Erneut erkennen"}[Index];
     ScanResultsPath.Text="";ScanPathRows.Children.Clear();
     try
     {
         if(opening)await System.Threading.Tasks.Task.Delay(320);
         var detection=await System.Threading.Tasks.Task.Run(()=>{
     ShellInstaller.InvalidateStateCache();ReverbInstaller.InvalidateStateCache();DelayInstaller.InvalidateStateCache();CompressorInstaller.InvalidateStateCache();EqInstaller.InvalidateStateCache();DriveInstaller.InvalidateStateCache();StereoInstaller.InvalidateStateCache();AutoMasterInstaller.InvalidateStateCache();TransientInstaller.InvalidateStateCache();PitchInstaller.InvalidateStateCache();
         var state=ShellInstaller.GetState();
         bool verified=state is ShellInstaller.State.Managed or ShellInstaller.State.ExternalSameBinary;
         var released=VstCatalog()
                             .Select(p=>p.id).ToHashSet(StringComparer.OrdinalIgnoreCase);
         var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
         foreach(var package in manifest.packages)
             if(package.id=="fx-shell" && package.detector=="bundled-shell-sha256" && verified)
                 foreach(var id in package.effectIds)
                     if(released.Contains(id))found.Add(id);
         if(released.Contains("reverb-x") && ReverbInstaller.GetState() is ReverbInstaller.State.Managed or ReverbInstaller.State.ExternalSameBinary)
             found.Add("reverb-x");
         if(released.Contains("delay-x") && DelayInstaller.GetState() is DelayInstaller.State.Managed or DelayInstaller.State.ExternalSameBinary)
             found.Add("delay-x");
         if(released.Contains("compressor-x") && CompressorInstaller.GetState() is CompressorInstaller.State.Managed or CompressorInstaller.State.ExternalSameBinary)
             found.Add("compressor-x");
         if(released.Contains("eq-x") && EqInstaller.GetState() is EqInstaller.State.Managed or EqInstaller.State.ExternalSameBinary)
             found.Add("eq-x");
         if(released.Contains("drive-x") && DriveInstaller.GetState() is DriveInstaller.State.Managed or DriveInstaller.State.ExternalSameBinary)
             found.Add("drive-x");
         if(released.Contains("stereo-x") && StereoInstaller.GetState() is StereoInstaller.State.Managed or StereoInstaller.State.ExternalSameBinary)
             found.Add("stereo-x");
         if(released.Contains("auto-master-x") && AutoMasterInstaller.GetState() is AutoMasterInstaller.State.Managed or AutoMasterInstaller.State.ExternalSameBinary)
             found.Add("auto-master-x");
         if(released.Contains("transient-x") && TransientInstaller.GetState() is TransientInstaller.State.Managed or TransientInstaller.State.ExternalSameBinary)
             found.Add("transient-x");
         if(released.Contains("pitch-x") && PitchInstaller.GetState() is PitchInstaller.State.Managed or PitchInstaller.State.ExternalSameBinary)
             found.Add("pitch-x");
         // METER X is a standalone EXE, not a VST3. Count it separately and
         // report its own installation state without implying a DAW scan.
         foreach(var id in released)if(GenericVerified(id))found.Add(id);
         bool meterInstalled=File.Exists(MeterExePath)||GenericDetected("meter-x");
             return (state,released,found,meterInstalled);
         });
         var (state,released,found,meterInstalled)=detection;
         int count=found.Count;
         int total=released.Count;
         string headline=Index switch {
             1=>$"VST RILEVATI: {count} / {total}",
             2=>$"VST DETECTADOS: {count} / {total}",
             3=>$"VST DÉTECTÉS : {count} / {total}",
             4=>$"ERKANNTE VST: {count} / {total}",
             _=>$"VST DETECTED: {count} / {total}"
         };
         var names=plugins.Where(p=>found.Contains(p.id) && IsShellProduct(p.id)).Select(p=>p.name).ToArray();
         string vstDetail=names.Length>0
             ? (Index==1?"FX SHELL (file VST3 rilevato): ":Index==2?"FX SHELL (archivo VST3 detectado): ":Index==3?"FX SHELL (fichier VST3 détecté) : ":Index==4?"FX SHELL (VST3-Datei erkannt): ":"FX SHELL (VST3 file detected): ")+string.Join(", ",names)
             : (Index==1?"FX SHELL: non rilevato.":Index==2?"FX SHELL: no detectado.":Index==3?"FX SHELL : non détecté.":Index==4?"FX SHELL: nicht erkannt.":"FX SHELL: not detected.");
         string detail=vstDetail;
         foreach(var product in VstCatalog().Where(p=>!IsShellProduct(p.id))){
          var status=!GenericDetected(product.id)&&VstConflict(product.id)?ConflictLabel:!GenericDetected(product.id)&&VstExternal(product.id)?ExternalLabel:found.Contains(product.id)?T2("Installed (verified VST3)","Installato (VST3 verificato)","Instalado (VST3 verificado)","Installé (VST3 vérifié)","Installiert (VST3 geprüft)"):T2("Not installed","Non installato","No instalado","Non installé","Nicht installiert");
          detail+="\n"+product.name+": "+status;
         }
         foreach(var product in StandaloneCatalog())detail+="\n"+product.name+": "+T(StandaloneDetected(product)?"diagMeterFound":"diagMeterMissing");
         if(state==ShellInstaller.State.Conflict || state==ShellInstaller.State.ModifiedManaged)
             detail+="\n"+T(state==ShellInstaller.State.ModifiedManaged?"shellModified":"shellOther");
         Refresh(false);
         ScanResultsHeading.Text=headline;
         var missingNames=plugins.Where(p=>released.Contains(p.id)&&!found.Contains(p.id)).Select(p=>p.name).ToArray();
         if(missingNames.Length>0)detail+="\n"+T2("Not detected: ","Non rilevati: ","No detectados: ","Non détectés : ","Nicht erkannt: ")+string.Join(", ",missingNames);
         ScanResultsDetails.Text=detail;
         RenderScanResults(count,total,found,meterInstalled,state);
         PopulateScanPaths(ShellInstaller.InstalledPath+"\n"+ReverbInstaller.InstalledPath+"\n"+DelayInstaller.InstalledPath+"\n"+CompressorInstaller.InstalledPath+"\n"+EqInstaller.InstalledPath+"\n"+DriveInstaller.InstalledPath+"\n"+StereoInstaller.InstalledPath+"\n"+AutoMasterInstaller.InstalledPath+"\n"+TransientInstaller.InstalledPath+"\n"+PitchInstaller.InstalledPath+"\n"+string.Join("\n",VstCatalog().Select(p=>GenericInstalledPath(p.id)).Where(p=>p!=null).Distinct().Concat(StandaloneCatalog().Select(StandalonePath).Where(p=>p.Length>0))));
         ShellSectionStatus.Text=headline;
         StatusText.Text=headline;
         ScanResultsPanel.BorderBrush=(System.Windows.Media.Brush)FindResource("AccentBrush");

     }
     catch(Exception ex)
     {HubPerformanceTrace.Error("hub.caught",ex);
         ScanResultsHeading.Text=new[]{"SCAN ERROR","ERRORE DURANTE LA SCANSIONE","ERROR DE ESCANEO","ERREUR D’ANALYSE","SCANFEHLER"}[Index];
         ScanVisualResults.Children.Clear();
         ScanResultsDetails.Visibility=Visibility.Visible;
         ScanResultsDetails.Text=ex.Message;
         PopulateScanPaths(ShellInstaller.InstalledPath+"\n"+ReverbInstaller.InstalledPath+"\n"+DelayInstaller.InstalledPath+"\n"+CompressorInstaller.InstalledPath+"\n"+EqInstaller.InstalledPath+"\n"+DriveInstaller.InstalledPath+"\n"+StereoInstaller.InstalledPath+"\n"+AutoMasterInstaller.InstalledPath+"\n"+TransientInstaller.InstalledPath+"\n"+PitchInstaller.InstalledPath+"\n"+string.Join("\n",VstCatalog().Select(p=>GenericInstalledPath(p.id)).Where(p=>p!=null).Distinct().Concat(StandaloneCatalog().Select(StandalonePath).Where(p=>p.Length>0))));
         NeonDialog.Show(this,ex.ToString(),"DJ RUSSO FX HUB — SCAN ERROR",MessageBoxButton.OK,MessageBoxImage.Error);
     }
     finally{scanInProgress=false;ScanRepeatButton.IsEnabled=true;}
 }



 private void RenderScanResults(int count,int total,HashSet<string> found,bool meterInstalled,ShellInstaller.State shellState){
  var bg=(Brush)FindResource("BgBrush");var surface=(Brush)FindResource("CardFillBrush");var fg=(Brush)FindResource("FgBrush");var cyan=(Brush)FindResource("SecondaryBrush");
  bool light=theme=="light";
  var green=new SolidColorBrush(light?Color.FromRgb(0,110,62):Color.FromRgb(110,230,166));
  var red=new SolidColorBrush(light?Color.FromRgb(155,28,49):Color.FromRgb(255,135,155));
  var amber=new SolidColorBrush(light?Color.FromRgb(140,83,0):Color.FromRgb(255,205,91));
  var metrics=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,0,0,6)};
  void Metric(string value,string label){
   var stack=new StackPanel();stack.Children.Add(new TextBlock{Text=value,FontSize=24,FontWeight=FontWeights.SemiBold,Foreground=cyan});stack.Children.Add(new TextBlock{Text=label,Foreground=fg,TextWrapping=TextWrapping.Wrap});
   metrics.Children.Add(new Border{Child=stack,Background=surface,CornerRadius=new CornerRadius(8),Padding=new Thickness(10),Margin=new Thickness(3)});
  }
  Metric(count+" / "+total,new[]{"VST effects detected","Effetti VST rilevati","Efectos VST detectados","Effets VST détectés","Erkannte VST-Effekte"}[Index]);
  Metric((total-count).ToString(),new[]{"Not verified","Non verificati","No verificados","Non vérifiés","Nicht verifiziert"}[Index]);
   Metric(StandaloneCatalog().Count(StandaloneDetected)+" / "+StandaloneCatalog().Count(),T2("Standalone apps detected","Applicazioni standalone rilevate","Aplicaciones independientes detectadas","Applications autonomes détectées","Erkannte eigenständige Anwendungen"));
  void FitMetrics(double width){int cols=width>=690?3:width>=400?2:1;if(metrics.Columns!=cols)metrics.Columns=cols;}
  metrics.SizeChanged+=(_,e)=>FitMetrics(e.NewSize.Width);metrics.Loaded+=(_,_)=>FitMetrics(metrics.ActualWidth);
  ScanVisualResults.Children.Add(metrics);
  ScanVisualResults.Children.Add(new NeonProgressBar{Minimum=0,Maximum=Math.Max(1,total),Value=count,Height=7,Foreground=cyan,Background=surface,Margin=new Thickness(3,0,3,8)});
  var rows=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
  void Product(string id,string name,bool installed,bool conflict,bool external,string extra=""){
   var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
   grid.Children.Add(NeonDialog.CreateProductIcon(name,bg,cyan));
   var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   stack.Children.Add(new TextBlock{Text=name+" "+(plugins.FirstOrDefault(p=>p.id==id) is PluginInfo info?CatalogVersion(info):VersionDisplay(id))+extra,Foreground=fg,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
   string label=conflict?"! "+ConflictLabel:external?"✓ "+ExternalLabel:installed?new[]{"✓ Installed","✓ Installato","✓ Instalado","✓ Installé","✓ Installiert"}[Index]:new[]{"✕ Not installed","✕ Non installato","✕ No instalado","✕ Non installé","✕ Nicht installiert"}[Index];
   stack.Children.Add(new TextBlock{Text=label,Foreground=conflict?amber:installed?green:red,FontSize=14,TextWrapping=TextWrapping.Wrap});
   Grid.SetColumn(stack,1);grid.Children.Add(stack);rows.Children.Add(new Border{Child=grid,Background=surface,CornerRadius=new CornerRadius(8),Padding=new Thickness(7),Margin=new Thickness(3)});
  }
  Product("fx-shell","FX SHELL",found.Any(IsShellProduct),!GenericDetected("fx-shell")&&(shellState is ShellInstaller.State.Conflict or ShellInstaller.State.ModifiedManaged),!GenericDetected("fx-shell")&&shellState==ShellInstaller.State.ExternalSameBinary," · "+new[]{"3 effects","3 effetti","3 efectos","3 effets","3 Effekte"}[Index]);
  foreach(var p in VstCatalog().Where(p=>!IsShellProduct(p.id)))Product(p.id,p.name,found.Contains(p.id),!GenericDetected(p.id)&&VstConflict(p.id),!GenericDetected(p.id)&&VstExternal(p.id));
  FitScanColumns(rows,540);
  ScanVisualResults.Children.Add(rows);
  ScanVisualResults.Children.Add(new TextBlock{Text=new[]{"Standalone application","Applicazione standalone","Aplicación independiente","Application autonome","Eigenständige Anwendung"}[Index],Foreground=cyan,FontWeight=FontWeights.SemiBold,Margin=new Thickness(3,8,3,3)});
  rows=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
  FitScanColumns(rows,540);
  foreach(var p in StandaloneCatalog())Product(p.id,p.name,StandaloneDetected(p),false,false," · EXE");
  ScanVisualResults.Children.Add(rows);
 }

 private static readonly string[] GuideTexts = {
 """
 DJ RUSSO FX HUB — USER GUIDE
 ABOUT
 Windows x64 hub for thirteen audio tools: Sidechain X, Reverse FX and Stutter FX (FX SHELL v3.0.3), REVERB X v1.3, DELAY X v1.3, COMPRESSOR X v2.2, EQ X v1.1.1, DRIVE X v1.3.3, STEREO X v1.2.0, AUTO MASTER X v1.4.0, TRANSIENT X v1.2.2, PITCH X v1.4.7 and METER X v1.2.6.
 INSTALLATION AND REMOVAL
 Save projects and close your DAW and METER X. Select a product or Install all. Approve administrator access for VST3 installation. FX SHELL installs all three effects; REVERB X, DELAY X and COMPRESSOR X, EQ X are separate. VST3 location: C:\Program Files\Common Files\VST3. Rescan in your DAW. Remove all removes HUB-managed products; external VST3 copies are protected.
 COMPATIBILITY AND REQUIREMENTS
 Windows x64 and a compatible VST3 x64 host for effects. FL Studio is the primary test host; Cubase, Ableton Live and REAPER are not fully tested. FL Studio is not required for the HUB.
 SIDECHAIN X
 Rhythmic volume ducking and sidechain shaping.
 REVERSE FX
 Reverse audio effects for creative transitions.
 STUTTER FX
 Rhythmic cuts and repeats.
 REVERB X
 Spatial reverb with presets and stereo meters.
 DELAY X
 Tempo-synced delay with presets and stereo meters.
 COMPRESSOR X
 Independent VST3 compressor with 60 presets, a dynamic compression curve, Plasma Energy, lookahead and advanced stereo dynamics. Close your DAW before installing or removing it.

 EQ X
 Independent 16-band dynamic EQ with 48 presets, band solo and auto gain.

 DRIVE X
 Independent saturation VST3 with six algorithms, 48 presets, harmonic preview and live spectrum.

 STEREO X
 Independent VST3 stereo imaging with width, balance and phase monitoring.
  AUTO MASTER X
  Independent automatic mastering VST3 with three analysis modes, seven-band adaptive EQ and reference mastering.
 TRANSIENT X
 Independent multiband transient shaper with smart detection, adjustable crossovers, attack and sustain, mid/side, delta, gain matching, live waveform and 64 presets.
 PITCH X
 Independent VST3 for vocal pitch correction, automatic analysis, manual note editing, formants and harmonies.
 METER X
 Independent portable audio meter, installable from the HUB. WASAPI loopback may not capture exclusive ASIO audio.
 FX HUB UPDATES
 Checks official GitHub releases for the HUB installer. Installation requires confirmation.
 PLUGIN UPDATES
 Checks the plugin catalog; automatic replacement is not enabled.
 SECURITY AND SHA-256
 SHA-256 checks file integrity, not malware. VirusTotal uploads are manual and may share the file with that service.
 DETECTION AND DIAGNOSTICS
 Detection counts installed tools; diagnostics checks paths, package integrity, installation status and known VST3 filenames. Neither guarantees successful DAW loading.
 UPDATES AND SETTINGS
 Internet access is required for online update checks. Plugin checks compare bundled and catalog versions; automatic installation may not be available. Settings offer themes and five languages. Download package saves an individually verified file, without installing or replacing anything. FX SHELL downloads as one shared VST3.
 Settings let you choose whether minimizing or closing sends HUB to the notification area. Right-click its tray icon to restore or exit. Bulk progress counts processed packages; the final report shows outcomes.
 TROUBLESHOOTING
 Rescan VST3, check the standard path, restart the DAW and approve administrator access. Use diagnostics before reinstalling.
 SUPPORT
 https://github.com/djrusso1994/DJ-RUSSO-FX-HUB
 CREDITS
 Developed by Giuseppe Russo — DJ RUSSO.
 """,
 """
 DJ RUSSO FX HUB — GUIDA UTENTE
 INFORMAZIONI
 HUB Windows x64 per tredici strumenti: Sidechain X, Reverse FX e Stutter FX (FX SHELL v3.0.3), REVERB X v1.3, DELAY X v1.3, COMPRESSOR X v2.2, EQ X v1.1.1, DRIVE X v1.3.3, STEREO X v1.2.0, AUTO MASTER X v1.4.0, TRANSIENT X v1.2.2, PITCH X v1.4.7 e METER X v1.2.6.
 INSTALLAZIONE E RIMOZIONE
 Salva i progetti e chiudi la DAW e METER X. Seleziona un prodotto oppure Installa tutto. Autorizza l'amministratore per i VST3. FX SHELL installa tutti e tre gli effetti; REVERB X, DELAY X e COMPRESSOR X, EQ X sono separati. Percorso VST3: C:\Program Files\Common Files\VST3. Ripeti la scansione nella DAW. Rimuovi tutto rimuove i prodotti gestiti dall'HUB; le copie VST3 esterne sono protette.
 COMPATIBILITÀ E REQUISITI
 Windows x64 e host VST3 x64 compatibile per gli effetti. FL Studio è l'host principale di test; Cubase, Ableton Live e REAPER non sono stati testati completamente. FL Studio non è necessario per l'HUB.
 SIDECHAIN X
 Ducking ritmico del volume ed effetti sidechain.
 REVERSE FX
 Effetti audio al contrario per transizioni creative.
 STUTTER FX
 Tagli e ripetizioni ritmiche.
 REVERB X
 Riverbero spaziale con preset e meter stereo.
 DELAY X
 Delay sincronizzato al tempo con preset e meter stereo.
 COMPRESSOR X
 Compressore VST3 indipendente con 60 preset, curva dinamica, Plasma Energy, lookahead e dinamica stereo avanzata. Chiudi la DAW prima di installarlo o rimuoverlo.

 EQ X
 EQ dinamico indipendente a 16 bande con 48 preset, solo banda e auto gain.

 DRIVE X
 VST3 di saturazione indipendente con sei algoritmi, 48 preset, anteprima armonica e spettro in tempo reale.

 STEREO X
 VST3 indipendente per imaging stereo, larghezza, bilanciamento e monitor di fase.
  AUTO MASTER X
  VST3 indipendente per mastering automatico con tre modalità di analisi, EQ adattivo a sette bande e mastering con riferimento.
 TRANSIENT X
 VST3 indipendente per modellare i transienti multibanda con rilevamento intelligente, crossover regolabili, attacco e sustain, mid/side, delta, compensazione del guadagno, forma d’onda in tempo reale e 64 preset.
 PITCH X
 VST3 indipendente per correzione vocale, analisi automatica, modifica manuale delle note, formanti e armonie.
 METER X
 Misuratore audio portable indipendente, installabile dall'HUB. Il loopback WASAPI potrebbe non acquisire audio tramite ASIO esclusivo.
 AGGIORNAMENTI FX HUB
 Controlla le release ufficiali GitHub del programma. L'installazione richiede conferma.
 AGGIORNAMENTI PLUGIN
 Controlla il catalogo dei plugin; la sostituzione automatica non è attiva.
 SICUREZZA E SHA-256
 SHA-256 verifica l'integrità del file, non l'assenza di malware. Il caricamento su VirusTotal è manuale e può condividere il file con il servizio.
 RILEVAMENTO E DIAGNOSTICA
 Il rilevamento conta gli strumenti installati; la diagnostica verifica percorsi, integrità dei pacchetti, stato di installazione e nomi VST3 conosciuti. Non garantiscono il caricamento nella DAW.
 AGGIORNAMENTI E IMPOSTAZIONI
 Internet è necessario per verificare gli aggiornamenti online. Il controllo plugin confronta le versioni incluse e del catalogo; l'installazione automatica potrebbe non essere disponibile. Le impostazioni offrono temi e cinque lingue. Scarica pacchetto salva il file verificato singolarmente, senza installare o sostituire nulla. FX SHELL si scarica come unico VST3.
 Nelle impostazioni puoi scegliere se ridurre a icona o chiudere l’HUB nell’area di notifica. Fai clic destro sull’icona tray per riaprire o uscire. L’avanzamento conta i pacchetti elaborati; il riepilogo mostra gli esiti.
 RISOLUZIONE DEI PROBLEMI
 Ripeti la scansione VST3, verifica il percorso standard, riavvia la DAW e autorizza l'amministratore. Usa la diagnostica prima di reinstallare.
 SUPPORTO
 https://github.com/djrusso1994/DJ-RUSSO-FX-HUB
 CREDITI
 Sviluppato da Giuseppe Russo — DJ RUSSO.
 """,
 """
 DJ RUSSO FX HUB — GUÍA DEL USUARIO
 INFORMACIÓN
 HUB Windows x64 para trece herramientas: Sidechain X, Reverse FX y Stutter FX (FX SHELL v3.0.3), REVERB X v1.3, DELAY X v1.3, COMPRESSOR X v2.2, EQ X v1.1.1, DRIVE X v1.3.3, STEREO X v1.2.0, AUTO MASTER X v1.4.0, TRANSIENT X v1.2.2, PITCH X v1.4.7 y METER X v1.2.6.
 INSTALACIÓN Y ELIMINACIÓN
 Guarda los proyectos y cierra la DAW y METER X. Selecciona un producto o Instalar todo. Autoriza los permisos de administrador para VST3. FX SHELL instala los tres efectos; REVERB X, DELAY X y COMPRESSOR X, EQ X son independientes. Ruta VST3: C:\Program Files\Common Files\VST3. Vuelve a escanear en la DAW. Eliminar todo elimina los productos gestionados por el HUB y protege las copias VST3 externas.
 COMPATIBILIDAD Y REQUISITOS
 Windows x64 y host VST3 x64 compatible. FL Studio es el host principal de pruebas; Cubase, Ableton Live y REAPER no se han probado completamente. FL Studio no es necesario para el HUB.
 SIDECHAIN X
 Reducción rítmica de volumen y efectos sidechain.
 REVERSE FX
 Efectos de audio invertido para transiciones.
 STUTTER FX
 Cortes y repeticiones rítmicas.
 REVERB X
 Reverberación espacial con presets y medidores estéreo.
 DELAY X
 Delay sincronizado al tempo con presets y medidores estéreo.
 COMPRESSOR X
 Compresor VST3 independiente con 60 presets, curva dinámica, Plasma Energy, lookahead y dinámica estéreo avanzada. Cierra la DAW antes de instalarlo o eliminarlo.

 EQ X
 EQ dinámico independiente de 16 bandas con 48 presets, solo de banda y ganancia automática.

 DRIVE X
 VST3 de saturación independiente con seis algoritmos, 48 presets, vista armónica y espectro en tiempo real.

 STEREO X
 VST3 independiente de imagen estéreo con anchura, balance y monitor de fase.
  AUTO MASTER X
  VST3 independiente de masterización automática con tres modos, EQ adaptativo de siete bandas y referencia.
 TRANSIENT X
 VST3 independiente para transitorios multibanda con detección inteligente, cruces ajustables, ataque y sustain, mid/side, delta, compensación de ganancia, forma de onda en directo y 64 presets.
 PITCH X
 VST3 independiente para corrección vocal, análisis automático, edición manual de notas, formantes y armonías.
 METER X
 Medidor portátil independiente instalable desde el HUB. WASAPI loopback puede no capturar audio ASIO exclusivo.
 ACTUALIZACIONES FX HUB
 Consulta las versiones oficiales de GitHub. La instalación requiere confirmación.
 ACTUALIZACIONES PLUGIN
 Consulta el catálogo; el reemplazo automático no está habilitado.
 SEGURIDAD Y SHA-256
 SHA-256 verifica la integridad, no la ausencia de malware. La subida manual a VirusTotal puede compartir el archivo con el servicio.
 DETECCIÓN Y DIAGNÓSTICO
 La detección cuenta las herramientas instaladas; el diagnóstico comprueba rutas, integridad, estado y nombres VST3 conocidos. No garantizan la carga en la DAW.
 ACTUALIZACIONES Y AJUSTES
 Se necesita Internet para comprobar actualizaciones. Se comparan versiones incluidas y del catálogo; la instalación automática puede no estar disponible. Hay temas y cinco idiomas. Descargar paquete guarda un archivo verificado individual sin instalarlo ni sustituir nada. FX SHELL se descarga como un VST3 compartido.
 En Ajustes puedes elegir si minimizar o cerrar envía HUB al área de notificación. Haz clic derecho en el icono para restaurar o salir. El progreso cuenta paquetes procesados; el informe muestra los resultados.
 SOLUCIÓN DE PROBLEMAS
 Repite el escaneo VST3, comprueba la ruta, reinicia la DAW y autoriza los permisos. Usa el diagnóstico antes de reinstalar.
 SOPORTE
 https://github.com/djrusso1994/DJ-RUSSO-FX-HUB
 CRÉDITOS
 Desarrollado por Giuseppe Russo — DJ RUSSO.
 """,
 """
 DJ RUSSO FX HUB — GUIDE UTILISATEUR
 INFORMATIONS
 HUB Windows x64 pour treize outils : Sidechain X, Reverse FX et Stutter FX (FX SHELL v3.0.3), REVERB X v1.3, DELAY X v1.3, COMPRESSOR X v2.2, EQ X v1.1.1, DRIVE X v1.3.3, STEREO X v1.2.0, AUTO MASTER X v1.4.0, TRANSIENT X v1.2.2, PITCH X v1.4.7 et METER X v1.2.6.
 INSTALLATION ET SUPPRESSION
 Enregistrez les projets et fermez la STAN et METER X. Sélectionnez un produit ou Tout installer. Autorisez les droits administrateur pour les VST3. FX SHELL installe les trois effets ; REVERB X, DELAY X et COMPRESSOR X, EQ X sont indépendants. Chemin VST3 : C:\Program Files\Common Files\VST3. Relancez la recherche dans la STAN. Tout supprimer retire les produits gérés par le HUB et protège les copies VST3 externes.
 COMPATIBILITÉ ET CONFIGURATION
 Windows x64 et hôte VST3 x64 compatible. FL Studio est l'hôte principal de test ; Cubase, Ableton Live et REAPER ne sont pas entièrement testés. FL Studio n'est pas requis pour le HUB.
 SIDECHAIN X
 Ducking rythmique du volume et effets sidechain.
 REVERSE FX
 Effets audio inversés pour les transitions.
 STUTTER FX
 Découpes et répétitions rythmiques.
 REVERB X
 Réverbération spatiale avec presets et vu-mètres stéréo.
 DELAY X
 Delay synchronisé au tempo avec presets et vu-mètres stéréo.
 COMPRESSOR X
 Compresseur VST3 indépendant avec 60 presets, courbe dynamique, Plasma Energy, lookahead et dynamique stéréo avancée. Fermez la STAN avant de l'installer ou de le supprimer.

 EQ X
 EQ dynamique indépendant à 16 bandes avec 48 presets, solo de bande et gain automatique.

 DRIVE X
 VST3 de saturation indépendant avec six algorithmes, 48 presets, aperçu harmonique et spectre en temps réel.

 STEREO X
 VST3 indépendant d’image stéréo avec largeur, balance et contrôle de phase.
  AUTO MASTER X
  VST3 indépendant de mastering automatique avec trois modes, EQ adaptatif à sept bandes et mastering de référence.
 TRANSIENT X
 VST3 indépendant de traitement multibande des transitoires avec détection intelligente, filtres de séparation réglables, attaque et sustain, mid/side, delta, compensation de gain, forme d’onde en direct et 64 presets.
 PITCH X
 VST3 indépendant pour correction vocale, analyse automatique, édition manuelle des notes, formants et harmonies.
 METER X
 Mesureur audio portable indépendant, installable depuis le HUB. Le loopback WASAPI peut ne pas capturer le signal ASIO exclusif.
 MISES À JOUR FX HUB
 Consulte les versions officielles GitHub. L’installation nécessite une confirmation.
 MISES À JOUR PLUGINS
 Consulte le catalogue ; le remplacement automatique est désactivé.
 SÉCURITÉ ET SHA-256
 SHA-256 vérifie l’intégrité, pas l’absence de logiciel malveillant. L’envoi manuel à VirusTotal peut partager le fichier avec le service.
 DÉTECTION ET DIAGNOSTIC
 La détection compte les outils installés ; le diagnostic vérifie les chemins, l'intégrité, l'état et les noms VST3 connus. Ils ne garantissent pas le chargement dans la STAN.
 MISES À JOUR ET PARAMÈTRES
 Internet est requis pour vérifier les mises à jour. Les versions incluses et du catalogue sont comparées ; l'installation automatique peut être indisponible. Thèmes et cinq langues sont proposés. Télécharger le paquet enregistre un fichier vérifié sans installer ni remplacer quoi que ce soit. FX SHELL est un VST3 partagé.
 Les paramètres permettent de réduire ou fermer HUB dans la zone de notification. Faites un clic droit sur son icône pour restaurer ou quitter. La progression compte les paquets traités ; le rapport indique les résultats.
 DÉPANNAGE
 Relancez la recherche VST3, vérifiez le chemin, redémarrez la STAN et autorisez les droits administrateur. Utilisez le diagnostic avant de réinstaller.
 ASSISTANCE
 https://github.com/djrusso1994/DJ-RUSSO-FX-HUB
 CRÉDITS
 Développé par Giuseppe Russo — DJ RUSSO.
 """,
 """
 DJ RUSSO FX HUB — BENUTZERHANDBUCH
 INFORMATIONEN
 Windows-x64-HUB für dreizehn Werkzeuge: Sidechain X, Reverse FX und Stutter FX (FX SHELL v3.0.3), REVERB X v1.3, DELAY X v1.3, COMPRESSOR X v2.2, EQ X v1.1.1, DRIVE X v1.3.3, STEREO X v1.2.0, AUTO MASTER X v1.4.0, TRANSIENT X v1.2.2, PITCH X v1.4.7 und METER X v1.2.6.
 INSTALLATION UND ENTFERNUNG
 Projekte speichern und DAW sowie METER X schließen. Produkt oder Alles installieren wählen. Administratorrechte für VST3 bestätigen. FX SHELL installiert alle drei Effekte; REVERB X, DELAY X und COMPRESSOR X, EQ X sind separat. VST3-Pfad: C:\Program Files\Common Files\VST3. Plugins in der DAW erneut scannen. Alles entfernen entfernt HUB-verwaltete Produkte; externe VST3-Kopien bleiben geschützt.
 KOMPATIBILITÄT UND ANFORDERUNGEN
 Windows x64 und kompatibler VST3-x64-Host. FL Studio ist der primäre Testhost; Cubase, Ableton Live und REAPER sind nicht vollständig getestet. FL Studio ist für den HUB nicht erforderlich.
 SIDECHAIN X
 Rhythmisches Volume-Ducking und Sidechain-Effekte.
 REVERSE FX
 Rückwärts-Audioeffekte für kreative Übergänge.
 STUTTER FX
 Rhythmische Schnitte und Wiederholungen.
 REVERB X
 Räumlicher Hall mit Presets und Stereo-Pegeln.
 DELAY X
 Tempo-synchronisiertes Delay mit Presets und Stereo-Pegeln.
 COMPRESSOR X
 Eigenständiger VST3-Kompressor mit 60 Presets, dynamischer Kurve, Plasma Energy, Lookahead und erweiterter Stereo-Dynamik. DAW vor der Installation oder Entfernung schließen.

 EQ X
 Eigenständiger dynamischer 16-Band-EQ mit 48 Presets, Band-Solo und Auto-Gain.

 DRIVE X
 Eigenständiger Sättigungs-VST3 mit sechs Algorithmen, 48 Presets, harmonischer Vorschau und Live-Spektrum.

 STEREO X
 Eigenständiger Stereo-Imaging-VST3 mit Breite, Balance und Phasenmonitor.
  AUTO MASTER X
  Eigenständiger Mastering-VST3 mit drei Analysemodi, adaptivem Siebenband-EQ und Referenz-Mastering.
 TRANSIENT X
 Eigenständiger Multiband-Transienten-VST3 mit intelligenter Erkennung, einstellbaren Frequenzweichen, Attack und Sustain, Mid/Side, Delta, Pegelabgleich, Live-Wellenform und 64 Presets.
 PITCH X
 Eigenständiger VST3 für Gesangskorrektur, automatische Analyse, manuelle Notenbearbeitung, Formanten und Harmonien.
 METER X
 Eigenständiges portables Audiometer, über den HUB installierbar. WASAPI-Loopback erfasst möglicherweise kein exklusives ASIO-Audio.
 FX HUB UPDATES
 Prüft offizielle GitHub-Releases. Installation erfordert Bestätigung.
 PLUGIN-UPDATES
 Prüft den Katalog; automatischer Austausch ist deaktiviert.
 SICHERHEIT UND SHA-256
 SHA-256 prüft Integrität, nicht Schadsoftwarefreiheit. Manuelles Hochladen zu VirusTotal kann die Datei mit dem Dienst teilen.
 ERKENNUNG UND DIAGNOSE
 Die Erkennung zählt installierte Werkzeuge; die Diagnose prüft Pfade, Integrität, Installationsstatus und bekannte VST3-Dateinamen. Das Laden in der DAW wird nicht garantiert.
 UPDATES UND EINSTELLUNGEN
 Internet ist für Updateprüfungen erforderlich. Enthaltene Versionen werden mit dem Katalog verglichen; automatische Installation ist möglicherweise nicht verfügbar. Designs und fünf Sprachen stehen zur Verfügung. Paket herunterladen speichert eine geprüfte Datei ohne Installation oder Ersatz. FX SHELL ist eine gemeinsame VST3-Datei.
 In den Einstellungen kann HUB beim Minimieren oder Schließen in den Infobereich verschoben werden. Rechtsklick auf das Symbol zum Wiederherstellen oder Beenden. Der Fortschritt zählt bearbeitete Pakete; der Bericht zeigt die Ergebnisse.
 FEHLERBEHEBUNG
 VST3 erneut scannen, Pfad prüfen, DAW neu starten und Administratorrechte bestätigen. Vor Neuinstallation Diagnose verwenden.
 SUPPORT
 https://github.com/djrusso1994/DJ-RUSSO-FX-HUB
 CREDITS
 Entwickelt von Giuseppe Russo — DJ RUSSO.
 """
 };
 private void Guide_Click(object sender,RoutedEventArgs e)=>ShowDocumentation(null);
 private void ProductGuide_Click(object sender,RoutedEventArgs e){
  
  var product=plugins.FirstOrDefault(p=>p.id==selectedProductId);
  if(product!=null){if(product.id==VocalPreview.ProductId&&HubBuildIdentity.IsTest)OpenVocalPreviewGuide();else ShowDocumentation(product.name);}
 }

 // Standalone offline product manuals. No WebView, external scripts or network dependencies.
 private static readonly Dictionary<string,string[][]> ProductManuals=new(StringComparer.OrdinalIgnoreCase){
  ["sidechain-x"]=new string[][]{new string[]{"Rhythmic ducking reduces the level of a sound around each beat or trigger, making space for the kick without permanently reducing the bass.","AUTO follows a rhythmic division; EXTERNAL is intended for a routed sidechain trigger. Amount controls attenuation, Attack and Release shape the entry and recovery, and Mix blends processed and dry audio. Choose the rhythmic division to suit the arrangement.","Insert FX SHELL in the bass mixer track and select Sidechain X. Start with AUTO and a quarter-note division for a four-on-the-floor track. Adjust Amount until the kick becomes clear, then shorten or lengthen Release until the bass returns before the next kick. For EXTERNAL, route the kick to the bass track as a sidechain and configure the host's additional input if exposed.","If the bass disappears, reduce Amount or Mix. If clicking occurs, soften Attack/Release. If external triggering fails, verify routing and host input mapping; use AUTO to isolate the issue."},new string[]{"Il ducking ritmico abbassa il volume intorno a ogni battito o trigger, lasciando spazio alla cassa senza ridurre permanentemente il basso.","AUTO segue una divisione ritmica; EXTERNAL è destinato a un trigger sidechain instradato. Amount regola l'attenuazione, Attack e Release modellano discesa e recupero; Mix miscela segnale originale ed elaborato. Scegli la divisione ritmica in funzione dell'arrangiamento.","Inserisci FX SHELL sul canale mixer del basso e seleziona Sidechain X. Parti da AUTO e una divisione di 1/4 per un brano in quattro. Aumenta Amount finché la cassa emerge, poi regola Release in modo che il basso ritorni prima del colpo seguente. Per EXTERNAL, instrada la cassa come sidechain verso il basso e configura l'ingresso aggiuntivo se esposto dall'host.","Se il basso scompare, riduci Amount o Mix. Se senti click, addolcisci Attack e Release. Se EXTERNAL non reagisce, verifica routing e mappatura degli ingressi; prova AUTO per isolare il problema."}},
  ["reverse-fx"]=new string[][]{new string[]{"Reverse playback creates backward textures and rising transition effects from audio passing through the effect.","The waveform represents the audio being processed. Use the available timing and trigger controls to determine when the reverse effect occurs; use the available blend or bypass controls to compare it against the original. Presets provide starting points rather than fixed rules.","Insert FX SHELL on an FX or vocal mixer channel and select Reverse FX. Loop a short phrase, choose a preset, and audition the effect on a transition. Adjust the timing so that the reversed sound leads into the next downbeat. Automate the effect only where required, or render the result to audio for precise placement.","A reverse effect may need audio to be buffered first; playback from an earlier point can help. If a transition is late, render and align it manually. Use a separate mixer channel if dry transients need to remain intact."},new string[]{"La riproduzione al contrario crea texture invertite e risalite per transizioni partendo dall'audio elaborato.","La forma d'onda rappresenta il materiale elaborato. Usa i controlli disponibili di temporizzazione e trigger per determinare quando applicare il reverse; confronta il risultato con il segnale originale tramite mix o bypass, se presenti. I preset sono punti di partenza.","Inserisci FX SHELL sul canale mixer di una voce o di un effetto e seleziona Reverse FX. Ripeti una frase breve, scegli un preset e ascolta la transizione. Regola il tempo affinché il reverse conduca al battito seguente. Automatizza l'effetto solo dove serve oppure esportalo in audio per posizionarlo con precisione.","Il reverse può richiedere il riempimento del buffer: avvia la riproduzione prima della transizione. Se l'effetto arriva in ritardo, esportalo e riallinealo. Usa un canale separato per preservare i transienti originali."}},
  ["stutter-fx"]=new string[][]{new string[]{"Stutter turns short audio fragments into rhythmic repeats, useful for fills, vocal chops and build-ups.","Timing and trigger settings determine the fragment and repetition rhythm. Use presets and the waveform to audition patterns, and the available mix or bypass to judge their impact. Faster divisions sound more granular; slower divisions make the repeats more recognizable.","Load FX SHELL on a vocal or percussion channel and select Stutter FX. Loop a phrase, choose a moderate rhythmic division and activate the effect near the end of a bar. Try a faster division for the last beat. Keep the main groove dry and use automation or rendered audio to limit the fill to the intended moment.","If repeats obscure the original, shorten the effect or reduce its blend. Check the project tempo and start playback before the fill. If a repeat clicks, choose a less abrupt pattern or use short fades on rendered audio."},new string[]{"Lo stutter trasforma brevi frammenti audio in ripetizioni ritmiche, utili per fill, vocal chop e build-up.","Le impostazioni di tempo e trigger determinano il frammento e il ritmo delle ripetizioni. Usa preset e forma d'onda per ascoltare i pattern; confronta con il segnale originale mediante mix o bypass se disponibili. Divisioni rapide producono un suono più granulare, quelle lente ripetizioni riconoscibili.","Carica FX SHELL sul mixer di una voce o percussione e seleziona Stutter FX. Ripeti una frase, scegli una divisione moderata e attiva l'effetto verso la fine della battuta. Prova una divisione più rapida sull'ultimo battito. Mantieni il groove principale pulito e usa automazione o audio esportato per limitare il fill.","Se le ripetizioni coprono l'originale, riduci durata o mix. Verifica BPM e avvia la riproduzione prima del fill. Per eventuali click, scegli un pattern meno brusco o applica brevi fade all'audio esportato."}},
  ["reverb-x"]=new string[][]{new string[]{"Reverb simulates acoustic reflections and adds space, depth and decay to dry recordings.","Choose a Room, Hall, Plate or Shimmer algorithm if available in your installed build. Decay determines tail length, pre-delay separates the dry attack from reflections, and mix sets the wet proportion. Other tone controls, when present, shape the brightness of the tail. Check the stereo meters.","Insert Reverb X on a vocal track. Start with a short room or plate and a modest wet level; increase decay until the vocal has depth without washing out consonants. For a send channel, use a fully wet setting if supported, then adjust the send level. Try a longer hall on a transition rather than on every drum.","Muddy mix: reduce decay or filter the low frequencies on the reverb return. Harsh tail: reduce brightness or EQ the return. Check output levels and compare at equal loudness."},new string[]{"Il riverbero simula le riflessioni acustiche e aggiunge spazio, profondità e coda ai suoni secchi.","Scegli Room, Hall, Plate o Shimmer se disponibili nella versione installata. Decay determina la durata della coda, pre-delay separa l'attacco dalle riflessioni e Mix imposta la proporzione wet. Gli altri controlli di tono, se presenti, regolano la brillantezza. Osserva i meter stereo.","Inserisci Reverb X sul canale voce. Parti da una room breve o plate con una quantità wet moderata; aumenta Decay fino a ottenere profondità senza perdere le consonanti. Su un canale send imposta, se supportato, il 100% wet e regola il livello di mandata. Prova una hall lunga sulle transizioni anziché su tutta la batteria.","Mix impastato: riduci Decay o filtra le basse sul ritorno. Coda aggressiva: riduci la brillantezza o equalizza il ritorno. Controlla l'uscita e confronta a pari volume."}},
  ["delay-x"]=new string[][]{new string[]{"Delay creates echoes spaced in time, adding rhythmic movement and depth.","Tempo synchronization aligns repeats with the project beat. Time determines spacing, Feedback determines how much signal returns into the delay, and Mix blends echoes with the original where exposed. Stereo meters help monitor the resulting levels.","Insert Delay X on a lead or vocal. Set a tempo-synced quarter-note or eighth-note delay, start with low feedback, and increase the wet level until echoes fill pauses without masking the phrase. On a send, keep the direct track dry and adjust the return. Automate the send at phrase endings for delay throws.","If echoes accumulate, lower feedback and return level. If rhythm is wrong, check host tempo and note division. If the delay masks the next phrase, shorten the feedback or use EQ on the return."},new string[]{"Il delay genera echi distanziati nel tempo, aggiungendo movimento ritmico e profondità.","La sincronizzazione allinea le ripetizioni al beat. Time determina la distanza tra gli echi, Feedback la quantità che rientra nel delay e Mix miscela originale ed echi, se esposti. I meter stereo aiutano a controllare i livelli.","Inserisci Delay X su un lead o una voce. Imposta un delay sincronizzato a 1/4 o 1/8, parti con feedback basso e aumenta la quantità wet fino a riempire le pause senza coprire la frase. Su un send mantieni il canale diretto dry e regola il ritorno. Automatizza la mandata a fine frase per creare delay throw.","Se gli echi si accumulano, riduci feedback e ritorno. Se il ritmo è errato, controlla BPM e divisione. Se copre la frase successiva, riduci feedback o equalizza il ritorno."}},
  ["compressor-x"]=new string[][]{new string[]{"Compression reduces dynamic range, helping a vocal remain intelligible or a drum bus sound more cohesive.","Threshold sets the level above which compression acts; Ratio controls strength; Attack and Release determine how quickly gain reduction engages and recovers. Lookahead anticipates peaks and can introduce latency. Use the compression curve, meters, stereo dynamics and the 60 factory presets to evaluate settings; match the output level before judging.","Place Compressor X after corrective EQ on a vocal. Start with ratio around 3:1 and adjust threshold for roughly 3–6 dB reduction on loud phrases. Adjust attack to preserve articulation and release to avoid pumping. Match output loudness and toggle bypass. For drums, try a slower attack and modest reduction.","If audio sounds flat, reduce ratio or raise threshold. If it pumps, adjust release or input level. If it clips, reduce output gain. Check host delay compensation when lookahead is active."},new string[]{"La compressione riduce la gamma dinamica, rendendo una voce più uniforme o un bus di batteria più coeso.","Threshold definisce la soglia d'intervento, Ratio l'intensità; Attack e Release determinano la velocità di entrata e recupero della riduzione. Lookahead anticipa i picchi e può introdurre latenza. Usa curva, meter, dinamica stereo e 60 preset per valutare le impostazioni; pareggia il volume in uscita.","Inserisci Compressor X dopo l'EQ correttivo sulla voce. Parti da un rapporto circa 3:1 e regola Threshold per ottenere 3–6 dB di riduzione sulle frasi forti. Regola Attack per preservare l'articolazione e Release per evitare pumping. Pareggia il volume e confronta in bypass. Sulla batteria prova un attacco più lento e una riduzione moderata.","Se il suono è piatto, abbassa Ratio o alza Threshold. Se pompa, regola Release o l'ingresso. Se satura, riduci il guadagno di uscita. Verifica la compensazione della latenza quando usi Lookahead."}},
  ["eq-x"]=new string[][]{new string[]{"The 16-band dynamic EQ adjusts tonal balance and can control frequencies only when they become excessive.","Frequency selects the region, Gain boosts or cuts, Q controls bandwidth. Dynamic operation changes gain according to signal level; use the available dynamic settings to limit the action to problematic moments. Band solo helps locate resonances; auto gain helps level comparison. There are 48 presets.","Insert EQ X on a vocal or instrument. Use the spectrum and band solo to locate a resonance, then remove solo and cut a small amount. Use a wider band for tonal adjustments and dynamic treatment for intermittent harshness. Compare with bypass at matched volume. On the master, favor small broad changes.","If the signal sounds thin, reduce the cut or widen Q carefully. If a dynamic band never reacts, inspect its threshold and signal level. Avoid excessive narrow boosts and watch the output for clipping."},new string[]{"L'EQ dinamico a 16 bande corregge l'equilibrio tonale e può attenuare frequenze solo quando diventano eccessive.","Frequency seleziona la zona, Gain aumenta o attenua, Q controlla la larghezza. La modalità dinamica modifica il guadagno in funzione del livello; usa i controlli dinamici disponibili per intervenire nei momenti problematici. Band Solo aiuta a individuare risonanze; Auto Gain facilita il confronto. Sono presenti 48 preset.","Inserisci EQ X su voce o strumento. Usa spettro e solo banda per individuare una risonanza, poi disattiva il solo e attenuala leggermente. Usa bande larghe per il tono e il trattamento dinamico per asprezze intermittenti. Confronta in bypass a pari volume. Sul master preferisci piccoli interventi ampi.","Se il segnale diventa sottile, riduci il taglio o modifica Q. Se una banda dinamica non reagisce, verifica soglia e livello. Evita boost stretti eccessivi e controlla che l'uscita non clippi."}},
  ["drive-x"]=new string[][]{new string[]{"Saturation adds harmonics and changes the perceived density of a signal, from subtle warmth to aggressive distortion.","Six saturation algorithms provide different harmonic responses. Drive determines the intensity of saturation; the live spectrum and harmonic preview help evaluate new harmonics. Use the 48 presets as starting points and match the processed level to the dry signal.","Place Drive X on bass, drums or a synth. Begin with a gentle algorithm and low drive; gradually increase until the source gains definition. For bass, check that the fundamental remains strong. Compare at equal loudness and use parallel processing if desired.","If the sound becomes harsh, lower drive or choose a softer algorithm. If low end weakens, reduce processing or blend with dry audio. Watch gain staging and output clipping."},new string[]{"La saturazione aggiunge armoniche e modifica la densità percepita, dal calore leggero alla distorsione aggressiva.","Sei algoritmi offrono risposte armoniche differenti. Drive determina l'intensità; spettro live e anteprima armonica aiutano a valutare le nuove armoniche. Usa i 48 preset come base e pareggia il livello rispetto all'originale.","Inserisci Drive X su basso, batteria o synth. Parti da un algoritmo morbido e Drive basso, poi aumenta gradualmente fino a ottenere definizione. Sul basso verifica che la fondamentale rimanga presente. Confronta a pari volume e usa elaborazione parallela se desiderata.","Se il suono è aspro, riduci Drive o scegli un algoritmo più morbido. Se le basse si indeboliscono, riduci l'elaborazione o miscela con il dry. Controlla gain staging e clipping in uscita."}},
  ["stereo-x"]=new string[][]{new string[]{"Stereo imaging adjusts perceived width and left/right balance while helping detect phase incompatibility.","Width changes the relationship between center and side information; Balance adjusts left/right weighting. Phase monitoring, vectorscope and spectrum help visualize stereo behavior. A negative correlation or a dramatic loss in mono can indicate cancellation.","Insert Stereo X on pads or a synth bus. Increase width slightly, keep the center stable, and check the phase monitor. Compare the mix in mono using the host. For bass and kick, prioritize mono compatibility rather than maximum width.","If the signal disappears or becomes hollow in mono, reduce width and inspect polarity or upstream effects. If the mix leans to one side, adjust balance carefully and check the source. Avoid relying on visualization alone."},new string[]{"L'imaging stereo regola la larghezza percepita e il bilanciamento sinistra/destra aiutando a individuare incompatibilità di fase.","Width modifica il rapporto tra centro e lati; Balance regola il peso sinistra/destra. Monitor di fase, vectorscope e spettro visualizzano il comportamento stereo. Correlazione negativa o forte perdita in mono possono indicare cancellazioni.","Inserisci Stereo X su pad o bus synth. Aumenta leggermente Width, mantieni stabile il centro e osserva il monitor di fase. Confronta il mix in mono nella DAW. Per basso e cassa privilegia la compatibilità mono anziché la massima larghezza.","Se il suono sparisce o diventa vuoto in mono, riduci Width e verifica polarità ed effetti precedenti. Se il mix pende da un lato, regola Balance con cautela e controlla la sorgente. Non affidarti solo alla visualizzazione."}},
  ["auto-master-x"]=new string[][]{new string[]{"Automatic mastering analyzes the mix and proposes processing for tonal balance and overall level. Reference mastering compares against a chosen reference; it does not guarantee a commercial loudness target.","Three analysis modes, seven-band adaptive EQ, reference matching, 48 presets and level-matched A/B provide different ways to approach the master. Inspect the proposed changes before export and use the level-matched comparison to avoid confusing loudness with improvement.","Place Auto Master X near the end of the master chain on a premaster without clipping. Play a representative loud passage and run the analysis. Let the processing apply, inspect the changes and compare A/B. For reference matching choose a stylistically similar track and follow the plugin's reference workflow. Check loud and quiet passages, then export a test.","If results are too aggressive, change mode or reduce processing where available; correct major mix problems upstream. Avoid stacking excessive limiting. Re-analyze after significant mix changes and verify peak levels with a separate meter."},new string[]{"Il mastering automatico analizza il mix e propone elaborazioni per equilibrio tonale e livello complessivo. Il mastering con riferimento confronta una traccia scelta, senza garantire un target commerciale.","Tre modalità di analisi, EQ adattivo a sette bande, reference matching, 48 preset e A/B a volume compensato offrono diversi approcci. Verifica le modifiche prima dell'esportazione e usa il confronto compensato per non confondere volume e qualità.","Inserisci Auto Master X verso la fine della catena master su un premaster senza clipping. Riproduci una sezione rappresentativa e avvia l'analisi. Lascia applicare l'elaborazione, verifica le modifiche e confronta A/B. Per il riferimento scegli una traccia simile e segui il flusso del plugin. Controlla sezioni forti e deboli ed esporta una prova.","Se il risultato è aggressivo, cambia modalità o riduci l'elaborazione se possibile; correggi nel mix i problemi importanti. Evita limiter eccessivi in cascata. Ripeti l'analisi dopo modifiche significative e controlla i picchi con un meter separato."}},
  ["transient-x"]=new string[][]{new string[]{"Multiband transient shaping changes attacks and sustains independently across frequency regions, useful for drum punch and tail control.","Attack emphasizes or softens the initial hit, Sustain changes the body or tail, crossovers split frequency regions. Smart detection follows transients; Mid/Side targets center or sides, Delta auditions the difference, and gain matching supports fair comparison. Live waveform and 64 presets assist setup.","Insert Transient X on a drum bus. Start with small attack boosts in the region carrying the snare or kick transient; reduce sustain if the room tail is too long. Adjust crossovers to avoid unwanted regions. Listen to Delta briefly, return to normal output and compare at matched gain.","If drums click or sound unnaturally sharp, reduce Attack. If tails vanish, restore Sustain. If the whole signal changes unexpectedly, check crossover and Mid/Side selection. Watch peaks after boosting transients."},new string[]{"Il transient shaper multibanda modifica attacchi e sustain separatamente per zone di frequenza, utile per punch della batteria e controllo delle code.","Attack enfatizza o ammorbidisce il colpo iniziale, Sustain modifica corpo o coda; i crossover dividono le frequenze. Il rilevamento intelligente segue i transienti; Mid/Side interviene su centro o lati, Delta fa ascoltare la differenza e gain matching facilita il confronto. Forma d'onda live e 64 preset aiutano la regolazione.","Inserisci Transient X sul bus batteria. Parti da piccoli aumenti di Attack nella zona del colpo di cassa o rullante; riduci Sustain se la coda della stanza è troppo lunga. Regola i crossover per evitare altre zone. Ascolta Delta brevemente, torna al segnale normale e confronta a pari guadagno.","Se la batteria produce click o è troppo tagliente, riduci Attack. Se le code spariscono, ripristina Sustain. Se cambia tutto il segnale in modo inatteso, verifica crossover e Mid/Side. Controlla i picchi dopo l'aumento dei transienti."}},
  ["pitch-x"]=new string[][]{new string[]{"Vocal pitch correction analyzes monophonic melody and helps align notes to the desired musical scale. Formant processing changes vocal character and harmonies add additional pitched voices.","Select the key and scale to restrict target notes where supported. Automatic analysis identifies pitch; manual note editing corrects specific passages. Adjust correction strength or speed where available to balance natural phrasing and stylized tuning. Formants affect timbre independently of perceived pitch; harmonies should be checked against the song's chords.","Insert Pitch X on an isolated vocal track before reverb and delay. Set the song's key/scale, run or enable analysis, then inspect the detected notes. Correct obvious mistakes manually and audition transitions. Start with gentle correction for natural vocals; use stronger correction for deliberate robotic style. Check formants and harmonies in context.","If notes jump to the wrong pitch, verify key, scale and source isolation. Reduce correction intensity if vibrato disappears. For octave errors, inspect analysis and edit the affected note if possible. Avoid feeding full mixes or chords into a monophonic vocal correction workflow."},new string[]{"La correzione vocale analizza una melodia monofonica e aiuta ad allineare le note alla scala desiderata. Le formanti modificano il carattere vocale e le armonie aggiungono voci intonate.","Seleziona tonalità e scala per limitare le note bersaglio dove supportato. L'analisi automatica rileva l'intonazione; l'editing manuale corregge passaggi specifici. Regola intensità o velocità della correzione se disponibili per bilanciare naturalezza ed effetto stilizzato. Le formanti influenzano il timbro; verifica le armonie rispetto agli accordi.","Inserisci Pitch X sulla voce isolata prima di riverbero e delay. Imposta tonalità e scala del brano, avvia o abilita l'analisi e osserva le note rilevate. Correggi manualmente gli errori evidenti e ascolta le transizioni. Parti con correzione leggera per una voce naturale; aumentala per un effetto robotico voluto. Verifica formanti e armonie nel mix.","Se le note saltano verso altezze errate, verifica tonalità, scala e isolamento della voce. Riduci la correzione se scompare il vibrato. Per errori di ottava controlla l'analisi e modifica la nota se possibile. Evita mix completi o accordi in un flusso di correzione vocale monofonica."}},
  ["meter-x"]=new string[][]{new string[]{"METER X is a standalone monitoring application, not a VST3 audio effect. It helps visualize audio signals without altering the mix.","Use available level meters to monitor peaks and headroom, waveform to inspect time-domain behavior, and spectrum to inspect frequency distribution. Select the appropriate audio capture device where exposed. Display refresh settings affect visual smoothness, not audio quality.","Launch METER X from the HUB. Play a track in FL Studio or another application through a Windows playback device captured by the meter. Confirm the display responds. Watch loud sections for clipping and inspect bass, mids and highs. Compare tracks at similar loudness; use a calibrated loudness meter if exact delivery targets are required.","If no signal appears, check the selected Windows playback device and volume. WASAPI loopback may not capture exclusive ASIO output; try a shared Windows audio driver or a compatible routing path. Lower display refresh or disable unused modules if performance is poor."},new string[]{"METER X è un'applicazione di monitoraggio standalone, non un effetto VST3. Visualizza il segnale senza modificare il mix.","Usa i meter disponibili per picchi e headroom, la forma d'onda per il comportamento temporale e lo spettro per la distribuzione in frequenza. Seleziona il dispositivo di acquisizione corretto dove disponibile. Il refresh del display influisce sulla fluidità visiva, non sulla qualità audio.","Avvia METER X dall'HUB. Riproduci un brano in FL Studio o un'altra applicazione attraverso un dispositivo Windows acquisibile dal meter. Verifica che il display risponda. Osserva le sezioni forti per il clipping e controlla basse, medie e alte. Confronta a volume simile; per target di consegna precisi usa un misuratore di loudness calibrato.","Se non appare segnale, controlla dispositivo di riproduzione Windows e volume. WASAPI loopback potrebbe non catturare ASIO esclusivo: prova un driver condiviso o routing compatibile. Riduci refresh o moduli inutilizzati se le prestazioni sono basse."}},
  ["synth-x"]=new string[][]{new string[]{"Planned instrument. It is not yet a released plugin.","The final synthesis engine, controls and preset browser are not documented until the build is validated.","No installation or FL Studio workflow is available in this HUB release.","Check the HUB catalog for an official release before attempting installation."},new string[]{"Strumento in sviluppo, non ancora pubblicato.","Motore di sintesi, controlli e browser preset definitivi saranno documentati dopo la validazione della build.","In questa versione dell'HUB non è disponibile un flusso di installazione o utilizzo in FL Studio.","Controlla il catalogo dell'HUB per il rilascio ufficiale."}},
  ["vocal-remover-x"]=new string[][]{new string[]{"Planned audio separation tool; not released.","Final controls, formats and processing capabilities are not yet confirmed.","No installation or processing workflow is available in this HUB release.","Consult the HUB catalog for the official release."},new string[]{"Strumento di separazione audio in sviluppo, non pubblicato.","Controlli, formati e capacità di elaborazione definitivi non sono ancora confermati.","In questa versione dell'HUB non è disponibile un flusso di installazione o elaborazione.","Consulta il catalogo dell'HUB per il rilascio ufficiale."}},
 };

 // Parameter reference based on the published plugin interfaces; unverified labels are described generically.
 private static readonly Dictionary<string,string[][]> ProductControlReference=new(StringComparer.OrdinalIgnoreCase){
  ["sidechain-x"]=new string[][]{new string[]{"Amount","Depth of attenuation in the pumping cycle; increase for stronger ducking.","Profondità dell'attenuazione nel ciclo: aumentala per un ducking più marcato."},new string[]{"Mix","Dry/processed blend in percent; reduce to preserve more original level.","Miscela dry/elaborato in percentuale; riducila per conservare più segnale originale."},new string[]{"Rate (Hz)","Cycles per second in free-running operation; 2 Hz corresponds to two cycles per second. Match the trigger mode to the beat.","Cicli al secondo in modalità libera; 2 Hz equivalgono a due cicli al secondo. Adatta il trigger al beat."},new string[]{"Release (ms)","Recovery smoothing in milliseconds; larger values soften abrupt gain changes.","Smussamento del recupero in millisecondi; valori maggiori rendono meno brusche le variazioni."},new string[]{"Pumping Curve","Editable envelope; lower points reduce level more, higher points restore it. Shape the curve to leave room for the kick.","Inviluppo modificabile: punti bassi attenuano, punti alti ripristinano il livello. Disegna una curva che lasci spazio alla cassa."},new string[]{"GR","Gain reduction in dB; indicates the current attenuation, not output loudness.","Riduzione di guadagno in dB; indica l'attenuazione corrente, non il volume finale."},new string[]{"Main / Presets / Trigger / Monitor","Switch between processing, preset management, trigger settings and signal monitoring.","Passa tra elaborazione, gestione preset, impostazioni trigger e monitoraggio."},new string[]{"Preset / Name / Save Preset","Choose a starting curve, name your settings and save them for reuse.","Scegli una curva iniziale, assegna un nome alle impostazioni e salvale."},new string[]{"Reset Curve / Rename / Delete","Restore the curve or manage a selected user preset; save before resetting.","Ripristina la curva o gestisci il preset utente selezionato; salva prima di ripristinare."},new string[]{"Import / Export","Transfer presets between installations using the supported format.","Trasferisci preset tra installazioni nel formato supportato."},new string[]{"Bypass","Compare against the untreated signal.","Confronta con il segnale non elaborato."}},
  ["reverse-fx"]=new string[][]{new string[]{"Load Audio","Import a supported audio file for editing; it is not necessary to feed a live mixer signal.","Importa un file audio supportato da elaborare; non è necessario inviare audio live dal mixer."},new string[]{"Auto Slice","Automatically select a fragment; audition the result and refine its edges.","Seleziona automaticamente un frammento; ascoltalo e rifinisci i bordi."},new string[]{"Waveform / selection","Drag the selection to move it; drag its edges to trim the source region. Read the start and end times below.","Trascina la selezione per spostarla e i bordi per tagliarla. Leggi i tempi di inizio e fine sotto il grafico."},new string[]{"Zoom / overview","Inspect the selected region more closely; use the overview to locate another section.","Esamina da vicino la regione selezionata e usa la panoramica per individuare altre sezioni."},new string[]{"Effect Library","Choose an available processing preset before generating the clip.","Scegli un preset di elaborazione disponibile prima di generare il clip."},new string[]{"Reverb (%)","Amount of reverberant effect; increase for a more spacious texture.","Quantità di riverbero; aumentala per una texture più spaziosa."},new string[]{"Room Size (%)","Virtual space size; larger values generally produce a more expansive tail.","Dimensione dello spazio virtuale; valori maggiori generano generalmente una coda più ampia."},new string[]{"Brightness (%)","Tone of the effect; reduce if the result becomes harsh.","Timbro dell'effetto; riducila se il risultato è troppo brillante."},new string[]{"Rise Time (s)","Duration of the rising reverse effect; match the transition length.","Durata della risalita reverse; adattala alla lunghezza della transizione."},new string[]{"Output (dB)","Final level of the generated sound; reduce if peaks overload.","Livello finale del suono generato; abbassalo se i picchi saturano."},new string[]{"Voice After FX","Option for including the original voice after the effect; audition both states.","Opzione per includere la voce originale dopo l'effetto; ascolta entrambi gli stati."},new string[]{"Play / Stop / Drag Clip","Preview or stop the result, then drag the generated clip into the FL Studio Playlist.","Ascolta o interrompi l'anteprima, poi trascina il clip generato nella Playlist di FL Studio."}},
  ["stutter-fx"]=new string[][]{new string[]{"Load Audio / Auto Slice","Import source audio and select an automatic fragment, then trim it manually if necessary.","Importa l'audio e seleziona un frammento automatico, poi rifiniscilo manualmente."},new string[]{"Rate","Musical repeat division, e.g. 1/16; smaller note divisions create faster repeats.","Divisione musicale delle ripetizioni, per esempio 1/16; divisioni più piccole generano ripetizioni più rapide."},new string[]{"Repeats","Number of repetitions; more repeats create a longer rhythmic pattern.","Numero di ripetizioni; aumentalo per un pattern ritmico più lungo."},new string[]{"Manual BPM / Host BPM","Use a manually entered tempo or the host tempo when the host option is enabled.","Usa il BPM inserito manualmente oppure quello della DAW quando Host BPM è attivo."},new string[]{"Effect Library","Select an available effect or pattern as a starting point.","Seleziona un effetto o pattern disponibile come base."},new string[]{"Waveform / Drag Clip","Move or trim the selected region, preview and drag the processed clip to the Playlist.","Sposta o taglia la regione, ascolta e trascina il clip elaborato nella Playlist."},new string[]{"Fade (ms)","Smooths fragment boundaries; increase slightly if repetitions click.","Smussa i bordi dei frammenti; aumentalo leggermente in presenza di click."},new string[]{"Pan (%)","Controls stereo panning behavior; listen in headphones and mono.","Regola il comportamento del panorama stereo; ascolta in cuffia e in mono."},new string[]{"Chorus (%)","Adds modulated doubling and thickness.","Aggiunge raddoppio modulato e spessore."},new string[]{"Phaser (%)","Adds sweeping phase coloration.","Aggiunge colorazione mediante variazioni di fase."},new string[]{"Blackverb (%)","Amount of the dedicated reverb effect; use sparingly for clean rhythmic repeats.","Quantità del riverbero dedicato; usala con moderazione per ripetizioni nitide."},new string[]{"Output (dB)","Controls generated clip level before export.","Regola il livello del clip generato prima dell'esportazione."},new string[]{"Play / Stop","Audition the processed fragment and stop preview.","Ascolta il frammento elaborato e interrompi l'anteprima."}},
  ["reverb-x"]=new string[][]{new string[]{"Decay (s)","Tail duration in seconds; short values retain clarity, long values create sustained ambience.","Durata della coda in secondi; valori brevi conservano definizione, lunghi creano ambiente."},new string[]{"Pre-Delay (ms)","Gap between dry attack and reverberation; increase to separate a vocal from its tail.","Ritardo tra attacco dry e riverbero; aumentalo per separare la voce dalla coda."},new string[]{"Size (%)","Virtual acoustic space size; affects the perceived scale of reflections.","Dimensione dello spazio virtuale; influenza la percezione delle riflessioni."},new string[]{"Damping (%)","Damps high-frequency energy in the tail; increase for a darker, smoother decay.","Smorza l'energia delle alte nella coda; aumentalo per un riverbero più scuro e morbido."},new string[]{"Width (%)","Stereo spread of the reverb; reduce when mono compatibility suffers.","Apertura stereo del riverbero; riducila se la compatibilità mono peggiora."},new string[]{"Mix (%)","Proportion of wet reverb relative to dry signal; use 100% wet on a dedicated send if desired.","Proporzione wet rispetto al dry; usa 100% wet su un send dedicato se desiderato."},new string[]{"Room / Hall / Plate / Cathedral / Ambient","Visible factory preset shortcuts: short space, large hall, plate character, long space and atmospheric texture.","Scorciatoie preset visibili: ambiente breve, sala ampia, piastra, spazio lungo e texture atmosferica."},new string[]{"Freeze / Tail / Live","Display-related controls in the reverb-tail area; use them to inspect the tail or live behavior. Verify Freeze behavior in the installed build before using it as a sound effect.","Controlli nell'area della coda: usali per esaminare la coda o il comportamento live. Verifica Freeze nella build installata prima di utilizzarlo come effetto sonoro."},new string[]{"IN / OUT L/R","Stereo level meters; check input and output peaks separately.","Meter stereo; controlla separatamente picchi di ingresso e uscita."},new string[]{"A / B / Undo / Redo","Compare two settings and reverse or restore recent edits.","Confronta due configurazioni e annulla o ripeti le modifiche."},new string[]{"Search / Category / Star / arrows","Locate presets, filter the library and navigate; the star is for favourites.","Cerca e filtra i preset, naviga con le frecce; la stella riguarda i preferiti."},new string[]{"Save / Rename / Delete / Import / Export","Manage user presets; export a backup before deleting.","Gestisci i preset utente; esporta un backup prima di eliminare."},new string[]{"Bypass","Compare the dry input against the processed result.","Confronta l'ingresso dry con il risultato elaborato."}},
  ["delay-x"]=new string[][]{new string[]{"Time (ms)","Delay interval in milliseconds when free timing is used.","Intervallo del delay in millisecondi in modalità libera."},new string[]{"Feedback (%)","Amount fed back into the delay; higher values increase repeats and can build up energy.","Quantità reinviata nel delay; valori alti aumentano le ripetizioni e possono accumulare energia."},new string[]{"Mix (%)","Dry/wet balance; set low on inserts or fully wet on dedicated sends.","Bilanciamento dry/wet; basso sugli insert o completamente wet sui send dedicati."},new string[]{"Width (%)","Stereo spread of echoes; check mono compatibility.","Apertura stereo degli echi; verifica la compatibilità mono."},new string[]{"Low Cut (Hz)","Removes low-frequency content from the delay path to reduce muddiness.","Rimuove basse dal percorso del delay per ridurre l'impasto."},new string[]{"High Cut (Hz)","Reduces high-frequency content above the chosen region; lowers brightness.","Riduce le alte oltre la zona scelta; attenua la brillantezza."},new string[]{"Ducking (%)","Reduces echoes while the source plays, allowing them to emerge in gaps.","Attenua gli echi durante il segnale originale, facendoli emergere nelle pause."},new string[]{"Modulation (%)","Adds movement to delay timing or coloration; start gently.","Aggiunge movimento al tempo o alla colorazione del delay; parti con valori bassi."},new string[]{"Mode / Character","Choose the routing style and tonal character available in the drop-down menus.","Scegli il tipo di routing e il carattere timbrico disponibili nei menu."},new string[]{"Division / Sync / Tap","Select a musical division and sync to host tempo; Tap sets timing by tapping when applicable.","Seleziona una divisione musicale e sincronizza al BPM della DAW; Tap imposta il tempo battendo quando applicabile."},new string[]{"Freeze / Trails","Freeze retains the delay content; Trails allows tails to persist when supported. Avoid uncontrolled feedback and listen at safe levels.","Freeze mantiene il contenuto del delay; Trails consente alle code di proseguire dove supportato. Evita feedback incontrollato e ascolta a livelli moderati."},new string[]{"Echo Display / IN OUT","Visualize repeat timing and stereo input/output levels.","Visualizza la distribuzione temporale degli echi e i livelli stereo di ingresso/uscita."},new string[]{"A / B / A > B / Undo / Redo / Lock","Compare configurations, copy A to B, undo edits and use Lock to retain the settings indicated by the interface.","Confronta configurazioni, copia A in B, annulla modifiche e usa Lock per mantenere le impostazioni indicate dall'interfaccia."},new string[]{"Preset / Save / Load / Reset / Bypass","Select, store or load settings, restore defaults and compare with the original signal.","Seleziona, salva o carica impostazioni, ripristina i valori e confronta con l'originale."}},
  ["compressor-x"]=new string[][]{new string[]{"Threshold (dB)","Level at which compression begins; lower threshold generally means more reduction.","Livello di inizio compressione; abbassando la soglia generalmente aumenta la riduzione."},new string[]{"Ratio","Compression strength; 4:1 means 4 dB above threshold ideally become 1 dB at output before makeup.","Intensità: con 4:1, idealmente 4 dB sopra soglia diventano 1 dB in uscita prima del Makeup."},new string[]{"Attack (ms)","Speed of engagement; slower attack retains more initial transient.","Velocità di intervento; un attacco lento conserva maggiormente il transiente iniziale."},new string[]{"Release (ms)","Speed of gain recovery; too short can pump, too long may suppress following notes.","Velocità di recupero; troppo breve può pompare, troppo lunga attenuare le note successive."},new string[]{"Knee (dB)","Transition softness around threshold; larger knee gives smoother engagement.","Morbidezza intorno alla soglia; valori maggiori rendono l'intervento più graduale."},new string[]{"Makeup (dB)","Compensates for reduced level; compare at matched loudness.","Compensa il livello perso; confronta a pari volume."},new string[]{"Mix (%)","Parallel compression blend; lower values retain more uncompressed transient.","Miscela di compressione parallela; valori minori conservano più transiente originale."},new string[]{"SC Filter (Hz)","Changes low-frequency contribution to the detector; can reduce kick/bass-driven pumping.","Modifica il contributo delle basse al rilevatore; può limitare il pumping causato da cassa e basso."},new string[]{"Detector / Sidechain / Character","Select detection method, trigger source and compression character. External sidechain requires host routing.","Seleziona metodo di rilevamento, sorgente trigger e carattere. La sidechain esterna richiede routing nella DAW."},new string[]{"Auto Gain / Auto Release","Automatic level compensation and release behavior; check results against manual settings.","Compensazione automatica del livello e comportamento automatico del release; confronta con la regolazione manuale."},new string[]{"SC Listen / Stereo Link","Audition detector signal; link stereo dynamics to reduce image shifts.","Ascolta il segnale del detector; collega la dinamica stereo per limitare spostamenti dell'immagine."},new string[]{"Compression Curve / GR / IN OUT","Curve shows input/output relationship; GR measures gain reduction; meters show channel levels.","La curva mostra il rapporto ingresso/uscita; GR indica riduzione e i meter i livelli dei canali."},new string[]{"Advanced / Lookahead","Advanced processing options; lookahead anticipates peaks and can introduce latency.","Opzioni avanzate; Lookahead anticipa i picchi e può introdurre latenza."},new string[]{"Reset Peaks / Bypass","Clear peak holds and compare without compression.","Azzera i picchi memorizzati e confronta senza compressione."},new string[]{"A / B / A > B / Undo / Redo / Lock / Save / Load / Reset","Compare, copy and manage settings, revert edits and recall presets; check Lock's retained parameters in the interface.","Confronta, copia e gestisci impostazioni, annulla modifiche e richiama preset; verifica quali parametri mantiene Lock."}},
  ["eq-x"]=new string[][]{new string[]{"Band 1–16 / Enable","Choose the band to edit and activate it; inactive bands do not contribute processing.","Seleziona la banda da modificare e attivala; le bande disattivate non elaborano."},new string[]{"Frequency (Hz)","Center or cutoff frequency, depending on selected filter type.","Frequenza centrale o di taglio secondo il filtro scelto."},new string[]{"Gain (dB)","Boost or cut for applicable filter types; positive boosts, negative cuts.","Aumento o attenuazione per i filtri compatibili; positivo aumenta, negativo attenua."},new string[]{"Q / Width","Bandwidth or resonance; higher Q usually narrows a bell filter.","Larghezza o risonanza; Q maggiore generalmente restringe una campana."},new string[]{"Output (dB)","Final output trim for headroom and level matching.","Regolazione finale per headroom e confronto a pari volume."},new string[]{"Filter type / channel mode","Choose a curve such as Bell and the processing channel mode available in the menu.","Scegli una curva come Bell e la modalità di elaborazione dei canali disponibile nel menu."},new string[]{"Pro Band / dynamic EQ","Advanced settings for the selected band; use dynamic processing for level-dependent correction and inspect its trigger controls.","Impostazioni avanzate della banda; usa l'elaborazione dinamica per correzioni dipendenti dal livello e verifica i controlli di trigger."},new string[]{"Band Solo / Auto Gain","Isolate a band for diagnosis; level compensation helps comparison. Leave solo disabled for normal listening.","Isola la banda per la diagnosi; la compensazione facilita il confronto. Disattiva il solo per l'ascolto normale."},new string[]{"Spectrum IN / OUT / FFT","Frequency analysis of input and output; horizontal axis Hz, vertical display dB. Compare trends rather than chasing every peak.","Analisi in frequenza di ingresso e uscita; asse orizzontale Hz, verticale dB. Confronta tendenze senza inseguire ogni picco."},new string[]{"Freeze / Bypass","Hold the analyzer display for inspection; compare processing against the source with Bypass.","Ferma l'analizzatore per esaminarlo; confronta l'elaborazione con il dry tramite Bypass."},new string[]{"Browse / Save / Load / Undo / Redo / A / B","Find and manage presets, revert edits and compare two configurations.","Cerca e gestisci preset, annulla modifiche e confronta due configurazioni."}},
  ["drive-x"]=new string[][]{new string[]{"Drive","Increases the amount of saturation and harmonic generation; excessive drive may crush transients.","Aumenta saturazione e generazione armonica; valori eccessivi possono schiacciare i transienti."},new string[]{"Algorithm / character","Select among six saturation algorithms; compare at equal loudness to hear their actual tonal differences.","Seleziona tra sei algoritmi di saturazione; confronta a pari volume per percepire le differenze timbriche."},new string[]{"Harmonic preview","Visualizes the harmonic coloration produced by the selected processing; it is not a substitute for listening.","Visualizza la colorazione armonica dell'elaborazione; non sostituisce l'ascolto."},new string[]{"Live spectrum","Displays frequency content; inspect added high-frequency energy and low-end balance.","Mostra il contenuto in frequenza; controlla energia aggiunta sulle alte ed equilibrio delle basse."},new string[]{"Presets","48 starting configurations; choose a gentle setting before increasing drive.","48 configurazioni iniziali; scegli un preset delicato prima di aumentare Drive."},new string[]{"Gain staging","Adjust upstream or downstream gain to compare fairly and avoid overload; use the plugin's level controls if present.","Regola il guadagno prima o dopo il plugin per confrontare correttamente ed evitare saturazione; usa i controlli di livello se presenti."}},
  ["stereo-x"]=new string[][]{new string[]{"Width (%)","Stereo spread; 100% is the neutral starting point shown in the interface. Increasing width can reduce mono compatibility.","Apertura stereo; 100% è il punto di partenza neutro mostrato. Aumentarla può ridurre la compatibilità mono."},new string[]{"Balance (%)","Left/right weighting; 0% centers the balance.","Peso sinistra/destra; 0% mantiene il bilanciamento centrale."},new string[]{"Bass Freq (Hz) / Bass Mono","Set the low-frequency boundary and enable mono bass processing as desired.","Imposta il limite delle basse e attiva l'elaborazione mono del basso quando necessario."},new string[]{"Mid / Side (dB)","Trim center and difference components separately; avoid excessive side boosts.","Regola separatamente centro e differenza; evita aumenti eccessivi dei lati."},new string[]{"Mix (%)","Blend processed and original signal.","Miscela segnale elaborato e originale."},new string[]{"Stereo / Swap L/R / Mid Solo / Side Solo / Left Solo / Right Solo","Normal playback, reverse channels or isolate components for inspection; restore Stereo after monitoring.","Riproduzione normale, scambio canali o isolamento componenti per verifica; torna a Stereo dopo il monitoraggio."},new string[]{"Mono Check / Bypass","Audition a mono fold-down to spot cancellation; bypass processing for comparison.","Ascolta in mono per rilevare cancellazioni; escludi l'elaborazione per confronto."},new string[]{"Phase monitor / correlation","+1 indicates closely aligned channels, near 0 weak correlation, negative values possible cancellation in mono.","+1 indica canali molto allineati, circa 0 correlazione debole, valori negativi possibili cancellazioni in mono."},new string[]{"Vectorscope / spectrum / peak meters","Inspect stereo distribution, frequency content and input/output levels.","Controlla distribuzione stereo, contenuto in frequenza e livelli ingresso/uscita."},new string[]{"Advanced / A / B / Undo / Redo / Save / Load","Access advanced settings, compare and store configurations.","Accedi alle opzioni avanzate, confronta e salva configurazioni."},new string[]{"Preset / Find / Favourites","Browse and find presets and manage favourites.","Naviga e cerca i preset, gestisci i preferiti."}},
  ["auto-master-x"]=new string[][]{new string[]{"Input / Ingresso (dB)","Trim the signal entering the mastering chain; leave headroom and avoid clipping.","Regola il segnale in ingresso alla catena; conserva headroom ed evita clipping."},new string[]{"Low / High tone (dB)","Adjust low- and high-frequency tonal balance; use small changes on a complete mix.","Regola il bilanciamento delle basse e alte; usa variazioni contenute sul mix completo."},new string[]{"Compression (%)","Sets compression intensity; check gain reduction and preserve musical dynamics.","Imposta l'intensità della compressione; osserva la riduzione e preserva la dinamica."},new string[]{"Peak Limit (dB)","Sets the limiter peak ceiling; verify exported true peaks independently if delivery requires a specific ceiling.","Imposta il limite del limiter; verifica indipendentemente i true peak esportati se è richiesto un limite preciso."},new string[]{"Mix (%) / Output (dB)","Blend processed and dry signal, then trim final level. Check peaks after changing output.","Miscela elaborato e dry, poi regola il livello finale. Controlla i picchi dopo aver variato l'uscita."},new string[]{"Target RMS (dB)","RMS level objective for analysis, not a universal LUFS or streaming target.","Obiettivo RMS per l'analisi, non un target universale LUFS o streaming."},new string[]{"Analyze / progress / Reset","Start analysis on representative playback, monitor progress, inspect applied results; reset when starting over.","Avvia l'analisi durante una riproduzione rappresentativa, controlla il progresso, verifica il risultato applicato; ripristina per ripartire."},new string[]{"Reference / Import Audio / Remove","Open reference mastering, load or remove a similar reference track.","Apri il mastering di riferimento, carica o rimuovi una traccia simile."},new string[]{"Matching intensity (%)","Controls how strongly the reference comparison influences matching; avoid forcing unrelated mixes to match.","Regola l'intensità dell'adattamento; evita di forzare mix diversi a coincidere."},new string[]{"Measure A/B / Level match","Measure both slots as directed by the interface and compare at matched loudness.","Misura entrambi gli slot seguendo l'interfaccia e confronta a pari volume."},new string[]{"Spectrum IN / OUT","Compare spectral balance before and after the mastering process.","Confronta l'equilibrio spettrale prima e dopo il mastering."},new string[]{"LUFS-I / LUFS-S / LUFS-M","Integrated, short-term and momentary loudness; evaluate different time scales rather than a single snapshot.","Loudness integrata, a breve termine e momentanea; valuta diverse scale temporali."},new string[]{"Peak / RMS / dBTP / GR","Peak is the maximum sample level, RMS average energy, dBTP estimated true peak, GR limiter/compressor attenuation.","Peak è il picco campione, RMS l'energia media, dBTP il true peak stimato, GR l'attenuazione di limiter/compressore."},new string[]{"DR / CF / Corr / Clip","Dynamics indicators, crest factor, stereo correlation and clipping indication; interpret together with listening.","Indicatori dinamici, fattore di cresta, correlazione stereo e clipping; interpretali insieme all'ascolto."},new string[]{"Preset / A / B / Undo / Redo / Bypass","Choose and compare starting points, undo changes and compare untreated output at similar loudness.","Scegli e confronta preset, annulla modifiche e confronta con il segnale originale a volume simile."}},
  ["transient-x"]=new string[][]{new string[]{"Attack (%)","Emphasizes or softens the leading edge of hits; positive values increase attack, negative values soften it.","Enfatizza o ammorbidisce l'inizio dei colpi; positivo aumenta, negativo attenua."},new string[]{"Sustain (%)","Adjusts the body or tail of sounds independently of the initial hit.","Modifica corpo o coda separatamente dal colpo iniziale."},new string[]{"Punch (%)","Additional impact shaping; increase moderately to avoid overemphasized peaks.","Modellazione aggiuntiva dell'impatto; aumentala moderatamente per evitare picchi eccessivi."},new string[]{"Sensitivity (%)","Detection sensitivity; increase if quiet transients are missed, decrease if unwanted events trigger.","Sensibilità del rilevamento; aumentala se mancano transienti deboli, riducila per eventi indesiderati."},new string[]{"Recovery (ms)","Recovery timing of the transient detector; tune it to the spacing of hits.","Tempo di recupero del rilevatore; adattalo alla distanza dei colpi."},new string[]{"Mix (%)","Parallel blend between original and shaped signal.","Miscela parallela tra originale ed elaborato."},new string[]{"Input / Output (dB)","Input trim affects detection and headroom; output trim controls final level.","Il guadagno ingresso influenza rilevamento e headroom; l'uscita regola il livello finale."},new string[]{"Clip Ceiling (dB) / Soft Clip","Ceiling and soft clipping option; use carefully and verify output peaks.","Limite e opzione soft clipping; usali con cautela e verifica i picchi."},new string[]{"Multiband / crossover sliders (Hz)","Enable frequency split and adjust the low/mid and mid/high boundaries.","Attiva la divisione in frequenza e regola i limiti basse/medie e medie/alte."},new string[]{"Low / Mid / High Amount (%)","Scale shaping intensity for each frequency band.","Scala l'intensità dell'elaborazione per ciascuna banda."},new string[]{"Detection mode / Stereo mode","Select the detector style and channel processing (including mid/side where available).","Seleziona stile del rilevatore e trattamento canali (incluso mid/side se disponibile)."},new string[]{"Delta / Auto Listen","Listen to the processing difference or relevant audition signal; return to normal listening before export.","Ascolta la differenza o il segnale di verifica pertinente; torna all'ascolto normale prima di esportare."},new string[]{"Auto Gain / Gain Match","Compensate or compare changes in level; verify by ear at matched loudness.","Compensa o confronta variazioni di livello; verifica a pari volume."},new string[]{"OS","Oversampling option; may affect CPU usage and latency.","Opzione oversampling; può influire su CPU e latenza."},new string[]{"Waveform / transient history / Peak RMS","Compare waveforms, view detected attacks and inspect levels.","Confronta forme d'onda, visualizza attacchi rilevati e controlla livelli."},new string[]{"Freeze / Reset Peaks","Hold the display or reset peak indications.","Ferma la visualizzazione o azzera le indicazioni di picco."},new string[]{"Preset / Save / Load / Reset / Undo / Redo / A / B / Bypass","Manage settings, compare versions and revert changes.","Gestisci impostazioni, confronta versioni e annulla modifiche."}},
  ["pitch-x"]=new string[][]{new string[]{"Key / scale","Choose the song's musical key and scale when available; wrong note targets can cause incorrect correction.","Scegli tonalità e scala quando disponibili; note bersaglio errate possono produrre correzioni sbagliate."},new string[]{"Automatic analysis","Analyzes the detected pitch of an isolated vocal; check detected notes before editing.","Analizza l'intonazione rilevata di una voce isolata; verifica le note prima di modificarle."},new string[]{"Manual note editor","Correct individual detected notes rather than applying extreme correction to the whole track.","Correggi singole note rilevate anziché applicare una correzione estrema a tutta la traccia."},new string[]{"Correction intensity / speed","Where exposed, control how much and how quickly pitch moves toward target; fast settings can sound intentionally artificial.","Se presenti, regolano quantità e velocità della correzione; valori rapidi possono generare un effetto artificiale voluto."},new string[]{"Formants","Change vocal timbre; compare without shifting formants for natural results.","Modificano il timbro vocale; confronta senza alterare le formanti per risultati naturali."},new string[]{"Harmonies","Additional pitched voices; choose intervals compatible with the chord progression.","Voci aggiuntive intonate; scegli intervalli compatibili con gli accordi."},new string[]{"Pitch history / visualization","Use the detected pitch trace to locate unstable notes and compare changes with listening.","Usa la traccia di intonazione per individuare note instabili e confronta le modifiche all'ascolto."}},
  ["meter-x"]=new string[][]{new string[]{"Waveform","Time-domain view of signal shape; flat or repeatedly squared peaks may suggest clipping.","Vista temporale della forma del segnale; picchi piatti o squadrati ripetuti possono indicare clipping."},new string[]{"Frequency Bands","Grouped low, mid and high frequency energy; compare balance at similar listening level.","Energia raggruppata in basse, medie e alte; confronta il bilanciamento a livelli simili."},new string[]{"Spectrum","Frequency-by-frequency distribution; use it to inspect resonances and bass extension.","Distribuzione per frequenza; usala per controllare risonanze ed estensione delle basse."},new string[]{"Spectrogram","Frequency energy over time; bright regions reveal sustained or changing frequency activity.","Energia in frequenza nel tempo; le aree luminose mostrano attività sostenuta o variabile."},new string[]{"Loudness","Read the actual unit displayed. A dBFS/RMS estimate is not necessarily standardized LUFS.","Leggi l'unità effettivamente mostrata. Una stima dBFS/RMS non equivale necessariamente a LUFS standard."},new string[]{"Peak / RMS","Peak shows maximum sample level; RMS represents average signal energy.","Peak mostra il massimo livello campione; RMS rappresenta l'energia media."},new string[]{"Correlation","Ranges from -1 to +1; negative values may indicate mono cancellation.","Va da -1 a +1; valori negativi possono indicare cancellazioni in mono."},new string[]{"Vectorscope","Visualizes stereo distribution; narrow centered signals are generally more mono-like.","Visualizza distribuzione stereo; segnali stretti e centrati sono generalmente più simili al mono."},new string[]{"Settings / module buttons","Customize available panels and display performance; hiding a module does not change the audio.","Personalizza pannelli disponibili e prestazioni grafiche; nascondere un modulo non modifica l'audio."},new string[]{"WASAPI Loopback","Captures supported Windows playback output, not necessarily every exclusive ASIO stream.","Acquisisce l'uscita Windows supportata, non necessariamente ogni stream ASIO esclusivo."}},
 };
 private static readonly Dictionary<string,string[]> ProductRecipes=new(StringComparer.OrdinalIgnoreCase){
  ["sidechain-x"]=new string[]{"EDM bass: Amount 60–80%, Mix 100%, 1/4 note; adjust curve to leave the kick attack clear. Subtle pad movement: start at Amount 20–35%, smooth Release and lower Mix.","Basso EDM: Amount 60–80%, Mix 100%, divisione 1/4; modifica la curva per liberare l'attacco della cassa. Movimento delicato dei pad: Amount 20–35%, Release morbido e Mix ridotto."},
  ["reverse-fx"]=new string[]{"Vocal riser: select a short vowel or phrase ending, use Rise Time around 1–2 seconds, preview and drag the clip so it ends on the drop. For a subtle transition, reduce Reverb and Output.","Risalita vocale: seleziona una vocale o finale breve, usa Rise Time circa 1–2 secondi, ascolta e trascina il clip affinché termini sul drop. Per una transizione delicata riduci Reverb e Output."},
  ["stutter-fx"]=new string[]{"EDM fill: select a short syllable, set 1/16, 4 repeats and around 5 ms Fade. For a fast glitch, try 1/32 if offered and keep repeats short. Drag to the final beat of a build-up.","Fill EDM: seleziona una sillaba, imposta 1/16, 4 ripetizioni e Fade circa 5 ms. Per un glitch rapido prova 1/32 se disponibile e poche ripetizioni. Trascina sull'ultimo battito del build-up."},
  ["reverb-x"]=new string[]{"Lead vocal: Plate, Decay about 1.5 s, Pre-Delay 25 ms, Mix 15–20%. EDM transition: Hall or Ambient, Decay 3–5 s, Mix around 30%; reduce damping only if more brightness is needed.","Voce lead: Plate, Decay circa 1,5 s, Pre-Delay 25 ms, Mix 15–20%. Transizione EDM: Hall o Ambient, Decay 3–5 s, Mix circa 30%; riduci Damping solo se serve più brillantezza."},
  ["delay-x"]=new string[]{"Vocal throw: sync to 1/4, Feedback 25%, Mix 15–20%, Low Cut 150 Hz, High Cut 6 kHz. Stereo synth echo: try dotted 1/8, moderate width and low modulation.","Delay vocale: sync 1/4, Feedback 25%, Mix 15–20%, Low Cut 150 Hz, High Cut 6 kHz. Eco synth stereo: prova 1/8 puntato, apertura moderata e modulazione bassa."},
  ["compressor-x"]=new string[]{"Vocal: Ratio 3:1, Attack 10–20 ms, Release 80–150 ms; lower Threshold until 3–6 dB GR on strong phrases. Drum bus: Ratio 2:1, Attack 20–30 ms, aim for 1–3 dB GR. Match Makeup by ear.","Voce: Ratio 3:1, Attack 10–20 ms, Release 80–150 ms; abbassa Threshold fino a 3–6 dB di GR sulle frasi forti. Bus batteria: Ratio 2:1, Attack 20–30 ms, cerca 1–3 dB di GR. Pareggia Makeup all'ascolto."},
  ["eq-x"]=new string[]{"Vocal mud: try a bell near 250 Hz, Gain -2 dB and Q around 1.2; adjust frequency by ear. Harshness: locate the resonance around 2–5 kHz and use a small dynamic cut. Master: use broad changes of about 0.5–1 dB.","Impasto voce: prova una campana vicino a 250 Hz, Gain -2 dB e Q circa 1,2; adatta la frequenza all'ascolto. Asprezza: individua la risonanza tra 2–5 kHz e usa un piccolo taglio dinamico. Master: variazioni ampie circa 0,5–1 dB."},
  ["drive-x"]=new string[]{"Bass definition: choose a mild algorithm and gradually add Drive until harmonics become audible on small speakers. Drum bus: increase Drive slightly for density and reduce output externally to compare at equal loudness.","Definizione basso: scegli un algoritmo morbido e aumenta Drive finché le armoniche sono udibili su piccoli diffusori. Bus batteria: aumenta leggermente Drive per densità e riduci il livello a valle per confrontare a pari volume."},
  ["stereo-x"]=new string[]{"Pad: start at Width 110–120%, Balance 0%, Mid/Side 0 dB. Bass bus: enable Bass Mono if suitable and start around 100–120 Hz; check Mono Check before export.","Pad: parti da Width 110–120%, Balance 0%, Mid/Side 0 dB. Bus basso: attiva Bass Mono se opportuno e parti circa da 100–120 Hz; usa Mono Check prima dell'export."},
  ["auto-master-x"]=new string[]{"EDM premaster: leave headroom, start neutral and analyze the loudest representative drop. Compare A/B at matched volume, verify the peak ceiling (e.g. -1 dB as a conservative starting point), then listen to the breakdown. Use a similar reference at moderate adaptation intensity.","Premaster EDM: conserva headroom, parti neutro e analizza il drop rappresentativo più forte. Confronta A/B a pari volume, verifica il limite picco (es. -1 dB come punto di partenza prudente), poi ascolta il breakdown. Usa un riferimento simile con intensità moderata."},
  ["transient-x"]=new string[]{"Punchier drums: Attack +10–20%, Sustain -5–15%, Sensitivity near 50%; check output peaks. Tighten kick tails: enable multiband, focus Low Amount and reduce sustain gently. Compare Gain Match and disable Delta before export.","Batteria più incisiva: Attack +10–20%, Sustain -5–15%, Sensitivity circa 50%; controlla i picchi. Code cassa: attiva Multiband, concentra Low Amount e riduci delicatamente Sustain. Confronta Gain Match e disattiva Delta prima dell'export."},
  ["pitch-x"]=new string[]{"Natural lead vocal: set key/scale, analyze an isolated recording, correct only noticeable errors and preserve vibrato. Stylized EDM vocal: use stronger correction if offered and audition harmonies against the chords.","Voce lead naturale: imposta tonalità/scala, analizza una registrazione isolata, correggi solo gli errori percepibili e conserva il vibrato. Voce EDM stilizzata: usa correzione più intensa se disponibile e ascolta le armonie sugli accordi."},
  ["meter-x"]=new string[]{"Mix check: compare kick and bass energy with Spectrum and Frequency Bands. Master check: inspect peak/RMS and correlation during the loudest drop, compare with a similar reference at matched playback volume.","Controllo mix: confronta energia di cassa e basso con Spectrum e Frequency Bands. Controllo master: osserva Peak/RMS e correlazione nel drop più forte, confronta un riferimento simile a pari volume di riproduzione."},
 };
 // Embed the original bundled PNG, not a remote URL or a resized screen bitmap.
 private static string? ManualLogoDataUri(string id)
 {
  var assetName=id switch{"sidechain-x"=>"sidechain","reverse-fx"=>"reverse","stutter-fx"=>"stutter","reverb-x"=>"logo-reverb-x","delay-x"=>"logo-delay-x","compressor-x"=>"logo-compressor-x","vocal-remover-x"=>"vocal-remover-x-banner",_=>id};
  try{
   var resource=System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/"+assetName+".png"));
   if(resource==null)return null;
   using var stream=resource.Stream;
   using var buffer=new MemoryStream();
   stream.CopyTo(buffer);
   return buffer.Length>0?"data:image/png;base64,"+Convert.ToBase64String(buffer.ToArray()):null;
  }catch{return null;}
 }
 // Explicit step-by-step procedures; never split sentences containing abbreviations or decimal values.
 private static readonly Dictionary<string,string[][]> ProductTutorialSteps=new(StringComparer.OrdinalIgnoreCase){
  ["sidechain-x"]=new string[][]{new string[]{"Load FX SHELL into a free effect slot of the bass or pad Mixer insert and open Sidechain X. Keep the kick on its own insert.","Start playback of a section containing both sounds. In Trigger, choose a host-synchronized mode if available; otherwise set Rate to BPM / 60 for one cycle per quarter note (128 BPM ≈ 2.13 Hz).","Set Mix to 100% and Amount to a moderate value, then adjust the Pumping Curve so attenuation is strongest when the kick hits and recovers before the next kick.","Adjust Release in milliseconds until the transition sounds smooth. Listen for clicks and missing bass notes.","Watch GR while the song plays and compare Bypass. Reduce Amount or Mix for a more subtle result.","If using an available external trigger, select the kick Mixer insert, right-click the routing arrow under the bass insert and choose Sidechain to this track. Configure the VST wrapper's input mapping if required; verify that the trigger reacts before relying on it.","Save the curve with a distinct preset name and test the drop and breakdown."},new string[]{"Carica FX SHELL in uno slot effetti libero del Mixer del basso o del pad e apri Sidechain X. Mantieni la cassa su un insert separato.","Avvia una sezione con entrambi i suoni. In Trigger scegli una modalità sincronizzata alla DAW se disponibile; altrimenti imposta Rate a BPM / 60 per un ciclo a ogni quarto (128 BPM ≈ 2,13 Hz).","Imposta Mix al 100% e Amount moderato; modifica la Pumping Curve affinché l'attenuazione sia massima al colpo di cassa e recuperi prima del colpo seguente.","Regola Release in millisecondi per ottenere un recupero morbido. Controlla che non si sentano click o note mancanti.","Osserva GR durante la riproduzione e confronta con Bypass. Riduci Amount o Mix per un effetto più leggero.","Se utilizzi un trigger esterno disponibile, seleziona l'insert della cassa, fai clic destro sulla freccia di routing sotto l'insert del basso e scegli Sidechain to this track. Configura gli ingressi del wrapper VST se richiesto e verifica che il trigger risponda.","Salva la curva con un nome distinto e prova drop e breakdown."}},
  ["reverse-fx"]=new string[][]{new string[]{"Open Reverse FX from the installed FX SHELL and click Load Audio. Choose an audio file containing the sound to reverse.","Use Auto Slice as a starting point or move the selection on the waveform. Drag its edges until the desired syllable, hit or chord is isolated; verify the displayed start and end times.","Use Play to audition the selection and Stop to end playback. Choose an Effect Library option if desired.","Adjust Rise Time to the required transition duration. Increase Reverb or Room Size for a longer atmosphere; lower Brightness if harsh and trim Output to avoid overload.","Toggle Voice After FX and compare the two results. Keep the version that suits the transition.","Drag the generated clip using Drag Clip into FL Studio's Playlist. Move it so the reverse swell ends exactly on the drop or chosen beat; inspect the waveform rather than assuming it aligns automatically.","Play the preceding and following bars. If needed, adjust the source selection and regenerate the clip. Save the FL Studio project and keep the exported audio accessible."},new string[]{"Apri Reverse FX da FX SHELL installato e premi Load Audio. Scegli un file audio contenente il suono da invertire.","Usa Auto Slice come punto di partenza oppure sposta la selezione sulla forma d'onda. Trascina i bordi fino a isolare sillaba, colpo o accordo; verifica i tempi di inizio e fine visualizzati.","Premi Play per l'anteprima e Stop per interromperla. Scegli un'opzione della Effect Library se desideri.","Regola Rise Time per la durata della transizione. Aumenta Reverb o Room Size per un'atmosfera più lunga; riduci Brightness se il suono è aspro e regola Output per evitare saturazione.","Attiva e disattiva Voice After FX confrontando i risultati. Mantieni quello adatto alla transizione.","Trascina il clip generato con Drag Clip nella Playlist di FL Studio. Spostalo affinché la risalita termini esattamente sul drop o battito scelto; osserva la forma d'onda senza presumere l'allineamento automatico.","Ascolta le battute precedenti e successive. Se necessario modifica la selezione e rigenera il clip. Salva il progetto FL Studio e conserva l'audio esportato."}},
  ["stutter-fx"]=new string[][]{new string[]{"Open Stutter FX from FX SHELL and click Load Audio. Choose a vocal, percussion hit or synth phrase.","Use Auto Slice or select a short fragment on the waveform. Trim the edges and inspect the selection duration.","Enable Host BPM and check the displayed tempo, or disable it and enter Manual BPM matching the project.","Choose Rate (e.g. 1/16) and Repeats (e.g. 4). At 128 BPM four sixteenth-note slots occupy about 469 ms; actual rendered duration can depend on the effect.","Set Fade to a few milliseconds as a starting point. Add Pan, Chorus, Phaser or Blackverb individually so their effect is easy to hear. Adjust Output.","Preview with Play and Stop. If the repetition is too crowded, shorten the pattern or select a clearer fragment.","Drag the generated clip into the Playlist with Drag Clip. Align it to the grid, play it with the surrounding music and regenerate if required."},new string[]{"Apri Stutter FX da FX SHELL e premi Load Audio. Scegli una voce, una percussione o una frase synth.","Usa Auto Slice oppure seleziona un frammento breve sulla forma d'onda. Rifinisci i bordi e controlla la durata della selezione.","Attiva Host BPM e verifica il tempo mostrato, oppure disattivalo e inserisci Manual BPM uguale al progetto.","Scegli Rate (es. 1/16) e Repeats (es. 4). A 128 BPM quattro sedicesimi occupano circa 469 ms; la durata effettiva del clip può dipendere dall'effetto.","Imposta Fade a pochi millisecondi come partenza. Aggiungi Pan, Chorus, Phaser o Blackverb uno alla volta per riconoscerne l'effetto. Regola Output.","Ascolta con Play e Stop. Se la ripetizione è troppo affollata, accorcia il pattern o scegli un frammento più nitido.","Trascina il clip generato nella Playlist con Drag Clip. Allinealo alla griglia, ascoltalo nel contesto e rigeneralo se necessario."}},
  ["reverb-x"]=new string[][]{new string[]{"Assign the vocal or instrument to a Mixer insert. Load Reverb X in a free slot after corrective processing.","Choose Room, Plate or Hall from the visible preset shortcuts. Set Mix to a modest level for insert use.","Adjust Decay to suit the space between phrases; use Pre-Delay to retain the clarity of the original attack.","Change Size for the perceived room scale, Damping for a softer or brighter tail and Width for stereo spread.","Watch the tail display and IN/OUT meters. Compare bypass and A/B at similar level; do not judge only by loudness.","For send processing, create a separate Mixer insert, route the source to it while retaining the direct master route, load Reverb X there and set Mix to 100%. Adjust the send routing level rather than the dry track volume.","If automating a parameter, move the control, use FL Studio's Tools > Last tweaked > Create automation clip if exposed, or browse wrapper parameters. Save the preset and audition transitions."},new string[]{"Assegna voce o strumento a un insert Mixer. Carica Reverb X in uno slot libero dopo l'elaborazione correttiva.","Scegli Room, Plate o Hall dalle scorciatoie preset visibili. Imposta Mix moderato per l'uso in insert.","Regola Decay in base allo spazio tra le frasi; usa Pre-Delay per conservare la definizione dell'attacco originale.","Modifica Size per la dimensione percepita, Damping per una coda più morbida o brillante e Width per l'apertura stereo.","Osserva la coda e i meter IN/OUT. Confronta Bypass e A/B a livello simile, senza giudicare soltanto il volume.","Per un send, crea un insert Mixer separato, instrada la sorgente verso questo mantenendo il collegamento diretto al master, carica Reverb X e imposta Mix al 100%. Regola il livello della mandata anziché il volume dry.","Per automatizzare un parametro, muovi il controllo e usa Tools > Last tweaked > Create automation clip in FL Studio se esposto, oppure cerca i parametri del wrapper. Salva il preset e ascolta le transizioni."}},
  ["delay-x"]=new string[][]{new string[]{"Load Delay X on a lead or vocal Mixer insert. Start with low Feedback and Mix.","Enable Sync and select Division, e.g. 1/4 or dotted 1/8; check the tempo shown by the Echo Display. For unsynchronized timing disable Sync and set Time in ms.","Select Mode and Character to suit the stereo movement and tone. Adjust Width and check mono compatibility.","Increase Feedback until echoes fill pauses without masking the next phrase. Adjust Low Cut and High Cut to keep the delayed signal out of the dry sound's main frequency range.","Increase Ducking if repeats interfere while the source plays; add Modulation sparingly for movement.","For a delay throw use a dedicated send with 100% wet and automate its routing level at a phrase ending. Check Trails behavior, and avoid leaving Freeze engaged unintentionally.","Check IN/OUT levels and Echo Display, compare Bypass and save the desired settings."},new string[]{"Carica Delay X sul Mixer di un lead o di una voce. Parti con Feedback e Mix bassi.","Attiva Sync e scegli Division, es. 1/4 oppure 1/8 puntato; controlla il tempo mostrato nell'Echo Display. Per un ritardo libero disattiva Sync e imposta Time in ms.","Scegli Mode e Character in base al movimento stereo e al timbro. Regola Width e verifica la compatibilità mono.","Aumenta Feedback finché gli echi riempiono le pause senza coprire la frase successiva. Regola Low Cut e High Cut per lasciare spazio al suono dry.","Aumenta Ducking se le ripetizioni interferiscono durante la voce; aggiungi Modulation con moderazione per dare movimento.","Per un delay throw usa una mandata dedicata al 100% wet e automatizza il livello di routing a fine frase. Verifica Trails ed evita di lasciare Freeze attivo involontariamente.","Controlla livelli IN/OUT ed Echo Display, confronta Bypass e salva le impostazioni."}},
  ["compressor-x"]=new string[][]{new string[]{"Insert Compressor X on the source Mixer track after corrective EQ if appropriate. Start with Internal Sidechain and a neutral Character.","Play the loudest representative passage. Select a Detector mode; Peak is useful for transient control, while smoother detection options can suit level control if available.","Set Ratio to about 3:1 for a vocal and lower Threshold until GR shows moderate attenuation on strong notes. Do not copy a fixed threshold without considering input level.","Adjust Attack to retain articulation, Release to recover between phrases and Knee to soften the onset. Compare the Compression Curve and gain reduction.","Use SC Filter if low frequencies dominate the detector. SC Listen is a diagnostic audition mode: return to normal listening after adjustment.","Adjust Makeup or Auto Gain for equal loudness. Use Mix for parallel compression and Stereo Link on a stereo bus if appropriate. Check output meters.","Compare A/B and Bypass. Check Advanced settings such as lookahead only when needed and verify host latency compensation. Save a preset after confirming the full performance."},new string[]{"Inserisci Compressor X sul Mixer della sorgente dopo l'EQ correttivo se opportuno. Parti con Sidechain Internal e Character neutro.","Riproduci il passaggio forte rappresentativo. Seleziona un Detector; Peak è utile per i transienti, opzioni più morbide possono adattarsi al controllo del livello se presenti.","Imposta Ratio circa 3:1 per la voce e abbassa Threshold fino a osservare una GR moderata sulle note forti. Non copiare una soglia fissa senza considerare il livello d'ingresso.","Regola Attack per conservare l'articolazione, Release per recuperare tra le frasi e Knee per rendere graduale l'intervento. Osserva Compression Curve e riduzione.","Usa SC Filter se le basse dominano il rilevamento. SC Listen serve per la diagnosi: torna all'ascolto normale dopo la regolazione.","Regola Makeup o Auto Gain per pareggiare il volume. Usa Mix per compressione parallela e Stereo Link su un bus stereo se opportuno. Controlla i meter di uscita.","Confronta A/B e Bypass. Controlla le opzioni Advanced come Lookahead solo quando necessario e verifica la compensazione della latenza. Salva il preset dopo aver verificato tutta la performance."}},
  ["eq-x"]=new string[][]{new string[]{"Insert EQ X on the Mixer source. Select a neutral or Flat preset and play representative material.","Inspect the IN/OUT spectrum without treating every peak as a defect. Select one of bands 1–16 and enable it.","Choose a filter type appropriate to the task. For a resonance select Bell, move Frequency to the problem region, use a small negative Gain and adjust Q to control the affected width.","If the resonance occurs intermittently, open Pro Band and inspect the dynamic controls. Adjust the available detection parameters until the band acts mainly when the problem occurs.","Use Band Solo if available to locate the region; disable it before evaluating the full mix. For broad tonal corrections use a wider band and modest gain.","Check output level, use Output or Auto Gain where available for level comparison, and compare A/B and Bypass. Freeze the analyzer only to inspect a snapshot.","Repeat for additional bands only where audible improvement is needed. Save the preset and listen in context with the full arrangement."},new string[]{"Inserisci EQ X sul Mixer della sorgente. Seleziona un preset neutro o Flat e riproduci materiale rappresentativo.","Osserva lo spettro IN/OUT senza trattare ogni picco come un difetto. Seleziona una delle bande 1–16 e attivala con Enable.","Scegli il filtro adatto. Per una risonanza seleziona Bell, sposta Frequency nella zona critica, usa Gain leggermente negativo e regola Q per delimitare la larghezza.","Se la risonanza compare solo in certi momenti, apri Pro Band ed esamina i controlli dinamici. Regola i parametri di rilevamento disponibili finché la banda agisce soprattutto quando si presenta il problema.","Usa Band Solo se disponibile per individuare la zona e disattivalo prima di valutare il mix completo. Per correzioni timbriche ampie usa una banda larga e guadagno contenuto.","Controlla l'uscita, usa Output o Auto Gain se disponibile per pareggiare il volume e confronta A/B e Bypass. Usa Freeze dell'analizzatore solo per esaminare un'istantanea.","Ripeti sulle altre bande solo dove il miglioramento è udibile. Salva il preset e ascolta nell'arrangiamento completo."}},
  ["drive-x"]=new string[][]{new string[]{"Load Drive X on a bass, synth or drum Mixer insert. Play a representative loop at a sensible input level.","Select a gentle preset or one of the six available saturation algorithms. Compare alternatives on the same loop.","Increase Drive gradually and listen for added harmonics and density; stop before unwanted distortion or lost transients.","Inspect the harmonic preview and live spectrum for changes. Preserve bass fundamentals and avoid excessive high-frequency energy.","Reduce output level using the available plugin or downstream Mixer gain so dry and processed sounds have comparable loudness.","Compare in the full arrangement using the host effect-slot bypass. For parallel coloration use the host's slot mix control if needed.","Save the useful setting with the plugin or host preset system and check peaks throughout the track."},new string[]{"Carica Drive X sul Mixer di basso, synth o batteria. Riproduci un loop rappresentativo con livello d'ingresso ragionevole.","Scegli un preset delicato o uno dei sei algoritmi di saturazione disponibili. Confronta alternative sullo stesso loop.","Aumenta Drive gradualmente e ascolta armoniche e densità aggiunte; fermati prima di distorsioni indesiderate o perdita di transienti.","Osserva anteprima armonica e spettro live per le variazioni. Conserva la fondamentale del basso ed evita energia eccessiva sulle alte.","Riduci il livello tramite i controlli disponibili del plugin o il guadagno Mixer a valle per confrontare dry ed elaborato a volume simile.","Confronta nell'arrangiamento usando il bypass dello slot effetti della DAW. Per saturazione parallela usa il Mix dello slot se necessario.","Salva l'impostazione tramite il sistema preset del plugin o della DAW e controlla i picchi lungo il brano."}},
  ["stereo-x"]=new string[][]{new string[]{"Insert Stereo X on a stereo pad, synth bus or other stereo source. Select Stereo channel mode, Balance 0%, Width 100% and Mid/Side at 0 dB as starting points.","Play a representative section and read input/output correlation and peak levels. Inspect the phase monitor or vectorscope.","Increase Width in small steps and listen. Adjust Balance only to correct intentional left/right weighting; use Mid and Side trims to refine center and sides.","If low frequencies are too wide, choose a Bass Mono mode and adjust Bass Freq; listen to the transition into the midrange.","Use Mid Solo, Side Solo or individual channel solo to diagnose content, then return to Stereo. Use Swap L/R only when a channel reversal is intended.","Enable Mono Check and listen for cancellation. If important instruments vanish, reduce Width or Side gain. Turn off Mono Check before normal stereo export.","Compare A/B, adjust Mix and save. Check the full mix and output peaks."},new string[]{"Inserisci Stereo X su un pad stereo, bus synth o sorgente stereo. Seleziona modalità Stereo, Balance 0%, Width 100% e Mid/Side a 0 dB come base.","Riproduci un passaggio rappresentativo e leggi correlazione e picchi di ingresso/uscita. Osserva monitor di fase o vectorscope.","Aumenta Width a piccoli passi ascoltando. Regola Balance solo per correggere il peso sinistra/destra; usa Mid e Side per rifinire centro e lati.","Se le basse sono troppo larghe, scegli una modalità Bass Mono e regola Bass Freq; ascolta il passaggio verso le medie.","Usa Mid Solo, Side Solo o il solo dei singoli canali per diagnosi, poi torna a Stereo. Usa Swap L/R soltanto se vuoi invertire i canali.","Attiva Mono Check e verifica cancellazioni. Se strumenti importanti spariscono, riduci Width o Side. Disattiva Mono Check prima dell'export stereo normale.","Confronta A/B, regola Mix e salva. Verifica mix completo e picchi di uscita."}},
  ["auto-master-x"]=new string[][]{new string[]{"Place Auto Master X near the end of the Master Mixer chain. Disable conflicting or unnecessary downstream mastering processing and ensure the premaster does not clip.","Set a neutral or suitable preset, keep Input and Output conservative and choose the analysis mode available in settings if appropriate.","Play a representative loud passage and click Analyze. Continue playback until analysis finishes; confirm the applied status and inspect the changed controls.","Check Low/High tone, Compression, Peak Limit, Target RMS and Mix. Listen to quiet and loud sections; adjust only what improves the result.","Read spectrum IN/OUT, Peak/RMS, LUFS and estimated dBTP plus limiter/compressor reduction. Target RMS is not LUFS. Do not treat loudness as a guarantee of mastering quality.","For reference mastering, click Reference, import a stylistically similar audio file, set adaptation intensity moderately and follow the displayed analysis workflow. Use Measure A/B and Level Match as directed, then compare at similar loudness.","Use Undo or Reset if the automatic result is unsuitable. Export a test, verify peaks with an independent meter when needed, and reanalyze after major mix changes."},new string[]{"Posiziona Auto Master X verso la fine della catena del Mixer Master. Disattiva elaborazioni di mastering a valle in conflitto o inutili e verifica che il premaster non clippi.","Scegli un preset neutro o adatto, mantieni Input e Output prudenti e seleziona la modalità di analisi disponibile nelle impostazioni se opportuno.","Riproduci un passaggio forte rappresentativo e premi Analizza. Continua la riproduzione fino al termine; verifica lo stato Analisi applicata e osserva le regolazioni modificate.","Controlla Toni bassi/alti, Compressione, Limite picco, RMS obiettivo e Mix. Ascolta sezioni deboli e forti; modifica soltanto ciò che migliora il risultato.","Leggi spettro IN/OUT, Peak/RMS, LUFS, dBTP stimato e riduzione limiter/compressore. RMS obiettivo non equivale a LUFS. Il volume non garantisce qualità del mastering.","Per il reference mastering, apri Riferimento, importa un file simile per genere, imposta intensità di adattamento moderata e segui il flusso di analisi mostrato. Usa Misura A/B e Parità volume come indicato, poi confronta a volume simile.","Usa Annulla o Ripristina se il risultato non è adatto. Esporta una prova, verifica i picchi con un meter indipendente quando necessario e ripeti l'analisi dopo cambiamenti importanti."}},
  ["transient-x"]=new string[][]{new string[]{"Load Transient X on a drum Mixer insert or bus. Choose a neutral preset and play repeated hits.","Start with Attack, Sustain and Punch at neutral values. Adjust Attack slightly to hear its effect on the hit, then Sustain to control the body and tail.","Adjust Sensitivity until the waveform/history detects relevant hits. Tune Recovery so consecutive transients are treated distinctly without unwanted retriggering.","For frequency-specific changes enable Multiband and set both crossover sliders. Adjust Low/Mid/High Amount to focus the shaping; audition carefully.","Choose the available detection and channel mode. Use Delta or Auto Listen for diagnosis, then restore normal output.","Check peak/RMS and clipping. Adjust Input, Output, Mix and Gain Match; use Soft Clip and Clip Ceiling only when desired. Higher oversampling may increase CPU load.","Compare A/B and Bypass at similar loudness and confirm Delta is off. Save the preset and audition the whole drum arrangement."},new string[]{"Carica Transient X su un insert o bus batteria del Mixer. Scegli un preset neutro e riproduci colpi ripetuti.","Parti da Attack, Sustain e Punch neutri. Modifica leggermente Attack per ascoltare l'effetto sul colpo, poi Sustain per controllare corpo e coda.","Regola Sensitivity finché forma d'onda e storico rilevano i colpi pertinenti. Adatta Recovery per trattare distintamente i transienti successivi senza trigger indesiderati.","Per interventi specifici in frequenza attiva Multiband e imposta entrambi i crossover. Regola Low/Mid/High Amount per concentrare l'elaborazione e ascolta attentamente.","Scegli modalità di rilevamento e canali disponibili. Usa Delta o Auto Listen per diagnosi, poi ripristina l'uscita normale.","Controlla picco/RMS e clipping. Regola Input, Output, Mix e Gain Match; usa Soft Clip e Clip Ceiling solo quando desiderati. Oversampling maggiore può aumentare la CPU.","Confronta A/B e Bypass a volume simile e verifica che Delta sia disattivato. Salva il preset e ascolta l'intera batteria."}},
  ["pitch-x"]=new string[][]{new string[]{"Route a clean, isolated monophonic vocal to a Mixer insert and place Pitch X before reverb, delay and harmonizing effects.","Determine the song's key and scale. Set the corresponding musical constraints if the selected mode exposes them; avoid forcing notes outside the intended melody.","For automatic tuning, use Auto Correct and play a phrase to check the correction. Adjust the correction controls actually available in this build until the voice is natural or deliberately stylized.","For detailed correction, open Graph Editor and follow its capture or analysis instructions. Inspect detected notes before editing; correct a small section and audition the transitions. The exact capture buttons have not been verified for v1.4.7.","Use formant controls to alter vocal character without assuming that more is better; compare against the original. Add harmonies only when their intervals fit the song's chords.","Choose a suitable preset from the 100 presets as a starting point, then verify the key and audible result again. Do not expect one preset to fit every vocal.","Compare using the host bypass and listen to difficult consonants, vibrato and slides. Save the project and render a short test before committing to the full vocal."},new string[]{"Instrada una voce monofonica isolata e pulita su un insert Mixer e posiziona Pitch X prima di riverbero, delay e armonizzatori.","Individua tonalità e scala del brano. Imposta i vincoli musicali corrispondenti se la modalità scelta li espone; evita di forzare note estranee alla melodia voluta.","Per l'intonazione automatica usa Auto Correct e riproduci una frase per verificare la correzione. Regola i controlli effettivamente disponibili nella build finché la voce è naturale o volutamente stilizzata.","Per la correzione dettagliata apri Graph Editor e segui le istruzioni di acquisizione o analisi mostrate. Verifica le note rilevate prima di modificarle; correggi una piccola sezione e ascolta le transizioni. I pulsanti esatti di acquisizione della v1.4.7 non sono stati verificati.","Usa le formanti per modificare il carattere vocale senza esagerare; confronta con l'originale. Aggiungi armonie solo quando gli intervalli si adattano agli accordi del brano.","Scegli uno dei 100 preset adatti come punto di partenza, quindi verifica di nuovo tonalità e risultato udibile. Nessun preset si adatta a tutte le voci.","Confronta con il bypass della DAW e ascolta consonanti difficili, vibrato e glissati. Salva il progetto ed esporta una breve prova prima di elaborare tutta la voce."}},
  ["meter-x"]=new string[][]{new string[]{"Install METER X through the HUB and launch it using the dedicated button. Do not insert it into a VST3 Mixer slot.","Play FL Studio through a supported Windows output device. If needed, choose a shared audio driver in the DAW and check whether METER X receives the playback.","Inspect Peak/RMS and Waveform during the loudest section; verify that the displayed units correspond to what you are measuring.","Use Frequency Bands, Spectrum and Spectrogram to inspect balance and changes over time. Compare at equal playback level.","Read Correlation and Vectorscope for stereo compatibility; listen in mono in the DAW if cancellation is suspected.","Adjust available modules and display settings for a comfortable layout and lower visual CPU load if needed.","If the meter is silent under exclusive ASIO, test another compatible Windows playback route; do not interpret a silent meter as a silent DAW."},new string[]{"Installa METER X tramite HUB e avvialo con il pulsante dedicato. Non inserirlo in uno slot VST3 del Mixer.","Riproduci FL Studio attraverso un dispositivo Windows supportato. Se necessario scegli un driver audio condiviso nella DAW e verifica che METER X riceva la riproduzione.","Osserva Peak/RMS e Waveform nella sezione più forte; verifica che le unità mostrate corrispondano alla misura desiderata.","Usa Frequency Bands, Spectrum e Spectrogram per osservare bilanciamento e variazioni temporali. Confronta a pari volume di riproduzione.","Leggi Correlation e Vectorscope per la compatibilità stereo; ascolta in mono nella DAW se sospetti cancellazioni.","Regola moduli e impostazioni grafiche disponibili per una disposizione comoda e, se necessario, un minore carico visivo sulla CPU.","Se il meter è silenzioso con ASIO esclusivo, prova un altro routing Windows compatibile; non interpretare un meter silenzioso come una DAW silenziosa."}},
 };
 private void OpenProductManual(string requestedId,string name)
 {
  if(!ProductManuals.ContainsKey(requestedId)&&RemoteManual(requestedId)==null){
   NeonDialog.Show(this,T2("Manual not available.","Manuale non disponibile.","Manual no disponible.","Manuel indisponible.","Handbuch nicht verfügbar."),name,MessageBoxButton.OK,MessageBoxImage.Information);
   return;
  }
  try{
   int lang=Math.Clamp(Index,0,4);
   bool italian=lang==1;
   var locale=new[]{"en","it","es","fr","de"}[lang];
   string L(string en,string it,string es,string fr,string de)=>new[]{en,it,es,fr,de}[lang];
   bool shell=IsShellProduct(requestedId);
   bool planned=plugins.Any(p=>p.id==requestedId&&p.status=="Planned");
   string[] chapterIds=shell?new[]{"sidechain-x","reverse-fx","stutter-fx"}:new[]{requestedId};
   string ChapterName(string chapterId)=>chapterId switch{"sidechain-x"=>"SIDECHAIN X","reverse-fx"=>"REVERSE FX","stutter-fx"=>"STUTTER FX",_=>name};
   if(shell)name="FX SHELL";
   var headings=new[]{L("Overview","Panoramica","Descripción general","Présentation","Übersicht"),L("Controls and features","Controlli e funzioni","Controles y funciones","Commandes et fonctions","Bedienelemente und Funktionen"),L("Using it in FL Studio","Come utilizzarlo in FL Studio","Uso en FL Studio","Utilisation dans FL Studio","Verwendung in FL Studio"),L("Troubleshooting","Risoluzione dei problemi","Solución de problemas","Dépannage","Fehlerbehebung")};
   string parameterTitle=L("Detailed control reference","Riferimento dettagliato dei controlli","Referencia detallada de controles","Référence détaillée des commandes","Detaillierte Bedienelementreferenz");
   string recipeTitle=L("Examples and suggested settings","Esempi e impostazioni consigliate","Ejemplos y ajustes sugeridos","Exemples et réglages conseillés","Beispiele und empfohlene Einstellungen");
   string installTitle=L("Installation and compatibility","Installazione e compatibilità","Instalación y compatibilidad","Installation et compatibilité","Installation und Kompatibilität");
   string Esc(string value)=>System.Net.WebUtility.HtmlEncode(value);
   var html=new System.Text.StringBuilder();
   html.Append("<!doctype html><html lang='"+locale+"'><head>"+HubHtmlBrand.Favicon+"<meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>"+Esc(name)+" | DJ RUSSO FX HUB</title>");
   html.Append("""
<style>
:root{color-scheme:dark;font-family:Segoe UI,system-ui,sans-serif;background:#080b16;color:#e6edf9}*{box-sizing:border-box}body{margin:0;background:radial-gradient(ellipse at 10% 0%,#20214d 0%,transparent 55%),#080b16;min-height:100vh}main{max-width:980px;margin:auto;padding:36px 22px 64px}header{border-bottom:1px solid #354266;padding-bottom:24px}small{color:#69deef;letter-spacing:2px;font-weight:600}h1{font-size:clamp(32px,6vw,56px);margin:12px 0;color:#fff;letter-spacing:1px}h2{font-size:21px;color:#75dfef;margin-top:0}p{line-height:1.75;color:#d4deed}nav{display:flex;flex-wrap:wrap;gap:10px;margin:26px 0}a{color:#89e8fa;text-decoration:none}a:focus,a:hover{text-decoration:underline}nav a{padding:10px 14px;border:1px solid #36526e;border-radius:10px;background:#141e31}section{scroll-margin:20px;margin:18px 0;padding:24px;background:#11192b;border:1px solid #344360;border-radius:14px;box-shadow:0 6px 24px #0004}footer{margin-top:30px;color:#aab8d0;font-size:13px}.note{font-size:14px;color:#afbdd4}@media print{:root,body{background:white;color:black}section{background:white;border:1px solid #aaa;box-shadow:none;break-inside:avoid}h1,h2,p,small,a,footer,.note{color:black}nav{display:none}}
table{width:100%;border-collapse:collapse;line-height:1.55}th,td{text-align:left;padding:12px 10px;border-bottom:1px solid #344360;vertical-align:top}th{color:#75dfef;background:#17223a}td:first-child{width:30%;font-weight:600;color:#a6eafa}td{overflow-wrap:anywhere}ol{line-height:1.75;padding-left:23px}li{margin:8px 0}.callout{border-left:3px solid #a574ed;padding:8px 14px;background:#1a2038;border-radius:4px}@media print{th,td,td:first-child{color:black;background:white;border-color:#aaa}tr{break-inside:avoid}section{break-inside:auto}.callout{background:white;color:black}}@media(max-width:540px){td,th{padding:9px 5px}section{padding:17px}}
.manual-logo-heading{margin:12px 0;text-align:center;line-height:1}.manual-logo{display:block;width:auto;height:auto;max-width:min(100%,520px);max-height:210px;object-fit:contain;margin:0 auto}@media print{.manual-logo{max-height:130px}}
</style></head>
""");
   var manualLogo=ManualLogoDataUri(shell?"fx-shell":requestedId);
   html.Append("<body><main id='top'><header><small>DJ RUSSO · NEON GHOST</small>");
   if(manualLogo!=null)html.Append("<h1 class='manual-logo-heading'><img class='manual-logo' src='"+manualLogo+"' alt='"+Esc(name)+"'></h1>");
   else html.Append("<h1>"+Esc(name)+"</h1>");
   html.Append("<p>"+(L("User manual · practical guide","Manuale utente · guida operativa","Manual de usuario · guía práctica","Manuel utilisateur · guide pratique","Benutzerhandbuch · Praxisanleitung"))+"</p></header>");
   html.Append("<nav aria-label='"+(L("Contents","Indice","Índice","Sommaire","Inhalt"))+"'>");
   if(shell){
    for(int chapter=0;chapter<chapterIds.Length;chapter++)html.Append("<a href='#"+chapterIds[chapter]+"'>"+(chapter+1)+". "+Esc(ChapterName(chapterIds[chapter]))+"</a>");
    html.Append("<a href='#install'>"+Esc(installTitle)+"</a>");
   }else{
    for(int i=0;i<headings.Length;i++)html.Append("<a href='#section"+i+"'>"+(i+1)+". "+Esc(headings[i])+"</a>");
    if(!planned){if(ProductControlReference.ContainsKey(requestedId))html.Append("<a href='#parameters'>"+Esc(parameterTitle)+"</a>");if(ProductRecipes.ContainsKey(requestedId))html.Append("<a href='#recipes'>"+Esc(recipeTitle)+"</a>");html.Append("<a href='#install'>"+Esc(installTitle)+"</a>");}
   }
   html.Append("</nav>");
   if(shell){
    html.Append("<section><h2>"+(L("Three effects, one VST3 package","Tre effetti, un unico pacchetto VST3","Tres efectos, un paquete VST3","Trois effets, un seul paquet VST3","Drei Effekte, ein VST3-Paket"))+"</h2><p>"+(L("FX SHELL contains Sidechain X, Reverse FX and Stutter FX. Installing or removing from the HUB affects the shared package. Sidechain X shapes live signal volume; Reverse FX and Stutter FX import and transform audio fragments for the Playlist. Choose a chapter from the contents.","FX SHELL contiene Sidechain X, Reverse FX e Stutter FX. L'installazione e la rimozione dall'HUB riguardano il pacchetto condiviso. Sidechain X modella il volume del segnale in tempo reale; Reverse FX e Stutter FX importano e trasformano frammenti audio da trascinare nella Playlist. Usa l'indice per scegliere il capitolo desiderato.","FX SHELL contiene Sidechain X, Reverse FX y Stutter FX. La instalación o eliminación desde HUB afecta al paquete compartido. Sidechain X moldea el volumen en tiempo real; Reverse FX y Stutter FX importan y transforman fragmentos para la Playlist. Elige un capítulo en el índice.","FX SHELL contient Sidechain X, Reverse FX et Stutter FX. L'installation ou la suppression depuis le HUB concerne le paquet commun. Sidechain X module le volume en temps réel ; Reverse FX et Stutter FX importent et transforment des fragments pour la Playlist. Choisissez un chapitre dans le sommaire.","FX SHELL enthält Sidechain X, Reverse FX und Stutter FX. Installation und Entfernung im HUB betreffen das gemeinsame Paket. Sidechain X formt die Lautstärke in Echtzeit; Reverse FX und Stutter FX importieren und bearbeiten Audiofragmente für die Playlist. Kapitel im Inhaltsverzeichnis auswählen."))+"</p><p>"+Esc(VersionDisplay("fx-shell"))+"</p></section>");
   }
   foreach(string id in chapterIds){
   var manual=ProductManuals.TryGetValue(id,out var localManual)?localManual:new[]{new string[4],new string[4]};
   string prefix=shell?id+"-":"";
   if(shell){
    var chapterLogo=ManualLogoDataUri(id);
    html.Append("<section id='"+id+"'><h2>"+Esc(ChapterName(id))+"</h2>");
    if(chapterLogo!=null)html.Append("<img class='manual-logo' src='"+chapterLogo+"' alt='"+Esc(ChapterName(id))+"'>");
    html.Append("<nav aria-label='"+Esc(ChapterName(id))+"'>");
    for(int j=0;j<headings.Length;j++)html.Append("<a href='#"+prefix+"section"+j+"'>"+Esc(headings[j])+"</a>");
    html.Append("<a href='#"+prefix+"parameters'>"+Esc(parameterTitle)+"</a><a href='#"+prefix+"recipes'>"+Esc(recipeTitle)+"</a></nav></section>");
   }
   var body=(string[])manual[italian?1:0].Clone();
   if(id=="reverse-fx"){
    body[0]=italian?"Reverse FX v3.0.3 è un elaboratore creativo di file audio integrato in FX SHELL: genera clip invertiti e risalite da trascinare nella Playlist.":"Reverse FX v3.0.3 is a creative file-based audio processor inside FX SHELL that generates reverse clips and risers for the Playlist.";
    body[1]=italian?"Importa il file, seleziona il frammento sulla forma d'onda e regola l'effetto. I controlli effettivi sono descritti nella tabella.":"Import a file, select a region on the waveform and shape the effect using the controls listed below.";
    body[2]=italian?"Apri FX SHELL e Reverse FX. Premi Load Audio, scegli un file, usa Auto Slice o trascina la selezione e rifinisci i bordi. Regola Reverb, Room Size, Brightness, Rise Time e Output. Premi Play, poi Drag Clip verso la Playlist. Allinea la fine della risalita al drop.":"Open FX SHELL and Reverse FX. Click Load Audio, select a file, use Auto Slice or drag the selection and trim the edges. Set Reverb, Room Size, Brightness, Rise Time and Output. Press Play, then drag the clip into the Playlist. Align the riser's end with the drop.";
    body[3]=italian?"Se non senti l'anteprima, controlla che il file sia caricato e la selezione valida. Se il clip non si allinea, spostalo nella Playlist. Riduci Output per evitare clipping e usa Rise Time per adattare la durata.":"If preview is silent, verify that a file and valid selection are loaded. If the clip is misaligned, move it in the Playlist. Reduce Output to avoid clipping and use Rise Time to adjust duration.";
   }
   if(id=="stutter-fx"){
    body[0]=italian?"Stutter FX v3.0.3 elabora frammenti di file audio in FX SHELL creando ripetizioni da trascinare nella Playlist.":"Stutter FX v3.0.3 processes audio file fragments inside FX SHELL into rhythmic repeats for the Playlist.";
    body[1]=italian?"Importa un file, seleziona un frammento, imposta Rate, Repeats e BPM. Usa Fade e gli effetti creativi per modellare il clip.":"Import a file, select a fragment, set Rate, Repeats and BPM. Shape the clip with Fade and creative effects.";
    body[2]=italian?"Apri FX SHELL e Stutter FX. Premi Load Audio, seleziona un file e usa Auto Slice oppure rifinisci manualmente la selezione. Attiva Host BPM o inserisci il BPM manuale, regola Rate e Repeats, aggiungi Fade e ascolta con Play. Trascina Drag Clip nella Playlist e allinea il fill alla griglia.":"Open FX SHELL and Stutter FX. Click Load Audio, choose a file and use Auto Slice or trim the selection. Enable Host BPM or enter manual BPM, set Rate and Repeats, add Fade and audition with Play. Drag the clip into the Playlist and align the fill to the grid.";
    body[3]=italian?"Se il ritmo non coincide, verifica Host BPM e divisione. Per click ai bordi aumenta Fade leggermente. Se il clip è troppo forte riduci Output; se manca l'anteprima verifica file e selezione.":"If rhythm is wrong, check Host BPM and division. Increase Fade slightly for clicks at boundaries. Reduce Output if the clip is too loud; check file and selection if preview is silent.";
   }
   if(id=="sidechain-x")body[1]=italian?"La schermata principale di FX SHELL v3.0.3 mostra Amount, Mix, Rate (Hz), Release (ms), Bypass e la curva di pumping. La scheda Trigger gestisce le modalità disponibili; non confondere Rate in Hz con una divisione musicale.":"The FX SHELL v3.0.3 main view shows Amount, Mix, Rate (Hz), Release (ms), Bypass and the pumping curve. The Trigger tab manages available modes; do not confuse free Rate in Hz with musical division.";
   if(id=="sidechain-x")body[3]=italian?"Se il basso scompare, riduci Amount o Mix. Se senti click, smussa la curva e regola Release. Se il trigger esterno non reagisce, verifica routing e mappatura degli ingressi se supportati.":"If the bass disappears, reduce Amount or Mix. For clicks, smooth the curve and adjust Release. If external triggering fails, verify routing and host input mapping where supported.";
   if(id=="reverb-x")body[1]=italian?"Le sei manopole visibili sono Decay, Pre-Delay, Size, Damping, Width e Mix. Le scorciatoie preset comprendono Room, Hall, Plate, Cathedral e Ambient. Consulta la tabella per ciascun controllo.":"The six visible knobs are Decay, Pre-Delay, Size, Damping, Width and Mix. Preset shortcuts include Room, Hall, Plate, Cathedral and Ambient. See the table for each control.";
   var remoteManual=RemoteManual(id);if(id==VocalPreview.ProductId&&HubBuildIdentity.IsTest)body=VocalManualBody();else if(remoteManual!=null)body=remoteManual.body;else if(lang>1)body=LocalizedManualBlock("body",id,lang,body);
   string back="<a href='#top'>"+(L("Back to contents","Torna all’indice","Volver al índice","Retour au sommaire","Zurück zum Inhalt"))+"</a>";
   for(int i=0;i<headings.Length;i++){
    html.Append("<section id='"+prefix+"section"+i+"'><h2>"+(i+1)+". "+Esc(headings[i])+"</h2>");
    if(i==2 && !planned && remoteManual==null){
     var steps=ProductTutorialSteps.TryGetValue(id,out var tutorial)?tutorial[italian?1:0]:new[]{body[i]};
     if(lang>1&&id!="vocal-remover-x")steps=LocalizedManualBlock("steps",id,lang,steps);
     html.Append("<ol>");
     foreach(var step in steps)html.Append("<li>"+Esc(step)+"</li>");
     html.Append("</ol>");
    }else html.Append("<p>"+Esc(body[i])+"</p>");
    html.Append(back+"</section>");
    if(i==1 && ProductControlReference.TryGetValue(id,out var controls)){
     html.Append("<section id='"+prefix+"parameters'><h2>"+Esc(parameterTitle)+"</h2>");
     html.Append("<p class='note'>"+(L("Control labels follow the English UI where verified. Units and effects refer to the described functions; numeric limits and advanced panels may vary by build.","I nomi dei controlli sono riportati come nell’interfaccia inglese quando verificabili. Le unità e gli effetti si riferiscono alle funzioni descritte; i limiti numerici e i pannelli avanzati possono cambiare tra build.","Los nombres de controles siguen la interfaz inglesa cuando se han verificado. Las unidades y efectos corresponden a las funciones descritas; los límites numéricos y paneles avanzados pueden variar entre versiones.","Les noms des commandes suivent l’interface anglaise lorsqu’ils ont été vérifiés. Les unités et effets correspondent aux fonctions décrites ; les limites numériques et panneaux avancés peuvent varier selon la version.","Bedienelementnamen entsprechen, soweit geprüft, der englischen Oberfläche. Einheiten und Effekte beziehen sich auf die beschriebenen Funktionen; Zahlenbereiche und erweiterte Bereiche können je nach Build abweichen."))+"</p>");
     if(id=="drive-x" || id=="pitch-x")html.Append("<p class='callout'>"+(L("Functional reference: not every label and panel has been checked against the current build interface.","Riferimento funzionale: non tutte le etichette e i pannelli sono stati verificati sulla schermata della build corrente.","Referencia funcional: no todas las etiquetas y paneles se han verificado en la interfaz de la versión actual.","Référence fonctionnelle : tous les libellés et panneaux n’ont pas été vérifiés sur l’interface de la version actuelle.","Funktionsreferenz: Nicht alle Beschriftungen und Bereiche wurden in der Oberfläche des aktuellen Builds geprüft."))+"</p>");
     html.Append("<table><thead><tr><th>"+(L("Control / parameter","Controllo / parametro","Control / parámetro","Commande / paramètre","Bedienelement / Parameter"))+"</th><th>"+(L("Function and effect on sound","Funzione ed effetto sul suono","Función y efecto en el sonido","Fonction et effet sonore","Funktion und Klangwirkung"))+"</th></tr></thead><tbody>");
     var descriptions=controls.Select(c=>c[italian?2:1]).ToArray();
     if(lang>1)descriptions=LocalizedManualBlock("controls",id,lang,descriptions);
     for(int c=0;c<controls.Length;c++)html.Append("<tr><td>"+Esc(controls[c][0])+"</td><td>"+Esc(descriptions[c])+"</td></tr>");
     html.Append("</tbody></table><p>"+back+"</p></section>");
    }
    if(i==2 && ProductRecipes.TryGetValue(id,out var recipe)){
     html.Append("<section id='"+prefix+"recipes'><h2>"+Esc(recipeTitle)+"</h2><p class='callout'>"+(L("Illustrative starting points, not official presets. Adjust to the material and compare at equal loudness.","Valori di partenza indicativi, non preset ufficiali. Regola in base al materiale e confronta a pari volume.","Puntos de partida orientativos, no presets oficiales. Ajusta al material y compara al mismo volumen.","Points de départ indicatifs, pas des presets officiels. Adaptez au signal et comparez à niveau égal.","Beispielhafte Ausgangspunkte, keine offiziellen Presets. An das Material anpassen und bei gleichem Pegel vergleichen."))+"</p><p>"+Esc(lang>1?LocalizedManualBlock("recipe",id,lang,new[]{recipe[0]})[0]:recipe[italian?1:0])+"</p>"+back+"</section>");
    }
   }
   }
   if(!planned){
    string install=(requestedId==VocalPreview.ProductId&&HubBuildIdentity.IsTest?VocalInstallHelp():RemoteManual(requestedId)?.install)??(requestedId=="vocal-remover-x"?VocalInstallHelp():requestedId=="meter-x"?(L("Install METER X through the HUB and launch it as a standalone application.","Installa METER X tramite HUB e avvialo come applicazione standalone.","Instala METER X desde HUB e inícialo como aplicación independiente.","Installez METER X via le HUB et lancez-le en tant qu’application autonome.","METER X über den HUB installieren und als eigenständige Anwendung starten.")):(L("Close your DAW, install through the HUB, then in FL Studio open Options > Manage plugins and run Find installed plugins. Open the effect from the Mixer. Sidechain X, Reverse FX and Stutter FX share FX SHELL.","Chiudi la DAW, installa tramite HUB, poi in FL Studio apri Options > Manage plugins ed esegui Find installed plugins. Apri il plugin dal mixer. Sidechain X, Reverse FX e Stutter FX condividono FX SHELL.","Cierra la DAW, instala desde HUB y en FL Studio abre Options > Manage plugins y ejecuta Find installed plugins. Abre el efecto desde Mixer. Sidechain X, Reverse FX y Stutter FX comparten FX SHELL.","Fermez la STAN, installez via le HUB, puis dans FL Studio ouvrez Options > Manage plugins et lancez Find installed plugins. Ouvrez l’effet depuis le Mixer. Sidechain X, Reverse FX et Stutter FX partagent FX SHELL.","DAW schließen, über den HUB installieren, dann in FL Studio Options > Manage plugins öffnen und Find installed plugins ausführen. Effekt im Mixer öffnen. Sidechain X, Reverse FX und Stutter FX teilen sich FX SHELL.")));
    html.Append("<section id='install'><h2>"+installTitle+"</h2><p>"+Esc(install)+"</p><p>"+(L("Windows x64. Suggested settings are starting points, not required values; controls can vary between builds.","Windows x64. Le impostazioni suggerite sono esempi, non valori obbligatori; i controlli possono variare tra build.","Windows x64. Los ajustes sugeridos son ejemplos, no valores obligatorios; los controles pueden variar entre versiones.","Windows x64. Les réglages conseillés sont des exemples, pas des valeurs obligatoires ; les commandes peuvent varier selon la version.","Windows x64. Empfohlene Einstellungen sind Beispiele, keine Pflichtwerte; Bedienelemente können je nach Build variieren."))+"</p></section>");
   }
   html.Append("<footer>DJ RUSSO FX HUB · "+Esc("v"+(typeof(MainWindow).Assembly.GetName().Version?.ToString(3)??"0.8.49"))+" · "+(L("Offline documentation","Documentazione offline","Documentación sin conexión","Documentation hors ligne","Offline-Dokumentation"))+" · <a href='https://github.com/djrusso1994/DJ-RUSSO-FX-HUB'>GitHub</a></footer></main></body></html>");
   string folder=Path.Combine(HubBuildIdentity.SettingsRoot,"Manuals",locale);
   Directory.CreateDirectory(folder);
   string file=Path.Combine(folder,(shell?"fx-shell":requestedId)+".html");
   File.WriteAllText(file,html.ToString(),new System.Text.UTF8Encoding(false));
   string anchor=shell?requestedId:"section0";
   Process.Start(new ProcessStartInfo(new Uri(file).AbsoluteUri+"#"+anchor){UseShellExecute=true});
  }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);
   NeonDialog.Show(this,T2("Unable to open the guide: ","Impossibile aprire la guida: ","No se pudo abrir la guía: ","Impossible d’ouvrir le guide : ","Anleitung konnte nicht geöffnet werden: ")+ex.Message,name,MessageBoxButton.OK,MessageBoxImage.Warning);
  }
 }

 private void ShowDocumentation(string? selectedSection)
 {
  var dialog=new Window {
   Title=T("guide")+" — "+this.Title,
   Owner=this,Width=780,Height=610,MinWidth=520,MinHeight=350,FontFamily=FontFamily,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,
   WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.CanResize,
   AllowsTransparency=true,
   Background=Brushes.Transparent,Foreground=(Brush)FindResource("FgBrush"),
   ShowInTaskbar=false
  };
  // Match the main HUB chrome: no native white top resize stripe.
  System.Windows.Shell.WindowChrome.SetWindowChrome(dialog,new System.Windows.Shell.WindowChrome{
   CaptionHeight=0,
   ResizeBorderThickness=new Thickness(7),
   GlassFrameThickness=new Thickness(0),
   CornerRadius=new CornerRadius(0),
   UseAeroCaptionButtons=false
  });
  var frame=new Border {
   BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1.5),
   Background=GlassModal.ReadableSurface(this),CornerRadius=new CornerRadius(10),
   Margin=new Thickness(2),SnapsToDevicePixels=true
  };
  var root=new DockPanel();
  // Guide has its own resizable Window: clip title and body to the same inner
  // rounded perimeter to prevent disconnected neon lines and dark corner seams.
  root.SizeChanged+=(_,_)=>{
   if(root.ActualWidth>0 && root.ActualHeight>0)
    root.Clip=new RectangleGeometry(new Rect(0,0,root.ActualWidth,root.ActualHeight),8.5,8.5);
  };
  var titleBar=new Grid {Height=48,Background=GlassModal.ReadableSurface(this,true)};
  titleBar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  titleBar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var title=new TextBlock {Text="DJ RUSSO FX HUB  •  "+T("guide"),FontSize=14,
   FontWeight=FontWeights.SemiBold,Foreground=(Brush)FindResource("SecondaryBrush"),
   VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,0,8,0)};
  titleBar.Children.Add(title);
  var close=new Button {Content="✕",Width=42,Height=34,Margin=new Thickness(0,0,9,0),
   FontSize=14,FontWeight=FontWeights.SemiBold,Cursor=System.Windows.Input.Cursors.Hand,
   Foreground=(Brush)FindResource("FgBrush"),Background=(Brush)FindResource("PanelBrush"),
   BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1),
   VerticalAlignment=VerticalAlignment.Center,
   Style=(Style)FindResource("WindowControlButton")};
  GlassModal.StyleClose(close,this);
  close.ToolTip=T2("Close","Chiudi","Cerrar","Fermer","Schließen");
  dialog.Resources.MergedDictionaries.Add(Resources);
  dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){dialog.Close();e.Handled=true;}};
  Grid.SetColumn(close,1);titleBar.Children.Add(close);
  close.Click+=(_,_)=>dialog.Close();
  titleBar.MouseLeftButtonDown+=(_,e)=>{
   if(e.OriginalSource is System.Windows.DependencyObject origin){
    for(var current=origin;current!=null;current=System.Windows.Media.VisualTreeHelper.GetParent(current)){
     if(current is Button)return;
     if(ReferenceEquals(current,titleBar))break;
    }
   }
   if(e.ClickCount==2){dialog.WindowState=dialog.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;return;}
   try{dialog.DragMove();}catch{}
  };
  DockPanel.SetDock(titleBar,Dock.Top);root.Children.Add(titleBar);
  var layout=new DockPanel {Margin=new Thickness(18)};
  var header=new TextBlock {Text=T("guide"),FontSize=20,FontWeight=FontWeights.SemiBold,
   Foreground=(Brush)FindResource("SecondaryBrush"),Margin=new Thickness(0,0,0,12)};
  DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
  var guideBody=new StackPanel {Margin=new Thickness(20,18,18,20)};
  var lines=ExpandedGuideLines(GuideTexts[Index],Index);
  var version=typeof(MainWindow).Assembly.GetName().Version?.ToString(3)??"0.8.49";
  header.Text=T2("Documentation Center","Centro documentazione","Centro de documentación","Centre de documentation","Dokumentationszentrum")+" · v"+version;
  guideBody.Children.Add(new TextBlock{Text=T2("General HUB guide · full product guides via the book button","Guida generale HUB · guide complete dei prodotti tramite il pulsante libro","Guía general · guías completas mediante el botón del libro","Guide général · guides complets via le bouton livre","HUB-Anleitung · vollständige Produktanleitungen über die Buchschaltfläche"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)});
  var indexPanel=new StackPanel{Margin=new Thickness(0,0,0,12)};
  var guideGroups=new System.Windows.Controls.Primitives.UniformGrid[4];
  var categoryTitles=new[]{
   new[]{"GENERAL INFORMATION","INFORMAZIONI GENERALI","INFORMACIÓN GENERAL","INFORMATIONS GÉNÉRALES","ALLGEMEINE INFORMATIONEN"},
   new[]{"PLUGINS AND SOFTWARE","PLUGIN E SOFTWARE","PLUGINS Y SOFTWARE","PLUGINS ET LOGICIELS","PLUGINS UND SOFTWARE"},
   new[]{"MANAGEMENT AND SECURITY","GESTIONE E SICUREZZA","GESTIÓN Y SEGURIDAD","GESTION ET SÉCURITÉ","VERWALTUNG UND SICHERHEIT"},
   new[]{"SUPPORT","ASSISTENZA","ASISTENCIA","ASSISTANCE","SUPPORT"}};
  for(int category=0;category<4;category++){
   indexPanel.Children.Add(new TextBlock{Text=categoryTitles[category][Index],Foreground=(Brush)FindResource("SecondaryBrush"),FontSize=12,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,8,0,5)});
   var groupGrid=new System.Windows.Controls.Primitives.UniformGrid{Columns=category==1?3:2,Margin=new Thickness(0,0,0,6)};
   guideGroups[category]=groupGrid;indexPanel.Children.Add(groupGrid);
   int captured=category;
   groupGrid.SizeChanged+=(_,_)=>{int cols=groupGrid.ActualWidth<420?1:captured==1&&groupGrid.ActualWidth>=570?3:2;if(groupGrid.Columns!=cols)groupGrid.Columns=cols;};
  }
  guideBody.Children.Add(new TextBlock{Text=new[]{"Contents","Indice","Índice","Sommaire","Inhalt"}[Index],Foreground=(Brush)FindResource("SecondaryBrush"),FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)});
  guideBody.Children.Add(indexPanel);
  var sectionLinks=new Dictionary<string,Border>();
  var navigation=new SectionNavigation(this,guideBody);
  for(int i=0;i<lines.Length;i++){
   var line=lines[i].Trim();
   if(string.IsNullOrWhiteSpace(line))continue;
   if(line=="https://github.com/djrusso1994/DJ-RUSSO-FX-HUB"){
    var link=new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(line)){
     NavigateUri=new Uri(line),Foreground=(Brush)FindResource("SecondaryBrush"),
     Cursor=System.Windows.Input.Cursors.Hand
    };
    link.RequestNavigate+=(_,args)=>{
     args.Handled=true;
     try{Process.Start(new ProcessStartInfo(args.Uri.AbsoluteUri){UseShellExecute=true});}
     catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);NeonDialog.Show(dialog,ex.Message,"DJ RUSSO FX HUB",MessageBoxButton.OK,MessageBoxImage.Warning);}
    };
    var linkText=new TextBlock{TextWrapping=TextWrapping.Wrap,FontSize=14,Margin=new Thickness(0,0,0,4)};
    linkText.Inlines.Add(link);
    guideBody.Children.Add(linkText);
    continue;
   }
   bool heading=i==0 || (line.Any(char.IsLetter) && line==line.ToUpperInvariant() && !line.StartsWith("https://",StringComparison.OrdinalIgnoreCase));
   var paragraph=new TextBlock{
    Text=line,TextWrapping=TextWrapping.Wrap,
    FontFamily=(FontFamily)System.Windows.Application.Current.FindResource("HubUiFont"),FontSize=i==0?20:heading?16:14,
    FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,
    Foreground=(Brush)FindResource(heading?"SecondaryBrush":"FgBrush"),
    LineHeight=22,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
    Margin=heading?new Thickness(0,i==0?0:16,0,6):new Thickness(0,0,0,4)
   };
   if(heading && i>0){
    var group=new StackPanel{Orientation=Orientation.Horizontal};
    string iconName=line switch {"ABOUT"=>"@info","INFORMAZIONI"=>"@info","INFORMACIÓN"=>"@info","INFORMATIONS"=>"@info","INFORMATIONEN"=>"@info","INSTALLATION AND REMOVAL"=>"@package","INSTALLAZIONE E RIMOZIONE"=>"@package","INSTALACIÓN Y ELIMINACIÓN"=>"@package","INSTALLATION ET SUPPRESSION"=>"@package","INSTALLATION UND ENTFERNUNG"=>"@package","FX HUB UPDATES"=>"@update","AGGIORNAMENTI FX HUB"=>"@update","ACTUALIZACIONES FX HUB"=>"@update","MISES À JOUR FX HUB"=>"@update","PLUGIN UPDATES"=>"@download","AGGIORNAMENTI PLUGIN"=>"@download","ACTUALIZACIONES PLUGIN"=>"@download","MISES À JOUR PLUGINS"=>"@download","PLUGIN-UPDATES"=>"@download","SECURITY AND SHA-256"=>"@security","SICUREZZA E SHA-256"=>"@security","SEGURIDAD Y SHA-256"=>"@security","SÉCURITÉ ET SHA-256"=>"@security","SICHERHEIT UND SHA-256"=>"@security","COMPATIBILITY AND REQUIREMENTS"=>"@monitor","COMPATIBILITÀ E REQUISITI"=>"@monitor","COMPATIBILIDAD Y REQUISITOS"=>"@monitor","COMPATIBILITÉ ET CONFIGURATION"=>"@monitor","KOMPATIBILITÄT UND ANFORDERUNGEN"=>"@monitor","DETECTION AND DIAGNOSTICS"=>"@diagnostic","RILEVAMENTO E DIAGNOSTICA"=>"@diagnostic","DETECCIÓN Y DIAGNÓSTICO"=>"@diagnostic","DÉTECTION ET DIAGNOSTIC"=>"@diagnostic","ERKENNUNG UND DIAGNOSE"=>"@diagnostic","UPDATES AND SETTINGS"=>"@settings","AGGIORNAMENTI E IMPOSTAZIONI"=>"@settings","ACTUALIZACIONES Y AJUSTES"=>"@settings","MISES À JOUR ET PARAMÈTRES"=>"@settings","UPDATES UND EINSTELLUNGEN"=>"@settings","TROUBLESHOOTING"=>"@tools","RISOLUZIONE DEI PROBLEMI"=>"@tools","SOLUCIÓN DE PROBLEMAS"=>"@tools","DÉPANNAGE"=>"@tools","FEHLERBEHEBUNG"=>"@tools","SUPPORT"=>"@support","SUPPORTO"=>"@support","SOPORTE"=>"@support","ASSISTANCE"=>"@support","CREDITS"=>"@credits","CREDITI"=>"@credits","CRÉDITOS"=>"@credits","CRÉDITS"=>"@credits","MITWIRKENDE"=>"@credits",_=>line};
    group.Children.Add(SectionIcon(iconName));
    paragraph.Margin=new Thickness(0,0,0,0);paragraph.VerticalAlignment=VerticalAlignment.Center;group.Children.Add(paragraph);
    var card=new Border{Child=group,Background=GlassModal.ReadableSurface(this,true),CornerRadius=new CornerRadius(7),Padding=new Thickness(7),Margin=new Thickness(0,12,0,6)};
    guideBody.Children.Add(card);
    if(!sectionLinks.ContainsKey(line)){
     sectionLinks.Add(line,card);
     var jump=SectionNavigationButton(line,iconName,out _);
     jump.Click+=(_,_)=>navigation.Navigate(card);
     int category=iconName is "@info" or "@package" or "@monitor"?0:
      iconName is "@update" or "@download" or "@security" or "@diagnostic" or "@settings"?2:
      iconName is "@tools" or "@support" or "@credits"?3:1;
     guideGroups[category].Children.Add(jump);
    }
   }else guideBody.Children.Add(paragraph);
  }
  var firstManagement=new[]{"FX HUB UPDATES","AGGIORNAMENTI FX HUB","ACTUALIZACIONES FX HUB","MISES À JOUR FX HUB","FX HUB UPDATES"}[Index];
  int productInsert=sectionLinks.TryGetValue(firstManagement,out var managementSection)?guideBody.Children.IndexOf(managementSection):guideBody.Children.Count;
  foreach(var p in ActiveCatalog()){
    var product=p;
    if(!sectionLinks.TryGetValue(product.name.ToUpperInvariant(),out var productSection)){
     var heading=new StackPanel{Orientation=Orientation.Horizontal};heading.Children.Add(SectionIcon(product.name));var label=ExtraText(product.name,true);label.Margin=new Thickness(0);heading.Children.Add(label);
     productSection=new Border{Child=heading,Background=GlassModal.ReadableSurface(this,true),CornerRadius=new CornerRadius(7),Padding=new Thickness(7),Margin=new Thickness(0,12,0,6)};
     guideBody.Children.Insert(productInsert++,productSection);sectionLinks[product.name.ToUpperInvariant()]=productSection;
     var remote=RemoteManual(product.id);
     var shortGuide=(product.id==VocalPreview.ProductId&&HubBuildIdentity.IsTest?new[]{VocalInstallHelp()}.Concat(VocalManualBody()).ToArray():remote?.body)??(product.id=="vocal-remover-x"?VocalManualBody():ProductManuals.TryGetValue(product.id,out var blocks)?(Index>1?LocalizedManualBlock("body",product.id,Index,blocks[0]):blocks[Index]):Array.Empty<string>());
     foreach(var line in shortGuide.Take(2))guideBody.Children.Insert(productInsert++,ExtraText(line));
     var jump=SectionNavigationButton(product.name,product.name,out _);var captured=productSection;jump.Click+=(_,_)=>navigation.Navigate(captured);guideGroups[1].Children.Add(jump);
     guideBody.Children.Insert(productInsert++,ExtraAction(T2("Full guide","Guida completa","Guía completa","Guide complet","Vollständige Anleitung"),"M10,5 Q6,2 2,4 V16 Q6,14 10,17 Q14,14 18,16 V4 Q14,2 10,5 Z M10,5 V17",(_,_)=>OpenProductManual(product.id,product.name)));
    }else{
     int next=guideBody.Children.IndexOf(productSection)+1;
     while(next<guideBody.Children.Count&&guideBody.Children[next] is not Border)next++;
     if(product.id==VocalPreview.ProductId&&HubBuildIdentity.IsTest){guideBody.Children.Insert(next,ExtraText(VocalInstallHelp()));if(next<=productInsert)productInsert++;next++;}
     guideBody.Children.Insert(next,ExtraAction(T2("Full guide","Guida completa","Guía completa","Guide complet","Vollständige Anleitung"),"M10,5 Q6,2 2,4 V16 Q6,14 10,17 Q14,14 18,16 V4 Q14,2 10,5 Z M10,5 V17",(_,_)=>OpenProductManual(product.id,product.name)));if(next<=productInsert)productInsert++;
    }
   }
  var bottomSpace=new Border{Height=0,IsHitTestVisible=false};
  guideBody.Children.Add(bottomSpace);
  var guideScroll=new ScrollViewer{
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
   Content=guideBody,Margin=new Thickness(0,0,5,0)
  };
  guideScroll.SizeChanged+=(_,_)=>bottomSpace.Height=Math.Max(0,guideScroll.ViewportHeight-85);
  guideBody.Margin=new Thickness(20,18,14,20);
  var guideOverlay=navigation.Attach(guideScroll,indexPanel,bottom:true);
  var content=new Border{
   Background=(Brush)FindResource("PanelBrush"),
   BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1),
   CornerRadius=new CornerRadius(8),Child=guideOverlay
  };
  layout.Children.Add(content);root.Children.Add(layout);frame.Child=root;dialog.Content=new System.Windows.Documents.AdornerDecorator{Child=frame};
  if(selectedSection!=null && sectionLinks.TryGetValue(selectedSection.ToUpperInvariant(),out var target)){
   dialog.Loaded+=(_,_)=>dialog.Dispatcher.BeginInvoke(new Action(()=>navigation.Navigate(target)),System.Windows.Threading.DispatcherPriority.Loaded);
  }
  GlassModal.ShowDialog(dialog);
 }

 // No upload and no API key: look up the SHA-256 digest published by GitHub for this release's installer.
 private string? verifiedInstallerSha256;
 private void CopyInstallerHash_Click(object sender,RoutedEventArgs e)
 {
   if(verifiedInstallerSha256 is null)return;
   try{
     Clipboard.SetText(verifiedInstallerSha256);
     SecurityStatus.Text="SHA-256: "+verifiedInstallerSha256+" • "+new[]{"Copied","Copiato","Copiado","Copié","Kopiert"}[Index];
   }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);SecurityStatus.Text=ex.Message;}
 }
 private void VirusTotalUpload_Click(object sender,RoutedEventArgs e){
  if(!VirusTotalReportButton.IsEnabled)return;
  if(verifiedInstallerSha256==null){VirusTotalReport_Click(sender,e);return;}
  try{OpenVirusTotalHash(verifiedInstallerSha256);}catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);SecurityStatus.Text=ex.Message;}
 }
 private static void OpenVirusTotalHash(string digest)=>Process.Start(new ProcessStartInfo("https://www.virustotal.com/gui/file/"+digest+"/detection"){UseShellExecute=true});
 private void VirusTotalManualUpload_Click(object sender,RoutedEventArgs e){
  try{Process.Start(new ProcessStartInfo("https://www.virustotal.com/gui/home/upload"){UseShellExecute=true});}
  catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);SecurityStatus.Text=ex.Message;}
 }
 private async void VirusTotalReport_Click(object sender,RoutedEventArgs e){
  if(!VirusTotalReportButton.IsEnabled)return;
  var picker=new Microsoft.Win32.OpenFileDialog{
   Title=T2("Select file to check","Seleziona file da verificare","Seleccionar archivo","Sélectionner un fichier","Datei auswählen"),
   Filter="Installer / VST3 (*.exe;*.vst3;*.dll;*.zip)|*.exe;*.vst3;*.dll;*.zip|All files (*.*)|*.*",
   InitialDirectory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),"VST3"),
   CheckFileExists=true,Multiselect=false
  };
  if(picker.ShowDialog(this)!=true)return;
  await CheckVirusTotalFile(picker.FileName);
 }
 private async void VirusTotalHub_Click(object sender,RoutedEventArgs e){
  if(Environment.ProcessPath is string path)await CheckVirusTotalFile(path);
 }
 private async System.Threading.Tasks.Task CheckVirusTotalFile(string path){
  if(!VirusTotalReportButton.IsEnabled)return;
  VirusTotalHubButton.IsEnabled=false;
  VirusTotalReportButton.IsEnabled=false;CopyInstallerHashButton.IsEnabled=false;verifiedInstallerSha256=null;
  SecurityStatus.Text=T2("Calculating SHA-256…","Calcolo SHA-256…","Calculando SHA-256…","Calcul SHA-256…","SHA-256 wird berechnet…");
  try{
   var digest=await System.Threading.Tasks.Task.Run(()=>{
    using var stream=File.OpenRead(path);
    return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)).ToLowerInvariant();
   });
   verifiedInstallerSha256=digest;CopyInstallerHashButton.IsEnabled=true;
   SecurityStatus.Text=System.IO.Path.GetFileName(path)+"\nSHA-256: "+digest+"\n"+T2(
    "VirusTotal may not have a report. Use Manual upload to upload manually if desired; no automatic upload.",
    "VirusTotal potrebbe non avere un rapporto. Usa Caricamento manuale per inviare il file; nessun invio automatico.",
    "Puede que no exista un informe. Usa Subida manual para subir el archivo manualmente.",
    "Le rapport peut être absent. Utilisez Envoi manuel pour envoyer le fichier manuellement.",
    "Möglicherweise existiert kein Bericht. Datei bei Bedarf manuell über VirusTotal hochladen.");
   OpenVirusTotalHash(digest);
  }catch(Exception ex){HubPerformanceTrace.Error("hub.caught",ex);SecurityStatus.Text=T2("Unable to check file: ","Impossibile verificare il file: ","No se pudo verificar: ","Vérification impossible : ","Prüfung nicht möglich: ")+ex.Message;}
  finally{VirusTotalReportButton.IsEnabled=true;VirusTotalHubButton.IsEnabled=true;}
 }
 private (Window window,TextBlock status,System.Windows.Controls.ProgressBar bar,TextBlock details,Button cancel) CreateUpdateProgressDialog(Action onCancel,Func<bool> isCancelled){
     var progressWindow=new Window{
       Title="DJ RUSSO FX HUB • UPDATE",Width=490,MinWidth=440,SizeToContent=SizeToContent.Height,
       WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=this,
       WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
       Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14,19,44)),
       Foreground=System.Windows.Media.Brushes.White,ShowInTaskbar=false
     };
     // Custom Neon Ghost title bar: no native white Windows title strip.
     var progressRoot=new Border{
       BorderBrush=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(142,89,229)),
       BorderThickness=new Thickness(1.5),CornerRadius=new CornerRadius(10),
       Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(14,19,44)),
       SnapsToDevicePixels=true
     };
     var progressStack=new StackPanel();
     var progressTitleBar=new Grid{Height=46,Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(24,20,49))};
     progressTitleBar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
     progressTitleBar.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
     var progressTitleText=new TextBlock{Text="DJ RUSSO FX HUB  •  UPDATE",FontSize=12,FontWeight=FontWeights.SemiBold,
       VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(20,0,0,0),
       Foreground=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(125,239,255))};
     progressTitleBar.Children.Add(progressTitleText);
     progressTitleBar.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==1)try{progressWindow.DragMove();}catch(InvalidOperationException){}};
     progressStack.Children.Add(progressTitleBar);
     var progressLayout=new StackPanel{Margin=new Thickness(24,18,24,24)};
     var progressHeading=new TextBlock{Text=new[]{"UPDATING DJ RUSSO FX HUB","AGGIORNAMENTO IN CORSO","ACTUALIZANDO DJ RUSSO FX HUB","MISE À JOUR DE DJ RUSSO FX HUB","DJ RUSSO FX HUB WIRD AKTUALISIERT"}[Index],FontSize=19,FontWeight=FontWeights.SemiBold,Foreground=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(103,231,242))};
     var progressStatus=new TextBlock{Text=new[]{"Connecting to GitHub...","Connessione a GitHub...","Conectando con GitHub...","Connexion à GitHub...","Verbindung mit GitHub..."}[Index],Margin=new Thickness(0,17,0,9),FontSize=14};
     var progressBrush=new System.Windows.Media.LinearGradientBrush{
       StartPoint=new Point(0,0.5),EndPoint=new Point(1,0.5),
       GradientStops=new System.Windows.Media.GradientStopCollection{
        new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromRgb(128,79,228),0),
        new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromRgb(250,123,226),0.47),
        new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromRgb(86,224,249),0.62),
        new System.Windows.Media.GradientStop(System.Windows.Media.Color.FromRgb(128,79,228),1)
       },RelativeTransform=new System.Windows.Media.TranslateTransform()
     };
     ((System.Windows.Media.TranslateTransform)progressBrush.RelativeTransform).BeginAnimation(
      System.Windows.Media.TranslateTransform.XProperty,
      new System.Windows.Media.Animation.DoubleAnimation{
       From=-0.5,To=0.5,Duration=new Duration(TimeSpan.FromSeconds(1.7)),
       AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever
      });
     var progressBar=new NeonProgressBar{
      Height=16,Minimum=0,Maximum=100,IsIndeterminate=true,
      Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(24,26,55)),
      BorderBrush=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(111,79,202)),
      BorderThickness=new Thickness(1),Foreground=progressBrush};
     var progressDetails=new TextBlock{Text="",Margin=new Thickness(0,10,0,0),FontSize=12};
     progressLayout.Children.Add(progressHeading);
     progressLayout.Children.Add(progressStatus);
     progressLayout.Children.Add(progressBar);
     progressLayout.Children.Add(progressDetails);
     var cancelButton=new Button{Content=new[]{"CANCEL","ANNULLA","CANCELAR","ANNULER","ABBRECHEN"}[Index],MinWidth=124,MinHeight=40,Padding=new Thickness(14,8,14,8),HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0),Foreground=System.Windows.Media.Brushes.White,Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(35,30,67)),BorderBrush=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(169,91,246)),BorderThickness=new Thickness(1.5),FontWeight=FontWeights.SemiBold,Cursor=System.Windows.Input.Cursors.Hand};
     // Explicit template prevents the default Windows button theme from hiding the label.
     var cancelBorderFactory=new FrameworkElementFactory(typeof(Border));
     cancelBorderFactory.SetValue(Border.BackgroundProperty,new System.Windows.TemplateBindingExtension(Button.BackgroundProperty));
     cancelBorderFactory.SetValue(Border.BorderBrushProperty,new System.Windows.TemplateBindingExtension(Button.BorderBrushProperty));
     cancelBorderFactory.SetValue(Border.BorderThicknessProperty,new System.Windows.TemplateBindingExtension(Button.BorderThicknessProperty));
     cancelBorderFactory.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
     var cancelTextFactory=new FrameworkElementFactory(typeof(ContentPresenter));
     cancelTextFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Center);
     cancelTextFactory.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
     cancelTextFactory.SetValue(ContentPresenter.RecognizesAccessKeyProperty,true);
     cancelBorderFactory.AppendChild(cancelTextFactory);
     cancelButton.Template=new ControlTemplate(typeof(Button)){VisualTree=cancelBorderFactory};
     var cancelBorder=cancelButton.BorderBrush;
     var cancelBackground=cancelButton.Background;
     cancelButton.MouseEnter+=(_,__)=>{cancelButton.BorderBrush=new SolidColorBrush(Color.FromRgb(99,234,255));cancelButton.Background=new SolidColorBrush(Color.FromRgb(50,43,90));};
     cancelButton.MouseLeave+=(_,__)=>{cancelButton.BorderBrush=cancelBorder;cancelButton.Background=cancelBackground;};
     cancelButton.Click+=(_,__)=>{cancelButton.IsEnabled=false;onCancel();};
     progressLayout.Children.Add(cancelButton);
     progressStack.Children.Add(progressLayout);
     progressRoot.Child=progressStack;
     progressWindow.Resources.MergedDictionaries.Add(Resources);
      LiquidHover.SetEnabled(cancelButton,true);
      progressWindow.Content=new System.Windows.Documents.AdornerDecorator{Child=progressRoot};
     progressWindow.Closing+=(_,e)=>{if(!!isCancelled() && cancelButton.IsEnabled){e.Cancel=true;onCancel();cancelButton.IsEnabled=false;}};
     return (progressWindow,progressStatus,progressBar,progressDetails,cancelButton);
 }
 // Single view state: at most one auxiliary panel and one selected navigation button.
 private enum AuxiliaryPanel { None, Settings, Scan }
 private AuxiliaryPanel auxiliaryPanel=AuxiliaryPanel.None;
 private Window? auxiliaryWindow;
 private bool scanInProgress;
 private void SetAuxiliaryPanel(AuxiliaryPanel panel)
 {
     if(panel==AuxiliaryPanel.None){auxiliaryWindow?.Close();return;}
     ShowAuxiliaryWindow(panel);
 }
 private void ShowAuxiliaryWindow(AuxiliaryPanel panel)
 {
     if(auxiliaryWindow!=null||panel==AuxiliaryPanel.None)return;
     if(panel==AuxiliaryPanel.Settings)ResetSettingsSections();
     var content=panel==AuxiliaryPanel.Settings?SettingsPanel:ScanResultsPanel;
     if(content.Parent is not Panel original)return;
     int originalIndex=original.Children.IndexOf(content);
     var oldMargin=content.Margin;
     original.Children.Remove(content);
     var caption=panel==AuxiliaryPanel.Settings?T("settings"):T2("Detect VST","Rileva VST","Detectar VST","Détecter VST","VST erkennen");
     var dialog=new Window{Owner=this,Title="DJ RUSSO FX HUB • "+caption,Width=panel==AuxiliaryPanel.Settings?980:880,Height=panel==AuxiliaryPanel.Settings?740:680,MinWidth=520,MinHeight=350,WindowStartupLocation=WindowStartupLocation.CenterOwner,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,FontFamily=FontFamily,UseLayoutRounding=true,SnapsToDevicePixels=true};
     if(panel==AuxiliaryPanel.Scan){dialog.SizeToContent=SizeToContent.Height;dialog.Height=double.NaN;}
     dialog.Resources.MergedDictionaries.Add(Resources);
     System.Windows.Shell.WindowChrome.SetWindowChrome(dialog,new System.Windows.Shell.WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(0),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
     content.Margin=new Thickness(2);content.MaxHeight=double.PositiveInfinity;content.CornerRadius=new CornerRadius(12);content.BorderThickness=new Thickness(1.5);
     content.SetResourceReference(Border.BackgroundProperty,"BgBrush");
     content.SetResourceReference(Border.BorderBrushProperty,"AccentBrush");
     content.Visibility=Visibility.Visible;
     content.BeginAnimation(UIElement.OpacityProperty,null);
     var auxiliaryAdorner=new System.Windows.Documents.AdornerDecorator{Child=content};dialog.Content=auxiliaryAdorner;auxiliaryWindow=dialog;auxiliaryPanel=panel;
     ProductDashboard.Visibility=Visibility.Visible;
     SettingsButton.Tag=panel==AuxiliaryPanel.Settings?"Selected":null;
     ScanButton.Tag=panel==AuxiliaryPanel.Scan?"Selected":null;
     var close=panel==AuxiliaryPanel.Settings?CloseSettingsButton:CloseScanButton;
     close.ToolTip=T2("Close","Chiudi","Cerrar","Fermer","Schließen");
     GlassModal.StyleClose(close,this);
     var heading=panel==AuxiliaryPanel.Settings?SettingsPanelHeading:ScanResultsHeading;
     if(heading.Parent is Grid titleBar){
         titleBar.Background=Brushes.Transparent;
         // The Settings and Detect VST windows are intentionally fixed to their owner.
     }
     dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){dialog.Close();e.Handled=true;}};
     dialog.Closing+=(_,e)=>{if(panel==AuxiliaryPanel.Scan&&scanInProgress)e.Cancel=true;};
     if(panel==AuxiliaryPanel.Scan){
         EventHandler? firstRender=null;
         firstRender=(_,_)=>{
             dialog.ContentRendered-=firstRender;
             Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(async ()=>{if(dialog.IsVisible)await ScanCoreAsync(true);}));
         };
         dialog.ContentRendered+=firstRender;
     }
     try{GlassModal.ShowDialog(dialog);}
     finally{
         if(panel==AuxiliaryPanel.Settings)ResetSettingsSections();
         content.Visibility=Visibility.Collapsed;auxiliaryAdorner.Child=null;dialog.Content=null;
         content.Margin=oldMargin;original.Children.Insert(Math.Min(originalIndex,original.Children.Count),content);
         auxiliaryWindow=null;auxiliaryPanel=AuxiliaryPanel.None;SettingsButton.Tag=null;ScanButton.Tag=null;
     }
 }
 private void Settings_Click(object sender,RoutedEventArgs e)=>ShowAuxiliaryWindow(AuxiliaryPanel.Settings);

}
