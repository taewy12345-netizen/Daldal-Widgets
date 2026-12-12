using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

internal sealed partial class Cards
{
    static readonly Color Paper = Color.FromArgb(251,251,253), Gray = Color.FromArgb(230,230,234),
        Ink = Color.FromArgb(17,17,20), Muted = Color.FromArgb(101,101,114),
        Red = Color.FromArgb(193,18,36), Holiday = Color.FromArgb(176,26,48), Blue = Color.FromArgb(15,72,197);
    readonly Graphics g;
    readonly bool dark;
    Color Bg { get { return dark ? Color.FromArgb(30,31,36) : Paper; } }
    Color Soft { get { return dark ? Color.FromArgb(53,54,62) : Gray; } }
    Color Fg { get { return dark ? Paper : Ink; } }
    Color Sub { get { return dark ? Color.FromArgb(190,191,203) : Muted; } }
    Cards(Graphics graphics, bool night) { g = graphics; dark = night; }

    internal static Size Dimensions(int index, int percent)
    {
        if(index>=8) return new Size((int)Math.Round(264*percent/100.0),(int)Math.Round(238*percent/100.0));
        return new Size((int)Math.Round(394 * percent / 100.0),
            (int)Math.Round((index == 0 ? 394 : (index == 6 || index == 7) ? 322 : 190) * percent / 100.0));
    }
    internal static Bitmap Render(int index, DateTime utc, DateTime month, int percent, bool dark, bool military)
    {
        return Render(index,utc,month,Dimensions(index,percent),dark,military,null,null);
    }
    CardLayout layout;
    float W { get { return layout.W; } }
    float H { get { return layout.H; } }
    internal static Bitmap Render(int index, DateTime utc, DateTime month, Size size, bool dark, bool military,
                                  BluetoothCard devices, HabitBook habits, Attendance attendance=null, TodoBook todo=null, NotificationCard notices=null, Sticky memo=null, bool hover=false, QuickCopy copies=null, WidgetButtons buttons=null)
    {
        var metrics=new CardLayout(index,size,copies!=null);
        if(buttons!=null) buttons.Begin(metrics);
        Bitmap bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        using(Graphics graphics=Graphics.FromImage(bitmap)) {
            graphics.SmoothingMode=SmoothingMode.AntiAlias;
            graphics.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            graphics.ScaleTransform(metrics.Scale,metrics.Scale);
            var canvas=new Cards(graphics,dark){layout=metrics,buttons=buttons};
            DateTime seoul=CalendarData.Seoul(utc);
            if(index>=8 && memo==null && copies==null) memo=new Sticky(null);
            if(index!=1) canvas.Rect(0,0,canvas.W,canvas.H,28,memo!=null?memo.Paper(dark):canvas.Bg);
            switch(index) {
                case 0:canvas.Calendar(month,seoul.Date);break;
                case 1:canvas.Clocks(utc,seoul,CalendarData.London(utc),military);break;
                case 2:canvas.Progress(seoul);break;
                case 3:canvas.DeviceList(devices);break;
                case 4:canvas.HabitList(habits,seoul.Date);break;
                case 5:canvas.WorkTimes(attendance,seoul);break;
                case 6:canvas.TodoList(todo,seoul.Date);break;
                case 7:canvas.Notices(notices,seoul,hover);break;
                default:
                    if(copies!=null) canvas.CopyList(copies,hover);
                    else canvas.Memo(memo,hover);
                    break;
            }
        }
        return bitmap;
    }

