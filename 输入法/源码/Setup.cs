using System;
using System.IO;
using System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;
using System.ComponentModel;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.Win32;

[assembly:AssemblyTitle("颜文字口袋输入法安装与卸载")]
[assembly:AssemblyProduct("颜文字口袋输入法")]
[assembly:AssemblyVersion("1.0.0.0")]
internal static class Setup {
    const string Name="颜文字口袋输入法";
    const string Cls="{2E5AB356-5AA7-47F1-A484-26E4D1BC3D6E}";
    const string InputId="0x0804:"+Cls+"{71A4F85A-F19E-4FC2-AB8E-EFB0BFA75211}";
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"KaoPocketIME");
    static readonly string Windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    [DllImport("input.dll", CharSet=CharSet.Unicode,ExactSpelling=true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern bool InstallLayoutOrTip(string id, uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool MoveFileEx(string name,string dest,uint flags);
    static string FileOf(int bits) {return Path.Combine(Root,"KaoTip"+bits+".dll");}
    static byte[] Bytes(int bits) {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("tip"+bits))
        using(var buf=new MemoryStream()){stream.CopyTo(buf);return buf.ToArray();}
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
    static bool Installed() {return Registered(64)&&Registered(32)&&File.Exists(FileOf(32))&&File.Exists(FileOf(64));}
    static bool Current(int bits){return File.Exists(FileOf(bits))&&File.ReadAllBytes(FileOf(bits)).SequenceEqual(Bytes(bits));}
    // Only the known pre-release builds can be upgraded automatically.
    static bool Preview(int bits){
        string digest=bits==32?"D5AE6025C0D2D409AF02ACAAF6AFA5A4335C02D64A5235F5F852FC77F122956F":
          "94916CD1A9FD050AAB10FE87F3D61B4F96CF3AB2648B1E7990416ABC0CFF0B92";
        using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(FileOf(bits)))).Replace("-","")==digest;
    }
    static void Upgrade(int bits) {
        string path=FileOf(bits);
        if(!File.Exists(path)||Current(bits))return;
        if(!Registered(bits)||!Preview(bits))throw new Exception("现有组件不属于可升级版本。");
        string next=path+"."+Guid.NewGuid().ToString("N");
        using(var f=new FileStream(next,FileMode.CreateNew,FileAccess.Write)){
            var buf=Bytes(bits);f.Write(buf,0,buf.Length);
        }
        File.Replace(next,path,null);
    }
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
        foreach(int b in new[]{64,32}){
            if(File.Exists(FileOf(b))&&((File.GetAttributes(FileOf(b))&FileAttributes.ReparsePoint)!=0 ||
               (!Current(b)&&!Preview(b))))throw new Exception("检测到其他文件，未覆盖。");
            Registered(b);
        }
    }
    static void Machine(bool remove) {
        if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            throw new Exception("需要管理员权限注册 Windows 输入法。");
        CheckFolder();
        foreach(int b in new[]{32,64})Upgrade(b);
        if(remove){
            foreach(int b in new[]{64,32})if(Registered(b))Register(b,true);
            foreach(int b in new[]{64,32})RemoveFile(b);
            if(Directory.Exists(Root)&&Directory.GetFileSystemEntries(Root).Length==0)Directory.Delete(Root);
            return;
        }
        Directory.CreateDirectory(Root);
        bool had32=Registered(32),had64=Registered(64);
        try {
            foreach(int b in new[]{32,64}){
                if(!File.Exists(FileOf(b)))using(var f=new FileStream(FileOf(b),FileMode.CreateNew,FileAccess.Write)){
                    var buf=Bytes(b);f.Write(buf,0,buf.Length);
                }
                Register(b,false);
            }
            if(!Installed())throw new Exception("未能验证注册结果。");
        } catch {
            foreach(int b in new[]{64,32})if(!(b==64?had64:had32)&&File.Exists(FileOf(b))){
                if(Registered(b))Register(b,true);
                RemoveFile(b);
            }
            throw;
        }
    }
    static int Elevate(bool remove,bool quiet) {
        var start=new ProcessStartInfo(Application.ExecutablePath,"--machine "+(remove?"--remove":"--install")+(quiet?" --quiet":"")){
            Verb="runas",UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory};
        using(var p=Process.Start(start)){p.WaitForExit();return p.ExitCode;}
    }
    [STAThread]
    static int Main(string[] args) {
        bool quiet=args.Contains("--quiet"),remove=args.Contains("--remove");
        try {
            if(!Environment.Is64BitOperatingSystem)throw new Exception("此安装包适用于 64 位 Windows。");
            if(args.Contains("--machine")){Machine(remove);return 0;}
            if(args.Contains("--check"))return Installed()?0:10;
            if(!args.Contains("--install")&&!remove) {
                var answer=MessageBox.Show("是　安装或启用颜文字口袋输入法\n否　卸载颜文字口袋输入法\n取消　退出\n\n安装会在 Program Files 下注册文本服务，仅为当前用户启用，不改变默认输入法。",Name,MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
                if(answer==DialogResult.Cancel)return 0;
                remove=answer==DialogResult.No;
                if(remove&&MessageBox.Show("确认移除颜文字口袋输入法？桌面工具和收藏不会被删除。",Name,MessageBoxButtons.OKCancel)!=DialogResult.OK)return 0;
            }
            if(remove){
                if(!InstallLayoutOrTip(InputId,1)&&Installed())throw new Exception("未能从当前用户的输入法列表中移除。");
                int code=Elevate(true,quiet);
                if(code!=0){if(Installed())InstallLayoutOrTip(InputId,0);return code;}
            }else{
                if(!Installed()||!Current(32)||!Current(64)){
                    int code=Elevate(false,quiet);if(code!=0)return code;
                }
                if(!Installed())throw new Exception("文本服务尚未注册。");
                if(!InstallLayoutOrTip(InputId,0))throw new Exception("系统已注册，请在语言设置中手动添加颜文字口袋。");
            }
            if(!quiet)MessageBox.Show(remove?"已卸载。正在使用的组件可能需要重启后清理。":
                "按 Win + 空格选择「颜文字口袋」。输入 weiqu，再按空格即可上屏。",Name);
            return 0;
        }catch(Win32Exception e){
            if(!quiet)MessageBox.Show(e.Message,Name);return e.NativeErrorCode;
        }catch(Exception e){
            if(!quiet)MessageBox.Show(e.Message,Name);return 20;
        }
    }
}
