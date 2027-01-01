using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using System.Linq;

internal sealed class Face {
    internal string Text, Title, Search, Flat;
    internal ulong Categories;
    internal int Grade;
    internal Face(string text, string title, string search, ulong categories) {
        Text = text;
        Title = title;
        Flat = Library.Fold(text);
        Search = search.ToLowerInvariant();
        Categories = categories;
    }
}

internal sealed class Library {
    internal readonly List<string> Categories = new List<string>{"全部分类"};
    internal readonly List<Face> All = new List<Face>();
    internal readonly Dictionary<string, Face> ByText = new Dictionary<string, Face>(StringComparer.Ordinal);
    internal readonly List<Face> Stars = new List<Face>(), Recent = new List<Face>();
    internal readonly string Folder;
    internal bool Flypy,Remember=true;
    readonly Dictionary<string,int[]> pinyin=new Dictionary<string,int[]>();
    internal static string Fold(string value) {
        return String.Concat(value.ToLowerInvariant().Where(c => !Char.IsWhiteSpace(c)));
    }
    internal static IEnumerable<string> Lines(string name) {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using (var reader = new StreamReader(stream, Encoding.UTF8)) {
            string line;
            while ((line = reader.ReadLine()) != null) if (line.Length > 0) yield return line;
        }
    }
    static string[] Words(string s) { return s.Split(new[]{' '}, StringSplitOptions.RemoveEmptyEntries); }
    internal static string Escape(string s) { return s.Replace("\\","\\\\").Replace("\n","\\n"); }
    internal static string Unescape(string s) {
        var sb = new StringBuilder();
        for (int i=0; i<s.Length; ++i) {
            if (s[i]=='\\' && i+1<s.Length) { i++; sb.Append(s[i]=='n'?'\n':s[i]); }
            else sb.Append(s[i]);
        }
        return sb.ToString();
    }
    internal const int Featured=6;
    internal static readonly string[] Grades={"简约","日常","精致","华丽","字符画"};
    readonly Dictionary<string,int> moods=new Dictionary<string,int>();
    static int[] ParseIds(string line) {
        // Avoid allocating one string per candidate in a large category.
        var ids=new List<int>();
        int id=0;
        foreach(char c in line){
            if(c==','){ids.Add(id);id=0;}
            else id=checked(id*10+c-'0');
        }
        ids.Add(id);return ids.ToArray();
    }
    readonly SharedLists shared;
    internal Library(string folder,SharedLists sharedLists=null) {
        shared=sharedLists;
        Folder=folder;
        foreach(string line in Lines("categories")){
            var words=Words(line);
            foreach(var word in words.Skip(1))
                if(word.Length>=2&&!moods.ContainsKey(word))moods.Add(word,Categories.Count);
            Categories.Add(words[1]);
        }
        using(var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("catalog"))
        using(var zip=new System.IO.Compression.GZipStream(file,System.IO.Compression.CompressionMode.Decompress))
        using(var reader=new StreamReader(zip,Encoding.UTF8)){
            var stats=Words(reader.ReadLine()).Select(int.Parse).ToArray();
            if(stats[1]+1!=Categories.Count||stats[1]>=64)throw new InvalidDataException("分类索引不匹配");
            int[] keywordIds=new int[stats[0]];
            for(int i=0;i<stats[0];i++){
                var r=reader.ReadLine().Split('\t');
                string text=Unescape(r[0]);
                var entry=new Face(text,r[1],"",ulong.Parse(r[2])){Grade=int.Parse(r[3])};
                keywordIds[i]=int.Parse(r[4]);
                All.Add(entry);ByText.Add(text,entry);
            }
            string[] keywords=new string[int.Parse(reader.ReadLine())];
            for(int n=0;n<keywords.Length;n++)keywords[n]=reader.ReadLine().ToLowerInvariant();
            for(int n=0;n<All.Count;n++)All[n].Search=keywords[keywordIds[n]];
            int[][] ids=new int[stats[2]][];
            for(int n=0;n<ids.Length;n++)ids[n]=ParseIds(reader.ReadLine());
            foreach(string row in Lines("codes")){
                int pos=row.IndexOf(' ');
                pinyin.Add(row.Substring(0,pos),ids[int.Parse(row.Substring(pos+1))]);
            }
            string alias;
            while((alias=reader.ReadLine())!=null){
                var r=alias.Split('\t');
                var original=All[int.Parse(r[1])];
                string text=Unescape(r[0]);
                ByText[text]=new Face(text,original.Title,original.Search,original.Categories){Grade=original.Grade};
            }
        }
        if(shared==null){ReadList("stars",Stars);ReadList("recent",Recent);}
        else RefreshLists();
    }
    internal Face Get(string text) {
        Face known;
        if(ByText.TryGetValue(text,out known))return known;
        int marks=text.Count(c=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.NonSpacingMark||
            char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.EnclosingMark);
        int deco=text.Count(c=>"♡♥★☆✧✿♪♬✶❀･ﾟ⋆°".Contains(c));
        int grade=text.Contains("\n")?4:text.Length>21||marks>=4||deco>=5||text.Any(char.IsHighSurrogate)?3:
            text.Length>13||marks>0||deco>=2?2:text.Length<=7&&deco==0&&!text.Any(c=>"｡๑˶ฅᐢ".Contains(c))?0:1;
        return new Face(text,"我的创作","我的创作 自制 生成器 "+Grades[grade],0){Grade=grade};
    }
    internal string ReadSetting(string key) {
        try {return File.ReadAllText(Path.Combine(Folder,key+".txt"),Encoding.UTF8);}
        catch (IOException) {return "";}
        catch (UnauthorizedAccessException) {return "";}
    }
    void ReadList(string key,List<Face> list) {
        var seen = new HashSet<string>();
        foreach (string data in ReadSetting(key).Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)) {
            string s=Unescape(data);
            if (s.Length<=256 && seen.Add(s)) list.Add(Get(s));
        }
    }
    internal bool Save(string key,string value) {
        try {
            Directory.CreateDirectory(Folder);
            string path=Path.Combine(Folder,key+".txt");
            File.WriteAllText(path+".tmp",value,new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(path+".tmp",path,null);
            else File.Move(path+".tmp",path);
            return true;
        } catch (IOException) {return false;}
        catch (UnauthorizedAccessException) {return false;}
    }
    bool RefreshList(string name,List<Face> list){
        var items=shared.Read(name);
        if(items==null||items.SequenceEqual(list.Select(f=>f.Text),StringComparer.Ordinal))return false;
        list.Clear();
        foreach(var item in items)if(item.Length>0&&item.Length<=256)list.Add(Get(item));
        return true;
    }
    internal bool RefreshLists(){
        return shared!=null&&(RefreshList("stars",Stars)|RefreshList("recent",Recent));
    }
    internal bool RecordRecent=true;
    internal bool Starred(Face f) { return Stars.Exists(x=>x.Text==f.Text); }
    internal bool Toggle(Face f) {
        if(shared!=null){bool ok=shared.Change("stars",f.Text);RefreshLists();return ok;}
        if (Stars.RemoveAll(x=>x.Text==f.Text)==0) Stars.Insert(0,f);
        return Save("stars",string.Join("\n",Stars.Select(x=>Escape(x.Text))));
    }
    internal bool Used(Face f) {
        if(!RecordRecent)return true;
        if(shared!=null){bool ok=shared.Change("recent",f.Text);RefreshLists();return ok;}
        Recent.RemoveAll(x=>x.Text==f.Text);
        Recent.Insert(0,f);
        if(Recent.Count>48) Recent.RemoveRange(48,Recent.Count-48);
        return Save("recent",string.Join("\n",Recent.Select(x=>Escape(x.Text))));
    }
    internal List<Face> Find(int tab,int category,string query,int grade=0) {
        var src=tab==1?Stars:tab==2?Recent:All;
        var q=Fold(query);
        if(q.Length==0&&category==0&&grade==0)return tab==0?src:new List<Face>(src);
        var tokens=query.ToLowerInvariant().Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        var direct=new List<Face>();
        var matched=new HashSet<Face>();
        Func<Face,bool> fits=f=>(category==0||(f.Categories&(1UL<<category))!=0)&&(grade==0||f.Grade==grade-1||grade==Featured&&f.Search.Contains("精选"));
        if(q.Length>0 && q.All(c=>c>='a'&&c<='z')){
            foreach(var code in Flypy?new[]{"@"+q,q}:new[]{q}){
                int[] ids;
                if(!pinyin.TryGetValue(code,out ids))continue;
                foreach(int id in ids){
                    var face=All[id];
                    if(fits(face)&&(tab==0||src.Contains(face))&&matched.Add(face))direct.Add(face);
                }
            }
        }
        var exact=new List<Face>();
        var result=new List<Face>();
        foreach (Face f in src) {
            if(!fits(f)||(matched.Count>0&&matched.Contains(f)))continue;
            if(q.Length==0){result.Add(f);continue;}
            if(f.Text==query || f.Title==query){direct.Add(f);continue;}
            if(f.Flat.Contains(q) || f.Title.Contains(q)){exact.Add(f);continue;}
            bool match=true;
            foreach(string part in tokens)if(!f.Search.Contains(part)&&!f.Flat.Contains(part)){match=false;break;}
            if(match)result.Add(f);
        }
        direct.AddRange(exact);
        direct.AddRange(result);
        if(q.Length>1&&direct.Count==0&&!q.All(c=>c>='a'&&c<='z')){
            // Match longest phrases only after literal, combined and pinyin searches fail.
            string phrase=q.Replace("不开心","难过").Replace("不高兴","难过")
                .Replace("不难过","").Replace("不生气","").Replace("不害怕","");
            var cue=moods.Where(x=>phrase.Contains(x.Key)).OrderByDescending(x=>x.Key.Length).FirstOrDefault();
            if(cue.Value!=0)direct.AddRange(src.Where(f=>fits(f)&&(f.Categories&(1UL<<cue.Value))!=0));
        }
        if(tab==0&&q.Length>0&&Remember&&direct.Count>1){
            var favorite=Recent.Concat(Stars).FirstOrDefault(f=>direct.Contains(f));
            if(favorite!=null&&direct[0].Text!=query){direct.Remove(favorite);direct.Insert(0,favorite);}
        }
        return direct;
    }
}

