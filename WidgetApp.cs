using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("달달")]
[assembly: System.Reflection.AssemblyProduct("달달 바탕화면 위젯")]
[assembly: System.Reflection.AssemblyVersion("1.17.0.0")]

internal sealed partial class WidgetApp : ApplicationContext
{
    static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Daldal");
    static readonly string Settings=Path.Combine(Folder,"layout.txt");
    static readonly string Pins=Path.Combine(Folder,"bluetooth-pins.txt");
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "DaldalDesktop";
    readonly Timer timer = new Timer { Interval=3000 };
    DesktopCard[] parts = new DesktopCard[Names.Length];
    Point[] pos = new Point[Names.Length];
    internal readonly WidgetHint Tip=new WidgetHint();
    readonly NotifyIcon tray;
    readonly WidgetMenu menu = new WidgetMenu();
    readonly Icon icon;
    readonly int[] sizes = {60,75,80,90,100,110,125,150};
    internal static string[] Names={"달력","세계 시계","진행률","블루투스","습관 기록","출퇴근 기록","오늘 할 일","알림 센터"};
    readonly BluetoothCard bluetooth=new BluetoothCard();
    readonly HabitBook habits=new HabitBook(Path.Combine(Folder,"habits.tsv"));
    readonly Attendance attendance=new Attendance(Path.Combine(Folder,"attendance.csv"));
    Size[] dimensions=Enumerable.Range(0,Names.Length).Select(i=>Cards.Dimensions(i,100)).ToArray();
    readonly TodoBook todo=new TodoBook(Path.Combine(Folder,"todos.tsv"));
    readonly NotificationCard notices=new NotificationCard();
    NoticeFeed pressedFeed;
    int pressedFirst;
    TodoItem sorting;
    TodoInput todoInput;
    string todoDraft="";
    Border resizing;
    Size originalSize;
    bool[] hidden=new bool[Names.Length],locked=new bool[Names.Length];
    int moving=-1;
    bool layoutLocked;
    bool IsLocked(int i) { return layoutLocked || locked[i]; }
    bool dark,military,placed,force=true,exiting,btDirty=true;
    Point[] before;
    PlacementGrid dragGrid;
    Rectangle dragArea;
    DateTime previous, month;
    string screens;
    static string DisplayKey() { return string.Join(";",Screen.AllScreens.Select(s=>s.WorkingArea.ToString())); }

