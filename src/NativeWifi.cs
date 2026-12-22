using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;

namespace Luma {
    // All calls run on a worker. No shell commands, profile exports or files.
    internal sealed class NativeWifi:IWifi {
        const string Dll="wlanapi.dll";
        static readonly IntPtr Zero=IntPtr.Zero;
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        internal struct Adapter {
            public Guid Id;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string Description;
            public int State;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        internal struct Network {
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string Profile;
            public int Length;
            [MarshalAs(UnmanagedType.ByValArray,SizeConst=32)] public byte[] Ssid;
            public int Type,Count,Connectable,Reason,PhyCount;
            [MarshalAs(UnmanagedType.ByValArray,SizeConst=8)] public int[] Phys;
            public int More,Quality,Secure,Auth,Cipher,Flags,Reserved;

            internal WifiNetwork Item(Guid adapter) {
                if(Type!=1||Length<=0||Length>32)return null;
                string name=WifiNetwork.Display(Ssid,Length);
                if(String.IsNullOrWhiteSpace(name))return null;
                return new WifiNetwork{Adapter=adapter,Name=name,Hex=BitConverter.ToString(Ssid,0,Length).Replace("-",""),
                    Profile=(Flags&2)!=0?Profile:null,Connected=(Flags&1)!=0,Quality=Math.Max(0,Math.Min(100,Quality)),
                    Available=Connectable!=0,Secure=Secure!=0,Auth=Auth,Cipher=Cipher};
            }
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct Request {
            public int Mode;
            public IntPtr Profile,Ssid,Bssids;
            public int Type,Flags;
        }
        [DllImport(Dll)] static extern uint WlanOpenHandle(uint version,IntPtr reserved,out uint negotiated,out IntPtr handle);
        [DllImport(Dll)] static extern uint WlanCloseHandle(IntPtr handle,IntPtr reserved);
        [DllImport(Dll)] static extern void WlanFreeMemory(IntPtr data);
        [DllImport(Dll)] static extern uint WlanEnumInterfaces(IntPtr handle,IntPtr reserved,out IntPtr interfaces);
        [DllImport(Dll)] static extern uint WlanGetAvailableNetworkList(IntPtr handle,ref Guid adapter,uint flags,IntPtr reserved,out IntPtr data);
        [DllImport(Dll)] static extern uint WlanScan(IntPtr handle,ref Guid adapter,IntPtr ssid,IntPtr extra,IntPtr reserved);
        [DllImport(Dll)] static extern uint WlanConnect(IntPtr handle,ref Guid adapter,ref Request request,IntPtr reserved);
        [DllImport(Dll)] static extern uint WlanDisconnect(IntPtr handle,ref Guid adapter,IntPtr reserved);
        [DllImport(Dll,CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern uint WlanSaveTemporaryProfile(IntPtr handle,ref Guid adapter,string name,IntPtr acl,uint flags,bool overwrite,IntPtr reserved);

        static void Check(uint error) {
            if(error==0)return;
            if(error==5)throw new WifiProblem("Windows ограничила доступ к сетям. Для списка в Dock нужен доступ к местоположению.");
            if(error==0x80342002)throw new WifiProblem("Wi-Fi выключен. Включите его в списке сетей Windows.");
            if(error==1062)throw new WifiProblem("Служба Wi-Fi в Windows остановлена.");
            throw new WifiProblem("Windows не смогла выполнить запрос Wi-Fi. Код "+error+".");
        }
        static IntPtr Start() {
            IntPtr handle;uint version;
            Check(WlanOpenHandle(2,Zero,out version,out handle));return handle;
        }
        static List<T> ReadList<T>(IntPtr block) where T:struct {
            try {
                var result=new List<T>();
                int count=Marshal.ReadInt32(block),size=Marshal.SizeOf(typeof(T));
                for(int i=0;i<count;i++)result.Add((T)Marshal.PtrToStructure(IntPtr.Add(block,8+i*size),typeof(T)));
                return result;
            }finally{WlanFreeMemory(block);}
        }
        static IEnumerable<WifiNetwork> Networks(IntPtr handle,Guid adapter) {
            IntPtr data;
            Check(WlanGetAvailableNetworkList(handle,ref adapter,0,Zero,out data));
            return ReadList<Network>(data).Select(n=>n.Item(adapter)).Where(n=>n!=null);
        }
        public List<WifiNetwork> List(bool scan) {
            IntPtr h=Start();
            try {
                IntPtr data;Check(WlanEnumInterfaces(h,Zero,out data));
                var adapters=ReadList<Adapter>(data);
                if(adapters.Count==0)throw new WifiProblem("Адаптер Wi-Fi не найден.");
                // Use the current Windows cache immediately. Only the refresh
                // button requests a new scan. Drivers have up to 4 s to finish.
                if(scan) {
                    uint error=0;bool started=false;
                    foreach(var a in adapters) {
                        Guid id=a.Id;error=WlanScan(h,ref id,Zero,Zero,Zero);
                        if(error==0)started=true;
                    }
                    if(!started)Check(error);
                    Thread.Sleep(4000);
                }
                var found=new List<WifiNetwork>();WifiProblem issue=null;
                foreach(var a in adapters) {
                    try{found.AddRange(Networks(h,a.Id));}catch(WifiProblem e){issue=e;}
                }
                if(found.Count==0&&issue!=null)throw issue;
                return WifiNetwork.Sorted(found);
            }finally{WlanCloseHandle(h,Zero);}
        }

        public string Change(WifiNetwork target,SecureString key,bool remember) {
            IntPtr h=Start();Guid id=target.Adapter;
            try {
                var current=Networks(h,id).FirstOrDefault(n=>target.Same(n)&&n.Profile==target.Profile);
                if(current==null||current.Connected!=target.Connected||!current.Supported)
                    return "Список сетей изменился. Обновите его.";
                if(target.Connected)Check(WlanDisconnect(h,ref id,Zero));
                else Connect(h,id,target,key);
                // WlanConnect acknowledges submission only. Confirm the actual
                // state and never overwrite an existing Windows profile.
                for(int i=0;i<40;i++) {
                    Thread.Sleep(450);
                    bool joined=Networks(h,id).Any(n=>n.Connected&&target.Same(n));
                    if(target.Connected==joined)continue;
                    if(joined&&remember&&!target.Saved&&WlanSaveTemporaryProfile(h,ref id,target.Name,Zero,2,false,Zero)!=0)
                        return "Подключено. Windows не сохранила сеть.";
                    return null;
                }
                return target.Connected?"Не удалось отключиться.":target.NeedsKey?
                    "Не удалось подключиться. Проверьте пароль и сигнал.":"Не удалось подключиться. Проверьте сигнал и повторите попытку.";
            }finally{WlanCloseHandle(h,Zero);}
        }
        static void Connect(IntPtr h,Guid id,WifiNetwork target,SecureString key) {
            var p=new Request{Mode=target.Saved?0:1,Type=1};
            if(target.Saved)p.Profile=Marshal.StringToHGlobalUni(target.Profile);
            else using(var profile=TemporaryProfile(target,key))p.Profile=Marshal.SecureStringToGlobalAllocUnicode(profile);
            try{Check(WlanConnect(h,ref id,ref p,Zero));}
            finally{Marshal.ZeroFreeGlobalAllocUnicode(p.Profile);}
        }
        static void Append(SecureString dst,string value) {
            foreach(char c in value)dst.AppendChar(c);
        }
        internal static SecureString TemporaryProfile(WifiNetwork target,SecureString key) {
            if(!target.Open&&!target.Personal)throw new WifiProblem("Выберите сеть в списке Windows.");
            string auth=target.Open?"open":target.Auth==9?"WPA3SAE":"WPA2PSK";
            var xml=new SecureString();
            try {
                // Hex preserves non-UTF8 SSIDs. The temporary name and markup
                // use only hex digits and fixed strings, never raw SSID text.
                Append(xml,"<WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\"><name>Luma-"+target.Hex+
                    "</name><SSIDConfig><SSID><hex>"+target.Hex+"</hex></SSID></SSIDConfig>"+
                    "<connectionType>ESS</connectionType><connectionMode>manual</connectionMode>"+
                    "<MSM><security><authEncryption><authentication>"+auth+"</authentication><encryption>"+
                    (target.Open?"none":"AES")+"</encryption><useOneX>false</useOneX></authEncryption>");
                if(target.Personal) {
                    if(key==null||key.Length<8||key.Length>63)throw new WifiProblem("Введите от 8 до 63 символов.");
                    Append(xml,"<sharedKey><keyType>passPhrase</keyType><protected>false</protected><keyMaterial>");
                    IntPtr chars=Marshal.SecureStringToGlobalAllocUnicode(key);
                    try {
                        for(int i=0;i<key.Length;i++) {
                            char c=(char)Marshal.ReadInt16(chars,i*2);
                            if(c=='&')Append(xml,"&amp;");
                            else if(c=='<')Append(xml,"&lt;");
                            else if(c=='>')Append(xml,"&gt;");
                            else if(Char.IsControl(c))throw new WifiProblem("Недопустимый символ в пароле.");
                            else xml.AppendChar(c);
                        }
                    }finally{Marshal.ZeroFreeGlobalAllocUnicode(chars);}
                    Append(xml,"</keyMaterial></sharedKey>");
                }
                Append(xml,"</security></MSM></WLANProfile>");xml.MakeReadOnly();return xml;
            }catch{xml.Dispose();throw;}
        }
    }
}
