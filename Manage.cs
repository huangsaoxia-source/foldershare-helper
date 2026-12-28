using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Security.AccessControl;
using Microsoft.Win32;
using System.Windows.Forms;

public static partial class Engine {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct File3{public uint id,permissions,locks;public string path,user;}
    [DllImport("netapi32.dll",CharSet=CharSet.Unicode)] static extern int NetFileEnum(string server,string prefix,string user,int level,out IntPtr data,int max,out int count,out int total,ref IntPtr resume);
    public static string OpenUsers(string name){
        Ticket.CheckName(name);IntPtr p;Check(NetShareGetInfo(null,name,502,out p));string dir;
        try{dir=((ShareInfo)Marshal.PtrToStructure(p,typeof(ShareInfo))).path.TrimEnd('\\');}finally{NetApiBufferFree(p);}
        var users=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);IntPtr resume=IntPtr.Zero;
        int rc,count,total;
        do{
            rc=NetFileEnum(null,dir,null,3,out p,65536,out count,out total,ref resume);
            try{
                if(rc!=234)Check(rc);
                for(int i=0;i<count;i++){
                    var f=(File3)Marshal.PtrToStructure(IntPtr.Add(p,i*Marshal.SizeOf(typeof(File3))),typeof(File3));
                    if(f.path==null||(!f.path.StartsWith(dir+"\\",StringComparison.OrdinalIgnoreCase)&&!f.path.Equals(dir,StringComparison.OrdinalIgnoreCase)))continue;
                    string user=f.user??"未知";int value;users.TryGetValue(user,out value);users[user]=value+1;
                }
            }finally{if(p!=IntPtr.Zero)NetApiBufferFree(p);}
        }while(rc==234);
        return "正在使用此目录的远程账号（按打开的文件或目录句柄统计）\r\n\r\n"+(users.Count==0?"当前未发现打开的项目。":String.Join("\r\n",users.Select(x=>x.Key+"    "+x.Value+" 项")))+"\r\n\r\n仅连接但没有打开文件的用户可能不会出现。同一目录的其他共享也可能计入。";
    }
    [StructLayout(LayoutKind.Sequential)] struct Security1501{public int reserved;public IntPtr sd;}
    [DllImport("netapi32.dll",CharSet=CharSet.Unicode)]static extern int NetShareSetInfo(string server,string name,int level,ref Security1501 info,out int error);
    static void SetRights(string name,SecurityIdentifier sid,bool write){
        var sd=new RawSecurityDescriptor("D:(A;;"+(write?"0x1301bf":"0x1200a9")+";;;"+sid.Value+")");
        var data=new byte[sd.BinaryLength];sd.GetBinaryForm(data,0);
        var pin=GCHandle.Alloc(data,GCHandleType.Pinned);
        try{var x=new Security1501{sd=pin.AddrOfPinnedObject()};int error;Check(NetShareSetInfo(null,name,1501,ref x,out error));}finally{pin.Free();}
    }
    static void VerifyOwned(string name,string path,string user,SecurityIdentifier sid,bool write){
        if(!Live(name,path,user))throw new Exception("共享已变化，请刷新。");
        IntPtr ptr;Check(NetShareGetInfo(null,name,502,out ptr));
        try{
            var item=(ShareInfo)Marshal.PtrToStructure(ptr,typeof(ShareInfo));
            if(item.current!=0)throw new Exception("仍有用户连接。请先让对方关闭文件并断开此共享。");
            if(item.sd==IntPtr.Zero)throw new Exception("无法确认共享权限。");
            var b=new byte[GetSecurityDescriptorLength(item.sd)];Marshal.Copy(item.sd,b,0,b.Length);
            var acl=new RawSecurityDescriptor(b,0).DiscretionaryAcl;
            var ace=acl!=null&&acl.Count==1?acl[0] as CommonAce:null;
            if(ace==null||ace.AceQualifier!=AceQualifier.AccessAllowed||!sid.Equals(ace.SecurityIdentifier)||ace.AccessMask!=(write?0x1301bf:0x1200a9))
                throw new Exception("共享权限已被外部修改，保留当前设置。");
        }finally{NetApiBufferFree(ptr);}
    }
    public static string Edit(Request r){
        Ticket.CheckName(r.name);Ticket.CheckName(r.next);if(r.name.Equals(r.next,StringComparison.OrdinalIgnoreCase))r.next=r.name;
        string path=Field(r.name,"Path"),user=Field(r.name,"User"),id=Field(r.name,"Id");
        CheckFolder(path);
        if(!System.Text.RegularExpressions.Regex.IsMatch(id,"^[0-9a-f]{32}$")||!ValidName(user))throw new Exception("原有共享受保护。");
        var sid=new SecurityIdentifier(Field(r.name,"SID"));bool old=Field(r.name,"Mode")=="读写";
        if(!sid.Equals(Sid(user)))throw new Exception("账号已变化，未修改。");
        VerifyOwned(r.name,path,user,sid,old);
        bool rename=!r.name.Equals(r.next,StringComparison.OrdinalIgnoreCase);
        if(rename&&Shares().Contains(r.next,StringComparer.OrdinalIgnoreCase))throw new Exception("名称已存在。");
        string key=Root+"\\"+r.name,dest=Root+"\\"+r.next;
        var undo=new Stack<Action>();
        try{
            using(var k=Registry.LocalMachine.OpenSubKey(key,true)){
                if(r.write&&!old){
                    r.create=false;r.user=user;bool made=false;SecurityIdentifier verified=null;
                    using(var identity=Authenticate(r,ref made,ref verified)){
                        if(!verified.Equals(sid))throw new Exception("账号已变化。");
                        if(!CanAccess(path,identity,true)){
                            string initial=Field(r.name,"Before"),after=Field(r.name,"After"),a,b;int sync=(int)k.GetValue("Sync",0);
                            if(sync!=0&&Snapshot(Directory.GetAccessControl(path),sid)!=after)throw new Exception("文件夹权限已由其他人修改。");
                            Grant(path,sid,true,out a,out b);
                            undo.Push(()=>{UndoGrant(path,sid,a,b);using(var z=Registry.LocalMachine.OpenSubKey(key,true)){z.SetValue("Before",initial);z.SetValue("After",after);z.SetValue("Sync",sync);}});
                            k.SetValue("Before",sync==0?a:initial);k.SetValue("After",b);k.SetValue("Sync",1);
                            if(!CanAccess(path,identity,true))throw new Exception("该账号仍没有修改权限。");
                        }
                    }
                }
                VerifyOwned(r.name,path,user,sid,old);
                if(rename){
                    AddShare(new Ticket{Share=r.next},path,sid,r.write,id);
                    undo.Push(()=>Check(NetShareDel(null,r.next,0)));
                    using(var z=Registry.LocalMachine.CreateSubKey(dest)){
                        undo.Push(()=>Registry.LocalMachine.DeleteSubKey(dest,false));
                        foreach(var x in k.GetValueNames())z.SetValue(x,k.GetValue(x));
                        z.SetValue("Mode",r.write?"读写":"只读");
                    }
                    if(!Live(r.next,path,user))throw new Exception("新共享验证失败。");
                    VerifyOwned(r.name,path,user,sid,old);
                    Check(NetShareDel(null,r.name,0));undo.Clear();
                }else if(old!=r.write){
                    SetRights(r.name,sid,r.write);undo.Push(()=>SetRights(r.name,sid,old));
                    k.SetValue("Mode",r.write?"读写":"只读");
                }
            }
            if(rename)Registry.LocalMachine.DeleteSubKey(key,false);
            return rename?"改名成功。旧路径已失效，请重新发送分享码。":"共享权限已更新，账号密码未修改。";
        }catch(Exception e){bool partial=false;while(undo.Count>0)try{undo.Pop()();}catch{partial=true;}
            if(partial)throw new Exception(e.Message+" 部分变更未能回退，请检查两处共享及目录权限。");throw;}
    }
}
partial class Window {
    void Manage(){
        var item=Current;if(item==null||!item.own)return;
        using(var d=new Form{Text="修改共享 · "+item.key,StartPosition=FormStartPosition.CenterParent,Font=Font,ClientSize=new Size(492,315),BackColor=Color.White}){
            var title=new Label{Text="共享名称（改名后原路径和映射会失效）",Left=22,Top=20,Width=445};
            var n=new TextBox{Text=item.key,Left=22,Top=50,Width=446};
            var w=new CheckBox{Text="允许这个账号修改和删除文件",Checked=item.mode=="读写",Left=22,Top=94,Width=442};
            var label=new Label{Text="升级为读写时，请输入 "+item.account+" 的原密码以核实权限",Left=22,Top=136,Width=445,Height=46};
            var pw=new TextBox{UseSystemPasswordChar=true,Left=22,Top=182,Width=446};
            w.CheckedChanged+=(a,b)=>{pw.Enabled=w.Checked&&item.mode!="读写";pw.Clear();};pw.Enabled=false;
            var ok=new Button{Text="确认修改",DialogResult=DialogResult.OK,Left=306,Top=247,Width=162,Height=41,BackColor=Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
            d.Controls.AddRange(new Control[]{title,n,w,label,pw,ok});
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            var r=new Request{op="edit",name=item.key,next=n.Text.Trim(),write=w.Checked,password=pw.Text};
            if(r.write&&item.mode!="读写"&&!Ask("将允许修改和删除，必要时补齐该账号的文件夹权限。继续吗？"))return;
            Run(()=>Bridge.Ask(r),s=>{Note(s);RefreshList(r.next);});
        }
    }
}
