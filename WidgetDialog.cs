using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class WidgetPalette
{
    internal readonly Color Paper,Text,Muted,Line,Field,Blue,Tint,Red,DangerHover,Soft;
    internal WidgetPalette(bool dark)
    {
        Paper=dark?Color.FromArgb(33,35,42):Color.FromArgb(253,253,255);
        Text=dark?Color.WhiteSmoke:Color.FromArgb(26,30,40);
        Muted=dark?Color.FromArgb(176,184,204):Color.FromArgb(91,101,122);
        Line=dark?Color.FromArgb(68,72,84):Color.FromArgb(224,227,235);
        Field=dark?Color.FromArgb(44,47,56):Color.White;
        Blue=dark?Color.FromArgb(142,182,255):Color.FromArgb(31,82,199);
        Tint=dark?Color.FromArgb(45,61,94):Color.FromArgb(232,239,255);
        Red=dark?Color.FromArgb(255,141,149):Color.FromArgb(193,45,64);
        DangerHover=dark?Color.FromArgb(88,44,54):Color.FromArgb(255,236,239);
        Soft=dark?Color.FromArgb(55,59,70):Color.FromArgb(237,240,246);
    }
}

internal sealed class WidgetButton : Button
{
    readonly WidgetPalette colors;
    readonly string kind;
    bool hover;
    internal WidgetButton(WidgetPalette colors,string text,Rectangle bounds,DialogResult result,string kind="")
    {
        this.colors=colors;
        this.kind=kind;
        Text=text;
        Bounds=bounds;
        DialogResult=result;
        Cursor=Cursors.Hand;
        FlatStyle=FlatStyle.Flat;
        FlatAppearance.BorderSize=0;
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(Parent.BackColor);
        bool primary=kind=="primary", danger=kind=="delete";
        Color bg=primary?Color.FromArgb(32,83,204):danger?colors.DangerHover:kind=="close"&&!hover?colors.Paper:colors.Soft;
        Color fg=primary?Color.White:danger?colors.Red:colors.Text;
        if(!Enabled) {bg=colors.Tint;fg=colors.Muted;}
        else if(hover) bg=primary?Color.FromArgb(20,66,174):danger?colors.DangerHover:colors.Tint;
        using(var p=Cards.Rounded(1,1,Width-2,Height-2,10))
        using(var brush=new SolidBrush(bg)) {
            g.FillPath(brush,p);
            if(ShowFocusCues && Focused)using(var pen=new Pen(colors.Blue,1.5f))g.DrawPath(pen,p);
        }
        if(kind=="close") {
            int x=Width/2,y=Height/2;
            using(var pen=new Pen(colors.Muted,1.6f)) {
                g.DrawLine(pen,x-5,y-5,x+5,y+5);g.DrawLine(pen,x-5,y+5,x+5,y-5);
            }
        } else {
            using(var brush=new SolidBrush(fg))
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                g.DrawString(Text,Font,brush,ClientRectangle,format);
        }
    }
}

