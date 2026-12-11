using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private record ReleaseNoteSection(string kind,string[][] lines);
    private record EvolutionReleaseNote(string id,string productId,string version,string date,string[] title,ReleaseNoteSection[] sections,string? build=null,string status="released");
    private static void ValidateReleaseNotes(List<EvolutionReleaseNote>? notes)
    {
        if(notes==null)return;
        if(notes.Count>150||notes.Select(n=>n.id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=notes.Count)throw new InvalidDataException("Invalid release note count or duplicate ID.");
        foreach(var n in notes){
            if(!SafeId(n.id)||!SafeId(n.productId)||!Version.TryParse(n.version,out _)||!DateTime.TryParseExact(n.date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)||n.title==null||n.title.Length!=5||n.title.Any(s=>!SafeText(s,120))||(n.build!=null&&!SafeText(n.build,40))||(n.status!="released"&&n.status!="preview")||n.sections==null||n.sections.Length<1||n.sections.Length>4||n.sections.Select(s=>s.kind).Distinct(StringComparer.Ordinal).Count()!=n.sections.Length)throw new InvalidDataException("Invalid release note.");
            foreach(var s in n.sections)if((s.kind!="new"&&s.kind!="improved"&&s.kind!="fixed"&&s.kind!="performance")||s.lines==null||s.lines.Length<1||s.lines.Length>12||s.lines.Any(l=>l==null||l.Length!=5||l.Any(t=>!SafeText(t,500))))throw new InvalidDataException("Invalid release note section.");
        }
    }
    private string NotesLabel=>T2("What's new","Novità e migliorie","Novedades y mejoras","Nouveautés et améliorations","Neuerungen und Verbesserungen");
    private const string NotesGlyph="M3,2 H15 L18,5 V18 H3 Z M6,7 H14 M6,11 H14 M6,15 H11";
    private IEnumerable<EvolutionReleaseNote> ReleaseNotesFor(string? productId)
    {
        var all=evolutionFeed?.releaseNotes??new List<EvolutionReleaseNote>();
        string? scope=productId==null?null:ModularReleaseFor(productId)?.productId??productId;
        return all.Where(n=>n.build==null&&!n.id.StartsWith("modular-",StringComparison.Ordinal)&&!n.id.StartsWith("hub-090-test",StringComparison.Ordinal)&&(HubBuildIdentity.IsTest||n.status=="released")).Where(n=>scope==null||n.productId==scope||n.productId==productId||(scope=="themes"&&evolutionFeed?.themes.Any(t=>t.id==n.productId)==true)).OrderByDescending(n=>n.date,StringComparer.Ordinal).ThenByDescending(n=>Version.Parse(n.version)).ThenByDescending(n=>n.build!=null&&int.TryParse(n.build.Replace("TEST ",""),out var build)?build:0).ThenByDescending(n=>n.id,StringComparer.Ordinal);
    }
    private string NoteProductName(string id)=>id=="hub"?"DJ RUSSO FX HUB":id=="themes"?T2("FL Studio themes","Temi FL Studio","Temas FL Studio","Thèmes FL Studio","FL-Studio-Themes"):id=="fx-shell"?"FX SHELL":plugins.FirstOrDefault(p=>p.id==id)?.name??evolutionFeed?.themes.FirstOrDefault(t=>t.id==id)?.name??id;
    private void RefreshProductReleaseNotes(string id)
    {
        if(ProductReleaseNotesButton==null)return;
        ProductReleaseNotesButton.Visibility=HubBuildIdentity.IsTest&&ReleaseNotesFor(id).Any()?Visibility.Visible:Visibility.Collapsed;
        ProductReleaseNotesButton.Content=NotesLabel;
        ApplyExtraActionIcon(ProductReleaseNotesButton,NotesGlyph);
        ProductReleaseNotesButton.ToolTip=NotesLabel;
    }
    private void ProductReleaseNotes_Click(object sender,RoutedEventArgs e)=>ShowReleaseNotes(selectedProductId);
    private Button MakeReleaseNotesButton(string? id,Window? parent=null)
        =>ExtraAction(NotesLabel,NotesGlyph,(_,_)=>ShowReleaseNotes(id,parent));
    private void ShowReleaseNotes(string? id,Window? parent=null)
    {
        if(!HubBuildIdentity.IsTest)return;
        var body=new StackPanel();
        var dialog=ExtrasWindow(NotesLabel+(id==null?"":" · "+NoteProductName(id)),body);
        if(parent!=null&&parent.IsLoaded)dialog.Owner=parent;
        body.Children.Add(ExtraText(id==null?T2("Release history","Storico aggiornamenti","Historial de versiones","Historique des versions","Versionsverlauf"):NoteProductName(id),true));
        var notes=ReleaseNotesFor(id).ToArray();
        if(notes.Length<=1){dialog.SizeToContent=SizeToContent.Height;dialog.MinHeight=220;dialog.MaxHeight=Math.Min(620,SystemParameters.WorkArea.Height*.80);}
        if(notes.Length==0)body.Children.Add(ExtraText(T2("No release notes available.","Nessun changelog disponibile.","No hay notas de versión.","Aucune note de version disponible.","Keine Versionshinweise verfügbar.")));
        foreach(var note in notes){
            var card=new StackPanel();
            if(!string.Equals(note.title[Index],NoteProductName(note.productId),StringComparison.OrdinalIgnoreCase))card.Children.Add(ExtraText(note.title[Index],true));
            var version=NoteProductName(note.productId)+" · v"+note.version+" · "+DateTime.ParseExact(note.date,"yyyy-MM-dd",CultureInfo.InvariantCulture).ToString("dd/MM/yyyy",CultureInfo.InvariantCulture);
            var versionLabel=ExtraText(version,true);versionLabel.FontSize=14;card.Children.Add(versionLabel);

            foreach(var section in note.sections){
                var label=section.kind switch{
                    "new"=>T2("New features","Novità","Novedades","Nouveautés","Neuerungen"),
                    "improved"=>T2("Improvements","Miglioramenti","Mejoras","Améliorations","Verbesserungen"),
                    "fixed"=>T2("Fixes","Correzioni","Correcciones","Correctifs","Korrekturen"),
                    _=>T2("Optimizations","Ottimizzazioni","Optimizaciones","Optimisations","Optimierungen")};
                var heading=ExtraText(label,true);heading.FontSize=14;heading.Margin=new Thickness(0,7,0,3);card.Children.Add(heading);
                foreach(var line in section.lines){var item=ExtraText("•  "+line[Index]);item.Margin=new Thickness(0,0,0,5);card.Children.Add(item);}
            }
            body.Children.Add(ExtraCard(card));
        }
        GlassModal.ShowDialog(dialog);
    }

    private readonly HashSet<string> bellSeenUnread=new(StringComparer.Ordinal);
    private bool bellInitialScan;
    private System.Windows.Threading.DispatcherTimer? bellReminder;
    private bool bellReminderHasUnread;
    private void AnimateNewNotifications(IEnumerable<EvolutionNews> news)
    {
        if(!HubBuildIdentity.IsTest||!IsLoaded||EvolutionBellIcon==null)return;
        var unread=news.Where(n=>!EvolutionIsRead(n.id)).Select(n=>n.id).ToArray();
        bool hasNew=!bellInitialScan?unread.Length>0:unread.Any(id=>!bellSeenUnread.Contains(id));
        bellInitialScan=true;
        foreach(var id in unread)bellSeenUnread.Add(id);
        bellReminderHasUnread=unread.Length>0;
        if(!bellReminderHasUnread){bellReminder?.Stop();StopBellSwing();return;}
        if(bellReminder==null){
            bellReminder=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
            bellReminder.Tick+=(_,_)=>{if(bellReminderHasUnread)SwingBell();else bellReminder.Stop();};
            Closed+=(_,_)=>{bellReminder.Stop();bellReminderHasUnread=false;StopBellSwing();};
        }
        if(!bellReminder.IsEnabled)bellReminder.Start();
        if(hasNew)SwingBell();
    }
    private void StopBellSwing(){
        if(EvolutionBellIcon?.RenderTransform is RotateTransform rotation)rotation.BeginAnimation(RotateTransform.AngleProperty,null);
    }
    private void SwingBell()
    {
        if(!bellReminderHasUnread||!IsVisible||!SystemParameters.ClientAreaAnimation||WindowState==WindowState.Minimized||GlassModal.IsBlurred(this)||evolutionPopup?.IsOpen==true)return;
        if(EvolutionBellIcon.RenderTransform is not RotateTransform rotation||rotation.IsFrozen){rotation=new RotateTransform();EvolutionBellIcon.RenderTransform=rotation;}
        var swing=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(850),FillBehavior=FillBehavior.Stop};
        var times=new[]{0,110,220,330,440,550,660,850};
        var angles=new[]{0d,-15,14,-10,8,-4,2,0};
        for(int i=0;i<times.Length;i++)swing.KeyFrames.Add(new EasingDoubleKeyFrame(angles[i],KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(times[i])),new SineEase{EasingMode=EasingMode.EaseInOut}));
        Timeline.SetDesiredFrameRate(swing,GraphicsProfile==2?60:30);
        rotation.BeginAnimation(RotateTransform.AngleProperty,swing,HandoffBehavior.SnapshotAndReplace);
    }
}
