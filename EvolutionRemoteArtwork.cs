using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private record ThemeAsset(string sha256,long sizeBytes);
    private record ThemeArtwork(ThemeAsset wallpaper,ThemeAsset preview);
    private const string ArtworkBase="https://raw.githubusercontent.com/djrusso1994/DJ-RUSSO-FX-HUB/develop/v0.8.50-content-manager/content/theme-assets/";
    private static readonly HttpClient ArtworkHttp=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(60)};
    private static bool ValidThemeAsset(ThemeAsset? a)=>a!=null&&a.sizeBytes>0&&a.sizeBytes<=24*1024*1024&&a.sha256!=null&&Regex.IsMatch(a.sha256,@"\A[a-f0-9]{64}\z");
    private static bool ValidThemeArtwork(ThemeArtwork? a)=>a==null||(ValidThemeAsset(a.wallpaper)&&ValidThemeAsset(a.preview)&&a.preview.sizeBytes<=2*1024*1024);
    private string ArtworkCache=>Path.Combine(HubBuildIdentity.SettingsRoot,"theme-artwork-cache");
    private static bool IsOriginalTheme(EvolutionTheme t)=>t.id=="neon-ghost";

    private async Task<string> GetThemeAssetAsync(ThemeAsset asset,bool preview)
    {
        if(!ValidThemeAsset(asset))throw new InvalidDataException("Invalid artwork descriptor.");
        string folder=ArtworkCache,path=Path.Combine(folder,asset.sha256+".jpg");
        if(!NoReparse(folder)||!NoReparse(path))throw new IOException("Unsafe artwork cache.");
        Directory.CreateDirectory(folder);
        bool Valid(string p)=>File.Exists(p)&&NoReparse(p)&&new FileInfo(p).Length==asset.sizeBytes&&string.Equals(HashThemeFile(p),asset.sha256,StringComparison.OrdinalIgnoreCase);
        if(await Task.Run(()=>Valid(path)))return path;
        string temporary=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try{
            using var response=await ArtworkHttp.GetAsync(ArtworkBase+asset.sha256+".jpg",HttpCompletionOption.ResponseHeadersRead,timeout.Token);
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength is long length&&length!=asset.sizeBytes)throw new InvalidDataException("Artwork size mismatch.");
            await using(var input=await response.Content.ReadAsStreamAsync(timeout.Token))
            await using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
                var buffer=new byte[65536];long total=0;
                while(true){int read=await input.ReadAsync(buffer.AsMemory(),timeout.Token);if(read==0)break;total+=read;if(total>asset.sizeBytes)throw new InvalidDataException("Artwork exceeds declared size.");await output.WriteAsync(buffer.AsMemory(0,read),timeout.Token);}
                if(total!=asset.sizeBytes)throw new InvalidDataException("Incomplete artwork.");
            }
            if(!await Task.Run(()=>Valid(temporary)))throw new InvalidDataException("Artwork SHA-256 mismatch.");
            using(var stream=File.OpenRead(temporary)){
                var decoder=new JpegBitmapDecoder(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                var frame=decoder.Frames[0];
                if(frame.PixelWidth!=(preview?640:3840)||frame.PixelHeight!=(preview?360:2160))throw new InvalidDataException("Unexpected artwork dimensions.");
            }
            if(!NoReparse(path))throw new IOException("Unsafe artwork cache destination.");
            File.Move(temporary,path,true);return path;
        }finally{try{if(File.Exists(temporary))File.Delete(temporary);}catch{}}
    }
    private BitmapSource? LocalThemePreview(EvolutionTheme t)=>IsOriginalTheme(t)?ExtrasWallpaperPreview() as BitmapSource:RenderEvolutionArtwork(t,320,180);
    private Image ThemeCardImage(EvolutionTheme t)
    {
        var image=new Image{Height=110,Stretch=Stretch.Uniform,Margin=new Thickness(0,2,0,6)};
        var artwork=t.artwork;if(artwork==null){image.Source=LocalThemePreview(t);return image;}
        image.ToolTip=T2("Loading preview…","Caricamento anteprima…","Cargando vista previa…","Chargement de l’aperçu…","Vorschau wird geladen…");
        image.Loaded+=async (_,_)=>{
            if(image.Source!=null)return;
            try{
                var path=await GetThemeAssetAsync(artwork.preview,true);
                using var stream=File.OpenRead(path);
                var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
                image.Source=bitmap;image.ToolTip=null;
            }catch(Exception ex){
                image.ToolTip=T2("Preview unavailable; connect to the internet to download.","Anteprima non disponibile; connettiti a Internet per scaricarla.","Vista previa no disponible; conecta a Internet.","Aperçu indisponible ; connectez-vous à Internet.","Vorschau nicht verfügbar; Internetverbindung erforderlich.");
                HubPerformanceTrace.Error("evolution.artwork.preview",ex);
            }
        };
        return image;
    }
    private async Task<(string? wallpaper,string? preview)> PrepareThemeArtworkAsync(EvolutionTheme t)
    {
        if(t.artwork is not { } artwork)return (null,null);
        var wallpaper=await GetThemeAssetAsync(artwork.wallpaper,false);
        var preview=await GetThemeAssetAsync(artwork.preview,true);
        return (wallpaper,preview);
    }
    private void WriteThemeArtwork(EvolutionTheme t,Stream output,int width,int height,string? remotePath)
    {
        if(remotePath!=null){using var source=File.OpenRead(remotePath);source.CopyTo(output);return;}
        if(t.artwork!=null)throw new IOException("Verified remote artwork is unavailable.");
        if(IsOriginalTheme(t))RenderNeonWallpaper(output,width,height);
        else WriteEvolutionArtwork(t,output,width,height);
    }
}
