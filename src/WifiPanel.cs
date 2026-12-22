using System;
using System.Collections.Generic;
using System.Security;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Luma {
    internal sealed partial class Flyout {
        readonly IWifi wifi;
        Button wifiButton,refreshWifi;
        StackPanel wifiPage;
        Grid wifiContent;
        TextBlock wifiTitle;
        ScrollViewer networkList;
        Border scrollMarker;
        PasswordBox password;
        WifiNetwork selected;
        int generation,wifiTicks;
        bool loading,changing;
        bool WifiVisible {get{return wifiPage!=null;}}
        void RevealPage(FrameworkElement page) {
            var time=TimeSpan.FromMilliseconds(Math.Min(170,duration));
            page.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,time){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        }
        void OpenWifi() {
            if(WifiVisible||Dismissing)return;
            body.Visibility=Visibility.Collapsed;
            wifiPage=Ui.Put(root,new StackPanel{Margin=body.Margin});
            var head=Ui.Put(wifiPage,Ui.Cols(40,-1,34));head.Height=38;
            var back=Ui.Put(head,IconButton("\uE72B","Назад",BackWifi));
            wifiTitle=Ui.Put(head,Ui.Label("Wi-Fi",21,primary,true),1);
            refreshWifi=Ui.Put(head,IconButton("\uE72C","Обновить сети",delegate{LoadWifi(true);}),2);
            WifiRule();
            wifiContent=Ui.Put(wifiPage,new Grid{Height=208,ClipToBounds=true});
            WifiRule();
            var line=Ui.Cols(29,-1,16);
            Ui.Put(line,Ui.Glyph("\uE701",16,secondary));
            Ui.Put(line,Ui.Label("Список сетей Windows",13,primary,true),1);
            Ui.Put(line,Ui.Glyph("\uE8A7",13,secondary),2);
            var native=Ui.Put(wifiPage,ui.Button(line,delegate{Launch("ms-availablenetworks:");}));
            native.Background=Brushes.Transparent;native.Height=34;native.Padding=new Thickness(7,0,6,0);
            native.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            AutomationProperties.SetName(native,"Список сетей Windows");
            RevealPage(wifiPage);back.Focus();
            WifiMessage("Поиск сетей…");LoadWifi(false);
        }
        void WifiRule() {
            Ui.Put(wifiPage,new Border{Height=1,Background=Ui.Brush(rule),Margin=new Thickness(1,4,1,4)});
        }
        void ClearWifi() {
            generation++;
            if(password!=null)password.Clear();
            if(wifiPage!=null)root.Children.Remove(wifiPage);
            wifiPage=null;wifiContent=null;wifiTitle=null;refreshWifi=null;
            password=null;selected=null;networkList=null;scrollMarker=null;loading=false;wifiTicks=0;
        }
        void BackWifi() {
            if(selected!=null) {
                if(password!=null)password.Clear();
                selected=null;password=null;wifiTitle.Text="Wi-Fi";
                refreshWifi.Visibility=Visibility.Visible;
                wifiContent.Children.Clear();
                if(networkList!=null)Ui.Put(wifiContent,networkList);
                if(scrollMarker!=null)Ui.Put(wifiContent,scrollMarker);
                if(changing)WifiMessage("Обновляем подключение…");
                else LoadWifi(false);
                refreshWifi.Focus();
                return;
            }
            ClearWifi();body.Visibility=Visibility.Visible;
            RevealPage(body);wifiButton.Focus();RefreshQuick();
        }
        TextBlock WifiText(string label) {
            var t=Ui.Label(label,13,secondary);
            t.TextWrapping=TextWrapping.Wrap;t.TextAlignment=TextAlignment.Center;
            t.Margin=new Thickness(6,0,6,0);return t;
        }
        void WifiMessage(string message) {
            wifiContent.Children.Clear();
            var block=Ui.Put(wifiContent,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
            var symbol=Ui.Put(block,Ui.Glyph("\uE701",30,ui.Accent));
            symbol.HorizontalAlignment=HorizontalAlignment.Center;symbol.Margin=new Thickness(0,0,0,12);
            Ui.Put(block,WifiText(message));
        }
        void TickWifi() {
            if(selected==null&&!loading&&!changing&&networkList!=null&&++wifiTicks>=7&&!networkList.IsKeyboardFocusWithin)
                LoadWifi(false);
        }
        void LoadWifi(bool scan) {
            if(loading||changing||selected!=null||!WifiVisible||Dismissing)return;
            int stamp=generation;loading=true;wifiTicks=0;refreshWifi.IsEnabled=false;
            if(scan)wifiTitle.Text="Поиск сетей…";
            var dispatcher=Dispatcher;
            ThreadPool.QueueUserWorkItem(delegate {
                List<WifiNetwork> result=null;string problem=null;
                try{result=wifi.List(scan);}
                catch(WifiProblem e){problem=e.Message;}
                catch(Exception){problem="Не удалось получить список сетей. Попробуйте ещё раз.";}
                dispatcher.BeginInvoke(new Action(()=>ReceiveWifi(stamp,scan,result,problem)));
            });
        }
        void ReceiveWifi(int stamp,bool scan,List<WifiNetwork> result,string problem) {
            if(stamp!=generation||Dismissing)return;
            loading=false;refreshWifi.IsEnabled=true;
            if(selected!=null)return;
            wifiTitle.Text="Wi-Fi";
            if(problem!=null||result==null||result.Count==0) {
                networkList=null;WifiMessage(problem??"Сети не найдены. Проверьте, включён ли Wi-Fi, и обновите список.");return;
            }
            if(!scan&&networkList!=null&&networkList.IsVisible&&(networkList.IsMouseOver||networkList.IsKeyboardFocusWithin))return;
            ShowNetworks(result);
        }
        void ShowNetworks(List<WifiNetwork> networks) {
            double scroll=networkList==null?0:networkList.VerticalOffset;
            var items=new StackPanel();
            foreach(var item in networks) {
                var n=item;
                var row=Ui.Cols(33,-1,24,17);
                var bars=Ui.Put(row,new Grid{Width=20,Height=16,HorizontalAlignment=HorizontalAlignment.Left});
                for(int i=0;i<4;i++)Ui.Put(bars,new Border{Background=Ui.Brush(n.Quality>i*25?(n.Connected?ui.Accent:primary):rule),
                    Width=3,Height=4+4*i,CornerRadius=new CornerRadius(1.4),VerticalAlignment=VerticalAlignment.Bottom,
                    HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(i*5,0,0,0)});
                var info=Ui.Put(row,new StackPanel{VerticalAlignment=VerticalAlignment.Center},1);
                Ui.Put(info,Ui.Label(n.Name,14,primary,true));
                string subtitle=(n.Connected?"Подключено · ":n.Saved?"Сохранено · ":"")+n.Kind;
                Ui.Put(info,Ui.Label(subtitle,12,n.Connected?ui.Accent:secondary));
                if(n.Secure)Ui.Put(row,Ui.Glyph("\uE72E",13,secondary),2);
                Ui.Put(row,Ui.Glyph(n.Connected?"\uE73E":"\uE76C",n.Connected?15:11,n.Connected?ui.Accent:soft),3);
                var choice=Ui.Put(items,ui.Button(row,delegate{SelectWifi(n);}));
                choice.Height=50;choice.Margin=new Thickness(0,1,0,1);
                choice.Padding=new Thickness(12,0,7,0);choice.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                choice.Background=n.Connected?Ui.Brush(ui.Light?"#43039989":"#3927A896"):Brushes.Transparent;
                choice.ToolTip=n.Name+" · "+n.Quality+"%";
                AutomationProperties.SetName(choice,n.Name+" · "+subtitle+" · "+n.Quality+"%");
            }
            wifiContent.Children.Clear();
            networkList=Ui.Put(wifiContent,new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,PanningMode=PanningMode.VerticalOnly});
            scrollMarker=null;
            if(networks.Count>4) {
                items.Margin=new Thickness(0,0,6,0);
                var marker=scrollMarker=Ui.Put(wifiContent,new Border{Background=Ui.Brush(soft),Opacity=.61,Height=Math.Max(13,208*4.0/networks.Count),
                    Width=3,CornerRadius=new CornerRadius(1.5),IsHitTestVisible=false,
                    VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Right});
                networkList.ScrollChanged+=delegate(object sender,ScrollChangedEventArgs e) {
                    var view=(ScrollViewer)sender;
                    marker.Margin=new Thickness(0,(208-marker.Height)*view.VerticalOffset/Math.Max(1,view.ScrollableHeight),0,0);
                };
            }
            networkList.ScrollToVerticalOffset(scroll);
        }

        void SelectWifi(WifiNetwork n) {
            if(changing||Dismissing)return;
            selected=n;wifiTitle.Text="Wi-Fi";refreshWifi.Visibility=Visibility.Hidden;
            wifiContent.Children.Clear();
            var page=Ui.Put(wifiContent,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0)});
            var name=Ui.Put(page,Ui.Label(n.Name,18,primary,true));name.ToolTip=n.Name;
            var meta=Ui.Put(page,Ui.Label((n.Connected?"Подключено · ":"")+n.Kind+" · Сигнал "+n.Quality+"%",13,secondary));
            meta.Margin=new Thickness(0,2,0,8);
            if(!n.Supported) {
                Ui.Put(page,WifiText("Для этой сети используйте список сетей Windows внизу."));
                RevealPage(page);return;
            }
            if(n.NeedsKey) {
                var box=new Border{CornerRadius=new CornerRadius(9),BorderThickness=new Thickness(1),BorderBrush=Ui.Brush(rule),
                    Background=Ui.Brush(pane),Padding=new Thickness(10,0,10,0),Height=36};
                var container=Ui.Put(page,new Grid());Ui.Put(container,box);
                password=new PasswordBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Ui.Brush(primary),
                    CaretBrush=Ui.Brush(ui.Accent),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=63,FontSize=15};
                AutomationProperties.SetName(password,"Пароль сети");box.Child=password;
                var hint=Ui.Put(container,Ui.Label("Пароль сети",13,secondary));hint.Margin=new Thickness(12,0,0,0);hint.IsHitTestVisible=false;
                password.PasswordChanged+=delegate(object sender,RoutedEventArgs e){
                    using(var secret=((PasswordBox)sender).SecurePassword)hint.Visibility=secret.Length==0?Visibility.Visible:Visibility.Collapsed;
                };
            }
            bool remember=false;
            if(!n.Connected&&!n.Saved) {
                var save=Ui.Put(page,Ui.Cols(-1,42));save.Height=35;
                Ui.Put(save,Ui.Label("Запомнить сеть в Windows",13,primary));
                Ui.Put(save,ui.Toggle("Запомнить сеть в Windows",false,v=>remember=v),1);
            }
            var issue=Ui.Put(page,WifiText(""));issue.Margin=new Thickness(0,0,0,5);
            issue.Visibility=Visibility.Collapsed;
            string action=n.Connected?"Отключиться":"Подключиться";
            var confirm=Ui.Put(page,ui.Button(action,delegate{ChangeWifi(n,remember,issue);},true));
            confirm.Margin=new Thickness(0,5,0,0);AutomationProperties.SetName(confirm,action);
            RevealPage(page);
            if(password!=null){confirm.IsDefault=true;password.Focus();}else confirm.Focus();
        }
        void ChangeWifi(WifiNetwork target,bool remember,TextBlock issue) {
            if(changing||selected!=target||Dismissing)return;
            SecureString secret=password==null?null:password.SecurePassword;
            if(secret!=null&&secret.Length<8) {
                secret.Dispose();issue.Text="Введите от 8 до 63 символов.";issue.Visibility=Visibility.Visible;
                password.Focus();return;
            }
            if(password!=null){password.Clear();password=null;}
            changing=true;refreshWifi.IsEnabled=false;generation++;loading=false;
            WifiMessage(target.Connected?"Отключаемся…":"Подключаемся…");
            var dispatcher=Dispatcher;
            ThreadPool.QueueUserWorkItem(delegate {
                string result;
                try{result=wifi.Change(target,secret,remember);}
                catch(WifiProblem e){result=e.Message;}
                catch(Exception){result="Не удалось изменить подключение. Повторите попытку.";}
                finally{if(secret!=null)secret.Dispose();}
                dispatcher.BeginInvoke(new Action(()=>WifiChanged(result)));
            });
        }
        void WifiChanged(string result) {
            changing=false;
            if(!WifiVisible||Dismissing)return;
            refreshWifi.Visibility=Visibility.Visible;refreshWifi.IsEnabled=true;
            selected=null;networkList=null;scrollMarker=null;
            if(!String.IsNullOrEmpty(result)){WifiMessage(result+" Нажмите «Обновить», чтобы вернуться к списку.");return;}
            LoadWifi(false);
        }
    }
}
