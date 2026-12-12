using System;
using System.Drawing;
using System.Windows.Forms;

[Flags]
internal enum Border { None=0, Left=1, Top=2, Right=4, Bottom=8 }

internal sealed class CardLayout
{
    internal readonly float W,H,Scale;
    internal readonly bool Vertical,CompactBluetooth,CompactAttendance;
    internal readonly int Capacity;
    internal readonly float Row;
    internal static Size Minimum(int i)
    {
        if(i>=8) return new Size(180,132);
        switch(i) {
            case 0:return new Size(208,188);
            case 1:return new Size(168,94);
            case 2:return new Size(156,90);
            case 3:return new Size(220,90);
            case 7:case 6:return new Size(236,154);
            default:return new Size(236,100);
        }
    }
    // Preserve physical text sizes at normal widths. Let tight cards shrink to avoid collisions.
    internal static float TextFactor(float scale) { return Math.Min(1.17f,1f/scale); }
    internal float Title { get { return 18*TextFactor(Scale); } }
    internal float Body { get { return 15*TextFactor(Scale); } }
    internal CardLayout(int index,Size size,bool quickCopy=false)
    {
        float w=size.Width,h=size.Height;
        CompactBluetooth=index==3 && w<348;
        CompactAttendance=index==5 && w<348;
        Vertical=index==1 && h>w*.92f;
        if(index>=8) Scale=Math.Min(1.2f,Math.Min(w/264,h/150));
        else if(index==0) Scale=Math.Min(w/394,h/394);
        else if(index==1) Scale=Vertical ? Math.Min(w/197,h/300) : Math.Min(w/330,h/190);
        else if(CompactBluetooth) Scale=Math.Min(w/250f,Math.Min(1f,h/110f));
        else if(index==2) Scale=Math.Min(w/238,h/190);
        else if(index==6 || index==7) Scale=Math.Min(w/348,Math.Min(1.35f,h/172));
        else if(CompactAttendance) Scale=Math.Min(w/250f,Math.Min(1f,h/150f));
        else if(index==5) Scale=Math.Min(w/348,h/180);
        else Scale=Math.Min(w/348,Math.Min(1.35f,Math.Max(.8f,h/190)));
        if(index>2 && w>=394 && h>=190) Scale=Math.Min(Scale,Math.Max(1,Math.Min(w/530,h/285)));
        // Larger lists gain space for rows. Notes retain their editor's independent scaling.
        if((index>=3 && index<=7) || quickCopy) Scale=Math.Min(1,Scale);
        W=w/Scale; H=h/Scale;
        if(index==4) {
            Capacity=Math.Max(1,(int)((H-79)/34));
            Row=Math.Min(50,(H-79)/Capacity);
        } else {
            Capacity=Math.Max(1,(int)((H-63)/42));
            Row=Math.Min(54,(H-63)/Capacity);
        }
    }
    internal Point Local(Point p) { return new Point((int)(p.X/Scale),(int)(p.Y/Scale)); }
    internal static Border Hit(Size size,Point p)
    {
        int x=Math.Min(p.X,size.Width-1-p.X), y=Math.Min(p.Y,size.Height-1-p.Y);
        Border edge=Border.None;
        if(x<9 || (x<22 && y<22)) edge|=p.X<size.Width/2 ? Border.Left : Border.Right;
        if(y<9 || (x<22 && y<22)) edge|=p.Y<size.Height/2 ? Border.Top : Border.Bottom;
        return edge;
    }
    internal static Cursor Pointer(Border b)
    {
        switch(b) {
            case Border.None:return Cursors.Arrow;
            case Border.Top:case Border.Bottom:return Cursors.SizeNS;
            case Border.Left:case Border.Right:return Cursors.SizeWE;
            case Border.Left|Border.Top:case Border.Right|Border.Bottom:return Cursors.SizeNWSE;
            default:return Cursors.SizeNESW;
        }
    }
}
