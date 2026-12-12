using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed partial class WidgetApp
{
    readonly QuickCopy copies=new QuickCopy(Path.Combine(Folder,"quick-copy.dat"));
    readonly Timer clickDelay=new Timer { Interval=SystemInformation.DoubleClickTime };
    readonly Timer clearCopy=new Timer { Interval=1350 };
    int copyIndex=-1;
    CopyEntry pendingCopy,dragCopy;
    bool secondClick;

    int RegisterCopy()
    {
        copyIndex=RegisterExtra("빠른 복사");
        clickDelay.Tick+=(s,e)=>{
            var entry=pendingCopy;
            CancelCopy();
            if(entry!=null && !hidden[copyIndex]) SendCopy(entry);
        };
        clearCopy.Tick+=(s,e)=>{
            clearCopy.Stop();
            copies.Copied=null;
            RedrawCard(copyIndex);
        };
        return copyIndex;
    }
    CardLayout CopyLayout { get { return new CardLayout(copyIndex,dimensions[copyIndex],true); } }
    void CancelCopy()
    {
        clickDelay.Stop();
        pendingCopy=null;
    }
    void SendCopy(CopyEntry entry)
    {
        try {
            copies.Copy(entry,Clipboard.SetText);
            clearCopy.Stop();
            clearCopy.Start();
            RedrawCard(copyIndex);
        } catch(Exception) {
            MessageBox.Show("클립보드에 복사하지 못했어요. 잠시 후 다시 시도해 주세요.","빠른 복사");
        }
    }
    bool StartCopyDrag(int index,Point click)
    {
        secondClick=false;
        if(index!=copyIndex || Edge(index,click)!=Border.None) { CancelCopy(); return false; }
        var l=CopyLayout;
        Point p=l.Local(click);
        dragCopy=copies.Hit(p,l);
        secondClick=dragCopy!=null && dragCopy==pendingCopy && p.X<l.W-56;
        CancelCopy();
        return dragCopy!=null;
    }
    void DragCopy(Point cursor)
    {
        var l=CopyLayout;
        var hit=copies.Hit(l.Local(new Point(cursor.X-pos[copyIndex].X,cursor.Y-pos[copyIndex].Y)),l);
        if(hit==dragCopy) hit=null;
        if(copies.Highlight!=hit) { copies.Highlight=hit; RedrawCard(copyIndex); }
    }
    void FinishCopyDrag(bool cancel)
    {
        var source=dragCopy;
        var target=copies.Highlight;
        dragCopy=copies.Highlight=null;
        if(target==null) return;
        try { if(!cancel) copies.Move(source,target); }
        catch(Exception ex) { MessageBox.Show(ex.Message,"빠른 복사 저장 오류"); }
        RedrawCard(copyIndex);
    }
    void CopyClick(Point point)
    {
        if(Edge(copyIndex,point)!=Border.None) return;
        var l=CopyLayout;
        var p=l.Local(point);
        if(QuickCopy.AddHit(p,l) || (copies.Count==0 && QuickCopy.StartButton(l).Contains(p))) {
            EditCopy(null);
            return;
        }
        if(copies.Count>QuickCopy.Capacity(l) && p.Y>=10 && p.Y<50 && p.X>=l.W-133 && p.X<l.W-59) {
            Wheel(copyIndex,p.X<l.W-96?-1:1);
            return;
        }
        var item=copies.Hit(p,l);
        if(item==null) return;
        if(secondClick) { EditCopy(item); return; }
        // The icon acts immediately. Wait on a label click so editing never overwrites the clipboard.
        if(p.X>=l.W-56) { SendCopy(item); return; }
        pendingCopy=item;
        clickDelay.Start();
    }
    void CopyMenu(Point screen)
    {
        var l=CopyLayout;
        var item=copies.Hit(l.Local(new Point(screen.X-pos[copyIndex].X,screen.Y-pos[copyIndex].Y)),l);
        if(item!=null) {
            menu.Items.Add(Item("문구 복사",()=>SendCopy(item)));
            menu.Items.Add(Item("문구 수정",()=>EditCopy(item)));
            menu.Items.Add(Item("문구 삭제…",()=>{
                if(ConfirmDialog.Ask("문구를 삭제할까요?",item.Name,"빠른 복사에서 이 문구가 사라져요.","삭제",dark))
                    copies.Remove(item,l);
            }));
        }
        menu.Items.Add(Item("새 문구 등록",()=>EditCopy(null)));
    }
    void EditCopy(CopyEntry item)
    {
        if(copies.Error) {
            MessageBox.Show("저장한 문구를 읽지 못해 원본 파일을 보존했습니다.","빠른 복사");
            return;
        }
        using(var form=new WidgetDialog(item==null?"문구 등록":"문구 수정","\uE8C8",dark,430,388)) {
            var name=form.Field("위젯에 표시할 이름",65,44,item==null?"":item.Name,120);
            var body=form.Field("복사할 내용",145,153,item==null?"":item.Text,0,true);
            var cancel=form.ButtonAt("취소",231,325,82,DialogResult.Cancel);
            var save=form.ButtonAt("저장",321,325,86,DialogResult.None,"primary");
            form.Controls.Add(new Label{Text="Ctrl + Enter로 저장",Left=21,Top=335,AutoSize=true,ForeColor=form.Colors.Muted});
            form.CancelButton=cancel;
            EventHandler validate=(s,e)=>save.Enabled=!string.IsNullOrWhiteSpace(name.Text) && !string.IsNullOrWhiteSpace(body.Text);
            name.TextChanged+=validate;
            body.TextChanged+=validate;
            validate(null,EventArgs.Empty);
            save.Click+=(s,e)=>{
                try {
                    copies.Write(item,new CopyEntry(name.Text,body.Text),CopyLayout);
                    form.DialogResult=DialogResult.OK;
                } catch(Exception ex) { MessageBox.Show(form,ex.Message,"빠른 복사 저장 오류"); }
            };
            form.KeyPreview=true;
            form.KeyDown+=(s,e)=>{
                if(e.KeyCode!=Keys.Enter) return;
                if(e.Control) { e.SuppressKeyPress=true; save.PerformClick(); }
                else if(name.Focused) { e.SuppressKeyPress=true; body.Focus(); }
            };
            form.Shown+=(s,e)=>{ DesktopCard.SetForegroundWindow(form.Handle); name.Focus(); name.SelectAll(); };
            if(form.ShowDialog()==DialogResult.OK) RedrawCard(copyIndex);
        }
    }
}
