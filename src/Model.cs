using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using Microsoft.Win32;

namespace Luma {
    public class Preferences {
        public int Edge=3, Position=50;
        public bool Locked;
        public int MotionVersion;
        public int Size=40, Radius=28, Gap=9, Tint=34, Blur=10, Speed=380, Zoom=15;
        public bool Replace, Preview=true, AutoHide=true, Fullscreen=true, Startup;
        public string Theme="Auto";
        public List<Pin> Pins=new List<Pin>();
        public void Sanitize() {
            Edge=Clamp(Edge,0,3); Position=Clamp(Position,0,100);
            Size=Clamp(Size,28,64); Radius=Clamp(Radius,8,44); Gap=Clamp(Gap,3,32);
            Tint=Clamp(Tint,10,90); Blur=Clamp(Blur,0,22); Speed=Clamp(Speed,80,650);
            // Only migrate very short timings imported from the old animation.
            if(MotionVersion<1&&Speed<160)Speed=380;
            MotionVersion=1; Zoom=Clamp(Zoom,0,35);
            if(Theme!="Light" && Theme!="Dark")Theme="Auto";
            Pins=Pins.Where(p=>p!=null && !String.IsNullOrEmpty(p.Target)).GroupBy(p=>p.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToList();
        }
        static int Clamp(int n,int lo,int hi) {return Math.Min(hi,Math.Max(lo,n));}
        public bool Light {
            get {
                if(Theme!="Auto")return Theme=="Light";
                return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",0))==1;
            }
        }
        public static Preferences Defaults() {
            var p=new Preferences{MotionVersion=1};
            p.Pins.Add(Pin.File(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"Проводник"));
            string browser=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Microsoft\Edge\Application\msedge.exe");
            if(File.Exists(browser))p.Pins.Add(Pin.File(browser,"Microsoft Edge"));
            p.Pins.Add(Pin.File(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"Блокнот"));
            return p;
        }
    }

    public class Pin {
        public string Target,Name,Identity,AppId;
        [XmlIgnore] public string Key {get{return Identity??AppId??Target;}}
        public static Pin File(string path,string name=null) {
            var item=new Pin {Target=path,Name=name??Path.GetFileNameWithoutExtension(path),Identity=path};
            if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)) {
                try {
                    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    dynamic link=shell.CreateShortcut(path);
                    string resolved=link.TargetPath;
                    if(!String.IsNullOrEmpty(resolved)&&resolved.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
                        item.Identity=resolved;
                    Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);
                } catch(COMException) {}
            }
            if(String.Equals(Path.GetFileName(item.Identity),"notepad.exe",StringComparison.OrdinalIgnoreCase))
                item.Identity="windows:notepad";
            return item;
        }
        public static bool Accepted(string path) {
            string ext=Path.GetExtension(path).ToLowerInvariant();
            return (ext==".lnk"||ext==".exe")&&System.IO.File.Exists(path);
        }
        public void Launch() {
            if(!String.IsNullOrEmpty(AppId)) {
                Process.Start(new ProcessStartInfo("explorer.exe",@"shell:AppsFolder\"+AppId){UseShellExecute=true});
            } else {
                if(!Accepted(Target))throw new IOException("Проверьте путь к приложению или закрепите его заново.");
                Process.Start(new ProcessStartInfo(Target){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(Target)});
            }
        }
    }
    internal static class Store {
        public static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LumaDock");
        public static string Binary {get{return System.Reflection.Assembly.GetExecutingAssembly().Location;}}
        public static string Config {get{return Path.Combine(Folder,"settings.xml");}}
        public const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        public static void SetStartup(bool enabled) {
            using(var key=Registry.CurrentUser.CreateSubKey(RunKey)) {
                if(enabled)key.SetValue("LumaDock","\""+Binary+"\" --startup");
                else key.DeleteValue("LumaDock",false);
            }
        }
        public static Preferences Load() {
            if(!File.Exists(Config))return Preferences.Defaults();
            using(var r=XmlReader.Create(Config,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=2097152})) {
                var p=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(r);
                p.Sanitize(); return p;
            }
        }
        public static void Save(Preferences prefs) {
            prefs.MotionVersion=1;
            Directory.CreateDirectory(Folder);
            string file=Config+".tmp";
            using(var stream=File.Create(file))new XmlSerializer(typeof(Preferences)).Serialize(stream,prefs);
            if(File.Exists(Config))File.Replace(file,Config,null);else File.Move(file,Config);
        }
    }

