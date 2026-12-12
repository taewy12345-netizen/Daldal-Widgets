using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Foundation;

internal sealed class Peer
{
    internal Guid Container;
    internal string Name;
    internal bool Connected,Audio,IsDefault;
    internal string PlaybackId;
    internal int Battery=-1;
    internal string Key { get { return Container.ToString()+Name+Connected+Audio+IsDefault+PlaybackId+"|"+Battery; } }
}

internal static class BluetoothList
{
    // Both classic and LE endpoints can belong to one physical device.
    internal static Peer[] Read()
    {
        var list=new Dictionary<Guid,Peer>();
        foreach (var query in new[]{BluetoothDevice.GetDeviceSelectorFromPairingState(true),
                                   BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)}) {
            const string container="System.Devices.Aep.ContainerId", connected="System.Devices.Aep.IsConnected";
            var op=DeviceInformation.FindAllAsync(query,new[]{container,connected},DeviceInformationKind.AssociationEndpoint);
            try {
                for(int i=0;op.Status==AsyncStatus.Started;i++) {
                    if(i==250) { op.Cancel(); throw new TimeoutException(); }
                    Thread.Sleep(20);
                }
                foreach(DeviceInformation device in op.GetResults()) {
                    object id,state;
                    if(string.IsNullOrWhiteSpace(device.Name) ||
                       !device.Properties.TryGetValue(container,out id) || !(id is Guid) || (Guid)id==Guid.Empty) continue;
                    Peer item;
                    if(!list.TryGetValue((Guid)id,out item)) {
                        item=new Peer{Container=(Guid)id,Name=device.Name};
                        list.Add(item.Container,item);
                    }
                    if(device.Properties.TryGetValue(connected,out state) && true.Equals(state)) item.Connected=true;
                }
            } finally { if(op.Status!=AsyncStatus.Started) op.Close(); }
        }
        AudioDriver.Visit(list,Guid.Empty,false);
        try { DevicePower.Read(list); }
        catch(ExternalException) { /* Battery information is optional. */ }
        return list.Values.OrderByDescending(p=>p.Audio).ThenBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}

