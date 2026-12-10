using System.Windows;
using System.Windows.Media;
namespace DJRussoFXHub;
public partial class MainWindow{
    private void InitializeVectorChrome(){
        MinimizeWindowButton.Content=GlassModal.VectorGlyph("M3,9 H15",Brushes.White,18);
        GlassModal.StyleClose(CloseWindowButton,this);
        GlassModal.StyleClose(CloseScanButton,this);
        GlassModal.StyleClose(CloseSettingsButton,this);
        CloseScanButton.ToolTip=T2("Close","Chiudi","Cerrar","Fermer","Schließen");
        CloseSettingsButton.ToolTip=T2("Close","Chiudi","Cerrar","Fermer","Schließen");
        RefreshMaximizeGlyph();
    }
    private void RefreshMaximizeGlyph(){
        MaximizeWindowButton.Content=GlassModal.VectorGlyph(WindowState==WindowState.Maximized?"M3,6 H12 V15 H3 Z M6,3 H15 V12":"M3,3 H15 V15 H3 Z",Brushes.White,18);
    }
}
