using System;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;


partial class Window:Form{
    static readonly Color Ink=Color.FromArgb(23,50,68),Teal=Color.FromArgb(0,112,101),Pale=Color.FromArgb(230,244,240),Muted=Color.FromArgb(73,97,110);
    Panel target,use,pub,tools,advanced,area,header,footer;
    Label updateStatus,empty;
    Button autoRetry,fixNetwork,inspectButton,guideButton,refresh;
    Panel indicator;
    bool ready;
    Button tabUse,tabPub,fold,copy,how,unc,open,drop,retry,details,shareBtn;
    TextBox path,user,password,folder,name,account,secret,confirm;
    CheckBox remember,reconnect,store,newAccount,write,sync,allow,find,print;
    ComboBox drive,address;
    ListView rows;
    Label status,section,again,helpAccount;
    bool sharing,busy,expanded,loaded,changing;
    string lastAction;
    readonly ToolTip tips=new ToolTip{AutoPopDelay=15000};
    Item Current {get{return rows.SelectedItems.Count==0?null:(Item)rows.SelectedItems[0].Tag;}}
    T Put<T>(T c,int x,int y,int w,int h)where T:Control{
        c.SetBounds(x,y,w,h);target.Controls.Add(c);return c;
    }
    Label L(string text,int x,int y,int w,int h=28,bool bold=false){
        return Put(new Label{Text=text,UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=bold?new Font(Font,FontStyle.Bold):Font,ForeColor=bold?Ink:Muted},x,y,w,h);
    }
    TextBox Box(int x,int y,int w,bool hidden=false){
        return Put(new TextBox{UseSystemPasswordChar=hidden,BorderStyle=BorderStyle.FixedSingle,MaxLength=1024},x,y,w,30);
    }
    CheckBox Flag(string text,int x,int y,int w,bool check=false){
        return Put(new CheckBox{Text=text,Checked=check},x,y,w,28);
    }
    ComboBox Combo(int x,int y,int w){
        return Put(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},x,y,w,32);
    }
    Button B(string text,int x,int y,int w,Action click,bool primary=false,int height=36){
        var b=Put(new Button{Text=text,UseVisualStyleBackColor=false,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand},x,y,w,height);
        b.FlatAppearance.BorderSize=0;PaintButton(b,primary);
        b.Click+=(s,e)=>{try{click();}catch(Exception ex){lastFailure=FailureTag(ex);Note(ex.Message,true);}};
        return b;
    }
    void PaintButton(Button b,bool on){
        b.BackColor=on?Teal:Color.FromArgb(237,243,246);b.ForeColor=on?Color.White:Ink;
        b.FlatAppearance.MouseOverBackColor=on?Color.FromArgb(0,92,84):Color.FromArgb(215,229,235);
    }
    void Navigation(Button button,bool active){
        button.BackColor=Color.White;button.ForeColor=active?Teal:Muted;
        button.FlatAppearance.MouseOverBackColor=Color.FromArgb(242,248,247);
        button.FlatAppearance.MouseDownBackColor=Pale;
    }
    void BottomLink(Button b){
        b.BackColor=Color.White;b.ForeColor=Muted;
        b.FlatAppearance.MouseOverBackColor=Pale;
        b.Anchor=AnchorStyles.Right|AnchorStyles.Top;
    }
    void LayoutShell(){
        if(!ready)return;
        int left=Math.Max(14,(area.ClientSize.Width-774)/2);
        int offset=area.AutoScrollPosition.Y;
        int xpos=left+area.AutoScrollPosition.X;
        use.Left=pub.Left=tools.Left=xpos;
        int extra=Math.Max(0,area.ClientSize.Height-((sharing?pub.Height:use.Height)+14+14+232+14));
        tools.Height=232+extra;
        rows.Height=119+extra-(status.Text.Length>0?45:0);status.Top=rows.Bottom+2;
        empty.Top=rows.Top+42+extra/2;
        edit.Top=visitors.Top=open.Top=retry.Top=details.Top=drop.Top=tools.Height-50;
        area.AutoScrollMinSize=new Size(802,tools.Bottom-offset+14);
    }
    void Brand(object sender,PaintEventArgs e){
        using(var stream=typeof(Window).Assembly.GetManifestResourceStream("FolderShare.png")){
            if(stream!=null){using(var logo=Image.FromStream(stream)){e.Graphics.DrawImage(logo,17,12,42,42);}return;}
        }
        var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var fill=new SolidBrush(Teal))using(var pen=new Pen(Teal,2.3f)){
            g.DrawLines(pen,new[]{new Point(24,32),new Point(29,20),new Point(49,20),new Point(54,32)});
            g.FillRectangle(fill,23,31,32,12);
            g.FillEllipse(Brushes.White,45,35,4,4);
            g.DrawLine(pen,39,43,39,48);g.DrawLine(pen,30,48,48,48);
        }
    }
    void UpdateHint(string text,string detail=null){
        updateStatus.Text=text;tips.SetToolTip(updateStatus,detail??text);
    }
    public Window(){
        try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{} Text="网络盘助手 1.0.3";Font=new Font("Microsoft YaHei UI",10);ForeColor=Ink;BackColor=Color.FromArgb(240,244,247);
        StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.None;
        ClientSize=new Size(822,696);MinimumSize=new Size(660,495);
        area=new Panel{Dock=DockStyle.Fill,AutoScroll=true};Controls.Add(area);
        header=new Panel{Dock=DockStyle.Top,Height=66,BackColor=Color.White};Controls.Add(header);
        footer=new Panel{Dock=DockStyle.Bottom,Height=48,BackColor=Color.White};Controls.Add(footer);
        target=header;
        header.Paint+=Brand;
        var title=L("网络盘助手",66,10,177,44,true);title.Font=new Font(Font.FontFamily,15,FontStyle.Bold);
        tabUse=B("我要使用",header.Width-272,9,120,()=>Switch(false),false,47);
        tabPub=B("我要分享",header.Width-140,9,120,()=>Switch(true),false,47);
        foreach(var b in new[]{tabUse,tabPub}){b.Anchor=AnchorStyles.Top|AnchorStyles.Right;b.Font=new Font(Font.FontFamily,11,FontStyle.Bold);}
        indicator=Put(new Panel{BackColor=Teal},tabUse.Left+15,62,90,4);
        indicator.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        target=footer;
        L("v1.0.3",22,9,58,30,true).ForeColor=Teal;
        updateStatus=L("就绪",82,9,footer.Width-402,30);
        updateStatus.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
        inspectButton=B("网络诊断",footer.Width-314,6,96,Inspect);
        guideButton=B("使用教程",footer.Width-216,6,96,Guide);
        updateButton=B("检查更新",footer.Width-118,6,98,()=>CheckUpdate(true));
        foreach(var b in new[]{inspectButton,guideButton,updateButton})BottomLink(b);
        target=area;use=Put(new Panel{BackColor=Color.White},24,14,774,283);
        pub=Put(new Panel{BackColor=Color.White,Visible=false},24,14,774,296);
        tools=Put(new Panel{BackColor=Color.White},24,311,774,232);
        BuildUse();BuildShare();BuildList();ready=true;area.Resize+=(s,e)=>LayoutShell();
        Shown+=(s,e)=>{if(Environment.OSVersion.Platform==PlatformID.Win32NT&&Bridge.DesktopIssue()=="")StartRecovery();Switch(false);CheckUpdate(false);var issue=Bridge.DesktopIssue();if(issue.Length>0)Note(issue,true);};
        Activated+=(s,e)=>{if(!busy&&pending!=null)BeginInvoke((Action)Offer);};
        FormClosing+=(s,e)=>{if(busy){e.Cancel=true;Note("正在处理，请完成后再关闭。");}};
    }
    void Guide(){
        var file=Path.Combine(Application.StartupPath,"使用教程.html");
        if(!File.Exists(file))throw new Exception("请完整解压，把使用教程.html 和程序放在同一文件夹。");
        Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
    }
    void BuildUse(){
        target=use;
        L("共享路径",20,10,300,30,true);
        L("输入网络路径，或从剪贴板粘贴分享码",392,11,362).TextAlign=ContentAlignment.MiddleRight;
        path=Box(20,51,567);path.MaxLength=4096;
        var paste=B("粘贴分享码 / 路径",598,44,156,Paste);paste.BackColor=Pale;paste.ForeColor=Teal;
        path.TextChanged+=(s,e)=>{if(!changing){alternate="";password.Clear();user.Clear();}};
        path.KeyDown+=(s,e)=>{if(e.Control&&e.KeyCode==Keys.V){e.SuppressKeyPress=true;try{Paste();}catch(Exception ex){lastFailure=FailureTag(ex);Note(ex.Message,true);}}};
        L("访问账号",20,91,270,28,true);L("访问密码",320,91,180,28,true);
        user=Box(20,123,276);password=Box(320,123,304,true);
        var visible=Flag("显示密码",643,120,115);visible.CheckedChanged+=(s,e)=>password.UseSystemPasswordChar=!visible.Checked;
        user.TextChanged+=(s,e)=>password.Clear();
        FlagHint();
        L("映射盘符",20,192,156,25,true);
        drive=Combo(20,221,205);drive.Items.Add("自动选择空闲盘符");drive.SelectedIndex=0;
        reconnect=Flag("登录 Windows 时重新连接",245,220,267,true);
        B("映射并打开",525,209,229,Map,true,48).Font=new Font(Font,FontStyle.Bold);
    }
    void FlagHint(){
        remember=Flag("记住访问密码",20,156,180);
        L("仅勾选重连不会保存密码，已存凭据不会被覆盖",320,156,430);
    }
    void Paste(){
        var t=Ticket.Parse(Clipboard.GetText());
        ApplyCode(t);
    }
    void BuildShare(){
        target=pub;
        L("共享文件夹",20,7,248,29,true);L("共享名称",530,7,200,29,true);
        folder=Box(20,42,386);B("浏览…",416,36,92,Browse);
        name=Box(530,42,224);
        folder.AllowDrop=true;pub.AllowDrop=true;
        foreach(Control c in new Control[]{folder,pub}){
            c.DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
            c.DragDrop+=(s,e)=>{var a=e.Data.GetData(DataFormats.FileDrop) as string[];if(a!=null&&a.Length==1&&Directory.Exists(a[0]))folder.Text=a[0];else Note("一次请拖入一个文件夹。",true);};
        }
        L("本机访问账号",20,78,219,28,true);L("密码",274,78,128,28,true);
        account=Box(20,110,233);secret=Box(274,110,212,true);
        again=L("确认密码",508,78,182,26,true);confirm=Box(508,110,246,true);
        helpAccount=L("已有账号只验证原密码。",503,106,258,32);
        var show=Flag("显示密码",508,143,140);
        show.CheckedChanged+=(s,e)=>secret.UseSystemPasswordChar=confirm.UseSystemPasswordChar=!show.Checked;
        store=Flag("在本机记住账号密码",20,143,235);
        newAccount=Flag("新建账号",274,143,205);
        newAccount.CheckedChanged+=(s,e)=>{
            again.Visible=confirm.Visible=newAccount.Checked;helpAccount.Visible=!newAccount.Checked;
            confirm.Clear();if(newAccount.Checked){secret.Clear();Note("仅当本机没有这个账号时才勾选新建。重名会停止，不会改密。");}
        };
        store.CheckedChanged+=(s,e)=>{if(!store.Checked&&loaded)try{Bridge.Save("","",false);}catch(Exception ex){lastFailure=FailureTag(ex);Note(ex.Message,true);}};
        write=Flag("允许修改和删除（默认只读）",20,184,330);
        fold=B("高级选项  ▾",353,181,158,()=>{expanded=!expanded;Relayout();});
        shareBtn=B("开启共享",532,176,222,Publish,true,46);
        withSecret=Flag("分享码包含密码",20,242,215);
        try{withSecret.Checked=Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\FolderShare6","IncludePassword",0))==1;}catch{}
        withSecret.Click+=(s,e)=>{
            try{
                bool keep=withSecret.Checked&&Ask("以后也默认勾选「分享码包含密码」吗？只记住选项，不保存密码。选「否」仅本次开启。每次复制仍需确认。");
                Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Software\FolderShare6","IncludePassword",keep?1:0);
            }catch{Note("无法保存分享码偏好。",true);}
        };
        tips.SetToolTip(withSecret,"默认关闭。含密码的分享码可以还原密码，请只私发给可信的人。");
        copy=B("复制分享码",259,240,144,()=>Copy(0));unc=B("复制网络路径",413,240,150,()=>Copy(1));how=B("复制手动说明",573,240,181,()=>Copy(2));
        advanced=Put(new Panel{Visible=false,BackColor=Color.FromArgb(241,246,248)},15,287,742,270);
        target=advanced;
        sync=Flag("自动补齐这个账号的文件夹权限",14,6,337,true);
        L("建议保留。只在权限不足时补齐读取或修改权限。",354,6,383);
        find=Flag("让别人在「网络」里找到这台电脑",14,39,337);
        L("已有共享？请点下方「修复网络发现」。",354,39,383);
        allow=Flag("允许同网段电脑连接共享文件夹",14,72,337);
        L("共享路径也连不上时再考虑。会影响本机其他共享。",354,72,383);
        print=Flag("启用系统文件和打印机共享规则",14,105,337);
        L("通常不用勾。会打开更多专用网络防火墙规则。",354,105,383);
        L("复制时使用的地址",14,147,169);address=Combo(186,147,304);
        L("默认使用本机名称",507,147,204);
        L("勾选项在新建共享时生效。网络发现和系统共享规则对整台电脑生效，停止共享后仍会保留。",14,184,718);
        networkLabel=L("网络类型",14,222,300,36,true);
        B("切换为专用",326,222,145,()=>NetworkAction(false));
        B("使用推荐设置",490,222,229,()=>{sync.Checked=true;find.Checked=true;print.Checked=allow.Checked=false;write.Checked=false;Note("已选择只读、补齐权限和网络发现。开启共享时才应用。");});
        folder.TextChanged+=(s,e)=>{
            string p=folder.Text.Trim().Trim('"').TrimEnd('\\');
            try{name.Text=Path.GetFileName(p);}catch{name.Clear();}
            rows.SelectedItems.Clear();AccountReady();
        };
        account.TextChanged+=(s,e)=>{if(!changing)secret.Clear();};
        confirm.Visible=again.Visible=false;
    }
    void AccountReady(){
        bool ready=folder.Text.Trim().Length>0;
        foreach(Control c in new Control[]{name,account,secret,confirm,newAccount,store,write,shareBtn})c.Enabled=ready;
        if(!ready||loaded)return;
        loaded=true;
        try{
            var a=Bridge.Load();
            if(a!=null&&a.Length==2){account.Text=a[0];secret.Text=a[1];store.Checked=true;Note("已填入本机记住的账号，开启前会重新核实密码。");}
        }catch{Note("无法读取本机保存的信息，请重新填写。",true);}
    }
    void Browse(){
        using(var d=new FolderBrowserDialog{Description="选择要共享的文件夹，也可以把文件夹直接拖到输入框"}){
            if(d.ShowDialog(this)==DialogResult.OK)folder.Text=d.SelectedPath;
        }
    }
    void BuildList(){
        target=tools;
        section=L("",20,10,285,31,true);
        autoRetry=B("登录重试设置",304,9,166,RetrySettings,false,30);
        fixNetwork=B("修复网络发现",484,9,166,FixNetwork,false,30);
        foreach(var b in new[]{autoRetry,fixNetwork}){b.BackColor=Pale;b.ForeColor=Teal;}
        refresh=B("刷新",670,9,84,()=>RefreshList(null),false,30);refresh.BackColor=Color.White;refresh.ForeColor=Teal;
        rows=Put(new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.None,HeaderStyle=ColumnHeaderStyle.Nonclickable},20,51,734,119);
        rows.SmallImageList=new ImageList{ImageSize=new Size(1,30)};
        empty=L("",42,93,686,40);empty.TextAlign=ContentAlignment.MiddleCenter;empty.BackColor=Color.White;empty.BringToFront();
        status=L("",20,175,734,43);status.Padding=new Padding(10,2,10,2);status.BackColor=Pale;status.Visible=false;
        rows.SelectedIndexChanged+=(s,e)=>Buttons();
        rows.DoubleClick+=(s,e)=>{if(open.Enabled)open.PerformClick();};
        open=B("打开文件夹",18,248,148,Open);
        details=B("权限与路径",178,248,158,Details);
        retry=B("重新连接",178,248,148,Retry);
        edit=B("修改共享",346,248,106,Manage);
        visitors=B("访问用户",466,248,110,()=>{var r=Current;Run(()=>Bridge.Ask(new Request{op="files",name=r.key}),Report);});
        drop=B("断开网络盘",586,248,169,Remove);drop.ForeColor=Color.Firebrick;
    }
    void Relayout(){
        area.AutoScrollPosition=Point.Empty;
        advanced.Visible=expanded;if(expanded)RefreshProfile();
        fold.Text=expanded?"收起选项  ▴":"高级选项  ▾";
        pub.Height=expanded?569:296;
        tools.Top=(sharing?pub.Bottom:use.Bottom)+14;
        LayoutShell();
    }
    void Switch(bool tab){
        if(busy)return;sharing=tab;lastAction=null;
        Navigation(tabUse,!tab);Navigation(tabPub,tab);indicator.Left=(tab?tabPub:tabUse).Left+15;
        use.Visible=!tab;pub.Visible=tab;details.Visible=tab;edit.Visible=visitors.Visible=tab;retry.Visible=!tab;autoRetry.Visible=!tab;
        drop.Text=tab?"停止共享":"断开网络盘";
        rows.Items.Clear();rows.Columns.Clear();
        string[] labels=tab?new[]{"共享名称","本地路径","权限","来源","状态"}:new[]{"盘符","网络路径","状态","重连","来源"};
        int[] widths=tab?new[]{150,277,94,108,80}:new[]{60,366,86,76,118};
        for(int i=0;i<5;i++)rows.Columns.Add(labels[i],widths[i]);
        Relayout();
        if(tab){
            AccountReady();
            if(address.Items.Count==0){address.Items.Add(Environment.MachineName);address.SelectedIndex=0;try{foreach(var ip in Engine.Addresses().Skip(1))address.Items.Add(ip);}catch{}}
        }
        ClearNote();
        RefreshList(null);
    }
    void Buttons(){
        var r=Current;bool live=r!=null&&r.state!="未发布";
        open.Enabled=live;drop.Enabled=r!=null&&r.own;
        edit.Enabled=sharing&&live&&r.own;visitors.Enabled=sharing&&live;details.Enabled=sharing&&live;retry.Enabled=!sharing&&r!=null;
        copy.Enabled=unc.Enabled=how.Enabled=sharing&&live;
    }
    void ClearNote(){
        status.Text="";status.Visible=false;LayoutShell();
        empty.Visible=rows.Items.Count==0;
    }
    void Note(string text,bool bad=false){
        status.Text=text;status.Visible=true;status.BringToFront();
        status.Top=rows.Bottom-status.Height;
        status.Left=rows.Left;status.Width=rows.Width;
        LayoutShell();
        empty.Visible=false;
        status.BackColor=bad?Color.FromArgb(255,237,230):Pale;
        status.ForeColor=bad?Color.FromArgb(154,52,28):Teal;status.Text=text;
        tips.SetToolTip(status,text);
    }
    void RefreshList(string select){
        try{
            rows.Items.Clear();
            if(!sharing){
                string before=drive.Text;drive.Items.Clear();drive.Items.Add("自动选择空闲盘符");drive.Items.AddRange(Engine.Available());
                drive.SelectedIndex=Math.Max(0,drive.Items.IndexOf(before));
            }
            var items=sharing?Engine.Local():Engine.Drives();
            foreach(var r in items){
                var row=new ListViewItem(r.Cells(sharing)){Tag=r};
                rows.Items.Add(row);if(!sharing)VerifyRow(row,r);if(r.key==select){row.Selected=true;row.EnsureVisible();}
            }
            empty.Text=sharing?"还没有共享文件夹，选择上方的文件夹开始分享。":"还没有映射网络盘，粘贴分享码即可开始。";
            empty.Visible=items.Count==0&&status.Text.Length==0;
            section.Text=(sharing?"本机共享":"我的网络盘")+"   ·   "+items.Count+" 项";
        }catch(Exception e){section.Text="读取列表未完成";Note((lastAction??"")+"  刷新失败："+e.Message,true);}
        Buttons();
    }
    void Copy(int kind){
        var r=Current;
        var t=new Ticket{Host=address.Text.Length==0?Environment.MachineName:address.Text,Share=r.key,User=r.account??""};
        if(kind==0){CopyCode(r,t);return;}string result=t.Path;
        if(kind==2)result="打开「文件资源管理器」，把下一行粘贴到顶部地址栏后按回车。\r\n"+t.Path+"\r\n也可在「网络」中双击 "+Environment.MachineName+"，打开「"+r.key+"」。\r\n"+
           (t.User.Length>0?"访问账号 "+Environment.MachineName+"\\"+t.User:"请向分享方确认账号")+"，密码请单独索取。\r\n需要固定盘符时，右键共享文件夹，选「映射网络驱动器」，勾选登录时重新连接。";
        Clipboard.SetDataObject(result,true,6,80);Note("已复制「"+r.key+"」的"+new[]{"分享码","网络路径","手动访问说明"}[kind]+"，不含密码。");
    }
    Request FormData(string op){
        return new Request{op=op,folder=sharing?folder.Text.Trim().Trim('"'):path.Text.Trim(),name=name.Text.Trim(),user=sharing?account.Text.Trim():user.Text.Trim(),password=sharing?secret.Text:password.Text,create=newAccount.Checked,write=write.Checked,sync=sync.Checked,allow=allow.Checked,discovery=find.Checked,print=print.Checked};
    }
    async void Run(Func<string> work,Action<string> done){
        if(busy)return;
        busy=true;header.Enabled=footer.Enabled=area.Enabled=false;UseWaitCursor=true;
        Note("正在处理，请稍候。需要授权时请查看 Windows 提示。");
        try{var result=await Task.Run(work);area.Enabled=true;done(result);}
        catch(Exception e){lastFailure=FailureTag(e);Note(e.Message,true);}
        finally{header.Enabled=footer.Enabled=area.Enabled=true;busy=false;UseWaitCursor=false;Buttons();if(pending!=null)BeginInvoke((Action)Offer);}
    }
    void Publish(){
        var r=FormData("publish");Ticket.CheckName(r.name);
        if(!Engine.ValidName(r.user)||r.password.Length==0)throw new Exception("请填写分享电脑的本地账号和密码。");
        if(r.create&&confirm.Text!=r.password)throw new Exception("两次输入的新密码不一致。");
        string extra=(r.create?"新建本地账号 "+r.user+"，停止共享后保留。\r\n":"")+(r.allow?"允许专用和域网络中同网段电脑连接共享文件夹（TCP 445）。\r\n":"")+(r.discovery?"开启专用网络发现规则，将发现服务设为自动并启动。\r\n":"")+(r.print?"开启专用网络文件和打印机共享规则。\r\n":"");
        if(!Prepare(r,extra))return;
        Run(()=>Bridge.Ask(r),msg=>{
            lastAction=msg;Note(msg);
            if(store.Checked)try{Bridge.Save(r.user,r.password,true);}catch{Note("共享已创建，但无法记住账号密码。",true);}
            else if(!withSecret.Checked)secret.Clear();
            newAccount.Checked=false;confirm.Clear();
            RefreshProfile();RefreshList(r.name);
        });
    }
    void Map(){
        Bridge.RequireDesktop();
        if(!path.Text.TrimStart().StartsWith(@"\\")){ApplyCode(Ticket.Parse(path.Text));return;}
        var t=Ticket.FromPath(path.Text,user.Text);
        string pw=password.Text,letter=drive.SelectedIndex>0?drive.Text:null;
        bool persist=reconnect.Checked,save=remember.Checked;
        t.Alternate=alternate;
        if(persist&&!save&&pw.Length>0&&!Engine.HasLogin(t)){
            save=Ask("登录后自动重连可能需要密码。是否让 Windows 在这台电脑记住访问密码？选「否」仅继续映射，不保存。");
            remember.Checked=save;
        }
        string note=null;
        Run(()=>{
            if(t.CanOfferAlternate()){
                bool trusted=(bool)Invoke((Func<bool>)(()=>Ask("电脑名暂时连不上。分享码的备用地址 "+t.Alternate+" 可达，名称记录吻合。请向分享方核对地址，确认后才会向此地址发送凭据。使用备用地址吗？")));
                if(!trusted)throw new Exception("已取消备用地址连接。");
                t.Host=t.Alternate;
            }
            return Engine.Map(t,pw,letter,persist,save,out note);
        },id=>{
            password.Clear();lastAction=note??"已映射到 "+id+" 并验证可以列出文件。";Note(lastAction);RefreshList(id);ShowFolder(id+"\\");
        });
    }
    void Open(){
        var row=Current;
        if(sharing&&Path.IsPathRooted(row.path))ShowFolder(row.path);
        else if(sharing)ShowFolder(@"\\"+Environment.MachineName+@"\"+row.key);
        else ShowFolder(row.key+"\\");
    }
    static void ShowFolder(string p){Process.Start(new ProcessStartInfo("explorer.exe","\""+p+"\""){UseShellExecute=true});}
    static void StartRecovery(){
        try{if(Engine.RetryEnabled())Process.Start(new ProcessStartInfo(Application.ExecutablePath,"/retry-owned"){UseShellExecute=false});}catch{}
    }
    void RetrySettings(){
        Bridge.RequireDesktop();
        bool on=Engine.RetryEnabled();
        if(!Ask(on?"登录重试已开启。要关闭本工具的后台重试吗？Windows 原有盘符和重连设置都会保留。":
            "开启登录重试？登录后程序在后台等待网络就绪，并在网络恢复时重试本工具的持久映射。每轮最多六次，之后每五分钟检查。公用网络暂停，不保存密码，不操作原有盘。\r\n\r\n请保持程序位置不变。可再次点此按钮关闭。"))return;
        Engine.SetRetry(!on);if(!on)StartRecovery();Note(on?"已关闭登录重试。":"已开启登录重试。若 Windows 未保存所需凭据，仍可能需要手动登录。");
    }
    void FixNetwork(){NetworkAction(true);}
    void Retry(){
        Bridge.RequireDesktop();
        var row=Current;Run(()=>{Engine.Reconnect(row);return row.key;},id=>{Note("目录可以读取。");RefreshList(id);ShowFolder(id+"\\");});
    }
    bool Ask(string question){return MessageBox.Show(this,question,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
    void Remove(){
        var r=Current;if(r==null||!r.own)return;
        if(!sharing)Bridge.RequireDesktop();
        if(!Ask((sharing?"停止共享将中断他人访问，请先通知对方保存文件。":"确认断开这个网络盘？请先保存文件。")+"\r\n"+r.key+"   "+r.path))return;
        Run(()=>{if(sharing)return Bridge.Ask(new Request{op="stop",name=r.key});Engine.Disconnect(r);return "已断开所选网络盘，原文件和已有凭据保留。";},msg=>{lastAction=msg;Note(msg);RefreshList(null);});
    }
    void Report(string msg){ShowReport(msg,false);}
    void Inspect(){
        var r=FormData(sharing?"inspect":"client");
        if(!sharing&&Current!=null&&r.folder.Length==0){r.folder=Current.path;r.user="";}
        if(sharing&&Current!=null&&folder.Text.Length==0){r.name=Current.key;r.folder=Current.path;}
        Run(()=>sharing?Bridge.Ask(r):Engine.Diagnose(r),m=>ShowReport("当前网络  "+Profile.Label()+"\r\n"+m,true));
    }
    void Details(){
        var r=Current;Run(()=>Bridge.Ask(new Request{op="details",name=r.key}),Report);
    }
    [STAThread]static void Main(string[] args){
        try{
            if(args.Length==1&&args[0]=="/retry-owned"){try{if(Bridge.WaitForDesktop())Engine.LoginRetry();}catch{}return;}
            if(args.Length==3&&args[0]=="/task"){Bridge.Worker(args[1],int.Parse(args[2]));return;}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException+=(s,e)=>MessageBox.Show(e.Exception.Message,"操作未完成");
            var main=new Window();
            if(args.Length==2&&args[0]=="/ready"&&System.Text.RegularExpressions.Regex.IsMatch(args[1],@"^Local\\FolderShare-[a-f0-9]{32}$"))
                main.Shown+=(a,b)=>{try{using(var signal=System.Threading.EventWaitHandle.OpenExisting(args[1]))signal.Set();}catch{}};
            Application.Run(main);
        }catch(Exception e){MessageBox.Show(e.Message,"网络盘助手 1.0.3");}
    }
}
