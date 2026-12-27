using System;
using System.Runtime.InteropServices;

// Read only. Re-query the default playback endpoint to handle unplugging a headset.
sealed class Volume : IDisposable {
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class Devices {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Enumerator {
        void EnumAudioEndpoints(int f,int mask,out IntPtr result);
        void GetDefaultAudioEndpoint(int flow,int role,out Device device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device {
        void Activate(ref Guid id,int ctx,IntPtr param,[MarshalAs(UnmanagedType.IUnknown)] out object volume);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Endpoint {
        void RegisterControlChangeNotify(IntPtr x);
        void UnregisterControlChangeNotify(IntPtr x);
        void GetChannelCount(out uint n);
        void SetMasterVolumeLevel(float v,IntPtr g);
        void SetMasterVolumeLevelScalar(float v,IntPtr g);
        void GetMasterVolumeLevel(out float v);
        void GetMasterVolumeLevelScalar(out float v);
        void SetChannelVolumeLevel(uint n,float v,IntPtr g);
        void SetChannelVolumeLevelScalar(uint n,float v,IntPtr g);
        void GetChannelVolumeLevel(uint n,out float v);
        void GetChannelVolumeLevelScalar(uint n,out float v);
        void SetMute(int v,IntPtr g);
        void GetMute(out int v);
    }
    Enumerator devices;
    Endpoint endpoint;
    long refresh;
    int prev=-1;
    public bool Enabled {get{return endpoint!=null;}}
    public bool Poll(long now){
        try{
            if(now>=refresh){
                refresh=now+4500;
                if(devices==null)devices=(Enumerator)new Devices();
                if(endpoint!=null){Marshal.ReleaseComObject(endpoint);endpoint=null;}
                Device d;devices.GetDefaultAudioEndpoint(0,1,out d);
                try{
                    Guid guid=typeof(Endpoint).GUID;object a;d.Activate(ref guid,23,IntPtr.Zero,out a);
                    endpoint=(Endpoint)a;
                }finally{Marshal.ReleaseComObject(d);}
            }
            if(endpoint==null)return false;
            float v;int mute;endpoint.GetMasterVolumeLevelScalar(out v);endpoint.GetMute(out mute);
            int level=(int)Math.Round(v*100)+mute*200;
            bool changed=prev!=-1&&prev!=level;prev=level;return changed;
        }catch(COMException){Dispose();prev=-1;return false;}
    }
    public void Dispose(){
        if(endpoint!=null){Marshal.ReleaseComObject(endpoint);endpoint=null;}
        if(devices!=null){Marshal.ReleaseComObject(devices);devices=null;}
    }
}
