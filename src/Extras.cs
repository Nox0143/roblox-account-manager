using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Roblox Account Manager")]
[assembly: AssemblyProduct("Roblox Account Manager")]
[assembly: AssemblyVersion("1.16.0.0")]
[assembly: AssemblyInformationalVersion("1.16")]

namespace RobloxManager
{
    /// Texte ausserhalb der Oberflaeche. Alle anderen uebersetzt ui/lang.js.
    public static class L
    {
        public static bool English;
        public static string T(string german, string english) { return English ? english : german; }
    }

    public class UpdateInfo
    {
        public string Version, Page, Notes;
        public string Url, Sha; // leer = nur die Seite oeffnen, die App kann es nicht selbst einspielen
    }

    /// Sucht nach einer neuen Version und spielt sie ein. Dafuer muss die App bei GitHub unter "Releases" liegen.
    public static class Updates
    {
        public static string Repo = "Nox0143/roblox-account-manager";   // "Name/Projekt" bei GitHub, leer = aus
        public static Func<string, System.Threading.Tasks.Task<string>> Fetch = RobloxApi.TextAsync;

        public static Func<string, System.Threading.Tasks.Task<byte[]>> Load = LoadAsync;

        class Asset { public string name { get; set; } public string browser_download_url { get; set; } public string digest { get; set; } }
        class Release { public string tag_name { get; set; } public string html_url { get; set; } public string body { get; set; } public List<Asset> assets { get; set; } }

        static bool Ours(string url, string path) { return (url ?? "").StartsWith("https://github.com/" + Repo + "/" + path, StringComparison.OrdinalIgnoreCase); }

        /// null = nichts Neues. Wirft WebException, wenn GitHub nicht erreichbar ist.
        public static async System.Threading.Tasks.Task<UpdateInfo> CheckAsync(string current)
        {
            if (Repo == "") return null;
            Release r;
            string reply = await Fetch("https://api.github.com/repos/" + Repo + "/releases/latest");
            try { r = new JavaScriptSerializer().Deserialize<Release>(reply); }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            Version now, latest;
            if (r == null || !Version.TryParse((r.tag_name ?? "").TrimStart('v', 'V'), out latest) || !Version.TryParse(current, out now) || latest <= now || !Ours(r.html_url, "")) return null;
            UpdateInfo u = new UpdateInfo { Version = latest.ToString(), Page = r.html_url, Notes = (r.body ?? "").Replace("\r", "").Replace("**", "").Trim() };
            if (u.Notes.Length > 1500) u.Notes = Short.Clip(u.Notes, 1500) + " …";
            Asset a = (r.assets ?? new List<Asset>()).FirstOrDefault(x => (x.name ?? "").EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                && Ours(x.browser_download_url, "releases/download/") && Regex.IsMatch(x.digest ?? "", "^sha256:[0-9a-f]{64}$"));
            if (a != null) { u.Url = a.browser_download_url; u.Sha = a.digest.Substring(7); }
            return u;
        }

