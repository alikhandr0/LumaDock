using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using KeyCode=System.Windows.Input.Key;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Luma {
    // The content is laid out at a constant size. On small screens only the
    // visual container scales, never the placement coordinates of the anchor.
    internal sealed partial class Flyout : Window {
        const double BodyWidth=344, Shadow=11, Gap=9;
        readonly Preferences prefs;
        readonly Ui ui;
        readonly int edge;
        readonly Grid root;
        readonly StackPanel body;
        readonly Surface surface;
        readonly DispatcherTimer refresh;
        readonly IDeviceControls controls;
        readonly Func<PowerInfo> readPower;
        readonly Func<DateTime> clock;
        readonly Action<byte> systemAction;
        readonly Action<string> settingsAction;
        readonly string primary,secondary,soft,pane,rule;
        readonly int duration;
        bool closed,dismissing,ready;
        public readonly string Key;
        public bool Dismissing {get{return dismissing||closed;}}
        public Flyout(string key,Preferences p,Point anchor,Rect available,IDeviceControls devices=null,
            Func<PowerInfo> power=null,Func<DateTime> now=null,Action<byte> system=null,Action<string> settings=null,
            IWifi wifiService=null) {
            if(key!="time"&&key!="quick")throw new ArgumentException("Unknown panel");
            Key=key;edge=p.Edge;prefs=p;ui=new Ui(p.Light);
            controls=devices??new DeviceControls();
            wifi=wifiService??new NativeWifi();
            readPower=power??PowerInfo.Read;
            clock=now??delegate{return DateTime.Now;};
            systemAction=system??Win.Keys;
            settingsAction=settings??delegate(string uri){Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});};
            primary=ui.Light?"#112333":"#F7FBFF";secondary=ui.Light?"#394D5B":"#D8E6F2";
            soft=ui.Light?"#546672":"#AFBFD0";
            pane=ui.Light?"#69FFFFFF":"#2E0C1725";
            rule=ui.Light?"#25102C44":"#35FFFFFF";
            duration=Math.Max(105,Math.Min(230,p.Speed));
            Title=key=="time"?"Luma Dock · Календарь":"Luma Dock · Питание";
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true;Background=Brushes.Transparent;
            ShowInTaskbar=false;Topmost=true;WindowStartupLocation=WindowStartupLocation.Manual;
            FontFamily=new FontFamily("Segoe UI");UseLayoutRounding=true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);

            double natural=key=="time"?416:334;
            Rect where=Locate(anchor,edge,available,natural);
            Left=where.X;Top=where.Y;Width=where.Width;Height=where.Height;
            root=new Grid{Width=BodyWidth+Shadow*2,Height=natural+Shadow*2};
            surface=Ui.Put(root,new Surface(p,ui.Light));
            body=Ui.Put(root,new StackPanel{Margin=new Thickness(Shadow+22,Shadow+18,Shadow+22,Shadow+14)});
            Content=new Viewbox{Stretch=Stretch.Uniform,Child=root};
            if(key=="time")BuildCalendar();else BuildQuick();
            refresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(980)};
            refresh.Tick+=delegate {RefreshValues();};
            SourceInitialized+=delegate{Win.AsTool(this,false);};
            Loaded+=delegate {
                if(ready||closed)return;
                ready=true;refresh.Start();
                if(Key=="quick"){sound.Refresh();brightness.Refresh();}
                if(!dismissing)Animate(true);
            };
            PreviewKeyDown+=HandleKey;
            Deactivated+=delegate{if(!closed&&!dismissing)Dismiss(false);};
            Closed+=delegate{
                closed=true;refresh.Stop();
                ClearWifi();
                if(sound!=null)sound.Stop();
                if(brightness!=null)brightness.Stop();
                surface.Texture=null;
            };
        }
        internal static Rect Locate(Point anchor,int edge,Rect screen,double bodyHeight) {
            double w=BodyWidth+2*Shadow,h=bodyHeight+2*Shadow;
            double pad=Gap-Shadow;
            double availableWidth=edge==0?screen.Right-anchor.X-pad:edge==2?anchor.X-screen.Left-pad:screen.Width;
            double availableHeight=edge==1?screen.Bottom-anchor.Y-pad:edge==3?anchor.Y-screen.Top-pad:screen.Height;
            double scale=Math.Max(.01,Math.Min(1,Math.Min(availableWidth/w,availableHeight/h)));
            w*=scale;h*=scale;
            double x=edge==0?anchor.X+pad:edge==2?anchor.X-pad-w:anchor.X-w*.5;
            double y=edge==1?anchor.Y+pad:edge==3?anchor.Y-pad-h:anchor.Y-h*.5;
            x=Math.Max(screen.X,Math.Min(screen.Right-w,Math.Round(x)));
            y=Math.Max(screen.Y,Math.Min(screen.Bottom-h,Math.Round(y)));
            return new Rect(x,y,w,h);
        }
        public void Open() {
            if(prefs.Blur>0) {
                double pad=Shadow*Width/(BodyWidth+2*Shadow);
                var rect=new Rect(Left+pad,Top+pad,Width-2*pad,Height-2*pad);
                surface.Texture=Glass.Sample(rect,prefs.Blur,prefs.Radius);
            }
            root.Opacity=0;Show();Activate();
        }
        void Animate(bool open) {
            double x=edge==0?-6:edge==2?6:0,y=edge==1?-6:edge==3?6:0;
            double fx=edge==0?0:edge==2?1:.5,fy=edge==1?0:edge==3?1:.5;
            var time=new Duration(TimeSpan.FromMilliseconds(open?duration:Math.Min(100,duration*.58)));
            var easing=new CubicEase{EasingMode=open?EasingMode.EaseOut:EasingMode.EaseIn};
            var move=new TranslateTransform();
            var scale=new ScaleTransform();
            var transform=new TransformGroup();transform.Children.Add(scale);transform.Children.Add(move);
            root.RenderTransformOrigin=new Point(fx,fy);root.RenderTransform=transform;
            var alpha=new DoubleAnimation(open?0:root.Opacity,open?1:0,time){EasingFunction=easing};
            var size=new DoubleAnimation(open?.978:1,open?1:.985,time){EasingFunction=easing};
            move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(open?x:0,open?0:x,time){EasingFunction=easing});
            move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(open?y:0,open?0:y,time){EasingFunction=easing});
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,size);scale.BeginAnimation(ScaleTransform.ScaleYProperty,size);
            if(!open)alpha.Completed+=delegate{if(!closed)Close();};
            root.BeginAnimation(UIElement.OpacityProperty,alpha);
        }
        public void Dismiss(bool immediate) {
            if(closed)return;
            if(immediate){Close();return;}
            if(dismissing)return;
            dismissing=true;refresh.Stop();IsHitTestVisible=false;
            if(!ready)Close();else Animate(false);
        }
        void HandleKey(object sender,KeyEventArgs e) {
            if(e.Key==KeyCode.Escape){e.Handled=true;if(WifiVisible)BackWifi();else Dismiss(false);return;}
            if(Key=="time")CalendarKey(e);
        }
        void Launch(string uri) {
            Dismiss(true);
            try {settingsAction(uri);}
            catch(Exception e){MessageBox.Show(e.Message,"Luma Dock",MessageBoxButton.OK,MessageBoxImage.Warning);}
        }
        void RefreshValues() {
            if(Dismissing)return;
            if(Key=="time")RefreshClock();else if(WifiVisible)TickWifi();else RefreshQuick();
        }
        Grid Row(double h,params double[] widths) {
            var g=Ui.Put(body,Ui.Cols(widths));g.Height=h;return g;
        }
        void Separator(double top,double bottom) {
            Ui.Put(body,new Border{Height=1,Background=Ui.Brush(rule),Margin=new Thickness(1,top,1,bottom)});
        }
        Button IconButton(string glyph,string title,Action act) {
            var b=ui.Symbol(glyph,title,act);
            b.Content=Ui.Glyph(glyph,16,secondary);b.Height=32;b.Width=32;return b;
        }
        void Footer(string name,string symbol,string chord,byte shortcut) {
            var row=Ui.Cols(29,-1,0,26);
            Ui.Put(row,Ui.Glyph(symbol,16,primary));Ui.Put(row,Ui.Label(name,13,primary,true),1);
            Ui.Put(row,Ui.Label(chord,12,secondary),2);
            var chevron=Ui.Put(row,Ui.Glyph("\uE76C",11,secondary),3);
            chevron.HorizontalAlignment=HorizontalAlignment.Right;
            var b=Ui.Put(body,ui.Button(row,delegate{Dismiss(true);systemAction(shortcut);}));
            b.Background=Brushes.Transparent;b.Height=37;b.Padding=new Thickness(6,0,6,0);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            AutomationProperties.SetName(b,name);
        }
        sealed class Surface:FrameworkElement {
            readonly Preferences p;
            readonly bool light;
            public ImageSource Texture;
            public Surface(Preferences prefs,bool isLight){p=prefs;light=isLight;}
            protected override void OnRender(DrawingContext d) {
                var r=new Rect(Shadow,Shadow,ActualWidth-2*Shadow,ActualHeight-2*Shadow);
                Paint.Lens(d,r,p.Radius,p,light,Texture,1,.29,1,true);
            }
        }
    }
}
