using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace RobloxManager
{
    /// Ohne die Grenze von 2 MB, die .NET sonst setzt
    public static class Json
    {
        public static JavaScriptSerializer Make() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }
    }

    public static class Short
    {
        /// Kuerzt Text, ohne ein Emoji zu zerschneiden
        public static string Clip(string s, int max)
        {
            s = (s ?? "").Trim();
            return s.Length <= max ? s : s.Substring(0, char.IsHighSurrogate(s[max - 1]) ? max - 1 : max);
        }

        // Feste Schreibweise: manche Laender zaehlen Jahre anders, daraus wuerden unbrauchbare Schluessel.
        public static string Day(DateTime d) { return d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture); }
        public static string Month(DateTime d) { return d.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture); }
        public static string Time(DateTime d) { return d.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture); }
    }

    public class RunInfo
    {
        public long StopAt { get; set; }     // soll dann beendet werden, UTC-Ticks, 0 = nie
        public int Pid { get; set; }
        public long Started { get; set; }    // Startzeit des Prozesses, UTC-Ticks: Windows vergibt Prozessnummern neu
        public long Launched { get; set; }   // wann die App gestartet hat, UTC-Ticks
        public long PlaceId { get; set; }
        public string ServerId { get; set; }
    }

    /// Womit ein Account zuletzt gestartet wurde, fuer "Letzte Runde"
    public class RoundItem
    {
        public long UserId { get; set; }
        public long PlaceId { get; set; }
        public string ServerId { get; set; }
        public long FollowId { get; set; }
        public string FollowName { get; set; }
        public bool Menu { get; set; }
        public string Pick { get; set; }      // Serverwahl, siehe StartOptions
        public int StopAfter { get; set; }
    }

    /// Zusaetzliches beim Starten. Gilt fuer den grossen Knopf oder fuer einen Ordner.
    public class StartOptions
    {
        public static readonly string[] Picks = { "", "empty", "together", "spread", "id" };
        public string Pick { get; set; }      // leer = Roblox entscheidet
        public string JobId { get; set; }     // nur bei "id": genau dieser Server
        public int StopAfter { get; set; }    // Minuten, 0 = nie
        public StartOptions() { Pick = JobId = ""; }

        public void Repair()
        {
            Guid id;
            JobId = Guid.TryParse(JobId, out id) ? id.ToString() : "";
            if (!Picks.Contains(Pick) || Pick == "id" && JobId == "") Pick = "";
            if (Pick != "id") JobId = "";
            StopAfter = Math.Max(0, Math.Min(1440, StopAfter));
        }
    }

    /// Ein Ordner in der Accountliste. Ein Account kann in mehreren liegen.
    public class Folder
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Color { get; set; }
        public bool Closed { get; set; }
        public List<long> Accounts { get; set; }  // in der Reihenfolge, wie sie im Ordner stehen
        public long PlaceId { get; set; }         // 0 = nur zum Sortieren
        public string PlaceName { get; set; }
        public string ServerId { get; set; }      // Privatserver, leer = keiner
        public StartOptions Options { get; set; }
        public Folder() { Accounts = new List<long>(); Name = Color = PlaceName = ServerId = ""; Options = new StartOptions(); }

        public void Repair(AppData data)
        {
            if (!Regex.IsMatch(Id ?? "", "^[0-9a-f]{12}$")) Id = Store.NewProfileName();
            Name = Short.Clip(Name, 40);
            Color = Account.Colors.Contains(Color) ? Color : "";
            Accounts = (Accounts ?? new List<long>()).Where(i => data.Accounts.Any(a => a.UserId == i)).Distinct().ToList();
            PlaceId = Math.Max(0, PlaceId);
            PlaceName = Short.Clip(PlaceName, 100);
            if (!data.Servers.Any(s => s.Id == ServerId)) ServerId = "";
            (Options = Options ?? new StartOptions()).Repair();
            if (Options.Pick == "id") Options = new StartOptions { StopAfter = Options.StopAfter };
        }
    }

    public class Account
    {
        public static readonly string[] Colors = { "red", "orange", "yellow", "green", "blue", "purple", "pink" };
        public string Note { get; set; }
        public string Color { get; set; }         // einer aus Colors oder leer
        public long UserId { get; set; }
        public string Name { get; set; }
        public string Nick { get; set; }
        public bool HideName { get; set; }
        public bool Favorite { get; set; }
        public List<string> Groups { get; set; }  // gab es bis 1.15, daraus werden beim Laden Ordner
        public long OwnPlace { get; set; }        // 0 = das rechts gewaehlte Spiel
        public string OwnPlaceName { get; set; }
        public long LastStarted { get; set; }     // Unix-Zeit in ms, 0 = nie
        public string Profile { get; set; }       // Ordnername unter "profiles"
        public bool Muted { get; set; }
        public RunInfo Run { get; set; }          // zuletzt gestartetes Fenster, damit die App es nach einem Neustart wiedererkennt
        public double PlayedTotal { get; set; }                     // Sekunden
        public Dictionary<string, double> PlayedDays { get; set; }  // "2027-01-31" -> Sekunden, nach gut einem Monat zusammengefasst zu "2027-01"
        public Dictionary<string, Dictionary<string, double>> PlayedGames { get; set; }  // Tag oder Monat -> Place-ID -> Sekunden
        public Account()
        {
            Groups = new List<string>();
            PlayedDays = new Dictionary<string, double>();
            PlayedGames = new Dictionary<string, Dictionary<string, double>>();
        }

        public void AddPlayed(DateTime day, double seconds, long placeId = 0)
        {
            string key = Short.Day(day);
            Add(PlayedDays, key, seconds);
            PlayedTotal += seconds;
            if (placeId != 0) AddGame(key, placeId.ToString(), seconds);
            Compact(day);
        }

        static void Add(Dictionary<string, double> d, string key, double seconds) { d[key] = (d.ContainsKey(key) ? d[key] : 0) + seconds; }

        void AddGame(string key, string place, double seconds)
        {
            if (!PlayedGames.ContainsKey(key)) PlayedGames[key] = new Dictionary<string, double>();
            Add(PlayedGames[key], place, seconds);
        }

        /// Alte Tage werden zu Monaten zusammengefasst, nach gut einem Jahr fallen sie weg.
        void Compact(DateTime today)
        {
            string day = Short.Day(today.AddDays(-32)), month = Short.Month(today.AddMonths(-13)), late = Short.Day(today.AddDays(2));
            foreach (string k in PlayedDays.Keys.Where(x => string.CompareOrdinal(x, late) > 0).ToList()) PlayedDays.Remove(k); // Datum falsch gestellt
            foreach (string k in PlayedGames.Keys.Where(x => string.CompareOrdinal(x, late) > 0).ToList()) PlayedGames.Remove(k);
            foreach (string k in PlayedDays.Keys.Where(x => x.Length == 10 && string.CompareOrdinal(x, day) < 0).ToList())
            {
                Add(PlayedDays, k.Substring(0, 7), PlayedDays[k]);
                PlayedDays.Remove(k);
            }
            foreach (string k in PlayedGames.Keys.Where(x => x.Length == 10 && string.CompareOrdinal(x, day) < 0).ToList())
            {
                foreach (KeyValuePair<string, double> g in PlayedGames[k].ToList()) AddGame(k.Substring(0, 7), g.Key, g.Value);
                PlayedGames.Remove(k);
            }
            foreach (string k in PlayedDays.Keys.Where(x => x.Length == 7 && string.CompareOrdinal(x, month) < 0).ToList()) PlayedDays.Remove(k);
            foreach (string k in PlayedGames.Keys.Where(x => x.Length == 7 && string.CompareOrdinal(x, month) < 0).ToList()) PlayedGames.Remove(k);
        }

        public double PlayedSince(DateTime day)
        {
            string from = Short.Day(day);
            return PlayedDays.Where(x => string.CompareOrdinal(x.Key, from) >= 0).Sum(x => x.Value);
        }
    }

    public class Place
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public long LastPlayed { get; set; }   // 0 = nur angeheftet
        public bool Favorite { get; set; }
        public int Rank { get; set; }          // Platz unter den Lieblingsspielen, 0 = noch keiner
    }

    public class PrivateServer
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string GameName { get; set; }
        public long PlaceId { get; set; }      // 0 = Freigabe-Link noch nicht aufgeloest
        public string LinkCode { get; set; }
        public string ShareCode { get; set; }
        public bool Favorite { get; set; }
        public long LastUsed { get; set; }
        public string State { get; set; }      // "ok", "bad" oder leer = ungeprueft

        public bool SameLink(PrivateServer o)
        {
            return (!string.IsNullOrEmpty(ShareCode) && ShareCode == o.ShareCode) || (!string.IsNullOrEmpty(LinkCode) && LinkCode == o.LinkCode);
        }
    }

    /// Start-Profil: Accounts, Spiel und Server als Paket
    public class Preset
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public List<long> Accounts { get; set; }
        public long PlaceId { get; set; }      // 0 = jeder Account startet sein eigenes Spiel
        public string PlaceName { get; set; }
        public string ServerId { get; set; }   // leer = oeffentlicher Server
        public string StartAt { get; set; }    // "20:00" oder leer = kein Zeitplan
        public List<int> Days { get; set; }    // 1 = Montag ... 7 = Sonntag, leer = jeden Tag
        public int StopAfter { get; set; }     // Minuten, 0 = nie
        public string LastAuto { get; set; }   // Tag, an dem der Zeitplan zuletzt dran war
        public Preset() { Accounts = new List<long>(); Days = new List<int>(); ServerId = PlaceName = StartAt = LastAuto = ""; }

        public static bool IsTime(string s) { return Regex.IsMatch(s ?? "", "^([01][0-9]|2[0-3]):[0-5][0-9]$"); }
        static string Key(DateTime d) { return Short.Day(d); }

        /// Faellig bis zehn Minuten nach der eingestellten Zeit, einmal am Tag
        public bool Due(DateTime now)
        {
            if (!IsTime(StartAt) || LastAuto == Key(now)) return false;
            if (Days.Count > 0 && !Days.Contains(((int)now.DayOfWeek + 6) % 7 + 1)) return false;
            double late = (now - now.Date.Add(TimeSpan.Parse(StartAt))).TotalMinutes;
            return late >= 0 && late < 10;
        }

        public void MarkDone(DateTime now) { LastAuto = Key(now); }

        /// Liegt die neue Zeit heute schon zurueck, geht es erst beim naechsten Mal los.
        public void SkipIfPast(DateTime now)
        {
            LastAuto = "";
            if (IsTime(StartAt) && now >= now.Date.Add(TimeSpan.Parse(StartAt))) MarkDone(now);
        }
    }

    public class LogEntry
    {
        public long T { get; set; }
        public string Text { get; set; }       // "{name}" wird erst beim Anzeigen ersetzt, damit ausgeblendete Namen geheim bleiben
        public string Kind { get; set; }       // "ok", "err" oder leer
        public long Who { get; set; }
    }

    public class Settings
    {
        public bool MultiRoblox { get; set; }
        public bool SkipMultiAsk { get; set; }
        public int DelaySeconds { get; set; }
        public bool StartupCheck { get; set; }
        public bool AutoRestart { get; set; }
        public bool KeepInTray { get; set; }
        public bool HideNames { get; set; }
        public bool ShowAvatars { get; set; }
        public bool KeepLog { get; set; }
        public string Sort { get; set; }
        public string Theme { get; set; }
        public string Accent { get; set; }
        public bool FocusSound { get; set; }   // nur das aktive Roblox-Fenster hat Ton
        public bool NotifyTray { get; set; }   // Windows-Hinweis, wenn das X die App nur versteckt
        public bool NotifyCrash { get; set; }  // Windows-Hinweis bei Absturz oder Rauswurf
        public bool NotifyApp { get; set; }    // rote Kaesten in der App, sonst stehen Fehler in der Fusszeile
        public bool NotifyUpdate { get; set; } // Windows-Hinweis bei einer neuen Version, wenn die App versteckt ist
        public bool AutoUpdate { get; set; }   // neue Versionen selbst einspielen
        public string UpdateSeen { get; set; } // zu dieser Version kam die Frage schon
        public bool CloseRoblox { get; set; }  // beim Beenden der App auch alle Roblox-Fenster schliessen
        public bool SkipRamHint { get; set; }  // nicht mehr vor knappem Arbeitsspeicher warnen
        public bool StartMuted { get; set; }   // neue Fenster starten stumm
        public string PinHash { get; set; }    // leer = keine PIN
        public bool Advanced { get; set; }     // Zahnrad neben dem Startknopf
        public StartOptions Start { get; set; } // was dort eingestellt ist
        public string NewsSeen { get; set; }   // zu dieser Version kam "Was ist neu" schon

        public bool SkipStartHint { get; set; } // vor dem ersten Start nicht mehr an Multi-Roblox erinnern
        public bool EcoMode { get; set; }      // Fenster im Hintergrund brauchen weniger Leistung
        public bool Compact { get; set; }
        public bool FavList { get; set; }      // Lieblingsspiele untereinander statt als Kacheln
        public bool UpdateCheck { get; set; }
        public string Language { get; set; }
        public string Layout { get; set; }
        public int Monitor { get; set; }       // 0 = dort, wo die App ist
        public string Background { get; set; }
        public int Dim { get; set; }           // Abdunkeln des eigenen Bilds in Prozent
        public List<string> Hidden { get; set; }  // ausgeblendete Widgets und ausgeschaltete Funktionen

        public static readonly string[] Sorts = { "custom", "name", "status", "last" };
        public static readonly string[] Layouts = { "grid", "main", "stack" };
        public static readonly string[] Backgrounds = { "glow", "dots", "waves", "none", "image" };
        public static readonly string[] Parts = { "facts", "hero", "favgames", "presets", "servers", "log", "tags", "rowram", "rowtime", "footer",
            "search", "schedule", "playtime", "sound", "join", "kick", "layout", "help", "follow", "repeat" };
        public static string DefaultLanguage = "en";

        /// Ersetzt ungueltige Werte, zum Beispiel aus einer Sicherung
        public void Repair(Settings fallback, bool hasImage)
        {
            DelaySeconds = Math.Max(2, Math.Min(120, DelaySeconds));
            Dim = Math.Max(0, Math.Min(90, Dim));
            Monitor = Math.Max(0, Math.Min(16, Monitor));
            if (!Sorts.Contains(Sort)) Sort = fallback.Sort;
            if (Theme != "light" && Theme != "dark") Theme = fallback.Theme;
            if (!IsColor(Accent)) Accent = fallback.Accent;
            if (Language != "de" && Language != "en") Language = fallback.Language;
            if (!Layouts.Contains(Layout)) Layout = fallback.Layout;
            if (!Backgrounds.Contains(Background) || Background == "image" && !hasImage) Background = "glow";
            if (Hidden != null && Hidden.Contains("rowinfo")) Hidden.AddRange(new[] { "rowram", "rowtime" }); // war bis 1.6 ein Schalter
            Hidden = (Hidden ?? new List<string>()).Where(x => Parts.Contains(x)).Distinct().ToList();
            (Start = Start ?? new StartOptions()).Repair();
        }
        public static bool IsColor(string s) { return Regex.IsMatch(s ?? "", "^#[0-9a-fA-F]{6}$"); }

        public Settings()
        {
            DelaySeconds = 4;
            StartupCheck = ShowAvatars = KeepLog = KeepInTray = UpdateCheck = StartMuted = true;
            Language = DefaultLanguage;
            Layout = "grid";
            Background = "glow";
            Dim = 50;
            Hidden = new List<string>();
            Start = new StartOptions();
            Sort = "custom";
            Theme = "dark";
            Accent = "#2f7bff";
        }
    }

    public class AppData
    {
        public List<Account> Accounts { get; set; }
        public List<Place> Places { get; set; }
        public List<PrivateServer> Servers { get; set; }
        public List<Preset> Presets { get; set; }
        public List<Folder> Folders { get; set; }
        public Dictionary<string, string> GameNames { get; set; }  // fuer die Spielzeit, auch wenn das Spiel nicht mehr in der Liste steht
        public List<RoundItem> Round { get; set; }                 // zuletzt zusammen gestartete Accounts
        public Settings Settings { get; set; }

        public AppData()
        {
            Round = new List<RoundItem>();
            GameNames = new Dictionary<string, string>();
            Accounts = new List<Account>();
            Places = new List<Place>();
            Servers = new List<PrivateServer>();
            Presets = new List<Preset>();
            Folders = new List<Folder>();
            Settings = new Settings();
        }

        /// Fuellt Luecken und macht aus den Gruppen von frueher Ordner
        public void Repair()
        {
            Round = (Round ?? new List<RoundItem>()).Where(x => x != null).GroupBy(x => x.UserId).Select(g => g.Last()).ToList();
            GameNames = GameNames ?? new Dictionary<string, string>();
            Folders = (Folders ?? new List<Folder>()).Where(x => x != null).ToList();
            foreach (Account a in Accounts)
            {
                a.PlayedDays = a.PlayedDays ?? new Dictionary<string, double>();
                a.PlayedGames = a.PlayedGames ?? new Dictionary<string, Dictionary<string, double>>();
                foreach (string day in a.PlayedGames.Keys.ToList()) // nur echte Place-IDs
                {
                    long id;
                    a.PlayedGames[day] = (a.PlayedGames[day] ?? new Dictionary<string, double>()).Where(g => long.TryParse(g.Key, out id)).ToDictionary(g => g.Key, g => g.Value);
                }
                foreach (string name in (a.Groups ?? new List<string>()).Select(g => Short.Clip(g, 40)).Where(g => g != ""))
                {
                    Folder f = Folders.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.CurrentCultureIgnoreCase));
                    if (f == null) Folders.Add(f = new Folder { Id = Store.NewProfileName(), Name = name });
                    if (!f.Accounts.Contains(a.UserId)) f.Accounts.Add(a.UserId);
                }
                a.Groups = new List<string>();
            }
            foreach (Folder f in Folders) f.Repair(this);
        }
    }

    /// Speichert Account-Liste und Browser-Profile. Passwoerter und Cookies liest die App nie aus.
    public class Store
    {
        public const int MaxPlaces = 15;
        readonly string root;
        const int MaxLog = 200;
        public AppData Data { get; private set; }
        public List<LogEntry> Log { get; private set; }

        public Store(string rootDir)
        {
            root = Path.GetFullPath(rootDir);
            Directory.CreateDirectory(ProfilesDir);
            Data = LoadData();
            Data.Repair();
            Log = Data.Settings.KeepLog ? Read<List<LogEntry>>(LogPath, l => l.All(e => e != null)) ?? new List<LogEntry>() : new List<LogEntry>(); // ein kaputter Verlauf wird einfach geleert
            Data.Settings.Repair(new Settings(), File.Exists(BackgroundPath));
            RankFavorites();
        }

        /// Was beim Laden schiefging, steht danach im Verlauf. Leer = alles gut
        public string Trouble = "";

        static bool Complete(AppData d)
        {
            return d.Accounts != null && d.Places != null && d.Servers != null && d.Presets != null && d.Settings != null
                && d.Accounts.All(a => a != null) && d.Places.All(p => p != null) && d.Servers.All(s => s != null) && d.Presets.All(p => p != null && p.Accounts != null && p.Days != null);
        }

        /// Ist die Datei beschaedigt, zum Beispiel nach einem Stromausfall, geht es mit der Sicherungskopie weiter.
        AppData LoadData()
        {
            AppData d = Read<AppData>(FilePath, Complete);
            if (d != null) return d;
            bool broken = File.Exists(FilePath);
            if (broken)
            {
                File.Delete(FilePath + ".defekt");
                File.Move(FilePath, FilePath + ".defekt"); // behalten, falls man doch noch etwas daraus braucht
            }
            d = Read<AppData>(CopyPath, Complete);
            if (d != null) Trouble = "Die Datei mit deinen Accounts war beschädigt. Es geht mit der letzten Sicherungskopie weiter.";
            else if (broken) Trouble = "Die Datei mit deinen Accounts war beschädigt und es gibt keine Sicherungskopie. Füg deine Accounts bitte neu hinzu.";
            return d ?? new AppData();
        }

        /// null = nicht da oder nicht lesbar
        static T Read<T>(string file, Func<T, bool> ok) where T : class
        {
            if (!File.Exists(file)) return null;
            string text = null;
            for (int i = 0; text == null; i++)
            {
                try { text = File.ReadAllText(file, Encoding.UTF8); }
                catch (IOException) { if (i == 20) throw; Thread.Sleep(100); } // kurz gesperrt, zum Beispiel vom Virenscanner
            }
            try
            {
                T r = Json.Make().Deserialize<T>(text);
                return r != null && ok(r) ? r : null;
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
        }

        /// Schreibt daneben und tauscht dann aus. So ist die Datei nie halb fertig.
        static void Write(string file, string text, string copy)
        {
            string tmp = file + ".tmp";
            using (FileStream s = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            {
                byte[] data = Encoding.UTF8.GetBytes(text);
                s.Write(data, 0, data.Length);
                s.Flush(true);
            }
            if (File.Exists(file)) File.Replace(tmp, file, copy);
            else File.Move(tmp, file);
        }

        string CopyPath { get { return FilePath + ".bak"; } }

        /// Nummeriert die Lieblingsspiele durch, neue kommen ans Ende
        public List<Place> RankFavorites()
        {
            List<Place> favs = Data.Places.Where(p => p.Favorite).OrderBy(p => p.Rank > 0 ? p.Rank : int.MaxValue).ToList();
            for (int i = 0; i < favs.Count; i++) favs[i].Rank = i + 1;
            return favs;
        }

        public void MoveFavorite(long id, long target, bool after)
        {
            List<Place> favs = RankFavorites();
            Place p = favs.FirstOrDefault(x => x.Id == id), t = favs.FirstOrDefault(x => x.Id == target);
            if (p == null || t == null || p == t) return;
            favs.Remove(p);
            favs.Insert(favs.IndexOf(t) + (after ? 1 : 0), p);
            for (int i = 0; i < favs.Count; i++) favs[i].Rank = i + 1;
            Save();
        }

        public string Root { get { return root; } }
        public string BackgroundPath { get { return Path.Combine(root, "background.jpg"); } }

        string LogPath { get { return Path.Combine(root, "log.json"); } }

        public void AddLog(LogEntry e)
        {
            Log.Add(e);
            if (Log.Count > MaxLog) Log.RemoveRange(0, Log.Count - MaxLog);
            SaveLog();
        }

        public bool LogWaiting { get; private set; } // liess sich nicht schreiben, gleich nochmal

        /// Ist "Verlauf speichern" aus, bleibt nichts auf der Festplatte.
        public void SaveLog()
        {
            LogWaiting = false;
            try
            {
                if (Data.Settings.KeepLog) Write(LogPath, Json.Make().Serialize(Log), null);
                else File.Delete(LogPath);
            }
            catch (IOException) { LogWaiting = true; }
            catch (UnauthorizedAccessException) { LogWaiting = true; }
        }

        string FilePath { get { return Path.Combine(root, "accounts.json"); } }
        public string RuntimeDir { get { return Path.Combine(root, "runtime"); } }
        public string UiCacheDir { get { return Path.Combine(root, "ui-cache"); } }
        string ProfilesDir { get { return Path.Combine(root, "profiles"); } }

        public string ProfilePath(string profile)
        {
            if (!Regex.IsMatch(profile ?? "", "^[0-9a-f]{12}$"))
                throw new ArgumentException("Ungültiger Profilname in accounts.json");
            return Path.Combine(ProfilesDir, profile);
        }

        public static string NewProfileName() { return Guid.NewGuid().ToString("N").Substring(0, 12); }

        public static long NowMs() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds; }

        public void Save()
        {
            string text = Json.Make().Serialize(Data);
            for (int i = 0; ; i++)
            {
                try { Write(FilePath, text, CopyPath); return; }
                catch (IOException) { if (i == 5) throw; }
                catch (UnauthorizedAccessException) { if (i == 5) throw; }
                Thread.Sleep(40);
            }
        }

        public void RememberPlace(long id, string name)
        {
            Place old = Data.Places.FirstOrDefault(p => p.Id == id);
            if (string.IsNullOrEmpty(name) && old != null) name = old.Name;
            Data.Places.RemoveAll(p => p.Id == id);
            Data.Places.Insert(0, new Place { Id = id, Name = name, LastPlayed = NowMs(), Favorite = old != null && old.Favorite, Rank = old == null ? 0 : old.Rank });
            if (!string.IsNullOrEmpty(name)) Data.GameNames[id.ToString()] = name;
            foreach (Place p in Data.Places.Where(p => !p.Favorite).Skip(MaxPlaces).ToList()) Data.Places.Remove(p);
            Save();
        }

        /// Der Browser gibt seine Dateien erst kurz nach dem Schliessen frei, daher mehrere Versuche.
        public async Task<bool> DeleteProfileAsync(string profile)
        {
            string dir = ProfilePath(profile);
            for (int i = 0; i < 20; i++)
            {
                try
                {
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                    return true;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                await Task.Delay(500);
            }
            return false;
        }
    }

    public static class PlaceInput
    {
        /// Akzeptiert "1818", "1818  -  Name" und Roblox-Spiellinks.
        public static bool TryParse(string text, out long id)
        {
            id = 0;
            text = (text ?? "").Trim();
            Match m = Regex.Match(text, @"^(\d+)(\s+-\s+.*)?$");
            if (!m.Success) m = Regex.Match(text, @"roblox\.com/(?:[a-z\-]{2,6}/)?games/(\d+)", RegexOptions.IgnoreCase);
            if (!m.Success) m = Regex.Match(text, @"roblox\.com/.*[?&]placeId=(\d+)", RegexOptions.IgnoreCase);
            return m.Success && long.TryParse(m.Groups[1].Value, out id) && id > 0;
        }
    }

    public static class ServerLink
    {
        /// Erkennt alte Links (games/123?privateServerLinkCode=...) und neue (share?code=...&type=Server).
        public static PrivateServer Parse(string text)
        {
            text = (text ?? "").Trim();
            if (!Regex.IsMatch(text, @"^(https?://)?(www\.|web\.)?roblox\.com/", RegexOptions.IgnoreCase)) return null;
            Match code = Regex.Match(text, @"[?&]privateServerLinkCode=([\w\-]+)", RegexOptions.IgnoreCase);
            long place;
            if (code.Success && PlaceInput.TryParse(text, out place))
                return new PrivateServer { PlaceId = place, LinkCode = code.Groups[1].Value };
            Match share = Regex.Match(text, @"/share(?:-links)?/?\?(?:.*&)?code=(\w+)", RegexOptions.IgnoreCase);
            if (share.Success && Regex.IsMatch(text, @"[?&]type=Server\b", RegexOptions.IgnoreCase))
                return new PrivateServer { ShareCode = share.Groups[1].Value };
            return null;
        }
    }

    /// Roblox legt beim Start zwei benannte Objekte an, um eine zweite Instanz zu erkennen.
    /// Belegen wir die Namen vorher, laufen die Instanzen nebeneinander. Der Roblox-Prozess bleibt unberuehrt.
    public class MultiRobloxLock : IDisposable
    {
        public static readonly string[] RobloxNames = { "ROBLOX_singletonMutex", "ROBLOX_singletonEvent" };
        readonly string[] names;
        readonly List<Mutex> held = new List<Mutex>();

        public MultiRobloxLock(params string[] names) { this.names = names; }

        public bool Active { get { return held.Count == names.Length; } }

        public bool TryAcquire()
        {
            if (Active) return true;
            foreach (string name in names)
            {
                bool created = false;
                try
                {
                    Mutex m = new Mutex(false, name, out created);
                    if (created) held.Add(m); else m.Dispose();
                }
                catch (WaitHandleCannotBeOpenedException) { }
                catch (UnauthorizedAccessException) { }
                if (!created) { Dispose(); return false; }
            }
            return true;
        }

        public void Dispose()
        {
            foreach (Mutex m in held) m.Dispose();
            held.Clear();
        }
    }
}
