using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

internal sealed class Pocket : Form {
    const int Hot=0x312;
    internal const string Caption="颜文字口袋 · KaoPocket";
    readonly Library db;
    readonly Generator gen=new Generator();
    readonly CustomGenerator solo=new CustomGenerator(),leftFace=new CustomGenerator(),rightFace=new CustomGenerator();
    CustomGenerator custom;
    int scene=-1;
    string join="";
    static readonly string[] Scenes={"贴贴","亲亲","击掌","安慰","干杯","送花"};
    readonly Button pairMode;
    void Pair(int kind){
        scene=kind;
        custom=kind<0?solo:leftFace;
        if(kind>=0){
            // Keep two complete editors so each side has its own locks and hand placement.
            leftFace.LoadPreset(0);rightFace.LoadPreset(0);
            foreach(var side in new[]{leftFace,rightFace}){
                side.LeftIn=side.RightIn=false;
                side.Value[1]=side.Value[9]=side.Value[3]=side.Value[7]="";
            }
            join="";
            switch(kind){
                case 0:
                    leftFace.Value[4]=leftFace.Value[6]="ˊ";leftFace.Value[5]="ᵕ";
                    rightFace.Value[4]=rightFace.Value[6]="˘";rightFace.Value[5]="ω";
                    rightFace.Value[10]="♡";break;
                case 1:
                    leftFace.Value[4]=leftFace.Value[6]="˘";leftFace.Value[5]="³";join="♡";
                    rightFace.Value[3]=rightFace.Value[7]="〃";break;
                case 2:
                    leftFace.Value[9]="人";rightFace.Value[4]="≧";rightFace.Value[5]="ω";rightFace.Value[6]="≦";
                    rightFace.Value[9]="ﾉ";break;
                case 3:
                    leftFace.Value[9]="ノ";rightFace.LoadPreset(7);break;
                case 4:
                    leftFace.Value[9]="っ旦";join="☆";rightFace.Value[1]="旦⊂";break;
                case 5:
                    leftFace.Value[9]="つ";join="✿";rightFace.Value[1]="⊂";break;
            }
        }
        SyncCustom();
    }
    readonly Panel basicPane=new Panel(),detailPane=new Panel();
    readonly ComboBox[] fields=new ComboBox[11];
    readonly CheckBox[] pins=new CheckBox[11];
    readonly Button simpleMode,detailMode;
    readonly Button[] gestures=new Button[3],hands=new Button[2];
    readonly Button basicRoll,faceRoll,actionRoll;
    readonly Label tip;
    readonly Font previewFont=new Font("Segoe UI",19f);
    readonly Font previewEmoji=new Font("Segoe UI Emoji",19f);
    readonly ToolTip fullText=new ToolTip();
    bool detailed,syncing;
    readonly Panel browser=new Panel(),maker=new Panel();
    readonly TextBox search=new TextBox{BorderStyle=BorderStyle.None,MaxLength=120};
    readonly ComboBox categories=new ComboBox(),quality=new ComboBox();
    readonly Button[] tabs=new Button[4];
    readonly CheckBox[] locks=new CheckBox[5];
    readonly ComboBox[] choices=new ComboBox[5];
    readonly Tiles tiles=new Tiles();
    readonly Timer pasteTimer=new Timer{Interval=35};
    readonly Timer notice=new Timer{Interval=1700};
    readonly Label hint=new Label(),pager=new Label(),preview=new Label(),status=new Label();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly NotifyIcon tray;
    readonly Button save;
    readonly ToolStripMenuItem hotMenu=new ToolStripMenuItem("呼出快捷键");
    readonly ToolStripMenuItem copyOnly=new ToolStripMenuItem("仅复制，不自动粘贴");
    readonly float scale;
    readonly bool testing;
    IntPtr target,focus;
    int tab,attempts;
    uint sequence;
    string hotKey="";
    bool leaving,changing;
    internal bool Registered {get{return hotKey.Length>0;}}
    internal string Shortcut {get{return Registered?"Ctrl + Alt + "+hotKey:"未设置热键";}}
    int Px(int n){return (int)Math.Round(n*scale);}
    T Put<T>(Control p,T item,int x,int y,int w,int h) where T:Control {
        item.SetBounds(Px(x),Px(y),Px(w),Px(h));p.Controls.Add(item);return item;
    }
    Button Btn(Control parent,string text,int x,int y,int w,int h,Action fn) {
        var btn=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Tiles.Ink,
            TabStop=false,Cursor=Cursors.Hand,UseMnemonic=false};
        btn.FlatAppearance.BorderSize=0;btn.FlatAppearance.MouseOverBackColor=Tiles.Tint;
        btn.Click+=delegate{fn();};
        return Put(parent,btn,x,y,w,h);
    }
    static void Accent(Button b) {
        b.ForeColor=Color.White;b.BackColor=Tiles.Blue;
        b.FlatAppearance.MouseOverBackColor=Color.FromArgb(63,69,197);
    }
    Label TextAt(Control parent,string text,int x,int y,int w,int h) {
        return Put(parent,new Label{Text=text,ForeColor=Tiles.Muted,TextAlign=ContentAlignment.MiddleLeft},x,y,w,h);
    }
    internal Pocket(Library library,bool test) {
        db=library;testing=test;custom=solo;
        AutoScaleMode=AutoScaleMode.None;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f;
        Font=new Font("Microsoft YaHei UI",9.5f);
        ForeColor=Tiles.Ink;BackColor=Tiles.Ground;
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;TopMost=true;
        Text=Caption;KeyPreview=true;
        ClientSize=new Size(Px(586),Px(492));
        using(var stream=typeof(Pocket).Assembly.GetManifestResourceStream("cat"))
        using(var bitmap=new Bitmap(stream)) {
            IntPtr handle=bitmap.GetHicon();
            try {Icon=(Icon)Icon.FromHandle(handle).Clone();}
            finally {Native.DestroyIcon(handle);}
        }
        var bar=Put(this,new Panel{BackColor=Color.White},1,1,584,48);
        var logo=Put(bar,new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},13,8,32,32);
        var title=TextAt(bar,"颜文字口袋",52,0,115,48);
        DragHandle(bar);DragHandle(logo);DragHandle(title);
        title.Font=new Font(Font.FontFamily,12f,FontStyle.Bold);title.ForeColor=Tiles.Ink;
        string[] names={"全部","收藏","最近","生成器"};
        for(int i=0;i<4;i++){
            int j=i;tabs[i]=Btn(bar,names[i],176+i*72,7,68,34,()=>Switch(j));
        }
        Btn(bar,"•••",487,6,42,36,()=>menu.Show(this,new Point(Px(475),Px(43))));
        Btn(bar,"×",535,6,40,36,Dismiss).Font=new Font("Segoe UI",15f);
        Put(this,browser,1,49,584,441);
        Put(this,maker,1,49,584,441);
        var strip=Put(browser,new Panel{BackColor=Color.White},14,12,307,36);
        TextAt(strip,"搜索",10,0,48,36).ForeColor=Tiles.Blue;
        Put(strip,search,58,7,211,26);search.Font=new Font(Font.FontFamily,11f);search.ForeColor=Tiles.Ink;
        Btn(strip,"×",271,1,35,34,()=>{search.Clear();search.Focus();});
        categories.DropDownStyle=ComboBoxStyle.DropDownList;categories.FlatStyle=FlatStyle.Flat;
        categories.IntegralHeight=false;categories.DropDownHeight=Px(320);
        categories.Font=new Font(Font.FontFamily,10.5f);
        categories.Items.AddRange(db.Categories.ToArray());categories.SelectedIndex=0;
        Put(browser,categories,332,16,120,33);
        quality.DropDownStyle=ComboBoxStyle.DropDownList;quality.FlatStyle=FlatStyle.Flat;
        quality.Font=categories.Font;quality.AccessibleName="质量分级";
        quality.Items.Add("全部档位");quality.Items.AddRange(Library.Grades);quality.Items.Add("精选");quality.SelectedIndex=0;
        fullText.SetToolTip(quality,"按样式筛选。精选优先收录简短、适合聊天的纯表情。");
        Put(browser,quality,462,16,107,33);
        quality.SelectionChangeCommitted+=delegate{Filter();BeginInvoke((Action)(()=>search.Focus()));};
        categories.SelectionChangeCommitted+=delegate{Filter();BeginInvoke((Action)(()=>search.Focus()));};
        search.TextChanged+=delegate{if(!changing)Filter();};
        tiles.Favorite=db.Starred;tiles.Pick=Use;
        tiles.FlipStar=ToggleStar;tiles.RefreshFooter=Footer;
        Put(browser,tiles,10,57,564,340);
        Put(browser,hint,14,398,379,39);hint.ForeColor=Tiles.Muted;
        hint.Font=new Font(Font.FontFamily,8.5f);hint.TextAlign=ContentAlignment.MiddleLeft;
        Btn(browser,"‹",397,402,32,30,()=>Page(-1));
        Put(browser,pager,430,402,104,30);pager.TextAlign=ContentAlignment.MiddleCenter;
        Btn(browser,"›",536,402,32,30,()=>Page(1));
        simpleMode=Btn(maker,"简单",15,10,82,34,()=>Mode(false));
        detailMode=Btn(maker,"复杂",15,48,82,34,()=>Mode(true));
        Put(maker,preview,106,10,359,72);preview.BackColor=Tiles.Tint;
        preview.Paint+=delegate(object sender,PaintEventArgs e){
            var r=preview.ClientRectangle;r.Inflate(-Px(6),-Px(3));
            string value=Expression();
            if(value.Length>26) {
                int split=value.Length/2;
                if(Char.IsLowSurrogate(value[split]))split++;
                value=value.Insert(split,"\n");
            }
            Tiles.DrawExpression(e.Graphics,value,value.Any(Char.IsHighSurrogate)?previewEmoji:previewFont,r);
        };
        save=Btn(maker,"♡ 收藏",475,10,94,72,ToggleStar);
        Put(maker,basicPane,0,88,584,264);
        Put(maker,detailPane,0,88,584,264);
        for(int i=0;i<5;i++){
            int j=i,y=8+i*51;
            TextAt(basicPane,Generator.Names[i],62,y,58,35);
            Btn(basicPane,"‹",128,y,42,35,()=>Cycle(j,-1));
            var box=new ComboBox{FlatStyle=FlatStyle.Flat,DropDownStyle=ComboBoxStyle.DropDownList,Font=new Font("Segoe UI",12f)};
            foreach(string value in Generator.Items[i])box.Items.Add(value==" "?"无":value.Replace(" ","　"));
            box.SelectedIndex=0;choices[i]=Put(basicPane,box,181,y+2,167,32);
            box.SelectedIndexChanged+=delegate{gen.Index[j]=box.SelectedIndex;Preview();};
            Btn(basicPane,"›",360,y,42,35,()=>Cycle(j,1));
            locks[i]=Put(basicPane,new CheckBox{Text="锁定",ForeColor=Tiles.Muted},437,y,85,35);
            locks[i].CheckedChanged+=delegate{gen.Locked[j]=locks[j].Checked;};
        }
        for(int i=0;i<gestures.Length;i++){
            int index=i;
            Pose pose=CustomGenerator.Presets[i];
            gestures[i]=Btn(detailPane,pose.Name+"  "+pose.Sample,15+i*187,1,180,33,()=>{
                if(scene<0)custom.LoadPreset(index);
                else if(index==2){Pair(-1);return;}
                else custom=index==0?leftFace:rightFace;
                SyncCustom();
            });
        }
        for(int row=0;row<6;row++){
            AddField(row,15,39+row*37);
            if(row!=5)AddField(10-row,302,39+row*37);
        }
        var interactions=new ContextMenuStrip();
        for(int i=0;i<Scenes.Length;i++){
            int n=i;
            interactions.Items.Add(Scenes[n],null,delegate{Pair(n);});
        }
        pairMode=Btn(detailPane,"双人互动 ▾",302,224,137,33,()=>{});
        pairMode.Click+=delegate{interactions.Show(pairMode,new Point(0,pairMode.Height));};
        pairMode.Disposed+=delegate{interactions.Dispose();};
        var presets=new ContextMenuStrip();
        presets.Items.Add("从简单档载入",null,delegate{custom.Import(gen);SyncCustom();Info("已载入简单档的表情和锁定状态");});
        presets.Items.Add(new ToolStripSeparator());
        var menus=CustomGenerator.Presets.Select(p=>p.Group).Distinct()
            .ToDictionary(name=>name,name=>new ToolStripMenuItem(name));
        foreach(var menuItem in menus.Values)presets.Items.Add(menuItem);
        for(int index=0;index<CustomGenerator.Presets.Length;index++){
            int n=index;
            var values=CustomGenerator.Presets[index];
            menus[values.Group].DropDownItems.Add(values.Name+"     "+values.Sample,null,delegate{
                custom.LoadPreset(n);SyncCustom();
            });
        }
        var load=Btn(detailPane,"更多动作 ▾",448,224,121,33,()=>{});
        load.Click+=delegate{presets.Show(load,new Point(0,load.Height));};
        load.Disposed+=delegate{presets.Dispose();};
        Btn(maker,"重置",15,358,75,40,()=>{
            if(detailed){if(scene>=0)Pair(scene);else{custom.Reset();SyncCustom();}return;}
            for(int i=0;i<5;i++){locks[i].Checked=false;choices[i].SelectedIndex=0;}Preview();
        });
        basicRoll=Btn(maker,"随机生成",100,358,203,40,()=>{
            if(gen.Locked.All(x=>x)){Info("请先解除一个锁定");return;}
            gen.Roll();for(int i=0;i<5;i++) choices[i].SelectedIndex=gen.Index[i];Preview();
        });
        faceRoll=Btn(maker,"只换表情",100,358,97,40,()=>VaryPose(true));
        actionRoll=Btn(maker,"随机动作",206,358,97,40,()=>VaryPose(false));
        Btn(maker,"只复制",313,358,98,40,()=>Use(true));
        Accent(Btn(maker,"使用颜文字",421,358,148,40,()=>Use(false)));
        tip=TextAt(maker,"",15,402,554,35);
        Mode(false);
        Put(this,status,12,450,380,36);status.TextAlign=ContentAlignment.MiddleLeft;status.ForeColor=Tiles.Blue;
        status.Hide();status.BringToFront();
        notice.Tick+=delegate{notice.Stop();status.Hide();};
        pasteTimer.Tick+=delegate{TryPaste();};
        menu.Items.Add("打开颜文字口袋",null,delegate{Popup(false);});
        menu.Items.Add(hotMenu);
        var scheme=new ToolStripMenuItem("输入方案");
        var full=new ToolStripMenuItem("全拼（默认）");
        var fly=new ToolStripMenuItem("小鹤双拼（兼容全拼）");
        scheme.DropDownItems.Add(full);scheme.DropDownItems.Add(fly);
        menu.Items.Add(scheme);
        var manage=new ToolStripMenuItem("管理输入法…");
        menu.Items.Add(manage);
        var startup=new ToolStripMenuItem("登录时启动托盘");
        menu.Items.Add(startup);
        menu.Opening+=delegate{
            try{
                bool installed=!testing&&Setup.Installed();
                manage.Text=installed?"输入法已安装 · 管理…":"安装或更新输入法…";
                startup.Visible=installed;
                startup.Checked=installed&&Setup.StartsAtLogin();
            }catch(Exception){manage.Text="管理输入法…";startup.Visible=false;}
        };
        startup.Click+=delegate{
            if(testing)return;
            try{
                Setup.SetStartup(!startup.Checked);
                startup.Checked=Setup.StartsAtLogin();
            }catch(Exception e){Warn("无法更新登录启动设置："+e.Message);}
        };
        manage.Click+=delegate{
            if(!testing)Setup.Run(new[]{"--setup"});
        };
        var history=new ToolStripMenuItem("记录最近使用的颜文字"){CheckOnClick=true};
        if(!testing)db.RecordRecent=!Object.Equals(Microsoft.Win32.Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\KaoPocket","RecordRecent",1),0);
        history.Checked=db.RecordRecent;
        history.Click+=delegate{
            try{
                if(!testing)Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Software\KaoPocket","RecordRecent",history.Checked?1:0);
                db.RecordRecent=history.Checked;
            }catch(UnauthorizedAccessException){history.Checked=db.RecordRecent;Warn("无法保存记录偏好");}
        };
        menu.Items.Add(history);
        var remember=new ToolStripMenuItem("优先显示最近用过的表情"){CheckOnClick=true};
        if(!testing)db.Remember=!Object.Equals(Microsoft.Win32.Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\KaoPocket","Learn",1),0);
        remember.Checked=db.Remember;
        remember.Click+=delegate{
            try{
                if(!testing)Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Software\KaoPocket","Learn",remember.Checked?1:0);
                db.Remember=remember.Checked;if(tab!=3)Filter();
            }catch(UnauthorizedAccessException){remember.Checked=db.Remember;Warn("无法保存候选偏好");}
        };
        menu.Items.Add(remember);
        if(!testing)db.Flypy=Object.Equals(Microsoft.Win32.Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\KaoPocket","Flypy",0),1);
        full.Checked=!db.Flypy;fly.Checked=db.Flypy;
        EventHandler setMode=(sender,args)=>{
            bool selected=sender==fly;
            try{
                if(!testing)Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Software\KaoPocket","Flypy",selected?1:0);
                full.Checked=!selected;fly.Checked=selected;db.Flypy=selected;
                if(tab!=3)Filter();
            }catch(UnauthorizedAccessException){Warn("无法保存输入方案");}
        };
        full.Click+=setMode;fly.Click+=setMode;
        foreach(string letter in new[]{"K","J","Q","Y","M","U","O"}){
            string key=letter;
            hotMenu.DropDownItems.Add("Ctrl + Alt + "+key,null,delegate{
                if(key!=hotKey && !Bind(key)) Warn("这个快捷键已被占用，请换一个。");
                else if(!db.Save("hotkey",key))Warn("快捷键已更改，但无法保存。");
            });
        }
        copyOnly.CheckOnClick=true;copyOnly.Checked=db.ReadSetting("mode")=="copy";
        copyOnly.CheckedChanged+=delegate{
            if(!db.Save("mode",copyOnly.Checked?"copy":"paste"))Warn("无法保存偏好。");
            Footer();
        };
        menu.Items.Add(copyOnly);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出颜文字口袋",null,delegate{leaving=true;Close();Application.ExitThread();});
        tray=new NotifyIcon{Icon=Icon,Text="颜文字口袋",ContextMenuStrip=menu};
        tray.MouseClick+=delegate(object o,MouseEventArgs e){if(e.Button==MouseButtons.Left)Popup(false);};
        Switch(0);
        if(!testing){
            string preferred=db.ReadSetting("hotkey");
            if(preferred.Length!=1 || !"KJQYMUO".Contains(preferred))preferred="K";
            foreach(string key in new[]{preferred,"K","J","Q","Y","M","U","O"})if(Bind(key))break;
            tray.Visible=true;
            if(preferred!=hotKey) Warn(Registered?"首选快捷键已占用，改用 "+Shortcut:"快捷键均被占用，请从托盘打开。");
        }
    }
    bool Bind(string key) {
        int id=key[0];
        if(!Native.RegisterHotKey(Handle,id,0x4003,(uint)id))return false;
        if(Registered)Native.UnregisterHotKey(Handle,hotKey[0]);
        hotKey=key;
        foreach(ToolStripMenuItem item in hotMenu.DropDownItems)item.Checked=item.Text==Shortcut;
        tray.Text="颜文字口袋  "+Shortcut;return true;
    }
    internal void Warn(string message){
        if(testing)return;
        tray.ShowBalloonTip(2200,"颜文字口袋",message,ToolTipIcon.Info);
    }
    void Info(string message) {
        notice.Stop();status.Text=message;status.Show();notice.Start();
    }
    void Cycle(int i,int step) {
        var box=choices[i];box.SelectedIndex=(box.SelectedIndex+step+box.Items.Count)%box.Items.Count;
    }
    void AddField(int i,int x,int y) {
        if(i==1||i==9){
            var hand=Btn(detailPane,"",x,y+1,60,30,()=>{
                if(i==1)custom.LeftIn=!custom.LeftIn;else custom.RightIn=!custom.RightIn;
                SyncCustom();
            });
            hands[i==1?0:1]=hand;
            hand.ForeColor=Tiles.Blue;
            fullText.SetToolTip(hand,"点击切换手在括号内或括号外");
        }else TextAt(detailPane,CustomGenerator.Names[i],x,y,62,33);
        var field=new ComboBox{DropDownStyle=ComboBoxStyle.DropDown,FlatStyle=FlatStyle.Flat,
            MaxLength=10,Font=new Font("Segoe UI",11f),AccessibleName=CustomGenerator.Names[i]};
        field.Items.AddRange(CustomGenerator.Options[i]);
        fields[i]=Put(detailPane,field,x+64,y+2,129,31);
        pins[i]=Put(detailPane,new CheckBox{Text="锁定",ForeColor=Tiles.Muted},x+202,y,69,33);
        pins[i].CheckedChanged+=delegate{if(!syncing)custom.Locked[i]=pins[i].Checked;};
        field.TextChanged+=delegate{if(!syncing){custom.Value[i]=field.Text;Preview();}};
    }
    void VaryPose(bool faceOnly){
        if(!custom.Roll(faceOnly))Info("当前组合无法继续变化，试试解除部分锁定");
        SyncCustom();
    }
    void SyncCustom(){
        syncing=true;
        pairMode.Text=scene<0?"双人互动 ▾":Scenes[scene]+" ▾";
        if(detailed)tip.Text=scene<0?"共 "+CustomGenerator.Presets.Length+" 种动作。点左手、右手切换内外，或在双人互动里分别编辑。":"当前编辑"+(custom==leftFace?"左边":"右边")+"。只换表情会保留动作，重置会还原两张脸。";
        hands[0].Text=custom.LeftIn?"左手·内":"左手·外";
        hands[1].Text=custom.RightIn?"右手·内":"右手·外";
        for(int i=0;i<gestures.Length;i++){
            bool active=scene<0?custom.ActionIndex==i:(i==0&&custom==leftFace)||(i==1&&custom==rightFace);
            var pose=CustomGenerator.Presets[i];
            gestures[i].Text=scene<0?pose.Name+"  "+pose.Sample:i==0?"编辑左边":i==1?"编辑右边":"返回单人";
            gestures[i].ForeColor=active?Tiles.Blue:Tiles.Ink;
            gestures[i].BackColor=active?Tiles.Tint:Color.White;
        }
        for(int i=0;i<fields.Length;i++){
            int exact=Array.IndexOf(CustomGenerator.Options[i],custom.Value[i]);
            fields[i].SelectedIndex=exact;
            if(exact<0)fields[i].Text=custom.Value[i];
            pins[i].Checked=custom.Locked[i];
        }
        syncing=false;Preview();
    }
    void Mode(bool value){
        detailed=value;
        basicPane.Visible=!value;detailPane.Visible=value;
        basicRoll.Visible=!value;faceRoll.Visible=actionRoll.Visible=value;
        simpleMode.BackColor=value?Color.White:Tiles.Tint;simpleMode.ForeColor=value?Tiles.Muted:Tiles.Blue;
        detailMode.BackColor=value?Tiles.Tint:Color.White;detailMode.ForeColor=value?Tiles.Blue:Tiles.Muted;
        tip.Text=value?"点左手、右手切换内外。只换表情会保留手势和装饰。":
            "从词库提取了 "+Generator.Matches.Length+" 组常用五官。锁定喜欢的部件，再随机生成。";
        status.Hide();SyncCustom();
    }
    string Expression(){return !detailed?gen.Build():scene<0?solo.Build():leftFace.Build()+join+rightFace.Build();}
    void Preview() {
        string value=Expression();
        preview.AccessibleName=value;fullText.SetToolTip(preview,value);preview.Invalidate();
        bool active=db.Starred(db.Get(value));
        save.Text=active?"♥ 已收藏":"♡ 收藏";save.ForeColor=active?Tiles.Pink:Tiles.Blue;
    }
    void Switch(int n) {
        tab=n;
        status.Hide();
        for(int i=0;i<tabs.Length;i++){
            tabs[i].BackColor=i==tab?Tiles.Tint:Color.White;
            tabs[i].ForeColor=i==tab?Tiles.Blue:Tiles.Muted;
        }
        maker.Visible=n==3;browser.Visible=n!=3;
        if(n==3){Preview();return;}
        changing=true;categories.SelectedIndex=quality.SelectedIndex=0;search.Clear();changing=false;
        Filter();search.Focus();
    }
    void Filter() {
        tiles.Empty=search.Text!=""||categories.SelectedIndex>0?"没有匹配项，换个关键词或分类试试":
            tab==1?"点击爱心或右键收藏颜文字":"使用过的颜文字会出现在这里";
        tiles.Rows=db.Find(tab,categories.SelectedIndex,search.Text,quality.SelectedIndex);
        tiles.Change(0);
    }
    void Footer() {
        int n=tiles.Rows.Count;
        pager.Text=n==0?"0 / 0":(tiles.Start/Tiles.Count+1)+" / "+((n+Tiles.Count-1)/Tiles.Count);
        hint.Text=n+" 条    ↑↓←→ 选择    "+(copyOnly.Checked||target==IntPtr.Zero?"Enter 复制":"Enter 粘贴    Ctrl+Enter 复制")+"    × 收起";
    }
    void Page(int d) {
        if(tiles.Rows.Count==0)return;
        int n=tiles.Start+d*Tiles.Count;
        if(n<0)n=(tiles.Rows.Count-1)/Tiles.Count*Tiles.Count;
        else if(n>=tiles.Rows.Count)n=0;
        tiles.Change(n);
    }
    Face Selected {get{return tab==3?db.Get(Expression()):tiles.Selected;}}
    void ToggleStar() {
        var item=Selected;if(item==null)return;
        if(string.IsNullOrWhiteSpace(item.Text)){Info("请先添加表情部件");return;}
        int old=tiles.Current;
        if(!db.Toggle(item))Info("无法保存收藏，请检查本地目录权限");
        if(tab==3)Preview();
        else if(tab==1){Filter();tiles.Change(old);}
        else tiles.Invalidate();
    }
    void Use(bool onlyCopy) {
        var f=Selected;if(f==null)return;
        if(string.IsNullOrWhiteSpace(f.Text)){Info("请先添加表情部件");return;}
        pasteTimer.Stop();
        try {
            if(!testing)Clipboard.SetDataObject(f.Text,true,4,20);
            sequence=Native.GetClipboardSequenceNumber();
        } catch(ExternalException) {Info("剪贴板正忙，请重试");return;}
        if(!db.Used(f))Warn("无法保存最近使用记录");
        if(onlyCopy||copyOnly.Checked){Info("已复制");return;}
        if(focus==IntPtr.Zero || !Native.IsWindowVisible(target) || !Native.SetForegroundWindow(target)){
            Info("已复制，请在输入框中按 Ctrl + V 粘贴。");return;
        }
        status.Hide();attempts=0;pasteTimer.Start();
    }
    void TryPaste() {
        if(++attempts<7 && (ModifierKeys!=Keys.None || Native.GetForegroundWindow()!=target))return;
        pasteTimer.Stop();
        if(!testing && !Native.Paste(target,focus,sequence))Info(Native.GetClipboardSequenceNumber()!=sequence?
            "剪贴板已变化，已取消粘贴。":"未能粘贴到原窗口，请手动按 Ctrl + V。");
    }
    Point Within(Point wanted,Rectangle area) {
        return new Point(Math.Max(area.Left,Math.Min(wanted.X,area.Right-Width)),
                         Math.Max(area.Top,Math.Min(wanted.Y,area.Bottom-Height)));
    }
    Point RestorePoint(Rectangle area) {
        string[] data=db.ReadSetting("position").Split(',');
        int x,y;
        if(data.Length==2 && int.TryParse(data[0],out x) && int.TryParse(data[1],out y))
            return Within(new Point(area.Left+x,area.Top+y),area);
        return Within(new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/3),area);
    }
    void StorePoint(Rectangle area) {
        db.Save("position",(Left-area.Left)+","+(Top-area.Top));
    }
    void DragHandle(Control grip) {
        grip.Cursor=Cursors.SizeAll;
        Point anchor=Point.Empty;
        bool moving=false;
        grip.MouseDown+=delegate(object sender,MouseEventArgs args) {
            if(args.Button!=MouseButtons.Left)return;
            anchor=PointToClient(grip.PointToScreen(args.Location));
            moving=true;grip.Capture=true;
        };
        grip.MouseMove+=delegate(object sender,MouseEventArgs args) {
            if(!moving || args.Button!=MouseButtons.Left)return;
            Point cursor=grip.PointToScreen(args.Location);
            Location=Within(new Point(cursor.X-anchor.X,cursor.Y-anchor.Y),Screen.FromPoint(cursor).WorkingArea);
        };
        grip.MouseCaptureChanged+=delegate{
            if(!moving || grip.Capture)return;
            moving=false;
            StorePoint(Screen.FromControl(this).WorkingArea);
        };
        grip.MouseUp+=delegate(object sender,MouseEventArgs args){
            if(moving && args.Button==MouseButtons.Left)grip.Capture=false;
        };
    }
    void SyncLists(){
        if(!db.RefreshLists()||!Visible)return;
        if(tab==3)Preview();
        else if(tab==1||tab==2||search.TextLength>0){
            int old=tiles.Current;
            Filter();tiles.Change(old);
        }else tiles.Invalidate();
    }
    protected override void OnActivated(EventArgs e){
        base.OnActivated(e);
        if(db!=null)SyncLists();
    }
    internal void OpenGenerator(){
        pasteTimer.Stop();
        var active=Native.GetForegroundWindow();
        if(active!=Handle){
            target=active;focus=Native.FocusOf(target);
            if(focus==IntPtr.Zero)target=IntPtr.Zero;
        }
        if(!Visible&&!testing)Location=RestorePoint(Screen.FromPoint(Cursor.Position).WorkingArea);
        db.RefreshLists();Switch(3);
        if(!Visible)Show();
        Native.SetForegroundWindow(Handle);Activate();
    }
    internal void Popup(bool capture) {
        if(Visible){
            if(capture)Dismiss();else Activate();
            return;
        }
        db.RefreshLists();
        target=capture?Native.GetForegroundWindow():IntPtr.Zero;
        focus=Native.FocusOf(target);
        if(focus==IntPtr.Zero || target==Handle){target=focus=IntPtr.Zero;}
        var area=(target==IntPtr.Zero?Screen.FromPoint(Cursor.Position):Screen.FromHandle(target)).WorkingArea;
        if(!testing)Location=RestorePoint(area);
        Switch(0);
        Show();Native.SetForegroundWindow(Handle);Activate();search.Focus();
    }
    void Dismiss() {
        pasteTimer.Stop();
        bool restore=Native.GetForegroundWindow()==Handle;
        Hide();
        if(restore && target!=IntPtr.Zero && Native.IsWindowVisible(target))Native.SetForegroundWindow(target);
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);e.Graphics.DrawRectangle(Pens.LightSteelBlue,0,0,Width-1,Height-1);
    }
    protected override void WndProc(ref Message m) {
        // WM_MOUSEACTIVATE arrives before a click transfers focus to the panel.
        // Don't redirect a later selection to a previously used chat window.
        if(m.Msg==0x21 && target!=IntPtr.Zero){
            var active=Native.GetForegroundWindow();
            if(active!=Handle && (active!=target || Native.FocusOf(target)!=focus)){
                pasteTimer.Stop();target=focus=IntPtr.Zero;Footer();
            }
        }
        if(m.Msg==0x8003){OpenGenerator();return;}
        if(m.Msg==0x8004){if(Visible)SyncLists();return;}
        if(m.Msg==0x8002){m.Result=Registered?(IntPtr)hotKey[0]:IntPtr.Zero;return;}
        if(m.Msg==Hot && Registered && m.WParam.ToInt32()==hotKey[0]){Popup(true);return;}
        if(m.Msg==0x8001){if(!Visible)Popup(false);else Activate();return;}
        if(m.Msg==0x20A && tab!=3 && !categories.DroppedDown){
            Page(((short)(m.WParam.ToInt64()>>16))>0?-1:1);return;
        }
        base.WndProc(ref m);
    }
    protected override bool ProcessCmdKey(ref Message m,Keys keys) {
        if(categories.DroppedDown||quality.DroppedDown||choices.Any(c=>c!=null && c.DroppedDown)||
           fields.Any(c=>c!=null && (c.DroppedDown || (c.ContainsFocus && Native.Composing(Native.FocusOf(Handle)))))||
           (search.Focused&&Native.Composing(search.Handle)))return base.ProcessCmdKey(ref m,keys);
        switch(keys) {
            case Keys.Enter:Use(false);return true;
            case Keys.Control|Keys.Enter:Use(true);return true;
            case Keys.Control|Keys.D:ToggleStar();return true;
            case Keys.Control|Keys.Tab:Switch((tab+1)%4);return true;
            case Keys.Control|Keys.F:if(tab==3)Switch(0);search.Focus();search.SelectAll();return true;
        }
        if(tab!=3 && !categories.Focused && !quality.Focused){
            switch(keys) {
                case Keys.Up:tiles.Change(tiles.Current-3);return true;
                case Keys.Down:tiles.Change(tiles.Current+3);return true;
                case Keys.Left:tiles.Change(tiles.Current-1);return true;
                case Keys.Right:tiles.Change(tiles.Current+1);return true;
                case Keys.PageDown:Page(1);return true;
                case Keys.PageUp:Page(-1);return true;
            }
        }
        return base.ProcessCmdKey(ref m,keys);
    }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        if(!leaving && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Dismiss();return;}
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing) {
        if(disposing && tray!=null){
            if(Registered && IsHandleCreated)Native.UnregisterHotKey(Handle,hotKey[0]);
            tray.Visible=false;tray.Dispose();menu.Dispose();notice.Dispose();pasteTimer.Dispose();
            fullText.Dispose();previewFont.Dispose();previewEmoji.Dispose();
        }
        base.Dispose(disposing);
    }
