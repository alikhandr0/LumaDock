using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Luma {
    public static class Mark {
        public static ImageSource Logo() {
            var group=new DrawingGroup();
            using(var d=group.Open()) {
                var fill=new LinearGradientBrush(Color.FromRgb(12,32,51),Color.FromRgb(27,61,83),65);
                d.DrawRoundedRectangle(fill,null,new Rect(0,0,64,64),17,17);
                var peak=Geometry.Parse("M 9,43 C 13,34 20,15 27,15 C 35,15 41,39 49,39 L 55,39 C 53,45 49,49 43,49 C 31,49 30,29 26,29 C 22,29 20,42 16,45 C 13,47 10,46 9,43 Z");
                d.DrawGeometry(new LinearGradientBrush(Color.FromRgb(191,255,239),Color.FromRgb(69,199,229),80),null,peak);
                d.DrawGeometry(new LinearGradientBrush(Color.FromRgb(88,168,255),Color.FromRgb(140,247,217),0.0),null,Geometry.Parse("M 11,44 C 18,43 30,38 38,26 C 41,22 45,20 51,23 C 46,33 33,49 19,49 C 14,49 11,47 11,44 Z"));
                d.DrawEllipse(Brushes.White,null,new Point(48,15),3.3,3.3);
            }
            group.Freeze();return new DrawingImage(group);
        }
#if MAKEICON
        [STAThread] static void Main(string[] args) {
            int[] sizes={16,24,32,48,64,128,256};
            using(var f=new BinaryWriter(File.Create(args[0]))) {
                f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
                int offset=6+16*sizes.Length;
                foreach(int s in sizes) {
                    var v=new DrawingVisual();using(var d=v.RenderOpen())d.DrawImage(Logo(),new Rect(0,0,s,s));
                    var bmp=new RenderTargetBitmap(s,s,96,96,PixelFormats.Pbgra32);bmp.Render(v);
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                    using(var m=new MemoryStream()) {
                        png.Save(m); f.Write((byte)s);f.Write((byte)s);f.Write((short)0);f.Write((short)1);f.Write((short)32);
                        f.Write((int)m.Length);f.Write(offset);
                        long saved=f.BaseStream.Position;f.BaseStream.Position=offset;f.Write(m.ToArray());f.BaseStream.Position=saved;
                        offset+=(int)m.Length;
                    }
                }
            }
        }
#endif
    }
}
