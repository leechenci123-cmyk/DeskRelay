using System;
class Tests
{
    static int passed;
    static void Check(bool ok){if(!ok)throw new Exception("Failed case "+(passed+1));passed++;}
    sealed class Fake:Route.Host
    {
        internal Route.State s=new Route.State();
        internal int launches,overlays,shown,focus,stamps;
        internal bool visible,drop,skyVisible,deny;
        internal override Route.State Scan(){return s;}
        internal override void Start(int n,bool sky){
            if(sky){overlays++;s.Child(222,s.pid[n]);return;}
            launches++;
            if(drop)return;
            s.Add(n,n*100);
            s.win[n]=new IntPtr(n*10);
        }
        internal override void Pause(){}
        internal override bool Visible(IntPtr h){return visible;}
        internal override bool Overlay(int pid){return skyVisible;}
        internal override void Reveal(IntPtr h){visible=true;shown++;}
        internal override bool Activate(IntPtr h,int pid){focus=pid;return !deny;}
        internal override void Stamp(IntPtr h){stamps++;}
    }
    static void Reject<T>(Action act) where T:Exception
    {
        try{act();}catch(T){passed++;return;}
        throw new Exception("Expected "+typeof(T).Name);
    }
    public static void Main()
    {
        string d=@"C:\Users\A B\.codex-second\Data",single="ChatGPT.exe",second=single+" \"--user-data-dir="+d+"\"";
        Check(Route.Parse(single,d)==1);
        Check(Route.Parse(second,d)==2);
        Check(Route.Parse(second+" --type=renderer",d)==-1);
        Check(Route.Parse(second+" --open-skydive",d)==2);
        Check(Route.Parse(single+" --user-data-dir=\""+d+"\"",d)==2);
        Check(Route.Parse(single+" --user-data-dir=\""+d+"2\"",d)==-1);
        Check(Route.Parse(single+" --user-data-dir=Elsewhere",d)==-1);
        Check(Route.Parse(null,d)==-1);
        Check(!Route.ProfileOK(1,d,d));
        Check(!Route.ProfileOK(0,@"C:\Users\TEMP.BOX.001",@"C:\Users\TEMP.BOX.001"));
        Check(!Route.ProfileOK(0,@"C:\Users\TEMP",@"C:\Users\TEMP"));
        Check(!Route.ProfileOK(0,d,d+"2"));
        Check(Route.ProfileOK(0,d,d));
        Check(Route.Parse("chatgpt-desktop.exe --open-skydive",d)==-1);
        Check(Route.Parse(second.Replace(single,"chatgpt-desktop.exe"),d)==2);
        Check(Route.Parse(second+" --user-data-dir=test",d)==-1);
        Check(Route.Parse(@"C:\Test\ChatGPT.exe --open-skydive",d)==1);
        Check(!Route.ProfileOK(0,d,null));
        Check(Route.Rank("",true)==0);
        Check(Route.Rank(" ",true)==0);
        Check(Route.Rank("Skydive",true)==0);
        Check(Route.Rank("ChatGPT",false)>Route.Rank("",true));
        Check(Route.Rank("ChatGPT",true)>Route.Rank("ChatGPT",false));
        Check(Route.Rank("Document - ChatGPT",true)>0);
        Check(Route.Rank("Other app",true)==0);
        var f=new Fake();
        Check(Route.Ensure(f,2,false,true,true)==0 && f.launches==1 && f.shown==1);
        f.visible=false;
        Check(Route.Ensure(f,2,false,true,true)==0 && !f.visible && f.launches==1);
        for(int i=0;i<12;i++)Route.Ensure(f,2,false,false,false);
        Check(f.stamps>0 && f.launches==1 && f.focus==200);
        f.deny=true;
        Check(Route.Ensure(f,2,false,false,false)==2);
        f=new Fake();f.s.Add(1,100);f.s.Add(1,103);
        Reject<InvalidOperationException>(()=>Route.Ensure(f,1,false,false,false));
        Check(Route.Ensure(f,2,false,false,false)==0 && f.focus==200);
        f=new Fake();f.s.Add(2,200);
        Check(Route.Ensure(f,2,false,false,false)==0 && f.launches==1);
        f=new Fake();f.drop=true;
        Reject<TimeoutException>(()=>Route.Ensure(f,2,false,false,false));
        Check(f.launches==1);
        f=new Fake();f.skyVisible=true;
        Check(Route.Ensure(f,2,true,false,false)==0 && f.overlays==1 && f.launches==1);
        Reject<InvalidOperationException>(()=>Route.Ensure(f,1,true,false,false));
        Check(f.overlays==1);
        f=new Fake();f.s.Child(333,4242);
        Reject<InvalidOperationException>(()=>Route.Ensure(f,2,true,false,false));
        Check(f.overlays==0 && f.launches==0);
        f=new Fake();
        Reject<TimeoutException>(()=>Route.Ensure(f,2,true,false,false));
        Console.WriteLine(passed+" checks passed");
    }
}
