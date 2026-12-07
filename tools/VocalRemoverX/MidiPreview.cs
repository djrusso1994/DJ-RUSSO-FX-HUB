using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace VocalRemoverX;
public partial class MainWindow{
 private sealed record MidiNote(double Start,double End,int Pitch,int Velocity);
 private sealed record MidiInfo(double Bpm,string Key,string Method,MidiNote[] Notes);
 private void MidiPreviewClick(object sender,RoutedEventArgs args){
  if(Stems.SelectedItem is not StemItem stem||!exportFiles.TryGetValue(stem.FullName,out var file)||!File.Exists(file+".json"))return;
  try{
   var data=JsonSerializer.Deserialize<MidiInfo>(File.ReadAllText(file+".json"),new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
   if(data?.Notes==null||data.Notes.Length==0)return;
   var win=new Window{Owner=this,Title=T("MIDI AI · Note preview","MIDI AI · Anteprima note","MIDI IA · Vista previa","MIDI IA · Prévia"),Width=720,Height=510,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,WindowStyle=WindowStyle.None,ShowInTaskbar=false,Background=(Brush)FindResource("BgBrush"),Foreground=(Brush)FindResource("FgBrush"),FontFamily=FontFamily};
   var root=new Grid{Margin=new Thickness(20)};win.Content=root;root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
   var header=new StackPanel{Margin=new Thickness(0,0,0,12)};
   header.Children.Add(new TextBlock{Text=win.Title,FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=(Brush)FindResource("HeadingBrush")});
   header.Children.Add(new TextBlock{Text=$"{stem.Label} · {data.Bpm:0.#} BPM · {data.Key} · {data.Notes.Length} "+T("notes","note","notas","notas"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,0)});
   header.Children.Add(new TextBlock{Text=T("Estimated tempo/key · click notes preview is visual only","Tempo e tonalità stimati · anteprima visiva","Tempo y tono estimados · vista visual","Tempo e tom estimados · prévia visual"),FontSize=12,Foreground=(Brush)FindResource("InfoBrush")});root.Children.Add(header);
   var plot=new Canvas{Background=(Brush)FindResource("WaveSurfaceBrush"),ClipToBounds=true,Width=640,Height=275};
   var scroll=new ScrollViewer{Content=plot,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};Grid.SetRow(scroll,1);root.Children.Add(scroll);
   double end=Math.Max(.1,data.Notes.Max(n=>n.End));int low=Math.Min(60,data.Notes.Min(n=>n.Pitch)),high=Math.Max(low+11,data.Notes.Max(n=>n.Pitch));double row=275.0/(high-low+1);
   double width=Math.Clamp(end*32,640,24000);plot.Width=width;
   for(int pitch=low;pitch<=high;pitch++){var rect=new Rectangle{Width=width,Height=row,Fill=new SolidColorBrush(Color.FromArgb((byte)(pitch%12 is 1 or 3 or 6 or 8 or 10?34:15),160,180,255)),IsHitTestVisible=false};Canvas.SetTop(rect,(high-pitch)*row);plot.Children.Add(rect);}
   foreach(var note in data.Notes.Take(12000)){var rect=new Rectangle{Width=Math.Max(1,(note.End-note.Start)/end*width),Height=Math.Max(1,row-1),RadiusX=2,RadiusY=2,Fill=(Brush)FindResource(note.Pitch%2==0?"SecondaryBrush":"AccentBrush"),ToolTip=$"{note.Pitch} · {note.Start:0.00}s · {note.Velocity}"};Canvas.SetLeft(rect,note.Start/end*width);Canvas.SetTop(rect,(high-note.Pitch)*row);plot.Children.Add(rect);}
   var bottom=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};Grid.SetRow(bottom,2);root.Children.Add(bottom);
   var quant=new ComboBox{Width=160,Margin=new Thickness(0,0,8,0)};foreach(var label in new[]{T("Quantize off","Quantizzazione off","Sin cuantizar","Sem quantizar"),"1/4","1/8","1/16","1/32"})quant.Items.Add(label);quant.SelectedIndex=Array.IndexOf(new[]{0,4,8,16,32},midiQuantize);bottom.Children.Add(quant);
   Button Action(string label,string tag,Action handler){var button=new Button{Content=label,Tag=tag,Style=(Style)FindResource("NavNeonButton"),Height=40,Margin=new Thickness(0,0,8,0),Padding=new Thickness(10,4,10,4)};button.Click+=(_,_)=>handler();return button;}
   bottom.Children.Add(Action(T("APPLY","APPLICA","APLICAR","APLICAR"),"Check",()=>{midiQuantize=new[]{0,4,8,16,32}[Math.Max(0,quant.SelectedIndex)];win.Close();RefreshExport();}));
   bottom.Children.Add(Action(T("SAVE","SALVA","GUARDAR","SALVAR"),"Save",()=>SaveStemClick(sender,args)));
   bottom.Children.Add(Action(T("CLOSE","CHIUDI","CERRAR","FECHAR"),"Close",()=>win.Close()));
   Surface.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=6};try{win.ShowDialog();}finally{Surface.Effect=null;ApplyEffects();}
  }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);ExportStatus.Text=T("MIDI preview unavailable","Anteprima MIDI non disponibile","Vista MIDI no disponible","Prévia MIDI indisponível");}
 }
}