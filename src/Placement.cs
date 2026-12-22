using System;
using System.Windows;

namespace Luma {
    // Edge numbers follow ABE_LEFT / TOP / RIGHT / BOTTOM. The canonical
    // drawing surface always runs from the first icon towards the clock.
    internal struct Placement {
        public int Edge;
        public double Length, Depth;
        public Rect Bounds;
        public bool Vertical {get{return Edge==0||Edge==2;}}
        public static Rect Available(bool replacing) {
            var screen=new Rect(0,0,Win.W,Win.H);
            Win.RectI bar;
            if(replacing||!Win.IsWindowVisible(Win.Bar)||!Win.GetWindowRect(Win.Bar,out bar))return screen;
            Rect r=Rect.Intersect(screen,new Rect(bar.L/Win.Scale,bar.T/Win.Scale,Math.Max(0,bar.Width)/Win.Scale,Math.Max(0,bar.Height)/Win.Scale));
            if(r.IsEmpty||r.Width<3||r.Height<3)return screen;
            if(r.Width>r.Height&&r.Height<screen.Height/3) {
                if(r.Top<3)screen.Y=r.Height;
                screen.Height-=r.Height;
            } else if(r.Width<screen.Width/3) {
                if(r.Left<3)screen.X=r.Width;
                screen.Width-=r.Width;
            }
            return screen;
        }
        public static int Nearest(Point p, Rect area) {
            double[] dd={Math.Abs(p.X-area.Left),Math.Abs(p.Y-area.Top),Math.Abs(area.Right-p.X),Math.Abs(area.Bottom-p.Y)};
            int best=0;for(int i=1;i<4;i++)if(dd[i]<dd[best])best=i;
            return best;
        }
        public static int Offset(Point p,int edge,Rect area,double length) {
            bool vert=edge==0||edge==2;
            double room=(vert?area.Height:area.Width)-length;
            if(room<1)return 50;
            double along=(vert?p.Y-area.Y:p.X-area.X)-length*.5;
            return (int)Math.Round(Math.Max(0,Math.Min(1,along/room))*100);
        }
        public Placement(Preferences p,Rect area,double length,double depth) {
            Edge=p.Edge;Length=length;Depth=depth;
            bool vert=Edge==0||Edge==2;
            double spare=Math.Max(0,(vert?area.Height:area.Width)-length);
            double shift=spare*p.Position/100;
            double x=vert?(Edge==0?area.Left+p.Gap-12:area.Right-p.Gap-depth+12):area.X+shift;
            double y=vert?area.Y+shift:(Edge==1?area.Top+p.Gap-12:area.Bottom-p.Gap-depth+12);
            Bounds=new Rect(Math.Round(x),Math.Round(y),vert?depth:length,vert?length:depth);
        }
        public Point Map(double x,double y) {
            if(Edge==0)return new Point(Depth-y,x);
            if(Edge==1)return new Point(x,Depth-y);
            if(Edge==2)return new Point(y,x);
            return new Point(x,y);
        }
        public Point Local(Point p) {
            if(Edge==0)return new Point(p.Y,Depth-p.X);
            if(Edge==1)return new Point(p.X,Depth-p.Y);
            if(Edge==2)return new Point(p.Y,p.X);
            return p;
        }
        public Rect Map(Rect r) {return new Rect(Map(r.X,r.Y),Map(r.Right,r.Bottom));}
        public Point Screen(double x,double y) {Point p=Map(x,y);return new Point(p.X+Bounds.X,p.Y+Bounds.Y);}
    }
}
