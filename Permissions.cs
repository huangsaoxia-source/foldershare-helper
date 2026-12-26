using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;

public static partial class Engine {
    // Track only explicit Allow entries of the selected principal.
    static string Key(FileSystemAccessRule rule){
        return (int)rule.FileSystemRights+":"+(int)rule.InheritanceFlags+":"+(int)rule.PropagationFlags;
    }
    static FileSystemAccessRule[] Explicit(DirectorySecurity acl,SecurityIdentifier sid){
        return acl.GetAccessRules(true,false,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
            .Where(a=>a.IdentityReference.Equals(sid)&&a.AccessControlType==AccessControlType.Allow).ToArray();
    }
    static string Snapshot(DirectorySecurity acl,SecurityIdentifier sid){
        return String.Join(";",Explicit(acl,sid).Select(Key).OrderBy(x=>x,StringComparer.Ordinal));
    }
    public static bool CanRestore(string before,string after,string actual){
        if(actual==before)return false;
        if(String.IsNullOrEmpty(after)||actual!=after)throw new Exception("授权已被其他程序调整，保留当前权限，请人工核对。");
        return true;
    }
    static void Grant(string path,SecurityIdentifier sid,bool modify,out string before,out string after){
        var acl=Directory.GetAccessControl(path,AccessControlSections.Access);
        before=Snapshot(acl,sid);
        var rule=new FileSystemAccessRule(sid,modify?FileSystemRights.Modify:FileSystemRights.ReadAndExecute,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow);
        acl.AddAccessRule(rule);
        after=Snapshot(acl,sid);
        if(before==after)throw new Exception("已有授权仍无法访问，请检查上级目录或拒绝规则。");
        Directory.SetAccessControl(path,acl);
    }
    static void UndoGrant(string path,SecurityIdentifier sid,string before,string after){
        var acl=Directory.GetAccessControl(path,AccessControlSections.Access);
        if(!CanRestore(before,after,Snapshot(acl,sid)))return;
        var prior=before.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries);
        var current=Explicit(acl,sid);
        foreach(var rule in current)if(!prior.Contains(Key(rule)))acl.RemoveAccessRuleSpecific(rule);
        foreach(string entry in prior.Except(current.Select(Key))){
            var parts=entry.Split(':').Select(int.Parse).ToArray();
            acl.AddAccessRule(new FileSystemAccessRule(sid,(FileSystemRights)parts[0],(InheritanceFlags)parts[1],(PropagationFlags)parts[2],AccessControlType.Allow));
        }
        if(Snapshot(acl,sid)!=before)throw new Exception("权限记录无法安全恢复，请检查文件夹权限。");
        Directory.SetAccessControl(path,acl);
    }
}
