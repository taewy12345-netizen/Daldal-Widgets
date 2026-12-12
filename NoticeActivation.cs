using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

// Never interpret notification text or sender IDs as commands, paths or arguments.
internal static class NoticeActivation
{
    internal const string SnippingTool="Microsoft.ScreenSketch_8wekyb3d8bbwe!App";
    [DllImport("shell32.dll")]
    static extern int SHGetKnownFolderPath(ref Guid folder,uint flags,IntPtr token,out IntPtr path);

    internal static string ScreenshotFolder()
    {
        var id=new Guid("b7bede81-df94-4682-a7d8-57a52620b86f");
        IntPtr path;
        int result=SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out path);
        try {
            if(result==0 && path!=IntPtr.Zero) return Marshal.PtrToStringUni(path);
        } finally { Marshal.FreeCoTaskMem(path); }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"Screenshots");
    }
    static bool Near(DateTime a,DateTime b)
    {
        return Math.Abs((a-b).TotalMilliseconds)<=1200;
    }
    // A notification does not expose its file path. Only pair a single automatic
    // capture with a single nearby notification. Never substitute the latest image.
    internal static string FindCapture(Notice notice,Notice[] visible,string folder)
    {
        if(notice.AppId!=SnippingTool || string.IsNullOrWhiteSpace(folder) ||
           Regex.IsMatch(notice.Title+" "+notice.Body,"녹화|동영상|recording|video",RegexOptions.IgnoreCase)) return null;
        string found=null;
        foreach(var file in new DirectoryInfo(folder).EnumerateFiles("*.png",SearchOption.TopDirectoryOnly)) {
            var created=file.CreationTimeUtc;
            if(!Near(created,notice.Utc) || file.Length==0 ||
               (file.Attributes&FileAttributes.ReparsePoint)!=0 ||
               !Regex.IsMatch(file.Name,@"^(스크린\s?샷|Screenshot) \d{4}-\d{2}-\d{2} \d{6}(?: \(\d+\))?\.png\z",RegexOptions.IgnoreCase)) continue;
            if(found!=null || visible.Any(other=>other.AppId==SnippingTool &&
               !other.Matches(notice) && Near(created,other.Utc))) return null;
            found=file.FullName;
        }
        return found;
    }
    internal static bool OpenCapture(Notice notice,Notice[] visible)
    {
        try {
            var file=FindCapture(notice,visible,ScreenshotFolder());
            if(file==null) return false;
            using(Process.Start(new ProcessStartInfo(file){UseShellExecute=true,Verb="open"})) {}
            return true;
        } catch(Exception) { return false; }
    }
    internal static bool Open(string appId)
    {
        return WithRegisteredApp(appId,item=>((dynamic)item).InvokeVerb());
    }
    internal static bool WithRegisteredApp(string appId,Action<object> launch)
    {
        if(string.IsNullOrWhiteSpace(appId)) return false;
        try {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            dynamic folder=shell.NameSpace("shell:AppsFolder");
            // Plain identifiers can be resolved directly within AppsFolder.
            // Path-like desktop IDs are only compared with already registered items.
            if(Regex.IsMatch(appId,@"\A[a-zA-Z0-9][a-zA-Z0-9_!.-]{0,255}\z")) {
                dynamic direct=folder.ParseName(appId);
                if(direct!=null && String.Equals((string)direct.ExtendedProperty("System.AppUserModel.ID"),
                    appId,StringComparison.OrdinalIgnoreCase)) {
                    launch((object)direct);
                    return true;
                }
            }
            foreach(dynamic app in folder.Items()) {
                string registered;
                try { registered=app.ExtendedProperty("System.AppUserModel.ID") as string; }
                catch(COMException) { continue; }
                if(!String.Equals(registered,appId,StringComparison.OrdinalIgnoreCase)) continue;
                launch((object)app);
                return true;
            }
        } catch(Exception) { return false; }
        return false;
    }
}
