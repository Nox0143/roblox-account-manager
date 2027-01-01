using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RobloxManager
{
    /// Sucht oeffentliche Server aus. Alle Accounts eines Starts teilen sich dieselbe Auswahl.
    public class ServerChoice
    {
        public class Group { public string JobId = ""; public int Seats, Waiting; public readonly HashSet<long> Members = new HashSet<long>(); }

        public readonly string Mode; // "empty", "together" oder "spread"
        public readonly HashSet<string> Avoid = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool Told;
        readonly Dictionary<long, Group> groups = new Dictionary<long, Group>();

        public ServerChoice(string mode) { Mode = mode; }

        /// null = Roblox entscheidet
        public static ServerChoice From(string pick) { return pick == "empty" || pick == "together" || pick == "spread" ? new ServerChoice(pick) : null; }

        public Group Of(long place)
        {
            Group g;
            if (!groups.TryGetValue(place, out g)) groups[place] = g = new Group();
            return g;
        }

        /// Jeder fuer sich: der leerste Server, auf den die App noch niemanden geschickt hat. null = keiner frei
        public OpenServer Emptiest(List<OpenServer> open, IEnumerable<string> taken)
        {
            HashSet<string> no = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
            OpenServer best = open.Where(s => s.Free > 0 && !Avoid.Contains(s.id) && !no.Contains(s.id)).OrderBy(s => s.Players).FirstOrDefault();
            if (best != null) Avoid.Add(best.id);
            return best;
        }

        /// Alle zusammen. note: was man dazu wissen sollte, sonst leer
        public OpenServer Together(List<OpenServer> open, long place, long user, out string note)
        {
            note = "";
            Group g = Of(place);
            OpenServer now = open.FirstOrDefault(s => string.Equals(s.id, g.JobId, StringComparison.OrdinalIgnoreCase));
            // Volle Server fehlen in der Liste. Kommt nur ein Teil aller Server, sagt das Fehlen nichts.
            bool full = now == null ? open.Count < OpenServer.Page : now.Free <= 0, member = g.Members.Contains(user);
            if (g.JobId != "" && !full && (member || g.Seats > 0))
            {
                if (!member) { g.Members.Add(user); g.Seats--; g.Waiting--; }
                return now ?? new OpenServer { id = g.JobId };
            }
            int need = Math.Max(1, g.Waiting), size = open.Count == 0 ? 0 : open.Max(s => s.maxPlayers);
            List<OpenServer> others = open.Where(s => s.Free > 0 && !string.Equals(s.id, g.JobId, StringComparison.OrdinalIgnoreCase)).ToList();
            OpenServer best = others.Where(s => s.Free >= Math.Min(need, size)).OrderBy(s => s.Players).FirstOrDefault() ?? others.OrderByDescending(s => s.Free).FirstOrDefault();
            if (best == null) return null;
            if (need > best.Free && g.JobId == "") note = "Auf einen Server passen hier nur " + best.Free + " Accounts. Die anderen kommen auf einen zweiten.";
            else if (g.JobId != "" && g.Waiting > 0) note = "Der Server ist voll. Die restlichen Accounts kommen auf einen anderen.";
            g.JobId = best.id;
            g.Members.Clear();
            g.Members.Add(user);
            g.Seats = Math.Min(best.Free, need) - 1;
            g.Waiting--;
            return best;
        }
    }

    public partial class MainForm
    {
        internal readonly Dictionary<long, DateTime> endAt = new Dictionary<long, DateTime>(); // Account -> soll dann beendet werden (UTC)

        static StartOptions ReadOptions(Dictionary<string, object> m)
        {
            StartOptions o = new StartOptions { Pick = m["pick"] as string ?? "", JobId = "", StopAfter = Convert.ToInt32(m["stopAfter"]) };
            System.Text.RegularExpressions.Match id = System.Text.RegularExpressions.Regex.Match(m.ContainsKey("job") ? m["job"] as string ?? "" : "", @"[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}");
            if (id.Success) o.JobId = id.Value;
            o.Repair();
            return o;
        }

        /// Ergaenzt ein Ziel um die Startoptionen
        static Target With(Target t, StartOptions o, ServerChoice c, bool chosen)
        {
            if (o == null) return t;
            t.StopAfter = o.StopAfter;
            if (t.Server != null || t.Menu || t.FollowId != 0) return t;
            t.Choice = c;
            if (o.Pick == "id" && chosen) t.JobId = o.JobId; // die ID gehoert zum rechts gewaehlten Spiel
            return t;
        }

        /// Sucht kurz vor dem Start den Server aus. Klappt es nicht, entscheidet Roblox wie sonst auch.
        async Task ChooseServer(Account a, Target t)
        {
            if (t.Choice == null || t.Server != null || t.PlaceId == 0) return;
            List<OpenServer> open = new List<OpenServer>();
            try { open = await RobloxApi.Servers(t.PlaceId); }
            catch (System.Net.WebException) { }
            string note = "";
            OpenServer s = t.Choice.Mode == "together" ? t.Choice.Together(open, t.PlaceId, a.UserId, out note)
                : t.Choice.Emptiest(open, t.Choice.Mode == "spread" ? games.Values.Select(g => g.JobId) : new string[0]);
            t.JobId = s == null ? null : s.id;
            if (s == null && !t.Choice.Told) { t.Choice.Told = true; note = "Gerade kein passender Server gefunden. Roblox sucht selbst einen aus."; }
            if (note != "") Log(note, "");
        }

        /// Welches Spiel ein laufender Account gerade spielt. Ein Bereich desselben Spiels zaehlt als das Spiel selbst.
        long CurrentPlace(Account a)
        {
            GameLog g;
            Target t = tracker.TargetOf(a.UserId);
            if (t == null) return 0;
            if (!games.TryGetValue(a.UserId, out g) || g.PlaceId == 0 || g.PlaceId == t.PlaceId) return t.PlaceId;
            string name = NameOf(g.PlaceId);
            return t.PlaceId != 0 && (name == "" || name == NameOf(t.PlaceId)) ? t.PlaceId : g.PlaceId;
        }

        void CopyServer(Account a)
        {
            GameLog g;
            if (!games.TryGetValue(a.UserId, out g) || g.JobId == "") { Log("{name} ist gerade auf keinem Server. Warte, bis das Spiel geladen ist.", "err", a); return; }
            CopyText(g.JobId);
        }

        /// Beendet Accounts, deren Zeit um ist
        void StopFinished()
        {
            List<Account> over = store.Data.Accounts.Where(a => endAt.ContainsKey(a.UserId) && DateTime.UtcNow >= endAt[a.UserId] && tracker.IsRunning(a.UserId)).ToList();
            foreach (Account a in over) { endAt.Remove(a.UserId); Log("{name}: Die eingestellte Zeit ist um.", "", a); }
            StopAccounts(over);
        }
    }
}
