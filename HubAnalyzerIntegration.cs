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
        dialog.Width=690;dialog.Height=510;
        body.Children.Add(ExtraText(L("Diagnostics & bug reporting","Diagnostica e segnalazione bug"),true));
        body.Children.Add(ExtraText(L("The included analyzer restarts the HUB to capture startup and runtime performance. Choose automatic startup tests or reproduce a bug during normal use. At the end it creates a ZIP you can review and share manually.",
          "L'Analyzer incluso riavvia l'HUB per registrare avvio e prestazioni. Scegli i test automatici oppure riproduci un bug durante l'uso normale. Alla fine crea uno ZIP che puoi controllare e inviare manualmente.")));
        var privacy=new System.Windows.Controls.StackPanel();
        privacy.Children.Add(ExtraText(L("Local diagnostics only","Diagnostica solo locale"),true));
        privacy.Children.Add(ExtraText(L("No automatic upload. The report contains technical timings, application error types and HUB component status. It does not record typed text, screenshots, audio, or personal files. Diagnostic mode adds a small measurement overhead.",
          "Nessun invio automatico. Il report contiene tempi tecnici, tipi di errore e stato dei componenti HUB. Non registra testo digitato, schermate, audio o file personali. La diagnostica aggiunge un piccolo carico di misurazione.")));
        body.Children.Add(ExtraCard(privacy));
        body.Children.Add(ExtraAction(L("Launch analyzer and restart HUB","Avvia Analyzer e riavvia HUB"),"M2,14 H5 L8,5 L12,17 L15,9 H18",(_,_)=>{
            if(OperationBusy)return;
            try{
                var analyzer=Path.Combine(AppContext.BaseDirectory,"DJRussoHubPerformanceAnalyzer.exe");
                if(!File.Exists(analyzer))throw new IOException(L("Analyzer component missing. Reinstall this HUB build.","Componente Analyzer mancante. Reinstalla questa versione dell'HUB."));
                var hub=Environment.ProcessPath??throw new InvalidOperationException(L("HUB executable unavailable.","Eseguibile HUB non disponibile."));
                var psi=new ProcessStartInfo(analyzer){UseShellExecute=false,WorkingDirectory=AppContext.BaseDirectory};
                psi.ArgumentList.Add("--hub");psi.ArgumentList.Add(hub);
                psi.ArgumentList.Add("--lang");psi.ArgumentList.Add(it?"it":"en");
                psi.ArgumentList.Add("--wait-pid");psi.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                using var launched=Process.Start(psi)??throw new InvalidOperationException(L("Unable to start the analyzer.","Impossibile avviare l'Analyzer."));
                dialog.Close();
                Dispatcher.BeginInvoke(new Action(()=>{allowExit=true;Close();}));
            }catch(Exception ex){NeonDialog.Show(dialog,ex.Message,title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        }));
        GlassModal.ShowDialog(dialog);
    }
}
