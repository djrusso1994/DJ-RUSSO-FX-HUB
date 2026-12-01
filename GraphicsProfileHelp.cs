using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private Button? graphicsHelpButton;
    private ToolTip? graphicsHelpTip;
    private Button CreateGraphicsProfileHelp()
    {
        var button=new Button{Width=34,Height=34,Padding=new Thickness(0),Margin=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center,Style=(Style)FindResource("WindowControlButton"),Cursor=System.Windows.Input.Cursors.Hand};
        button.SetResourceReference(Control.BackgroundProperty,"CardFillBrush");
        button.SetResourceReference(Control.BorderBrushProperty,"AccentBrush");
        button.BorderThickness=new Thickness(1);
        var glyph=new System.Windows.Shapes.Path{Width=17,Height=17,Stretch=Stretch.Uniform,StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Data=Geometry.Parse("M10,1 A9,9 0 1 1 9.99,1 Z M10,8 V14 M10,5 V5.1")};
        glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"SecondaryBrush");
        button.Content=glyph;
        var tip=new ToolTip{PlacementTarget=button,Placement=PlacementMode.Bottom,MaxWidth=390};
        tip.Opened+=(_,_)=>RefreshGraphicsProfileHelp();
        button.ToolTip=tip;ToolTipService.SetInitialShowDelay(button,250);ToolTipService.SetShowDuration(button,25000);
        button.Click+=(_,_)=>{
            RefreshGraphicsProfileHelp();
            Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{if(button.IsVisible)tip.IsOpen=true;}));
        };
        button.Unloaded+=(_,_)=>tip.IsOpen=false;
        graphicsHelpButton=button;graphicsHelpTip=tip;RefreshGraphicsProfileHelp();
        return button;
    }
    private void RefreshGraphicsProfileHelp()
    {
        if(graphicsHelpButton==null||graphicsHelpTip==null)return;
        string heading=T2("Graphics profiles and suggested hardware","Profili grafici e hardware consigliato","Perfiles gráficos y hardware recomendado","Profils graphiques et matériel conseillé","Grafikprofile und empfohlene Hardware");
        System.Windows.Automation.AutomationProperties.SetName(graphicsHelpButton,heading);
        if(!graphicsHelpTip.IsOpen&&graphicsHelpTip.Content!=null)return;
        Brush R(string key,Brush fallback)=>TryFindResource(key) as Brush??fallback;
        var fg=R("FgBrush",Brushes.White);var accent=R("AccentBrush",Brushes.MediumPurple);
        var panel=new StackPanel{Width=338};
        TextBlock Text(string text,double size,Brush ink,bool bold=false)=>new(){Text=text,TextWrapping=TextWrapping.Wrap,FontSize=size,Foreground=ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};
        panel.Children.Add(Text(heading,15,fg,true));
        string[] names={T2("Eco","Eco","Eco","Éco","Eco"),T2("Balanced","Bilanciato","Equilibrado","Équilibré","Ausgewogen"),"Ultra Liquid Glass"};
        string[] descriptions={
            T2("Lowest graphics load. Essential motion, no live blur.","Carico grafico minimo. Animazioni essenziali, senza sfocatura dinamica.","Carga gráfica mínima. Animaciones esenciales, sin desenfoque dinámico.","Charge graphique minimale. Animations essentielles, sans flou dynamique.","Minimale Grafiklast. Einfache Animationen, keine Live-Unschärfe."),
            T2("Recommended for everyday use. Smooth motion and moderate Glass effects.","Consigliato per l’uso quotidiano. Animazioni fluide ed effetti Glass moderati.","Recomendado para el uso diario. Animaciones fluidas y efectos Glass moderados.","Conseillé au quotidien. Animations fluides et effets Glass modérés.","Für den Alltag empfohlen. Flüssige Animationen und moderate Glass-Effekte."),
            T2("Full Glass blur, dynamic reflections and advanced particles. Older GPUs may stutter.","Sfocatura Glass completa, riflessi dinamici e particelle avanzate. Le GPU datate possono rallentare.","Desenfoque Glass completo, reflejos dinámicos y partículas avanzadas. Las GPU antiguas pueden ralentizarse.","Flou Glass complet, reflets dynamiques et particules avancées. Les anciens GPU peuvent ralentir.","Voller Glass-Unschärfeeffekt, dynamische Reflexionen und erweiterte Partikel. Ältere GPUs können ruckeln.")};
        string[] hardware={
            T2("Older Core i3/i5 or equivalent · integrated GPU · 4–8 GB RAM","Core i3/i5 datato o equivalente · GPU integrata · 4–8 GB RAM","Core i3/i5 antiguo o equivalente · GPU integrada · 4–8 GB RAM","Ancien Core i3/i5 ou équivalent · GPU intégré · 4–8 Go RAM","Älterer Core i3/i5 oder gleichwertig · integrierte GPU · 4–8 GB RAM"),
            T2("Core i5 8th gen / Ryzen 3–5 or equivalent · 8 GB RAM","Core i5 8ª gen / Ryzen 3–5 o equivalente · 8 GB RAM","Core i5 8.ª gen / Ryzen 3–5 o equivalente · 8 GB RAM","Core i5 8e gén. / Ryzen 3–5 ou équivalent · 8 Go RAM","Core i5 8. Gen. / Ryzen 3–5 oder gleichwertig · 8 GB RAM"),
            T2("Modern Core i5/i7 / Ryzen 5–7 · recent GPU, dedicated preferred · 16 GB RAM","Core i5/i7 / Ryzen 5–7 moderno · GPU recente, preferibilmente dedicata · 16 GB RAM","Core i5/i7 / Ryzen 5–7 moderno · GPU reciente, preferiblemente dedicada · 16 GB RAM","Core i5/i7 / Ryzen 5–7 moderne · GPU récent, dédié de préférence · 16 Go RAM","Moderner Core i5/i7 / Ryzen 5–7 · aktuelle GPU, möglichst dediziert · 16 GB RAM")};
        string[] icons={"M3,15 Q2,3 19,2 Q19,19 5,18 M3,19 L14,8","M2,15 A8,8 0 0 1 18,15 M10,13 L15,7 M4,15 H16","M10,1 L12,7 L19,10 L12,12 L10,19 L8,12 L1,10 L8,7 Z"};
        string[] keys={"NeonGreenBrush","SecondaryBrush","AccentBrush"};
        for(int i=0;i<3;i++){
            Brush ink=R(keys[i],accent);
            var card=new StackPanel();
            var titleRow=new DockPanel{Margin=new Thickness(0,0,0,4)};
            var path=new System.Windows.Shapes.Path{Data=Geometry.Parse(icons[i]),Stroke=ink,StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=18,Height=18,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,7,0)};
            DockPanel.SetDock(path,Dock.Left);titleRow.Children.Add(path);
            titleRow.Children.Add(Text(names[i]+(i==GraphicsProfile?"  ✓":""),14,ink,true));card.Children.Add(titleRow);
            card.Children.Add(Text(descriptions[i],12.5,fg));
            var specs=Text(hardware[i],12,fg);specs.Margin=new Thickness(0,6,0,0);card.Children.Add(specs);
            panel.Children.Add(new Border{Child=card,CornerRadius=new CornerRadius(8),BorderBrush=i==GraphicsProfile?ink:accent,BorderThickness=new Thickness(i==GraphicsProfile?1.5:.6),Background=R("CardFillBrush",OpaquePanelBrush()),Padding=new Thickness(9,7,9,7),Margin=new Thickness(0,7,0,0)});
        }
        var note=Text(T2("Indicative hardware, not certified minimum requirements. GPU and screen resolution matter. Plugin audio quality is unchanged.","Hardware indicativo, non requisiti minimi certificati. Contano GPU e risoluzione dello schermo. Qualità audio dei plugin invariata.","Hardware orientativo, no requisitos mínimos certificados. Importan la GPU y la resolución. La calidad de audio no cambia.","Matériel indicatif, pas d’exigences minimales certifiées. Le GPU et la résolution comptent. Qualité audio inchangée.","Richtwerte, keine zertifizierten Mindestanforderungen. GPU und Auflösung sind wichtig. Audioqualität unverändert."),11.5,fg);
        note.Margin=new Thickness(0,9,0,0);panel.Children.Add(note);
        graphicsHelpTip.Content=panel;
    }
}