    [STAThread]
    static void Main()
    {
        bool first;
        using (var guard=new System.Threading.Mutex(true,@"Local\DaldalDesktop.v1",out first)) {
            if (!first) {
                MessageBox.Show("이미 실행 중입니다. 작업 표시줄 알림 영역의 달력 아이콘을 눌러 설정을 열 수 있습니다.","달달");
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { using (var app=new WidgetApp()) Application.Run(app); }
            catch (Exception e) { MessageBox.Show(e.Message,"달달 실행 오류"); }
            GC.KeepAlive(guard);
        }
    }
    WidgetApp()
    {
        bluetooth.LoadPins(Pins);
        todo.EditRequested+=EditTodo;
        attendance.EarlyArrivalChanged+=habits.EarlyArrival;
        for(int i=0;i<parts.Length;i++) parts[i]=new DesktopCard(this,i);
        placed=Load();
        if(!placed && notes.Count==0) RegisterSticky();
        if(copyIndex<0) {
            RegisterCopy();
            if(placed) {
                dimensions[copyIndex]=new Size(Math.Min(394,dimensions[7].Width),dimensions[copyIndex].Height);
                PlaceNext(copyIndex,7);
            }
        }
        screens=DisplayKey();
        icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray=new NotifyIcon {Icon=icon,Text="달달 · 바탕화면 위젯",Visible=true};
        tray.MouseClick+=(s,e)=>Menu(Cursor.Position,-1);
        if(placed) Save();
        timer.Tick+=(s,e)=>Refresh();
        timer.Start();
        Refresh();
    }
    bool Load()
    {
        try {
            if (!File.Exists(Settings)) return false;
            int[] values=File.ReadAllText(Settings).Split(',').Select(int.Parse).ToArray();
            int[] extra=values.Skip(53).ToArray();
            if(extra.Length>0) {
                if(extra.Length%7!=0) return false;
                values=values.Take(53).ToArray();
            }
            if(values.Length==10 && sizes.Contains(values[0])) {
                for(int i=0;i<3;i++) {
                    dimensions[i]=Cards.Dimensions(i,values[0]); locked[i]=values[1]!=0;
                    pos[i]=new Point(values[4+2*i],values[5+2*i]);
                }
                dark=values[2]!=0; military=values[3]!=0;
                dimensions[3]=Cards.Dimensions(3,values[0]);
                PlaceNext(3);
            } else if(values.Length==22 || values.Length==23) {
                dark=values[0]!=0; military=values[1]!=0;
                for(int i=0;i<4;i++) {
                    int k=2+i*5;
                    if(!sizes.Contains(values[k])) return false;
                    dimensions[i]=Cards.Dimensions(i,values[k]); locked[i]=values[k+1]!=0; hidden[i]=values[k+2]!=0;
                    pos[i]=new Point(values[k+3],values[k+4]);
                }
            } else if(values.Length==32 || values.Length==38 || values.Length==39 || values.Length==40 || values.Length==46 || values.Length==53) {
                dark=values[0]!=0; military=values[1]!=0;
                layoutLocked=values.Length==53 && (values[50]&4)!=0;
                notices.Mask=values.Length==53 && values[52]!=0;
                int mode=values[values.Length==53?51:values.Length-1];
                if((values.Length==40 || values.Length==46 || values.Length==53) && mode>=0 && mode<=2) habits.SetMode(mode);
                for(int i=0;i<(values.Length-2)/6;i++) {
                    int k=2+6*i;
                    Size min=CardLayout.Minimum(i);
                    dimensions[i]=new Size(Math.Max(min.Width,values[k]),Math.Max(min.Height,values[k+1]));
                    locked[i]=values[k+2]!=0; hidden[i]=values[k+3]!=0;
                    pos[i]=new Point(values[k+4],values[k+5]);
                }
            } else return false;
            if(values.Length<32) {
                dimensions[4]=Cards.Dimensions(4,100);
                PlaceNext(4);
            }
            if(values.Length<38) PlaceNext(5);
            if(values.Length<46) PlaceNext(6);
            if(values.Length<53) PlaceNext(7);
            if(!Valid()) return false;
            for(int k=0;k<extra.Length;k+=7) {
                bool quick=extra[k+6]==QuickCopy.LayoutTag;
                if(quick && copyIndex>=0) continue;
                int index=quick?RegisterCopy():RegisterSticky(Sticky.NumberFrom(extra[k+6],notes.Count+1));
                Size min=CardLayout.Minimum(index);
                dimensions[index]=new Size(Math.Max(min.Width,extra[k]),Math.Max(min.Height,extra[k+1]));
                locked[index]=extra[k+2]!=0;
                hidden[index]=extra[k+3]!=0;
                pos[index]=new Point(extra[k+4],extra[k+5]);
                if(!quick) notes[index].Tint=Sticky.TintFrom(extra[k+6]);
                if(!Screen.AllScreens.Any(sc=>sc.WorkingArea.Contains(new Rectangle(pos[index],dimensions[index]))))
                    PlaceNext(index);
            }
            if(extra.Length==0) PlaceNext(RegisterSticky());
            if(values.Length<39) AlignToGrid();
            return true;
        } catch (Exception) { return false; }
    }
    void WriteLayout(int skip)
    {
        Directory.CreateDirectory(Folder);
        var values=new System.Collections.Generic.List<int>{dark?1:0,military?1:0};
        for(int i=0;i<8;i++)
            values.AddRange(new[]{dimensions[i].Width,dimensions[i].Height,locked[i]?1:0,hidden[i]?1:0,pos[i].X,pos[i].Y});
        values.Add(2 | (layoutLocked?4:0)); // Keep grid format and individual lock flags intact.
        values.Add(habits.Mode);
        values.Add(notices.Mask?1:0);
        int ordinal=0;
        for(int i=8;i<parts.Length;i++) {
            if(i==skip) continue;
            int tag=i==copyIndex?QuickCopy.LayoutTag:notes[i].LayoutTag(++ordinal);
            values.AddRange(new[]{dimensions[i].Width,dimensions[i].Height,locked[i]?1:0,hidden[i]?1:0,pos[i].X,pos[i].Y,tag});
        }
        string temp=Settings+".tmp";
        File.WriteAllText(temp,string.Join(",",values));
        if(File.Exists(Settings)) File.Replace(temp,Settings,null);
        else File.Move(temp,Settings);
    }
    void Save()
    {
        if (!placed) return;
        try { WriteLayout(-1); }
        catch (IOException) { tray.Text="달달 · 위치를 저장하지 못했습니다"; }
          catch (UnauthorizedAccessException) { tray.Text="달달 · 설정 폴더 권한을 확인하세요"; }
    }

    void PlaceNext(int index,int anchor=-1)
    {
        if(index>=8 && anchor<0) anchor=index==8?5:index-1;
        Rectangle area=Screen.FromPoint(pos[anchor<0?0:anchor]).WorkingArea;
        var size=dimensions[index];
        int gap=14;
        var slots=new System.Collections.Generic.List<Point>();
        if(anchor>=0) {
            slots.Add(new Point(pos[anchor].X,pos[anchor].Y+dimensions[anchor].Height+gap));
            slots.Add(new Point(pos[anchor].X+dimensions[anchor].Width+gap,pos[anchor].Y));
        }
        for(int i=0;i<index;i++) {
            var box=new Rectangle(pos[i],dimensions[i]);
            slots.Add(new Point(box.Right+gap,box.Top));
            slots.Add(new Point(box.Left,box.Bottom+gap));
            slots.Add(new Point(box.Left-size.Width-gap,box.Top));
        }
        for(int y=area.Top+24;y+size.Height<=area.Bottom;y+=size.Height+gap)
            for(int x=area.Left+24;x+size.Width<=area.Right;x+=size.Width+gap)
                slots.Add(new Point(x,y));
        foreach(var pt in slots) {
            Rectangle rect=new Rectangle(pt,size);
            if(area.Contains(rect) && !Enumerable.Range(0,index).Any(i=>
                rect.IntersectsWith(new Rectangle(pos[i],dimensions[i])))) {
                pos[index]=pt; return;
            }
        }
        pos[index]=new Point(area.Right-size.Width-24,area.Bottom-size.Height-24);
        var used=Enumerable.Range(0,index).Select(i=>new Rectangle(pos[i],dimensions[i]));
        var grid=new PlacementGrid(area,size,used);
        Point free;
        if(grid.TryDrop(pos[index],out free)) pos[index]=free;
        else hidden[index]=true;
    }
    bool Valid()
    {
        for(int i=0;i<parts.Length;i++) {
            Rectangle rect=new Rectangle(pos[i],dimensions[i]);
            if (!Screen.AllScreens.Any(s=>s.WorkingArea.Contains(rect))) return false;
        }
        return true;
    }
    void Arrange(Screen screen,Rectangle old)
    {
        Rectangle area=screen.WorkingArea;
        int scale=100;
        while ((802*scale/100.0>area.Width-48 || 802*scale/100.0>area.Height-48) && scale>sizes[0])
            scale=sizes[Array.IndexOf(sizes,scale)-1];
        for(int i=0;i<parts.Length;i++) dimensions[i]=Cards.Dimensions(i,scale);
        int w=Cards.Dimensions(0,scale).Width, gap=(int)Math.Round(.14*scale);
        int x=area.Left+24,y=area.Top+24;
        if (!old.IsEmpty && old.Bottom+gap*2+2*w<=area.Bottom && old.Left+w*2+gap<=area.Right) {
            x=old.Left; y=old.Bottom+gap;
        }
        pos[0]=new Point(x,y);
        pos[1]=new Point(x+w+gap,y);
        pos[2]=new Point(x+w+gap,y+w-Cards.Dimensions(1,scale).Height);
        pos[3]=new Point(x,y+w+gap);
        pos[4]=new Point(x+w+gap,y+w+gap);
        pos[5]=new Point(x,y+2*w+gap-dimensions[5].Height);
        PlaceNext(6);
        PlaceNext(7);
        for(int i=8;i<parts.Length;i++) PlaceNext(i);
        if(scale!=100) AlignToGrid();
        placed=true;
        Save();
        force=true;
    }
    PlacementGrid Grid(int i,Rectangle area,bool[] settled=null)
    {
        var neighbours=Enumerable.Range(0,parts.Length)
            .Where(j=>j!=i && !hidden[j] && (settled==null || settled[j]))
            .Select(j=>new Rectangle(pos[j],dimensions[j]));
        return new PlacementGrid(area,dimensions[i],neighbours);
    }
    bool Settle(int i,bool[] settled=null)
    {
        var grid=Grid(i,Screen.FromPoint(pos[i]).WorkingArea,settled);
        Point target;
        if(!grid.TryDrop(grid.Snap(pos[i]),out target)) return false;
        pos[i]=target;
        return true;
    }
    void AlignToGrid()
    {
        var original=(Point[])pos.Clone();
        var oldSizes=(Size[])dimensions.Clone();
        var settled=(bool[])locked.Clone();
        foreach(int i in Enumerable.Range(0,parts.Length).OrderBy(j=>original[j].Y).ThenBy(j=>original[j].X)) {
            if(hidden[i] || locked[i]) continue;
            dimensions[i]=PlacementGrid.FitSize(dimensions[i],CardLayout.Minimum(i));
            // Preserve existing rows and columns when the first card snaps across a grid midpoint.
            for(int j=0;j<parts.Length;j++) {
                if(!settled[j] || hidden[j] || Screen.FromPoint(original[i]).DeviceName!=Screen.FromPoint(original[j]).DeviceName) continue;
                if(Math.Abs(original[i].X-original[j].X)<14) pos[i].X=pos[j].X;
                if(Math.Abs(original[i].Y-original[j].Y)<14) pos[i].Y=pos[j].Y;
            }
            if(!Settle(i,settled)) { original.CopyTo(pos,0); oldSizes.CopyTo(dimensions,0); return; }
            settled[i]=true;
        }
    }
    void ResizeCard(int i,int percent)
    {
        Size old=dimensions[i];
        dimensions[i]=PlacementGrid.FitSize(Cards.Dimensions(i,percent),CardLayout.Minimum(i));
        if(!Settle(i)) {
            dimensions[i]=old;
            MessageBox.Show("위젯을 놓을 빈칸이 부족합니다.","달달");
        }
    }
    void ToggleCard(int i)
    {
        if(hidden[i] && layoutLocked) {
            var bounds=new Rectangle(pos[i],dimensions[i]);
            if(Enumerable.Range(0,parts.Length).Any(j=>!hidden[j] && bounds.IntersectsWith(new Rectangle(pos[j],dimensions[j])))) {
                MessageBox.Show("다른 위젯이 이 자리를 사용 중이에요. 전체 배치 잠금을 해제한 뒤 다시 표시해 주세요.","달달");
                return;
            }
        } else if(hidden[i] && !Settle(i)) {
            MessageBox.Show("위젯을 놓을 빈칸이 부족합니다.","달달");
            return;
        }
        hidden[i]=!hidden[i];
    }
    void Refresh()
    {
        habits.Dark=attendance.Dark=dark;
        if (exiting || before!=null) return;
        IntPtr desktop=DesktopCard.FindDesktop();
        if (desktop==IntPtr.Zero) { CloseSticky(); CloseTodoInput(); force=true; return; }
        try {
            string current=DisplayKey();
            if (!placed) {
                var old=DesktopCard.ExistingCalendar(desktop);
                Arrange(old.IsEmpty ? Screen.PrimaryScreen : Screen.FromRectangle(old),old);
            } else if (screens!=current && !Valid()) {
                Arrange(Screen.FromPoint(pos[0]),Rectangle.Empty);
            }
            if (screens!=current) { CloseSticky(); CloseTodoInput(); screens=current; force=true; }
            if(editing>=8 && (hidden[editing] || !parts[editing].Attached(desktop))) CloseSticky();
            if(hidden[6] || !parts[6].Attached(desktop)) CloseTodoInput();
            for(int i=0;i<parts.Length;i++) {
                if(hidden[i]) { if(parts[i].Handle!=IntPtr.Zero) parts[i].Dispose(); continue; }
                if(!parts[i].Attached(desktop)) { parts[i].Attach(desktop); force=true; }
            }
            if(!hidden[3] || bluetooth.Busy) btDirty|=bluetooth.Poll();
            if(hidden[7]) notices.Reset();
            bool feedChanged=!hidden[7] && notices.Poll();
            timer.Interval=((!hidden[3] || bluetooth.Busy) && bluetooth.Fast) || (!hidden[7] && notices.Fast) ? 250 : 3000;
            DateTime utc=DateTime.UtcNow, local=CalendarData.Seoul(utc);
            if (previous==DateTime.MinValue || (local.Date!=previous.Date && month==CalendarData.Month(previous)))
                month=CalendarData.Month(local);
            bool dayChanged=local.Date!=previous.Date;
            if(dayChanged) CloseTodoInput();
            if(!hidden[6]) todo.StartDay(local);
            bool minuteChanged=dayChanged || local.Hour!=previous.Hour || local.Minute!=previous.Minute;
            for(int i=0;i<parts.Length;i++) {
                if(hidden[i]) continue;
                bool dirty=i==3 ? btDirty : (i==0 || i==4 || i==5 || i==6) ? dayChanged : minuteChanged;
                if(i==7) dirty|=feedChanged;
                if(i>=8) dirty=false;
                if(!force && !dirty) continue;
                Paint(i,utc);
                if(force) parts[i].Move(pos[i]);
            }
            btDirty=false;
            force=false;
            previous=local;
            tray.Text="달달 · 바탕화면 위젯";
        } catch (Win32Exception ex) {
            force=true;
            tray.Text="달달 · 바탕화면 연결 재시도 중 ("+ex.NativeErrorCode+")";
        }
    }
    void Paint(int i,DateTime utc)
    {
        Sticky memo;
        notes.TryGetValue(i,out memo);
        using(Bitmap bmp=Cards.Render(i,utc,month,dimensions[i],dark,military,bluetooth,habits,attendance,todo,notices,memo,i==hoverCard,i==copyIndex?copies:null,parts[i].Buttons))
            parts[i].Present(bmp);
        Tip.UpdateHint(parts[i],parts[i].Buttons.Hint);
    }
    internal Border Edge(int part,Point click)
    {
        return IsLocked(part)?Border.None:CardLayout.Hit(dimensions[part],click);
    }
    internal void StartDrag(int part,Point click)
    {
        if(part==7) { pressedFeed=notices.Feed; pressedFirst=notices.First; }
        CloseSticky();
        CloseTodoInput();
        if(StartCopyDrag(part,click)) return;
        if(part==6 && !todo.Past && Edge(part,click)==Border.None) {
            var l=new CardLayout(6,dimensions[6]);
            var p=l.Local(click);
            if(p.X>=57) sorting=new TodoView(todo,l).Hit(p);
            if(sorting!=null) return;
        }
        if (IsLocked(part)) return;
        before=(Point[])pos.Clone();
        moving=part;
        resizing=Edge(part,click);
        originalSize=dimensions[part];
        dragGrid=null;
    }
    internal void Drag(int dx,int dy,Point pointer)
    {
        if(dragCopy!=null) { DragCopy(pointer); return; }
        if(sorting!=null) {
            var l=new CardLayout(6,dimensions[6]);
            var p=l.Local(new Point(pointer.X-pos[6].X,pointer.Y-pos[6].Y));
            var target=(p.X>=0 && p.X<l.W)?new TodoView(todo,l).Hit(p):null;
            if(target!=null && (target.Done!=sorting.Done || target==sorting)) target=null;
            if(todo.Highlight!=target) { todo.Highlight=target; force=true; Refresh(); }
            return;
        }
        if (before==null) return;
        if(resizing!=Border.None) {
            var initial=new Rectangle(before[moving],originalSize);
            if(dragGrid==null) dragGrid=Grid(moving,Screen.FromPoint(initial.Location).WorkingArea);
            var rect=dragGrid.Stretch(initial,CardLayout.Minimum(moving),resizing,dx,dy);
            if(rect.Size==dimensions[moving] && rect.Location==pos[moving]) return;
            dimensions[moving]=rect.Size;
            pos[moving]=rect.Location;
            Paint(moving,DateTime.UtcNow);
            parts[moving].Move(rect.Location);
            return;
        }
        Rectangle work=Screen.FromPoint(pointer).WorkingArea;
        if(dimensions[moving].Width>work.Width || dimensions[moving].Height>work.Height) return;
        if(dragGrid==null || dragArea!=work) {
            dragArea=work;
            dragGrid=Grid(moving,work);
        }
        Point next=dragGrid.Snap(new Point(before[moving].X+dx,before[moving].Y+dy));
        if(next==pos[moving]) return;
        pos[moving]=next;
        parts[moving].Move(next);
    }
    internal void FinishDrag(bool cancel=false)
    {
        if(dragCopy!=null) { FinishCopyDrag(cancel); return; }
        if(sorting!=null) {
            var target=todo.Highlight;
            var source=sorting;
            sorting=todo.Highlight=null;
            if(target!=null) {
                try { if(!cancel) todo.Move(source,target); }
                catch(Exception ex) { MessageBox.Show(ex.Message,"할 일 저장 오류"); }
                force=true;
                Refresh();
            }
            return;
        }
        if (before==null) return;
        Point origin=before[moving];
        before=null;
        if(resizing!=Border.None) {
            resizing=Border.None;
            dragGrid=null;
            if(dimensions[moving]!=originalSize) Save();
            return;
        }
        if(dragGrid==null) return;
        Point final;
        if(!dragGrid.TryDrop(pos[moving],out final)) final=origin;
        dragGrid=null;
        if(final!=pos[moving]) parts[moving].Move(final);
        pos[moving]=final;
        if(final!=origin) Save();
    }
    internal void DeviceClick(Point pt)
    {
        var layout=new CardLayout(3,dimensions[3]);
        Point local=layout.Local(pt);
        bluetooth.Click(local.X,local.Y,layout);
        btDirty=true;
        Refresh();
    }
    internal void HabitClick(Point pt)
    {
        var layout=new CardLayout(4,dimensions[4]);
        int previousMode=habits.Mode;
        try {
            habits.Click(layout.Local(pt),layout,CalendarData.Seoul(DateTime.UtcNow).Date);
            if(previousMode!=habits.Mode) Save();
        }
        catch(Exception ex) { MessageBox.Show(ex.Message,"습관 기록 저장 오류"); }
        force=true;
        Refresh();
    }
    internal void AttendanceClick(Point pt)
    {
        var layout=new CardLayout(5,dimensions[5]);
        try { attendance.Click(layout.Local(pt),layout,CalendarData.Seoul(DateTime.UtcNow)); }
        catch(Exception ex) { MessageBox.Show(ex.Message,"출퇴근 기록 오류"); }
        force=true;
        Refresh();
    }
    internal void NoticeClick(Point pt)
    {
        if(pressedFeed!=notices.Feed || pressedFirst!=notices.First || Edge(7,pt)!=Border.None) return;
        var layout=new CardLayout(7,dimensions[7]);
        bool masked=notices.Mask;
        try {
            notices.Click(layout.Local(pt),layout);
            if(notices.Mask!=masked) Save();
        } catch(Exception ex) { MessageBox.Show(ex.Message,"알림 센터"); }
        force=true;
        Refresh();
    }
    void CloseTodoInput()
    {
        if(todoInput!=null) todoInput.Close();
    }
    void EditTodo(TodoItem item)
    {
        if(exiting || hidden[6]) return;
        CloseTodoInput();
        var l=new CardLayout(6,dimensions[6]);
        if(item==null && todo.Past) {
            todo.Show(false);
            force=true;
            Refresh();
        }
        var row=item==null?null:new TodoView(todo,l).Rows.FirstOrDefault(r=>r.Item==item);
        if(item!=null && row==null) return;
        var bounds=TodoInput.Field(pos[6],l,row,todo.Past);
        var editor=new TodoInput(bounds,l.Scale,dark,item==null,item==null?todoDraft:item.Text,text=>{
            todo.Submit(item,text,l,CalendarData.Seoul(DateTime.UtcNow));
            force=true;
            Refresh();
        });
        editor.FormClosed+=(s,e)=>{
            if(item==null) todoDraft=editor.Draft;
            if(todoInput==editor) todoInput=null;
        };
        todoInput=editor;
        editor.Show();
        DesktopCard.SetForegroundWindow(editor.Handle);
    }
    internal void TodoClick(Point pt)
    {
        var layout=new CardLayout(6,dimensions[6]);
        try {
            if(todo.Today==CalendarData.Seoul(DateTime.UtcNow).Date)
                todo.Click(layout.Local(pt),layout);
        } catch(Exception ex) { MessageBox.Show(ex.Message,"할 일 저장 오류"); }
        force=true;
        Refresh();
    }
    internal void CalendarClick(Point pt)
    {
        var layout=new CardLayout(0,dimensions[0]);
        Point local=layout.Local(pt);
        int x=local.X,y=local.Y;
        if (y<10 || y>61) return;
        if (x>68 && x<layout.W-68) month=CalendarData.Month(CalendarData.Seoul(DateTime.UtcNow));
        else {
            var next=month.AddMonths(x<=68?-1:1);
            if (next.Year>=1901 && next.Year<=2050) month=next;
        }
        force=true;
        Refresh();
    }
    static string Command { get { return "\"" + Application.ExecutablePath + "\""; } }
    bool StartsWithWindows()
    {
        using (var key=Registry.CurrentUser.OpenSubKey(RunKey))
            return key!=null && string.Equals(key.GetValue(RunName) as string,Command,StringComparison.OrdinalIgnoreCase);
    }
    void ToggleStartup()
    {
        bool was=StartsWithWindows();
        using (var key=Registry.CurrentUser.CreateSubKey(RunKey)) {
            if (was) key.DeleteValue(RunName,false);
            else key.SetValue(RunName,Command);
        }
    }
    ToolStripMenuItem Item(string name,Action action,bool check=false)
    {
        var entry=new ToolStripMenuItem(name) {Checked=check};
        entry.Click+=(s,e)=>{
            try {
                action();
                if (!exiting) { Save(); force=true; Refresh(); }
            } catch(Exception ex) { MessageBox.Show(ex.Message,"달달 설정"); }
        };
        return entry;
    }
    internal void Menu(Point point,int index)
    {
        CancelCopy();
        CloseSticky();
        CloseTodoInput();
        if (menu.Visible) { menu.Close(); return; }
        while (menu.Items.Count>0) menu.Items[0].Dispose();
        if(index>=0) {
            menu.Heading(Names[index],notes.ContainsKey(index)?notes[index].Paper(false):Color.Empty);
            if(index==0) menu.Items.Add(Item("이번 달로 돌아가기",()=>month=CalendarData.Month(CalendarData.Seoul(DateTime.UtcNow))));
            if(index==copyIndex) CopyMenu(point);
            else if(index>=8) StickyMenu(index);
            if(index==7) {
                menu.Items.Add(Item("알림 내용 가리기",notices.ToggleMask,notices.Mask));
                menu.Items.Add(Item("Windows 알림 센터 열기",NotificationCard.OpenCenter));
            }
            if(index==6) {
                todo.MarkSeen();
                var layout=new CardLayout(6,dimensions[6]);
                var local=layout.Local(new Point(point.X-pos[6].X,point.Y-pos[6].Y));
                var task=new TodoView(todo,layout).Hit(local);
                if(task!=null) {
                    menu.Items.Add(Item("할 일 수정",()=>menu.BeginInvoke((Action)(()=>EditTodo(task)))));
                    if(todo.Past) menu.Items.Add(Item("지난 할 일에서 더 이상 안 보기",()=>todo.Remove(task,true)));
                    menu.Items.Add(Item("할 일 삭제…",()=>todo.ConfirmRemove(task,dark)));
                }
                menu.Items.Add(Item("오늘 할 일 추가",()=>menu.BeginInvoke((Action)(()=>EditTodo(null)))));
            }
            if(index==1) menu.Items.Add(Item("24시간제",()=>military=!military,military));
            if(index==4) {
                menu.Items.Add(Item("습관 추가",()=>habits.Edit(null,new CardLayout(4,dimensions[4]))));
                menu.Items.Add(Item("이번 주로 돌아가기",()=>habits.SetMode(0)));
                menu.Items.Add(Item("월별 잔디",()=>habits.SetMode(1),habits.Mode==1));
                menu.Items.Add(Item("연간 잔디",()=>habits.SetMode(2),habits.Mode==2));
                var restore=new ToolStripMenuItem("보관한 습관 복원");
                foreach(var entry in habits.All.Where(x=>x.Archived)) {
                    var h=entry;
                    restore.DropDownItems.Add(Item(h.Name.Replace("&","&&"),()=>{
                        habits.Change(h,h.Name,false);
                        habits.SetMode(0);
                        habits.Page=Array.IndexOf(habits.Active,h)/new CardLayout(4,dimensions[4]).Capacity;
                    }));
                }
                if(restore.DropDownItems.Count>0) menu.Items.Add(restore);
                var remove=new ToolStripMenuItem("습관 삭제");
                foreach(var entry in habits.All.OrderBy(habit=>habit.Archived)) {
                    var h=entry;
                    string label=h.Name.Replace("&","&&")+(h.Archived?" (보관됨)":"");
                    remove.DropDownItems.Add(Item(label+"…",()=>habits.ConfirmDelete(h)));
                }
                if(remove.DropDownItems.Count>0) menu.Items.Add(remove);
            }
            if(index==3 || index==5) {
                var compact=Item("작은 크기 (250 × 166)",()=>{
                    Size old=dimensions[index];
                    dimensions[index]=new Size(250,166);
                    if(!Settle(index)) dimensions[index]=old;
                },dimensions[index]==new Size(250,166));
                compact.Enabled=!IsLocked(index);
                menu.Items.Add(compact);
            }
            if(index==3) {
                var devices=new ToolStripMenuItem("표시할 기기");
                devices.DropDownItems.Add(Item("모든 기기",()=>bluetooth.Choose(Pins,Guid.Empty),!bluetooth.Filtered));
                foreach(var entry in bluetooth.All) {
                    var peer=entry;
                    var check=Item(peer.Name.Replace("&","&&"),()=>bluetooth.Choose(Pins,peer.Container),bluetooth.Visible(peer.Container));
                    check.Enabled=!check.Checked || bluetooth.Items.Length>1;
                    devices.DropDownItems.Add(check);
                }
                menu.Items.Add(devices);
                menu.Items.Add(Item("Bluetooth 설정 열기",()=>bluetooth.Click(358,30)));
            }
            if(index==5) {
                menu.Items.Add(Item("출퇴근 기록 보기",attendance.History));
                if(attendance.Count>0)
                    menu.Items.Add(Item("마지막 "+(attendance.Working?"출근":"퇴근")+" 기록 취소",attendance.ConfirmUndo));
            }
            if(menu.Items.Count>1) menu.Items.Add(new ToolStripSeparator());
            var singleLock=Item("위치와 크기 잠금",()=>locked[index]=!locked[index],locked[index]);
            singleLock.Enabled=!layoutLocked;

            var zoom=new ToolStripMenuItem("크기 조절"){Tag=dimensions[index]};
            foreach(int number in sizes) {
                int value=number;
                var fitted=PlacementGrid.FitSize(Cards.Dimensions(index,value),CardLayout.Minimum(index));
                zoom.DropDownItems.Add(Item(fitted.Width+" × "+fitted.Height,()=>ResizeCard(index,value),fitted==dimensions[index]));
            }
            zoom.DropDownItems.Add(new ToolStripSeparator());
            zoom.DropDownItems.Add(new ToolStripMenuItem("가장자리를 끌어 격자에 맞춰 조절"){Enabled=false});
            zoom.Enabled=!IsLocked(index);
            menu.Items.Add(zoom);
            menu.Items.Add(singleLock);
            menu.Items.Add(Item("이 위젯 숨기기",()=>hidden[index]=true));
        } else menu.Heading("달달",Color.Empty);
        var settings=menu.Items;
        if(index>=0) {
            menu.Items.Add(new ToolStripSeparator());
            var common=new ToolStripMenuItem("달달 설정");
            menu.Items.Add(common);
            settings=common.DropDownItems;
        }
        var show=new ToolStripMenuItem("위젯 표시");
        for(int i=0;i<parts.Length;i++) {
            int part=i;
            show.DropDownItems.Add(Item(Names[i],()=>ToggleCard(part),!hidden[i]));
        }
        settings.Add(show);
        if(!notes.ContainsKey(index)) settings.Add(Item("새 스티커 메모",()=>NewSticky(-1)));
        settings.Add(Item("전체 배치 잠금",()=>layoutLocked=!layoutLocked,layoutLocked));
        var snap=Item("격자에 맞추기",AlignToGrid);
        var reset=Item("기본 배치 복원",()=>Arrange(Screen.FromPoint(pos[0]),Rectangle.Empty));
        settings.Add(snap);
        settings.Add(reset);
        var arrange=new ToolStripMenuItem("모니터에 정렬");
        foreach (Screen display in Screen.AllScreens) {
            var target=display;
            string name=display.DeviceName.Replace(@"\\.\DISPLAY","화면 ")+(display.Primary?" (주 모니터)":"");
            arrange.DropDownItems.Add(Item(name+"   "+display.Bounds.Width+" × "+display.Bounds.Height,
                ()=>Arrange(target,Rectangle.Empty)));
        }
        snap.Enabled=reset.Enabled=arrange.Enabled=!layoutLocked;
        settings.Add(arrange);
        settings.Add(Item("어두운 테마",()=>dark=!dark,dark));
        settings.Add(new ToolStripSeparator());
        settings.Add(Item("Windows 로그인 시 시작",ToggleStartup,StartsWithWindows()));
        settings.Add(Item("달달 종료",()=>{exiting=true;ExitThread();}));
        menu.Style(dark);
        menu.Show(point);
        DesktopCard.SetForegroundWindow(menu.Handle);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) {
            exiting=true;
            CloseSticky();
            CloseTodoInput();
            timer.Dispose();
            clickDelay.Dispose();
            clearCopy.Dispose();
            tray.Visible=false;
            tray.Dispose(); icon.Dispose(); menu.Dispose();
            foreach(var card in parts) card.Dispose();
            Tip.Dispose();
        }
        base.Dispose(disposing);
    }
}
