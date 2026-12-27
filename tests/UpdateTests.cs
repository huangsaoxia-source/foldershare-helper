using System;
using System.Text;
using System.IO;
using System.Windows.Forms;
using System.Reflection;
using System.Security.Cryptography;
class UpdateTests{
    static void Ok(bool check,string what){if(!check)throw new Exception(what);Console.WriteLine("PASS "+what);}
    static bool Fails(Action action){try{action();return false;}catch{return true;}}
    [STAThread]static void Main(string[] args){
        var app=Assembly.LoadFile(Path.GetFullPath(args[0]));
        var updater=app.GetType("Updater");
        var replace=updater.GetMethod("Replace");
        var dir=Path.Combine(Path.GetTempPath(),"netdisk-check-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var exe=Path.Combine(dir,Channel.Exe);var guide=Path.Combine(dir,Channel.Guide);var ini=Path.Combine(dir,Channel.Config);
        File.WriteAllText(exe,"before");File.WriteAllText(guide,"before");File.WriteAllText(ini,"before");
        var c=new Channel{Github="https://github.com/demo/test.git",Cnb="https://cnb.cool/group/sub/repo/"};
        Ok(c.Sources()[0]=="https://cnb.cool/group/sub/repo/-/git/raw/main/updates/","CNB path");
        Ok(c.Sources()[1]=="https://raw.githubusercontent.com/demo/test/main/updates/","GitHub path");
        Ok(Fails(()=>new Channel{Github="https://other.example/u/r"}.Sources()),"reject untrusted repository");
        Ok(Fails(()=>new Channel{Cnb="user/../x"}.Sources()),"reject traversal");
        using(var key=new RSACryptoServiceProvider(2048)){
            key.PersistKeyInCsp=false;
            c.Key=Convert.ToBase64String(key.ExportCspBlob(false));
            Ok(Channel.Read(c.Settings()).Key==c.Key,"configuration roundtrip");
            var bytes=File.ReadAllBytes(args[1]);
            var zip=Channel.Create(bytes,Encoding.UTF8.GetBytes("使用说明"),c.Settings());
            var text=ReleaseInfo.Sign(key,"6.1.4","详细说明\r\n修复问题",zip);
            var info=ReleaseInfo.Verify(text,c.Key,"local");
            Ok(info.Notes.Contains("详细说明")&&info.Version>new Version("6.1.3"),"valid signed release");
            var files=info.Check(zip);
            Ok(Encoding.UTF8.GetString(files[1])=="使用说明","ZIP content and names");
            Ok(Fails(()=>ReleaseInfo.Verify("AAAA."+text.Split('.')[1],c.Key,"")),"reject altered manifest");
            int calls=0;
            Func<string,int,byte[]> source=(url,limit)=>{calls++;return Encoding.UTF8.GetBytes(text);};
            var choose=updater.GetMethod("SelectSource");
            var active=app.GetType("Channel").GetMethod("Read").Invoke(null,new object[]{c.Settings()});
            var latest=choose.Invoke(null,new object[]{active,source});
            Ok(calls==1&&latest.GetType().GetField("Source").GetValue(latest).ToString().StartsWith("https://cnb.cool/"),"CNB only when healthy");
            Func<string,int,byte[]> failover=(url,limit)=>{if(url.StartsWith("https://cnb.cool/"))throw new IOException();return Encoding.UTF8.GetBytes(text);};
            var second=choose.Invoke(null,new object[]{active,failover});
            Ok(second.GetType().GetField("Source").GetValue(second).ToString().Contains("githubusercontent"),"CNB offline falls back to GitHub");
            calls=0;
            Func<string,int,byte[]> mirrors=(url,limit)=>{calls++;return url.StartsWith("https://cnb.cool/")?new byte[]{1,2,3}:zip;};
            var argsPackage=new object[]{null,latest,mirrors};
            var productionChannel=app.GetType("Channel").GetMethod("Read").Invoke(null,new object[]{c.Settings()});
            argsPackage[0]=productionChannel;
            updater.GetMethod("FetchPackage").Invoke(null,argsPackage);
            Ok(calls==2,"invalid CNB ZIP falls back to verified GitHub ZIP");
            calls=0;
            Func<string,int,byte[]> good=(url,limit)=>{calls++;if(!url.StartsWith("https://cnb.cool/"))throw new IOException();return zip;};
            updater.GetMethod("FetchPackage").Invoke(null,new object[]{productionChannel,latest,good});
            Ok(calls==1,"download from CNB without GitHub");
            zip[0]^=1;
            Ok(Fails(()=>info.Check(zip)),"reject altered package");
            Action<string> fail=s=>{throw new Exception("simulated restart failure");};
            Action<string> success=s=>{};
            Ok(Fails(()=>replace.Invoke(null,new object[]{exe,files,new Version("6.0.0"),success})),"reject downgrade");
            Ok(Fails(()=>replace.Invoke(null,new object[]{exe,files,new Version("6.1.4"),fail})),"restart failure");
            Ok(File.ReadAllText(exe)=="before"&&File.ReadAllText(guide)=="before"&&File.ReadAllText(ini)=="before","rollback originals");
            replace.Invoke(null,new object[]{exe,files,new Version("6.1.4"),success});
            Ok(File.ReadAllText(guide)=="使用说明"&&File.ReadAllText(ini)==c.Settings()&&File.ReadAllBytes(exe).Length==bytes.Length,"replace 3 files");
            Ok(Directory.GetFiles(dir,Channel.Exe,SearchOption.AllDirectories).Length==2,"backup present");
        }
        Directory.Delete(dir,true);
    }
}
