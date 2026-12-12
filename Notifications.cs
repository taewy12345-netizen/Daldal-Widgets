using System;
using System.Collections.Generic;
using System.Diagnostics;
using Point=System.Drawing.Point;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

internal sealed class Notice
{
    internal uint Id;
    internal DateTime Utc;
    internal string AppId,App,Title,Body;
    internal bool Matches(Notice other)
    {
        return Id==other.Id && Utc==other.Utc && App==other.App && AppId==other.AppId;
    }
    internal static string Clean(string text)
    {
        return (text??"").Replace('\r',' ').Replace('\n',' ').Replace('\t',' ').Trim();
    }
    internal static Notice From(UserNotification n,bool mask)
    {
        var item=new Notice{Id=n.Id,Utc=n.CreationTime.UtcDateTime,App="Windows",Title="",Body=""};
        try { item.AppId=n.AppInfo.AppUserModelId; }
        catch(Exception) { } // Some senders have no launchable identity.
        try {
            var name=Clean(n.AppInfo.DisplayInfo.DisplayName);
            if(name.Length!=0) item.App=name;
        } catch(Exception) { } // Some desktop senders lack AppInfo.
        if(!mask) {
            try {
                var binding=n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
                if(binding!=null) {
                    var text=binding.GetTextElements().Select(t=>Clean(t.Text)).Where(t=>t!="").ToArray();
                    item.Title=text.FirstOrDefault()??"";
                    item.Body=string.Join("  ",text.Skip(1));
                }
            } catch(Exception) { } // Still show the sender for non-text notifications.
        }
        return item;
    }
}

internal enum FeedStatus { Loading, Ready, Permission, Denied, Failed }

internal sealed class NoticeFeed
{
    internal FeedStatus Status;
    internal Notice[] Items=new Notice[0];
    internal NoticeFeed(FeedStatus status,params Notice[] items)
    {
        Status=status;
        if(status==FeedStatus.Ready) Items=items.OrderByDescending(t=>t.Utc).ToArray();
    }
    internal static NoticeFeed Read(bool mask)
    {
        try {
            var listener=UserNotificationListener.Current;
            var access=listener.GetAccessStatus();
            if(access!=UserNotificationListenerAccessStatus.Allowed)
                return new NoticeFeed(access==UserNotificationListenerAccessStatus.Denied?FeedStatus.Denied:FeedStatus.Permission);
            var op=listener.GetNotificationsAsync(NotificationKinds.Toast);
            try {
                for(int i=0;op.Status==AsyncStatus.Started;i++) {
                    if(i>=200) { op.Cancel(); return new NoticeFeed(FeedStatus.Failed); }
                    Thread.Sleep(25);
                }
                var list=new List<Notice>();
                foreach(var n in op.GetResults()) {
                    try { list.Add(Notice.From(n,mask)); }
                    catch(Exception) { } // An entry can disappear while being read.
                }
                return new NoticeFeed(FeedStatus.Ready,list.ToArray());
            } finally { if(op.Status!=AsyncStatus.Started) op.Close(); }
        } catch(Exception) { return new NoticeFeed(FeedStatus.Failed); }
    }
}

internal sealed class NotificationCard
{
    internal Func<string,bool> Launch=NoticeActivation.Open;
    internal Func<Notice,Notice[],bool> ViewCapture=NoticeActivation.OpenCapture;
    internal string OpenError { get; private set; }
    DateTime errorUntil;
    internal bool LaunchFailed { get { return errorUntil!=DateTime.MinValue; } }
    void Activate(Notice item)
    {
        bool capture=item.AppId==NoticeActivation.SnippingTool;
        bool ok=capture?ViewCapture(item,Feed.Items):Launch(item.AppId);
        OpenError=capture?"해당 캡처 파일을 찾지 못했어요":"보낸 앱을 열 수 없어요";
        errorUntil=ok?DateTime.MinValue:DateTime.UtcNow.AddSeconds(2.5);
    }
    internal NoticeFeed Feed=new NoticeFeed(FeedStatus.Loading);
    internal Notice Detail;
    internal int First,DetailOffset,DetailLimit;
    internal int Page;
    internal void Clamp(CardLayout l)
    {
        int n=Capacity(l);
        First=Math.Min(First,Math.Max(0,Feed.Items.Length-n));
        Page=First==0?0:(First+n-1)/n;
    }
    internal void Scroll(int steps,CardLayout l)
    {
        if(Detail!=null) DetailOffset=Math.Max(0,Math.Min(DetailLimit,DetailOffset+steps*46));
        else {
            First=Math.Max(0,First+steps);
            Clamp(l);
        }
    }
    internal bool Mask;
    Task<NoticeFeed> pending;
    IAsyncOperation<UserNotificationListenerAccessStatus> request;
    DateTime next;
    internal bool Fast { get { return LaunchFailed || request!=null || (pending!=null && Feed.Status==FeedStatus.Loading); } }

