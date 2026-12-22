using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

[assembly:AssemblyTitle("Luma Dock Setup")]
[assembly:AssemblyProduct("Luma Dock")]
[assembly:AssemblyVersion("1.4.0.0")]

namespace Luma {
    internal static class Installer {
        public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","LumaDock");
        public static readonly string Binary=Path.Combine(Root,"LumaDock.exe");
        static readonly string Self=Assembly.GetExecutingAssembly().Location;
        static readonly string Maintenance=Path.Combine(Root,"LumaDock-Setup.exe");
        static readonly string Start=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Luma Dock.lnk");
        static readonly string Restore=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Luma Dock — вернуть панель Windows.lnk");
        static readonly string Desktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Luma Dock.lnk");
        public static bool HasShortcut {get{return File.Exists(Desktop);}}
        const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LumaDock";
        const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int RegisterWindowMessage(string msg);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam);

        static void Stop() {
            var window=FindWindow(null,"LumaDock.Island");
            if(window!=IntPtr.Zero)PostMessage(window,RegisterWindowMessage("LumaDock.Quit.v1"),IntPtr.Zero,IntPtr.Zero);
            for(int i=0;i<45;i++) {
                if(!File.Exists(Binary))return;
                try {using(File.Open(Binary,FileMode.Open,FileAccess.ReadWrite,FileShare.None))return;}
                catch(IOException){Thread.Sleep(120);}
                catch(UnauthorizedAccessException){Thread.Sleep(120);}
            }
            throw new IOException("Закройте Luma Dock и повторите попытку.");
        }
        static void Shortcut(string file,bool remove) {
            if(remove&&!File.Exists(file))return;
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic shortcut=shell.CreateShortcut(file);
            try {
                if(File.Exists(file)&&!String.Equals((string)shortcut.TargetPath,Binary,StringComparison.OrdinalIgnoreCase)) {
                    if(remove)return;
                    throw new IOException("Ярлык с таким именем уже используется. "+file);
                }
                if(remove){File.Delete(file);return;}
                shortcut.TargetPath=Binary;shortcut.WorkingDirectory=Root;shortcut.IconLocation=Binary+",0";
                shortcut.Arguments=file==Restore?"--quit":"";
                shortcut.Description="Luma Dock";shortcut.Save();
            } finally {Marshal.FinalReleaseComObject(shortcut);Marshal.FinalReleaseComObject(shell);}
        }
        public static void Extract(string path) {
            using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("LumaDock.exe"))
            using(var dest=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                if(data==null)throw new IOException("Приложение отсутствует в установщике.");
                data.CopyTo(dest);dest.Flush(true);
            }
        }
        public static void Install(bool desktop) {
            Stop();
            Directory.CreateDirectory(Root);
            string tmp=Path.Combine(Root,Guid.NewGuid().ToString("N")+".tmp");
            try{
                Extract(tmp);
                if(File.Exists(Binary))File.Replace(tmp,Binary,null);else File.Move(tmp,Binary);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
            if(!String.Equals(Self,Maintenance,StringComparison.OrdinalIgnoreCase))File.Copy(Self,Maintenance,true);
            using(var reg=Registry.CurrentUser.CreateSubKey(Key)) {
                reg.SetValue("DisplayName","Luma Dock");reg.SetValue("DisplayVersion","1.4.0");
                reg.SetValue("DisplayIcon",Binary);reg.SetValue("InstallLocation",Root);
                reg.SetValue("UninstallString","\""+Maintenance+"\" --remove");
                reg.SetValue("NoModify",1,RegistryValueKind.DWord);reg.SetValue("NoRepair",1,RegistryValueKind.DWord);
                reg.SetValue("EstimatedSize", (int)((new FileInfo(Binary).Length+new FileInfo(Maintenance).Length)/1024),RegistryValueKind.DWord);
            }
            Shortcut(Start,false);Shortcut(Restore,false);if(desktop)Shortcut(Desktop,false);
        }
        public static void Remove() {
            Stop();
            Shortcut(Start,true);Shortcut(Restore,true);Shortcut(Desktop,true);
            using(var run=Registry.CurrentUser.OpenSubKey(Run,true)) {
                if(run!=null&&((run.GetValue("LumaDock") as string)??"").IndexOf(Binary,StringComparison.OrdinalIgnoreCase)>=0)
                    run.DeleteValue("LumaDock",false);
            }
            File.Delete(Binary);File.Delete(Maintenance);
            if(Directory.Exists(Root)&&Directory.GetFileSystemEntries(Root).Length==0)Directory.Delete(Root);
            Registry.CurrentUser.DeleteSubKey(Key,false);
        }

        [STAThread] public static int Main(string[] args) {
            try {
                bool remove=args.Length==1&&args[0]=="--remove";
                if(remove&&String.Equals(Self,Maintenance,StringComparison.OrdinalIgnoreCase)){
                    string path=Path.Combine(Path.GetTempPath(),"LumaDock-"+Guid.NewGuid().ToString("N")+".exe");
                    File.Copy(Self,path,false);Process.Start(path,"--remove");return 0;
                }
                var app=new Application();return app.Run(new Wizard(remove));
            } catch(Exception ex){MessageBox.Show(ex.Message,"Luma Dock",MessageBoxButton.OK,MessageBoxImage.Error);return 1;}
        }
    }
    internal class Wizard:Window {
        readonly Ui ui=new Ui(false);
        readonly bool remove,update;
        bool shortcut=true,done;
        public Wizard(bool uninstall) {
            remove=uninstall;update=!remove&&File.Exists(Installer.Binary);
            if(update)shortcut=Installer.HasShortcut;
            Width=500;Height=395;Title=remove?"Удалить Luma Dock":update?"Обновить Luma Dock":"Установить Luma Dock";
            Build();
        }
        void Build() {
            var panel=new Grid{Margin=new Thickness(28,26,28,25)};
            var stack=Ui.Put(panel,new StackPanel());
            var head=Ui.Put(stack,Ui.Cols(66,-1,32));Ui.Drag(this,head);
            Ui.Put(head,new Image{Source=Mark.Logo(),Width=54,Height=54,HorizontalAlignment=HorizontalAlignment.Left});
            Ui.Put(head,Ui.Label("Luma Dock",25,ui.Ink,true),1);
            Ui.Put(head,ui.Symbol("\uE8BB","Закрыть",Close),2);
            string caption=done?(remove?"Приложение удалено":"Всё готово"):(remove?"Удалить приложение?":update?"Обновление до 1.4.0":"Установка для Windows 11");
            var title=Ui.Put(stack,Ui.Label(caption,19,ui.Ink,true));title.Margin=new Thickness(0,24,0,8);
            string detail=remove?"Панель Windows будет восстановлена. Настройки и список приложений останутся на компьютере.":"Потребуется меньше 1 МБ. Замена панели задач и автозапуск включаются отдельно в настройках.";
            if(update)detail="По клику на батарею и часы откроются новые стеклянные панели. Настройки и закреплённые приложения сохранятся.";
            if(done)detail=remove?"Настройки сохранены для повторной установки.":"Наведите курсор на полоску у края экрана. За часы или свободный край можно перетащить островок.";
            var desc=Ui.Put(stack,Ui.Label(detail,14,ui.Sub));desc.TextWrapping=TextWrapping.Wrap;desc.LineHeight=21;
            if(!remove&&!done&&!update) {
                var row=Ui.Put(stack,Ui.Cols(-1,0));row.Margin=new Thickness(0,20,0,0);
                Ui.Put(row,Ui.Label("Ярлык на рабочем столе",14,ui.Ink));Ui.Put(row,ui.Toggle("Ярлык на рабочем столе",shortcut,v=>shortcut=v),1);
            }
            var foot=Ui.Put(panel,Ui.Cols(-1,0,0));foot.VerticalAlignment=VerticalAlignment.Bottom;
            Ui.Put(foot,Ui.Label("Версия 1.4.0",12,ui.Sub));
            if(!done||!remove)Ui.Put(foot,ui.Button(done?"Закрыть":"Отмена",Close),1);
            var action=Ui.Put(foot,ui.Button(done?(remove?"Готово":"Запустить"):(remove?"Удалить":update?"Обновить":"Установить"),Submit,true),2);
            action.Margin=new Thickness(9,0,0,0);action.MinWidth=116;
            Ui.Frame(this,panel,ui);
        }
        void Submit() {
            try {
                if(done){if(!remove)Process.Start(Installer.Binary);Close();return;}
                if(remove)Installer.Remove();else Installer.Install(shortcut);
                done=true;Build();
            } catch(Exception e){MessageBox.Show(this,e.Message,"Luma Dock",MessageBoxButton.OK,MessageBoxImage.Warning);}
        }
    }
}
