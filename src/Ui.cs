using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Media.Effects;

namespace Luma {
    internal class Ui {
        internal readonly string Surface,Side,Card,Ink,Sub,Edge,Accent,OnAccent,Selected,Hover;
        internal readonly bool Light;
        readonly ControlTemplate buttonTemplate,switchTemplate,sliderTemplate;
        public Ui(bool light) {
            Light=light;
            Surface=light?"#F3F6FA":"#111922";Side=light?"#E9EFF4":"#0D141D";Card=light?"#FFFFFF":"#1A2430";
            Ink=light?"#142636":"#F0F6FC";Sub=light?"#506477":"#A8B9CC";Edge=light?"#DCE3EC":"#293747";
            Accent=light?"#057767":"#74EBCE";OnAccent=light?"#FFFFFF":"#072721";
            Selected=light?"#D2EAE8":"#193735";Hover=light?"#120C2744":"#16F2FFFF";
            buttonTemplate=Template(@"<ControlTemplate TargetType='Button'>
             <Border x:Name='bg' CornerRadius='9' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>
              <Grid><Border x:Name='hover' CornerRadius='9'/><ContentPresenter Margin='{TemplateBinding Padding}' VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' RecognizesAccessKey='False'/></Grid>
             </Border><ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hover' Property='Background' Value='%hover%'/></Trigger>
              <Trigger Property='IsPressed' Value='True'><Setter TargetName='bg' Property='Opacity' Value='.72'/></Trigger>
              <Trigger Property='IsEnabled' Value='False'><Setter TargetName='bg' Property='Opacity' Value='.42'/></Trigger>
             </ControlTemplate.Triggers></ControlTemplate>");
            switchTemplate=Template(@"<ControlTemplate TargetType='CheckBox'>
             <Border x:Name='rail' Background='#728197' CornerRadius='11' Width='40' Height='22'>
              <Ellipse x:Name='thumb' Width='16' Height='16' Fill='White' HorizontalAlignment='Left' Margin='3,0'/>
             </Border><ControlTemplate.Triggers>
              <Trigger Property='IsChecked' Value='True'><Setter TargetName='rail' Property='Background' Value='%accent%'/><Setter TargetName='thumb' Property='HorizontalAlignment' Value='Right'/><Setter TargetName='thumb' Property='Fill' Value='%on%'/></Trigger>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='rail' Property='Opacity' Value='.82'/></Trigger>
              <Trigger Property='IsEnabled' Value='False'><Setter TargetName='rail' Property='Opacity' Value='.4'/></Trigger>
             </ControlTemplate.Triggers></ControlTemplate>");
            sliderTemplate=Template(@"<ControlTemplate TargetType='Slider'>
             <Grid Height='24' Background='Transparent'>
              <Track x:Name='PART_Track' VerticalAlignment='Center'>
               <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='4' CornerRadius='2' Background='%accent%'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
               <Track.Thumb><Thumb Width='16' Height='16'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='%accent%' Stroke='%card%' StrokeThickness='1'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
               <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='4' CornerRadius='2' Background='#60778C'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
              </Track></Grid></ControlTemplate>");
        }
        ControlTemplate Template(string source) {
            string markup=source.Replace("<ControlTemplate TargetType=", "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType=");
            return (ControlTemplate)XamlReader.Parse(markup.Replace("%hover%",Hover).Replace("%accent%",Accent).Replace("%card%",Card).Replace("%on%",OnAccent));
        }
        public static SolidColorBrush Brush(string hex) { var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b; }
        public static TextBlock Label(string s,double size,string color,bool semibold=false) {
            return new TextBlock{Text=s,FontSize=size,Foreground=Brush(color),FontWeight=semibold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        }
        public static TextBlock Glyph(string icon,double size,string color) {
            var t=Label(icon,size,color);t.FontFamily=new FontFamily("Segoe Fluent Icons");return t;
        }
        public static T Put<T>(Panel parent,T child,int col=0,int row=0) where T:UIElement {
            Grid.SetColumn(child,col);Grid.SetRow(child,row);parent.Children.Add(child);return child;
        }
        public static Grid Cols(params double[] widths) {
            var g=new Grid();
            foreach(double v in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=v<0?new GridLength(1,GridUnitType.Star):v==0?GridLength.Auto:new GridLength(v)});
            return g;
        }
        public Button Button(object text,Action action,bool primary=false) {
            var b=new Button{Content=text,Height=36,Foreground=Brush(primary?OnAccent:Ink),Background=Brush(primary?Accent:Edge),
                Padding=new Thickness(13,0,13,0),FontSize=13,FontWeight=FontWeights.SemiBold,Template=buttonTemplate,
                Cursor=Cursors.Hand,BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Center};
            b.Click+=delegate{action();};return b;
        }
        public Button Symbol(string symbol,string name,Action action) {
            var b=Button(Glyph(symbol,15,Sub),action);b.Width=32;b.Height=32;b.Padding=new Thickness(0);b.ToolTip=name;b.Background=Brushes.Transparent;
            System.Windows.Automation.AutomationProperties.SetName(b,name);return b;
        }
        public CheckBox Toggle(string label,bool value,Action<bool> save) {
            var c=new CheckBox{IsChecked=value,Template=switchTemplate,Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center};
            System.Windows.Automation.AutomationProperties.SetName(c,label);c.Click+=delegate{save(c.IsChecked==true);};return c;
        }
        public Slider Slider(string label,int value,int min,int max,Action<int> save) {
            var s=new Slider{Minimum=min,Maximum=max,Value=value,IsSnapToTickEnabled=true,TickFrequency=1,IsMoveToPointEnabled=true,
                Width=170,Template=sliderTemplate,Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center};
            System.Windows.Automation.AutomationProperties.SetName(s,label);
            s.ValueChanged+=delegate{save((int)s.Value);};return s;
        }
        public Border PanelCard(UIElement child,double padding=0) {
            return new Border{CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(1),BorderBrush=Brush(Edge),Background=Brush(Card),Child=child,Padding=new Thickness(padding)};
        }
        public static void Frame(Window w,UIElement content,Ui ui) {
            if(!w.AllowsTransparency) {
                w.WindowStyle=WindowStyle.None;w.AllowsTransparency=true;w.Background=Brushes.Transparent;
                w.ResizeMode=ResizeMode.NoResize;w.FontFamily=new FontFamily("Segoe UI");w.FontSize=14;
                w.WindowStartupLocation=WindowStartupLocation.CenterScreen;w.Icon=Mark.Logo();
            }
            w.Content=new Border{Background=Brush(ui.Surface),BorderBrush=Brush(ui.Edge),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(20),
                Child=content,Margin=new Thickness(14),Effect=new DropShadowEffect{Opacity=.36,ShadowDepth=4,BlurRadius=19,Color=Colors.Black}};
            w.UseLayoutRounding=true;
        }
        public static void Drag(Window w,FrameworkElement el) {
            el.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){if(e.LeftButton==MouseButtonState.Pressed)w.DragMove();};
        }
    }
}
