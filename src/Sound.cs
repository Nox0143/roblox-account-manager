using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace RobloxManager
{
    /// Schaltet einzelne Programme stumm, genau wie der Lautstaerkemixer von Windows.
    public static class Sound
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class DeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDeviceEnumerator { void EnumAudioEndpoints(int flow, int mask, out IDeviceCollection devices); }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDeviceCollection { void GetCount(out int count); void Item(int index, out IDevice device); }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDevice { void Activate(ref Guid iid, int context, IntPtr options, [MarshalAs(UnmanagedType.IUnknown)] out object result); }

        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISessionManager { void Unused1(); void Unused2(); void GetSessionEnumerator(out ISessionEnumerator sessions); }

        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISessionEnumerator { void GetCount(out int count); void GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session); }

        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISessionControl
        {
            void Unused1(); void Unused2(); void Unused3(); void Unused4(); void Unused5(); void Unused6();
            void Unused7(); void Unused8(); void Unused9(); void Unused10(); void Unused11();
            [PreserveSig] int GetProcessId(out int pid);
        }

        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume
        {
            void Unused1(); void Unused2();
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        static IEnumerable<KeyValuePair<int, IVolume>> Sessions()
        {
            IDeviceCollection devices;
            ((IDeviceEnumerator)new DeviceEnumerator()).EnumAudioEndpoints(0, 1, out devices); // aktive Ausgabegeraete
            int count;
            devices.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                IDevice device;
                devices.Item(i, out device);
                Guid iid = typeof(ISessionManager).GUID;
                object manager;
                device.Activate(ref iid, 23, IntPtr.Zero, out manager);
                ISessionEnumerator sessions;
                ((ISessionManager)manager).GetSessionEnumerator(out sessions);
                int n;
                sessions.GetCount(out n);
                for (int k = 0; k < n; k++)
                {
                    object session;
                    sessions.GetSession(k, out session);
                    int pid;
                    if (((ISessionControl)session).GetProcessId(out pid) >= 0) yield return new KeyValuePair<int, IVolume>(pid, (IVolume)session);
                }
            }
        }

        // Windows merkt sich "stumm" fuer das naechste Roblox, auch wenn du das Fenster selbst schliesst.
        // Festgehaltene Sitzungen lassen sich danach noch laut stellen.
        static readonly Dictionary<int, List<IVolume>> held = new Dictionary<int, List<IVolume>>();

        /// Stellt alles laut, was stumm war und nicht mehr laeuft
        public static void Release(ICollection<int> alive)
        {
            foreach (int pid in held.Keys.Where(p => !alive.Contains(p)).ToList())
            {
                Guid none = Guid.Empty;
                foreach (IVolume v in held[pid])
                {
                    try { v.SetMute(false, ref none); }
                    catch (COMException) { /* Audiogeraet ist weg */ }
                    Marshal.ReleaseComObject(v);
                }
                held.Remove(pid);
            }
        }

        /// wanted: Prozess -> stumm. Zurueck kommen die Prozesse, die schon Ton ausgeben und umgestellt wurden.
        public static HashSet<int> Apply(Dictionary<int, bool> wanted)
        {
            HashSet<int> done = new HashSet<int>();
            if (wanted.Count == 0) return done;
            try
            {
                Guid none = Guid.Empty;
                foreach (KeyValuePair<int, IVolume> s in Sessions())
                {
                    bool mute;
                    if (!wanted.TryGetValue(s.Key, out mute)) continue;
                    s.Value.SetMute(mute, ref none);
                    if (done.Add(s.Key)) held.Remove(s.Key);
                    if (!mute) continue;
                    if (!held.ContainsKey(s.Key)) held[s.Key] = new List<IVolume>();
                    held[s.Key].Add(s.Value);
                }
            }
            catch (COMException) { /* kein Audiogeraet oder gerade gewechselt: beim naechsten Mal wieder */ }
            return done;
        }

        /// null = der Prozess gibt (noch) keinen Ton aus
        public static bool? IsMuted(int pid)
        {
            try
            {
                foreach (KeyValuePair<int, IVolume> s in Sessions())
                    if (s.Key == pid) { bool mute; s.Value.GetMute(out mute); return mute; }
            }
            catch (COMException) { }
            return null;
        }
    }
}
