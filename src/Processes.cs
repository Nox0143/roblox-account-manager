using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace RobloxManager
{
    /// Was ein Account spielen soll
    public class Target
    {
        public long PlaceId;
        public PrivateServer Server;
        public string JobId;   // gesetzt = genau dieser oeffentliche Server
        public long FollowId;  // gesetzt = diesem Spieler hinterher, PlaceId kommt dann von Roblox
        public string FollowName;
        public bool Menu;      // kein Spiel, nur das Hauptmenue von Roblox
        public ServerChoice Choice; // gesetzt = die App sucht vor dem Start einen oeffentlichen Server aus
        public int StopAfter;  // Minuten, 0 = nie
    }

    public class ExitInfo
    {
        public long UserId;
        public Target Target;
        public bool Crashed;
        public bool Kicked;
        public int Pid;
    }

    /// Merkt sich, welcher Roblox-Prozess zu welchem Account gehoert.
    public class ProcessTracker
    {
        public const string Roblox = "RobloxPlayerBeta";

        class Entry { public Process P; public Target Target; public bool Expected; public DateTime Start, Launched, SearchUntil; public DateTime? Hidden; }

        delegate bool EachWindow(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow each, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint kind);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);

        /// Prozesse mit sichtbarem Fenster, auch minimiert. Roblox laesst nach dem Schliessen einen ohne Fenster im Hintergrund.
        static HashSet<int> WithWindow()
        {
            HashSet<int> r = new HashSet<int>();
            EnumWindows((h, l) =>
            {
                int pid;
                if (IsWindowVisible(h) && GetWindow(h, 4) == IntPtr.Zero) { GetWindowThreadProcessId(h, out pid); r.Add(pid); }
                return true;
            }, IntPtr.Zero);
            return r;
        }

        /// Wie Snapshot, aber ohne den Hintergrund-Prozess von Roblox
        public Dictionary<int, long> Games() { int idle; return Games(out idle); }

        /// idle = so viele haengen ohne Fenster im Hintergrund
        public Dictionary<int, long> Games(out int idle)
        {
            HashSet<int> seen = WithWindow();
            foreach (Entry e in byUser.Values) if (!e.P.HasExited) seen.Add(e.P.Id);
            Dictionary<int, long> all = Snapshot(), games = all.Where(p => seen.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value);
            idle = all.Count - games.Count;
            return games;
        }

        /// Beendet den Hintergrund-Prozess von Roblox. Ganz junge Prozesse nicht, die oeffnen vielleicht gerade ihr Fenster.
        public void KillIdle()
        {
            Dictionary<int, long> games = Games();
            foreach (Process p in Process.GetProcessesByName(processName))
            {
                try { if (!games.ContainsKey(p.Id) && DateTime.Now - p.StartTime > TimeSpan.FromSeconds(5)) p.Kill(); }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { }
                p.Dispose();
            }
        }

        readonly string processName;
        readonly Dictionary<long, Entry> byUser = new Dictionary<long, Entry>();

        public ProcessTracker(string processName) { this.processName = processName; }

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryCounters { public int Size, Faults; public IntPtr PeakSet, WorkingSet, A, B, C, D, E, F; }
        [DllImport("kernel32.dll")] static extern bool K32EnumProcesses(int[] ids, int size, out int used);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, int flags, System.Text.StringBuilder path, ref int length);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int code);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr h, out MemoryCounters m, int size);

        /// Alle Roblox-Prozesse mit RAM in Bytes, auch fremde und der im Hintergrund.
        /// Direkt ueber Windows: Process.GetProcessesByName sammelt von jedem Programm alles ein und braucht dafuer 75 ms, das hier 12 ms.
        public Dictionary<int, long> Snapshot()
        {
            Dictionary<int, long> r = new Dictionary<int, long>();
            int[] ids = new int[8192];
            int used, code;
            if (!K32EnumProcesses(ids, ids.Length * 4, out used)) return r;
            System.Text.StringBuilder path = new System.Text.StringBuilder(1024);
            string end = "\\" + processName + ".exe";
            for (int i = 0; i < used / 4; i++)
            {
                IntPtr p = OpenProcess(0x1000, false, ids[i]); // fremde Dienste lassen sich nicht oeffnen, Roblox schon
                if (p == IntPtr.Zero) continue;
                int length = path.Capacity;
                MemoryCounters m;
                if (QueryFullProcessImageNameW(p, 0, path, ref length) && path.ToString().EndsWith(end, StringComparison.OrdinalIgnoreCase) && GetExitCodeProcess(p, out code) && code == 259) // laeuft noch
                    r[ids[i]] = GetProcessMemoryInfo(p, out m, Marshal.SizeOf(typeof(MemoryCounters))) ? m.WorkingSet.ToInt64() : 0;
                CloseHandle(p);
            }
            return r;
        }

        /// Wartet auf ein neues Spielfenster, das nach kurzer Zeit noch da ist. Auf neue Prozesse zu achten reicht nicht:
        /// Liegt schon ein Roblox im Hintergrund, oeffnet der das Spiel, und der neue Prozess endet nach ein paar Sekunden.
        public async Task<bool> AttachNewAsync(long userId, Target target, ICollection<int> before, int timeoutSeconds, DateTime? opened = null)
        {
            DateTime launched = (opened ?? DateTime.UtcNow).AddSeconds(-1);
            for (int i = 0; i < timeoutSeconds * 2; i++)
            {
                await Task.Delay(500);
                foreach (int pid in Games().Keys.Where(x => !before.Contains(x)))
                {
                    await Task.Delay(2500);
                    if (WithWindow().Contains(pid) && Take(userId, pid, target, launched)) return true;
                }
            }
            return false;
        }

        bool Take(long userId, int pid, Target target, DateTime launched, long startedTicks = 0)
        {
            Process p;
            try { p = Process.GetProcessById(pid); } catch (ArgumentException) { return false; }
            try
            {
                if (!p.HasExited && p.ProcessName == processName && (startedTicks == 0 || p.StartTime.ToUniversalTime().Ticks == startedTicks))
                {
                    IntPtr keep = p.Handle; // Handle offen halten: PID bleibt reserviert, ExitCode lesbar
                    byUser[userId] = new Entry { P = p, Target = target, Start = p.StartTime.ToUniversalTime(), Launched = launched, SearchUntil = DateTime.UtcNow.AddMinutes(3) };
                    return true;
                }
            }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
            p.Dispose();
            return false;
        }

        /// Erkennt nach einem Neustart der App ein Fenster wieder, das noch offen ist
        public bool Adopt(long userId, RunInfo run, Target target)
        {
            return run != null && run.Started != 0 && WithWindow().Contains(run.Pid) && Take(userId, run.Pid, target, new DateTime(run.Launched, DateTimeKind.Utc), run.Started);
        }

        public RunInfo InfoOf(long userId)
        {
            Entry e = byUser[userId];
            return new RunInfo { Pid = e.P.Id, Started = e.Start.Ticks, Launched = e.Launched.Ticks, PlaceId = e.Target.PlaceId, ServerId = e.Target.Server == null ? "" : e.Target.Server.Id };
        }

        /// Ab wann im Protokoll nach dem Spiel zu suchen ist, null = nicht mehr suchen
        public DateTime? SearchFrom(long userId)
        {
            Entry e = byUser[userId];
            return DateTime.UtcNow < e.SearchUntil ? e.Launched : (DateTime?)null;
        }

        public bool IsRunning(long userId)
        {
            Entry e;
            return byUser.TryGetValue(userId, out e) && !e.P.HasExited;
        }

        public int Pid(long userId) { return IsRunning(userId) ? byUser[userId].P.Id : 0; }


        /// null = laeuft nicht
        public Target TargetOf(long userId) { return IsRunning(userId) ? byUser[userId].Target : null; }

        public IntPtr WindowOf(long userId)
        {
            if (!IsRunning(userId)) return IntPtr.Zero;
            using (Process p = Process.GetProcessById(byUser[userId].P.Id)) return p.MainWindowHandle;
        }

        /// Seit dem letzten Aufruf beendete Accounts. Absturz = von selbst beendet, mit Fehlercode.
        public List<ExitInfo> CollectExited()
        {
            List<ExitInfo> r = new List<ExitInfo>();
            // Nach dem Schliessen kann der Prozess ohne Fenster weiterleben. Der Account spielt dann trotzdem nicht mehr.
            HashSet<int> seen = WithWindow();
            foreach (KeyValuePair<long, Entry> p in byUser.Where(x => !x.Value.P.HasExited).ToList())
            {
                if (seen.Contains(p.Value.P.Id)) { p.Value.Hidden = null; continue; }
                if (p.Value.Hidden == null) p.Value.Hidden = DateTime.UtcNow;
                if (DateTime.UtcNow - p.Value.Hidden.Value < TimeSpan.FromSeconds(6)) continue;
                r.Add(new ExitInfo { UserId = p.Key, Target = p.Value.Target, Pid = p.Value.P.Id });
                p.Value.P.Dispose();
                byUser.Remove(p.Key);
            }
            foreach (KeyValuePair<long, Entry> p in byUser.Where(x => x.Value.P.HasExited).ToList())
            {
                r.Add(new ExitInfo { UserId = p.Key, Target = p.Value.Target, Pid = p.Value.P.Id, Crashed = !p.Value.Expected && p.Value.P.ExitCode != 0 });
                p.Value.P.Dispose();
                byUser.Remove(p.Key);
            }
            return r;
        }

        /// Ohne Multi-Roblox schliesst ein neuer Start das alte Fenster. Das ist dann kein Absturz.
        public void ExpectExits() { foreach (Entry e in byUser.Values) e.Expected = true; }

        public void Stop(long userId)
        {
            if (!IsRunning(userId)) return;
            byUser[userId].Expected = true;
            try { byUser[userId].P.Kill(); }
            catch (InvalidOperationException) { }
        }

        /// Beendet alle Spielfenster, auch im Infobereich. Roblox Studio heisst anders und bleibt offen.
        public void KillAll()
        {
            ExpectExits();
            foreach (Process p in Process.GetProcessesByName(processName))
            {
                try { p.Kill(); }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { }
                p.Dispose();
            }
        }

    }

    /// Sparmodus: niedrige Prioritaet und Windows' Energiesparmodus, wie im Task-Manager unter "Effizienzmodus".
    public static class PowerSaver
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Throttling { public uint Version, ControlMask, StateMask; }
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetProcessInformation(IntPtr process, int kind, ref Throttling info, int size);

        /// false = Windows oder Roblox laesst es nicht zu
        public static bool Set(int pid, bool on)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    p.PriorityClass = on ? ProcessPriorityClass.BelowNormal : ProcessPriorityClass.Normal;
                    Throttling t = new Throttling { Version = 1, ControlMask = on ? 1u : 0u, StateMask = on ? 1u : 0u };
                    SetProcessInformation(p.Handle, 4, ref t, 12); // gibt es erst ab Windows 10 1709
                    return true;
                }
            }
            catch (Win32Exception) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (ArgumentException) { return false; }
        }
    }

    /// Verteilt Fenster als Raster. Sind sie groesser als ihr Feld, ueberlappen sie gleichmaessig.
    public static class WindowGrid
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
        const uint NoSize = 1, NoMove = 2, NoZOrder = 4, NoActivate = 16, Async = 0x4000;

        public static void BringToFront(IntPtr h)
        {
            if (IsIconic(h)) ShowWindowAsync(h, 9);
            SetForegroundWindow(h);
        }

        public static int ForegroundPid()
        {
            int pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            return pid;
        }

        public static Point Position(Rectangle area, Size window, int cols, int rows, int index)
        {
            int c = index % cols, r = index / cols;
            int x = cols < 2 ? 0 : c * Math.Max(0, area.Width - window.Width) / (cols - 1);
            int y = rows < 2 ? 0 : r * Math.Max(0, area.Height - window.Height) / (rows - 1);
            return new Point(area.X + x, area.Y + y);
        }

        /// Wunschgroesse eines Fensters je nach Anordnung: "grid", "main" (das erste gross, der Rest rechts) oder "stack" (versetzt)
        public static Size Wanted(Rectangle area, string layout, int count, int index)
        {
            if (layout == "stack") return new Size(area.Width * 6 / 10, area.Height * 7 / 10);
            if (layout == "main" && count > 1)
                return index == 0 ? new Size(area.Width * 68 / 100, area.Height) : new Size(area.Width - area.Width * 68 / 100, area.Height / Math.Min(count - 1, 4));
            int cols = (int)Math.Ceiling(Math.Sqrt(count));
            return new Size(area.Width / cols, area.Height / ((count + cols - 1) / cols));
        }

        public static Point Place(Rectangle area, string layout, int count, int index, Size real)
        {
            if (layout == "stack")
            {
                int step = count < 2 ? 0 : Math.Min(44, Math.Max(0, Math.Min(area.Width - real.Width, area.Height - real.Height)) / (count - 1));
                return new Point(area.X + index * step, area.Y + index * step);
            }
            if (layout == "main" && count > 1)
                return index == 0 ? area.Location : new Point(Math.Max(area.X, area.Right - real.Width), Position(area, real, 1, count - 1, index - 1).Y);
            int cols = (int)Math.Ceiling(Math.Sqrt(count));
            return Position(area, real, cols, (count + cols - 1) / cols, index);
        }

        public static async Task ArrangeAsync(IList<IntPtr> windows, Rectangle area, string layout)
        {
            if (windows.Count == 0) return;
            for (int i = 0; i < windows.Count; i++)
            {
                Size s = Wanted(area, layout, windows.Count, i);
                ShowWindowAsync(windows[i], 9); // wiederherstellen, falls minimiert oder maximiert
                SetWindowPos(windows[i], IntPtr.Zero, 0, 0, s.Width, s.Height, NoMove | NoZOrder | NoActivate | Async);
            }
            await Task.Delay(500); // Roblox hat eine Mindestgroesse, daher die echte Groesse abwarten
            for (int i = 0; i < windows.Count; i++)
            {
                Rect r;
                if (!GetWindowRect(windows[i], out r)) continue;
                Point p = Place(area, layout, windows.Count, i, new Size(r.Right - r.Left, r.Bottom - r.Top));
                SetWindowPos(windows[i], IntPtr.Zero, p.X, p.Y, 0, 0, NoSize | NoZOrder | NoActivate | Async);
            }
        }
    }
}