using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

internal sealed class Sticky
{
    internal static readonly string[] Colors={"노랑","분홍","하늘","초록","흰색"};
    static readonly int[] day={0xFFF1B3,0xFFDFE7,0xDBEEFF,0xDCF4DB,0xFBFBFD};
    static readonly int[] night={0x493E22,0x4C303E,0x233D56,0x294235,0x1E1F24};
    internal readonly int Number;
    internal int Tint;
    internal int Offset,Limit;
    internal bool BoldActive;
    internal string Text {get;private set;}
    internal string Bold {get;private set;}
    internal bool Error {get;private set;}
    readonly string file;
    internal Sticky(string path,int number=0)
    {
        Number=number;
        file=path;
        Text=Bold="";
        if(path==null) return;
        try {
            if(File.Exists(file)) Text=File.ReadAllText(file,new UTF8Encoding(false,true));
            if(File.Exists(file+".bold")) {
                var data=File.ReadAllLines(file+".bold");
                if(data.Length==2 && data[0]==Fingerprint(Text)) Bold=data[1];
            }
        } catch(Exception) { Error=true; }
    }
    static string Fingerprint(string text)
    {
        using(var hash=SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(text)));
    }
    internal Color Paper(bool dark)
    {
        return Color.FromArgb(unchecked((int)0xff000000)|(dark?night:day)[Tint]);
    }
    static void Save(string path,string text,bool backup)
    {
        var temp=path+".tmp";
        File.WriteAllText(temp,text,new UTF8Encoding(false));
        if(File.Exists(path)) File.Replace(temp,path,backup?path+".bak":null);
        else File.Move(temp,path);
    }
    internal void Write(string text,string bold="")
    {
        if(Error) throw new IOException("메모 원본을 읽을 수 없습니다.");
        if(text==Text && bold==Bold) return;
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        // A stale formatting file cannot apply to unrelated plain text.
        if(text!=Text) Save(file,text,true);
        if(bold.Length!=0) Save(file+".bold",Fingerprint(text)+"\r\n"+bold,false);
        else if(File.Exists(file+".bold")) File.Delete(file+".bold");
        Text=text;
        Bold=bold;
        if(text.Length==0) Offset=Limit=0;
    }
    // Keep the original memo file names independent of the widget array order.
    internal int LayoutTag(int ordinal) { return Number==ordinal?Tint:checked(Number*10+Tint); }
    internal static int NumberFrom(int tag,int ordinal) { return tag>=10?tag/10:ordinal; }
    internal static int TintFrom(int tag) { return Math.Max(0,Math.Min(Colors.Length-1,tag%10)); }
    internal static string[] Files(string path)
    {
        return new[]{path,path+".bold",path+".bak",path+".tmp",path+".bold.tmp"};
    }
    internal bool Delete(System.Action commitLayout)
    {
        var staged=new Dictionary<string,string>();
        string suffix=".delete-"+Guid.NewGuid().ToString("N");
        try {
            foreach(string path in Files(file)) {
                if(!File.Exists(path)) continue;
                File.Move(path,path+suffix);
                staged.Add(path,path+suffix);
            }
            commitLayout();
        } catch {
            foreach(var item in staged) File.Move(item.Value,item.Key);
            throw;
        }
        bool cleaned=true;
        foreach(string path in staged.Values) {
            try { File.Delete(path); }
            catch(IOException) { cleaned=false; }
            catch(UnauthorizedAccessException) { cleaned=false; }
        }
        return cleaned;
    }
    internal void Scroll(int steps) { Offset=Math.Max(0,Math.Min(Limit,Offset+steps*44)); }
    internal static Rectangle Field(CardLayout l)
    {
        return Rectangle.Round(new RectangleF(21*l.Scale,54*l.Scale,(l.W-42)*l.Scale,(l.H-74)*l.Scale));
    }
    internal enum HeaderAction { None, Delete, Menu, Add, Bold }
    internal static float HeaderX(float width,HeaderAction action) { return width-35-36*((int)action-1); }
    internal static HeaderAction HeaderAt(CardLayout l,Point hit)
    {
        var p=l.Local(hit);
        if(p.Y<12 || p.Y>=46) return HeaderAction.None;
        for(var action=HeaderAction.Delete;action<=HeaderAction.Bold;action++)
            if(Math.Abs(p.X-HeaderX(l.W,action))<16) return action;
        return HeaderAction.None;
    }
}