    internal class TaskInfo {
        public IntPtr Handle; public string Title; public int Pid;
        public bool Valid {get{return Win.IsWindow(Handle)&&Win.OwnerPid(Handle)==Pid;}}
        public void Activate(bool toggle) {
            if(!Valid)return;
            if(toggle && Win.GetForegroundWindow()==Handle&&!Win.IsIconic(Handle)){Win.ShowWindowAsync(Handle,6);return;}
            if(Win.IsIconic(Handle))Win.ShowWindowAsync(Handle,9);
            Win.SetForegroundWindow(Handle);
        }
    }
    internal class Tile {
        public Pin Pin; public string Command;
        public List<TaskInfo> Windows=new List<TaskInfo>();
        public ImageSource Icon;
        public string Key {get{return Command??Pin.Key;}}
        public string Name {get{return Pin.Name;}}
        public Tile(string cmd,string name) {Command=cmd; Pin=new Pin{Name=name};}
        public Tile(Pin p) {Pin=p;}
    }
    internal static class Tasks {
        static readonly HashSet<string> Excluded=new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "SearchHost.exe","ShellExperienceHost.exe","StartMenuExperienceHost.exe","TextInputHost.exe","ShellHost.exe","LockApp.exe"
        };
        public static List<Tile> Gather() {
            var groups=new List<Tile>(); var byKey=new Dictionary<string,Tile>(StringComparer.OrdinalIgnoreCase);
            Win.EnumWindows(delegate(IntPtr h,IntPtr data) {
                if(!Win.IsWindowVisible(h)||h==Win.GetShellWindow())return true;
                int style=Win.GetWindowLong(h,-20);
                if((style&0x40000)==0 && ((style&0x08000080)!=0 || Win.GetWindow(h,4)!=IntPtr.Zero))return true;
                int pid=Win.OwnerPid(h), cloaked;
                if(pid==Win.Pid || pid==0 || (Win.DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0))return true;
                string title=Win.Title(h);
                if(String.IsNullOrWhiteSpace(title))return true;
                string cls=Win.Class(h);
                if (cls=="Progman"||cls=="WorkerW"||cls=="Shell_TrayWnd"||cls=="Shell_SecondaryTrayWnd")return true;
                string app,path=Win.Exe(pid,out app);
                if(path!=null&&Excluded.Contains(Path.GetFileName(path)))return true;
                if(cls=="ApplicationFrameWindow" && app==null) {
                    Win.EnumChildWindows(h,delegate(IntPtr child,IntPtr unused) {
                        int childPid=Win.OwnerPid(child);if(childPid==pid)return true;
                        string id;var childExe=Win.Exe(childPid,out id);
                        if(childExe==null||id==null)return true;
                        app=id;path=childExe;return false;
                    },IntPtr.Zero);
                }
                var p=path==null?new Pin{Name=title,Identity="frame:pid"+pid}:Pin.File(path);
                if(app!=null){p.AppId=app;if(p.Identity!="windows:notepad")p.Identity=app;}
                if(cls=="CabinetWClass"){p.Name="Проводник";p.Identity=p.Target=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");}
                if(cls=="ApplicationFrameWindow"&&app==null){p.Name=title;p.Identity="frame:"+title;}
                Tile group;
                if(!byKey.TryGetValue(p.Key,out group)){
                    group=new Tile(p);groups.Add(group);byKey.Add(p.Key,group);
                }
                group.Windows.Add(new TaskInfo{Handle=h,Title=title,Pid=pid});
                return true;
            },IntPtr.Zero);
            return groups;
        }

        public static List<Tile> Merge(Preferences prefs,List<Tile> active,List<string> order) {
            var tiles=new List<Tile>();
            foreach(Pin p in prefs.Pins) {
                Tile match=active.Find(t=>Same(t.Key,p.Key));
                var tile=new Tile(p);if(match!=null)tile.Windows=match.Windows;
                tiles.Add(tile);
            }
            tiles.AddRange(active.Where(t=>!tiles.Any(x=>Same(x.Key,t.Key))));
            order.RemoveAll(key=>!tiles.Any(t=>Same(key,t.Key)));
            foreach(var t in tiles)if(!order.Contains(t.Key,StringComparer.OrdinalIgnoreCase))order.Add(t.Key);
            tiles=tiles.OrderBy(t=>order.FindIndex(k=>Same(k,t.Key))).ToList();
            foreach(var t in tiles)t.Icon=Icons.Get(t);
            return tiles;
        }
        public static bool Same(string a,string b) {return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    }

    internal static class Icons {
        static Dictionary<string,ImageSource> cache=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
        [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B")]
        interface IShellItemImageFactory {
            [PreserveSig] int GetImage(Win.PointI size,int flags,out IntPtr bitmap);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=true)]
        static extern int SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IShellItemImageFactory factory);
        [StructLayout(LayoutKind.Sequential)]
        struct BitmapInfo {
            public int Size,Width,Height;public short Planes,Depth;
            public int Compression,Length,XPels,YPels,Used,Important;
        }
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc,IntPtr bmp,int first,int rows,[Out]byte[] data,ref BitmapInfo info,int mode);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window,IntPtr context);
        static ImageSource ShellIcon(string path) {
            Guid id=typeof(IShellItemImageFactory).GUID;IShellItemImageFactory fac;
            if(String.IsNullOrEmpty(path)||SHCreateItemFromParsingName(path,IntPtr.Zero,ref id,out fac)!=0)return null;
            try {
                IntPtr h;
                if(fac.GetImage(new Win.PointI{X=64,Y=64},0x104,out h)!=0||h==IntPtr.Zero)return null;
                try {
                    using(var bmp=System.Drawing.Image.FromHbitmap(h)) {
                        int w=bmp.Width, ht=bmp.Height;
                        if(w<=0||ht<=0||w>512||ht>512)return null;
                        var info=new BitmapInfo{Size=40,Width=w,Height=-ht,Planes=1,Depth=32};
                        var bytes=new byte[w*4*ht];
                        var dc=GetDC(IntPtr.Zero);
                        try {if(GetDIBits(dc,h,0,ht,bytes,ref info,0)!=ht)return null;}
                        finally{ReleaseDC(IntPtr.Zero,dc);}
                        bool hasAlpha=false;
                        for(int i=3;i<bytes.Length;i+=4)if(bytes[i]!=0){hasAlpha=true;break;}
                        if(!hasAlpha)return null;
                        return BitmapSource.Create(w,ht,96,96,PixelFormats.Pbgra32,null,bytes,w*4);
                    }
                } finally {Win.DeleteObject(h);}
            } finally {Marshal.ReleaseComObject(fac);}
        }
        public static ImageSource Get(Tile tile) {
            ImageSource image;
            if(cache.TryGetValue(tile.Key,out image))return image;
            try {
                string path=tile.Pin.Target;
                try {image=ShellIcon(tile.Pin.AppId==null?path:@"shell:AppsFolder\"+tile.Pin.AppId);}
                catch(Exception e){Debug.WriteLine(e.Message);}
                if(image==null && tile.Windows.Count>0) {
                    IntPtr h=tile.Windows[0].Handle, icon;
                    Win.SendMessageTimeout(h,0x7f,new IntPtr(1),IntPtr.Zero,2,60,out icon);
                    if(icon==IntPtr.Zero)icon=Win.GetClassLongPtr(h,-14);
                    if(icon!=IntPtr.Zero) {
                        var copy=Win.CopyIcon(icon);
                        if(copy!=IntPtr.Zero)try{image=Imaging.CreateBitmapSourceFromHIcon(copy,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}
                        finally{Win.DestroyIcon(copy);}
                    }
                }
                if(image==null && !String.IsNullOrEmpty(path)&&File.Exists(path))using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(path)) {
                    if(ico!=null)image=Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                }
            } catch(Exception) {}
            if(image!=null){image.Freeze();if(cache.Count>240)cache.Clear();cache[tile.Key]=image;}
            return image;
        }
    }
}
