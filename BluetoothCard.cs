using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Threading.Tasks;

internal sealed class BluetoothCard
{
    internal Peer[] Items=new Peer[0];
    internal Peer[] All { get; private set; }
    Guid[] pins=new Guid[0];
    internal bool Filtered { get { return pins.Length>0; } }
    internal bool Visible(Guid id) { return !Filtered || pins.Contains(id); }
    internal void LoadPins(string file)
    {
        try {
            if(File.Exists(file)) SetPins(File.ReadAllLines(file).Select(Guid.Parse).ToArray());
        } catch(IOException) { Message("기기 설정 읽기 실패"); }
          catch(UnauthorizedAccessException) { Message("기기 설정 읽기 실패"); }
          catch(FormatException) { Message("기기 설정 확인 필요"); }
    }
    internal void SetPins(Guid[] ids)
    {
        pins=ids;
        Page=0;
        Items=All.Where(p=>Visible(p.Container)).ToArray();
    }
    internal void Choose(string path,Guid id)
    {
        var chosen=(Filtered?pins:All.Select(p=>p.Container)).ToList();
        if(id==Guid.Empty) chosen.Clear();
        else if(!chosen.Remove(id)) chosen.Add(id);
        Guid[] nextPins=chosen.ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllLines(path,nextPins.Select(p=>p.ToString()));
        SetPins(nextPins);
    }
    internal Guid Pending;
    internal int Page;
    internal string Notice="목록 확인 중";
    internal bool Busy { get { return Pending!=Guid.Empty; } }
    internal int Rows=3;
    internal int Pages { get { return Math.Max(1,(Items.Length+Rows-1)/Rows); } }
    Task<Peer[]> loading;
    Task<bool> request;
    readonly Func<Peer[]> read;
    readonly Func<Guid,bool> connect;
    readonly Func<Guid,string,bool> select;
    bool switching,submitted,discardScan;
    internal bool Switching { get { return switching; } }
    int attempts;
    DateTime next,deadline,clearAt;
    string signature;