// Both the editor and the desktop preview use the same Rich Edit engine, pixel bounds and margins.
internal sealed class MemoBox : RichTextBox
{
    [DllImport("user32.dll",EntryPoint="SendMessageW")] static extern IntPtr MessagePtr(IntPtr h,int m,IntPtr w,IntPtr l);
    [DllImport("user32.dll",EntryPoint="SendMessageW")] static extern IntPtr MessagePoint(IntPtr h,int m,IntPtr w,ref Point p);
    [DllImport("user32.dll",EntryPoint="SendMessageW")] static extern IntPtr MessageStyle(IntPtr h,int m,IntPtr w,ref CharStyle style);
    [StructLayout(LayoutKind.Sequential,Size=116)]
    struct CharStyle { internal int Size,Mask,Effects; }
    const int GetCharStyle=0x43a,SetCharStyle=0x444,GetScroll=0x4dd,SetScroll=0x4de;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadLibrary(string file);
    static readonly IntPtr ms=LoadLibrary(Path.Combine(Environment.SystemDirectory,"msftedit.dll"));
    protected override CreateParams CreateParams {
        get {var p=base.CreateParams;if(ms!=IntPtr.Zero) p.ClassName="RICHEDIT50W";return p;}
    }
    internal void Print(IntPtr dc) {MessagePtr(Handle,0x318,dc,(IntPtr)12);}
    readonly Font type;
    internal Action FormattingChanged;
    internal MemoBox(Sticky note,CardLayout layout,bool dark)
    {
        type=new Font("Malgun Gothic",16*layout.Scale,GraphicsUnit.Pixel);
        Multiline=true; WordWrap=true;
        DetectUrls=false; AutoWordSelection=false;
        ScrollBars=RichTextBoxScrollBars.None;
        BorderStyle=BorderStyle.None;
        BackColor=note.Paper(dark);
        ForeColor=dark?Color.WhiteSmoke:Color.FromArgb(28,28,31);
        Font=type;
        Size=Sticky.Field(layout).Size;
        MaxLength=0;
        AccessibleName="스티커 메모";
        EnableAutoDragDrop=false;
    }
    internal void Fill(Sticky note)
    {
        Text=note.Text;
        MessagePtr(Handle,0xd3,(IntPtr)3,IntPtr.Zero);
        foreach(string span in note.Bold.Split(';')) {
            int at,count;
            var pair=span.Split(',');
            if(pair.Length!=2 || !int.TryParse(pair[0],out at) || !int.TryParse(pair[1],out count)
                || at<0 || count<1 || at>TextLength-count) continue;
            Select(at,count);
            SetBold(true);
        }
        Select(0,0);
        ClearUndo();
        ScrollY=note.Offset;
    }
    internal int ScrollY {
        get {var p=Point.Empty; MessagePoint(Handle,GetScroll,IntPtr.Zero,ref p);return p.Y;}
        set {var p=new Point(0,value); MessagePoint(Handle,SetScroll,IntPtr.Zero,ref p);}
    }
    internal int Weight
    {
        get {
            var style=new CharStyle{Size=116};
            MessageStyle(Handle,GetCharStyle,(IntPtr)1,ref style);
            return (style.Mask&1)==0?-1:style.Effects&1;
        }
    }
    void SetBold(bool active)
    {
        var style=new CharStyle{Size=116,Mask=1,Effects=active?1:0};
        MessageStyle(Handle,SetCharStyle,(IntPtr)1,ref style);
    }
    internal void ToggleBold()
    {
        SetBold(Weight!=1);
        if(FormattingChanged!=null) FormattingChanged();
    }
    protected override void WndProc(ref Message message)
    {
        if(message.Msg==0x20a) {
            int delta=(short)(message.WParam.ToInt64()>>16);
            int top=ScrollY;
            ScrollY=1000000;
            int bottom=Math.Max(0,ScrollY-ClientSize.Height);
            ScrollY=Math.Max(0,Math.Min(bottom,top-delta*44/120));
            return;
        }
        base.WndProc(ref message);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key==(Keys.Control|Keys.B)) { ToggleBold();return true; }
        if(key==(Keys.Control|Keys.V) || key==(Keys.Shift|Keys.Insert)) {
            if(Clipboard.ContainsText()) SelectedText=Clipboard.GetText();
            return true;
        }
        if(key==(Keys.Control|Keys.I) || key==(Keys.Control|Keys.U)) return true;
        return base.ProcessCmdKey(ref msg,key);
    }
    // Inspect a private copy so saving never disturbs selection, IME or undo in the live editor.
    internal string Ranges()
    {
        var spans=new List<Point>();
        Scan(0,TextLength,spans);
        return string.Join(";",spans.ConvertAll(p=>p.X+","+p.Y));
    }
    void Scan(int start,int length,List<Point> spans)
    {
        if(length<=0) return;
        Select(start,length);
        int weight=Weight;
        if(weight==1) {
            int i=spans.Count-1;
            if(i>=0 && spans[i].X+spans[i].Y==start) spans[i]=new Point(spans[i].X,spans[i].Y+length);
            else spans.Add(new Point(start,length));
        } else if(weight<0 && length>1) {
            int half=length/2;
            Scan(start,half,spans);
            Scan(start+half,length-half,spans);
        }
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing && type!=null) type.Dispose();
    }
}