        static async System.Threading.Tasks.Task<byte[]> LoadAsync(string url)
        {
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
            using (System.Net.WebClient web = new System.Net.WebClient())
            {
                web.Headers[System.Net.HttpRequestHeader.UserAgent] = "AccountManager";
                System.Threading.Tasks.Task<byte[]> reply = web.DownloadDataTaskAsync(url);
                if (await System.Threading.Tasks.Task.WhenAny(reply, System.Threading.Tasks.Task.Delay(180000)) == reply) return await reply;
                System.Threading.Tasks.Task ignore = reply.ContinueWith(t => t.Exception, System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
                web.CancelAsync();
                throw new System.Net.WebException("Zeit abgelaufen");
            }
        }

        /// Laedt die neue EXE und prueft, ob sie vollstaendig ist und wirklich die angekuendigte Version enthaelt.
        public static async System.Threading.Tasks.Task DownloadAsync(UpdateInfo u, string target)
        {
            byte[] data = await Load(u.Url);
            string sha;
            using (SHA256 h = SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
            if (sha != u.Sha) throw new System.IO.InvalidDataException(L.T("Die Datei kam beschädigt an.", "The file arrived damaged."));
            System.IO.File.WriteAllBytes(target, data);
            System.Diagnostics.FileVersionInfo v = System.Diagnostics.FileVersionInfo.GetVersionInfo(target);
            if (v.ProductName == "Roblox Account Manager" && v.ProductVersion == u.Version) return;
            System.IO.File.Delete(target);
            throw new System.IO.InvalidDataException(L.T("In der Datei steckt eine andere Version.", "The file contains a different version."));
        }

        /// Eine laufende EXE laesst sich nicht ueberschreiben, aber umbenennen. Die alte bleibt als ".old", bis die neue laeuft.
        public static void Replace(string exe, string fresh)
        {
            System.IO.File.Delete(exe + ".old");
            System.IO.File.Move(exe, exe + ".old");
            try { System.IO.File.Move(fresh, exe); }
            catch (Exception) { System.IO.File.Move(exe + ".old", exe); throw; }
        }

        public static void Undo(string exe)
        {
            System.IO.File.Delete(exe);
            System.IO.File.Move(exe + ".old", exe);
        }

        public static void CleanUp(string exe)
        {
            foreach (string f in new[] { exe + ".old", exe + ".new" })
            {
                try { System.IO.File.Delete(f); }
                catch (System.IO.IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    public static class Memory
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct Status { public uint Length, Load; public ulong Total, Free, TotalPage, FreePage, TotalVirtual, FreeVirtual, Extended; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Status s);

        /// Freier Arbeitsspeicher in MB, auf 256 gerundet, damit die Oberflaeche nicht staendig neu zeichnet. 0 = unbekannt
        public static long FreeMb()
        {
            Status s = new Status { Length = 64 };
            return GlobalMemoryStatusEx(ref s) ? (long)(s.Free / 1048576 / 256 * 256) : 0;
        }
    }

    /// Sperrt nur die Oberflaeche. Die Dateien auf der Festplatte verschluesselt die PIN nicht.
    public static class Pin
    {
        const int Rounds = 200000;

        public static bool Valid(string pin) { return Regex.IsMatch(pin ?? "", "^[0-9]{4,12}$"); }

        static byte[] Derive(string pin, byte[] salt)
        {
            using (Rfc2898DeriveBytes d = new Rfc2898DeriveBytes(pin, salt, Rounds, HashAlgorithmName.SHA256)) return d.GetBytes(32);
        }

        public static string Make(string pin)
        {
            byte[] salt = new byte[16];
            using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(salt);
            return Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(Derive(pin, salt));
        }

        public static bool Check(string pin, string stored)
        {
            string[] p = stored.Split(':');
            return Valid(pin) && p.Length == 2 && Convert.ToBase64String(Derive(pin, Convert.FromBase64String(p[0]))) == p[1];
        }
    }

    /// Start mit Windows, nur fuer den eigenen Benutzer
    public static class Autostart
    {
        public static string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "RobloxAccountManager";
        static string Command { get { return "\"" + Application.ExecutablePath + "\" --tray"; } }

        public static bool Enabled
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath)) return k != null && k.GetValue(Name) != null; }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
                    if (value) k.SetValue(Name, Command); else k.DeleteValue(Name, false);
            }
        }

        /// Wurde die EXE verschoben, zeigt der Eintrag danach wieder auf die richtige Datei.
        public static void Refresh() { if (Enabled) Enabled = true; }
    }

    public class BackupFile
    {
        public string App { get; set; }
        public AppData Data { get; set; }
    }

    /// Sicherung ohne Logins und ohne PIN
    public static class Backup
    {
        const string Marker = "RobloxAccountManager";

        public static string Create(AppData data)
        {
            JavaScriptSerializer j = Json.Make();
            AppData copy = j.Deserialize<AppData>(j.Serialize(data));
            foreach (Account a in copy.Accounts) a.Profile = null;
            copy.Settings.PinHash = null;
            return j.Serialize(new BackupFile { App = Marker, Data = copy });
        }

        static string Clip(string s, int max) { return Short.Clip(s, max); }

