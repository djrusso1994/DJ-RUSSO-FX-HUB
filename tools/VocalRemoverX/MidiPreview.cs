using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace VocalRemoverX;
public partial class MainWindow{
 private sealed record MidiInfo(double Bpm,string Key,string Method,MidiPreviewNote[] Notes);
 private void MidiPreviewClick(object sender,RoutedEventArgs args){
  if(Stems.SelectedItem is not StemItem stem||!TryExportPath(stem,out var file)||!File.Exists(file+".json"))return;
  try{
   var data=JsonSerializer.Deserialize<MidiInfo>(File.ReadAllText(file+".json"),new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
   if(data?.Notes==null||data.Notes.Length==0)return;
   var notes=data.Notes.Where(n=>double.IsFinite(n.Start)&&double.IsFinite(n.End)&&n.End>n.Start&&n.Pitch>=0&&n.Pitch<=127&&n.Velocity>0).ToArray();if(notes.Length==0)return;
   if(playing)PreviewClick(sender,args);
   string kind=Path.GetFileNameWithoutExtension(stem.FullName).ToLowerInvariant();
   var audio=new MidiPreviewAudio(notes,kind=="drums",kind=="bass");bool quantizing=false,changedQuant=false;
   var win=new Window{Owner=this,Title=T("MIDI AI · Note preview","MIDI AI · Anteprima note","MIDI IA · Vista previa","MIDI IA · Prévia"),Width=Math.Min(930,SystemParameters.WorkArea.Width-36),Height=Math.Min(575,SystemParameters.WorkArea.Height-40),MinWidth=650,MinHeight=420,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,WindowStyle=WindowStyle.None,AllowsTransparency=true,ShowInTaskbar=false,Background=Brushes.Transparent,Foreground=(Brush)FindResource("FgBrush"),FontFamily=FontFamily,UseLayoutRounding=true,SnapsToDevicePixels=true};
   var frame=new Border{CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(1.5),BorderBrush=(Brush)FindResource("CardStrokeBrush"),Background=(Brush)FindResource("BgBrush"),Padding=new Thickness(18)};win.Content=frame;
   var root=new Grid();frame.Child=root;root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   var header=new StackPanel{Margin=new Thickness(0,0,0,10)};
   header.Children.Add(new TextBlock{Text=win.Title,FontSize=21,FontWeight=FontWeights.SemiBold,Foreground=(Brush)FindResource("HeadingBrush")});
   string key=data.Key.Replace(" major",T(" major"," maggiore"," mayor"," maior")).Replace(" minor",T(" minor"," minore"," menor"," menor"));
   header.Children.Add(new TextBlock{Text=$"{stem.Label} · {data.Bpm:0.#} BPM · {key} · {notes.Length} "+T("notes","note","notas","notas"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,0)});
   header.Children.Add(new TextBlock{Text=T("Estimated tempo/key · local synthesizer · wheel to zoom","Tempo e tonalità stimati · sintetizzatore locale · rotellina per zoom","Tempo y tono estimados · sintetizador local · rueda para zoom","Tempo e tom estimados · sintetizador local · roda para zoom"),FontSize=11,Foreground=(Brush)FindResource("InfoBrush"),TextWrapping=TextWrapping.Wrap});root.Children.Add(header);
   var plotFrame=new Border{CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),BorderBrush=(Brush)FindResource("CardStrokeBrush"),ClipToBounds=true};
   var plotGrid=new Grid();plotGrid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});plotGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});plotFrame.Child=plotGrid;plotFrame.SizeChanged+=(_,_)=>{plotGrid.Clip=new RectangleGeometry(new Rect(0,0,Math.Max(0,plotGrid.ActualWidth),Math.Max(0,plotGrid.ActualHeight)),7,7);};plotGrid.SizeChanged+=(_,_)=>{plotGrid.Clip=new RectangleGeometry(new Rect(0,0,plotGrid.ActualWidth,plotGrid.ActualHeight),7,7);};Grid.SetRow(plotFrame,1);root.Children.Add(plotFrame);
   var scroll=new ScrollBar{Orientation=Orientation.Horizontal,Height=15,Margin=new Thickness(52,1,1,1)};Grid.SetRow(scroll,1);plotGrid.Children.Add(scroll);
   var roll=new MidiRollView(notes,data.Bpm,audio.Duration,scroll,FontFamily,(Brush)FindResource("SecondaryBrush"),(Brush)FindResource("AccentBrush"));plotGrid.Children.Add(roll);
   var transport=new DockPanel{Margin=new Thickness(0,10,0,0)};Grid.SetRow(transport,2);root.Children.Add(transport);
   Button Action(string label,string tag,Action handler){var button=new Button{Content=label,Tag=tag,Style=(Style)FindResource("NavNeonButton"),Height=35,Margin=new Thickness(0,0,8,0),Padding=new Thickness(9,3,9,3)};button.Click+=(_,_)=>handler();return button;}
   var time=new TextBlock{Text="00:00 / "+TimeText(audio.Duration),VerticalAlignment=VerticalAlignment.Center,Foreground=(Brush)FindResource("InfoBrush"),Margin=new Thickness(4,0,0,0)};
   var play=new Button{Content=T("PLAY","ASCOLTA","ESCUCHAR","OUVIR"),Tag="Play",Style=(Style)FindResource("NavNeonButton"),Height=35,MinWidth=104,Margin=new Thickness(0,0,8,0),Padding=new Thickness(8,3,8,3)};
   void UpdateTransport(bool follow){bool running=audio.Playing;play.Tag=running?"Pause":"Play";play.Content=running?T("PAUSE","PAUSA","PAUSA","PAUSA"):T("PLAY","ASCOLTA","ESCUCHAR","OUVIR");time.Text=TimeText(audio.Position)+" / "+TimeText(audio.Duration);roll.SetPlayhead(audio.Position,follow);}
   play.Click+=(_,_)=>{try{if(audio.Playing)audio.Pause();else audio.Play();UpdateTransport(true);}catch(Exception ex){MessageBox.Show(win,ex.Message,win.Title);}};
   transport.Children.Add(play);var stop=Action(T("STOP","STOP","DETENER","PARAR"),"Stop",()=>{audio.Stop();UpdateTransport(false);});transport.Children.Add(stop);
   transport.Children.Add(Action(T("RESET ZOOM","RESET ZOOM","REINICIAR ZOOM","REPOR ZOOM"),"Wave",()=>roll.ResetZoom()));transport.Children.Add(time);
   roll.SeekRequested+=position=>{if(quantizing)return;try{audio.Seek(position);UpdateTransport(false);}catch(Exception ex){MessageBox.Show(win,ex.Message,win.Title);}};
   var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(50)};timer.Tick+=(_,_)=>{if(audio.Playing)UpdateTransport(true);else if((string?)play.Tag=="Pause")UpdateTransport(false);};
   var bottom=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};Grid.SetRow(bottom,3);root.Children.Add(bottom);
   var quant=new ComboBox{Width=240,Height=35,FontSize=12,Margin=new Thickness(0,0,8,0)};
   foreach(var label in new[]{T("Quantization disabled","Quantizzazione disattivata","Cuantización desactivada","Quantização desativada"),"1/4","1/8","1/16","1/32"})quant.Items.Add(label);
   quant.SelectedIndex=Math.Max(0,Array.IndexOf(new[]{0,4,8,16,32},midiQuantize));bottom.Children.Add(quant);
   var quantProgress=new Grid{Margin=new Thickness(0,8,0,0),Visibility=Visibility.Collapsed};quantProgress.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});quantProgress.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
   var qbar=new ProgressBar{Minimum=0,Maximum=100,Height=8,VerticalAlignment=VerticalAlignment.Center,Style=(Style)FindResource("NeonProgress")};quantProgress.Children.Add(qbar);
   var qtext=new TextBlock{Margin=new Thickness(9,0,0,0),FontSize=11,Foreground=(Brush)FindResource("SecondaryBrush")};Grid.SetColumn(qtext,1);quantProgress.Children.Add(qtext);Grid.SetRow(quantProgress,4);root.Children.Add(quantProgress);
   var apply=Action(T("APPLY","APPLICA","APLICAR","APLICAR"),"Check",()=>{});bottom.Children.Add(apply);
   Button? save=null,close=null;
   apply.Click+=async(_,_)=>{
    if(quantizing)return;int selected=new[]{0,4,8,16,32}[Math.Max(0,quant.SelectedIndex)];if(selected==midiQuantize)return;
    quantizing=true;double position=audio.Position;audio.Pause();UpdateTransport(false);
    apply.IsEnabled=play.IsEnabled=stop.IsEnabled=quant.IsEnabled=roll.IsEnabled=false;if(save!=null)save.IsEnabled=false;if(close!=null)close.IsEnabled=false;
    quantProgress.BeginAnimation(OpacityProperty,null);quantProgress.Opacity=1;quantProgress.Visibility=Visibility.Visible;qbar.Value=0;if(TaskbarItemInfo!=null){TaskbarItemInfo.ProgressState=System.Windows.Shell.TaskbarItemProgressState.Normal;TaskbarItemInfo.ProgressValue=0;}qtext.Text=T("Preparing notes…","Preparazione note…","Preparando notas…","Preparando notas…");
    using var token=new CancellationTokenSource();
    try{
     Action<string> stage=message=>win.Dispatcher.BeginInvoke(new Action(()=>{if(!quantizing)return;qbar.Value=Math.Max(qbar.Value,message=="WRITING"?85:message=="QUANTIZE"?50:message=="DONE"?95:15);if(TaskbarItemInfo!=null)TaskbarItemInfo.ProgressValue=qbar.Value/100;qtext.Text=message=="QUANTIZE"?T("Quantizing…","Quantizzazione…","Cuantizando…","Quantizando…"):MidiStage(message);}));
     string next=await Task.Run(()=>StemExportEngine.ConvertAsync(AppContext.BaseDirectory,stem.FullName,"mid",selected,token.Token,stage));
     var nextData=JsonSerializer.Deserialize<MidiInfo>(File.ReadAllText(next+".json"),new JsonSerializerOptions{PropertyNameCaseInsensitive=true});if(nextData?.Notes==null||nextData.Notes.Length==0)throw new IOException("MIDI notes missing");
     var nextAudio=new MidiPreviewAudio(nextData.Notes,kind=="drums",kind=="bass");audio.Dispose();audio=nextAudio;audio.Seek(position);roll.ReplaceNotes(nextData.Notes,audio.Duration);UpdateTransport(false);
     file=next;midiQuantize=selected;changedQuant=true;qbar.Value=100;qtext.Text=T("Done","Completato","Completado","Concluído");
    }catch(Exception ex){quant.SelectedIndex=Math.Max(0,Array.IndexOf(new[]{0,4,8,16,32},midiQuantize));qtext.Text=T("Failed","Non riuscito","Error","Falhou");LogExportError(ex,"mid");MessageBox.Show(win,ex.Message,win.Title);}
    finally{quantizing=false;RefreshTaskbarProgress();apply.IsEnabled=play.IsEnabled=stop.IsEnabled=quant.IsEnabled=roll.IsEnabled=true;if(save!=null)save.IsEnabled=true;if(close!=null)close.IsEnabled=true;
     var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(240)){BeginTime=TimeSpan.FromMilliseconds(700),FillBehavior=FillBehavior.Stop};
     fade.Completed+=(_,_)=>{if(!quantizing)quantProgress.Visibility=Visibility.Collapsed;};quantProgress.BeginAnimation(OpacityProperty,fade);}
   };
   save=Action(T("SAVE","SALVA","GUARDAR","SALVAR"),"Save",()=>{var dialog=new SaveFileDialog{FileName=Path.GetFileName(file),DefaultExt=".mid",Filter="MIDI|*.mid",AddExtension=true,OverwritePrompt=true};if(dialog.ShowDialog(win)==true)try{if(!string.Equals(Path.GetFullPath(dialog.FileName),Path.GetFullPath(file),StringComparison.OrdinalIgnoreCase))File.Copy(file,dialog.FileName,true);}catch(Exception ex){MessageBox.Show(win,ex.Message,win.Title);}});bottom.Children.Add(save);
   close=Action(T("CLOSE","CHIUDI","CERRAR","FECHAR"),"Close",()=>win.Close());bottom.Children.Add(close);win.Closing+=(_,e)=>{if(quantizing)e.Cancel=true;};
   win.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)win.Close();};
   win.Closed+=(_,_)=>{timer.Stop();audio.Dispose();};
   Surface.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=6};LiquidHover.ClearAll(this);ClickParticles.ClearTransient();timer.Start();try{win.ShowDialog();}finally{timer.Stop();audio.Dispose();Surface.Effect=null;ApplyEffects();if(changedQuant)RefreshExport();}
  }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);ExportStatus.Text=T("MIDI preview unavailable","Anteprima MIDI non disponibile","Vista MIDI no disponible","Prévia MIDI indisponível");ExportStatus.ToolTip=ex.Message;}
 }
}