using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

internal sealed class Attendance
{
    const string Stamp="yyyy-MM-dd HH:mm:ss";
    const string Header="출근 (한국 시간),퇴근 (한국 시간),경과 (시:분:초)";
    readonly string path;
    // An unmatched final start persists across sleep, midnight and application restarts.
    readonly List<DateTime> times=new List<DateTime>();
    internal event Action<DateTime,bool> EarlyArrivalChanged;
    void UpdateEarlyArrival(DateTime arrival,bool recorded)
    {
        var changed=EarlyArrivalChanged;
        if(changed==null || arrival.Hour>=8) return;
        // Only starts occupy even positions. A second shift must not clear the first.
        if(!recorded) {
            for(int i=Count-2;i>=0 && times[i].Date==arrival.Date;i-=2)
                if(times[i].Hour<8) return;
        }
        try { changed(arrival.Date,recorded); }
        catch(Exception ex) {
            throw new IOException("출퇴근 기록은 저장했지만 습관 기록을 갱신하지 못했습니다.\n"+ex.Message,ex);
        }
    }
    internal bool Working { get { return times.Count%2==1; } }
    internal int Count { get { return times.Count; } }
    internal string Error {get;private set;}
    internal DateTime Start {get {return times[Count-(Working?1:2)];}}
    internal DateTime Last {get {return times[Count-1];}}
    internal static string Duration(TimeSpan span,bool seconds)
    {
        if(span<TimeSpan.Zero) span=TimeSpan.Zero;
        return ((int)span.TotalHours).ToString("00")+":"+span.Minutes.ToString("00")+
            (seconds?":"+span.Seconds.ToString("00"):"");
    }
    static string Format(DateTime time) { return time.ToString(Stamp,CultureInfo.InvariantCulture); }
    static DateTime Parse(string text) {return DateTime.ParseExact(text,Stamp,CultureInfo.InvariantCulture);}
    internal Attendance(string file)
    {
        path=file;
        try {
            if(!File.Exists(file)) return;
            string[] lines=File.ReadAllLines(file,Encoding.UTF8);
            if(lines.Length==0 || lines[0]!=Header) throw new InvalidDataException();
            foreach(string line in lines.Skip(1)) {
                string[] fields=line.Split(',');
                if(Working || fields.Length!=3) throw new InvalidDataException();
                Add(Parse(fields[0]));
                if(fields[1]!="") Add(Parse(fields[1]));
            }
        } catch(Exception) {
            times.Clear();
            Error="기록을 읽을 수 없습니다. 파일을 확인한 뒤 달달을 다시 실행하세요.";
        }
    }
    void Add(DateTime time)
    {
        if(Count>0 && time<Last) throw new InvalidDataException("이전 기록보다 이른 시각입니다. PC 시간을 확인하세요.");
        times.Add(time);
    }
    void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+".tmp";
        using(var output=new StreamWriter(temp,false,new UTF8Encoding(true))) {
            output.WriteLine(Header);
            for(int i=0;i<Count;i+=2) {
                string end=i+1<Count?Format(times[i+1])+","+Duration(times[i+1]-times[i],true):",";
                output.WriteLine(Format(times[i])+","+end);
            }
        }
        if(File.Exists(path)) File.Replace(temp,path,path+".bak");
        else File.Move(temp,path);
    }
    internal bool Record(bool arrival,DateTime seoul)
    {
        if(Error!=null) throw new InvalidDataException(Error);
        if(arrival==Working) return false;
        Add(seoul.AddTicks(-(seoul.Ticks%TimeSpan.TicksPerSecond)));
        try { Save(); }
        catch { times.RemoveAt(Count-1); throw; }
        if(arrival) UpdateEarlyArrival(Last,true);
        return true;
    }
    internal void Undo()
    {
        if(Count==0) return;
        var old=Last;
        times.RemoveAt(Count-1);
        try {Save();}
        catch {times.Add(old);throw;}
        if(!Working) UpdateEarlyArrival(old,false);
    }
    internal void ConfirmUndo()
    {
        if(Count==0) return;
        if(ConfirmDialog.Ask("마지막 기록을 취소할까요?",Format(Last)+"  "+(Working?"출근":"퇴근"),
            "이 시각만 출퇴근 기록에서 지워져요.","기록 취소",Dark)) Undo();
    }
    internal bool Dark {get;set;}
    internal bool Visible(DateTime now) {return Working || (Count>0 && Last.Date==now.Date);}
    internal static RectangleF Button(CardLayout layout,bool arrival)
    {
        if(layout.CompactAttendance) {
            float center=49+(arrival?.25f:.75f)*(layout.H-63);
            return new RectangleF(layout.W-88,center-15,68,30);
        }
        float gap=12, width=(layout.W-44-gap)/2;
        return new RectangleF(arrival?22:22+width+gap,layout.H-57,width,38);
    }
    internal void Click(Point pt,CardLayout layout,DateTime seoul)
    {
        if(pt.Y<48 && pt.X>=layout.W-(layout.CompactAttendance?91:110)) {History();return;}
        if(Button(layout,true).Contains(pt.X,pt.Y)) Record(true,seoul);
        else if(Button(layout,false).Contains(pt.X,pt.Y)) Record(false,seoul);
    }
    internal void History()
    {
        if(Error!=null) throw new InvalidDataException(Error);
        using(var dialog=new AttendanceDialog(times,Dark,()=>{
            try { System.Diagnostics.Process.Start("explorer.exe","\""+Path.GetDirectoryName(path)+"\""); }
            catch(Exception ex) { MessageBox.Show(ex.Message,"저장 폴더 열기"); }
        })) dialog.ShowDialog();
    }
}

