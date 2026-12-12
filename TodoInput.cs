using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

// Explorer owns the layered desktop card and does not give it keyboard focus.
// Host the native edit control over just the text area, keeping the card visible.
internal sealed class TodoInput : Form
{
    readonly TextBox input;
    readonly Font type;
    readonly Rectangle field;
    readonly int button;
    readonly Color accent;
    readonly bool adding;
    readonly Action<string> save;
    bool saving;
    internal string Draft { get { return adding && !input.IsDisposed ? input.Text : ""; } }

    internal static Rectangle Field(Point origin,CardLayout l,TodoRow row,bool past)
    {
        float x=row==null?58:past?21:54;
        float right=l.W-(row==null?34:past?65:21);
        float center=row==null?l.H-38:row.Center;
        var box=Rectangle.Round(new RectangleF(x*l.Scale,(center-15)*l.Scale,(right-x)*l.Scale,30*l.Scale));
        box.Offset(origin);
        return box;
    }

    internal TodoInput(Rectangle field,float scale,bool dark,bool fresh,string value,Action<string> submit)
    {
        adding=fresh;
        save=submit;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;
        this.field=field;
        Bounds=field;
        BackColor=fresh?(dark?Color.FromArgb(53,54,62):Color.FromArgb(239,240,245)):
            (dark?Color.FromArgb(30,31,36):Color.FromArgb(251,251,253));
        ForeColor=dark?Color.FromArgb(251,251,253):Color.FromArgb(17,17,20);
        accent=dark?Color.FromArgb(143,181,255):Color.FromArgb(15,72,197);
        type=new Font("Malgun Gothic",15*CardLayout.TextFactor(scale)*scale,GraphicsUnit.Pixel);
        button=field.Height;
        input=new TextBox{BorderStyle=BorderStyle.None,BackColor=BackColor,ForeColor=ForeColor,
            Left=(int)(4*scale),Font=type,MaxLength=500,Text=value,Width=field.Width-button-(int)(8*scale),
            AccessibleName=fresh?"할 일 추가":"할 일 수정"};
        input.Top=(field.Height-input.Height)/2;
        input.TextChanged+=(s,e)=>Invalidate();
        Controls.Add(input);
        Cursor=Cursors.Hand;
        input.Cursor=Cursors.IBeam;
        ActiveControl=input;
    }
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // WinForms applies the system minimum caption height even without a title bar.
        SetWindowPos(Handle,IntPtr.Zero,field.X,field.Y,field.Width,field.Height,0x14);
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        input.Focus();
        if(adding) input.Select(input.TextLength,0);
        else input.SelectAll();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float x=Width-button/2f, y=Height/2f, r=button*.21f;
        using(var pen=new Pen(string.IsNullOrWhiteSpace(input.Text)?Color.FromArgb(90,accent):accent,
            Math.Max(1.4f,button/14f)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}) {
            g.DrawLines(pen,new[]{new PointF(x-r,y),new PointF(x-r*.3f,y+r*.65f),new PointF(x+r,y-r*.65f)});
        }
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button==MouseButtons.Left && e.X>=Width-button && ClientRectangle.Contains(e.Location)) Commit(false);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key)
    {
        if(key==Keys.Escape) { input.Clear(); Close(); return true; }
        if(key==Keys.Enter) { Commit(adding); return true; }
        return base.ProcessCmdKey(ref msg,key);
    }
    void Commit(bool keepFocus)
    {
        if(saving || string.IsNullOrWhiteSpace(input.Text)) return;
        saving=true;
        try {
            save(input.Text);
            input.Clear();
            if(!keepFocus) Close();
            else input.Focus();
        } catch(Exception ex) {
            MessageBox.Show(this,ex.Message,"할 일 저장 오류");
            input.Focus();
        } finally { saving=false; }
    }
    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if(!saving && !Disposing && IsHandleCreated)
            BeginInvoke((Action)(()=>{ if(!IsDisposed && !ContainsFocus && !saving) Close(); }));
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing && type!=null) type.Dispose();
        base.Dispose(disposing);
    }
}
