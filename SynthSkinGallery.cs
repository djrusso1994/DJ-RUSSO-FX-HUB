using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using UI=System.Windows.Controls;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private sealed record SkinDefinition(string format,string id,string name,string version,string accent,string background,string header,string panel,string panelLower);
    private sealed record SkinCollection(int schemaVersion,string channel,SkinDefinition[] skins);
    private const string SkinCatalogUrl="https://raw.githubusercontent.com/djrusso1994/DJ-RUSSO-FX-HUB/test/evolution-45-synth-reference/content/synth-x/skins-test.json";
    private const int SkinCatalogLimit=65536;
    private static readonly HttpClient SkinHttp=new(){Timeout=TimeSpan.FromSeconds(8)};
    private static string SkinFolder=>Path.Combine(XpRoot,"Skins");
    private static string SkinCache=>Path.Combine(HubBuildIdentity.SettingsRoot,"SynthSkins");

    private static bool ValidSkin(SkinDefinition? s)
    {
        if(s==null||s.format!="SYNTH-X-SKIN/1"||s.id==null||!Regex.IsMatch(s.id,@"\Ahub-test-[a-z0-9-]{1,48}\z")||
           string.IsNullOrWhiteSpace(s.name)||s.name.Length>64||s.name.Any(char.IsControl)||
           s.version==null||!Regex.IsMatch(s.version,@"\A\d{1,5}\.\d{1,5}\.\d{1,5}\z"))return false;
        return new[]{s.accent,s.background,s.header,s.panel,s.panelLower}.All(c=>c!=null&&Regex.IsMatch(c,@"\Aff[0-9a-fA-F]{6}\z",RegexOptions.IgnoreCase));
    }
    private static SkinCollection ReadSkinCatalog(byte[] bytes)
    {
        if(bytes.Length>SkinCatalogLimit)throw new InvalidDataException("Skin catalog size");
        var c=JsonSerializer.Deserialize<SkinCollection>(bytes);
        if(c==null||c.schemaVersion!=1||c.channel!="test"||c.skins==null||c.skins.Length<1||c.skins.Length>48||
            c.skins.Any(s=>!ValidSkin(s))||c.skins.Select(s=>s.id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=c.skins.Length)
            throw new InvalidDataException("Skin catalog");
        return c;
    }
    private static void SafeSkinPath(string path)
    {
        for(string? p=Path.GetFullPath(path);p!=null;p=Path.GetDirectoryName(p))
            if(XpReparse(p))throw new IOException("Skin path is a reparse point");
    }
    private static void AtomicSkinWrite(string path,byte[] bytes,bool replace)
    {
        SafeSkinPath(path);
        string dir=Path.GetDirectoryName(path)!;Directory.CreateDirectory(dir);SafeSkinPath(path);
        string temp=Path.Combine(dir,"."+Guid.NewGuid().ToString("N")+".tmp");
        try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes);f.Flush(true);}SafeSkinPath(path);File.Move(temp,path,replace);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    private static SkinDefinition? InstalledSkin(string path)
    {
        SafeSkinPath(path);
        if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>16384)throw new InvalidDataException("Skin file size");
        var s=JsonSerializer.Deserialize<SkinDefinition>(File.ReadAllBytes(path));
        if(!ValidSkin(s)||s!.id+".sxskin"!=Path.GetFileName(path))throw new InvalidDataException("Unmanaged skin file");
        return s;
    }
    private static byte[] SkinBytes(SkinDefinition s)=>JsonSerializer.SerializeToUtf8Bytes(s,new JsonSerializerOptions{WriteIndented=true});
    private static void ArchiveSkin(string path,string id)
    {
        if(InstalledSkin(path)?.id!=id)throw new IOException("Skin ownership not verified");
        var backup=Path.Combine(XpRoot,"RemovedSkins",id+"-"+Guid.NewGuid().ToString("N")+".sxskin");
        SafeSkinPath(backup);Directory.CreateDirectory(Path.GetDirectoryName(backup)!);SafeSkinPath(backup);
        File.Move(path,backup);
    }
    private static async Task<SkinCollection> RefreshSkinCatalog(CancellationToken token)
    {
        using var response=await SkinHttp.GetAsync(SkinCatalogUrl,HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        await using var stream=await response.Content.ReadAsStreamAsync(token);
        using var data=new MemoryStream();var buffer=new byte[4096];
        while(true){int n=await stream.ReadAsync(buffer.AsMemory(),token);if(n==0)break;if(data.Length+n>SkinCatalogLimit)throw new InvalidDataException("Skin catalog size");data.Write(buffer,0,n);}
        var bytes=data.ToArray();var catalog=ReadSkinCatalog(bytes);
        AtomicSkinWrite(Path.Combine(SkinCache,"catalog.json"),bytes,true);
        return catalog;
    }
    private void BuildSynthSkinGallery(UI.StackPanel panel,Window win)
    {
        if(!HubBuildIdentity.IsTest)return;
        var hint=ExtraText(T2("Install in Synth X, save a portable file, or drag its preview into the VST. Reopen System > Themes to refresh the list.",
            "Installa in Synth X, salva il file portatile o trascina l’anteprima nel VST. Riapri Sistema > Temi per aggiornare la lista.",
            "Instala en Synth X, guarda el archivo o arrastra la vista previa al VST. Reabre Sistema > Temas.",
            "Installez dans Synth X, enregistrez le fichier ou glissez l’aperçu dans le VST. Rouvrez Système > Thèmes.",
            "In Synth X installieren, Datei speichern oder Vorschau ins VST ziehen. System > Themes erneut öffnen."));
        panel.Children.Add(hint);
        var status=ExtraText("");
        var toolbar=new UI.DockPanel();panel.Children.Add(toolbar);
        var folder=ExtraAction(T2("Open folder","Apri cartella","Abrir carpeta","Ouvrir dossier","Ordner öffnen"),"M2,5 H8 L10,7 H18 V17 H2 Z",(_,_)=>{
            try{SafeSkinPath(SkinFolder);Directory.CreateDirectory(SkinFolder);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SkinFolder){UseShellExecute=true});}catch(Exception ex){status.Text=ex.Message;}
        });
        UI.DockPanel.SetDock(folder,UI.Dock.Right);toolbar.Children.Add(folder);toolbar.Children.Add(status);
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};panel.Children.Add(grid);
        panel.SizeChanged+=(_,_)=>{int cols=panel.ActualWidth>=720?3:panel.ActualWidth>=460?2:1;if(grid.Columns!=cols)grid.Columns=cols;};
        var installedRefresh=new System.Collections.Generic.List<Action>();
        void Render(SkinCollection c)
        {
            grid.Children.Clear();installedRefresh.Clear();
            foreach(var s in c.skins)
            {
                var body=new UI.StackPanel();
                var preview=new UI.Image{Source=SkinPreview(s.accent,s.background,s.header,s.panel,s.panelLower),Height=100,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,0,4),Cursor=System.Windows.Input.Cursors.Hand};
                preview.ToolTip=T2("Drag into Synth X","Trascina in Synth X","Arrastra a Synth X","Glisser dans Synth X","In Synth X ziehen");
                Point? start=null;
                preview.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(preview);
                preview.MouseLeave+=(_,_)=>{if(System.Windows.Input.Mouse.LeftButton!=System.Windows.Input.MouseButtonState.Pressed)start=null;};
                preview.PreviewMouseMove+=(_,e)=>{
                    if(e.LeftButton!=System.Windows.Input.MouseButtonState.Pressed){start=null;return;}
                    if(start is not Point p)return;var q=e.GetPosition(preview);
                    if(Math.Abs(p.X-q.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(p.Y-q.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                    start=null;
                    try{var file=Path.Combine(SkinCache,"Exports",s.id+".sxskin");AtomicSkinWrite(file,SkinBytes(s),true);
                        DragDrop.DoDragDrop(preview,new System.Windows.DataObject(System.Windows.DataFormats.FileDrop,new[]{file}),DragDropEffects.Copy);}
                    catch(Exception ex){status.Text=ex.Message;}
                };
                body.Children.Add(preview);
                var title=ExtraText(s.name,true);title.FontSize=13;title.Margin=new Thickness(0,0,0,2);body.Children.Add(title);
                var state=ExtraText("");state.FontSize=11;state.Margin=new Thickness(0,0,0,5);body.Children.Add(state);
                string target=Path.Combine(SkinFolder,s.id+".sxskin");
                var install=ExtraAction("","M10,2 V13 M5,8 L10,13 L15,8 M3,15 V18 H17 V15",(_,_)=>{});
                install.Margin=new Thickness(0,0,0,4);install.Height=32;body.Children.Add(install);
                var bottom=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};body.Children.Add(bottom);
                var save=ExtraAction(T2("Save","Salva","Guardar","Enregistrer","Speichern"),"M3,2 H15 L18,5 V18 H2 V2 Z M6,2 V8 H14 V2 M6,12 H14 V18",(_,_)=>{
                    var dlg=new Microsoft.Win32.SaveFileDialog{FileName=s.id+".sxskin",Filter="Synth X skin (*.sxskin)|*.sxskin",AddExtension=true,DefaultExt=".sxskin",OverwritePrompt=true};
                    if(dlg.ShowDialog(win)==true)try{AtomicSkinWrite(dlg.FileName,SkinBytes(s),true);status.Text=T2("Skin saved","Skin salvata","Tema guardado","Thème enregistré","Skin gespeichert");}catch(Exception ex){status.Text=ex.Message;}
                });
                var remove=ExtraAction(T2("Remove","Rimuovi","Quitar","Retirer","Entfernen"),"M3,5 H17 M7,5 V3 H13 V5 M5,5 L6,18 H14 L15,5",(_,_)=>{});
                save.Margin=new Thickness(0,0,2,0);remove.Margin=new Thickness(2,0,0,0);save.Height=30;remove.Height=30;save.FontSize=11;remove.FontSize=11;bottom.Children.Add(save);bottom.Children.Add(remove);
                void Refresh()
                {
                    try {
                        var local=InstalledSkin(target);
                        bool newer=local!=null&&Version.Parse(local.version)>Version.Parse(s.version);
                        bool current=local==s||newer;
                        install.IsEnabled=!current;remove.IsEnabled=local!=null;
                        install.Content=current?T2("Installed","Installata","Instalado","Installé","Installiert"):local==null?T2("Install","Installa","Instalar","Installer","Installieren"):T2("Update","Aggiorna","Actualizar","Mettre à jour","Aktualisieren");
                        state.Text="v"+(local?.version??s.version)+(local!=null?"  ·  ✓":"");
                    }catch(Exception){install.IsEnabled=false;remove.IsEnabled=false;state.Text=T2("Unmanaged file","File non gestito","Archivo no gestionado","Fichier non géré","Nicht verwaltete Datei");}
                }
                installedRefresh.Add(Refresh);Refresh();
                install.Click+=(_,_)=>{
                    try{
                        var current=InstalledSkin(target);if(current==s||(current!=null&&Version.Parse(current.version)>Version.Parse(s.version)))return;
                        if(current!=null){
                            if(NeonDialog.Show(win,T2("Update this skin? The previous file will be backed up.","Aggiornare la skin? La precedente verrà salvata.","¿Actualizar? Se guardará una copia.","Mettre à jour ? Une copie sera conservée.","Aktualisieren? Eine Kopie wird gesichert."),s.name,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                            var backup=Path.Combine(XpRoot,"RemovedSkins",s.id+"-"+Guid.NewGuid().ToString("N")+".sxskin");SafeSkinPath(backup);Directory.CreateDirectory(Path.GetDirectoryName(backup)!);SafeSkinPath(backup);File.Copy(target,backup);
                        }
                        AtomicSkinWrite(target,SkinBytes(s),current!=null);status.Text=s.name+"  ✓";
                    }catch(Exception ex){status.Text=ex.Message;}finally{Refresh();}
                };
                remove.Click+=(_,_)=>{
                    if(NeonDialog.Show(win,T2("Archive this skin? Select another theme in Synth X first.","Archiviare la skin? Seleziona prima un altro tema in Synth X.","¿Archivar? Elige otro tema primero.","Archiver ? Choisissez un autre thème.","Archivieren? Zuerst anderes Theme auswählen."),s.name,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                    try{ArchiveSkin(target,s.id);status.Text=s.name+"  ✓";}catch(Exception ex){status.Text=ex.Message;}finally{Refresh();}
                };
                var card=ExtraCard(body);card.Padding=new Thickness(8);card.Margin=new Thickness(3);grid.Children.Add(card);
            }
        }
        try{
            using var embedded=typeof(MainWindow).Assembly.GetManifestResourceStream("DJRusso.SynthSkins.Test.json")??throw new InvalidDataException("Embedded skin catalog");
            using var mem=new MemoryStream();embedded.CopyTo(mem);var c=ReadSkinCatalog(mem.ToArray());
            try{var cache=Path.Combine(SkinCache,"catalog.json");SafeSkinPath(cache);if(File.Exists(cache)&&new FileInfo(cache).Length<=SkinCatalogLimit)c=ReadSkinCatalog(File.ReadAllBytes(cache));}catch(Exception){}
            Render(c);
        }catch(Exception ex){status.Text=ex.Message;}
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        timer.Tick+=(_,_)=>{if(panel.IsVisible)foreach(var refresh in installedRefresh)refresh();};
        var cts=new CancellationTokenSource();
        win.Closed+=(_,_)=>{timer.Stop();cts.Cancel();cts.Dispose();};
        win.Loaded+=async (_,_)=>{
            timer.Start();var token=cts.Token;
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(8));
            try{var c=await RefreshSkinCatalog(deadline.Token);if(!token.IsCancellationRequested)Render(c);}
            catch(Exception){/* Keep verified last-known catalog or embedded offline collection. */}
        };
    }
}
