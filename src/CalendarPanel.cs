using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Documents;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Luma {
    internal sealed partial class Flyout {
        static readonly CultureInfo ru=CultureInfo.GetCultureInfo("ru-RU");
        static readonly string[] week={"Пн","Вт","Ср","Чт","Пт","Сб","Вс"};
        DateTime today,chosen;
        TextBlock clockText,dateText,monthText;
        UniformGrid dates;
        readonly Button[] days=new Button[42];
        readonly Border[] circles=new Border[42];
        readonly TextBlock[] numbers=new TextBlock[42];

        internal static DateTime MonthStart(DateTime value) {
            return new DateTime(value.Year,value.Month,1);
        }
        internal static DateTime GridStart(DateTime value) {
            DateTime month=MonthStart(value);
            return month.AddDays(-(((int)month.DayOfWeek+6)%7));
        }
        static string Capital(string text){return Char.ToUpper(text[0],ru)+text.Substring(1);}
        void BuildCalendar() {
            DateTime current=clock();today=chosen=current.Date;
            var head=Row(60,-1,34);
            var lines=Ui.Put(head,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,0,0)});
            clockText=Ui.Put(lines,Ui.Label(current.ToString("HH:mm:ss"),30,primary,true));
            Typography.SetNumeralAlignment(clockText,FontNumeralAlignment.Tabular);
            dateText=Ui.Put(lines,Ui.Label("",13,secondary));
            Ui.Put(head,IconButton("\uE713","Настройки даты и времени",delegate{Launch("ms-settings:dateandtime");}),1);
            Separator(10,8);
            var nav=Row(34,-1,78,32,32);
            monthText=Ui.Put(nav,Ui.Label("",16,primary,true));monthText.Margin=new Thickness(5,0,0,0);
            var back=Ui.Put(nav,ui.Button("Сегодня",delegate{Choose(clock().Date);}),1);
            AutomationProperties.SetName(back,"Сегодня");
            back.Padding=new Thickness(4,0,4,0);back.Height=28;back.Foreground=Ui.Brush(ui.Accent);
            back.Background=Ui.Brush(ui.Light?"#27017261":"#1F73EED6");
            Ui.Put(nav,IconButton("\uE76B","Предыдущий месяц",delegate{Browse(-1);}),2);
            Ui.Put(nav,IconButton("\uE76C","Следующий месяц",delegate{Browse(1);}),3);
            var headings=Ui.Put(body,new UniformGrid{Rows=1,Columns=7,Height=26});
            for(int col=0;col<7;col++){
                var label=Ui.Put(headings,Ui.Label(week[col],11.5,col>=5?ui.Accent:secondary,true));
                label.TextAlignment=TextAlignment.Center;
            }
            dates=Ui.Put(body,new UniformGrid{Rows=6,Columns=7,Height=192});
            for(int i=0;i<42;i++) {
                int index=i;
                var number=numbers[i]=Ui.Label("",13.5,primary);
                number.TextAlignment=TextAlignment.Center;
                var badge=circles[i]=new Border{Width=31,Height=31,CornerRadius=new CornerRadius(16),Child=number,BorderThickness=new Thickness(1)};
                var b=days[i]=Ui.Put(dates,ui.Button(badge,delegate{Choose(GridStart(chosen).AddDays(index));}));
                b.Background=Brushes.Transparent;b.Height=32;b.Padding=new Thickness(0);
            }
            dates.PreviewMouseWheel+=delegate(object s,MouseWheelEventArgs e){Browse(e.Delta>0?-1:1);e.Handled=true;};
            Separator(9,5);
            Footer("Уведомления","\uEA8F","Win + N",0x4E);
            PaintCalendar();
        }
        internal DateTime SelectedDay {get{return chosen;}}
        internal void Browse(int delta) {
            if((delta<0&&chosen.Year==2&&chosen.Month==1)||(delta>0&&chosen.Year==9998&&chosen.Month==12))return;
            Choose(chosen.AddMonths(delta));
        }
        void Choose(DateTime date) {
            if(date.Year<2||date.Year>9998)return;
            chosen=date.Date;PaintCalendar();
        }
        void PaintCalendar() {
            monthText.Text=Capital(chosen.ToString("MMMM yyyy",ru));
            dateText.Text=Capital(chosen.ToString("dddd, d MMMM",ru));
            DateTime start=GridStart(chosen);
            for(int i=0;i<42;i++) {
                var day=start.AddDays(i);bool current=day==today,active=day==chosen;
                var badge=circles[i];var number=numbers[i];
                number.Text=day.Day.ToString();
                number.Foreground=Ui.Brush(current?ui.OnAccent:active?ui.Accent:day.Month!=chosen.Month?soft:primary);
                number.FontWeight=active||current?FontWeights.Bold:FontWeights.Normal;
                badge.Background=current?Ui.Brush(ui.Accent):Brushes.Transparent;
                badge.BorderBrush=active&&!current?Ui.Brush(ui.Accent):Brushes.Transparent;
                days[i].IsTabStop=active;
                AutomationProperties.SetName(days[i],day.ToString("D",ru)+(current?", сегодня":"")+(active?", выбрано":""));
            }
        }
        void RefreshClock() {
            DateTime now=clock();
            clockText.Text=now.ToString("HH:mm:ss");
            if(today!=now.Date){
                if(chosen==today)chosen=now.Date;
                today=now.Date;PaintCalendar();
            }
        }
        void CalendarKey(KeyEventArgs e) {
            switch(e.Key) {
                case System.Windows.Input.Key.PageUp:Browse(-1);break;
                case System.Windows.Input.Key.PageDown:Browse(1);break;
                case System.Windows.Input.Key.Home:Choose(clock().Date);break;
                case System.Windows.Input.Key.Left:Choose(chosen.AddDays(-1));break;
                case System.Windows.Input.Key.Right:Choose(chosen.AddDays(1));break;
                case System.Windows.Input.Key.Up:Choose(chosen.AddDays(-7));break;
                case System.Windows.Input.Key.Down:Choose(chosen.AddDays(7));break;
                default:return;
            }
            e.Handled=true;days[(chosen-GridStart(chosen)).Days].Focus();
        }
    }
}
