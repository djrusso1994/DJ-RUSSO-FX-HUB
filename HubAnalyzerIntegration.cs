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
        const string title="DJ RUSSO HUB • Performance Analyzer";
        if(HubPerformanceTrace.Enabled){
            NeonDialog.Show(this,T2("A diagnostic recording is already active. Use the analyzer window to finish and export it.","Una registrazione diagnostica è già attiva. Usa la finestra dell'Analyzer per terminarla ed esportarla.","Ya hay una grabación de diagnóstico activa. Usa Analyzer para finalizarla y exportarla.","Un enregistrement de diagnostic est déjà actif. Utilisez Analyzer pour le terminer et l’exporter.","Eine Diagnoseaufzeichnung läuft bereits. Im Analyzer beenden und exportieren."),title);
            return;
        }
        var body=new System.Windows.Controls.StackPanel();
        var dialog=ExtrasWindow(title,body);
        dialog.Width=740;dialog.Height=590;dialog.MinWidth=360;dialog.MinHeight=280;
        body.Children.Add(ExtraText(T2("Diagnostics & bug reporting","Diagnostica e segnalazione bug","Diagnóstico y notificación de errores","Diagnostic et signalement d’erreurs","Diagnose und Fehlerberichte"),true));
        body.Children.Add(ExtraText(T2("The included analyzer restarts the HUB to capture startup and runtime performance. Choose a complete automatic check of startup, menus, scrolling and rendering, or reproduce a bug during normal use. At the end it creates a ZIP you can review and share manually.",
          "L'Analyzer incluso riavvia l'HUB per registrare avvio e prestazioni. Scegli il controllo automatico completo di avvio, menu, scorrimento e rendering oppure riproduci un bug durante l'uso normale. Alla fine crea uno ZIP che puoi controllare e inviare manualmente.","Analyzer reinicia el HUB para registrar el rendimiento de inicio y ejecución. Elige una comprobación automática completa de inicio, menús, desplazamiento y renderizado, o reproduce un error durante el uso normal. Al final crea un ZIP que puedes revisar y compartir manualmente.","Analyzer redémarre le HUB pour enregistrer les performances au démarrage et en cours d’exécution. Choisissez une analyse automatique complète du démarrage, des menus, du défilement et du rendu, ou reproduisez un problème en utilisation normale. Un ZIP est créé pour consultation et partage manuel.","Analyzer startet den HUB neu, um Start- und Laufzeitleistung zu erfassen. Vollständige automatische Prüfung von Start, Menüs, Scrollen und Rendering wählen oder einen Fehler bei normaler Nutzung reproduzieren. Am Ende entsteht ein ZIP zur Prüfung und manuellen Weitergabe.")));
        var notice=new System.Windows.Controls.StackPanel();
        notice.Children.Add(ExtraText(T2("Automatic analysis: HUB restarts & silent mode","Analisi automatica: riavvii HUB e modalità silenziosa","Análisis automático: reinicios del HUB y modo silencioso","Analyse automatique : redémarrages du HUB et mode silencieux","Automatische Analyse: HUB-Neustarts und stummer Modus"),true));
        notice.Children.Add(ExtraText(T2("HUB opens and closes repeatedly. Do not interact with its windows: mouse and keyboard are locked during automatic tests. The Analyzer remains available. Audio is muted temporarily; validated graphics recommendations may be saved after a successful automatic analysis. Manual recording allows normal interaction.","L’HUB si apre, si chiude e si riavvia più volte. Non interagire con le sue finestre: mouse e tastiera sono bloccati durante i test automatici. L’Analyzer rimane utilizzabile. L’audio è temporaneamente in muto; dopo un’analisi automatica riuscita possono essere salvate le impostazioni grafiche ottimizzate. La registrazione manuale consente l’uso normale.","El HUB se abre y cierra varias veces. No interactúes con sus ventanas: el ratón y el teclado se bloquean durante las pruebas automáticas. Analyzer sigue disponible. El audio se silencia temporalmente; las recomendaciones gráficas verificadas pueden guardarse tras un análisis automático correcto. La grabación manual permite el uso normal.","Le HUB s’ouvre et se ferme à plusieurs reprises. N’interagissez pas avec ses fenêtres : souris et clavier sont bloqués durant les tests automatiques. Analyzer reste disponible. L’audio est temporairement coupé ; les recommandations graphiques vérifiées peuvent être enregistrées après une analyse automatique réussie. L’enregistrement manuel permet une utilisation normale.","Der HUB wird wiederholt geöffnet und geschlossen. Während automatischer Tests sind Maus und Tastatur in seinen Fenstern gesperrt. Analyzer bleibt verfügbar. Audio wird vorübergehend stummgeschaltet; geprüfte Grafikempfehlungen können nach erfolgreicher automatischer Analyse gespeichert werden. Manuelle Aufzeichnung erlaubt normale Bedienung.")));
        body.Children.Add(ExtraCard(notice));
        var privacy=new System.Windows.Controls.StackPanel();
        privacy.Children.Add(ExtraText(T2("Local diagnostics only","Diagnostica solo locale","Diagnóstico exclusivamente local","Diagnostic local uniquement","Nur lokale Diagnose"),true));
        privacy.Children.Add(ExtraText(T2("No automatic upload. The report contains technical timings, application error types and HUB component status. It does not record typed text, screenshots, audio, or personal files. Diagnostic mode adds a small measurement overhead.",
          "Nessun invio automatico. Il report contiene tempi tecnici, tipi di errore e stato dei componenti HUB. Non registra testo digitato, schermate, audio o file personali. La diagnostica aggiunge un piccolo carico di misurazione.","Sin carga automática. El informe contiene tiempos técnicos, tipos de error de la aplicación y estado de componentes del HUB. No registra texto escrito, capturas, audio ni archivos personales. El modo de diagnóstico añade una pequeña carga de medición.","Aucun envoi automatique. Le rapport contient des mesures techniques, des types d’erreur et l’état des composants du HUB. Il n’enregistre ni texte saisi, ni captures, ni audio, ni fichiers personnels. Le diagnostic ajoute une légère charge de mesure.","Kein automatischer Upload. Der Bericht enthält technische Zeitmessungen, Fehlertypen und HUB-Komponentenstatus. Keine Texteingaben, Screenshots, Audiodaten oder persönlichen Dateien werden aufgezeichnet. Diagnose verursacht geringen Messaufwand.")));
        body.Children.Add(ExtraCard(privacy));
        void Launch(string mode){
            if(OperationBusy)return;
            try{
                var analyzer=Path.Combine(AppContext.BaseDirectory,"DJRussoHubPerformanceAnalyzer.exe");
                if(!File.Exists(analyzer))throw new IOException(T2("Analyzer component missing. Reinstall this HUB build.","Componente Analyzer mancante. Reinstalla questa versione dell'HUB.","Falta Analyzer. Reinstala esta versión del HUB.","Composant Analyzer manquant. Réinstallez cette version du HUB.","Analyzer fehlt. Diesen HUB-Build neu installieren."));
                var hub=Environment.ProcessPath??throw new InvalidOperationException(T2("HUB executable unavailable.","Eseguibile HUB non disponibile.","Ejecutable del HUB no disponible.","Exécutable du HUB indisponible.","HUB-Programmdatei nicht verfügbar."));
                var psi=new ProcessStartInfo(analyzer){UseShellExecute=false,WorkingDirectory=AppContext.BaseDirectory};
                psi.ArgumentList.Add("--hub");psi.ArgumentList.Add(hub);
                psi.ArgumentList.Add("--lang");psi.ArgumentList.Add(lang);
                psi.ArgumentList.Add("--run");psi.ArgumentList.Add(mode);
                psi.ArgumentList.Add("--theme");psi.ArgumentList.Add(theme);
                psi.ArgumentList.Add("--motion");psi.ArgumentList.Add(GraphicsProfile==0?"off":"on");
                psi.ArgumentList.Add("--wait-pid");psi.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                using var launched=Process.Start(psi)??throw new InvalidOperationException(T2("Unable to start the analyzer.","Impossibile avviare l'Analyzer.","No se pudo iniciar Analyzer.","Impossible de démarrer Analyzer.","Analyzer konnte nicht gestartet werden."));
                dialog.Close();
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{allowExit=true;Application.Current.Shutdown();}));
            }catch(Exception ex){NeonDialog.Show(dialog,ex.Message,title,MessageBoxButton.OK,MessageBoxImage.Warning);}
        }
        var actions=new System.Windows.Controls.StackPanel();
        actions.Children.Add(ExtraText(T2("Complete automatic check","Controllo automatico completo","Comprobación automática completa","Analyse automatique complète","Vollständige automatische Prüfung"),true));
        actions.Children.Add(ExtraText(T2("Startup A/B, dedicated mouse stress (nine stress comparisons, theme and graphics optimization), menus, CPU/GPU, memory and simulated package installation. No plugin changes. A validated graphics recommendation can be applied automatically after the full analysis, with a backup.","Confronto avvio A/B, stress dedicato del mouse (nove confronti di stress, temi e ottimizzazione grafica), menu, CPU/GPU, RAM e installazione simulata. Nessuna modifica ai plugin. Una configurazione grafica verificata può essere applicata automaticamente al termine dell’analisi completa, con backup.","Inicio A/B, estrés del ratón (nueve comparaciones, temas y optimización gráfica), menús, CPU/GPU, memoria e instalación simulada. Sin cambios en los plugins. Una recomendación gráfica validada puede aplicarse automáticamente al finalizar el análisis completo, con copia de seguridad.","Démarrage A/B, stress souris (neuf comparaisons, thèmes et optimisation graphique), menus, CPU/GPU, mémoire et installation simulée. Aucun changement de plug-in. Une recommandation graphique validée peut être appliquée automatiquement après l’analyse complète, avec sauvegarde.","Start-A/B, Maus-Stresstest (neun Vergleiche, Designs und Grafikoptimierung), Menüs, CPU/GPU, Speicher und simulierte Installation. Keine Plug-in-Änderungen. Geprüfte Grafikempfehlung kann nach vollständiger Analyse automatisch mit Sicherung angewendet werden.")));
        actions.Children.Add(ExtraAction(T2("Run complete analysis","Avvia analisi completa","Iniciar análisis completo","Lancer l’analyse complète","Vollständige Analyse starten"),"M2,10 H5 L8,3 L12,17 L15,10 H18",(_,_)=>Launch("auto")));
        actions.Children.Add(ExtraAction(T2("Record lag / installation","Registra lag / installazione","Registrar retraso / instalación","Enregistrer les ralentissements / installation","Ruckeln / Installation aufzeichnen"),"M10,2 A8,8 0 1 1 9.99,2 M10,6 V11 M10,14 V15",(_,_)=>Launch("manual")));
        body.Children.Add(ExtraCard(actions));
        GlassModal.ShowDialog(dialog);
    }
}
