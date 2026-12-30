using System;
using System.Windows.Forms;
using System.Threading;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;

static class Program {
    [STAThread]
    static int Main(string[] args) {
        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#if TEST
        return Test(args[0]);
#else
        bool first;
        using(var singleton=new Mutex(true,@"Local\KaoPocket.67af253c",out first)) {
            if(!first) {
                IntPtr h=Native.FindWindow(null,Pocket.Caption);
                if(h!=IntPtr.Zero)Native.PostMessage(h,0x8001,IntPtr.Zero,IntPtr.Zero);
                return 0;
            }
            var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KaoPocket");
            using(var window=new Pocket(new Library(folder),false)){
                if(args.Contains("--tray"))window.Warn("已在托盘运行，按 "+window.Shortcut+" 打开。");
                else window.Popup(false);
                Application.Run();
            }
        }
        return 0;
#endif
    }
#if TEST
    static void Check(bool value,string title){if(!value)throw new Exception(title);}
    static int Test(string folder) {
        Directory.CreateDirectory(folder);
        var timer=Stopwatch.StartNew();
        var db=new Library(folder);
        Console.WriteLine("Loaded {0} faces in {1} ms",db.All.Count,timer.ElapsedMilliseconds);
        Check(db.All.Count==1708&&db.All.Count(x=>x.Text.Contains("\n"))==47,"count");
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
        var art=db.All.First(x=>x.Text.Contains("\n"));
        Check(db.Toggle(art)&&db.Used(art)&&db.Used(art),"save");
        var saved=new Library(folder);
        Check(saved.Starred(art)&&saved.Recent.Single().Text==art.Text,"persistence");
        saved.Toggle(art);
        var gen=new Generator();gen.Locked[1]=true;
        for(int i=0;i<200;i++){gen.Roll();Check(gen.Index[1]==0&&gen.Build().Contains("≧"),"locked");}
        var custom=new CustomGenerator();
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