// WM_PRINTCLIENT renders the same Rich Edit client area without showing another window.
internal static class MemoSurface
{
    internal static Bitmap Pixels(MemoBox box)
    {
        var image=new Bitmap(box.Width,box.Height,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(image)) {
            g.Clear(box.BackColor);
            var dc=g.GetHdc();
            try { box.Print(dc); }
            finally { g.ReleaseHdc(dc); }
        }
        return image;
    }
}

internal sealed class StickyInput : Form
{
    readonly MemoBox box;
    readonly Timer saveTimer=new Timer{Interval=350};
    readonly Sticky note;
    readonly Point clicked;
    readonly CardLayout metrics;
    readonly bool dark;
    bool handlingError,dirty;
    internal Action RefreshStyle {get; set;}
    internal StickyInput(Sticky target,CardLayout layout,Point origin,Point hit,bool night)
    {
        note=target;
        metrics=layout;
        dark=night;
        Rectangle field=Sticky.Field(layout);
        clicked=new Point(hit.X-field.Left,hit.Y-field.Top);
        field.Offset(origin);
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;
        Bounds=field;
        BackColor=note.Paper(dark);
        box=new MemoBox(note,layout,dark);
        Controls.Add(box);
        ActiveControl=box;
        saveTimer.Tick+=(s,e)=>{saveTimer.Stop(); Store();};
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        box.Focus();
        box.Fill(note);
        int y=box.ScrollY;
        int at=box.TextLength==0?0:Math.Max(0,box.GetCharIndexFromPosition(clicked));
        if(box.TextLength>0 && at>=box.TextLength-1 && clicked.X>=box.GetPositionFromCharIndex(at).X) at=box.TextLength;
        box.Select(Math.Max(0,at),0);
        box.ScrollY=y;
        box.SelectionChanged+=(s,a)=>SyncStyle();
        box.TextChanged+=(s,a)=>Changed();
        box.FormattingChanged=Changed;
        SyncStyle();
    }
    internal void BoldAtEnd()
    {
        box.Select(box.TextLength,0);
        if(box.Weight!=1) ToggleBold();
        box.ScrollToCaret();
    }
    internal void ToggleBold()
    {
        box.Focus();
        box.ToggleBold();
    }
    void SyncStyle()
    {
        bool bold=box.Weight==1;
        if(bold==note.BoldActive) return;
        note.BoldActive=bold;
        if(RefreshStyle!=null) RefreshStyle();
    }
    void Changed()
    {
        dirty=true;
        saveTimer.Stop();saveTimer.Start();
        SyncStyle();
    }
    bool Store()
    {
        if(handlingError) return false;
        if(!dirty) return true;
        try {
            string spans;
            using(var copy=new MemoBox(note,metrics,dark)) {
                copy.CreateControl();
                copy.Rtf=box.Rtf;
                spans=copy.Ranges();
            }
            string text=box.Text.Replace("\r\n","\n");
            note.Write(text==note.Text.Replace("\r\n","\n")?note.Text:text.Replace("\n","\r\n"),spans);
            dirty=false;
            return true;
        }
        catch(Exception ex) {
            handlingError=true;
            MessageBox.Show(this,ex.Message,"메모 저장 오류");
            handlingError=false;
            return false;
        }
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key==Keys.Escape || key==(Keys.Control|Keys.Enter)) { Close(); return true; }
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if(!handlingError && !Disposing && IsHandleCreated)
            BeginInvoke((Action)(()=>{ if(!IsDisposed && !ContainsFocus && !handlingError) Close(); }));
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        saveTimer.Stop();
        if(!Store()) e.Cancel=true;
        else {note.Offset=box.ScrollY;note.BoldActive=false;}
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) saveTimer.Dispose();
        base.Dispose(disposing);
    }
}