internal static class AudioDriver
{
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Factory {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Enumerator {
        void EnumAudioEndpoints(int flow,int mask,out Collection all);
        void GetDefaultAudioEndpoint(int flow,int role,out Device dev);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out Device item);
    }
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Collection { void GetCount(out uint count); void Item(uint index,out Device dev); }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device {
        void Activate(ref Guid iid,int context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)] out object result);
        void OpenPropertyStore(int mode,out Properties values);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetState(out int value);
    }
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Properties {
        void SkipCount(); void SkipAt();
        void GetValue(ref PropertyKey key,out Variant value);
    }
    [ComImport,Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Topology { void GetConnectorCount(out uint count); void GetConnector(uint index,out Connector port); }
    [ComImport,Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Connector {
        void SkipType(); void SkipFlow(); void SkipConnect(); void SkipDisconnect(); void SkipConnected();
        void SkipConnectedTo(); void SkipConnectorId();
        void GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport,Guid("28F54685-06FD-11D2-B27A-00A0C9223196"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Control {
        [PreserveSig] int KsProperty(ref Request request,uint bytes,IntPtr buffer,uint length,out uint read);
    }
    [StructLayout(LayoutKind.Sequential)] struct Request { internal Guid Set; internal uint Index,Flags; }
    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { internal Guid Group; internal int Key; }
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Variant {
        [FieldOffset(0)] internal ushort Kind;
        [FieldOffset(8)] internal IntPtr Data;
    }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant value);
    static void Drop(object value) { if(value!=null) Marshal.ReleaseComObject(value); }
    [ComImport,Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyClient {}
    // Windows PolicyConfig COM interface. Keep the original vtable order.
    [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Policy {
        void SkipGetMixFormat(); void SkipGetDeviceFormat(); void SkipResetDeviceFormat();
        void SkipSetDeviceFormat(); void SkipGetProcessingPeriod(); void SkipSetProcessingPeriod();
        void SkipGetShareMode(); void SkipSetShareMode(); void SkipGetPropertyValue(); void SkipSetPropertyValue();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id,int role);
    }
    const int Render=0,General=0,Media=1;
    static string DefaultId(Enumerator api,int role)
    {
        Device dev=null;
        try {
            api.GetDefaultAudioEndpoint(Render,role,out dev);
            string id;
            dev.GetId(out id);
            return id;
        } catch(COMException) { return null; }
        finally { Drop(dev); }
    }
    internal static bool PolicyAvailable()
    {
        object client=new PolicyClient();
        try { return client is Policy; }
        finally { Drop(client); }
    }
    internal static bool SetPlayback(Guid target,string id)
    {
        if(target==Guid.Empty || string.IsNullOrEmpty(id)) return false;
        var api=(Enumerator)new Factory();
        Policy policy=null;
        Device device=null;
        try {
            // Recheck the active render endpoint immediately before changing the output.
            // In particular, never send a capture endpoint or a transient call profile.
            var devices=new Dictionary<Guid,Peer>{{target,new Peer{Container=target}}};
            Visit(devices,Guid.Empty,false);
            if(devices[target].PlaybackId!=id) return false;
            api.GetDevice(id,out device);
            policy=(Policy)new PolicyClient();
            foreach(int role in new[]{General,Media}) {
                if(DefaultId(api,role)==id) continue;
                int state;
                device.GetState(out state);
                if(state!=1) return false;
                policy.SetDefaultEndpoint(id,role);
            }
            return true; // The next scan verifies both defaults before the UI reports success.
        } finally { Drop(policy); Drop(device); Drop(api); }
    }
    static Guid Container(Device device,out bool handsFree)
    {
        Properties props;
        device.OpenPropertyStore(0,out props);
        try {
            var key=new PropertyKey{Group=new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"),Key=2};
            Variant value;
            props.GetValue(ref key,out value);
            Guid id;
            try { id=value.Kind==72 ? (Guid)Marshal.PtrToStructure(value.Data,typeof(Guid)) : Guid.Empty; }
            finally { PropVariantClear(ref value); }
            key=new PropertyKey{Group=new Guid("b3f8fa53-0004-438e-9003-51a46e139bfc"),Key=6};
            props.GetValue(ref key,out value);
            try { handsFree=value.Kind==31 && (Marshal.PtrToStringUni(value.Data)??"").EndsWith("Hands-Free",StringComparison.OrdinalIgnoreCase); }
            finally { PropVariantClear(ref value); }
            return id;
        } finally { Drop(props); }
    }

    // Guid.Empty performs a read-only scan. The support probe never issues a GET.
    internal static bool Visit(Dictionary<Guid,Peer> list,Guid target,bool connect)
    {
        Enumerator api=(Enumerator)new Factory();
        Collection outputs=null;
        try {
            api.EnumAudioEndpoints(Render,1|8,out outputs);
            string general=target==Guid.Empty?DefaultId(api,General):null;
            string media=target==Guid.Empty?DefaultId(api,Media):null;
            uint count;
            outputs.GetCount(out count);
            for(int pass=0;pass<(target==Guid.Empty?1:2);pass++)
            for(uint i=0;i<count;i++) {
                Device dev=null;
                try {
                    outputs.Item(i,out dev);
                    bool handsFree;
                    Guid id=Container(dev,out handsFree);
                    int state;
                    dev.GetState(out state);
                    if(target==Guid.Empty) {
                        Peer p;
                        if(list.TryGetValue(id,out p)) {
                            if(!p.Audio) p.Connected=false;
                            p.Audio=true;
                            p.Connected|=state==1;
                            if(state==1 && !handsFree) {
                                string endpoint;
                                dev.GetId(out endpoint);
                                if(p.PlaybackId==null || endpoint==media) {
                                    p.PlaybackId=endpoint;
                                    p.IsDefault=endpoint==media && endpoint==general;
                                }
                            }
                        }
                    } else if(target==id && handsFree==(pass==1)) {
                        if(connect && state==1) return true;
                        if(TryPort(api,dev,connect)) return true;
                    }
                } catch(COMException) { /* removed between enumeration and access */ }
                finally { Drop(dev); }
            }
            return false;
        } finally { Drop(outputs); Drop(api); }
    }
    static bool TryPort(Enumerator api,Device dev,bool connect)
    {
        Guid iid=typeof(Topology).GUID;
        object instance;
        dev.Activate(ref iid,23,IntPtr.Zero,out instance);
        try {
            Topology topology=(Topology)instance;
            uint count;
            topology.GetConnectorCount(out count);
            for(uint i=0;i<count;i++) {
                Connector port=null;
                Device driver=null;
                object controller=null;
                IntPtr support=Marshal.AllocHGlobal(4);
                try {
                    topology.GetConnector(i,out port);
                    string path;
                    port.GetDeviceIdConnectedTo(out path);
                    api.GetDevice(path,out driver);
                    iid=typeof(Control).GUID;
                    driver.Activate(ref iid,23,IntPtr.Zero,out controller);
                    var ks=(Control)controller;
                    var req=new Request{Set=new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"),Index=0,Flags=0x200};
                    uint bytes;
                    if(ks.KsProperty(ref req,24,support,4,out bytes)<0 || bytes<4 || (Marshal.ReadInt32(support)&1)==0) continue;
                    if(!connect) return true;
                    req.Flags=1; // KSPROPERTY_ONESHOT_RECONNECT, KSPROPERTY_TYPE_GET
                    if(ks.KsProperty(ref req,24,IntPtr.Zero,0,out bytes)>=0) return true;
                } catch(COMException) { }
                finally { Marshal.FreeHGlobal(support); Drop(controller); Drop(driver); Drop(port); }
            }
            return false;
        } finally { Drop(instance); }
    }
}
