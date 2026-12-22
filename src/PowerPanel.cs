using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Luma {
    internal sealed partial class Flyout {
        TextBlock powerNumber,powerLabel;
        BatteryGauge gauge;
        DeviceChannel sound,brightness;
        LevelRow volume,display;
        int polls;
        void BuildQuick() {
            var head=Row(66,79,-1,34);
            gauge=Ui.Put(head,new BatteryGauge(ui.Light){Width=67,Height=36});
            var words=Ui.Put(head,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(7,0,1,0)},1);
            powerNumber=Ui.Put(words,Ui.Label("",29,primary,true));
            powerLabel=Ui.Put(words,Ui.Label("",13,secondary));
            Ui.Put(head,IconButton("\uE713","Питание и батарея",delegate{Launch("ms-settings:powersleep");}),2);
            UpdatePower();
            Separator(11,15);
            var wireless=Row(48,-1,10,-1);
            wifiButton=Ui.Put(wireless,Shortcut("\uE701","Wi-Fi","Выбрать сеть Wi-Fi",OpenWifi));
            Ui.Put(wireless,Shortcut("\uE702","Bluetooth","Параметры Bluetooth",delegate{Launch("ms-settings:bluetooth");}),2);
            Ui.Put(body,new Border{Height=13});
            volume=new LevelRow(this,true);
            display=new LevelRow(this,false);
            sound=volume.Channel;brightness=display.Channel;
            Separator(12,5);
            Footer("Быстрые настройки","\uF8A6","Win + A",0x41);
        }
        void RefreshQuick() {
            UpdatePower();
            if(++polls%2==0&&!volume.Manipulating)sound.Refresh();
            if(polls%4==0&&!display.Manipulating)brightness.Refresh();
        }
        void UpdatePower() {
            PowerInfo state=readPower();
            if(gauge.Snapshot.SameAs(state)&&!String.IsNullOrEmpty(powerNumber.Text))return;
            gauge.Snapshot=state;gauge.InvalidateVisual();
            powerNumber.Text=state.Percent>=0?state.Percent+"%":"Питание";
            powerLabel.Text=state.Present?state.Caption.Split('·')[0].Trim():(state.PluggedIn?"От сети":"Батарея недоступна");
            AutomationProperties.SetName(gauge,powerLabel.Text);
        }
        Button Shortcut(string symbol,string label,string title,Action action) {
            var line=Ui.Cols(26,-1,14);
            Ui.Put(line,Ui.Glyph(symbol,18,primary));
            Ui.Put(line,Ui.Label(label,13.5,primary,true),1);
            Ui.Put(line,Ui.Glyph("\uE76C",11,secondary),2);
            var b=ui.Button(line,action);
            b.Height=46;b.Background=Ui.Brush(pane);b.BorderThickness=new Thickness(1);
            b.BorderBrush=Ui.Brush(rule);b.Padding=new Thickness(13,0,8,0);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.ToolTip=title;AutomationProperties.SetName(b,title);return b;
        }
        sealed class BatteryGauge:FrameworkElement {
            readonly bool light;
            internal PowerInfo Snapshot;
            static readonly Geometry Bolt=Geometry.Parse("M 34 4 L 22 20 L 29 20 L 26 32 L 41 15 L 33 15 L 37 4 Z");
            public BatteryGauge(bool bright){light=bright;}
            protected override void OnRender(DrawingContext d) {
                var outline=Paint.B(light?"#84102F3E":"#BEF4FCFF");
                var area=new Rect(1.75,3.75,58,28.5);
                d.DrawRoundedRectangle(Paint.B(light?"#1A224255":"#42081921"),new Pen(outline,1.75),area,8,8);
                d.DrawRoundedRectangle(outline,null,new Rect(62.5,13,3.5,10),1.7,1.7);
                if(Snapshot.Percent>0) {
                    var fill=Snapshot.Charging?Paint.Gradient("#64F7B2","#23CA8A",40):
                        Snapshot.Percent<=15?Paint.Gradient("#FEB481","#FF685F",55):
                        light?Paint.Gradient("#168C81","#05685F",60):Paint.Gradient("#BCFFEC","#68E3C9",60);
                    d.DrawRoundedRectangle(fill,null,new Rect(5.3,7.3,Math.Max(1.8,Snapshot.Percent*.51),21.4),4.8,4.8);
                }
                if(Snapshot.Charging) {
                    d.DrawGeometry(Brushes.White,new Pen(Paint.B("#CD07312F"),2.25){LineJoin=PenLineJoin.Round},Bolt);
                }else if(!Snapshot.Present||Snapshot.Percent<0) {
                    Paint.Text(d,"–",new Point(31,17),18,outline);
                }
            }
        }
        sealed class LevelRow {
            readonly Flyout owner;
            readonly bool audio;
            readonly Grid row;
            readonly Button icon,fallback;
            readonly TextBlock label;
            readonly Slider slider;
            bool applying,muted;
            internal readonly DeviceChannel Channel;
            internal bool Manipulating {get{return slider.IsMouseCaptureWithin;}}
            public LevelRow(Flyout panel,bool soundRow) {
                owner=panel;audio=soundRow;
                string title=audio?"Громкость":"Яркость";
                row=owner.Row(46,39,-1,48);
                icon=Ui.Put(row,owner.IconButton(audio?"\uE994":"\uE706",audio?"Отключить звук":"Параметры экрана",ClickIcon));
                slider=Ui.Put(row,owner.ui.Slider(title,0,0,100,SetValue),1);
                slider.Width=Double.NaN;slider.Margin=new Thickness(6,0,6,0);
                label=Ui.Put(row,Ui.Label("",13,owner.primary,true),2);
                label.TextAlignment=TextAlignment.Right;label.Margin=new Thickness(0,0,5,0);
                fallback=Ui.Put(row,owner.ui.Button(title+"…",OpenSettings),1);
                Grid.SetColumnSpan(fallback,2);fallback.Background=Brushes.Transparent;
                fallback.HorizontalContentAlignment=HorizontalAlignment.Left;
                fallback.Padding=new Thickness(6,0,5,0);fallback.Foreground=Ui.Brush(owner.secondary);
                slider.Visibility=label.Visibility=Visibility.Collapsed;
                icon.IsEnabled=false;
                Channel=new DeviceChannel(owner.controls,audio,Apply);
            }
            void OpenSettings(){owner.Launch(audio?"ms-settings:sound":"ms-settings:display");}
            void ClickIcon() {
                if(!audio){OpenSettings();return;}
                muted=!muted;
                UpdateIcon();
                Channel.Change(null,muted);
            }
            void UpdateIcon() {
                string glyph=audio?(muted?"\uE74F":"\uE994"):"\uE706";
                icon.Content=Ui.Glyph(glyph,18,muted?owner.ui.Accent:owner.primary);
                if(audio) {
                    string action=muted?"Включить звук":"Отключить звук";
                    icon.ToolTip=action;AutomationProperties.SetName(icon,action);
                }
            }
            void SetValue(int value) {
                label.Text=value+"%";
                if(!applying&&slider.Visibility==Visibility.Visible)
                    Channel.Change(value,null);
            }
            void Apply(int? value,bool silent) {
                if(owner.Dismissing||Manipulating)return;
                applying=true;
                try {
                    bool ok=value.HasValue&&value>=0&&value<=100;
                    fallback.Visibility=ok?Visibility.Collapsed:Visibility.Visible;
                    slider.Visibility=label.Visibility=ok?Visibility.Visible:Visibility.Collapsed;
                    icon.IsEnabled=ok;
                    if(!ok) {
                        fallback.Content=audio?"Параметры звука  ›":"Параметры экрана  ›";
                        return;
                    }
                    muted=silent;
                    slider.Value=value.Value;label.Text=value.Value+"%";UpdateIcon();
                } finally {applying=false;}
            }
        }
    }
}