    internal static GraphicsPath Rounded(float x,float y,float w,float h,float r)
    {
        GraphicsPath path = new GraphicsPath();
        float d = Math.Min(Math.Min(w,h),r*2);
        path.AddArc(x,y,d,d,180,90);
        path.AddArc(x+w-d,y,d,d,270,90);
        path.AddArc(x+w-d,y+h-d,d,d,0,90);
        path.AddArc(x,y+h-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }
    void Rect(float x,float y,float w,float h,float r,Color color)
    {
        if (w < .1f) return;
        using (var path = Rounded(x,y,w,h,r))
        using (var brush = new SolidBrush(color)) g.FillPath(brush,path);
    }
    // Position every label from its baseline. This keeps Korean and Latin text aligned.
    void Label(string value,float x,float baseline,float px,Color c,bool bold = false,
        StringAlignment align = StringAlignment.Center, string family = "Segoe UI")
    {
        using (var font = new Font(family,px,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel))
        using (var face = font.FontFamily)
        using (var brush = new SolidBrush(c))
        using (var format = (StringFormat)StringFormat.GenericTypographic.Clone()) {
            format.Alignment = align;
            float ascent = px * face.GetCellAscent(font.Style) / face.GetEmHeight(font.Style);
            PointF origin = new PointF(x,baseline-ascent);
            g.DrawString(value,font,brush,origin,format);
            if (px==20 && !bold) {
                using (var weight=new SolidBrush(Color.FromArgb(104,c))) g.DrawString(value,font,weight,origin,format);
            }
        }
    }
    void Ko(string value,float x,float baseline,float px,Color c,bool bold = false,
        StringAlignment align = StringAlignment.Center)
    {
        Label(value,x,baseline,px,c,bold,align,"Malgun Gothic");
    }
    void Calendar(DateTime first, DateTime today)
    {
        Ko(first.Year + "년 " + first.Month + "월",W/2,48,24,Fg,true);
        Area(18,18,40,40,"이전 달");
        Area(W-58,18,40,40,"다음 달");
        Area(W/2-83,18,166,40,"이번 달로 돌아가기");
        Label("‹",38,48,24,Fg);
        Label("›",W-38,48,24,Fg);
        Color sun = dark ? Color.FromArgb(255,122,137) : Red;
        Color sat = dark ? Color.FromArgb(123,174,255) : Blue;
        float step = (W-38) / 7f;
        for (int i=0;i<7;i++)
            Ko("일월화수목금토"[i].ToString(),19+(i+.5f)*step,81,15,i==0 ? sun : i==6 ? sat : Sub);
        float row = (H-106) / CalendarData.Rows(first);
        var holidays = CalendarData.Holidays(first.Year);
        int n = DateTime.DaysInMonth(first.Year,first.Month);
        for (int d=1;d<=n;d++) {
            DateTime date = first.AddDays(d-1);
            int pos = (int)first.DayOfWeek + d-1, col = pos%7;
            float x = 19+(col+.5f)*step, y = 91 + (pos/7 + .5f)*row;
            bool holiday = holidays.Contains(date);
            if (date == today) Rect(x-step/2+2,y-row/2+2,step-4,row-4,12,Soft);
            Color color = holiday ? (dark ? sun : Holiday) : col == 0 ? sun : col == 6 ? sat : Fg;
            Label(d.ToString(),x,y+7.5f,20,color,holiday);
        }
    }
    void SunMoon(float x,float y,bool day)
    {
        if(day) {
            Color gold=Color.FromArgb(242,151,12);
            Rect(x-5.8f,y-5.8f,11.6f,11.6f,6,gold);
            using(var ray=new Pen(gold,1.9f){StartCap=LineCap.Round,EndCap=LineCap.Round}) {
                for(int i=0;i<8;i++) {
                    float dx=(float)Math.Cos(i*Math.PI/4),dy=(float)Math.Sin(i*Math.PI/4);
                    g.DrawLine(ray,x+8.3f*dx,y+8.3f*dy,x+10.5f*dx,y+10.5f*dy);
                }
            }
        } else {
            using(var moon=new GraphicsPath())
            using(var light=new SolidBrush(Color.FromArgb(255,231,168))) {
                moon.AddBezier(x-1,y-9,x-14,y-6,x-10,y+10,x+1,y+9);
                moon.AddBezier(x+1,y+9,x+5,y+9,x+8,y+6,x+9,y+3);
                moon.AddBezier(x+9,y+3,x+1,y+5,x-4,y-3,x-1,y-9);
                g.FillPath(light,moon);
                g.FillPolygon(light,new[]{new PointF(x+6,y-10),new PointF(x+7,y-7),new PointF(x+10,y-6),
                    new PointF(x+7,y-5),new PointF(x+6,y-2),new PointF(x+5,y-5),new PointF(x+2,y-6),new PointF(x+5,y-7)});
            }
        }
    }
    void Clocks(DateTime utc, DateTime seoul, DateTime london, bool military)
    {
        bool east=CalendarData.Daylight(utc,true),west=CalendarData.Daylight(utc,false);
        float w=layout.Vertical?W:W/2, h=layout.Vertical?H/2:H;
        using(var outline=Rounded(0,0,W,H,28)) {
            for(int i=0;i<2;i++) {
                bool day=i==0?east:west;
                DateTime local=i==0?seoul:london;
                float left=layout.Vertical?0:i*w, top=layout.Vertical?i*h:0;
                float x=left+w/2, y=top+h/2;
                Color start=day?(dark?Color.FromArgb(191,211,233):Color.FromArgb(222,239,255)):
                    (dark?Color.FromArgb(19,25,44):Color.FromArgb(31,43,74));
                Color end=day?(dark?Color.FromArgb(231,235,237):Color.FromArgb(255,250,236)):
                    (dark?Color.FromArgb(36,42,64):Color.FromArgb(49,59,92));
                Color ink=day?Color.FromArgb(22,34,53):Paper;
                Color sub=day?Color.FromArgb(72,87,106):Color.FromArgb(205,215,240);
                var state=g.Save();
                g.SetClip(new RectangleF(left,top,w,h));
                using(var sky=new LinearGradientBrush(new PointF(0,top-1),new PointF(0,top+h+1),start,end))
                    g.FillPath(sky,outline);
                g.Restore(state);
                SunMoon(x-20,y-39,day);
                Ko(i==0?"서울":"런던",x+14,y-33,17,ink,true);
                string time=local.ToString(military?"HH:mm":"h:mm",CultureInfo.InvariantCulture);
                if(!military) Ko(local.Hour<12?"오전":"오후",x-(time.Length==4?34:46),y+16,12,sub,false,StringAlignment.Far);
                Label(time,x+(military?0:14),y+17,40,ink,true);
                string zone=i==0?"현재 시간대":((int)(london-seoul).TotalHours).ToString("+0;-0;0")+"시간";
                Ko((day?"낮":"밤")+"  ·  "+zone,x,y+46,13,sub);
            }
        }
        if(east==west) {
            Color line=Color.FromArgb(52,east?Ink:Paper);
            if(layout.Vertical) Rect(22,h-.5f,W-44,1,.5f,line);
            else Rect(w-.5f,22,1,H-44,.5f,line);
        }
    }
    void Progress(DateTime local)
    {
        string[] names = {local.Year + "년", local.Month+"월", "오늘"};
        double[] values = CalendarData.Progress(local);
        for (int i=0;i<3;i++) {
            float y = 20 + (i+.5f)*(H-54)/3;
            Ko(names[i],26,y,13,Fg,true,StringAlignment.Near);
            Label(Math.Round(values[i]*100,MidpointRounding.AwayFromZero)+"%",W-26,y,12,Sub,false,StringAlignment.Far);
            Rect(26,y+8.5f,W-52,8,4,Soft);
            Rect(26,y+8.5f,(float)((W-52)*values[i]),8,4,Fg);
        }
    }
}
