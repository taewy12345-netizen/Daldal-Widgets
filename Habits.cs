using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class Habit
{
    internal string Name;
    internal bool Archived;
    internal readonly HashSet<DateTime> Dates=new HashSet<DateTime>();
    internal readonly HashSet<DateTime> Automatic=new HashSet<DateTime>();
    internal Habit(string name) { Name=name; }
    internal int Streak(DateTime day)
    {
        if(!Dates.Contains(day)) day=day.AddDays(-1);
        int n=0;
        while(Dates.Contains(day)) { n++; day=day.AddDays(-1); }
        return n;
    }
}

internal sealed partial class HabitBook
{
    internal readonly List<Habit> All=new List<Habit>();
    internal Habit[] Active { get { return All.Where(x=>!x.Archived).ToArray(); } }
    internal int Page,WeeksBack;
    readonly string file;
    internal HabitBook(string path)
    {
        file=path;
        if(!File.Exists(path)) {
            foreach(string name in new[]{"논문 읽기","운동","영어 공부"}) All.Add(new Habit(name));
            return;
        }
        foreach(string line in File.ReadAllLines(path)) {
            string[] fields=line.Split('\t');
            if(fields.Length!=3 && fields.Length!=4) throw new InvalidDataException("습관 기록 파일 형식을 확인하세요.");
            Habit h=new Habit(fields[1]) {Archived=fields[0]=="1"};
            foreach(string date in fields[2].Split(new[]{','},StringSplitOptions.RemoveEmptyEntries))
                h.Dates.Add(DateTime.ParseExact(date,"yyyyMMdd",CultureInfo.InvariantCulture));
            if(fields.Length==4) {
                foreach(string date in fields[3].Split(new[]{','},StringSplitOptions.RemoveEmptyEntries))
                    h.Automatic.Add(DateTime.ParseExact(date,"yyyyMMdd",CultureInfo.InvariantCulture));
                h.Automatic.IntersectWith(h.Dates);
            }
            All.Add(h);
        }
    }
    static string DateList(IEnumerable<DateTime> dates)
    {
        return string.Join(",",dates.OrderBy(d=>d).Select(d=>d.ToString("yyyyMMdd",CultureInfo.InvariantCulture)));
    }
    void Save(bool deleting=false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string temp=file+".tmp";
        File.WriteAllLines(temp,All.Select(h=>(h.Archived?"1":"0")+"\t"+h.Name+"\t"+
            DateList(h.Dates)+(h.Automatic.Count==0?"":"\t"+DateList(h.Automatic))));
        // Keep the rolling backup free of the deleted row as well.
        if(deleting && File.Exists(file+".bak")) File.Copy(temp,file+".bak",true);
        if(File.Exists(file)) File.Replace(temp,file,deleting?null:file+".bak");
        else File.Move(temp,file);
    }
    internal void Delete(Habit h)
    {
        int index=All.IndexOf(h);
        if(index<0) return;
        All.RemoveAt(index);
        try { Save(true); }
        catch { All.Insert(index,h); throw; }
        if(Filter==h) Filter=null;
        if(Active.Length==0) { Page=0; SetMode(0); }
    }
    internal bool ConfirmDelete(Habit h,IWin32Window owner=null)
    {
        if(h==null || !All.Contains(h)) return false;
        string detail="삭제한 습관과 완료 기록은 복원할 수 없어요.";
        if(h.Name.Trim()=="출근") detail+="\n출퇴근 시각은 그대로 남아요.";
        if(!ConfirmDialog.Ask("습관을 삭제할까요?",h.Name+"  ·  완료 "+h.Dates.Count+"회",detail,"삭제",Dark,owner)) return false;
        Delete(h);
        return true;
    }
    internal void Change(Habit h,string name,bool archived)
    {
        bool fresh=h==null;
        if(fresh) h=new Habit(name);
        string old=h.Name;
        bool was=h.Archived;
        h.Name=name.Replace('\t',' ').Replace('\r',' ').Replace('\n',' ').Trim();
        h.Archived=archived;
        if(fresh) All.Add(h);
        try { Save(); }
        catch { if(fresh) All.Remove(h); h.Name=old; h.Archived=was; throw; }
    }
    internal void Toggle(Habit h,DateTime date,DateTime today)
    {
        date=date.Date;
        if(date>today.Date || h.Archived) return;
        bool auto=h.Automatic.Remove(date);
        bool added=h.Dates.Add(date);
        if(!added) h.Dates.Remove(date);
        try { Save(); }
        catch { if(added) h.Dates.Remove(date); else h.Dates.Add(date); if(auto) h.Automatic.Add(date); throw; }
    }
    internal void EarlyArrival(DateTime day,bool recorded)
    {
        var h=All.FirstOrDefault(item=>!item.Archived && item.Name.Trim()=="출근");
        if(h==null) return;
        if(recorded) {
            if(!h.Dates.Add(day)) return;
            h.Automatic.Add(day);
        } else {
            if(!h.Automatic.Remove(day)) return;
            h.Dates.Remove(day);
        }
        try { Save(); }
        catch {
            if(recorded) {h.Automatic.Remove(day);h.Dates.Remove(day);}
            else {h.Automatic.Add(day);h.Dates.Add(day);}
            throw;
        }
    }
    internal DateTime Monday(DateTime today)
    {
        return today.Date.AddDays(-((6+(int)today.DayOfWeek)%7)-WeeksBack*7);
    }
    internal bool Dark {get;set;}
    internal void Edit(Habit h,CardLayout layout)
    {
        bool fresh=h==null;
        using(var form=new HabitDialog(fresh?null:h.Name,Dark)) {
            form.Remove.Click+=(s,e)=>{
                try { if(ConfirmDelete(h,form)) form.DialogResult=DialogResult.Abort; }
                catch(Exception ex) { MessageBox.Show(form,ex.Message,"습관 삭제 실패"); }
            };
            var input=form.Input;
            var answer=form.ShowDialog();
            if(answer==DialogResult.Ignore && !fresh) Change(h,h.Name,true);
            if(answer==DialogResult.OK && !string.IsNullOrWhiteSpace(input.Text)) {
                Change(h,input.Text,false);
                if(fresh) { SetMode(0); Page=(Active.Length-1)/layout.Capacity; }
            }
        }
    }
    internal void Click(Point p,CardLayout layout,DateTime today)
    {
        if(MapClick(p,layout,today)) return;
        var view=new HabitView(this,layout);
        if(view.Pages>1 && p.Y<69 && p.X<view.Start) { Page=(Page+1)%view.Pages; return; }
        if(view.SummaryTop>0 && p.Y>=view.SummaryTop) {Filter=null;SetMode(2);return;}
        if(view.Items.Length==0) {Edit(null,layout);return;}
        int row=(int)Math.Floor((p.Y-69)/view.Row);
        if(row<0 || row>=view.Items.Length) return;
        Habit h=view.Items[row];
        if(p.X<view.Start) { Edit(h,layout); return; }
        int col=(int)((p.X-view.Start)/view.Cell);
        if(col>=0 && col<7) Toggle(h,Monday(today).AddDays(col),today);
    }
}

