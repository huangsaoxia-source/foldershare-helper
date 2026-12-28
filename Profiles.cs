using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Threading.Tasks;

[ComImport,Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
interface ProfilesApi {ProfileList GetNetworks(int flags);}
[ComImport,Guid("DCB00003-570F-4A9B-8D69-199FDBA5723B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
interface ProfileList {IntPtr NewEnum();[PreserveSig]int Next(uint count,out ProfileApi item,out uint fetched);}
[ComImport,Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
interface ProfileApi {
 [return:MarshalAs(UnmanagedType.BStr)]string GetName();void SetName(string name);string GetDescription();void SetDescription(string text);
 Guid GetNetworkId();int GetDomainType();IntPtr Connections();void Time(out uint a,out uint b,out uint c,out uint d);
 bool Internet();bool Connected();int Connectivity();int GetCategory();void SetCategory(int value);
}
class Profile {
 internal string name,id;internal int category;internal ProfileApi api;
 public override string ToString(){return name+"  ·  "+(category==0?"公用":category==1?"专用":"公司域");}
 internal static List<Profile> All(){
    var m=(ProfilesApi)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")));
    var list=m.GetNetworks(1);var result=new List<Profile>();ProfileApi p;uint n;
    for(;;){int hr=list.Next(1,out p,out n);if(hr<0)Marshal.ThrowExceptionForHR(hr);if(n!=1)break;
        result.Add(new Profile{api=p,id=p.GetNetworkId().ToString(),name=p.GetName(),category=p.GetCategory()});}
    return result;
 }
 internal static string Label(){
    try{var a=All();return a.Count==0?"没有活动网络":a.Count==1?a[0].ToString():a.Count+" 个网络 · 操作时选择";}catch{return "无法读取网络类型";}
 }
 internal static void Ensure(Request r,Stack<Action> undo){
    if(r.profile=="")throw new Exception("没有选中网络，请重试。");
    var p=All().FirstOrDefault(x=>x.id==r.profile);
    if(p==null||p.category!=r.category)throw new Exception("网络已变化，请重新确认。");
    if(p.category==2){if(r.discovery||r.print||r.op!="publish")throw new Exception("公司域网络由组织管理，未修改。");return;}
    if(p.category==1)return;
    if(p.category!=0||!r.trust)throw new Exception("请先确认当前网络可信。");
    try{p.api.SetCategory(1);}catch{throw new Exception("Windows 不允许切换此网络。请检查管理员授权或组织策略。");}
    undo.Push(()=>{if(p.api.GetCategory()==1)p.api.SetCategory(0);});
    for(int i=0;i<30;i++){
        if(p.api.GetCategory()==1&&All().Any(x=>x.id==r.profile&&x.category==1)){
            dynamic fw=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
            if(((int)fw.CurrentProfileTypes&2)!=0)return;
        }
        Thread.Sleep(250);
    }
    throw new Exception("未能确认专用网络已经生效。");
 }
 public static string Apply(Request r){
    var undo=new Stack<Action>();
    try{Ensure(r,undo);return r.op=="private"?"当前所选网络已设为专用。":Engine.RepairDiscovery();}
    catch(Exception e){while(undo.Count>0)try{undo.Pop()();}catch{throw new Exception(e.Message+" 请手动检查网络类型。");}throw;}
 }
}
partial class Window {
 Label networkLabel;Button edit,visitors;CheckBox withSecret;
 void RefreshProfile(){if(networkLabel!=null)networkLabel.Text=Profile.Label();}
 bool Prepare(Request r,string extra){
    var all=Profile.All();if(all.Count==0)throw new Exception("没有活动网络。");
    var p=all[0];
    if(all.Count>1){
        using(var d=new Form{Text="只选择本次使用的网络",Font=Font,ClientSize=new Size(460,138),StartPosition=FormStartPosition.CenterParent}){
            var c=new ComboBox{Left=20,Top=20,Width=420,DropDownStyle=ComboBoxStyle.DropDownList};c.Items.AddRange(all.ToArray());
            var b=new Button{Text="下一步",Left=310,Top=72,Width=130,Height=42,DialogResult=DialogResult.OK,Enabled=false};
            c.SelectedIndexChanged+=(a,e)=>b.Enabled=c.SelectedIndex>=0;d.Controls.AddRange(new Control[]{c,b});
            if(d.ShowDialog(this)!=DialogResult.OK)return false;p=(Profile)c.SelectedItem;
        }
    }
    r.profile=p.id;r.category=p.category;
    if(p.category==2&&(r.op!="publish"||r.discovery||r.print))throw new Exception("公司域网络由组织管理，不能改成专用。请联系管理员。");
    if(p.category==0){
        if(String.IsNullOrWhiteSpace(p.name))throw new Exception("无法识别要切换的网络。");
        r.trust=Ask("当前网络："+p.name+"（公用）\r\n仅在可信的家庭或办公网络确认。切换为专用后，其他设备可能发现本机并访问已开放的服务。请勿在公共 Wi-Fi 上操作。\r\n"+extra+"\r\n确认切换为专用并继续吗？");return r.trust;
    }
    return extra==""||Ask(p+"\r\n"+extra+"\r\n系统网络设置可能影响其他共享。继续吗？");
 }
 void NetworkAction(bool repair){
    var r=new Request{op=repair?"discover":"private",discovery=repair};
    if(!Prepare(r,repair?"启用专用网络发现规则，设置两项发现服务自动启动。不会重建共享或修改密码。":""))return;
    Run(()=>Bridge.Ask(r),msg=>{RefreshProfile();Note(msg);});
 }
}