    internal void Reset()
    {
        errorUntil=DateTime.MinValue;
        if(pending==null && Feed.Status==FeedStatus.Loading && next==DateTime.MinValue) return;
        pending=null;
        next=DateTime.MinValue;
        First=Page=DetailLimit=DetailOffset=0;
        Detail=null;
        Feed=new NoticeFeed(FeedStatus.Loading);
    }
    internal void ToggleMask() { Mask=!Mask; Reset(); }
    internal bool Apply(NoticeFeed feed)
    {
        var old=Feed.Items;
        var items=feed.Items;
        if(Feed.Status==feed.Status && old.Length==items.Length &&
            old.Zip(items,(a,b)=>a.Matches(b) && a.Title==b.Title && a.Body==b.Body).All(x=>x)) return false;
        if(Detail!=null) Detail=items.FirstOrDefault(t=>t.Matches(Detail));
        if(old.Length==0 || items.Length==0 || !old[0].Matches(items[0])) First=Page=0;
        if(Detail==null) DetailLimit=DetailOffset=0;
        Feed=feed;
        return true;
    }
    internal bool Poll()
    {
        bool changed=false;
        if(request!=null) {
            try {
                if(request.Status==AsyncStatus.Started) return false;
                request.GetResults();
                request.Close();
            } catch(Exception) { }
            request=null;
            next=DateTime.MinValue;
        }
        if(pending!=null && pending.IsCompleted) {
            changed=Apply(pending.Status==TaskStatus.RanToCompletion ? pending.Result : new NoticeFeed(FeedStatus.Failed));
            pending=null;
        }
        DateTime now=DateTime.UtcNow;
        if(LaunchFailed && now>=errorUntil) { errorUntil=DateTime.MinValue; changed=true; }
        if(pending==null && now>=next) {
            bool mask=Mask;
            pending=Task.Run(()=>NoticeFeed.Read(mask));
            next=now.AddSeconds(Feed.Status==FeedStatus.Ready || Feed.Status==FeedStatus.Loading?3:15);
        }
        return changed;
    }
    internal static int Capacity(CardLayout l) { return Math.Max(1,(int)((l.H-64)/79)); }
    internal static float Row(CardLayout l) { return Math.Min(96,(l.H-64)/Capacity(l)); }
    internal int Pages(CardLayout l)
    {
        int n=Capacity(l);
        return Math.Max(1,(Feed.Items.Length+n-1)/n);
    }
    internal void Click(Point p,CardLayout l)
    {
        if(LaunchFailed && p.Y>=54) { errorUntil=DateTime.MinValue; return; }
        errorUntil=DateTime.MinValue;
        if(p.Y<54) {
            if(p.X>=l.W-102) {
                if(Detail!=null && !Mask) Activate(Detail);
                else OpenCenter();
                return;
            }
            if(p.X>=l.W-144) { ToggleMask(); return; }
            if(Detail!=null) { Detail=null; return; }
            if(p.X>=l.W-182) Scroll(Capacity(l),l);
            else if(p.X>=l.W-226 && p.X<l.W-190) Scroll(-Capacity(l),l);
            return;
        }
        if(Detail!=null) { if(!Mask) Activate(Detail); return; }
        switch(Feed.Status) {
            case FeedStatus.Permission:
                Reset();
                try { request=UserNotificationListener.Current.RequestAccessAsync(); }
                catch(Exception) { Feed=new NoticeFeed(FeedStatus.Failed); }
                return;
            case FeedStatus.Denied:
                Process.Start(new ProcessStartInfo("ms-settings:privacy-notifications"){UseShellExecute=true});
                next=DateTime.MinValue;
                return;
            case FeedStatus.Failed: Reset(); return;
            case FeedStatus.Ready:
                int row=(int)((p.Y-54)/Row(l)), index=First+row;
                DetailOffset=DetailLimit=0;
                if(!Mask && row<Capacity(l) && index<Feed.Items.Length) {
                    var selected=Feed.Items[index];
                    if(p.X>=l.W-61) Detail=selected;
                    else Activate(selected);
                }
                return;
        }
    }

    // Only the explicit Windows notification center button and menu use Win+N.
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct Input {
        [FieldOffset(0)] internal uint Kind;
        [FieldOffset(8)] internal ushort Key;
        [FieldOffset(12)] internal uint Flags;
        internal static Input Press(ushort key,bool up) { return new Input{Kind=1,Key=key,Flags=up?2u:0u}; }
    }
    [DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] input,int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    internal static void OpenCenter()
    {
        foreach(int key in new[]{16,17,18,91,92,78})
            if(GetAsyncKeyState(key)<0) return;
        var keys=new[]{Input.Press(91,false),Input.Press(78,false),Input.Press(78,true),Input.Press(91,true)};
        if(SendInput(4,keys,Marshal.SizeOf(typeof(Input)))!=4)
            throw new InvalidOperationException("Windows 키와 N을 함께 눌러 알림 센터를 열어 주세요.");
    }
}