    internal BluetoothCard() : this(BluetoothList.Read,id=>AudioDriver.Visit(null,id,true),AudioDriver.SetPlayback) {}
    internal BluetoothCard(Func<Peer[]> scan,Func<Guid,bool> reconnect,Func<Guid,string,bool> output)
    {
        All=Items;
        read=scan; connect=reconnect; select=output;
    }
    void Finish(string notice)
    {
        Pending=Guid.Empty;
        switching=submitted=false;
        if(notice=="") Notice="";
        else Message(notice);
        next=DateTime.UtcNow.AddSeconds(12);
    }
    void CheckOutput(Peer peer,DateTime now)
    {
        if(peer==null) return;
        if(peer.IsDefault) { Finish(""); return; }
        if(request!=null || submitted || peer.PlaybackId==null || now>=deadline) return;
        switching=true;
        if(attempts++==0) deadline=now.AddSeconds(6);
        string endpoint=peer.PlaybackId;
        Guid target=Pending;
        request=Task.Run(()=>select(target,endpoint));
    }
    void Message(string text)
    {
        Notice=text;
        clearAt=DateTime.UtcNow.AddSeconds(8);
    }
    internal bool Poll()
    {
        var now=DateTime.UtcNow;
        bool changed=false;
        if(Notice!="" && clearAt!=DateTime.MinValue && now>=clearAt) { Notice=""; changed=true; }
        if(request!=null && request.IsCompleted) {
            bool ok=request.Status==TaskStatus.RanToCompletion && request.Result;
            if(request.IsFaulted) Debug.WriteLine(request.Exception);
            request=null;
            if(Busy && switching) {
                submitted=ok;
                if(!ok && attempts>=3) { Finish("출력 전환 실패"); changed=true; }
            } else if(!ok && Busy) {
                Finish("이어폰 연결 실패"); changed=true;
            }
            if(Busy) next=DateTime.MinValue;
        }
        if(loading!=null && loading.IsCompleted) {
            if(discardScan) {
                // Never let a snapshot taken before this click confirm this request.
                discardScan=false;
                if(loading.IsFaulted) Debug.WriteLine(loading.Exception);
            } else if(loading.Status==TaskStatus.RanToCompletion) {
                All=loading.Result;
                Items=All.Where(p=>Visible(p.Container)).ToArray();
                string key=string.Join("|",Items.Select(p=>p.Key));
                if(signature!=key) { signature=key; changed=true; }
                if(Notice=="목록 확인 중" || Notice=="목록 확인 실패") { Notice=""; changed=true; }
                Page=Math.Min(Pages-1,Page);
                if(Busy) {
                    CheckOutput(All.FirstOrDefault(p=>p.Container==Pending),now);
                    changed=true;
                }
            } else {
                Debug.WriteLine(loading.Exception);
                Message("목록 확인 실패"); changed=true;
            }
            loading=null;
        }
        if(Busy && now>=deadline) {
            Finish(switching?"출력 전환 실패":"이어폰 전원을 확인하세요"); changed=true;
        }
        if(loading==null && now>=next) {
            loading=Task.Run(read);
            next=now.AddSeconds(Busy?1:12);
        }
        return changed;
    }
    internal bool Fast { get { return loading!=null || request!=null || Busy; } }
    internal static string ShortName(string name)
    {
        int start=name.IndexOf("Buds",StringComparison.OrdinalIgnoreCase);
        if(start<0) return name;
        string label=name.Substring(start).Trim();
        int suffix=label.LastIndexOf(" (",StringComparison.Ordinal);
        return suffix>=0 && label.EndsWith(")")?label.Substring(0,suffix):label;
    }
    internal float RowHeight(CardLayout l)
    {
        Rows=Filtered?Math.Min(l.Capacity,Math.Max(1,Items.Length)):l.Capacity;
        Page=Math.Min(Page,Pages-1);
        return Filtered?Math.Min(67,(l.H-63)/Rows):l.Row;
    }
    internal void Click(int x,int y) { Click(x,y,new CardLayout(3,new Size(394,190))); }
    internal void Click(int x,int y,CardLayout layout)
    {
        float w=layout.W,row=RowHeight(layout);
        if(y<49) {
            if(layout.CompactBluetooth) {
                if(x>=w-50) { next=DateTime.MinValue; Notice="목록 확인 중"; clearAt=DateTime.MinValue; }
                else if(x>=w-123 && Pages>1) Page=(Page+1)%Pages;
            } else if(x>=w-54) {
                try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth"){UseShellExecute=true}); }
                catch(Exception) { Message("설정을 열 수 없습니다"); }
            } else if(x>=w-98) {
                next=DateTime.MinValue; Notice="목록 확인 중"; clearAt=DateTime.MinValue;
            } else if(x>=w-179 && Pages>1) Page=(Page+1)%Pages;
            return;
        }
        int i=Page*Rows+(int)((y-49)/row);
        if(y>=49+Rows*row || i>=Items.Length || Busy || request!=null || x<18 || x>w-18) return;
        Peer peer=Items[i];
        if(!peer.Audio) return;
        Guid target=peer.Container;
        discardScan=loading!=null;
        Pending=target;
        attempts=0;
        switching=submitted=false;
        Notice="";
        next=DateTime.MinValue;
        deadline=DateTime.UtcNow.AddSeconds(18);
        // Even if the last scan said "default", re-read it on click.
        if(peer.PlaybackId==null) request=Task.Run(()=>connect(target));
        else switching=true;
    }
}

