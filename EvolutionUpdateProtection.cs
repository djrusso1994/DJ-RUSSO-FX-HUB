using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private ModularPackageService.RunningPackageTarget ProtectionTarget(ModularPackageService.Release r)
        =>new(ManagedPackageFolder(r),r.executable,r.kind);
    private ModularPackageService.RunningPackageTarget VocalProtectionTarget()
        =>new(VocalPreview.ManagedFolder,VocalPreview.Executable,"standalone");
    private string ProtectionMessage(string[] running)=>T2(
        "Save any open projects and close the programs listed below before continuing. The HUB will check automatically; it will never force a program to close.",
        "Salva eventuali progetti aperti e chiudi i programmi indicati prima di continuare. L’HUB verificherà automaticamente la chiusura, senza forzare l’arresto di alcun programma.",
        "Guarda los proyectos abiertos y cierra los programas indicados. El HUB comprobará el cierre automáticamente; nunca forzará el cierre.",
        "Enregistrez les projets ouverts et fermez les programmes indiqués. Le HUB vérifiera automatiquement leur fermeture, sans jamais la forcer.",
        "Offene Projekte speichern und die aufgeführten Programme schließen. Der HUB prüft automatisch und erzwingt niemals das Beenden.")
        +"\n\n"+string.Join("\n",running);
    private string ProtectionCaption=>T2("Programs in use","Programmi in esecuzione","Programas en uso","Programmes en cours","Programme in Verwendung");
    private string ProtectionError(Exception ex)=>ex is ModularPackageService.PackageInUseException blocked?ProtectionMessage(blocked.Programs):ex.Message;

    private bool WaitForPackageClosure(params ModularPackageService.RunningPackageTarget[] targets){
        string[] running=ModularPackageService.RunningPrograms(targets);
        while(running.Length>0){
            if(NeonDialog.Show(this,ProtectionMessage(running),ProtectionCaption,MessageBoxButton.OKCancel,MessageBoxImage.Warning,
                readyCheck:()=>ModularPackageService.RunningPrograms(targets).Length==0)!=MessageBoxResult.OK)return false;
            running=ModularPackageService.RunningPrograms(targets);
        }
        return true;
    }
}
