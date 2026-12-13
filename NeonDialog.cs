using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace DJRussoFXHub;

// Appearance-only replacement for MessageBox.Show. The original message, icon,
// button set and synchronous MessageBoxResult are preserved at every call site.
internal static class NeonDialog
{
    public static MessageBoxResult Show(string message, string caption = "",
        MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None)
        => Show(Application.Current?.MainWindow, message, caption, buttons, image);

    public static MessageBoxResult Show(Window? owner, string message, string caption = "",
        MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None, string? operation = null, string[]? successfulStatuses = null, string[]? productNames = null, string[]? neutralStatuses = null, string[]? warningStatuses = null, string? productVersion = null, Func<bool>? readyCheck = null)
    {
        owner=GlassModal.CurrentOwner(owner);
        Brush Resource(string name, Brush fallback)
            => owner?.TryFindResource(name) as Brush ?? fallback;

        var bg = Resource("BgBrush", new SolidColorBrush(Color.FromRgb(9, 12, 25)));
        var surface = Resource("PanelBrush", new SolidColorBrush(Color.FromRgb(21, 26, 48)));
        if(surface is SolidColorBrush sb){var c=sb.Color;c.A=255;surface=new SolidColorBrush(c);}
        var panel = Resource("SidebarBrush", new SolidColorBrush(Color.FromRgb(16, 17, 39)));
        if(owner!=null){surface=GlassModal.ReadableSurface(owner,true);panel=GlassModal.ReadableSurface(owner,true);}
        var fg = Resource("FgBrush", Brushes.White);
        var accent = Resource("AccentBrush", new SolidColorBrush(Color.FromRgb(163, 106, 255)));
        var cyan = Resource("SecondaryBrush", new SolidColorBrush(Color.FromRgb(125, 239, 255)));

        int lang=(Application.Current?.MainWindow as MainWindow)?.DialogLanguageIndex??0;
        bool removal=operation=="remove";
        bool confirmation=operation!=null && buttons==MessageBoxButton.YesNo;
        bool summary=operation!=null && buttons==MessageBoxButton.OK;
        string action=removal?new[]{"Remove","Rimuovi","Eliminar","Supprimer","Entfernen"}[lang]:
            new[]{"Install","Installa","Instalar","Installer","Installieren"}[lang];
        string product=operation!=null && caption!="DJ RUSSO FX HUB"?caption:"";
        if(operation!=null){
            caption=confirmation?action+(product.Length>0?" "+product:" — "+new[]{"all packages","tutti i pacchetti","todos los paquetes","tous les paquets","alle Pakete"}[lang]):
                (removal?new[]{"Removal report","Esito rimozione","Resultado de eliminación","Résultat de suppression","Entfernungsergebnis"}[lang]:
                new[]{"Installation report","Esito installazione","Resultado de instalación","Résultat d’installation","Installationsergebnis"}[lang])+(product.Length>0?" • "+product:"");
        }
        var result = buttons switch
        {
            MessageBoxButton.YesNo => MessageBoxResult.No,
            MessageBoxButton.YesNoCancel => MessageBoxResult.Cancel,
            MessageBoxButton.OKCancel => MessageBoxResult.Cancel,
            _ => MessageBoxResult.OK
        };

        var dialog = new Window
        {
            Title = string.IsNullOrWhiteSpace(caption) ? "DJ RUSSO FX HUB" : caption,
            Width = confirmation && caption.Contains(" — ",StringComparison.Ordinal) ? 760 : summary ? 740 : 630,
            MinWidth = 400,
            MaxWidth = 790,
            SizeToContent = SizeToContent.Height,
            MaxHeight = double.PositiveInfinity,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            Background = Brushes.Transparent,
            Foreground = fg,
            FontFamily = (System.Windows.Application.Current?.TryFindResource("HubUiFont") as FontFamily ?? new FontFamily("Segoe UI")),
            UseLayoutRounding = true,
            SnapsToDevicePixels = true
        };
        if (owner != null && owner != dialog && owner.IsLoaded) dialog.Owner = owner;

        // All visible content belongs to the dark/neon surface; no native white dialog chrome.
        var outer = new Border
        {
            BorderBrush = accent,
            BorderThickness = new Thickness(1.6),
            Background = owner!=null?GlassModal.ReadableSurface(owner):bg,
            CornerRadius = new CornerRadius(12),
            SnapsToDevicePixels = true
        };
        var root = new DockPanel();
        // Clip header and body together to rounded geometry: no square corner seams.
        root.SizeChanged += (_, _) =>
        {
            var width = Math.Max(0, root.ActualWidth);
            var height = Math.Max(0, root.ActualHeight);
            root.Clip = new RectangleGeometry(new Rect(0, 0, width, height), 10.5, 10.5);
        };
        var header = new Grid { Background = panel, Height = 56 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock
        {
            Text = dialog.Title,
            FontSize = operation!=null?20:16,
            FontWeight = FontWeights.SemiBold,
            Foreground = cyan,
            Margin = new Thickness(21, 0, 10, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(title);
        var close = MakeButton("✕", surface, fg, accent);
        close.Width = 40; close.Height = 34; close.Margin = new Thickness(0, 0, 10, 0);
        close.ToolTip = new[]{"Close","Chiudi","Cerrar","Fermer","Schließen"}[lang];
        GlassModal.StyleClose(close,owner??dialog);
        close.Click += (_, _) => dialog.Close();
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject origin)
            {
                var node = origin;
                while (node != null && node != header)
                {
                    if (node is ButtonBase) return;
                    node = VisualTreeHelper.GetParent(node);
                }
            }
            try { dialog.DragMove(); } catch (InvalidOperationException) { }
        };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        var row = new Grid
        {
            Margin = new Thickness(24, 24, 14, 20)
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        string glyphPath = image switch
        {
            MessageBoxImage.Warning => "M10,1 L19,18 H1 Z M10,7 V12 M10,15 V16",
            MessageBoxImage.Error => "M10,1 A9,9 0 1 1 9.99,1 Z M6,6 L14,14 M14,6 L6,14",
            MessageBoxImage.Question => "M10,1 A9,9 0 1 1 9.99,1 Z M7,7 C7,3 14,3 14,8 C14,11 10,10 10,13 M10,16 V17",
            _ => "M10,1 A9,9 0 1 1 9.99,1 Z M10,8 V15 M10,5 V6"
        };
        Brush glyphColor = image switch
        {
            MessageBoxImage.Warning => new SolidColorBrush(Color.FromRgb(255, 205, 91)),
            MessageBoxImage.Error => new SolidColorBrush(Color.FromRgb(255, 119, 149)),
            _ => cyan
        };
        var symbolFrame = new Border
        {
            Width = 55, Height = 55, Background = panel,
            BorderBrush = glyphColor, BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(13),
            Margin = new Thickness(0, 0, 20, 0),
            VerticalAlignment = VerticalAlignment.Top
        };
        symbolFrame.Child = new Path
        {
            Data = Geometry.Parse(glyphPath),
            Stroke = glyphColor,
            StrokeThickness = 1.7,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Fill = Brushes.Transparent,
            Stretch = Stretch.Uniform,
            Width = 27, Height = 27,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        if(confirmation && product.Length>0){
            var productIcon=CreateProductIcon(product,panel,cyan);
            if(productIcon.Child is Path path){
                productIcon.Child=null;
                path.Width=30;path.Height=30;path.StrokeThickness=1.7;
                symbolFrame.Child=path;
            }
        }
        row.Children.Add(symbolFrame);
        var messageScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        // Reuse the exact main-window scrollbar template and current theme brushes.
        if (owner?.TryFindResource(typeof(ScrollBar)) is Style scrollStyle)
        {
            messageScroll.Resources[typeof(ScrollBar)] = scrollStyle;
            messageScroll.Resources["ScrollRailBrush"] = Resource("ScrollRailBrush", panel);
            messageScroll.Resources["ScrollThumbBrush"] = Resource("ScrollThumbBrush", accent);
        }
        messageScroll.Content = new TextBlock
        {
            Text = message ?? "",
            Foreground = fg,
            FontSize = 14,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 24,
            Margin = new Thickness(0, 0, 16, 0)
        };
        if(confirmation && caption.Contains(" — ",StringComparison.Ordinal)){
            var content=new StackPanel{Margin=new Thickness(0,0,16,0)};
            var heading=new TextBlock{Text=new[]{"Included packages","Pacchetti interessati","Paquetes incluidos","Paquets concernés","Betroffene Pakete"}[lang],Foreground=cyan,FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)};
            content.Children.Add(heading);
            var products=new UniformGrid{Columns=2,Margin=new Thickness(0,0,0,10)};
            foreach(var name in productNames??new[]{"FX SHELL","REVERB X","DELAY X","COMPRESSOR X","EQ X","DRIVE X","STEREO X","AUTO MASTER X","TRANSIENT X","PITCH X","METER X"}){
                var productRow=new StackPanel{Orientation=Orientation.Horizontal};
                productRow.Children.Add(CreateProductIcon(name,bg,cyan));
                productRow.Children.Add(new TextBlock{Text=name,Foreground=fg,FontSize=14,TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center});
                products.Children.Add(new Border{Child=productRow,Background=surface,CornerRadius=new CornerRadius(8),Padding=new Thickness(8,5,8,5),Margin=new Thickness(0,0,6,6)});
            }
            content.Children.Add(products);
            var details=productNames!=null?message:removal?new[]{"Only HUB-managed packages will be removed. External VST3 files are protected. Close FL Studio and METER X.","Saranno rimossi solo i pacchetti gestiti dal HUB. I VST3 esterni sono protetti. Chiudi FL Studio e METER X.","Solo se eliminarán los paquetes gestionados por el HUB. Los VST3 externos están protegidos. Cierra FL Studio y METER X.","Seuls les paquets gérés par le HUB seront supprimés. Les VST3 externes sont protégés. Fermez FL Studio et METER X.","Nur vom HUB verwaltete Pakete werden entfernt. Externe VST3-Dateien sind geschützt. FL Studio und METER X schließen."}[lang]:
                new[]{"VST3 installation requires administrator approval. Close FL Studio before continuing.","L'installazione dei VST3 richiede l'autorizzazione dell'amministratore. Chiudi FL Studio prima di continuare.","La instalación de VST3 requiere permisos de administrador. Cierra FL Studio antes de continuar.","L'installation des VST3 nécessite les droits administrateur. Fermez FL Studio avant de continuer.","Die VST3-Installation benötigt Administratorrechte. FL Studio vor dem Fortfahren schließen."}[lang];
            content.Children.Add(new Border{Background=surface,CornerRadius=new CornerRadius(8),Padding=new Thickness(12),Child=new TextBlock{Text=details,Foreground=fg,FontSize=14,TextWrapping=TextWrapping.Wrap,LineHeight=21}});
            messageScroll.Content=content;
        }
        else if(confirmation && product.Length>0){
            var content=new StackPanel{Margin=new Thickness(0,0,16,0)};
            string version=productVersion??(product switch {"FX SHELL"=>"3.0.3","REVERB X"=>"1.3","DELAY X"=>"1.3","COMPRESSOR X"=>"2.2","EQ X"=>"1.1.1","DRIVE X"=>"1.3.3","STEREO X"=>"1.2.0","AUTO MASTER X"=>"1.4.0","TRANSIENT X"=>"1.2.2","PITCH X"=>"1.4.7","METER X"=>"1.2.6",_=>""});
            content.Children.Add(new TextBlock{Text=product+(version.Length>0?"  •  v"+version:""),FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=cyan,Margin=new Thickness(0,0,0,10)});
            content.Children.Add(new Border{Background=surface,CornerRadius=new CornerRadius(8),Padding=new Thickness(12),Child=new TextBlock{Text=message,Foreground=fg,FontSize=14,TextWrapping=TextWrapping.Wrap,LineHeight=22}});
            messageScroll.Content=content;
        }
        else if(operation!=null){
            var content=new StackPanel{Margin=new Thickness(0,0,16,0)};
            foreach(var line in (message??"").Split('\n')){
                int separator=line.IndexOf(": ",StringComparison.Ordinal);
                var text=new TextBlock{Text=line,Foreground=fg,FontSize=14,TextWrapping=TextWrapping.Wrap,LineHeight=22};
                var item=new Border{Background=surface,CornerRadius=new CornerRadius(8),Padding=new Thickness(12),
                    Margin=new Thickness(0,0,0,7)};
                if(summary && separator>0){
                    var status=line.Substring(separator+2);
                    bool success=successfulStatuses!=null&&Array.Exists(successfulStatuses,x=>x==status);
                    var grid=new Grid();
                    grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                    grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                    text.Text=line.Substring(0,separator);text.FontWeight=FontWeights.SemiBold;
                    var namePanel=new Grid();
                    namePanel.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
                    namePanel.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                    namePanel.Children.Add(CreateProductIcon(text.Text,bg,cyan));
                    text.VerticalAlignment=VerticalAlignment.Center;
                    Grid.SetColumn(text,1);namePanel.Children.Add(text);
                    grid.Children.Add(namePanel);
                    bool neutral=neutralStatuses!=null&&Array.Exists(neutralStatuses,x=>x==status);bool warning=warningStatuses!=null&&Array.Exists(warningStatuses,x=>x==status);
                    var statusText=new TextBlock{Text=(success?"✓  ":warning?"!  ":neutral?"—  ":"✕  ")+status,TextWrapping=TextWrapping.Wrap,
                        TextAlignment=TextAlignment.Right,Foreground=success?new SolidColorBrush(Color.FromRgb(91,225,147)):warning?glyphColor:neutral?fg:new SolidColorBrush(Color.FromRgb(255,119,149)),FontSize=14,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};
                    Grid.SetColumn(statusText,1);grid.Children.Add(statusText);item.Child=grid;
                }else item.Child=text;
                content.Children.Add(item);
            }
            messageScroll.Content=content;
        }
        Grid.SetColumn(messageScroll, 1);
        row.Children.Add(messageScroll);
        DockPanel.SetDock(row, Dock.Top);
        root.Children.Add(row);

        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(20, 0, 22, 22)
        };

        void Add(string text, MessageBoxResult value, bool primary = false, bool cancel = false)
        {
            var primaryFg = fg;
            if (accent is SolidColorBrush solidAccent)
            {
                var ac = solidAccent.Color;
                // Dark type on bright lavender, light type on dark accent.
                var luminance = (0.2126 * ac.R + 0.7152 * ac.G + 0.0722 * ac.B);
                primaryFg = luminance >= 128
                    ? new SolidColorBrush(Color.FromRgb(17, 20, 39))
                    : Brushes.White;
            }
            var button = MakeButton(text, primary ? accent : panel, primary ? primaryFg : fg, primary ? cyan : accent);
            button.MinWidth = 108; button.Height = 41;
            button.Margin = new Thickness(8, 0, 0, 0);
            button.IsDefault = primary;
            button.IsCancel = cancel;
            button.Click += (_, _) => { result = value; dialog.Close(); };
            footer.Children.Add(button);
        }
        var italian = false;
        italian = lang==1;
        switch (buttons)
        {
            case MessageBoxButton.YesNo:
                Add(confirmation?new[]{"Cancel","Annulla","Cancelar","Annuler","Abbrechen"}[lang]:"No", MessageBoxResult.No, cancel: true);
                Add(confirmation?action:italian ? "Sì" : "Yes", MessageBoxResult.Yes, primary: true);
                break;
            case MessageBoxButton.YesNoCancel:
                Add(italian ? "Annulla" : "Cancel", MessageBoxResult.Cancel, cancel: true);
                Add("No", MessageBoxResult.No);
                Add(italian ? "Sì" : "Yes", MessageBoxResult.Yes, primary: true);
                break;
            case MessageBoxButton.OKCancel:
                Add(new[]{"Cancel","Annulla","Cancelar","Annuler","Abbrechen"}[lang], MessageBoxResult.Cancel, cancel: true);
                if(readyCheck==null)Add("OK", MessageBoxResult.OK, primary: true);
                else Add(new[]{"Check again","Verifica nuovamente","Comprobar de nuevo","Vérifier à nouveau","Erneut prüfen"}[lang], MessageBoxResult.OK, primary: true);
                break;
            default:
                Add(summary?new[]{"Close","Chiudi","Cerrar","Fermer","Schließen"}[lang]:"OK", MessageBoxResult.OK, primary: true, cancel: true);
                break;
        }
        // Dock the footer before the fill row so WPF measures the real available body height.
        root.Children.Remove(row);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(row);
        outer.Child = root;
        if(System.Windows.Application.Current?.MainWindow is MainWindow sharedHub)dialog.Resources.MergedDictionaries.Add(sharedHub.Resources);
        dialog.Content = new System.Windows.Documents.AdornerDecorator{Child=outer};
        System.Windows.Threading.DispatcherTimer? watch=null;
        if(readyCheck!=null){
            bool checking=false,closed=false;
            watch=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
            watch.Tick+=async (_,_)=>{
                if(checking||closed)return;checking=true;
                try{if(await System.Threading.Tasks.Task.Run(readyCheck)&&!closed){result=MessageBoxResult.OK;dialog.Close();}}catch{}finally{checking=false;}
            };
            dialog.Closed+=(_,_)=>{closed=true;watch.Stop();};
            dialog.Loaded+=(_,_)=>watch.Start();
        }
        try{GlassModal.ShowDialog(dialog);}finally{watch?.Stop();}
        return result;
    }

    private static readonly System.Collections.Generic.Dictionary<string,Geometry> productGlyphs=new();
    private static Geometry ProductGeometry(string data){
        if(!productGlyphs.TryGetValue(data,out var geometry)){
            geometry=Geometry.Parse(data);geometry.Freeze();productGlyphs[data]=geometry;
        }
        return geometry;
    }
    internal static Border CreateProductIcon(string name, Brush bg, Brush secondary)
    {
        var iconFrame=new Border{Width=30,Height=30,CornerRadius=new CornerRadius(7),Background=bg,Margin=new Thickness(0,0,10,0)};
        // Use one product glyph in both component and integrity rows, independent of the localized package prefix.
        bool Product(string id)=>name.Contains(id,StringComparison.OrdinalIgnoreCase);
        string geometry=Product("@info")?"M10,1 A9,9 0 1 1 9.99,1 Z M10,8 V15 M10,5 V6":
            Product("@package")?"M2,6 L10,2 L18,6 V15 L10,19 L2,15 Z M2,6 L10,10 L18,6 M10,10 V19":
            Product("@update")?"M17,8 A7,7 0 0 0 4,6 M17,3 V8 H12 M3,12 A7,7 0 0 0 16,14 M3,17 V12 H8":
            Product("@download")?"M10,2 V13 M6,9 L10,13 L14,9 M2,14 V18 H18 V14":
            Product("@security")?"M10,2 L17,5 V11 Q17,16 10,19 Q3,16 3,11 V5 Z M6,10 L9,13 L14,8":
            Product("@cpu")?"M5,5 H15 V15 H5 Z M8,8 H12 V12 H8 Z M2,7 H5 M2,13 H5 M15,7 H18 M15,13 H18 M7,2 V5 M13,2 V5 M7,15 V18 M13,15 V18":
            Product("@models")?"M10,2 L3,6 L10,10 L17,6 Z M3,10 L10,14 L17,10 M3,14 L10,18 L17,14":
            Product("@midi")?"M2,4 H18 V16 H2 Z M6,4 V16 M10,4 V16 M14,4 V16 M4,4 V10 H8 V4 M12,4 V10 H16 V4":
            Product("@export")?"M3,2 H12 L17,7 V18 H3 Z M12,2 V7 H17 M6,13 H14 M10,9 V15":
            Product("@path")?"M2,5 H8 L10,7 H18 V17 H2 Z":
            Product("@monitor")?"M2,3 H18 V14 H2 Z M10,14 V18 M6,18 H14":
            Product("@diagnostic")?"M1,10 H5 L8,3 L12,17 L15,10 H19":
            Product("@settings")?"M10,2 V5 M10,15 V18 M2,10 H5 M15,10 H18 M4,4 L6,6 M14,14 L16,16 M4,16 L6,14 M14,6 L16,4 M10,5 A5,5 0 1 1 9.99,5 Z":
            Product("@tools")?"M3,17 L12,8 M11,3 Q15,1 18,4 L14,8 L12,8 M3,17 L5,19":
            Product("@heart")?"M10,18 C5,14 1,11 1,6 C1,1 7,1 10,5 C13,1 19,1 19,6 C19,11 15,14 10,18 Z M2,9 H6 L8,6 L11,12 L13,9 H18":
            Product("@support")?"M3,10 A7,7 0 0 1 17,10 M3,10 V15 H6 V10 Z M17,10 V15 H14 V10 Z M17,15 Q17,18 10,18":
            Product("@credits")?"M10,2 A4,4 0 1 1 9.99,2 Z M3,18 Q3,10 10,10 Q17,10 17,18 Z":
            Product("SIDECHAIN X")?"M2,10 H5 L7,16 L10,4 L13,10 H18":
            Product("REVERSE FX")?"M15,4 L5,10 L15,16 Z M3,4 V16":
            Product("STUTTER FX")?"M3,4 V16 M7,7 V13 M11,4 V16 M15,7 V13 M18,4 V16":
            Product("FX SHELL")?"M2,6 L10,2 L18,6 L10,10 Z M2,10 L10,14 L18,10 M2,14 L10,18 L18,14":
            Product("REVERB X")?"M2,10 Q6,0 10,10 T18,10":
            Product("DELAY X")?"M2,4 V16 M7,7 V13 M12,8 V12 M17,9 V11":
            Product("COMPRESSOR X")?"M2,18 L10,10 Q12,8 14,7 L19,5 M10,3 V18":
            Product("EQ X")?"M4,2 V6 M4,10 V18 M2,6 H6 V10 H2 Z M10,2 V12 M10,16 V18 M8,12 H12 V16 H8 Z M16,2 V4 M16,8 V18 M14,4 H18 V8 H14 Z":
            Product("PITCH X")?"M2,13 H7 V16 H2 Z M8,8 H13 V11 H8 Z M14,3 H19 V6 H14 Z M7,14 L8,9 M13,9 L14,4":
            Product("SYNTH X")?"M2,4 H18 V16 H2 Z M6,4 V16 M10,4 V16 M14,4 V16 M4,4 V10 H8 V4 M12,4 V10 H16 V4":
            Product("TRANSIENT X")?"M2,16 L5,16 L7,2 L9,9 L12,13 L15,15 L18,16":
            Product("AUTO MASTER X")?"M2,10 L5,10 L7,5 L10,15 L13,7 L15,10 L18,10":
             Product("STEREO X")?"M10,3 L10,17 M8,5 L2,10 L8,15 M12,5 L18,10 L12,15":
            Product("DRIVE X")?"M2,16 L6,16 Q9,16 10,10 Q11,4 14,4 H18":
            Product("VOCAL REMOVER X")?"M2,10 H5 M7,5 V15 M10,2 V18 M13,6 V14 M15,10 H18 M15,4 L18,7 M15,16 L18,13":
            Product("METER X")?"M3,18 V10 M8,18 V4 M13,18 V8 M18,18 V2":
            Product("FL Studio")?"M2,5 H7 L9,7 H18 V17 H2 Z M2,7 H9 M9,12 L11,14 L15,10":
            Product("VST3")?"M2,4 H7 L9,7 H18 V17 H2 Z M2,7 H9":
            "M10,2 L17,5 V11 Q17,16 10,19 Q3,16 3,11 V5 Z";
        iconFrame.Child=new Path{Data=ProductGeometry(geometry),Stroke=secondary,StrokeThickness=1.5,
            StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            Width=17,Height=17,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        return iconFrame;
    }

    // Dedicated diagnostics presentation; ordinary dialogs are unchanged.
    public static void ShowDiagnostics(Window owner,string caption,
        Func<System.Threading.Tasks.Task<(string report,string caption,string[] good,string[] neutral,string[] warning,string[] bad)>> loadReport)
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();
        Brush R(string key, Brush fallback) => owner.TryFindResource(key) as Brush ?? fallback;
        var bg=R("BgBrush", Brushes.Black);
        var panel=R("PanelBrush", bg);
        if(panel is SolidColorBrush sb){var c=sb.Color;c.A=255;panel=new SolidColorBrush(c);}
        var fg=R("FgBrush", Brushes.White);
        var accent=R("AccentBrush", Brushes.MediumPurple);
        var secondary=R("SecondaryBrush", fg);
        bool light=bg is SolidColorBrush b && (b.Color.R*0.2126+b.Color.G*0.7152+b.Color.B*0.0722)>150;
        if(caption.StartsWith("DJ RUSSO • ",StringComparison.Ordinal))caption=caption.Substring("DJ RUSSO • ".Length);
        var cardSurface=panel;
        if(!light && panel is SolidColorBrush p && bg is SolidColorBrush baseBrush){
            byte Blend(byte x,byte y)=>(byte)(x*0.82+y*0.18);
            cardSurface=new SolidColorBrush(Color.FromRgb(Blend(p.Color.R,baseBrush.Color.R),Blend(p.Color.G,baseBrush.Color.G),Blend(p.Color.B,baseBrush.Color.B)));
        }
        cardSurface=GlassModal.ReadableSurface(owner,true);
        var dialog=new Window {
            Owner=owner, Title=caption, Width=780, MinWidth=520, MinHeight=350, MaxWidth=Math.Max(520,owner.ActualWidth-24),
            MaxHeight=double.PositiveInfinity,
            SizeToContent=SizeToContent.Height, WindowStartupLocation=WindowStartupLocation.CenterOwner,
            WindowStyle=WindowStyle.None, AllowsTransparency=true, Background=Brushes.Transparent,
            ResizeMode=ResizeMode.NoResize, ShowInTaskbar=false, Foreground=fg,
            FontFamily=(System.Windows.Application.Current?.TryFindResource("HubUiFont") as FontFamily ?? new FontFamily("Segoe UI")), UseLayoutRounding=true, SnapsToDevicePixels=true
        };
        System.Windows.Shell.WindowChrome.SetWindowChrome(dialog,new System.Windows.Shell.WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(7),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
        var root=new DockPanel();
        var title=new TextBlock {Text=caption,FontSize=20,FontWeight=FontWeights.SemiBold,
            Foreground=secondary,Margin=new Thickness(12,0,0,0),TextWrapping=TextWrapping.Wrap};
        var header=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(22,16,22,14)};
        header.Children.Add(new Path{Data=Geometry.Parse("M1,10 H5 L8,3 L12,17 L15,10 H20"),Stroke=secondary,
            StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,
            StrokeEndLineCap=PenLineCap.Round,Width=25,Height=25,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center});
        header.Children.Add(title);
        int language=(Application.Current?.MainWindow as MainWindow)?.DialogLanguageIndex??0;
        var chrome=new DockPanel{LastChildFill=true,Margin=new Thickness(0,0,0,3)};
        var x=MakeButton("",panel,fg,accent);x.Margin=new Thickness(0,10,14,0);x.VerticalAlignment=VerticalAlignment.Top;
        x.ToolTip=new[]{"Close","Chiudi","Cerrar","Fermer","Schließen"}[language];GlassModal.StyleClose(x,owner);x.Click+=(_,_)=>dialog.Close();DockPanel.SetDock(x,Dock.Right);chrome.Children.Add(x);
        header.Background=Brushes.Transparent; // Diagnostics is centered and non-draggable.
        chrome.Children.Add(header);DockPanel.SetDock(chrome,Dock.Top);root.Children.Add(chrome);
        dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){dialog.Close();e.Handled=true;}};
        var close=MakeButton(new[]{"Close","Chiudi","Cerrar","Fermer","Schließen"}[language],panel,fg,accent);
        close.Width=110;close.Height=40;close.IsDefault=true;close.IsCancel=true;
        close.HorizontalAlignment=HorizontalAlignment.Right;close.Margin=new Thickness(18,10,22,18);
        close.Click+=(_,_)=>dialog.Close();
        DockPanel.SetDock(close,Dock.Bottom);root.Children.Add(close);
        var stack=new StackPanel{Margin=new Thickness(0,0,12,0)};
        var scroll=new ScrollViewer{Content=stack,Margin=new Thickness(20,0,10,0),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            };
        if(owner.TryFindResource(typeof(ScrollBar)) is Style style){
            scroll.Resources[typeof(ScrollBar)]=style;
            scroll.Resources["ScrollRailBrush"]=R("ScrollRailBrush",panel);
            scroll.Resources["ScrollThumbBrush"]=R("ScrollThumbBrush",accent);
        }
        TextBlock Label(string value,Brush brush,double size=14)=>new TextBlock{
            Text=value,Foreground=brush,FontSize=size,TextWrapping=TextWrapping.Wrap,
            VerticalAlignment=VerticalAlignment.Center};
        void Populate(string report,string[] good,string[] neutral,string[] warning,string[] bad){
        stack.Children.Clear();
        var blocks=report.Split(new[]{"\n\n"},StringSplitOptions.RemoveEmptyEntries);
        var subtle=new SolidColorBrush(light?Color.FromRgb(210,214,225):Color.FromRgb(54,52,72));
        var success=new SolidColorBrush(light?Color.FromRgb(0,110,62):Color.FromRgb(110,230,166));
        var muted=new SolidColorBrush(light?Color.FromRgb(85,91,110):Color.FromRgb(166,163,188));
        string Status(string line){int i=line.IndexOf(": ",StringComparison.Ordinal);return i<0?"":line.Substring(i+2);}
        bool Is(string[] values,string value)=>Array.Exists(values,x=>string.Equals(x,value,StringComparison.Ordinal));
        // Summary uses only the existing report, never additional filesystem checks.
        if(blocks.Length>=6){
            var components=blocks[1].Split('\n');
            var packages=blocks[2].Split('\n');
            int installed=0,valid=0,attention=0;
            for(int i=1;i<components.Length;i++){
                if(components[i].StartsWith("  @",StringComparison.Ordinal))continue;
                var value=Status(components[i]);
                if(Is(good,value))installed++;
                if(Is(warning,value)||Is(bad,value))attention++;
            }
            for(int i=1;i<packages.Length;i++)if(Is(good,Status(packages[i])))valid++;
            var summary=new UniformGrid{Columns=3,Margin=new Thickness(0,0,0,14)};
            void Metric(string number,string label,Brush color){
                var content=new StackPanel();
                var count=Label(number,color,30);count.FontWeight=FontWeights.SemiBold;
                content.Children.Add(count);content.Children.Add(Label(label,muted,13));
                summary.Children.Add(new Border{Child=content,Background=cardSurface,CornerRadius=new CornerRadius(10),
                    BorderBrush=subtle,BorderThickness=new Thickness(1),Padding=new Thickness(12,9,12,9),Margin=new Thickness(3,0,3,0)});
            }
            Metric(installed+"/"+components.Skip(1).Count(s=>!s.StartsWith("  @",StringComparison.Ordinal)&&Status(s).Length>0),new[]{"Installed packages","Pacchetti installati","Paquetes instalados","Paquets installés","Installierte Pakete"}[language],secondary);
            Metric(valid+"/"+(packages.Length-1),new[]{"Valid integrity","Integrità valida","Integridad válida","Intégrité valide","Integrität gültig"}[language],valid==packages.Length-1?success:fg);
            Metric(attention.ToString(),new[]{"Component issues","Problemi componenti","Problemas de componentes","Problèmes composants","Komponentenprobleme"}[language],attention==0?success:fg);
            stack.Children.Add(summary);
        }
        foreach(var block in blocks){
            var lines=block.Split('\n');
            var section=new StackPanel();
            StackPanel? details=null;
            foreach(var rawLine in lines){
                bool child=rawLine.StartsWith("  @",StringComparison.Ordinal)&&rawLine.Contains('|');
                string? detailIcon=null;string line=rawLine;
                if(child){
                    int pipe=rawLine.IndexOf('|');detailIcon=rawLine.Substring(2,pipe-2);line=rawLine.Substring(pipe+1);
                    if(details==null){
                        details=new StackPanel{Margin=new Thickness(10,4,0,6)};
                        section.Children.Add(new Expander{Header=new[]{"Components and installation path","Componenti e percorso di installazione","Componentes y ruta de instalación","Composants et chemin d’installation","Komponenten und Installationspfad"}[language],Foreground=secondary,Content=details,Margin=new Thickness(38,0,0,5),IsExpanded=false});
                    }
                }else details=null;
                var target=child&&details!=null?details:section;
                int split=line.IndexOf(": ",StringComparison.Ordinal);
                string value=split>=0?line.Substring(split+2):"";
                bool Has(string[] values)=>Array.Exists(values,x=>string.Equals(x,value,StringComparison.Ordinal));
                bool ok=Has(good), idle=Has(neutral), warn=Has(warning), error=Has(bad);
                if(split>=0&&(ok||idle||warn||error)){
                    var row=new Grid{Margin=new Thickness(0,5,0,5)};
                    row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                    row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
                    var name=line.Substring(0,split);
                    var namePanel=new StackPanel{Orientation=Orientation.Horizontal};
                    var iconFrame=CreateProductIcon(detailIcon??name,bg,secondary);
                    if(child){iconFrame.Width=25;iconFrame.Height=25;row.Margin=new Thickness(0,2,0,2);}
                    namePanel.Children.Add(iconFrame);
                    var names=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                    int versionAt=name.LastIndexOf(" v",StringComparison.Ordinal);
                    var nameText=Label(versionAt>0?name.Substring(0,versionAt):name,fg);
                    nameText.FontWeight=FontWeights.SemiBold;names.Children.Add(nameText);
                    if(versionAt>0)names.Children.Add(Label(name.Substring(versionAt+1),muted,12));
                    namePanel.Children.Add(names);row.Children.Add(namePanel);
                    var color=ok?new SolidColorBrush(light?Color.FromRgb(0,110,62):Color.FromRgb(110,230,166)):
                        warn?new SolidColorBrush(light?Color.FromRgb(145,83,0):Color.FromRgb(255,205,91)):
                        error?new SolidColorBrush(light?Color.FromRgb(170,25,48):Color.FromRgb(255,119,149)):fg;
                    var displayValue=idle&&name.StartsWith("METER X",StringComparison.Ordinal)&&language==1&&value=="Mancante"?"Non installato":value;
                    var status=Label((ok?"✓  ":warn?"!  ":error?"×  ":"–  ")+displayValue,idle?muted:color,13);
                    status.TextAlignment=TextAlignment.Right;
                    var pill=new Border{Child=status,Background=bg,BorderBrush=subtle,BorderThickness=new Thickness(1),
                        CornerRadius=new CornerRadius(8),Padding=new Thickness(9,4,9,4),Margin=new Thickness(10,0,0,0),
                        HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
                    Grid.SetColumn(pill,1);row.Children.Add(pill);target.Children.Add(row);
                }else{
                    bool heading=lines.Length>1&&line==lines[0]&&split<0;
                    var label=Label(line,heading?secondary:fg,heading?16:13);
                    if(blocks.Length>=6 && (block==blocks[^1]||block==blocks[^2])){
                        var info=new StackPanel{Orientation=Orientation.Horizontal};
                        info.Children.Add(CreateProductIcon(block==blocks[^1]?"@security":"@diagnostic",bg,secondary));
                        var textStack=new StackPanel();
                        var diagnosticTitle=block==blocks[^1]?new[]{"Read-only diagnostics","Diagnostica non invasiva","Diagnóstico de solo lectura","Diagnostic non invasif","Schreibgeschützte Diagnose"}[language]:new[]{"Independent VST3 detection","Rilevamento VST3 indipendenti","Detección de VST3 independientes","Détection des VST3 indépendants","Eigenständige VST3-Erkennung"}[language];
                        var head=Label(diagnosticTitle,secondary,14);head.FontWeight=FontWeights.SemiBold;textStack.Children.Add(head);
                        textStack.Children.Add(label);
                        var dock=new DockPanel();var glyph=info.Children[0];info.Children.Clear();DockPanel.SetDock(glyph,Dock.Left);dock.Children.Add(glyph);dock.Children.Add(textStack);section.Children.Add(dock);continue;
                    }
                    if(heading)label.FontWeight=FontWeights.SemiBold;
                    label.Margin=new Thickness(0,3,0,heading?9:3);
                    if(child&&detailIcon=="@path"){label.Foreground=muted;label.FontSize=11;}
                    target.Children.Add(label);
                }
            }
            stack.Children.Add(new Border{Child=section,Background=cardSurface,BorderBrush=subtle,
                BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),
                Padding=new Thickness(14,10,14,10),Margin=new Thickness(0,0,0,9)});
        }
        }
        // Render the actual diagnostics window first, with a truthful loading state.
        // Fixed initial height prevents a resize jump when the report replaces it.
        dialog.SizeToContent=SizeToContent.Height;
        dialog.MinHeight=Math.Min(dialog.MinHeight,dialog.MaxHeight);
        var loading=new StackPanel{Margin=new Thickness(12,24,12,24)};
        loading.Children.Add(Label(new[]{"Checking plugins and package integrity…","Controllo plugin e integrità dei pacchetti…","Comprobando plugins e integridad de paquetes…","Vérification des plugins et de l’intégrité des paquets…","Plugins und Paketintegrität werden geprüft…"}[language],secondary,16));
        stack.Children.Add(loading);
        root.Children.Add(scroll);
        dialog.Resources.MergedDictionaries.Add(owner.Resources);
        dialog.Content=new Border{Child=new System.Windows.Documents.AdornerDecorator{Child=root},Background=GlassModal.ReadableSurface(owner),BorderBrush=accent,
            BorderThickness=new Thickness(1.6),CornerRadius=new CornerRadius(12),Margin=new Thickness(2)};
        bool loadingReport=true;
        close.IsEnabled=false;x.IsEnabled=false;
        dialog.Closing+=(_,e)=>{if(loadingReport)e.Cancel=true;};
        double buildMs=clock.Elapsed.TotalMilliseconds,firstRenderMs=-1,scanMs=-1,populateMs=-1;
        EventHandler? rendered=null;
        rendered=async (_,_)=>{
            firstRenderMs=clock.Elapsed.TotalMilliseconds-buildMs;
            dialog.ContentRendered-=rendered;
            try{
                // Avoid competing with the 260 ms fade and staggered 240 ms blur.
                await System.Threading.Tasks.Task.Delay(320);
                var scanClock=System.Diagnostics.Stopwatch.StartNew();
                var result=await loadReport();
                scanMs=scanClock.Elapsed.TotalMilliseconds;
                var populateClock=System.Diagnostics.Stopwatch.StartNew();
                Populate(result.report,result.good,result.neutral,result.warning,result.bad);
                populateMs=populateClock.Elapsed.TotalMilliseconds;
            }catch(Exception ex){
                stack.Children.Clear();stack.Children.Add(Label(ex.Message,fg));
            }finally{
#if HUB_SEASONAL_PREVIEW
                if(owner is MainWindow seasonalHub)stack.Children.Insert(0,seasonalHub.CreateSeasonalDeveloperPreview());
#endif
                loadingReport=false;close.IsEnabled=true;x.IsEnabled=true;
            }
        };
        dialog.ContentRendered+=rendered;
        try{GlassModal.ShowDialog(dialog);}
        finally{
            dialog.ContentRendered-=rendered;
            // Keep timing I/O out of the popup opening path; no report or personal data.
            try{
                var directory=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DJRusso","FXHub");
                System.IO.Directory.CreateDirectory(directory);
                System.IO.File.WriteAllText(System.IO.Path.Combine(directory,"diagnostics-timing.txt"),
                    FormattableString.Invariant($"FX HUB diagnostics\nReport preparation: {scanMs:F1} ms\nInitial UI construction: {buildMs:F1} ms\nShow to first content render: {firstRenderMs:F1} ms\nReport UI population: {populateMs:F1} ms\nWPF tier: {RenderCapability.Tier>>16}\n"));
            }catch(System.Exception){/* Timing is optional and must not affect diagnostics. */}
        }
    }

    private static Button MakeButton(string label, Brush background, Brush foreground, Brush border)
    {
        var button = new Button
        {
            Content = label,
            Background = background,
            Foreground = foreground,
            BorderBrush = border,
            BorderThickness = new Thickness(1.5),
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            FontFamily = (System.Windows.Application.Current?.TryFindResource("HubUiFont") as FontFamily ?? new FontFamily("Segoe UI")),
            Cursor = Cursors.Hand,
            Padding = new Thickness(12, 6, 12, 6)
        };
        var style = new Style(typeof(Button));
        var factory = new FrameworkElementFactory(typeof(Border));
        factory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
        factory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
        factory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
        factory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Button.PaddingProperty));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        factory.AppendChild(content);
        style.Setters.Add(new Setter(Button.TemplateProperty, new ControlTemplate(typeof(Button)) { VisualTree = factory }));
        button.Style = style;
        LiquidHover.SetEnabled(button,true);

        // Gentle spring on hover; always returns to Y=0. No delayed click or sticky displacement.
        var translation = new TranslateTransform();
        button.RenderTransform = translation;
        var neon = border is SolidColorBrush solid ? solid.Color : Color.FromRgb(90, 232, 255);
        var glow = new DropShadowEffect
        {
            Color = neon, BlurRadius = 17, ShadowDepth = 0, Opacity = 0.08
        };
        button.Effect = glow;
        void Glow(bool active)
        {
            glow.BeginAnimation(DropShadowEffect.OpacityProperty,
                new DoubleAnimation(active ? 0.82 : 0.08, TimeSpan.FromMilliseconds(165)));
            glow.BeginAnimation(DropShadowEffect.BlurRadiusProperty,
                new DoubleAnimation(active ? 19 : 11, TimeSpan.FromMilliseconds(165)));
        }
        button.MouseEnter += (_, _) =>
        {
            Glow(true);
            var spring = new DoubleAnimationUsingKeyFrames();
            spring.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            spring.KeyFrames.Add(new EasingDoubleKeyFrame(-4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110))));
            spring.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(215))));
            spring.KeyFrames.Add(new EasingDoubleKeyFrame(-1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(300))));
            spring.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(390))));
            translation.BeginAnimation(TranslateTransform.YProperty, spring, HandoffBehavior.SnapshotAndReplace);
        };
        button.MouseLeave += (_, _) =>
        {
            Glow(false);
            translation.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(0, TimeSpan.FromMilliseconds(140)),
                HandoffBehavior.SnapshotAndReplace);
        };
        button.PreviewMouseLeftButtonDown += (_, _) =>
        {
            translation.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(1.5, TimeSpan.FromMilliseconds(70)),
                HandoffBehavior.SnapshotAndReplace);
        };
        button.PreviewMouseLeftButtonUp += (_, _) =>
        {
            translation.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(0, TimeSpan.FromMilliseconds(110)),
                HandoffBehavior.SnapshotAndReplace);
        };
        button.GotKeyboardFocus += (_, _) => Glow(true);
        button.LostKeyboardFocus += (_, _) => { if (!button.IsMouseOver) Glow(false); };
        return button;
    }
}