internal sealed class HabitView
{
    internal readonly Habit[] Items;
    internal readonly float Row,Start,Cell,SummaryTop;
    internal readonly int Pages;
    internal readonly bool Wide;
    internal HabitView(HabitBook book,CardLayout layout)
    {
        var active=book.Active;
        Pages=Math.Max(1,(active.Length+layout.Capacity-1)/layout.Capacity);
        book.Page=Math.Min(book.Page,Pages-1);
        Items=active.Skip(book.Page*layout.Capacity).Take(layout.Capacity).ToArray();
        Wide=layout.W>=510;
        Start=layout.W*.34f;
        Cell=(layout.W-Start-(Wide?92:23))/7;
        bool summary=Items.Length>0 && layout.H>=69+Items.Length*38+138 && book.WeeksBack==0;
        Row=summary?Math.Min(47,(layout.H-211)/Items.Length):Math.Min(58,(layout.H-80)/Math.Max(1,Items.Length));
        SummaryTop=summary?78+Items.Length*Row:0;
    }
}

internal sealed partial class Cards
{
    void HabitList(HabitBook book,DateTime today)
    {
        var view=new HabitView(book,layout);
        Color accent=Accent;
        HabitHeader(book,today,accent);
        if(book.Mode!=0) { Grass(book,today,0); return; }
        DateTime monday=book.Monday(today);
        if(view.Pages>1) Area(16,48,70,21,"다음 습관 목록");
        if(view.Pages>1) Label((book.Page+1)+"/"+view.Pages+"  ›",24,62,12,accent,true,StringAlignment.Near);
        if(view.SummaryTop>0) Grass(book,today,view.SummaryTop);
        if(view.Items.Length==0) {
            Area(W/2-60,H/2,120,32,"습관 추가");
            Plus(W/2-39,H/2+16,null);
            Ko("습관 추가",W/2+11,H/2+21,15,accent,true); return;
        }
        if(view.Wide) Ko("연속",W-51,62,12,Sub);
        for(int col=0;col<7;col++) {
            var day=monday.AddDays(col);
            string text="월화수목금토일"[col].ToString();
            if(view.Cell>=47) text+=" "+day.Day;
            Ko(text,view.Start+(col+.5f)*view.Cell,62,12.5f,day==today?accent:Sub,day==today);
        }
        using(var font=new Font("Malgun Gothic",layout.Body,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(Fg))
        using(var format=new StringFormat{LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
        for(int i=0;i<view.Items.Length;i++) {
            var item=view.Items[i];
            float y=69+(i+.5f)*view.Row;
            Area(17,y-view.Row/2+1,view.Start-17,view.Row-2,"습관 수정");
            g.DrawString(item.Name,font,brush,new RectangleF(23,y-15,view.Start-27,30),format);
            if(view.Wide) Ko(item.Streak(book.WeeksBack==0?today:monday.AddDays(6))+"일",W-51,y+5,13,Sub);
            for(int d=0;d<7;d++) {
                var date=monday.AddDays(d);
                float x=view.Start+(d+.5f)*view.Cell;
                float r=Math.Min(15,Math.Min(view.Row*.31f,view.Cell*.34f));
                bool done=item.Dates.Contains(date);
                Rect(x-r,y-r,2*r,2*r,r,done?accent:Soft);
                if(date<=today) Area(x-view.Cell/2+1,y-r-3,view.Cell-2,2*r+6,done?"체크 해제":"습관 체크");
                if(done) {
                    using(var pen=new Pen(dark?Bg:Paper,1.9f)) {
                        pen.StartCap=pen.EndCap=LineCap.Round; pen.LineJoin=LineJoin.Round;
                        g.DrawLines(pen,new[]{new PointF(x-r*.44f,y),new PointF(x-r*.12f,y+r*.31f),new PointF(x+r*.44f,y-r*.32f)});
                    }
                } else if(date==today) {
                    using(var pen=new Pen(accent,1.5f))g.DrawEllipse(pen,x-r,y-r,2*r,2*r);
                } else if(date>today) {
                    using(var pen=new Pen(Sub,1.2f))g.DrawLine(pen,x-2.5f,y,x+2.5f,y);
                }
            }
        }
    }
}
