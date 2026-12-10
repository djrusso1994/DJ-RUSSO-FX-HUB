using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace DJRussoFXHub;

public partial class MainWindow
{
    // One navigation vocabulary for Guide and Settings, including dynamic theme resources.
    private Border SectionIcon(string icon)
    {
        var frame=NeonDialog.CreateProductIcon(icon,(Brush)FindResource("BgBrush"),(Brush)FindResource("SecondaryBrush"));
        frame.SetResourceReference(Border.BackgroundProperty,"BgBrush");
        if(frame.Child is System.Windows.Shapes.Path path)path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"SecondaryBrush");
        return frame;
    }
    private Button SectionNavigationButton(string title,string icon,out TextBlock label)
    {
        var button=new Button{FontFamily=FontFamily,FontSize=14,Padding=new Thickness(8,5,8,5),Margin=new Thickness(0,0,6,6),Cursor=Cursors.Hand,
            Style=(Style)FindResource("WindowControlButton"),BorderThickness=new Thickness(1),MinHeight=42,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        button.SetResourceReference(Control.BackgroundProperty,"CardFillBrush");
        button.SetResourceReference(Control.ForegroundProperty,"FgBrush");
        button.SetResourceReference(Control.BorderBrushProperty,"AccentBrush");
        var content=new Grid{Margin=new Thickness(7,4,7,4)};
        content.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        content.Children.Add(SectionIcon(icon));
        label=new TextBlock{Text=title,FontSize=14,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        label.SetResourceReference(TextBlock.ForegroundProperty,"FgBrush");
        Grid.SetColumn(label,1);content.Children.Add(label);button.Content=content;
        var shift=new TranslateTransform();button.RenderTransform=shift;
        button.MouseEnter+=(_,_)=>{
            if(GraphicsProfile==0)return;
            var ink=(TryFindResource("SecondaryBrush") as SolidColorBrush)?.Color??Colors.Cyan;
            button.Effect=new DropShadowEffect{Color=ink,BlurRadius=9,ShadowDepth=0,Opacity=.45};
            shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop,
                KeyFrames=new DoubleKeyFrameCollection{new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)),new EasingDoubleKeyFrame(-3,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(95))),new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(230)))}});
        };
        button.MouseLeave+=(_,_)=>{button.Effect=null;shift.BeginAnimation(TranslateTransform.YProperty,null);};
        button.Unloaded+=(_,_)=>{button.Effect=null;shift.BeginAnimation(TranslateTransform.YProperty,null);};
        return button;
    }
    private sealed class SectionNavigation
    {
        private readonly MainWindow hub;
        private readonly StackPanel body;
        private readonly DispatcherTimer returnTimer=new(DispatcherPriority.Render),highlightTimer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(1800)};
        private readonly Stopwatch clock=new();
        private ScrollViewer? scroll;
        private Button? up;
        private Border? highlighted;
        private Thickness oldThickness;
        private Brush? oldBrush;
        private Effect? oldEffect;
        private Transform? oldTransform;
        private double start;
        private bool shown,genericTop;
        public SectionNavigation(MainWindow hub,StackPanel body)
        {
            this.hub=hub;this.body=body;
            highlightTimer.Tick+=(_,_)=>ClearHighlight();
            returnTimer.Tick+=(_,_)=>{
                if(scroll==null){Cancel();return;}
                double p=Math.Min(1,clock.Elapsed.TotalMilliseconds/350d);
                scroll.ScrollToVerticalOffset(start*Math.Pow(1-p,3));
                if(p>=1){Cancel();scroll.ScrollToTop();}
            };
        }
        public void Navigate(Border target)
        {
            if(scroll==null||!target.IsLoaded)return;
            Cancel();ClearHighlight();scroll.UpdateLayout();
            double y=target.TransformToAncestor(body).Transform(new Point(0,0)).Y+body.Margin.Top;
            scroll.ScrollToVerticalOffset(Math.Max(0,y-14));
            if(hub.GraphicsProfile==0)return;
            highlighted=target;oldThickness=target.BorderThickness;oldBrush=target.BorderBrush;oldEffect=target.Effect;oldTransform=target.RenderTransform;
            var shift=new TranslateTransform();target.RenderTransform=shift;
            target.BorderBrush=(Brush)hub.FindResource("SecondaryBrush");target.BorderThickness=new Thickness(1);
            var ink=(hub.TryFindResource("SecondaryBrush") as SolidColorBrush)?.Color??Colors.Cyan;
            target.Effect=new DropShadowEffect{Color=ink,BlurRadius=14,ShadowDepth=0,Opacity=.65};
            var bounce=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            foreach(var key in new[]{(0,0d),(120,-6d),(240,0d),(360,-3d),(480,0d)})
                bounce.KeyFrames.Add(new EasingDoubleKeyFrame(key.Item2,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(key.Item1))));
            shift.BeginAnimation(TranslateTransform.YProperty,bounce);
            highlightTimer.Start();
        }
        private void ClearHighlight()
        {
            highlightTimer.Stop();
            if(highlighted==null)return;
            highlighted.RenderTransform=oldTransform??Transform.Identity;highlighted.Effect=oldEffect;
            highlighted.BorderThickness=oldThickness;
            // Keep the theme binding for settings cards, rather than a stale brush snapshot.
            if(oldThickness.Left>0)highlighted.SetResourceReference(Border.BorderBrushProperty,"CardStrokeBrush");
            else highlighted.BorderBrush=oldBrush;
            highlighted=null;
        }
        private void Cancel(){returnTimer.Stop();clock.Stop();}
        public void RefreshLabel()
        {
            if(up==null)return;
            string label=genericTop?hub.T2("Back to top","Torna in alto","Volver arriba","Retour en haut","Nach oben"):hub.T2("Back to contents","Torna all'indice","Volver al índice","Retour au sommaire","Zurück zum Inhaltsverzeichnis");
            up.ToolTip=label;System.Windows.Automation.AutomationProperties.SetName(up,label);
        }
        public void ResetToTop(){Cancel();ClearHighlight();scroll?.ScrollToTop();}
        public Grid Attach(ScrollViewer viewer,FrameworkElement index,bool bottom=false,bool topOnly=false)
        {
            scroll=viewer;genericTop=topOnly;
            viewer.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=(Style)hub.FindResource("NeonGuideScrollBar");
            var overlay=new Grid();overlay.Children.Add(viewer);
            var button=new Button{Width=42,Height=42,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=bottom?VerticalAlignment.Bottom:VerticalAlignment.Top,
                Margin=bottom?new Thickness(0,0,23,12):new Thickness(0,18,29,0),BorderThickness=new Thickness(1),Cursor=Cursors.Hand,Visibility=Visibility.Collapsed,
                Opacity=0,IsHitTestVisible=false,IsTabStop=false,RenderTransformOrigin=new Point(.5,.5),RenderTransform=new TranslateTransform()};
            up=button;RefreshLabel();
            button.SetResourceReference(Control.BackgroundProperty,"CardFillBrush");
            button.SetResourceReference(Control.ForegroundProperty,"SecondaryBrush");
            button.SetResourceReference(Control.BorderBrushProperty,"AccentBrush");
            var arrow=new System.Windows.Shapes.Path{Data=Geometry.Parse("M2,12 L10,4 L18,12"),Width=20,Height=16,Stretch=Stretch.Uniform,StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
            arrow.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"SecondaryBrush");button.Content=arrow;
            var frame=new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
            frame.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Button.BorderBrushProperty));
            frame.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Button.BorderThicknessProperty));
            frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
            var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            frame.AppendChild(presenter);button.Template=new ControlTemplate(typeof(Button)){VisualTree=frame};overlay.Children.Add(button);
            void Refresh(){
                if(!index.IsLoaded||!viewer.IsLoaded)return;
                double end=bottom?0:index.TransformToAncestor(body).Transform(new Point(0,0)).Y+index.ActualHeight+body.Margin.Top;
                bool show=viewer.ScrollableHeight>0&&viewer.VerticalOffset>(bottom?Math.Min(40,viewer.ScrollableHeight/2):Math.Min(end,Math.Max(24,viewer.ScrollableHeight/2)));
                if(show==shown)return;shown=show;button.IsHitTestVisible=show;button.IsTabStop=show;
                double from=button.Opacity;button.BeginAnimation(UIElement.OpacityProperty,null);
                if(show)button.Visibility=Visibility.Visible;
                button.Opacity=show?(bottom ? .72 : 1):0;
                if(hub.GraphicsProfile==0){if(!show)button.Visibility=Visibility.Collapsed;return;}
                var fade=new DoubleAnimation(from,show?(bottom ? .72 : 1):0,TimeSpan.FromMilliseconds(160)){FillBehavior=FillBehavior.Stop};
                fade.Completed+=(_,_)=>{if(!shown)button.Visibility=Visibility.Collapsed;};
                button.BeginAnimation(UIElement.OpacityProperty,fade);
            }
            viewer.ScrollChanged+=(_,_)=>Refresh();viewer.Loaded+=(_,_)=>Refresh();
            button.MouseEnter+=(_,_)=>{
                button.SetResourceReference(Control.BorderBrushProperty,"SecondaryBrush");
                if(bottom){button.BeginAnimation(UIElement.OpacityProperty,null);button.Opacity=1;}
                if(hub.GraphicsProfile==0)return;
                var ink=(hub.TryFindResource("SecondaryBrush") as SolidColorBrush)?.Color??Colors.Cyan;
                button.Effect=new DropShadowEffect{Color=ink,BlurRadius=12,ShadowDepth=0,Opacity=.65};
                var bounce=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
                foreach(var key in new[]{(0,0d),(110,-3d),(240,0d)})
                    bounce.KeyFrames.Add(new EasingDoubleKeyFrame(key.Item2,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(key.Item1))));
                button.RenderTransform.BeginAnimation(TranslateTransform.YProperty,bounce);
            };
            button.MouseLeave+=(_,_)=>{button.RenderTransform.BeginAnimation(TranslateTransform.YProperty,null);button.SetResourceReference(Control.BorderBrushProperty,"AccentBrush");button.Effect=null;if(bottom&&shown){button.BeginAnimation(UIElement.OpacityProperty,null);button.Opacity=.72;}};
            viewer.PreviewMouseWheel+=(_,_)=>Cancel();viewer.PreviewMouseDown+=(_,_)=>Cancel();viewer.PreviewKeyDown+=(_,_)=>Cancel();
            button.Click+=(_,_)=>{
                Cancel();start=viewer.VerticalOffset;viewer.Focus();
                if(hub.GraphicsProfile==0){viewer.ScrollToTop();return;}
                returnTimer.Interval=TimeSpan.FromMilliseconds(hub.GraphicsProfile==2&&(RenderCapability.Tier>>16)==2?16:33);
                clock.Restart();returnTimer.Start();
            };
            overlay.Unloaded+=(_,_)=>{Cancel();ClearHighlight();button.Effect=null;button.BeginAnimation(UIElement.OpacityProperty,null);shown=false;button.Visibility=Visibility.Collapsed;button.Opacity=0;button.IsHitTestVisible=false;button.IsTabStop=false;};
            return overlay;
        }
    }
}
