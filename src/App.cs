using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Reflection;

[assembly:AssemblyTitle("Luma Dock")]
[assembly:AssemblyProduct("Luma Dock")]
[assembly:AssemblyVersion("1.4.0.0")]

namespace Luma {
    internal sealed class Host : IDisposable {
        public Preferences P;
        public readonly ShellLease Lease=new ShellLease();
        public readonly int TaskbarChanged=Win.RegisterWindowMessage("TaskbarCreated");
        public readonly int ShowSettings=Win.RegisterWindowMessage("LumaDock.Open.v1");
        public readonly int ExitMessage=Win.RegisterWindowMessage("LumaDock.Quit.v1");
        public List<Tile> Tiles=new List<Tile>();
        public List<Tile> Active=new List<Tile>();
        public readonly List<string> Order=new List<string>();
        readonly DispatcherTimer pulse=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};
        readonly DispatcherTimer save=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
        readonly DispatcherTimer tray=new DispatcherTimer{Interval=TimeSpan.FromSeconds(12)};
        Dock dock;Settings settings;
        bool closing,hotkey,reading;
        public string ExitKey {get;private set;}
        public Host(Preferences prefs) {
            P=prefs;
            save.Tick+=delegate {SaveNow();};
            pulse.Tick+=delegate {
                try{Lease.Maintain();}catch(Exception ex){SetReplace(false);Error(ex.Message);}
                if(dock!=null)dock.CheckPower();
                ReadTasks();
            };
            tray.Tick+=delegate{tray.Stop();Lease.ShowTray(false);};
        }
        void ReadTasks() {
            if(reading||closing||dock.InTransition)return;
            reading=true;
            var ui=Dispatcher.CurrentDispatcher;
            ThreadPool.QueueUserWorkItem(delegate{
                List<Tile> tasks=null;
                bool? online=null;
                try{online=System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();}catch(Exception){}
                try{tasks=Tasks.Gather();}catch(Exception){}
                ui.BeginInvoke(new Action(delegate{
                    reading=false;
                    if(closing||tasks==null||dock.InTransition)return;
                    if(online.HasValue)dock.SetOnline(online.Value);
                    Active=tasks;Sync();
                }));
            });
        }
        public void Start(bool startup) {
            ShellLease.Recover();
            string run=Registry.GetValue(@"HKEY_CURRENT_USER\"+Store.RunKey,"LumaDock","") as string;
            P.Startup=run!=null&&run.IndexOf(Store.Binary,StringComparison.OrdinalIgnoreCase)>=0;
            Sync();
            dock=new Dock(this);
            dock.Closed+=delegate{if(!closing)Quit();};
            dock.Show();
            hotkey=Win.RegisterHotKey(Win.Handle(dock),501,0x4003,0x7A);
            if(hotkey)ExitKey="Ctrl + Alt + F11";
            else if(Win.RegisterHotKey(Win.Handle(dock),501,0x4006,0x7A)) {
                hotkey=true;ExitKey="Ctrl + Shift + F11";
            }
            if(P.Replace)SetReplace(true);
            ReadTasks();pulse.Start();
            if(!startup)Open();
            dock.RevealFor(2300);
        }
        public void Sync() {
            Tiles=Tasks.Merge(P,Active,Order);
            if(dock!=null)dock.Refresh();
        }
        public void Open() {
            if(closing)return;
            if(settings==null){
                settings=new Settings(this);settings.Closed+=delegate{settings=null;};settings.Show();
            }
            settings.WindowState=WindowState.Normal;settings.Activate();settings.Focus();
        }
        public void DisplayChanged() {
            if(dock==null||closing)return;
            dock.Dispatcher.BeginInvoke(new Action(delegate {
                if(closing)return;
                UpdateLayout(false);
            }),DispatcherPriority.Background);
        }
        public void SetReplace(bool value) {
            try {
                if(value) {
                    Lease.Acquire();
                } else {
                    Lease.Dispose();tray.Stop();
                }
                P.Replace=value;
                UpdateLayout(false);
            } catch(Exception e) {
                Lease.Dispose();P.Replace=false;
                Error(e.Message);
            }
            SaveNow();Redraw();
        }
        public void UpdateLayout(bool show) {
            if(dock==null)return;
            dock.LayoutTiles();
            if(show)dock.RevealFor(1750);
        }
        public void Tray() {Lease.ShowTray(true);tray.Stop();tray.Start();}
        public void Changed() {save.Stop();save.Start();UpdateLayout(true);}
        void SaveNow() {
            save.Stop();
            try{Store.Save(P);}catch(Exception e){Error("Не удалось сохранить настройки. "+e.Message);}
        }
        public void Redraw(){if(settings!=null)settings.Build();}
        public bool Pinned(string key){return P.Pins.Any(p=>Tasks.Same(p.Key,key));}
        public void TogglePin(Pin item) {
            if(!Pinned(item.Key))P.Pins.Add(item);
            else P.Pins.RemoveAll(p=>Tasks.Same(p.Key,item.Key));
            P.Pins=P.Pins.OrderBy(p=>Order.FindIndex(k=>Tasks.Same(k,p.Key))).ToList();
            FinishPins();
        }
        public void Reorder(string a,string b) {
            int from=Order.FindIndex(k=>Tasks.Same(k,a)),to=Order.FindIndex(k=>Tasks.Same(k,b));
            if(from<0||to<0||from==to)return;
            string key=Order[from];Order.RemoveAt(from);Order.Insert(to,key);
            P.Pins=P.Pins.OrderBy(p=>Order.FindIndex(k=>Tasks.Same(k,p.Key))).ToList();FinishPins();
        }
        void FinishPins() {Sync();SaveNow();Redraw();if(dock!=null)dock.RevealFor(1700);}
        public void AddFiles(string[] paths) {
            bool valid=false;
            foreach(string path in paths) {
                if(!Pin.Accepted(path))continue;
                Pin p=Pin.File(path);valid=true;if(!Pinned(p.Key))P.Pins.Add(p);
            }
            if(!valid)Error("Выберите приложение .exe или ярлык .lnk.");
            FinishPins();
        }
        public void Browse(){
            var dlg=new OpenFileDialog{Title="Закрепить приложение",Filter="Программы и ярлыки|*.exe;*.lnk",Multiselect=true,DereferenceLinks=false};
            if(dlg.ShowDialog()==true)AddFiles(dlg.FileNames);
        }
        public void Launch(Pin pin) {try{pin.Launch();}catch(Exception e){Error(e.Message);}}
        public void Error(string message){MessageBox.Show(message,"Luma Dock",MessageBoxButton.OK,MessageBoxImage.Warning);}
        public void Quit() {if(!closing){Dispose();Application.Current.Shutdown();}}
        public void Dispose() {
            if(closing)return;closing=true;
            pulse.Stop();tray.Stop();bool pending=save.IsEnabled;save.Stop();
            if(hotkey&&dock!=null)Win.UnregisterHotKey(Win.Handle(dock),501);
            Lease.Dispose();
            if(pending)SaveNow();
        }
    }

