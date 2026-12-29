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
    Panel start,fields;
    Button settings,back,more;
    Label retryLabel;
    ContextMenuStrip actions;
    Label settingMessage;bool manualEntry;Label actionHint;Button cancelDraft;
    void SettingsNote(string message){settingMessage.Text=message;settingMessage.Visible=true;}

    bool laying;
    void Heading(string title,int x,int y,int w){
        var label=L(title,x,y,w,34,true);label.Font=new Font(Font.FontFamily,12,FontStyle.Bold);
    }
    void LayoutShell(){
        if(!ready||laying)return;laying=true;
        try{
            int h=area.ClientSize.Height;
            int x=Math.Max(9,(area.ClientSize.Width-774)/2)+area.AutoScrollPosition.X;
            int y=area.AutoScrollPosition.Y;
            int top=sharing?(start.Visible?226:290):282;
            if(expanded){
                int full=Math.Max(548,h-24);
                advanced.SetBounds(x,12+y,774,full);
                area.AutoScrollMinSize=new Size(792,full+24);
            }else{
                var box=sharing?pub:use;
                box.SetBounds(x,y+12,774,top);
                int extra=status.Text.Length==0?0:41;
                int height=Math.Max(212+extra,h-top-36);
                tools.SetBounds(x,box.Bottom+12,774,height);
                rows.Height=height-116-extra;status.Top=rows.Bottom+1;
                empty.Top=rows.Top+Math.Max(24,(rows.Height-20)/2);
                more.Top=open.Top=retry.Top=drop.Top=copy.Top=height-51;
                withSecret.Top=height-47;
                area.AutoScrollMinSize=new Size(792,top+height+36);
            }
        }finally{laying=false;}
    }
    void UpdateRetryLabel(){
        try{retryLabel.Text=Engine.RetryEnabled()?"已开启 · 登录和网络恢复时自动重试":"未开启 · 仅由 Windows 在登录时重连";}catch{retryLabel.Text="无法读取登录重试设置";}
    }
    void Settings(bool show){
        if(busy)return;
        if(!show)ClearNote();
        expanded=show;
        if(show){RefreshProfile();UpdateRetryLabel();settingMessage.BackColor=Pale;}
        Relayout();if(show)back.Focus();
    }
    void MenuEntry(string text,Button button,Action click){
        var a=actions.Items.Add(text);
        a.Click+=(s,e)=>{try{if(button.Enabled)click();}catch(Exception ex){Note(ex.Message,true);}};
        a.Tag=button;
    }
    void ShowMore(){
        foreach(ToolStripItem item in actions.Items){
            var b=item.Tag as Button;
            if(b!=null){item.Enabled=b.Enabled;item.Available=b.Enabled;}
        }
        actions.Show(more,new Point(0,0),ToolStripDropDownDirection.AboveRight);
    }
    void FitColumns(){
        if(rows.Columns.Count!=5)return;
        int other=rows.Columns.Cast<ColumnHeader>().Where(c=>c.Index!=1).Sum(c=>c.Width);
        int size=Math.Max(130,rows.ClientSize.Width-other-1);
        if(rows.Columns[1].Width!=size)rows.Columns[1].Width=size;
    }
    void DrawList(){
        rows.OwnerDraw=true;
        rows.ShowItemToolTips=true;
        rows.SizeChanged+=(a,b)=>FitColumns();
        rows.DrawColumnHeader+=(s,e)=>{
            using(var bg=new SolidBrush(Color.FromArgb(239,245,246)))e.Graphics.FillRectangle(bg,e.Bounds);
            var rect=e.Bounds;rect.X+=5;
            TextRenderer.DrawText(e.Graphics,e.Header.Text,Font,rect,Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
        };
        rows.DrawItem+=(s,e)=>{if(rows.View!=View.Details)e.DrawDefault=true;};
        rows.DrawSubItem+=(s,e)=>{
            Rectangle rc=e.Bounds;bool selected=e.Item.Selected;
            var color=selected?Pale:Color.White;
            using(var bg=new SolidBrush(color))e.Graphics.FillRectangle(bg,rc);
            if(e.ColumnIndex==0&&selected)using(var pen=new SolidBrush(Teal))e.Graphics.FillRectangle(pen,rc.Left,rc.Top,3,rc.Height);
            if(e.ColumnIndex==0&&sharing){
                using(var fill=new SolidBrush(Color.FromArgb(224,159,49)))e.Graphics.FillRectangle(fill,rc.Left+9,rc.Top+9,8,6);
                using(var fill=new SolidBrush(Color.FromArgb(247,189,73)))e.Graphics.FillRectangle(fill,rc.Left+9,rc.Top+12,17,11);
                rc.X+=23;rc.Width-=23;
            }
            var fg=e.ColumnIndex==4?Muted:Ink;
            if(e.ColumnIndex==(sharing?4:2))fg=e.SubItem.Text=="已发布"||e.SubItem.Text=="可读取"?Teal:e.SubItem.Text=="未试读"||e.SubItem.Text=="检查中"?Muted:Color.Firebrick;
            rc.Inflate(-5,0);
            TextRenderer.DrawText(e.Graphics,e.SubItem.Text,Font,rc,fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
        };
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
        try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{} Text="网络盘助手 1.0.6";Font=new Font("Microsoft YaHei UI",10);ForeColor=Ink;BackColor=Color.FromArgb(240,244,247);
        StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.None;
        ClientSize=new Size(822,688);MinimumSize=new Size(660,495);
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
        L("v1.0.6",22,9,58,30,true).ForeColor=Teal;
        updateStatus=L("就绪",82,9,footer.Width-490,30);
        updateStatus.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
        settings=B("设置",footer.Width-392,6,78,()=>Settings(!expanded));
        inspectButton=B("网络诊断",footer.Width-314,6,96,Inspect);
        guideButton=B("使用教程",footer.Width-216,6,96,Guide);
        updateButton=B("检查更新",footer.Width-118,6,98,()=>CheckUpdate(true));
        foreach(var b in new[]{settings,inspectButton,guideButton,updateButton})BottomLink(b);
        settings.ForeColor=Teal;settings.Font=new Font(Font,FontStyle.Bold);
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
        Heading("连接网络盘",20,9,300);
        L("粘贴分享码，或直接输入网络路径",392,11,362).TextAlign=ContentAlignment.MiddleRight;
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
        Heading("新建共享",22,10,215);
        fold=B("共享设置",624,10,128,()=>Settings(true),false,34);
        fold.BackColor=Color.White;fold.ForeColor=Teal;
        start=Put(new Panel{BackColor=Color.FromArgb(242,249,248)},22,54,730,149);
        start.Paint+=(s,e)=>{
            using(var line=new Pen(Color.FromArgb(164,206,198),1)){
                line.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
                e.Graphics.DrawRectangle(line,0,0,start.Width-1,start.Height-1);
            }
            using(var fill=new SolidBrush(Color.FromArgb(248,185,65))){
                e.Graphics.FillRectangle(fill,41,52,24,16);
                e.Graphics.FillRectangle(fill,41,59,56,35);
            }
            using(var fill=new SolidBrush(Color.FromArgb(255,212,109)))e.Graphics.FillPolygon(fill,new[]{new Point(47,66),new Point(103,66),new Point(97,94),new Point(41,94)});
        };
        target=start;
        Heading("选择一个文件夹",126,35,345);
        L("也可以把文件夹直接拖到这里",126,75,350);
        B("选择文件夹",521,39,174,Browse,true,44);
        var manual=B("手动输入路径",521,88,174,()=>{manualEntry=true;AccountReady();folder.Focus();},false,31);
        manual.BackColor=start.BackColor;manual.ForeColor=Teal;
        target=pub;
        cancelDraft=B("重新选择",490,10,118,()=>{manualEntry=false;folder.Clear();AccountReady();ClearNote();},false,34);
        cancelDraft.BackColor=Color.White;cancelDraft.ForeColor=Muted;
        fields=Put(new Panel{Visible=false,BackColor=Color.White},0,49,774,235);
        target=fields;
        L("共享文件夹",22,0,230,26,true);L("共享名称",529,0,216,26,true);
        folder=Box(22,31,366);B("选择文件夹",398,26,118,Browse,false,34);
        name=Box(529,31,221);
        folder.AllowDrop=true;pub.AllowDrop=true;
        foreach(Control c in new Control[]{folder,pub,start,fields}.Concat(start.Controls.Cast<Control>())){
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
        write=Flag("允许修改和删除文件（默认只读）",20,187,366);
        shareBtn=B("开启共享",532,180,219,Publish,true,44);
        shareBtn.Font=new Font(Font,FontStyle.Bold);
        target=tools;
        withSecret=Flag("分享码包含密码",407,187,171);
        try{withSecret.Checked=Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\FolderShare6","IncludePassword",0))==1;}catch{}
        withSecret.CheckedChanged+=(a,b)=>Buttons();
        withSecret.Click+=(s,e)=>{
            try{
                bool keep=withSecret.Checked&&Ask("以后也默认勾选「分享码包含密码」吗？只记住选项，不保存密码。选「否」仅本次开启。每次复制仍需确认。");
                Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Software\FolderShare6","IncludePassword",keep?1:0);
            }catch{Note("无法保存分享码偏好。",true);}
        };
        tips.SetToolTip(withSecret,"默认关闭。含密码的分享码可以还原密码，请只私发给可信的人。");
        copy=B("复制分享码",586,188,168,()=>Copy(0),true,37);
        unc=new Button();how=new Button();
        target=area;
        advanced=Put(new Panel{BackColor=Color.White,Visible=false},24,12,774,548);
        target=advanced;
        Heading("设置",24,12,210);
        back=B("返回"+(sharing?"分享":"使用"),616,12,134,()=>Settings(false),true,36);
        var sub=L("网络与重连",24,56,726,34,true);sub.BackColor=Color.FromArgb(241,246,248);sub.Padding=new Padding(10,0,0,0);
        networkLabel=L("",24,97,356,35,true);
        B("切换为专用",403,97,155,()=>NetworkAction(false),false,34);
        fixNetwork=B("修复网络发现",570,97,180,FixNetwork,false,34);
        retryLabel=L("",24,139,522,34);
        autoRetry=B("登录重试设置",570,139,180,()=>{RetrySettings();UpdateRetryLabel();},false,34);
        tips.SetToolTip(fixNetwork,"检查并开启本机专用网络的发现服务与规则");tips.SetToolTip(autoRetry,"开启或关闭后台重连");
        var heading=L("新建共享选项",24,189,726,38,true);heading.BackColor=Color.FromArgb(241,246,248);heading.Padding=new Padding(10,0,0,0);
        var recommended=B("使用推荐设置",586,192,159,()=>{sync.Checked=true;find.Checked=true;print.Checked=allow.Checked=false;write.Checked=false;SettingsNote("已选只读和网络发现，开启共享时生效。");},false,31);
        recommended.BackColor=Pale;recommended.ForeColor=Teal;recommended.BringToFront();
        sync=Flag("按需补齐文件夹权限",24,237,293,true);
        L("只有账号权限不足时才补齐，建议保留。",330,237,420);
        find=Flag("让别人在「网络」里找到这台电脑",24,274,305);
        L("开启网络发现，已有共享请用上方的修复按钮。",330,274,420);
        allow=Flag("允许同网段电脑连接共享文件夹",24,311,300);
        L("共享路径也连不上时再考虑，会影响其他共享。",330,311,420);
        print=Flag("启用文件和打印机共享规则",24,348,294);
        L("通常无需开启，会放行更多防火墙规则。",330,348,420);
        L("分享码与复制路径使用的地址",24,394,285);
        address=Combo(330,394,245);
        L("建议使用电脑名",594,394,155);
        address.Items.Add(Environment.MachineName);address.SelectedIndex=0;
        try{foreach(var ip in Engine.Addresses().Skip(1))address.Items.Add(ip);}catch{}
        L("勾选项仅用于本次打开软件期间新建的共享。网络发现和防火墙规则会影响整台电脑。",24,440,726,38);
        settingMessage=L("",24,485,726,52);settingMessage.Padding=new Padding(8,0,8,0);settingMessage.BackColor=Pale;settingMessage.Visible=false;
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
        cancelDraft.Visible=ready||manualEntry;
        start.Visible=!ready&&!manualEntry;fields.Visible=ready||manualEntry;
        LayoutShell();
        foreach(Control c in new Control[]{name,account,secret,confirm,newAccount,store,write,shareBtn})c.Enabled=ready;
        shareBtn.BackColor=ready?Teal:Color.FromArgb(228,236,238);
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
        section.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        actionHint=L("",290,10,366,31);actionHint.TextAlign=ContentAlignment.MiddleRight;
        refresh=B("刷新",670,9,84,()=>RefreshList(null),false,30);refresh.BackColor=Color.White;refresh.ForeColor=Teal;
        rows=Put(new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.None,HeaderStyle=ColumnHeaderStyle.Nonclickable},20,51,734,119);
        rows.SmallImageList=new ImageList{ImageSize=new Size(1,30)};
        empty=L("",42,93,686,40);empty.TextAlign=ContentAlignment.MiddleCenter;empty.BackColor=Color.White;empty.BringToFront();
        status=L("",20,175,734,40);status.Padding=new Padding(10,2,10,2);status.BackColor=Pale;status.Visible=false;
        rows.SelectedIndexChanged+=(s,e)=>Buttons();
        rows.DoubleClick+=(s,e)=>{if(open.Enabled)open.PerformClick();};
        open=B("打开文件夹",20,183,132,Open);
        retry=B("重新连接",167,183,130,Retry);
        drop=B("断开网络盘",590,183,163,Remove);drop.ForeColor=Color.Firebrick;
        details=new Button();edit=new Button();visitors=new Button();
        more=B("更多操作  ▾",163,183,123,ShowMore);
        actions=new ContextMenuStrip{Font=Font,ShowImageMargin=false};
        MenuEntry("复制网络路径",unc,()=>Copy(1));
        MenuEntry("复制手动说明",how,()=>Copy(2));
        MenuEntry("查看权限与路径",details,Details);
        MenuEntry("访问用户",visitors,()=>{var r=Current;Run(()=>Bridge.Ask(new Request{op="files",name=r.key}),Report);});
        MenuEntry("修改共享",edit,Manage);
        MenuEntry("停止共享…",drop,Remove);
        actions.Items[actions.Items.Count-1].ForeColor=Color.Firebrick;
        MenuEntry("接管已有共享…",adopt,()=>Register(false));
        MenuEntry("取消接管…",forget,()=>Register(true));
        rows.KeyDown+=(a,e)=>{if(sharing&&e.KeyCode==Keys.Apps&&more.Enabled)ShowMore();};
        DrawList();
        Disposed+=(a,e)=>{actions.Dispose();foreach(var b in new[]{details,edit,visitors,unc,how,adopt,forget})b.Dispose();};
    }
    void Relayout(){
        area.AutoScrollPosition=Point.Empty;
        area.AutoScrollMinSize=Size.Empty;
        advanced.Visible=expanded;tools.Visible=!expanded;
        use.Visible=!sharing&&!expanded;pub.Visible=sharing&&!expanded;
        settings.Text=expanded?"返回":"设置";
        back.Text=sharing?"返回分享":"返回使用";
        if(expanded){settingMessage.Visible=false;advanced.BringToFront();}
        LayoutShell();
    }
    void Switch(bool tab){
        if(busy)return;if(expanded&&sharing==tab){Settings(false);return;}expanded=false;sharing=tab;lastAction=null;
        Navigation(tabUse,!tab);Navigation(tabPub,tab);indicator.Left=(tab?tabPub:tabUse).Left+15;
        copy.Visible=withSecret.Visible=more.Visible=tab;
        drop.Visible=retry.Visible=!tab;
        rows.Items.Clear();rows.Columns.Clear();
        string[] labels=tab?new[]{"共享名称","本地路径","权限","来源","状态"}:new[]{"盘符","网络路径","状态","重连","来源"};
        int[] widths=tab?new[]{155,246,91,127,91}:new[]{58,317,121,71,143};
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
        adopt.Enabled=sharing&&live&&!r.own&&!r.registered;
        forget.Enabled=sharing&&live&&!r.own&&r.registered;
        open.Enabled=live;drop.Enabled=r!=null&&r.own;
        edit.Enabled=sharing&&live&&r.own;visitors.Enabled=sharing&&live;details.Enabled=sharing&&live;retry.Enabled=!sharing&&r!=null;
        more.Enabled=copy.Enabled=unc.Enabled=how.Enabled=sharing&&live;
        actionHint.Text=r==null?"选中一行后可操作":!r.own?(sharing?(r.registered?"已接管 · 仅分享，不能修改或停止":"更多操作 → 接管已有共享"):"原有映射受保护"):sharing?"已选中「"+r.key+"」":"已选中 "+r.key;
        withSecret.Enabled=sharing&&live;
        copy.BackColor=copy.Enabled?Teal:Color.FromArgb(232,239,241);
        if(sharing)copy.Text=withSecret.Enabled&&withSecret.Checked?(r.own||r.registered?"复制分享码和密码":"输入账号并复制"):"复制分享码";
    }
    void ClearNote(){
        status.Text="";status.Visible=false;LayoutShell();
        empty.Visible=rows.Items.Count==0;
    }
    void Note(string text,bool bad=false){
        if(expanded){SettingsNote(text);settingMessage.BackColor=bad?Color.MistyRose:Pale;return;}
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
                if(sharing)Registration.Attach(r);
                var row=new ListViewItem(r.Cells(sharing)){Tag=r,ToolTipText=r.path};
                rows.Items.Add(row);if(!sharing)VerifyRow(row,r);if(r.key==select){row.Selected=true;row.EnsureVisible();}
            }
            FitColumns();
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
        }catch(Exception e){MessageBox.Show(e.Message,"网络盘助手 1.0.6");}
    }
}