internal sealed partial class Cards
{
    void Thumb(float top,float height,float part,float offset,Color color)
    {
        if(part>=1 || part<=0) return;
        float h=Math.Max(15,height*part);
        Rect(W-10,top+(height-h)*offset,3.5f,h,1.75f,Color.FromArgb(110,color));
    }
    void Memo(Sticky note,bool hover)
    {
        Color fg=dark?Color.WhiteSmoke:Color.FromArgb(28,28,31);
        Color soft=Color.FromArgb(155,fg);
        Heading("메모",22,29,fg);
        float bold=Sticky.HeaderX(W,Sticky.HeaderAction.Bold),close=Sticky.HeaderX(W,Sticky.HeaderAction.Delete);
        if(note.BoldActive) Rect(bold-15,13,30,30,9,Color.FromArgb(34,fg));
        IconArea(bold,29,"굵게 (Ctrl+B)");
        IconArea(Sticky.HeaderX(W,Sticky.HeaderAction.Menu),29,"메모 설정");
        Label("B",bold,35,18,fg,true);
        Plus(Sticky.HeaderX(W,Sticky.HeaderAction.Add),29,"새 메모");
        Label("···",Sticky.HeaderX(W,Sticky.HeaderAction.Menu),35,19,fg,true);
        bool deleting=Area(close-15,14,30,30,"메모 삭제",true);
        using(var pen=new Pen(deleting?(dark?Color.LightCoral:Red):fg,1.7f)) {
            g.DrawLine(pen,close-5,24,close+5,34);
            g.DrawLine(pen,close+5,24,close-5,34);
        }
        Rect(21,47,W-42,1,.5f,Color.FromArgb(32,fg));
        if(note.Error || note.Text.Length==0) {
            Ko(note.Error?"메모를 읽을 수 없어요":"클릭해서 메모하기",22,75,15,note.Error?Red:soft,false,StringAlignment.Near);
            note.Offset=note.Limit=0;
            return;
        }
        var field=Sticky.Field(layout);
        using(var box=new MemoBox(note,layout,dark)) {
            box.CreateControl();
            box.Fill(note);
            box.ScrollY=1000000;
            note.Limit=Math.Max(0,box.ScrollY-field.Height);
            box.ScrollY=Math.Min(note.Limit,note.Offset);
            note.Offset=box.ScrollY;
            using(var pixels=MemoSurface.Pixels(box)) {
                var state=g.Save();
                g.ResetTransform();
                g.DrawImageUnscaled(pixels,field.Location);
                g.Restore(state);
            }
            if(hover && note.Limit>0)
                Thumb(54,H-74,(float)field.Height/(field.Height+note.Limit),(float)note.Offset/note.Limit,fg);
        }
    }
}

// Explorer owns the desktop widgets. Use the note's screen bounds for modal placement.
internal sealed class StickyConfirm : WidgetDialog
{
    internal static Point CenterOnNote(Rectangle note,Size dialog,Rectangle work)
    {
        int x=note.Left+(note.Width-dialog.Width)/2;
        int y=note.Top+(note.Height-dialog.Height)/2;
        return new Point(Math.Max(work.Left,Math.Min(x,work.Right-dialog.Width)),
            Math.Max(work.Top,Math.Min(y,work.Bottom-dialog.Height)));
    }

    internal StickyConfirm(Rectangle note,string name,string summary,Color paper,bool delete,bool dark=false)
        :base(delete?"이 메모를 삭제할까요?":"메모 내용을 지울까요?",delete?"\uE74D":"\uE75C",dark,416,242)
    {
        AccessibleName=name+(delete?" 삭제":" 내용 지우기");
        var preview=new Label{Text=name+Environment.NewLine+summary,AutoEllipsis=true,UseMnemonic=false,BackColor=paper,
            Padding=new Padding(10,5,10,5),TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(23,66,370,60)};
        using(var shape=Cards.Rounded(0,0,preview.Width,preview.Height,10)) preview.Region=new Region(shape);
        var warning=new Label{Text=delete?"내용과 서식, 백업도 삭제돼요. 되돌릴 수 없어요.":"메모는 남고 내용과 서식만 지워져요.",
            ForeColor=Colors.Muted,Bounds=new Rectangle(21,137,383,35)};
        Controls.AddRange(new Control[]{preview,warning});
        var cancel=ButtonAt("취소",207,181,90,DialogResult.Cancel);
        ButtonAt(delete?"삭제":"지우기",303,181,90,DialogResult.Yes,"delete");
        CancelButton=cancel;
        AcceptButton=cancel;
        ActiveControl=cancel;
        var work=Screen.FromRectangle(note).WorkingArea;
        Location=CenterOnNote(note,Size,work);
        Load+=(s,e)=>Location=CenterOnNote(note,Size,work);
    }
}