    internal static class Program {
        internal const string Single=@"Local\LumaDock.User.1";
        [STAThread] public static int Main(string[] args) {
            if(args.Length==2&&args[0]=="--watch") {
                try{ShellLease.Watch(Int32.Parse(args[1]));return 0;}catch{return 2;}
            }
            using(var mutex=new Mutex(false,Single)) {
                try {
                    if(!mutex.WaitOne(0)) {
                        var hwnd=Win.FindWindow(null,"LumaDock.Island");
                        if(hwnd!=IntPtr.Zero) {
                            Win.AllowSetForegroundWindow(Win.OwnerPid(hwnd));
                            Win.PostMessage(hwnd,Win.RegisterWindowMessage(args.Contains("--quit")?"LumaDock.Quit.v1":"LumaDock.Open.v1"),IntPtr.Zero,IntPtr.Zero);
                        }
                        return 0;
                    }
                } catch(AbandonedMutexException){}
                try {
                    if(args.Contains("--quit")){ShellLease.Recover();return 0;}
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    Preferences prefs;
                    try{prefs=Store.Load();}
                    catch(Exception) {
                        if(File.Exists(Store.Config))File.Move(Store.Config,Store.Config+"."+DateTime.UtcNow.Ticks+".bak");
                        prefs=Preferences.Defaults();
                        MessageBox.Show("Настройки повреждены. Сохранена резервная копия, загружены стандартные настройки.","Luma Dock");
                    }
                    using(var host=new Host(prefs)) {
                        app.SessionEnding+=delegate{host.Dispose();};
                        app.Exit+=delegate{host.Dispose();};
                        app.DispatcherUnhandledException+=delegate(object s,DispatcherUnhandledExceptionEventArgs e){
                            host.Dispose();e.Handled=true;host.Error("Работа остановлена. "+e.Exception.Message);app.Shutdown(1);
                        };
                        host.Start(args.Contains("--startup"));
                        return app.Run();
                    }
                } catch(Exception e) {
                    try{ShellLease.Recover();}catch{}
                    MessageBox.Show(e.Message,"Luma Dock",MessageBoxButton.OK,MessageBoxImage.Error);return 1;
                } finally {mutex.ReleaseMutex();}
            }
        }
    }
}
