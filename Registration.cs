using System;
using System.Text;
using System.Security.Cryptography;
using Microsoft.Win32;
using System.Windows.Forms;

// Only the current user's local preferences. Never assign Engine ownership.
public static class Registration {
    const string Root=@"Software\FolderShare6\Registered";
    static string Index(Item r){
        if(r==null||r.own||r.state!="已发布"||String.IsNullOrEmpty(r.key)||r.key.EndsWith("$")||
           String.IsNullOrEmpty(r.path)||!System.IO.Path.IsPathRooted(r.path))throw new Exception("请确认共享路径可见，然后刷新列表。");
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(
            Environment.MachineName+"\0"+r.key.ToUpperInvariant()+"\0"+r.path)));
    }
    public static void Save(Item r,string user,string secret){
        string key=Index(r);
        var bytes=Encoding.UTF8.GetBytes(user+"\0"+secret);
        try{
            var data=ProtectedData.Protect(bytes,Encoding.ASCII.GetBytes(key),DataProtectionScope.CurrentUser);
            using(var k=Registry.CurrentUser.CreateSubKey(Root)){
                if(k.GetValue(key)!=null)throw new Exception("登记已存在。请先取消接管，再重新登记。");
                k.SetValue(key,data,RegistryValueKind.Binary);
            }
        }finally{Array.Clear(bytes,0,bytes.Length);}
    }
    public static string Load(Item r,bool password){
        var key=Index(r);
        using(var k=Registry.CurrentUser.OpenSubKey(Root)){
            var data=k==null?null:k.GetValue(key) as byte[];
            if(data==null)return "";
            var bytes=ProtectedData.Unprotect(data,Encoding.ASCII.GetBytes(key),DataProtectionScope.CurrentUser);
            try{
                int i=Array.IndexOf(bytes,(byte)0);
                if(i<1)throw new Exception("本机登记已损坏，请取消接管后重新登记。");
                var user=Encoding.UTF8.GetString(bytes,0,i);
                if(!password)return user;
                if(user!=r.account)throw new Exception("登记账号已变化，请刷新。");
                return Encoding.UTF8.GetString(bytes,i+1,bytes.Length-i-1);
            }finally{Array.Clear(bytes,0,bytes.Length);}
        }
    }
    public static void Forget(Item r){
        var key=Index(r);
        using(var k=Registry.CurrentUser.OpenSubKey(Root,true))if(k!=null)k.DeleteValue(key,false);
    }
    public static void Attach(Item r){
        if(r.own)return;
        try{
            string user=Load(r,false);
            if(user.Length>0){r.registered=true;r.source="已接管 · 保护";r.account=user;}
        }catch{ /* keep external shares protected even if the profile is unavailable */ }
    }
}
partial class Window {
    Button adopt=new Button(),forget=new Button();
    void Register(bool remove){
        var r=Current;
        if(!sharing||r==null||r.own||r.registered!=remove||r.state!="已发布")return;
        if(remove){
            if(!Ask("取消接管「"+r.key+"」？仅删除当前用户在助手里的登记和记住的密码。共享与现有连接保持不变。"))return;
            Registration.Forget(r);
        }else{
            string pw;
            if(!ExistingCode(r,new Ticket(),out pw,true))return;
        }
        withSecret.Checked=false;
        Note(remove?"已取消接管，原共享继续可用。":"已核验并接管。原共享、权限和连接保持不变。");
        RefreshList(r.key);
    }
}