internal class WidgetDialog : Form
{
    internal readonly WidgetPalette Colors;
    readonly Font body=new Font("Malgun Gothic",10);
    readonly Font title=new Font("Malgun Gothic",14,FontStyle.Bold);
    readonly string glyph;
    Point grip;
    internal WidgetDialog(string caption,string glyph,bool dark,int width,int height)
    {
        this.glyph=glyph;
        Colors=new WidgetPalette(dark);
        Text=caption;
        Font=body;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=MaximizeBox=MinimizeBox=false;
        BackColor=Colors.Paper;
        ForeColor=Colors.Text;
        DoubleBuffered=true;
        ClientSize=new Size(width,height);
        using(var path=Cards.Rounded(0,0,width,height,20))Region=new Region(path);
        var close=ButtonAt("닫기",width-52,17,32,DialogResult.Cancel,"close");
        close.Height=32;
        close.TabStop=false;
        var point=Cursor.Position;
        var work=Screen.FromPoint(point).WorkingArea;
        Location=new Point(Math.Max(work.Left,Math.Min(work.Right-width,point.X-width/2)),
                           Math.Max(work.Top,Math.Min(work.Bottom-height,point.Y-70)));
    }
    protected override CreateParams CreateParams {
        get {var cp=base.CreateParams;cp.ClassStyle|=0x20000;return cp;}
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.Left && e.Y<64){grip=e.Location;Capture=true;}
        else grip=Point.Empty;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(Capture && !grip.IsEmpty && e.Button==MouseButtons.Left)
            Location=new Point(Cursor.Position.X-grip.X,Cursor.Position.Y-grip.Y);
    }
    internal WidgetButton ButtonAt(string text,int x,int y,int w,DialogResult result,string kind="")
    {
        var button=new WidgetButton(Colors,text,new Rectangle(x,y,w,39),result,kind);
        Controls.Add(button);
        return button;
    }
    internal TextBox Field(string label,int top,int height,string value,int limit,bool multiline=false)
    {
        var bounds=new Rectangle(23,top+25,Width-46,height);
        var input=new TextBox{Text=value,MaxLength=limit,AccessibleName=label,BorderStyle=BorderStyle.None,
            ForeColor=Colors.Text,BackColor=Colors.Field,Multiline=multiline,AcceptsReturn=multiline,
            ScrollBars=multiline?ScrollBars.Vertical:ScrollBars.None};
        Controls.Add(input);
        input.SetBounds(bounds.X+13,bounds.Y+(multiline?11:(height-input.PreferredHeight)/2),bounds.Width-26,height-22);
        input.GotFocus+=(s,e)=>Invalidate(bounds);
        input.LostFocus+=(s,e)=>Invalidate(bounds);
        Paint+=(s,e)=>{
            var g=e.Graphics;
            TextRenderer.DrawText(g,label,Font,new Point(21,top),Colors.Muted);
            using(var p=Cards.Rounded(bounds.X+1,bounds.Y+1,bounds.Width-2,bounds.Height-2,11))
            using(var fill=new SolidBrush(Colors.Field))
            using(var pen=new Pen(input.Focused?Colors.Blue:Colors.Line,input.Focused?1.8f:1f)) {
                g.FillPath(fill,p);g.DrawPath(pen,p);
            }
        };
        MouseDown+=(s,e)=>{if(bounds.Contains(e.Location))input.Focus();};
        return input;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=Cards.Rounded(.5f,.5f,Width-1,Height-1,20))
        using(var pen=new Pen(Colors.Line))g.DrawPath(pen,p);
        using(var bg=new SolidBrush(Colors.Tint))g.FillEllipse(bg,23,18,34,34);
        var center=TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding;
        using(var icon=new Font("Segoe MDL2 Assets",17,FontStyle.Regular,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,glyph,icon,new Rectangle(23,18,34,34),Colors.Blue,center);
        TextRenderer.DrawText(g,Text,title,new Rectangle(68,16,Width-128,36),Colors.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        base.OnPaint(e);
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing){body.Dispose();title.Dispose();}
    }
}

internal sealed class HabitDialog : WidgetDialog
{
    internal readonly TextBox Input;
    internal readonly Button Remove;
    internal HabitDialog(string name,bool dark):base(name==null?"습관 추가":"습관 편집","\uE930",dark,394,216)
    {
        bool fresh=name==null;
        Input=Field("습관 이름",67,46,name??"",50);
        var archive=ButtonAt("보관",22,156,70,DialogResult.Ignore);
        Remove=ButtonAt("삭제",96,156,66,DialogResult.None,"delete");
        archive.Visible=Remove.Visible=!fresh;
        CancelButton=ButtonAt("취소",199,156,81,DialogResult.Cancel);
        var ok=ButtonAt(fresh?"추가":"저장",286,156,86,DialogResult.OK,"primary");
        AcceptButton=ok;
        Input.TextChanged+=(s,e)=>ok.Enabled=!string.IsNullOrWhiteSpace(Input.Text);
        ok.Enabled=!string.IsNullOrWhiteSpace(Input.Text);
        ActiveControl=Input;
        Shown+=(s,e)=>{Activate();Input.Focus();Input.SelectAll();};
    }
}


internal sealed class ConfirmDialog : WidgetDialog
{
    internal ConfirmDialog(string title,string summary,string detail,string action,bool dark)
        :base(title,"\uE7BA",dark,428,244)
    {
        Controls.Add(new Label{Text=summary,ForeColor=Colors.Text,BackColor=Colors.Soft,UseMnemonic=false,
            Padding=new Padding(12,5,12,5),AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(23,66,382,58)});
        Controls.Add(new Label{Text=detail,UseMnemonic=false,ForeColor=Colors.Muted,Bounds=new Rectangle(21,135,390,43)});
        var cancel=ButtonAt(action=="기록 취소"?"닫기":"취소",215,183,88,DialogResult.Cancel);
        ButtonAt(action,309,183,96,DialogResult.Yes,"delete");
        ActiveControl=cancel;
        AcceptButton=CancelButton=cancel;
    }
    internal static bool Ask(string title,string summary,string detail,string action,bool dark,IWin32Window owner=null)
    {
        using(var dialog=new ConfirmDialog(title,summary,detail,action,dark)) {
            if(owner is Form) dialog.StartPosition=FormStartPosition.CenterParent;
            return dialog.ShowDialog(owner)==DialogResult.Yes;
        }
    }
}

