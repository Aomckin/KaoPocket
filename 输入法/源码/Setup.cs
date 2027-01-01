using System;
using System.IO;
using System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;
using System.ComponentModel;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Linq;
using Microsoft.Win32;

[assembly:AssemblyTitle("颜文字口袋 · KaoPocket")]
[assembly:AssemblyProduct("颜文字口袋")]
[assembly:AssemblyVersion("1.3.2.0")]
internal static class Setup {
    const string Name="颜文字口袋输入法";
    // A running application can retain the old in-process service even after
    // a file replacement. Switch this user's profile to a distinct class and DLL.
    const string LegacyCls="{2E5AB356-5AA7-47F1-A484-26E4D1BC3D6E}";
    const string LegacyInput="0x0804:"+LegacyCls+"{71A4F85A-F19E-4FC2-AB8E-EFB0BFA75211}";
    const string LegacySeparate="0x040f:"+LegacyCls+"{2C7801D1-2EFC-4C43-A26D-A40802707FE2}";
    const string PreviousCls="{E7C52C38-7855-4DE7-913D-DE3848AF7D06}";
    const string PreviousInput="0x0804:"+PreviousCls+"{C09D7139-8C3F-4052-9445-469DADE7D102}";
    const string PreviousSeparate="0x040f:"+PreviousCls+"{3162D0A0-F853-4BCE-A3B3-FE13DC5678DA}";
    const string V12Cls="{D79FFEBD-9829-4F17-987D-948106A07161}";
    const string V12Input="0x0804:"+V12Cls+"{DA238B16-13ED-44BC-95EC-27E727486A40}";
    const string V12Separate="0x040f:"+V12Cls+"{CB5EF84F-578A-4710-9E22-50CB97C84760}";
    const string V13Cls="{400FF529-5A0B-4455-8973-3700197123D1}";
    const string V13Input="0x0804:"+V13Cls+"{735F1BBB-EEE5-45DD-A6F6-DA4C8F772171}";
    const string V13Separate="0x040f:"+V13Cls+"{AAE9DCA0-1FAD-4FA3-8142-5B0021834C09}";
    const string V131Cls="{31044246-3655-4DAF-A1ED-744C549E11A6}";
    const string V131Input="0x0804:"+V131Cls+"{2A4B8300-D661-415D-95AF-80DCFEB3D23B}";
    const string V131Separate="0x040f:"+V131Cls+"{D09D0C21-5EBF-4054-AF0A-A1F66F946413}";
    const string Cls="{3DF4D940-0A1F-438B-B623-F56906144E8B}";
    const string InputId="0x0804:"+Cls+"{1B3C7989-1A9C-4883-97DB-B575C14CA8AF}";
    const string SeparateGuid="{5D1DC477-6341-4001-9C45-C9DC3BAD474A}";
    const string SeparateId="0x040f:"+Cls+SeparateGuid;
    const string ProfileKey=@"SOFTWARE\Microsoft\CTF\TIP\"+Cls+@"\LanguageProfile\";
    const string SeparateKey=ProfileKey+@"0x0000040f\"+SeparateGuid;
    static bool SeparateRegistered(){
        using(var key=Registry.LocalMachine.OpenSubKey(SeparateKey))return key!=null;
    }
    // vtable order from msctf.h. Only registration and removal are needed here.
    [ComImport, Guid("71C6E74C-0F28-11D8-A82A-00065B84435C"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IProfileManager {
        void ActivateProfile();
        void DeactivateProfile();
        void GetProfile();
        void EnumProfiles();
        void ReleaseInputProcessor();
        void RegisterProfile(ref Guid cls, ushort lang, ref Guid profile,
            [MarshalAs(UnmanagedType.LPWStr)] string title,uint titleLen,
            [MarshalAs(UnmanagedType.LPWStr)] string icon,uint iconLen,uint iconIndex,
            IntPtr substitute,uint layout,[MarshalAs(UnmanagedType.Bool)] bool byDefault,uint flags);
        void UnregisterProfile(ref Guid cls,ushort lang,ref Guid profile,uint flags);
    }
    static void RegisterSeparate(bool enable){
        if(SeparateRegistered()==enable)return;
        var manager=(IProfileManager)Activator.CreateInstance(Type.GetTypeFromCLSID(
            new Guid("33C53A50-F456-4884-B049-85FD643ECFED"),true));
        try{
            Guid cls=new Guid(Cls),profile=new Guid(SeparateGuid);
            const string title="颜文字口袋";
            string path=FileOf(64);
            if(enable)manager.RegisterProfile(ref cls,0x040f,ref profile,title,(uint)title.Length,
                path,(uint)path.Length,0,IntPtr.Zero,0,false,0);
            else manager.UnregisterProfile(ref cls,0x040f,ref profile,0);
        }finally{Marshal.ReleaseComObject(manager);}
        if(SeparateRegistered()!=enable)throw new Exception("独立语种注册状态不符合预期。");
    }
    static bool Listed(string inputId) {
        using(var root=Registry.CurrentUser.OpenSubKey(@"Control Panel\International\User Profile")){
            if(root==null)return false;
            foreach(string name in root.GetSubKeyNames()){
                using(var lang=root.OpenSubKey(name))
                    if(lang!=null && lang.GetValue(inputId.Substring(2))!=null)return true;
            }
        }
        return false;
    }
    // After sign-in the language list can omit a TSF-only language like 040f.
    // Check the enabled profile as well when discovering existing installations.
    static bool Enabled(string tip){
        if(Listed(tip))return true;
        string key=@"Software\Microsoft\CTF\TIP\"+tip.Substring(7,38)+
            @"\LanguageProfile\0x0000"+tip.Substring(2,4)+@"\"+tip.Substring(45);
        using(var p=Registry.CurrentUser.OpenSubKey(key))return p!=null&&Object.Equals(p.GetValue("Enable"),1);
    }
    static void UseProfile(bool separate){
        string chosen=separate?SeparateId:InputId,old=separate?InputId:SeparateId;
        bool already=Enabled(chosen);
        var previous=new[]{old,V131Input,V131Separate,V13Input,V13Separate,V12Input,V12Separate,PreviousInput,PreviousSeparate,LegacyInput,LegacySeparate}.Where(Enabled).ToArray();
        try{
            if(!InstallLayoutOrTip(chosen,0)||!Listed(chosen))
                throw new Exception("未能启用新版输入法。");
            foreach(var tip in previous)
                if(!InstallLayoutOrTip(tip,1)||Listed(tip))
                    throw new Exception("未能停用旧输入项。");
            if(!Listed(chosen))throw new Exception("输入方案切换失败。");
        }catch{
            foreach(var tip in previous)if(!Listed(tip))InstallLayoutOrTip(tip,0);
            if(!already && Listed(chosen) && previous.All(Listed))InstallLayoutOrTip(chosen,1);
            throw;
        }
    }
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"KaoPocketIME");
    static readonly string Windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    [DllImport("input.dll", CharSet=CharSet.Unicode,ExactSpelling=true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern bool InstallLayoutOrTip(string id, uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool MoveFileEx(string name,string dest,uint flags);
    static string FileOf(int bits) {return Path.Combine(Root,bits==0?"KaoPocket132.exe":"KaoTip132-"+bits+".dll");}
#if TEST
    internal static readonly string RunKey=@"Software\KaoPocket\TestRun-"+Guid.NewGuid().ToString("N");
#else
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
#endif
    const string Preferences=@"Software\KaoPocket";
    const string StartupName="KaoPocket";
    static string TrayCommand {get{return "\""+FileOf(0)+"\" --tray";}}
    internal static bool StartsAtLogin(){
        using(var key=Registry.CurrentUser.OpenSubKey(RunKey))
            return key!=null&&Object.Equals(key.GetValue(StartupName),TrayCommand);
    }
    internal static void UpdateStartup(bool enable){
        using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
            if(enable)key.SetValue(StartupName,TrayCommand,RegistryValueKind.String);
            else if(Object.Equals(key.GetValue(StartupName),TrayCommand))key.DeleteValue(StartupName,false);
        }
    }
    internal static void SetStartup(bool enable){
        if(enable&&!Installed())throw new InvalidOperationException("请先安装输入法。");
        UpdateStartup(enable);
        using(var prefs=Registry.CurrentUser.CreateSubKey(Preferences))
            prefs.SetValue("StartAtLogin",enable?1:0,RegistryValueKind.DWord);
    }
    static byte[] Bytes(int bits) {
        if(bits==0)return File.ReadAllBytes(Application.ExecutablePath);
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("tip"+bits))
        using(var zip=new System.IO.Compression.GZipStream(stream,System.IO.Compression.CompressionMode.Decompress))
        using(var buf=new MemoryStream()){zip.CopyTo(buf);return buf.ToArray();}
    }
    static bool Registered(int bits) {
        using(var root=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,bits==64?RegistryView.Registry64:RegistryView.Registry32))
        using(var k=root.OpenSubKey(@"SOFTWARE\Classes\CLSID\"+Cls+@"\InprocServer32")){
            if(k==null)return false;
            if(!String.Equals((string)k.GetValue(""),FileOf(bits),StringComparison.OrdinalIgnoreCase))
                throw new Exception("标识符冲突，未修改其他组件。");
            return true;
        }
    }
    internal static bool Installed() {return File.Exists(FileOf(0))&&Registered(64)&&Registered(32)&&File.Exists(FileOf(32))&&File.Exists(FileOf(64));}
    static bool Current(int bits){return File.Exists(FileOf(bits))&&File.ReadAllBytes(FileOf(bits)).SequenceEqual(Bytes(bits));}
    static void Register(int bits,bool remove) {
        string path=FileOf(bits);
        if(!File.ReadAllBytes(path).SequenceEqual(Bytes(bits)))throw new Exception("文件校验失败，已停止。");
        var exe=Path.Combine(Windows,bits==64?"System32":"SysWOW64","regsvr32.exe");
        var args=(remove?"/u ":"")+"/s \""+path+"\"";
        using(var proc=Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Root})){
            proc.WaitForExit();
            if(proc.ExitCode!=0)throw new Exception(bits+" 位文本服务操作失败，代码 "+proc.ExitCode);
        }
    }
    static void RemoveFile(int bits) {
        string file=FileOf(bits);
        if(!File.Exists(file))return;
        if(!File.ReadAllBytes(file).SequenceEqual(Bytes(bits)))throw new Exception("保留了不同版本的文件。");
        try{File.Delete(file);}
        catch(IOException){if(!MoveFileEx(file,null,4))throw;}
        catch(UnauthorizedAccessException){if(!MoveFileEx(file,null,4))throw;}
    }
    static void CheckFolder(){
        if(!Directory.Exists(Root))return;
        if((File.GetAttributes(Root)&FileAttributes.ReparsePoint)!=0)throw new Exception("安装目录不能是链接。");
        foreach(int b in new[]{64,32,0}){
            if(File.Exists(FileOf(b))&&((File.GetAttributes(FileOf(b))&FileAttributes.ReparsePoint)!=0 ||
               !Current(b)))throw new Exception("检测到其他文件，未覆盖。");
            if(b!=0)Registered(b);
        }
    }
    static void Machine(bool remove,bool separate) {
        if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            throw new Exception("需要管理员权限注册 Windows 输入法。");
        CheckFolder();
        if(remove){
            RegisterSeparate(false);
            foreach(int b in new[]{64,32})if(Registered(b))Register(b,true);
            foreach(int b in new[]{64,32,0})RemoveFile(b);
            if(Directory.Exists(Root)&&Directory.GetFileSystemEntries(Root).Length==0)Directory.Delete(Root);
            return;
        }
        if(Installed()&&Current(64)&&Current(32)){
            if(separate)RegisterSeparate(true);
            return;
        }
        Directory.CreateDirectory(Root);
        bool had32=Registered(32),had64=Registered(64),hadPanel=File.Exists(FileOf(0));
        try {
            foreach(int b in new[]{0,32,64}){
                if(!File.Exists(FileOf(b)))using(var f=new FileStream(FileOf(b),FileMode.CreateNew,FileAccess.Write)){
                    var buf=Bytes(b);f.Write(buf,0,buf.Length);
                }
                if(b!=0)Register(b,false);
            }
            if(!Installed())throw new Exception("未能验证注册结果。");
            if(separate)RegisterSeparate(true);
        } catch {
            if(!hadPanel&&File.Exists(FileOf(0)))RemoveFile(0);
            foreach(int b in new[]{64,32})if(!(b==64?had64:had32)&&File.Exists(FileOf(b))){
                if(Registered(b))Register(b,true);
                RemoveFile(b);
            }
            throw;
        }
    }
    static int Elevate(bool remove,bool quiet,bool separate) {
        var start=new ProcessStartInfo(Application.ExecutablePath,"--machine "+(remove?"--remove":"--install")+(quiet?" --quiet":"")+(separate?" --separate":"")){
            Verb="runas",UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory};
        using(var p=Process.Start(start)){p.WaitForExit();return p.ExitCode;}
    }
    internal static int Run(string[] args) {
        bool quiet=args.Contains("--quiet"),remove=args.Contains("--remove");
        try {
            if(!Environment.Is64BitOperatingSystem)throw new Exception("此安装包适用于 64 位 Windows。");
            bool separate=args.Contains("--separate")||(!args.Contains("--chinese")&&(Enabled(SeparateId)||Enabled(V131Separate)||Enabled(V13Separate)||Enabled(V12Separate)||Enabled(PreviousSeparate)||Enabled(LegacySeparate)));
            if(args.Contains("--machine")){Machine(remove,separate);return 0;}
            if(args.Contains("--check"))return Installed()?0:10;
            if(!args.Contains("--install")&&!remove) {
                var answer=MessageBox.Show("是　安装或切换颜文字口袋的语种\n否　卸载颜文字口袋输入法\n取消　退出\n\n安装会在 Program Files 下注册文本服务，仅为当前用户启用，不改变默认输入法。首次安装默认登录时启动托盘，可在菜单中关闭。",Name,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
                if(answer==DialogResult.Cancel)return 0;
                remove=answer==DialogResult.No;
                if(!remove){
                    var mode=MessageBox.Show("是否使用独立的冰岛语分组？\n\n是　单独分组，可用左 Alt + Shift 轮换语种\n否　与中文输入法放在一起\n取消　不做更改\n\n如果平时也用冰岛语键盘，选择独立模式后会与它共用一个分组。拼音输入方式不变。",Name,
                        MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,
                        separate?MessageBoxDefaultButton.Button1:MessageBoxDefaultButton.Button2);
                    if(mode==DialogResult.Cancel)return 0;
                    separate=mode==DialogResult.Yes;
                }
                if(remove&&MessageBox.Show("确认移除颜文字口袋输入法？桌面工具和收藏不会被删除。",Name,MessageBoxButtons.OKCancel)!=DialogResult.OK)return 0;
            }
            if(remove){
                var active=new[]{SeparateId,InputId}.Where(Enabled).ToArray();
                bool done=false;
                try{
                    foreach(string tip in active)
                        if(!InstallLayoutOrTip(tip,1))throw new Exception("无法移除输入法。");
                    int code=Elevate(true,quiet,separate);
                    if(code!=0)return code;
                    done=true;
                    UpdateStartup(false);
                }finally{if(!done && Installed())foreach(string tip in active)InstallLayoutOrTip(tip,0);}
            }else{
                if(!Installed()||!Current(0)||!Current(32)||!Current(64)||(separate&&!SeparateRegistered())){
                    int code=Elevate(false,quiet,separate);if(code!=0)return code;
                }
                if(!Installed()||!Current(0)||!Current(32)||!Current(64))
                    throw new Exception("输入法文件或注册信息与安装包不一致，请重新安装。");
                new SharedLists(Program.DataFolder);
                UseProfile(separate);
                using(var prefs=Registry.CurrentUser.OpenSubKey(Preferences))
                    UpdateStartup(prefs==null||!Object.Equals(prefs.GetValue("StartAtLogin"),0));
            }
            if(!quiet){
                string how=separate?"用左 Alt + Shift 切换到冰岛语分组的「颜文字口袋」。":
                    "用 Win + 空格选择「颜文字口袋」。";
                MessageBox.Show(remove?"已卸载。正在使用的组件可能需要重启后清理。":
                    how+"按 F2 收藏候选，点击候选栏的「生成器」打开面板。\n\n已打开的应用可能还在使用旧版。如果候选栏仍显示旧版本号，请保存工作，完全退出该应用后再打开。",Name);
            }
            return 0;
        }catch(Win32Exception e){
            if(!quiet)MessageBox.Show(e.Message,Name);return e.NativeErrorCode;
        }catch(Exception e){
            if(!quiet)MessageBox.Show(e.Message,Name);return 20;
        }
    }
}
