using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Principal;
using System.Threading.Tasks;
using Microsoft.Win32;
using System.Collections.Generic;

public partial class Ticket{
    public string Secret="",Alternate="";
    public static bool Lan(string ip){
        IPAddress a;if(!IPAddress.TryParse(ip,out a)||a.AddressFamily!=AddressFamily.InterNetwork||a.ToString()!=ip)return false;
        var b=a.GetAddressBytes();return b[0]==10||b[0]==192&&b[1]==168||b[0]==172&&b[1]>=16&&b[1]<=31;
    }
    public string Bundle(string password,string alternate){
        if(String.IsNullOrEmpty(password)&&String.IsNullOrEmpty(alternate))return Encode();
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream,Encoding.UTF8)){
            w.Write(Host);w.Write(Share);w.Write(User);w.Write(password??"");w.Write(alternate??"");w.Flush();
            return "FS1-"+Convert.ToBase64String(stream.ToArray());
        }
    }
    static Ticket Decode(string s){
        using(var stream=new MemoryStream(Convert.FromBase64String(s.Substring(4))))using(var b=new BinaryReader(stream,new UTF8Encoding(false,true))){
            var host=b.ReadString();var folder=b.ReadString();var u=b.ReadString();
            var t=FromPath(@"\\"+host+"\\"+folder,u);
            t.Secret=b.ReadString();t.Alternate=b.ReadString();
            if(stream.Position!=stream.Length||t.Host!=host||t.Share!=folder||t.Secret.Length>256||t.Secret.Contains("\0")||(t.Secret!=""&&u=="")||(t.Alternate!=""&&!Lan(t.Alternate)))throw new FormatException();
            return t;
        }
    }
    public static string LocalAlternate(){
        var ips=Engine.Addresses().Where(Lan).ToArray();return ips.Length==1?ips[0]:"";
    }
    public bool CanOfferAlternate(){
        if(!Lan(Alternate)||!String.Equals(Host.Split('.')[0],Host,StringComparison.OrdinalIgnoreCase))return false;
        try{
            var nets=Profile.All();if(nets.Count==0||nets.Any(p=>p.category==0))return false;
            try{Engine.Probe(Host);return false;}catch{}
            var remote=Dns.GetHostEntry(IPAddress.Parse(Alternate));
            if(!remote.HostName.Split('.')[0].Equals(Host,StringComparison.OrdinalIgnoreCase)||!remote.AddressList.Any(ip=>ip.ToString()==Alternate))return false;
            Engine.Probe(Alternate);return true;
        }catch{return false;}
    }
}
public static partial class Engine{
    [StructLayout(LayoutKind.Sequential)]
    struct RightsMap{public uint read,write,execute,all;}
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool DuplicateToken(IntPtr token,int level,out IntPtr copy);
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool AccessCheck(byte[] descriptor,IntPtr token,uint access,ref RightsMap map,IntPtr privileges,ref uint length,out uint granted,out bool allowed);
    static bool ListShare(IntPtr sd,WindowsIdentity identity){
        if(sd==IntPtr.Zero)throw new Exception("无法读取共享权限，请在 Windows 检查权限。");
        var bytes=new byte[GetSecurityDescriptorLength(sd)];Marshal.Copy(sd,bytes,0,bytes.Length);
        var descriptor=new RawSecurityDescriptor(bytes,0);
        // AccessCheck needs an owner and group. Missing values are filled in memory only.
        var system=new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null);
        if(descriptor.Owner==null)descriptor.Owner=system;
        if(descriptor.Group==null)descriptor.Group=system;
        var buffer=new byte[descriptor.BinaryLength];descriptor.GetBinaryForm(buffer,0);
        IntPtr copy;if(!DuplicateToken(identity.Token,2,out copy))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        try{
            var map=new RightsMap{read=0x120089,write=0x120116,execute=0x1200a0,all=0x1f01ff};
            uint length=4096,granted;bool allowed;
            var privileges=Marshal.AllocHGlobal((int)length);
            try{
                if(!AccessCheck(buffer,copy,1,ref map,privileges,ref length,out granted,out allowed))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                return allowed&&(granted&1)==1;
            }finally{Marshal.FreeHGlobal(privileges);}
        }finally{CloseHandle(copy);}
    }
    public static void VerifyExistingCode(Request request){
        Ticket.CheckName(request.name);
        if(request.create||request.password.Length==0||request.password.Length>256||request.password.Contains("\0")||!ValidName(request.user))throw new Exception("请填写本机已有的非管理员账号和原密码。");
        IntPtr info;Check(NetShareGetInfo(null,request.name,502,out info));
        try{
            var share=(ShareInfo)Marshal.PtrToStructure(info,typeof(ShareInfo));
            if(share.type!=0||String.IsNullOrWhiteSpace(share.path)||!share.path.Equals(request.folder,StringComparison.OrdinalIgnoreCase))
                throw new Exception("无法核对共享目录或路径已更改。请刷新后重试。");
            bool created=false;SecurityIdentifier sid=null;
            using(var id=Authenticate(new Request{user=request.user,password=request.password,create=false},ref created,ref sid)){
                var admins=new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null);
                if(sid.Value.EndsWith("-500")||id.Groups==null||id.Groups.Contains(admins))throw new Exception("请使用非管理员的专用访问账号，不能分享管理员密码。");
                if(!ListShare(share.sd,id))throw new Exception("该账号没有列出此共享的权限。请核对账号，未更改授权。");
                using(id.Impersonate())
                using(var h=CreateFile(share.path,1,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero))
                    if(h.IsInvalid)throw new Exception("该账号无法打开这个目录，请检查文件夹安全权限。未更改授权。");
            }
        }finally{NetApiBufferFree(info);}
    }
    public static void ConfirmCode(string name,string user,string password){
        if(Field(name,"User")!=user||!Live(name,Field(name,"Path"),user))throw new Exception("共享记录已变化。");
        var r=new Request{user=user,password=password};SecurityIdentifier sid=null;bool made=false;
        using(var id=Authenticate(r,ref made,ref sid)){
            var admin=new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null);
            if(sid.Value!=Field(name,"SID")||sid.Value.EndsWith("-500")||id.Groups==null||id.Groups.Contains(admin))throw new Exception("仅允许专用非管理员共享账号生成含密码的分享码。");
        }
    }
    public static string ReadState(string drive){
        try{using(var it=Directory.EnumerateFileSystemEntries(drive+"\\").GetEnumerator())it.MoveNext();return "可读取";}
        catch(Exception ex){int code=ex.HResult&65535;return CredentialsFailed(code)?"账号或权限":"暂不可达";}
    }
    public static string SummarySafe(){
        var text=new List<string>{"网络盘助手 "+Channel.Current,"Windows "+Environment.OSVersion.Version,"网络可用："+NetworkInterface.GetIsNetworkAvailable()};
        try{text.Add("网络类型："+String.Join("、",Profile.All().Select(x=>x.category==0?"公用":x.category==1?"专用":"域")));}catch{text.Add("网络类型读取失败");}
        foreach(string n in new[]{"LanmanServer","LanmanWorkstation","fdPHost","FDResPub"})text.Add(n+"  "+Service(n));
        try{text.Add("登录重试："+RetryEnabled());var list=Drives();text.Add("本工具映射："+list.Count(x=>x.own)+"，其他映射："+list.Count(x=>!x.own));}catch{text.Add("无法读取盘符");}
        return String.Join("\r\n",text);
    }
}
partial class Window {
    string alternate="",lastFailure="无";
    static string FailureTag(Exception e){
        string t=e.Message;
        foreach(string key in new[]{"账号或密码","权限","共享名","无法连到","目录","盘符","登录环境","网络","凭据","防火墙","管理员","共享服务"})
            if(t.Contains(key))return key;
        return "操作失败，代码 "+(e.HResult&65535);
    }
    void ApplyCode(Ticket t){
        changing=true;path.Text=t.Path;changing=false;user.Text=t.User;password.Text=t.Secret;alternate=t.Alternate;
        Note(t.Secret.Length==0?"已识别地址。保存过匹配凭据可直接映射，否则请填写密码。":"已填入分享码中的密码。请确认来源可信，再点映射。");
    }
    bool ExistingCode(Item item,Ticket t,out string pw,bool register=false){
        pw="";
        using(var d=new Form{Text=register?"接管已有共享":"原有共享 · 验证并复制",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(504,register?458:416),Font=Font,BackColor=Color.White,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var heading=new Label{Text="分享「"+item.key+"」",Font=new Font(Font.FontFamily,13,FontStyle.Bold),ForeColor=Ink,AutoEllipsis=true,UseMnemonic=false};
            heading.SetBounds(22,18,458,34);
            var location=new TextBox{Text=item.path,ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=Muted};
            location.SetBounds(24,55,456,26);
            var a=new Label{Text="本机已有的共享账号",ForeColor=Ink};a.SetBounds(22,95,460,25);
            var u=new TextBox{MaxLength=20};u.SetBounds(24,122,456,28);
            var b=new Label{Text="访问密码",ForeColor=Ink};b.SetBounds(22,165,460,25);
            var key=new TextBox{MaxLength=256,UseSystemPasswordChar=true};key.SetBounds(24,192,456,28);
            var warning=new Label{Text="持码人能还原密码，也可能访问这个账号有权访问的其他目录。请只使用专用非管理员账号。",Padding=new Padding(10,7,10,4),BackColor=Color.FromArgb(255,245,224),ForeColor=Color.FromArgb(132,69,20)};
            warning.SetBounds(24,239,456,68);
            var consent=new CheckBox{Text="已核对共享范围，只发给可信的人"};consent.SetBounds(24,314,456,27);
            var save=new CheckBox{Text="在此 Windows 用户下加密记住密码",Visible=register};
            save.SetBounds(24,348,456,27);
            if(register){
                heading.Text="接管「"+item.key+"」";
                warning.Text="只登记此共享的访问账号，不改密码或权限，不停止共享，不断开用户。请使用已有访问权限的非管理员账号。";
                consent.Text="我确认登记此共享，保留所有现有连接";
            }else if(item.registered){
                u.Text=item.account;u.ReadOnly=true;key.Text=Registration.Load(item,true);
                a.Text="已登记账号（更换账号请先取消接管）";
            }
            int y=register?398:358;
            var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat};cancel.SetBounds(217,y,96,40);
            var yes=new Button{Text=register?"验证并接管":"验证并复制",Enabled=false,DialogResult=DialogResult.OK,FlatStyle=FlatStyle.Flat};yes.SetBounds(324,y,156,40);
            cancel.FlatAppearance.BorderSize=yes.FlatAppearance.BorderSize=0;PaintButton(cancel,false);PaintButton(yes,false);
            EventHandler change=(s,e)=>{yes.Enabled=consent.Checked&&u.Text.Trim().Length>0&&key.Text.Length>0;PaintButton(yes,yes.Enabled);};
            u.TextChanged+=(s,e)=>{key.Clear();consent.Checked=false;change(s,e);};
            key.TextChanged+=change;consent.CheckedChanged+=change;
            d.Controls.AddRange(new Control[]{heading,location,a,u,b,key,warning,save,consent,cancel,yes});
            d.CancelButton=cancel;d.AcceptButton=yes;d.Shown+=(s,e)=>u.Focus();
            if(d.ShowDialog(this)!=DialogResult.OK)return false;
            t.User=u.Text.Trim();pw=key.Text;
            bool rememberRegistration=register&&save.Checked;
            key.Clear();
            Bridge.Ask(new Request{op="existingCode",name=item.key,folder=item.path,user=t.User,password=pw});
            if(register)Registration.Save(item,t.User,rememberRegistration?pw:"");
        }
        return true;
    }
    void CopyCode(Item item,Ticket t){
        string pw="";
        if(withSecret.Enabled&&withSecret.Checked&&!item.own){
            if(!ExistingCode(item,t,out pw))return;
        }else if(withSecret.Enabled&&withSecret.Checked){
            if(String.IsNullOrEmpty(item.account))throw new Exception("未找到访问账号。");
            if(!Ask("拿到分享码的人都能读出密码，并可能访问这个账号有权打开的其他共享。剪贴板历史或同步也可能保留它。\r\n只可发送给可信的人，不要使用个人登录密码。仍要复制吗？"))return;
            if(account.Text.Equals(t.User,StringComparison.OrdinalIgnoreCase))pw=secret.Text;
            if(pw==""){
                using(var d=new Form{Text="验证账号 "+t.User+" 的原密码",StartPosition=FormStartPosition.CenterParent,Font=Font,ClientSize=new Size(420,145)}){
                    var box=new TextBox{Left=18,Top=21,Width=380,UseSystemPasswordChar=true,MaxLength=256};
                    var ok=new Button{Text="验证并复制",DialogResult=DialogResult.OK,Left=240,Top=76,Width=158,Height=42};
                    d.Controls.AddRange(new Control[]{box,ok});d.AcceptButton=ok;
                    if(d.ShowDialog(this)!=DialogResult.OK)return;pw=box.Text;
                }
            }
            Bridge.Ask(new Request{op="verifyCode",name=item.key,user=t.User,password=pw});
        }
        var code=t.Bundle(pw,t.Host==Environment.MachineName?Ticket.LocalAlternate():"");
        Clipboard.SetDataObject(code,true,6,80);if(item.own&&pw!=""&&!store.Checked)secret.Clear();
        Note(pw!=""?"已复制含密码的分享码，仅限私发。":"已复制分享码，不含密码。");
    }
    async void VerifyRow(ListViewItem v,Item r){
        if(!r.own){v.SubItems[2].Text="未试读";return;}v.SubItems[2].Text="检查中";
        var job=Task.Run(()=>Engine.ReadState(r.key));var result=await Task.WhenAny(job,Task.Delay(9500))==job?job.Result:"响应超时";
        if(IsDisposed||v.ListView!=rows||sharing)return;
        v.UseItemStyleForSubItems=false;v.SubItems[2].Text=result;
        v.SubItems[2].ForeColor=result=="可读取"?Teal:Color.Firebrick;
    }
    void ShowReport(string msg,bool repair){
        using(var d=new Form{Text=repair?"网络诊断与修复":"共享详情",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(655,465),Font=Font}){
            var text=new TextBox{Text=msg,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.White,Dock=DockStyle.Fill};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=60,Padding=new Padding(6)};
            var save=new Button{Text="复制脱敏报告",Width=182,Height=41};
            save.Click+=(a,b)=>{try{Clipboard.SetText(Engine.SummarySafe()+"\r\n最近错误类别："+lastFailure);save.Text="已复制 · 已隐藏身份";}catch{save.Text="复制失败，请重试";}};
            bar.Controls.Add(save);
            if(repair){
                var fix=new Button{Text="修复网络发现",Width=185,Height=41};fix.Click+=(a,b)=>d.DialogResult=DialogResult.Retry;bar.Controls.Add(fix);
            }
            d.Controls.Add(text);d.Controls.Add(bar);
            if(d.ShowDialog(this)==DialogResult.Retry)NetworkAction(true);
        }
    }
}
