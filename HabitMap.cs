using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

internal sealed partial class HabitBook
{
    // Mode 0 = weekly editor, 1 = monthly calendar, 2 = annual contribution grid.
    internal int Mode,MonthsBack,YearsBack;
    internal Habit Filter;
    internal void SetMode(int mode)
    {
        Mode=mode;
        if(mode==0) WeeksBack=0;
        if(mode==1) MonthsBack=0;
        if(mode==2) YearsBack=0;
    }
    internal void GoToWeek(DateTime day,DateTime today)
    {
        SetMode(0);
        WeeksBack=Math.Max(0,(Monday(today)-Monday(day)).Days/7);
        if(Filter!=null && Filter.Archived) Filter=null;
    }
    internal void ChangePeriod(int change)
    {
        if(Mode==0) WeeksBack=change==0?0:Math.Min(5200,Math.Max(0,WeeksBack+change));
        if(Mode==1) MonthsBack=change==0?0:Math.Min(1200,Math.Max(0,MonthsBack+change));
        if(Mode==2) YearsBack=change==0?0:Math.Min(100,Math.Max(0,YearsBack+change));
    }
    internal static int TabStart(float width) {return width<390?71:116;}
    internal bool MapClick(Point p,CardLayout layout,DateTime today)
    {
        if(p.Y<48) {
            float x=p.X-TabStart(layout.W);
            if(p.X>=layout.W-44) Edit(null,layout);
            else if(p.X>=layout.W-81) ChangePeriod(-1);
            else if(p.X>=layout.W-149) ChangePeriod(0);
            else if(p.X>=layout.W-185) ChangePeriod(1);
            else if(x>=0 && x<84) SetMode((int)(x/28));
            return true;
        }
        if(Mode==0) return false;
        if(p.Y<73 && p.X<layout.W*.53f) {
            var active=Active;
            int index=Array.IndexOf(active,Filter)+1;
            Filter=index<active.Length?active[index]:null;
            return true;
        }
        var view=new HabitMap(this,layout,today);
        for(int i=0;i<view.Counts.Length;i++) {
            DateTime day=view.First.AddDays(i);
            if(day>today) break;
            if(view.Cell(i).Contains(p.X,p.Y)) {
                GoToWeek(day,today);
                if(Filter!=null) Page=Math.Max(0,Array.IndexOf(Active,Filter))/layout.Capacity;
                break;
            }
        }
        return true;
    }
}

internal sealed class HabitMap
{
    internal readonly DateTime First;
    internal readonly int[] Counts;
    internal readonly int Offset,Columns,Bands;
    internal readonly bool Month,Legend;
    internal readonly float Left,Top,DX,DY,Header,BandHeight;
    internal readonly Habit Selected;
    internal readonly int Days,Checks;
    internal HabitMap(HabitBook book,CardLayout layout,DateTime today,float summaryTop=0)
    {
        bool mini=summaryTop>0;
        Month=book.Mode==1 && !mini;
        First=Month?new DateTime(today.Year,today.Month,1).AddMonths(-book.MonthsBack):
              new DateTime(today.Year-(mini?0:book.YearsBack),1,1);
        Counts=new int[Month?DateTime.DaysInMonth(First.Year,First.Month):DateTime.IsLeapYear(First.Year)?366:365];
        Selected=mini || book.Filter==null || book.Filter.Archived?null:book.Filter;
        foreach(Habit h in Selected==null?book.Active:new[]{Selected}) {
            foreach(var d in h.Dates) {
                int index=(d-First).Days;
                if(index>=0 && index<Counts.Length && d<=today) Counts[index]++;
            }
        }
        Days=Counts.Count(n=>n>0);
        Checks=Counts.Sum();
        Offset=((int)First.DayOfWeek+6)%7;
        int weeks=(Offset+Counts.Length+6)/7;
        Top=mini?summaryTop+33:72;
        float available=layout.H-Top-14;
        Legend=!mini && available>=160;
        if(Legend) available-=27;
        Header=available>=92?20:0;
        if(Month) {
            Bands=1; Columns=7;
            DY=(available-Header)/weeks;
            DX=Math.Min((layout.W-40)/7,Math.Max(20,DY*1.6f));
            Left=(layout.W-DX*7)/2;
            BandHeight=available;
        } else {
            Bands=available>=202 && layout.W<620?2:1;
            Columns=(weeks+Bands-1)/Bands;
            BandHeight=available/Bands;
            Left=layout.W>=365?40:20;
            DX=(layout.W-Left-20)/Columns;
            DY=Math.Min((BandHeight-Header)/7,DX*1.25f);
            Top+=Math.Max(0,(BandHeight-Header-7*DY)/2);
        }
    }
    internal RectangleF Cell(int i)
    {
        int n=i+Offset,week=n/7,d=n%7;
        return Month?new RectangleF(Left+d*DX,Top+Header+week*DY,DX,DY):
            new RectangleF(Left+week%Columns*DX,Top+Header+week/Columns*BandHeight+d*DY,DX,DY);
    }
}

