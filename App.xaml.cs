using System;
using System.Windows;
namespace DJRussoFXHub;
public partial class App : Application
{
    private System.Threading.Mutex? testMutex;
    private System.Threading.EventWaitHandle? testActivate;
    private System.Threading.RegisteredWaitHandle? testWait;
    private bool testOwns;
    private bool StartTestInstance(){
        testMutex=new System.Threading.Mutex(false,@"Local\DJRusso.FXHub.EvolutionTest");
        testActivate=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\DJRusso.FXHub.EvolutionTest.Activate");
        try{testOwns=testMutex.WaitOne(0);}catch(System.Threading.AbandonedMutexException){testOwns=true;}
        if(!testOwns){testActivate.Set();return false;}
        testWait=System.Threading.ThreadPool.RegisterWaitForSingleObject(testActivate,(_,timedOut)=>{
            if(!timedOut&&!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(()=>{
                var w=MainWindow;if(w==null)return;if(!w.IsVisible)w.Show();if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;w.Activate();
            }));
        },null,-1,false);
        return true;
    }
    private void StopTestInstance(){testWait?.Unregister(null);testActivate?.Dispose();if(testOwns)testMutex?.ReleaseMutex();testMutex?.Dispose();}

    protected override void OnStartup(StartupEventArgs e)
    {
        if(HubBuildIdentity.IsTest&&e.Args.Length==1&&e.Args[0]=="--content-self-test"&&Environment.GetEnvironmentVariable("CI")=="true"){
            try{DJRussoFXHub.MainWindow.VerifyContentRefreshFixture();var favicon=DJRussoFXHub.HubHtmlBrand.Favicon;const string prefix="<link rel='icon' type='image/x-icon' href='data:image/x-icon;base64,";if(!favicon.StartsWith(prefix,System.StringComparison.Ordinal)||!favicon.EndsWith("'>",System.StringComparison.Ordinal))throw new System.InvalidOperationException("Invalid offline HTML favicon");var iconBytes=System.Convert.FromBase64String(favicon.Substring(prefix.Length,favicon.Length-prefix.Length-2));if(iconBytes.Length<6||iconBytes[0]!=0||iconBytes[1]!=0||iconBytes[2]!=1||iconBytes[3]!=0)throw new System.InvalidOperationException("Invalid ICO data");HubHtmlBrand.VerifyMigration();DJRussoFXHub.MainWindow.VerifyNotificationTypography();Shutdown(0);}catch(Exception ex){Console.Error.WriteLine(ex);Shutdown(7);}return;
        }
        if(HubBuildIdentity.IsTest&&e.Args.Length>0&&e.Args[0]!="--remix-preview"){Shutdown(8);return;}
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
        if(HubBuildIdentity.IsTest&&!StartTestInstance()){Shutdown();return;}
        // Capture the actual startup exception in CI, without suppressing failures.
        if(HubBuildIdentity.IsTest&&Environment.GetEnvironmentVariable("CI")=="true"){
            void RecordStartupFailure(object? error){
                try{System.IO.File.AppendAllText(System.IO.Path.Combine(AppContext.BaseDirectory,"hub-startup-error.log"),DateTime.UtcNow.ToString("O")+" "+error+Environment.NewLine);}catch{}
            }
            DispatcherUnhandledException+=(_,args)=>RecordStartupFailure(args.Exception);
            AppDomain.CurrentDomain.UnhandledException+=(_,args)=>RecordStartupFailure(args.ExceptionObject);
        }
        HubPerformanceTrace.Start();
        if(HubPerformanceTrace.Enabled){
            DispatcherUnhandledException+=(_,args)=>HubPerformanceTrace.Error("dispatcher.unhandled",args.Exception);
            AppDomain.CurrentDomain.UnhandledException+=(_,args)=>{if(args.ExceptionObject is Exception ex)HubPerformanceTrace.Error("app.unhandled",ex);HubPerformanceTrace.Stop();};
        }
        base.OnStartup(e);
        var window=new MainWindow();MainWindow=window;window.Show();
        // Only HUB-owned cached manual names and locale folders, never user documents or signed packages.
        try{
            string catalog=System.IO.Path.Combine(AppContext.BaseDirectory,"plugins.json");
            if(System.IO.File.Exists(catalog)){
                using var doc=System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(catalog));
                var ids=new System.Collections.Generic.List<string>();
                foreach(var item in doc.RootElement.EnumerateArray())if(item.TryGetProperty("id",out var id)&&id.GetString() is string name)ids.Add(name);
                HubHtmlBrand.RefreshCachedManuals(HubBuildIdentity.SettingsRoot,ids);
            }
        }catch(Exception ex){HubPerformanceTrace.Error("html.branding.startup",ex);}
    }
    protected override void OnExit(ExitEventArgs e){StopTestInstance();HubPerformanceTrace.Stop();base.OnExit(e);}
}
