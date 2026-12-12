using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

internal sealed class TodoItem
{
    internal string Text;
    internal bool Done, Hidden;
    internal readonly List<DateTime> Days=new List<DateTime>();
    internal DateTime Day { get { return Days[Days.Count-1]; } }
}

internal sealed partial class TodoBook
{
    readonly string path;
    readonly List<TodoItem> items=new List<TodoItem>();
    DateTime shown;
    internal DateTime Today { get; private set; }
    internal bool Past { get; private set; }
    internal int Page;
    internal string Error { get; private set; }

    internal TodoBook(string file)
    {
        path=file;
        try {
            if(!File.Exists(path)) return;
            var lines=File.ReadAllLines(path,Encoding.UTF8);
            shown=Parse(lines[0]);
            foreach(string line in lines.Skip(1)) {
                var f=line.Split('\t');
                if(f.Length!=3 || (f[1]!="open" && f[1]!="done" && f[1]!="hidden") || string.IsNullOrWhiteSpace(f[2]))
                    throw new InvalidDataException();
                var item=new TodoItem{Text=f[2],Done=f[1]=="done",Hidden=f[1]=="hidden"};
                item.Days.AddRange(f[0].Split(',').Select(Parse));
                items.Add(item);
            }
        } catch(Exception) {
            items.Clear();
            Error="할 일 파일을 읽을 수 없어 원본을 보존했습니다.";
        }
    }
    static DateTime Parse(string s) { return DateTime.ParseExact(s,"yyyyMMdd",CultureInfo.InvariantCulture); }
    static string Stamp(DateTime d) { return d.ToString("yyyyMMdd",CultureInfo.InvariantCulture); }
    void Save()
    {
        if(Error!=null) throw new IOException(Error);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var lines=new List<string>{Stamp(shown)};
        foreach(var t in items)
            lines.Add(string.Join(",",t.Days.Select(Stamp))+"\t"+(t.Hidden?"hidden":t.Done?"done":"open")+"\t"+t.Text);
        string temp=path+".tmp";
        File.WriteAllLines(temp,lines,new UTF8Encoding(false));
        if(File.Exists(path)) File.Replace(temp,path,path+".bak");
        else File.Move(temp,path);
    }
    internal TodoItem[] Current {
        get { return items.Where(t=>t.Day==Today && !t.Hidden).OrderBy(t=>t.Done).ToArray(); }
    }
    internal TodoItem[] Previous {
        get { return items.Where(t=>t.Day<Today && !t.Done && !t.Hidden).OrderByDescending(t=>t.Day).ToArray(); }
    }
    internal void StartDay(DateTime date)
    {
        if(date.Date==Today) return;
        bool firstLaunch=Today==DateTime.MinValue;
        Today=date.Date;
        Show(shown!=Today && Previous.Length!=0);
        // When left running overnight, wait for interaction before counting the reminder as seen.
        if(firstLaunch) MarkSeen();
    }
    internal void MarkSeen()
    {
        if(!Past || shown==Today) return;
        shown=Today;
        try { Save(); }
        catch(IOException) { shown=DateTime.MinValue; }
        catch(UnauthorizedAccessException) { shown=DateTime.MinValue; }
    }
    internal void Show(bool past)
    {
        Past=past;
        Page=0;
    }
    internal TodoItem Write(TodoItem t,string text)
    {
        text=text.Trim().Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');
        if(text.Length==0) return null;
        bool fresh=t==null;
        if(fresh) {
            t=new TodoItem();
            t.Days.Add(Today);
            items.Add(t);
        }
        var old=t.Text;
        t.Text=text;
        try { Save(); }
        catch { t.Text=old; if(fresh) items.Remove(t); throw; }
        return t;
    }
    internal void Toggle(TodoItem t)
    {
        if(t.Day!=Today || t.Hidden) return;
        t.Done=!t.Done;
        try { Save(); } catch { t.Done=!t.Done; throw; }
    }
    internal void Bring(TodoItem t)
    {
        if(t.Day>=Today || t.Hidden || t.Done) return;
        int index=items.IndexOf(t);
        items.RemoveAt(index);
        items.Add(t);
        t.Days.Add(Today);
        try { Save(); }
        catch { t.Days.RemoveAt(t.Days.Count-1); items.Remove(t); items.Insert(index,t); throw; }
        if(Previous.Length==0) Show(false);
    }
    internal void Remove(TodoItem t,bool dismiss)
    {
        int index=items.IndexOf(t);
        if(dismiss) t.Hidden=true;
        else items.RemoveAt(index);
        try { Save(); }
        catch { if(dismiss) t.Hidden=false; else items.Insert(index,t); throw; }
        if(Past && Previous.Length==0) Show(false);
    }
    internal void Move(TodoItem t,TodoItem target)
    {
        if(target==null || target==t || t.Done!=target.Done || t.Day!=Today || target.Day!=Today) return;
        int from=items.IndexOf(t), to=items.IndexOf(target);
        items.RemoveAt(from);
        items.Insert(to,t);
        try { Save(); }
        catch { items.RemoveAt(to); items.Insert(from,t); throw; }
    }
}