internal sealed class AttendanceDialog : WidgetDialog
{
    readonly System.Collections.Generic.IList<DateTime> times;
    readonly ListBox rows;
    readonly Font digits=new Font("Segoe UI",11);
    static readonly System.Globalization.CultureInfo Korean=System.Globalization.CultureInfo.GetCultureInfo("ko-KR");
    internal static string EndLabel(DateTime start,DateTime end)
    {
        return end.ToString(start.Date==end.Date?"HH:mm:ss":"yyyy.MM.dd  HH:mm:ss",Korean);
    }
    static int HeightFor(int stamps)
    {
        int count=Math.Max(2,Math.Min(9,(stamps+1)/2));
        return 185+count*42;
    }
    internal AttendanceDialog(System.Collections.Generic.IList<DateTime> stamps,bool dark,Action reveal)
        :base("출퇴근 기록","\uE821",dark,554,HeightFor(stamps.Count))
    {
        times=stamps;
        rows=new ListBox{Bounds=new Rectangle(23,107,508,Height-185),ItemHeight=42,IntegralHeight=false,
            BackColor=Colors.Paper,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,
            ForeColor=Colors.Text,AccessibleName="출퇴근 내역"};
        rows.DrawItem+=DrawRow;
        int lastPair=(times.Count+1)/2-1;
        for(int i=lastPair*2;i>=0;i-=2)
            rows.Items.Add(times[i].ToString("yyyy.MM.dd ddd  HH:mm:ss",Korean)+"  "+
                (i+1<times.Count?EndLabel(times[i],times[i+1]):"퇴근 미기록"));
        Controls.Add(rows);
        if(rows.Items.Count==0) {
            rows.Visible=false;
            Controls.Add(new Label{Bounds=rows.Bounds,Text="아직 출퇴근 기록이 없어요",TextAlign=ContentAlignment.MiddleCenter,ForeColor=Colors.Muted});
        }
        var folder=ButtonAt("저장 폴더",22,Height-59,106,DialogResult.None);
        folder.Click+=(s,e)=>reveal();
        CancelButton=ButtonAt("닫기",440,Height-59,92,DialogResult.Cancel,"primary");
        ActiveControl=rows.Items.Count>0?(Control)rows:(Control)CancelButton;
    }
    static void Cell(Graphics g,string value,Font font,Color color,int x,int y,int w,int h)
    {
        TextRenderer.DrawText(g,value,font,new Rectangle(x,y,w,h),color,
            TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g=e.Graphics;
        using(var path=Cards.Rounded(23,66,508,38,10))
        using(var b=new SolidBrush(Colors.Soft)) g.FillPath(b,path);
        Cell(g,"날짜",Font,Colors.Muted,38,66,130,38);
        Cell(g,"출근",Font,Colors.Muted,206,66,91,38);
        Cell(g,"퇴근",Font,Colors.Muted,325,66,110,38);
        TextRenderer.DrawText(g,"한국 시간 기준",Font,new Rectangle(310,18,183,34),Colors.Muted,
            TextFormatFlags.VerticalCenter|TextFormatFlags.Right);
    }
    void DrawRow(object sender,DrawItemEventArgs e)
    {
        if(e.Index<0) return;
        int i=2*(rows.Items.Count-1-e.Index);
        var g=e.Graphics;
        var rect=e.Bounds;
        bool selected=(e.State&DrawItemState.Selected)!=0;
        using(var b=new SolidBrush(selected?Colors.Tint:Colors.Paper)) g.FillRectangle(b,rect);
        int y=rect.Top;
        Cell(g,times[i].ToString("yyyy.MM.dd  (ddd)",Korean),Font,Colors.Text,15,y,156,42);
        Cell(g,times[i].ToString("HH:mm:ss",Korean),digits,Colors.Text,183,y,108,42);
        bool hasEnd=i+1<times.Count;
        Cell(g,hasEnd?EndLabel(times[i],times[i+1]):"—",digits,hasEnd?Colors.Text:Colors.Muted,302,y,rect.Width-304,42);
        using(var pen=new Pen(Colors.Line))g.DrawLine(pen,11,rect.Bottom-1,rect.Width-11,rect.Bottom-1);
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing) digits.Dispose();
    }
}
