using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Text;

namespace Luma {
    // Keep the raw identity separate from display text. Two nearby networks
    // can have identical labels and different security or different adapters.
    internal sealed class WifiNetwork {
        internal Guid Adapter;
        internal string Name,Hex,Profile;
        internal int Quality,Auth,Cipher;
        internal bool Connected,Secure,Available;
        internal bool Saved {get{return !String.IsNullOrEmpty(Profile);}}
        internal bool Personal {get{return Secure&&(Auth==7||Auth==9)&&Cipher==4;}}
        internal bool Open {get{return !Secure&&Auth==1&&Cipher==0;}}
        internal bool Supported {get{return Connected||Available&&(Saved||Personal||Open);}}
        internal bool NeedsKey {get{return !Saved&&!Connected&&Personal;}}
        internal string Kind {get{
            if(Open)return "Открытая сеть";
            if(Auth==9)return "WPA3";
            if(Auth==7)return "WPA2";
            if(Auth==6||Auth==8||Auth==11)return "Корпоративная";
            return Secure?"Защищённая сеть":"Другая сеть";
        }}
        internal bool Same(WifiNetwork other) {
            return Adapter==other.Adapter&&Hex==other.Hex&&Auth==other.Auth&&Cipher==other.Cipher&&Secure==other.Secure;
        }
        internal static string Display(byte[] data,int length) {
            string raw=Encoding.UTF8.GetString(data,0,length);
            var clean=new StringBuilder();
            foreach(char c in raw) {
                var category=Char.GetUnicodeCategory(c);
                clean.Append(Char.IsControl(c)||category==System.Globalization.UnicodeCategory.Format||
                    c=='\u2028'||c=='\u2029'?'\uFFFD':c);
            }
            return clean.ToString();
        }
        internal static List<WifiNetwork> Sorted(IEnumerable<WifiNetwork> networks) {
            return networks.OrderByDescending(n=>n.Connected).ThenByDescending(n=>n.Saved)
                .ThenByDescending(n=>n.Quality).ThenBy(n=>n.Name)
                .GroupBy(n=>new{n.Hex,n.Secure,n.Auth,n.Cipher}).Select(g=>g.First()).ToList();
        }
    }

    internal interface IWifi {
        List<WifiNetwork> List(bool scan);
        // Return a nonempty message if the request was not completed in full.
        string Change(WifiNetwork target,SecureString key,bool remember);
    }

    internal sealed class WifiProblem:Exception {
        internal WifiProblem(string message):base(message){}
    }
}
