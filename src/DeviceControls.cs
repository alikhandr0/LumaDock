using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace Luma {
    // A null reading means this endpoint is unavailable. The flyout offers
    // the matching Windows Settings page instead of displaying a guessed value.
    internal interface IDeviceControls {
        int? ReadVolume(out bool muted);
        bool WriteVolume(int? value,bool? muted);
        int? ReadBrightness();
        bool WriteBrightness(int value);
    }

    internal sealed class DeviceControls : IDeviceControls {
        [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumerator {}
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevices {
            void EnumAudioEndpoints(int flow,int mask,out IntPtr collection);
            void GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
        }
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice {
            void Activate(ref Guid iid,int context,IntPtr activation,[MarshalAs(UnmanagedType.IUnknown)] out object obj);
        }
        // Core Audio COM methods are declared in their native vtable order.
        [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume {
            void RegisterControlChangeNotify(IntPtr notify);
            void UnregisterControlChangeNotify(IntPtr notify);
            void GetChannelCount(out uint count);
            void SetMasterVolumeLevel(float level,ref Guid context);
            void SetMasterVolumeLevelScalar(float level,ref Guid context);
            void GetMasterVolumeLevel(out float level);
            void GetMasterVolumeLevelScalar(out float level);
            void SetChannelVolumeLevel(uint channel,float level,ref Guid context);
            void SetChannelVolumeLevelScalar(uint channel,float level,ref Guid context);
            void GetChannelVolumeLevel(uint channel,out float level);
            void GetChannelVolumeLevelScalar(uint channel,out float level);
            void SetMute([MarshalAs(UnmanagedType.Bool)]bool value,ref Guid context);
            void GetMute([MarshalAs(UnmanagedType.Bool)]out bool value);
        }
        static bool WithSpeaker(Action<IVolume> use) {
            IDevices devices=null;IDevice device=null;object volume=null;
            try {
                devices=(IDevices)new MMDeviceEnumerator();
                devices.GetDefaultAudioEndpoint(0,1,out device);
                Guid id=typeof(IVolume).GUID;
                device.Activate(ref id,23,IntPtr.Zero,out volume);
                use((IVolume)volume);return true;
            } catch(COMException) { return false; }
              catch(InvalidCastException) { return false; }
            finally {
                if(volume!=null)Marshal.ReleaseComObject(volume);
                if(device!=null)Marshal.ReleaseComObject(device);
                if(devices!=null)Marshal.ReleaseComObject(devices);
            }
        }
        public int? ReadVolume(out bool muted) {
            float level=0;bool silent=false;
            bool ok=WithSpeaker(delegate(IVolume v){v.GetMasterVolumeLevelScalar(out level);v.GetMute(out silent);});
            muted=silent;return ok?(int?)Math.Round(level*100):null;
        }
        public bool WriteVolume(int? value,bool? muted) {
            if(value<0||value>100||(!value.HasValue&&!muted.HasValue))return false;
            return WithSpeaker(delegate(IVolume v){
                Guid context=Guid.Empty;
                if(value.HasValue)v.SetMasterVolumeLevelScalar(value.Value/100f,ref context);
                if(muted.HasValue)v.SetMute(muted.Value,ref context);
            });
        }
        static int? Display(int? set) {
            if(set<0||set>100)return null;
            string name=set.HasValue?"WmiMonitorBrightnessMethods":"WmiMonitorBrightness";
            try {
                using(var query=new ManagementObjectSearcher(@"root\wmi","SELECT * FROM "+name+" WHERE Active=TRUE")) {
                    query.Options.Timeout=TimeSpan.FromSeconds(2);
                    using(var displays=query.Get())foreach(ManagementObject display in displays)using(display) {
                        if(!set.HasValue) {
                            object level=display["CurrentBrightness"];
                            return level==null?(int?)null:Convert.ToInt32(level);
                        }
                        object result=display.InvokeMethod("WmiSetBrightness",new object[]{(uint)0,(byte)set.Value});
                        return result!=null&&Convert.ToUInt32(result)==0?set:null;
                    }
                }
            } catch(ManagementException) {} catch(COMException) {} catch(UnauthorizedAccessException) {}
              catch(InvalidOperationException) {}
            return null;
        }
        public int? ReadBrightness(){return Display(null);}
        public bool WriteBrightness(int value){return Display(value).HasValue;}
    }

    // One serial queue per slider. Only direct manipulation issues writes.
    // Coalesce drag samples and discard stale reads if input arrived meanwhile.
    internal sealed class DeviceChannel {
        readonly Dispatcher ui;
        readonly IDeviceControls controls;
        readonly bool audio;
        readonly Action<int?,bool> update;
        int? nextValue;
        bool? nextMute;
        bool busy,stopped;
        public DeviceChannel(IDeviceControls device,bool sound,Action<int?,bool> apply) {
            controls=device;audio=sound;ui=Dispatcher.CurrentDispatcher;update=apply;
        }
        public void Refresh(){if(!busy&&!stopped)Begin();}
        public void Change(int? value,bool? mute) {
            if(stopped)return;
            if(value.HasValue)nextValue=value;
            if(mute.HasValue)nextMute=mute;
            if(!busy)Begin();
        }
        void Begin() {
            busy=true;
            int? value=nextValue;bool? mute=nextMute;
            nextValue=null;nextMute=null;
            ThreadPool.QueueUserWorkItem(delegate {
                int? result=null;bool silent=false;
                try {
                    bool ok=true;
                    if(value.HasValue||mute.HasValue)
                        ok=audio?controls.WriteVolume(value,mute):controls.WriteBrightness(value.Value);
                    if(ok)result=audio?controls.ReadVolume(out silent):controls.ReadBrightness();
                } catch(Exception) { result=null; }
                if(ui.HasShutdownStarted)return;
                ui.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                    busy=false;
                    if(nextValue.HasValue||nextMute.HasValue){Begin();return;}
                    if(!stopped)update(result,silent);
                }));
            });
        }
        public void Stop(){stopped=true;}
    }
}
