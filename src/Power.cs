using System;
using System.Runtime.InteropServices;

namespace Luma {
    // One GetSystemPowerStatus call returns a coherent snapshot of the AC,
    // charge and percentage flags, even if the charger is being connected.
    internal struct PowerInfo {
        [StructLayout(LayoutKind.Sequential)]
        struct Raw {
            public byte Ac, Flags, Percent, Saver;
            public int Seconds, FullSeconds;
        }
        [DllImport("kernel32.dll")]
        static extern bool GetSystemPowerStatus(out Raw status);

        internal readonly bool Present, Charging, PluggedIn;
        internal readonly int Percent;
        internal PowerInfo(byte ac,byte flags,byte percent) {
            bool known=flags!=255;
            Present=known?(flags&128)==0:percent<=100;
            PluggedIn=ac==1;
            Charging=Present&&known&&ac!=0&&(flags&8)!=0;
            Percent=Present&&percent<=100?(int)percent:-1;
        }
        internal static PowerInfo Read() {
            Raw raw;
            return GetSystemPowerStatus(out raw)?new PowerInfo(raw.Ac,raw.Flags,raw.Percent):new PowerInfo(255,255,255);
        }
        internal string Caption {
            get {
                if(!Present)return "Сеть и звук";
                string state=Charging?"Заряжается":PluggedIn?(Percent==100?"Полностью заряжено":"Питание от сети"):"От батареи";
                return Percent<0?state:state+" · "+Percent+"%";
            }
        }
        internal bool SameAs(PowerInfo other) {
            return Present==other.Present&&Charging==other.Charging&&PluggedIn==other.PluggedIn&&Percent==other.Percent;
        }
    }
}
