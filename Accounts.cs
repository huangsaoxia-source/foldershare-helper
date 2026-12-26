using System;

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;

using System.Text.RegularExpressions;


public static partial class Engine{
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool LogonUser(string name,string domain,string password,int type,int provider,out IntPtr token);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr token);
    [DllImport("netapi32.dll",CharSet=CharSet.Unicode)]static extern int NetUserGetInfo(string server,string name,int level,out IntPtr p);
    [DllImport("netapi32.dll",CharSet=CharSet.Unicode)]static extern int NetShareEnum(string server,int level,out IntPtr p,int size,out int count,out int total,ref int resume);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Entry{public string name;public uint type;public string remark;public int perms,max,current;public string path,password;}
    public static bool Overlap(string a,string b){
        a=a.TrimEnd('\\')+"\\"; b=b.TrimEnd('\\')+"\\";
        return a.StartsWith(b,StringComparison.OrdinalIgnoreCase)||b.StartsWith(a,StringComparison.OrdinalIgnoreCase);
    }
    static void CheckExisting(string path){
        int count,total,resume=0,rc;
        do{
            IntPtr ptr;
            rc=NetShareEnum(null,2,out ptr,-1,out count,out total,ref resume);
            try{
                if(rc!=234)Check(rc);
                for(int i=0;i<count;i++){
                    var s=(Entry)Marshal.PtrToStructure(IntPtr.Add(ptr,i*Marshal.SizeOf(typeof(Entry))),typeof(Entry));
                    if((s.type&0xffff)!=0||String.IsNullOrEmpty(s.path))continue;
                    if((s.type&0x80000000)!=0&&Regex.IsMatch(s.name,@"^(?:[a-zA-Z]|ADMIN)\$$",RegexOptions.IgnoreCase))continue;
                    if(Overlap(path,s.path))throw new Exception("这里已有共享或与已有共享重叠："+s.name+"。原设置已保留，请选另一个文件夹。");
                }
            }finally{if(ptr!=IntPtr.Zero)NetApiBufferFree(ptr);}
        }while(rc==234);
    }
    public static bool ValidName(string n){return !String.IsNullOrWhiteSpace(n)&&n.Length<=20&&n.Trim()==n&&Regex.IsMatch(n,@"\A[\p{L}\p{N}_@ -](?:[\p{L}\p{N}_.@ -]*[\p{L}\p{N}_@-])?\z");}
    static void RollbackUser(string u,SecurityIdentifier sid){
        if(sid==null||!Sid(u).Equals(sid))throw new Exception("账号身份变化");
        Check(NetUserDel(null,u));Login.DenyDesktop(sid,false);
    }
    public static void AccountDecision(int rc,bool create){
        if(rc!=2221)Check(rc);
        if(create&&rc==0)throw new Exception("账号已经存在。请取消新建，使用原密码。不会修改账号。");
        if(!create&&rc==2221)throw new Exception("没有找到该账号。需要新建吗？请勾选「新建账号」并确认密码。");
    }
    static WindowsIdentity Authenticate(Request r,ref bool made,ref SecurityIdentifier sid){
        string user=r.user;
        if(!ValidName(user)||String.IsNullOrEmpty(r.password))throw new Exception("请填写本机访问账号和密码。");
        IntPtr p;int rc=NetUserGetInfo(null,user,0,out p);
        if(p!=IntPtr.Zero)NetApiBufferFree(p);
        AccountDecision(rc,r.create);
        if(r.create){
            var u=new UserInfo{name=user,password=r.password,priv=1,flags=0x201,comment="网络盘助手 6.0"};
            int error;Check(NetUserAdd(null,1,ref u,out error));made=true;
            sid=Sid(user);Login.DenyDesktop(sid,true);
        }
        IntPtr token;
        if(!LogonUser(user,Environment.MachineName,r.password,3,0,out token)){
            int code=Marshal.GetLastWin32Error();
            if(code==1326||code==86)throw new Exception("账号或密码不正确。请核对原密码，未修改账号或密码。");
            if(code==1331)throw new Exception("账号已被禁用，未自动启用。");
            if(code==1330||code==1907)throw new Exception("密码已过期或必须更改。请联系管理员，工具不会改密。");
            throw new Exception("验证失败，未修改密码。"+new Win32Exception(code).Message+" ("+code+")");
        }
        try{
            sid=Sid(user);
            var id=new WindowsIdentity(token);
            if(!id.User.Equals(sid)){id.Dispose();throw new Exception("本机账号身份不匹配。");}
            return id;
        }finally{CloseHandle(token);}
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr attr,uint mode,uint flags,IntPtr template);
    static bool CanAccess(string path,WindowsIdentity identity,bool write){
        using(identity.Impersonate())
        using(var h=CreateFile(path,write?0x1301bfu:0x1200a9u,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero))return !h.IsInvalid;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Credential{
        public uint flags,type;public string target,comment;public System.Runtime.InteropServices.ComTypes.FILETIME last;
        public uint size;public IntPtr blob;public uint persist,count;public IntPtr attributes;public string alias,user;
    }
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CredRead(string target,uint type,uint flags,out IntPtr ptr);
    [DllImport("advapi32.dll")]static extern void CredFree(IntPtr ptr);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CredWrite(ref Credential c,uint flags);
    static string Qualified(Ticket t){
        System.Net.IPAddress ip;
        return System.Net.IPAddress.TryParse(t.Host,out ip)?t.User:t.Host.Split('.')[0]+@"\"+t.User;
    }
    public static bool HasLogin(Ticket t){
        string target=t.Host;
        IntPtr ptr;
        if(CredRead(target,2,0,out ptr)){
            try{
                var stored=(Credential)Marshal.PtrToStructure(ptr,typeof(Credential));
                if(t.User.Length==0)return true;
                if(!String.Equals(stored.user,t.User,StringComparison.OrdinalIgnoreCase)&&!String.Equals(stored.user,Qualified(t),StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Windows 已为这台电脑保存其他账号。为保护原有网络盘，本次未连接，也未更改原凭据。");
                return true;
            }finally{CredFree(ptr);}
        }
        int error=Marshal.GetLastWin32Error();
        if(error!=1168)throw new Win32Exception(error);
        return false;
    }
    static void Remember(Ticket t,string password){
        if(HasLogin(t))return;
        var c=new Credential{type=2,target=t.Host,user=Qualified(t),persist=2,size=(uint)(password.Length*2),blob=Marshal.StringToCoTaskMemUni(password)};
        try{if(!CredWrite(ref c,0))throw new Win32Exception(Marshal.GetLastWin32Error());}
        finally{Marshal.ZeroFreeCoTaskMemUnicode(c.blob);}
    }
}
