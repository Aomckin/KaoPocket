using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using System.Linq;

internal sealed class Face {
    internal string Text, Title, Search, Flat;
    internal int Categories;
    internal Face(string text, string title, string search, int categories) {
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
    internal bool Flypy;
    readonly Dictionary<string,string> pinyin=new Dictionary<string,string>();
    internal static string Fold(string value) {
        return String.Concat(value.ToLowerInvariant().Where(c => !Char.IsWhiteSpace(c)));
    }
    static IEnumerable<string> Lines(string name) {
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
    internal Library(string folder) {
        Folder = folder;
        var tags = Lines("tags").ToDictionary(s=>Words(s)[0], s=>s);
        var groups = Lines("categories").ToDictionary(s=>Words(s)[0], s=>s);
        var indexes = new Dictionary<string,int>();
        foreach (string line in Lines("categories")) {
            var fields = Words(line);
            indexes.Add(fields[0],Categories.Count);
            Categories.Add(fields[1]);
        }
        foreach (string line in Lines("faces")) {
            var row = line.Split('\t');
            string text = Unescape(row[0]);
            if (Escape(text)!=row[0]) throw new InvalidDataException("词库转义错误");
            var keywords = new List<string>{row[3]};
            int mask = 0;
            foreach (string slug in Words(row[1])) {
                mask |= 1 << indexes[slug];
                keywords.Add(groups[slug]);
            }
            foreach (string tag in Words(row[2])) keywords.Add(tags[tag]);
            if(row[4]!="-") keywords.Add(row[4]);
            string title = Words(keywords.Last())[row[4]=="-" ? 1 : 0];
            var entry = new Face(text,title,string.Join(" ",keywords),mask);
            ByText.Add(text,entry);
            All.Add(entry);
        }
        if(All.Count!=1708 || tags.Count!=231 || groups.Count!=23) throw new InvalidDataException("词库不完整");
        foreach(string row in Lines("codes")){
            int pos=row.IndexOf(' ');
            pinyin.Add(row.Substring(0,pos),row.Substring(pos+1));
        }
        ReadList("stars",Stars);
        ReadList("recent",Recent);
    }
    internal Face Get(string text) {
        Face known;
        return ByText.TryGetValue(text,out known) ? known : new Face(text,"我的创作","我的创作 自制 生成器",0);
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
            if (s.Length<=160 && seen.Add(s)) list.Add(Get(s));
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
    internal bool Starred(Face f) { return Stars.Exists(x=>x.Text==f.Text); }
    internal bool Toggle(Face f) {
        if (Stars.RemoveAll(x=>x.Text==f.Text)==0) Stars.Insert(0,f);
        return Save("stars",string.Join("\n",Stars.Select(x=>Escape(x.Text))));
    }
    internal bool Used(Face f) {
        Recent.RemoveAll(x=>x.Text==f.Text);
        Recent.Insert(0,f);
        if(Recent.Count>48) Recent.RemoveRange(48,Recent.Count-48);
        return Save("recent",string.Join("\n",Recent.Select(x=>Escape(x.Text))));
    }
    internal List<Face> Find(int tab,int category,string query) {
        var src=tab==1?Stars:tab==2?Recent:All;
        var q=Fold(query);
        var tokens=query.ToLowerInvariant().Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
        var direct=new List<Face>();
        var matched=new HashSet<string>();
        if(q.Length>0 && q.All(c=>c>='a'&&c<='z')){
            foreach(var code in Flypy?new[]{"@"+q,q}:new[]{q}){
                string ids;
                if(!pinyin.TryGetValue(code,out ids))continue;
                foreach(string part in ids.Split(',')){
                    var face=All[int.Parse(part)];
                    if(category!=0&&(face.Categories&(1<<category))==0)continue;
                    if(tab!=0&&!src.Any(f=>f.Text==face.Text))continue;
                    if(matched.Add(face.Text))direct.Add(face);
                }
            }
        }
        var exact=new List<Face>();
        var result=new List<Face>();
        foreach (Face f in src) {
            if(matched.Count>0 && matched.Contains(f.Text))continue;
            if(category!=0 && (f.Categories & (1<<category))==0) continue;
            if(q.Length==0) {result.Add(f);continue;}
            if(f.Text==query || f.Title==query) {direct.Add(f);continue;}
            if(f.Flat.Contains(q) || f.Title.Contains(q)) {exact.Add(f);continue;}
            bool match=true;
            foreach(string part in tokens) if(!f.Search.Contains(part) && !f.Flat.Contains(part)) { match=false;break; }
            if(match) result.Add(f);
        }
        direct.AddRange(exact);
        direct.AddRange(result);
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
    internal readonly int[] Index=new int[5];
    internal readonly bool[] Locked=new bool[5];
    readonly Random random=new Random();
    internal string Build() {
        string value=Items[2][Index[2]];
        foreach(int i in new[]{1,0,3,4}) value=Items[i][Index[i]].Replace(" ",value);
        return value;
    }
    internal void Roll() {
        for(int i=0;i<Items.Length;i++) if(!Locked[i]) Index[i]=(Index[i]+random.Next(1,Items[i].Length))%Items[i].Length;
    }
}

// Outer decoration, arm, outline, cheek, eye, mouth and the matching right-hand slots.
internal sealed class CustomGenerator {
    internal static readonly string[][] Presets={
        new[]{"掀桌","", "", "(╯","","°","□","°","",")","╯","︵ ┻━┻"},
        new[]{"魔法棒","✧","╰","(","","◕","ヮ","◕","",")","つ","━━☆ﾟ.*･｡ﾟ"},
        new[]{"猫猫打招呼","", "ฅ","(","=","＾","･ω･","＾","=",")","ﾉ","♡"},
        new[]{"小熊抱抱","♡","⊂","ʕ","","•","ᴥ","•","","ʔ","⊃","♡"},
        new[]{"委屈落泪","｡ﾟ","", "(","","ﾟ´","Д","｀ﾟ","",")","","ﾟ｡"},
        new[]{"撒花","", "", "(ﾉ","","´","ヮ","｀","",")","ﾉ","*:･ﾟ✧"},
        new[]{"举起双拳","","ᕦ","(","","ò","_","ó","ˇ",")","ᕤ",""},
        new[]{"星星眼","⋆｡°✩","","꒰","˶","✧","ᗜ","✧","˶","꒱","","✩°｡⋆"}
    };
    internal void LoadPreset(int n){
        Array.Copy(Presets[n],1,Value,0,Value.Length);
        Array.Clear(Locked,0,Locked.Length);
    }
    internal static readonly string[] Names={
        "左装饰","左手","左脸","左脸颊","左眼","嘴巴","右眼","右脸颊","右脸","右手","右装饰"
    };
    internal static readonly string[][] Options={
        new[]{"","✧","♪","♡","Σ","☆","✿","｡ﾟ","⋆","ヽ","～","★","୨","₊˚","˚✧","°˖✧"},
        new[]{"","ヽ","ヾ","╰","ᕦ","ᕙ","＼","⊂","づ","っ","o","ง","ฅ","╭","┐","ლ"},
        new[]{"(","（","[","ʕ","U","꒰","【","〔","〈","〘","|","༼",""},
        new[]{"","｡","*","〃","˶","◍","=","๑","灬","⁄⁄","´","˙",";","#","꒦ິ","✿"},
        new[]{"≧","•","◕","＾","T",">","˘","♡","￣","°","¬","◡","╥","✧","｀","ಠ","◉","◞","•̀","ಥ","ᵔ","´","✖","눈","⌒","⊙","Φ"},
        new[]{"▽","ω","ᴗ","‿","∀","ヮ","﹏","_","д","ε","o","ᴥ","︿","人","へ","‸","ᗜ","ڡ","益","ロ","3","з","Д","ㅅ","﹃","×","·"},
        new[]{"≦","•","◕","＾","T","<","˘","♡","￣","°","¬","◡","╥","✧","´","ಠ","◉","◟","•́","ಥ","ᵔ","｀","✖","눈","⌒","⊙","Φ"},
        new[]{"","｡","*","〃","˶","◍","=","๑","灬","⁄⁄","｀","˙",";","#","꒦ິ","✿"},
        new[]{")","）","]","ʔ","U","꒱","】","〕","〉","〙","|","༽",""},
        new[]{"","ﾉ","ノ","╯","ᕤ","ᕗ","／","⊃","づ","っ","o","ง","ฅ","╮","┌","ლ"},
        new[]{"","✧","♪","♡","☆","✿","ﾟ｡","⋆","～","★","୧","˚₊","✧˚","Zzz","︵ ┻━┻","⊃━☆","✧˖°"}
    };
    internal readonly string[] Value=new string[11];
    internal readonly bool[] Locked=new bool[11];
    readonly Random random=new Random();
    internal CustomGenerator(){Reset();}
    internal void Reset(){
        Array.Clear(Locked,0,Locked.Length);
        string[] values={"✧","╰","(","˶","ᵔ","ᗜ","ᵔ","˶",")","╯","♡"};
        Array.Copy(values,Value,Value.Length);
    }
    internal void Import(Generator simple) {
        Array.Clear(Locked,0,Locked.Length);
        int[] positions={2,4,5,1,0};
        Value[3]=Value[7]="";
        for(int i=0;i<positions.Length;i++){
            int pos=positions[i];
            string[] pair=Generator.Items[i][simple.Index[i]].Split(' ');
            Value[pos]=pair[0];
            if(i!=2)Value[10-pos]=pair[1];
            Locked[pos]=Locked[10-pos]=simple.Locked[i];
            if(i==0 && pair[0].Length>1 && pair[1].Length>1){
                Value[2]=pair[0].Substring(0,1);Value[3]=pair[0].Substring(1);
                Value[7]=pair[1].Substring(0,pair[1].Length-1);Value[8]=pair[1].Substring(pair[1].Length-1);
                Locked[3]=Locked[7]=simple.Locked[0];
            }
        }
    }
    internal void Roll() {
        // Coordinate the outline when both sides are free. All other slots vary independently.
        for(int i=0;i<Value.Length;i++) {
            if(Locked[i])continue;
            if(i==8 && !Locked[2]){Value[i]=Options[8][Array.IndexOf(Options[2],Value[2])];continue;}
            string[] candidates=Options[i];
            int next=random.Next(candidates.Length);
            if((i==0||i==3||i==7||i==10) && random.Next(3)==0)next=0;
            Value[i]=candidates[next];
        }
    }
    internal string Build(){return String.Concat(Value);}
}