internal sealed partial class Cards
{
    static readonly Color[] Leaves={Color.FromArgb(218,242,227),Color.FromArgb(156,221,179),
        Color.FromArgb(72,183,125),Color.FromArgb(23,139,94),Color.FromArgb(9,94,65)};
    static readonly Color[] NightLeaves={Color.FromArgb(26,68,50),Color.FromArgb(29,104,70),
        Color.FromArgb(36,151,97),Color.FromArgb(73,195,125),Color.FromArgb(147,239,176)};
    void HabitHeader(HabitBook book,DateTime today,Color accent)
    {
        int tab=HabitBook.TabStart(W);
        Heading(W<390?"습관":"습관 기록",21,29,Fg);
        Rect(tab,15,84,27,11,Soft);
        Rect(tab+book.Mode*28+1,16,26,25,10,accent);
        for(int i=0;i<3;i++) {
            Area(tab+i*28,15,28,27,new[]{"주간 기록","월별 기록","연간 기록"}[i]);
            Ko("주월년"[i].ToString(),tab+14+i*28,33,12,book.Mode==i?Bg:Sub,book.Mode==i);
        }
        var mon=book.Monday(today);
        string name=book.WeeksBack==0?"이번 주":mon.ToString("M.d")+"–"+mon.AddDays(6).ToString("M.d");
        int back=book.WeeksBack;
        if(book.Mode==1) {
            back=book.MonthsBack;
            name=today.AddMonths(-back).ToString("yyyy.MM",CultureInfo.InvariantCulture);
        } else if(book.Mode==2) { back=book.YearsBack;name=(today.Year-back)+"년"; }
        string unit=new[]{"주","달","해"}[book.Mode];
        IconArea(W-167,29,"이전 "+unit);
        Area(W-149,14,68,30,new[]{"이번 주로","이번 달로","올해로"}[book.Mode]+" 돌아가기");
        if(back>0) IconArea(W-63,29,"다음 "+unit);
        Label("‹",W-167,35,23,Fg);
        Ko(name,W-115,34,12,Sub);
        Label("›",W-63,35,23,back==0?Soft:Fg);
        Plus(W-29,29,"습관 추가");
    }
    void Grass(HabitBook book,DateTime today,float summaryTop)
    {
        if(summaryTop==0) Area(17,48,W*.53f-17,24,"표시할 습관 변경");
        var map=new HabitMap(book,layout,today,summaryTop);
        bool mini=summaryTop>0;
        float baseline=mini?summaryTop+23:62;
        Color[] colors=dark?NightLeaves:Leaves;
        if(mini) {
            using(var pen=new Pen(Soft,1)) g.DrawLine(pen,23,summaryTop,W-23,summaryTop);
            Ko("올해 기록",23,baseline,13,Fg,true,StringAlignment.Near);
        } else {
            string filter=map.Selected==null?"전체 습관":map.Selected.Name;
            using(var f=new Font("Malgun Gothic",13,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(Fg))
            using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}) {
                g.DrawString(filter,f,brush,new RectangleF(23,baseline-16,W*.43f-23,22),fmt);
                float end=Math.Min(W*.43f,23+g.MeasureString(filter,f).Width);
                Label("›",end+7,baseline,17,Sub);
            }
        }
        Ko(map.Days+"일 기록  ·  총 "+map.Checks+"회",W-23,baseline,12,Sub,false,StringAlignment.Far);
        if(map.Month && map.Header>0)
            for(int d=0;d<7;d++) Ko("월화수목금토일"[d].ToString(),map.Left+(d+.5f)*map.DX,map.Top+13,11,Sub);
        if(!map.Month && map.Left>25 && map.DY>=8) {
            for(int b=0;b<map.Bands;b++) for(int d=0;d<7;d+=3)
                Ko("월화수목금토일"[d].ToString(),25,map.Top+map.Header+b*map.BandHeight+(d+.5f)*map.DY+3.5f,10,Sub);
        }
        for(int i=0;i<map.Counts.Length;i++) {
            var date=map.First.AddDays(i);
            var cell=map.Cell(i);
            if(!map.Month && map.Header>0 && date.Day==1) {
                Label(date.Month.ToString(),cell.Left+3,cell.Top-(i+map.Offset)%7*map.DY-5,10.5f,Sub);
            }
            int count=map.Counts[i];
            bool future=date>today;
            int grade=map.Selected==null?Math.Min(4,count):4;
            Color tile=count>0?colors[grade]:future?Color.FromArgb(85,Soft):Soft;
            float pad=Math.Min(map.DX,map.DY)*(map.Month?.065f:.105f);
            float w=cell.Width-2*pad,h=cell.Height-2*pad;
            float radius=Math.Min(7,Math.Min(w,h)*.22f);
            Rect(cell.X+pad,cell.Y+pad,w,h,radius,tile);
            if(date==today) {
                using(var pen=new Pen(dark?Color.FromArgb(141,187,255):Blue,Math.Min(1.6f,w*.2f)))
                using(var path=Rounded(cell.X+pad,cell.Y+pad,w,h,radius)) g.DrawPath(pen,path);
            }
            if(map.Month && map.DY>=15) {
                float px=Math.Min(15,map.DY*.59f);
                Color text=future?Color.FromArgb(125,Sub):count==0?Fg:dark?(grade>=3?Ink:Paper):(grade>=3?Paper:Ink);
                Label(date.Day.ToString(),cell.X+cell.Width/2,cell.Y+cell.Height/2+px*.33f,px,text,count>0);
            }
        }
        if(map.Legend) {
            Ko("날짜를 누르면 주간 보기",23,H-19,11,Sub,false,StringAlignment.Near);
            if(map.Selected==null) {
                Label("0",W-122,H-19,11,Sub);
                for(int i=0;i<=4;i++) Rect(W-111+i*14,H-29,11,11,2,i==0?Soft:colors[i]);
                Label("4+",W-32,H-19,11,Sub);
            } else {
                Rect(W-62,H-29,11,11,2,colors[4]);
                Ko("완료",W-23,H-19,11,Sub,false,StringAlignment.Far);
            }
        }
    }
}