#if TEST
    static void MouseForTest(Control control,string method,int x,int y) {
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        typeof(Control).GetMethod(method,flags).Invoke(control,new object[]{
            new MouseEventArgs(MouseButtons.Left,1,x,y,0)
        });
    }
    void CheckDrag() {
        var work=Screen.PrimaryScreen.WorkingArea;
        if(work.Width<Width+40||work.Height<Height+40)return;
        var bar=tabs[0].Parent;
        Opacity=0;
        foreach(Control handle in new[]{bar,bar.Controls.OfType<Label>().Single(),bar.Controls.OfType<PictureBox>().Single()}){
            var origin=new Point(work.Left+4,work.Top+5);
            Location=origin;
            MouseForTest(handle,"OnMouseDown",3,3);
            MouseForTest(handle,"OnMouseMove",17,22);
            MouseForTest(handle,"OnMouseUp",3,3);
            if(Left!=origin.X+14||Top!=origin.Y+19||RestorePoint(work)!=Location)
                throw new Exception("拖动或记忆位置失败");
        }
        Location=new Point(-20000,-20000);Opacity=1;
        Console.WriteLine("Drag: header, title, icon and restore OK");
    }
    internal void CheckUi(string folder) {
        var area=new Rectangle(-21000,-21000,2800,2200);
        Location=new Point(-20000,-20000);
        StorePoint(area);
        if(RestorePoint(area)!=Location || RestorePoint(new Rectangle(0,0,Width,Height))!=Point.Empty)
            throw new Exception("窗口位置恢复");
        Location=new Point(-20000,-20000);
        if(!TopMost)throw new Exception("面板应保持置顶");
        Show();Application.DoEvents();
        Snapshot(folder,"main");
        search.Text="委屈";if(!tiles.Rows.Any(x=>x.Text=="(◞‸◟)"))throw new Exception("搜索");
        ToggleStar();Switch(1);if(tiles.Rows.Count!=1)throw new Exception("收藏");
        ToggleStar();Switch(0);Page(-1);if(tiles.Start!=(db.All.Count-1)/Tiles.Count*Tiles.Count)throw new Exception("翻页");
        quality.SelectedIndex=Library.Featured;categories.SelectedIndex=db.Categories.IndexOf("猫猫");Filter();
        if(tiles.Rows.Count<12||tiles.Rows.Any(f=>!f.Search.Contains("精选")))throw new Exception("精选分类");
        Snapshot(folder,"filtered");
        quality.SelectedIndex=0;categories.SelectedIndex=23;Filter();Snapshot(folder,"art");
        categories.SelectedIndex=22;Filter();Snapshot(folder,"emoji");
        Switch(3);Cycle(0,1);ToggleStar();Snapshot(folder,"maker");
        var original=Expression();
        Mode(true);
        for(int i=0;i<gestures.Length;i++){
            gestures[i].PerformClick();
            if(Expression()!=CustomGenerator.Presets[i].Sample)throw new Exception("动作快捷键");
            if(i==0)Snapshot(folder,"gestures");
            string snapshot=Expression();
            int hand=i==1?1:0;
            hands[hand].PerformClick();
            if(snapshot==Expression())throw new Exception("手势位置");
            hands[hand].PerformClick();
            faceRoll.PerformClick();
            if(snapshot==Expression())throw new Exception("只换表情");
        }
        for(int i=0;i<Scenes.Length;i++){
            Pair(i);var snapshot=Expression();
            pins[4].Checked=true;var before=leftFace.Build();gestures[1].PerformClick();
            faceRoll.PerformClick();
            if(snapshot==Expression()||before!=leftFace.Build()||!leftFace.Locked[4])throw new Exception("双人独立编辑");
            if(i==2)Snapshot(folder,"duo");
        }
        gestures[2].PerformClick();
        custom.Import(gen);SyncCustom();
        if(Expression()!=original)throw new Exception("复杂档导入");
        fields[0].Text="☆";fields[4].Text="◕";fields[6].Text="＾";pins[4].Checked=true;
        if(Expression()!="☆ヽ(｡◕▽＾｡)ﾉ✧")throw new Exception("左右独立输入 "+Expression());
        Snapshot(folder,"advanced");
        custom.Roll();SyncCustom();var randomFace=Expression();
        if(fields[4].Text!="◕")throw new Exception("复杂档锁定");
        Mode(false);if(Expression()!=original)throw new Exception("简单档保留");
        Mode(true);if(Expression()!=randomFace)throw new Exception("复杂档保留");
        for(int i=0;i<CustomGenerator.Presets.Length;i++){
            custom.LoadPreset(i);SyncCustom();
            if(!fields.Select(f=>f.Text).SequenceEqual(custom.Value)||custom.Locked.Any(x=>x)||
                Expression()!=CustomGenerator.Presets[i].Sample)
                throw new Exception("模板载入失败 "+i+" "+string.Join("|",fields.Select(f=>f.Text))+" vs "+string.Join("|",custom.Value));
        }
        Snapshot(folder,"template");
        Mode(false);
        Switch(1);if(tiles.Rows.Count!=1)throw new Exception("生成器收藏");
        ToggleStar();CheckDrag();Hide();
        Native.PostMessage(Handle,0x8003,IntPtr.Zero,IntPtr.Zero);Application.DoEvents();
        if(!Visible||tab!=3||!maker.Visible)throw new Exception("输入法生成器入口");
        Hide();
        using(var other=new Form{StartPosition=FormStartPosition.Manual,Location=new Point(-22000,-22000),ShowInTaskbar=false}){
            var field=new TextBox();
            other.Controls.Add(field);
            other.Show();other.Activate();field.Focus();
            Application.DoEvents();
            if(!Native.RegisterHotKey(other.Handle,1,0x4003,(uint)'K'))Console.WriteLine("K already reserved");
            if(Bind("K")) throw new Exception("conflict");
            if(!Bind("J") && !Bind("Q") && !Bind("M")) throw new Exception("hotkey bind");
            Console.WriteLine("Hotkey conflict and registration OK "+Shortcut);
            Native.UnregisterHotKey(other.Handle,1);
            Native.SetForegroundWindow(other.Handle);field.Focus();
            Application.DoEvents();
            Console.WriteLine("Mock target foreground {0}, focus {1}, GUI focus {2}",Native.GetForegroundWindow()==other.Handle,field.Focused,Native.FocusOf(other.Handle)==field.Handle);
            if(Native.GetForegroundWindow()!=other.Handle) {
                Console.WriteLine("SKIP: test desktop did not grant foreground focus");return;
            }
            Native.PostMessage(Handle,Hot,(IntPtr)hotKey[0],IntPtr.Zero);
            Application.DoEvents();
            if(!Visible||!search.Focused)throw new Exception("hotkey popup");
            if(Native.SameTarget(other.Handle,field.Handle,Native.GetClipboardSequenceNumber()))
                throw new Exception("focus guard");
            Console.WriteLine("Captured input: "+(target==other.Handle && focus==field.Handle));
            search.Text="开心";Page(1);
            int start=tiles.Start;
            Native.SetForegroundWindow(other.Handle);field.Focus();Application.DoEvents();
            if(!Visible||!TopMost||Native.GetForegroundWindow()!=other.Handle)
                throw new Exception("失去焦点后未保持面板");
            Native.SetForegroundWindow(Handle);search.Focus();Application.DoEvents();
            Use(true);
            if(!Visible||pasteTimer.Enabled||!search.Focused)throw new Exception("只复制后面板状态");
            for(int i=0;i<2;i++){
                Use(false);
                if(!pasteTimer.Enabled)throw new Exception("粘贴未启动");
                TryPaste();Application.DoEvents();
                if(!Visible||!TopMost||search.Text!="开心"||tiles.Start!=start||
                    !Native.SameTarget(target,focus,sequence))throw new Exception("连续粘贴时面板或焦点变化");
                if(i==0){Native.SetForegroundWindow(Handle);search.Focus();Application.DoEvents();}
            }
            Native.PostMessage(Handle,Hot,(IntPtr)hotKey[0],IntPtr.Zero);Application.DoEvents();
            if(Visible||Native.GetForegroundWindow()!=other.Handle)throw new Exception("后台快捷键收起");
            Popup(true);Application.DoEvents();
            Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Button>()).Single(b=>b.Text=="×").PerformClick();
            Application.DoEvents();
            if(Visible)throw new Exception("关闭按钮收起");
            Console.WriteLine("Topmost, focus loss, copy, repeated paste focus, search, paging, hotkey and close OK");
            Console.WriteLine("Focus restored: "+Native.SameTarget(other.Handle,field.Handle,Native.GetClipboardSequenceNumber()));
            if(target!=other.Handle || focus!=field.Handle || !Native.SameTarget(target,focus,Native.GetClipboardSequenceNumber()))
                throw new Exception("target focus not restored");
        }
    }
    void Snapshot(string folder,string name) {
        Application.DoEvents();
        using(var b=new Bitmap(Width,Height)) {DrawToBitmap(b,ClientRectangle);b.Save(Path.Combine(folder,name+".png"));}
    }
#endif
}
