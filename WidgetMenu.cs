using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class WidgetMenu : ContextMenuStrip
{
    internal sealed class Title {internal Color Tint;}
    readonly Font label=new Font("Malgun Gothic",10);
    readonly Font heading=new Font("Malgun Gothic",11,FontStyle.Bold);
    internal void Heading(string text,Color tint)
    {
        Items.Add(new ToolStripMenuItem(text){Enabled=false,Tag=new Title{Tint=tint},Font=heading});
    }
    internal void Style(bool dark)
    {
        Configure(this,new MenuInk(dark));
    }
    void Configure(ToolStripDropDownMenu list,MenuInk ink)
    {
        list.SuspendLayout();
        list.Font=label;
        list.Renderer=ink;
        list.BackColor=ink.Paper;
        list.ShowImageMargin=false;
        list.ShowCheckMargin=false;
        list.Padding=new Padding(1,6,1,6);
        int width=list==this?254:196;
        list.SizeChanged-=ClipCorners;
        list.SizeChanged+=ClipCorners;
        foreach(ToolStripItem row in list.Items) {
            var item=row as ToolStripMenuItem;
            if(item==null) continue;
            item.Padding=new Padding(0,7,0,7);
            int required=TextRenderer.MeasureText(item.Text,item.Font).Width+(item.Tag is Size?172:item.HasDropDownItems?85:66);
            width=Math.Max(width,Math.Min(512,required));
            item.ForeColor=item.ForeColor==Color.Firebrick?Color.Firebrick:ink.Text;
            if(item.HasDropDownItems) Configure((ToolStripDropDownMenu)item.DropDown,ink);
        }
        list.MinimumSize=new Size(width,0);
        list.Opened-=FitRows;
        list.Opened+=FitRows;
        list.ResumeLayout(true);
        ClipCorners(list,EventArgs.Empty);
    }
    // WinForms positions the flyout at the row edge, even when the menu has a minimum width.
    static void FitRows(object sender,EventArgs e)
    {
        var list=(ToolStripDropDownMenu)sender;
        foreach(ToolStripItem item in list.Items) {
            if(!(item is ToolStripMenuItem)) continue;
            int extra=list.ClientSize.Width-item.Width;
            if(extra==0 || item.Width==0) continue;
            int padding=Math.Max(0,item.Padding.Right+extra);
            if(padding!=item.Padding.Right) item.Padding=new Padding(0,7,padding,7);
        }
        list.PerformLayout();
    }
    static void ClipCorners(object sender,EventArgs e)
    {
        var menu=(ToolStripDropDownMenu)sender;
        if(menu.Width<10 || menu.Height<10) return;
        using(var shape=Cards.Rounded(0,0,menu.Width,menu.Height,14))
            menu.Region=new Region(shape);
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if(disposing) {label.Dispose();heading.Dispose();}
    }
}

internal sealed class MenuInk : ToolStripRenderer
{
    readonly WidgetPalette colors;
    internal Color Paper {get{return colors.Paper;}}
    internal Color Text {get{return colors.Text;}}
    internal MenuInk(bool dark){ colors=new WidgetPalette(dark); }
    static string Glyph(string text)
    {
        switch(text) {
            case "새 문구 등록": case "새 메모": case "새 스티커 메모": case "오늘 할 일 추가": case "습관 추가":return "\uE710";
            case "메모 색상":return "\uE790";
            case "메모 내용 지우기…":return "\uE75C";
            case "크기 조절":return "\uE740";
            case "위치와 크기 잠금":case "전체 배치 잠금":return "\uE72E";
            case "이 위젯 숨기기":case "알림 내용 가리기":return "\uED1A";
            case "달달 설정":case "Bluetooth 설정 열기":return "\uE713";
            case "위젯 표시":case "표시할 기기":return "\uE8A9";
            case "모니터에 정렬":return "\uE7F4";
            case "어두운 테마":return "\uE708";
            case "달달 종료":return "\uE7E8";
            case "기본 배치 복원":case "이번 달로 돌아가기":case "이번 주로 돌아가기":return "\uE72C";
            case "격자에 맞추기":return "\uE80A";
            case "Windows 로그인 시 시작":return "\uE768";
            case "월별 잔디":case "연간 잔디":case "출퇴근 기록 보기":return "\uE787";
            case "할 일 수정":case "문구 수정":return "\uE70F";
            case "문구 복사":return "\uE8C8";
            default:return text.Contains("삭제")?"\uE74D":"";
        }
    }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {e.Graphics.Clear(Paper);}
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=Cards.Rounded(.5f,.5f,e.ToolStrip.Width-1,e.ToolStrip.Height-1,14))
        using(var pen=new Pen(colors.Line))g.DrawPath(pen,p);
    }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using(var pen=new Pen(colors.Line)) e.Graphics.DrawLine(pen,15,e.Item.Height/2,e.Item.Width-15,e.Item.Height/2);
    }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var item=(ToolStripMenuItem)e.Item;
        var title=item.Tag as WidgetMenu.Title;
        var g=e.Graphics;
        int w=Math.Min(item.Width,item.Owner.ClientSize.Width),h=item.Height;
        bool danger=item.ForeColor==Color.Firebrick;
        bool selected=item.Enabled && (item.Selected || item.Pressed);
        Color color=title!=null?Text:!item.Enabled?colors.Muted:danger?colors.Red:selected?colors.Blue:Text;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        if(selected) using(var path=Cards.Rounded(5,1,w-10,h-2,8))
        using(var fill=new SolidBrush(danger?colors.DangerHover:colors.Tint)) g.FillPath(fill,path);
        var flags=TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
        string glyph=item.Checked?"\uE73E":title!=null?"\uECA5":Glyph(item.Text);
        Color symbol=item.Checked || title!=null?colors.Blue:selected || danger?color:colors.Muted;
        if(title!=null && !title.Tint.IsEmpty) {
            using(var p=Cards.Rounded(16,h/2-8,17,17,5))
            using(var b=new SolidBrush(title.Tint))
            using(var pen=new Pen(Color.FromArgb(50,colors.Muted))) {g.FillPath(b,p);g.DrawPath(pen,p);}
        } else if(glyph.Length!=0) {
            using(var icon=new Font("Segoe MDL2 Assets",15,FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,glyph,icon,new Rectangle(11,0,26,h),symbol,flags|TextFormatFlags.HorizontalCenter);
        }
        int tail=item.HasDropDownItems?36:17;
        if(item.Tag is Size) {
            Size size=(Size)item.Tag;
            string info=size.Width+" × "+size.Height;
            using(var font=new Font("Segoe UI",9))
                TextRenderer.DrawText(g,info,font,new Rectangle(w-118,0,81,h),colors.Muted,flags|TextFormatFlags.Right);
            tail=120;
        }
        TextRenderer.DrawText(g,item.Text.Replace("&&","&"),item.Font,new Rectangle(45,0,Math.Max(1,w-45-tail),h),color,flags);
        if(item.HasDropDownItems) using(var pen=new Pen(selected?color:colors.Muted,1.45f)) {
            int x=w-23,y=h/2;
            g.DrawLines(pen,new[]{new Point(x,y-4),new Point(x+4,y),new Point(x,y+4)});
        }
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){}
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        if(e.Direction==ArrowDirection.Up || e.Direction==ArrowDirection.Down) base.OnRenderArrow(e);
    }
}
