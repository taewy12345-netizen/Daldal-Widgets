using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Keys=System.Windows.Forms.Keys;

internal static class Tests
{
    static void Check(bool result,string message) { if (!result) { Console.Error.WriteLine(message); throw new Exception(message); } }
    [STAThread]
    static void Main()
    {
        DialogChecks();
        ButtonChecks();
        QuickCopyChecks();
        StickyChecks();
        StickyBoldChecks();
        StickyDeleteChecks();
        StickyConfirmChecks();
        NotificationChecks();
        CaptureChecks();
        TodoInputChecks();
        TodoChecks();
        DaylightChecks();
        PlacementChecks();
        AttendanceChecks();
        EarlyArrivalChecks();
        HabitChecks();
        HabitDeletionChecks();
        HabitMapChecks();
        PowerChecks();
        ShapeChecks();
        BluetoothPinChecks();
        PlaybackChecks();
        DateTime sample = new DateTime(2026,12,12,4,32,0,DateTimeKind.Utc);
        DateTime seoul = CalendarData.Seoul(sample);
        Check(seoul.Hour==13 && CalendarData.London(sample).Hour==4,"winter offset");
        Check(CalendarData.London(sample.AddMonths(-6)).Hour==5,"summer offset");
        Check(CalendarData.Progress(seoul).Select(x=>Math.Round(100*x)).SequenceEqual(new double[]{95,37,56}),"percentages");
        Check(CalendarData.Progress(new DateTime(2028,1,1)).All(x=>x==0),"new year");
        Check(CalendarData.Progress(new DateTime(2028,3,1))[0]==60.0/366,"leap year");
        Check(CalendarData.Rows(new DateTime(2026,2,1))==4 && CalendarData.Rows(new DateTime(2026,8,1))==6,"grid");
        var days = CalendarData.Holidays(2027);
        Check(days.Count==24 && days.Count(x=>x.DayOfWeek==DayOfWeek.Sunday)==4 &&
              days.Contains(new DateTime(2027,2,9)) && days.Contains(new DateTime(2027,9,15)) &&
              days.Contains(new DateTime(2027,12,27)),"2027 holidays");
        Check(CalendarData.Holidays(2026).Contains(new DateTime(2026,5,25)),"2026 substitute holiday");
        for(int y=1901;y<=2050;y++) CalendarData.Holidays(y);
        Preview(sample,"preview.png",false,100,false);
        Preview(new DateTime(2026,8,31,14,58,0,DateTimeKind.Utc),"dark-test.png",true,80,true);
        Console.WriteLine("Calendar, clocks, holiday, rendering and progress checks passed.");
    }
    static void DialogChecks()
    {
        var date=new DateTime(2026,12,12,23,59,58);
        Check(AttendanceDialog.EndLabel(date,date.AddSeconds(1))=="23:59:59","same-day departure");
        Check(AttendanceDialog.EndLabel(date,date.AddSeconds(3))=="2026.12.13  00:00:01","overnight departure");
        foreach(bool dark in new[]{true,false}) {
            using(var form=new HabitDialog(null,dark)) {
                var add=(System.Windows.Forms.Button)form.AcceptButton;
                Check(!add.Enabled && form.Input.MaxLength==50,"empty habit");
                form.Input.Text="   ";
                Check(!add.Enabled,"blank habit");
                form.Input.Text="운동";
                Check(add.Enabled && form.CancelButton!=add,"valid habit and cancel");
            }
            using(var dialog=new StickyConfirm(new Rectangle(30,20,300,210),"스티커 메모 2","빈 메모",Color.LightGreen,true,dark))
                Check(dialog.AcceptButton==dialog.CancelButton && dialog.CancelButton.DialogResult==System.Windows.Forms.DialogResult.Cancel,"safe memo deletion");
            using(var dialog=new ConfirmDialog("삭제","제목","설명","삭제",dark))
                Check(dialog.AcceptButton==dialog.CancelButton,"safe default");
            foreach(int stamps in new[]{0,1,2,3,24}) {
                using(var form=new AttendanceDialog(Enumerable.Repeat(date,stamps).ToArray(),dark,()=>{})) {
                    var list=form.Controls.OfType<System.Windows.Forms.ListBox>().Single();
                    Check(list.Items.Count==(stamps+1)/2 && list.Bottom<form.Height-60,"shift pairs and scrolling");
                }
            }
        }
        Console.WriteLine("Dialog validation, safe defaults and attendance display passed.");
    }
    static void ButtonChecks()
    {
        foreach(int i in new[]{3,4,5,6,7,8,9}) {
            foreach(int width in new[]{298,322,370,610}) {
                var l=new CardLayout(i,new Size(width,274),i==9);
                Check(Math.Abs(l.Title*l.Scale-18)<.01f && Math.Abs(l.Body*l.Scale-15)<.01f,"consistent text sizes");
            }
        }
        var small=new CardLayout(9,new Size(322,238),true);
        var big=new CardLayout(9,new Size(322,502),true);
        Check(QuickCopy.Capacity(big)>QuickCopy.Capacity(small),"more rows in taller copy lists");
        foreach(var size in new[]{CardLayout.Minimum(8),new Size(336,502),new Size(394,190)}) {
            var map=new WidgetButtons();
            var note=new Sticky(null);
            var l=new CardLayout(8,size);
            foreach(var action in new[]{Sticky.HeaderAction.Add,Sticky.HeaderAction.Delete,Sticky.HeaderAction.Menu,Sticky.HeaderAction.Bold}) {
                var pt=new Point((int)(Sticky.HeaderX(l.W,action)*l.Scale),(int)(29*l.Scale));
                map.Move(pt);
                using(var bmp=Cards.Render(8,DateTime.UtcNow,DateTime.Today,size,false,false,null,null,null,null,null,note,true,null,map)) {
                    Check(map.Hint!=null && Sticky.HeaderAt(l,pt)==action,"scaled memo hints");
                    if(action==Sticky.HeaderAction.Delete) Check(map.Hint=="메모 삭제","deletion hint");
                    Check(!map.Move(pt) && map.Move(null),"repaint only on hover changes");
                }
            }
        }
        Console.WriteLine("Text scaling, list capacity, hover hints and memo targets passed.");
    }
    static void QuickCopyChecks()
    {
        string file=Path.Combine(Path.GetTempPath(),"Daldal-copy-"+Guid.NewGuid().ToString("N")+".dat");
        try {
            var book=new QuickCopy(file);
            var layout=new CardLayout(9,new Size(264,238),true);
            Check(!book.Error && book.Count==0 && !File.Exists(file),"no clipboard import");
            var code=new CopyEntry("실험 명령","  echo 한글\r\n\t두 번째 줄 🙂  \r\n");
            var old=new CopyEntry("임시","old");
            book.Write(null,code,layout);
            book.Write(null,old,layout);
            var link=new CopyEntry("프로젝트","https://example.invalid/project");
            book.Write(old,link,layout);
            book.Move(link,code);
            Check(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains(link.Text),"protected at rest");
            book=new QuickCopy(file);
            Check(book.Count==2 && book[0].Name==link.Name && book[1].Text==code.Text,"order and multiline round trip");
            string sent=null;
            book.Copy(book[1],text=>sent=text);
            Check(sent==code.Text && book.Copied==book[1],"exact clipboard payload");
            book.Remove(book[0],layout);
            Check(new QuickCopy(file).Count==1 && book.Copied==null,"remove and clear confirmation");
            for(int i=0;i<9;i++) book.Write(null,new CopyEntry("문구 "+i,"value "+i),layout);
            foreach(var size in new[]{CardLayout.Minimum(9),new Size(264,238),new Size(490,490)}) {
                var l=new CardLayout(9,size,true);
                book.Scroll(-book.Count,l);
                int n=QuickCopy.Capacity(l);
                Check(QuickCopy.AddHit(new Point((int)l.W-35,30),l) && book.Hit(new Point(25,37),l)==null,"add and header zones");
                for(int i=0;i<book.Count;i++) {
                    if(i>=n) book.Scroll(1,l);
                    var p=new Point(65,(int)(50+(i-book.Offset+.5f)*book.Row(l)));
                    Check(book.Hit(p,l)==book[i],"all copy rows reachable");
                }
                using(var image=Cards.Render(9,DateTime.UtcNow,DateTime.Today,size,true,false,null,null,null,null,null,null,true,book))
                    Check(image.Size==size,"render quick copy");
            }
            File.WriteAllText(file,"unreadable");
            book=new QuickCopy(file);
            bool failed=false;
            try { book.Write(null,code,layout); } catch(IOException) { failed=true; }
            Check(book.Error && failed && book.Count==0 && File.ReadAllText(file)=="unreadable","protect original on decryption error");
            Console.WriteLine("Quick copy: encryption, exact text, edit, reorder, removal, scrolling and recovery passed.");
        } finally {
            File.Delete(file);
            File.Delete(file+".tmp");
        }
    }
    static void AttendanceChecks()
    {
        string file=Path.Combine(Path.GetTempPath(),"Daldal-work-"+Guid.NewGuid().ToString("N")+".csv");
        try {
            var layout=new CardLayout(5,new Size(394,190));
            var log=new Attendance(file);
            var start=new DateTime(2026,12,12,22,30,15);
            var end=start.AddHours(4).AddMinutes(45);
            Check(!log.Record(false,start) && !File.Exists(file),"checkout without arrival");
            log.Click(new Point(99,93),layout,start);
            Check(log.Count==0,"no recording outside button");
            log.Click(new Point(100,150),layout,start);
            Check(log.Working && log.Start==start && !log.Record(true,start),"duplicate arrival");
            var size=new Size(370,190);
            var utc=start.AddHours(-9);
            using(var first=Cards.Render(5,utc,start,size,false,false,null,null,log))
            using(var later=Cards.Render(5,utc.AddHours(1),start,size,false,false,null,null,log)) {
                for(int y=0;y<size.Height;y++)
                    for(int x=0;x<size.Width;x++)
                        Check(first.GetPixel(x,y)==later.GetPixel(x,y),"only the clock-in stamp should show until clock-out");
            }
            log=new Attendance(file);
            Check(log.Working && log.Visible(end) && log.Start==start,"restart and midnight");
            log.Click(new Point(280,150),layout,end);
            log=new Attendance(file);
            Check(log.Count==2 && !log.Working && log.Last==end && !log.Record(false,end),"departure and restart");
            Check(File.ReadAllLines(file)[1]=="2026-12-12 22:30:15,2026-12-13 03:15:15,04:45:00","timestamp precision");
            Check(!log.Visible(end.AddDays(1)),"next day blank");
            Check(log.Record(true,end.AddHours(6)) && log.Count==3,"additional session");
            log.Undo(); log.Undo();
            log=new Attendance(file);
            Check(log.Count==1 && log.Working && log.Last==start,"undo and restore");
            bool failed=false;
            try {log.Record(false,start.AddMinutes(-1));} catch(InvalidDataException) {failed=true;}
            Check(failed && log.Count==1,"clock moving backward");
            log.Undo();
            Check(new Attendance(file).Count==0,"undo first entry");
            foreach(var dim in new[]{new Size(264,166),new Size(250,166),CardLayout.Minimum(5),new Size(322,214)}) {
                var small=new CardLayout(5,dim);
                var top=Attendance.Button(small,true);
                var bottom=Attendance.Button(small,false);
                Check(small.CompactAttendance && top.Left==bottom.Left && top.Top>48 && top.Bottom<bottom.Top &&
                    bottom.Bottom<small.H && top.Right<small.W,"compact attendance stacked buttons");
                Func<RectangleF,Point> center=r=>small.Local(new Point((int)((r.X+r.Width/2)*small.Scale),(int)((r.Y+r.Height/2)*small.Scale)));
                log.Click(new Point(50,75),small,start);
                Check(log.Count==0,"stamp only from button");
                log.Click(center(top),small,start);
                Check(log.Count==1 && log.Working && log.Last==start,"top row clocks in");
                using(var bmp=Cards.Render(5,end.AddHours(-9),end,dim,true,false,null,null,log))
                    Check(bmp.Size==dim,"compact overnight stamp");
                log.Click(center(bottom),small,end);
                Check(log.Count==2 && !log.Working && log.Last==end,"bottom row clocks out");
                log.Undo(); log.Undo();
            }
            Check(!layout.CompactAttendance && Attendance.Button(layout,true).Top==Attendance.Button(layout,false).Top,"wide attendance stays horizontal");
            File.WriteAllText(file,"broken");
            Check(new Attendance(file).Error!=null && File.ReadAllText(file)=="broken","protect damaged logs");
        } finally {
            foreach(string suffix in new[]{"",".tmp",".bak"}) if(File.Exists(file+suffix)) File.Delete(file+suffix);
        }
        Console.WriteLine("Attendance click, overnight, restart, duplicate, undo, CSV and recovery checks passed.");
    }
    static void EarlyArrivalChecks()
    {
        string prefix=Path.Combine(Path.GetTempPath(),"Daldal-early-"+Guid.NewGuid().ToString("N"));
        try {
            var book=new HabitBook(prefix+".tsv");
            book.Change(null,"출근",false);
            var log=new Attendance(prefix+".csv");
            log.EarlyArrivalChanged+=book.EarlyArrival;
            var layout=new CardLayout(5,new Size(394,190));
            DateTime at=CalendarData.Seoul(new DateTime(2026,12,12,22,59,59,DateTimeKind.Utc));
            DateTime day=at.Date;
            Check(at.Hour==7 && day.Day==13,"Korea date rollover");
            log.Click(new Point(100,150),layout,at);
            var h=book.Active.Last();
            Check(h.Dates.Contains(day) && h.Automatic.Contains(day),"07:59:59 marks arrival");
            log.Click(new Point(100,150),layout,at);
            Check(log.Count==1 && h.Dates.Count==1,"repeat click idempotent");
            log.Record(false,at.AddHours(10));
            log.Undo();
            Check(h.Dates.Contains(day),"undo departure retains habit");
            book=new HabitBook(prefix+".tsv");
            log=new Attendance(prefix+".csv");
            log.EarlyArrivalChanged+=book.EarlyArrival;
            h=book.Active.Last();
            log.Undo();
            Check(!h.Dates.Contains(day),"undo automatic after restart");
            log.Record(true,at.AddSeconds(1));
            Check(!h.Dates.Contains(day),"08:00:00 excluded");
            log.Undo();
            log.Record(true,at.AddHours(2));
            Check(!h.Dates.Contains(day),"late arrival excluded");
            log.Undo();
            book.Toggle(h,day,day);
            log.Record(true,at);
            log.Undo();
            Check(h.Dates.Contains(day) && h.Automatic.Count==0,"manual completion preserved");
            book.Toggle(h,day,day);
            log.Record(true,at.AddMinutes(-40));
            log.Record(false,at.AddMinutes(-20));
            log.Record(true,at);
            log.Undo();
            Check(h.Dates.Contains(day),"earlier arrival still valid");
            book.Toggle(h,day,day);book.Toggle(h,day,day);
            log.Undo();log.Undo();
            Check(h.Dates.Contains(day) && h.Automatic.Count==0,"manual recheck overrides automation");
            book.Change(h,"출근",true);
            log.Record(true,at.AddDays(1));
            Check(!h.Dates.Contains(day.AddDays(1)) && book.Active.All(x=>x.Dates.Count==0),"archive and unrelated habits untouched");
            book.Change(h,"출근",false);
            Check(new HabitBook(prefix+".tsv").Active.Last().Dates.Contains(day),"restore preserved history");
        } finally {
            foreach(string ext in new[]{".csv",".tsv"})
                foreach(string suffix in new[]{"",".tmp",".bak"}) if(File.Exists(prefix+ext+suffix)) File.Delete(prefix+ext+suffix);
        }
        Console.WriteLine("Korea 08:00 cutoff, repeat shifts, persistence, undo, manual overrides and archive checks passed.");
    }
    static void HabitDeletionChecks()
    {
        string file=Path.Combine(Path.GetTempPath(),"Daldal-delete-"+Guid.NewGuid().ToString("N")+".tsv");
        DateTime today=new DateTime(2026,12,12);
        try {
            var book=new HabitBook(file);
            var first=book.Active[0];
            book.Change(first,"보관 테스트",true);
            book.Change(null,"출근",false);
            book.EarlyArrival(today,true);
            var arrival=book.Active.Last();
            book.Filter=arrival;
            book.SetMode(1);
            book.Delete(arrival);
            book.EarlyArrival(today,false);
            Check(book.Filter==null && book.All.Count==3 && !File.ReadAllText(file+".bak").Contains("출근"),"remove filtered item and automatic marks");
            book.Delete(first);
            book=new HabitBook(file);
            Check(book.All.Count==2 && book.Active.Length==2 && book.All.All(x=>x.Dates.Count==0),"remove archived habit");
            var keep=book.Active.Last();
            book.Change(keep,book.Active[0].Name,false);
            book.Toggle(keep,today,today);
            book.Delete(book.Active[0]);
            Check(book.All.Single()==keep && new HabitBook(file).All.Single().Dates.Contains(today),"delete by identity, preserve duplicate name");
            using(File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                bool failed=false;
                try { book.Delete(keep); } catch(IOException) { failed=true; }
                Check(failed && book.All.Single()==keep,"restore on failed save");
            }
            book.Delete(keep);
            Check(book.Mode==0 && new HabitBook(file).All.Count==0,"no sample habits on restart after deleting last");
        } finally {
            foreach(string suffix in new[]{"",".tmp",".bak"}) if(File.Exists(file+suffix)) File.Delete(file+suffix);
        }
        Console.WriteLine("Habit deletion, archive, duplicate names, rollback and empty-list checks passed.");
    }
    static void HabitChecks()
    {
        string file=Path.Combine(Path.GetTempPath(),"Daldal-test-"+Guid.NewGuid().ToString("N")+".tsv");
        try {
            DateTime today=new DateTime(2026,12,12);
            var book=new HabitBook(file);
            var shape=new CardLayout(4,new Size(394,190));
            var h=book.Active[0];
            Check(book.Monday(today)==new DateTime(2026,12,7) && book.Monday(today.AddDays(2))==today.AddDays(2),"week rollover");
            book.Click(new Point(320,87),shape,today);
            Check(h.Dates.Contains(today),"habit hit test");
            book.Click(new Point(355,87),shape,today);
            Check(h.Dates.Count==1,"future date");
            book.Toggle(h,today.AddDays(-1),today);
            Check(h.Streak(today)==2,"streak");
            book.Change(h,"읽기와 정리",false);
            book.Change(null,"걷기",false);
            Check(new HabitView(book,shape).Pages==2,"habit paging");
            Check(new HabitView(book,new CardLayout(4,new Size(610,300))).Items.Length==4,"more rows");
            book.Change(h,h.Name,true);
            var again=new HabitBook(file);
            Check(again.Active.Length==3 && again.All[0].Archived,"archive and reload");
            again.Change(again.All[0],again.All[0].Name,false);
            Check(again.Active[0].Name=="읽기와 정리" && again.Active[0].Streak(today)==2,"restore history");
            again.Click(new Point(320,87),shape,today);
            Check(!again.Active[0].Dates.Contains(today),"toggle off");
            again.Click(new Point(227,30),shape,today);
            Check(again.WeeksBack==1 && again.Monday(today)==new DateTime(2026,11,30),"previous week");
        } finally {
            foreach(string suffix in new[]{"",".tmp",".bak"}) if(File.Exists(file+suffix)) File.Delete(file+suffix);
        }
        Console.WriteLine("Habit history, checkboxes, weekly rollover, editing, storage and recovery passed.");
    }
    static void PowerChecks()
    {
        Check(DevicePower.Percent(3,new byte[]{0},1)==0 && DevicePower.Percent(3,new byte[]{100},1)==100,"battery limits");
        Check(DevicePower.Percent(7,BitConverter.GetBytes(75),4)==75,"DWORD level");
        Check(DevicePower.Percent(3,new byte[]{255},1)==-1 && DevicePower.Percent(7,BitConverter.GetBytes(101),4)==-1,"unknown battery");
        var peer=new Peer{Name="Sample",Container=Guid.NewGuid()};
        string old=peer.Key;
        peer.Battery=82;
        Check(old!=peer.Key,"level change triggers repaint");
        Console.WriteLine("Battery data type, unknown value and refresh checks passed.");
    }
    static void HabitMapChecks()
    {
        var book=new HabitBook(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".tsv"));
        var day=new DateTime(2024,3,1);
        var leap=day.AddDays(-1);
        book.All[0].Dates.Add(day);book.All[0].Dates.Add(leap);
        book.All[1].Dates.Add(leap);
        var shape=new CardLayout(4,new Size(394,394));
        var weekly=new HabitView(book,shape);
        Check(weekly.SummaryTop>0,"annual preview on tall card");
        book.Click(new Point(150,28),shape,day);
        book.ChangePeriod(1);
        var month=new HabitMap(book,shape,day);
        Check(book.Mode==1 && month.Counts.Length==29 && month.Counts[28]==2 && month.Days==1,"leap month");
        book.Click(new Point(33,58),shape,day);
        Check(new HabitMap(book,shape,day).Checks==1,"filter one habit");
        book.Filter=null;
        book.Click(new Point(178,28),shape,day);
        var annual=new HabitMap(book,shape,day);
        Check(book.Mode==2 && annual.Checks==3 && annual.Days==2 && annual.Counts.Length==366,"year summary");
        var hit=annual.Cell(0);
        book.Click(new Point((int)(hit.X+hit.Width/2),(int)(hit.Y+hit.Height/2)),shape,day);
        Check(book.Mode==0 && book.Monday(day)==new DateTime(2024,1,1),"date jump");
        foreach(Size size in new[]{new Size(236,100),new Size(394,190),new Size(394,394),new Size(802,190)}) {
            var layout=new CardLayout(4,size);
            foreach(int mode in new[]{1,2}) {
                book.SetMode(mode);
                for(int year=2000;year<2029;year++) {
                    var m=new HabitMap(book,layout,new DateTime(year,12,31));
                    for(int k=0;k<m.Counts.Length;k++) {
                        var r=m.Cell(k);
                        Check(r.X>=0 && r.Y>=70 && r.Right<=layout.W && r.Bottom<=layout.H && r.Height>0,"heatmap cell bounds");
                    }
                }
            }
        }
        Console.WriteLine("Monthly and yearly heatmaps, filters, date navigation and 29 years of grid checks passed.");
    }
    static void StickyConfirmChecks()
    {
        var size=new Size(400,242);
        foreach(var work in new[]{new Rectangle(-1080,0,1080,1872),new Rectangle(0,0,2560,1392),
            new Rectangle(2560,-300,2560,1392),new Rectangle(0,-1080,1920,1040)}) {
            foreach(int x in new[]{work.Left,work.Left+490,work.Right-180})
                foreach(int y in new[]{work.Top,work.Top+480,work.Bottom-132}) {
                    var note=new Rectangle(x,y,180,132);
                    var dialog=new Rectangle(StickyConfirm.CenterOnNote(note,size,work),size);
                    Check(work.Contains(dialog) && note.IntersectsWith(dialog),"confirmation should stay on note display");
                }
        }
        var actual=new Rectangle(-730,408,356,502);
        Check(StickyConfirm.CenterOnNote(actual,size,new Rectangle(-1080,0,1080,1872))==new Point(-752,538),"center dialog over note");
        Console.WriteLine("Memo confirmation placement and monitor edges passed.");
    }
    static void StickyDeleteChecks()
    {
        foreach(var size in new[]{CardLayout.Minimum(8),new Size(264,238),new Size(356,502)}) {
            var l=new CardLayout(8,size);
            foreach(Sticky.HeaderAction action in Enum.GetValues(typeof(Sticky.HeaderAction))) {
                if(action==Sticky.HeaderAction.None) continue;
                var pt=new Point((int)(Sticky.HeaderX(l.W,action)*l.Scale),(int)(29*l.Scale));
                Check(Sticky.HeaderAt(l,pt)==action && CardLayout.Hit(size,pt)==Border.None,"distinct memo controls");
            }
            Check(Sticky.HeaderAt(l,new Point(size.Width-2,3))==Sticky.HeaderAction.None,"corner is not delete");
        }
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt");
        try {
            var note=new Sticky(path,3){Tint=2};
            note.Write("old"); note.Write("test","0,2");
            Check(Sticky.NumberFrom(note.LayoutTag(2),2)==3 && Sticky.TintFrom(note.LayoutTag(2))==2,"nonsequential note id");
            Check(Sticky.NumberFrom(3,2)==2 && Sticky.TintFrom(3)==3,"legacy layout tag");
            bool failed=false;
            try { note.Delete(()=>{throw new IOException("test layout failure");}); }
            catch(IOException) { failed=true; }
            var restored=new Sticky(path,3);
            Check(failed && restored.Text=="test" && restored.Bold=="0,2" && File.ReadAllText(path+".bak")=="old","undo failed delete");
            bool committed=false;
            Check(restored.Delete(()=>committed=true) && committed && !Sticky.Files(path).Any(File.Exists),"remove note and sidecars");
            Check(new Sticky(path,3).Delete(()=>{}),"delete empty memo");
        } finally {
            foreach(var f in Sticky.Files(path)) File.Delete(f);
        }
        Console.WriteLine("Sticky delete, layout identity, cleanup and rollback passed.");
    }
    static void StickyBoldChecks()
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt");
        const string sample="ㅇㅇㅇ\r\n메모 글자 위치와 줄바꿈을 비교합니다.\r\n둘째 줄";
        try {
            foreach(var size in new[]{new Size(356,502),new Size(264,238),new Size(226,166)}) {
                var l=new CardLayout(8,size);
                var n=new Sticky(path);
                n.Tint=3;
                n.Write(sample);
                using(var input=new MemoBox(n,l,false)) {
                    input.CreateControl();
                    input.Fill(n);
                    input.Select(4,2);
                    Check(input.SelectedText=="메모","Korean selection after newline");
                    input.ToggleBold();
                    Check(input.Weight==1,"bold on");
                    input.ToggleBold();
                    Check(input.Weight==0,"bold off");
                    input.ToggleBold();
                    input.Select(0,0);
                    input.ScrollY=0;
                    using(var pixels=MemoSurface.Pixels(input)) {
                        n.Write(sample,input.Ranges());
                        n=new Sticky(path){Tint=3};
                        Check(n.Text==sample && n.Bold=="4,2","restore bold range without changing text");
                        using(var full=Cards.Render(8,DateTime.UtcNow,DateTime.Today,size,false,false,null,null,null,null,null,n)) {
                            var field=Sticky.Field(l);
                            int ink=0;
                            for(int y=0;y<pixels.Height;y++)
                                for(int x=0;x<pixels.Width;x++) {
                                    int a=pixels.GetPixel(x,y).ToArgb();
                                    if(a!=n.Paper(false).ToArgb()) ink++;
                                    Check(a==full.GetPixel(x+field.X,y+field.Y).ToArgb(),"matching memo text pixels");
                                }
                            Check(ink>100,"text is visible");
                        }
                    }
                }
                File.WriteAllText(path,"different");
                Check(new Sticky(path).Bold=="","ignore stale formatting");
            }
        } finally {
            foreach(string suffix in new[]{"",".bak",".tmp",".bold",".bold.tmp"}) File.Delete(path+suffix);
        }
        Console.WriteLine("Sticky formatting, Korean ranges and edit/preview pixel checks passed.");
    }
    static void StickyChecks()
    {
        var file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt");
        try {
            var n=new Sticky(file);
            Check(n.Text=="" && !n.Error,"empty note");
            string text=string.Join("\r\n",Enumerable.Range(1,60).Select(i=>"메모 "+i+" · test"));
            n.Write("하나");
            n.Write(text);
            n=new Sticky(file);
            Check(n.Text==text && File.ReadAllText(file+".bak")=="하나","sticky UTF8 storage");
            foreach(var size in new[]{new Size(264,238),CardLayout.Minimum(8),new Size(394,394)}) {
                var l=new CardLayout(8,size);
                Check(new Rectangle(Point.Empty,size).Contains(Sticky.Field(l)),"input inside memo");
                foreach(bool dark in new[]{false,true}) {
                    for(int k=0;k<Sticky.Colors.Length;k++){
                        n.Tint=k;
                        using(var bmp=Cards.Render(8,DateTime.UtcNow,DateTime.Today,size,dark,false,null,null,null,null,null,n,true))
                            Check(n.Limit>0 && bmp.Size==size,"scrollable note");
                        n.Scroll(1);
                        Check(n.Offset==44,"memo wheel");
                        n.Scroll(500);
                        Check(n.Offset==n.Limit,"memo bottom");
                        n.Scroll(-500);
                        Check(n.Offset==0,"memo top");
                    }
                }
            }
            n.Write("");
            Check(new Sticky(file).Text=="","clear note");
        } finally {
            File.Delete(file);File.Delete(file+".tmp");File.Delete(file+".bak");
        }
        Console.WriteLine("Memo storage, colors, resize and scroll limits passed.");
    }
    static void CaptureChecks()
    {
        var folder=Path.Combine(Path.GetTempPath(),"Daldal-snips-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var first=Path.Combine(folder,"스크린샷 2026-12-12 131500.png");
        var last=Path.Combine(folder,"Screenshot 2026-12-12 131505.png");
        var extra=Path.Combine(folder,"other.png");
        try {
            var time=new DateTime(2026,12,12,4,15,0,DateTimeKind.Utc);
            var a=new Notice{Id=11,AppId=NoticeActivation.SnippingTool,Utc=time,Title="스크린샷",Body=""};
            var b=new Notice{Id=12,AppId=a.AppId,Utc=time.AddSeconds(5),Title=a.Title,Body=""};
            var list=new[]{a,b};
            foreach(string file in new[]{first,last,extra}) {
                File.WriteAllText(file,"test");
                File.SetCreationTimeUtc(file,(file==last?b:a).Utc.AddMilliseconds(-89));
            }
            Check(NoticeActivation.FindCapture(a,list,folder)==first,"older notification selects older capture");
            Check(NoticeActivation.FindCapture(b,list,folder)==last,"newer notification selects newer capture");
            var card=new NotificationCard();
            var l=new CardLayout(7,Cards.Dimensions(7,100));
            string selected=null;
            card.Launch=id=>{throw new Exception("must never launch sender for snips");};
            card.ViewCapture=(n,visible)=>{selected=NoticeActivation.FindCapture(n,visible,folder);return selected!=null;};
            card.Apply(new NoticeFeed(FeedStatus.Ready,a,b));
            card.Click(new Point(95,166),l);
            Check(selected==first && !card.LaunchFailed,"capture click routes to original photo");
            card.Click(new Point(355,80),l);
            card.Click(new Point(330,34),l);
            Check(selected==last,"preview button routes to photo");
            b.Title="화면 녹화";
            Check(NoticeActivation.FindCapture(b,list,folder)==null,"ignore video notifications");
            b.Title=a.Title;
            b.Utc=time.AddMilliseconds(300);
            Check(NoticeActivation.FindCapture(a,list,folder)==null,"ambiguous notifications");
            b.Utc=time.AddSeconds(5);
            File.SetCreationTimeUtc(last,time);
            Check(NoticeActivation.FindCapture(a,list,folder)==null,"ambiguous photos");
            File.Delete(first);
            File.Delete(last);
            Check(NoticeActivation.FindCapture(a,list,folder)==null,"no unrelated file fallback");
            Console.WriteLine("Screenshot matching, preview, duplicates, missing and unrelated files passed.");
        } finally {
            File.Delete(first);
            File.Delete(last);
            File.Delete(extra);
            Directory.Delete(folder);
        }
    }
    static void NotificationChecks()
    {
        var now=new DateTime(2026,12,12,2,0,0,DateTimeKind.Utc);
        var a=new Notice{Id=1,App="예시",Title="처음",Body="첫째",Utc=now.AddDays(-1)};
        var b=new Notice{Id=2,App="앱",Title="제목",Body="둘째",Utc=now};
        var c=new Notice{Id=3,App="달력",Title="일정",Body="",Utc=now.AddHours(-1)};
        var d=new Notice{Id=4,App="예시",Title="어제",Body="내용",Utc=now.AddHours(-5)};
        c.AppId="test.package!calendar";
        string activated=null;
        var card=new NotificationCard{Launch=id=>{ activated=id; return !string.IsNullOrEmpty(id); }};
        var size=Cards.Dimensions(7,100);
        var l=new CardLayout(7,size);
        Check(Notice.Clean("  알림\n본문\t ")=="알림 본문","single-line toast");
        Check(card.Apply(new NoticeFeed(FeedStatus.Ready,a,b,c,d)) &&
            card.Feed.Items.SequenceEqual(new[]{b,c,d,a}),"latest first");
        Check(!card.Apply(new NoticeFeed(FeedStatus.Ready,d,a,b,c)),"stable feed");
        Check(NotificationCard.Capacity(l)==3 && card.Pages(l)==2,"three rows and page count");
        card.Click(new Point(230,33),l);
        Check(card.Page==1 && card.First==1,"last viewport");
        card.Scroll(-1,l);
        Check(card.First==0,"wheel to newest");
        card.Scroll(1,l);
        Check(card.First==1,"wheel down one");
        card.Click(new Point(65,83),l);
        Check(activated==c.AppId && card.Detail==null && !card.LaunchFailed,"launch only the registered sender");
        Check(!NoticeActivation.WithRegisteredApp(null,item=>{throw new Exception();}),"no sender fallback");
        Check(!c.Matches(new Notice{Id=c.Id,App=c.App,AppId="other",Utc=c.Utc}),"distinguish sender identity");
        card.Click(new Point(355,92),l);
        Check(card.Detail==c,"preview using more button");
        activated=null;
        card.Click(new Point(65,83),l);
        Check(activated==c.AppId && card.Detail==c,"activate from detail");
        activated=null;
        card.Click(new Point(330,33),l);
        Check(activated==c.AppId,"open sender from preview header");
        card.Click(new Point(65,32),l);
        Check(card.Detail==null,"explicit back");
        card.Click(new Point(65,260),l);
        Check(card.LaunchFailed && card.Detail==null,"unavailable app stays in widget");
        card.Click(new Point(65,83),l);
        Check(!card.LaunchFailed && activated==null,"dismiss feedback without launching a hidden row");
        a.Body=new string('가',600);
        card.Click(new Point(355,260),l);
        Check(card.Detail==a,"open older preview");
        using(var bmp=Cards.Render(7,now,now,size,false,false,null,null,null,null,card,null,true))
            Check(card.DetailLimit>0,"detail can scroll");
        card.Scroll(1,l);
        Check(card.DetailOffset==46,"long notification body");
        a.Body="첫째";
        card.Apply(new NoticeFeed(FeedStatus.Ready,b,c,d));
        Check(card.Detail==null,"removed notification clears detail");
        foreach(var dim in new[]{size,CardLayout.Minimum(7),new Size(586,514)}) {
            l=new CardLayout(7,dim);
            Check(NotificationCard.Row(l)*NotificationCard.Capacity(l)<=l.H-63,"notification rows fit");
            foreach(bool night in new[]{true,false}) {
                foreach(var detail in new Notice[]{null,c,b}) {
                    card.Detail=detail;
                    using(var bmp=Cards.Render(7,now,now,dim,night,false,null,null,null,null,card))
                        Check(bmp.Size==dim && card.Page==0,"render and clamp page");
                }
            }
        }
        l=new CardLayout(7,size);
        card.Click(new Point(271,32),l);
        Check(card.Mask && card.Detail==null && card.Feed.Items.Length==0,"mask purges content");
        card.Apply(new NoticeFeed(FeedStatus.Ready,new Notice{Id=1,App="앱",Title="",Body="",Utc=now}));
        activated=null;
        card.Click(new Point(60,70),l);
        Check(card.Detail==null && activated==null,"masked entry cannot reveal content");
        card.ToggleMask();
        card.Apply(new NoticeFeed(FeedStatus.Ready,b));
        card.Click(new Point(355,75),l);
        card.Apply(new NoticeFeed(FeedStatus.Denied));
        Check(!card.Mask && card.Detail==null && card.Feed.Items.Length==0,"revoked access clears preview");
        foreach(FeedStatus state in Enum.GetValues(typeof(FeedStatus))) {
            card.Apply(new NoticeFeed(state));
            using(var bmp=Cards.Render(7,now,now,size,false,false,null,null,null,null,card))
                Check(bmp.Size==size,"notification empty states");
        }
        Console.WriteLine("Notification sorting, paging, removal, masking, access and rendering checks passed.");
    }
    static void TodoInputChecks()
    {
        var file=Path.Combine(Path.GetTempPath(),"Daldal-"+Guid.NewGuid()+".tsv");
        try {
            var b=new TodoBook(file);
            var date=new DateTime(2026,12,12);
            b.StartDay(date);
            bool requested=false;
            TodoItem edit=null;
            b.EditRequested+=item=>{requested=true;edit=item;};
            foreach(var size in new[]{new Size(394,190),new Size(394,322),CardLayout.Minimum(6),new Size(610,490)}) {
                var l=new CardLayout(6,size);
                var origin=new Point(-648,636);
                var bounds=new Rectangle(origin,size);
                var field=TodoInput.Field(origin,l,null,false);
                var click=l.Local(new Point(field.X-origin.X+5,field.Y-origin.Y+field.Height/2));
                requested=false;
                b.Click(click,l);
                Check(requested && edit==null && bounds.Contains(field) && field.Height>=20,"inline input inside footer");
                b.Submit(null,"  ",l,date);
                int count=b.Current.Length;
                b.Submit(null,"한글 입력",l,date);
                b.Submit(null,"두 번째",l,date);
                var row=new TodoView(b,l).Rows.Last();
                Check(b.Current.Length==count+2 && row.Item.Text=="두 번째","repeated input and new page");
                var text=new Point(90,(int)row.Center);
                b.Click(text,l);
                b.Click(text,l);
                Check(edit==row.Item && bounds.Contains(TodoInput.Field(origin,l,row,false)),"edit in place");
                b.Submit(edit,"수정한 내용",l,date);
                Check(b.Current.Length==count+2 && b.Current.Last().Text=="수정한 내용","edit without duplicate");
            }
            var restored=new TodoBook(file);
            restored.StartDay(date);
            Check(restored.Current.Length==8 && restored.Current.Last().Text=="수정한 내용","saved inline tasks");
            Console.WriteLine("Inline add and edit, sizing, paging and persistence checks passed.");
        } finally {
            File.Delete(file);
            File.Delete(file+".bak");
            File.Delete(file+".tmp");
        }
    }
    static void TodoChecks()
    {
        var file=Path.Combine(Path.GetTempPath(),"Daldal-"+Guid.NewGuid()+".tsv");
        try {
            DateTime day=new DateTime(2026,12,31);
            var b=new TodoBook(file);
            b.StartDay(day.AddDays(-2));
            Check(!b.Past && b.Write(null,"  ")==null && !File.Exists(file),"empty list");
            b.Write(null,"earlier");
            b.StartDay(day);
            Check(b.Past,"overnight reminder");
            b.Show(false);
            var a=b.Write(null,"하나");
            var c=b.Write(null,"둘");
            var d=b.Write(null,"셋");
            b.Move(d,a);
            b.Toggle(a);
            b.Write(c," 둘 수정 ");
            Check(b.Current.SequenceEqual(new[]{d,c,a}) && a.Done,"completed last");
            b.Toggle(a);
            Check(b.Current.SequenceEqual(new[]{d,a,c}),"restore order");
            b.Toggle(a);
            day=day.AddDays(1);
            b=new TodoBook(file);
            b.StartDay(day);
            Check(b.Past && b.Current.Length==0 && b.Previous.Select(t=>t.Text).SequenceEqual(
                new[]{"셋","둘 수정","earlier"}),"new year daily review");
            b=new TodoBook(file);
            b.StartDay(day);
            Check(!b.Past,"same-day restart");
            var l=new CardLayout(6,Cards.Dimensions(6,100));
            b.Click(new Point(300,32),l);
            var v=new TodoView(b,l);
            Check(b.Past && v.Rows.Count==3 && v.Rows[0].Heading && !v.Rows[1].Heading && v.Rows[2].Heading,"group by day");
            var prior=b.Previous[0];
            b.Click(new Point(350,(int)v.Rows[0].Center),l);
            b.Bring(prior);
            Check(b.Past && b.Current.Length==1 && b.Previous.Length==2 && prior.Days.Count==2,"bring once");
            b.Remove(b.Previous[1],true);
            b.Bring(b.Previous[0]);
            Check(!b.Past && b.Current.Length==2,"close empty review");
            b=new TodoBook(file);
            b.StartDay(day);
            Check(!b.Past && b.Previous.Length==0 && b.Current[0].Days.SequenceEqual(new[]{day.AddDays(-1),day}),"stored days");
            b.Click(new Point(35,90),l);
            Check(b.Current.Last().Done,"check from card");
            b.StartDay(day.AddDays(1));
            Check(b.Past && b.Previous.Length==1,"open overnight");
            b.Click(new Point(313,31),l);
            b=new TodoBook(file);
            b.StartDay(day.AddDays(1));
            Check(!b.Past && b.Previous.Length==1,"explicit return persists");
            b.Remove(b.Previous[0],false);
            b=new TodoBook(file);
            b.StartDay(day.AddDays(2));
            Check(!b.Past && b.Previous.Length==0,"deleted, dismissed and completed stay out");
            for(int i=0;i<16;i++) b.Write(null,"작업 "+i);
            foreach(var size in new[]{CardLayout.Minimum(6),new Size(394,322),new Size(610,514)}) {
                var layout=new CardLayout(6,size);
                for(int mode=0;mode<2;mode++) {
                    b.Show(mode==1);
                    var seen=new System.Collections.Generic.List<TodoItem>();
                    do {
                        var page=new TodoView(b,layout);
                        Check(page.Rows.Count>0,"no blank pages");
                        foreach(var row in page.Rows) {
                            Check(row.Top+row.Height<=layout.H-(b.Past?14:58),"row inside list");
                            Check(page.Hit(new Point(90,(int)row.Center))==row.Item,"hit target");
                            seen.Add(row.Item);
                        }
                        using(var img=Cards.Render(6,day,day,size,b.Past,false,null,null,null,b))
                            Check(img.Size==size,"todo bitmap");
                        if(page.Page+1==page.Pages) break;
                        b.Click(new Point((int)layout.W-30,61),layout);
                        Check(b.Page==page.Page+1,"next page");
                    } while(true);
                    Check(seen.SequenceEqual(b.Past?b.Previous:b.Current),"all rows reachable");
                    if(mode==0) b.StartDay(b.Today.AddDays(1));
                    else foreach(var item in b.Previous) b.Bring(item);
                }
            }
            File.WriteAllText(file,"invalid");
            b=new TodoBook(file);
            b.StartDay(day);
            bool failed=false;
            try { b.Write(null,"new"); } catch(IOException) { failed=true; }
            Check(failed && File.ReadAllText(file)=="invalid" && b.Current.Length==0,"protect unreadable file");
            Console.WriteLine("Todo daily review, carry, editing, ordering, history and layout checks passed.");
        } finally {
            File.Delete(file);
            File.Delete(file+".tmp");
            File.Delete(file+".bak");
        }
    }
    static void ShapeChecks()
    {
        Rectangle area=new Rectangle(-1080,0,1080,1872),r=new Rectangle(-648,432,394,190);
        Size min=CardLayout.Minimum(4);
        Check(CardLayout.Hit(r.Size,new Point(384,178))==(Border.Right|Border.Bottom),"rounded corner");
        Check(CardLayout.Hit(r.Size,new Point(195,5))==Border.Top,"top border");
        Check(CardLayout.Hit(r.Size,new Point(230,50))==Border.None,"move area");
        var grid=new PlacementGrid(area,r.Size,new Rectangle[0]);
        Check(grid.Stretch(r,min,Border.Right|Border.Bottom,7,-5)==r,"sub-grid jitter");
        Check(grid.Stretch(r,min,Border.Left,-61,40)==new Rectangle(-720,432,466,190),"left anchor");
        Check(grid.Stretch(r,min,Border.Bottom,100,89).Size==new Size(394,274),"independent height");
        var tiny=grid.Stretch(r,min,Border.Top|Border.Left,500,300);
        Check(tiny.Width>=min.Width && tiny.Height>=min.Height && tiny.Right==r.Right && tiny.Bottom==r.Bottom,"minimum bounds");
        Check(grid.Stretch(r,min,Border.Right|Border.Bottom,122,75).Size==new Size(514,274),"corner grid");
        var near=new Rectangle(-1056,432,394,190);
        var occupied=new PlacementGrid(area,r.Size,new[]{near});
        Check(occupied.Stretch(r,min,Border.Left,-240,0)==r,"no neighbour overlap or jump");
        var smaller=new Rectangle(-648,432,322,190);
        var row=new PlacementGrid(area,smaller.Size,new[]{new Rectangle(-648,228,394,190)});
        Check(row.Stretch(smaller,min,Border.Right,70,0).Right==-254,"match same edge");
        Check(PlacementGrid.FitSize(new Size(479,128),CardLayout.Minimum(2))==new Size(490,130),"round saved sizes");
        Check(PlacementGrid.FitSize(r.Size,min)==r.Size,"preserve native half height");
        foreach(Border border in new[]{Border.Left,Border.Right,Border.Top,Border.Bottom,Border.Right|Border.Bottom,Border.Left|Border.Top}) {
            for(int d=-1000;d<2000;d+=7) {
                var box=occupied.Stretch(r,min,border,d,d);
                Check(area.Contains(box) && !Rectangle.Inflate(box,14,14).IntersectsWith(near) &&
                    box.Width>=min.Width && box.Height>=min.Height,"resize bounds and spacing");
            }
        }
        Check(new CardLayout(1,new Size(196,350)).Vertical,"clock stacking");
        Console.WriteLine("Grid resize, anchor and responsive layout checks passed.");
    }
    static void WaitForCard(BluetoothCard card)
    {
        var watch=System.Diagnostics.Stopwatch.StartNew();
        while(card.Busy && watch.ElapsedMilliseconds<5000) {
            card.Poll();
            System.Threading.Thread.Sleep(10);
        }
        Check(!card.Busy,"audio switch timed out");
    }
    static void BluetoothPinChecks()
    {
        string file=Path.Combine(Path.GetTempPath(),"Daldal-"+Guid.NewGuid()+".txt");
        var first=new Peer{Container=Guid.NewGuid(),Name="Galaxy Buds Pro (1234)",Audio=true};
        var second=new Peer{Container=Guid.NewGuid(),Name="테스트 Buds4 Pro",Audio=true,Battery=75};
        var mouse=new Peer{Container=Guid.NewGuid(),Name="Mouse"};
        Func<Peer[]> read=()=>new[]{first,mouse,second};
        try {
            var card=new BluetoothCard(read,id=>false,(id,key)=>false);
            for(int i=0;i<150 && card.All.Length==0;i++) { card.Poll(); System.Threading.Thread.Sleep(10); }
            Check(card.All.Length==3,"read all devices");
            card.Choose(file,mouse.Container);
            Check(card.Items.SequenceEqual(new[]{first,second}) && card.All.Length==3,"hide only mouse");
            Check(BluetoothCard.ShortName(first.Name)=="Buds Pro" && BluetoothCard.ShortName(second.Name)=="Buds4 Pro","compact names");
            var restored=new BluetoothCard(read,id=>false,(id,key)=>false);
            restored.LoadPins(file);
            for(int i=0;i<150 && restored.All.Length==0;i++) { restored.Poll(); System.Threading.Thread.Sleep(10); }
            Check(restored.Items.SequenceEqual(card.Items),"pinned device persistence");
            foreach(var size in new[]{new Size(250,166),new Size(264,190),new Size(226,166),new Size(394,190)}) {
                var l=new CardLayout(3,size);
                using(var bmp=Cards.Render(3,DateTime.UtcNow,DateTime.Today,size,false,false,restored,null))
                    Check(bmp.Size==size && restored.Rows==2 && restored.Pages==1,"only two visible rows");
                Check(l.CompactBluetooth==(size.Width<348),"responsive device label");
            }
            var small=new CardLayout(3,new Size(264,190));
            restored.Click(206,148,small);
            Check(restored.Pending==second.Container,"filtered second row targets right earbuds");
            WaitForCard(restored);
            restored.Choose(file,Guid.Empty);
            Check(restored.Items.Length==3 && !restored.Filtered,"restore all");
            Console.WriteLine("Bluetooth pinning, compact rows, persistence and click mapping passed.");
        } finally { File.Delete(file); }
    }
    static void PlaybackChecks()
    {
        Guid id=Guid.NewGuid(),other=Guid.NewGuid();
        int connections=0,changes=0;
        bool ready=false,selected=false;
        var model=new BluetoothCard(
            ()=>new[] {
                new Peer{Container=other,Audio=true,Connected=true,PlaybackId="other"},
                new Peer{Container=id,Audio=true,Connected=ready,PlaybackId=ready?"stereo":null,IsDefault=selected}
            },
            target=>{ connections++; return ready=target==id; },
            (target,endpoint)=>{ changes++; return selected=ready && target==id && endpoint=="stereo"; });
        model.Items=new[]{new Peer{Container=id,Audio=true}};
        model.Click(320,70);
        model.Click(320,70);
        WaitForCard(model);
        Check(connections==1 && changes==1 && model.Items[1].IsDefault,"click to connect and switch");
        selected=false;
        model.Click(320,112);
        WaitForCard(model);
        Check(connections==1 && changes==2 && model.Items[1].IsDefault,"already connected");
        model.Click(320,112);
        WaitForCard(model);
        Check(changes==2,"no redundant switch");
        var bad=new BluetoothCard(()=>new Peer[0],target=>false,(target,endpoint)=>{changes++;return true;});
        bad.Items=new[]{new Peer{Container=id,Audio=true}};
        bad.Click(320,70);
        WaitForCard(bad);
        Check(changes==2 && bad.Notice.Contains("실패"),"failed connection must not redirect output");
        var fail=new BluetoothCard(()=>model.Items.Select(p=>new Peer{
            Audio=true,Connected=true,Container=p.Container,PlaybackId=p.PlaybackId}).ToArray(),
            target=>false,(target,endpoint)=>false);
        fail.Items=model.Items;
        fail.Click(320,112);
        WaitForCard(fail);
        Check(fail.Notice=="출력 전환 실패" && !fail.Items[1].IsDefault,"failed switch");
        Console.WriteLine("Bluetooth connect, selection, default verification, retry and failure checks passed.");
    }
    static void DaylightChecks()
    {
        var winter=new DateTime(2026,12,12,6,30,0,DateTimeKind.Utc);
        var summer=winter.AddMonths(-6);
        Check(CalendarData.Daylight(winter,true) && !CalendarData.Daylight(winter,false),"winter London sunrise after 06:30");
        Check(CalendarData.Daylight(summer,true) && CalendarData.Daylight(summer,false),"summer simultaneous daylight");
        Check(!CalendarData.Daylight(winter.AddHours(3),true) && CalendarData.Daylight(winter.AddHours(3),false),"Seoul evening London morning");
        Check(!CalendarData.Daylight(winter.AddHours(11),true) && !CalendarData.Daylight(winter.AddHours(11),false),"winter simultaneous night");
        Check(CalendarData.Daylight(summer.AddHours(13),false) && !CalendarData.Daylight(winter.AddHours(13),false),"longer London summer evening");
        Check(CalendarData.Daylight(summer.AddHours(3),true),"Seoul after 18 in June");
        foreach(var size in new[]{new Size(370,166),new Size(196,350),CardLayout.Minimum(1),new Size(395,191)}) {
            var shape=new CardLayout(1,size);
            foreach(bool nightTheme in new[]{true,false})
            foreach(bool military in new[]{true,false}) {
                using(var image=Cards.Render(1,winter,winter,size,nightTheme,military,null,null)) {
                    var a=image.GetPixel(size.Width/5,size.Height/5);
                    var b=image.GetPixel(size.Width*4/5,size.Height*4/5);
                    Check(a.GetBrightness()>.65 && b.GetBrightness()<.5,"day/night contrast");
                    Check(image.GetPixel(size.Width/2,size.Height/2).A==255,"clock halves meet");
                    Check(image.GetPixel(0,0).A==0,"preserve rounded corners");
                    if(shape.Vertical) Check(image.GetPixel(size.Width*4/5,size.Height/5).GetBrightness()>.65,"top Seoul");
                    else Check(image.GetPixel(size.Width/5,size.Height*4/5).GetBrightness()>.65,"left Seoul");
                }
            }
        }
        Console.WriteLine("Seoul/London sun position, seasonal daylight and split clock checks passed.");
    }
    static void PlacementChecks()
    {
        var left=new Rectangle(-1080,0,1080,1872);
        var small=Cards.Dimensions(1,100);
        var empty=new PlacementGrid(left,small,new Rectangle[0]);
        Check(empty.Snap(new Point(-1050,29))==new Point(-1056,24),"left screen origin");
        Check(empty.Snap(new Point(-1042,40))==new Point(-1032,48),"grid step");
        Check(empty.Snap(new Point(-414,1651))==new Point(-418,1658),"edge margins");
        var anchor=new Rectangle(-1056,24,394,394);
        var grid=new PlacementGrid(left,small,new[]{anchor});
        Check(grid.Snap(new Point(-650,32))==new Point(-648,24),"adjacent alignment");
        Check(grid.Snap(new Point(-1050,230))==new Point(-1056,228),"align bottom");
        Point target;
        Check(grid.TryDrop(anchor.Location,out target) && target==new Point(-648,24),"nearest open slot");
        var full=new PlacementGrid(anchor,anchor.Size,new[]{anchor});
        Check(!full.TryDrop(anchor.Location,out target),"full monitor");
        foreach(int zoom in new[]{60,75,80,90,100,110,125,150}) {
            var size=Cards.Dimensions(0,zoom);
            var test=new PlacementGrid(left,size,new[]{anchor});
            for(int x=-1200;x<120;x+=117) for(int y=-120;y<2000;y+=131) {
                Check(test.TryDrop(test.Snap(new Point(x,y)),out target),"available slot");
                Rectangle box=new Rectangle(target,size);
                Check(left.Contains(box) && !anchor.IntersectsWith(box),"overlap or clipping");
            }
        }
        Console.WriteLine("Grid, margins, neighbour alignment, collision and zoom checks passed.");
    }
    static void Preview(DateTime utc,string file,bool dark,int percent,bool military)
    {
        Size big = Cards.Dimensions(0,percent);
        int pad=14*percent/100, step=big.Width+pad;
        using (Bitmap bmp = new Bitmap(step*2+pad,big.Height+pad*2))
        using (Graphics g = Graphics.FromImage(bmp)) {
            g.Clear(Color.FromArgb(13,89,13));
            for(int i=0;i<3;i++)
            using (Bitmap part = Cards.Render(i,utc,CalendarData.Month(CalendarData.Seoul(utc)),percent,dark,military)) {
                g.DrawImageUnscaled(part,i==0?pad:step+pad,i==2?big.Height-part.Height+pad:pad);
            }
            bmp.Save(file,ImageFormat.Png);
        }
    }
}
