using System;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

internal static class Shell
{
    [StructLayout(LayoutKind.Sequential)] struct Key {public Guid id;public uint pid;}
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Value {
        [FieldOffset(0)]public ushort type;
        [FieldOffset(8)]public IntPtr text;
    }
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Store {
        void GetCount(out uint n);
        void GetAt(uint i,out Key key);
        void GetValue(ref Key k,out Value v);
        void SetValue(ref Key k,ref Value v);
        void Commit();
    }
    [DllImport("shell32.dll")]static extern int SHGetPropertyStoreForWindow(IntPtr h,ref Guid iid,out Store store);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHGetPropertyStoreFromParsingName(string p,IntPtr ctx,uint flags,ref Guid iid,out Store store);
    static void Put(Store store,uint id,string text)
    {
        Key key=new Key{id=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),pid=id};
        Value v=new Value{type=31,text=Marshal.StringToCoTaskMemUni(text)};
        try {store.SetValue(ref key,ref v);}finally{Marshal.FreeCoTaskMem(v.text);}
    }
    const string ID="DeskRelay.Profile.Second";
    internal static void Bind(IntPtr h)
    {
        Store s;
        Guid iid=typeof(Store).GUID;
        Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(h,ref iid,out s));
        try {
            Put(s,2,"\""+Application.ExecutablePath+"\" 2");
            Put(s,4,"DeskRelay 2");
            Put(s,3,Application.ExecutablePath+",0");
            Put(s,5,ID);
        } finally{Marshal.ReleaseComObject(s);}
    }

    internal static void Link(string file,string exe,string args)
    {
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link=shell.CreateShortcut(file);
        link.TargetPath=exe;
        link.WorkingDirectory=Path.GetDirectoryName(exe);
        link.Arguments=args;
        link.IconLocation=exe+",0";
        link.Save();
        Marshal.ReleaseComObject(link);
        Marshal.ReleaseComObject(shell);
        if(args!="2")return;
        Store s;
        Guid iid=typeof(Store).GUID;
        Marshal.ThrowExceptionForHR(SHGetPropertyStoreFromParsingName(file,IntPtr.Zero,2,ref iid,out s));
        try{Put(s,5,ID);s.Commit();}finally{Marshal.ReleaseComObject(s);}
    }
    internal static string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeskRelay");
    internal static string Installed=Path.Combine(Folder,"DeskRelay.exe");
    internal static string Programs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"DeskRelay");
    internal static string Desktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"DeskRelay.lnk");
    internal static string Startup=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"DeskRelay.lnk");
    internal static void Login(bool enabled)
    {
        Route.Guard();
        if(!enabled){
            if(File.Exists(Startup))File.Delete(Startup);
            return;
        }
        if(!File.Exists(Installed))throw new InvalidOperationException("请先安装到本机。");
        Link(Startup,Installed,"login");
    }
    internal static void RecordLogin(int code)
    {
        try{
            Route.Guard();
            if(Directory.Exists(Folder))
                File.WriteAllText(Path.Combine(Folder,"last-login.txt"),
                    DateTime.Now.ToString("s")+" exit="+code+Environment.NewLine);
        }catch(Exception){ /* Logging is never required in order to launch. */ }
    }
    internal static void Install()
    {
        Route.Guard();
        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory(Programs);
        if(!String.Equals(Application.ExecutablePath,Installed,StringComparison.OrdinalIgnoreCase))
            File.Copy(Application.ExecutablePath,Installed,true);
        Link(Desktop,Installed,"");
        Link(Path.Combine(Programs,"DeskRelay.lnk"),Installed,"");
        foreach(string a in new[]{"1","2"}){
            Link(Path.Combine(Programs,"DeskRelay "+a+".lnk"),Installed,a);
            Link(Path.Combine(Programs,"DeskRelay Skydive "+a+".lnk"),Installed,"sky"+a);
        }
    }
}
