using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class Tiles : Control {
    internal const int Count=12;
    internal static readonly Color Ink=Color.FromArgb(36,40,73),Muted=Color.FromArgb(101,109,139),
        Blue=Color.FromArgb(79,87,219),Tint=Color.FromArgb(234,236,255),Pink=Color.FromArgb(217,61,113),
        Ground=Color.FromArgb(246,247,253),Line=Color.FromArgb(222,225,240);
    internal int Current;
    internal List<Face> Rows=new List<Face>();
    internal string Empty;
    internal Func<Face,bool> Favorite;
    internal Action<bool> Pick;
    internal Action FlipStar;
    internal Action RefreshFooter;
    readonly Font face,caption,heart,ascii,emoji;
    readonly ToolTip more=new ToolTip{InitialDelay=500,ReshowDelay=120,AutoPopDelay=8000};
    int hover=-1;
    internal int Start {get{return Current/Count*Count;}}
    internal Face Selected {get{return Current<Rows.Count?Rows[Current]:null;}}
    internal Tiles() {
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
        SetStyle(ControlStyles.Selectable,false);
        BackColor=Ground;
        face=new Font("Segoe UI",13.5f);
        ascii=new Font("Cascadia Mono",10f);
        emoji=new Font("Segoe UI Emoji",13f);
        caption=new Font("Microsoft YaHei UI",8.5f);
        heart=new Font("Segoe UI Symbol",12f);
        Cursor=Cursors.Hand;
    }
    protected override void Dispose(bool disposing) {
        if(disposing){more.Dispose();face.Dispose();caption.Dispose();heart.Dispose();ascii.Dispose();emoji.Dispose();}
        base.Dispose(disposing);
    }
    internal void Change(int n) {
        Current=Math.Max(0,Math.Min(n,Rows.Count-1));
        hover=-1;more.RemoveAll();Invalidate();RefreshFooter();
    }
    int At(Point p) {
        if(!ClientRectangle.Contains(p))return -1;
        int i=Start+p.Y*4/Height*3+p.X*3/Width;
        return i<Rows.Count?i:-1;
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        int i=At(e.Location);
        if(hover==i)return;
        hover=i;Invalidate();
        more.SetToolTip(this,i<0?"":Rows[i].Text+"\n"+Rows[i].Title+"   ·   "+Library.Grades[Rows[i].Grade]+"   ·   右键收藏");
    }
    protected override void OnMouseLeave(EventArgs e) {hover=-1;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseClick(MouseEventArgs e) {
        int i=At(e.Location);
        if(i<0)return;
        Change(i);
        if(e.Button==MouseButtons.Right || (e.X*3%Width>Width*.84 && e.Y*4%Height<Height*.35))FlipStar();
        else if(e.Button==MouseButtons.Left)Pick((ModifierKeys&Keys.Control)!=0);
    }
    internal static GraphicsPath Round(Rectangle r,int d) {
        var path=new GraphicsPath();
        path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    internal static void DrawExpression(Graphics g,string s,Font font,Rectangle box) {
        if(string.IsNullOrEmpty(s))return;
        if((s.Contains("꒰") || s.Contains("꒱")) && !s.Contains("\n")){
            const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|
                TextFormatFlags.SingleLine|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter;
            Size extent=TextRenderer.MeasureText(g,s,font,Size.Empty,flags);
            float ratio=Math.Min(1,Math.Min((float)box.Width/extent.Width,(float)box.Height/extent.Height));
            using(var linked=new Font(font.FontFamily,font.Size*ratio))
                TextRenderer.DrawText(g,s,linked,box,Ink,flags);
            return;
        }
        using(var format=(StringFormat)StringFormat.GenericTypographic.Clone())
        using(var ink=new SolidBrush(Ink)){
            format.FormatFlags|=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces;
            var size=g.MeasureString(s,font,PointF.Empty,format);
            if(s.IndexOf('\n')<0 && size.Width>box.Width*.73f) {
                int pad=box.Height/3;box.Y+=pad;box.Height-=pad;
            }
            float scale=Math.Min(1,Math.Min(box.Width/size.Width,box.Height/size.Height));
            var state=g.Save();
            g.SetClip(box);
            g.TranslateTransform(box.Left+(box.Width-size.Width*scale)/2,box.Top+(box.Height-size.Height*scale)/2);
            g.ScaleTransform(scale,scale);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.DrawString(s,font,ink,PointF.Empty,format);
            g.Restore(state);
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        const TextFormatFlags center=TextFormatFlags.NoPrefix|TextFormatFlags.HorizontalCenter|
            TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.NoClipping;
        const TextFormatFlags one=(center & ~TextFormatFlags.NoClipping)|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis;
        if(Rows.Count==0){
            TextRenderer.DrawText(g,Empty,Font,ClientRectangle,Muted,one);return;
        }
        int w=Width/3,h=Height/4,p=Math.Max(3,h/24);
        for(int n=0;n<Count && Start+n<Rows.Count;n++) {
            int i=Start+n;
            var item=Rows[i];
            bool active=i==Current,star=Favorite(item);
            var r=new Rectangle(n%3*w+p,n/3*h+p,w-2*p-1,h-2*p-1);
            using(var path=Round(r,h/4))
            using(var bg=new SolidBrush(active?Tint:Color.White))
            using(var border=new Pen(active?Blue:i==hover?Color.FromArgb(146,151,243):Line,active?1.6f:1f)){
                g.FillPath(bg,path);g.DrawPath(border,path);
            }
            TextRenderer.DrawText(g,star?"♥":"♡",heart,new Rectangle(r.Right-h/3,r.Top,h/3,h/3),star?Pink:Color.FromArgb(157,164,194),one);
            if(item.Text.Contains("\n")){
                var box=new Rectangle(r.Left+p,r.Top+p/2,r.Width-h/3,r.Height-p);
                DrawExpression(g,item.Text,ascii,box);
            } else {
                var box=new Rectangle(r.Left+p,r.Top+h/7,r.Width-2*p,h/2);
                DrawExpression(g,item.Text,Array.Exists(item.Text.ToCharArray(),Char.IsHighSurrogate)?emoji:face,box);
                var title=new Rectangle(r.Left+p,r.Bottom-h/3,r.Width-2*p,h/4);
                TextRenderer.DrawText(g,item.Title,caption,title,active?Blue:Muted,one);
            }
        }
    }
}
