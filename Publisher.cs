using System;
using System.Text;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;
class Publisher:Form{
    TextBox gh,cn,notes;Label status;
    string output=Path.Combine(Application.StartupPath,"发布输出","updates");
    string root=Path.Combine(Application.StartupPath,"release");
    string privateFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FolderSharePublisher","publisher.dpapi");
    TextBox Line(string caption,int y,int height=29){
        var label=new Label{Text=caption};label.SetBounds(24,y,610,26);Controls.Add(label);
        var t=new TextBox{Multiline=height>40,MaxLength=height>40?5000:200};
        t.SetBounds(24,y+29,590,height);Controls.Add(t);return t;
    }
    Publisher(){
        Text="网络盘助手  ·  发布者工具";Font=new Font("Microsoft YaHei UI",10);ClientSize=new Size(640,505);
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedDialog;
        gh=Line("GitHub 更新仓库主页（至少填一个，可公开读取，分支 main）",20);
        cn=Line("CNB 更新仓库主页（支持多级组织）",92);
        notes=Line("本版更新说明 · 将原样显示在用户启动弹窗中",165,140);
        status=new Label{Text="读取 release 目录中的程序和教程。此工具只生成本地发布文件，不会上传。"};status.SetBounds(24,350,590,66);Controls.Add(status);
        var button=new Button{Text="生成签名发布包并打开目录",BackColor=Color.Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        button.SetBounds(24,428,590,50);Controls.Add(button);
        button.Click+=(s,e)=>{button.Enabled=false;try{Publish();}catch(Exception x){MessageBox.Show(this,x.Message,"发布未完成");}finally{button.Enabled=true;}};
        string last=Path.Combine(output,"latest.txt");
        if(File.Exists(last))try{
            foreach(string zip in Directory.GetFiles(output,"*.zip")){
                var c=Channel.Read(Encoding.UTF8.GetString(Channel.Unpack(File.ReadAllBytes(zip))[2]));
                gh.Text=c.Github;cn.Text=c.Cnb;break;
            }
        }catch{}
    }
    void Publish(){
        var c=new Channel{Github=gh.Text.Trim(),Cnb=cn.Text.Trim()};c.Sources();
        if(String.IsNullOrWhiteSpace(notes.Text))throw new Exception("请填写本版更新说明。");
        var exe=Path.Combine(root,Channel.Exe);
        if(!File.Exists(exe))exe=Path.Combine(root,"FolderShare.exe");
        var version=AssemblyName.GetAssemblyName(exe).Version.ToString(3);
        var dest=Path.Combine(output,"FolderShare-"+version+".zip");
        var latest=Path.Combine(output,"latest.txt");
        if(File.Exists(dest))throw new Exception("此版本已经生成，请勿覆盖。新版本请先修改 Version.cs 并重新编译。");
        Directory.CreateDirectory(output);
        using(var key=Channel.Rsa()){
            if(!File.Exists(privateFile)){
                if(File.Exists(latest)||Directory.GetFiles(output,"*.zip").Length>0)throw new Exception("缺少原签名密钥。请回到原发布电脑及用户，避免中断升级。");
                if(MessageBox.Show(this,"首次发布将创建本机签名密钥。后续务必使用同一台电脑、同一 Windows 用户。若已发布过，请点否。\r\n确认是首次发布？","初始化发布身份",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                Directory.CreateDirectory(Path.GetDirectoryName(privateFile));
                var bytes=key.ExportCspBlob(true);
                try{var b=ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);using(var stream=new FileStream(privateFile,FileMode.CreateNew))stream.Write(b,0,b.Length);}
                finally{Array.Clear(bytes,0,bytes.Length);}
            }else{
                var bytes=ProtectedData.Unprotect(File.ReadAllBytes(privateFile),null,DataProtectionScope.CurrentUser);
                try{key.ImportCspBlob(bytes);}finally{Array.Clear(bytes,0,bytes.Length);}
            }
            c.Key=Convert.ToBase64String(key.ExportCspBlob(false));
            if(File.Exists(latest)){
                var prior=ReleaseInfo.Verify(File.ReadAllText(latest),c.Key,"local");
                if(new Version(version)<=prior.Version)throw new Exception("新版本号必须高于 "+prior.Version);
            }
            var pkg=Channel.Create(File.ReadAllBytes(exe),File.ReadAllBytes(Path.Combine(root,Channel.Guide)),c.Settings());
            if(pkg.Length>16777216)throw new Exception("更新压缩包超过 16 MB。");
            string text=ReleaseInfo.Sign(key,version,notes.Text,pkg);
            ReleaseInfo.Verify(text,c.Key,"local").Check(pkg);
            File.WriteAllBytes(dest,pkg);
            File.WriteAllText(latest,text,new UTF8Encoding(false));
            status.Text="已生成 "+version+"。将 updates 整个目录交给上传者；把其中的 ZIP 发给使用者。";
            System.Diagnostics.Process.Start("explorer.exe","\""+output+"\"");
        }
    }
    [STAThread]static void Main(){Application.EnableVisualStyles();Application.Run(new Publisher());}
}
