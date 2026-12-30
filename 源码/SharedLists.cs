using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text;
using System.Security;
using Microsoft.Win32;

// REG_MULTI_SZ stores the actual faces, including custom ones. One value is one
// atomic snapshot. Writers re-read under the same short lock as the native TIP.
internal sealed class SharedLists {
    const string Root=@"Software\KaoPocket\Library";
    const string Gate=@"Local\KaoPocket.Lists.13";
    readonly string key;
    internal SharedLists(string folder, string testKey=null) {
        key=testKey??Root;
        WithLock(delegate(RegistryKey k){
            foreach(string name in new[]{"stars","recent"}){
                if(k.GetValue(name)!=null)continue;
                string path=Path.Combine(folder,name+".txt");
                var original=File.Exists(path)?File.ReadAllLines(path,Encoding.UTF8):new string[0];
                var items=original.Select(Library.Unescape).Where(Valid).Distinct(StringComparer.Ordinal);
                k.SetValue(name,(name=="recent"?items.Take(48):items).ToArray(),RegistryValueKind.MultiString);
            }
        });
    }
    static bool Valid(string s){return s.Length>0&&s.Length<=256&&s.IndexOf('\0')<0;}
    bool WithLock(Action<RegistryKey> action){
        try{
            using(var gate=new Mutex(false,Gate)){
                try{if(!gate.WaitOne(150))return false;}catch(AbandonedMutexException){}
                try{
                    using(var k=Registry.CurrentUser.CreateSubKey(key)){
                        if(k==null)return false;
                        action(k);
                        return true;
                    }
                }finally{gate.ReleaseMutex();}
            }
        }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        catch(SecurityException){return false;}
    }
    internal string[] Read(string name){
        try{
            using(var k=Registry.CurrentUser.OpenSubKey(key)){
                return k==null?null:k.GetValue(name) as string[];
            }
        }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
        catch(SecurityException){return null;}
    }
    internal bool Change(string name,string text){
        if(!Valid(text))return false;
        return WithLock(delegate(RegistryKey k){
            var before=k.GetValue(name) as string[];
            if(before==null)throw new IOException();
            var items=before.Where(x=>x!=text&&Valid(x)).ToList();
            if(name=="recent"||items.Count==before.Length)items.Insert(0,text);
            if(name=="recent"&&items.Count>48)items.RemoveRange(48,items.Count-48);
            k.SetValue(name,items.ToArray(),RegistryValueKind.MultiString);
        });
    }
}
