using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Luma {
    internal sealed class Settings : Window {
        readonly Host host;
        Preferences P {get{return host.P;}}
        Ui ui;
        public int Page;
        Grid root;
        StackPanel body;
        Scene scene;
        static readonly string[] titles={"Островок","Оформление","Приложения","Система","Положение"};
        static readonly string[] symbols={"\uECAA","\uE790","\uE71D","\uE770","\uE7C2"};
        public Settings(Host h) {
            host=h;Title="Luma Dock";Width=Math.Min(822,Win.W-16);Height=Math.Min(620,Win.H-26);
            KeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Escape)Close();};
            Build();
        }
        public void Build() {
            ui=new Ui(P.Light);
            root=Ui.Cols(204,-1);
            Ui.Frame(this,root,ui);
            var side=Ui.Put(root,new Grid{Background=Brushes.Transparent});
            Ui.Put(side,new Border{CornerRadius=new CornerRadius(19,0,0,19),Background=Ui.Brush(ui.Side)});
            var column=Ui.Put(side,new StackPanel{Margin=new Thickness(14,23,14,0)});
            var brand=Ui.Put(column,Ui.Cols(47,-1));brand.Margin=new Thickness(7,0,3,34);
            Ui.Put(brand,new Image{Width=38,Height=38,Source=Mark.Logo(),HorizontalAlignment=HorizontalAlignment.Left});
            Ui.Put(brand,Ui.Label("Luma Dock",19,ui.Ink,true),1);Ui.Drag(this,brand);
            foreach(int n in new[]{0,4,1,2,3}) {bool active=Page==n;
                var name=Ui.Cols(31,-1);var color=active?ui.Accent:ui.Sub;
                Ui.Put(name,Ui.Glyph(symbols[n],17,color));Ui.Put(name,Ui.Label(titles[n],14,active?ui.Accent:ui.Ink,active),1);
                var b=Ui.Put(column,ui.Button(name,delegate{Page=n;Build();}));
                b.Background=active?Ui.Brush(ui.Selected):Brushes.Transparent;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                b.Height=43;b.Margin=new Thickness(0,0,0,5);
            }
            var foot=Ui.Put(side,new StackPanel{VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(14,0,14,20)});
            var exitGrid=Ui.Cols(30,-1);
            Ui.Put(exitGrid,Ui.Glyph("\uE7E8",16,ui.Sub));Ui.Put(exitGrid,Ui.Label("Выйти из Dock",13,ui.Sub,true),1);
            var exit=Ui.Put(foot,ui.Button(exitGrid,host.Quit));exit.HorizontalContentAlignment=HorizontalAlignment.Stretch;exit.Background=Brushes.Transparent;
            Ui.Put(foot,Ui.Label(host.ExitKey??"Через меню Dock",12,ui.Sub)).Margin=new Thickness(43,2,0,0);

            var main=Ui.Put(root,new Grid{Margin=new Thickness(28,0,27,19)},1);
            main.RowDefinitions.Add(new RowDefinition{Height=new GridLength(79)});
            main.RowDefinitions.Add(new RowDefinition());
            var head=Ui.Put(main,Ui.Cols(-1,34));
            var drag=Ui.Put(head,new Border{Background=Brushes.Transparent,Child=Ui.Label(titles[Page],25,ui.Ink,true)});
            Ui.Drag(this,drag);Ui.Put(head,ui.Symbol("\uE8BB","Закрыть настройки",Close),1);
            var scroll=Ui.Put(main,new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},0,1);
            scroll.Content=body=new StackPanel{Margin=new Thickness(0,0,3,2)};
            scene=null;
            if(Page==0)Island();
            if(Page==1)Visuals();
            if(Page==2)Apps();
            if(Page==3)SystemPage();
            if(Page==4)PositionPage();
        }
        TextBlock Note(string text) {
            var note=Ui.Put(body,Ui.Label(text,12.5,ui.Sub));note.TextWrapping=TextWrapping.Wrap;note.LineHeight=19;
            note.Margin=new Thickness(2,11,2,0);return note;
        }
        StackPanel Group(double space) {
            var group=new StackPanel();
            var card=Ui.Put(body,ui.PanelCard(group));card.Margin=new Thickness(0,space,0,0);return group;
        }
        void Row(StackPanel group,string label,string hint,FrameworkElement control,double height=65) {
            if(group.Children.Count>0)Ui.Put(group,new Border{Height=1,Margin=new Thickness(16,0,16,0),Background=Ui.Brush(ui.Edge)});
            var row=Ui.Put(group,Ui.Cols(-1,0));row.Height=height;row.Margin=new Thickness(17,0,17,0);
            var stack=Ui.Put(row,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0)});
            Ui.Put(stack,Ui.Label(label,14,ui.Ink,true));
            if(hint!=null)Ui.Put(stack,Ui.Label(hint,12,ui.Sub)).Margin=new Thickness(0,3,0,0);
            Ui.Put(row,control,1);
        }
        void Switch(StackPanel group,string label,string hint,bool value,Action<bool> action) {
            Row(group,label,hint,ui.Toggle(label,value,action));
        }
        void Range(StackPanel group,string label,string suffix,int value,int min,int max,Action<int> set) {
            var controls=Ui.Cols(178,66);
            var number=Ui.Put(controls,Ui.Label(value+suffix,13,ui.Accent,true),1);number.TextAlignment=TextAlignment.Right;
            Ui.Put(controls,ui.Slider(label,value,min,max,delegate(int v){
                set(v);number.Text=v+suffix;host.Changed();if(scene!=null)scene.InvalidateVisual();
            }));
            Row(group,label,null,controls,47);
        }
        void Island() {
            scene=Ui.Put(body,new Scene(P){Height=156});
            var group=Group(16);
            Switch(group,"Заменить панель задач","При выходе вернётся панель Windows",P.Replace,host.SetReplace);
            Switch(group,"Сворачивать в полоску","Наведите курсор на полоску, чтобы показать Dock",P.AutoHide,delegate(bool on){P.AutoHide=on;host.Changed();});
            Note("Островок раскрывается поверх окон. Развёрнутые окна занимают всю доступную площадь экрана.");
            var bar=Ui.Put(body,Ui.Cols(-1,0));bar.Margin=new Thickness(2,17,2,0);
            var txt=Ui.Put(bar,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
            Ui.Put(txt,Ui.Label(P.Replace?"Панель Windows скрыта":"Режим знакомства",14,ui.Accent,true));
            Ui.Put(txt,Ui.Label(P.Replace?(host.ExitKey==null?"Для выхода используйте меню Dock":"Быстрый выход по "+host.ExitKey):"Панель Windows остаётся на месте",12,ui.Sub)).Margin=new Thickness(0,3,0,0);
            Ui.Put(bar,ui.Button(P.Replace?"Вернуть панель":"Оформление",delegate{if(P.Replace)host.SetReplace(false);else{Page=1;Build();}},true),1);
        }
        void Visuals() {
            var theme=Group(0);var buttons=new StackPanel{Orientation=Orientation.Horizontal};
            string[] labels={"Система","Светлая","Тёмная"},values={"Auto","Light","Dark"};
            for(int i=0;i<3;i++) {
                var value=values[i];
                var b=Ui.Put(buttons,ui.Button(labels[i],delegate{P.Theme=value;host.Changed();Build();},P.Theme==value));
                b.Margin=new Thickness(5,0,0,0);b.Height=31;
            }
            Row(theme,"Тема",null,buttons,54);
            var group=Group(12);
            Range(group,"Размер иконок"," DIP",P.Size,28,64,v=>P.Size=v);
            Range(group,"Увеличение иконки"," %",P.Zoom,0,35,v=>P.Zoom=v);
            Range(group,"Скругление"," DIP",P.Radius,8,44,v=>P.Radius=v);
            Range(group,"Отступ от края"," DIP",P.Gap,3,32,v=>P.Gap=v);
            Range(group,"Прозрачность"," %",100-P.Tint,10,90,v=>P.Tint=100-v);
            Range(group,"Размытие"," DIP",P.Blur,0,22,v=>P.Blur=v);
            Range(group,"Время раскрытия"," мс",P.Speed,80,650,v=>P.Speed=v);
            Note("При размытии фон под Dock и открытой панелью обрабатывается в памяти. При 0 считывание отключено.");
        }
        void Apps() {
            var banner=Ui.Put(body,Ui.Cols(-1,0));banner.Margin=new Thickness(0,0,0,4);
            Ui.Put(banner,Ui.Label("Закреплено · "+P.Pins.Count,15,ui.Sub,true));
            Ui.Put(banner,ui.Button("+  Добавить",host.Browse,true),1);
            var group=Group(10);
            foreach(var pin in P.Pins) {
                int i=P.Pins.IndexOf(pin);
                var grid=Ui.Cols(36,-1,34,34,34);grid.Height=56;grid.Margin=new Thickness(14,0,12,0);
                Ui.Put(grid,new Image{Source=Icons.Get(new Tile(pin)),Width=29,Height=29,HorizontalAlignment=HorizontalAlignment.Left});
                var name=Ui.Put(grid,Ui.Label(pin.Name,14,ui.Ink,true),1);name.ToolTip=pin.Target;
                var up=Ui.Put(grid,ui.Symbol("\uE74A","Выше",delegate{host.Reorder(pin.Key,P.Pins[i-1].Key);}),2);up.IsEnabled=i>0;
                var down=Ui.Put(grid,ui.Symbol("\uE74B","Ниже",delegate{host.Reorder(pin.Key,P.Pins[i+1].Key);}),3);down.IsEnabled=i<P.Pins.Count-1;
                Ui.Put(grid,ui.Symbol("\uE77A","Открепить",delegate{host.TogglePin(pin);}),4);Ui.Put(group,grid);
            }
            if(P.Pins.Count==0)Ui.Put(group,Ui.Label("Добавьте приложение или ярлык",14,ui.Sub)).Margin=new Thickness(16);
            Note("Перетащите значок в Dock, чтобы изменить порядок. Правый клик по запущенному приложению откроет меню закрепления.");
            Note("Можно перетащить сюда файлы .exe или ярлыки .lnk из Проводника.");
            body.AllowDrop=true;body.Background=Brushes.Transparent;
            body.Drop+=delegate(object s,DragEventArgs e){var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null)host.AddFiles(files);};
        }
        void PositionPage() {
            var diagram=Ui.Put(body,new Grid{Height=175});
            Ui.Put(diagram,new Border{Width=238,Height=138,CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(2),
                Background=Paint.Gradient("#173652","#297F85",40),BorderBrush=Ui.Brush(ui.Sub)});
            var bar=Ui.Put(diagram,new Border{Background=Ui.Brush("#BAEFFFFF"),CornerRadius=new CornerRadius(6),Width=P.Edge%2==0?10:92,Height=P.Edge%2==0?66:10});
            Action position=delegate {
                double q=P.Position*.01-.5;
                bar.RenderTransform=new TranslateTransform(P.Edge==0?-105:P.Edge==2?105:q*126,P.Edge==1?-55:P.Edge==3?55:q*52);
            };
            position();
            var edges=Ui.Put(body,new Grid{Margin=new Thickness(0,7,0,0)});
            for(int n=0;n<4;n++)edges.ColumnDefinitions.Add(new ColumnDefinition());
            string[] names={"Слева","Сверху","Справа","Снизу"};
            foreach(int i in new[]{0,1,2,3}) {
                var b=Ui.Put(edges,ui.Button(names[i],delegate{P.Edge=i;host.Changed();Build();},P.Edge==i),i);
                b.Margin=new Thickness(3,0,3,0);
            }
            var group=Group(20);
            Range(group,P.Edge%2==0?"Положение по высоте":"Положение по ширине"," %",P.Position,0,100,delegate(int value){P.Position=value;position();});
            Switch(group,"Зафиксировать положение","Отключает перетаскивание самого островка",P.Locked,delegate(bool value){P.Locked=value;host.Changed();});
            Note("Тяните за полоску, часы или свободный край островка. Dock притянется к ближайшей стороне экрана. Значки можно сортировать и при включённой фиксации.");
        }
        void SystemPage() {
            var group=Group(0);
            Switch(group,"Запускать при входе в Windows","Только для текущего пользователя",P.Startup,delegate(bool on){
                try{Store.SetStartup(on);P.Startup=on;host.Changed();}catch(Exception ex){host.Error(ex.Message);Build();}
            });
            Switch(group,"Скрывать в полноэкранном режиме","Во время игр и просмотра видео на весь экран",P.Fullscreen,delegate(bool on){P.Fullscreen=on;host.Changed();});
            Switch(group,"Предпросмотр окон","Задержите курсор на значке приложения",P.Preview,delegate(bool on){P.Preview=on;host.Changed();});
            var second=Group(14);
            var peek=ui.Button("Показать",host.Tray);peek.IsEnabled=P.Replace;
            Row(second,"Системный трей","Показать панель Windows на 12 секунд",peek);
            Row(second,"Закрыть Luma Dock","Вернуть панель Windows и выйти",ui.Button("Выйти",host.Quit));
            Note("Повторный запуск Luma Dock открывает настройки. Изменения сохраняются автоматически.");
            Note("Luma Dock   ·   1.4.0   ·   Windows 11");
        }
    }

    // The illustrative preview uses vector artwork and local shell icons.
    internal sealed class Scene : FrameworkElement {
        readonly Preferences prefs;
        readonly Tile[] icons;
        public Scene(Preferences p) {
            prefs=p;icons=Preferences.Defaults().Pins.Select(pin=>new Tile(pin)).ToArray();
            foreach(var t in icons)t.Icon=Icons.Get(t);
        }
        protected override void OnRender(DrawingContext d) {
            double w=ActualWidth,h=ActualHeight;if(w<2||h<2)return;
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h),15,15));d.PushTransform(new ScaleTransform(w/526,h/156));
            d.DrawRectangle(Paint.Gradient("#192951","#53C9C7",84),null,new Rect(0,0,526,156));
            d.DrawEllipse(new RadialGradientBrush(Paint.C("#F3D2AA"),Paint.C("#00F3CCAC")),null,new Point(419,104),160,88);
            d.DrawEllipse(Paint.B("#FFFFE9CB"),null,new Point(416,50),16,16);
            var stars=new Random(61);
            for(int i=0;i<37;i++)d.DrawEllipse(Paint.B("#9EEDFFFF"),null,new Point(stars.Next(525),stars.Next(65)),.75,.75);
            d.DrawGeometry(Paint.Gradient("#4478A0","#6FD3CE",90),null,Geometry.Parse("M0,60 L52,31 89,62 118,49 171,81 231,44 252,61 268,53 337,81 376,65 394,72 462,43 525,74 527,157 0,157 Z"));
            d.DrawGeometry(Paint.Gradient("#235684","#3B92A5",72),null,Geometry.Parse("M0,35 L43,65 58,61 96,83 123,69 158,90 203,83 228,91 289,74 331,90 363,80 387,91 465,59 487,64 527,41 527,157 0,157 Z"));
            d.DrawGeometry(Paint.Gradient("#152743","#206176",25),null,Geometry.Parse("M0,65 C56,93 80,87 142,108 S253,118 353,106 Q430,100 527,64 L527,157 0,157 Z"));
            d.DrawGeometry(Paint.Gradient("#101E39","#0D3144",45),null,Geometry.Parse("M0,82 Q128,127 241,125 Q390,117 527,97 L527,157 0,157 Z"));
            var r=new Rect(72,69,382,65);
            Paint.Lens(d,r,prefs.Radius,prefs,prefs.Light,null,1,.32);
            var ink=prefs.Light?Paint.B("#0A2638"):Brushes.White;
            Paint.Glyph(d,"start","",new Point(105,101),37,ink,null);
            for(int i=0;i<icons.Length;i++)Paint.Glyph(d,null,icons[i].Name,new Point(165+(3-icons.Length)*25+i*50,100),38,ink,icons[i].Icon);
            d.DrawRoundedRectangle(Paint.B("#8FFFE2"),null,new Rect(160+(3-icons.Length)*25,126,10,3),2,2);
            foreach(double x in new[]{133.0,295.0})d.DrawLine(new Pen(Paint.B("#65FFFFFF"),1),new Point(x,86),new Point(x,116));
            Paint.Glyph(d,"settings","",new Point(322,101),36,ink,null);
            Paint.Status(d,367,101,36,ink,prefs.Light,true,PowerInfo.Read());
            Paint.Glyph(d,"time","",new Point(419,101),38,ink,null);
            d.Pop();d.Pop();
        }
    }
}
