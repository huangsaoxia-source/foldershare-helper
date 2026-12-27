using System;
using System.IO;
using System.Linq;
using System.Text;
using System.ComponentModel;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using Microsoft.Win32;

public class Ticket {
    public string Host,Share,User;
    public string Path {get{return @"\\"+Host+@"\"+Share;}}
    public static void CheckName(string s){
        if(String.IsNullOrWhiteSpace(s)||s.Length>80||s.Trim()!=s||Regex.IsMatch(s,@"[\\/"":*?<>|\[\]+=,;\x00-\x1f]|[.$]\z"))
            throw new Exception("共享名称需为 1–80 个字符，不能含路径、特殊符号或以点、$ 结尾。");
    }
    public static Ticket FromPath(string path,string user){
        var m=Regex.Match(path.Trim(),@"\A\\\\([\p{L}0-9_-]+(?:\.[\p{L}0-9_-]+)*)\\([^\\]+)\\?\z");
        if(!m.Success||m.Groups[1].Length>253)throw new Exception(@"请输入完整共享路径，例如 \\电脑名\文件夹名。");
        var t=new Ticket{Host=m.Groups[1].Value,Share=m.Groups[2].Value,User=user.Trim()};
        CheckName(t.Share);
        if(t.User.Length>0&&!Engine.ValidName(t.User))throw new Exception("请填分享电脑上的本地账号，不需要电脑名前缀。");
        return t;
    }
    public string Encode(){
        return "ND6-"+Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("|",Host,Share,User)));
    }
    public static Ticket Parse(string s){
        s=s.Trim();
        if(s.StartsWith(@"\\"))return FromPath(s,"");
        try{
            if(s.Length>1024||!(s.StartsWith("ND5-")||s.StartsWith("ND6-")))throw new Exception();
            var a=new UTF8Encoding(false,true).GetString(Convert.FromBase64String(s.Substring(4))).Split('|');
            if(a.Length!=3||a[0].Contains(@"\")||a[1].Contains(@"\"))throw new Exception();
            return FromPath(@"\\"+a[0]+@"\"+a[1],a[2]);
        }catch{throw new Exception("请复制完整的 6.0、5.0 分享码或网络路径。");}
    }
    public static string Free(IEnumerable<string> used){
        return Enumerable.Range(68,23).Reverse().Select(i=>((char)i)+":").FirstOrDefault(x=>!used.Contains(x,StringComparer.OrdinalIgnoreCase));
    }
}
public static partial class Engine {
    const string Root=@"SOFTWARE\FolderShare6";
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct UserInfo {public string name,password;public int age,priv;public string home,comment;public int flags;public string script;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct ShareInfo {public string name;public int type;public string remark;public int permissions,max,current;public string path,password;public int reserved;public IntPtr sd;}
    [DllImport("netapi32.dll",CharSet=CharSet.Unicode)] static extern int NetUserAdd(string server,int level,ref UserInfo info,out int error);
    [DllImport("netapi32.dll",CharSet=CharSet.Unicode)] static extern int NetUserDel(string server,string name);
    [DllImport("netapi32.dll",CharSet=CharSet.Unicode)] static extern int NetShareAdd(string server,int level,ref ShareInfo info,out int error);
    [DllImport("netapi32.dll",CharSet=CharSet.Unicode)] static extern int NetShareDel(string server,string name,int reserved);
    [DllImport("netapi32.dll",CharSet=CharSet.Unicode)] static extern int NetShareGetInfo(string server,string name,int level,out IntPtr ptr);
    [DllImport("netapi32.dll")] static extern int NetApiBufferFree(IntPtr p);
    [DllImport("mpr.dll",CharSet=CharSet.Unicode)] static extern int WNetGetConnection(string local,StringBuilder target,ref int size);
    static void Check(int code){
        if(code==0)return;
        string msg;
        switch(code){
          case 1219:msg="已经用其他身份连接了这台电脑。请保存文件、断开原来的盘后再试。";break;
          case 53:case 67:case 64:case 1231:msg="找不到共享。请确认对方电脑已开机、两台电脑在同一内网，并让对方重新复制分享码。";break;
          case 86:case 1326:throw new Exception("账号或密码错误，未更新密码。请核对后再试。如已保存旧凭据，请检查 Windows 凭据管理器。");
          case 5:msg="没有访问权限。请确认共享仍在使用，让对方重新复制分享码。";break;
          case 85:msg="盘符刚被占用，请再点一次映射。";break;
          case 2114:msg="这台电脑的 Windows 文件共享服务没有启动。请让管理员检查 Server 服务。";break;
          case 2401:msg="请先保存并关闭这个盘里的文件。";break;
          default:msg=new Win32Exception(code).Message;break;
        }
        throw new Exception(msg+"  ("+code+")");
    }
    static SecurityIdentifier Sid(string user){return (SecurityIdentifier)new NTAccount(Environment.MachineName,user).Translate(typeof(SecurityIdentifier));}
    static void Firewall(string user,bool add){
        dynamic policy=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
        string name="FolderShare6-"+user;
        if(!add){policy.Rules.Remove(name);return;}
        if((policy.CurrentProfileTypes & 3)==0)throw new Exception("当前网络是公用网络。仅在可信的家里或办公室网络中，请在 Windows 网络属性里选择「专用」后重试。");
        dynamic r=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule"));
        r.Name=name;r.Protocol=6;r.LocalPorts="445";r.RemoteAddresses="LocalSubnet";r.Profiles=3;r.Direction=1;r.Action=1;r.Enabled=true;
        policy.Rules.Add(r);
    }
    static void AddShare(Ticket t,string path,SecurityIdentifier sid,bool write,string id){
        var sd=new RawSecurityDescriptor("D:(A;;"+(write?"0x1301bf":"0x1200a9")+";;;"+sid.Value+")");
        var bytes=new byte[sd.BinaryLength];sd.GetBinaryForm(bytes,0);
        var pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);
        try{
            var info=new ShareInfo{name=t.Share,remark="FolderShare6-"+id,path=path,max=-1,sd=pin.AddrOfPinnedObject()};
            int err;Check(NetShareAdd(null,502,ref info,out err));
        }finally{pin.Free();}
    }
    public static string[] Shares(){
        using(var root=Registry.LocalMachine.OpenSubKey(Root))return root==null?new string[0]:root.GetSubKeyNames();
    }
    public static string Field(string name,string key){
        using(var k=Registry.LocalMachine.OpenSubKey(Root+@"\"+name))return k==null?"":(string)k.GetValue(key,"");
    }
    static bool Live(string name,string path,string user){
        IntPtr ptr;
        int rc=NetShareGetInfo(null,name,502,out ptr);
        if(rc==2310)return false;
        Check(rc);
        try{
            var s=(ShareInfo)Marshal.PtrToStructure(ptr,typeof(ShareInfo));
            if(s.remark!="FolderShare6-"+Field(name,"Id")||!String.Equals(path,s.path,StringComparison.OrdinalIgnoreCase))throw new Exception("该共享已被其他程序更改，为防误删已停止操作。");
            return true;
        }finally{NetApiBufferFree(ptr);}
    }
    static void CheckFolder(string path){
        if(!Regex.IsMatch(path,@"\A[A-Za-z]:\\"))throw new Exception("请选择本机的文件夹。");
        var dir=new DirectoryInfo(path);
        if(!dir.Exists||dir.Parent==null||new DriveInfo(dir.Root.FullName).DriveType!=DriveType.Fixed)throw new Exception("请选择本机硬盘中的普通文件夹，不能共享整个盘。");
        for(var d=dir;d!=null;d=d.Parent)if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new Exception("不能使用链接或云盘占位目录。");
    }
    public static string Publish(Request r){
        CheckFolder(r.folder);Ticket.CheckName(r.name);
        string path=new DirectoryInfo(r.folder).FullName.TrimEnd('\\');
        CheckExisting(path);
        IntPtr existing;
        int rc=NetShareGetInfo(null,r.name,1,out existing);
        if(existing!=IntPtr.Zero)NetApiBufferFree(existing);
        if(rc==0||Shares().Contains(r.name,StringComparer.OrdinalIgnoreCase))throw new Exception("共享名已存在，请更换名称。未覆盖原共享。");
        if(rc!=2310)Check(rc);
        var id=Guid.NewGuid().ToString("N");
        var t=new Ticket{Host=Environment.MachineName,Share=r.name,User=r.user};
        Ticket.Parse(t.Encode());
        SecurityIdentifier sid=null;
        string before="",after="";
        bool made=false,fw=false,acl=false,saved=false,shared=false;
        var undo=new Stack<Action>();
        try{
            using(var identity=Authenticate(r,ref made,ref sid)){
                bool enough=CanAccess(path,identity,r.write);
                if(!enough&&!r.sync)throw new Exception("账号缺少目录权限。请勾选「自动补齐这个账号的文件夹权限」或检查文件夹的安全设置。");
                if(!enough){
                    Grant(path,sid,r.write,out before,out after);acl=true;
                    if(!CanAccess(path,identity,r.write))throw new Exception("账号仍无所需权限。请检查拒绝规则或上级目录权限。");
                }
                if(r.allow){Firewall(id,true);fw=true;}
                if(r.discovery||r.print)EnableNetwork(r,undo);
                using(var k=Registry.LocalMachine.CreateSubKey(Root+@"\"+t.Share)){
                    saved=true;k.SetValue("Before",before);k.SetValue("After",after);k.SetValue("Id",id);k.SetValue("Path",path);k.SetValue("User",t.User);k.SetValue("SID",sid.Value);
                    k.SetValue("Mode",r.write?"读写":"只读");k.SetValue("Sync",acl?1:0);k.SetValue("Allow",fw?1:0);
                }
                AddShare(t,path,sid,r.write,id);shared=true;
                if(!Live(t.Share,path,t.User))throw new Exception("无法确认共享是否创建。");
            }
            return "已创建「"+r.name+"」，已核验本机目录权限。可复制分享码或路径，请从另一台电脑确认访问。";
        }catch(Exception e){
            var left=new List<string>();
            if(shared&&NetShareDel(null,t.Share,0)!=0)left.Add("共享");
            if(acl)try{UndoGrant(path,sid,before,after);}catch{left.Add("文件权限");}
            if(fw)try{Firewall(id,false);}catch{left.Add("防火墙规则");}
            while(undo.Count>0)try{undo.Pop()();}catch{left.Add("网络设置");}
            if(made)try{RollbackUser(t.User,sid);}catch{left.Add("本次新建的账号");}
            if(saved&&left.Count==0)Registry.LocalMachine.DeleteSubKey(Root+@"\"+t.Share,false);
            if(left.Count>0)throw new Exception(e.Message+" 请检查未清理的"+string.Join("、",left));
            throw;
        }
    }
    public static void Stop(string name){
        string path=Field(name,"Path"),user=Field(name,"User");
        Ticket.CheckName(name);string id=Field(name,"Id");
        if(!ValidName(user)||!Regex.IsMatch(id,"^[a-f0-9]{32}$"))throw new Exception("共享记录不完整。");
        var sid=new SecurityIdentifier(Field(name,"SID"));
        if(Live(name,path,user))Check(NetShareDel(null,name,0));
        var left=new List<string>();
        using(var k=Registry.LocalMachine.OpenSubKey(Root+@"\"+name)){
            if((int)k.GetValue("Allow",0)==1)try{Firewall(id,false);}catch{left.Add("防火墙规则");}
            if((int)k.GetValue("Sync",0)==1)try{
                if(Directory.Exists(path)){
                    for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new Exception();
                    UndoGrant(path,sid,Field(name,"Before"),Field(name,"After"));
                }else throw new Exception("原路径已变化");
            }catch{left.Add("文件夹权限");}
        }
        if(left.Count>0)throw new Exception("共享已停止，但仍需清理"+string.Join("、",left)+"，可再点停止重试。");
        Registry.LocalMachine.DeleteSubKey(Root+@"\"+name,false);
    }
    public static string Remote(string letter){
        int size=1024;var b=new StringBuilder(size);
        int rc=WNetGetConnection(letter,b,ref size);
        return rc==0||rc==1201?b.ToString():"";
    }
    const string Mappings=@"Software\FolderShare6\Mappings";
    public static bool OwnMapping(string letter,string target){
        using(var k=Registry.CurrentUser.OpenSubKey(Mappings))return k!=null&&String.Equals(k.GetValue(letter) as string,target,StringComparison.OrdinalIgnoreCase);
    }
    public static void ForgetMapping(string letter){
        using(var k=Registry.CurrentUser.OpenSubKey(Mappings,true))if(k!=null)k.DeleteValue(letter,false);
    }
    public static string[] Available(){
        var used=DriveInfo.GetDrives().Select(d=>d.Name.Substring(0,2)).ToList();
        using(var net=Registry.CurrentUser.OpenSubKey("Network")){
            if(net!=null)foreach(var k in net.GetSubKeyNames())used.Add(k+":");
        }
        return Enumerable.Range(68,23).Reverse().Select(i=>((char)i)+":").Except(used,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    public static string Map(Ticket t,string password,string selected,bool persist,bool remember,out string notice){
        notice=null;
        string path=@"\\"+t.Host+@"\"+t.Share;
        foreach(var drive in DriveInfo.GetDrives()){
            string letter=drive.Name.Substring(0,2);
            if(String.Equals(Remote(letter),path,StringComparison.OrdinalIgnoreCase)){
                if(!Directory.Exists(letter+@"\"))throw new Exception("这个盘已在列表中但暂时连不上，未修改。请确认分享电脑在线，并检查保存的密码。");
                notice="这个文件夹已映射，原设置保持不变。";return letter;
            }
        }
        var available=Available();
        string free=selected??available.FirstOrDefault();
        if(free==null||!available.Contains(free))throw new Exception("盘符不可用，请在设置中选择自动分配。");
        Probe(t.Host);
        bool saved=HasLogin(t);
        if(!saved&&t.User.Length==0)throw new Exception("请填写共享账号。");
        if(!saved&&String.IsNullOrEmpty(password))throw new Exception("请输入访问密码。");
        Check(DiskNative.Map(free,path,saved?null:Qualified(t),saved?null:password,persist?1:0));
        if(!Accessible(free)){
            int result=DiskNative.WNetCancelConnection2(free,persist?1:0,false);
            throw new Exception("无法列出目录，请检查共享权限和文件夹安全权限。"+(result==0?"本次映射已撤销。":"请检查本次新增盘符 "+free));
        }
        try{using(var k=Registry.CurrentUser.CreateSubKey(Mappings))k.SetValue(free,path);}catch{notice="已映射，管理记录未保存。可通过此电脑断开。";}
        if(!saved&&remember)try{Remember(t,password);}catch{notice="已映射，Windows 未能保存凭据，下次登录可能需要重新输入密码。";}
        return free;
    }
}
