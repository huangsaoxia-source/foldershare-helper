using System;
using System.IO;
using System.Net;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Reflection;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;

static class Updater{
    static byte[] Get(string url,int max){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        for(int i=0;i<5;i++){
            var uri=new Uri(url);
            if(uri.Scheme!="https"||uri.UserInfo.Length!=0)throw new Exception("更新源必须使用 HTTPS。");
            var req=(HttpWebRequest)WebRequest.Create(uri);
            req.AllowAutoRedirect=false;req.UserAgent="FolderShare/"+Channel.Current;req.Timeout=9000;req.ReadWriteTimeout=12000;
            using(var res=(HttpWebResponse)req.GetResponse()){
                if((int)res.StatusCode>=300&&(int)res.StatusCode<400){url=new Uri(uri,res.Headers["Location"]).AbsoluteUri;continue;}
                if(res.StatusCode!=HttpStatusCode.OK||res.ContentLength>max)throw new Exception("服务器响应异常。");
                using(var s=res.GetResponseStream())using(var b=new MemoryStream()){
                    byte[] buf=new byte[32768];int n;
                    while((n=s.Read(buf,0,buf.Length))>0){if(b.Length+n>max)throw new Exception("下载内容超出限制。");b.Write(buf,0,n);}
                    return b.ToArray();
                }
            }
        }
        throw new Exception("更新地址重定向次数过多。");
    }
    public static ReleaseInfo Latest(Channel channel){return SelectSource(channel,Get);}
    public static ReleaseInfo SelectSource(Channel channel,Func<string,int,byte[]> fetch){
        var errors=new List<string>();ReleaseInfo previous=null;
        foreach(var src in channel.Sources()){
            try{
                var info=ReleaseInfo.Verify(Encoding.UTF8.GetString(fetch(src+"stable.txt?t="+DateTime.UtcNow.Ticks,65536)),channel.Key,src);
                if(info.Version<new Version(Channel.Current)){if(previous==null||info.Version>previous.Version)previous=info;continue;}
                return info;
            }catch(Exception ex){errors.Add((src.Contains("cnb.cool/")?"CNB":"GitHub")+"  "+ex.Message);}
        }
        if(previous!=null)throw new Exception("更新源内容较旧，已保留当前版本。");
        throw new Exception("无法验证发布信息。"+String.Join("  ",errors));
    }
    public static byte[][] Download(Channel c,ReleaseInfo v){return FetchPackage(c,v,Get);}
    public static byte[][] FetchPackage(Channel c,ReleaseInfo v,Func<string,int,byte[]> fetch){
        Exception cause=null;
        foreach(var src in c.Sources().OrderByDescending(x=>x==v.Source)){
            try{
                var files=v.Check(fetch(src+v.Filename,16777216));
                if(Channel.Read(Encoding.UTF8.GetString(files[2])).Key!=c.Key)throw new Exception("更新包的发布公钥不匹配。");
                return files;
            }catch(Exception ex){cause=ex;}
        }
        throw new Exception("下载失败，原版未更改。"+cause.Message);
    }
    public static void Replace(string exe,byte[][] files,Version version,Action<string> restart){
        if(version<=new Version(Channel.Current))throw new Exception("不能安装相同或更早的版本。");
        string dir=Path.GetDirectoryName(exe);
        string backup=Path.Combine(dir,"backup-"+Channel.Current+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
        string stage=Path.Combine(dir,".stage-"+Guid.NewGuid().ToString("N"));
        var targets=new[]{exe,Path.Combine(dir,Channel.Guide),Path.Combine(dir,Channel.Config)};
        var undo=new Stack<Action>();
        Directory.CreateDirectory(stage);
        try{
            for(int i=0;i<3;i++)File.WriteAllBytes(Path.Combine(stage,Path.GetFileName(targets[i])),files[i]);
            var candidate=AssemblyName.GetAssemblyName(Path.Combine(stage,Path.GetFileName(exe)));
            if(candidate.Version.ToString(3)!=version.ToString())throw new Exception("程序版本与发布信息不匹配。");
            Directory.CreateDirectory(backup);
            foreach(var item in targets){
                string path=item;
                string name=Path.GetFileName(path),old=Path.Combine(backup,name);
                if(File.Exists(path)){File.Move(path,old);undo.Push(()=>File.Move(old,path));}
                File.Move(Path.Combine(stage,name),path);undo.Push(()=>File.Delete(path));
            }
            restart(exe);
        }catch(Exception e){
            bool restored=true;
            while(undo.Count>0)try{undo.Pop()();}catch{restored=false;}
            throw new Exception((restored?"安装未完成，已保留原版。":"自动恢复未完成，请检查备份 "+backup+" 。")+e.Message);
        }finally{try{Directory.Delete(stage,true);}catch{}}
    }
}
partial class Window{
    Button updateButton;bool checking;ReleaseInfo pending;Channel channel;
    static string DisplayRelease(ReleaseInfo r){
        return r.Version.ToString();
    }
    void Offer(){
        if(pending==null||busy||IsDisposed||!Visible)return;
        var release=pending;pending=null;
        using(var d=new Form{Text="网络盘助手  ·  发现新版本",Font=Font,ClientSize=new Size(515,427),BackColor=Color.White,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var title=new Label{Text="可更新至 "+DisplayRelease(release),Font=new Font(Font.FontFamily,16,FontStyle.Bold),ForeColor=Teal,AutoSize=true,Location=new Point(21,18)};
            var summary=new Label{Text="当前 1.0.4"+"    ·    "+release.Date+" 发布    ·    "+(release.Source.Contains("cnb.cool/")?"CNB":"GitHub")+"    ·    签名已验证",ForeColor=Ink};
            summary.SetBounds(23,60,474,30);
            var notes=new TextBox{ReadOnly=true,Multiline=true,BackColor=Color.FromArgb(243,247,248),Text=release.Notes.Replace("\r\n","\n").Replace("\n","\r\n"),ScrollBars=ScrollBars.Vertical};
            notes.SetBounds(24,96,467,191);
            var desc=new Label{Text="更新时将备份原版并重启助手。未提交的输入会丢失，现有共享和网络盘会保留。",ForeColor=Muted};
            desc.SetBounds(24,304,467,54);
            var yes=new Button{Text="立即更新",DialogResult=DialogResult.OK,BackColor=Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
            yes.SetBounds(337,364,154,43);
            var later=new Button{Text="稍后再说",DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat,ForeColor=Ink};
            later.SetBounds(183,364,142,43);
            d.Controls.AddRange(new Control[]{title,summary,notes,desc,yes,later});
            d.CancelButton=later;d.Shown+=(s,e)=>{notes.Select(0,0);later.Focus();};
            if(d.ShowDialog(this)==DialogResult.OK)Install(release);
        }
    }
    async void Install(ReleaseInfo release){
        var issue=Bridge.DesktopIssue();if(issue.Length>0){Note(issue,true);return;}
        busy=true;header.Enabled=footer.Enabled=area.Enabled=false;UseWaitCursor=true;
        Note("正在下载并校验 "+DisplayRelease(release)+"，请稍候…");
        try{
            var files=await Task.Run(()=>Updater.Download(channel,release));
            Note("正在备份并安装，完成后自动重启…");
            Updater.Replace(Application.ExecutablePath,files,release.Version,p=>{
                string key="Local"+@"\FolderShare-"+Guid.NewGuid().ToString("N");
                using(var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,key))
                using(var child=Process.Start(new ProcessStartInfo(p,"/ready "+key){UseShellExecute=false,WorkingDirectory=Application.StartupPath})){
                    if(child==null)throw new Exception("无法启动新版。");
                    for(int i=0;i<150;i++){
                        if(ready.WaitOne(100))return;
                        if(child.HasExited)throw new Exception("新版在打开窗口前退出。");
                    }
                    if(!child.HasExited){child.Kill();child.WaitForExit(3000);}
                    throw new Exception("新版未能及时打开。");
                }
            });
            busy=false;Close();
        }catch(Exception ex){Note(ex.Message,true);MessageBox.Show(this,ex.Message,"更新未完成");}
        finally{busy=false;if(!IsDisposed){header.Enabled=footer.Enabled=area.Enabled=true;UseWaitCursor=false;}}
    }
    async void CheckUpdate(bool manual){
        if(checking||busy||IsDisposed)return;
        checking=true;UpdateHint("正在检查更新…");updateButton.Text="检查中…";updateButton.Enabled=false;
        try{
            channel=Channel.Official();
            var latest=await Task.Run(()=>Updater.Latest(channel));
            if(IsDisposed)return;
            if(latest.Version>new Version(Channel.Current)){
                UpdateHint("可更新至 "+DisplayRelease(latest));pending=latest;
                if(!busy&&Enabled)Offer();
            }else UpdateHint("已是最新版本","已通过 "+(latest.Source.Contains("cnb.cool/")?"CNB Raw":"GitHub Raw")+" 验证");
        }catch(Exception e){
            if(!IsDisposed)UpdateHint(manual?"检查失败，稍后重试":"暂时无法检查更新",e.Message);
        }finally{checking=false;if(!IsDisposed){updateButton.Text="检查更新";updateButton.Enabled=true;}}
    }
}
