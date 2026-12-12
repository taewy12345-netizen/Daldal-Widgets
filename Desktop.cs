using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Each card is a transparent child of Explorer's desktop view. No Explorer file,
// registry setting or wallpaper is changed. All positions we save are screen pixels.
internal sealed class DesktopCard : NativeWindow, IDisposable
{
    const int WS_CHILD = 0x40000000, WS_CLIPSIBLINGS = 0x04000000, WS_EX_LAYERED = 0x80000;
    const uint NOSIZE = 1, NOACTIVATE = 16, SHOW = 64;
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    struct Blend { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)]
    struct Box { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr root, IntPtr previous, string name, string text);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr handle);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr handle,out Box box);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr handle);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr handle,ref Point pt);
    [DllImport("user32.dll")] static extern IntPtr SetCapture(IntPtr handle);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr handle, IntPtr after, int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dc,IntPtr dest,ref Size size,IntPtr src,ref Point origin,uint key,ref Blend blend,uint flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr handle);
    [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);

    internal static IntPtr FindDesktop()
    {
        foreach (string type in new [] {"Progman","WorkerW"}) {
            IntPtr root = IntPtr.Zero;
            while ((root = FindWindowEx(IntPtr.Zero,root,type,null)) != IntPtr.Zero) {
                IntPtr view = FindWindowEx(root,IntPtr.Zero,"SHELLDLL_DefView",null);
                if (view != IntPtr.Zero && IsWindowVisible(view)) return view;
            }
        }
        return IntPtr.Zero;
    }

    // For first launch only, leave space to compare with an existing calendar.
    internal static Rectangle ExistingCalendar(IntPtr view)
    {
        IntPtr h = IntPtr.Zero;
        while ((h=FindWindowEx(view,h,"OneTaskBar.Native.DesktopWidget",null)) != IntPtr.Zero) {
            Box box;
            if (IsWindowVisible(h) && GetWindowRect(h,out box) && box.Right-box.Left==394 && box.Bottom-box.Top==394)
                return Rectangle.FromLTRB(box.Left,box.Top,box.Right,box.Bottom);
        }
        return Rectangle.Empty;
    }

    readonly WidgetApp app;
    readonly int number;
    bool pressed, dragged,tracking;
    int wheelRemainder;
    [StructLayout(LayoutKind.Sequential)]
    struct TrackRequest { public int Size,Flags; public IntPtr Window; public uint Timeout; }
    [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref TrackRequest request);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    // Explorer can route the wheel to its own view instead of a non-activating child.
    // Enable the mouse fallback only while the pointer is over a scrollable card.
    [StructLayout(LayoutKind.Sequential)]
    struct MouseDevice { public ushort Page,Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Explicit,Size=48)]
    struct MousePacket {
        [FieldOffset(0)] public uint Kind;
        [FieldOffset(28)] public ushort Buttons;
        [FieldOffset(30)] public short Delta;
    }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(ref MouseDevice device,uint count,uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr handle,uint command,out MousePacket data,ref uint size,uint header);
    static DesktopCard mouseTarget;
    int lastWheel;
    bool lastRaw;
    void MouseFallback(bool on)
    {
        if(!on && mouseTarget!=this) return;
        var device=new MouseDevice{Page=1,Usage=2,Flags=on?0x100u:1u,Target=on?Handle:IntPtr.Zero};
        if(RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf(typeof(MouseDevice)))) mouseTarget=on?this:null;
    }
    void ScrollWheel(int delta,bool raw)
    {
        if(number<7 || pressed || WindowFromPoint(Cursor.Position)!=Handle) return;
        int now=Environment.TickCount;
        if(raw!=lastRaw && unchecked((uint)(now-lastWheel))<55) return;
        lastRaw=raw; lastWheel=now;
        wheelRemainder+=delta;
        int steps=wheelRemainder/120;
        wheelRemainder%=120;
        app.Wheel(number,-steps);
    }
    internal readonly WidgetButtons Buttons=new WidgetButtons();
    internal bool UnderPointer { get { return Handle!=IntPtr.Zero && WindowFromPoint(Cursor.Position)==Handle; } }
    void TrackAction(Point? point)
    {
        if(Buttons.Move(point)) app.RedrawCard(number);
        if(point.HasValue && Buttons.Hint!=null) Cursor.Current=Cursors.Hand;
        app.Tip.UpdateHint(this,point.HasValue?Buttons.Hint:null);
    }
    Point start, click;
    internal DesktopCard(WidgetApp owner,int part) { app=owner; number=part; }

    internal bool Attached(IntPtr parent)
    {
        return Handle!=IntPtr.Zero && IsWindow(Handle) && GetParent(Handle)==parent;
    }

    internal void Attach(IntPtr parent)
    {
        Dispose();
        var p = new CreateParams {
            Caption = "달달 · "+WidgetApp.Names[number],
            Style=WS_CHILD|WS_CLIPSIBLINGS, ExStyle=WS_EX_LAYERED, Parent=parent,
            Width=1, Height=1
        };
        CreateHandle(p);
    }
    internal void Move(Point p)
    {
        if (Handle==IntPtr.Zero) return;
        ScreenToClient(GetParent(Handle),ref p);
        SetWindowPos(Handle,IntPtr.Zero,p.X,p.Y,0,0,NOSIZE|NOACTIVATE|SHOW);
    }

    internal void Present(Bitmap bitmap)
    {
        if (Handle==IntPtr.Zero) return;
        IntPtr dc=CreateCompatibleDC(IntPtr.Zero);
        IntPtr pixels=bitmap.GetHbitmap(Color.FromArgb(0));
        IntPtr old=SelectObject(dc,pixels);
        try {
            Point zero=Point.Empty;
            Size size=bitmap.Size;
            Blend blend = new Blend {Alpha=255,Format=1};
            if (!UpdateLayeredWindow(Handle,IntPtr.Zero,IntPtr.Zero,ref size,dc,ref zero,0,ref blend,2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        } finally {
            SelectObject(dc,old);
            DeleteObject(pixels);
            DeleteDC(dc);
        }
    }
    protected override void WndProc(ref Message m)
    {
        switch(m.Msg) {
        case 0x21: m.Result=(IntPtr)3; return; // MA_NOACTIVATE
        case 0x201: case 0x203:
            TrackAction(null);
            click=new Point((short)m.LParam.ToInt64(),(short)(m.LParam.ToInt64()>>16));
            if(number>=8 && app.BoldClick(number,click)) return;
            start=Cursor.Position;
            pressed=true; dragged=false;
            app.StartDrag(number,click);
            SetCapture(Handle);
            return;
        case 0xff:
            if(mouseTarget==this && tracking) {
                MousePacket data;
                uint bytes=48;
                if(GetRawInputData(m.LParam,0x10000003,out data,ref bytes,24)==48 &&
                   data.Kind==0 && (data.Buttons & 0x400)!=0) ScrollWheel(data.Delta,true);
            }
            break;
        case 0x20a: case 0x24e:
            if(number>=7) { ScrollWheel((short)(m.WParam.ToInt64()>>16),false); return; }
            break;
        case 0x2a3:
            MouseFallback(false);
            tracking=false;
            wheelRemainder=0;
            TrackAction(null);
            app.Hover(number,false);
            return;
        case 0x200:
            if(!tracking && !pressed) {
                var request=new TrackRequest{Size=Marshal.SizeOf(typeof(TrackRequest)),Flags=2,Window=Handle};
                tracking=TrackMouseEvent(ref request);
                if(tracking && number>=7) { MouseFallback(true); app.Hover(number,true); }
            }
            if(tracking && !pressed) {
                var p=new Point((short)m.LParam.ToInt64(),(short)(m.LParam.ToInt64()>>16));
                TrackAction(app.Edge(number,p)==Border.None?(Point?)p:null);
            }
            if (pressed) {
                Point now=Cursor.Position;
                int dx=now.X-start.X, dy=now.Y-start.Y;
                if (Math.Abs(dx)+Math.Abs(dy)>4) dragged=true;
                if (dragged) app.Drag(dx,dy,now);
            }
            return;
        case 0x202:
            if (pressed) {
                pressed=false;
                Point end=Cursor.Position;
                if(dragged) app.Drag(end.X-start.X,end.Y-start.Y,end);
                ReleaseCapture();
                app.FinishDrag();
                if (!dragged && number==0) app.CalendarClick(click);
                if (!dragged && number==3) app.DeviceClick(click);
                if (!dragged && number==4) app.HabitClick(click);
                if (!dragged && number==5) app.AttendanceClick(click);
                if (!dragged && number==6) app.TodoClick(click);
                if (!dragged && number==7) app.NoticeClick(click);
                if (!dragged && number>=8) app.ExtraClick(number,click);
            }
            return;
        case 0x215:
            if (pressed) { pressed=false; app.FinishDrag(true); }
            break;
        case 0x204: TrackAction(null); return;
        case 0x205: app.Menu(Cursor.Position,number); return;
        case 0x7b: return;
        case 0x20:
            Point pt=Cursor.Position;
            ScreenToClient(Handle,ref pt);
            var edge=app.Edge(number,pressed?click:pt);
            Cursor.Current=(!pressed && edge==Border.None && Buttons.Hint!=null)?Cursors.Hand:CardLayout.Pointer(edge);
            m.Result=(IntPtr)1; return;
        }
        base.WndProc(ref m);
    }
    public void Dispose()
    {
        MouseFallback(false);
        tracking=false;
        wheelRemainder=0;
        Buttons.Move(null);
        app.Tip.UpdateHint(this,null);
        if (Handle!=IntPtr.Zero) DestroyHandle();
    }
}

// A regular WinForms ToolTip needs a Control. The desktop children are NativeWindows.
// This non-activating tip leaves focus and the mouse with Explorer or the inline editor.
internal sealed class WidgetHint : Form
{
    readonly Timer delay=new Timer{Interval=510};
    DesktopCard owner;
    string hint;
    internal WidgetHint()
    {
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        BackColor=Color.FromArgb(39,41,49);
        ForeColor=Color.White;
        TopMost=true;
        Font=SystemFonts.MessageBoxFont;
        delay.Tick+=(s,e)=>{
            delay.Stop();
            if(owner==null || !owner.UnderPointer || Control.MouseButtons!=MouseButtons.None) return;
            var p=Cursor.Position;
            var work=Screen.FromPoint(p).WorkingArea;
            var sz=TextRenderer.MeasureText(hint,Font);
            int w=sz.Width+16,h=sz.Height+12;
            int x=Math.Max(work.Left,Math.Min(p.X+10,work.Right-w));
            int y=p.Y+25+h>work.Bottom?p.Y-h-9:p.Y+25;
            Bounds=new Rectangle(x,y,w,h);
            Show();
        };
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get { var cp=base.CreateParams; cp.ExStyle|=0x08000000|0x80|0x20; return cp; }
    }
    internal void UpdateHint(DesktopCard card,string text)
    {
        if(text==null && owner!=card) return;
        if(owner==card && hint==text) return;
        delay.Stop();
        Hide();
        owner=text==null?null:card;
        hint=text;
        if(text!=null) delay.Start();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        TextRenderer.DrawText(e.Graphics,hint,Font,ClientRectangle,ForeColor,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) delay.Dispose();
        base.Dispose(disposing);
    }
}
