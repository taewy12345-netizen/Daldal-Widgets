using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Windows Bluetooth battery property, also used by OneTaskBar's DeviceLevels.cpp.
// Query only present nodes. Join by physical container, never by a similar-looking name.
internal static class DevicePower
{
    [StructLayout(LayoutKind.Sequential)]
    struct Key { public Guid Category; public uint Id; }
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Get_Device_ID_List_SizeW(out uint size,string filter,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Get_Device_ID_ListW(string filter,[Out] char[] data,uint count,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Locate_DevNodeW(out uint node,string path,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Get_DevNode_PropertyW(uint node,ref Key key,out uint type,[Out] byte[] data,ref uint count,uint flags);
    internal static int Percent(uint type,byte[] bytes,uint length)
    {
        if(type==3 && length==1 && bytes[0]<=100) return bytes[0];
        if(type==7 && length==4 && BitConverter.ToUInt32(bytes,0)<=100) return bytes[0];
        return -1;
    }
    internal static void Read(Dictionary<Guid,Peer> peers)
    {
        const uint flags=0x101; // CM_GETIDLIST_FILTER_ENUMERATOR | CM_GETIDLIST_FILTER_PRESENT
        var level=new Key{Category=new Guid("104ea319-6ee2-4701-bd47-8ddbf425bbe5"),Id=2};
        var container=new Key{Category=new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"),Id=2};
        var ranks=new Dictionary<Guid,int>();
        byte[] bytes=new byte[16];
        foreach(string bus in new[]{"BTHLE","BTHENUM","BTHLEDEVICE","BTHHFENUM"}) {
            uint length;
            if(CM_Get_Device_ID_List_SizeW(out length,bus,flags)!=0 || length<2 || length>262144) continue;
            var names=new char[length];
            if(CM_Get_Device_ID_ListW(bus,names,length,flags)!=0) continue;
            foreach(string path in new string(names).Split(new[]{'\0'},StringSplitOptions.RemoveEmptyEntries)) {
                uint node,type,n=16;
                if(CM_Locate_DevNodeW(out node,path,0)!=0 ||
                   CM_Get_DevNode_PropertyW(node,ref level,out type,bytes,ref n,0)!=0) continue;
                int pct=Percent(type,bytes,n);
                if(pct<0) continue;
                n=16;
                if(CM_Get_DevNode_PropertyW(node,ref container,out type,bytes,ref n,0)!=0 || n!=16 || type!=13) continue;
                Guid id=new Guid(bytes);
                Peer item;
                if(!peers.TryGetValue(id,out item)) continue;
                // A service (in particular Hands-Free) can retain a different cached value.
                int priority=path.IndexOf(@"\DEV_",StringComparison.OrdinalIgnoreCase)>=0?3:1;
                if(bus=="BTHLE") priority++;
                int current;
                if(ranks.TryGetValue(id,out current) && current>=priority) continue;
                ranks[id]=priority;
                item.Battery=pct;
            }
        }
    }
}
