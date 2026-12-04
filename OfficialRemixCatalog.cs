using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace DJRussoFXHub;
public partial class MainWindow
{
    // Catalog metadata from the supplied original remix archives.
    // No unverified track identifiers or download endpoints are published.
    private FrameworkElement BuildOfficialRemixCatalog()
    {
        var panel=new StackPanel();
        panel.Children.Add(ExtraText("DJ RUSSO · OFFICIAL REMIX PACKS",true));
        panel.Children.Add(ExtraText(T2("9 original remix packs. ZIP downloads and individual Spotify players are being prepared.","9 remix pack originali. Download ZIP e player Spotify individuali in preparazione.","9 packs originales. Descargas ZIP y reproductores Spotify en preparación.","9 packs originaux. Téléchargements ZIP et lecteurs Spotify en préparation.","9 Original-Packs. ZIP-Downloads und Spotify-Player in Vorbereitung.")));
        var items=new[]{
          ("All Right In The Summer (feat. Martina Dogà)",70220657L,3,8),
          ("Alone With You",31813233L,6,8),
          ("Bye (feat. Martina Dogà)",24355466L,1,6),
          ("Caro Nonno (feat. Martina Dogà)",30736478L,1,13),
          ("Change Your Life (feat. Martina Dogà)",140858755L,6,6),
          ("Northern Lights (feat. Martina Dogà)",36817810L,5,8),
          ("Ok (feat. Mr Emme & Silvius)",10650838L,5,13),
          ("T.V.B",684702L,0,3),
          ("The Friend (feat. TezixZ) [Reloaded]",5599454L,0,4)
        };
        foreach(var item in items)
        {
            var card=new StackPanel();
            card.Children.Add(ExtraText(item.Item1,true));
            card.Children.Add(ExtraText($"ZIP · {item.Item2/1048576d:F1} MiB · {item.Item3} WAV · {item.Item4} MIDI"));
            card.Children.Add(ExtraText(T2("Download coming soon","Download in arrivo","Descarga próximamente","Téléchargement bientôt","Download folgt")));
            panel.Children.Add(ExtraCard(card));
        }
        panel.Children.Add(ExtraAction(T2("DJ RUSSO on Spotify","DJ RUSSO su Spotify","DJ RUSSO en Spotify","DJ RUSSO sur Spotify","DJ RUSSO auf Spotify"),(_,_)=>{
            try{Process.Start(new ProcessStartInfo("https://open.spotify.com/artist/28SM1PdeOuqBvbv9VMPg8S"){UseShellExecute=true});}
            catch(Exception ex){NeonDialog.Show(this,ex.Message,"Spotify");}
        }));
        return panel;
    }
}
