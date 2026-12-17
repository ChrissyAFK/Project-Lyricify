using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Lyricify
{
    // Windows Core Audio per-process meters, never an endpoint meter or capture client.
    // All COM objects belong to a single MTA worker.
    internal sealed class SessionMeter : IDisposable
    {
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Devices {void Outputs(int flow,int states,out Collection collection);}
        [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Collection {void Count(out int count);void Item(int i,out Device device);}
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Device {void Activate(ref Guid iid,uint context,IntPtr data,[MarshalAs(UnmanagedType.IUnknown)]out object manager);}
        [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Manager {void Control();void Volume();void Sessions(out Sessions sessions);}
        [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Sessions {void Count(out int count);void Item(int i,[MarshalAs(UnmanagedType.IUnknown)]out object control);}
        [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Session
        {
            void State(out int state);
            void Name();void SetName();void Icon();void SetIcon();void Group();void SetGroup();
            void Register();void Unregister();void Identifier();void Instance();
            [PreserveSig] int GetProcessId(out int id);
        }
        [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Peak {void GetPeakValue(out float level);}

        readonly List<Peak> meters=new List<Peak>();
        static void Release(object value){if(value!=null)Marshal.ReleaseComObject(value);}

        internal int Open()
        {
            Dispose();
            var ids=new HashSet<int>();
            foreach(var p in Process.GetProcessesByName("Spotify"))
                using(p)ids.Add(p.Id);
            if(ids.Count==0)return 0;
            var devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
            Collection outputs=null;
            try
            {
                devices.Outputs(0,1,out outputs); // eRender, DEVICE_STATE_ACTIVE
                int count;outputs.Count(out count);
                for(int n=0;n<count;n++)
                {
                    Device device=null;object manager=null;Sessions sessions=null;
                    try
                    {
                        outputs.Item(n,out device);
                        Guid iid=typeof(Manager).GUID;
                        device.Activate(ref iid,23,IntPtr.Zero,out manager);
                        ((Manager)manager).Sessions(out sessions);
                        int total;sessions.Count(out total);
                        for(int j=0;j<total;j++)
                        {
                            object control=null;
                            try
                            {
                                sessions.Item(j,out control);
                                var session=(Session)control;
                                int id,state;
                                // S_FALSE can denote a shared multi-process session. Ignore it.
                                if(session.GetProcessId(out id)!=0 || !ids.Contains(id))continue;
                                session.State(out state);
                                var meter=control as Peak;
                                if(state!=2 && meter!=null){meters.Add(meter);control=null;}
                            }
                            catch(COMException){}
                            finally {Release(control);}
                        }
                    }
                    catch(COMException){}
                    finally {Release(sessions);Release(manager);Release(device);}
                }
            }
            finally {Release(outputs);Release(devices);}
            return meters.Count;
        }

        internal double Level()
        {
            double max=0;
            foreach(var meter in meters)
            {
                float level;
                meter.GetPeakValue(out level);
                if(level>max && level<=1)max=level;
            }
            return max;
        }

        public void Dispose()
        {
            foreach(var meter in meters)Release(meter);
            meters.Clear();
        }
    }
}
