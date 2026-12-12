using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

internal sealed class CopyEntry
{
    internal readonly string Name, Text;
    internal CopyEntry(string name,string text)
    {
        if(string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(text) ||
            name.IndexOfAny(new[]{'\r','\n','\0'})>=0 || text.Contains("\0"))
            throw new InvalidDataException("이름과 복사할 내용을 입력해 주세요.");
        Name=name.Trim();
        Text=text;
    }
}

// A private collection of explicitly saved snippets. No clipboard monitoring or history.
internal sealed class QuickCopy
{
    internal const int LayoutTag=-1;
    const int Header=50;
    readonly string path;
    List<CopyEntry> items=new List<CopyEntry>();
    internal int Count { get { return items.Count; } }
    internal CopyEntry this[int index] { get { return items[index]; } }
    internal bool Error { get; private set; }
    internal CopyEntry Highlight { get; set; }
    internal CopyEntry Copied { get; set; }
    internal int Offset { get; private set; }

    internal QuickCopy(string file)
    {
        path=file;
        try {
            byte[] protectedBytes=File.ReadAllBytes(path);
            var data=ProtectedData.Unprotect(protectedBytes,null,DataProtectionScope.CurrentUser);
            using(var reader=new BinaryReader(new MemoryStream(data),new UTF8Encoding(false,true))) {
                if(reader.ReadString()!="Daldal.QuickCopy.1") throw new InvalidDataException();
                int n=reader.ReadInt32();
                if(n<0 || n>data.Length/4) throw new InvalidDataException();
                for(int i=0;i<n;i++) items.Add(new CopyEntry(reader.ReadString(),reader.ReadString()));
                if(reader.BaseStream.Position!=reader.BaseStream.Length) throw new InvalidDataException();
            }
        } catch(FileNotFoundException) {}
          catch(DirectoryNotFoundException) {}
          catch(Exception) { items.Clear(); Error=true; }
    }
    void Save(List<CopyEntry> next)
    {
        if(Error) throw new IOException("빠른 복사 파일을 읽을 수 없어 원본을 보존했습니다.");
        byte[] encrypted;
        using(var stream=new MemoryStream())
        using(var writer=new BinaryWriter(stream,new UTF8Encoding(false,true))) {
            writer.Write("Daldal.QuickCopy.1");
            writer.Write(next.Count);
            foreach(var item in next) { writer.Write(item.Name); writer.Write(item.Text); }
            writer.Flush();
            encrypted=ProtectedData.Protect(stream.ToArray(),null,DataProtectionScope.CurrentUser);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+".tmp";
        File.WriteAllBytes(temp,encrypted);
        if(File.Exists(path)) File.Replace(temp,path,null);
        else File.Move(temp,path);
        items=next;
        Copied=null;
    }
    internal void Write(CopyEntry previous,CopyEntry value,CardLayout l)
    {
        var next=new List<CopyEntry>(items);
        if(previous==null) next.Add(value);
        else next[next.IndexOf(previous)]=value;
        Save(next);
        if(previous==null) Scroll(Count,l);
    }
    internal void Remove(CopyEntry item,CardLayout l)
    {
        var next=new List<CopyEntry>(items);
        if(next.Remove(item)) Save(next);
        Scroll(0,l);
    }
    internal void Move(CopyEntry item,CopyEntry target)
    {
        int to=items.IndexOf(target);
        if(to<0 || target==item) return;
        var next=new List<CopyEntry>(items);
        if(!next.Remove(item)) return;
        next.Insert(to,item);
        Save(next);
    }
    internal void Copy(CopyEntry item,Action<string> send)
    {
        if(!items.Contains(item)) return;
        send(item.Text);
        Copied=item;
    }
    internal static int Capacity(CardLayout l) { return Math.Max(1,(int)((l.H-65)/34)); }
    internal float Row(CardLayout l)
    {
        int visible=Math.Max(1,Math.Min(Count,Capacity(l)));
        return Math.Min(50,(l.H-65)/visible);
    }
    internal void Scroll(int steps,CardLayout l)
    {
        Offset=Math.Max(0,Math.Min(Count-Capacity(l),Offset+steps));
    }
    internal CopyEntry Hit(Point p,CardLayout l)
    {
        if(p.X<12 || p.X>=l.W-12 || p.Y<Header) return null;
        int index=(int)((p.Y-Header)/Row(l));
        return index<Capacity(l) && index+Offset<Count ? items[index+Offset] : null;
    }
    internal static bool AddHit(Point p,CardLayout l)
    {
        return (p.Y>=10 && p.Y<Header && p.X>=l.W-55 && p.X<l.W-10);
    }
    internal static RectangleF StartButton(CardLayout l)
    {
        return new RectangleF((l.W-144)/2,(l.H+Header)/2-23,144,36);
    }
}

internal sealed partial class Cards
{
    void CopyList(QuickCopy book,bool hover)
    {
        var accent=dark?Color.FromArgb(143,181,255):Blue;
        var tint=dark?Color.FromArgb(44,59,88):Color.FromArgb(231,238,255);
        Heading("빠른 복사",21,29,Fg);
        if(!book.Error) Plus(W-34,29,"문구 추가");
        Rect(21,49,W-42,1,.5f,Soft);
        if(book.Error) {
            Ko("저장한 문구를 읽을 수 없어요",W/2,(H+50)/2,13,Sub);
            return;
        }
        if(book.Count==0) {
            var r=QuickCopy.StartButton(layout);
            Rect(r.X,r.Y,r.Width,r.Height,13,tint);
            Area(r.X,r.Y,r.Width,r.Height,"문구 추가");
            Ko("첫 문구 등록하기",W/2,r.Y+23,14,accent,true);
            return;
        }
        book.Scroll(0,layout);
        int capacity=QuickCopy.Capacity(layout);
        float height=book.Row(layout);
        if(book.Count>capacity) {
            if(book.Offset>0) IconArea(W-115,29,"이전 문구");
            if(book.Offset+capacity<book.Count) IconArea(W-78,29,"다음 문구");
            Label("‹",W-115,34,20,book.Offset==0?Soft:Sub);
            Label("›",W-78,34,20,book.Offset+capacity>=book.Count?Soft:Sub);
            if(hover) Thumb(51,height*capacity,(float)capacity/book.Count,(float)book.Offset/(book.Count-capacity),Sub);
        }
        using(var font=new Font("Malgun Gothic",layout.Body,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(Fg))
        using(var format=new StringFormat{FormatFlags=StringFormatFlags.NoWrap,
                Trimming=StringTrimming.EllipsisCharacter,LineAlignment=StringAlignment.Center}) {
            for(int i=0;i<capacity && i+book.Offset<book.Count;i++) {
                var item=book[i+book.Offset];
                float top=50+height*i, y=top+height/2;
                bool copied=book.Copied==item;
                if(i>0) Rect(21,top,W-42,1,.5f,Soft);
                if(item==book.Highlight) Rect(13,top+1,W-26,height-2,10,tint);
                Area(13,top+1,W-69,height-2,"클릭하여 복사 · 두 번 클릭하여 수정");
                Area(W-56,top+1,43,height-2,"바로 복사");
                g.DrawString(item.Name,font,brush,new RectangleF(19,y-15,W-(copied?111:76),30),format);
                if(copied) {
                    Rect(W-85,y-13,68,26,10,tint);
                    using(var pen=new Pen(accent,1.5f))
                        g.DrawLines(pen,new[]{new PointF(W-77,y),new PointF(W-74,y+3),new PointF(W-68,y-4)});
                    Ko("복사됨",W-44,y+4,12,accent,true);
                } else {
                    using(var pen=new Pen(accent,1.45f))
                    using(var back=Rounded(W-37,y-8,11,13,2.5f))
                    using(var front=Rounded(W-41,y-4,11,13,2.5f)) {
                        g.DrawPath(pen,back);
                        Rect(W-41,y-4,11,13,2.5f,item==book.Highlight?tint:Bg);
                        g.DrawPath(pen,front);
                    }
                }
            }
        }
    }
}
