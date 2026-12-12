using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

// Register visible actions as they are drawn, using the same scaled coordinates.
internal sealed class WidgetButtons
{
    sealed class Target
    {
        internal RectangleF Bounds;
        internal string Hint;
    }
    readonly List<Target> targets=new List<Target>();
    CardLayout layout;
    Point? pointer;
    Target active;
    internal string Hint { get { return active==null?null:active.Hint; } }
    internal void Begin(CardLayout metrics)
    {
        layout=metrics;
        targets.Clear();
        active=null;
    }
    internal bool Add(RectangleF bounds,string hint)
    {
        var target=new Target{Bounds=bounds,Hint=hint};
        targets.Add(target);
        if(!pointer.HasValue || !bounds.Contains(layout.Local(pointer.Value))) return false;
        active=target;
        return true;
    }
    internal bool Move(Point? point)
    {
        pointer=point;
        Target hit=null;
        if(point.HasValue && layout!=null) {
            Point p=layout.Local(point.Value);
            for(int i=targets.Count-1;i>=0;i--)
                if(targets[i].Bounds.Contains(p)) { hit=targets[i]; break; }
        }
        return active!=hit;
    }
}

internal sealed partial class Cards
{
    WidgetButtons buttons;
    Color Accent { get { return dark?Color.FromArgb(143,181,255):Blue; } }
    Color Tint { get { return dark?Color.FromArgb(44,59,88):Color.FromArgb(231,238,255); } }
    bool Area(float x,float y,float w,float h,string hint,bool danger=false)
    {
        if(buttons==null || !buttons.Add(new RectangleF(x,y,w,h),hint)) return false;
        Rect(x,y,w,h,Math.Min(11,h/2),Color.FromArgb(dark?52:26,danger?Color.Red:Accent));
        return true;
    }
    void Heading(string title,float left,float center,Color ink)
    {
        Ko(title,left,center+layout.Title*.39f,layout.Title,ink,true,StringAlignment.Near);
    }
    void IconArea(float x,float y,string hint)
    {
        Area(x-15,y-15,30,30,hint);
    }
    void Plus(float x,float y,string hint)
    {
        float s=Math.Min(1.08f,1/layout.Scale);
        if(hint!=null) {
            Rect(x-14*s,y-14*s,28*s,28*s,9*s,Tint);
            IconArea(x,y,hint);
        }
        using(var pen=new Pen(Accent,1.7f*s){StartCap=LineCap.Round,EndCap=LineCap.Round}) {
            g.DrawLine(pen,x-5*s,y,x+5*s,y);
            g.DrawLine(pen,x,y-5*s,x,y+5*s);
        }
    }
}
