using System;
using System.Text;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Reflection;
public class Channel{
    public const string Config="update.ini",Exe="网络盘助手.exe",Guide="使用教程.html";
    public static string Current {get{return Assembly.GetExecutingAssembly().GetName().Version.ToString(3);}}
    public string Github,Cnb,Key;
    public static Channel Official(){
        return new Channel{
            Github="https://github.com/huangsaoxia-source/foldershare-helper",
            Cnb="https://cnb.cool/huangshaoxia/foldershare-helper",
            Key="BgIAAACkAABSU0ExAAwAAAEAAQApYiIR3x6imcfv4K9xpl0kP2eF4E0wwCZYXeImbySTm2Us7D9ATgKhTCXpg2hiu9UvBqDW+sLpMBVWfMOQTFrkdw+Rj3OtaTAUXls+iEezSarcwM/dWqSjR6U4GVpGqASiwaqewTj59OOn+9pB0qKoFZVfQ2nImzGsHTihvPfFvWciKeW0S6hCj9jrsfjY2gatE9yjDKo4V/XcuKuQ2mnHzcv3Ec8TSjhQnfFXSVFjmNntysSsuaGz3eu88Kb/7ALAG+CigWYh85xNTzerk4so1ddyaYFGnN7u9aENnvGAT8wMB/D/rSywQny1N56zQIC2ZTqk+fnJhZ643H1i56lMJSgQLaOn6LgXnLJiAo0rvir3tT3lRRxOcSIPtOz+qKp1rksKo1i4B9Q3amc2aligVn1ozBVxzzj1ycJyhriTQkq4dTZmaj+JJNla52l0g/Bcd57bPeu6njjt6cDrCSI3Nfxi1sv1dkn6IajdxdOeLifMoBObk7tX/IlPJl2o7Ls="
        };
    }
    public string Settings(){return "GitHub="+Github+"\r\nCNB="+Cnb+"\r\nPublicKey="+Key+"\r\n";}
    public static Channel Read(string input){
        var c=new Channel();
        foreach(var l in input.Split('\n')){
            string line=l.Trim();
            if(line.StartsWith("GitHub="))c.Github=line.Substring(7);
            if(line.StartsWith("CNB="))c.Cnb=line.Substring(4);
            if(line.StartsWith("PublicKey="))c.Key=line.Substring(10);
        }
        if(String.IsNullOrEmpty(c.Key)||c.Key.Length>2048)throw new Exception("缺少发布公钥，请索取正式发布包。");
        c.Sources();return c;
    }
    static string Repo(string value,string domain){
        string s=value.Trim().TrimEnd('/');
        if(s.StartsWith("https://"+domain+"/",StringComparison.OrdinalIgnoreCase))s=s.Substring(domain.Length+9);
        if(s.EndsWith(".git"))s=s.Substring(0,s.Length-4);
        string[] a=s.Split('/');
        if(a.Length<2||(domain=="github.com"&&a.Length!=2)||a.Any(x=>!Regex.IsMatch(x,@"\A[A-Za-z0-9_.-]+\z")||x=="."||x==".."))
            throw new Exception("请填写 "+domain+" 上的完整仓库主页地址，不含分支、参数或登录信息。");
        return s;
    }
    public string[] Sources(){
        var urls=new List<string>();
        if(!String.IsNullOrWhiteSpace(Cnb))urls.Add("https://cnb.cool/"+Repo(Cnb,"cnb.cool")+"/-/git/raw/main/updates/");
        if(!String.IsNullOrWhiteSpace(Github))urls.Add("https://raw.githubusercontent.com/"+Repo(Github,"github.com")+"/main/updates/");
        if(urls.Count==0)throw new Exception("请至少配置一个更新仓库。");
        return urls.ToArray();
    }
    public static string Hash(byte[] data){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(data)).Replace("-","").ToLowerInvariant();}
    public static RSACryptoServiceProvider Rsa(){
        var rsa=new RSACryptoServiceProvider(3072,new CspParameters(24));rsa.PersistKeyInCsp=false;return rsa;
    }
    public static byte[] Create(byte[] exe,byte[] guide,string config){
        using(var s=new MemoryStream()){
            using(var z=new ZipArchive(s,ZipArchiveMode.Create,true,Encoding.UTF8)){
                Add(z,Exe,exe);Add(z,Guide,guide);Add(z,Config,Encoding.UTF8.GetBytes(config));
            }
            return s.ToArray();
        }
    }
    static void Add(ZipArchive z,string name,byte[] b){using(var d=z.CreateEntry(name).Open())d.Write(b,0,b.Length);}
    public static byte[][] Unpack(byte[] data){
        using(var z=new ZipArchive(new MemoryStream(data),ZipArchiveMode.Read,false,Encoding.UTF8)){
            if(z.Entries.Count!=3)throw new Exception("更新包目录不正确。");
            return new[]{Exe,Guide,Config}.Select(name=>{
                var e=z.GetEntry(name);
                if(e==null||e.Length<1||e.Length>16777216)throw new Exception("更新包缺少文件或大小异常。");
                using(var stream=e.Open()){
                    var bytes=new BinaryReader(stream).ReadBytes((int)e.Length);
                    if(bytes.Length!=e.Length||stream.ReadByte()!=-1)throw new Exception("更新包不完整。");
                    return bytes;
                }
            }).ToArray();
        }
    }
}
public class ReleaseInfo{
    public Version Version;public string Notes,Date,Hash,Source;
    public string Filename{get{return "FolderShare-"+Version+".zip";}}
    public static string Sign(RSACryptoServiceProvider key,string version,string notes,byte[] zip){
        var body=Encoding.UTF8.GetBytes("FolderShare-v1\n"+version+"\n"+DateTime.UtcNow.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+"\n"+Channel.Hash(zip)+"\n"+notes.Trim());
        return Convert.ToBase64String(body)+"."+Convert.ToBase64String(key.SignData(body,"SHA256"));
    }
    public static ReleaseInfo Verify(string content,string publicKey,string source){
        var pair=content.Trim().Split('.');
        if(pair.Length!=2||content.Length>65536)throw new Exception("未找到有效发布清单。");
        var body=Convert.FromBase64String(pair[0]);
        using(var key=Channel.Rsa()){
            key.ImportCspBlob(Convert.FromBase64String(publicKey));
            if(!key.PublicOnly||key.KeySize<2048||!key.VerifyData(body,"SHA256",Convert.FromBase64String(pair[1])))throw new Exception("发布签名无效，已拒绝更新。");
        }
        var a=Encoding.UTF8.GetString(body).Split(new[]{'\n'},5);
        if(a.Length!=5||a[0]!="FolderShare-v1"||!Regex.IsMatch(a[1],@"\A[0-9]+\.[0-9]+\.[0-9]+\z")||!Regex.IsMatch(a[3],"^[a-f0-9]{64}$")||String.IsNullOrWhiteSpace(a[4]))throw new Exception("发布信息不完整。");
        DateTime.ParseExact(a[2],"yyyy-MM-dd",CultureInfo.InvariantCulture);
        return new ReleaseInfo{Version=new Version(a[1]),Notes=a[4],Date=a[2],Hash=a[3],Source=source};
    }
    public byte[][] Check(byte[] package){
        if(Channel.Hash(package)!=Hash)throw new Exception("更新包校验失败，已停止安装。");
        return Channel.Unpack(package);
    }
}