internal sealed class Generator {
    internal static readonly string[] Names={"脸型","眼睛","嘴巴","动作","装饰"};
    internal static readonly string[][] Items={
        new[]{"( )","(｡ ｡)","(* *)","（ ）","ʕ ʔ","(= =)","[ ]","(〃 〃)","(◍ ◍)","U U","(๑ ๑)","(˶ ˶)"},
        new[]{"≧ ≦","• •","◕ ◕","＾ ＾","T T","> <","˘ ˘","♡ ♡","￣ ￣","° °","¬ ¬","◡ ◡","╥ ╥","✧ ✧","｀ ´"},
        new[]{"▽","ω","ᴗ","‿","∀","ヮ","﹏","_","д","ε","o","ᴥ","︿","人","へ"},
        new[]{"ヽ ﾉ"," ","⊂ ⊃","ヾ ﾉ"," っ","╰ ╯"," ﾉ","ᕦ ᕤ","o o","っ っ","ᕙ ᕗ","＼ ／"},
        new[]{" ✧"," "," ♡"," ☆","♪ ♪","♡ ♡"," ✿"," Zzz","Σ ","✧ ✧"," ｡ﾟ"," ~"}
    };
    // The first five rows contain parts, followed by eye/mouth triples observed
    // in the catalog. Keep the original choices first for existing presets.
    internal static readonly int[][] Matches;
    static Generator(){
        var rows=Library.Lines("parts").Select(x=>x.Split('\t')).ToArray();
        for(int i=0;i<Items.Length;i++)Items[i]=Items[i].Concat(rows[i]).Distinct().ToArray();
        Matches=rows[5].Select(t=>{
            var v=t.Split(' ');
            return new[]{Array.IndexOf(Items[1],v[0]+" "+v[2]),Array.IndexOf(Items[2],v[1])};
        }).ToArray();
    }
    internal readonly int[] Index=new int[5];
    internal readonly bool[] Locked=new bool[5];
    readonly Random random=new Random();
    internal string Build() {
        string value=Items[2][Index[2]];
        foreach(int i in new[]{1,0,3,4}) value=Items[i][Index[i]].Replace(" ",value);
        return value;
    }
    internal void Roll() {
        // Prefer a real expression. If a manually pinned part has no matching
        // alternative in the catalog, keep that part and vary its counterpart.
        var choices=Matches.Where(v=>(v[0]==Index[1])==Locked[1] &&
                                     (v[1]==Index[2])==Locked[2]).ToArray();
        if(choices.Length>0){
            var chosen=choices[random.Next(choices.Length)];
            Index[1]=chosen[0];Index[2]=chosen[1];
        }
        for(int i=0;i<Items.Length;i++){
            if(Locked[i] || (choices.Length>0 && (i==1||i==2)))continue;
            Index[i]=(Index[i]+random.Next(1,Items[i].Length))%Items[i].Length;
        }
    }
}

