using System.Runtime.InteropServices;
public static class DiskNative {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct Resource {
        public int scope, type, display, usage;
        public string local, remote, comment, provider;
    }
    [DllImport("mpr.dll", CharSet=CharSet.Unicode)]
    static extern int WNetAddConnection2(ref Resource resource,string password,string user,int flags);
    [DllImport("mpr.dll", CharSet=CharSet.Unicode)]
    public static extern int WNetCancelConnection2(string local,int flags,bool force);
    public static int Map(string drive,string path,string user,string password,int flags){
        Resource r=new Resource { type=1, local=drive, remote=path };
        return WNetAddConnection2(ref r,password,user,flags);
    }
}
