using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class WidgetApp
{
    readonly Dictionary<int,Sticky> notes=new Dictionary<int,Sticky>();
    int editing=-1,hoverCard=-1;
    StickyInput stickyInput;

    int RegisterSticky(int number=1)
    {
        if(number<1 || notes.Values.Any(n=>n.Number==number)) throw new InvalidDataException("메모 번호 중복");
        int i=RegisterExtra("스티커 메모"+(number==1?"":" "+number));
        notes.Add(i,new Sticky(Path.Combine(Folder,"memo-"+number+".txt"),number));
        return i;
    }
    int RegisterExtra(string name)
    {
        int i=parts.Length;
        Array.Resize(ref Names,i+1);
        Array.Resize(ref parts,i+1);
        Array.Resize(ref dimensions,i+1);
        Array.Resize(ref pos,i+1);
        Array.Resize(ref locked,i+1);
        Array.Resize(ref hidden,i+1);
        Names[i]=name;
        parts[i]=new DesktopCard(this,i);
        dimensions[i]=Cards.Dimensions(i,100);
        return i;
    }
    void NewSticky(int index)
    {
        int number=1;
        while(notes.Values.Any(n=>n.Number==number) || Sticky.Files(Path.Combine(Folder,"memo-"+number+".txt")).Any(File.Exists))
            number++;
        int i=RegisterSticky(number);
        if(notes.ContainsKey(index)) {
            dimensions[i]=dimensions[index];
            notes[i].Tint=notes[index].Tint;
        } else index=5;
        PlaceNext(i,index);
        if(hidden[i]) MessageBox.Show("빈칸이 부족해 메모를 숨겼어요. 위젯 표시 메뉴에서 꺼낼 수 있어요.","달달");
        Save();
        force=true;
        Refresh();
    }
    void StickyMenu(int i)
    {
        var note=notes[i];
        menu.Items.Add(Item("새 메모",()=>NewSticky(i)));
        var colors=new ToolStripMenuItem("메모 색상");
        for(int k=0;k<Sticky.Colors.Length;k++) {
            int tint=k;
            colors.DropDownItems.Add(Item(Sticky.Colors[k],()=>note.Tint=tint,note.Tint==k));
        }
        menu.Items.Add(colors);
        menu.Items.Add(Item("메모 내용 지우기…",()=>{
            if(ConfirmStickyChange(i,false)) note.Write("");
        }));
        var delete=Item("이 메모 삭제…",()=>ConfirmStickyDelete(i));
        delete.ForeColor=Color.Firebrick;
        menu.Items.Add(delete);
    }
    static void RemoveSlot<T>(ref T[] array,int i)
    {
        Array.Copy(array,i+1,array,i,array.Length-i-1);
        Array.Resize(ref array,array.Length-1);
    }
    void DeleteSticky(int index)
    {
        Sticky target;
        if(!notes.TryGetValue(index,out target) || editing>=0 || before!=null)
            throw new InvalidOperationException("메모 편집이나 이동을 마친 후 다시 시도해 주세요.");
        bool cleaned=target.Delete(()=>WriteLayout(index));
        // Native desktop windows retain their slot number, so recreate only the shifted ones.
        hoverCard=-1;
        for(int k=index;k<parts.Length;k++) parts[k].Dispose();
        notes.Remove(index);
        foreach(int k in notes.Keys.Where(k=>k>index).OrderBy(k=>k).ToArray()) {
            notes[k-1]=notes[k];
            notes.Remove(k);
        }
        if(copyIndex>index) copyIndex--;
        RemoveSlot(ref Names,index);
        RemoveSlot(ref parts,index);
        RemoveSlot(ref dimensions,index);
        RemoveSlot(ref pos,index);
        RemoveSlot(ref locked,index);
        RemoveSlot(ref hidden,index);
        for(int k=index;k<parts.Length;k++) parts[k]=new DesktopCard(this,k);
        force=true;
        Refresh();
        if(!cleaned) MessageBox.Show("메모는 삭제됐지만 일부 임시 파일을 지우지 못했어요.","달달");
    }
    static string MemoSummary(Sticky note)
    {
        if(note.Error) return "내용을 읽을 수 없음";
        var text=note.Text.Trim().Replace('\r',' ').Replace('\n',' ').Replace('\t',' ');
        if(text.Length==0) return "빈 메모";
        return text.Length>75?text.Substring(0,75)+"…":text;
    }
    bool ConfirmStickyChange(int index,bool delete)
    {
        var note=notes[index];
        var bounds=new Rectangle(pos[index],dimensions[index]);
        using(var dialog=new StickyConfirm(bounds,Names[index],MemoSummary(note),note.Paper(dark),delete,dark))
            return dialog.ShowDialog()==DialogResult.Yes && notes.ContainsKey(index) && notes[index]==note;
    }
    void ConfirmStickyDelete(int index)
    {
        if(!ConfirmStickyChange(index,true)) return;
        try { DeleteSticky(index); }
        catch(Exception ex) { MessageBox.Show(ex.Message,"메모 삭제 오류"); }
    }
    void CloseSticky() { if(stickyInput!=null) stickyInput.Close(); }
    internal bool BoldClick(int i,Point hit)
    {
        if(!notes.ContainsKey(i) || Sticky.HeaderAt(new CardLayout(i,dimensions[i]),hit)!=Sticky.HeaderAction.Bold) return false;
        if(editing==i && stickyInput!=null) stickyInput.ToggleBold();
        else {
            CloseSticky();
            CloseTodoInput();
            if(stickyInput==null && !notes[i].Error) OpenSticky(i,hit,true);
        }
        return true;
    }
    internal void ExtraClick(int i,Point click)
    {
        if(i==copyIndex) { CopyClick(click); return; }
        if(stickyInput!=null) return;
        var layout=new CardLayout(i,dimensions[i]);
        var p=layout.Local(click);
        var note=notes[i];
        if(p.Y<49) {
            if(Edge(i,click)!=Border.None) return;
            switch(Sticky.HeaderAt(layout,click)) {
                case Sticky.HeaderAction.Delete: ConfirmStickyDelete(i);break;
                case Sticky.HeaderAction.Menu: Menu(Cursor.Position,i);break;
                case Sticky.HeaderAction.Add: NewSticky(i);break;
            }
            return;
        }
        if(note.Error || Edge(i,click)!=Border.None) return;
        OpenSticky(i,click,false);
    }
    void OpenSticky(int i,Point click,bool startBold)
    {
        var layout=new CardLayout(i,dimensions[i]);
        var editor=new StickyInput(notes[i],layout,pos[i],click,dark);
        editor.RefreshStyle=()=>RedrawCard(i);
        if(startBold) editor.Shown+=(s,e)=>editor.BeginInvoke((Action)(()=>{
            if(stickyInput==editor) editor.BoldAtEnd();
        }));
        stickyInput=editor;
        editing=i;
        editor.FormClosed+=(s,e)=>{
            stickyInput=null; editing=-1;
            RedrawCard(i);
        };
        editor.Show();
        DesktopCard.SetForegroundWindow(editor.Handle);
    }
    internal void RedrawCard(int i)
    {
        if(exiting || i<0 || i>=parts.Length || hidden[i] || parts[i].Handle==IntPtr.Zero) return;
        try { Paint(i,DateTime.UtcNow); }
        catch(System.ComponentModel.Win32Exception) {force=true;}
    }
    internal void Hover(int i,bool entering)
    {
        if(i<7 || (entering?hoverCard==i:hoverCard!=i)) return;
        int previous=hoverCard;
        hoverCard=entering?i:-1;
        RedrawCard(previous);
        RedrawCard(hoverCard);
    }
    internal void Wheel(int i,int steps)
    {
        if(i<7 || steps==0 || before!=null || menu.Visible || hidden[i]) return;
        if(i==7) notices.Scroll(steps,new CardLayout(7,dimensions[7]));
        else if(i==copyIndex) { CancelCopy(); copies.Scroll(steps,CopyLayout); }
        else if(editing!=i) notes[i].Scroll(steps);
        else return;
        RedrawCard(i);
    }
}