// An action defines which side of the face each hand belongs on.
// Keep the editable hand and outline separate, including for (づ ... )づ.
internal sealed class Pose {
    internal readonly string Name,Group;
    internal readonly string[] Parts,Expressions,Blush;
    internal readonly bool LeftIn,RightIn;

    internal Pose(string[] row){
        Name=row[0];Group=row[5];LeftIn=row[1]=="L";RightIn=row[1]=="R";
        Parts=row[2].Split('|');
        Expressions=row[3].Split('|');
        Blush=row[4].Replace(',', ' ').Split('|');
    }
    internal static string Assemble(string[] v,bool leftIn,bool rightIn){
        return v[0]+(leftIn?v[2]+v[1]:v[1]+v[2])+v[3]+v[4]+v[5]+v[6]+v[7]
            +(rightIn?v[9]+v[8]:v[8]+v[9])+v[10];
    }
    internal string Sample { get{return Assemble(Parts,LeftIn,RightIn);} }
}

internal sealed class CustomGenerator {
    internal static readonly Pose[] Presets=Library.Lines("poses").Select(line=>new Pose(line.Split('\t'))).ToArray();
    internal bool LeftIn,RightIn;
    internal int ActionIndex {get;private set;}
    internal void LoadPreset(int n){
        var pose=Presets[n];
        ActionIndex=n;LeftIn=pose.LeftIn;RightIn=pose.RightIn;
        Array.Copy(pose.Parts,Value,Value.Length);
        Array.Clear(Locked,0,Locked.Length);
    }
    internal static readonly string[] Names={
        "左装饰","左手","左脸","左脸颊","左眼","嘴巴","右眼","右脸颊","右脸","右手","右装饰"
    };
    internal static readonly string[][] Options={
        new[]{"","✧","♪","♡","Σ","☆","✿","｡ﾟ","⋆","ヽ","～","★","୨","₊˚","˚✧","°˖✧"},
        new[]{"","ヽ","〜","ﾉ","╯","ヾ","╰","ᕦ","ᕙ","＼","⊂","づ","っ","o","ง","ฅ","╭","┐","ლ"},
        new[]{"(","（","[","ʕ","U","꒰","【","〔","〈","〘","|","༼",""},
        new[]{"","｡","*","〃","˶","◍","=","๑","灬","⁄⁄","´","˙",";","#","꒦ິ","✿"},
        new[]{"≧","•","◕","＾","T",">","˘","♡","￣","°","¬","◡","╥","✧","｀","ಠ","◉","◞","•̀","ಥ","ᵔ","´","✖","눈","⌒","⊙","Φ"},
        new[]{"▽","ω","ᴗ","‿","‿‿","∀","ヮ","﹏","_","д","ε","o","ᴥ","︿","人","へ","‸","ᗜ","ڡ","益","ロ","3","з","Д","ㅅ","﹃","×","·"},
        new[]{"≦","•","◕","＾","T","<","˘","♡","￣","°","¬","◡","╥","✧","´","ಠ","◉","`","◟","•́","ಥ","ᵔ","｀","✖","눈","⌒","⊙","Φ"},
        new[]{"","｡","*","〃","˶","◍","=","๑","灬","⁄⁄","｀","˙",";","#","꒦ິ","✿"},
        new[]{")","）","]","ʔ","U","꒱","】","〕","〉","〙","|","༽",""},
        new[]{"","ﾉ","〜","ノ","╯","ᕤ","ᕗ","／","⊃","づ","っ","o","ง","ฅ","╮","┌","ლ"},
        new[]{"","✧","♪","♡","☆","✿","ﾟ｡","⋆","～","★","୧","˚₊","✧˚","Zzz","︵ ┻━┻","⊃━☆","✧˖°"}
    };
    static CustomGenerator(){
        var options=Options.Select(row=>row.ToList()).ToArray();
        foreach(var pose in Presets){
            for(int i=0;i<11;i++)options[i].Add(pose.Parts[i]);
            foreach(var expr in pose.Expressions){
                var v=expr.Split(' ');
                for(int i=0;i<3;i++)options[i+4].Add(v[i]);
            }
            foreach(var cheeks in pose.Blush){
                var v=cheeks.Split(' ');
                options[3].Add(v[0]);options[7].Add(v[1]);
            }
        }
        for(int i=0;i<Generator.Items.Length;i++){
            foreach(string item in Generator.Items[i]){
                var values=new string[11];
                SetPart(values,i,item);
                for(int k=0;k<11;k++)if(values[k]!=null)options[k].Add(values[k]);
            }
        }
        for(int i=0;i<11;i++)Options[i]=options[i].Distinct().ToArray();
    }
    internal readonly string[] Value=new string[11];
    internal readonly bool[] Locked=new bool[11];
    readonly Random random=new Random();
    internal CustomGenerator(){Reset();}
    internal void Reset(){LoadPreset(0);}
    static readonly int[] Positions={2,4,5,1,0};
    static void SetPart(string[] values,int i,string item){
        int pos=Positions[i];
        string[] pair=item.Split(' ');
        values[pos]=pair[0];
        if(i!=2)values[10-pos]=pair[1];
        if(i==0){
            values[2]=pair[0].Substring(0,1);values[3]=pair[0].Substring(1);
            values[7]=pair[1].Substring(0,pair[1].Length-1);values[8]=pair[1].Substring(pair[1].Length-1);
        }
    }
    internal void Import(Generator simple) {
        LeftIn=RightIn=false;ActionIndex=-1;
        for(int i=0;i<Positions.Length;i++){
            int pos=Positions[i];
            SetPart(Value,i,Generator.Items[i][simple.Index[i]]);
            Locked[pos]=Locked[10-pos]=simple.Locked[i];
        }
        Locked[3]=Locked[7]=simple.Locked[0]&&(Value[3].Length>0||Value[7].Length>0);
    }
    static readonly int[] Features={4,5,6},Cheeks={3,7};
    // Prefer a compatible opposite eye/cheek if just one of the pair is pinned.
    void Vary(string[] combinations,int[] slots){
        int best=-1,seen=0;
        string[] pick=null;
        foreach(string combination in combinations){
            var parts=combination.Split(' ');
            int match=0;
            bool change=false;
            for(int j=0;j<slots.Length;j++){
                int slot=slots[j];
                if(Locked[slot] && Value[slot]==parts[j])match++;
                if(!Locked[slot] && Value[slot]!=parts[j])change=true;
            }
            int score=match*2+(change?1:0);
            if(score<best)continue;
            if(score>best){best=score;seen=0;}
            if(random.Next(++seen)==0)pick=parts;
        }
        for(int j=0;j<slots.Length;j++)if(!Locked[slots[j]])Value[slots[j]]=pick[j];
    }
    internal bool Roll(bool faceOnly=false) {
        string before=Build();
        if(!faceOnly){
            // If either hand is locked, retain its placement and the matching gesture.
            var available=Enumerable.Range(0,Presets.Length).Where(i=>{
                Pose candidate=Presets[i];
                if(Locked[1]&&candidate.LeftIn!=LeftIn || Locked[9]&&candidate.RightIn!=RightIn)return false;
                foreach(int slot in new[]{0,1,2,8,9,10})
                    if(Locked[slot]&&candidate.Parts[slot]!=Value[slot])return false;
                return i!=ActionIndex;
            }).ToArray();
            if(available.Length>0){
                ActionIndex=available[random.Next(available.Length)];
                var pose=Presets[ActionIndex];
                LeftIn=pose.LeftIn;RightIn=pose.RightIn;
                foreach(int slot in new[]{0,1,2,8,9,10})Value[slot]=pose.Parts[slot];
            }
        }
        var style=Presets[ActionIndex<0?2:ActionIndex];
        Vary(style.Expressions,Features);
        Vary(style.Blush,Cheeks);
        return Build()!=before;
    }
    internal string Build(){return Pose.Assemble(Value,LeftIn,RightIn);}
}
