using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.ComponentModel;
using System.Windows.Data;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private const string RemixCatalogUrl="https://raw.githubusercontent.com/djrusso1994/DJ-RUSSO-REMIX-PACKS/main/catalog.json";
    private const string RemixReleaseBase="https://github.com/djrusso1994/DJ-RUSSO-REMIX-PACKS/releases/download/";
    private static readonly HttpClient RemixHttp=new(){Timeout=TimeSpan.FromSeconds(60)};
    private sealed record RemixItem(string id,string title,string artist,string filename,long bytes,string sha256,int? bpm,int wav_count,int midi_count,string cover_url,string download_url,string? spotify_url,string? youtube_url):INotifyPropertyChanged
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public ImageSource? Thumbnail {get;private set;}
        public event PropertyChangedEventHandler? PropertyChanged;
        public void SetThumbnail(ImageSource? value){Thumbnail=value;PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Thumbnail)));}
    }
    private sealed record RemixDocument(int schema_version,RemixItem[] items);

    private static bool ValidRemixAsset(string? url,string extension)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Host!="github.com"||!uri.IsDefaultPort||uri.UserInfo.Length!=0)return false;
        return url!.StartsWith(RemixReleaseBase,StringComparison.Ordinal)&&uri.Query.Length==0&&uri.Fragment.Length==0&&
            Regex.IsMatch(uri.AbsolutePath,@"^/djrusso1994/DJ-RUSSO-REMIX-PACKS/releases/download/[A-Za-z0-9._-]+/[A-Za-z0-9_-]+\."+extension+"$");
    }
    private static bool ValidSpotifyTrack(string? url)=>url!=null&&Regex.IsMatch(url,@"^https://open\.spotify\.com/track/[A-Za-z0-9]{22}$");
    private static bool ValidRemixYoutube(string? url)=>url!=null&&Regex.IsMatch(url,@"^https://www\.youtube\.com/watch\?v=[A-Za-z0-9_-]{11}$");
    private static string RemixYoutubeSearch(RemixItem item)=>"https://www.youtube.com/results?search_query="+Uri.EscapeDataString(item.artist+" "+item.title);
    private static string RemixSpotifySearch(RemixItem item)=>"https://open.spotify.com/search/"+Uri.EscapeDataString(item.artist+" "+item.title);
    private static bool ValidRemixItem(RemixItem x)=>x!=null&&!string.IsNullOrWhiteSpace(x.title)&&x.title.Length<=250&&
        !string.IsNullOrWhiteSpace(x.artist)&&x.artist.Length<=100&&
        Regex.IsMatch(x.id??"", @"^[a-z0-9][a-z0-9-]{0,79}$")&&
        x.filename==x.id+".zip"&&x.bytes>0&&x.bytes<=2147483648L&&Regex.IsMatch(x.sha256??"", "^[a-fA-F0-9]{64}$")&&
        ValidRemixAsset(x.download_url,"zip")&&ValidRemixAsset(x.cover_url,"jpg")&&
        x.download_url.EndsWith("/"+x.filename,StringComparison.Ordinal)&&x.cover_url.EndsWith("/"+x.id+".jpg",StringComparison.Ordinal);
    private static RemixItem[] ParseRemixCatalog(byte[] bytes)
    {
        if(bytes.Length>1024*1024)throw new IOException("Catalog too large.");
        var doc=JsonSerializer.Deserialize<RemixDocument>(bytes);
        if(doc?.schema_version!=1||doc.items==null||doc.items.Length>300||doc.items.Any(x=>!ValidRemixItem(x))||
           doc.items.Select(x=>x.id).Distinct(StringComparer.Ordinal).Count()!=doc.items.Length)
            throw new IOException("Invalid remix catalog.");
        return doc.items;
    }

    private static DataTemplate RemixCoverTemplate()
    {
        var dock=new FrameworkElementFactory(typeof(DockPanel));
        dock.SetValue(DockPanel.LastChildFillProperty,true);
        var image=new FrameworkElementFactory(typeof(Image));
        image.SetValue(FrameworkElement.WidthProperty,28d);
        image.SetValue(FrameworkElement.HeightProperty,28d);
        image.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,9,0));
        image.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        image.SetValue(DockPanel.DockProperty,Dock.Left);
        image.SetValue(Image.StretchProperty,Stretch.UniformToFill);
        var clip=new RectangleGeometry(new Rect(0,0,28,28),4,4);clip.Freeze();
        image.SetValue(UIElement.ClipProperty,clip);
        image.SetBinding(Image.SourceProperty,new System.Windows.Data.Binding(nameof(RemixItem.Thumbnail)));
        dock.AppendChild(image);
        var label=new FrameworkElementFactory(typeof(TextBlock));
        label.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        label.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
        label.SetValue(TextBlock.TextWrappingProperty,TextWrapping.NoWrap);
        label.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(RemixItem.title)));
        dock.AppendChild(label);
        return new DataTemplate{VisualTree=dock};
    }
    private static BitmapImage DecodeRemixCover(byte[] bytes,int width)
    {
        using var stream=new MemoryStream(bytes);
        var bmp=new BitmapImage();
        bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=width;bmp.StreamSource=stream;bmp.EndInit();bmp.Freeze();
        return bmp;
    }
    private static async Task<byte[]?> ReadRemixCover(string url,string folder,CancellationToken token)
    {
        const int maxBytes=4*1024*1024;
        string key=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url)));
        string path=System.IO.Path.Combine(folder,key+".jpg");
        async Task<byte[]?> ReadCached(){
            try{
                if(!File.Exists(path)||new FileInfo(path).Length>maxBytes)return null;
                var cached=await File.ReadAllBytesAsync(path,token);
                return cached.Length<=maxBytes&&cached.Length>0?cached:null;
            }catch(OperationCanceledException){throw;}catch{return null;}
        }
        try{
            if(File.Exists(path)&&DateTime.UtcNow-File.GetLastWriteTimeUtc(path)<TimeSpan.FromDays(7)){
                var cached=await ReadCached();if(cached!=null)return cached;
            }
            using var response=await RemixHttp.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token);
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is long n&&n>maxBytes)throw new IOException("Cover too large.");
            await using var input=await response.Content.ReadAsStreamAsync(token);
            using var memory=new MemoryStream();var buffer=new byte[32768];
            int read;
            while((read=await input.ReadAsync(buffer.AsMemory(),token))>0){
                if(memory.Length+read>maxBytes)throw new IOException("Cover too large.");
                memory.Write(buffer,0,read);
            }
            var bytes=memory.ToArray();
            // Decode once before caching so invalid responses are never saved as covers.
            _=DecodeRemixCover(bytes,64);
            try{
                Directory.CreateDirectory(folder);
                string temp=path+"."+Guid.NewGuid().ToString("N")+".part";
                try{await File.WriteAllBytesAsync(temp,bytes,token);File.Move(temp,path,true);}
                finally{try{File.Delete(temp);}catch{}}
            }catch(OperationCanceledException){throw;}catch{}
            return bytes;
        }catch(OperationCanceledException){throw;}catch{return await ReadCached();}
    }

    private FrameworkElement BuildOfficialRemixCatalog(Window owner)
    {
        var panel=new StackPanel();
        panel.Children.Add(ExtraText("DJ RUSSO · OFFICIAL REMIX PACKS",true));
        panel.Children.Add(ExtraText(T2("Original remix stems and MIDI. Read the license included in each ZIP before use.","Stems e MIDI originali. Leggi le condizioni incluse in ogni ZIP prima dell'utilizzo.","Stems y MIDI originales. Lee las condiciones incluidas en cada ZIP.","Stems et MIDI originaux. Lisez les conditions de chaque ZIP.","Originale Stems und MIDI. Bitte die Bedingungen in jeder ZIP-Datei lesen.")));
        var status=ExtraText("");panel.Children.Add(status);
        var list=new ComboBox{FontFamily=FontFamily,MinHeight=38,Margin=new Thickness(0,0,0,10),ItemTemplate=RemixCoverTemplate(),HorizontalAlignment=HorizontalAlignment.Stretch};
        TextSearch.SetTextPath(list,nameof(RemixItem.title));
        if(TryFindResource(typeof(ComboBox)) is Style comboStyle)list.Style=comboStyle;
        var card=new StackPanel();
        var cover=new Image{Height=152,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,0,10)};
        card.Children.Add(cover);
        var title=ExtraText("",true);card.Children.Add(title);
        var info=ExtraText("");card.Children.Add(info);
        var progress=new NeonProgressBar{Minimum=0,Maximum=100,Height=12,Margin=new Thickness(0,8,0,6),Visibility=Visibility.Collapsed};

        var transfer=ExtraText("");
        var lifetime=new CancellationTokenSource();
        CancellationTokenSource? activeDownload=null;
        bool loading=false,loaded=false,closed=false;
        int coverGeneration=0,catalogGeneration=0;
        var coverCacheFolder=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(PrefPath)!,"RemixCoverCache");
        var inFlight=new Dictionary<string,Task<byte[]?>>(StringComparer.Ordinal);
        var coverGate=new SemaphoreSlim(3,3);
        async Task<byte[]?> FetchCover(string url){
            if(inFlight.TryGetValue(url,out var existing))return await existing;
            async Task<byte[]?> Work(){
                await coverGate.WaitAsync(lifetime.Token);
                try{return await ReadRemixCover(url,coverCacheFolder,lifetime.Token);}
                finally{coverGate.Release();}
            }
            var task=Work();inFlight[url]=task;
            try{return await task;}finally{inFlight.Remove(url);}
        }
        async Task LoadThumbnails(RemixItem[] entries,int generation){
            foreach(var item in entries){
                if(closed||generation!=catalogGeneration)return;
                try{
                    var bytes=await FetchCover(item.cover_url);
                    if(closed||generation!=catalogGeneration)return;
                    if(bytes!=null)item.SetThumbnail(DecodeRemixCover(bytes,64));
                }catch(OperationCanceledException){return;}catch{}
            }
        }
        var open=ExtraAction("Spotify","M10,1 A9,9 0 1 0 10,19 A9,9 0 1 0 10,1 M4,7 Q10,4 16,8 M5,10 Q10,8 15,11 M6,13 Q10,11 14,14",(_,_)=>{
            if(list.SelectedItem is RemixItem item)OpenSocialBrowser(ValidSpotifyTrack(item.spotify_url)?item.spotify_url!:RemixSpotifySearch(item),SocialKind.Spotify);
        });
        var youtube=ExtraAction("YouTube","M5,3 H15 Q19,3 19,7 V13 Q19,17 15,17 H5 Q1,17 1,13 V7 Q1,3 5,3 Z M8,6 L14,10 L8,14 Z",(_,_)=>{if(list.SelectedItem is RemixItem item)OpenSocialBrowser(ValidRemixYoutube(item.youtube_url)?item.youtube_url!:RemixYoutubeSearch(item),SocialKind.YouTube);});
        var player=ExtraAction(T2("Open Spotify player","Apri player Spotify","Abrir reproductor Spotify","Ouvrir le lecteur Spotify","Spotify-Player öffnen"),"M5,2 L17,10 L5,18 Z",(_,_)=>{
            if(list.SelectedItem is RemixItem item)ShowRemixSpotify(owner,item);
        });
        Button? refresh=null;
        Button? download=null,extract=null;
        string? completedZip=null,completedFolder=null;
        var openFolder=ExtraAction(T2("Open folder","Apri cartella","Abrir carpeta","Ouvrir le dossier","Ordner öffnen"),"M2,5 H8 L10,7 H18 L16,17 H2 Z M2,10 H19 L16,17",(_,_)=>{try{if(completedFolder!=null&&Directory.Exists(completedFolder))Process.Start(new ProcessStartInfo(completedFolder){UseShellExecute=true});}catch(Exception ex){HubPerformanceTrace.Error("remix",ex);NeonDialog.Show(owner,ex.Message,owner.Title);}});
        Button? deleteZip=null;
        deleteZip=ExtraAction(T2("Delete ZIP","Elimina ZIP","Eliminar ZIP","Supprimer ZIP","ZIP löschen"),"M3,5 H17 M7,5 V2 H13 V5 M5,5 L6,18 H14 L15,5 M8,8 V15 M12,8 V15",(_,_)=>{
            if(completedZip==null||!File.Exists(completedZip))return;
            if(NeonDialog.Show(owner,T2("Delete the downloaded ZIP? Extracted files will remain.","Eliminare lo ZIP scaricato? I file estratti resteranno.","¿Eliminar el ZIP? Se conservarán los archivos extraídos.","Supprimer le ZIP ? Les fichiers extraits seront conservés.","ZIP löschen? Entpackte Dateien bleiben erhalten.")+"\n"+completedZip,owner.Title,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            try{File.Delete(completedZip);deleteZipVisibility();}catch(Exception ex){HubPerformanceTrace.Error("remix",ex);NeonDialog.Show(owner,ex.Message,owner.Title);}
        });
        void deleteZipVisibility(){deleteZip!.Visibility=Visibility.Collapsed;}
        openFolder.Visibility=deleteZip.Visibility=Visibility.Collapsed;
        var cancel=ExtraAction(T2("Cancel download","Annulla download","Cancelar descarga","Annuler le téléchargement","Download abbrechen"),"M3,3 L17,17 M17,3 L3,17",(_,_)=>activeDownload?.Cancel());
        cancel.Visibility=Visibility.Collapsed;
        async Task DownloadPack(bool unpack){
            if(activeDownload!=null||closed||list.SelectedItem is not RemixItem item)return;
            var picker=new Microsoft.Win32.SaveFileDialog{FileName=item.filename,DefaultExt=".zip",Filter="ZIP (*.zip)|*.zip",OverwritePrompt=true,AddExtension=true};
            if(picker.ShowDialog(owner)!=true)return;
            string? extractionParent=null;
            if(unpack){
                var folderPicker=new Microsoft.Win32.OpenFolderDialog{Title=T2("Choose extraction folder","Scegli cartella di estrazione","Elegir carpeta de extracción","Choisir le dossier d’extraction","Entpackordner wählen"),Multiselect=false,InitialDirectory=System.IO.Path.GetDirectoryName(picker.FileName)};
                if(folderPicker.ShowDialog(owner)!=true)return;
                extractionParent=folderPicker.FolderName;
            }
            completedZip=completedFolder=null;openFolder.Visibility=deleteZip.Visibility=Visibility.Collapsed;
            using var cts=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            activeDownload=cts;download!.IsEnabled=false;extract!.IsEnabled=false;list.IsEnabled=false;refreshEnabled(false);
            progress.ResetAppearance();progress.Value=0;progress.Visibility=Visibility.Visible;cancel.Visibility=Visibility.Visible;
            transfer.Text="0%";
            string dest=picker.FileName, temp=dest+"."+Guid.NewGuid().ToString("N")+".part";
            try{
                using var response=await RemixHttp.GetAsync(item.download_url,HttpCompletionOption.ResponseHeadersRead,cts.Token);
                response.EnsureSuccessStatusCode();
                if(response.Content.Headers.ContentLength is long length&&length!=item.bytes)throw new IOException("ZIP size mismatch.");
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                await using(var input=await response.Content.ReadAsStreamAsync(cts.Token))
                await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
                    var buffer=new byte[65536];long done=0;int last=-1;
                    while(true){
                        int n=await input.ReadAsync(buffer.AsMemory(),cts.Token);if(n==0)break;
                        done+=n;if(done>item.bytes)throw new IOException("ZIP size mismatch.");
                        hash.AppendData(buffer,0,n);await output.WriteAsync(buffer.AsMemory(0,n),cts.Token);
                        int percent=(int)Math.Min(100,done*100/item.bytes);
                        if(percent!=last){last=percent;progress.Value=percent;transfer.Text=percent+"%";}
                    }
                    if(done!=item.bytes)throw new IOException("Incomplete ZIP.");
                }
                if(!Convert.ToHexString(hash.GetHashAndReset()).Equals(item.sha256,StringComparison.OrdinalIgnoreCase))throw new IOException("SHA-256 mismatch.");
                cts.Token.ThrowIfCancellationRequested();File.Move(temp,dest,true);
                completedZip=dest;completedFolder=System.IO.Path.GetDirectoryName(dest);
                if(unpack){
                    progress.ResetAppearance();progress.Value=0;
                    string extracting=T2("Extracting","Estrazione","Extrayendo","Extraction","Entpacken");
                    transfer.Text=extracting+" 0%";
                    var report=new Progress<int>(p=>{if(!closed&&activeDownload==cts){progress.Value=p;transfer.Text=extracting+" "+p+"%";}});
                    completedFolder=await Task.Run(()=>ExtractRemixZip(dest,extractionParent!,item.id,report,cts.Token),cts.Token);
                }
                if(!closed){transfer.Text="100%";await CompleteNeonProgress(progress);}
                transfer.Text=T2("Download complete · SHA-256 verified","Download completato · SHA-256 verificato","Descarga completa · SHA-256 verificado","Téléchargement terminé · SHA-256 vérifié","Download abgeschlossen · SHA-256 geprüft");
                if(unpack)transfer.Text=T2("Download and extraction complete","Download ed estrazione completati","Descarga y extracción completas","Téléchargement et extraction terminés","Download und Entpacken abgeschlossen");
            }catch(OperationCanceledException){transfer.Text=T2("Download canceled","Download annullato","Descarga cancelada","Téléchargement annulé","Download abgebrochen");}
            catch(Exception ex){HubPerformanceTrace.Error("remix",ex);transfer.Text=T2("Download failed: ","Download non riuscito: ","Error de descarga: ","Échec du téléchargement : ","Download fehlgeschlagen: ")+ex.Message;}
            finally{try{File.Delete(temp);}catch{}activeDownload=null;download.IsEnabled=true;extract!.IsEnabled=true;list.IsEnabled=true;refreshEnabled(true);progress.Visibility=Visibility.Collapsed;cancel.Visibility=Visibility.Collapsed;if(completedZip!=null){openFolder.Visibility=Visibility.Visible;deleteZip.Visibility=Visibility.Visible;}}
        }
        download=ExtraAction(T2("Download ZIP","Scarica ZIP","Descargar ZIP","Télécharger ZIP","ZIP herunterladen"),"M10,2 V13 M5,8 L10,13 L15,8 M3,13 V18 H17 V13",async (_,_)=>await DownloadPack(false));
        extract=ExtraAction(T2("Download and extract ZIP","Scarica ed estrai ZIP","Descargar y extraer ZIP","Télécharger et extraire ZIP","ZIP herunterladen und entpacken"),"M2,3 H18 V17 H2 Z M9,3 V10 M9,5 H12 M9,8 H12 M7,13 H13",async (_,_)=>await DownloadPack(true));
        card.Children.Add(player);card.Children.Add(open);card.Children.Add(youtube);card.Children.Add(download);card.Children.Add(extract);card.Children.Add(progress);card.Children.Add(openFolder);card.Children.Add(deleteZip);card.Children.Add(transfer);card.Children.Add(cancel);
        var frame=ExtraCard(card);frame.Visibility=Visibility.Collapsed;
        void refreshEnabled(bool enabled){if(refresh!=null)refresh.IsEnabled=enabled&&!loading;}
        string cache=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(PrefPath)!,"remix-catalog.json");
        async Task Load()
        {
            if(loading||closed||activeDownload!=null)return;
            loading=true;refreshEnabled(false);
            status.Text=T2("Loading online catalog…","Caricamento catalogo online…","Cargando catálogo…","Chargement du catalogue…","Online-Katalog wird geladen…");
            try{
                RemixItem[] entries;bool offline=false;
                try{
                    var bytes=await RemixHttp.GetByteArrayAsync(RemixCatalogUrl+"?v="+DateTimeOffset.UtcNow.ToUnixTimeSeconds(),lifetime.Token);
                    entries=ParseRemixCatalog(bytes);
                    try{Directory.CreateDirectory(System.IO.Path.GetDirectoryName(cache)!);File.WriteAllBytes(cache,bytes);}catch{}
                }catch when(!lifetime.IsCancellationRequested&&File.Exists(cache)){entries=ParseRemixCatalog(File.ReadAllBytes(cache));offline=true;}
                if(closed)return;
                int generation=++catalogGeneration;
                list.ItemsSource=entries;list.SelectedIndex=entries.Length>0?0:-1;
                _=LoadThumbnails(entries,generation);
                status.Text=entries.Length+" · "+(offline?T2("Offline catalog","Catalogo offline","Catálogo sin conexión","Catalogue hors ligne","Offline-Katalog"):T2("Online catalog","Catalogo online","Catálogo en línea","Catalogue en ligne","Online-Katalog"));
            }catch(OperationCanceledException){}
            catch(Exception ex){HubPerformanceTrace.Error("remix",ex);if(!closed)status.Text=T2("Catalog unavailable: ","Catalogo non disponibile: ","Catálogo no disponible: ","Catalogue indisponible : ","Katalog nicht verfügbar: ")+ex.Message;}
            finally{loading=false;refreshEnabled(true);}
        }
        refresh=ExtraAction(T2("Refresh catalog","Aggiorna catalogo","Actualizar catálogo","Actualiser le catalogue","Katalog aktualisieren"),"M4,7 A7,7 0 1 1 4,14 M4,2 V7 H9",async (_,_)=>await Load());
        panel.Children.Add(refresh);panel.Children.Add(list);panel.Children.Add(frame);
        list.SelectionChanged+=async (_,_)=>{
            int generation=++coverGeneration;cover.Source=null;transfer.Text="";completedZip=completedFolder=null;openFolder.Visibility=deleteZip.Visibility=Visibility.Collapsed;
            if(list.SelectedItem is not RemixItem item){frame.Visibility=Visibility.Collapsed;return;}
            frame.Visibility=Visibility.Visible;title.Text=item.title;
            info.Text=$"{item.artist} · ZIP · {item.bytes/1048576d:F1} MiB · {item.wav_count} WAV · {item.midi_count} MIDI"+(item.bpm.HasValue?$" · {item.bpm} BPM":"");
            open.Content=ValidSpotifyTrack(item.spotify_url)?T2("Listen on Spotify","Ascolta su Spotify","Escuchar en Spotify","Écouter sur Spotify","Auf Spotify anhören"):T2("Find track on Spotify","Cerca brano su Spotify","Buscar canción en Spotify","Rechercher le titre sur Spotify","Titel auf Spotify suchen");
            bool spotify=ValidSpotifyTrack(item.spotify_url),yt=ValidRemixYoutube(item.youtube_url);
            player.Visibility=spotify||yt?Visibility.Visible:Visibility.Collapsed;
            player.Content=spotify?T2("Play track on Spotify","Riproduci brano su Spotify","Reproducir canción en Spotify","Lire le titre sur Spotify","Titel auf Spotify abspielen"):"YouTube · "+item.title;
            youtube.Content=yt?T2("Listen on YouTube","Ascolta su YouTube","Escuchar en YouTube","Écouter sur YouTube","Auf YouTube anhören"):T2("Find track on YouTube","Cerca brano su YouTube","Buscar canción en YouTube","Rechercher le titre sur YouTube","Titel auf YouTube suchen");
            try{
                var bytes=await FetchCover(item.cover_url);
                if(closed||generation!=coverGeneration||bytes==null)return;
                cover.Source=DecodeRemixCover(bytes,320);
                if(item.Thumbnail==null)item.SetThumbnail(DecodeRemixCover(bytes,64));
            }catch{}
        };
        panel.Loaded+=async (_,_)=>{if(loaded||closed)return;loaded=true;await Load();};
        owner.Closed+=(_,_)=>{closed=true;lifetime.Cancel();};
        return panel;
    }

    // Extract into an isolated, newly created staging folder. Never overwrite existing files.
    private static string ExtractRemixZip(string zip,string parent,string id,IProgress<int> progress,CancellationToken token)
    {
        string final=System.IO.Path.Combine(parent,id);
        for(int i=2;Directory.Exists(final)||File.Exists(final);i++)final=System.IO.Path.Combine(parent,id+"-"+i);
        string staging=System.IO.Path.Combine(parent,".remix-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try{
            using var archive=System.IO.Compression.ZipFile.OpenRead(zip);
            if(archive.Entries.Count>20000)throw new IOException("Too many archive entries.");
            long total=0,done=0;
            foreach(var entry in archive.Entries){total=checked(total+entry.Length);if(total>8L*1024*1024*1024)throw new IOException("Archive exceeds extraction limit.");}
            string prefix=System.IO.Path.GetFullPath(staging)+System.IO.Path.DirectorySeparatorChar;
            var buffer=new byte[65536];int last=-1;
            foreach(var entry in archive.Entries){
                token.ThrowIfCancellationRequested();
                string relative=entry.FullName.Replace('\\','/');
                if(relative.StartsWith("/")||relative.Contains(':')||relative.Split('/').Any(s=>s==".."||s=="."||s.EndsWith(" ")||s.EndsWith(".")))throw new IOException("Unsafe archive path.");
                if(((entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new IOException("Symbolic link in archive.");
                string target=System.IO.Path.GetFullPath(System.IO.Path.Combine(staging,relative));
                if(!target.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new IOException("Unsafe archive path.");
                if(relative.EndsWith("/")){Directory.CreateDirectory(target);continue;}
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
                using var input=entry.Open();
                using var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                long written=0;int n;
                while((n=input.Read(buffer,0,buffer.Length))>0){
                    token.ThrowIfCancellationRequested();written+=n;done+=n;
                    if(written>entry.Length||done>total)throw new IOException("Invalid archive length.");
                    output.Write(buffer,0,n);
                    int percent=total==0?100:(int)(done*100/total);
                    if(percent!=last){last=percent;progress.Report(percent);}
                }
                if(written!=entry.Length)throw new IOException("Incomplete archive entry.");
            }
            token.ThrowIfCancellationRequested();
            Directory.Move(staging,final);
            progress.Report(100);return final;
        }catch{try{Directory.Delete(staging,true);}catch{}throw;}
    }

    private void ShowRemixSpotify(Window owner,RemixItem item)
    {
        bool spotify=ValidSpotifyTrack(item.spotify_url),youtube=ValidRemixYoutube(item.youtube_url);
        if(!spotify&&!youtube){OpenSocialBrowser(RemixYoutubeSearch(item),SocialKind.YouTube);return;}
        string embedSpotify=spotify?item.spotify_url!.Replace("/track/","/embed/track/"):"";
        string embedYoutube=youtube?"https://www.youtube.com/embed/"+item.youtube_url!.Substring(item.youtube_url.Length-11):"";
        var window=new Window{Owner=owner,Title=item.title,Width=540,Height=450,MinWidth=320,MinHeight=250,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Background=OpaquePanelBrush(),FontFamily=FontFamily};
        window.Resources.MergedDictionaries.Add(Resources);
        var dock=new DockPanel{Margin=new Thickness(12)};
        var header=new StackPanel();
        header.Children.Add(ExtraText(item.title,true));
        var status=ExtraText("");header.Children.Add(status);
        DockPanel.SetDock(header,Dock.Top);dock.Children.Add(header);
        var actions=new StackPanel();
        actions.Children.Add(ExtraAction("Spotify","M10,1 A9,9 0 1 0 10,19 A9,9 0 1 0 10,1 M4,7 Q10,4 16,8 M5,10 Q10,8 15,11 M6,13 Q10,11 14,14",(_,_)=>OpenSocialBrowser(spotify?item.spotify_url!:RemixSpotifySearch(item),SocialKind.Spotify)));
        actions.Children.Add(ExtraAction("YouTube","M5,3 H15 Q19,3 19,7 V13 Q19,17 15,17 H5 Q1,17 1,13 V7 Q1,3 5,3 Z M8,6 L14,10 L8,14 Z",(_,_)=>OpenSocialBrowser(youtube?item.youtube_url!:RemixYoutubeSearch(item),SocialKind.YouTube)));
        DockPanel.SetDock(actions,Dock.Bottom);dock.Children.Add(actions);
        var web=new WebView2();dock.Children.Add(web);window.Content=new System.Windows.Documents.AdornerDecorator{Child=dock};
        bool closed=false,usingYoutube=!spotify;
        window.Closed+=(_,_)=>{closed=true;try{web.Dispose();}catch{}};
        if(youtube&&spotify)actions.Children.Add(ExtraAction(T2("Switch to YouTube","Passa a YouTube","Cambiar a YouTube","Passer à YouTube","Zu YouTube wechseln"),"M5,3 H15 Q19,3 19,7 V13 Q19,17 15,17 H5 Q1,17 1,13 V7 Q1,3 5,3 Z M8,6 L14,10 L8,14 Z",(_,_)=>{
            if(web.CoreWebView2!=null){usingYoutube=true;web.CoreWebView2.Navigate(embedYoutube);}
        }));
        window.Loaded+=async (_,_)=>{
            try{
                var folder=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(PrefPath)!,"SpotifyWebView");
                var environment=await CoreWebView2Environment.CreateAsync(null,folder);
                if(closed)return;await web.EnsureCoreWebView2Async(environment);if(closed)return;
                var core=web.CoreWebView2;
                core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;
                core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
                void OpenMedia(string uri){if(IsSocialUrl(uri,SocialKind.Spotify))OpenSocialBrowser(uri,SocialKind.Spotify);else OpenSocialBrowser(uri,SocialKind.YouTube);}
                core.NewWindowRequested+=(_,e)=>{e.Handled=true;OpenMedia(e.Uri);};
                core.NavigationStarting+=(_,e)=>{
                    if(e.Uri==embedSpotify||e.Uri==embedYoutube)return;
                    e.Cancel=true;OpenMedia(e.Uri);
                };
                core.IsDocumentPlayingAudioChanged+=(_,_)=>{if(!closed&&core.IsDocumentPlayingAudio){if(!startupFinished)FinishIntro(false);chipPlayer.Pause();chipTimer.Stop();chipPaused=true;SetChipPlaying(false);}};
                core.NavigationCompleted+=(_,e)=>{
                    if(closed||e.IsSuccess)return;
                    if(!usingYoutube&&youtube){usingYoutube=true;core.Navigate(embedYoutube);return;}
                    status.Text=T2("Player unavailable. Open the track in your browser.","Player non disponibile. Apri la traccia nel browser.","Reproductor no disponible. Abre la canción en el navegador.","Lecteur indisponible. Ouvrez le titre dans le navigateur.","Player nicht verfügbar. Titel im Browser öffnen.");
                };
                core.Navigate(spotify?embedSpotify:embedYoutube);
            }catch{if(!closed)status.Text=T2("Player unavailable. Open the track in your browser.","Player non disponibile. Apri la traccia nel browser.","Reproductor no disponible. Abre la canción en el navegador.","Lecteur indisponible. Ouvrez le titre dans le navigateur.","Player nicht verfügbar. Titel im Browser öffnen.");}
        };
        foreach(var social in socialPlayers.Values.ToArray())social.Close();
        GlassModal.ShowDialog(window);
    }
}
