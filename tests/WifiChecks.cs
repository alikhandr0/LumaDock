using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Xml;

namespace Luma {
    internal static partial class Tests {
        sealed class SampleWifi:IWifi {
            internal int Requests,Scans,Changes,Length;
            internal bool Blocked,Empty,Remember;
            internal string Last,Problem;
            internal int Delay;
            public List<WifiNetwork> List(bool scan) {
                Requests++;if(scan)Scans++;
                if(Delay>0)System.Threading.Thread.Sleep(Delay);
                if(Blocked)throw new WifiProblem("Нет доступа к сетям");
                if(Empty)return new List<WifiNetwork>();
                return WifiNetwork.Sorted(new[]{
                    new WifiNetwork{Name="Studio",Hex="01",Secure=true,Available=true,Auth=7,Cipher=4,Quality=78,Profile="Office"},
                    new WifiNetwork{Name="Luma Home",Hex="02",Secure=true,Available=true,Auth=9,Cipher=4,Quality=96,Profile="Home",Connected=true},
                    new WifiNetwork{Name="Terrace",Hex="03",Secure=true,Available=true,Auth=7,Cipher=4,Quality=64},
                    new WifiNetwork{Name="Library",Hex="04",Secure=false,Available=true,Auth=1,Cipher=0,Quality=43},
                    new WifiNetwork{Name="Campus",Hex="05",Secure=true,Available=true,Auth=6,Cipher=4,Quality=22},
                    new WifiNetwork{Name="Luma Home",Hex="02",Secure=true,Available=true,Auth=9,Cipher=4,Quality=98}
                });
            }
            public string Change(WifiNetwork target,SecureString password,bool remember) {
                Changes++;Last=target.Name;Length=password==null?0:password.Length;Remember=remember;
                return Problem;
            }
        }
        static void NetworkPress(Flyout f,string name) {
            var b=Lookup<Button>(f).Single(btn=>AutomationProperties.GetName(btn).StartsWith(name+" · "));
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void CheckWifi(string root,Preferences p,Point anchor,Rect screen) {
            Expect(Marshal.SizeOf(typeof(NativeWifi.Network))==628&&Marshal.SizeOf(typeof(NativeWifi.Adapter))==532&&
                Marshal.SizeOf(typeof(NativeWifi.Request))==40,"native WLAN layout");
            var sample=new NativeWifi.Network{Type=1,Length=3,Ssid=new byte[]{65,0,38},Auth=7,Cipher=4,Connectable=1,Quality=123,
                Flags=3,Secure=1,Profile="Home"};
            var n=sample.Item(Guid.Empty);
            Expect(n.Hex=="410026"&&n.Name=="A\uFFFD&"&&n.Quality==100&&n.Connected&&n.Saved,"raw SSID preserved");
            sample.Length=0;Expect(sample.Item(Guid.Empty)==null,"skip hidden networks");
            foreach(var target in new SampleWifi().List(false).Where(x=>x.Personal||x.Open)) {
                using(var data=new SecureString()) {
                    const string synthetic="Abc&<>123";
                    foreach(char c in synthetic)data.AppendChar(c);
                    using(var xml=NativeWifi.TemporaryProfile(target,data)) {
                        IntPtr ptr=Marshal.SecureStringToGlobalAllocUnicode(xml);
                        try {
                            var doc=new XmlDocument{XmlResolver=null};doc.LoadXml(Marshal.PtrToStringUni(ptr));
                            Expect(doc.GetElementsByTagName("hex")[0].InnerText==target.Hex,"profile network id");
                            Expect(doc.GetElementsByTagName("authentication")[0].InnerText==
                                (target.Open?"open":target.Auth==9?"WPA3SAE":"WPA2PSK"),"security mode");
                            var keys=doc.GetElementsByTagName("keyMaterial");
                            Expect(target.Open?keys.Count==0:keys[0].InnerText==synthetic,"password escaping");
                        }finally{Marshal.ZeroFreeGlobalAllocUnicode(ptr);}
                    }
                }
            }
            foreach(var theme in new[]{"Light","Dark"}) {
                p.Theme=theme;
                var api=new SampleWifi();string uri=null;
                var pop=new Flyout("quick",p,anchor,screen,new SampleControls(),null,null,null,s=>uri=s,api)
                    {ShowActivated=false,Left=-4000,Top=-4000};
                pop.Show();Pump(215);
                Expect(api.Requests==0,"no Wi-Fi request on power view");
                Press(pop,"Выбрать сеть Wi-Fi");Pump(220);
                Expect(uri==null&&pop.IsVisible&&api.Requests==1&&api.Changes==0,"open list in place");
                var list=Lookup<ScrollViewer>(pop).Single(x=>x.IsVisible&&x.Content is StackPanel);
                Expect(list.ScrollableHeight>0&&((StackPanel)list.Content).Children.Count==5,"scroll and de-duplicate");
                Expect(AutomationProperties.GetName(((StackPanel)list.Content).Children[0]).Contains("Подключено"),"current first");
                Render(pop,Path.Combine(root,"wifi-"+theme+".png"));
                Press(pop,"Обновить сети");Pump(120);
                Expect(api.Scans==1&&api.Changes==0,"refresh only");
                NetworkPress(pop,"Campus");Pump(80);
                Expect(!Lookup<PasswordBox>(pop).Any()&&api.Changes==0,"unsupported authentication");
                Press(pop,"Назад");Pump(80);
                NetworkPress(pop,"Terrace");Pump(200);
                Render(pop,Path.Combine(root,"join-"+theme+".png"));
                var field=Lookup<PasswordBox>(pop).Single();
                field.Password="test";
                Press(pop,"Подключиться");Pump(50);
                Expect(api.Changes==0&&field.IsVisible,"short key validation");
                field.Password="test-only";
                var toggle=Lookup<CheckBox>(pop).Single(b=>b.IsVisible);
                Expect(toggle.IsChecked==false,"saving is opt-in");
                toggle.IsChecked=true;toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Press(pop,"Подключиться");Pump(140);
                Expect(field.Password.Length==0&&api.Remember&&api.Length==9&&api.Last=="Terrace","new connection through test adapter");
                NetworkPress(pop,"Studio");Press(pop,"Подключиться");Pump(120);
                Expect(api.Last=="Studio"&&api.Length==0&&!api.Remember,"use saved profile");
                NetworkPress(pop,"Luma Home");Press(pop,"Отключиться");Pump(120);
                Expect(api.Last=="Luma Home"&&api.Changes==3,"disconnect selected network");
                api.Problem="Ошибка подключения";
                NetworkPress(pop,"Library");Press(pop,"Подключиться");Pump(120);
                Expect(api.Last=="Library"&&api.Length==0&&Lookup<TextBlock>(pop).Any(t=>t.Text.StartsWith(api.Problem)),"open and handle failure");
                api.Empty=true;Press(pop,"Обновить сети");Pump(80);
                Expect(Lookup<TextBlock>(pop).Any(t=>t.Text.StartsWith("Сети не найдены")),"no results");
                api.Empty=false;api.Blocked=true;Press(pop,"Обновить сети");Pump(100);
                Expect(Lookup<TextBlock>(pop).Any(t=>t.Text=="Нет доступа к сетям")&&uri==null,"permission fallback");
                Press(pop,"Назад");Pump(160);
                Expect(Lookup<Slider>(pop).Any(s=>s.IsVisible),"return to quick panel");
                api.Blocked=false;api.Delay=120;
                Press(pop,"Выбрать сеть Wi-Fi");Press(pop,"Назад");Pump(190);
                Expect(Lookup<Slider>(pop).Any(s=>s.IsVisible),"stale scan ignored");
                Press(pop,"Выбрать сеть Wi-Fi");Press(pop,"Список сетей Windows");Pump(210);
                Expect(!pop.IsVisible&&uri=="ms-availablenetworks:","native picker on demand");
            }
        }
    }
}
