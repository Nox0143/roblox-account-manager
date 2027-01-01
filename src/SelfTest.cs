using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace RobloxManager
{
    /// "Roblox Account Manager.exe" --selftest ORDNER TEIL   (Teile: core, online, accounts, extras, design, custom, run, kick, plan)
    /// Ergebnis steht in result.txt. Statt Roblox startet "run" ein Schein-Programm, echtes Roblox bleibt unberuehrt.
    static partial class SelfTest
    {
        static readonly List<string> lines = new List<string>();
        static bool failed;
        static string dir;

        static void Check(string name, bool ok)
        {
            lines.Add((ok ? "OK     " : "FEHLER ") + name);
            if (!ok) failed = true;
        }

        public static int Run(string folder, string part)
        {
            dir = Path.GetFullPath(folder);
            Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo("de-DE"); // die Tests lesen deutsche Texte
            Directory.CreateDirectory(dir);
            if (part == "core") Check("Update-Adresse hat die richtige Form", System.Text.RegularExpressions.Regex.IsMatch(Updates.Repo, @"^[\w\-]+/[\w\-]+$"));
            Updates.Repo = ""; // Tests sollen GitHub nicht anfragen
            if (part == "core") Check("Standardsprache ist Englisch", new Settings().Language == "en");
            Settings.DefaultLanguage = "de"; // die Tests lesen deutsche Texte
            Dictionary<string, Func<Task>> parts = new Dictionary<string, Func<Task>>
                { { "core", Core }, { "online", Online }, { "accounts", Accounts }, { "extras", Extras }, { "design", Design }, { "run", Launching }, { "kick", Kicking }, { "tray", Tray }, { "queue", Queueing }, { "custom", Custom }, { "plan", Planning }, { "folders", Folders }, { "news", News }, { "quit", Quitting }, { "menu", Menu } };
            using (Form host = new Form { ShowInTaskbar = false, Opacity = 0 })
            {
                host.Shown += async (s, e) =>
                {
                    try { Program.UseLoader(new Store(dir)); await parts[part](); }
                    catch (Exception ex) { Check("Ausnahme: " + ex, false); }
                    host.Close();
                };
                Application.Run(host);
            }
            File.WriteAllLines(Path.Combine(dir, "result.txt"), lines.ToArray(), Encoding.UTF8);
            return failed ? 1 : 0;
        }

        // ---------- Schein-Roblox: Fenster mit Mindestgroesse, beendet sich nach x Sekunden mit einem Code ----------

        class FakeForm : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
        }

        /// --fake SEKUNDEN CODE [PROTOKOLLORDNER RAUSWURF]: schreibt Protokollzeilen wie Roblox und spielt Stille ab
        public static int FakeRoblox(string[] args)
        {
            bool stub = args[0] == "--fakestub";
            int seconds = stub ? 0 : int.Parse(args[1]), code = stub ? 0 : int.Parse(args[2]), kick = args.Length > 4 ? int.Parse(args[4]) : 0;
            string log = args.Length < 4 ? null : Path.Combine(args[3], "0.1.0.1_" + Process.GetCurrentProcess().StartTime.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss") + "Z_Player_"
                + Guid.NewGuid().ToString("N").Substring(0, 5).ToUpper() + "_last.log");
            if (args[0] == "--fakestub") { File.WriteAllText(args[1], ""); Thread.Sleep(4000); return 0; } // gibt den Start weiter und endet
            if (args[0] == "--faketray") while (!File.Exists(args[5])) Thread.Sleep(100); // wartet ohne Fenster im Hintergrund
            if (args[0] == "--fakemenu") File.AppendAllText(log, "x Start\n"); // im Hauptmenue, noch in keinem Spiel
            else if (log != null) File.AppendAllText(log, DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'") + ",1,2,6,Info [FLog::Output] ! Joining game '" + Guid.NewGuid() + "' place 1818 at 127.0.0.1\n");
            using (MemoryStream wav = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(wav))
            using (System.Windows.Forms.Timer k = new System.Windows.Forms.Timer { Interval = Math.Max(1, kick) * 1000, Enabled = kick > 0 })
            using (FakeForm f = new FakeForm { Text = "Roblox", FormBorderStyle = FormBorderStyle.SizableToolWindow, MinimumSize = new Size(500, 400),
                StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) })
            using (System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = seconds * 1000 })
            {
                t.Tick += (s, e) => f.Close();
                t.Start();
                k.Tick += (s, e) => { k.Stop(); File.AppendAllText(log, "x,1,2,6,Info [DFLog::NetworkClient] Client:Disconnect\n"); };
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + 8000); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
                w.Write((short)1); w.Write((short)1); w.Write(8000); w.Write(8000); w.Write((short)1); w.Write((short)8);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(8000); w.Write(Enumerable.Repeat((byte)128, 8000).ToArray()); w.Flush();
                wav.Position = 0;
                System.Media.SoundPlayer player = new System.Media.SoundPlayer(wav);
                try { player.PlayLooping(); } catch (InvalidOperationException) { }
                Application.Run(f);
            }
            return code;
        }

        // ---------- Hilfen ----------

        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);

        static MainForm Open(Store st, string process)
        {
            st.Data.Settings.KeepInTray = false; // sonst versteckt Close() nur
            MainForm f = new MainForm(st, new[] { "RAM_Test_" + Guid.NewGuid().ToString("N") }, process);
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-32000, -32000);
            f.ShowInTaskbar = false;
            f.Show();
            return f;
        }

        static Task<string> Js(MainForm f, string code) { return f.View.CoreWebView2.ExecuteScriptAsync(code); }

        /// Wartet, bis der Ausdruck wahr ist
        static async Task<bool> Until(MainForm f, string code, int seconds = 5)
        {
            for (int i = 0; i < seconds * 5; i++)
            {
                if (await Js(f, "!!(" + code + ")") == "true") return true;
                await Task.Delay(200);
            }
            return false;
        }

        static async Task Shot(MainForm f, string name)
        {
            await Task.Delay(700);
            using (FileStream s = File.Create(Path.Combine(dir, name + ".png")))
                await f.View.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, s);
        }

        static Store Sample()
        {
            Store st = new Store(Path.Combine(dir, "data"));
            st.Data.Settings.NotifyApp = true; // viele Tests lesen die Kaesten
            st.Data.Settings.SkipRamHint = true; // haengt sonst vom PC ab
            long[] ids = { 1, 156, 261, 2, 3, 13 };
            string[] names = { "Roblox", "builderman", "Shedletsky", "<b>Test</b>", "EinSehrLangerRobloxName", "Dreizehn" };
            for (int i = 0; i < ids.Length; i++)
                st.Data.Accounts.Add(new Account { UserId = ids[i], Name = names[i], Profile = Store.NewProfileName(), LastStarted = i == 5 ? 0 : Store.NowMs() - i * i * 7200000L });
            st.Data.Accounts[1].Nick = "Main";
            st.Data.Accounts[1].Favorite = true;
            st.Data.Settings.NewsSeen = Application.ProductVersion;
            st.Data.Accounts[2].OwnPlace = 920587237;
            st.Data.Accounts[2].OwnPlaceName = "Adopt Me!";
            st.RememberPlace(1818, "Crossroads");
            st.RememberPlace(920587237, "Adopt Me!");
            st.Save();
            return st;
        }

        // ---------- Tests ----------

        static Task Core()
        {
            long id;
            Check("Place-ID: Zahl", PlaceInput.TryParse(" 1818 ", out id) && id == 1818);
            Check("Place-ID: Link", PlaceInput.TryParse("https://www.roblox.com/de/games/1818/Crossroads", out id) && id == 1818);
            Check("Place-ID: Start-Link", PlaceInput.TryParse("https://www.roblox.com/games/start?placeId=1818", out id) && id == 1818);
            Check("Place-ID: Unsinn abgelehnt", !PlaceInput.TryParse("abc", out id) && !PlaceInput.TryParse("", out id) && !PlaceInput.TryParse("0", out id));

            PrivateServer a = ServerLink.Parse("https://www.roblox.com/games/920587237/Adopt-Me?privateServerLinkCode=12345_ab-C");
            Check("Privatserver: alter Link", a != null && a.PlaceId == 920587237 && a.LinkCode == "12345_ab-C");
            PrivateServer b = ServerLink.Parse("https://www.roblox.com/share?code=5590abcDEF&type=Server"), c = ServerLink.Parse("roblox.com/share?type=Server&code=5590abcDEF");
            Check("Privatserver: Freigabe-Link", b != null && b.ShareCode == "5590abcDEF" && c != null && c.ShareCode == "5590abcDEF");
            Check("Privatserver: anderes abgelehnt", ServerLink.Parse("https://www.roblox.com/share?code=1&type=ExperienceInvite") == null
                && ServerLink.Parse("https://evil.test/roblox.com/share?code=1&type=Server") == null && ServerLink.Parse("") == null);

            Check("Startlink mit Ticket erlaubt", BrowserForm.IsAccountLaunchUri("roblox-player:1+launchmode:play+gameinfo:T+x:1"));
            Check("Startlink ohne Ticket abgelehnt", !BrowserForm.IsAccountLaunchUri("roblox-player:1+launchmode:play+gameinfo:+x:1")
                && !BrowserForm.IsAccountLaunchUri("roblox://experiences/start?placeId=1") && !BrowserForm.IsAccountLaunchUri("calc:+gameinfo:T"));
            string menu = BrowserForm.ToMenu("roblox-player:1+launchmode:play+gameinfo:T%2B1+launchtime:5+placelauncherurl:https%3A%2F%2Fx%3FplaceId%3D1818+browsertrackerid:7+robloxLocale:de_de+LaunchExp:PreferInApp");
            Check("Startlink fuers Hauptmenue: Ticket bleibt, Spiel faellt weg", menu == "roblox-player:1+launchmode:app+gameinfo:T%2B1+launchtime:5+browsertrackerid:7+robloxLocale:de_de+LaunchExp:InApp" && BrowserForm.IsAccountLaunchUri(menu));
            Check("Nur echte Roblox-Seiten", BrowserForm.IsRobloxPage("https://www.roblox.com/home")
                && !BrowserForm.IsRobloxPage("https://www.roblox.com.evil.test/") && !BrowserForm.IsRobloxPage("http://www.roblox.com/"));

            string m = "RAM_Test_" + Guid.NewGuid().ToString("N"), ev = m + "_E";
            using (MultiRobloxLock l = new MultiRobloxLock(m, ev))
            {
                using (new EventWaitHandle(false, EventResetMode.ManualReset, ev))
                {
                    Check("Sperre: wartet, wenn Roblox laeuft", !l.TryAcquire() && !l.Active);
                    bool free;
                    using (new Mutex(false, m, out free)) Check("Sperre: gibt halb Belegtes wieder frei", free);
                }
                Check("Sperre: aktiv, sobald Roblox zu ist", l.TryAcquire() && l.Active);
                bool blocked = false;
                try { using (new EventWaitHandle(false, EventResetMode.ManualReset, ev)) { } }
                catch (WaitHandleCannotBeOpenedException) { blocked = true; }
                Check("Sperre: Name ist fuer Roblox belegt", blocked);
            }

            string sd = Path.Combine(dir, "store");
            Store st = new Store(sd);
            Check("Standard: Multi aus, kein Auto-Neustart", !st.Data.Settings.MultiRoblox && !st.Data.Settings.AutoRestart && st.Data.Settings.StartupCheck);
            Check("Standard: keine Benachrichtigungen", !st.Data.Settings.NotifyApp && !st.Data.Settings.NotifyCrash && !st.Data.Settings.NotifyTray);
            Check("Standard: laeuft im Infobereich weiter", st.Data.Settings.KeepInTray);
            st.Data.Accounts.Add(new Account { UserId = 5000000000, Name = "Tester", Profile = Store.NewProfileName() });
            st.RememberPlace(1, "Eins"); st.RememberPlace(2, "Zwei"); st.RememberPlace(1, "");
            st.AddLog(new LogEntry { T = 1, Text = "Hallo", Kind = "" });
            Store again = new Store(sd);
            Check("Speichern und Laden", again.Data.Accounts[0].UserId == 5000000000 && again.Data.Places.Count == 2
                && again.Data.Places[0].Id == 1 && again.Data.Places[0].Name == "Eins" && again.Log.Count == 1);
            st.Data.Settings.KeepLog = false; st.SaveLog();
            Check("Verlauf speichern aus: Datei weg", !File.Exists(Path.Combine(sd, "log.json")));
            File.WriteAllText(Path.Combine(sd, "accounts.json"), "{\"Accounts\":[{\"UserId\":7,\"Name\":\"Alt\",\"Profile\":\"aaaaaaaaaaaa\"}],\"Places\":[],\"DelaySeconds\":5,\"MultiRoblox\":false}");
            again = new Store(sd);
            Check("Daten der alten Version bleiben lesbar", again.Data.Accounts[0].Name == "Alt" && again.Data.Folders.Count == 0 && again.Data.Settings.Accent != null);
            CoreNew();
            bool rejected = false;
            try { st.ProfilePath("..\\.."); } catch (ArgumentException) { rejected = true; }
            Check("Profilpfad kann nicht ausbrechen", rejected);

            Rectangle area = new Rectangle(100, 0, 1900, 1000);
            Check("Raster: kleine Fenster liegen nebeneinander", WindowGrid.Position(area, new Size(950, 500), 2, 2, 3) == new Point(1050, 500));
            Check("Raster: grosse Fenster bleiben im Bild", WindowGrid.Position(area, new Size(800, 600), 4, 3, 11) == new Point(1200, 400));
            Check("Eins gross: Rest rechts untereinander", WindowGrid.Wanted(area, "main", 3, 0) == new Size(1292, 1000) && WindowGrid.Place(area, "main", 3, 0, new Size(1292, 1000)) == new Point(100, 0)
                && WindowGrid.Place(area, "main", 3, 2, new Size(608, 500)) == new Point(1392, 500));
            Check("Eins gross: zu breite Fenster bleiben im Bild", WindowGrid.Place(area, "main", 2, 1, new Size(800, 600)).X == 1200);
            Point last = WindowGrid.Place(area, "stack", 12, 11, WindowGrid.Wanted(area, "stack", 12, 11));
            Check("Gestapelt: auch das letzte Fenster passt", last.X > 100 && last.X + 1140 <= 2000 && last.Y + 700 <= 1000);

            DateTime friday = new DateTime(2027, 1, 1, 20, 3, 0);
            Preset plan = new Preset { StartAt = "20:00" };
            Check("Zeitplan: faellig, aber nur einmal am Tag", plan.Due(friday) && !plan.Due(friday.AddMinutes(-4)) && !plan.Due(friday.AddMinutes(8)) && Marked(plan, friday) && plan.Due(friday.AddDays(1)));
            plan = new Preset { StartAt = "20:00", Days = { 5 } };
            Check("Zeitplan: nur an gewaehlten Tagen", plan.Due(friday) && !plan.Due(friday.AddDays(1)) && !new Preset().Due(friday) && !new Preset { StartAt = "25:00" }.Due(friday));
            plan.SkipIfPast(friday);
            Check("Zeitplan: schon vorbei startet nicht sofort", !plan.Due(friday) && plan.Due(friday.AddDays(7)));

            Settings broken = new Settings { Language = "xx", Layout = null, Background = "image", Dim = 500, Hidden = new List<string> { "facts", "boese", "facts", "rowinfo" } };
            broken.Repair(new Settings(), false);
            Check("Kaputte Einstellungen werden repariert", broken.Language == "de" && broken.Layout == "grid" && broken.Background == "glow" && broken.Dim == 90 && string.Join(",", broken.Hidden) == "facts,rowram,rowtime");
            Account p = new Account();
            p.AddPlayed(friday, 60, 1818); p.AddPlayed(friday, 30, 1818); p.AddPlayed(friday, 10);
            Check("Spielzeit pro Spiel", p.PlayedGames["2027-01-01"]["1818"] == 90 && p.PlayedDays["2027-01-01"] == 100);
            p = new Account();
            p.AddPlayed(new DateTime(2025, 11, 3), 500, 1); p.AddPlayed(new DateTime(2026, 11, 10), 60, 1818); p.AddPlayed(new DateTime(2026, 11, 11), 40, 1818); p.AddPlayed(new DateTime(2026, 12, 20), 7, 5); p.AddPlayed(friday, 1, 5);
            Check("Spielzeit: alte Tage werden zu Monaten, uralte fallen weg", p.PlayedDays["2026-11"] == 100 && p.PlayedGames["2026-11"]["1818"] == 100 && p.PlayedDays["2026-12-20"] == 7 && p.PlayedDays.Count == 3 && p.PlayedGames.Count == 3 && p.PlayedTotal == 608);
            st = new Store(sd);
            st.Data.Places.Clear();
            st.RememberPlace(77, "Liebling");
            st.Data.Places[0].Favorite = true;
            for (int i = 1; i <= 20; i++) st.RememberPlace(1000 + i, "");
            Check("Lieblingsspiele fallen nicht aus der Liste", st.Data.Places.Count == 16 && st.Data.Places.Any(x => x.Id == 77 && x.Favorite));
            foreach (Place x in st.Data.Places.Take(2)) x.Favorite = true; // 1020, 1019
            Func<string> order = () => string.Join(",", st.RankFavorites().Select(x => x.Id));
            string before = order();
            st.MoveFavorite(77, 1020, false);
            st.RememberPlace(1019, "");
            st = new Store(sd);
            Check("Lieblingsspiele behalten ihre Reihenfolge", before == "1020,1019,77" && order() == "77,1020,1019");
            return CheckUpdates();
        }

        static bool Marked(Preset p, DateTime now) { p.MarkDone(now); return !p.Due(now); }

        static async Task CheckUpdates()
        {
            string asked = "", reply = "";
            Func<string, Task<string>> real = Updates.Fetch;
            Updates.Fetch = url => { asked = url; return Task.FromResult(reply); };
            Check("Update-Hinweis: ohne Adresse keine Anfrage", await Updates.CheckAsync("1.2") == null && asked == "");
            Updates.Repo = "wer/was";
            reply = "{\"tag_name\":\"v1.10\",\"html_url\":\"https://github.com/wer/was/releases/tag/v1.10\"}";
            UpdateInfo found = await Updates.CheckAsync("1.2");
            Check("Update-Hinweis: neue Version erkannt", found != null && found.Version == "1.10" && found.Url == null && asked.EndsWith("/wer/was/releases/latest"));
            string sha = new string('a', 64), plain = reply, asset = plain.TrimEnd('}') + ",\"body\":\"- **Neu**\",\"assets\":[{\"name\":\"X.exe\",\"browser_download_url\":\"https://github.com/wer/was/releases/download/v1.10/X.exe\",\"digest\":\"sha256:" + sha + "\"}]}";
            reply = asset;
            found = await Updates.CheckAsync("1.2");
            Check("Update: Datei, Pruefsumme und Text gelesen", found.Url.EndsWith("/v1.10/X.exe") && found.Sha == sha && found.Notes == "- Neu");
            reply = asset.Replace("github.com/wer/was/releases/download", "boese.test/wer/was/releases/download");
            Check("Update: Datei von fremder Adresse wird nicht geladen", (await Updates.CheckAsync("1.2")).Url == null);
            reply = asset.Replace("sha256:", "md5:");
            Check("Update: ohne Pruefsumme nur die Seite", (await Updates.CheckAsync("1.2")).Url == null);
            reply = "<html>";
            Check("Update: unlesbare Antwort ist still", await Updates.CheckAsync("1.2") == null);
            reply = plain;
            Check("Update-Hinweis: gleiche Version ist still", await Updates.CheckAsync("1.10") == null);
            reply = reply.Replace("github.com/wer", "boese.test/wer");
            Check("Update-Hinweis: fremde Adresse abgelehnt", await Updates.CheckAsync("1.2") == null);
            Updates.Repo = "";
            Updates.Fetch = real;
        }

        /// Ein Server, der die ersten Anfragen annimmt und nie beantwortet
        static async Task SilentServer()
        {
            System.Net.Sockets.TcpListener server = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            server.Start();
            List<System.Net.Sockets.TcpClient> clients = new List<System.Net.Sockets.TcpClient>();
            int silent = 1, wait = RobloxApi.WaitMs;
            Func<Task> serve = async () =>
            {
                try
                {
                    while (true)
                    {
                        System.Net.Sockets.TcpClient c = await server.AcceptTcpClientAsync();
                        clients.Add(c);
                        if (silent-- > 0) continue;
                        await c.GetStream().ReadAsync(new byte[4096], 0, 4096);
                        byte[] b = System.Text.Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nja");
                        await c.GetStream().WriteAsync(b, 0, b.Length);
                    }
                }
                catch (ObjectDisposedException) { }
            };
            Task running = serve();
            string url = "http://127.0.0.1:" + ((System.Net.IPEndPoint)server.LocalEndpoint).Port + "/";
            RobloxApi.WaitMs = 400;
            try
            {
                Check("Keine Antwort: zweiter Versuch klappt", await RobloxApi.TextAsync(url) == "ja");
                silent = 99;
                string error = "";
                Stopwatch t = Stopwatch.StartNew();
                try { await RobloxApi.TextAsync(url); } catch (System.Net.WebException ex) { error = ex.Status.ToString(); }
                Check("Nie eine Antwort: gibt auf statt zu haengen", error == "Timeout" && t.ElapsedMilliseconds < 4000);
            }
            finally
            {
                RobloxApi.WaitMs = wait;
                server.Stop();
                foreach (System.Net.Sockets.TcpClient c in clients) c.Close();
            }
        }

        static async Task Online()
        {
            await SilentServer();
            string profile = Store.NewProfileName();
            Store st = new Store(Path.Combine(dir, "web"));
            using (BrowserForm f = new BrowserForm(st.ProfilePath(profile), "Test", false))
            {
                f.Show();
                await f.InitAsync();
                bool loaded = await f.GoAsync("https://www.roblox.com/games/start?placeId=1818");
                Check("Roblox-Spielseite laedt (" + f.LastNavigation + ")", loaded);
                Check("Spielname erkannt: " + f.PageGameName(), f.PageGameName() != "");
                RobloxUser u = await f.GetUserAsync();
                Check("Frisches Profil ist nicht eingeloggt", u != null && u.Id == 0);
                bool launcher = await f.WaitForLauncherAsync();
                Check("Roblox-Seite kann Spielern folgen", await f.CanFollowAsync());
                Check("Ohne Login verraet Roblox nicht, wer spielt", await f.PresenceAsync(156) == null);
                Check("Startfunktionen der Seite vorhanden, neu geladen: " + f.Reloads, launcher);
                int before = f.Reloads;
                await f.BreakLauncherAsync();
                launcher = await f.WaitForLauncherAsync();
                Check("Fehlt die Startfunktion, hilft neu laden", launcher && f.Reloads > before);
                ShareResult r = await f.ResolveShareAsync("5590672492af3");
                Check("Privatserver-Abfrage bekommt eine Antwort (" + (r == null ? "keine" : r.Status) + ")", r != null);
                const string fake = "roblox-player:1+launchmode:play+gameinfo:SELFTEST";
                Check("Startlink wird abgefangen (nicht ausgefuehrt)", await f.CaptureTestUriAsync(fake) == fake);
                f.Close();
            }
            Check("Profil wird vollstaendig geloescht", await st.DeleteProfileAsync(profile) && !Directory.Exists(st.ProfilePath(profile)));
            FoundUser known = await RobloxApi.UserAsync("BuilderMan");
            Check("Spieler nach Username gefunden", known != null && known.Id == 156 && known.Name == "builderman" && known.Avatar != "");
            Check("Spiel zu Universum gefunden", await RobloxApi.RootPlaceAsync(383310974) == 920587237);
        }

        static async Task Accounts()
        {
            Store st = Sample();
            using (MainForm f = Open(st, "RAM_KeinProzess"))
            {
                await f.Ready;
                await Until(f, "[...document.querySelectorAll('.avatar img')].filter(i=>i.naturalWidth>0).length>=4&&$('banner').naturalWidth>0", 12);
                Check("Kein Start-Hinweis ohne Roblox", await Js(f, "$('ask').open") == "false");
                Check("Alle Accounts und Profilbilder da", await Js(f, "document.querySelectorAll('.acc').length===6&&[...document.querySelectorAll('.avatar img')].filter(i=>i.naturalWidth>0).length>=4") == "true");
                Check("Spielname, Icon und Titelbild geladen", await Js(f, "$('gameName').textContent.includes('Adopt Me')&&$('gameIcon').naturalWidth>0&&$('banner').naturalWidth>0") == "true");
                Check("Namen werden nicht als HTML gelesen", await Js(f, "document.querySelectorAll('.who b b').length") == "0");
                Check("Favorit steht oben", await Js(f, "document.querySelector('.who b').textContent") == "\"Main\"");
                await Js(f, "document.querySelectorAll('.acc')[0].click();document.querySelectorAll('.acc')[1].click()");
                Check("Klick auf die Zeile waehlt nur diesen Account", await Js(f, "selected.size===1&&document.querySelectorAll('.acc')[1].classList.contains('sel')&&$('start').textContent.trim()==='1 Account starten'") == "true");
                await Js(f, "window.mouse=(t,i,x)=>{const e=document.querySelectorAll('.acc')[i],r=e.getBoundingClientRect(),o={bubbles:true,button:0,buttons:t==='pointerup'?0:1,clientX:r.left+(x||200),clientY:r.top+r.height/2};(x===40?e.querySelector('input'):e).dispatchEvent(new PointerEvent(t,o))};mouse('pointerdown',1);mouse('pointermove',2);mouse('pointermove',3,520)");
                await Shot(f, "1-rechteck");
                Check("Auswahlrechteck sichtbar", await Js(f, "!$('marquee').hidden&&$('marquee').offsetWidth>300&&$('marquee').offsetHeight>100") == "true");
                await Js(f, "mouse('pointerup',3)");
                Check("Ziehen mit gedrueckter Maustaste waehlt alle dazwischen", await Js(f, "[...document.querySelectorAll('.acc')].map(e=>+e.classList.contains('sel')).join('')==='011100'") == "true");
                await Shot(f, "1-ziehen");
                await Js(f, "mouse('pointerdown',5,40);mouse('pointermove',4);mouse('pointerup',4)");
                Check("Ziehen ab einem Kreis behaelt die Auswahl", await Js(f, "[...document.querySelectorAll('.acc')].map(e=>+e.classList.contains('sel')).join('')==='011111'") == "true");
                await Task.Delay(50);
                // von der leeren Stelle neben der Ueberschrift nach unten, danach zaehlt der Klick beim Loslassen nicht
                await Js(f, "window.at=(t,x,y)=>document.querySelector('.accounts .head').dispatchEvent(new PointerEvent(t,{bubbles:true,button:0,buttons:t==='pointerup'?0:1,clientX:x,clientY:y}));(()=>{const r=document.querySelectorAll('.acc')[1].getBoundingClientRect(),h=document.querySelector('.accounts .head').getBoundingClientRect();at('pointerdown',h.left+250,h.top+20);at('pointermove',r.left+300,r.top+10);at('pointerup',r.left+300,r.top+10);document.querySelectorAll('.acc')[4].click()})()");
                Check("Rechteck ab leerer Stelle", await Js(f, "$('marquee').hidden&&[...document.querySelectorAll('.acc')].map(e=>+e.classList.contains('sel')).join('')==='110000'") == "true");
                await Task.Delay(50);
                await Js(f, "document.querySelector('.accounts').style.maxHeight='420px';$('list').scrollTop=0;(()=>{const l=$('list').getBoundingClientRect();at('pointerdown',l.left+200,l.top+30);at('pointermove',l.left+220,l.top+60);at('pointermove',l.left+240,l.bottom-5)})()");
                Check("Am Rand scrollt die Liste mit", await Until(f, "$('list').scrollTop>0&&[...document.querySelectorAll('.acc')].every(e=>e.classList.contains('sel'))", 5));
                await Js(f, "at('pointerup',300,300);document.querySelector('.accounts').style.maxHeight='';$('list').scrollTop=0");
                await Task.Delay(50);
                Check("Kleines Wackeln bleibt ein Klick", await Js(f, "(()=>{const e=document.querySelectorAll('.acc')[2],r=e.getBoundingClientRect();at('pointerdown',r.left+200,r.top+20);at('pointermove',r.left+203,r.top+21);at('pointerup',r.left+203,r.top+21);e.click();return selected.size===1&&e!==null&&document.querySelectorAll('.acc')[2].classList.contains('sel')})()") == "true");
                await Js(f, "set('notifyApp',false)");
                await Until(f, "!state.settings.notifyApp");
                await Js(f, "$('toasts').replaceChildren();send('addServer',{link:'quatsch'})");
                Check("Kaesten aus: Fehler steht in der Fusszeile", await Until(f, "$('hint').classList.contains('bad')&&$('hint').textContent.includes('kein Privatserver-Link')&&!$('toasts').children.length"));
                await Js(f, "$('openSettings').click();document.querySelector('[data-page=p-notify]').click()");
                Check("Tab Meldungen: alles passt", await Js(f, "[...document.querySelectorAll('#settings > .tabs button')].every(b=>b.scrollWidth<=b.clientWidth)&&$('p-notify').scrollHeight<=$('p-notify').clientHeight&&document.querySelectorAll('#p-notify input:checked').length===0") == "true");
                await Shot(f, "1-meldungen");
                await Js(f, "$('settings').close();document.querySelector('[data-page=p-roblox]').click();set('notifyApp',true)");
                await Until(f, "state.settings.notifyApp");
                Check("Alltime zaehlt alles", await Js(f, "$('factTotal').textContent===span(state.accounts.reduce((n,a)=>n+a.total,0))&&span(5999)==='99 Std. 59 Min.'&&span(75000)==='1.250 Std.'") == "true");
                await Js(f, "document.querySelectorAll('.acc')[0].click();document.querySelectorAll('.acc')[1].querySelector('input').click()");
                Check("Auswahl zaehlt mit", await Js(f, "$('start').textContent.trim()==='2 Accounts starten'&&$('count').textContent==='6 Accounts, 2 ausgewählt'") == "true");
                await Shot(f, "1-liste");

                await Js(f, "send('move',{id:13,target:1,after:false})");
                Check("Ziehen: Reihenfolge gespeichert", await Until(f, "state.accounts[0].id===13") && new Store(Path.Combine(dir, "data")).Data.Accounts[0].UserId == 13);
                await Js(f, "$('sort').value='name';$('sort').onchange({target:$('sort')})");
                Check("Sortieren nach Name", await Until(f, "state.settings.sort==='name'&&[...document.querySelectorAll('.who b')].slice(0,3).map(b=>b.textContent).join()==='Main,<b>Test</b>,Dreizehn'"));
                await Js(f, "send('favorite',{id:1})");
                await Until(f, "state.accounts.filter(a=>a.fav).length===2");
                await Js(f, "[...document.querySelectorAll('#chips .chip')].find(c=>c.textContent.startsWith('Favoriten')).click()");
                Check("Favoriten filtern", await Js(f, "document.querySelectorAll('.acc').length===2&&document.querySelectorAll('#chips .chip').length===2&&!$('startGroup').hidden") == "true");
                await Shot(f, "2-favoriten");
                await Js(f, "$('startGroup').click()");
                Check("Mehrere ohne Multi: fragt nach", await Js(f, "$('ask').open&&$('askTitle').textContent==='Multi-Roblox ist aus'") == "true");
                await Js(f, "$('ask').close();filter='';render();send('favorite',{id:1})");

                await Js(f, "openEdit(state.accounts.find(a=>a.id===261));$('nick').value='Farmer';$('own').value='1818'");
                await Shot(f, "3-bearbeiten");
                await Js(f, "$('hideName').checked=true;$('saveEdit').click()");
                Check("Bearbeiten speichert alles", await Until(f, "(a=>a.label==='Farmer'&&a.sub===''&&a.own===1818&&a.ownName)(state.accounts.find(a=>a.id===261))", 8));
                await Js(f, "set('hideNames',true);set('showAvatars',false)");
                Check("Usernames ausgeblendet", await Until(f, "state.settings.hideNames&&!state.settings.showAvatars&&!document.querySelector('.avatar img')&&!document.body.innerText.includes('Shedletsky')&&!document.body.innerText.includes('Dreizehn')&&document.body.innerText.includes('Account 1')"));
                Check("Ohne Profilbilder ruecken die Namen nach links", await Js(f, "[...document.querySelectorAll('.acc .avatar')].every(e=>!e.offsetWidth)&&document.querySelector('.who').getBoundingClientRect().left-document.querySelector('.acc .check').getBoundingClientRect().right<16") == "true");
                await Shot(f, "9-ohne-bilder");
                await Shot(f, "4-namen-aus");
                await Js(f, "set('hideNames',false);set('showAvatars',true)");

                await Js(f, "$('serverLink').value='https://www.roblox.com/games/920587237/x?privateServerLinkCode=777';addServer()");
                Check("Privatserver gespeichert, Spiel erkannt", await Until(f, "state.servers.length===1&&state.servers[0].game.includes('Adopt Me')&&state.servers[0].icon", 8));
                await Js(f, "$('serverLink').value='https://www.roblox.com/games/920587237/x?privateServerLinkCode=777';addServer()");
                Check("Doppelter Server wird gemeldet", await Until(f, "$('toasts').textContent.includes('schon gespeichert')&&state.servers.length===1"));
                await Js(f, "openServer(state.servers[0]);$('serverName').value='Farm-Server';$('saveServer').click();send('favoriteServer',{id:state.servers[0].id})");
                Check("Server umbenannt und Favorit", await Until(f, "state.servers[0].name==='Farm-Server'&&state.servers[0].fav"));
                await Js(f, "$('tabServers').click()");
                await Shot(f, "5-server");

                await Js(f, "$('pill').click()");
                Check("Klick auf Multi fragt nach", await Js(f, "$('ask').open&&!state.settings.multi") == "true");
                await Js(f, "$('askCheck').checked=true;$('askActions').lastElementChild.click()");
                Check("Ja schaltet ein, Haken gespeichert", await Until(f, "state.settings.multi&&state.settings.skipAsk&&state.multi.active"));
                await Js(f, "$('pill').click()");
                Check("Zweiter Klick schaltet aus", await Until(f, "!state.settings.multi&&!state.multi.active"));
                await Js(f, "$('pill').click()");
                Check("Mit Haken keine Nachfrage mehr", await Until(f, "state.settings.multi&&!$('ask').open"));

                await Js(f, "$('place').click()");
                Check("Menue zeigt Spiele, nichts verdeckt es", await Until(f, "document.querySelectorAll('#menu .pick').length===2&&[...document.querySelectorAll('#menu .pick')].every(b=>{const r=b.getBoundingClientRect();return b.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2))})"));
                await Shot(f, "6-menue");
                await Js(f, "openMenu(false);setPlace('https://x/quatsch')");
                await Until(f, "$('gameHint').textContent.includes('keine Place-ID')");
                await Js(f, "start([1])");
                Check("Falsche Place-ID wird gemeldet", await Until(f, "$('log').textContent.includes('keine gültige Place-ID')&&!state.busy"));
                f.Close();
            }
        }

        static async Task Extras()
        {
            string key = @"Software\RAM_Test_" + Guid.NewGuid().ToString("N"), file = Path.Combine(dir, "sicherung.json");
            Autostart.KeyPath = key;
            Store st = Sample();
            try
            {
                using (MainForm f = Open(st, "RAM_KeinProzess"))
                {
                    f.PickFile = save => file;
                    await f.Ready;
                    await Until(f, "document.querySelectorAll('.avatar img').length>=4", 12);

                    await Js(f, "$('newPreset').click();$('savePreset').click()");
                    Check("Start-Profil ohne Account wird abgelehnt", await Js(f, "$('preset').open&&$('presetHint').textContent.includes('mindestens einen')") == "true");
                    await Js(f, "$('presetName').value='Abend-Farm';[...$('presetAccounts').children].slice(0,3).forEach((c,i)=>$('presetAccounts').children[i].click());$('presetPlace').value='1818'");
                    await Shot(f, "1-profil");
                    await Js(f, "$('savePreset').click();send('addServer',{link:'https://www.roblox.com/games/1818/x?privateServerLinkCode=42'})");
                    Check("Start-Profil gespeichert", await Until(f, "state.presets.length===1&&state.presets[0].accounts.length===3&&state.presets[0].placeName&&state.servers.length===1", 10));
                    await Js(f, "startPreset(state.presets[0])");
                    Check("Profil mit drei Accounts fragt nach Multi-Roblox", await Until(f, "$('ask').open&&$('askTitle').textContent==='Multi-Roblox ist aus'"));
                    await Js(f, "$('ask').close();openPreset(state.presets[0]);$('presetServer').value=state.servers[0].id;$('presetServer').onchange();$('savePreset').click()");
                    Check("Profil auf Privatserver umgestellt", await Until(f, "state.presets[0].server===state.servers[0].id&&$('presetList').textContent.includes('Server 1')"));

                    await Js(f, "set('autostart',true)");
                    Check("Mit Windows starten: Eintrag zeigt auf die EXE", await Until(f, "state.settings.autostart")
                        && (string)Microsoft.Win32.Registry.CurrentUser.OpenSubKey(key).GetValue("RobloxAccountManager") == "\"" + Application.ExecutablePath + "\" --tray");
                    await Js(f, "set('autostart',false)");
                    Check("Und wieder aus", await Until(f, "!state.settings.autostart") && !Autostart.Enabled);

                    st.Data.Accounts[1].AddPlayed(DateTime.Now, 5400);
                    await Until(f, "state.accounts.some(a=>a.today===90)");
                    await Js(f, "openEdit(state.accounts.find(a=>a.today===90))");
                    Check("Spielzeit steht beim Account", await Js(f, "$('played').textContent.includes('1 Std. 30 Min.')") == "true");
                    await Shot(f, "2-spielzeit");
                    await Js(f, "$('edit').close();$('openSettings').click();document.querySelector('[data-page=p-data]').click()");
                    await Shot(f, "3-daten");

                    await Js(f, "$('pinButton').click();$('pin1').value='4711';$('pin2').value='4712';$('pinSave').click()");
                    Check("Verschiedene PINs werden abgelehnt", await Js(f, "$('pinDialog').open&&$('pinHint').textContent!==''") == "true");
                    await Js(f, "$('pin2').value='4711';$('pinSave').click()");
                    Check("PIN gespeichert, aber nicht im Klartext", await Until(f, "state.settings.pin") && !File.ReadAllText(Path.Combine(dir, "data", "accounts.json")).Contains("4711"));
                    await Js(f, "send('backup')");
                    await Until(f, "$('log').textContent.includes('Sicherung gespeichert')");
                    string saved = File.ReadAllText(file);
                    Check("Sicherung ohne Login-Ordner und ohne PIN", saved.Contains("Abend-Farm") && !saved.Contains(st.Data.Accounts[0].Profile) && !saved.Contains(st.Data.Settings.PinHash.Substring(0, 20)));

                    await Js(f, "$('settings').close();$('lockNow').click()");
                    Check("Gesperrt: kein Name mehr im Fenster", await Until(f, "document.body.classList.contains('locked')&&!state&&!document.documentElement.innerHTML.includes('Shedletsky')&&!document.documentElement.innerHTML.includes('builderman')"));
                    await Js(f, "send('removeServer',{id:'" + st.Data.Servers[0].Id + "'});$('lockPin').value='0000';$('lockForm').requestSubmit()");
                    Check("Gesperrt: falsche PIN und Befehle werden abgelehnt", await Until(f, "$('lockHint').textContent==='Die PIN stimmt nicht.'") && st.Data.Servers.Count == 1);
                    await Shot(f, "4-gesperrt");
                    await Js(f, "$('lockPin').value='4711';$('lockForm').requestSubmit()");
                    Check("Richtige PIN entsperrt", await Until(f, "state&&state.accounts.length===6&&!document.body.classList.contains('locked')&&document.querySelectorAll('.acc').length===6"));
                    await Js(f, "$('pinButton').click();$('pin1').value='4711';$('pinSave').click()");
                    Check("PIN wieder ausgeschaltet", await Until(f, "!state.settings.pin"));
                    f.Close();
                }
                using (MainForm f = Open(new Store(Path.Combine(dir, "neu")), "RAM_KeinProzess"))
                {
                    f.PickFile = save => file;
                    await f.Ready;
                    await Js(f, "send('restore')");
                    Check("Sicherung auf neuem PC geladen", await Until(f, "state.accounts.length===6&&state.accounts.every(a=>a.status==='login')&&state.accounts.some(a=>a.label==='Main'&&a.total===90)&&state.presets[0].server===state.servers[0].id", 8));
                    await Js(f, "send('restore')");
                    await Until(f, "!state.busy");
                    Check("Nochmal laden verdoppelt nichts", await Until(f, "state.accounts.length===6&&state.presets.length===1&&state.servers.length===1"));
                    File.WriteAllText(file, "{\"Accounts\":[]}");
                    await Js(f, "send('restore')");
                    Check("Fremde Datei wird abgelehnt", await Until(f, "$('toasts').textContent.includes('keine Sicherung')"));
                    f.Close();
                }
            }
            finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(key, false); }

            Store hiddenStore = new Store(Path.Combine(dir, "versteckt"));
            MainForm hidden = new MainForm(hiddenStore, new[] { "RAM_Test_" + Guid.NewGuid().ToString("N") }, "RAM_KeinProzess");
            using (hidden)
            {
                hidden.StartPosition = FormStartPosition.Manual;
                hidden.Location = new Point(-32000, -32000);
                hidden.StartHidden();
                hidden.Show();
                await hidden.Ready;
                Check("Start mit Windows bleibt unsichtbar", !hidden.Visible);
                hidden.ShowAgain();
                Check("Und laesst sich oeffnen", hidden.Visible && hidden.Opacity == 1);
                List<string> tips = new List<string>();
                hidden.ShowTip = (text, kind) => tips.Add(text);
                hidden.Close();
                Check("X versteckt nur, ohne Benachrichtigung", !hidden.Visible && !hidden.IsDisposed && tips.Count == 0);
                hidden.ShowAgain();
                hiddenStore.Data.Settings.NotifyTray = true;
                hidden.Close();
                hidden.ShowAgain();
                hidden.Close();
                Check("Eingeschaltet kommt der Hinweis einmal", tips.Count == 1);
                hidden.ShowAgain();
                hiddenStore.Data.Settings.KeepInTray = false;
                hidden.Close();
            }

            string logs = Path.Combine(dir, "logs"), name = Path.Combine(logs, "0.751.0.1_20270101T005805Z_Player_EC223_last.log");
            Directory.CreateDirectory(logs);
            DateTime start = new DateTime(2027, 1, 1, 0, 58, 4, DateTimeKind.Utc);
            File.WriteAllText(name, "x ! Joining game '3f2504e0-4f89-11d3-9a0c-0305e82c3301' place 1818 at 10.0.0.1\nx Client:Disconnect\nx ! Joining game '3f2504e0-4f89-11d3-9a0c-0305e82c3302' place 1819 at 10.0.0.1\n");
            File.WriteAllText(Path.Combine(logs, "0.751.0.1_20270101T005805Z_Player_ED892_CrashHandler_last.log"), "");
            GameLog g = GameLog.Find(logs, start, new string[0]);
            GameLog.KickSeconds = 0;
            g.Update();
            Check("Protokoll: Serverwechsel ist kein Rauswurf", g.JobId.EndsWith("3302") && g.PlaceId == 1819 && !g.Kicked);
            File.AppendAllText(name, "x Client:Disc");
            g.Update();
            Check("Protokoll: halbe Zeile wartet", !g.Kicked);
            File.AppendAllText(name, "onnect\n");
            g.Update();
            Check("Protokoll: Trennung erkannt", g.Kicked);
            File.AppendAllText(name, "x ! Joining game '3f2504e0-4f89-11d3-9a0c-0305e82c3303' place 1818 at 10.0.0.1\nx returnToLuaApp: (stage:UGCGame).\nx Client:Disconnect\n");
            g.Update();
            Check("Protokoll: selbst verlassen ist kein Rauswurf", !g.Kicked && g.JobId == "");
            string stub = Path.Combine(logs, "0.751.0.1_20270101T031441Z_Player_22AE1_last.log"), tray = Path.Combine(logs, "0.751.0.1_20270101T031220Z_Player_D9B00_last.log"), second = Path.Combine(logs, "0.751.0.1_20270101T031451Z_Player_DAB11_last.log");
            File.WriteAllText(stub, "2027-01-01T03:14:41.201Z,0.2,5d6d4,6,Warning [FLog::Output] NoReload Detector: WebPlay NoReload with Tray only!\n");
            File.WriteAllText(tray, "2027-01-01T03:12:20.189Z,0.1 Start\n2027-01-01T03:14:43.020Z,143.0,47e54,6 [FLog::Output] ! Joining game '3f2504e0-4f89-11d3-9a0c-0305e82c3304' place 1818 at 10.0.0.1\n");
            File.WriteAllText(second, "2027-01-01T03:14:52.704Z,1.7,5c470,6 [FLog::Output] ! Joining game '3f2504e0-4f89-11d3-9a0c-0305e82c3305' place 1819 at 10.0.0.1\n");
            DateTime launched = new DateTime(2027, 1, 1, 3, 14, 37, DateTimeKind.Utc);
            LogScan scan = new LogScan(logs);
            GameLog main = scan.FindJoin(launched, new string[0]), other = scan.FindJoin(launched.AddSeconds(9), new[] { tray });
            Check("Protokoll: Spiel im Hintergrund-Prozess gefunden", main != null && main.FilePath == tray && other != null && other.FilePath == second && scan.FindJoin(launched.AddMinutes(1), new string[0]) == null);
            File.AppendAllText(second, "2027-01-01T03:20:00.000Z,1.7,5c470,6 [FLog::Output] ! Joining game '3f2504e0-4f89-11d3-9a0c-0305e82c33");
            bool half = scan.FindJoin(launched.AddMinutes(1), new string[0]) == null;
            File.AppendAllText(second, "06' place 1820 at 10.0.0.1\n");
            GameLog late = scan.FindJoin(launched.AddMinutes(1), new string[0]);
            if (late != null) late.Update();
            scan.Mark();
            string fast = Path.Combine(logs, "0.751.0.1_20270101T040000Z_Player_AAAAA_last.log");
            File.WriteAllText(fast, "2027-01-01T04:00:01.000Z,1,2,6 [FLog::Output] ! Joining game '3f2504e0-4f89-11d3-9a0c-0305e82c3307' place 1821 at 10.0.0.1\n");
            scan.Mark(); // der naechste Account startet, bevor jemand die Datei gelesen hat
            GameLog quick = scan.FindJoin(new DateTime(2027, 1, 1, 4, 0, 0, DateTimeKind.Utc), new string[0]);
            Check("Protokoll: zwei schnelle Starts werden nicht verwechselt", quick != null && quick.FilePath == fast);
            Check("Protokoll: neue Zeilen werden nachgelesen", half && late != null && late.PlaceId == 1820);
            Check("Protokoll: fremde Startzeit passt nicht", GameLog.Find(logs, start.AddMinutes(1), new string[0]) == null && GameLog.Find(logs, start, new[] { name }) == null);
        }

        static async Task Design()
        {
            Store st = Sample();
            using (MainForm f = Open(st, "RAM_KeinProzess"))
            {
                await f.Ready;
                await Until(f, "$('banner').naturalWidth>0&&document.querySelectorAll('.avatar img').length>=4", 12);
                await Js(f, "document.querySelectorAll('.acc')[0].click();document.querySelectorAll('.acc')[2].click()");
                await Js(f, "$('openSettings').click()");
                await Shot(f, "1-einstellungen");
                await Js(f, "document.querySelector('[data-page=p-design]').click();document.querySelector('.color[title=Lila]').click()");
                Check("Akzentfarbe gespeichert und aktiv", await Until(f, "state.settings.accent==='#8b5cf6'&&getComputedStyle(document.documentElement).getPropertyValue('--accent').trim()==='#8b5cf6'&&document.querySelector('.color.on').title==='Lila'"));
                Check("Keine unbekannten Farbnamen im CSS", await Js(f, "(r=>[...new Set(r.match(/var\\(--[\\w-]+/g))].filter(v=>!r.includes(v.slice(4)+':')&&v!=='var(--on-accent').join())([...document.styleSheets[0].cssRules].map(x=>x.cssText).join(''))") == "\"\"");
                Check("Logo in der Oberflaeche geladen", await Until(f, "$('logo').naturalWidth===192&&$('logo').src.endsWith('8b5cf6')"));
                using (Bitmap i = f.Icon.ToBitmap())
                {
                    Color edge = i.GetPixel(i.Width / 2, 1);
                    Check("Fenster-Symbol zieht mit (" + edge + ")", edge.B > edge.G + 30 && edge.R > edge.G);
                }
                using (Icon k = Icon.FromHandle(GetClassLongPtr(f.Handle, -34)))
                using (Bitmap i = k.ToBitmap())
                {
                    Color edge = i.GetPixel(i.Width / 2, 0); // im kleinen Symbol ist der Rand nur einen Pixel breit
                    Check("Ersatz-Symbol fuer die Taskleiste zieht mit (" + edge + ")", edge.B > edge.G + 30 && edge.R > edge.G);
                }
                string resource = Taskbar.Read(f, 3);
                Check("Taskleisten-Menue: eigene Kennung und Name", Taskbar.Read(f, 5) == Taskbar.Id && Taskbar.Read(f, 4) == Taskbar.Name && Taskbar.Read(f, 2).Trim('"') == Application.ExecutablePath);
                using (Icon k = Icon.ExtractAssociatedIcon(resource.Substring(0, resource.Length - 2))) // laedt ueber Windows, new Icon() verfaelscht PNG-Symbole
                using (Bitmap i = k.ToBitmap())
                {
                    Color edge = i.GetPixel(i.Width / 2, 0);
                    Check("Taskleisten-Menue: Logo in der Akzentfarbe (" + edge + ")", resource.EndsWith(",0") && edge.B > edge.G + 30 && edge.R > edge.G);
                }
                LogoSheet();
                string crooked = await Js(f, "(()=>{const s=document.createElementNS('http://www.w3.org/2000/svg','svg');document.body.append(s);const bad=[...document.querySelectorAll('symbol')].filter(y=>!['i-play','i-l-stack'].includes(y.id)).map(y=>{const g=document.createElementNS(s.namespaceURI,'g');g.append(...[...y.children].map(c=>c.cloneNode(true)));s.append(g);const b=g.getBBox();return [y.id,+(b.x+b.width/2-12).toFixed(2),+(b.y+b.height/2-12).toFixed(2)]}).filter(x=>Math.max(Math.abs(x[1]),Math.abs(x[2]))>.45);s.remove();return bad.map(x=>x.join(' ')).join(', ')})()");
                Check("Alle Symbole sitzen mittig " + crooked, crooked == "\"\"");
                await Js(f, "const gearBox=e=>{const r=e.getBoundingClientRect();return [r.left+r.width/2,r.top+r.height/2]};window.mid=q=>{const e=document.querySelector(q),a=gearBox(e),b=gearBox(e.querySelector('svg'));return Math.max(Math.abs(a[0]-b[0]),Math.abs(a[1]-b[1]))}");
                Check("Symbole sitzen mittig im Knopf", await Js(f, "mid('#openSettings')<.6&&mid('#openHelp')<.6&&mid('#p-design')!==null") == "true" || await Js(f, "mid('#openSettings')<.6&&mid('#openHelp')<.6") == "true");
                await Shot(f, "2-farben");
                await Js(f, "$('settings').close()");
                await Shot(f, "3-lila");
                await Js(f, "set('theme','light');set('accent','#1f9d5c')");
                Check("Hellmodus aktiv", await Until(f, "document.documentElement.classList.contains('light')"));
                await Task.Delay(400);
                Check("Titelleiste zieht mit", !Theme.Dark && Theme.Back.GetBrightness() > 0.8);
                await Shot(f, "4-hell-gruen");
                await Js(f, "set('accent','#ffe14d')");
                Check("Helle Farbe bekommt dunkle Schrift", await Until(f, "document.documentElement.style.getPropertyValue('--on-accent')==='#10151f'"));
                await Js(f, "set('accent','boese')");
                await Task.Delay(300);
                Check("Ungueltige Farbe wird abgelehnt", st.Data.Settings.Accent == "#ffe14d");
                await Js(f, "set('theme','dark');set('accent','#e0454b')");
                f.ClientSize = f.MinimumSize;
                await Until(f, "state.settings.accent==='#e0454b'");
                Check("Kleines Fenster: nichts ragt heraus", await Js(f, "document.documentElement.scrollWidth<=innerWidth&&$('hint').getBoundingClientRect().bottom<=innerHeight&&[...document.querySelectorAll('.tools')].every(t=>t.getBoundingClientRect().right<=document.querySelector('.accounts').getBoundingClientRect().right)") == "true");
                await Shot(f, "5-klein-rot");

                await Js(f, "set('tray',true)");
                await Until(f, "state.settings.tray");
                f.ShowInTaskbar = false;
                SendMessage(f.Handle, 0x112, (IntPtr)0xF060, IntPtr.Zero); // SC_CLOSE wie beim Klick auf X
                Check("X versteckt die App nur", !f.Visible && !f.IsDisposed);
                f.ShowAgain();
                Check("Und holt sie zurueck", f.Visible);
                st.Data.Settings.KeepInTray = false;
                f.Close();
            }
            using (MainForm f = Open(new Store(Path.Combine(dir, "leer")), "RAM_KeinProzess"))
            {
                await f.Ready;
                await Shot(f, "6-leer");
                Check("Neue Nutzer bekommen kein 'Was ist neu'", await Js(f, "!$('ask').open&&!state.news") == "true");
                Check("Startbildschirm zeigt den ersten Schritt", await Js(f, "!!$('firstAccount')&&!$('firstAccount').disabled&&$('list').scrollHeight<=$('list').clientHeight") == "true");
                await Js(f, "set('theme','light');document.querySelector('.minis [title=Pink]').click()");
                Check("Farbwahl im Startbildschirm", await Until(f, "state.settings.accent==='#db4593'&&document.querySelector('.minis .on').title==='Pink'"));
                await Shot(f, "7-leer-hell");
                await Js(f, "set('theme','dark')");
                f.ClientSize = f.MinimumSize;
                await Js(f, "$('tabLog').click()");
                Check("Kleiner Startbildschirm: nichts abgeschnitten", await Js(f, "[...document.querySelectorAll('.ghost')].every(g=>g.getBoundingClientRect().right<=document.querySelector('.stage').getBoundingClientRect().right)&&$('list').scrollHeight<=$('list').clientHeight") == "true");
                await Shot(f, "8-leer-klein");
                f.Close();
            }
        }

        static async Task Custom()
        {
            Store st = Sample();
            Random rnd = new Random(4);
            for (int i = 0; i < 7; i++)
                for (int k = 0; k < 4; k++)
                    st.Data.Accounts[k].AddPlayed(DateTime.Now.AddDays(i - 6), rnd.Next(5, 110) * 60, k == 2 ? 920587237 : 1818);
            string picture = Path.Combine(dir, "bild.png");
            using (Bitmap b = new Bitmap(3000, 1700))
            {
                using (Graphics g = Graphics.FromImage(b))
                using (System.Drawing.Drawing2D.LinearGradientBrush w = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 3000, 1700), Color.OrangeRed, Color.DeepSkyBlue, 30f))
                    g.FillRectangle(w, 0, 0, 3000, 1700);
                b.Save(picture);
            }
            using (MainForm f = Open(st, "RAM_KeinProzess"))
            {
                await f.Ready;
                await Until(f, "$('banner').naturalWidth>0&&document.querySelectorAll('.avatar img').length>=4", 12);
                Check("Startbild ist weg, Fenster wieder frei", await Until(f, "!$('splash')") && f.Controls.Count == 1);
                await Js(f, "document.querySelector('#servers [data-help]').click()");
                Check("i-Knopf zeigt nur die eine Info, mittig", await Js(f, "$('helpDialog').open&&$('helpText').textContent.includes('drei Punkte')&&!$('helpTopics').offsetHeight&&(r=>Math.abs(r.left+r.right-innerWidth)<3&&Math.abs(r.top+r.bottom-innerHeight)<3)($('helpDialog').getBoundingClientRect())") == "true");
                await Shot(f, "0-tipp");
                await Js(f, "$('allHelp').click()");
                Check("Alle Tipps anzeigen oeffnet die Liste beim Thema", await Js(f, "$('helpDialog').open&&$('helpTopics').offsetHeight>0&&!$('helpMore').offsetHeight&&$('helpTopics').querySelector('.on').textContent==='Privatserver'&&document.querySelectorAll('#helpTopics button').length===Object.keys(HELP).length") == "true");
                await Shot(f, "0-hilfe");
                await Js(f, "$('helpDialog').close();$('openSettings').click();document.querySelector('.row [data-help=eco]').click()");
                Check("Hilfe schaltet nicht aus Versehen etwas um", await Js(f, "$('helpDialog').open&&!document.querySelector('[data-set=eco]').checked&&!state.settings.eco") == "true");
                await Shot(f, "0-info");
                await Js(f, "$('helpDialog').close()");
                await Js(f, "$('settings').close();set('hidden',['help'])");
                Check("Info-Knoepfe lassen sich ausblenden", await Until(f, "state.settings.hidden.length===1&&[...document.querySelectorAll('.info')].every(b=>!b.offsetHeight)&&$('openHelp').offsetHeight>0"));
                await Js(f, "set('hidden',[])");
                await Until(f, "!state.settings.hidden.length");
                await Js(f, "$('pinGame').click();send('favoritePlace',{id:1818,name:'Crossroads'})");
                Check("Lieblingsspiele als Kacheln", await Until(f, "document.querySelectorAll('.favgame img').length===2&&$('pinGame').classList.contains('on')", 8));
                await Js(f, "window.dragFavTo=(from,to,x,y)=>{const e=document.querySelectorAll('.favgame'),d=new DataTransfer(),r=e[to].getBoundingClientRect(),o={bubbles:true,cancelable:true,dataTransfer:d,clientX:r.left+r.width*x,clientY:r.top+r.height*y};e[from].dispatchEvent(new DragEvent('dragstart',o));e[to].dispatchEvent(new DragEvent('dragover',o));e[to].dispatchEvent(new DragEvent('drop',o));e[from].dispatchEvent(new DragEvent('dragend',o))};window.favIds=()=>[...document.querySelectorAll('.favgame')].map(e=>e.dataset.key).join();window.was=favIds();dragFavTo(0,1,.9,.5)");
                Check("Kachel ziehen aendert die Reihenfolge", await Until(f, "favIds()===was.split(',').reverse().join()&&!document.querySelector('.favgame.after,.favgame.before,.favgame.drag')"));
                await Js(f, "$('favView').click()");
                Check("Lieblingsspiele als Liste", await Until(f, "(()=>{const e=document.querySelectorAll('.favgame');return e.length===2&&e[1].offsetTop>e[0].offsetTop&&e[0].offsetWidth>200})()"));
                await Js(f, "dragFavTo(1,0,.5,.1)");
                Check("Auch in der Liste verschiebbar", await Until(f, "favIds()===was"));
                Check("Rechts unten genug Platz, auch im kleinen Fenster", await Js(f, "document.querySelector('.side').offsetHeight>=240&&document.querySelector('.game').scrollHeight<=document.querySelector('.game').clientHeight") == "true");
                await Shot(f, "0-liste");
                f.ClientSize = f.MinimumSize;
                await Task.Delay(300);
                string room = await Js(f, "$('stop').hidden=false;(()=>{const g=document.querySelector('.game'),s=document.querySelector('.side'),a=document.querySelector('aside');return [s.offsetHeight>=150,g.scrollHeight<=g.clientHeight,a.scrollHeight<=a.clientHeight,g.getBoundingClientRect().bottom<=s.getBoundingClientRect().top].join()})()");
                Check("Kleines Fenster: rechts passt alles (" + room + ")", room == "\"true,true,true,true\"");
                Check("Kleines Fenster: Namen stehen in der Liste", await Js(f, "[...document.querySelectorAll('.favgame span:last-child')].every(e=>e.offsetWidth>100)") == "true");
                Check("Kleines Fenster: kein angeschnittener Hinweis", await Js(f, "$('presetList').scrollHeight<=$('presetList').clientHeight") == "true");
                await Shot(f, "0-liste-klein");
                f.ClientSize = new Size(1180, 780);
                await Js(f, "render()");
                await Js(f, "set('favList',false)");
                await Until(f, "!state.settings.favList");
                await Js(f, "$('toPerson').click();setPerson('gibtesnicht_xyz_987')");
                Check("Folgen: unbekannter Username", await Until(f, "$('gameHint').textContent.includes('gibt es nicht')&&document.querySelector('.picker').hidden", 8));
                await Js(f, "startHere([1])");
                Check("Folgen ohne Spieler startet nichts", await Js(f, "$('personField').classList.contains('bad')&&!state.busy&&!$('ask').open") == "true");
                await Js(f, "setPerson('@builderman');toggle(1)");
                Check("Folgen: Spieler mit Bild gefunden", await Until(f, "person&&person.id===156&&$('gameIcon').naturalWidth>0&&$('gameHint').textContent==='@builderman'&&$('start').textContent.trim()==='Mit 1 Account folgen'&&!$('favGames').offsetHeight", 8));
                await Shot(f, "0-folgen");
                await Js(f, "toggle(1);$('toGame').click()");
                Check("Zurueck zum Spiel", await Js(f, "$('gameName').textContent===game.name&&$('personField').hidden&&$('favGames').offsetHeight>0") == "true");
                await Js(f, "setPlace('jailbreak')");
                Check("Spielesuche nach Namen", await Until(f, "hits&&hits.items.length>2&&document.querySelectorAll('#menu .pick').length===hits.items.length&&/jailbreak/i.test(hits.items[0].name)", 12));
                await Until(f, "[...document.querySelectorAll('#menu img')].every(i=>i.naturalWidth>0)", 8);
                await Shot(f, "1-suche");
                await Js(f, "start([1])");
                Check("Start ohne gewaehltes Spiel fragt nach", await Js(f, "$('toasts').textContent.includes('Wähl zuerst ein Spiel')&&!state.busy") == "true");
                await Js(f, "$('toasts').replaceChildren();document.querySelector('#menu .pick').click()");
                Check("Treffer wird uebernommen", await Until(f, "game&&game.result==='ok'&&/jailbreak/i.test(game.name)&&$('menu').hidden", 16));
                await Js(f, "$('newPreset').click();$('presetName').value='Abend';$('presetAccounts').children[0].click();$('presetAccounts').children[1].click();$('presetAt').value='20:00';$('presetAt').oninput();$('presetDays').children[4].click();$('presetStop').value='120'");
                await Shot(f, "2-zeitplan");
                await Js(f, "$('savePreset').click()");
                Check("Zeitplan gespeichert", await Until(f, "state.presets.length===1&&state.presets[0].at==='20:00'&&state.presets[0].days.join()==='5'&&state.presets[0].stopAfter===120&&$('presetList').textContent.includes('20:00')"));
                await Shot(f, "3-hauptfenster");

                await Js(f, "openPlay()");
                Check("Spielzeit-Diagramm zeigt sieben Tage", await Until(f, "document.querySelectorAll('.col').length===7&&document.querySelectorAll('#playGames .share').length===2&&document.querySelectorAll('#playAccounts .share').length===4", 8));
                await Js(f, "document.querySelectorAll('.col')[3].onmouseenter()");
                await Shot(f, "4-spielzeit");
                Check("Summe stimmt mit den Tagen", await Js(f, "$('playSum').textContent===span(sumOf(playtime.accounts.flatMap(a=>a.days)))&&sumOf(playtime.accounts.flatMap(a=>Object.values(a.games)))===sumOf(playtime.accounts.flatMap(a=>a.days))") == "true");
                await Js(f, "$('playFilter').value='1';renderPlay();$('playTable').click()");
                Check("Filter und Tabelle", await Js(f, "document.querySelectorAll('#playChart tbody tr').length===7&&document.querySelectorAll('#playAccounts .share').length===1") == "true");
                await Js(f, "$('playDialog').close();openLayouts()");
                await Shot(f, "5-anordnen");
                await Js(f, "arrange('main')");
                Check("Anordnung wird gemerkt", await Until(f, "state.settings.layout==='main'"));

                f.PickImage = () => picture;
                await Js(f, "$('openSettings').click();document.querySelector('[data-page=p-design]').click();document.querySelector('[data-bg=image]').click()");
                Check("Eigenes Bild verkleinert gespeichert", await Until(f, "state.settings.background==='image'&&state.image&&document.body.classList.contains('bg-image')") && ImageWidth(st.BackgroundPath) == 2560);
                await Js(f, "const probe=new Image();probe.onload=()=>window.photoOk=probe.naturalWidth;probe.src='background.jpg?'+state.image");
                Check("Bild kommt in der Oberflaeche an", await Until(f, "window.photoOk===2560"));
                await Shot(f, "6-design");
                await Js(f, "$('settings').close()");
                await Shot(f, "7-eigenes-bild");
                File.WriteAllText(picture, "kein Bild");
                await Js(f, "send('pickImage')");
                Check("Kaputtes Bild wird gemeldet", await Until(f, "$('toasts').textContent.includes('nicht gelesen')"));
                await Js(f, "$('toasts').replaceChildren();set('background','dots')");
                await Until(f, "state.settings.background==='dots'");
                await Shot(f, "8-punkte");
                await Js(f, "set('background','waves');$('openSettings').click();document.querySelector('[data-page=p-custom]').click()");
                await Until(f, "state.settings.background==='waves'");
                await Shot(f, "9-anpassen");
                Check("Anpassen: jede Gruppe ohne Scrollen", await Js(f, "[...document.querySelectorAll('#partTabs [role=tab]')].reverse().every(b=>{b.click();return $('p-custom').scrollHeight<=$('p-custom').clientHeight})") == "true");
                await Js(f, "document.querySelectorAll('#partTabs [role=tab]')[1].click()");
                await Shot(f, "9-anpassen-rechts");

                await Js(f, "for(const k of ['facts','hero','favgames','presets','log','tags','footer','search'])document.querySelector('[data-part='+k+']').click()");
                await Task.Delay(400);
                await Js(f, "set('hidden',['facts','hero','favgames','presets','log','tags','footer','search','mini','boese'])");
                Check("Widgets ausgeblendet, Unbekanntes verworfen", await Until(f, "state.settings.hidden.length===8&&!document.querySelector('.facts').offsetHeight&&!document.querySelector('footer').offsetHeight&&$('favGames').hidden&&$('tabPresets').hidden&&$('tabServers').getAttribute('aria-selected')==='true'&&!$('servers').hidden&&!!document.querySelector('.addrow')"));
                await Js(f, "$('settings').close();setPlace('jailbreak')");
                Check("Suche aus: nur noch Place-ID und Link", await Until(f, "$('gameHint').textContent.includes('keine Place-ID')"));
                await Js(f, "setPlace(1818);set('compact',true)");
                await Until(f, "state.settings.compact&&game&&game.id===1818");
                await Shot(f, "10-schlank");
                await Js(f, "set('hidden',['presets','servers','log'])");
                Check("Alle Tabs aus: Karte verschwindet", await Until(f, "document.querySelector('.side').hidden"));
                await Js(f, "$('allParts').click();set('compact',false);set('background','glow')");
                Check("Alles wieder einschalten", await Until(f, "!state.settings.hidden.length&&!document.querySelector('.side').hidden&&document.querySelector('.facts').offsetHeight>0"));
                f.ClientSize = f.MinimumSize;
                await Task.Delay(400);
                Check("Kleines Fenster: alles passt", await Js(f, "document.documentElement.scrollWidth<=innerWidth&&$('hint').getBoundingClientRect().bottom<=innerHeight&&document.querySelector('.side').offsetHeight>=170") == "true");
                await Shot(f, "11-klein");
                f.ClientSize = new Size(1180, 780);

                await Js(f, "$('openSettings').click();document.querySelector('[data-page=p-app]').click();document.querySelector('[data-lang=en]').click()");
                Check("Englisch: laedt neu, Einstellungen bleiben offen", await Until(f, "ENGLISH&&state&&$('settings').open&&!$('p-app').hidden", 8) && L.English);
                await Shot(f, "12-englisch-app");
                await Js(f, "document.querySelector('[data-page=p-custom]').click()");
                await Shot(f, "13-englisch-anpassen");
                await Js(f, "$('settings').close();openPreset(state.presets[0]);$('preset').close();openEdit(state.accounts[0]);$('edit').close();openLayouts();$('layoutDialog').close();openPlay();setPlace('jailbreak');toggleMulti();$('ask').close();askStartup();$('ask').close();start([state.accounts[0].id],'','1818');$('ask').close();askRemove(state.accounts[0]);$('ask').close();openPin();$('pinDialog').close();openOptions();$('optionsPick').value='id';saveOptions();$('options').close();for(const k of Object.keys(HELP)){openHelp(k);$('helpDialog').close()}state.news=true;showNews();$('ask').close();openEditMany([1,156]);$('edit').close();send('newFolder',{ids:[1,156]});setFollow(true);setPerson('a');setPerson('');setPerson('gibtesnicht_xyz_987');openHelp('servers')");
                await Shot(f, "13b-englisch-hilfe");
                await Js(f, "$('helpDialog').close()");
                await Until(f, "person", 8);
                await Js(f, "setFollow(false)");
                await Until(f, "hits&&hits.items.length&&playtime", 10);
                await Until(f, "state.folders.length===1&&document.querySelector('.rename')");
                await Js(f, "document.activeElement.blur();openFolder(state.folders[0].id);$('folder').close();openFreeCtx({target:$('list'),clientX:300,clientY:300,preventDefault(){}});closeCtx();openFolderCtx({clientX:300,clientY:300,preventDefault(){}},state.folders[0].id);closeCtx();openFolderList([1]);for(const w of ['deleted','moved','copied','out'])window.chrome.webview.dispatchEvent(Object.assign(new Event('message'),{data:{type:'undo',what:w,count:2,name:'x'}}));showUndo('')");
                await Task.Delay(300);
                await Js(f, "closeCtx();startFolder(state.folders[0].id);$('ask').close();send('removeFolder',{folder:state.folders[0].id})");
                await Until(f, "!state.folders.length");
                await Js(f, "showUndo('');playtime.range=12;renderPlay();playAsTable=true;renderPlay();playtime.range=7;playAsTable=false;renderPlay();$('playDialog').close();const fakeUp=can=>{state.update={version:'9',notes:'',can};openUpdate();$('ask').close();for(const p of ['loading','waiting','']){state.update.phase=p;render()}};fakeUp(true);fakeUp(false);state.update=null;document.querySelector('.acc').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true,clientX:200,clientY:200}));closeCtx();openHelp('keys');$('helpDialog').close();state.round={ids:[1],places:['x']};state.multi.idle=1;state.checking='1/2';renderPresets();renderSettings();state.settings.skipRam=false;state.free=1;checkRam([1],false,()=>{});$('ask').close()");
                await Js(f, "$('playDialog').close();openMenu(false);setPlace(1818)");
                await Until(f, "game&&game.result==='ok'", 8);
                string missing = await Js(f, "[...untranslated].join(' | ')");
                Check("Englisch: kein Text vergessen " + missing, missing == "\"\"");
                string german = await Js(f, "(document.body.innerText.match(/[^\\n]*[äöüßÄÖÜ][^\\n]*/g)||[]).join(' | ')");
                Check("Englisch: keine Umlaute im Fenster " + german, german == "\"\"");
                await Shot(f, "14-englisch");
                await Js(f, "set('language','de')");
                Check("Und zurueck auf Deutsch", await Until(f, "!ENGLISH&&state&&state.settings.language==='de'", 8) && !L.English);


                f.Close();
            }
        }

        static int ImageWidth(string file) { using (Image i = Image.FromFile(file)) return i.Width; }

        static Task Planning()
        {
            return WithFake(false, async (f, st, process) =>
            {
                st.Data.Settings.MultiRoblox = true;
                st.Data.Settings.EcoMode = true;
                DateTime now = DateTime.Now;
                st.Data.Presets.Add(new Preset { Id = "plan", Name = "Plan", PlaceId = 1818, StartAt = now.ToString("HH:mm"), StopAfter = 60, Accounts = { 1, 156, 3 } });
                Check("Zeitplan startet das Profil", await Until(f, "state.accounts.filter(a=>a.status==='running').length===3&&!state.busy", 40) && asked.Count == 3);
                Check("Ende steht beim Profil", await Until(f, "/bis \\d\\d:\\d\\d/.test($('presetList').textContent)"));
                await Task.Delay(1500);
                int saving = 0;
                foreach (Process p in Process.GetProcessesByName(process)) { if (p.PriorityClass == ProcessPriorityClass.BelowNormal) saving++; p.Dispose(); }
                Check("Sparmodus wirkt auf Hintergrundfenster (" + saving + ")", saving == 3);
                await Js(f, "$('openSettings').click();set('eco',false)");
                await Until(f, "!state.settings.eco");
                await Task.Delay(300);
                saving = 0;
                foreach (Process p in Process.GetProcessesByName(process)) { if (p.PriorityClass != ProcessPriorityClass.Normal) saving++; p.Dispose(); }
                Check("Sparmodus aus: alles wieder normal", saving == 0);
                await Js(f, "$('settings').close()");
                await Shot(f, "1-laufen");
                f.stops["plan"] = DateTime.Now;
                Check("Zeitplan beendet das Profil", await Until(f, "state.multi.running===0&&$('log').textContent.includes('nach Plan beendet')&&state.accounts.every(a=>a.status==='')", 10));
                await Task.Delay(2500);
                Check("Und startet es nicht nochmal", await Js(f, "state.multi.running===0&&!state.busy") == "true" && asked.Count == 3);

                // Ohne Multi-Roblox darf ein Plan kein offenes Spiel schliessen
                await Js(f, "set('multi',false)");
                await Until(f, "!state.settings.multi");
                await Js(f, "send('start',{ids:[13],place:'1818',server:'',force:true,mode:''})");
                await Until(f, "state.accounts.find(a=>a.id===13).status==='running'&&!state.busy", 15);
                st.Data.Presets.Add(new Preset { Id = "plan2", Name = "Zweiter", PlaceId = 1818, StartAt = DateTime.Now.ToString("HH:mm"), Accounts = { 1 } });
                Check("Plan ohne Multi laesst das offene Spiel in Ruhe", await Until(f, "$('log').textContent.includes('\"Zweiter\" ist nicht gestartet')", 10) && await Js(f, "state.accounts.find(a=>a.id===13).status==='running'&&state.multi.running===1") == "true" && asked.Count == 4);
                await Js(f, "send('stop',{ids:[13]})");
                await Until(f, "state.multi.running===0", 8);
            });
        }

        /// Version, die es bei GitHub angeblich gibt. In Wirklichkeit dieses Programm.
        static void FakeRelease(string version, bool damaged)
        {
            byte[] file = File.ReadAllBytes(Application.ExecutablePath);
            string sha;
            using (System.Security.Cryptography.SHA256 h = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
            if (damaged) file[1000]++;
            Updates.Repo = "wer/was";
            Updates.Load = url => Task.FromResult(file);
            Updates.Fetch = url => Task.FromResult("{\"tag_name\":\"v" + version + "\",\"html_url\":\"https://github.com/wer/was/releases/tag/v" + version + "\",\"body\":\"- Rechtsklick-Menü bei den Accounts\\n- Spielzeit für Monat und Jahr\",\"assets\":[{\"name\":\"X.exe\",\"browser_download_url\":\"https://github.com/wer/was/releases/download/v" + version + "/X.exe\",\"digest\":\"sha256:" + sha + "\"}]}");
        }

        /// Alles, was mit 1.14 dazukam und kein Roblox braucht
        static async Task News()
        {
            string version = Application.ProductVersion, exe = Path.Combine(dir, "App.exe"), started = null, copied = "";
            File.WriteAllText(exe, "alt");
            Store st = Sample();
            st.Data.Settings.NewsSeen = "1.0";
            DateTime now = DateTime.Now;
            for (int i = 200; i >= 0; i--) st.Data.Accounts[i % 3].AddPlayed(now.AddDays(-i), 1800 + i * 37 % 5400, i % 2 == 0 ? 1818 : 920587237);
            FakeRelease(version, true);
            using (MainForm f = Open(st, "RAM_KeinProzess"))
            {
                f.AppVersion = "1.0";
                f.ExeFile = exe;
                f.StartExe = (file, a) => started = a;
                f.CopyText = t => copied = t;
                await f.Ready;
                Check("Update meldet sich von selbst", await Until(f, "$('ask').open&&$('askTitle').textContent.includes('" + version + "')&&$('askText').textContent.includes('Rechtsklick-Menü')&&$('askCheckText').textContent.includes('automatisch')", 10));
                await Shot(f, "1-update");
                await Js(f, "$('ask').close()");
                Check("Aber nur einmal pro Version", await Until(f, "state.update.seen&&!$('ask').open&&!$('update').hidden") && st.Data.Settings.UpdateSeen == version);
                Check("Nach 'Spaeter' bleibt ein Knopf direkt links neben Multi-Roblox", await Js(f, "$('update').nextElementSibling===$('pill')&&$('pill').getBoundingClientRect().left-$('update').getBoundingClientRect().right<14&&$('update').offsetWidth>120&&$('update').textContent.includes('" + version + "')") == "true");
                await Shot(f, "1-update-knopf");
                await Js(f, "$('update').click()");
                Check("Er oeffnet dieselbe Meldung nochmal", await Js(f, "$('ask').open&&$('ask').dataset.kind==='update'&&$('askActions').lastElementChild.textContent==='Jetzt aktualisieren'") == "true");
                await Js(f, "$('ask').close()");
                await Js(f, "$('openSettings').click();document.querySelector('[data-page=p-app]').click()");
                await Shot(f, "2-einstellungen-app");
                await Js(f, "$('checkUpdate').click()");
                Check("Von Hand suchen oeffnet die Meldung", await Until(f, "$('ask').open&&!$('settings').open"));
                await Js(f, "$('askActions').lastElementChild.click()");
                Check("Beschaedigtes Update wird nicht eingespielt", await Until(f, "$('log').textContent.includes('Update hat nicht geklappt')&&!state.busy&&!state.update.phase", 10) && File.ReadAllText(exe) == "alt" && started == null && !File.Exists(exe + ".new"));
                await Js(f, "$('toasts').replaceChildren();$('update').click()");
                Check("Danach fuehrt der Knopf zur Seite", await Js(f, "$('askActions').lastElementChild.textContent==='Seite öffnen'") == "true");
                await Js(f, "$('ask').close()");

                await Until(f, "document.querySelectorAll('.avatar img').length>=4", 12);
                await Js(f, "window.rowOf=id=>document.querySelector('.acc[data-id=\"'+id+'\"]');window.right=id=>rowOf(id).dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true,clientX:300,clientY:330}));right(1)");
                Check("Rechtsklick-Menue", await Js(f, "!$('ctx').hidden&&['Starten','Username kopieren','Bearbeiten'].every(t=>$('ctx').textContent.includes(t))&&!$('ctx').textContent.includes('Beenden')&&[...selected].join()==='1'") == "true");
                await Shot(f, "3-rechtsklick");
                await Js(f, "[...$('ctx').querySelectorAll('button')].find(b=>b.textContent==='Username kopieren').click()");
                Check("Username kopiert, Menue zu", await Until(f, "$('ctx').hidden") && await Wait(() => copied == "Roblox"));
                await Js(f, "toggle(156);right(1);$('ctx').querySelector('.c-green').click()");
                Check("Farbe fuer mehrere auf einmal", await Until(f, "state.accounts.filter(a=>a.color==='green').length===2&&document.querySelectorAll('.acc .mark.c-green').length===2"));
                await Js(f, "openEdit(state.accounts.find(a=>a.id===261));$('note').value='Trading, nicht verkaufen';$('editColors').querySelector('.c-orange').click()");
                await Shot(f, "4-bearbeiten");
                await Js(f, "$('saveEdit').click()");
                Check("Notiz und Farbe stehen in der Liste", await Until(f, "rowOf(261).querySelector('.note').textContent.includes('nicht verkaufen')&&!!rowOf(261).querySelector('.c-orange')"));
                Store other = new Store(Path.Combine(dir, "zweit"));
                Backup.Merge(other, Backup.Create(st.Data));
                Check("Sicherung nimmt Notiz und Farbe mit", other.Data.Accounts.Any(a => a.Note == "Trading, nicht verkaufen" && a.Color == "orange"));

                await Js(f, "selected.clear();render();window.press=(key,o)=>document.body.dispatchEvent(new KeyboardEvent('keydown',{key,bubbles:true,cancelable:true,...o}));press('a',{ctrlKey:true})");
                Check("Strg+A waehlt alle", await Js(f, "selected.size===6") == "true");
                await Shot(f, "5-liste");
                await Js(f, "press('Enter')");
                Check("Enter startet die Auswahl", await Js(f, "$('ask').open&&$('askTitle').textContent==='Multi-Roblox ist aus'") == "true");
                await Js(f, "press('a',{ctrlKey:true});$('ask').close();press('Escape')");
                Check("Esc hebt die Auswahl auf", await Js(f, "selected.size===0") == "true");
                await Js(f, "press('f',{ctrlKey:true})");
                Check("Strg+F springt in die Suche", await Js(f, "document.activeElement===$('search')") == "true");

                await Js(f, "$('search').blur();state.settings.skipRam=false;state.settings.skipStartHint=true;state.free=900;setPlace('1818');start([1])");
                Check("Wenig RAM: fragt vorher", await Js(f, "$('ask').open&&$('ask').dataset.kind==='ram'&&!state.busy") == "true");
                await Shot(f, "6-ram");
                await Js(f, "$('ask').close()");

                int asking = 0, most = 0;
                f.CheckUser = async a =>
                {
                    most = Math.Max(most, ++asking);
                    await Task.Delay(250);
                    asking--;
                    return a.UserId == 3 ? null : new RobloxUser { Id = a.UserId == 2 ? 0 : a.UserId, Name = a.Name };
                };
                await Js(f, "$('openSettings').click();document.querySelector('[data-page=p-data]').click();$('checkLogins').click()");
                Check("Login-Check zeigt den Fortschritt", await Until(f, "$('checkLogins').textContent.includes('/6')&&$('checkLogins').disabled"));
                await Shot(f, "7-logins");
                Check("Login-Check findet den abgelaufenen", await Until(f, "!state.busy&&state.accounts.filter(a=>a.status==='login').map(a=>a.id).join()==='2'&&$('log').textContent.includes('abgelaufene Logins: 1')&&$('log').textContent.includes('ohne Antwort von Roblox: 1')", 8) && most == 2);
                await Js(f, "$('settings').close();$('toasts').replaceChildren();openPlay()");
                await Until(f, "playtime&&playtime.range===7&&document.querySelectorAll('.col').length===7");
                await Js(f, "document.querySelector('[data-range=\"30\"]').click()");
                Check("Spielzeit: 30 Tage", await Until(f, "document.querySelectorAll('.col').length===30"));
                await Shot(f, "8-monat");
                await Js(f, "document.querySelector('[data-range=\"12\"]').click()");
                Check("Spielzeit: Jahr", await Until(f, "document.querySelectorAll('.col').length===12&&playtime.accounts.reduce((n,a)=>n+a.days.filter(Boolean).length,0)>15"));
                await Js(f, "document.querySelectorAll('.col')[9].onmouseenter()");
                await Shot(f, "9-jahr");
                await Js(f, "$('playTable').click()");
                Check("Jahr als Tabelle", await Js(f, "document.querySelectorAll('#playChart tbody tr').length===12") == "true");
                await Js(f, "$('playDialog').close()");

                FakeRelease(version, false);
                await Js(f, "send('checkUpdate')");
                Check("Nach neuer Suche wieder zum Einspielen", await Until(f, "$('ask').open&&$('askActions').lastElementChild.textContent==='Jetzt aktualisieren'"));
                await Js(f, "$('askCheck').checked=true;$('askActions').lastElementChild.click()");
                Check("Update eingespielt, App startet neu", await Wait(() => f.IsDisposed || !f.Visible, 15) && started != null && started.Contains("--updated " + Process.GetCurrentProcess().Id) && !started.Contains("--tray"));
                Check("Neue Datei liegt da, die alte wartet aufs Aufraeumen", File.ReadAllBytes(exe).SequenceEqual(File.ReadAllBytes(Application.ExecutablePath)) && File.ReadAllText(exe + ".old") == "alt" && !File.Exists(exe + ".new") && st.Data.Settings.AutoUpdate);
            }

            // Von selbst: beim Start, wenn es eingeschaltet ist. Danach meldet sich die neue Version.
            started = null;
            st = new Store(Path.Combine(dir, "data"));
            using (MainForm f = Open(st, "RAM_KeinProzess"))
            {
                f.AppVersion = "1.0";
                f.ExeFile = exe;
                f.StartExe = (file, a) => { throw new InvalidOperationException("Testfehler"); };
                await f.Ready;
                byte[] before = File.ReadAllBytes(exe);
                Check("Automatisch: startet die neue nicht, kommt die alte zurueck", await Until(f, "$('log').textContent.includes('Testfehler')&&!state.busy", 10) && File.ReadAllBytes(exe).SequenceEqual(before) && !File.Exists(exe + ".old"));
                await Task.Delay(4500);
                Check("Und versucht es nicht dauernd wieder", await Js(f, "logEntries.filter(e=>e.Text.includes('Testfehler')).length") == "1");
                f.Close();
            }
            using (MainForm f = Open(st, "RAM_KeinProzess"))
            {
                f.AppVersion = "1.0";
                f.ExeFile = exe;
                f.StartExe = (file, a) => started = a;
                Check("Automatisch: aktualisiert beim Start ohne Nachfrage", await Wait(() => started != null, 15) && await Wait(() => f.IsDisposed || !f.Visible));
            }
            using (MainForm f = Open(st, "RAM_KeinProzess"))
            {
                f.ExeFile = exe;
                f.JustUpdated = true;
                await f.Ready;
                Check("Neue Version raeumt die alte weg und sagt Bescheid", await Until(f, "$('log').textContent.includes('Auf Version " + version + " aktualisiert')&&!state.update") && !File.Exists(exe + ".old"));
                f.Close();
            }
            Updates.Repo = "";
        }

        static async Task<bool> Wait(Func<bool> done, int seconds = 5)
        {
            for (int i = 0; i < seconds * 10 && !done(); i++) await Task.Delay(100);
            return done();
        }

        static ToolStripItem TrayItem(MainForm f, string text)
        {
            f.FillTray();
            return f.TrayMenu.Items.Cast<ToolStripItem>().FirstOrDefault(i => i.Text.Contains(text));
        }

        /// Start ins Hauptmenue, und was passiert, wenn man dort selbst ein Spiel waehlt
        static Task Menu()
        {
            return WithFake(false, async (f, st, process) =>
            {
                string row = "state.accounts.find(a=>a.id===1)", other = "state.accounts.find(a=>a.id===156)";
                args = "--fakemenu 90 0 \"" + logs + "\" 0";
                await Js(f, "set('multi',true);setPlace('')");
                await Until(f, "state.multi.active");
                Check("Ohne Auswahl ist der Knopf gesperrt", await Js(f, "$('startMenu').disabled&&$('startMenu').offsetHeight>30") == "true");
                await Js(f, "pickOnly(1);$('startMenu').click()");
                Check("Startet ins Hauptmenue, ganz ohne Spiel", await Until(f, row + ".status==='running'&&" + row + ".lobby&&!state.busy&&rowOf1().includes('Im Roblox-Menü')".Replace("rowOf1()", "document.querySelector('.acc[data-id=\"1\"] .stat').textContent"), 15) && string.Join(",", asked) == "1:Menue");
                args = normal;
                await Js(f, "send('start',{ids:[156],place:'1818',server:'',force:true,mode:''})");
                Check("Das Spiel eines anderen wird nicht verwechselt", await Until(f, other + ".status==='running'&&" + other + ".game==='Crossroads'", 15) && await Js(f, row + ".lobby&&!" + other + ".lobby") == "true");
                await Task.Delay(2500);
                Check("Zeit im Menue zaehlt nicht als Spielzeit", st.Data.Accounts.First(a => a.UserId == 1).PlayedTotal == 0 && st.Data.Accounts.First(a => a.UserId == 156).PlayedTotal > 1);
                await Shot(f, "1-menue");
                File.AppendAllText(Directory.GetFiles(logs).Single(x => File.ReadAllText(x).StartsWith("x Start")), "x ! Joining game '" + Guid.NewGuid() + "' place 1818 at 127.0.0.1\n");
                Check("Im Menue ein Spiel gewaehlt: wird erkannt", await Until(f, "!" + row + ".lobby&&" + row + ".game==='Crossroads'&&" + row + ".onServer", 8));
                await Js(f, "send('stop',{ids:[1,156]})");
                await Until(f, "state.multi.running===0&&state.accounts.every(a=>a.status==='')", 8);
                Check("Letzte Runde merkt sich das Menue", await Js(f, "state.round.places.includes('Hauptmenü')") == "true");
                await Js(f, "document.querySelector('.acc[data-id=\"1\"]').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true,clientX:300,clientY:330}))");
                await Shot(f, "2-rechtsklick");
                f.ClientSize = f.MinimumSize;
                await Js(f, "closeCtx();$('openSettings').click();set('language','en')");
                await Until(f, "ENGLISH&&state", 8);
                await Js(f, "pickOnly(1);toggle(156)");
                Check("Kleines Fenster: beide Knoepfe passen", await Js(f, "$('start').scrollWidth<=$('start').clientWidth&&$('startMenu').scrollWidth<=$('startMenu').clientWidth") == "true");
                await Shot(f, "3-klein");
            });
        }

        /// Menue unten rechts, letzte Runde, Aufraeumen und "Roblox beim Beenden schliessen"
        static Task Quitting()
        {
            return WithFake(false, async (f, st, process) =>
            {
                string exe = Path.Combine(dir, process + ".exe");
                Func<int> alive = () => new ProcessTracker(process).Snapshot().Count;
                List<string> questions = new List<string>();
                bool answer = true;
                f.Confirm = q => { questions.Add(q); return answer; };
                st.Data.Presets.Add(new Preset { Id = "p", Name = "Abend & Farm", PlaceId = 1818, Accounts = { 1, 156 } });
                Check("Unten rechts: Profil da, keine leere Runde", TrayItem(f, "Abend && Farm") != null && TrayItem(f, "Letzte Runde") == null && TrayItem(f, "Alle Roblox") == null);
                await Until(f, "state.presets.length===1");
                TrayItem(f, "Abend").PerformClick();
                Check("Ohne Multi-Roblox fragt das Fenster nach", await Until(f, "$('ask').open&&$('askTitle').textContent==='Multi-Roblox ist aus'"));
                await Js(f, "$('ask').close();set('multi',true)");
                await Until(f, "state.multi.active");
                TrayItem(f, "Abend").PerformClick();
                Check("Profil startet unten rechts", await Until(f, "state.accounts.filter(a=>a.status==='running').length===2&&!state.busy", 20));
                await Js(f, "$('tabPresets').click()");
                await Shot(f, "1-runde");
                Check("Runde gemerkt", await Until(f, "state.round.ids.length===2&&$('presetList').textContent.includes('Letzte Runde')&&document.querySelector('[data-key=round]').disabled"));
                FakeRelease("99.0", false);
                f.ExeFile = Path.Combine(dir, "App.exe");
                bool restarted = false;
                f.StartExe = (file, a) => restarted = true;
                await Js(f, "send('checkUpdate')");
                await Until(f, "$('ask').open&&$('ask').dataset.kind==='update'");
                await Js(f, "$('askActions').lastElementChild.click()");
                Check("Update wartet, solange Roblox laeuft", await Until(f, "state.update.phase==='waiting'&&$('update').textContent.includes('sobald Roblox')") && !restarted);
                await Js(f, "set('updates',false)");
                await Until(f, "!state.update");

                TrayItem(f, "Alle Roblox").PerformClick();
                Check("Unten rechts alle Fenster schliessen", await Until(f, "state.multi.running===0&&!state.busy", 8) && questions.Count == 1);
                asked.Clear();
                await Until(f, "state.accounts.every(a=>a.status==='')&&!document.querySelector('[data-key=round]').disabled");
                await Js(f, "document.querySelector('[data-key=round]').click()");
                Check("Letzte Runde startet dieselben Accounts", await Until(f, "state.accounts.filter(a=>a.status==='running').length===2&&!state.busy", 20) && string.Join(",", asked) == "1:1818,156:1818");

                string flag = Path.Combine(dir, "nie");
                Process.Start(exe, "--faketray 90 0 \"" + logs + "\" 0 \"" + flag + "\"").Dispose();
                await Task.Delay(6000);
                await Js(f, "$('openSettings').click()");
                Check("Haengendes Roblox wird gezaehlt", await Until(f, "state.multi.idle===1&&!$('closeIdle').disabled&&state.multi.running===2"));
                await Js(f, "$('closeIdle').click()");
                Check("Aufraeumen laesst die Spiele offen", await Until(f, "state.multi.idle===0&&state.multi.running===2&&!state.busy") && alive() == 2);
                await Js(f, "$('settings').close()");

                Process.Start(exe, "--faketray 90 0 \"" + logs + "\" 0 \"" + flag + "\"").Dispose();
                await Task.Delay(1500);
                await Js(f, "set('closeRoblox',true)");
                await Until(f, "state.settings.closeRoblox");
                st.Data.Settings.KeepInTray = true;
                f.Close();
                Check("X versteckt nur, Roblox bleibt", !f.Visible && !f.IsDisposed && alive() == 3);
                answer = false;
                TrayItem(f, "Beenden").Owner.Items.Cast<ToolStripItem>().Last().PerformClick();
                Check("Beenden fragt, Nein laesst alles offen", !f.IsDisposed && alive() == 3 && questions.Last().Contains("mit geschlossen"));
                answer = true;
                TrayItem(f, "Beenden").Owner.Items.Cast<ToolStripItem>().Last().PerformClick();
                Check("Ja schliesst auch Roblox ohne Fenster", await Wait(() => alive() == 0));
                Updates.Repo = "";
            });
        }

        static void LogoSheet()
        {
            string[] colors = { "#2f7bff", "#0f9fb8", "#1f9d5c", "#8b5cf6", "#db4593", "#e0454b", "#e8741c", "#ffe14d" };
            using (Bitmap sheet = new Bitmap(1120, 800))
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(60, 64, 72));
                for (int i = 0; i < colors.Length; i++)
                {
                    int x = 10 + i % 4 * 278, y = 10 + i / 4 * 390;
                    foreach (int[] s in new[] { new[] { 256, 0, 0 }, new[] { 64, 0, 270 }, new[] { 48, 76, 278 }, new[] { 32, 136, 286 }, new[] { 24, 180, 290 }, new[] { 16, 216, 294 } })
                        using (Bitmap b = Logo.Draw(s[0], ColorTranslator.FromHtml(colors[i]))) g.DrawImage(b, x + s[1], y + s[2], s[0], s[0]);
                }
                sheet.Save(Path.Combine(dir, "logo.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rectangle r);

        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] static extern IntPtr GetClassLongPtr(IntPtr h, int index);

        static string ReadShared(string file)
        {
            using (StreamReader r = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) return r.ReadToEnd();
        }

        static string logs, normal, args;
        static readonly List<string> asked = new List<string>();

        /// Oeffnet die App mit einem Schein-Roblox unter eigenem Prozessnamen
        static async Task WithFake(bool alreadyRunning, Func<MainForm, Store, string, Task> body)
        {
            string exe = Path.Combine(dir, "Schein" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
            File.Copy(Application.ExecutablePath, exe);
            logs = Path.Combine(dir, "logs");
            Directory.CreateDirectory(logs);
            GameLog.KickSeconds = 2;
            string process = Path.GetFileNameWithoutExtension(exe);
            args = normal = "--fake 90 0 \"" + logs + "\" 0";
            Store st = Sample();
            st.Data.Settings.DelaySeconds = 2;
            if (alreadyRunning) { Process.Start(exe, args).Dispose(); await Task.Delay(1500); }
            try
            {
                using (MainForm f = Open(st, process))
                {
                    f.GetLaunchUri = (a, t) => { asked.Add(a.UserId + ":" + (t.Menu ? "Menue" : t.FollowId != 0 ? "F" + t.FollowId : t.JobId != null ? "J" + t.JobId : t.Server == null ? t.PlaceId.ToString() : "S" + t.Server.LinkCode)); return Task.FromResult("test"); };
                    f.OpenUri = uri => Process.Start(exe, args).Dispose();
                    f.LogDir = logs;
                    await f.Ready;
                    await body(f, st, process);
                    f.Close();
                }
            }
            finally { new ProcessTracker(process).KillAll(); }
        }

        static Task Launching()
        {
            return WithFake(true, async (f, st, process) =>
            {
                    Check("Start-Hinweis, wenn Roblox schon laeuft", await Until(f, "$('ask').open&&$('askTitle').textContent==='Roblox läuft schon'"));
                    await Shot(f, "1-hinweis");
                    await Js(f, "$('askActions').lastElementChild.click()");
                    Check("Alle schliessen raeumt auf", await Until(f, "state.multi.running===0&&!$('ask').open", 8));

                    await Js(f, "selected.clear();selected.add(1);selected.add(261);setPlace('1818');render();$('start').click();$('askActions').lastElementChild.click()");
                    Check("Zwei Accounts laufen gleichzeitig", await Until(f, "state.accounts.filter(a=>a.status==='running').length===2&&!state.busy", 30));
                    Check("Eigenes Spiel pro Account", string.Join(",", asked.OrderBy(x => x)) == "1:1818,261:920587237");
                    Check("RAM pro Account und gesamt", await Until(f, "state.accounts.filter(a=>a.ram>5).length===2&&$('usage').textContent.startsWith('2 Roblox-Fenster')"));
                    Check("Zeigt, was gespielt wird", await Until(f, "state.accounts.filter(a=>a.game==='Crossroads').length===2&&document.querySelectorAll('.acc.live .stat')[0].textContent.startsWith('Spielt Crossroads')", 8));
                    await Shot(f, "2-laufen");
                    await Js(f, "state.accounts.forEach(a=>{if(a.status==='running'){a.ram=1200;a.today=5}});window.info=p=>{state.settings.hidden=p;render();return document.querySelector('.acc.live .ram').textContent}");
                    Check("RAM und Zeit einzeln abschaltbar", await Js(f, "(()=>{const both=info([]),ram=info(['rowtime']),time=info(['rowram']),none=info(['rowram','rowtime']);info([]);return both===ram+time&&ram.includes('RAM')&&!ram.includes('heute')&&time.includes('heute')&&!time.includes('RAM')&&none===''})()") == "true");
                    Check("Laufende Auswahl: Knopf sperrt", await Js(f, "$('start').disabled&&$('start').textContent.trim()==='Laufen schon alle'") == "true");
                    await Js(f, "toggle(156)");
                    Check("Einer dazu: Knopf zaehlt nur den neuen", await Js(f, "!$('start').disabled&&$('start').textContent.trim()==='Noch 1 Account starten'") == "true");
                    await Shot(f, "2-noch-einer");
                    await Js(f, "toggle(156)");

                    List<IntPtr> windows = new List<IntPtr>();
                    foreach (Process p in Process.GetProcessesByName(process)) { windows.Add(p.MainWindowHandle); p.Dispose(); }
                    await WindowGrid.ArrangeAsync(windows, new Rectangle(-20000, -20000, 1600, 900), "grid");
                    await Task.Delay(500);
                    Rectangle r1, r2; // hier: X/Y = links/oben, Width/Height = rechts/unten
                    GetWindowRect(windows[0], out r1); GetWindowRect(windows[1], out r2);
                    Check("Raster: Fenster liegen nebeneinander", r1.X == -20000 && r1.Width == -19200 && r2.X == -19200 && r2.Width == -18400 && r1.Height == -19100);

                    int pid = 0;
                    IntPtr win = IntPtr.Zero;
                    foreach (Process p in Process.GetProcessesByName(process)) { pid = p.Id; win = p.MainWindowHandle; p.Dispose(); }
                    if (Sound.IsMuted(pid) == null) lines.Add("OK     Ton uebersprungen: kein Audiogeraet");
                    else
                    {
                        bool silent = await Until(f, "state.accounts.filter(a=>a.muted).length===2");
                        Check("Accounts starten stumm, auch im Windows-Mixer", silent && Sound.IsMuted(pid) == true);
                        await Js(f, "send('mute',{id:1});send('mute',{id:261})");
                        await Until(f, "!state.accounts.some(a=>a.muted)");
                        Check("Ton wieder an", Sound.IsMuted(pid) == false);
                    }
                    ShowWindow(win, 7); // minimieren
                    await Task.Delay(300);
                    bool small = IsIconic(win);
                    await Js(f, "document.querySelectorAll('.acc.live .avatar').forEach(e=>e.click())");
                    await Task.Delay(800);
                    Check("Klick aufs Profilbild holt das Fenster", small && !IsIconic(win));

                    asked.Clear();
                    await Js(f, "selected.clear();selected.add(156);joinTo(state.accounts.find(a=>a.id===1))");
                    Check("Zum Hauptaccount auf denselben Server", await Until(f, "state.accounts.find(a=>a.id===156).status==='running'&&!state.busy", 15)
                        && asked.Count == 1 && asked[0].StartsWith("156:J") && Directory.GetFiles(logs).Any(x => ReadShared(x).Contains(asked[0].Substring(5))));
                    await Js(f, "start([13],'','',false,'',{id:99,name:'Freund'})");
                    Check("Spieler folgen startet den Account", await Until(f, "state.accounts.find(a=>a.id===13).status==='running'&&!state.busy&&$('log').textContent.includes('folgt Freund')", 15) && asked.Last() == "13:F99");
                    await Js(f, "send('follow',{ids:[2],user:2,name:'x',mode:''})");
                    Check("Sich selbst folgen geht nicht", await Until(f, "$('log').textContent.includes('nicht selbst folgen')&&!state.busy"));
                    await Js(f, "send('stop',{ids:[1,261,156,13]})");
                    Check("Beenden gilt nicht als Absturz", await Until(f, "state.multi.running===0&&state.accounts.every(a=>a.status==='')", 8));

                    await Js(f, "set('autoRestart',true);send('addServer',{link:'https://www.roblox.com/games/1818/x?privateServerLinkCode=42'})");
                    await Until(f, "state.servers.length===1&&state.settings.autoRestart");
                    args = "--fake 7 3 \"" + logs + "\" 0"; // stuerzt nach 7 Sekunden ab
                    asked.Clear();
                    await Js(f, "selected.clear();selected.add(156);startOnServer(state.servers[0])");
                    Check("Start auf Privatserver", await Until(f, "state.accounts.find(a=>a.id===156).status==='running'&&state.servers[0].last>0", 12) && asked[0] == "156:S42");
                    args = normal;
                    Check("Absturz wird gemeldet", await Until(f, "$('toasts').textContent.includes('abgestürzt')", 12));
                    Check("Und startet wieder auf demselben Server", await Until(f, "state.accounts.find(a=>a.id===156).status==='running'&&!state.busy", 15) && asked.Count == 2 && asked[1] == "156:S42");
                    await Js(f, "$('tabLog').click()");
                    await Shot(f, "3-absturz");
                    Check("Spielzeit laeuft mit", st.Data.Accounts.First(a => a.UserId == 1).PlayedTotal > 3);
                    await Js(f, "set('multi',false)");
                    await Until(f, "!state.settings.multi");
            });
        }

        /// Weitere Accounts starten und abbrechen, waehrend einer noch laedt
        static Task Queueing()
        {
            return WithFake(false, async (f, st, process) =>
            {
                Func<string, string> has = x => "state.accounts.find(a=>a.id===" + x.Split(':')[0] + ").status==='" + x.Split(':')[1] + "'";
                await Js(f, "set('multi',true);setPlace('1818')");
                await Until(f, "state.multi.active");
                asked.Clear();
                await Js(f, "pickOnly(1);$('start').click()");
                Check("Erster startet, Knopf bricht nur ihn ab", await Until(f, has("1:starting") + "&&$('start').textContent.trim()==='Abbrechen'"));
                await Js(f, "pickOnly(156)");
                Check("Anderer Account: Starten statt Abbrechen", await Js(f, "!$('start').disabled&&$('start').textContent.trim()==='1 Account starten'") == "true");
                await Js(f, "$('start').click()");
                await Until(f, has("156:queued"));
                await Js(f, "pickOnly(2);$('start').click()");
                Check("Weitere stellen sich an", await Until(f, has("156:queued") + "&&" + has("2:queued") + "&&" + has("1:starting") + "&&$('hint').textContent.includes('Danach:')"));
                await Shot(f, "1-warteschlange");
                await Js(f, "$('start').click()");
                Check("Wartenden abbrechen laesst die anderen in Ruhe", await Until(f, "state.accounts.find(a=>a.id===2).status===''&&['queued','starting','running'].includes(state.accounts.find(a=>a.id===156).status)"));
                Check("Der Wartende startet von selbst", await Until(f, has("1:running") + "&&" + has("156:running") + "&&!state.busy", 20) && string.Join(",", asked) == "1:1818,156:1818");
                await Js(f, "$('start').click()");
                await Until(f, has("2:starting"));
                await Js(f, "$('start').click()");
                Check("Ladenden abbrechen schliesst nur sein Fenster", await Until(f, "state.accounts.find(a=>a.id===2).status===''&&!state.busy&&state.multi.running===2", 15) && await Js(f, has("1:running") + "&&" + has("156:running")) == "true");
                await Js(f, "send('stop',{ids:[1,156]})"); // sonst fragt die App beim Schliessen nach
                await Until(f, "state.multi.running===0", 8);
            });
        }

        /// Roblox liegt nach dem Schliessen ohne Fenster im Hintergrund und uebernimmt den naechsten Start
        static Task Tray()
        {
            return WithFake(false, async (f, st, process) =>
            {
                string flag = Path.Combine(dir, "los"), exe = Path.Combine(dir, process + ".exe");
                Process.Start(exe, "--faketray 90 0 \"" + logs + "\" 0 \"" + flag + "\"").Dispose();
                await Task.Delay(6000);
                Check("Roblox im Hintergrund zaehlt nicht als Spiel", await Until(f, "state.multi.running===0&&!$('ask').open") && new ProcessTracker(process).Snapshot().Count == 1);
                int idle = new ProcessTracker(process).Snapshot().Keys.First();
                args = "--fakestub \"" + flag + "\" 0";
                await Js(f, "send('start',{ids:[1],place:'1818',server:'',force:true,mode:''})");
                Check("Start ueber den Hintergrund-Prozess erkannt", await Until(f, "state.accounts.find(a=>a.id===1).status==='running'&&!state.busy", 20));
                await Task.Delay(7000); // so lange lebt der weitergebende Prozess nicht
                Check("Und bleibt auf laufend, mit Spielname", await Until(f, "state.accounts.find(a=>a.id===1).status==='running'&&state.accounts.find(a=>a.id===1).game==='Crossroads'&&state.accounts.find(a=>a.id===1).onServer&&state.multi.running===1"));
                if (Sound.IsMuted(idle) != null) Check("Auch dort startet er stumm", Sound.IsMuted(idle) == true);
                await Shot(f, "1-hintergrund");

                using (MainForm again = Open(new Store(Path.Combine(dir, "data")), process))
                {
                    again.LogDir = logs;
                    await again.Ready;
                    Check("Nach Neustart der App wiedererkannt", await Until(again, "state.accounts.find(a=>a.id===1).status==='running'&&state.accounts.find(a=>a.id===1).onServer", 8));
                    again.Close();
                }
                using (Process p = Process.GetProcessById(idle)) ShowWindow(p.MainWindowHandle, 0); // geschlossen, Prozess bleibt
                Check("Fenster zu, Prozess noch da: gilt als beendet", await Until(f, "state.accounts.find(a=>a.id===1).status===''&&state.multi.running===0", 14));
                new ProcessTracker(process).KillIdle();
                await Task.Delay(500);
                Check("Hintergrund-Prozess laesst sich aufraeumen", new ProcessTracker(process).Snapshot().Count == 0);
            });
        }

        static Task Kicking()
        {
            return WithFake(false, async (f, st, process) =>
            {
                    var works = f.GetLaunchUri;
                    f.GetLaunchUri = (a, t) => { throw new InvalidOperationException("Testfehler"); };
                    await Js(f, "send('start',{ids:[13],place:'1818',server:'',force:true,mode:''})");
                    Check("Fehler: rote Meldung mit x", await Until(f, "state.accounts.find(a=>a.id===13).status==='error'&&!state.busy&&document.querySelectorAll('.dismiss').length===1", 8));
                    await Js(f, "$('toasts').replaceChildren()");
                    await Shot(f, "0-fehler");
                    await Js(f, "document.querySelector('.dismiss').click()");
                    Check("x macht die Meldung weg, waehlt nichts aus", await Until(f, "state.accounts.find(a=>a.id===13).status===''&&!document.querySelector('.dismiss')&&!document.querySelector('.acc.err')&&!selected.size"));
                    f.GetLaunchUri = works;
                    Action<string> open = f.OpenUri;
                    f.OpenUri = uri => { open(uri); System.Threading.Thread.Sleep(2500); f.OpenUri = open; }; // der PC hakt beim ersten Start
                    args = "--fake 90 0 \"" + logs + "\" 6"; // fliegt nach 6 Sekunden vom Server, Fenster bleibt offen
                    await Js(f, "set('autoRestart',false);setPlace('1818');start([2])");
                    Check("Vor dem ersten Start: Hinweis auf Multi-Roblox", await Js(f, "$('ask').open&&$('askText').textContent.includes('Multi-Roblox jetzt ein')&&!state.busy") == "true" && asked.Count == 0);
                    await Shot(f, "1-hinweis");
                    await Js(f, "$('askCheck').checked=true;$('askActions').children[1].click()");
                    Check("Rauswurf erkannt, Fenster noch offen", await Until(f, "state.accounts.find(a=>a.id===2).status==='kicked'&&state.multi.running===1", 20));
                    await Shot(f, "4-rauswurf");
                    Check("Nicht mehr fragen gemerkt, Multi bleibt aus", await Js(f, "state.settings.skipStartHint&&!state.settings.multi&&$('hint').textContent.startsWith('Multi-Roblox ist aus')") == "true");
                    await Js(f, "start([3])");
                    Check("Zweiter Account ohne Multi: warnt vorher", await Js(f, "$('ask').open&&$('askText').textContent.includes('würde dabei beendet')&&$('askActions').children.length===3&&!state.busy") == "true" && asked.Count == 1);
                    await Shot(f, "5-zweiter");
                    await Js(f, "$('ask').close()");
                    args = normal;
                    await Js(f, "document.querySelector('[data-key=\"r:2\"]').click()");
                    Check("Neu verbinden klappt", await Until(f, "state.accounts.find(a=>a.id===2).status==='running'&&!state.busy&&state.multi.running===1", 15) && string.Join(",", asked) == "2:1818,2:1818");
                    await Js(f, "send('stop',{ids:[2]})");
                    await Until(f, "state.multi.running===0", 8);
                    args = "--fake 90 0 \"" + logs + "\" 6";
                    await Js(f, "set('autoRestart',true);send('start',{ids:[3],place:'1818',server:'',force:true,mode:''})");
                    await Until(f, "state.accounts.find(a=>a.id===3).status==='running'", 12);
                    args = normal;
                    Check("Rauswurf: verbindet automatisch neu", await Until(f, "state.accounts.find(a=>a.id===3).status==='running'&&!state.busy&&$('log').textContent.includes('Wird neu verbunden')&&state.multi.running===1", 25) && asked.Count == 4);

                    Func<int> fakePid = () => new ProcessTracker(process).Snapshot().Keys.FirstOrDefault();
                    if (Sound.IsMuted(fakePid()) == null) { lines.Add("OK     Ton uebersprungen: kein Audiogeraet"); return; }
                    await Task.Delay(2500);
                    Check("Neu verbunden und weiter stumm", Sound.IsMuted(fakePid()) == true);
                    await Js(f, "set('autoRestart',false)");
                    foreach (Process p in Process.GetProcessesByName(process)) { p.CloseMainWindow(); p.Dispose(); } // wie das X am Fenster
                    bool gone = await Until(f, "state.multi.running===0", 8);
                    await Task.Delay(10000); // Windows speichert den Ton erst nach ein paar Sekunden
                    f.OpenUri("");
                    bool? quiet = null;
                    for (int i = 0; i < 25 && quiet == null; i++) { await Task.Delay(200); quiet = fakePid() == 0 ? null : Sound.IsMuted(fakePid()); }
                    Check("Selbst geschlossen: das naechste Roblox hat wieder Ton", gone && quiet == false);
            });
        }
    }
}
