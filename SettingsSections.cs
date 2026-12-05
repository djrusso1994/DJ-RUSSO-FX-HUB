using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DJRussoFXHub;

public partial class MainWindow
{
    private SectionNavigation? settingsNavigation;
    private readonly List<Action> settingsSectionLabels=new();
    private readonly List<Action> settingsSectionResets=new();
    private readonly List<Action> settingsDiagnosticActions=new();
    private void ResetSettingsSections(){foreach(var reset in settingsSectionResets)reset();settingsNavigation?.ResetToTop();}
    private StackPanel BuildSettingsSections(StackPanel settings,UIElement appearance,UIElement behavior,UIElement meters,UIElement security,UIElement support)
    {
        settingsNavigation=new SectionNavigation(this,settings);
        var index=new StackPanel{Margin=new Thickness(0,0,0,12)};
        var title=UsageText(18,true);title.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");title.Margin=new Thickness(0,0,0,8);index.Children.Add(title);
        settingsSectionLabels.Add(()=>title.Text=T2("Contents","Indice","Índice","Sommaire","Inhalt"));
        var links=new UniformGrid{Columns=2,Margin=new Thickness(0,0,0,6)};index.Children.Add(links);
        links.SizeChanged+=(_,e)=>{int cols=e.NewSize.Width<420?1:2;if(links.Columns!=cols)links.Columns=cols;};
        settings.Children.Add(index);
        void Add(Func<string> name,string icon,UIElement content)
        {
            var stack=new StackPanel();
            var card=new Border{Child=stack,CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,0,10),Padding=new Thickness(7)};
            card.SetResourceReference(Border.BackgroundProperty,"CardFillBrush");card.SetResourceReference(Border.BorderBrushProperty,"CardStrokeBrush");
            var header=SectionNavigationButton(name(),icon,out var headerText);header.Margin=new Thickness(0);headerText.FontWeight=FontWeights.SemiBold;
            var grid=(Grid)header.Content;grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var turn=new RotateTransform(0);
            var arrow=new System.Windows.Shapes.Path{Data=Geometry.Parse("M2,4 L10,12 L18,4"),Width=17,Height=13,Stretch=Stretch.Uniform,StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,RenderTransformOrigin=new Point(.5,.5),RenderTransform=turn,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,2,0)};
            arrow.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"SecondaryBrush");Grid.SetColumn(arrow,2);grid.Children.Add(arrow);
            stack.Children.Add(header);
            var panel=new Border{Child=content,Padding=new Thickness(12,10,12,8),Visibility=Visibility.Collapsed};
            stack.Children.Add(panel);
            bool expanded=false;
            void UpdateLabel(){
                headerText.Text=name();
                System.Windows.Automation.AutomationProperties.SetName(header,name());
                System.Windows.Automation.AutomationProperties.SetHelpText(header,expanded?T2("Collapse section","Chiudi sezione","Cerrar sección","Replier la section","Abschnitt einklappen"):T2("Expand section","Apri sezione","Abrir sección","Développer la section","Abschnitt ausklappen"));
            }
            void SetExpanded(bool value){
                if(expanded==value)return;expanded=value;UpdateLabel();
                double from=turn.Angle;turn.BeginAnimation(RotateTransform.AngleProperty,null);turn.Angle=value?180:0;
                if(GraphicsProfile>0)turn.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(from,turn.Angle,TimeSpan.FromMilliseconds(170)){FillBehavior=FillBehavior.Stop});
                double opacity=panel.Opacity;panel.BeginAnimation(UIElement.OpacityProperty,null);
                if(value){
                    panel.Visibility=Visibility.Visible;panel.Opacity=1;
                    if(GraphicsProfile>0)panel.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(190)){FillBehavior=FillBehavior.Stop});
                }else{
                    panel.IsHitTestVisible=false;
                    if(GraphicsProfile==0){panel.Visibility=Visibility.Collapsed;panel.Opacity=1;}
                    else{
                        var fade=new DoubleAnimation(opacity,0,TimeSpan.FromMilliseconds(130)){FillBehavior=FillBehavior.Stop};
                        fade.Completed+=(_,_)=>{if(!expanded){panel.Visibility=Visibility.Collapsed;panel.Opacity=1;}};
                        panel.BeginAnimation(UIElement.OpacityProperty,fade);
                    }
                }
                panel.IsHitTestVisible=value;
            }
            settingsSectionResets.Add(()=>{expanded=false;turn.BeginAnimation(RotateTransform.AngleProperty,null);turn.Angle=0;panel.BeginAnimation(UIElement.OpacityProperty,null);panel.Visibility=Visibility.Collapsed;panel.Opacity=1;panel.IsHitTestVisible=false;UpdateLabel();});
            header.Click+=(_,_)=>SetExpanded(!expanded);
            var jump=SectionNavigationButton(name(),icon,out var jumpText);
            jump.Click+=(_,_)=>{SetExpanded(true);settingsNavigation.Navigate(card);};
            links.Children.Add(jump);settings.Children.Add(card);
            if(HubPerformanceTrace.UiScenario)settingsDiagnosticActions.Add(()=>{SetExpanded(true);settingsNavigation.Navigate(card);});
            settingsSectionLabels.Add(()=>{UpdateLabel();jumpText.Text=name();System.Windows.Automation.AutomationProperties.SetName(jump,name());});
            UpdateLabel();
        }
        Add(()=>T2("Appearance and personalization","Aspetto e personalizzazione","Aspecto y personalización","Apparence et personnalisation","Darstellung und Personalisierung"),"@settings",appearance);
        Add(()=>T2("Startup and behavior","Avvio e comportamento","Inicio y comportamiento","Démarrage et comportement","Start und Verhalten"),"@update",behavior);
        Add(()=>T2("Performance monitor","Monitoraggio prestazioni","Monitor de rendimiento","Suivi des performances","Leistungsmonitor"),"@diagnostic",meters);
        Add(()=>T2("Security and integrity","Sicurezza e integrità","Seguridad e integridad","Sécurité et intégrité","Sicherheit und Integrität"),"@security",security);
        Add(()=>T2("Support the project","Sostieni il progetto","Apoya el proyecto","Soutenez le projet","Unterstütze das Projekt"),"@heart",support);
        RefreshSettingsSections();return index;
    }
    private void RefreshSettingsSections(){foreach(var update in settingsSectionLabels)update();settingsNavigation?.RefreshLabel();}
}
