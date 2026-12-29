using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using Microsoft.Win32;

public class Item{
    public string key,path,source,mode,state,account;
    public bool own,registered;
    public string[] Cells(bool share){return share?new[]{key,path,mode,source,state}:new[]{key,path,state,mode,source};}
}
public static partial class Engine{
    public static string[] Addresses(){
        var ips=new List<string>{Environment.MachineName};
        foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
            if(nic.OperationalStatus!=OperationalStatus.Up||nic.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
            foreach(var a in nic.GetIPProperties().UnicastAddresses)if(a.Address.AddressFamily==AddressFamily.InterNetwork)ips.Add(a.Address.ToString());
        }
        return ips.Distinct().ToArray();
    }
    [DllImport("mpr.dll",CharSet=CharSet.Unicode)]
    static extern int WNetGetUser(string local,System.Text.StringBuilder user,ref int size);
    public static string SessionUser(string local){
        int size=512;var s=new System.Text.StringBuilder(size);
        return WNetGetUser(local,s,ref size)==0?s.ToString():"";
    }
    public static void Probe(string host){
        using(var c=new TcpClient()){
            try{if(!c.ConnectAsync(host,445).Wait(4200))throw new Exception();}
            catch{throw new Exception("无法连到分享电脑的文件共享服务。请确认主机在线、名称正确、防火墙允许访问。");}
        }
    }
    public static bool Accessible(string drive){
        try{using(var it=Directory.EnumerateFileSystemEntries(drive+"\\").GetEnumerator())it.MoveNext();return true;}catch{return false;}
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Basic{public string name;public uint type;public string remark;}
    public static List<Item> Local(){
        var list=new List<Item>();int count,total,pos=0,rc;
        do{
            IntPtr ptr;
            rc=NetShareEnum(null,1,out ptr,-1,out count,out total,ref pos);
            try{
                if(rc!=234)Check(rc);
                for(int i=0;i<count;i++){
                    var s=(Basic)Marshal.PtrToStructure(IntPtr.Add(ptr,i*Marshal.SizeOf(typeof(Basic))),typeof(Basic));
                    if((s.type&0xffff)!=0||(s.type&0x80000000)!=0||s.name.EndsWith("$"))continue;
                    string id=Field(s.name,"Id"),path=Field(s.name,"Path");
                    bool own=id.Length==32&&s.remark=="FolderShare6-"+id;
                    if(!own){
                        path="权限详情中查看";
                        try{
                            using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanServer\Shares")){
                                var values=k==null?null:k.GetValue(s.name) as string[];
                                var entry=values==null?null:values.FirstOrDefault(v=>v.StartsWith("Path=",StringComparison.OrdinalIgnoreCase));
                                if(entry!=null)path=entry.Substring(5);
                            }
                        }catch(UnauthorizedAccessException){}
                        catch(System.Security.SecurityException){}
                    }
                    IntPtr ext;
                    if(NetShareGetInfo(null,s.name,2,out ext)==0){
                        try{var x=(Entry)Marshal.PtrToStructure(ext,typeof(Entry));if(own&&!String.Equals(path,x.path,StringComparison.OrdinalIgnoreCase))own=false;path=x.path;}
                        finally{NetApiBufferFree(ext);}
                    }
                    list.Add(new Item{key=s.name,path=path,mode=own?Field(s.name,"Mode"):"查看详情",own=own,account=own?Field(s.name,"User"):"",source=own?"本工具":"原有 · 保护",state="已发布"});
                }
            }finally{if(ptr!=IntPtr.Zero)NetApiBufferFree(ptr);}
        }while(rc==234);
        foreach(string name in Shares())if(!list.Any(i=>String.Equals(i.key,name,StringComparison.OrdinalIgnoreCase)))
            list.Add(new Item{key=name,path=Field(name,"Path"),mode="待清理",source="本工具",own=true,state="未发布"});
        return list;
    }
    public static List<Item> Drives(){
        var list=new List<Item>();
        using(var net=Registry.CurrentUser.OpenSubKey("Network")){
            var keys=net==null?new string[0]:net.GetSubKeyNames();
            var letters=DriveInfo.GetDrives().Select(d=>d.Name.Substring(0,2)).Union(keys.Select(k=>k+":"),StringComparer.OrdinalIgnoreCase);
            foreach(var d in letters){
                string target=Remote(d);
                string reg="";
                if(net!=null)using(var k=net.OpenSubKey(d.Substring(0,1)))if(k!=null)reg=k.GetValue("RemotePath","") as string;
                if(String.IsNullOrEmpty(target))target=reg;
                if(String.IsNullOrEmpty(target))continue;
                bool own=OwnMapping(d,target)&&(String.IsNullOrEmpty(reg)||reg.Equals(target,StringComparison.OrdinalIgnoreCase));
                int size=1024;var sb=new System.Text.StringBuilder(size);
                bool ok=WNetGetConnection(d,sb,ref size)==0;
                list.Add(new Item{key=d,path=target,source=own?"本工具":"原有 · 保护",state=ok?"已连接":"未连接",mode=String.IsNullOrEmpty(reg)?"否":"是",own=own});
            }
        }
        return list;
    }
    const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run", RunName="FolderShare.LoginRetry";
    static string RetryCommand(){return "\""+System.Windows.Forms.Application.ExecutablePath+"\" /retry-owned";}
    public static bool RetryEnabled(){
        using(var k=Registry.CurrentUser.OpenSubKey(RunPath))return k!=null&&String.Equals(k.GetValue(RunName) as string,RetryCommand(),StringComparison.OrdinalIgnoreCase);
    }
    public static void SetRetry(bool on){
        string cmd=RetryCommand();
        if(on&&(cmd.Length>259||new DriveInfo(Path.GetPathRoot(System.Windows.Forms.Application.ExecutablePath)).DriveType!=DriveType.Fixed))
            throw new Exception("请将软件放入本机固定磁盘的短路径目录再开启。");
        using(var k=Registry.CurrentUser.CreateSubKey(RunPath)){
            if(k.GetValue(RunName)!=null&&!RetryEnabled())throw new Exception("其他位置已有重试设置。请先在原目录关闭。");
            if(on)k.SetValue(RunName,cmd);else k.DeleteValue(RunName,false);
        }
        if(RetryEnabled()!=on)throw new Exception("登录重试设置未生效，请检查系统策略。");
    }
    public static bool RetryCandidate(Item r){
        return r!=null&&r.own&&r.mode=="是"&&r.key!=null&&System.Text.RegularExpressions.Regex.IsMatch(r.key,@"^[A-Z]:$")&&
            r.path!=null&&r.path.StartsWith(@"\\");
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern void SHChangeNotify(int evt,uint flags,string path,IntPtr other);
    public static bool CredentialsFailed(int code){return code==5||code==86||code==1326||code==1219||code==1909||code==1330||code==1331||code==1327;}
    public static void LoginRetry(){
        bool first;
        using(var guard=new System.Threading.Mutex(true,@"Local\FolderShare-Retry-"+Channel.Current,out first)){
            if(!first)return;
            using(var changed=new System.Threading.AutoResetEvent(false)){
                NetworkAddressChangedEventHandler signal=(a,b)=>{try{changed.Set();}catch(ObjectDisposedException){}};
                NetworkChange.NetworkAddressChanged+=signal;
                try{
                    while(RetryEnabled()){
                        RetryRound();
                        for(int i=0;i<60;i++){
                            if(!RetryEnabled()||System.Reflection.AssemblyName.GetAssemblyName(System.Windows.Forms.Application.ExecutablePath).Version.ToString(3)!=Channel.Current)return;
                            if(changed.WaitOne(5000))break;
                        }
                    }
                }finally{NetworkChange.NetworkAddressChanged-=signal;}
            }
        }
    }
    static readonly HashSet<string> denied=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static void RetryRound(){
        var completed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(int delay in new[]{5,10,20,30,45,60}){
            System.Threading.Thread.Sleep(delay*1000);
            if(!RetryEnabled())return;
            if(!NetworkInterface.GetIsNetworkAvailable())continue;
            try{var prof=Profile.All();if(prof.Count==0||prof.Any(p=>p.category==0))continue;}catch{continue;}
            try{
                var pending=Drives().Where(x=>RetryCandidate(x)&&!completed.Contains(x.key)&&!denied.Contains(x.path)).ToArray();
                if(pending.Length==0)return;
                foreach(var row in pending)try{
                    var t=Ticket.FromPath(row.path,"");
                    Probe(t.Host);
                    if(!RetryEnabled())return;
                    if(!Drives().Any(x=>RetryCandidate(x)&&x.key==row.key&&x.path==row.path))continue;
                    // Ask Windows to restore its remembered mapping. Never replace a drive or supply credentials.
                    try{
                        using(var it=Directory.EnumerateFileSystemEntries(row.key+"\\").GetEnumerator())it.MoveNext();
                        completed.Add(row.key);
                        SHChangeNotify(0x2000,5,row.key+"\\",IntPtr.Zero);
                    }catch(Exception ex){
                        int code=ex.HResult&65535;
                        if(ex is UnauthorizedAccessException||CredentialsFailed(code)){denied.Add(row.path);completed.Add(row.key);continue;}
                        if((code==3||code==53||code==67||code==1201||code==2250)&&RetryEnabled()&&
                            Drives().Any(x=>RetryCandidate(x)&&x.key==row.key&&x.path==row.path)){
                            int result=DiskNative.Map(row.key,row.path,null,null,0);
                            if(CredentialsFailed(result)){denied.Add(row.path);completed.Add(row.key);}
                            if(result==0&&Accessible(row.key)){
                                completed.Add(row.key);
                                SHChangeNotify(0x2000,5,row.key+"\\",IntPtr.Zero);
                            }
                        }
                    }
                }catch{}
                if(pending.All(x=>completed.Contains(x.key)))return;
            }catch{}
        }
    }
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool ChangeServiceConfig(IntPtr handle,uint type,uint start,uint error,string path,string group,IntPtr tag,string dependencies,string account,string password,string display);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr OpenSCManager(string machine,string database,uint rights);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr OpenService(IntPtr manager,string name,uint rights);
    [DllImport("advapi32.dll")]static extern bool CloseServiceHandle(IntPtr handle);
    static void ChangeStart(ServiceController service,uint start){
        var manager=OpenSCManager(null,null,1);
        if(manager==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        try{
            var handle=OpenService(manager,service.ServiceName,2);
            if(handle==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            try{
                if(!ChangeServiceConfig(handle,uint.MaxValue,start,uint.MaxValue,null,null,IntPtr.Zero,null,null,null,null))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }finally{CloseServiceHandle(handle);}
        }finally{CloseServiceHandle(manager);}
    }
    public static string RepairDiscovery(){
        var undo=new Stack<Action>();
        try{
            EnableNetwork(new Request{discovery=true},undo);
            dynamic policy=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
            bool found=false;
            foreach(dynamic rule in policy.Rules)if((string)rule.Grouping=="@FirewallAPI.dll,-32752"&&(int)rule.Profiles==2&&(int)rule.Action==1&&(bool)rule.Enabled&&(int)rule.Direction==1)found=true;
            if(!found||Service("fdPHost")!="运行中"||Service("FDResPub")!="运行中")
                throw new Exception("发现规则或服务未生效，请检查组织策略。");
            return "发现服务和专用网络规则已核验。请在另一台电脑的「网络」按 F5。";
        }catch(Exception e){
            bool left=false;while(undo.Count!=0)try{undo.Pop()();}catch{left=true;}
            throw new Exception(e.Message+(left?" 部分设置未能恢复，请检查系统设置。":""));
        }
    }
    public static void Disconnect(Item row){
        if(!Drives().Any(x=>x.key==row.key&&x.path==row.path&&x.own))throw new Exception("映射已经变化，未操作。请刷新。");
        Check(DiskNative.WNetCancelConnection2(row.key,1,false));ForgetMapping(row.key);
    }
    public static void Reconnect(Item row){
        if(!Drives().Any(x=>x.key==row.key&&x.path==row.path))throw new Exception("映射已经变化，请刷新。");
        if(Accessible(row.key))return;
        if(!row.own)throw new Exception("已有映射受保护，请从「此电脑」尝试打开。");
        var t=Ticket.FromPath(row.path,"");
        Probe(t.Host);
        Check(DiskNative.Map(row.key,row.path,null,null,0));
        if(!Accessible(row.key))throw new Exception("未能列出文件。请检查保存的凭据和目录权限。");
    }
    static string Describe(SecurityIdentifier sid){
        try{return sid.Translate(typeof(NTAccount)).Value;}catch{return sid.Value;}
    }
    static string Summary(RawSecurityDescriptor sd){
        if(sd.DiscretionaryAcl==null)return "未限制";
        var rules=new List<string>();
        foreach(GenericAce a in sd.DiscretionaryAcl){
            var z=a as CommonAce;if(z==null)continue;
            var m=z.AccessMask;
            string right=(m&0x10000000)!=0||(m&0x40000)!=0?"完全控制":(m&0x40000002)!=0?"读写":(m&unchecked((int)0x80000001))!=0?"读取":"特殊权限";
            rules.Add(Describe(z.SecurityIdentifier)+"  "+(z.AceQualifier==AceQualifier.AccessDenied?"拒绝":"允许")+" "+right+"  (0x"+m.ToString("X")+")");
        }
        return String.Join("\r\n",rules);
    }
    public static string Details(string name){
        Ticket.CheckName(name);
        IntPtr p;Check(NetShareGetInfo(null,name,502,out p));
        try{
            var s=(ShareInfo)Marshal.PtrToStructure(p,typeof(ShareInfo));
            string info=name+"  ·  "+s.path+"\r\n当前连接数  "+s.current+"\r\n\r\n共享权限\r\n";
            if(s.sd!=IntPtr.Zero){
                var b=new byte[GetSecurityDescriptorLength(s.sd)];Marshal.Copy(s.sd,b,0,b.Length);
                info+=Summary(new RawSecurityDescriptor(b,0));
            }else info+="未提供权限描述";
            info+="\r\n\r\n文件夹权限（含继承）\r\n";
            try{info+=Summary(new RawSecurityDescriptor(Directory.GetAccessControl(s.path).GetSecurityDescriptorBinaryForm(),0));}
            catch{info+="未能读取目录权限。";}
            return info+"\r\n\r\n两层权限都要允许。用户组、拒绝规则和子目录权限也会影响实际访问。";
        }finally{NetApiBufferFree(p);}
    }
    [DllImport("advapi32.dll")] static extern int GetSecurityDescriptorLength(IntPtr data);
    static string Service(string name){
        try{using(var s=new ServiceController(name))return s.Status==ServiceControllerStatus.Running?"运行中":"未运行";}catch{return "无法读取";}
    }
    static void EnableNetwork(Request r,Stack<Action> undo){
        dynamic p=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
        if((p.CurrentProfileTypes&2)==0)throw new Exception("只有在可信专用网络中才能开启发现或文件共享规则。");
        foreach(string g in new[]{"@FirewallAPI.dll,-32752","@FirewallAPI.dll,-28502"}){
            bool discovery=g.EndsWith("32752");
            if(discovery?!r.discovery:!r.print)continue;
            int found=0;
            foreach(dynamic rule in p.Rules){
                if(!String.Equals((string)rule.Grouping,g,StringComparison.OrdinalIgnoreCase)||(int)rule.Profiles!=2||(int)rule.Action!=1)continue;
                found++;
                if(!(bool)rule.Enabled){
                    dynamic copy=rule;copy.Enabled=true;undo.Push(()=>{copy.Enabled=false;});
                }
            }
            if(found==0)throw new Exception("未找到仅限专用网络的对应规则。请在 Windows 高级共享设置中手动启用，再取消勾选后重试。");
        }
        if(r.discovery)foreach(string service in new[]{"fdPHost","FDResPub"}){
            using(var s=new ServiceController(service)){
                if(s.StartType!=ServiceStartMode.Automatic){
                    uint old=(uint)s.StartType;
                    if(old==4)throw new Exception(service+" 已被禁用，请管理员确认策略。");
                    ChangeStart(s,2);
                    string savedName=service;
                    undo.Push(()=>{using(var oldService=new ServiceController(savedName))ChangeStart(oldService,old);});
                }
                if(s.Status==ServiceControllerStatus.Stopped){
                    s.Start();string key=service;
                    undo.Push(()=>{using(var x=new ServiceController(key))x.Stop();});
                                    }
                s.WaitForStatus(ServiceControllerStatus.Running,TimeSpan.FromSeconds(12));
            }
        }
    }
    public static string Diagnose(Request r){
        var lines=new List<string>{"本机  "+Environment.MachineName,"网络  "+(NetworkInterface.GetIsNetworkAvailable()?"网卡已连接":"没有活动网卡"),
            "共享服务  "+Service("LanmanServer")+"    客户端  "+Service("LanmanWorkstation"),
            "网络发现  "+Service("fdPHost")+"    计算机发布  "+Service("FDResPub")};
        try{
            dynamic policy=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
            int prof=policy.CurrentProfileTypes,count=0;
            lines.Add((prof&2)!=0?"有专用网络，若列表不可见，请在两台电脑点「修复网络发现」。":"未发现专用网络。仅在可信局域网确认网络类型。");
            foreach(dynamic rule in policy.Rules){
                if(!(bool)rule.Enabled||(int)rule.Direction!=1||(int)rule.Protocol!=6||((int)rule.Profiles&prof)==0)continue;
                if(((string)rule.LocalPorts??"").Split(',').Contains("445")&&(int)rule.Action==1)count++;
            }
            int discoveryRules=0;
            foreach(dynamic rule in policy.Rules)if((string)rule.Grouping=="@FirewallAPI.dll,-32752"&&(int)rule.Direction==1&&(int)rule.Action==1&&(bool)rule.Enabled&&((int)rule.Profiles&prof)!=0)discoveryRules++;
            lines.Add("网络发现  已启用 "+discoveryRules+" 条当前网络的发现入站规则。");
            lines.Add("防火墙  当前网络配置中有 "+count+" 条明确允许 TCP 445 的入站规则。仍需从对方电脑验证。");
        }catch{lines.Add("防火墙  未能读取规则，请查看 Windows 安全中心。");}
        if(r.op=="client"){
            string issue=Bridge.DesktopIssue();
            lines.Add("桌面映射检查  "+(issue.Length==0?(Bridge.Admin()?"管理员与资源管理器处于同一登录环境":"普通权限，可映射"):issue));
        }
        if(r.op=="client")lines.Add("本工具登录重试  "+(RetryEnabled()?"已开启":"未开启"));
        if(r.op=="inspect"){
            if(r.password.Length>0&&!r.create){
                try{
                    bool made=false;SecurityIdentifier sid=null;
                    using(var identity=Authenticate(r,ref made,ref sid)){
                        lines.Add("本地账号  密码验证通过");
                        if(r.folder.Length>0){CheckFolder(r.folder);lines.Add("目录权限  "+(CanAccess(r.folder,identity,r.write)?"满足所选权限":"当前权限不足"));}
                    }
                }catch(Exception ex){lines.Add(ex.Message);}
            }else lines.Add("未验证密码。检测不会创建新账号。");
            if(r.name.Length>0)try{lines.Add(Details(r.name));}catch{lines.Add("此名称暂未发布或无法读取共享权限。");}
        }else{
            lines.Add("空闲盘符  "+String.Join(" ",Available()));
            if(r.folder.Length>0)try{
                var t=Ticket.FromPath(r.folder,r.user);Probe(t.Host);lines.Add("对方文件共享端口可达");
                lines.Add(HasLogin(t)?"Windows 已有对应凭据":"未保存此目标的凭据");
                var all=Drives();
                foreach(var item in all.Where(x=>x.path.StartsWith(@"\\"+t.Host+@"\",StringComparison.OrdinalIgnoreCase))){
                    string active=SessionUser(item.key);
                    if(active.Length>0)lines.Add(item.key+" 当前连接账号  "+active+(t.User.Length>0&&!String.Equals(t.User,active.Split('\\').Last(),StringComparison.OrdinalIgnoreCase)?"（与填写账号不同，可能冲突）":""));
                }
                var match=all.FirstOrDefault(x=>x.path.Equals(t.Path,StringComparison.OrdinalIgnoreCase));
                if(match!=null)lines.Add(Accessible(match.key)?"已映射目录可读取":"映射存在但目录打不开，请核对授权。");
                else lines.Add("本次未尝试登录。点击映射时会检查实际读取和账号冲突。");
            }catch(Exception ex){lines.Add(ex.Message);}
        }
        lines.Add("网络列表可见性须在另一台电脑上确认。");
        return String.Join("\r\n",lines);
    }
}
