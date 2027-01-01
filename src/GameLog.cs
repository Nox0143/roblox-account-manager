using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RobloxManager
{
    /// Liest mit, was Roblox selbst in sein Protokoll schreibt: auf welchem Server ein Account ist und ob die Verbindung weg ist.
    public class GameLog
    {
        public static readonly string DefaultDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs");
        /// So lange muss die Verbindung weg sein. Beim Wechsel zwischen Servern ist sie nur ganz kurz weg.
        public static int KickSeconds = 15;

        static readonly Regex FileName = new Regex(@"_(\d{8}T\d{6})Z_Player_[0-9A-Fa-f]+(_last)?\.log$");
        static readonly Regex Joining = new Regex(@"! Joining game '([0-9a-fA-F\-]{36})' place (\d+) at");

        public readonly string FilePath;
        public string JobId = "";
        public long PlaceId;
        public bool Left;   // ins Roblox-Menue zurueckgegangen
        long position;
        string rest = "";
        DateTime? lostAt;

        public GameLog(string path, long from = 0) { FilePath = path; position = from; }

        public bool Kicked { get { return lostAt != null && (DateTime.UtcNow - lostAt.Value).TotalSeconds >= KickSeconds; } }

        /// Die neuesten Protokolle im Ordner, das neueste zuerst
        public static List<string> Newest(string dir)
        {
            try
            {
                return !Directory.Exists(dir) ? new List<string>()
                    : Directory.GetFiles(dir, "*_Player_*.log").Where(x => FileName.IsMatch(x)).OrderByDescending(x => FileName.Match(x).Groups[1].Value).Take(40).ToList();
            }
            catch (IOException) { return new List<string>(); }
            catch (UnauthorizedAccessException) { return new List<string>(); }
        }

        /// Der Zeitstempel im Dateinamen entspricht dem Start des Prozesses.
        public static GameLog Find(string dir, DateTime startUtc, ICollection<string> taken)
        {
            if (!Directory.Exists(dir)) return null;
            string best = null;
            double bestDiff = 20;
            foreach (string f in Directory.GetFiles(dir, "*_Player_*.log"))
            {
                Match m = FileName.Match(f);
                if (!m.Success || taken.Contains(f)) continue;
                DateTime t;
                if (!DateTime.TryParseExact(m.Groups[1].Value, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out t)) continue;
                double diff = (t - startUtc).TotalSeconds;
                if (diff < -2 || Math.Abs(diff) >= bestDiff) continue;
                bestDiff = Math.Abs(diff);
                best = f;
            }
            return best == null ? null : new GameLog(best);
        }

        /// Liest nur, was seit dem letzten Mal dazugekommen ist.
        public void Update()
        {
            try
            {
                using (FileStream s = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (s.Length < position) { position = 0; rest = ""; }
                    s.Position = position;
                    byte[] buffer = new byte[Math.Min(s.Length - position, 4 << 20)];
                    int n = s.Read(buffer, 0, buffer.Length);
                    position += n;
                    string[] lines = (rest + Encoding.UTF8.GetString(buffer, 0, n)).Split('\n');
                    rest = lines[lines.Length - 1];
                    for (int i = 0; i < lines.Length - 1; i++) Line(lines[i]);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void Line(string l)
        {
            Match m = Joining.Match(l);
            if (m.Success)
            {
                JobId = m.Groups[1].Value;
                PlaceId = long.Parse(m.Groups[2].Value);
                Left = false;
                lostAt = null;
            }
            else if (l.Contains("returnToLuaApp:") || l.Contains("leaveUGCGameInternal") || l.Contains("shutDown:"))
            {
                Left = JobId != "" || Left;
                JobId = ""; // selbst verlassen
                lostAt = null;
            }
            else if (JobId != "" && lostAt == null && (l.Contains("Client:Disconnect") || l.Contains("Sending disconnect with reason"))) lostAt = DateTime.UtcNow;
        }
    }

    /// Sucht in den Protokollen nach neuen Spielen. Merkt sich, wie weit jede Datei schon gelesen ist, und laeuft im Hintergrund.
    public class LogScan
    {
        class Seen { public long Position; public readonly List<KeyValuePair<DateTime, long>> Joins = new List<KeyValuePair<DateTime, long>>(); } // Zeit -> Stelle davor

        static readonly Regex JoinTime = new Regex(@"^(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d+)?)Z[^\n]*! Joining game '", RegexOptions.Multiline);
        public readonly string Dir;
        readonly Dictionary<string, Seen> seen = new Dictionary<string, Seen>();
        readonly object gate = new object();
        bool marked;

        public LogScan(string dir) { Dir = dir; }

        /// Direkt vor einem Start. Beim ersten Mal ist alles uninteressant, was schon dasteht. Spaeter wird gelesen:
        /// In einer neuen Datei kann das Spiel des Accounts davor stehen, das noch niemand gesehen hat.
        public void Mark()
        {
            lock (gate)
            {
                bool first = !marked;
                marked = true;
                foreach (string f in GameLog.Newest(Dir).Where(x => !seen.ContainsKey(x)).ToList())
                {
                    if (!first) { Read(f); continue; }
                    try { using (FileStream s = Open(f)) seen[f] = new Seen { Position = s.Length }; }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        static FileStream Open(string file) { return new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }

        /// Sucht das Protokoll, in dem als Erstes nach dem Start ein Spiel betreten wurde.
        /// Die Startzeit des Prozesses taugt dafuer nicht: Roblox uebergibt ein neues Spiel gern an einen alten Prozess im Hintergrund.
        public GameLog FindJoin(DateTime launchedUtc, ICollection<string> taken)
        {
            lock (gate)
            {
                string best = null;
                KeyValuePair<DateTime, long> first = new KeyValuePair<DateTime, long>(DateTime.MaxValue, 0);
                foreach (string f in GameLog.Newest(Dir))
                {
                    Read(f);
                    if (taken.Contains(f) || !seen.ContainsKey(f)) continue;
                    foreach (KeyValuePair<DateTime, long> j in seen[f].Joins.Where(x => x.Key >= launchedUtc && x.Key < first.Key)) { first = j; best = f; }
                }
                return best == null ? null : new GameLog(best, first.Value);
            }
        }

        void Read(string file)
        {
            try
            {
                using (FileStream s = Open(file))
                {
                    Seen x;
                    if (!seen.TryGetValue(file, out x)) seen[file] = x = new Seen { Position = Math.Max(0, s.Length - (2 << 20)) };
                    if (s.Length < x.Position) x.Position = 0;
                    byte[] buffer = null;
                    while (s.Length > x.Position)
                    {
                        s.Position = x.Position;
                        if (buffer == null) buffer = new byte[Math.Min(s.Length - x.Position, 2 << 20)];
                        int n = s.Read(buffer, 0, buffer.Length), end = Array.LastIndexOf(buffer, (byte)'\n', Math.Max(0, n - 1), n) + 1;
                        if (end == 0 && n < 2 << 20) return; // die letzte Zeile ist noch nicht fertig
                        if (end == 0) end = n;
                        foreach (Match m in JoinTime.Matches(Encoding.UTF8.GetString(buffer, 0, end)))
                            x.Joins.Add(new KeyValuePair<DateTime, long>(DateTime.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal), x.Position));
                        x.Position += end;
                        if (s.Length - x.Position > buffer.Length) buffer = null;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
