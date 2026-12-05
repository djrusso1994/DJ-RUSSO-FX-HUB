using System;
using System.Windows;
namespace DJRussoFXHub;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        if((e.Args.Length==2||e.Args.Length==3)&&BulkVstWorker.IsVerb(e.Args[0]))Environment.Exit(BulkVstWorker.Run(e.Args[0],e.Args[1],e.Args.Length==3?e.Args[2]:null));
        if (e.Args.Length == 1 && ShellInstaller.IsWorkerArgument(e.Args[0]))
            Environment.Exit(ShellInstaller.RunElevatedWorker(e.Args[0]));
        if (e.Args.Length == 1 && ReverbInstaller.IsWorkerArgument(e.Args[0]))
            Environment.Exit(ReverbInstaller.RunElevatedWorker(e.Args[0]));
        if (e.Args.Length == 1 && DelayInstaller.IsWorkerArgument(e.Args[0]))
            Environment.Exit(DelayInstaller.RunElevatedWorker(e.Args[0]));
        if (e.Args.Length == 1 && CompressorInstaller.IsWorkerArgument(e.Args[0]))
            Environment.Exit(CompressorInstaller.RunElevatedWorker(e.Args[0]));
        if (e.Args.Length == 1 && EqInstaller.IsWorkerArgument(e.Args[0]))
            Environment.Exit(EqInstaller.RunElevatedWorker(e.Args[0]));
        if (e.Args.Length == 1 && DriveInstaller.IsWorkerArgument(e.Args[0]))
            Environment.Exit(DriveInstaller.RunElevatedWorker(e.Args[0]));
        if (e.Args.Length == 1 && StereoInstaller.IsWorkerArgument(e.Args[0]))
            Environment.Exit(StereoInstaller.RunElevatedWorker(e.Args[0]));
        if (e.Args.Length == 1 && AutoMasterInstaller.IsWorkerArgument(e.Args[0]))
            Environment.Exit(AutoMasterInstaller.RunElevatedWorker(e.Args[0]));
        if (e.Args.Length == 1 && TransientInstaller.IsWorkerArgument(e.Args[0]))
            Environment.Exit(TransientInstaller.RunElevatedWorker(e.Args[0]));
        if (e.Args.Length == 1 && PitchInstaller.IsWorkerArgument(e.Args[0]))
            Environment.Exit(PitchInstaller.RunElevatedWorker(e.Args[0]));
        if(e.Args.Length>0&&e.Args[0]=="--remix-preview"){
            base.OnStartup(e);ShutdownMode=ShutdownMode.OnMainWindowClose;
            if(!RemixPreviewWindow.TryOpen(e.Args))Shutdown(2);return;
        }
        HubPerformanceTrace.Start();
        if(HubPerformanceTrace.Enabled){
            DispatcherUnhandledException+=(_,args)=>HubPerformanceTrace.Error("dispatcher.unhandled",args.Exception);
            AppDomain.CurrentDomain.UnhandledException+=(_,args)=>{if(args.ExceptionObject is Exception ex)HubPerformanceTrace.Error("app.unhandled",ex);HubPerformanceTrace.Stop();};
        }
        base.OnStartup(e);
        var window=new MainWindow();MainWindow=window;window.Show();
    }
    protected override void OnExit(ExitEventArgs e){HubPerformanceTrace.Stop();base.OnExit(e);}
}
