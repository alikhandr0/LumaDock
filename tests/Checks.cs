using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Interop;
using System.Reflection;
using System.Windows.Threading;

namespace Luma {
    internal static partial class Tests {
        sealed class FakeTaskbar:Taskbar {
            internal int Flags;
            public bool Shown=true;
            public IntPtr Bar=new IntPtr(101);
            public override IntPtr Handle { get{return Bar;} }
            public override int ReadState(IntPtr h){return Flags;}
            public override void State(IntPtr h,int flags){Flags=flags;}
            public override void Show(IntPtr h,bool display){Shown=display;}
            public override bool Visible(IntPtr h){return Shown;}
        }
        static void CheckShell() {
            for(int initial=0;initial<=3;initial++) {
                var panel=new FakeTaskbar{Flags=initial};
                var lease=new ShellLease(panel){PrepareGuard=delegate{}};
                lease.Acquire();
                Expect(lease.Active&&!panel.Shown&&panel.Flags==(initial|1),"hide shell");
                lease.ShowTray(true);lease.Maintain();
                Expect(panel.Shown&&(panel.Flags&1)==0,"temporary tray");
                lease.ShowTray(false);panel.Shown=true;panel.Bar=new IntPtr(202);panel.Flags=0;
                lease.Maintain();
                Expect(!panel.Shown&&panel.Flags==(initial|1),"Explorer restart");
                lease.Dispose();
                Expect(panel.Shown&&panel.Flags==initial&&!lease.Active,"exit restores state");
                lease.Acquire();ShellLease.Restore(panel);
                Expect(panel.Shown&&panel.Flags==initial,"orphan recovery");
                lease.Dispose();
                lease.PrepareGuard=delegate{throw new InvalidOperationException();};
                bool fail=false;
                try{lease.Acquire();}catch(InvalidOperationException){fail=true;}
                Expect(fail&&panel.Shown&&!lease.Active&&panel.Flags==initial,"failed guard leaves native bar");
            }
        }
        static void CheckMotionAndOverlay() {
            var rect=new Win.RectI{R=1920,B=1080};
            var origin=new Win.PointI();
            Expect(!Win.CoversMonitor(true,origin,rect,1920,1080),"maximized keeps Dock");
            Expect(Win.CoversMonitor(false,origin,rect,1920,1080),"fullscreen hides Dock");
            rect.B=900;
            Expect(!Win.CoversMonitor(false,origin,rect,1920,1080),"normal window");
            Expect(Placement.Available(true)==new Rect(0,0,Win.W,Win.H),"overlay over entire screen");
            foreach(double hz in new[]{60.0,90.0,120.0,144.0}) {
                double value=0;
                int frames=(int)Math.Ceiling(162*hz/1000);
                for(int i=0;i<frames;i++){
                    double next=Dock.Advance(value,true,1000/hz,162);
                    Expect(Dock.Ease(next)>Dock.Ease(value)&&next<=1,"monotonic open");
                    value=next;
                }
                Expect(value==1,"consistent duration");
                for(int i=0;i<frames;i++)value=Dock.Advance(value,false,1000/hz,162);
                Expect(value==0,"consistent close");
            }
            Expect(Dock.Advance(.42,false,0,162)==.42,"no idle jump");
            Expect(Math.Abs(Dock.Advance(Dock.Advance(.5,true,8,162),false,8,162)-.5)<.0001,"smooth reversal");
        }
        static void CheckPower() {
            var charging=new PowerInfo(1,10,15);
            Expect(charging.Present&&charging.Charging&&charging.Percent==15,"charging and low flags");
            Expect(charging.Caption=="Заряжается · 15%","charging caption");
            Expect(new PowerInfo(1,9,90).Charging,"charging and high flags");
            Expect(!new PowerInfo(1,1,100).Charging,"full on AC");
            Expect(!new PowerInfo(1,0,55).Charging,"AC not charging");
            Expect(!new PowerInfo(0,8,55).Charging,"AC disconnected");
            Expect(!new PowerInfo(1,255,80).Charging,"unknown flags");
            Expect(!new PowerInfo(1,128,255).Present,"no battery");
            Expect(!new PowerInfo(255,255,255).Present,"status unknown");
            Expect(new PowerInfo(1,8,255).Caption=="Заряжается","charging with unavailable percentage");
            Console.WriteLine("Actual power: "+PowerInfo.Read().Caption);
        }
        static void CheckSoftMotion() {
            foreach(int fps in new[]{60,90,120,144}) {
                var motion=new Motion();
                double phase=0, biggest=0,dt=1000.0/fps;
                int count=0;
                while(phase<1&&count<fps) {
                    double next=motion.Step(phase,true,dt,380);
                    double delta=Motion.Spread(next)-Motion.Spread(phase);
                    Expect(delta>0&&delta<.075,"bounded smooth spread");
                    biggest=Math.Max(biggest,delta);
                    Expect(Motion.Depth(next)>=Motion.Depth(phase),"monotonic height");
                    foreach(double x in new[]{0.0,.35,.85,1.0}) {
                        double current=Motion.Visibility(phase,x),future=Motion.Visibility(next,x);
                        Expect(future>=current&&future<=1&&future-current<.17,"soft icon fade");
                    }
                    phase=next;count++;
                }
                Console.WriteLine("At {0} Hz: {1} frames, max spread {2:F2}%",fps,count,biggest*100);
                Expect(phase==1&&Math.Abs(count*dt-380)<dt,"380ms opening");
                for(int i=0;i<count+1;i++)phase=motion.Step(phase,false,dt,380);
                Expect(phase==0,"380ms closing");
            }
            double basis=1000.0/60;
            double hitch=Motion.FilterFrame(90,basis);
            Expect(hitch>basis&&hitch<21,"hitch suppressed");
            double after=hitch;
            for(int i=0;i<8;i++)after=Motion.FilterFrame(basis,after);
            Expect(Math.Abs(after-basis)<.1,"cadence recovers");
            var reverse=new Motion();
            double p=reverse.Step(1,false,170,380),brake=reverse.Step(p,true,14,380);
            Expect(brake<p&&p-brake<14.0/380,"reversal brakes before turning");
            for(int i=0;i<60;i++)brake=reverse.Step(brake,true,10,380);
            Expect(brake==1,"reopen after reversal");
        }
        static void CheckFrameLoop(Dock dock) {
            var dispatcherFrame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1200)};
            var elapsed=Stopwatch.StartNew();
            var field=typeof(Dock).GetField("reveal",BindingFlags.Instance|BindingFlags.NonPublic);
            var frames=new List<double>();
            double prev=0,full=0;
            EventHandler measure=delegate {
                double now=(double)field.GetValue(dock);
                if(now>prev&&now<1)frames.Add(elapsed.Elapsed.TotalMilliseconds);
                if(now==1&&full==0)full=elapsed.Elapsed.TotalMilliseconds;
                prev=now;
            };
            timer.Tick+=delegate{dispatcherFrame.Continue=false;};
            CompositionTarget.Rendering+=measure;
            timer.Start();dock.RevealFor(600);
            try {Dispatcher.PushFrame(dispatcherFrame);}finally{timer.Stop();CompositionTarget.Rendering-=measure;}
            if(frames.Count>=2)Console.WriteLine("WPF sample: {0} intermediate frames in {1:F1} ms, {2:F1} callbacks/s",
                frames.Count,frames.Last()-frames.First(),(frames.Count-1)*1000.0/(frames.Last()-frames.First()));
            Console.WriteLine("WPF time to fully open: {0:F1} ms",full);
            Expect(frames.Count>1&&full>0,"WPF rendering progressed");
            Expect((double)field.GetValue(dock)==0,"auto-collapse");
            Expect(!(bool)typeof(Dock).GetField("rendering",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(dock),"idle unsubscribes");
        }
        static int checks;
        static void Expect(bool value,string message) {
            if(!value)throw new Exception(message);
            ++checks;
        }
        public static void Render(Window win,string file) {
            var el=(FrameworkElement)win.Content;
            int w=(int)Math.Ceiling(win.Width),h=(int)Math.Ceiling(win.Height);
            el.Measure(new Size(w,h));el.Arrange(new Rect(0,0,w,h));el.UpdateLayout();
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bmp.Render(el);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(file))encoder.Save(f);
        }
        [STAThread] public static int Main(string[] args) {
            try {
                if(args.Length==2&&args[0]=="--watch"){
                    int parent=Int32.Parse(args[1]);
                    Store.Folder=Path.Combine(Path.GetDirectoryName(Store.Binary),"watch-test-"+parent);
                    ShellLease.Watch(parent);
                    return 0;
                }
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                string root=args[0];
                Store.Folder=Path.Combine(root,"checks-"+Guid.NewGuid().ToString("N"));
                CheckShell();CheckMotionAndOverlay();CheckPower();CheckSoftMotion();CheckPanels(root);
                string original=Store.Folder;
                Store.Folder=Path.Combine(Path.GetDirectoryName(Store.Binary),"watch-test-"+Win.Pid);
                var fake=new FakeTaskbar();
                using(var lease=new ShellLease(fake)) {
                    lease.Acquire();lease.Maintain();
                    Expect(!fake.Shown&&lease.Active,"watch process started");
                }
                Expect(fake.Shown,"real watch with fake taskbar");
                Directory.Delete(Store.Folder);
                Store.Folder=original;
                var prefs=Preferences.Defaults();prefs.Theme="Dark";
                prefs.Edge=1;prefs.Position=50;prefs.Locked=true;prefs.Speed=162;
                Store.Save(prefs);
                string legacy=File.ReadAllText(Store.Config).Replace("<Replace>false</Replace>","<Replace>true</Replace><Reserve>true</Reserve>");
                File.WriteAllText(Store.Config,legacy);
                var upgraded=Store.Load();
                Expect(upgraded.Edge==1&&upgraded.Locked&&upgraded.Speed==162&&upgraded.Replace&&upgraded.Pins.Count==prefs.Pins.Count,"1.0 migration");
                File.WriteAllText(Store.Config,legacy.Replace("<MotionVersion>1</MotionVersion>","").Replace("<Speed>162</Speed>","<Speed>96</Speed>"));
                var old=Store.Load();
                Expect(old.Speed==380&&old.Edge==1&&old.Locked&&old.Replace,"1.1 timing migration");
                old.Speed=96;Store.Save(old);
                Expect(Store.Load().Speed==96,"new custom speed retained");
                Store.Save(upgraded);
                Expect(!File.ReadAllText(Store.Config).Contains("<Reserve>"),"old reserve removed");
                prefs.Edge=2;prefs.Position=75;prefs.Locked=true;Store.Save(prefs);
                prefs=Store.Load();Expect(prefs.Edge==2&&prefs.Position==75&&prefs.Locked,"position save");
                prefs.Edge=3;prefs.Position=50;prefs.Locked=false;Store.Save(prefs);
                prefs=Store.Load();Expect(prefs.Pins.Count>=2&&prefs.Position==50,"settings update");
                var rect=new Rect(0,40,1536,824);
                for(int edge=0;edge<4;edge++) {
                    prefs.Edge=edge;
                    foreach(int percent in new[]{0,25,50,75,100}) {
                        prefs.Position=percent;
                        Placement a=new Placement(prefs,rect,544,86);
                        var pt=a.Map(17,66);
                        Expect((a.Local(pt)-new Point(17,66)).Length<.01,"point mapping");
                        Expect(Placement.Nearest(a.Screen(272,75),rect)==edge,"snap");
                        Expect(Placement.Offset(a.Screen(272,43),edge,rect,544)==percent,"offset");
                        Expect(rect.Contains(a.Map(new Rect(12,12,520,62)).TopLeft+new Vector(a.Bounds.X,a.Bounds.Y)),"bounds");
                    }
                }
                string tmp=Store.Config;
                prefs.Size=300;prefs.Position=450;prefs.Edge=-1;prefs.Sanitize();Expect(prefs.Size==64&&prefs.Position==100&&prefs.Edge==0,"clamp");
                prefs=Store.Load();
                var buf=Enumerable.Repeat(0x123456,2000).ToArray();
                var pixels=Glass.Refract(buf,100,20,11,30);
                pixels.CopyPixels(buf,400,0);Expect(buf.All(x=>(x&0xffffff)==0x123456),"uniform blur");
                Expect(!Pin.Accepted("note.txt"),"reject text input");
                Expect(Pin.Accepted(Store.Binary),"valid pin");
                var tasks=Tasks.Gather();Console.WriteLine("Visible groups: "+tasks.Count);
                var sample=new Tile(prefs.Pins[0]);sample.Windows.Add(new TaskInfo());
                var order=new List<string>();
                var merged=Tasks.Merge(prefs,new List<Tile>{sample},order);
                Expect(merged.Count==prefs.Pins.Count&&merged[0].Windows.Count==1,"merge");
                Console.WriteLine("Icons: "+merged.Count(t=>t.Icon!=null)+"/"+merged.Count);
                using(var host=new Host(prefs)) {
                    host.Sync();
                    var key=prefs.Pins[0].Key;
                    host.Reorder(key,prefs.Pins[1].Key);
                    Expect(Tasks.Same(Store.Load().Pins[1].Key,key),"pin order");
                    var first=prefs.Pins[0];host.TogglePin(first);Expect(!host.Pinned(first.Key),"unpin");host.TogglePin(first);Expect(host.Pinned(first.Key),"pin");
                    var settings=new Settings(host);
                    try {
                        var shellIcon=typeof(Icons).GetMethod("ShellIcon",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{prefs.Pins[0].Target});
                        Console.WriteLine("Shell factory: "+(shellIcon!=null));
                    }catch(Exception err){Console.WriteLine("Shell icon fallback: "+err.GetBaseException().Message);}
                    for(int i=0;i<5;i++) {
                        settings.Page=i;settings.Build();Render(settings,Path.Combine(root,"settings-"+i+".png"));
                    }
                    prefs.Theme="Light";settings.Page=0;settings.Build();Render(settings,Path.Combine(root,"light.png"));
                    settings.Close();prefs.Theme="Dark";
                    var dock=new Dock(host);
                    typeof(Dock).GetField("reveal",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(dock,1.0);
                    for(int i=0;i<4;i++) {
                        prefs.Edge=i;dock.LayoutTiles();
                        Render(dock,Path.Combine(root,"edge-"+i+".png"));
                        Expect((dock.Height>dock.Width)==(i%2==0),"orientation");
                    }
                    var amount=typeof(Dock).GetField("reveal",BindingFlags.Instance|BindingFlags.NonPublic);
                    for(int i=0;i<=10;i++){
                        amount.SetValue(dock,i/10.0);
                        ((FrameworkElement)dock.Content).InvalidateVisual();
                        Render(dock,Path.Combine(root,"phase-"+i+".png"));
                    }
                    var buttons=(List<Tile>)typeof(Dock).GetField("items",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(dock);
                    Expect(buttons[0].Command=="start"&&buttons[1].Command==null&&buttons.Count==prefs.Pins.Count+4,"no search or empty slot");
                    var screen=Placement.Available(false);
                    var center=new Point(screen.X+screen.Width/2,screen.Y+screen.Height/2);
                    Point[] edges={new Point(screen.Left,center.Y),new Point(center.X,screen.Top),new Point(screen.Right-1,center.Y),new Point(center.X,screen.Bottom-1)};
                    for(int side=0;side<4;side++) {
                        prefs.Locked=false;
                        Expect(dock.BeginMove(center,Math.Max(dock.Width,dock.Height)*.5),"arm drag");
                        dock.MoveIsland(edges[side],screen);dock.EndMove();
                        Expect(prefs.Edge==side&&Math.Abs(prefs.Position-50)<=1,"drag to side "+side);
                        prefs.Locked=true;
                        Expect(!dock.BeginMove(center,12),"locked drag");
                        dock.MoveIsland(edges[(side+1)%4],screen);dock.EndMove();
                        Expect(prefs.Edge==side,"no movement when locked");
                    }
                    prefs.Locked=false;
                    dock.BeginMove(center,dock.Width*.5);
                    dock.MoveIsland(new Point(screen.Left+20,screen.Bottom-1),screen);dock.EndMove();
                    Expect(prefs.Position==0,"drag to end");
                    dock.Close();
                }
                Expect(Store.Load().Position==0,"saved drag offset");
                // Exercise the real WPF HWND lifecycle outside the visible screen.
                // Never register an appbar, change Explorer, capture the screen or write the registry.
                prefs.Blur=0;prefs.Fullscreen=false;prefs.Edge=1;prefs.Size=28;prefs.Speed=380;prefs.Gap=3;prefs.Radius=44;prefs.Tint=26;prefs.Zoom=21;
                using(var host=new Host(prefs)) {
                    host.Sync();
                    var win=new Settings(host){ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-4000,Top=-4000};
                    win.Show();win.Page=4;win.Build();win.UpdateLayout();
                    Expect(win.IsVisible,"settings opened");
                    var dock=new Dock(host){Left=-4000,Top=-4000};
                    dock.Show();CheckFrameLoop(dock);
                    Expect(Win.FindWindow(null,"LumaDock.Island")==Win.Handle(dock),"single instance HWND");
                    bool registered=Win.RegisterHotKey(Win.Handle(dock),501,0x4003,0x7A);
                    if(registered)Win.UnregisterHotKey(Win.Handle(dock),501);
                    Console.WriteLine("Emergency key registration: "+registered);
                    var pin=new Tile(prefs.Pins[0]);
                    pin.Windows.Add(new TaskInfo{Handle=Win.Handle(win),Title="Preview",Pid=Win.Pid});
                    var peek=new Peek(pin,new Point(300,300),3,false,true,delegate{}){Left=-4000,Top=-4000};
                    peek.Show();peek.UpdateLayout();
                    var handles=(List<IntPtr>)typeof(Peek).GetField("thumbs",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(peek);
                    Console.WriteLine("DWM preview handles: "+handles.Count);
                    peek.Close();dock.Close();win.Close();
                    Expect(handles.Count==0,"DWM release");
                }
                File.Delete(tmp);Directory.Delete(Store.Folder);
                string setup=Path.Combine(root,"LumaDock-Setup.exe");
                var asm=Assembly.LoadFile(setup);
                using(var data=asm.GetManifestResourceStream("LumaDock.exe"))
                using(var mem=new MemoryStream()) {
                    data.CopyTo(mem);Expect(mem.ToArray().SequenceEqual(File.ReadAllBytes(Path.Combine(root,"LumaDock.exe"))),"embedded payload");
                }
                var wiz=asm.GetType("Luma.Wizard");
                foreach(bool remove in new[]{false,true}) {
                    Window w=(Window)Activator.CreateInstance(wiz,new object[]{remove});
                    Render(w,Path.Combine(root,remove?"remove.png":"setup.png"));
                    w.Left=w.Top=-4000;w.WindowStartupLocation=WindowStartupLocation.Manual;w.ShowInTaskbar=false;w.ShowActivated=false;
                    w.Show();
                    wiz.GetField("done",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(w,true);
                    wiz.GetMethod("Build",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(w,null);
                    w.UpdateLayout();Expect(w.IsVisible,"wizard");
                    w.Close();
                }
                Console.WriteLine("Passed: "+checks);
                return 0;
            } catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
}
