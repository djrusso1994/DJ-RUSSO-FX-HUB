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
    private const string NeonFlWallpaperFile = "DJ_RUSSO_Neon_Ghost_FL.jpg";
    private const string NeonFlHtmlFile = "DJ_RUSSO_Neon_Ghost_FL.html";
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

    private Window ExtrasWindow(string title, StackPanel body,bool backToTop=false)
    {
        var dialog = new Window
        {
            Owner = this, Title = title, Width = 680, SizeToContent=SizeToContent.Height, MinWidth = 460, MinHeight = 220,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, WindowStyle = WindowStyle.None,
            AllowsTransparency = true, ResizeMode = ResizeMode.CanResize, ShowInTaskbar = false,
            Background = Brushes.Transparent, Foreground = (Brush)FindResource("FgBrush"), FontFamily = FontFamily
        };
        var outer = new Border
        {
            Margin = new Thickness(2), Background = GlassModal.ReadableSurface(this),
            BorderBrush = (Brush)FindResource("AccentBrush"), BorderThickness = new Thickness(1.6), CornerRadius = new CornerRadius(12)
        };
        var root = new DockPanel();
        root.SizeChanged += (_,_) => root.Clip = new RectangleGeometry(new Rect(0,0,Math.Max(0,root.ActualWidth),Math.Max(0,root.ActualHeight)),10,10);
        var header = new DockPanel { Background = GlassModal.ReadableSurface(this,true), Margin = new Thickness(0), Height = 56 };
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
        var viewer=new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        root.Children.Add(backToTop?new SectionNavigation(this,body).Attach(viewer,body,true,true):viewer);
        // Use the very same implicit scrollbar style and theme resources as the main window.
        dialog.Resources.MergedDictionaries.Add(Resources);
        dialog.UseLayoutRounding=true;
        dialog.SnapsToDevicePixels=true;
        dialog.FontFamily=(FontFamily)FindResource("HubUiFont");
        dialog.Resources["HubUiFont"]=FindResource("HubUiFont");
        outer.Child = root; dialog.Content = new System.Windows.Documents.AdornerDecorator{Child=outer};
        return dialog;
    }
    private TextBlock ExtraText(string text, bool heading = false)
        => new TextBlock { Text=text, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,4,0,10),
            FontSize=heading?18:13, FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,
            Foreground=(Brush)FindResource(heading?"SecondaryBrush":"FgBrush") };
    private Button ExtraAction(string text, RoutedEventHandler action)=>ExtraAction(text,"M4,10 H16 M12,6 L16,10 L12,14",action);
    private Button ExtraAction(string text,string glyph,RoutedEventHandler action)
    {
        var b = new Button { Content=text, Style=(Style)FindResource("NeonStableActionButton"), Margin=new Thickness(0,0,0,8),
            BorderBrush=(Brush)FindResource("AccentBrush"), Background=(Brush)FindResource("CardFillBrush"), Foreground=(Brush)FindResource("FgBrush") };
        ApplyExtraActionIcon(b,glyph);
        b.Click+=action;LiquidHover.SetEnabled(b,true);EnableExtrasMotion(b,b);
        return b;
    }
    private void ApplyExtraActionIcon(Button b,string glyph)
    {
        var panel=new FrameworkElementFactory(typeof(StackPanel));
        panel.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
        panel.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        var icon=new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
        var geometry=Geometry.Parse(glyph);geometry.Freeze();
        icon.SetValue(System.Windows.Shapes.Path.DataProperty,geometry);
        icon.SetResourceReference(System.Windows.Shapes.Path.StrokeProperty,"SecondaryBrush");
        icon.SetValue(System.Windows.Shapes.Path.StrokeThicknessProperty,1.6);
        icon.SetValue(System.Windows.Shapes.Path.StrokeStartLineCapProperty,PenLineCap.Round);
        icon.SetValue(System.Windows.Shapes.Path.StrokeEndLineCapProperty,PenLineCap.Round);
        icon.SetValue(System.Windows.Shapes.Path.StrokeLineJoinProperty,PenLineJoin.Round);
        icon.SetValue(FrameworkElement.WidthProperty,19d);icon.SetValue(FrameworkElement.HeightProperty,19d);
        icon.SetValue(System.Windows.Shapes.Path.StretchProperty,Stretch.Uniform);
        icon.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,9,0));
        icon.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        panel.AppendChild(icon);
        var label=new FrameworkElementFactory(typeof(TextBlock));label.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding());
        label.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);label.SetValue(TextBlock.LineHeightProperty,double.NaN);label.SetValue(TextBlock.LineStackingStrategyProperty,LineStackingStrategy.MaxHeight);label.SetValue(TextBlock.PaddingProperty,new Thickness(0,1,0,2));label.SetValue(TextOptions.TextFormattingModeProperty,TextFormattingMode.Ideal);panel.AppendChild(label);
        b.ContentTemplate=new DataTemplate{VisualTree=panel};
    }
    private void InitializeSecurityActions()
    {
        ApplyExtraActionIcon(VirusTotalReportButton,"M3,2 H12 L17,7 V14 M12,2 V7 H17 M3,2 V18 H10 M14,12 A4,4 0 1 1 13.99,12 M17,17 L19,19");
        ApplyExtraActionIcon(VirusTotalHubButton,"M10,2 L18,5 V10 C18,14 14,17 10,19 C6,17 2,14 2,10 V5 Z M6,10 L9,13 L14,7");
        ApplyExtraActionIcon(VirusTotalUploadButton,"M3,3 H12 L17,8 V18 H3 Z M12,3 V8 H17 M6,14 H14 M6,10 H10");
        ApplyExtraActionIcon(VirusTotalManualButton,"M3,13 V18 H17 V13 M10,15 V2 M5,7 L10,2 L15,7");
        ApplyExtraActionIcon(CopyInstallerHashButton,"M6,6 H18 V18 H6 Z M3,14 H2 V2 H14 V3 M9,10 H15 M9,14 H15");
    }
    private Border ExtraCard(StackPanel body)
        => new Border { Child=body, Padding=new Thickness(15), Margin=new Thickness(0,0,0,12),
            Background=GlassModal.ReadableSurface(this,true), BorderBrush=(Brush)FindResource("AccentBrush"),
            BorderThickness=new Thickness(1), CornerRadius=new CornerRadius(10) };

    private void Extras_Click(object sender,RoutedEventArgs e)
    {
        if(OperationBusy)return;
        var body=new StackPanel();
        var dialog=ExtrasWindow(T2("Bonus & Extras","Bonus & Extra","Bonus y extras","Bonus & extras","Bonus & Extras"),body,true);
        // Keep the existing modal, owner, installer actions and shared graphics.
        dialog.Width=Math.Min(1060,Math.Max(680,ActualWidth-48));
        dialog.SizeToContent=SizeToContent.Manual;dialog.Height=Math.Min(790,Math.Max(500,ActualHeight-70));
        var themeCard=new StackPanel();
        if(!HubBuildIdentity.IsTest)themeCard.Children.Add(ExtraText(HubBuildIdentity.IsTest?"FL STUDIO · "+T2("THEME COLLECTION","COLLEZIONE TEMI","COLECCIÓN DE TEMAS","COLLECTION DE THÈMES","THEME-SAMMLUNG"):"FL STUDIO · NEON GHOST",true));
        if(!HubBuildIdentity.IsTest)themeCard.Children.Add(ExtraText(T2(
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
        Action? refreshVariantCards=null;
        void Refresh()
        {
            pathText.Text=path;
            bool exists=File.Exists(Path.Combine(path,"DJ RUSSO Themes",NeonThemeFile));
            status.Foreground=(Brush)FindResource(exists?"NeonGreenBrush":"FgBrush");
            status.Text=exists?T2("Theme file present","File del tema presente","Archivo del tema presente","Fichier du thème présent","Theme-Datei vorhanden"):
                T2("Not installed","Non installato","No instalado","Non installé","Nicht installiert");
            refreshVariantCards?.Invoke();
        }
        var chooseThemeFolder=ExtraAction(T2("Choose folder","Scegli cartella","Elegir carpeta","Choisir le dossier","Ordner wählen"),"M2,5 H8 L10,7 H18 V17 H2 Z",(_,_)=>{
            var picker=new Microsoft.Win32.OpenFolderDialog { Title=T2("Choose FL Studio Settings\\Themes","Seleziona Settings\\Themes di FL Studio","Elegir Settings\\Themes","Choisir Settings\\Themes","Settings\\Themes auswählen"),
                InitialDirectory=Directory.Exists(path)?path:Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Multiselect=false };
            if(picker.ShowDialog(dialog)!=true)return;
            var selected=Path.GetFullPath(picker.FolderName);
            if(!IsFlThemesFolder(selected)){
                NeonDialog.Show(dialog,T2("Choose the Themes folder inside Settings.","Scegli la cartella Themes all'interno di Settings.","Selecciona Themes dentro de Settings.","Choisissez Themes dans Settings.","Wählen Sie Themes innerhalb von Settings."),dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);
                return;
            }
            path=selected;SaveFlThemesPath(path);Refresh();
        });
        var restoreThemeFolder=ExtraAction(T2("Restore default folder","Ripristina cartella predefinita","Restaurar carpeta predeterminada","Rétablir le dossier par défaut","Standardordner wiederherstellen"),"M4,7 A7,7 0 1 1 4,14 M4,2 V7 H9",(_,_)=>{
            path=DefaultFlThemes;SaveFlThemesPath(path);Refresh();
        });
        if(!HubBuildIdentity.IsTest){themeCard.Children.Add(chooseThemeFolder);themeCard.Children.Add(restoreThemeFolder);}
        else{
          var menu=new ContextMenu();var custom=new MenuItem{Header=T2("Choose custom folder","Scegli cartella personalizzata","Elegir carpeta personalizada","Choisir un dossier personnalisé","Benutzerordner wählen")};
          custom.Click+=(_,_)=>chooseThemeFolder.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));menu.Items.Add(custom);
          var reset=new MenuItem{Header=restoreThemeFolder.Content};reset.Click+=(_,_)=>restoreThemeFolder.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));menu.Items.Add(reset);
          StyleNeonContextMenu(menu);chooseThemeFolder.ContextMenu=menu;
        }
        var neonInstall=ExtraAction(T2("Install","Installa","Instalar","Installer","Installieren"),"M10,2 V13 M5,8 L10,13 L15,8 M3,13 V18 H17 V13",(_,_)=>{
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
                if(NeonDialog.Show(dialog,T2("Install or update the DJ RUSSO theme? Existing DJ RUSSO theme files are backed up before an upgrade. Other themes will not be modified.",
                    "Installare o aggiornare il tema DJ RUSSO? Prima di un aggiornamento viene creato un backup. Gli altri temi non verranno modificati.",
                    "¿Instalar o actualizar el tema DJ RUSSO? Se crea una copia antes de actualizar. No se modificarán otros temas.",
                    "Installer ou mettre à jour le thème DJ RUSSO ? Une sauvegarde précède la mise à jour. Les autres thèmes restent inchangés.",
                    "DJ RUSSO Theme installieren oder aktualisieren? Vor dem Update wird eine Sicherung erstellt. Andere Themes bleiben unverändert.")+"\n\n"+path,dialog.Title,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                InstallNeonTheme(path);
                if(HubBuildIdentity.IsTest)SaveNeonThemeReceipt(path);
                Refresh();
                NeonDialog.Show(dialog,T2("Theme installed. Select DJ RUSSO Neon Ghost in FL Studio > Options > Theme (F10). If the wallpaper is not loaded, use View > Background > Set dynamic wallpaper / HTML document and select the HTML file below. Save the theme.",
                    "Tema installato. Seleziona DJ RUSSO Neon Ghost in FL Studio > Options > Theme (F10). Se lo sfondo non viene caricato, usa View > Background > Set dynamic wallpaper / HTML document e seleziona il file HTML indicato sotto. Salva il tema.",
                    "Tema instalado. Elige DJ RUSSO Neon Ghost en Options > Theme (F10). Si no aparece el fondo, usa View > Background > Set dynamic wallpaper / HTML document y selecciona el HTML indicado. Guarda el tema.",
                    "Thème installé. Choisissez DJ RUSSO Neon Ghost dans Options > Theme (F10). Si le fond ne charge pas, utilisez View > Background > Set dynamic wallpaper / HTML document et sélectionnez le HTML indiqué. Enregistrez le thème.",
                    "Theme installiert. DJ RUSSO Neon Ghost unter Options > Theme (F10) wählen. Falls der Hintergrund fehlt, unter View > Background > Set dynamic wallpaper / HTML document die angegebene HTML-Datei wählen. Theme speichern.")+"\n\n"+Path.Combine(path,"DJ RUSSO Themes",NeonFlHtmlFile),dialog.Title);
            }catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        });
        if(!HubBuildIdentity.IsTest)themeCard.Children.Add(neonInstall);
        var openThemeFolder=ExtraAction(T2("Open folder","Apri cartella","Abrir carpeta","Ouvrir le dossier","Ordner öffnen"),"M2,5 H8 L10,7 H18 L16,17 H2 Z M2,10 H19 L16,17",(_,_)=>{
            try{if(!Directory.Exists(path))throw new DirectoryNotFoundException(path);Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
            catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        });
        if(HubBuildIdentity.IsTest){var folderButtons=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};openThemeFolder.Margin=new Thickness(0,0,3,6);chooseThemeFolder.Margin=new Thickness(3,0,0,6);folderButtons.Children.Add(openThemeFolder);folderButtons.Children.Add(chooseThemeFolder);themeCard.Children.Add(folderButtons);chooseThemeFolder.ToolTip=T2("Right-click to restore default folder","Tasto destro per ripristinare il percorso predefinito","Clic derecho para restaurar la carpeta","Clic droit pour rétablir le dossier","Rechtsklick für Standardordner");}else{themeCard.Children.Add(openThemeFolder);themeCard.Children.Add(status);}Refresh();
        var wallpaperCard=new StackPanel();
        if(!HubBuildIdentity.IsTest)wallpaperCard.Children.Add(ExtraText("NEON GHOST · 3840 × 2160",true));
        if(!HubBuildIdentity.IsTest)wallpaperCard.Children.Add(ExtraText(T2("Save the original HUB-inspired 4K wallpaper separately.","Salva separatamente il wallpaper 4K ispirato all'HUB.","Guarda el fondo 4K por separado.","Enregistrez le fond 4K séparément.","4K-Hintergrundbild separat speichern.")));
        var neonSave=ExtraAction(T2("Save wallpaper 4K","Salva wallpaper 4K","Guardar fondo 4K","Enregistrer le fond 4K","4K-Hintergrund speichern"),"M2,2 H18 V18 H2 Z M3,15 L8,9 L11,12 L14,8 L17,13 M5,6 H7",(_,_)=>{
            try{
                var picker=new Microsoft.Win32.SaveFileDialog{FileName=NeonWallpaperFile,DefaultExt=".jpg",Filter="JPEG (*.jpg)|*.jpg",OverwritePrompt=true,AddExtension=true};
                if(picker.ShowDialog(dialog)!=true)return;
                using var source=OpenApprovedWallpaper();
                using var output=new FileStream(picker.FileName,FileMode.Create,FileAccess.Write,FileShare.None);
                source.CopyTo(output);
                NeonDialog.Show(dialog,picker.FileName,dialog.Title);
            }catch(Exception ex){NeonDialog.Show(dialog,ex.Message,dialog.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        });
        if(HubBuildIdentity.IsTest){
            refreshVariantCards=AppendEvolutionThemes(themeCard,dialog,()=>path,neonInstall,neonSave,status);refreshVariantCards();
            AppendEvolutionWallpaperGallery(wallpaperCard,dialog);
        }else wallpaperCard.Children.Add(neonSave);
        PopulateExtrasCatalog(dialog,body,themeCard,wallpaperCard);
        GlassModal.ShowDialog(dialog);
    }

    private void EnableExtrasMotion(Button button, FrameworkElement icon)
    {
        var shift=new TranslateTransform();
        icon.RenderTransform=shift;
        button.MouseEnter+=(_,_)=>{
            if(GraphicsProfile==0||!GraphicsActive||Window.GetWindow(button) is not Window owner||GlassModal.IsBlurred(owner))return;
            var move=new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames{FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop};
            foreach(var key in new[]{(0,0d),(100,-3d),(240,0d)})
                move.KeyFrames.Add(new System.Windows.Media.Animation.EasingDoubleKeyFrame(key.Item2,System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(key.Item1))));
            System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(move,GraphicsProfile==2?60:30);
            shift.BeginAnimation(TranslateTransform.YProperty,move);
            ClickParticles.Hover(button);
        };
        button.MouseLeave+=(_,_)=>shift.BeginAnimation(TranslateTransform.YProperty,null);
    }

    private BitmapImage? ExtrasWallpaperPreview()
    {
        try{
            using var stream=OpenApprovedWallpaper();
            var bitmap=new BitmapImage();
            bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth=640;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
            return bitmap;
        }catch{return null;}
    }

    private void PopulateExtrasCatalog(Window dialog,StackPanel body,StackPanel themeCard,StackPanel wallpaperCard)
    {
        
        
        var searchLabel=ExtraText(T2("Search categories","Cerca categorie","Buscar categorías","Rechercher des catégories","Kategorien suchen"));
        body.Children.Add(searchLabel);
        var search=new TextBox{MinHeight=34,Margin=new Thickness(0,0,0,12),Padding=new Thickness(9,5,9,5),
            FontFamily=FontFamily,Background=(Brush)FindResource("PanelBrush"),Foreground=(Brush)FindResource("FgBrush"),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1)};
        System.Windows.Automation.AutomationProperties.SetName(search,searchLabel.Text);LiquidHover.SetEnabled(search,true);body.Children.Add(search);
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        body.Children.Add(grid);
        var preview=ExtrasWallpaperPreview();
        var available=T2("Available","Disponibile","Disponible","Disponible","Verfügbar");
        var soon=T2("Coming soon","In arrivo","Próximamente","Bientôt","Demnächst");
        var categories=new[]{
            (Title:T2("Themes & Skins","Temi e skin","Temas y skins","Thèmes et skins","Themes & Skins"),Description:T2("FL Studio · Neon Ghost","FL Studio · Neon Ghost","FL Studio · Neon Ghost","FL Studio · Neon Ghost","FL Studio · Neon Ghost"),Icon:"M2,6 L10,2 L18,6 L10,10 Z M2,10 L10,14 L18,10 M2,14 L10,18 L18,14",Ready:true),
            (Title:T2("Wallpaper Collection","Collezione wallpaper","Colección de fondos","Collection de fonds","Wallpaper-Sammlung"),Description:T2("Official 4K artwork","Sfondo ufficiale 4K","Fondo oficial 4K","Fond officiel 4K","Offizielles 4K-Motiv"),Icon:"M2,3 H18 V17 H2 Z M3,15 L8,9 L11,12 L14,7 L17,12 M5,6 H7",Ready:true),
            (Title:"Sample Packs",Description:T2("Original drums, loops and effects","Batterie, loop ed effetti originali","Baterías, loops y efectos originales","Batteries, boucles et effets originaux","Eigene Drums, Loops und Effekte"),Icon:"M1,10 H3 M5,6 V14 M8,2 V18 M11,5 V15 M14,3 V17 M17,7 V13 M19,10 H20",Ready:HasRemoteExtras("sample")),
            (Title:"FL Studio Templates",Description:T2("Production project templates","Progetti di produzione","Proyectos de producción","Projets de production","Produktionsvorlagen"),Icon:"M3,2 H13 L17,6 V18 H3 Z M13,2 V6 H17 M6,9 H14 M6,12 H14 M6,15 H11",Ready:HasRemoteExtras("template")),
            (Title:"Preset Expansion",Description:T2("Additional presets for our plugins","Preset aggiuntivi per i nostri plugin","Presets adicionales para nuestros plugins","Presets supplémentaires pour nos plugins","Weitere Presets für unsere Plugins"),Icon:"M4,2 V18 M10,2 V18 M16,2 V18 M1,6 H7 M7,13 H13 M13,8 H19",Ready:HubBuildIdentity.IsTest||HasRemoteExtras("preset")),
            (Title:"Official Remix Packs",Description:T2("Official DJ RUSSO remix stems and MIDI","Remix pack ufficiali DJ RUSSO, stems e MIDI","Packs oficiales DJ RUSSO, stems y MIDI","Packs remix officiels DJ RUSSO, stems et MIDI","Offizielle DJ RUSSO Remix-Packs, Stems und MIDI"),Icon:"M10,1 A9,9 0 1 1 9.99,1 Z M10,7 A3,3 0 1 1 9.99,7 Z M5,5 L7,7 M13,13 L15,15",Ready:true)
        };
        var detailTitle=ExtraText("",true);
        var detail=new StackPanel();var detailFrame=ExtraCard(detail);
        detail.Children.Add(detailTitle);
        var detailContent=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
        detail.Children.Add(detailContent);
        var themeFrame=ExtraCard(themeCard);var wallpaperFrame=ExtraCard(wallpaperCard);
        var remixFrame=BuildOfficialRemixCatalog(dialog,extrasTargetCategory==5?extrasTargetId:null);
        var sampleFrame=BuildRemoteExtras("sample",dialog,extrasTargetId);var templateFrame=BuildRemoteExtras("template",dialog,extrasTargetId);FrameworkElement presetFrame=BuildRemoteExtras("preset",dialog,extrasTargetId);
        if(preview!=null&&!HubBuildIdentity.IsTest)
        {
            foreach(var panel in new[]{themeCard,wallpaperCard}){
                panel.Children.Insert(1,new Border{CornerRadius=new CornerRadius(8),ClipToBounds=true,Margin=new Thickness(0,0,0,10),
                    Child=new Image{Source=preview,Height=155,Stretch=Stretch.Uniform}});
            }
        }
        if(HubBuildIdentity.IsTest){
            StackPanel SynthCard(bool skins){
                var content=new StackPanel();
                var art=SynthArt("synth-x.png");if(art!=null)content.Children.Add(new Image{Source=art,Height=110,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,0,8)});
                content.Children.Add(ExtraText(skins?T2("SYNTH X · Skins","SYNTH X · Skin","SYNTH X · Temas","SYNTH X · Thèmes","SYNTH X · Skins"):"SYNTH X · Evolution",true));
                content.Children.Add(ExtraText(skins?T2("Custom interface themes","Temi personalizzati dell'interfaccia","Temas de interfaz","Thèmes d'interface","Oberflächen-Themes"):T2("Official expansion library","Libreria espansioni ufficiali","Biblioteca de expansiones","Bibliothèque d'extensions","Offizielle Erweiterungen")));
                content.Children.Add(ExtraAction(T2("Explore","Esplora","Explorar","Explorer","Entdecken"),"M4,10 H16 M12,6 L16,10 L12,14",(_,_)=>{dialog.Close();Dispatcher.BeginInvoke(new Action(()=>ShowSynthXp(skins)));}));return content;
            }
            var xpPanel=new StackPanel();xpPanel.Children.Add(ExtraCard(SynthCard(false)));xpPanel.Children.Add(presetFrame);presetFrame=new Border{Child=xpPanel};themeCard.Children.Insert(0,ExtraCard(SynthCard(true)));
        }
        var buttons=new List<Button>();
        var statusText=ExtraText("");body.Children.Add(statusText);
        var upcoming=ExtraText(T2("This category is being prepared. No package is available yet.","Questa categoria è in preparazione. Nessun pacchetto è ancora disponibile.","Esta categoría está en preparación. Aún no hay paquetes.","Cette catégorie est en préparation. Aucun pack disponible.","Diese Kategorie ist in Vorbereitung. Noch kein Paket verfügbar."));
        // Like Guide and Settings: start collapsed on every visit.
        int selectedCategory=-1;
        detailFrame.Visibility=Visibility.Collapsed;
        void Select(int selected)
        {
            selectedCategory=selected;
            if(selected<0){
                detailContent.Content=null;
                detailTitle.Text="";
                detailFrame.Visibility=Visibility.Collapsed;
            }else{
                detailTitle.Text=categories[selected].Title+"  ·  "+(categories[selected].Ready?available:soon);
                detailContent.Content=selected==0?themeFrame:selected==1?wallpaperFrame:selected==5?remixFrame:!categories[selected].Ready?upcoming:selected==2?sampleFrame:selected==3?templateFrame:presetFrame;
                detailFrame.Visibility=Visibility.Visible;
            }
            for(int j=0;j<buttons.Count;j++){
                buttons[j].BorderBrush=(Brush)FindResource(j==selected?"SecondaryBrush":"CardStrokeBrush");
                buttons[j].BorderThickness=new Thickness(1);
            }
        }
        for(int i=0;i<categories.Length;i++){
            int index=i;var item=categories[i];
            var button=new Button{Style=(Style)FindResource("NeonStableActionButton"),MinHeight=128,
                Margin=new Thickness(0,0,8,8),Padding=new Thickness(10),HorizontalContentAlignment=HorizontalAlignment.Stretch,
                VerticalContentAlignment=VerticalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand,
                Background=(Brush)FindResource("CardFillBrush"),Foreground=(Brush)FindResource("FgBrush"),BorderBrush=(Brush)FindResource("CardStrokeBrush"),BorderThickness=new Thickness(1.5)};
            var panel=new StackPanel();
            var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(item.Icon),Stroke=(Brush)FindResource("SecondaryBrush"),StrokeThickness=1.6,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Stretch=Stretch.Uniform,Width=30,Height=30,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,8)};
            panel.Children.Add(icon);
            var title=ExtraText(item.Title,true);title.FontSize=16;panel.Children.Add(title);
            panel.Children.Add(ExtraText(item.Description));
            var state=ExtraText(item.Ready?available:soon);state.FontWeight=FontWeights.SemiBold;state.Foreground=(Brush)FindResource(item.Ready?"NeonGreenBrush":"InfoBrush");
            panel.Children.Add(state);
            button.Content=panel;button.Click+=(_,_)=>Select(selectedCategory==index?-1:index);
            LiquidHover.SetEnabled(button,true);EnableExtrasMotion(button,icon);
            buttons.Add(button);grid.Children.Add(button);
        }
        body.Children.Add(detailFrame);
        void Filter()
        {
            string query=search.Text.Trim();int count=0;
            for(int i=0;i<categories.Length;i++){
                var item=categories[i];
                bool match=query.Length==0||(item.Title+" "+item.Description).Contains(query,StringComparison.CurrentCultureIgnoreCase);
                buttons[i].Visibility=match?Visibility.Visible:Visibility.Collapsed;
                if(match)count++;
            }
            statusText.Text=count==0?T2("No matching categories","Nessuna categoria corrispondente","No hay categorías coincidentes","Aucune catégorie correspondante","Keine passende Kategorie"):"";
            if(selectedCategory>=0&&buttons[selectedCategory].Visibility!=Visibility.Visible)Select(-1);
            detailFrame.Visibility=selectedCategory<0?Visibility.Collapsed:Visibility.Visible;
        }
        search.TextChanged+=(_,_)=>Filter();
        body.SizeChanged+=(_,_)=>{int cols=body.ActualWidth>=810?3:body.ActualWidth>=520?2:1;if(grid.Columns!=cols)grid.Columns=cols;};
        Select(extrasTargetCategory);Filter();
        if(extrasTargetCategory>=0)detailFrame.Loaded+=(_,_)=>detailFrame.BringIntoView();
    }

    private static bool IsFlThemesFolder(string path)
    {
        var dir=new DirectoryInfo(path);
        return dir.Name.Equals("Themes",StringComparison.OrdinalIgnoreCase) && dir.Parent?.Name.Equals("Settings",StringComparison.OrdinalIgnoreCase)==true;
    }
    private void InstallNeonTheme(string path)
    {
        var pack=Path.Combine(path,"DJ RUSSO Themes");
        if(HubBuildIdentity.IsTest&&(!NoReparse(path)||!NoReparse(pack)))throw new IOException("Unsafe theme folder.");
        Directory.CreateDirectory(pack);
        var files=new[]{Path.Combine(pack,NeonThemeFile),Path.Combine(pack,NeonFlWallpaperFile),Path.Combine(pack,NeonThumbnailFile),Path.Combine(path,"DJ RUSSO Themes.ini")};
        var html=Path.Combine(pack,NeonFlHtmlFile);
        var ownedFiles=files.Concat(new[]{html,Path.Combine(pack,NeonWallpaperFile)}).ToArray();
        if(HubBuildIdentity.IsTest&&ownedFiles.Any(p=>!NoReparse(p)))throw new IOException("Unsafe theme file.");
        // Upgrade only our own known theme. Back up every file before changing it.
        if(File.Exists(files[0])&&File.Exists(files[3]))
        {
            string previous=File.ReadAllText(files[0]);
            if(previous.Contains("BackPicFilename="+NeonWallpaperFile,StringComparison.Ordinal)||
               previous.Contains("BackPicFilename="+NeonFlWallpaperFile,StringComparison.Ordinal))
            {
                string backup=Path.Combine(Path.GetDirectoryName(PrefPath)!,"ThemeBackups",DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
                Directory.CreateDirectory(backup);
                foreach(var file in ownedFiles)if(File.Exists(file))File.Copy(file,Path.Combine(backup,Path.GetFileName(file)),false);
                try{
                    using(var stream=new FileStream(files[1],FileMode.Create,FileAccess.Write,FileShare.None))
                        RenderNeonWallpaper(stream,3840,2160);
                    File.WriteAllText(html,BuildAdaptiveFlWallpaper(),Encoding.UTF8);
                    File.WriteAllText(files[0],BuildNeonTheme(),new UTF8Encoding(false));
                    return;
                }catch{
                    foreach(var file in new[]{files[0],files[1],html})try{
                        var saved=Path.Combine(backup,Path.GetFileName(file));
                        if(File.Exists(saved))File.Copy(saved,file,true);else File.Delete(file);
                    }catch{}
                    throw;
                }
            }
        }
        if(File.Exists(html)||Directory.Exists(html))throw new IOException(html);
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
            WriteNew(html,s=>{var bytes=Encoding.UTF8.GetBytes(BuildAdaptiveFlWallpaper());s.Write(bytes,0,bytes.Length);});
            WriteNew(files[2],s=>RenderNeonWallpaper(s,352,192));
            WriteNew(files[0],s=>{var bytes=new UTF8Encoding(false).GetBytes(BuildNeonTheme());s.Write(bytes,0,bytes.Length);});
            WriteNew(files[3],s=>{var bytes=Encoding.UTF8.GetBytes("[Ini]\r\nVersion=1\r\n");s.Write(bytes,0,bytes.Length);});
        }catch{
            foreach(var file in created)try{File.Delete(file);}catch{}
            throw;
        }
    }

    private static string BuildAdaptiveFlWallpaper()=>"<!doctype html><html><head>"+HubHtmlBrand.Favicon+"<meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><style>html,body{width:100%;height:100%;margin:0;overflow:hidden;background:#090c12}body{background-image:url('"+NeonFlWallpaperFile+"');background-position:center center;background-repeat:no-repeat;background-size:contain}</style></head><body></body></html>";
    private static string BuildNeonTheme()
    {
        static int Bgr(string hex)
        {
            var c=(Color)ColorConverter.ConvertFromString(hex);
            return unchecked((int)(0xFF000000u|((uint)c.B<<16)|((uint)c.G<<8)|c.R));
        }
        var values=new Dictionary<string,string>{
            ["Hue"]="0",["Saturation"]="-192",["Lightness"]="-235",["Contrast"]="-12",
            ["Text"]="255",["Lightmode"]="1",["OverrideClips"]="0",["BackMode"]="1",
            ["BackPicFilename"]=NeonFlWallpaperFile,["BackHTMLFileName"]=NeonFlHtmlFile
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
        dialog.Width=Math.Min(1020,GlassModal.AvailableWorkArea(this).Width);
        var hub=new StackPanel();
        hub.Children.Add(ExtraText("DJ RUSSO FX HUB",true));
        hub.Children.Add(ExtraText(T2("Installed HUB version: ","Versione HUB installata: ","Versión instalada: ","Version installée : ","Installierte Version: ")+
            (typeof(MainWindow).Assembly.GetName().Version?.ToString(3)??"0.8.49")));
        var hubActions=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        hub.Children.Add(hubActions);
        hubActions.Children.Add(ExtraAction(T2("Open official release archive","Apri archivio release ufficiali","Abrir versiones oficiales","Ouvrir les versions officielles","Offizielle Releases öffnen"),"M2,5 H8 L10,7 H18 L16,17 H2 Z M2,10 H19 L16,17",(_,_)=>{
            Process.Start(new ProcessStartInfo("https://github.com/djrusso1994/DJ-RUSSO-FX-HUB/releases"){UseShellExecute=true});
        }));
        hub.Children.Add(ExtraText(T2("Back up before running an older installer. Older releases may not recognize newly added plugins.",
            "Crea un backup prima di eseguire un installer precedente. Le release meno recenti potrebbero non riconoscere i nuovi plugin.",
            "Haz una copia antes de instalar una versión anterior. Puede no reconocer plugins nuevos.",
            "Sauvegardez avant d'installer une ancienne version. Elle peut ignorer les nouveaux plugins.",
            "Vor einer älteren Installation sichern. Ältere Versionen erkennen neue Plugins eventuell nicht.")));
        if(HubBuildIdentity.IsTest){hubActions.Children.Add(MakeReleaseNotesButton("hub",dialog));hubActions.Children.Add(ExtraAction(T2("All release notes","Tutti i changelog","Todas las notas","Toutes les notes","Alle Versionshinweise"),NotesGlyph,(_,_)=>ShowReleaseNotes(null,dialog)));}
        body.Children.Add(ExtraCard(hub));
        var packages=new StackPanel();
        packages.Children.Add(ExtraText(HubBuildIdentity.IsTest?T2("Product versions","Versioni dei prodotti","Versiones de productos","Versions des produits","Produktversionen"):T2("Bundled plugin versions","Versioni dei plugin inclusi","Versiones incluidas","Versions incluses","Enthaltene Plugin-Versionen"),true));
        packages.Children.Add(ExtraText(T2("Only verified current packages are available for installation. Historical VST replacement is not enabled yet.",
            "Solo i pacchetti correnti verificati sono installabili. La sostituzione con VST precedenti non è ancora abilitata.",
            "Solo se pueden instalar paquetes actuales verificados. La sustitución por versiones anteriores aún no está habilitada.",
            "Seuls les paquets actuels vérifiés sont installables. Le remplacement par d'anciennes versions n'est pas encore activé.",
            "Nur geprüfte aktuelle Pakete sind installierbar. Der Austausch gegen ältere VST ist noch nicht aktiviert.")));
        var versionGrid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        packages.Children.Add(versionGrid);
        versionGrid.SizeChanged+=(_,e)=>{int cols=e.NewSize.Width>=650?2:1;if(versionGrid.Columns!=cols)versionGrid.Columns=cols;};
        StackPanel VersionRow(string name,string version,string status){
            var row=new DockPanel{Margin=new Thickness(0,0,0,3)};
            var glyph=NeonDialog.CreateProductIcon(name,(Brush)FindResource("BgBrush"),(Brush)FindResource("SecondaryBrush"));DockPanel.SetDock(glyph,Dock.Left);row.Children.Add(glyph);
            var label=new StackPanel();var heading=ExtraText(name+"  •  "+version,true);heading.FontSize=14;heading.Margin=new Thickness(0,0,0,3);label.Children.Add(heading);
            if(status.Length>0){var text=ExtraText(status);text.Margin=new Thickness(0,0,0,3);label.Children.Add(text);}row.Children.Add(label);
            var wrapper=new StackPanel();wrapper.Children.Add(row);
            var card=ExtraCard(wrapper);card.Padding=new Thickness(9);card.Margin=new Thickness(3,3,3,3);versionGrid.Children.Add(card);return wrapper;
        }
        void AddProductActions(StackPanel row,string productId,string notesId){
            var actions=new System.Windows.Controls.Primitives.UniformGrid{Columns=ReleaseNotesFor(notesId).Any()?2:1};
            if(ReleaseNotesFor(notesId).Any()){var notes=MakeReleaseNotesButton(notesId,dialog);notes.MinHeight=30;notes.Margin=new Thickness(0,3,3,0);actions.Children.Add(notes);}
            var open=ExtraAction(T2("Open product","Apri prodotto","Abrir producto","Ouvrir le produit","Produkt öffnen"),"M5,3 L13,10 L5,17",(_,_)=>{dialog.Close();NavigateToCatalogProduct(productId);});
            open.MinHeight=30;open.Margin=new Thickness(3,3,0,0);actions.Children.Add(open);row.Children.Add(actions);
        }
        if(HubBuildIdentity.IsTest){
            var listed=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var r in AllModularReleases(evolutionFeed)){
                var p=plugins.FirstOrDefault(x=>x.id==r.productId||r.effectIds?.Contains(x.id)==true);
                if(p==null)continue;
                listed.Add(r.productId);foreach(var effect in r.effectIds??Array.Empty<string>())listed.Add(effect);
                var installed=KnownInstalledVersion(r.productId);
                var state=T2("Installed: ","Installato: ","Instalado: ","Installé : ","Installiert: ")+(installed==null?"—":"v"+installed)+"  •  "+T2("Available: ","Disponibile: ","Disponible: ","Disponible : ","Verfügbar: ")+"v"+r.version;
                var card=VersionRow(r.productId=="fx-shell"?"FX SHELL":p.name,"v"+r.version,state+(HasEvolutionUpdate(r.productId)?"\n"+EvolutionUpdateLabel:""));
                AddProductActions(card,p.id,r.productId);
            }
            foreach(var p in ActiveCatalog().Where(p=>!listed.Contains(p.id))){
                var local=KnownInstalledVersion(p.id);
                var state=T2("Installed: ","Installato: ","Instalado: ","Installé : ","Installiert: ")+(local==null?"—":"v"+local)+" · "+(p.id==VocalPreview.ProductId?VocalPreviewBadgeTip:T2("Check product availability","Verifica disponibilità del prodotto","Consultar disponibilidad","Vérifier disponibilité","Verfügbarkeit prüfen"));
                var card=VersionRow(p.name,CatalogVersion(p),state);
                AddProductActions(card,p.id,p.id);
            }
        }else{
            VersionRow("FX SHELL",VersionDisplay("fx-shell"),"");
            foreach(var p in ActiveCatalog().Where(p=>!IsShellProduct(p.id)))VersionRow(p.name,CatalogVersion(p),p.kind=="standalone"?(StandaloneDetected(p)?T2("Detected","Rilevato","Detectado","Détecté","Erkannt"):T2("Not detected","Non rilevato","No detectado","Non détecté","Nicht erkannt")):"");
        }
        packages.Children.Add(ExtraAction(T2("Create HUB backup","Crea backup HUB","Crear copia HUB","Créer une sauvegarde HUB","HUB sichern"),"M10,2 V13 M5,8 L10,13 L15,8 M3,13 V18 H17 V13",(_,_)=>{dialog.Close();Dispatcher.BeginInvoke(new Action(()=>Backup_Click(this,new RoutedEventArgs())));}));
        packages.Children.Add(ExtraAction(T2("Open backups","Apri backup","Abrir copias","Ouvrir les sauvegardes","Backups öffnen"),"M2,5 H8 L10,7 H18 V17 H2 Z",(_,_)=>OpenBackupFolder_Click(this,new RoutedEventArgs())));
        body.Children.Add(ExtraCard(packages));
        GlassModal.ShowDialog(dialog);
    }
}
