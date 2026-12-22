using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Luma {
    internal static partial class Tests {
        sealed class SampleControls:IDeviceControls {
            public int Volume=54,Brightness=72,Changes;
            public bool Muted,Offline;
            public int? ReadVolume(out bool muted){muted=Muted;return Offline?(int?)null:Volume;}
            public bool WriteVolume(int? v,bool? mute) {
                if(v.HasValue)Volume=v.Value;
                if(mute.HasValue)Muted=mute.Value;
                Changes++;return true;
            }
            public int? ReadBrightness(){return Offline?(int?)null:Brightness;}
            public bool WriteBrightness(int value){Brightness=value;Changes++;return true;}
        }
        static void Pump(int ms) {
            var loop=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
            timer.Tick+=delegate{timer.Stop();loop.Continue=false;};timer.Start();
            Dispatcher.PushFrame(loop);
        }
        static IEnumerable<T> Lookup<T>(DependencyObject obj) where T:DependencyObject {
            if(obj is T)yield return (T)obj;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++)
                foreach(T c in Lookup<T>(VisualTreeHelper.GetChild(obj,i)))yield return c;
        }
        static void Press(Window window,string name) {
            var btn=Lookup<Button>(window).Single(b=>AutomationProperties.GetName(b)==name);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Pair(string folder,string theme) {
            var pair=new DrawingVisual();
            using(var d=pair.RenderOpen()) {
                int x=0;
                foreach(string key in new[]{"quick","time"}) {
                    var raw=File.ReadAllBytes(Path.Combine(folder,"flyout-"+key+"-"+theme+".png"));
                    BitmapSource image;
                    using(var s=new MemoryStream(raw))image=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                    d.DrawImage(image,new Rect(x,0,image.PixelWidth,image.PixelHeight));x+=366;
                }
            }
            var result=new RenderTargetBitmap(732,438,96,96,PixelFormats.Pbgra32);
            result.Render(pair);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(result));
            using(var file=File.Create(Path.Combine(folder,"panels-"+theme+".png")))png.Save(file);
        }
        static void CheckPanels(string root) {
            var screen=new Rect(0,0,1536,864);
            var p=new Preferences{Theme="Dark",Edge=1,Radius=44,Gap=3,Tint=26,Speed=140,Blur=0,Size=28};
            foreach(double height in new[]{334.0,416.0})
            foreach(var bounds in new[]{screen,new Rect(0,0,1024,600),new Rect(0,40,640,405)}) {
                for(int side=0;side<4;side++) {
                    foreach(double t in new[]{0.0,.5,1.0}) {
                        var point=new Point(side==0?60:side==2?bounds.Right-60:bounds.X+bounds.Width*t,
                                            side==1?bounds.Top+60:side==3?bounds.Bottom-60:bounds.Top+bounds.Height*t);
                        var loc=Flyout.Locate(point,side,bounds,height);
                        var border=bounds;border.Inflate(.01,.01);
                        Expect(border.Contains(loc),"flyout stays within monitor");
                        Expect(side==0?loc.Left+11>point.X:side==1?loc.Top+11>point.Y:
                                side==2?loc.Right-11<point.X:loc.Bottom-11<point.Y,"flyout opens inward");
                    }
                }
            }
            Expect(Flyout.GridStart(new DateTime(2024,2,1))==new DateTime(2024,1,29),"February on Thursday");
            Expect(Flyout.GridStart(new DateTime(2026,6,1)).Day==1,"Monday as first day");
            var clock=new DateTime(2026,12,22,20,18,34);
            var anchor=new Point(940,55);
            var battery=new PowerInfo(1,9,74);
            int action=0;string uri=null;
            foreach(string theme in new[]{"Dark","Light"}){
                p.Theme=theme;
                foreach(string key in new[]{"quick","time"}){
                    var device=new SampleControls();
                    var popup=new Flyout(key,p,anchor,screen,device,delegate{return battery;},delegate{return clock;},
                        delegate(byte b){action=b;},delegate(string s){uri=s;});
                    popup.ShowActivated=false;popup.Left=popup.Top=-4000;
                    popup.Show();Pump(340);
                    Expect(popup.IsVisible&&!popup.ShowInTaskbar&&popup.Topmost,"flyout visibility");
                    Render(popup,Path.Combine(root,"flyout-"+key+"-"+theme+".png"));
                    if(key=="time"){
                        var day=Lookup<Button>(popup).First(b=>AutomationProperties.GetName(b).StartsWith("23 "));
                        day.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Expect(popup.SelectedDay.Day==23,"click on number");
                        Press(popup,"Сегодня");
                        Expect(popup.SelectedDay==clock.Date,"today selected");
                        Press(popup,"Следующий месяц");
                        Expect(popup.SelectedDay==new DateTime(2027,1,22),"next year");
                        Press(popup,"Предыдущий месяц");
                        Expect(popup.SelectedDay==clock.Date,"previous year");
                        popup.Browse(-34);
                        Expect(popup.SelectedDay==new DateTime(2024,2,22),"leap month");
                        Press(popup,"Сегодня");
                        Expect(popup.SelectedDay==clock.Date,"today button");
                        Press(popup,"Уведомления");
                        Expect(action==0x4e&&popup.Dismissing,"open native notifications");
                    } else {
                        Expect(device.Changes==0,"opening does not adjust devices");
                        var sliders=Lookup<Slider>(popup).ToArray();
                        Expect(sliders.Length==2&&sliders[0].Value==54&&sliders[1].Value==72,"read sliders");
                        sliders[0].Value=35;sliders[0].Value=31;sliders[1].Value=42;
                        Pump(120);
                        Expect(device.Volume==31&&device.Brightness==42,"slider output on fake devices");
                        Press(popup,"Отключить звук");Pump(100);
                        Expect(device.Muted,"mute fake device");
                        Press(popup,"Быстрые настройки");
                        Expect(action==0x41&&popup.Dismissing,"open native quick settings");
                    }
                }
            }
            p.Theme="Dark";
            Pair(root,"Dark");Pair(root,"Light");
            foreach(string name in new[]{"time","quick"}) {
                var hint=new Peek(new Tile(name,name=="time"?"Календарь и уведомления":"Заряжается · 74%"),anchor,1,false,true,delegate{},p);
                Expect(hint.AllowsTransparency&&hint.Top>=anchor.Y,"glass tooltip near upper dock");
                Render(hint,Path.Combine(root,"hint-"+name+".png"));
                hint.Close();
            }
            var unavailable=new SampleControls{Offline=true};
            var fallback=new Flyout("quick",p,anchor,screen,unavailable,delegate{return new PowerInfo(1,128,255);},
                null,null,delegate(string s){uri=s;});
            fallback.ShowActivated=false;fallback.Left=fallback.Top=-4000;fallback.Show();Pump(280);
            Render(fallback,Path.Combine(root,"fallback.png"));
            Expect(Lookup<Slider>(fallback).All(s=>s.Visibility==Visibility.Collapsed),"fallback actions");
            Press(fallback,"Параметры Bluetooth");
            Expect(uri=="ms-settings:bluetooth"&&!fallback.IsVisible,"bluetooth settings shortcut");
            CheckWifi(root,p,anchor,screen);
            var test=new Flyout("time",p,anchor,screen){Left=-4000,Top=-4000,ShowActivated=false};
            test.Show();Pump(190);test.Dismiss(false);Pump(230);
            Expect(!test.IsVisible,"animated close");
            var native=new DeviceControls();
            try {
                bool muted;
                Console.WriteLine("Read-only device detection: audio={0}, brightness={1}",native.ReadVolume(out muted).HasValue,native.ReadBrightness().HasValue);
            }catch(Exception e){Console.WriteLine("Native controls unavailable: "+e.GetType().Name);}
        }
    }
}
