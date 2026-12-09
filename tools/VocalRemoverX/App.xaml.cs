using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
namespace VocalRemoverX;
public partial class App : Application {
 private const string MutexName=@"Local\DJRusso.VocalRemoverX.9B7A2C.Instance";
 private const string EventName=@"Local\DJRusso.VocalRemoverX.9B7A2C.Activate";
 private Mutex? instance;private EventWaitHandle? activateEvent;private RegisteredWaitHandle? wait;private bool owns;
 [DllImport("user32.dll")]private static extern bool AllowSetForegroundWindow(uint processId);
 [DllImport("user32.dll")]private static extern bool SetForegroundWindow(IntPtr hwnd);
 protected override void OnStartup(StartupEventArgs e){
  instance=new Mutex(false,MutexName);
  activateEvent=new EventWaitHandle(false,EventResetMode.AutoReset,EventName);
  try{owns=instance.WaitOne(0);}catch(AbandonedMutexException){owns=true;}
  if(!owns){AllowSetForegroundWindow(uint.MaxValue);activateEvent.Set();Shutdown();return;}
  base.OnStartup(e);
  var main=new MainWindow();MainWindow=main;main.Show();
  wait=ThreadPool.RegisterWaitForSingleObject(activateEvent,(_,timedOut)=>{if(!timedOut&&!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(()=>{
   var target=Windows.OfType<Window>().FirstOrDefault(w=>w.IsActive&&w!=main)??Windows.OfType<Window>().FirstOrDefault(w=>w.Owner==main&&w.IsVisible)??main;
   if(target.WindowState==WindowState.Minimized)target.WindowState=WindowState.Normal;
   if(!target.IsVisible)target.Show();target.Activate();SetForegroundWindow(new WindowInteropHelper(target).Handle);
  }));},null,Timeout.Infinite,false);
 }
 protected override void OnExit(ExitEventArgs e){
  wait?.Unregister(null);activateEvent?.Dispose();if(owns)instance?.ReleaseMutex();instance?.Dispose();base.OnExit(e);
 }
}