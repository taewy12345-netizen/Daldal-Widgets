// Adapted from OneTaskBar v9.5.17-A1A2, native/src/desktop/WidgetEditing.cpp
// https://github.com/Bundelldebug/OneTaskBar/blob/v9.5.17-A1A2/native/src/desktop/WidgetEditing.cpp
// Copyright (c) 2026 OneTaskBar contributors. MIT, see OneTaskBar-LICENSE.txt.
using System;
using System.Collections.Generic;
using System.Drawing;

internal sealed class PlacementGrid
{
    const int Step=24, Gap=14, Clearance=8;
    readonly Rectangle area;
    readonly Size size;
    readonly List<Rectangle> occupied=new List<Rectangle>();
    readonly List<int> xs=new List<int>(), ys=new List<int>();

    internal PlacementGrid(Rectangle work,Size tile,IEnumerable<Rectangle> neighbours)
    {
        area=work;
        size=tile;
        xs.Add(work.Left+Step); xs.Add(work.Right-tile.Width-Step);
        ys.Add(work.Top+Step); ys.Add(work.Bottom-tile.Height-Step);
        foreach(Rectangle r in neighbours) {
            if(!area.IntersectsWith(r)) continue;
            occupied.Add(r);
            xs.Add(r.Left); xs.Add(r.Right-size.Width);
            xs.Add(r.Right+Gap); xs.Add(r.Left-size.Width-Gap);
            ys.Add(r.Top); ys.Add(r.Bottom-size.Height);
            ys.Add(r.Bottom+Gap); ys.Add(r.Top-size.Height-Gap);
        }
    }

    // Coordinates are relative to this monitor, including screens left of the primary one.
    static int Axis(int value,int origin,int end,List<int> edges)
    {
        int slot=origin+(int)Math.Round((value-origin)/(double)Step,MidpointRounding.AwayFromZero)*Step;
        int distance=Gap;
        foreach(int edge in edges) {
            int d=Math.Abs(edge-value);
            if(d<distance && edge>=origin && edge<=end) { distance=d; slot=edge; }
        }
        return Math.Max(origin,Math.Min(slot,end));
    }

    internal Point Snap(Point pointerOffset)
    {
        return new Point(Axis(pointerOffset.X,area.Left,area.Right-size.Width,xs),
                         Axis(pointerOffset.Y,area.Top,area.Bottom-size.Height,ys));
    }
    // A tile and the gutter after it occupy whole grid steps. Keep the original
    // 190px half-height tile so two of them still line up with a 394px calendar.
    static int Span(int requested,int min)
    {
        if(min<=190 && Math.Abs(requested-190)<Step/2) return 190;
        int cells=Math.Max((min+Gap+Step-1)/Step,(requested+Gap+Step/2)/Step);
        return cells*Step-Gap;
    }
    internal static Size FitSize(Size requested,Size min)
    {
        return new Size(Span(requested.Width,min.Width),Span(requested.Height,min.Height));
    }

    // Work in screen coordinates. For trailing edges, the next grid line is
    // one gutter beyond the painted edge. The opposite edge never moves.
    List<int> Candidates(bool horizontal,bool leading,int anchor,int original,int min,int delta)
    {
        int start=horizontal?area.Left:area.Top, end=horizontal?area.Right:area.Bottom;
        int lo=leading?start:anchor+min, hi=leading?anchor-min:end;
        int goal=Math.Max(lo,Math.Min(hi,original+delta));
        var guides=new List<int>{original,leading?start+Step:end-Step};
        if(min<=190) guides.Add(leading?anchor-190:anchor+190);
        guides.Add(leading?anchor-394:anchor+394);
        foreach(var other in occupied) {
            int a=horizontal?other.Left:other.Top, b=horizontal?other.Right:other.Bottom;
            guides.Add(leading?a:b);
            guides.Add(leading?b+Gap:a-Gap);
        }
        guides.RemoveAll(edge=>edge<lo || edge>hi);
        var options=new List<int>(guides);
        for(int p=start+(leading?0:Step-Gap);p<=hi;p+=Step) {
            if(p<lo) continue;
            bool near=false;
            foreach(int guide in guides) if(Math.Abs(guide-p)<=Step/2) { near=true; break; }
            if(!near) options.Add(p);
        }
        options.Sort((a,b)=>Math.Abs(a-goal).CompareTo(Math.Abs(b-goal)));
        return options;
    }

    internal Rectangle Stretch(Rectangle original,Size min,Border edge,int dx,int dy)
    {
        bool left=(edge&Border.Left)!=0,top=(edge&Border.Top)!=0;
        bool xAxis=left || (edge&Border.Right)!=0, yAxis=top || (edge&Border.Bottom)!=0;
        int x0=left?original.Left:original.Right, y0=top?original.Top:original.Bottom;
        int fixedX=left?original.Right:original.Left, fixedY=top?original.Bottom:original.Top;
        var xx=xAxis?Candidates(true,left,fixedX,x0,min.Width,dx):new List<int>{x0};
        var yy=yAxis?Candidates(false,top,fixedY,y0,min.Height,dy):new List<int>{y0};
        Rectangle best=original;
        long score=long.MaxValue;
        foreach(int x in xx) {
            long xDiff=x-x0-(xAxis?dx:0);
            if(xDiff*xDiff>=score) break;
            foreach(int y in yy) {
                long yDiff=y-y0-(yAxis?dy:0);
                long distance=xDiff*xDiff+yDiff*yDiff;
                if(distance>=score) break;
                var r=Rectangle.FromLTRB(left?x:fixedX,top?y:fixedY,left?fixedX:x,top?fixedY:y);
                var padded=Rectangle.Inflate(r,Gap,Gap);
                bool blocked=false;
                foreach(var other in occupied) if(padded.IntersectsWith(other)) {blocked=true;break;}
                if(blocked) continue;
                score=distance;
                best=r;
                break;
            }
        }
        return best;
    }
    bool Clear(Point at)
    {
        var bounds=new Rectangle(at,size);
        if(!area.Contains(bounds)) return false;
        bounds.Inflate(Clearance,Clearance);
        foreach(var r in occupied) if(bounds.IntersectsWith(r)) return false;
        return true;
    }

    // Resolve collisions only on release, so a tile can travel across other tiles.
    // Include alignment positions in the search, even when a neighbour is resized.
    internal bool TryDrop(Point wanted,out Point result)
    {
        result=wanted;
        if(Clear(wanted)) return true;
        var columns=new List<int>(xs);
        var rows=new List<int>(ys);
        for(int x=area.Left;x+size.Width<=area.Right;x+=Step) columns.Add(x);
        for(int y=area.Top;y+size.Height<=area.Bottom;y+=Step) rows.Add(y);
        long best=long.MaxValue;
        foreach(int y in rows) foreach(int x in columns) {
            long dx=x-wanted.X,dy=y-wanted.Y;
            long distance=dx*dx+dy*dy;
            if(distance>=best) continue;
            Point p=new Point(x,y);
            if(!Clear(p)) continue;
            result=p;
            best=distance;
        }
        return best!=long.MaxValue;
    }
}
