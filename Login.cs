using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
internal static class Login{
    [StructLayout(LayoutKind.Sequential)]
    struct Attributes{public uint length;public IntPtr root,name;public uint attributes;public IntPtr security,quality;}
    [StructLayout(LayoutKind.Sequential)]
    struct Text{public ushort length,capacity;public IntPtr data;}
    [DllImport("advapi32.dll")]static extern uint LsaOpenPolicy(IntPtr sys,ref Attributes attr,uint access,out IntPtr policy);
    [DllImport("advapi32.dll")]static extern uint LsaClose(IntPtr policy);
    [DllImport("advapi32.dll")]static extern uint LsaNtStatusToWinError(uint status);
    [DllImport("advapi32.dll")]static extern uint LsaAddAccountRights(IntPtr policy,byte[] sid,[In]Text[] rights,uint count);
    [DllImport("advapi32.dll")]static extern uint LsaRemoveAccountRights(IntPtr policy,byte[] sid,byte all,[In]Text[] rights,uint count);
    static void Verify(uint status){if(status!=0)throw new Win32Exception((int)LsaNtStatusToWinError(status));}
    public static void DenyDesktop(SecurityIdentifier sid,bool add){
        var attr=new Attributes{length=(uint)Marshal.SizeOf(typeof(Attributes))};
        var bytes=new byte[sid.BinaryLength];sid.GetBinaryForm(bytes,0);
        var values=new[]{"SeDenyInteractiveLogonRight","SeDenyRemoteInteractiveLogonRight"};
        var rights=new Text[values.Length];
        IntPtr policy;
        Verify(LsaOpenPolicy(IntPtr.Zero,ref attr,0x810,out policy));
        try{
            for(int i=0;i<values.Length;i++){
                rights[i].length=(ushort)(values[i].Length*2);
                rights[i].capacity=(ushort)(rights[i].length+2);
                rights[i].data=Marshal.StringToHGlobalUni(values[i]);
            }
            if(add)Verify(LsaAddAccountRights(policy,bytes,rights,2));
            else{
                uint status=LsaRemoveAccountRights(policy,bytes,0,rights,2);
                if(status!=0xc0000034)Verify(status);
            }
        }finally{foreach(var x in rights)if(x.data!=IntPtr.Zero)Marshal.FreeHGlobal(x.data);LsaClose(policy);}
    }
}
