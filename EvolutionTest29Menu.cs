using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DJRussoFXHub;
public partial class MainWindow{
    private void StyleNeonContextMenu(ContextMenu menu){
        menu.Style=(Style)FindResource("NeonContextMenu");
        menu.ItemContainerStyle=(Style)FindResource("NeonContextItem");
        void Apply(){
            foreach(var key in new[]{"ComboSurfaceBrush","ComboTextBrush","ComboBorderBrush","ComboHoverBrush","SecondaryBrush"})menu.Resources[key]=FindResource(key);
            foreach(var entry in menu.Items)if(entry is MenuItem item){
                item.Style=(Style)FindResource("NeonContextItem");
                if(item.Icon==null)item.Icon=GlassModal.VectorGlyph("M5,3 L13,10 L5,17",(Brush)FindResource("SecondaryBrush"),13);
            }
        }
        Apply();menu.Opened+=(_,_)=>Apply();
    }
}
