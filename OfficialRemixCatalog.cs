using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    private sealed record RemixItem(string id,string title,string artist,string filename,long bytes,string sha256,int? bpm,int wav_count,int midi_count,string cover_url,string download_url,string? spotify_url);
    private sealed record RemixDocument(int schema_version,RemixItem[] items);

    private static bool ValidRemixAsset(string? url,string extension)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Host!="github.com"||!uri.IsDefaultPort||uri.UserInfo.Length!=0)return false;
        return url!.StartsWith(RemixReleaseBase,StringComparison.Ordinal)&&uri.Query.Length==0&&uri.Fragment.Length==0&&
            Regex.IsMatch(uri.AbsolutePath,@"^/djrusso1994/DJ-RUSSO-REMIX-PACKS/releases/download/[A-Za-z0-9._-]+/[A-Za-z0-9_-]+\."+extension+"$");
    }
    private static bool ValidSpotifyTrack(string? url)=>url!=null&&Regex.IsMatch(url,@"^https://open\.spotify\.com/track/[A-Za-z0-9]{22}$");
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

    private FrameworkElement BuildOfficialRemixCatalog(Window owner)
    {
        var panel=new StackPanel();
        panel.Children.Add(ExtraText("DJ RUSSO · OFFICIAL REMIX PACKS",true));
        panel.Children.Add(ExtraText(T2("Original remix stems and MIDI. Read the license included in each ZIP before use.","Stems e MIDI originali. Leggi le condizioni incluse in ogni ZIP prima dell'utilizzo.","Stems y MIDI originales. Lee las condiciones incluidas en cada ZIP.","Stems et MIDI originaux. Lisez les conditions de chaque ZIP.","Originale Stems und MIDI. Bitte die Bedingungen in jeder ZIP-Datei lesen.")));
        var status=ExtraText("");panel.Children.Add(status);
        var list=new ComboBox{FontFamily=FontFamily,MinHeight=36,Margin=new Thickness(0,0,0,10),DisplayMemberPath="title",HorizontalAlignment=HorizontalAlignment.Stretch};
        if(TryFindResource(typeof(ComboBox)) is Style comboStyle)list.Style=comboStyle;
        var card=new StackPanel();
        var cover=new Image{Height=152,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,0,10)};
        card.Children.Add(cover);
        var title=ExtraText("",true);card.Children.Add(title);
        var info=ExtraText("");card.Children.Add(info);
        var progress=new ProgressBar{Minimum=0,Maximum=100,Height=12,Margin=new Thickness(0,8,0,6),Visibility=Visibility.Collapsed};
        if(TryFindResource(typeof(ProgressBar)) is Style progressStyle)progress.Style=progressStyle;
        var transfer=ExtraText("");
        var lifetime=new CancellationTokenSource();
        CancellationTokenSource? activeDownload=null;
        bool loading=false,loaded=false,closed=false;
        int coverGeneration=0;
        var open=ExtraAction("Spotify",(_,_)=>{
            if(list.SelectedItem is RemixItem item)OpenSocialBrowser(ValidSpotifyTrack(item.spotify_url)?item.spotify_url!:RemixSpotifySearch(item),SocialKind.Spotify);
        });
        var player=ExtraAction(T2("Open Spotify player","Apri player Spotify","Abrir reproductor Spotify","Ouvrir le lecteur Spotify","Spotify-Player öffnen"),(_,_)=>{
            if(list.SelectedItem is RemixItem item)ShowRemixSpotify(owner,item);
        });
        Button? refresh=null;
        Button? download=null;
        var cancel=ExtraAction(T2("Cancel download","Annulla download","Cancelar descarga","Annuler le téléchargement","Download abbrechen"),(_,_)=>activeDownload?.Cancel());
        cancel.Visibility=Visibility.Collapsed;
        download=ExtraAction(T2("Download ZIP","Scarica ZIP","Descargar ZIP","Télécharger ZIP","ZIP herunterladen"),async (_,_)=>{
            if(activeDownload!=null||closed||list.SelectedItem is not RemixItem item)return;
            var picker=new Microsoft.Win32.SaveFileDialog{FileName=item.filename,DefaultExt=".zip",Filter="ZIP (*.zip)|*.zip",OverwritePrompt=true,AddExtension=true};
            if(picker.ShowDialog(owner)!=true)return;
            using var cts=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            activeDownload=cts;download!.IsEnabled=false;list.IsEnabled=false;refreshEnabled(false);
            progress.Value=0;progress.Visibility=Visibility.Visible;cancel.Visibility=Visibility.Visible;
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
                transfer.Text=T2("Download complete · SHA-256 verified","Download completato · SHA-256 verificato","Descarga completa · SHA-256 verificado","Téléchargement terminé · SHA-256 vérifié","Download abgeschlossen · SHA-256 geprüft");
                if(!closed&&NeonDialog.Show(owner,T2("ZIP saved. Open the destination folder?","ZIP salvato. Aprire la cartella di destinazione?","ZIP guardado. ¿Abrir carpeta?","ZIP enregistré. Ouvrir le dossier ?","ZIP gespeichert. Zielordner öffnen?"),owner.Title,MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)
                    Process.Start(new ProcessStartInfo(System.IO.Path.GetDirectoryName(dest)!){UseShellExecute=true});
            }catch(OperationCanceledException){transfer.Text=T2("Download canceled","Download annullato","Descarga cancelada","Téléchargement annulé","Download abgebrochen");}
            catch(Exception ex){transfer.Text=T2("Download failed: ","Download non riuscito: ","Error de descarga: ","Échec du téléchargement : ","Download fehlgeschlagen: ")+ex.Message;}
            finally{try{File.Delete(temp);}catch{}activeDownload=null;download.IsEnabled=true;list.IsEnabled=true;refreshEnabled(true);progress.Visibility=Visibility.Collapsed;cancel.Visibility=Visibility.Collapsed;}
        });
        card.Children.Add(player);card.Children.Add(open);card.Children.Add(download);card.Children.Add(progress);card.Children.Add(transfer);card.Children.Add(cancel);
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
                list.ItemsSource=entries;list.SelectedIndex=entries.Length>0?0:-1;
                status.Text=entries.Length+" · "+(offline?T2("Offline catalog","Catalogo offline","Catálogo sin conexión","Catalogue hors ligne","Offline-Katalog"):T2("Online catalog","Catalogo online","Catálogo en línea","Catalogue en ligne","Online-Katalog"));
            }catch(OperationCanceledException){}
            catch(Exception ex){if(!closed)status.Text=T2("Catalog unavailable: ","Catalogo non disponibile: ","Catálogo no disponible: ","Catalogue indisponible : ","Katalog nicht verfügbar: ")+ex.Message;}
            finally{loading=false;refreshEnabled(true);}
        }
        refresh=ExtraAction(T2("Refresh catalog","Aggiorna catalogo","Actualizar catálogo","Actualiser le catalogue","Katalog aktualisieren"),async (_,_)=>await Load());
        panel.Children.Add(refresh);panel.Children.Add(list);panel.Children.Add(frame);
        list.SelectionChanged+=async (_,_)=>{
            int generation=++coverGeneration;cover.Source=null;transfer.Text="";
            if(list.SelectedItem is not RemixItem item){frame.Visibility=Visibility.Collapsed;return;}
            frame.Visibility=Visibility.Visible;title.Text=item.title;
            info.Text=$"{item.artist} · ZIP · {item.bytes/1048576d:F1} MiB · {item.wav_count} WAV · {item.midi_count} MIDI"+(item.bpm.HasValue?$" · {item.bpm} BPM":"");
            open.Content=ValidSpotifyTrack(item.spotify_url)?T2("Listen on Spotify","Ascolta su Spotify","Escuchar en Spotify","Écouter sur Spotify","Auf Spotify anhören"):T2("Find track on Spotify","Cerca brano su Spotify","Buscar canción en Spotify","Rechercher le titre sur Spotify","Titel auf Spotify suchen");
            player.Content=ValidSpotifyTrack(item.spotify_url)?T2("Play track on Spotify","Riproduci brano su Spotify","Reproducir canción en Spotify","Lire le titre sur Spotify","Titel auf Spotify abspielen"):T2("Spotify artist player","Player Spotify artista","Reproductor del artista","Lecteur Spotify artiste","Spotify-Künstlerplayer");
            try{
                var bytes=await RemixHttp.GetByteArrayAsync(item.cover_url,lifetime.Token);
                if(closed||generation!=coverGeneration||bytes.Length>4*1024*1024)return;
                using var stream=new MemoryStream(bytes);var bmp=new BitmapImage();
                bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=320;bmp.StreamSource=stream;bmp.EndInit();bmp.Freeze();cover.Source=bmp;
            }catch{}
        };
        panel.Loaded+=async (_,_)=>{if(loaded||closed)return;loaded=true;await Load();};
        owner.Closed+=(_,_)=>{closed=true;lifetime.Cancel();};
        return panel;
    }

    private void ShowRemixSpotify(Window owner,RemixItem item)
    {
        bool track=ValidSpotifyTrack(item.spotify_url);
        string url=track?item.spotify_url!:SpotifyArtistUrl;
        string embed=track?url.Replace("/track/","/embed/track/"):SpotifyEmbedUrl;
        var window=new Window{Owner=owner,Title="Spotify · "+(track?item.title:"DJ RUSSO"),Width=460,Height=track?310:550,MinWidth=320,MinHeight=230,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Background=OpaquePanelBrush(),FontFamily=FontFamily};
        var dock=new DockPanel{Margin=new Thickness(12)};
        var open=ExtraAction(track?T2("Listen on Spotify","Ascolta su Spotify","Escuchar en Spotify","Écouter sur Spotify","Auf Spotify anhören"):T2("Find track on Spotify","Cerca brano su Spotify","Buscar canción en Spotify","Rechercher le titre sur Spotify","Titel auf Spotify suchen"),(_,_)=>OpenSocialBrowser(track?url:RemixSpotifySearch(item),SocialKind.Spotify));
        DockPanel.SetDock(open,Dock.Bottom);dock.Children.Add(open);
        var status=ExtraText(track?"Spotify":T2("Artist player · Individual track link not yet verified","Player artista · Link della singola traccia non ancora verificato","Reproductor del artista · Enlace pendiente de verificar","Lecteur artiste · Lien du titre non vérifié","Künstlerplayer · Titellink noch nicht geprüft"));
        DockPanel.SetDock(status,Dock.Top);dock.Children.Add(status);
        var web=new WebView2();dock.Children.Add(web);window.Content=dock;
        bool closed=false;
        window.Closed+=(_,_)=>{closed=true;try{web.Dispose();}catch{}};
        window.Loaded+=async (_,_)=>{
            try{
                var folder=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(PrefPath)!,"SpotifyWebView");
                var environment=await CoreWebView2Environment.CreateAsync(null,folder);
                if(closed)return;await web.EnsureCoreWebView2Async(environment);if(closed)return;
                var core=web.CoreWebView2;
                core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;
                core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
                core.NewWindowRequested+=(_,e)=>{e.Handled=true;OpenSocialBrowser(e.Uri,SocialKind.Spotify);};
                core.NavigationStarting+=(_,e)=>{if(e.Uri.StartsWith("https://open.spotify.com/embed/",StringComparison.Ordinal))return;e.Cancel=true;OpenSocialBrowser(e.Uri,SocialKind.Spotify);};
                core.IsDocumentPlayingAudioChanged+=(_,_)=>{if(!closed&&core.IsDocumentPlayingAudio){if(!startupFinished)FinishIntro(false);chipPlayer.Pause();chipTimer.Stop();chipPaused=true;SetChipPlaying(false);}};
                core.NavigationCompleted+=(_,e)=>{if(!closed&&!e.IsSuccess)status.Text=T2("Player unavailable. Open Spotify.","Player non disponibile. Apri Spotify.","Reproductor no disponible.","Lecteur indisponible.","Player nicht verfügbar.");};
                core.Navigate(embed);
            }catch{if(!closed)status.Text=T2("Player unavailable. Open Spotify.","Player non disponibile. Apri Spotify.","Reproductor no disponible.","Lecteur indisponible.","Player nicht verfügbar.");}
        };
        foreach(var social in socialPlayers.Values.ToArray())social.Close();
        window.ShowDialog();
    }
}