internal sealed partial class Cards
{
    void DeviceList(BluetoothCard data)
    {
        Color accent=Accent;
        Color tint=dark ? Color.FromArgb(43,60,87) : Color.FromArgb(229,237,255);
        float row=data.RowHeight(layout);
        bool compact=layout.CompactBluetooth;
        using(var pen=new Pen(accent,2)) {
            pen.StartCap=pen.EndCap=LineCap.Round;
            g.DrawLines(pen,new[]{new Point(24,23),new Point(36,34),new Point(30,39),
                new Point(30,19),new Point(36,24),new Point(24,35)});
        }
        IconArea(W-(compact?30:77),29,"기기 목록 새로 고침");
        if(data.Pages>1 && data.Notice=="") Area(W-(compact?123:179),14,67,30,"다음 기기 목록");
        if(compact) {
            if(data.Notice!="" && data.Items.Length!=0) Ko(data.Notice,46,34,12,Sub,false,StringAlignment.Near);
            else {
                Heading("블루투스",46,29,Fg);
                if(data.Pages>1) Label((data.Page+1)+" / "+data.Pages+"  ›",W-56,34,13,Sub,false,StringAlignment.Far);
            }
            Label("\uE72C",W-30,35,16,Sub,false,StringAlignment.Center,"Segoe MDL2 Assets");
        } else {
            Heading("블루투스",48,29,Fg);
            if(data.Notice!="") Ko(data.Notice,W-104,34,12,Sub,false,StringAlignment.Far);
            else if(data.Pages>1) Label((data.Page+1)+" / "+data.Pages+"   ›",W-106,35,15,Sub,false,StringAlignment.Far);
            Label("\uE72C",W-77,36,16,Sub,false,StringAlignment.Center,"Segoe MDL2 Assets");
            Plus(W-36,29,"Bluetooth 설정에서 기기 추가");
        }
        if(data.Items.Length==0)
            Ko(data.Notice!=""?data.Notice:data.Filtered?"우클릭으로 표시할 기기 선택":compact?"우클릭으로 기기 등록":"＋ 버튼으로 기기를 등록하세요",W/2,H/2+21,14,Sub);
        for(int i=0;i<data.Rows && data.Page*data.Rows+i<data.Items.Length;i++) {
            var device=data.Items[data.Page*data.Rows+i];
            float y=49+(i+.5f)*row;
            if(i>0) {
                using(var line=new Pen(Soft,1)) g.DrawLine(line,24,y-row/2,W-24,y-row/2);
            }
            bool busy=device.Container==data.Pending;
            string glyph=device.Audio?"\uE7F6":device.Name.IndexOf("MX Master",StringComparison.OrdinalIgnoreCase)>=0?"\uE962":"\uE702";
            if(!compact) Label(glyph,32,y+7,17,Sub,false,StringAlignment.Center,"Segoe MDL2 Assets");
            bool level=device.Battery>=0 && device.Battery<=100;
            float nameY=level || compact?y-8:y;
            float textX=compact?21:54;
            using(var f=new Font("Malgun Gothic",layout.Body,compact?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(Fg))
            using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}) {
                g.DrawString(compact?BluetoothCard.ShortName(device.Name):device.Name,f,brush,new RectangleF(textX,nameY-12,W-(compact?119:169),24),fmt);
            }
            if(level) {
                Color paint=!device.Connected?Sub:device.Battery<=20?
                    (dark?Color.FromArgb(255,142,137):Red):(dark?Color.FromArgb(100,215,168):Color.FromArgb(12,132,81));
                using(var line=new Pen(paint,1.1f))
                using(var outline=Rounded(textX+1,y+6,19,9,2))
                    g.DrawPath(line,outline);
                Rect(textX+21.5f,y+8.5f,1.6f,4,0.8f,paint);
                Rect(textX+3,y+8,15*device.Battery/100f,5,1,paint);
                Ko((device.Connected?"":"마지막 ")+device.Battery+"%",textX+29,y+15,11.5f,paint,false,StringAlignment.Near);
            } else if(compact) {
                Ko(device.Connected?"연결됨":"연결 안 됨",textX,y+15,12,Sub,false,StringAlignment.Near);
            }
            bool action=device.Audio && !device.IsDefault && !data.Busy;
            if(action || busy) Rect(W-(compact?88:100),y-15,compact?68:78,30,15,action?tint:Soft);
            if(action) Area(18,y-row/2+1,W-36,row-2,device.PlaybackId!=null?"기본 오디오 출력으로 전환":"연결하고 오디오 출력 전환");
            string state=busy?(data.Switching?"전환 중":"연결 중"):
                device.IsDefault?"기본 출력":device.Audio?(device.PlaybackId!=null?"출력 전환":"연결"):
                device.Connected?"연결됨":"연결 안 됨";
            Color green=dark?Color.FromArgb(98,211,165):Color.FromArgb(10,118,76);
            bool active=device.IsDefault || (!device.Audio && device.Connected);
            Ko(state,W-(compact?54:61),y+5,13,active?green:action?accent:Sub,action||active);
        }
    }
}
