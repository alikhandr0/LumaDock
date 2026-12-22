using System;
using System.IO;
using System.Diagnostics;
using System.Threading;

namespace Luma {
    // Only toggle Explorer's taskbar. Luma never registers a work-area AppBar.
    internal class Taskbar {
        public virtual IntPtr Handle {get{return Win.Bar;}}
        public virtual bool Visible(IntPtr h){return Win.IsWindowVisible(h);}
        public virtual void Show(IntPtr h,bool display){Win.ShowWindowAsync(h,display?5:0);}
        public virtual int ReadState(IntPtr hwnd) {
            var data=new Win.AppBar(hwnd);
            return (int)(Win.SHAppBarMessage(4,ref data).ToUInt64()&3);
        }
        public virtual void State(IntPtr hwnd,int flags) {
            var data=new Win.AppBar(hwnd){Param=new IntPtr(flags)};
            Win.SHAppBarMessage(10,ref data);
        }
    }
    internal sealed class ShellLease : IDisposable {
        readonly Taskbar taskbar;
        public ShellLease():this(new Taskbar()) {}
        internal ShellLease(Taskbar backend) {taskbar=backend;}
        static string Marker {get{return Path.Combine(Store.Folder,"taskbar.restore");}}
        public bool Active {get;private set;}
        public bool Peek {get;private set;}
        IntPtr bar;
        int flags;
        Process guard;
        public static void Recover() {Restore(new Taskbar());}
        internal static void Restore(Taskbar panel) {
            if(!File.Exists(Marker))return;
            int original;var hwnd=panel.Handle;
            if(hwnd==IntPtr.Zero)return;
            if(!Int32.TryParse(File.ReadAllText(Marker),out original) || original<0 || original>3)return;
            panel.Show(hwnd,true);
            if(panel.ReadState(hwnd)!=original)panel.State(hwnd,original);
            panel.Show(hwnd,true);
            File.Delete(Marker);
        }
        public static void Watch(int id) {
            using(var parent=Process.GetProcessById(id))
            using(var ready=EventWaitHandle.OpenExisting(@"Local\LumaDock.Ready."+id)) {
                if(!String.Equals(parent.MainModule.FileName,Store.Binary,StringComparison.OrdinalIgnoreCase))return;
                ready.Set();
                while(!parent.WaitForExit(600)){
                    if(!File.Exists(Marker))return;
                }
                using(var mutex=new Mutex(false,Program.Single)) {
                    try {if(!mutex.WaitOne(4000))return;}catch(AbandonedMutexException){}
                    try { Recover(); } finally {mutex.ReleaseMutex();}
                }
            }
        }
        internal Action PrepareGuard {get;set;}
        void StartGuard() {
            if(PrepareGuard!=null){PrepareGuard();return;}
            if(guard!=null&&!guard.HasExited)return;
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\LumaDock.Ready."+Win.Pid)) {
                guard=Process.Start(new ProcessStartInfo(Store.Binary,"--watch "+Win.Pid){UseShellExecute=false,CreateNoWindow=true});
                if(!ready.WaitOne(4000)||guard.HasExited)throw new InvalidOperationException("Не удалось запустить помощник для возврата панели Windows.");
            }
        }
        public void Acquire() {
            if(Active)return;
            bar=taskbar.Handle;
            if(bar==IntPtr.Zero||!taskbar.Visible(bar))throw new InvalidOperationException("Панель Windows уже скрыта или недоступна. Сначала верните её и повторите попытку.");
            flags=taskbar.ReadState(bar);
            Directory.CreateDirectory(Store.Folder);
            File.WriteAllText(Marker,flags.ToString());
            try {
                StartGuard();Active=true;
                taskbar.State(bar,flags|1);taskbar.Show(bar,false);
            } catch {if(Active)Dispose();else if(File.Exists(Marker))File.Delete(Marker);throw;}
        }
        public void ShowTray(bool peek) {
            if(!Active)return;
            Peek=peek;
            if(peek) {
                taskbar.Show(bar,true);taskbar.State(bar,flags&~1);taskbar.Show(bar,true);
            } else {
                taskbar.State(bar,flags|1);taskbar.Show(bar,false);
            }
        }
        public void Maintain() {
            if(!Active)return;
            if(PrepareGuard==null&&(guard==null||guard.HasExited))throw new InvalidOperationException("Помощник завершил работу. Панель Windows восстановлена.");
            if(taskbar.Handle==IntPtr.Zero)return;
            if(bar!=taskbar.Handle){bar=taskbar.Handle;taskbar.State(bar,flags|1);}
            if(!Peek && taskbar.Visible(bar))taskbar.Show(bar,false);
        }
        public void Dispose() {
            if(!Active)return;
            Restore(taskbar);Active=false;Peek=false;
            if(guard!=null){guard.Dispose();guard=null;}
        }
    }
}
