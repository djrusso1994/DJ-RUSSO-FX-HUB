using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
namespace DJRussoFXHub;
public partial class MainWindow{
    private static bool ValidEvolutionAction(string? action)=>action=="guide"||action=="themes"||action!=null&&new[]{"product:","remix:","extra:"}.Any(prefix=>action.StartsWith(prefix,StringComparison.Ordinal)&&SafeId(action.Substring(prefix.Length)));
    private static void ValidateRemoteExtras(List<EvolutionExtra>? extras){
        if(extras==null)return;
        if(extras.Count>100||extras.Select(e=>e.id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=extras.Count)throw new InvalidDataException("Invalid extras catalog.");
        foreach(var e in extras){
            if(!SafeId(e.id)||e.category is not ("preset" or "sample" or "template")||!Version.TryParse(e.version,out _)||e.title==null||e.title.Length!=5||e.title.Any(s=>!SafeText(s,120))||e.description==null||e.description.Length!=5||e.description.Any(s=>!SafeText(s,1000))||e.bytes<=0||e.bytes>8L*1024*1024*1024||e.sha256==null||!System.Text.RegularExpressions.Regex.IsMatch(e.sha256,@"\A[0-9a-fA-F]{64}\z")||!Uri.TryCreate(e.url,UriKind.Absolute,out var uri)||!e.url.StartsWith("https://github.com/djrusso1994/DJ-RUSSO-FX-HUB/releases/download/",StringComparison.Ordinal)||uri.Query.Length!=0||uri.Fragment.Length!=0||!uri.AbsolutePath.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid remote extra.");
        }
    }
    private string[] UpdateNewsText(string id,string version,string change){
        var prefix=new[]{"Update available · ","Aggiornamento disponibile · ","Actualización disponible · ","Mise à jour disponible · ","Update verfügbar · "};
        var note=ReleaseNotesFor(id).FirstOrDefault(n=>n.version==version);
        return Enumerable.Range(0,5).Select(i=>prefix[i]+change+(note==null?"":"\n"+string.Join("\n",note.sections.SelectMany(s=>s.lines).Take(3).Select(line=>"• "+line[i])))).ToArray();
    }
    private RemixItem[] liveRemixItems=Array.Empty<RemixItem>();
    private Dictionary<string,string>? remixBaseline;
    private string RemixBaselineFile=>Path.Combine(HubBuildIdentity.SettingsRoot,"remix-news-baseline.json");
    private async Task RefreshRemixNewsAsync(){
        try{
            if(remixBaseline==null){
                try{remixBaseline=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(RemixBaselineFile));}catch{}
                if(remixBaseline==null)try{var old=ParseRemixCatalog(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(PrefPath)!,"remix-catalog.json")));remixBaseline=old.ToDictionary(x=>x.id,x=>x.sha256,StringComparer.Ordinal);}catch{}
            }
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var response=await RemixHttp.GetAsync(RemixCatalogUrl+"?v="+DateTimeOffset.UtcNow.ToUnixTimeSeconds()/60,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
            response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>1048576)throw new InvalidDataException("Remix catalog too large.");
            await using var stream=await response.Content.ReadAsStreamAsync(timeout.Token);using var memory=new MemoryStream();var buffer=new byte[8192];
            while(true){int n=await stream.ReadAsync(buffer.AsMemory(),timeout.Token);if(n==0)break;if(memory.Length+n>1048576)throw new InvalidDataException("Remix catalog too large.");memory.Write(buffer,0,n);}
            var items=await Task.Run(()=>ParseRemixCatalog(memory.ToArray()));
            if(remixBaseline==null)remixBaseline=items.ToDictionary(x=>x.id,x=>x.sha256,StringComparer.Ordinal);
            Directory.CreateDirectory(HubBuildIdentity.SettingsRoot);
            if(!File.Exists(RemixBaselineFile))File.WriteAllText(RemixBaselineFile,JsonSerializer.Serialize(remixBaseline));
            liveRemixItems=items;
        }catch(Exception ex){HubPerformanceTrace.Error("remix.news.refresh",ex);}
    }
    private static IEnumerable<EvolutionNews> BuildRemixNews(IEnumerable<RemixItem> items,Dictionary<string,string>? baseline){
        if(baseline==null)yield break;
        foreach(var r in items){
            bool known=baseline.TryGetValue(r.id,out var hash);
            if(known&&string.Equals(hash,r.sha256,StringComparison.OrdinalIgnoreCase))continue;
            yield return new EvolutionNews("remix-"+r.id+"@"+r.sha256.ToLowerInvariant(),"remix:"+r.id,Enumerable.Repeat(r.title,5).ToArray(),known?new[]{"Remix pack updated","Remix pack aggiornato","Pack remix actualizado","Pack remix mis à jour","Remix-Pack aktualisiert"}:new[]{"New official remix pack","Nuovo remix pack ufficiale","Nuevo pack remix oficial","Nouveau pack remix officiel","Neuer offizieller Remix-Pack"});
        }
    }
    private static IEnumerable<EvolutionNews> BuildExtraNews(IEnumerable<EvolutionExtra> extras)=>extras.Select(extra=>new EvolutionNews("extra-"+extra.id+"@"+extra.version,"extra:"+extra.id,extra.title.Select(s=>s+" · v"+extra.version).ToArray(),extra.description));
    internal static void VerifyContentRefreshFixture(){
        var path=Path.Combine(AppContext.BaseDirectory,"evolution-content.json");
        var initial=ParseEvolutionFeed(File.ReadAllText(path));
        var fixture=new EvolutionExtra("fixture-preset","preset","1.0",Enumerable.Repeat("Fixture",5).ToArray(),Enumerable.Repeat("Fixture description",5).ToArray(),"https://github.com/djrusso1994/DJ-RUSSO-FX-HUB/releases/download/fixture/preset.zip",100,new string('a',64));
        var next=initial with {revision=initial.revision+1,extras=new List<EvolutionExtra>{fixture}};
        var parsed=ParseEvolutionFeed(JsonSerializer.Serialize(next));
        if(parsed.revision<=initial.revision||parsed.extras==null||BuildExtraNews(parsed.extras).Single().action!="extra:fixture-preset")throw new InvalidDataException("Remote preset fixture failed.");
        var updated=fixture with {version="1.1"};
        if(BuildExtraNews(new[]{updated}).Single().id==BuildExtraNews(new[]{fixture}).Single().id)throw new InvalidDataException("Extra version identity failed.");
        var invalid=next with {extras=new List<EvolutionExtra>{fixture with {url="http://example.org/a.zip"}}};
        bool rejected=false;try{ParseEvolutionFeed(JsonSerializer.Serialize(invalid));}catch(InvalidDataException){rejected=true;}if(!rejected)throw new InvalidDataException("Unsafe extra accepted.");
        RemixItem Make(string id,char hash)=>new(id,id,"DJ Russo",id+".zip",100,new string(hash,64),128,1,1,RemixReleaseBase+"fixture/"+id+".jpg",RemixReleaseBase+"fixture/"+id+".zip",null,null);
        var existing=Make("fixture-old",'a');var added=Make("fixture-new",'b');var changed=Make("fixture-old",'c');
        var baseline=new Dictionary<string,string>{{existing.id,existing.sha256}};
        if(BuildRemixNews(new[]{existing},baseline).Any())throw new InvalidDataException("Existing remix notified again.");
        var news=BuildRemixNews(new[]{changed,added},baseline).ToArray();
        if(news.Length!=2||news.Select(n=>n.id).Distinct().Count()!=2||!news.Any(n=>n.action=="remix:fixture-new")||!news.Select(n=>n.id).SequenceEqual(BuildRemixNews(new[]{changed,added},baseline).Select(n=>n.id)))throw new InvalidDataException("Remix notification fixture failed.");
    }
    private bool HasRemoteExtras(string category)=>evolutionFeed?.extras?.Any(e=>e.category==category)==true;
    private FrameworkElement BuildRemoteExtras(string category,Window owner,string? target){
        var stack=new StackPanel();
        foreach(var e in (evolutionFeed?.extras??new List<EvolutionExtra>()).Where(e=>e.category==category).OrderByDescending(e=>e.id==target)){
            var body=new StackPanel();
            body.Children.Add(ExtraText(e.title[Index]+" · v"+e.version,true));
            body.Children.Add(ExtraText(e.description[Index]));
            body.Children.Add(ExtraText(FormatTransferSize(e.bytes)));
            var button=ExtraAction(T2("Save ZIP","Salva ZIP","Guardar ZIP","Enregistrer ZIP","ZIP speichern"),"M10,2 V13 M5,8 L10,13 L15,8 M3,13 V18 H17 V13",(_,_)=>{});
            body.Children.Add(button);
            var status=ExtraText("");body.Children.Add(status);
            button.Click+=async (_,_)=>{
                var picker=new Microsoft.Win32.SaveFileDialog{FileName=e.id+"-"+e.version+".zip",Filter="ZIP (*.zip)|*.zip",OverwritePrompt=true,AddExtension=true};
                if(picker.ShowDialog(owner)!=true)return;
                button.IsEnabled=false;
                string temp=picker.FileName+"."+Guid.NewGuid().ToString("N")+".partial";
                using var lifetime=new CancellationTokenSource();EventHandler closed=(_,_)=>lifetime.Cancel();owner.Closed+=closed;
                try{
                    using var http=new HttpClient{Timeout=TimeSpan.FromHours(2)};
                    using var response=await http.GetAsync(e.url,HttpCompletionOption.ResponseHeadersRead,lifetime.Token);response.EnsureSuccessStatusCode();
                    await using(var input=await response.Content.ReadAsStreamAsync(lifetime.Token))
                    await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
                        byte[] buffer=new byte[65536];long done=0;int last=-1;
                        while(true){int n=await input.ReadAsync(buffer.AsMemory(),lifetime.Token);if(n==0)break;done+=n;if(done>e.bytes)throw new IOException("Size mismatch");await output.WriteAsync(buffer.AsMemory(0,n),lifetime.Token);int percent=(int)(100d*done/e.bytes);if(percent!=last){last=percent;status.Text=percent+"%";}}
                        if(done!=e.bytes)throw new IOException("Size mismatch");
                    }
                    var sha=await Task.Run(()=>HashThemeFile(temp),lifetime.Token);if(!string.Equals(sha,e.sha256,StringComparison.OrdinalIgnoreCase))throw new IOException("SHA-256 mismatch");
                    File.Move(temp,picker.FileName,true);status.Text=T2("Verified download","Download verificato","Descarga verificada","Téléchargement vérifié","Download geprüft");
                }catch(OperationCanceledException){}catch(Exception ex){status.Text=T2("Download failed","Download non riuscito","Descarga fallida","Échec du téléchargement","Download fehlgeschlagen");HubPerformanceTrace.Error("extra.download",ex);}
                finally{owner.Closed-=closed;try{File.Delete(temp);}catch{}button.IsEnabled=true;}
            };
            var card=ExtraCard(body);if(e.id==target){card.BorderBrush=(System.Windows.Media.Brush)FindResource("SecondaryBrush");card.BorderThickness=new Thickness(2);}stack.Children.Add(card);
        }
        return stack;
    }
}
