using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private const string NeonThemeName = "DJ RUSSO Neon Ghost";
    private const string NeonThemeFile = NeonThemeName + ".flstheme";
    private const string NeonWallpaperFile = "DJ_RUSSO_Neon_Ghost_4K.jpg";
    private const string NeonThumbnailFile = "thm" + NeonThemeName + ".jpg";
    private string DefaultFlThemes => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "Image-Line", "FL Studio", "Settings", "Themes");

    private string FlThemesPreference => Path.Combine(Path.GetDirectoryName(PrefPath)!, "fl-themes-path.txt");
    private string LoadFlThemesPath()
    {
        try{
            var saved=File.ReadAllText(FlThemesPreference).Trim();
            if(Path.IsPathFullyQualified(saved)&&IsFlThemesFolder(saved)&&Directory.Exists(Directory.GetParent(saved)?.Parent?.FullName))
                return saved;
        }catch{}
        return DefaultFlThemes;
    }
    private void SaveFlThemesPath(string path)
    {
        try{Directory.CreateDirectory(Path.GetDirectoryName(FlThemesPreference)!);File.WriteAllText(FlThemesPreference,path);}catch{}
    }

    private void ApplyExtrasLabels()
    {
        SetNavIcon(ExtrasButton, T2("BONUS & EXTRAS","BONUS & EXTRA","BONUS Y EXTRAS","BONUS & EXTRAS","BONUS & EXTRAS"),
            "M2,8 H18 V18 H2 Z M1,5 H19 V9 H1 Z M10,5 V18 M10,5 C4,5 4,0 7,1 Q9,1 10,5 M10,5 C16,5 16,0 13,1 Q11,1 10,5");
        SetNavIcon(VersionManagerButton, T2("VERSION MANAGER","GESTIONE VERSIONI","GESTOR DE VERSIONES","GESTION DES VERSIONS","VERSIONSMANAGER"),
            "M4,4 H16 V17 H4 Z M7,1 H13 V5 M7,9 H13 M7,13 H13");
    }

    private Window ExtrasWindow(string title, StackPanel body)
    {
        var dialog = new Window
        {
            Owner = this, Title = title, Width = 680, Height = 555, MinWidth = 460, MinHeight = 350,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, WindowStyle = WindowStyle.None,
            AllowsTransparency = true, ResizeMode = ResizeMode.CanResize, ShowInTaskbar = false,
            Background = Brushes.Transparent, Foreground = (Brush)FindResource("FgBrush"), FontFamily = FontFamily
        };
        var outer = new Border
        {
            Margin = new Thickness(2), Background = (Brush)FindResource("BgBrush"),
            BorderBrush = (Brush)FindResource("AccentBrush"), BorderThickness = new Thickness(1.6), CornerRadius = new CornerRadius(12)
        };
        var root = new DockPanel();
        root.SizeChanged += (_,_) => root.Clip = new RectangleGeometry(new Rect(0,0,Math.Max(0,root.ActualWidth),Math.Max(0,root.ActualHeight)),10,10);
        var header = new DockPanel { Background = (Brush)FindResource("SidebarBrush"), Margin = new Thickness(0), Height = 56 };
        var close = new Button { Content = "✕", Width = 39, Height = 34, Margin = new Thickness(8,0,12,0), Style = (Style)FindResource("WindowControlButton") };
        close.Click += (_,_) => dialog.Close();
        GlassModal.StyleClose(close, this);
        DockPanel.SetDock(close,Dock.Right);
        header.Children.Add(close);
        header.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("SecondaryBrush"), Margin = new Thickness(18,0,10,0),
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        DockPanel.SetDock(header,Dock.Top);
        root.Children.Add(header);
        body.Margin = new Thickness(18,16,18,18);
        root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        // Use the very same implicit scrollbar style and theme resources as the main window.
        foreach(var key in Resources.Keys)
            if(Resources[key] is Brush brush)dialog.Resources[key]=brush;
        if(Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] is Style scrollStyle)
            dialog.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=scrollStyle;
        dialog.FontFamily=(FontFamily)FindResource("HubUiFont");
        dialog.Resources["HubUiFont"]=FindResource("HubUiFont");
        outer.Child = root; dialog.Content = new System.Windows.Documents.AdornerDecorator{Child=outer};
        return dialog;
    }
    private TextBlock ExtraText(string text, bool heading = false)
        => new TextBlock { Text=text, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,4,0,10),
            FontSize=heading?18:13, FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,
            Foreground=(Brush)FindResource(heading?"SecondaryBrush":"FgBrush") };
    private Button ExtraAction(string text, RoutedEventHandler action)
    {
        var b = new Button { Content=text, Style=(Style)FindResource("NeonActionButton"), Margin=new Thickness(0,0,0,8),
            BorderBrush=(Brush)FindResource("AccentBrush"), Background=(Brush)FindResource("PanelBrush"), Foreground=(Brush)FindResource("FgBrush") };
        b.Click+=action;LiquidHover.SetEnabled(b,true);b.MouseEnter+=(_,_)=>BounceProductCard(b,false);
        return b;
    }
    private Border ExtraCard(StackPanel body)
        => new Border { Child=body, Padding=new Thickness(15), Margin=new Thickness(0,0,0,12),
            Background=(Brush)FindResource("CardFillBrush"), BorderBrush=(Brush)FindResource("AccentBrush"),
            BorderThickness=new Thickness(1), CornerRadius=new CornerRadius(10) };

    private void Extras_Click(object sender,RoutedEventArgs e)
    {
        if(OperationBusy)return;
        var body=new StackPanel();
        var dialog=ExtrasWindow(T2("Bonus & Extras","Bonus & Extra","Bonus y extras","Bonus & extras","Bonus & Extras"),body);
        var themeCard=new StackPanel();
        themeCard.Children.Add(ExtraText("FL STUDIO · NEON GHOST",true));
        themeCard.Children.Add(ExtraText(T2(
            "Install the DJ RUSSO theme and its 4K wallpaper in the FL Studio user Themes folder. Select the theme manually inside FL Studio.",
            "Installa il tema DJ RUSSO e il wallpaper 4K nella cartella utente Themes di FL Studio. Seleziona il tema manualmente dentro FL Studio.",
            "Instala el tema DJ RUSSO y el fondo 4K en la carpeta Themes del usuario. Selecciónalo manualmente en FL Studio.",
            "Installez le thème DJ RUSSO et le fond 4K dans le dossier utilisateur Themes. Sélectionnez le thème dans FL Studio.",
            "Installiert das DJ RUSSO-Theme und das 4K-Hintergrundbild im FL-Studio-Benutzerordner Themes. Wählen Sie es in FL Studio aus.")));
        var path=LoadFlThemesPath();
        var pathText=ExtraText(path);
        pathText.Foreground=(Brush)FindResource("SecondaryBrush");
        themeCard.Children.Add(pathText);
        var status=ExtraText("");
        void Refresh()
        {
            pathText.Text=path;
            bool exists=File.Exists(Path.Combine(path,"DJ RUSSO Themes",NeonThemeFile));
            status.Foreground=(Brush)FindResource(exists?"NeonGreenBrush":"FgBrush");
            status.Text=exists?T2("Theme file present","File del tema presente","Archivo del tema presente","Fichier du thème présent","Theme-Datei vorhanden"):
                T2("Not installed","Non installato","No instalado","Non installé","Nicht installiert");
        }
        themeCard.Children.Add(ExtraAction(T2("Choose Themes folder","Scegli cartella Themes","Elegir carpeta Themes","Choisir le dossier Themes","Themes-Ordner wählen"),(_,_)=>{
            var picker=new Microsoft.Win32.OpenFolderDialog { Title=T2("Choose FL Studio Settings\\Themes","Seleziona Settings\\Themes di FL Studio","Elegir Settings\\Themes","Choisir Settings\\Themes","Settings\\Themes auswählen"),
                InitialDirectory=Directory.Exists(path)?path:Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Multiselect=false };
            if(picker.ShowDialog(dialog)!=true)return;
            var selected=Path.GetFullPath(picker.FolderName);
            if(!IsFlThemesFolder(selected)){
                NeonDialog.Show(dialog,T2("Choose the Themes folder inside Settings.","Scegli la cartella Themes all'interno di Settings.","Selecciona Themes dentro de Settings.","Choisissez Themes dans Settings.","Wählen Sie Themes innerhalb von Settings."),dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);
                return;
            }
            path=selected;SaveFlThemesPath(path);Refresh();
        }));
        themeCard.Children.Add(ExtraAction(T2("Restore default folder","Ripristina cartella predefinita","Restaurar carpeta predeterminada","Rétablir le dossier par défaut","Standardordner wiederherstellen"),(_,_)=>{
            path=DefaultFlThemes;SaveFlThemesPath(path);Refresh();
        }));
        themeCard.Children.Add(ExtraAction(T2("Install Neon Ghost theme","Installa tema Neon Ghost","Instalar tema Neon Ghost","Installer le thème Neon Ghost","Neon Ghost installieren"),(_,_)=>{
            try{
                if(!IsFlThemesFolder(path))throw new IOException(T2("Invalid Themes folder.","Cartella Themes non valida.","Carpeta Themes no válida.","Dossier Themes non valide.","Ungültiger Themes-Ordner."));
                var dataRoot=Directory.GetParent(path)?.Parent?.FullName;
                if(dataRoot==null||!Directory.Exists(dataRoot)){
                    NeonDialog.Show(dialog,T2("FL Studio user data was not found. Open FL Studio once or choose its custom Themes folder.",
                        "Cartella dati FL Studio non trovata. Apri FL Studio almeno una volta oppure scegli la cartella Themes personalizzata.",
                        "No se encontraron los datos de FL Studio. Abre FL Studio o selecciona su carpeta Themes.",
                        "Données FL Studio introuvables. Ouvrez FL Studio ou choisissez son dossier Themes.",
                        "FL-Studio-Benutzerdaten fehlen. Öffnen Sie FL Studio oder wählen Sie den Themes-Ordner."),dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);return;
                }
                if(NeonDialog.Show(dialog,T2("Install only the new theme files? Other themes and the active theme will not be modified.",
                    "Installare soltanto i nuovi file del tema? Gli altri temi e quello attivo non verranno modificati.",
                    "¿Instalar solo los archivos nuevos? No se modificará el tema activo.",
                    "Installer uniquement les nouveaux fichiers ? Le thème actif ne sera pas modifié.",
                    "Nur die neuen Theme-Dateien installieren? Das aktive Theme bleibt unverändert.")+"\n\n"+path,dialog.Title,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                InstallNeonTheme(path);
                Refresh();
                NeonDialog.Show(dialog,T2("Theme installed. Open FL Studio > Options > Theme (F10), choose DJ RUSSO Neon Ghost and click Accept. Reopen FL Studio if the theme list is not refreshed.",
                    "Tema installato. Apri FL Studio > Options > Theme (F10), scegli DJ RUSSO Neon Ghost e premi Accept. Se non appare, riapri FL Studio.",
                    "Tema instalado. En FL Studio abre Options > Theme (F10), elige DJ RUSSO Neon Ghost y pulsa Accept. Reinicia FL Studio si no aparece.",
                    "Thème installé. Dans FL Studio, Options > Theme (F10), choisissez DJ RUSSO Neon Ghost puis Accept. Redémarrez si nécessaire.",
                    "Theme installiert. In FL Studio Options > Theme (F10) öffnen, DJ RUSSO Neon Ghost wählen und Accept klicken. Bei Bedarf FL Studio neu öffnen."),dialog.Title);
            }catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        }));
        themeCard.Children.Add(ExtraAction(T2("Open Themes folder","Apri cartella Themes","Abrir Themes","Ouvrir Themes","Themes öffnen"),(_,_)=>{
            try{if(!Directory.Exists(path))throw new DirectoryNotFoundException(path);Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
            catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        }));
        themeCard.Children.Add(status);Refresh();body.Children.Add(ExtraCard(themeCard));
        var wallpaperCard=new StackPanel();
        wallpaperCard.Children.Add(ExtraText("NEON GHOST · 3840 × 2160",true));
        wallpaperCard.Children.Add(ExtraText(T2("Save the original HUB-inspired 4K wallpaper separately.","Salva separatamente il wallpaper 4K ispirato all'HUB.","Guarda el fondo 4K por separado.","Enregistrez le fond 4K séparément.","4K-Hintergrundbild separat speichern.")));
        wallpaperCard.Children.Add(ExtraAction(T2("Save 4K wallpaper","Salva wallpaper 4K","Guardar fondo 4K","Enregistrer le fond 4K","4K-Hintergrund speichern"),(_,_)=>{
            try{
                var picker=new Microsoft.Win32.SaveFileDialog{FileName=NeonWallpaperFile,DefaultExt=".jpg",Filter="JPEG (*.jpg)|*.jpg",OverwritePrompt=true,AddExtension=true};
                if(picker.ShowDialog(dialog)!=true)return;
                using var source=OpenApprovedWallpaper();
                using var output=new FileStream(picker.FileName,FileMode.Create,FileAccess.Write,FileShare.None);
                source.CopyTo(output);
                NeonDialog.Show(dialog,picker.FileName,dialog.Title);
            }catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        }));
        body.Children.Add(ExtraCard(wallpaperCard));
        GlassModal.ShowDialog(dialog);
    }

    private static bool IsFlThemesFolder(string path)
    {
        var dir=new DirectoryInfo(path);
        return dir.Name.Equals("Themes",StringComparison.OrdinalIgnoreCase) && dir.Parent?.Name.Equals("Settings",StringComparison.OrdinalIgnoreCase)==true;
    }
    private void InstallNeonTheme(string path)
    {
        var pack=Path.Combine(path,"DJ RUSSO Themes");
        Directory.CreateDirectory(pack);
        var files=new[]{Path.Combine(pack,NeonThemeFile),Path.Combine(pack,NeonWallpaperFile),Path.Combine(pack,NeonThumbnailFile),Path.Combine(path,"DJ RUSSO Themes.ini")};
        if(files.Any(p=>File.Exists(p)||Directory.Exists(p)))
            throw new IOException(T2("One or more theme files already exist. Move or back them up before reinstalling; nothing was overwritten.",
                "Uno o più file del tema esistono già. Spostali o salvali prima di reinstallare: nessun file è stato sovrascritto.",
                "Ya existen archivos del tema. Haz una copia antes de reinstalar.",
                "Des fichiers existent déjà. Sauvegardez-les avant de réinstaller.",
                "Theme-Dateien existieren bereits. Vor Neuinstallation sichern."));
        var created=new List<string>();
        try{
            void WriteNew(string file,Action<Stream> write)
            {
                using var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                created.Add(file);write(stream);
            }
            WriteNew(files[1],s=>RenderNeonWallpaper(s,3840,2160));
            WriteNew(files[2],s=>RenderNeonWallpaper(s,352,192));
            WriteNew(files[0],s=>{var bytes=new UTF8Encoding(false).GetBytes(BuildNeonTheme());s.Write(bytes,0,bytes.Length);});
            WriteNew(files[3],s=>{var bytes=Encoding.UTF8.GetBytes("[Ini]\r\nVersion=1\r\n");s.Write(bytes,0,bytes.Length);});
        }catch{
            foreach(var file in created)try{File.Delete(file);}catch{}
            throw;
        }
    }

    private static string BuildNeonTheme()
    {
        static int Bgr(string hex)
        {
            var c=(Color)ColorConverter.ConvertFromString(hex);
            return unchecked((int)(0xFF000000u|((uint)c.B<<16)|((uint)c.G<<8)|c.R));
        }
        var values=new Dictionary<string,string>{
            ["Hue"]="0",["Saturation"]="-192",["Lightness"]="-235",["Contrast"]="-12",
            ["Text"]="255",["Lightmode"]="1",["OverrideClips"]="0",["BackMode"]="0",
            ["BackPicFilename"]=NeonWallpaperFile,["BackHTMLFileName"]="Default.txt"
        };
        var palette=new Dictionary<string,string>{
            ["BackColor"]="#090C12",["TextColor"]="#F4F4F4",["Selected"]="#65548C",["Highlight"]="#719AB5",
            ["Mute"]="#666E7C",["Option"]="#9BA6B5",["StepEven"]="#364A60",["StepOdd"]="#242B38",
            ["Meter0"]="#467E87",["Meter1"]="#64A4AA",["Meter2"]="#83B8A0",["Meter3"]="#C4B778",["Meter4"]="#D89569",["Meter5"]="#DA727C"
        };
        foreach(var kv in palette)values[kv.Key]=Bgr(kv.Value).ToString(CultureInfo.InvariantCulture);
        foreach(var prefix in new[]{"PR","PL","EE"}){
            values[prefix+"Gridback"]=(Bgr("#191E28") & 0xFFFFFF).ToString(CultureInfo.InvariantCulture);
            values[prefix+"GridCustom"]="1"; values[prefix+"GridContrast"]="100";
        }
        string[] notes={"#719AB5","#8272AA","#B28CA9","#7295C0","#72A8B5","#A18DBD","#B7849E","#C4A6B8","#83B8A0","#C4B778","#D89569","#DA727C","#9BAFC9","#B8ACD0","#8DB9BD","#D5DBE4"};
        for(int i=0;i<notes.Length;i++)values["NoteColor"+i]=Bgr(notes[i]).ToString(CultureInfo.InvariantCulture);
        return "\uFEFF"+string.Join("\r\n",values.Select(kv=>kv.Key+"="+kv.Value))+"\r\n";
    }
    private void RenderNeonWallpaper(Stream output,int width,int height)
    {
        using var source=OpenApprovedWallpaper();
        if(width==3840&&height==2160){source.CopyTo(output);return;}
        var decoder=BitmapDecoder.Create(source,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
        var original=decoder.Frames[0];
        double scale=Math.Max(width/(double)original.PixelWidth,height/(double)original.PixelHeight);
        var visual=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
        using(var dc=visual.RenderOpen())
        {
            double w=original.PixelWidth*scale,h=original.PixelHeight*scale;
            dc.DrawImage(original,new Rect((width-w)/2,(height-h)/2,w,h));
        }
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder=new JpegBitmapEncoder{QualityLevel=96};
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(output);
    }
    private Stream OpenApprovedWallpaper()
    {
        var stream=typeof(MainWindow).Assembly.GetManifestResourceStream("DJRusso.NeonGhost.Wallpaper");
        if(stream==null)throw new IOException(T2("Approved wallpaper is missing from this build.","Il wallpaper approvato manca in questa build.","Falta el fondo aprobado en esta compilación.","Le fond approuvé manque dans cette version.","Das freigegebene Hintergrundbild fehlt in diesem Build."));
        return stream;
    }

    private void VersionManager_Click(object sender,RoutedEventArgs e)
    {
        if(OperationBusy)return;
        var body=new StackPanel();
        var dialog=ExtrasWindow(T2("Version Manager","Gestione versioni","Gestor de versiones","Gestion des versions","Versionsmanager"),body);
        var hub=new StackPanel();
        hub.Children.Add(ExtraText("DJ RUSSO FX HUB",true));
        hub.Children.Add(ExtraText(T2("Installed HUB version: ","Versione HUB installata: ","Versión instalada: ","Version installée : ","Installierte Version: ")+
            (typeof(MainWindow).Assembly.GetName().Version?.ToString(3)??"0.8.49")+Test2BuildSuffix));
        hub.Children.Add(ExtraAction(T2("Open official release archive","Apri archivio release ufficiali","Abrir versiones oficiales","Ouvrir les versions officielles","Offizielle Releases öffnen"),(_,_)=>{
            Process.Start(new ProcessStartInfo("https://github.com/djrusso1994/DJ-RUSSO-FX-HUB/releases"){UseShellExecute=true});
        }));
        hub.Children.Add(ExtraText(T2("Back up before running an older installer. Older releases may not recognize newly added plugins.",
            "Crea un backup prima di eseguire un installer precedente. Le release meno recenti potrebbero non riconoscere i nuovi plugin.",
            "Haz una copia antes de instalar una versión anterior. Puede no reconocer plugins nuevos.",
            "Sauvegardez avant d'installer une ancienne version. Elle peut ignorer les nouveaux plugins.",
            "Vor einer älteren Installation sichern. Ältere Versionen erkennen neue Plugins eventuell nicht.")));
        body.Children.Add(ExtraCard(hub));
        var packages=new StackPanel();
        packages.Children.Add(ExtraText(T2("Bundled plugin versions","Versioni dei plugin inclusi","Versiones incluidas","Versions incluses","Enthaltene Plugin-Versionen"),true));
        packages.Children.Add(ExtraText(T2("Only verified current packages are available for installation. Historical VST replacement is not enabled yet.",
            "Solo i pacchetti correnti verificati sono installabili. La sostituzione con VST precedenti non è ancora abilitata.",
            "Solo se pueden instalar paquetes actuales verificados. La sustitución por versiones anteriores aún no está habilitada.",
            "Seuls les paquets actuels vérifiés sont installables. Le remplacement par d'anciennes versions n'est pas encore activé.",
            "Nur geprüfte aktuelle Pakete sind installierbar. Der Austausch gegen ältere VST ist noch nicht aktiviert.")));
        foreach(var id in new[]{"fx-shell","reverb-x","delay-x","compressor-x","eq-x","drive-x","stereo-x","auto-master-x","transient-x","pitch-x","meter-x"})
            packages.Children.Add(ExtraText(id.ToUpperInvariant().Replace('-',' ')+"  •  "+VersionDisplay(id)));
        packages.Children.Add(ExtraAction(T2("Create HUB backup","Crea backup HUB","Crear copia HUB","Créer une sauvegarde HUB","HUB sichern"),(_,_)=>{dialog.Close();Dispatcher.BeginInvoke(new Action(()=>Backup_Click(this,new RoutedEventArgs())));}));
        packages.Children.Add(ExtraAction(T2("Open backups","Apri backup","Abrir copias","Ouvrir les sauvegardes","Backups öffnen"),(_,_)=>OpenBackupFolder_Click(this,new RoutedEventArgs())));
        body.Children.Add(ExtraCard(packages));
        GlassModal.ShowDialog(dialog);
    }
}
