using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Collections.Generic;
using D=System.Drawing;

namespace Luma {
    internal static class Paint {
        static readonly Dictionary<string,SolidColorBrush> brushes=new Dictionary<string,SolidColorBrush>();
        static readonly Dictionary<string,FormattedText> labels=new Dictionary<string,FormattedText>();
        static readonly Typeface symbol=new Typeface(new FontFamily("Segoe Fluent Icons"),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
        static readonly Typeface regular=new Typeface("Segoe UI");
        static readonly Typeface strong=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        public static Color C(string hex) {return B(hex).Color;}
        public static SolidColorBrush B(string c) {
            SolidColorBrush b;
            if(!brushes.TryGetValue(c,out b)) {
                b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));b.Freeze();brushes.Add(c,b);
            }
            return b;
        }
        public static SolidColorBrush A(byte a,byte r,byte g,byte b) {return new SolidColorBrush(Color.FromArgb(a,r,g,b));}
        public static LinearGradientBrush Gradient(string a,string b,double deg) {return new LinearGradientBrush(C(a),C(b),deg);}
        static readonly LinearGradientBrush film=Film(), edge=Rim(), start=LogoFill();
        static LinearGradientBrush LogoFill() {
            var fill=Gradient("#60D9FF","#178CFF",65);fill.Freeze();return fill;
        }
        static LinearGradientBrush Film() {
            var value=new LinearGradientBrush {StartPoint=new Point(.44,0),EndPoint=new Point(.56,1)};
            value.GradientStops.Add(new GradientStop(C("#50FFFFFF"),0));
            value.GradientStops.Add(new GradientStop(C("#1BE5FAFF"),.15));
            value.GradientStops.Add(new GradientStop(C("#04D9FAFF"),.65));
            value.GradientStops.Add(new GradientStop(C("#23B8DEFF"),.96));
            value.GradientStops.Add(new GradientStop(C("#4CDFFBFF"),1));
            value.Freeze();return value;
        }
        static LinearGradientBrush Rim() {
            var value=new LinearGradientBrush{StartPoint=new Point(0,.1),EndPoint=new Point(1,.9)};
            string[] colors={"#F0FFFFFF","#60FFFFFF","#257DABDD","#8FDBF7FF","#E9FFFFFF"};
            for(int i=0;i<5;i++)value.GradientStops.Add(new GradientStop(C(colors[i]),i*.25));
            value.Freeze();return value;
        }
        public static void Text(DrawingContext d,string s,Point center,double size,Brush ink,bool glyph=false,bool bold=false) {
            var key=s+"|"+size+"|"+glyph+"|"+bold+"|"+ink;
            FormattedText t;
            if(!labels.TryGetValue(key,out t)){
                t=new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,glyph?symbol:bold?strong:regular,size,ink,Win.Scale);
                if(labels.Count>128)labels.Clear();labels[key]=t;
            }
            d.DrawText(t,new Point(center.X-t.Width/2,center.Y-t.Height/2));
        }
        static readonly Geometry bolt=MakeBolt();
        static Geometry MakeBolt() {
            var shape=Geometry.Parse("M 1.0,-7.0 L -4.8,0.9 L -0.9,0.9 L -2.0,6.9 L 4.9,-1.4 L 1,-1.4 L 3.1,-7 Z");
            shape.Freeze();return shape;
        }
        public static void Status(DrawingContext d,double x,double y,double size,Brush ink,bool light,bool online,PowerInfo battery) {
            double em=Math.Min(19,Math.Max(12,size*.39));
            double cy=battery.Present?y-6:y;
            Text(d,online?"\uE968":"\uE774",new Point(x-em*.58,cy),em,ink,true);
            Text(d,"\uE994",new Point(x+em*.58,cy),em,ink,true);
            if(!battery.Present)return;
            bool charging=battery.Charging;
            var accent=B(light?"#006842":"#68FFBD");
            var outline=charging?accent:ink;
            double left=x-(charging?16:11),top=y+em*.5-1;
            d.DrawRoundedRectangle(A(75,14,25,39),new Pen(outline,1.1),new Rect(left,top,19,9),2.25,2.25);
            d.DrawRoundedRectangle(outline,null,new Rect(left+20.25,top+2.6,1.5,3.8),.75,.75);
            if(battery.Percent>0) {
                var fill=charging?accent:battery.Percent<=15?B("#FF825F"):ink;
                d.DrawRoundedRectangle(fill,null,new Rect(left+1.5,top+1.5,Math.Max(1,.16*battery.Percent),6),1,1);
            }
            if(charging) {
                d.PushTransform(new TranslateTransform(x+12.2,top+4.5));
                var pen=new Pen(light?B("#CCF2FFFF"):B("#CC032C25"),1.3){LineJoin=PenLineJoin.Round};
                d.DrawGeometry(accent,pen,bolt);
                d.Pop();
            }
        }
        public static void Glyph(DrawingContext d,string name,string title,Point center,double size,Brush ink,ImageSource icon) {
            double x=center.X,y=center.Y;
            if(icon!=null){d.DrawImage(icon,new Rect(x-size/2,y-size/2,size,size));return;}
            if(name=="start") {
                double r=size*.358;
                for(int i=0;i<4;i++)
                    d.DrawRoundedRectangle(start,null,new Rect(x-r+(i%2)*(r+1),y-r+(i/2)*(r+1),r-1,r-1),1,1);
            } else if(name=="time") {
                Text(d,DateTime.Now.ToString("HH:mm"),new Point(x,y-7),14,ink,false,true);
                Text(d,DateTime.Now.ToString("dd.MM"),new Point(x,y+9),11,ink);
            } else if(name=="settings"||name=="more") {
                Text(d,name=="settings"?"\uE713":"\uE712",center,size*.64,ink,true);
            } else {
                d.DrawRoundedRectangle(Gradient("#3F84D7","#234893",60),null,new Rect(x-size*.46,y-size*.46,size*.92,size*.92),size*.24,size*.24);
                Text(d,title.Length==0?"?":title.Substring(0,1).ToUpper(),center,size*.5,Brushes.White,false,true);
            }
        }

        public static void Lens(DrawingContext d, Rect r,double radius,Preferences p,bool light,ImageSource backdrop,double t,double shine,double texture=1,bool panel=false) {
            double a=Math.Min(radius,Math.Min(r.Height,r.Width)/2);
            var clip=new RectangleGeometry(r,a,a);
            for(int i=6;i>0;i--) {
                double spread=i*(.35+.8*t);
                var shadow=new Rect(r.X-spread,r.Y-spread+3*t,r.Width+spread*2,r.Height+spread*2);
                d.DrawRoundedRectangle(A((byte)(4+3*t),6,13,25),null,shadow,a+spread,a+spread);
            }
            d.PushClip(clip);
            if(backdrop!=null) {d.PushOpacity(.84*t*texture);d.DrawImage(backdrop,r);d.Pop();}
            // Retain the Dock's own rim, film, specular highlight and tint.
            // The larger surfaces need a contrast layer behind small text.
            if(panel) {
                var contrast=light?Gradient("#C5ECF5FD","#DBF3F8FC",82):Gradient("#AE0C1929","#C5081322",82);
                d.DrawRectangle(contrast,null,r);
            }
            byte alpha=(byte)Math.Min(255,255*(p.Tint*.01*t+.46*(1-t)));
            d.DrawRectangle(light?A(alpha,240,249,255):A(alpha,13,22,37),null,r);
            d.DrawRectangle(film,null,r);
            var glow=new RadialGradientBrush(C("#33FFFFFF"),C("#00F0FFFF")){RadiusX=.26,RadiusY=1,Center=new Point(shine,0),GradientOrigin=new Point(shine,0)};
            d.DrawRectangle(glow,null,r);
            d.Pop();
            d.DrawRoundedRectangle(null,new Pen(edge,1.15),r,a,a);
            if(t<.32) {
                d.PushOpacity(1-Motion.Smooth(t/.32));
                d.DrawRoundedRectangle(B("#CCF7FCFF"),null,r.Height>r.Width?new Rect(r.X+r.Width/2-1.6,r.Y+(r.Height-64)/2,3.2,64):new Rect(r.X+(r.Width-64)/2,r.Y+r.Height/2-1.6,64,3.2),2,2);
                d.Pop();
            }
        }
    }

    // Only the visible strip behind the dock is sampled, once per reveal.
    // Pixels remain in RAM. With blur at zero the glass is fully composited by WPF.
    internal static class Glass {
        public static ImageSource Sample(Rect r,int blur,int radius) {
            if(blur==0)return null;
            int w=Win.Px(r.Width),h=Win.Px(r.Height),left=Win.Px(r.Left),top=Win.Px(r.Top);
            if(w<2||h<2||left<0||top<0||w>8192||h>8192||w*h>4000000)return null;
            try {
                using(var bmp=new D.Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppRgb)) {
                    using(var g=D.Graphics.FromImage(bmp))g.CopyFromScreen(left,top,0,0,new D.Size(w,h),D.CopyPixelOperation.SourceCopy);
                    var bytes=bmp.LockBits(new D.Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.ReadOnly,bmp.PixelFormat);
                    var data=new int[w*h];try{Marshal.Copy(bytes.Scan0,data,0,data.Length);}finally{bmp.UnlockBits(bytes);}
                    return Refract(data,w,h,Win.Px(blur),Win.Px(radius));
                }
            } catch(Exception){return null;}
        }
        internal static BitmapSource Refract(int[] data,int w,int h,int blur,int radius) {
            int[] tmp=new int[data.Length];
            for(int pass=0;pass<2;pass++) {
                Box(data,tmp,w,h,1,w,Math.Max(1,blur/2));
                Box(tmp,data,h,w,w,1,Math.Max(1,blur/2));
            }
            double arc=Math.Min(radius,Math.Min(w,h)/2.0),band=Math.Min(arc,Math.Max(5,h*.21));
            for(int y=0;y<h;y++)for(int x=0;x<w;x++) {
                double dx=x-Math.Max(arc,Math.Min(w-1-arc,x)),dy=y-Math.Max(arc,Math.Min(h-1-arc,y));
                double dist=Math.Sqrt(dx*dx+dy*dy),depth=arc-dist;
                if(dist<1||depth>band){tmp[y*w+x]=data[y*w+x];continue;}
                double k=1-Math.Max(0,depth)/band;
                double shift=band*k*k*1.3/dist;
                int sx=Math.Max(0,Math.Min(w-1,(int)Math.Round(x-dx*shift)));
                int sy=Math.Max(0,Math.Min(h-1,(int)Math.Round(y-dy*shift)));
                tmp[y*w+x]=data[sy*w+sx];
            }
            var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,tmp,w*4);image.Freeze();return image;
        }
        static void Box(int[] src,int[] dst,int len,int count,int step,int line,int r) {
            int n=2*r+1;
            for(int j=0;j<count;j++) {
                int start=j*line,R=0,G=0,B=0;
                for(int i=-r;i<=r;i++){
                    int c=src[start+Math.Min(len-1,Math.Max(i,0))*step];
                    R+=(c>>16)&255;G+=(c>>8)&255;B+=c&255;
                }
                for(int i=0;i<len;i++){
                    dst[start+i*step]=((R/n)<<16)|((G/n)<<8)|(B/n);
                    int c=src[start+Math.Max(i-r,0)*step],v=src[start+Math.Min(i+r+1,len-1)*step];
                    R+=((v>>16)&255)-((c>>16)&255);G+=((v>>8)&255)-((c>>8)&255);B+=(v&255)-(c&255);
                }
            }
        }
    }
}
