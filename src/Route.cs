using System;
using System.IO;
using System.Management;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Security.Principal;
using Microsoft.Win32;

internal static class Route
{
    internal const string Package = "OpenAI.Codex_2p2nqsd0c76g0";
    internal static readonly string User = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    internal static readonly string Root = Path.Combine(User, ".codex-second");
    internal static readonly string Data = Path.Combine(Root, "Data");
    internal static readonly string Home = Path.Combine(Root, "Home");
    static readonly int Session = Process.GetCurrentProcess().SessionId;

    [DllImport("userenv.dll")] static extern bool GetProfileType(out uint flags);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int n);
    [DllImport("shell32.dll", CharSet=CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string s,out int count);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback cb,IntPtr p);
    delegate bool Callback(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int p);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int n);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int i);
    [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr h,bool invert);

    internal static bool ProfileOK(uint flags,string user,string registered)
    {
        string name=Path.GetFileName(user);
        return flags==0 && !String.IsNullOrWhiteSpace(user) &&
            String.Equals(user,registered,StringComparison.OrdinalIgnoreCase) &&
            !String.Equals(name,"TEMP",StringComparison.OrdinalIgnoreCase) &&
            !name.StartsWith("TEMP.",StringComparison.OrdinalIgnoreCase);
    }
    internal static void Guard(bool secondary=false)
    {
        uint flags;
        string sid=WindowsIdentity.GetCurrent().User.Value;
        string key=@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\"+sid;
        string profile=Registry.GetValue(key,"ProfileImagePath",null) as string;
        if(!GetProfileType(out flags) || !ProfileOK(flags,User,profile) ||
           GetSystemMetrics(0x2000)!=0 || !File.Exists(Path.Combine(User,"NTUSER.DAT")) ||
           !String.Equals(User,Environment.GetEnvironmentVariable("USERPROFILE"),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Windows 用户配置未就绪。已暂停启动，请先保存临时桌面文件并检查登录状态。");
        if(!secondary)return;
        foreach(string dir in new[]{Root,Data,Home})
            if(Directory.Exists(dir) && (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidOperationException("副账号目录含重定向。请先核对目录。");
        if(Directory.Exists(Data)!=Directory.Exists(Home))
            throw new InvalidOperationException("副账号的 Home 和 Data 目录不完整，已停止创建新配置。");
    }

    // Only the exact profile argument counts. Exclude renderer processes and other profiles.
    internal static int Parse(string raw,string data)
    {
        if(String.IsNullOrWhiteSpace(raw))return -1;
        int n;
        IntPtr argv=CommandLineToArgvW(raw,out n);
        if(argv==IntPtr.Zero)return -1;
        try {
            if(n<1)return -1;
            string exe=Path.GetFileName(Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv)));
            int account=1;
            for(int i=1;i<n;i++){
                string a=Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv,i*IntPtr.Size));
                if(a.StartsWith("--type=",StringComparison.OrdinalIgnoreCase))return -1;
                if(a.StartsWith("--user-data-dir",StringComparison.OrdinalIgnoreCase)){
                    if(account!=1 || !String.Equals(a,"--user-data-dir="+data,StringComparison.OrdinalIgnoreCase))return -1;
                    account=2;
                }
            }
            // The execution alias with no data directory can open an empty web profile.
            if(account==1 && !String.Equals(exe,"ChatGPT.exe",StringComparison.OrdinalIgnoreCase))return -1;
            return account;
        } finally {LocalFree(argv);}
    }
    internal sealed class State
    {
        internal int[] pid=new int[3], sky=new int[3];
        internal IntPtr[] win=new IntPtr[3];
        internal bool[] duplicate=new bool[3];
        internal bool unknownOverlay;
        internal void Add(int account,int id)
        {
            if(account!=1 && account!=2)return;
            if(pid[account]!=0 && pid[account]!=id)duplicate[account]=true;
            else pid[account]=id;
        }
        internal void Child(int id,int parent)
        {
            for(int a=1;a<=2;a++)
                if(parent>0 && pid[a]==parent && sky[a]==0){sky[a]=id;return;}
            unknownOverlay=true;
        }
        internal bool OverlayConflict(int a)
        {
            return unknownOverlay || sky[3-a]!=0;
        }
    }
    internal static State Read()
    {
        State s=new State();
        var children=new Dictionary<int,int>();
        string sql="SELECT Name,ProcessId,ParentProcessId,CommandLine,ExecutablePath FROM Win32_Process WHERE SessionId="+Session+" AND (Name='ChatGPT.exe' OR Name='Skydive.exe')";
        using(var q=new ManagementObjectSearcher(sql))
        using(var result=q.Get()){
            foreach(ManagementObject proc in result)using(proc){
                int id=Convert.ToInt32(proc["ProcessId"]);
                if(String.Equals((string)proc["Name"],"Skydive.exe",StringComparison.OrdinalIgnoreCase)){
                    children[id]=Convert.ToInt32(proc["ParentProcessId"]);continue;
                }
                string path=proc["ExecutablePath"] as string;
                if(path==null || path.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)<0 ||
                   !path.EndsWith(@"_2p2nqsd0c76g0\app\ChatGPT.exe",StringComparison.OrdinalIgnoreCase))continue;
                int a=Parse(proc["CommandLine"] as string,Data);
                s.Add(a,id);
            }
        }
        foreach(var pair in children)s.Child(pair.Key,pair.Value);
        for(int a=1;a<=2;a++){
            if(s.pid[a]==0 || s.duplicate[a])continue;
            s.win[a]=Window(s.pid[a]);
        }
        return s;
    }
    // A visible Chromium helper may share the client process, class and even the resize style.
    // An identified hidden ChatGPT window is a better target than that unrelated surface.
    internal static int Rank(string title,bool visible)
    {
        if(String.IsNullOrWhiteSpace(title))return 0;
        string t=title.Trim();
        bool exact=String.Equals(t,"ChatGPT",StringComparison.OrdinalIgnoreCase);
        if(!exact && !t.StartsWith("ChatGPT - ",StringComparison.OrdinalIgnoreCase)
                  && !t.EndsWith(" - ChatGPT",StringComparison.OrdinalIgnoreCase)
                  && !t.EndsWith(" — ChatGPT",StringComparison.OrdinalIgnoreCase))return 0;
        return (exact?4:2)+(visible?1:0);
    }
    internal static IntPtr Window(int pid)
    {
        IntPtr answer=IntPtr.Zero;
        int best=0;
        EnumWindows(delegate(IntPtr h,IntPtr arg){
            int id; GetWindowThreadProcessId(h,out id);
            if(id!=pid)return true;
            StringBuilder b=new StringBuilder(128);
            GetClassName(h,b,b.Capacity);
            if(b.ToString()!="Chrome_WidgetWin_1" || (GetWindowLong(h,-20)&0x80)!=0 ||
               (GetWindowLong(h,-16)&0x40000)==0)return true;
            b=new StringBuilder(1024);
            if(GetWindowText(h,b,b.Capacity)==0)return true;
            int rank=Rank(b.ToString(),IsWindowVisible(h));
            if(rank>best){answer=h;best=rank;}
            return best<5;
        },IntPtr.Zero);
        return answer;
    }
    internal static bool Focus(IntPtr h,int pid)
    {
        int owner;GetWindowThreadProcessId(h,out owner);
        if(owner!=pid || pid==0)return false;
        if(!IsWindowVisible(h) || IsIconic(h)) ShowWindowAsync(h,IsIconic(h)?9:5);
        for(int i=0;i<8;i++){
            GetWindowThreadProcessId(h,out owner);
            if(owner!=pid)return false;
            SetForegroundWindow(h);
            Thread.Sleep(65);
            if(IsWindowVisible(h) && GetForegroundWindow()==h)return true;
        }
        FlashWindow(h,true);
        return false;
    }
    internal static void Pair()
    {
        State s=Read();
        for(int n=1;n<=2;n++)
            if(s.duplicate[n] || s.win[n]==IntPtr.Zero)throw new InvalidOperationException("请先打开两个主窗口。");
        var area=System.Windows.Forms.Screen.FromHandle(s.win[1]).WorkingArea;
        int width=area.Width/2;
        for(int n=1;n<=2;n++){
            int owner;
            IntPtr h=s.win[n];
            GetWindowThreadProcessId(h,out owner);
            if(owner!=s.pid[n])throw new InvalidOperationException("窗口已更换，请重试。");
            if(IsIconic(h) || IsZoomed(h)){
                ShowWindowAsync(h,9);
                for(int i=0;i<20 && (IsIconic(h)||IsZoomed(h));i++)Thread.Sleep(40);
            }
            if(!SetWindowPos(h,IntPtr.Zero,area.X+(n-1)*width,area.Y,width,area.Height,0x40))
                throw new InvalidOperationException("Windows 未允许调整窗口位置。");
        }
    }
    static void Launch(int a,bool sky)
    {
        Guard(a==2);
        if(a==1){
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"shell:AppsFolder\\"+Package+(sky?"!Skydive":"!App")){UseShellExecute=true});
            return;
        }
        string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft","WindowsApps",Package,"chatgpt-desktop.exe");
        if(!File.Exists(exe))throw new FileNotFoundException("未找到 ChatGPT 桌面应用执行别名。请检查 Windows 应用执行别名。");
        Directory.CreateDirectory(Home);
        Directory.CreateDirectory(Data);
        var psi=new ProcessStartInfo(exe,"\"--user-data-dir="+Data+"\""+(sky?" --open-skydive":""));
        psi.UseShellExecute=false;
        psi.WorkingDirectory=Root;
        psi.EnvironmentVariables["CODEX_HOME"]=Home;
        psi.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"]=Data;
        Process.Start(psi);
    }
    internal static bool SkyVisible(int id)
    {
        bool found=false;
        EnumWindows(delegate(IntPtr h,IntPtr arg){
            int pid;GetWindowThreadProcessId(h,out pid);
            if(pid!=id || !IsWindowVisible(h) || IsIconic(h))return true;
            var b=new StringBuilder(96);
            GetClassName(h,b,b.Capacity);
            found=b.ToString()=="WinUIDesktopWin32WindowClass";
            return !found;
        },IntPtr.Zero);
        return found;
    }

    // The in-memory test host exercises the same state machine without opening a client.
    internal class Host
    {
        internal virtual State Scan(){return Read();}
        internal virtual void Start(int a,bool sky){Launch(a,sky);}
        internal virtual void Pause(){Thread.Sleep(350);}
        internal virtual bool Visible(IntPtr h){return IsWindowVisible(h);}
        internal virtual bool Overlay(int pid){return SkyVisible(pid);}
        internal virtual void Reveal(IntPtr h){ShowWindowAsync(h,4);}
        internal virtual bool Activate(IntPtr h,int pid){return Focus(h,pid);}
        internal virtual void Stamp(IntPtr h)
        {
            // Taskbar metadata is optional. Refusal must not block window activation.
            try{Shell.Bind(h);}catch(COMException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        }
    }
    internal static int Ensure(Host host,int a,bool sky,bool quiet,bool login)
    {
        var s=host.Scan();
        bool requested=false;
        int owner=0,seen=0;
        for(int tick=0;tick<80;tick++){
            if(tick>0){host.Pause();s=host.Scan();}
            if(s.duplicate[a]){
                if(++seen<9)continue;
                throw new InvalidOperationException("账号 "+a+" 有重复主进程，已暂停切换。请从托盘退出重复实例。");
            }
            if(sky && s.OverlayConflict(a))
                throw new InvalidOperationException("另一个 Skydive 仍在运行。请右键点击它的输入框，选择「退出 Skydive」后再切换。");
            if(sky){
                if(!requested){
                    if(s.pid[a]==0){
                        Ensure(host,a,false,true,false);
                        continue;
                    }
                    if(s.sky[a]!=0 && host.Overlay(s.sky[a]))return 0;
                    owner=s.pid[a];
                    host.Start(a,true);
                    requested=true;
                    continue;
                }
                if(s.pid[a]!=owner)throw new InvalidOperationException("客户端已重启，请重新选择 Skydive。");
                if(s.sky[a]!=0 && host.Overlay(s.sky[a]))return 0;
                continue;
            }
            if(s.pid[a]!=0 && s.win[a]!=IntPtr.Zero){
                IntPtr h=s.win[a];
                if(a==2)host.Stamp(h);
                if(login && !requested)return 0; // Don't unhide an existing window on login.
                if(!quiet)return host.Activate(h,s.pid[a])?0:2;
                if(host.Visible(h))return 0;
                host.Reveal(h);
                continue;
            }
            // A tray-only process can have no HWND. Request reactivation once, after a grace period.
            if(!requested && (s.pid[a]==0 || tick>=10)){
                host.Start(a,false);
                requested=true;
            }
        }
        throw new TimeoutException(sky?"未确认本账号的 Skydive 窗口。请检查客户端是否支持此功能。":"未找到账号 "+a+" 的主窗口。未重复启动。");
    }
    internal static int Open(int a,bool sky,bool quiet,bool login=false)
    {
        Guard(a==2);
        // Lock order is always overlay, then profile. No persistent worker is required.
        using(var overlay=sky?new Mutex(false,@"Local\DeskRelay.Skydive"):null)
        using(var profile=new Mutex(false,@"Local\DeskRelay.Route."+a)){
            if(overlay!=null)Enter(overlay);
            try {
                Enter(profile);
                try {return Ensure(new Host(),a,sky,quiet,login);}
                finally {profile.ReleaseMutex();}
            } finally {if(overlay!=null)overlay.ReleaseMutex();}
        }
    }
    static void Enter(Mutex m)
    {
        try{if(!m.WaitOne(40000))throw new TimeoutException("另一次启动仍在进行。");}
        catch(AbandonedMutexException){}
    }
}
