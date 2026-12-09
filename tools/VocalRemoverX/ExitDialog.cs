using System.ComponentModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.VisualBasic.FileIO;
namespace VocalRemoverX;
public partial class MainWindow{
 private bool approvedExit,exitDialogActive;
 private static string GeneratedRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"DJ RUSSO","Vocal Remover X");
 private static bool Within(string file,string directory)=>Path.GetFullPath(file).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
 private bool SafeOutput(StemSession session){
  try{
   string root=Path.GetFullPath(GeneratedRoot),folder=Path.TrimEndingDirectorySeparator(Path.GetFullPath(session.Folder));
   if(!string.Equals(Path.GetDirectoryName(folder),root,StringComparison.OrdinalIgnoreCase)||!Regex.IsMatch(Path.GetFileName(folder),@"_[0-9a-fA-F]{8}$")||!Directory.Exists(folder)||session.Paths.Length==0)return false;
   if(session.Paths.Any(p=>!Within(p,folder)||Path.GetExtension(p).ToLowerInvariant()!=".wav"||!new[]{"vocals","no_vocals","drums","bass","other"}.Contains(Path.GetFileNameWithoutExtension(p).ToLowerInvariant())))return false;
   if(!session.Paths.Any(File.Exists))return false;
   if((input!=null&&Within(input,folder))||sessions.Any(s=>!string.IsNullOrEmpty(s.Original)&&Within(s.Original!,folder)))return false;
   for(DirectoryInfo? dir=new(folder);dir!=null;dir=dir.Parent)if((dir.Attributes&FileAttributes.ReparsePoint)!=0)return false;
   var pending=new Stack<string>();pending.Push(folder);
   while(pending.Count>0)foreach(string entry in Directory.EnumerateFileSystemEntries(pending.Pop())){
    var attr=File.GetAttributes(entry);if((attr&FileAttributes.ReparsePoint)!=0)return false;if((attr&FileAttributes.Directory)!=0)pending.Push(entry);
   }
   return true;
  }catch{return false;}
 }
 private void ConfirmProgramExit(object? sender,CancelEventArgs args){
  if(approvedExit)return;args.Cancel=true;if(exitDialogActive||analyzerRunning)return;
  if(analyzer?.ManualRecording==true){analyzer.StopManual();return;}
  if(isBusy||preparingExport){MessageBox.Show(this,T("Finish or cancel the current operation before exiting.","Completa o annulla l’operazione in corso prima di uscire.","Finaliza o cancela la operación antes de salir.","Conclua ou cancele a operação antes de sair."),"VOCAL REMOVER X",MessageBoxButton.OK,MessageBoxImage.Information);return;}
  exitDialogActive=true;
  try{
   var candidates=sessions.Where(SafeOutput).GroupBy(q=>Path.GetFullPath(q.Folder),StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToArray();
   int choice=0;
   var dialog=new Window{Owner=this,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.Height,Width=Math.Min(520,SystemParameters.WorkArea.Width-24),WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily,Foreground=(Brush)FindResource("FgBrush"),Title="VOCAL REMOVER X"};
   var frame=new Border{CornerRadius=new CornerRadius(16),BorderBrush=(Brush)FindResource("AccentBrush"),BorderThickness=new Thickness(1.5),Background=(Brush)FindResource("GlassCardBrush"),Padding=new Thickness(22)};dialog.Content=frame;
   var panel=new StackPanel();frame.Child=panel;
   panel.Children.Add(new TextBlock{Text=T("Exit Vocal Remover X?","Chiudere Vocal Remover X?","¿Cerrar Vocal Remover X?","Fechar Vocal Remover X?"),FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=(Brush)FindResource("HeadingBrush"),TextWrapping=TextWrapping.Wrap});
   panel.Children.Add(new TextBlock{Text=T("Keep extracted files or move recognized output folders to the Recycle Bin. Original audio and files saved elsewhere are preserved.","Conserva i file estratti oppure sposta nel Cestino le cartelle di output riconosciute. L’audio originale e i file salvati altrove restano intatti.","Conserva los archivos o mueve las carpetas reconocidas a la papelera. El audio original y archivos guardados fuera se conservan.","Conserve os ficheiros ou mova as pastas reconhecidas para a reciclagem. O áudio original e ficheiros guardados fora são preservados."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,14)});
   Button Add(string label,string tag,int value){var button=new Button{Content=label,Tag=tag,Style=(Style)FindResource("NavNeonButton"),Height=44,Margin=new Thickness(0,4,0,4)};button.Click+=(_,_)=>{choice=value;dialog.Close();};panel.Children.Add(button);return button;}
   Add(T("EXIT AND KEEP FILES","CHIUDI E CONSERVA I FILE","SALIR Y CONSERVAR ARCHIVOS","SAIR E CONSERVAR FICHEIROS"),"Folder",1);
   var remove=Add(T("EXIT AND DELETE OUTPUTS","CHIUDI ED ELIMINA GLI OUTPUT","SALIR Y ELIMINAR SALIDAS","SAIR E ELIMINAR SAÍDAS")+" ("+candidates.Length+")","Trash",2);remove.IsEnabled=candidates.Length>0;remove.Foreground=new SolidColorBrush(Color.FromRgb(255,156,192));
   Add(T("EXIT DIRECTLY","CHIUDI DIRETTAMENTE","CERRAR DIRECTAMENTE","FECHAR DIRETAMENTE"),"Exit",3);
   Add(T("CANCEL","ANNULLA","CANCELAR","CANCELAR"),"Close",0);
   dialog.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)dialog.Close();};
   var oldEffect=Surface.Effect;Surface.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=6};Particles.Paused=true;LiquidHover.ClearAll(this);ClickParticles.ClearTransient();
   try{dialog.ShowDialog();}finally{Surface.Effect=oldEffect;ApplyEffects();}
   if(choice==0)return;
   if(choice==2){
    string confirm=T("Move all recognized output folders and everything inside them to the Recycle Bin?","Spostare nel Cestino tutte le cartelle di output riconosciute e tutto il loro contenuto?","¿Mover a la papelera todas las carpetas reconocidas y su contenido?","Mover para a reciclagem todas as pastas reconhecidas e o conteúdo?");
    if(MessageBox.Show(this,confirm+" ("+candidates.Length+")","VOCAL REMOVER X",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
    StopPlayback();player.Close();playerOpened=false;mixer?.Dispose();mixer=null;previewCts?.Cancel();tilesCts?.Cancel();
    int failed=0;foreach(var session in candidates){try{if(!SafeOutput(session)){failed++;continue;}FileSystem.DeleteDirectory(session.Folder,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);if(!Directory.Exists(session.Folder))sessions.RemoveAll(s=>string.Equals(s.Folder,session.Folder,StringComparison.OrdinalIgnoreCase));else failed++;}catch{failed++;}}
    SaveHistory();if(failed>0)MessageBox.Show(this,T("Some output folders could not be moved to the Recycle Bin. They were kept.","Alcune cartelle non sono state spostate nel Cestino. Sono state conservate.","Algunas carpetas no se pudieron mover a la papelera.","Algumas pastas não puderam ser movidas para a reciclagem.")+" ("+failed+")","VOCAL REMOVER X");
   }
   approvedExit=true;Dispatcher.BeginInvoke(new Action(Close));
  }finally{exitDialogActive=false;}
 }
}