        /// Ergaenzt die vorhandenen Daten. Zurueck kommt die Zahl der Accounts, die neu eingeloggt werden muessen.
        public static int Merge(Store store, string text)
        {
            BackupFile b = null;
            try { b = Json.Make().Deserialize<BackupFile>(text); }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (FormatException) { }
            catch (OverflowException) { }
            if (b == null || b.App != Marker || b.Data == null || b.Data.Accounts == null || b.Data.Servers == null
                || b.Data.Presets == null || b.Data.Places == null || b.Data.Settings == null)
                throw new FormatException("Das ist keine Sicherung vom Account Manager.");
            AppData to = store.Data, from = b.Data;
            from.Accounts.RemoveAll(x => x == null);
            from.Servers.RemoveAll(x => x == null);
            from.Presets.RemoveAll(x => x == null);
            from.Places.RemoveAll(x => x == null);
            from.Repair();

            int added = 0;
            foreach (Account x in from.Accounts.Where(x => x.UserId > 0))
            {
                Account a = to.Accounts.FirstOrDefault(y => y.UserId == x.UserId);
                if (a == null)
                {
                    a = new Account { UserId = x.UserId, Name = Clip(x.Name, 40), Profile = Store.NewProfileName() };
                    to.Accounts.Add(a);
                    added++;
                }
                a.Nick = Clip(x.Nick, 40);
                a.Note = Clip(x.Note, 80);
                a.Color = Account.Colors.Contains(x.Color) ? x.Color : "";
                a.HideName = x.HideName;
                a.Favorite = x.Favorite;
                a.Muted = x.Muted;

                a.OwnPlace = Math.Max(0, x.OwnPlace);
                a.OwnPlaceName = Clip(x.OwnPlaceName, 100);
                a.LastStarted = Math.Max(a.LastStarted, x.LastStarted);
                if (x.PlayedTotal > a.PlayedTotal)
                {
                    a.PlayedTotal = x.PlayedTotal;
                    a.PlayedDays = x.PlayedDays;
                    a.PlayedGames = x.PlayedGames;
                }
            }

            Dictionary<string, string> ids = new Dictionary<string, string>(); // Server-Kennung in der Sicherung -> hier
            foreach (PrivateServer x in from.Servers)
            {
                if (x.Id == null || !Regex.IsMatch(x.LinkCode ?? "", @"^[\w\-]*$") || !Regex.IsMatch(x.ShareCode ?? "", @"^\w*$")
                    || string.IsNullOrEmpty(x.LinkCode) && string.IsNullOrEmpty(x.ShareCode)) continue;
                PrivateServer s = to.Servers.FirstOrDefault(y => y.SameLink(x));
                if (s == null)
                {
                    s = new PrivateServer { Id = Store.NewProfileName(), PlaceId = Math.Max(0, x.PlaceId), LinkCode = x.LinkCode, ShareCode = x.ShareCode,
                        GameName = Clip(x.GameName, 100), LastUsed = x.LastUsed };
                    to.Servers.Add(s);
                }
                s.Name = Clip(x.Name, 40);
                s.Favorite = x.Favorite;
                ids[x.Id] = s.Id;
            }

            foreach (Preset x in from.Presets.Where(x => Regex.IsMatch(x.Id ?? "", "^[0-9a-f]{12}$")))
            {
                to.Presets.RemoveAll(y => y.Id == x.Id);
                Preset p = new Preset { Id = x.Id,
                    StartAt = Preset.IsTime(x.StartAt) ? x.StartAt : "", StopAfter = Math.Max(0, Math.Min(1440, x.StopAfter)),
                    Days = (x.Days ?? new List<int>()).Where(d => d >= 1 && d <= 7).Distinct().ToList(),
 Name = Clip(x.Name, 40), PlaceId = Math.Max(0, x.PlaceId), PlaceName = Clip(x.PlaceName, 100),
                    ServerId = ids.ContainsKey(x.ServerId ?? "") ? ids[x.ServerId] : "",
                    Accounts = (x.Accounts ?? new List<long>()).Where(i => to.Accounts.Any(a => a.UserId == i)).Distinct().ToList() };
                p.SkipIfPast(DateTime.Now);
                to.Presets.Add(p);
            }
            foreach (Folder x in from.Folders.Where(x => x.Name != ""))
            {
                x.ServerId = ids.ContainsKey(x.ServerId) ? ids[x.ServerId] : "";
                Folder mine = to.Folders.FirstOrDefault(y => y.Id == x.Id) ?? to.Folders.FirstOrDefault(y => string.Equals(y.Name, x.Name, StringComparison.CurrentCultureIgnoreCase));
                if (mine == null) { to.Folders.Add(x); continue; }
                x.Id = mine.Id;
                x.Accounts = x.Accounts.Union(mine.Accounts).ToList();
                to.Folders[to.Folders.IndexOf(mine)] = x;
            }
            foreach (Place x in from.Places.Where(x => x.Id > 0 && to.Places.Count < Store.MaxPlaces && !to.Places.Any(y => y.Id == x.Id)).ToList())
                to.Places.Add(new Place { Id = x.Id, Name = Clip(x.Name, 100), LastPlayed = x.LastPlayed, Favorite = x.Favorite, Rank = x.Favorite && x.Rank > 0 ? Math.Min(x.Rank, 1000) + 1000 : 0 }); // hinter die eigenen
            store.RankFavorites();
            foreach (KeyValuePair<string, string> x in from.GameNames ?? new Dictionary<string, string>())
                if (!to.GameNames.ContainsKey(x.Key)) to.GameNames[x.Key] = Clip(x.Value, 100);

            Settings n = from.Settings, o = to.Settings;
            n.MultiRoblox = o.MultiRoblox; // bleibt, wie es gerade ist
            n.PinHash = o.PinHash;
            n.NewsSeen = o.NewsSeen;
            n.Repair(o, System.IO.File.Exists(store.BackgroundPath));
            to.Settings = n;
            store.Save();
            return added;
        }
    }
}
