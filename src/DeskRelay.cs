using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Reflection;

[assembly:AssemblyTitle("DeskRelay")]
[assembly:AssemblyDescription("Two local profiles for the ChatGPT desktop app")]
[assembly:AssemblyVersion("1.0.1.0")]

class DeskRelay:Form
{
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    static readonly Color Ink=Color.FromArgb(21,36,58);
    static readonly Color Muted=Color.FromArgb(72,89,111);
    static readonly Color Green=Color.FromArgb(0,107,89);
    readonly Label note=new Label();
    readonly Label[] status=new Label[3];
    readonly Button[] sky=new Button[3];
    readonly Button setup=new Button();
    readonly CheckBox login=new CheckBox();
    bool busy;
    float scale;
    int S(int value){return (int)Math.Round(value*scale);}
    Font Type(int size,bool bold=false){
        return new Font("Microsoft YaHei UI",S(size),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }
    void Place(Control c,int x,int y,int width,int height)
    {
        c.SetBounds(S(x),S(y),S(width),S(height));
        Controls.Add(c);
    }
    Label TextAt(string text,int x,int y,int width,int size,bool bold)
    {
        Label l=new Label{Text=text,ForeColor=bold?Ink:Muted,Font=Type(size,bold),AutoSize=false};
        Place(l,x,y,width,size+12);
        return l;
    }
    void ActionAt(Button b,string text,int x,int y,int w,Color bg,Action act)
    {
        b.Text=text;b.BackColor=bg;b.ForeColor=bg==Color.White?Ink:Color.White;
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=bg==Color.White?1:0;
        b.FlatAppearance.BorderColor=Color.FromArgb(192,204,215);b.Cursor=Cursors.Hand;
        b.Click+=delegate{act();};
        Place(b,x,y,w,40);
    }
    void Line(int y){Place(new Panel{BackColor=Color.FromArgb(223,229,233)},26,y,434,1);}
    DeskRelay()
    {
        AutoScaleMode=AutoScaleMode.None;
        using(Graphics g=CreateGraphics()){scale=g.DpiX/96f;}
        Font=Type(13);
        Text="DeskRelay";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;BackColor=Color.White;ClientSize=new Size(S(486),S(393));
        Place(new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},26,23,39,39);
        TextAt("DeskRelay",77,25,190,22,true);
        TextAt("本机双账号",350,32,108,13,false).TextAlign=ContentAlignment.TopRight;
        Line(84);
        for(int i=1;i<=2;i++){
            int n=i,y=104+(i-1)*81;
            var badge=TextAt("0"+i,26,y+4,40,16,true);
            badge.TextAlign=ContentAlignment.MiddleCenter;badge.Height=S(40);
            badge.BackColor=i==1?Color.FromArgb(235,241,248):Color.FromArgb(219,246,237);
            badge.ForeColor=i==1?Ink:Green;
            TextAt(i==1?"主账号":"副账号",78,y,112,15,true);
            status[i]=TextAt("正在检查",78,y+25,118,12,false);
            var open=new Button{AccessibleDescription="账号 "+i};
            ActionAt(open,"打开 ChatGPT",199,y+4,138,i==1?Ink:Green,()=>Run(n.ToString()));
            sky[i]=new Button{AccessibleDescription="账号 "+i+" 的 Skydive"};
            ActionAt(sky[i],"Skydive",347,y+4,112,Color.White,()=>Run("sky"+n));
            if(i==1)Line(168);
        }
        Line(248);
        ActionAt(new Button(),"并排打开",26,268,140,Ink,()=>Run("both"));
        login.Text="登录 Windows 后自动双开";login.ForeColor=Muted;
        login.Cursor=Cursors.Hand;login.Checked=File.Exists(Shell.Startup);
        login.Click+=delegate{
            try{Shell.Login(login.Checked);note.Text=login.Checked?"将在登录后延迟启动两个客户端。":"已关闭 DeskRelay 自动启动。";}
            catch(Exception e){login.Checked=File.Exists(Shell.Startup);note.Text=e.Message;}
        };
        Place(login,241,271,218,34);
        ActionAt(setup,"安装到本机",314,268,145,Green,()=>{
            try{Shell.Install();setup.Visible=false;login.Visible=true;note.Text="安装完成。可从桌面或开始菜单打开。";}
            catch(Exception e){note.Text=e.Message;}
        });
        setup.Visible=!String.Equals(Application.ExecutablePath,Shell.Installed,StringComparison.OrdinalIgnoreCase);
        login.Visible=String.Equals(Application.ExecutablePath,Shell.Installed,StringComparison.OrdinalIgnoreCase);
        note.ForeColor=Muted;note.Font=Type(12);Place(note,26,330,433,58);
        note.Text="两个账号独立登录，共用客户端。Skydive 按需启动。";
        Shown+=delegate{RefreshState();};
        Activated+=delegate{if(Visible && !busy)RefreshState();};
    }
    void RefreshState()
    {
        try{
            Route.Guard();var s=Route.Read();
            for(int i=1;i<=2;i++){
                status[i].Text=s.duplicate[i]?"进程重复":s.pid[i]==0?"未运行":s.sky[i]==0?"正在运行":"Skydive 已启动";
                status[i].ForeColor=s.pid[i]==0?Muted:Green;
                sky[i].Enabled=!s.OverlayConflict(i);
            }
            if(s.sky[1]+s.sky[2]!=0 || s.unknownOverlay)
                note.Text="Skydive 仍在运行。切换账号或关机前，请右键点击其输入框，选择「退出 Skydive」。";
            else if(note.Text.StartsWith("Skydive 仍"))note.Text="两个账号独立登录，共用客户端。Skydive 按需启动。";
        }catch(Exception e){note.Text=e.Message;}
    }
    async void Run(string mode)
    {
        busy=true;Enabled=false;note.Text="正在核对目标账号…";
        try{
            int code=await Task.Run(()=>Execute(mode));
            if(code==0)Close();else note.Text="窗口已打开，请点击任务栏中闪烁的图标。";
        }catch(Exception e){note.Text=e.Message;}
        finally{if(!IsDisposed){Enabled=true;RefreshState();busy=false;}}
    }
    static int Both(bool background)
    {
        Exception first=null;
        try{Route.Open(1,false,true,background);}catch(Exception e){first=e;}
        int second=Route.Open(2,false,background,background);
        if(first!=null)throw new InvalidOperationException("主账号启动失败。"+first.Message,first);
        if(!background)Route.Pair();
        return second;
    }
    static int Execute(string mode)
    {
        Route.Guard();
        switch(mode){
            case "install":Shell.Install();return 0;
            case "1":case "2":case "sky1":case "sky2":
                return Route.Open(mode.EndsWith("1")?1:2,mode.StartsWith("sky"),false);
            case "both":case "startup":return Both(mode=="startup");
            case "check":
                var s=Route.Read();
                Console.WriteLine("profile=ok main={0} second={1} sky1={2} sky2={3} duplicate={4} unknownSky={5}",
                    s.pid[1],s.pid[2],s.sky[1],s.sky[2],s.duplicate[1]||s.duplicate[2],s.unknownOverlay);
                return s.duplicate[1]||s.duplicate[2]||s.unknownOverlay?3:0;
            default:throw new ArgumentException("1 | 2 | sky1 | sky2 | both | startup | login | install | check");
        }
    }
    [STAThread] static int Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        string mode=args.Length==0?"":args[0];
        try{
            if(mode=="login"){
                Thread.Sleep(18000);
                for(int i=0;i<3;i++){
                    try{int code=Execute("startup");Shell.RecordLogin(code);return code;}
                    catch{if(i<2)Thread.Sleep(15000);}
                }
                Shell.RecordLogin(1);return 1;
            }
            if(mode==""){Application.Run(new DeskRelay());return 0;}
            return Execute(mode);
        }catch(Exception e){
            if(mode=="check" || mode=="startup")Console.Error.WriteLine(e.Message);
            else MessageBox.Show(e.Message,"DeskRelay",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
    }
}
