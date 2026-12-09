using System;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private void PerformanceAnalyzer_Click(object sender,RoutedEventArgs e)
    {
        if(OperationBusy||HubPerformanceTrace.Auto)return;
        bool it=lang=="it";
        string L(string en,string italian)=>it?italian:en;
        const string title="DJ RUSSO HUB • Performance Analyzer";
        if(HubPerformanceTrace.Enabled){
            NeonDialog.Show(this,L("A diagnostic recording is already active. Use the analyzer window to finish and export it.","Una registrazione diagnostica è già attiva. Usa la finestra dell'Analyzer per terminarla ed esportarla."),title);
            return;
        }
        var body=new System.Windows.Controls.StackPanel();
        var dialog=ExtrasWindow(title,body);
        dialog.Width=740;dialog.Height=590;dialog.MinWidth=360;dialog.MinHeight=280;
        body.Children.Add(ExtraText(L("Diagnostics & bug reporting","Diagnostica e segnalazione bug"),true));
        body.Children.Add(ExtraText(L("The included analyzer restarts the HUB to capture startup and runtime performance. Choose a complete automatic check of startup, menus, scrolling and rendering, or reproduce a bug during normal use. At the end it creates a ZIP you can review and share manually.",
          "L'Analyzer incluso riavvia l'HUB per registrare avvio e prestazioni. Scegli il controllo automatico completo di avvio, menu, scorrimento e rendering oppure riproduci un bug durante l'uso normale. Alla fine crea uno ZIP che puoi controllare e inviare manualmente.")));
        var notice=new System.Windows.Controls.StackPanel();
        notice.Children.Add(ExtraText(L("Automatic analysis: HUB restarts & silent mode","Analisi automatica: riavvii HUB e modalità silenziosa"),true));
        notice.Children.Add(ExtraText(L("HUB opens and closes repeatedly. Do not interact with its windows: mouse and keyboard are locked during automatic tests. The Analyzer remains available. Audio is muted temporarily; validated graphics recommendations may be saved after a successful automatic analysis. Manual recording allows normal interaction.","L’HUB si apre, si chiude e si riavvia più volte. Non interagire con le sue finestre: mouse e tastiera sono bloccati durante i test automatici. L’Analyzer rimane utilizzabile. L’audio è temporaneamente in muto; dopo un’analisi automatica riuscita possono essere salvate le impostazioni grafiche ottimizzate. La registrazione manuale consente l’uso normale.")));
        body.Children.Add(ExtraCard(notice));
        var privacy=new System.Windows.Controls.StackPanel();
        privacy.Children.Add(ExtraText(L("Local diagnostics only","Diagnostica solo locale"),true));
        privacy.Children.Add(ExtraText(L("No automatic upload. The report contains technical timings, application error types and HUB component status. It does not record typed text, screenshots, audio, or personal files. Diagnostic mode adds a small measurement overhead.",
          "Nessun invio automatico. Il report contiene tempi tecnici, tipi di errore e stato dei componenti HUB. Non registra testo digitato, schermate, audio o file personali. La diagnostica aggiunge un piccolo carico di misurazione.")));
        body.Children.Add(ExtraCard(privacy));
        void Launch(string mode){
            if(OperationBusy)return;
            try{
                var analyzer=Path.Combine(AppContext.BaseDirectory,"DJRussoHubPerformanceAnalyzer.exe");
                if(!File.Exists(analyzer))throw new IOException(L("Analyzer component missing. Reinstall this HUB build.","Componente Analyzer mancante. Reinstalla questa versione dell'HUB."));
                var hub=Environment.ProcessPath??throw new InvalidOperationException(L("HUB executable unavailable.","Eseguibile HUB non disponibile."));
                var psi=new ProcessStartInfo(analyzer){UseShellExecute=false,WorkingDirectory=AppContext.BaseDirectory};
                psi.ArgumentList.Add("--hub");psi.ArgumentList.Add(hub);
                psi.ArgumentList.Add("--lang");psi.ArgumentList.Add(it?"it":"en");
                psi.ArgumentList.Add("--run");psi.ArgumentList.Add(mode);
                psi.ArgumentList.Add("--theme");psi.ArgumentList.Add(theme);
                psi.ArgumentList.Add("--motion");psi.ArgumentList.Add(GraphicsProfile==0?"off":"on");
                psi.ArgumentList.Add("--wait-pid");psi.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                using var launched=Process.Start(psi)??throw new InvalidOperationException(L("Unable to start the analyzer.","Impossibile avviare l'Analyzer."));
                dialog.Close();
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{allowExit=true;Application.Current.Shutdown();}));
            }catch(Exception ex){NeonDialog.Show(dialog,ex.Message,title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        }
        var actions=new System.Windows.Controls.StackPanel();
        actions.Children.Add(ExtraText(L("Complete automatic check","Controllo automatico completo"),true));
        actions.Children.Add(ExtraText(L("Startup A/B, dedicated mouse stress (nine stress comparisons, theme and graphics optimization), menus, CPU/GPU, memory and simulated package installation. No plugin changes. A validated graphics recommendation can be applied automatically after the full analysis, with a backup.","Confronto avvio A/B, stress dedicato del mouse (nove confronti di stress, temi e ottimizzazione grafica), menu, CPU/GPU, RAM e installazione simulata. Nessuna modifica ai plugin. Una configurazione grafica verificata può essere applicata automaticamente al termine dell’analisi completa, con backup.")));
        actions.Children.Add(ExtraAction(L("Run complete analysis","Avvia analisi completa"),"M2,10 H5 L8,3 L12,17 L15,10 H18",(_,_)=>Launch("auto")));
        actions.Children.Add(ExtraAction(L("Record lag / installation","Registra lag / installazione"),"M10,2 A8,8 0 1 1 9.99,2 M10,6 V11 M10,14 V15",(_,_)=>Launch("manual")));
        body.Children.Add(ExtraCard(actions));
        GlassModal.ShowDialog(dialog);
    }
}
