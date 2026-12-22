using System;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Luma {
    internal static class Win {
        [StructLayout(LayoutKind.Sequential)]
        public struct RectI { public int L,T,R,B; public int Width {get{return R-L;}} public int Height {get{return B-T;}} }
        [StructLayout(LayoutKind.Sequential)]
        public struct PointI { public int X,Y; }
        [StructLayout(LayoutKind.Sequential)]
        public struct AppBar {
            public int Size; public IntPtr Window; public int Message,Edge;
            public RectI Bounds; public IntPtr Param;
            public AppBar(IntPtr window) : this() { Size=Marshal.SizeOf(typeof(AppBar)); Window=window; }
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct ThumbProps {
            public int Flags; public RectI Destination,Source; public byte Opacity;
            public int Visible,ClientOnly;
        }
        public delegate bool EnumProc(IntPtr window,IntPtr data);
        [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h,EnumProc callback,IntPtr data);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc callback,IntPtr data);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h,int command);
        [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h,int command);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out RectI rect);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out RectI rect);
        [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h,ref PointI point);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out PointI point);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int size);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int size);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls,string title);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int GetWindowLong(IntPtr h,int key);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int SetWindowLong(IntPtr h,int key,int val);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] public static extern int GetDpiForSystem();
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,int mods,int vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan,int flags,UIntPtr extra);
        [DllImport("shell32.dll")] public static extern UIntPtr SHAppBarMessage(int msg,ref AppBar data);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h,int key,out int value,int size);
        [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr source,out IntPtr thumb);
        [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
        [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(IntPtr thumb,out PointI size);
        [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref ThumbProps props);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int val,int size);
        [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(int access,bool inherit,int id);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h,int flags,StringBuilder name,ref int size);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr h,ref int size,StringBuilder name);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CopyIcon(IntPtr h);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr wp,IntPtr lp,int options,int timeout,out IntPtr result);
        [DllImport("user32.dll",EntryPoint="GetClassLongPtrW")] public static extern IntPtr GetClassLongPtr(IntPtr h,int n);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);

        public static readonly int Pid=Process.GetCurrentProcess().Id;
        public static double Scale {get{return GetDpiForSystem()/96.0;}}
        public static int Px(double dip) {return (int)Math.Round(dip*Scale);}
        public static double W {get{return GetSystemMetrics(0)/Scale;}}
        public static double H {get{return GetSystemMetrics(1)/Scale;}}
        public static IntPtr Handle(Window w) {return new WindowInteropHelper(w).Handle;}
        public static string Title(IntPtr h) {var s=new StringBuilder(512);GetWindowText(h,s,s.Capacity);return s.ToString();}
        public static string Class(IntPtr h) {var s=new StringBuilder(128);GetClassName(h,s,s.Capacity);return s.ToString();}
        public static int OwnerPid(IntPtr h) {int pid;GetWindowThreadProcessId(h,out pid);return pid;}
        public static IntPtr Bar {get{return FindWindow("Shell_TrayWnd",null);}}
        public static void AsTool(Window w,bool noFocus) {
            IntPtr hwnd=Handle(w);
            SetWindowLong(hwnd,-20,(GetWindowLong(hwnd,-20)&~0x40000)|0x80|(noFocus?0x08000000:0));
        }
        public static void Keys(byte second) {
            keybd_event(0x5B,0,1,UIntPtr.Zero);
            if(second!=0){keybd_event(second,0,0,UIntPtr.Zero);keybd_event(second,0,2,UIntPtr.Zero);}
            keybd_event(0x5B,0,3,UIntPtr.Zero);
        }
        // A maximized application can now cover the monitor, including the title
        // area of borderless desktop apps. Keep the overlay usable in that state.
        internal static bool CoversMonitor(bool maximized,PointI p,RectI r,int width,int height) {
            return !maximized && p.X<=0 && p.Y<=0 && p.X+r.Width>=width && p.Y+r.Height>=height;
        }
        public static bool FullScreen() {
            IntPtr h=GetForegroundWindow();
            if(h==IntPtr.Zero || h==GetShellWindow() || OwnerPid(h)==Pid || IsIconic(h))return false;
            string c=Class(h);
            if(c=="WorkerW"||c=="Progman"||c=="Shell_TrayWnd"||c=="Windows.UI.Core.CoreWindow" && Title(h)=="")return false;
            RectI r; PointI p=new PointI();
            return GetClientRect(h,out r)&&ClientToScreen(h,ref p)&&
                   CoversMonitor(IsZoomed(h),p,r,GetSystemMetrics(0),GetSystemMetrics(1));
        }
        public static string Exe(int pid,out string app) {
            app=null; IntPtr h=OpenProcess(0x1000,false,pid);
            if(h==IntPtr.Zero)return null;
            try {
                var name=new StringBuilder(4096);int n=name.Capacity;
                if(!QueryFullProcessImageName(h,0,name,ref n))return null;
                var id=new StringBuilder(512);int m=id.Capacity;
                if(GetApplicationUserModelId(h,ref m,id)==0 && id.ToString().Contains("!")) app=id.ToString();
                return name.ToString();
            } finally {CloseHandle(h);}
        }
    }
}
