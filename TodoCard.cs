using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class TodoRow
{
    internal TodoItem Item;
    internal float Top,Height;
    internal bool Heading;
    internal float Center { get { return Top+Height/2; } }
}

internal sealed class TodoView
{
    readonly List<List<TodoRow>> pages=new List<List<TodoRow>>();
    internal readonly List<TodoRow> Rows;
    internal readonly int Page;
    internal int Pages { get { return pages.Count; } }
    internal static int Capacity(CardLayout l) { return Math.Max(1,(int)((l.H-130)/38)); }
    internal TodoView(TodoBook book,CardLayout l)
    {
        var rows=new List<TodoRow>();
        pages.Add(rows);
        int count=Capacity(l);
        float height=book.Past?42:Math.Min(52,(l.H-130)/count);
        float y=book.Past?53:71;
        DateTime date=DateTime.MinValue;
        foreach(var t in book.Past?book.Previous:book.Current) {
            bool heading=book.Past && date!=t.Day;
            if(book.Past ? y+(heading?29:0)+height>l.H-14 : rows.Count>=count) {
                rows=new List<TodoRow>();
                pages.Add(rows);
                heading=book.Past;
                y=book.Past?53:71;
            }
            if(heading) y+=29;
            rows.Add(new TodoRow{Item=t,Top=y,Height=height,Heading=heading});
            y+=height;
            date=t.Day;
        }
        Page=book.Page=Math.Max(0,Math.Min(Pages-1,book.Page));
        Rows=pages[Page];
    }
    internal TodoItem Hit(Point p)
    {
        var row=Rows.FirstOrDefault(r=>p.Y>=r.Top && p.Y<r.Top+r.Height);
        return row==null?null:row.Item;
    }
}

internal sealed partial class TodoBook
{
    TodoItem last;
    DateTime clicked;
    internal TodoItem Highlight { get; set; }
    internal event Action<TodoItem> EditRequested;
    internal void Submit(TodoItem item,string text,CardLayout l,DateTime date)
    {
        if(string.IsNullOrWhiteSpace(text)) return;
        StartDay(date);
        var saved=Write(item,text);
        if(item==null) {
            Show(false);
            Page=Array.IndexOf(Current,saved)/TodoView.Capacity(l);
        }
    }
    internal void ConfirmRemove(TodoItem item,bool dark)
    {
        if(ConfirmDialog.Ask("할 일을 삭제할까요?",item.Text,"삭제한 할 일은 복원할 수 없어요.","삭제",dark)) Remove(item,false);
    }
    internal void Click(Point p,CardLayout l)
    {
        if(Error!=null) { MessageBox.Show(Error,"오늘 할 일"); return; }
        MarkSeen();
        var view=new TodoView(this,l);
        if(p.Y<51 && p.X>=l.W-150) { Show(!Past); return; }
        if(view.Pages>1 && p.Y>=51 && p.Y<(Past?81:71) && p.X>=l.W-115) {
            if(p.X<l.W-78 && view.Page>0) Page--;
            if(p.X>l.W-48 && view.Page+1<view.Pages) Page++;
            return;
        }
        if(!Past && p.Y>=l.H-58 && p.Y<l.H-18 && p.X>=20 && p.X<l.W-20) {
            if(EditRequested!=null) EditRequested(null);
            return;
        }
        TodoItem item=view.Hit(p);
        if(item==null) return;
        if(Past && p.X>=l.W-65) { Bring(item); return; }
        if(!Past && p.X<57) { Toggle(item); return; }
        DateTime now=DateTime.UtcNow;
        if(item==last && (now-clicked).TotalMilliseconds<SystemInformation.DoubleClickTime) {
            last=null;
            if(EditRequested!=null) EditRequested(item);
        } else { last=item; clicked=now; }
    }
}

