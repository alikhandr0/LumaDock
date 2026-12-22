using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Diagnostics;

namespace Luma {
    internal class Dock : Window {
        readonly Host host;
        Preferences P {get{return host.P;}}
        readonly Face face;
        readonly DispatcherTimer pulse=new DispatcherTimer();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly List<Tile> items=new List<Tile>();
        readonly List<Tile> extra=new List<Tile>();
        readonly List<double> centers=new List<double>();
        readonly List<double> dividers=new List<double>();
        readonly List<double> zooms=new List<double>();
        readonly List<DrawingGroup> graphics=new List<DrawingGroup>();
        readonly Motion transition=new Motion();
        PowerInfo battery=PowerInfo.Read();
        bool online=true;
        int minute=-1;
        double frameMs;
        public bool InTransition {get{return reveal>0&&reveal<1;}}
        int hover=-1,down=-1;
        bool moveArmed,moving;
        int lastBlur=-1;
        Point grab;
        double grabRatio;
        Placement place;
        bool dragging,context,hidden,light,dragOver;
        long lastOver,lastHover,forceUntil,checkFull;
        bool rendering,closed,requestSent;
        int sampleVersion;
        double texture;
        TimeSpan? lastFrame;
        double height,width,icon,step,reveal,shine=.5;
        Rect lens;
        Point origin,pointer;
        ImageSource backdrop;
        Peek peek;
        Flyout panel;
        public Dock(Host app) {
            host=app;Title="LumaDock.Island";
            ShowInTaskbar=false;ShowActivated=false;Topmost=true;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true;Background=Brushes.Transparent;WindowStartupLocation=WindowStartupLocation.Manual;
            Content=face=new Face(this);RenderOptions.SetBitmapScalingMode(face,BitmapScalingMode.HighQuality);
            SourceInitialized+=delegate {
                Win.AsTool(this,true);
                HwndSource.FromHwnd(Win.Handle(this)).AddHook(Hook);
            };
            pulse.Interval=TimeSpan.FromMilliseconds(35);pulse.Tick+=delegate {Tick(0);};
            MouseEnter+=delegate {if(!rendering&&!hidden)Tick(0);};
            MouseLeftButtonDown+=Down;MouseLeftButtonUp+=Up;MouseMove+=MovePointer;
            LostMouseCapture+=delegate {if(moveArmed)EndMove();down=-1;dragging=false;Cursor=null;};
            MouseRightButtonUp+=delegate(object s,MouseButtonEventArgs e){ShowMenu(Hit(place.Local(e.GetPosition(face))));};
            AllowDrop=true;
            DragOver+=delegate(object s,DragEventArgs e) {
                dragOver=e.Data.GetDataPresent(DataFormats.FileDrop);e.Effects=dragOver?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
            };
            DragLeave+=delegate{dragOver=false;};
            Drop+=delegate(object s,DragEventArgs e){
                dragOver=false;var data=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(data!=null)host.AddFiles(data);
            };
            Closed+=delegate{closed=true;ClosePanel(true);ClearTexture();StopFrames();pulse.Stop();ClosePeek();};
            LayoutTiles();pulse.Start();
        }
        IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled) {
            if(msg==0x84&&!dragging&&!dragOver&&!moveArmed) {
                long data=l.ToInt64();Point point=new Point((short)(data&65535)/Win.Scale-Left,(short)((data>>16)&65535)/Win.Scale-Top);
                var bounds=lens;bounds.Inflate(2,3);
                if(hidden||!bounds.Contains(place.Local(point))){handled=true;return new IntPtr(-1);}
            }
            if(msg==0x218&&(w.ToInt32()==10||w.ToInt32()==18))CheckPower();
            if(msg==0x312 && w.ToInt32()==501)host.Quit();
            if(msg==host.TaskbarChanged || msg==0x7E)host.DisplayChanged();
            if(msg==host.ShowSettings)host.Open();
            if(msg==host.ExitMessage)host.Quit();
            return IntPtr.Zero;
        }
        public void RevealFor(int ms) {forceUntil=clock.ElapsedMilliseconds+ms;if(!rendering)Tick(0);}
        // The slow timer only detects intent at rest. Motion always advances on
        // distinct compositor frames, using presentation time rather than timer ticks.
        void StartFrames() {
            if(rendering||closed)return;
            pulse.Stop();rendering=true;lastFrame=null;frameMs=0;
            CompositionTarget.Rendering+=OnFrame;
        }
        void OnFrame(object sender,EventArgs e) {
            if(!rendering||closed)return;
            TimeSpan time=((RenderingEventArgs)e).RenderingTime;
            if(lastFrame.HasValue&&time==lastFrame.Value)return;
            double dt=lastFrame.HasValue?(time-lastFrame.Value).TotalMilliseconds:0;
            lastFrame=time;
            if(dt>0)frameMs=Motion.FilterFrame(dt,frameMs);
            Tick(dt>0?frameMs:0);
        }
        void StopFrames() {
            if(rendering)CompositionTarget.Rendering-=OnFrame;
            rendering=false;lastFrame=null;
            if(!closed) {
                int ms=hidden?160:35;
                if(pulse.Interval.TotalMilliseconds!=ms)pulse.Interval=TimeSpan.FromMilliseconds(ms);
                if(!pulse.IsEnabled)pulse.Start();
            }
        }
        internal static double Advance(double value,bool up,double dt,double duration) {
            double step=dt/duration;
            return up?Math.Min(1,value+step):Math.Max(0,value-step);
        }
        internal static double Ease(double value){return Motion.Smooth(value);}
        internal void CheckPower() {
            var next=PowerInfo.Read();
            if(battery.SameAs(next))return;
            battery=next;
            int index=items.Count-2;
            if(index<0)return;
            items[index].Pin.Name=battery.Caption;
            if(peek!=null&&peek.Key=="quick")peek.UpdateCaption(battery.Caption);
            CacheIcon(index);
            if(reveal>0)face.InvalidateVisual();
        }
        public void SetOnline(bool connected) {
            if(online==connected)return;
            online=connected;
            if(items.Count>=2)CacheIcon(items.Count-2);
        }
        // Vector drawings are prepared once and reused during transitions.
        // Avoid formatting text, shell lookups or network checks in Draw.
        void CacheIcon(int index) {
            var tile=items[index];
            var drawing=new DrawingGroup();
            using(var d=drawing.Open()) {
                var ink=light?Paint.B("#0D2638"):Brushes.White;
                if(tile.Command=="quick")Paint.Status(d,0,0,icon,ink,light,online,battery);
                else Paint.Glyph(d,tile.Command,tile.Name,new Point(0,0),icon,ink,tile.Icon);
            }
            if(drawing.CanFreeze)drawing.Freeze();
            graphics[index]=drawing;
        }
        void ClearTexture() {
            sampleVersion++;requestSent=false;texture=0;backdrop=null;
        }
        void RequestTexture() {
            if(requestSent||moving||P.Blur==0||closed)return;
            requestSent=true;
            int version=++sampleVersion,blur=P.Blur,radius=P.Radius;
            var rect=new Rect(Left+12,Top+12,Width-24,Height-24);
            var ui=Dispatcher;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                var image=Glass.Sample(rect,blur,radius);
                if(image==null||ui.HasShutdownStarted)return;
                ui.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
                    if(closed||version!=sampleVersion||hidden)return;
                    backdrop=image;texture=0;StartFrames();
                }));
            });
        }
        public void LayoutTiles() {
            ClosePanel(true);ClosePeek();hover=down=-1;dragging=false;light=P.Light;
            var previous=place;
            items.Clear();extra.Clear();centers.Clear();dividers.Clear();zooms.Clear();
            items.Add(new Tile("start","Пуск"));
            icon=P.Size;step=icon+12;height=icon+24;
            Rect area=Placement.Available(host.Lease.Active);
            double available=P.Edge%2==0?area.Height:area.Width;
            step=Math.Max(24,Math.Min(step,Math.Floor((available-123)/5)));
            icon=Math.Min(icon,step-6);
            int max=Math.Max(2,(int)((available-123)/step)-3);
            if(host.Tiles.Count>max) {
                items.AddRange(host.Tiles.Take(max-1));extra.AddRange(host.Tiles.Skip(max-1));items.Add(new Tile("more","Другие приложения"));
            } else items.AddRange(host.Tiles);
            items.Add(new Tile("settings","Настройки Luma Dock"));
            items.Add(new Tile("quick",battery.Caption));
            items.Add(new Tile("time","Календарь и уведомления"));
            graphics.Clear();minute=DateTime.Now.Minute;
            double x=11;
            for(int i=0;i<items.Count;i++) {
                if(i==1||i==items.Count-3&&i>1){dividers.Add(x+5);x+=10;}
                double slot=items[i].Command=="time"?57:step;
                centers.Add(x+slot*.5);zooms.Add(0);x+=slot;
                graphics.Add(null);CacheIcon(i);
            }
            width=x+11;
            place=new Placement(P,area,width+24,height+24);
            Width=place.Bounds.Width;Height=place.Bounds.Height;Left=place.Bounds.X;Top=place.Bounds.Y;
            if(previous.Bounds!=place.Bounds||lastBlur!=P.Blur) {
                ClearTexture();
            }
            lastBlur=P.Blur;
            face.InvalidateVisual();
        }
        int Hit(Point pos) {
            if(reveal<.85 || !lens.Contains(pos))return -1;
            for(int i=0;i<centers.Count;i++)if(Math.Abs(pos.X-12-centers[i])<=(items[i].Command=="time"?28.5:step*.5))return i;
            return -1;
        }
        public void Refresh() {
            if(moveArmed||context||dragging||down>=0)return;
            if(minute!=DateTime.Now.Minute) {minute=DateTime.Now.Minute;CacheIcon(items.Count-1);}
            if(panel!=null){face.InvalidateVisual();return;}
            var old=items.Where(t=>t.Command==null).Concat(extra).ToList();
            if(old.Count!=host.Tiles.Count||!old.Select(t=>t.Key).SequenceEqual(host.Tiles.Select(t=>t.Key)))LayoutTiles();
            else {
                bool changed=false;
                for(int i=0;i<old.Count;i++){
                    var before=old[i];var now=host.Tiles[i];
                    if(before.Windows.Count!=now.Windows.Count) {
                        changed=true;
                        if(peek!=null&&peek.Key==before.Key)ClosePeek();
                    }
                    before.Windows=now.Windows;
                    if(before.Icon!=now.Icon){
                        before.Icon=now.Icon;
                        int index=items.IndexOf(before);
                        if(index>=0)CacheIcon(index);
                    }
                }
                if(changed||reveal>0)face.InvalidateVisual();
            }
        }
        void Tick(double dt) {
            if(closed)return;
            long now=clock.ElapsedMilliseconds;
            if(now>=checkFull) {
                checkFull=now+160;
                bool next=host.Lease.Peek||(P.Fullscreen&&Win.FullScreen());
                if(hidden!=next) {
                    hidden=next;Opacity=hidden?0:1;
                    if(hidden){ClosePanel(true);ClosePeek();ClearTexture();reveal=0;transition.Reset();lastOver=-999;hover=-1;for(int i=0;i<zooms.Count;i++)zooms[i]=0;}
                    face.InvalidateVisual();
                }
            }
            if(hidden){StopFrames();return;}
            Win.PointI pos;Win.GetCursorPos(out pos);
            var screen=new Point(pos.X/Win.Scale,pos.Y/Win.Scale);
            pointer=place.Local(new Point(screen.X-Left,screen.Y-Top));
            bool nearPeek=peek!=null&&peek.Near(screen);
            bool inStrip=Math.Abs(pointer.X-place.Length/2)<85&&pointer.Y>=place.Depth-33&&pointer.Y<=place.Depth+P.Gap+2;
            bool inside=reveal>.08&&pointer.X>=5&&pointer.X<=place.Length-5&&pointer.Y>=4&&pointer.Y<=place.Depth+P.Gap;
            if(panel!=null||moveArmed||inStrip||inside||nearPeek||context||dragging||dragOver)lastOver=now;
            bool show=!P.AutoHide||now<forceUntil||now-lastOver<320&&lastOver>0;
            if(show&&(reveal==0||!P.AutoHide))RequestTexture();
            double prev=reveal;
            reveal=transition.Step(reveal,show,dt,P.Speed);
            if(reveal==0&&!show&&requestSent)ClearTexture();
            bool dirty=prev!=reveal;
            bool animate=show?reveal<1:reveal>0;
            if(backdrop!=null&&texture<1){
                texture=Advance(texture,true,dt,85);
                animate|=texture<1;dirty=true;
            }
            int hit=Hit(pointer);
            if(nearPeek&&hit<0&&pointer.Y<13)hit=hover;
            if(hover!=hit) {
                hover=hit;lastHover=now;
                if(!nearPeek)ClosePeek();
                dirty=true;
            }
            if(peek!=null&&!nearPeek&&hit<0&&now-lastHover>160)ClosePeek();
            if(panel==null&&!context&&!dragging&&!dragOver&&!moveArmed&&reveal==1&&hover>=0&&now-lastHover>510&&peek==null&&inside) {
                peek=new Peek(items[hover],place.Screen(12+centers[hover],2),place.Edge,light,P.Preview,ClosePeek,P);
                peek.Show();
            }
            if(reveal<.8)ClosePeek();
            if(inside){
                double next=Math.Max(0,Math.Min(1,(pointer.X-12)/width));
                if(Math.Abs(next-shine)>.003){
                    shine+=(next-shine)*(1-Math.Exp(-dt/46));
                    dirty=true;animate=true;
                }
            }
            for(int i=0;i<zooms.Count;i++) {
                double target=i==hover?1:(panel!=null&&panel.Key==items[i].Command ? .45:0);
                if(zooms[i]==target)continue;
                zooms[i]+=Math.Sign(target-zooms[i])*Math.Min(Math.Abs(target-zooms[i]),dt/135.0);
                animate|=zooms[i]!=target;dirty=true;
            }
            if(dirty||dragging)face.InvalidateVisual();
            if(animate||dragging||moving)StartFrames();else StopFrames();
        }
        void ClosePeek(){if(peek!=null){peek.Close();peek=null;}lastHover=clock.ElapsedMilliseconds;}
        void Down(object sender,MouseButtonEventArgs e){
            ClosePeek();origin=place.Local(e.GetPosition(face));down=Hit(origin);
            if(down<0||origin.Y<lens.Top+9||items[down].Command=="time"){
                Win.PointI c;Win.GetCursorPos(out c);BeginMove(new Point(c.X/Win.Scale,c.Y/Win.Scale),origin.X);
            }
            if(down>=0||moveArmed)CaptureMouse();
        }
        internal bool BeginMove(Point screen,double along) {
            if(P.Locked)return false;
            moveArmed=true;grab=screen;grabRatio=Math.Max(0,Math.Min(1,along/place.Length));
            return true;
        }
        internal void MoveIsland(Point now,Rect area) {
            if(!moveArmed||P.Locked||(!moving&&(grab-now).Length<5))return;
            if(!moving)ClosePanel(true);
            moving=true;Cursor=Cursors.SizeAll;
            int edge=Placement.Nearest(now,area);
            if(P.Edge!=edge){P.Edge=edge;LayoutTiles();}
            // Keep the chosen handle under the pointer, even when rotating.
            double correction=(.5-grabRatio)*place.Length;
            if(place.Vertical)now.Y+=correction;else now.X+=correction;
            int offset=Placement.Offset(now,edge,area,place.Length);
            if(P.Position!=offset) {P.Position=offset;LayoutTiles();}
        }
        void MovePointer(object sender,MouseEventArgs e) {
            if(!rendering&&!hidden)StartFrames();
            if(moveArmed&&e.LeftButton==MouseButtonState.Pressed) {
                Win.PointI c;Win.GetCursorPos(out c);Point now=new Point(c.X/Win.Scale,c.Y/Win.Scale);
                MoveIsland(now,Placement.Available(host.Lease.Active));
                return;
            }
            if(down<0||items[down].Command!=null||e.LeftButton!=MouseButtonState.Pressed)return;
            if((origin-place.Local(e.GetPosition(face))).Length>6){ClosePanel(true);dragging=true;Cursor=Cursors.SizeWE;ClosePeek();}
        }
        internal void EndMove() {
            bool changed=moving;moveArmed=moving=false;Cursor=null;
            if(changed){
                host.Changed();host.Redraw();
            }
        }
        void Up(object sender,MouseButtonEventArgs e){
            if(moving){EndMove();ReleaseMouseCapture();return;}
            moveArmed=false;
            int from=down,to=Hit(place.Local(e.GetPosition(face)));bool moved=dragging;
            down=-1;dragging=false;ReleaseMouseCapture();Cursor=null;
            if(from<0){if(reveal<.5)RevealFor(1600);return;}
            if(moved&&to>=0&&items[to].Command==null)host.Reorder(items[from].Key,items[to].Key);
            else if(!moved&&to==from)Run(items[from]);
            face.InvalidateVisual();
        }
        void ClosePanel(bool immediate) {
            var active=panel;
            if(active!=null)active.Dismiss(immediate);
        }
        void TogglePanel(Tile tile) {
            if(panel!=null&&panel.Key==tile.Command) {ClosePanel(false);return;}
            ClosePanel(true);
            int i=items.IndexOf(tile);
            if(i<0)return;
            Point anchor=place.Screen(12+centers[i],12);
            var next=new Flyout(tile.Command,P,anchor,Placement.Available(host.Lease.Active));
            panel=next;
            next.Closed+=delegate {
                if(panel==next)panel=null;
                lastOver=lastHover=clock.ElapsedMilliseconds;
                if(!closed)StartFrames();
            };
            next.Open();
            StartFrames();
        }
        void Run(Tile tile) {
            ClosePeek();
            if(tile.Command=="quick"||tile.Command=="time") {TogglePanel(tile);return;}
            ClosePanel(true);
            switch(tile.Command) {
                case "start":Win.Keys(0);break;
                case "settings":host.Open();break;
                case "more":ShowMenu(items.IndexOf(tile));break;
                default:
                    if(tile.Windows.Count==0 || (Keyboard.Modifiers&ModifierKeys.Shift)!=0)host.Launch(tile.Pin);
                    else if(tile.Windows.Count==1)tile.Windows[0].Activate(true);
                    else {
                        var active=Win.GetForegroundWindow();
                        var next=tile.Windows.FirstOrDefault(t=>t.Handle!=active);
                        (next??tile.Windows[0]).Activate(false);
                    }
                    break;
            }
        }
        void ShowMenu(int index) {
            ClosePanel(true);ClosePeek();context=true;
            var ui=new Ui(light);
            var m=new ContextMenu{Background=Ui.Brush(ui.Card),Foreground=Ui.Brush(ui.Ink),BorderBrush=Ui.Brush(ui.Edge),Padding=new Thickness(5),FontSize=13,MinWidth=210};
            Action<string,Action> entry=delegate(string text,Action action) {
                var name=Ui.Label(text,13,ui.Ink);name.MaxWidth=325;
                var item=new MenuItem{Header=name,Padding=new Thickness(9,6,13,6)};
                item.Click+=delegate{Dispatcher.BeginInvoke(action);};m.Items.Add(item);
            };
            Action sep=delegate{m.Items.Add(new Separator());};
            Action<ItemsControl,Tile> appMenu=delegate(ItemsControl menu,Tile t) {
                Action<string,Action> add=delegate(string text,Action callback) {
                    var label=Ui.Label(text,13,ui.Ink);label.MaxWidth=325;
                    var item=new MenuItem{Header=label,Padding=new Thickness(9,5,13,5)};
                    item.Click+=delegate{Dispatcher.BeginInvoke(callback);};menu.Items.Add(item);
                };
                foreach(var task in t.Windows)add(task.Title,delegate{task.Activate(false);});
                if(!t.Key.StartsWith("frame:")) {
                    add("Открыть "+t.Name,delegate{host.Launch(t.Pin);});
                    add(host.Pinned(t.Key)?"Открепить":"Закрепить",delegate{host.TogglePin(t.Pin);});
                }
                if(t.Windows.Count>0)add(t.Windows.Count>1?"Закрыть все окна":"Закрыть окно",delegate{foreach(var task in t.Windows)if(task.Valid)Win.PostMessage(task.Handle,16,IntPtr.Zero,IntPtr.Zero);});
            };
            if(index>=0&&items[index].Command=="more") {
                foreach(var tile in extra) {
                    var sub=new MenuItem{Header=Ui.Label(tile.Name,13,ui.Ink)};
                    m.Items.Add(sub);appMenu(sub,tile);
                }
                sep();
            } else if(index>=0&&items[index].Command==null){appMenu(m,items[index]);sep();}
            entry("Добавить приложение…",host.Browse);
            entry(P.Locked?"Разблокировать положение":"Зафиксировать положение",delegate{P.Locked=!P.Locked;host.Changed();host.Redraw();});
            entry("Настройки Luma Dock",host.Open);
            if(host.Lease.Active)entry("Показать трей на 12 секунд",host.Tray);
            sep();entry("Выйти из Luma Dock",host.Quit);
            m.Closed+=delegate{context=false;};m.PlacementTarget=this;m.IsOpen=true;
        }

        sealed class Face : FrameworkElement {
            readonly Dock dock;
            public Face(Dock owner){dock=owner;}
            protected override void OnRender(DrawingContext d){dock.Draw(d);}
        }
        void Draw(DrawingContext d) {
            if(hidden)return;
            double t=Motion.Spread(reveal),depth=Motion.Depth(reveal);
            double w=116+(width-116)*t,h=10+(height-10)*depth;
            lens=new Rect((place.Length-w)/2,place.Depth-12-h,w,h);
            double radius=Math.Min(h*.5,5+(P.Radius-5)*depth);
            Paint.Lens(d,place.Map(lens),radius,P,light,backdrop,t,shine,Ease(texture));
            if(!P.Locked&&reveal>.65){
                d.PushOpacity(Ease((reveal-.65)/.35));
                d.DrawRoundedRectangle(Paint.B("#95FFFFFF"),null,place.Map(new Rect(place.Length/2-16,lens.Top+3,32,2)),1,1);
                d.Pop();
            }
            if(reveal<=.18)return;
            d.PushClip(new RectangleGeometry(place.Map(lens),radius,radius));
            var ink=light?Paint.B("#0D2638"):Brushes.White;
            double y=lens.Top+h*.5-1;
            foreach(double x in dividers) {
                double fade=Motion.Visibility(reveal,Math.Abs(2*x/width-1));
                if(fade<=0)continue;
                d.PushOpacity(fade);
                d.DrawLine(new Pen(light?Paint.B("#44213249"):Paint.B("#5AFFFFFF"),1),place.Map(12+x,y-icon*.38),place.Map(12+x,y+icon*.38));
                d.Pop();
            }
            IntPtr foreground=Win.GetForegroundWindow();
            for(int i=0;i<items.Count;i++) {
                double x=12+centers[i],fraction=Math.Abs(centers[i]*2/width-1);
                Tile tile=items[i];
                double half=tile.Command=="time"?21:tile.Command=="quick"?18:icon*.5;
                double clearance=w*.5-Math.Abs(x-place.Length*.5)-half;
                double fade=Motion.Visibility(reveal,fraction)*Ease((clearance+2)/10);
                if(fade<=0)continue;
                double fit=Math.Min(1,Math.Max(0,(h-6)/Math.Max(31,icon)));
                double z=Ease(zooms[i]),scale=Math.Min(fit,.90+.10*fade)*(1+z*P.Zoom*.01);
                bool transparent=fade<1||(dragging&&down==i);
                if(transparent)d.PushOpacity(fade*(dragging&&down==i?.24:1));
                if(z>0) {
                    var fill=light?Paint.A((byte)(z*24),0,30,50):Paint.A((byte)(z*32),255,255,255);
                    d.DrawRoundedRectangle(fill,null,place.Map(new Rect(x-step/2+1,y-height/2+5,step-2,height-8)),14,14);
                }
                var center=place.Map(x,y+1.1*(1-fade)-icon*z*P.Zoom*.0022);
                d.PushTransform(new MatrixTransform(scale,0,0,scale,center.X,center.Y));
                d.DrawDrawing(graphics[i]);d.Pop();
                if(tile.Windows.Count>0) {
                    bool active=tile.Windows.Any(a=>a.Handle==foreground);double length=active?11:4;
                    d.DrawRoundedRectangle(active?Paint.B(light?"#006C66":"#8BFFE6"):ink,null,place.Map(new Rect(x-length/2,place.Depth-19,length,3.4)),2,2);
                }
                if(transparent)d.Pop();
            }
            if(dragging&&down>=0) {
                var center=place.Map(pointer.X,y-2);
                d.PushTransform(new MatrixTransform(1.1,0,0,1.1,center.X,center.Y));
                d.DrawDrawing(graphics[down]);d.Pop();
            }
            d.Pop();
        }
    }
}
