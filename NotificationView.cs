using System;
using System.Drawing;
using System.Drawing.Drawing2D;

internal sealed partial class Cards
{
    void NoticeText(string text,float x,float y,float w,float height,float px,Color color,bool bold=false,bool wrap=false)
    {
        using(var font=new Font("Malgun Gothic",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))
        using(var f=new StringFormat {
            FormatFlags=wrap?StringFormatFlags.LineLimit:StringFormatFlags.NoWrap,
            Trimming=StringTrimming.EllipsisCharacter,
            LineAlignment=wrap?StringAlignment.Near:StringAlignment.Center
        }) g.DrawString(text,font,brush,new RectangleF(x,y,w,height),f);
    }
    static string NoticeTime(DateTime utc,DateTime now)
    {
        var time=CalendarData.Seoul(utc);
        if(time.Date==now.Date) return time.ToString("HH:mm");
        if(time.Date==now.Date.AddDays(-1)) return "어제 "+time.ToString("HH:mm");
        return time.ToString("M/d HH:mm");
    }
    void NoticeEye(float x,float y,Color color,bool mask)
    {
        using(var pen=new Pen(color,1.7f){StartCap=LineCap.Round,EndCap=LineCap.Round}) {
            g.DrawBezier(pen,x-10,y,x-5,y-9,x+5,y-9,x+10,y);
            g.DrawBezier(pen,x-10,y,x-5,y+9,x+5,y+9,x+10,y);
            g.DrawEllipse(pen,x-2.8f,y-2.8f,5.6f,5.6f);
            if(mask) g.DrawLine(pen,x-9,y-9,x+9,y+9);
        }
    }
    void Notices(NotificationCard card,DateTime now,bool hover)
    {
        if(card==null) card=new NotificationCard();
        var feed=card.Feed;
        var detail=card.Mask?null:card.Detail;
        Color accent=dark?Color.FromArgb(143,181,255):Blue;
        Color tint=dark?Color.FromArgb(44,59,88):Color.FromArgb(231,238,255);
        int pages=card.Pages(layout);
        card.Clamp(layout);
        if(detail!=null) {
            Area(17,16,122,32,"알림 목록으로 돌아가기");
            Label("‹",29,40,24,accent);
            Heading("알림 목록",46,32,accent);
        } else {
            Heading("알림 센터",24,32,Fg);
            if(pages>1) {
                if(card.First>0) IconArea(W-208,32,"이전 알림");
                if(card.First+NotificationCard.Capacity(layout)<feed.Items.Length) IconArea(W-164,32,"다음 알림");
                Label("‹",W-208,39,23,card.Page>0?Fg:Sub);
                Label("›",W-164,39,23,card.First+NotificationCard.Capacity(layout)<feed.Items.Length?Fg:Sub);
                Label((card.First+1)+"–"+(card.First+NotificationCard.Capacity(layout)),W-186,37,11,Sub,true);
            }
        }
        IconArea(W-123,32,card.Mask?"알림 내용 표시":"알림 내용 가리기");
        NoticeEye(W-123,32,card.Mask?accent:Sub,card.Mask);
        Rect(W-99,16,79,32,15,tint);
        Area(W-99,16,79,32,detail==null?"Windows 알림 센터 열기":"알림 열기");
        string headerAction=detail==null?"센터":detail.AppId==NoticeActivation.SnippingTool?"사진":"앱 열기";
        Ko(headerAction,W-71,37,13,accent,true);
        Label("↗",W-43,37,15,accent,false,StringAlignment.Center,"Segoe UI Symbol");
        if(card.LaunchFailed) {
            Ko(card.OpenError,W/2,H/2+23,15,Sub);
            return;
        }
        if(feed.Items.Length==0) {
            string text="새 알림이 없어요",action=null;
            switch(feed.Status) {
                case FeedStatus.Loading: text="알림을 확인하는 중이에요"; break;
                case FeedStatus.Permission: text="알림을 보려면 읽기 권한이 필요해요"; action="액세스 요청"; break;
                case FeedStatus.Denied: text="Windows에서 알림 접근이 꺼져 있어요"; action="설정 열기"; break;
                case FeedStatus.Failed: text="알림을 불러오지 못했어요"; action="다시 시도"; break;
            }
            Ko(text,W/2,H/2+(action==null?24:5),15,Sub);
            if(action!=null) {
                Rect(W/2-62,H/2+19,124,32,14,tint);
                Area(W/2-62,H/2+19,124,32,action);
                Ko(action,W/2,H/2+40,14,accent,true);
            }
            return;
        }
        float row=NotificationCard.Row(layout);
        int capacity=NotificationCard.Capacity(layout);
        if(hover && detail==null && feed.Items.Length>capacity)
            Thumb(55,H-75,(float)capacity/feed.Items.Length,(float)card.First/(feed.Items.Length-capacity),Sub);
        for(int j=0;j<(detail==null?capacity:1);j++) {
            int i=card.First+j;
            if(i>=feed.Items.Length) break;
            var n=detail??feed.Items[i];
            float y=54+j*row;
            if(j>0) Rect(24,y,W-48,1,.5f,Soft);
            if(detail==null && !card.Mask) Area(15,y+1,W-76,row-2,"알림 열기");
            if(detail==null) y+=(row-79)/2;
            bool compact=card.Mask || n.Body.Length==0;
            if(compact && detail==null) y+=9;
            Rect(25,y+14,7,7,3.5f,accent);
            NoticeText(n.App,38,y+5,W-158,23,13,Sub,true);
            Ko(NoticeTime(n.Utc,now),W-24,y+22,12,Sub,false,StringAlignment.Far);
            string title=card.Mask?"내용이 가려졌어요":n.Title.Length==0?"새 알림":n.Title;
            if(detail!=null) {
                float available=H-y-45, width=W-44;
                using(var headline=new Font("Malgun Gothic",17,FontStyle.Bold,GraphicsUnit.Pixel))
                using(var body=new Font("Malgun Gothic",layout.Body,GraphicsUnit.Pixel)) {
                    float a=g.MeasureString(title,headline,(int)width).Height+3;
                    float b=n.Body.Length==0?0:g.MeasureString(n.Body,body,(int)width).Height+4;
                    card.DetailLimit=Math.Max(0,(int)Math.Ceiling(a+b-available));
                    card.DetailOffset=Math.Min(card.DetailLimit,card.DetailOffset);
                    var state=g.Save();
                    g.SetClip(new RectangleF(22,y+29,width,available));
                    NoticeText(title,22,y+29-card.DetailOffset,width,a,17,Fg,true,true);
                    if(b>0) NoticeText(n.Body,22,y+29+a-card.DetailOffset,width,b,layout.Body,Sub,false,true);
                    g.Restore(state);
                    if(hover && card.DetailLimit>0)
                        Thumb(y+29,available,available/(a+b),(float)card.DetailOffset/card.DetailLimit,Sub);
                }
            } else {
                float lineWidth=card.Mask?W-44:W-85;
                NoticeText(title,22,y+27,lineWidth,23,layout.Body,card.Mask?Sub:Fg,!card.Mask);
                if(!compact) NoticeText(n.Body,22,y+50,lineWidth,22,layout.Body*.93f,Sub);
                if(!card.Mask) {
                    float cy=y+(compact?39:49);
                    Rect(W-56,cy-13,34,26,10,tint);
                    Area(W-56,cy-13,34,26,"알림 자세히 보기");
                    for(int k=-1;k<=1;k++) Rect(W-40.5f+6*k,cy-1.5f,3,3,1.5f,accent);
                }
            }
        }
    }
}
