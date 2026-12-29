using System;
class RegistrationTests{
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 static void Main(){
    string n=Guid.NewGuid().ToString("N");
    var r=new Item{key=n,path=System.IO.Path.GetTempPath(),state="已发布"};
    try{
        Registration.Save(r,"demo","");
        Registration.Attach(r);
        Check(r.registered&&!r.own&&r.account=="demo","registered but protected");
        Check(Registration.Load(r,true)=="","no password default");
        bool blocked=false;
        try{Registration.Save(r,"other","bad");}catch{blocked=true;}
        Check(blocked&&Registration.Load(r,false)=="demo","no overwrite");
        Registration.Forget(r);
        Registration.Save(r,"demo","dummy-value");
        Check(Registration.Load(r,true)=="dummy-value","opt in roundtrip");
        var other=new Item{key=n,path=r.path+"other",state="已发布"};
        Check(Registration.Load(other,false)=="","path isolation");
        other.path=r.path;other.key=n+"b";
        Check(Registration.Load(other,false)=="","share isolation");
        Registration.Forget(r);
        Check(Registration.Load(r,false)=="","remove only registration");
    }finally{Registration.Forget(r);}
 }
}
