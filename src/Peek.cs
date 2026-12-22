using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Luma {
    // A non-layered destination is required for live DWM thumbnails.
    internal sealed class Peek : Window {
        sealed class Hint:Border {
            readonly Preferences prefs;
            readonly bool light;
            public Hint(Preferences p,bool bright) {prefs=p;light=bright;}
            protected override void OnRender(DrawingContext d) {
                if(ActualWidth>4&&ActualHeight>4)
                    Paint.Lens(d,new Rect(1,1,ActualWidth-2,ActualHeight-2),prefs.Radius,prefs,light,null,1,.29,1,true);
            }
        }
        TextBlock caption;
        public void UpdateCaption(string name) {
            if(caption!=null)caption.Text=name;
        }
        readonly List<IntPtr> thumbs=new List<IntPtr>();
        public readonly string Key;
        public Peek(Tile tile,Point anchor,int edge,bool light,bool previews,Action done,Preferences prefs=null) {
            Key=tile.Key;Title="Luma Dock · Обзор";
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowActivated=false;ShowInTaskbar=false;Topmost=true;
            var ui=new Ui(light);
            Background=Ui.Brush(ui.Card);FontFamily=new FontFamily("Segoe UI");
            int count=previews?Math.Min(tile.Windows.Count,Math.Max(1,(int)((Win.W-32)/224))):0;
            Width=count==0&&Key=="quick"?228:count==0?Math.Min(285,Math.Max(84,tile.Name.Length*8+32)):count*224+12;Height=count==0?36:166;
            double x=edge==0?anchor.X:edge==2?anchor.X-Width:anchor.X-Width/2;
            double y=edge==1?anchor.Y:edge==3?anchor.Y-Height:anchor.Y-Height/2;
            Left=Math.Max(5,Math.Min(Win.W-Width-5,x));Top=Math.Max(5,Math.Min(Win.H-Height-5,y));
            bool status=prefs!=null&&count==0&&(Key=="time"||Key=="quick");
            var canvas=new Canvas();
            if(status) {
                AllowsTransparency=true;Background=Brushes.Transparent;
                Content=new Hint(prefs,light){Child=canvas};
            } else Content=canvas;
            if(count==0) {
                var name=Ui.Label(tile.Name,13,ui.Ink,true);caption=name;name.Width=Width-16;name.TextAlignment=TextAlignment.Center;
                Canvas.SetLeft(name,8);Canvas.SetTop(name,8);canvas.Children.Add(name);
            } else for(int i=0;i<count;i++) {
                TaskInfo task=tile.Windows[i];var g=Ui.Cols(-1,30);g.Width=216;g.Height=32;
                var title=Ui.Put(g,Ui.Label(task.Title,12,ui.Ink,true));title.Margin=new Thickness(5,0,0,0);
                Ui.Put(g,ui.Symbol("\uE8BB","Закрыть окно",delegate{if(task.Valid)Win.PostMessage(task.Handle,16,IntPtr.Zero,IntPtr.Zero);done();}),1);
                Canvas.SetLeft(g,10+i*224);Canvas.SetTop(g,4);canvas.Children.Add(g);
                var area=new Border{Width=216,Height=122,Background=Ui.Brush(ui.Surface),CornerRadius=new CornerRadius(7),Cursor=Cursors.Hand};
                area.Child=new Image{Source=tile.Icon,Width=36,Height=36};
                area.MouseLeftButtonUp+=delegate{task.Activate(false);done();};
                title.MouseLeftButtonUp+=delegate{task.Activate(false);done();};
                Canvas.SetLeft(area,10+i*224);Canvas.SetTop(area,36);canvas.Children.Add(area);
            }
            SourceInitialized+=delegate {
                Win.AsTool(this,true);
                if(status)return;
                IntPtr win=Win.Handle(this);int mode=2;Win.DwmSetWindowAttribute(win,33,ref mode,4);
                int dark=light?0:1;Win.DwmSetWindowAttribute(win,20,ref dark,4);
                for(int i=0;i<count;i++) {
                    IntPtr thumb;
                    if(!tile.Windows[i].Valid||Win.DwmRegisterThumbnail(win,tile.Windows[i].Handle,out thumb)!=0)continue;
                    thumbs.Add(thumb);
                    Win.PointI size;
                    if(Win.DwmQueryThumbnailSourceSize(thumb,out size)!=0||size.X<=0||size.Y<=0)continue;
                    double scale=Math.Min(214.0/size.X,120.0/size.Y),w=scale*size.X,h=scale*size.Y;
                    double cx=118+i*224,cy=97;
                    var prop=new Win.ThumbProps{Flags=1|4|8,Visible=1,Opacity=255,Destination=new Win.RectI{
                        L=Win.Px(cx-w/2),R=Win.Px(cx+w/2),T=Win.Px(cy-h/2),B=Win.Px(cy+h/2)}};
                    Win.DwmUpdateThumbnailProperties(thumb,ref prop);
                }
            };
            Closing+=delegate{foreach(var t in thumbs)Win.DwmUnregisterThumbnail(t);thumbs.Clear();};
        }
        public bool Near(Point p){return new Rect(Left-12,Top-12,Width+24,Height+24).Contains(p);}
    }
}