internal sealed partial class Cards
{
    void WorkTimes(Attendance log,DateTime local)
    {
        Color accent=Accent;
        bool compact=layout.CompactAttendance;
        bool active=log.Working, recorded=log.Visible(local);
        Label("\uE821",compact?29:33,35,18,accent,false,StringAlignment.Center,"Segoe MDL2 Assets");
        Heading("출퇴근 기록",compact?46:52,29,Fg);
        Area(W-91,14,78,30,"출퇴근 기록 보기");
        Ko("기록 보기",W-42,34,12.5f,Sub,false,StringAlignment.Far);
        Label("›",W-29,35,20,Sub);
        float mid=(H-11)/2;
        bool overnight=recorded && log.Start.Date!=local.Date;
        if(log.Error!=null) {
            Ko("기록 파일 확인 필요",W/2,compact?H/2+20:mid+4,14,Red,true);
            if(compact) return;
        }
        if(compact) Rect(22,49+(H-63)/2-.5f,W-44,1,.5f,Soft);
        for(int i=0;i<2;i++) {
            bool arrival=i==0;
            var r=Attendance.Button(layout,arrival);
            float x=r.X+r.Width/2;
            if(log.Error==null) {
                string title=arrival?(overnight?log.Start.ToString("M/d")+" 출근":"출근 시각"):"퇴근 시각";
                bool stamped=recorded && (arrival || !active);
                string time=stamped?(arrival?log.Start:log.Last).ToString("HH:mm"):"--:--";
                if(compact) {
                    float y=r.Y+r.Height/2;
                    Label(time,22,y+7,21,stamped?Fg:Sub,true,StringAlignment.Near);
                    if(arrival && overnight) Label(log.Start.ToString("M/d"),96,y+5,13,Sub,false,StringAlignment.Near);
                } else {
                    Ko(title,x,mid-10,13,Sub);
                    Label(time,x,mid+20,26,stamped?Fg:Sub,true);
                }
            }
            bool enabled=log.Error==null && arrival!=active;
            Color tint=dark?Color.FromArgb(43,60,87):Color.FromArgb(229,237,255);
            Rect(r.X,r.Y,r.Width,r.Height,compact?15:14,enabled?(compact?tint:accent):Soft);
            if(enabled) Area(r.X,r.Y,r.Width,r.Height,arrival?"출근 기록":"퇴근 기록");
            Ko(arrival?"출근":"퇴근",x,r.Y+r.Height/2+5,compact?13:14,enabled?(compact?accent:dark?Bg:Paper):Sub,true);
        }
    }
}
