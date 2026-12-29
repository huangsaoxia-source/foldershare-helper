using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Diagnostics;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;

using System.Security.Cryptography;
using Microsoft.Win32;

public class Request {
    public string op="",folder="",name="",user="",password="";
    public string profile="",next=""; public bool trust; public int category;
    public bool create,write,sync,allow,discovery,print;
    public void Send(BinaryWriter w){
        w.Write(op);w.Write(folder);w.Write(name);w.Write(user);w.Write(password);
        foreach(var b in new[]{create,write,sync,allow,discovery,print})w.Write(b);
        w.Write(profile);w.Write(next);w.Write(trust);w.Write(category);w.Flush();
    }
    public static Request Read(BinaryReader b){
        return new Request{op=b.ReadString(),folder=b.ReadString(),name=b.ReadString(),user=b.ReadString(),password=b.ReadString(),
            create=b.ReadBoolean(),write=b.ReadBoolean(),sync=b.ReadBoolean(),allow=b.ReadBoolean(),discovery=b.ReadBoolean(),print=b.ReadBoolean(),profile=b.ReadString(),next=b.ReadString(),trust=b.ReadBoolean(),category=b.ReadInt32()};
    }
}
static class Bridge {
    [DllImport("kernel32.dll")]static extern bool GetNamedPipeClientProcessId(SafePipeHandle p,out int id);
    [DllImport("kernel32.dll")]static extern bool GetNamedPipeServerProcessId(SafePipeHandle p,out int id);
    public static bool Admin(){return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);}
    // Drive letters belong to an authentication session, not to an administrator role.
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [StructLayout(LayoutKind.Sequential)]
    struct Statistics{
        public long tokenId,authenticationId,expires;
        public uint type,level,charged,available,groups,privileges;
        public long modified;
    }
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token,int kind,out Statistics stats,int length,out int actual);
    static long LogonId(IntPtr process){
        IntPtr token;
        if(!OpenProcessToken(process,8,out token))return 0; // TOKEN_QUERY only
        try{
            int actual,size=Marshal.SizeOf(typeof(Statistics));Statistics stats;
            return GetTokenInformation(token,10,out stats,size,out actual)&&actual>=size?stats.authenticationId:0;
        }finally{CloseHandle(token);}
    }
    public static string DesktopProblem(long app,long desktop){
        if(app==0||desktop==0)return "暂时无法确认桌面账号。请先打开「此电脑」，稍后重试。若仍失败，请点「网络诊断」。";
        if(app!=desktop)return "程序与「此电脑」的登录环境不同。请关闭程序，右键 EXE → 属性 → 兼容性，取消「以管理员身份运行此程序」，再从文件夹启动。";
        return "";
    }
    public static string DesktopIssue(){
        if(!Admin())return "";
        try{
            uint pid;var shell=GetShellWindow();
            if(shell!=IntPtr.Zero&&GetWindowThreadProcessId(shell,out pid)!=0){
                var process=OpenProcess(0x1000,false,pid);
                if(process!=IntPtr.Zero)try{return DesktopProblem(LogonId(GetCurrentProcess()),LogonId(process));}
                finally{CloseHandle(process);}
            }
        }catch{}
        return DesktopProblem(0,0);
    }
    public static void RequireDesktop(){
        string error=DesktopIssue();if(error.Length>0)throw new Exception(error);
    }
    public static bool WaitForDesktop(){
        for(int n=0;n<15;n++){
            if(DesktopIssue().Length==0)return true;
            System.Threading.Thread.Sleep(2000);
        }
        return false;
    }
    static string Run(Request r){
        switch(r.op){
            case "publish":return Engine.Publish(r);
            case "stop":Engine.Stop(r.name);return "已停止此共享。账号、文件和其他共享保留。";
            case "details":return Engine.Details(r.name);
            case "private":case "discover":return Profile.Apply(r);
            case "existingCode":Engine.VerifyExistingCode(r);return "已核验";
            case "verifyCode":Engine.ConfirmCode(r.name,r.user,r.password);return "已核验";
            case "edit":return Engine.Edit(r);
            case "files":return Engine.OpenUsers(r.name);
            case "inspect":return Engine.Diagnose(r);
            default:throw new Exception("未知操作");
        }
    }
    public static void Worker(string key,int pid){
        if(!Admin()||!System.Text.RegularExpressions.Regex.IsMatch(key,"^ND6[a-f0-9]{32}$"))return;
        using(var c=new NamedPipeClientStream(".",key,PipeDirection.InOut,PipeOptions.None,TokenImpersonationLevel.Identification)){
            c.Connect(12000);int real;
            if(!GetNamedPipeServerProcessId(c.SafePipeHandle,out real)||pid!=real)return;
            using(var parent=Process.GetProcessById(real))if(!String.Equals(parent.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return;
            var reader=new BinaryReader(c,Encoding.UTF8,true);var w=new BinaryWriter(c,Encoding.UTF8,true);
            try{
                var req=Request.Read(reader);
                string result=Run(req);
                w.Write(true);w.Write(result);
            }catch(Exception e){w.Write(false);w.Write(e.Message);}
            w.Flush();
        }
    }
    public static string Ask(Request r){
        if(Admin())return Run(r);
        string name="ND6"+Guid.NewGuid().ToString("N");
        var sec=new PipeSecurity();
        sec.SetAccessRuleProtection(true,false);
        sec.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,System.Security.AccessControl.AccessControlType.Allow));
        sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),PipeAccessRights.ReadWrite|PipeAccessRights.CreateNewInstance,System.Security.AccessControl.AccessControlType.Allow));
        using(var pipe=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,8192,8192,sec)){
            var pending=pipe.BeginWaitForConnection(null,null);
            Process helper;
            try{helper=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"/task "+name+" "+Process.GetCurrentProcess().Id){UseShellExecute=true,Verb="runas"});}
            catch(Win32Exception e){if(e.NativeErrorCode==1223)throw new Exception("已取消 Windows 授权，未执行操作。");throw;}
            using(helper){
                if(!pending.AsyncWaitHandle.WaitOne(20000))throw new Exception("授权进程没有响应，未执行操作。");
                pipe.EndWaitForConnection(pending);
                int real;
                if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out real)||real!=helper.Id)throw new Exception("授权进程不匹配。");
                r.Send(new BinaryWriter(pipe,Encoding.UTF8,true));
                var read=new BinaryReader(pipe,Encoding.UTF8,true);
                bool ok=read.ReadBoolean();string result=read.ReadString();
                if(!ok)throw new Exception(result);
                return result;
            }
        }
    }
    const string Store=@"Software\FolderShare6";
    public static void Save(string user,string password,bool save){
        using(var k=Registry.CurrentUser.CreateSubKey(Store)){
            if(!save){k.DeleteValue("Profile",false);return;}
            byte[] b=Encoding.Unicode.GetBytes(user+"\0"+password);
            try{k.SetValue("Profile",ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser));}
            finally{Array.Clear(b,0,b.Length);}
        }
    }
    public static string[] Load(){
        using(var k=Registry.CurrentUser.OpenSubKey(Store)){
            if(k==null||k.GetValue("Profile")==null)return null;
            var b=ProtectedData.Unprotect((byte[])k.GetValue("Profile"),null,DataProtectionScope.CurrentUser);
            try{return Encoding.Unicode.GetString(b).Split('\0');}finally{Array.Clear(b,0,b.Length);}
        }
    }
}
