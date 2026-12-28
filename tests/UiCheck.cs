using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Threading;
class UiCheck{
 static Form f;
 static T Get<T>(string name){return (T)f.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);}
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 static void Wait(){for(int i=0;i<8;i++){Application.DoEvents();Thread.Sleep(35);}}
 static void Click(string n){Get<Button>(n).PerformClick();Wait();}
 static void Snap(string filename){
    Wait();using(var b=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){
        using(var g=Graphics.FromImage(b))g.CopyFromScreen(f.PointToScreen(Point.Empty),Point.Empty,b.Size);
        b.Save(filename+".png",System.Drawing.Imaging.ImageFormat.Png);
    }
 }
 [STAThread]static void Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var a=Assembly.LoadFile(Path.GetFullPath(args[0]));
  f=(Form)Activator.CreateInstance(a.GetType("Window"));
  f.Show();Wait();
  Check(Get<Panel>("use").Visible&&!Get<Panel>("pub").Visible,"default tab");
  Check(Get<CheckBox>("reconnect").Checked&&!Get<CheckBox>("remember").Checked,"login options independent");
  Check(Get<TextBox>("password").UseSystemPasswordChar,"password masked");
  Get<TextBox>("path").Text=@"\\OFFICE-PC\设计素材";
  Get<TextBox>("user").Text="设计组";
  f.GetType().GetMethod("Note",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,new object[]{"已映射",false});
  f.GetType().GetMethod("UpdateHint",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,new object[]{"已是最新版本","CNB Raw"});
  Check(Get<Label>("status").Text=="已映射","update feedback isolated");
  Check(Get<Label>("updateStatus").Parent==Get<Panel>("footer"),"version message fixed in footer");
  Check(Get<Button>("updateButton").Parent==Get<Panel>("footer"),"footer action");
  Check(f.Text=="网络盘助手 1.0.4","version 1.0.4");
  f.GetType().GetMethod("ClearNote",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,null);
  Get<Label>("empty").Visible=false;
  Get<Label>("section").Text="我的网络盘   ·   1 项";
  Get<ListView>("rows").Items.Add(new ListViewItem(new[]{"Z:",@"\\OFFICE-PC\设计素材","可读取","是","本工具"}));
  Check(Get<Button>("settings").Visible&&Get<Button>("settings").Parent==Get<Panel>("footer"),"settings fixed in footer");
  Get<Button>("updateButton").Text="检查更新";
  Check(Get<Button>("inspectButton").Text=="网络诊断","diagnostics visible");
  Snap("client");
  Click("tabPub");Check(Application.OpenForms.Count==1&&Get<Panel>("pub").Visible,"one window");
  Check(!Get<TextBox>("account").Enabled,"account waits for folder");
  Check(Get<Panel>("start").Visible&&!Get<Panel>("fields").Visible,"select folder first");
  Get<Label>("empty").Visible=false;
  Get<Label>("section").Text="本机共享   ·   2 项";
  f.GetType().GetMethod("ClearNote",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,null);
  Get<Label>("empty").Visible=false;
  var list=Get<ListView>("rows");list.Items.Clear();
  var typ=a.GetType("Item");
  var own=Activator.CreateInstance(typ);typ.GetField("key").SetValue(own,"设计素材");
  typ.GetField("own").SetValue(own,true);typ.GetField("state").SetValue(own,"已发布");
  var row=new ListViewItem(new[]{"设计素材",@"D:\设计素材","只读","本工具","已发布"}){Tag=own};
  list.Items.Add(row);
  var external=Activator.CreateInstance(typ);typ.GetField("state").SetValue(external,"已发布");
  var ext=new ListViewItem(new[]{"公共资料",@"D:\公共资料","查看详情","原有 · 保护","已发布"}){Tag=external};
  list.Items.Add(ext);ext.Selected=true;Wait();
  Check(!Get<Button>("drop").Enabled&&!Get<Button>("edit").Enabled&&!Get<CheckBox>("withSecret").Enabled,"external protected");
  row.Selected=true;Wait();
  Check(Get<Button>("more").Enabled&&Get<Button>("copy").Enabled,"selected copy and menu");
  Snap("welcome");
  Click("more");var menu=Get<ContextMenuStrip>("actions");
  Check(menu.Visible&&menu.Items[5].Available,"managed menu includes stop");
  menu.Close();ext.Selected=true;Wait();Click("more");
  Check(!menu.Items[5].Available&&!menu.Items[4].Available&&menu.Items[0].Available,"external menu read only");
  menu.Close();row.Selected=true;Wait();
  Click("settings");Check(Get<Panel>("advanced").Visible&&Get<Button>("autoRetry").Visible&&Get<Button>("fixNetwork").Visible,"settings navigation");
  Click("back");Check(row.Selected&&Get<Panel>("start").Visible,"selection retained after settings");
  Get<TextBox>("folder").Text=@"D:\设计素材";
  Check(Get<TextBox>("account").Enabled,"account enabled after folder");
  Check(!Get<CheckBox>("newAccount").Checked&&!Get<CheckBox>("store").Checked,"no create or save by default");
  Get<TextBox>("account").Text="设计组";Get<TextBox>("name").Text="设计素材";
  Get<Label>("section").Text="本机共享   ·   0 项";
  f.GetType().GetMethod("ClearNote",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,null);
  Get<Label>("empty").Visible=false;
  Get<Label>("section").Text="本机共享   ·   1 项";
  list.Items.Clear();list.Items.Add(row);row.Selected=false;Wait();
  Check(Get<Panel>("fields").Visible&&!Get<Panel>("start").Visible,"share credentials on demand");
  Check(!Get<CheckBox>("withSecret").Checked,"password sharing opt-in");
  Check(!Get<Button>("edit").Enabled,"no edit without owned selection");
  Get<Button>("updateButton").Text="检查更新";
  Get<TextBox>("secret").Text="dummy-demo";row.Selected=true;Wait();
  Check(!Get<Panel>("area").VerticalScroll.Visible&&Get<Panel>("tools").Bottom<=Get<Panel>("area").Height,"no main scrollbar");
  Snap("share");
  row.Selected=false;Wait();
  Get<TextBox>("secret").Text="placeholder";Get<TextBox>("account").Text="测试用户";Check(Get<TextBox>("secret").Text=="","clear password on account change");Get<TextBox>("account").Text="设计组";
  Check(Get<TextBox>("secret").UseSystemPasswordChar,"sharing password masked");
  Check(!Get<CheckBox>("allow").Checked&&!Get<CheckBox>("find").Checked&&!Get<CheckBox>("print").Checked,"network modifications opt-in");
  Check(Get<ComboBox>("drive").Parent==Get<Panel>("use"),"inline drive selection");
  Get<CheckBox>("newAccount").Checked=true;Check(Get<TextBox>("confirm").Visible,"confirm only on creation");
  Get<CheckBox>("newAccount").Checked=false;Check(!Get<TextBox>("confirm").Visible,"hide confirm");
  Click("fold");Check(Get<Panel>("footer").Bottom==f.ClientSize.Height,"fixed footer when expanded");Check(Get<Panel>("advanced").Visible,"expand");
  Check(Get<CheckBox>("sync").Checked&&Get<CheckBox>("find").Text.Contains("找到这台电脑"),"plain sharing options");
  Get<ComboBox>("address").Items.Clear();Get<ComboBox>("address").Items.Add("OFFICE-PC");Get<ComboBox>("address").SelectedIndex=0;
  Get<Label>("networkLabel").Text="办公网络  ·  专用";
  Check(!Get<Panel>("area").VerticalScroll.Visible,"no settings scrollbar");
  Snap("advanced");Click("back");
  Check(Get<Label>("updateStatus").Parent==Get<Panel>("footer"),"settings does not move update status");
  Check(Get<Panel>("tools").Visible&&!Get<Panel>("advanced").Visible,"settings back restores list");
  Check(Get<TextBox>("folder").Text==@"D:\设计素材","preserve folder");
  Click("settings");
  Click("tabUse");Check(Get<TextBox>("user").Text=="设计组","preserve client input");
  Click("tabPub");Check(Get<TextBox>("account").Text=="设计组","preserve host input");
  Check(!Get<Button>("drop").Enabled,"no destructive action without selection");
  var info=a.GetType("ReleaseInfo");
  object r=Activator.CreateInstance(info);
  info.GetField("Version").SetValue(r,new Version("1.0.5"));
  info.GetField("Source").SetValue(r,"https://cnb.cool/");
  info.GetField("Notes").SetValue(r,"演示更新说明（仅作界面示例）\r\n\r\n• 改进文件夹选择体验\r\n• 优化连接提示\r\n• 保留原有共享与映射");
  info.GetField("Date").SetValue(r,"2026-12-28");
  bool inspected=false;
  var tick=new System.Windows.Forms.Timer{Interval=450};
  tick.Tick+=(s,e)=>{
    tick.Stop();
    var dlg=Application.OpenForms[Application.OpenForms.Count-1];
    bool details=false;
    foreach(Control n in dlg.Controls)if(n.Text.Contains("演示更新说明"))details=true;
    Check(dlg!=f&&details,"detailed release dialog");
    using(var img=new Bitmap(dlg.ClientSize.Width,dlg.ClientSize.Height)){
        using(var g=Graphics.FromImage(img))g.CopyFromScreen(dlg.PointToScreen(Point.Empty),Point.Empty,img.Size);
        img.Save("update.png",System.Drawing.Imaging.ImageFormat.Png);
    }
    inspected=true;
    foreach(Control n in dlg.Controls)if(n.Text=="稍后再说"){((Button)n).PerformClick();break;}
  };
  tick.Start();
  f.GetType().GetField("pending",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(f,r);
  f.GetType().GetMethod("Offer",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,null);
  Check(inspected&&Application.OpenForms.Count==1&&f.Visible,"decline leaves application open");
  f.Close();
 }
}
