using System;
using System.Windows.Forms;
using System.Threading;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;

static class Program {
    internal static readonly string DataFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KaoPocket");
    [STAThread]
    static int Main(string[] args) {
        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#if TEST
        try{return Test(args[0]);}catch(Exception error){Console.WriteLine("FAIL "+error.Message);return 1;}
#else
        if(args.Any(a=>new[]{"--setup","--install","--remove","--machine","--check"}.Contains(a)))return Setup.Run(args);
        bool generator=args.Contains("--generator"),tray=args.Contains("--tray");
        bool first;
        using(var singleton=new Mutex(true,@"Local\KaoPocket.67af253c",out first)) {
            if(!first) {
                if(tray)return 0;
                IntPtr h=Native.FindWindow(null,Pocket.Caption);
                if(h!=IntPtr.Zero)Native.PostMessage(h,generator?0x8003:0x8001,IntPtr.Zero,IntPtr.Zero);
                return 0;
            }
            var folder=DataFolder;
            using(var window=new Pocket(new Library(folder,new SharedLists(folder)),false)){
                if(generator)window.OpenGenerator();
                else if(!tray)window.Popup(false);
                Application.Run();
            }
        }
        return 0;
#endif
    }
#if TEST
    static void Check(bool value,string title){if(!value)throw new Exception(title);}
    static void CheckShared(string folder,string kit){
        try{
            Setup.UpdateStartup(true);
            Check(Setup.StartsAtLogin(),"startup registration");
            Setup.UpdateStartup(false);
            Check(!Setup.StartsAtLogin(),"startup removal");
            using(var test=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Setup.RunKey,true))
                test.SetValue("KaoPocket","different version");
            Setup.UpdateStartup(false);
            using(var test=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Setup.RunKey))
                Check((string)test.GetValue("KaoPocket")=="different version","uninstall isolation");
            Console.WriteLine("PASS startup");
        }finally{Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(Setup.RunKey,false);}
        const string key=@"Software\KaoPocket\TestLibrary13";
        const string sample="(◞‸◟)\\\n♡";
        var own=Microsoft.Win32.Registry.CurrentUser;
        foreach(string arch in new[]{"x86","x86_64"}){
            if(own.OpenSubKey(key)!=null)throw new Exception("TestLibrary13 already in use");
            try{
                File.WriteAllLines(Path.Combine(folder,"stars.txt"),new[]{Library.Escape(sample),Library.Escape(sample)});
                var store=new SharedLists(folder,key);
                var db=new Library(folder,store);
                Check(db.Stars.Single().Text==sample&&db.Recent.Count==0,"migration");
                var start=new ProcessStartInfo(Path.Combine(kit,"bin","test"+arch+".exe"),"--bridge"){UseShellExecute=false};
                start.EnvironmentVariables["KAOPOCKET_TEST_LIBRARY"]="1";
                using(var p=Process.Start(start)){p.WaitForExit();Check(p.ExitCode==0,"native bridge");}
                Check(db.Toggle(db.Get(sample))&&db.Stars.Single().Text=="(*ˊᵕˋ)(˘ω˘)♡","concurrent changes");
                Check(db.Recent.Single().Text==sample,"native recent");
                db.RecordRecent=false;
                Check(db.Used(db.Stars[0])&&db.Recent.Single().Text==sample,"opt out");
                for(int i=0;i<50;i++)Check(store.Change("recent","("+i+")"),"write");
                var again=new SharedLists(folder,key);
                Check(again.Read("stars").Single()==db.Stars[0].Text&&again.Read("recent").Length==48,"reopen");
                Console.WriteLine("PASS shared lists "+arch);
            }finally{own.DeleteSubKey(key,false);}
        }
    }
    static int Test(string folder) {
        string kit=Environment.GetEnvironmentVariable("KAOPOCKET_TEST_KIT");
        if(!String.IsNullOrEmpty(kit))CheckShared(Directory.CreateDirectory(Path.Combine(folder,"bridge")).FullName,kit);
        Directory.CreateDirectory(folder);
        var timer=Stopwatch.StartNew();
        var db=new Library(folder);
        Console.WriteLine("Loaded {0} faces in {1} ms",db.All.Count,timer.ElapsedMilliseconds);
        Check(db.All.Count==24500&&db.Categories.Count==57&&db.All.Count(x=>x.Text.Contains("\n"))==47,"count");
        File.WriteAllLines(Path.Combine(folder,"dump.txt"),db.All.Select(x=>Library.Escape(x.Text)),new UTF8Encoding(false));
        for(int i=1;i<db.Categories.Count;i++){
            int n=db.Find(0,i,"").Count;
            Check(n>0 && db.Find(0,i,db.Categories[i]).Count==n,db.Categories[i]);
            Console.Write(db.Categories[i]+n+" ");
        }
        Console.WriteLine();
        foreach(string q in new[]{"可爱","掀桌","哭哭","抱抱","猫","委屈","晚安","熊 抱抱","kaixin","(◞‸◟)","丢东西","摸鱼","orz","惊讶","猫咪","早安","星星","拜拜"}) {
            var r=db.Find(0,0,q);Check(r.Count>0,q);
            Console.WriteLine("{0} {1} {2}",q,r.Count,Library.Escape(r[0].Text));
        }
        Check(db.Find(0,0,"(◞‸◟)")[0].Text=="(◞‸◟)","exact");
        Check(!db.Flypy&&db.Find(0,0,"weiqu").First().Text=="(◞‸◟)"&&db.Find(0,0,"wwqu").Count==0,"full pinyin");
        db.Flypy=true;
        Check(db.Find(0,0,"wwqu").First().Text=="(◞‸◟)"&&db.Find(0,0,"wwqv").First().Text=="(◞‸◟)"&&
            db.Find(0,0,"bcbc").First().Text==db.Find(0,0,"baobao").First().Text,"Xiaohe");
        Check(db.Find(0,0,"被夸了有点不好意思").Any(x=>x.Title=="害羞"),"mood");
        Check(db.Find(0,0,"不开心").Any(x=>x.Title=="难过"),"negation");
        Check(db.Find(0,0,"猫猫").Count>200&&db.Find(0,0,"兔兔").Count>10,"animals");
        Check(db.Find(0,0,"tiaowu").Count>0&&db.Find(0,0,"跳舞").Count>0,"dance");
        for(int i=1;i<=Library.Grades.Length;i++){
            var filtered=db.Find(0,0,"",i);
            Check(filtered.Count>0&&filtered.All(f=>f.Grade==i-1),"grade");
        }
        var art=db.All.First(x=>x.Text.Contains("\n"));
        Check(db.Toggle(art)&&db.Used(art)&&db.Used(art),"save");
        var saved=new Library(folder);
        Check(saved.Starred(art)&&saved.Recent.Single().Text==art.Text,"persistence");
        saved.Toggle(art);
        var pick=saved.Find(0,0,"kaixin")[4];
        Check(saved.Used(pick)&&saved.Find(0,0,"kaixin")[0]==pick,"local ordering");
        saved.Remember=false;Check(saved.Find(0,0,"kaixin")[0]!=pick,"ordering off");
        Check(db.Get("(*ˊᵕˋ)(˘ω˘)♡").Grade!=0,"custom grade");
        Check(db.Find(0,0,"",Library.Featured).Count==4777,"featured");
        Check(db.ByText.Count>db.All.Count,"original spelling aliases");
        var gen=new Generator();
        var importer=new CustomGenerator();
        var matches=Generator.Matches;
        Check(matches.Length>400&&matches.All(x=>x[0]>=0&&x[1]>=0),"catalog triples");
        Console.WriteLine("Parts "+String.Join("/",Generator.Items.Select(a=>a.Length))+" matches "+matches.Length);
        Console.WriteLine("Detailed "+String.Join("/",CustomGenerator.Options.Select(a=>a.Length)));
        for(int i=0;i<5;i++){
            Check(Generator.Items[i].Distinct().Count()==Generator.Items[i].Length,"duplicate parts");
            for(int n=0;n<Generator.Items[i].Length;n++){
                gen.Index[i]=n;importer.Import(gen);
                Check(importer.Build()==gen.Build(),"import "+gen.Build());
                for(int k=0;k<11;k++)Check(CustomGenerator.Options[k].Contains(importer.Value[k]),"option "+k);
            }
            gen.Index[i]=0;
        }
        for(int i=0;i<500;i++){
            gen.Roll();
            Check(matches.Any(v=>v[0]==gen.Index[1]&&v[1]==gen.Index[2]),"observed face");
        }
        gen=new Generator();gen.Locked[1]=true;
        for(int i=0;i<200;i++){gen.Roll();Check(gen.Index[1]==0&&gen.Build().Contains("≧"),"locked");}
        gen.Index[1]=Array.IndexOf(Generator.Items[1],"•̀ •́");
        for(int i=0;i<100;i++){gen.Roll();Check(gen.Build().Contains("•̀")&&gen.Build().Contains("•́"),"accent pair");}
        var custom=new CustomGenerator();
        Check(CustomGenerator.Presets.Length==52&&CustomGenerator.Presets.Sum(p=>p.Expressions.Length*p.Blush.Length)==9079,"updated recipes");
        var examples=new[]{"(づ｡◕‿‿◕｡)づ","♡〜(´▽`〜)","ヽ(*≧ω≦)ﾉ"};
        for(int i=0;i<CustomGenerator.Presets.Length;i++){
            custom.LoadPreset(i);
            var pose=CustomGenerator.Presets[i];
            if(i<examples.Length)Check(custom.Build()==examples[i],"gesture sample");
            for(int n=0;n<100;n++){
                Check(custom.Roll(true),"new expression");
                Check(pose.Expressions.Contains(String.Join(" ",custom.Value.Skip(4).Take(3))),"matching features");
                Check(pose.Blush.Contains(custom.Value[3]+" "+custom.Value[7]),"matching cheeks");
                foreach(int slot in new[]{0,1,2,8,9,10})Check(custom.Value[slot]==pose.Parts[slot],"retain gesture");
                Check(custom.LeftIn==pose.LeftIn&&custom.RightIn==pose.RightIn,"retain placement");
            }
            custom.Locked[1]=custom.Locked[9]=true;
            for(int n=0;n<20;n++){
                custom.Roll();
                Check(custom.LeftIn==pose.LeftIn&&custom.RightIn==pose.RightIn&&
                    custom.Value[1]==pose.Parts[1]&&custom.Value[9]==pose.Parts[9],"locked hands");
            }
        }
        timer.Restart();for(int i=0;i<100;i++)db.Find(0,0,"哭哭");Console.WriteLine("100 searches: "+timer.ElapsedMilliseconds+" ms");
        using(var pop=new Pocket(new Library(folder),true)){
            pop.CheckUi(folder);
            Check(!Native.SameTarget(IntPtr.Zero,IntPtr.Zero,0),"paste guard");
        }
        Console.WriteLine("PASS");return 0;
    }
#endif
}
