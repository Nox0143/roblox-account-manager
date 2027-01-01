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

        public GameLog(string path) { FilePath = path; }

        public bool Kicked { get { return lostAt != null && (DateTime.UtcNow - lostAt.Value).TotalSeconds >= KickSeconds; } }

        static readonly Regex JoinTime = new Regex(@"^(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d+)?)Z[^\n]*! Joining game '", RegexOptions.Multiline);

        /// Sucht das Protokoll, in dem als Erstes nach dem Start ein Spiel betreten wurde.
        /// Die Startzeit des Prozesses taugt dafuer nicht: Roblox uebergibt ein neues Spiel gern an einen alten Prozess im Hintergrund.
        public static GameLog FindJoin(string dir, DateTime launchedUtc, ICollection<string> taken)
        {
            if (!Directory.Exists(dir)) return null;
            string best = null;
            DateTime first = DateTime.MaxValue;
            foreach (string f in Directory.GetFiles(dir, "*_Player_*.log").Where(x => FileName.IsMatch(x) && !taken.Contains(x)).OrderByDescending(x => FileName.Match(x).Groups[1].Value).Take(25))
            {
                foreach (Match m in JoinTime.Matches(Tail(f)))
                {
                    DateTime t = DateTime.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
                    if (t < launchedUtc || t >= first) continue;
                    first = t;
                    best = f;
                }
            }
            return best == null ? null : new GameLog(best);
        }

        static string Tail(string file)
        {
            try
            {
                using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    s.Position = Math.Max(0, s.Length - (2 << 20));
                    using (StreamReader r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
                }
            }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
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
}