internal sealed partial class Cards
{
    void TodoList(TodoBook book,DateTime today)
    {
        if(book==null) { book=new TodoBook(null); book.StartDay(today); }
        var view=new TodoView(book,layout);
        bool past=book.Past;
        var left=StringAlignment.Near;
        Color accent=dark?Color.FromArgb(143,181,255):Blue;
        Color tint=dark?Color.FromArgb(44,59,88):Color.FromArgb(231,238,255);
        Heading(past?"지난 할 일":"오늘 할 일",24,32,Fg);
        Rect(W-146,16,124,32,15,tint);
        Area(W-146,16,124,32,past?"오늘로 돌아가기":"지난 할 일 보기");
        int old=book.Previous.Length;
        Ko(past?"오늘로 돌아가기":"지난 할 일"+(old>0?"  "+old:""),W-(past?76:92),37,13,accent,true);
        Label(past?"‹":"›",W-(past?130:38),37,17,accent);
        if(!past) Ko(DateText(today),24,64,13,Sub,false,left);
        if(view.Pages>1) {
            float y=past?73:65;
            if(view.Page>0) Area(W-110,51,30,past?29:20,"이전 목록");
            if(view.Page+1<view.Pages) Area(W-46,51,30,past?29:20,"다음 목록");
            Label("‹",W-95,y,19,view.Page==0?Soft:Sub);
            Label((view.Page+1)+" / "+view.Pages,W-63,y-1,12,Sub);
            Label("›",W-31,y,19,view.Page+1==view.Pages?Soft:Sub);
        }
        if(view.Rows.Count==0)
            Ko(book.Error??(past?"지난 할 일이 없어요":"오늘 할 일을 추가해 보세요"),W/2,
                past?H/2+24:H/2+11,book.Error==null?14:12,Sub);
        TodoRow last=null;
        foreach(var row in view.Rows) {
            var t=row.Item;
            float y=row.Center;
            if(row.Heading) {
                var date=t.Day;
                string heading=date==today.AddDays(-1)?"어제  ·  "+date.Month+"월 "+date.Day+"일":DateText(date);
                if(date.Year!=today.Year) heading=date.Year+"년 "+heading;
                Ko(heading,24,row.Top-9,13,Sub,true,left);
            } else if(last!=null) Rect(past?24:57,row.Top,past?W-48:W-81,1,.5f,Soft);
            if(t==book.Highlight) Rect(16,row.Top+1,W-32,row.Height-2,10,tint);
            if(past) {
                Plus(W-41,y,"오늘 할 일에 추가");
            } else if(t.Done) {
                Rect(25,y-10,20,20,10,dark?Blue:accent);
                using(var pen=new Pen(Color.White,1.8f))
                    g.DrawLines(pen,new[]{new PointF(30,y),new PointF(34,y+4),new PointF(40,y-4)});
            } else using(var pen=new Pen(dark?Sub:Color.FromArgb(139,146,162),1.5f)) g.DrawEllipse(pen,25,y-10,20,20);
            if(!past) IconArea(35,y,t.Done?"완료 취소":"완료");
            Area(past?18:57,row.Top+1,W-(past?83:75),row.Height-2,past?"두 번 클릭하여 수정":"두 번 클릭하여 수정 · 끌어서 순서 변경");
            using(var font=new Font("Malgun Gothic",layout.Body,t.Done?FontStyle.Strikeout:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(t.Done?Sub:Fg))
            using(var format=new StringFormat{FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter,
                LineAlignment=StringAlignment.Center}) {
                g.DrawString(t.Text,font,brush,new RectangleF(past?22:55,y-16,W-(past?86:77),32),format);
            }
            last=row;
        }
        if(!past) {
            Rect(20,H-58,W-40,40,14,dark?Soft:Color.FromArgb(239,240,245));
            Area(20,H-58,W-40,40,"할 일 추가");
            Plus(42,H-38,null);
            Ko("할 일 추가",63,H-33,layout.Body,Sub,false,left);
        }
    }
    static string DateText(DateTime d)
    {
        return d.Month+"월 "+d.Day+"일 "+"일월화수목금토"[(int)d.DayOfWeek]+"요일";
    }
}
