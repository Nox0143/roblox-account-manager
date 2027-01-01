using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace RobloxManager
{
    public static class Theme
    {
        public static Color Back = Color.FromArgb(12, 15, 23);
        public static bool Dark = true;
        public static Icon AppIcon = Logo.MakeIcon(ColorTranslator.FromHtml(new Settings().Accent));

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll", EntryPoint = "SetClassLongPtrW")]
        static extern IntPtr SetClassLongPtr(IntPtr hwnd, int index, IntPtr value);
        static Icon classBig, classSmall; // behalten, sonst raeumt .NET sie weg, waehrend Windows sie noch zeigt

        /// Antwortet das Fenster gerade nicht, nimmt die Taskleiste das Symbol der Fensterklasse.
        /// Ohne das hier zeigt sie dann das blaue Symbol der EXE.
        public static void ClassIcon(Form f)
        {
            Icon big = new Icon(AppIcon, SystemInformation.IconSize), small = new Icon(AppIcon, SystemInformation.SmallIconSize);
            SetClassLongPtr(f.Handle, -14, big.Handle);
            SetClassLongPtr(f.Handle, -34, small.Handle);
            classBig = big;
            classSmall = small;
        }

        public static void Apply(Form f)
        {
            f.Icon = AppIcon;
            f.BackColor = Back;
            f.HandleCreated += (s, e) => { Caption(f); ClassIcon(f); Taskbar.Mark(f); };
            f.HandleDestroyed += (s, e) => Taskbar.Clear(f);
        }

        /// Faerbt die Titelleiste passend. Aeltere Windows-Versionen ignorieren das einfach.
        public static void Caption(Form f)
        {
            int dark = Dark ? 1 : 0, color = ColorTranslator.ToWin32(Back);
            DwmSetWindowAttribute(f.Handle, 20, ref dark, 4);
            DwmSetWindowAttribute(f.Handle, 35, ref color, 4);
        }
    }

    /// Startbild, solange WebView2 laedt. Die Oberflaeche zeigt danach genau dasselbe (#splash in app.css) und blendet es weich aus.
    class Splash : Control
    {
        readonly Timer timer = new Timer { Interval = 15 };
        readonly Stopwatch time = Stopwatch.StartNew();
        readonly Color accent;
        Bitmap logo;

        public Splash(Color accent)
        {
            this.accent = accent;
            BackColor = Theme.Back;
            Dock = DockStyle.Fill;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            timer.Tick += (s, e) => Invalidate();
            timer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            float f = DeviceDpi / 96f, x = Width / 2f, y = Height / 2f;
            int size = (int)Math.Round(96 * f);
            if (logo == null || logo.Width != size) { if (logo != null) logo.Dispose(); logo = Logo.Draw(size, accent); }
            e.Graphics.DrawImage(logo, (int)(x - size / 2f), (int)(y - 64 * f), size, size);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float width = 120 * f, left = x - width / 2, top = y + 56 * f, part = width * 0.4f;
            double way = time.Elapsed.TotalSeconds % 1.1 / 1.1;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(60, accent))) e.Graphics.FillRectangle(b, left, top, width, 3 * f);
            e.Graphics.SetClip(new RectangleF(left, top, width, 3 * f));
            using (SolidBrush b = new SolidBrush(accent)) e.Graphics.FillRectangle(b, left - part + (float)(way * (width + part)), top, part, 3 * f);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); if (logo != null) logo.Dispose(); }
            base.Dispose(disposing);
        }
    }

    /// Das Fenster. Die Oberflaeche selbst liegt als HTML im Ordner "ui" und spricht ueber Nachrichten mit dieser Klasse.
    public partial class MainForm : Form
    {
        const string UiHost = "app.example"; // nicht ".local": das sucht Windows erst zwei Sekunden im Netzwerk
        Splash splash;
        const int MaxRestarts = 3; // pro Account in 10 Minuten, damit nichts endlos neu startet

        readonly Store store;
        readonly MultiRobloxLock multi;
        readonly ProcessTracker tracker;
        readonly Dictionary<long, string> status = new Dictionary<long, string>();
        readonly Dictionary<long, string> avatars = new Dictionary<long, string>();
        readonly Dictionary<long, string> gameIcons = new Dictionary<long, string>();
        readonly Dictionary<long, string> gameNames = new Dictionary<long, string>();
        readonly Dictionary<long, List<DateTime>> crashes = new Dictionary<long, List<DateTime>>();
        readonly Dictionary<long, GameLog> games = new Dictionary<long, GameLog>();
        ICollection<int> quietBefore; // gesetzt, solange ein Account stumm startet: Roblox-Prozesse von vorher
        const long AnyPlace = 1818; // Spielseite, deren Startfunktion zum Folgen dient, wenn das Spiel unbekannt ist
        readonly Dictionary<int, bool> muted = new Dictionary<int, bool>(); // Prozess -> zuletzt gesetzter Zustand
        readonly Dictionary<int, bool> eco = new Dictionary<int, bool>();
        public readonly Dictionary<string, DateTime> stops = new Dictionary<string, DateTime>(); // Start-Profil -> Ende
        readonly Queue<ExitInfo> restarts = new Queue<ExitInfo>();
        readonly JavaScriptSerializer json = Json.Make();
        WebView2 view;
        LogScan scan;
        bool searching;
        string lastProblem = "";
        readonly List<DateTime> failures = new List<DateTime>();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Timer timer = new Timer { Interval = 2000 };
        readonly Timer focusTimer = new Timer { Interval = 400 };
        readonly TaskCompletionSource<bool> ready = new TaskCompletionSource<bool>();
        bool busy, launching, cancelCurrent, exiting, trayHintShown, locked, startHidden, autostart, ecoWarned;
        int activePid, foreground, pinFails;
        class Job { public Account A; public Target T; public bool Quiet, Wait; }
        readonly List<Job> queue = new List<Job>(); // Accounts, die auf ihren Start warten
        Account current;                            // wird gerade gestartet
        UpdateInfo update;
        bool updating, updateWanted, replacing, killOnExit, started;
        string badUpdate = "", checking = ""; // badUpdate: liess sich nicht einspielen. checking: Fortschritt beim Login-Check
        DateTime nextCheck = DateTime.MaxValue;
        double unsavedPlay;
        DateTime lastCount = DateTime.UtcNow, pinWait;
        string lastState = "", shownLanguage;

        // Der Selbsttest ersetzt diese Schritte, sonst laeuft alles ueber Roblox und Windows.
        public Func<Account, Target, Task<string>> GetLaunchUri;
        public Action<string> OpenUri = OpenRoblox;
        public Func<bool, string> PickFile; // true = zum Speichern, null = abgebrochen
        public Func<string> PickImage;
        public Action<string, ToolTipIcon> ShowTip;
        public string LogDir = GameLog.DefaultDir;
        public Func<string, bool> Confirm;
        public Func<Account, Task<RobloxUser>> CheckUser;
        public Action<string> CopyText = t => Clipboard.SetText(t);
        public string AppVersion = Application.ProductVersion, ExeFile = Application.ExecutablePath;
        public Action<string, string> StartExe = (file, arguments) => Process.Start(file, arguments).Dispose();
        public bool JustUpdated; // gerade durch ein Update neu gestartet
        public ContextMenuStrip TrayMenu { get { return tray.ContextMenuStrip; } }

        public Task Ready { get { return ready.Task; } }
        public WebView2 View { get { return view; } }
        Settings Set { get { return store.Data.Settings; } }

        public MainForm(Store store, string[] lockNames, string processName)
        {
            this.store = store;
            multi = new MultiRobloxLock(lockNames);
            tracker = new ProcessTracker(processName);
            GetLaunchUri = GetUriFromRoblox;
            PickFile = AskForFile;
            PickImage = AskForImage;
            ShowTip = (text, kind) => tray.ShowBalloonTip(5000, Text, text, kind);
            Confirm = question => MessageBox.Show(question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
            CheckUser = AskRobloxWho;
            L.English = Set.Language == "en";
            locked = HasPin;
            autostart = Autostart.Enabled;
            Color accent = ColorTranslator.FromHtml(Set.Accent), back = Set.Theme == "light" ? Color.FromArgb(242, 243, 246) : Color.FromArgb(12, 14, 19);
            Theme.Dark = Set.Theme != "light";
            Theme.Back = Color.FromArgb((back.R * 97 + accent.R * 3) / 100, (back.G * 97 + accent.G * 3) / 100, (back.B * 97 + accent.B * 3) / 100);

            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Account Manager";
            ClientSize = new Size(1180, 780);
            MinimumSize = new Size(940, 700);
            StartPosition = FormStartPosition.CenterScreen;
            Theme.Apply(this);
            // Liegt zuerst fertig gross neben dem sichtbaren Bereich, sonst uebermalt es das Startbild mit einer leeren Flaeche.
            view = new WebView2 { DefaultBackgroundColor = Theme.Back };
            Layout += (s, e) => { if (splash != null) view.Bounds = new Rectangle(new Point(ClientSize.Width, 0), ClientSize); };
            Controls.Add(view);
            Controls.Add(splash = new Splash(accent));
            splash.BringToFront();

            ApplyIcon();
            tray.Text = Text;
            tray.ContextMenuStrip = new ContextMenuStrip();
            tray.ContextMenuStrip.Opening += (s, e) => { FillTray(); e.Cancel = false; };
            FillTray();
            tray.DoubleClick += (s, e) => ShowAgain();
            tray.Visible = Set.KeepInTray;

            timer.Tick += async (s, e) =>
            {
                try { await Tick(); }
                catch (Exception ex) { if (ex.Message != lastProblem) { lastProblem = ex.Message; Complain(ex); } } // nicht alle zwei Sekunden dasselbe
            };
            focusTimer.Tick += (s, e) => FollowFocus();
            Shown += async (s, e) =>
            {
                if (startHidden) { Hide(); ShowInTaskbar = true; Opacity = 1; }
                try { await InitAsync(); }
                catch (Exception ex)
                {
                    ready.TrySetException(ex);
                    MessageBox.Show(this, L.T("Die Oberfläche konnte nicht geladen werden:\n", "The interface could not be loaded:\n") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    exiting = true;
                    Close();
                }
            };
        }

        /// Menue unten rechts. Gesperrt verraet es nichts ueber Profile.
        public void FillTray()
        {
            ToolStripItemCollection items = tray.ContextMenuStrip.Items;
            foreach (ToolStripItem old in items.Cast<ToolStripItem>().ToList()) old.Dispose();
            items.Add(L.T("Öffnen", "Open"), null, (s, e) => ShowAgain());
            List<Preset> presets = locked || !On("presets") ? new List<Preset>() : store.Data.Presets.Take(10).ToList();
            bool round = !locked && On("repeat") && RoundAccounts().Count > 0, can = !busy || launching && multi.Active;
            if (presets.Count > 0 || round) items.Add(new ToolStripSeparator());
            foreach (Preset p in presets)
            {
                string id = p.Id;
                items.Add(L.T("Starten: ", "Start: ") + (p.Name ?? "").Replace("&", "&&"), null, async (s, e) => await FromTray(id)).Enabled = can;
            }
            if (round) items.Add(L.T("Letzte Runde nochmal starten", "Start last round again"), null, async (s, e) => await FromTray("")).Enabled = can;
            int idle, windows = tracker.Games(out idle).Count;
            if (windows + idle > 0 && !busy) items.Add(new ToolStripSeparator());
            if (windows > 0 && !busy) items.Add(L.T("Alle Roblox-Fenster schließen", "Close all Roblox windows"), null, async (s, e) =>
            {
                if (Confirm(L.T("Alle laufenden Spiele werden sofort beendet. Fortfahren?", "All running games will be closed right away. Continue?"))) await Guard(CloseAllRoblox);
            });
            if (idle > 0 && !busy) items.Add(L.T("Roblox im Hintergrund beenden", "Close Roblox in the background"), null, async (s, e) => await Guard(CloseIdle));
            items.Add(new ToolStripSeparator());
            items.Add(L.T("Beenden", "Quit"), null, (s, e) => { exiting = true; Close(); });
        }

        /// Startet ein Profil (oder die letzte Runde, id leer) von unten rechts. Muss erst etwas gefragt werden, macht das die Oberflaeche.
        async Task FromTray(string id)
        {
            Preset p = store.Data.Presets.FirstOrDefault(x => x.Id == id);
            int count = p == null ? RoundAccounts().Count : p.Accounts.Count;
            if (!multi.Active && (tracker.Games().Count > 0 || count > 1 && !Set.MultiRoblox))
            {
                ShowAgain();
                Post(new { type = "fromTray", id = id });
                return;
            }
            try { await (p == null ? StartGuard(() => StartRound("")) : RunPreset(p)); }
            catch (Exception ex) { Complain(ex); }
        }

        /// Die Meldungen von .NET zu Netzwerkfehlern versteht niemand.
        static string Plain(Exception ex) { return ex is System.Net.WebException ? "Roblox ist gerade nicht erreichbar." : ex.Message; }

        void Complain(Exception ex) { Log("Fehler: " + Plain(ex), "err"); }

        bool On(string part) { return !Set.Hidden.Contains(part); }

        /// Startet unsichtbar im Infobereich
        public void StartHidden()
        {
            startHidden = true;
            ShowInTaskbar = false;
            Opacity = 0;
        }

        static void OpenRoblox(string uri)
        {
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("roblox-player"))
                if (k == null) throw new InvalidOperationException("Roblox ist auf diesem PC nicht installiert. Hol es dir auf roblox.com.");
            using (Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })) { }
        }

        /// Logo in der Akzentfarbe fuer Fenster, Taskleiste und Infobereich
        void ApplyIcon()
        {
            Icon = Theme.AppIcon = Logo.MakeIcon(ColorTranslator.FromHtml(Set.Accent));
            Taskbar.SaveIcon(store.Root, Logo.Ico(ColorTranslator.FromHtml(Set.Accent)));
            if (IsHandleCreated) { Theme.ClassIcon(this); Taskbar.Mark(this); }
            tray.Icon = new Icon(Theme.AppIcon, SystemInformation.SmallIconSize);
        }

        async Task InitAsync()
        {
            await view.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, store.UiCacheDir));
            CoreWebView2 web = view.CoreWebView2;
            web.Settings.AreDefaultContextMenusEnabled = false;
            web.Settings.AreBrowserAcceleratorKeysEnabled = false;
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.IsStatusBarEnabled = false;
            web.Settings.IsZoomControlEnabled = false;
            web.AddWebResourceRequestedFilter("https://" + UiHost + "/*", CoreWebView2WebResourceContext.All);
            web.WebResourceRequested += ServeUi;
            web.NavigationStarting += (s, e) => { if (!IsUi(e.Uri)) e.Cancel = true; };
            web.NewWindowRequested += (s, e) => e.Handled = true;
            web.WebMessageReceived += OnMessage;
            web.ProcessFailed += OnViewFailed;
            Navigate();
        }

        /// Die Anzeige laeuft in eigenen Prozessen. Stirbt einer, zum Beispiel bei vollem Arbeitsspeicher, laedt sie neu. Spiele und Multi-Roblox bleiben unberuehrt.
        async void OnViewFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            bool whole = e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited;
            if (IsDisposed || !whole && e.ProcessFailedKind != CoreWebView2ProcessFailedKind.RenderProcessExited) return; // den Rest faengt WebView2 selbst
            failures.RemoveAll(t => t < DateTime.UtcNow.AddMinutes(-1));
            failures.Add(DateTime.UtcNow);
            if (failures.Count > 5) return;
            await Task.Delay(300);
            if (IsDisposed) return;
            lastState = "";
            try
            {
                if (!whole) { view.CoreWebView2.Reload(); return; }
                WebView2 old = view;
                view = new WebView2 { DefaultBackgroundColor = Theme.Back, Dock = DockStyle.Fill };
                Controls.Remove(old);
                old.Dispose();
                Controls.Add(view);
                await InitAsync();
            }
            catch (Exception ex) { Complain(ex); }
        }

        /// Die Sprache steht in der Adresse, deshalb laedt ein Wechsel die Oberflaeche neu.
        void Navigate()
        {
            shownLanguage = Set.Language;
            view.CoreWebView2.Navigate("https://" + UiHost + "/index.html?lang=" + shownLanguage + "&theme=" + Set.Theme + "&accent=" + Set.Accent.Substring(1));
        }

        void ApplyLanguage()
        {
            L.English = Set.Language == "en";
            FillTray();
            if (Set.Language != shownLanguage) Navigate();
        }

        /// Liefert die Oberflaeche direkt aus der EXE.
        void ServeUi(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            string name = "ui" + new Uri(e.Request.Uri).AbsolutePath;
            byte[] file = name == "ui/logo.png" ? Logo.Png(192, ColorTranslator.FromHtml(Set.Accent))
                : name == "ui/background.jpg" ? (File.Exists(store.BackgroundPath) ? File.ReadAllBytes(store.BackgroundPath) : null) : Embedded.Read(name);
            string type = name.EndsWith(".png") ? "image/png" : name.EndsWith(".jpg") ? "image/jpeg" : name.EndsWith(".html") ? "text/html" : name.EndsWith(".css") ? "text/css" : "text/javascript";
            e.Response = file == null
                ? view.CoreWebView2.Environment.CreateWebResourceResponse(null, 404, "Not Found", "")
                : view.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(file), 200, "OK",
                    "Content-Type: " + type + "; charset=utf-8\r\nCache-Control: no-store");
        }

        static bool IsUi(string url) { return url.StartsWith("https://" + UiHost + "/", StringComparison.Ordinal); }

        // ---------- Nachrichten der Oberflaeche ----------

        async void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!IsUi(e.Source)) return;
            try { await Dispatch(json.Deserialize<Dictionary<string, object>>(e.TryGetWebMessageAsString())); }
            catch (Exception ex) { Complain(ex); }
            PushState();
        }

        async Task Dispatch(Dictionary<string, object> m)
        {
            string cmd = (string)m["cmd"];
            if (locked && cmd != "ready" && cmd != "caption" && cmd != "unlock" && cmd != "shown") return;
            if (await FolderCommand(cmd, m)) return;
            switch (cmd)
            {
                case "ready":
                    if (store.Data.Accounts.Count == 0) Set.NewsSeen = AppVersion; // wer neu anfaengt, kennt das Alte nicht
                    FindRunning();
                    ShowAll();
                    timer.Start();
                    focusTimer.Start();
                    ready.TrySetResult(true);
                    Updates.CleanUp(ExeFile);
                    if (JustUpdated) { JustUpdated = false; Log("Auf Version " + AppVersion + " aktualisiert.", "ok"); }
                    if (store.Trouble != "") { Log(store.Trouble, "err"); store.Trouble = ""; }
                    bool begin = !started;
                    started = true;
                    await Task.WhenAll(LoadAvatars(), LoadGameIcons(), CheckUpdate(false));
                    await TryUpdate(begin);
                    break;
                case "shown": if (splash != null) { Splash old = splash; splash = null; view.Dock = DockStyle.Fill; old.Dispose(); } break;
                case "unlock": Unlock((string)m["pin"]); break;
                case "lock": Lock(); break;
                case "setPin":
                    if (HasPin || !Pin.Valid((string)m["pin"])) break;
                    Set.PinHash = Pin.Make((string)m["pin"]);
                    store.Save();
                    Log("PIN-Sperre eingeschaltet.", "ok");
                    break;
                case "removePin":
                    if (!TryPin((string)m["pin"])) { Log("Die PIN stimmt nicht, oder du musst kurz warten.", "err"); break; }
                    Set.PinHash = null;
                    store.Save();
                    Log("PIN-Sperre ausgeschaltet.", "");
                    break;
                case "backup": SaveBackup(); break;
                case "restore": await Guard(LoadBackup); break;

                case "set": ChangeSetting((string)m["key"], m["value"]); break;
                case "caption":
                    Theme.Back = ColorTranslator.FromHtml((string)m["color"]);
                    Theme.Dark = (bool)m["dark"];
                    BackColor = view.DefaultBackgroundColor = Theme.Back;
                    Theme.Caption(this);
                    break;

                case "add": await Guard(AddAccount); break;
                case "relogin": await Guard(() => Relogin(Find(m["id"]))); break;
                case "remove": await Guard(() => RemoveAccount(Find(m["id"]))); break;
                case "favorite": Account fav = Find(m["id"]); fav.Favorite = !fav.Favorite; store.Save(); break;
                case "edit": await EditAccount(Find(m["id"]), m); break;
                case "editMany": await EditMany(Ids(m), m); break;
                case "rename": Find(m["id"]).Nick = Clean(m["name"], 40); store.Save(); break;
                case "options": Set.Start = ReadOptions(m); store.Save(); break;
                case "hop": Account leaves = Find(m["id"]); await Guard(() => Reconnect(leaves, true)); break;
                case "copyServer": CopyServer(Find(m["id"])); break;
                case "newsSeen": Set.NewsSeen = AppVersion; store.Save(); break;
                case "move": MoveAccount(Find(m["id"]), Find(m["target"]), (bool)m["after"]); break;

                case "start":
                    List<Account> todo = Ids(m);
                    PrivateServer server = (string)m["server"] == "" ? null : FindServer(m["server"]);
                    Preset from = m.ContainsKey("preset") ? store.Data.Presets.FirstOrDefault(p => p.Id == (string)m["preset"]) : null;
                    List<string> homes = Texts(m, "homes");
                    Dictionary<long, Folder> home = new Dictionary<long, Folder>();
                    for (int i = 0; i < todo.Count && i < homes.Count; i++) home[todo[i].UserId] = FindFolder(homes[i]);
                    bool whole = m.ContainsKey("whole") && (bool)m["whole"];
                    Folder box = whole && homes.Count > 0 ? FindFolder(homes[0]) : null;
                    StartOptions extra = box != null ? box.Options : from == null && server == null && Set.Advanced ? Set.Start : null;
                    await StartGuard(() => StartPlace(todo, (string)m["place"], server, (bool)m["force"], (string)m["mode"], a => home.ContainsKey(a.UserId) ? home[a.UserId] : null, whole, extra));
                    if (from != null) PlanStop(from);
                    break;
                case "startMenu": List<Account> calm = Ids(m); await StartGuard(() => StartAccounts(calm, a => new Target { Menu = true }, (string)m["mode"])); break;
                case "follow":
                    List<Account> fans = Ids(m);
                    long star = Convert.ToInt64(m["user"]);
                    Account own = store.Data.Accounts.FirstOrDefault(x => x.UserId == star);
                    string starName = own != null ? LabelOf(own) : Clean(m["name"], 40);
                    if (fans.Remove(own)) Log("{name} kann sich nicht selbst folgen.", "err", own);
                    if (star > 0 && fans.Count > 0)
                        await StartGuard(() => StartAccounts(fans, a => new Target { FollowId = star, FollowName = starName }, (string)m["mode"]));
                    break;
                case "dismiss":
                    Account seen = Find(m["id"]);
                    if (StatusOf(seen) == "error" || StatusOf(seen) == "crash") status.Remove(seen.UserId);
                    DropRestart(seen.UserId);
                    PushState();
                    break;
                case "person": await FindPerson(Clean(m["text"], 40)); break;
                case "cancel": CancelStart(Ids(m)); break;
                case "stop": StopAccounts(Ids(m)); break;
                case "joinTo": Account host = Find(m["id"]); List<Account> guests = Ids(m); await StartGuard(() => JoinTo(host, guests)); break;
                case "reconnect": Account back = Find(m["id"]); await Guard(() => Reconnect(back)); break;
                case "focus":
                    IntPtr window = tracker.WindowOf(Find(m["id"]).UserId);
                    if (window != IntPtr.Zero) WindowGrid.BringToFront(window);
                    else Log("{name} hat gerade kein Fenster.", "err", Find(m["id"]));
                    break;
                case "mute": Account quiet = Find(m["id"]); quiet.Muted = !quiet.Muted; store.Save(); ApplySound(); break;
                case "closeAll": await Guard(CloseAllRoblox); break;
                case "closeIdle": await Guard(CloseIdle); break;
                case "repeat": await StartGuard(() => StartRound((string)m["mode"])); break;
                case "checkLogins": await Guard(CheckLogins); break;
                case "copyName": CopyText(Find(m["id"]).Name); break;
                case "color":
                    string shade = Account.Colors.Contains((string)m["color"]) ? (string)m["color"] : "";
                    foreach (Account x in Ids(m)) x.Color = shade;
                    store.Save();
                    break;
                case "checkUpdate": await CheckUpdate(true); break;
                case "installUpdate": updateWanted = true; await TryUpdate(false); break;
                case "updateSeen": if (update != null) { Set.UpdateSeen = update.Version; store.Save(); } break;
                case "tile":
                    if (Settings.Layouts.Contains((string)m["layout"])) Set.Layout = (string)m["layout"];
                    Set.Monitor = Math.Max(0, Convert.ToInt32(m["monitor"]));
                    store.Save();
                    await Arrange();
                    break;

                case "playtime": await SendPlaytime(Convert.ToInt32(m["range"])); break;
                case "pickImage": ChooseImage(); break;
                case "openUpdate": if (update != null) Process.Start(update.Page).Dispose(); break;

                case "lookup": await Lookup((string)m["text"]); break;
                case "search": await SearchGames(Clean(m["text"], 60)); break;
                case "favoritePlace":
                    long pin = Convert.ToInt64(m["id"]);
                    Place known = store.Data.Places.FirstOrDefault(p => p.Id == pin);
                    if (known == null && pin > 0) store.Data.Places.Add(known = new Place { Id = pin, Name = Clean(m["name"], 100) });
                    if (known == null) break;
                    known.Favorite = !known.Favorite;
                    known.Rank = 0;
                    store.RankFavorites();
                    if (!known.Favorite && known.LastPlayed == 0) store.Data.Places.Remove(known);
                    store.Save();
                    await LoadGameIcons();
                    break;
                case "movePlace": store.MoveFavorite(Convert.ToInt64(m["id"]), Convert.ToInt64(m["target"]), (bool)m["after"]); break;
                case "removePlace":
                    long place = Convert.ToInt64(m["id"]);
                    store.Data.Places.RemoveAll(p => p.Id == place);
                    store.Save();
                    break;

                case "addServer": await AddServer((string)m["link"]); break;
                case "checkServer": await Guard(() => CheckServer(FindServer(m["id"]))); break;
                case "renameServer": FindServer(m["id"]).Name = Clean(m["name"], 40); store.Save(); break;
                case "favoriteServer": PrivateServer fs = FindServer(m["id"]); fs.Favorite = !fs.Favorite; store.Save(); break;
                case "removeServer":
                    PrivateServer gone = FindServer(m["id"]);
                    store.Data.Servers.Remove(gone);
                    foreach (Preset p in store.Data.Presets.Where(x => x.ServerId == gone.Id)) p.ServerId = "";
                    foreach (Folder x in store.Data.Folders.Where(x => x.ServerId == gone.Id)) x.ServerId = "";
                    store.Save();
                    break;

                case "savePreset": await SavePreset(m); break;
                case "removePreset": store.Data.Presets.RemoveAll(p => p.Id == (string)m["id"]); store.Save(); break;

                case "clearLog":
                    store.Log.Clear();
                    store.SaveLog();
                    Post(new { type = "log", reset = true, entries = store.Log });
                    break;
            }
        }

        void ChangeSetting(string key, object value)
        {
            switch (key)
            {
                case "multi": SetMulti((bool)value); return;
                case "skipAsk": Set.SkipMultiAsk = (bool)value; break;
                case "startupCheck": Set.StartupCheck = (bool)value; break;
                case "autoRestart": Set.AutoRestart = (bool)value; break;
                case "tray": tray.Visible = Set.KeepInTray = (bool)value; break;
                case "autostart": Autostart.Enabled = autostart = (bool)value; return;
                case "eco": Set.EcoMode = (bool)value; ecoWarned = false; ApplyEco(); break;
                case "notifyTray": Set.NotifyTray = (bool)value; break;
                case "notifyCrash": Set.NotifyCrash = (bool)value; break;
                case "notifyApp": Set.NotifyApp = (bool)value; break;
                case "notifyUpdate": Set.NotifyUpdate = (bool)value; break;
                case "autoUpdate": Set.AutoUpdate = (bool)value; break;
                case "closeRoblox": Set.CloseRoblox = (bool)value; break;
                case "skipRam": Set.SkipRamHint = (bool)value; break;
                case "startMuted":
                    Set.StartMuted = (bool)value;
                    if (!Set.StartMuted) foreach (Account a in store.Data.Accounts.Where(x => !tracker.IsRunning(x.UserId))) a.Muted = false;
                    break;
                case "skipStartHint": Set.SkipStartHint = (bool)value; break;
                case "compact": Set.Compact = (bool)value; break;
                case "advanced": Set.Advanced = (bool)value; break;
                case "favList": Set.FavList = (bool)value; break;
                case "updates": Set.UpdateCheck = (bool)value; nextCheck = DateTime.UtcNow; if (!Set.UpdateCheck) { update = null; updateWanted = false; } break;
                case "language": Set.Language = (string)value == "en" ? "en" : "de"; ApplyLanguage(); break;
                case "background": if (Settings.Backgrounds.Contains((string)value) && ((string)value != "image" || File.Exists(store.BackgroundPath))) Set.Background = (string)value; break;
                case "dim": Set.Dim = Math.Max(0, Math.Min(90, Convert.ToInt32(value))); break;
                case "hidden":
                    Set.Hidden = ((IEnumerable)value).Cast<object>().Select(x => x as string).Where(x => Settings.Parts.Contains(x)).Distinct().ToList();
                    ApplySound();
                    break;
                case "focusSound": Set.FocusSound = (bool)value; activePid = 0; ApplySound(); break;
                case "hideNames": Set.HideNames = (bool)value; break;
                case "showAvatars": Set.ShowAvatars = (bool)value; break;
                case "keepLog": Set.KeepLog = (bool)value; store.SaveLog(); break;
                case "delay": Set.DelaySeconds = Math.Max(2, Math.Min(120, Convert.ToInt32(value))); break;
                case "theme": Set.Theme = (string)value == "light" ? "light" : "dark"; break;
                case "accent": if (Settings.IsColor((string)value)) { Set.Accent = (string)value; ApplyIcon(); } break;
                case "sort": if (Settings.Sorts.Contains((string)value)) Set.Sort = (string)value; break;
            }
            store.Save();
        }

        static string Clean(object text, int max)
        {
            return Short.Clip((string)text, max);
        }

        Account Find(object id)
        {
            long n = Convert.ToInt64(id);
            return store.Data.Accounts.First(a => a.UserId == n);
        }

        PrivateServer FindServer(object id) { return store.Data.Servers.First(s => s.Id == (string)id); }

        List<Account> Ids(Dictionary<string, object> m)
        {
            return ((IEnumerable)m["ids"]).Cast<object>().Select(Find).ToList();
        }

        bool NameHidden(Account a) { return Set.HideNames || a.HideName; }

        string LabelOf(Account a)
        {
            if (!string.IsNullOrEmpty(a.Nick)) return a.Nick;
            return NameHidden(a) ? "Account " + (store.Data.Accounts.IndexOf(a) + 1) : a.Name;
        }

        // ---------- PIN ----------

        bool HasPin { get { return !string.IsNullOrEmpty(Set.PinHash); } }

        void ShowAll()
        {
            lastState = "";
            if (!locked) Post(new { type = "log", reset = true, entries = store.Log });
            PushState();
        }

        void Lock()
        {
            if (!HasPin) return;
            locked = true;
            ShowAll();
        }

        /// Nach fuenf falschen Versuchen ist 30 Sekunden Pause.
        bool TryPin(string pin)
        {
            if (DateTime.UtcNow < pinWait) return false;
            if (Pin.Check(pin, Set.PinHash)) { pinFails = 0; return true; }
            if (++pinFails % 5 == 0) pinWait = DateTime.UtcNow.AddSeconds(30);
            return false;
        }

        void Unlock(string pin)
        {
            if (!locked) return;
            if (TryPin(pin)) { locked = false; ShowAll(); }
            else Post(new { type = "wrongPin", wait = Math.Max(0, (int)Math.Ceiling((pinWait - DateTime.UtcNow).TotalSeconds)) });
        }

        // ---------- Sicherung ----------

        string AskForFile(bool save)
        {
            using (FileDialog d = save ? (FileDialog)new SaveFileDialog { FileName = L.T("Account-Manager-Sicherung.json", "Account-Manager-Backup.json") } : new OpenFileDialog())
            {
                d.Filter = L.T("Sicherung", "Backup") + " (*.json)|*.json";
                return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
            }
        }

        string AskForImage()
        {
            using (OpenFileDialog d = new OpenFileDialog { Filter = L.T("Bilder", "Images") + "|*.jpg;*.jpeg;*.png;*.bmp" })
                return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
        }

        /// Speichert eine eigene, verkleinerte Kopie. Das Original wird danach nicht mehr gebraucht.
        void ChooseImage()
        {
            string file = PickImage();
            if (file == null) return;
            try
            {
                using (Image i = Image.FromFile(file))
                {
                    double f = Math.Min(1, 2560.0 / Math.Max(i.Width, i.Height));
                    using (Bitmap b = new Bitmap(Math.Max(1, (int)(i.Width * f)), Math.Max(1, (int)(i.Height * f))))
                    {
                        using (Graphics g = Graphics.FromImage(b))
                        {
                            g.Clear(Color.Black);
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.DrawImage(i, 0, 0, b.Width, b.Height);
                        }
                        b.Save(store.BackgroundPath, System.Drawing.Imaging.ImageFormat.Jpeg);
                    }
                }
            }
            catch (OutOfMemoryException) { Log("Das Bild konnte nicht gelesen werden.", "err"); return; } // so meldet GDI+ fremde Formate
            Set.Background = "image";
            store.Save();
        }

        void SaveBackup()
        {
            string file = PickFile(true);
            if (file == null) return;
            File.WriteAllText(file, Backup.Create(store.Data), System.Text.Encoding.UTF8);
            Log("Sicherung gespeichert.", "ok");
        }

        async Task LoadBackup()
        {
            string file = PickFile(false);
            if (file == null) return;
            if (new FileInfo(file).Length > 50000000) { Log("Das ist keine Sicherung vom Account Manager.", "err"); return; }
            HashSet<long> known = new HashSet<long>(store.Data.Accounts.Select(a => a.UserId));
            int added = Backup.Merge(store, File.ReadAllText(file, System.Text.Encoding.UTF8));
            foreach (Account a in store.Data.Accounts.Where(a => !known.Contains(a.UserId))) status[a.UserId] = "login";
            tray.Visible = Set.KeepInTray;
            ApplyLanguage();
            ApplyIcon();
            ApplySound();
            Log("Sicherung geladen." + (added > 0 ? " Neue Accounts musst du einmal einloggen (Stift, \"Neu einloggen\")." : ""), "ok");
            await Task.WhenAll(LoadAvatars(), LoadGameIcons());
        }

        // ---------- Start-Profile ----------

        async Task SavePreset(Dictionary<string, object> m)
        {
            long place = 0;
            string text = Clean(m["place"], 500);
            if (text != "" && !PlaceInput.TryParse(text, out place)) { Log("Das ist keine gültige Place-ID und kein Spiel-Link.", "err"); return; }
            Preset p = store.Data.Presets.FirstOrDefault(x => x.Id == (string)m["id"]);
            if (p == null) store.Data.Presets.Add(p = new Preset { Id = Store.NewProfileName() });
            p.Name = Clean(m["name"], 40);
            if (p.Name == "") p.Name = "Profil " + store.Data.Presets.Count;
            p.Accounts = Ids(m).Select(a => a.UserId).ToList();
            p.ServerId = (string)m["server"] == "" ? "" : FindServer(m["server"]).Id;
            string at = Preset.IsTime((string)m["at"]) ? (string)m["at"] : "";
            List<int> days = ((IEnumerable)m["days"]).Cast<object>().Select(Convert.ToInt32).Where(d => d >= 1 && d <= 7).Distinct().OrderBy(d => d).ToList();
            if (at != p.StartAt || !days.SequenceEqual(p.Days)) { p.StartAt = at; p.Days = days; p.SkipIfPast(DateTime.Now); }
            p.StopAfter = Math.Max(0, Math.Min(1440, Convert.ToInt32(m["stopAfter"])));
            if (place != p.PlaceId) { p.PlaceId = place; p.PlaceName = ""; }
            store.Save();
            PushState();
            if (place == 0 || p.PlaceName != "") return;
            GameInfo g = await TryGame(place);
            if (g != null) { p.PlaceName = g.Name; store.Save(); }
        }

        void PlanStop(Preset p)
        {
            if (p.StopAfter > 0 && p.Accounts.Any(tracker.IsRunning)) stops[p.Id] = DateTime.Now.AddMinutes(p.StopAfter);
        }

        /// Startet und beendet Profile nach Plan. Laeuft auch, wenn die Oberflaeche gesperrt ist.
        async Task RunSchedule()
        {
            StopFinished();
            if (!On("schedule")) { stops.Clear(); return; }
            foreach (Preset p in store.Data.Presets.Where(x => stops.ContainsKey(x.Id)).ToList())
            {
                if (!busy && !p.Accounts.Any(tracker.IsRunning)) { stops.Remove(p.Id); continue; }
                if (DateTime.Now < stops[p.Id]) continue;
                stops.Remove(p.Id);
                Log("Profil \"" + p.Name + "\" ist nach Plan beendet.", "");
                StopAccounts(store.Data.Accounts.Where(a => p.Accounts.Contains(a.UserId)).ToList());
            }
            Preset due = busy ? null : store.Data.Presets.FirstOrDefault(p => p.Due(DateTime.Now));
            if (due == null) return;
            due.MarkDone(DateTime.Now);
            store.Save();
            if (!Set.MultiRoblox && tracker.Games().Count > 0 && due.Accounts.Any(id => !tracker.IsRunning(id)))
            {
                // Ohne Multi-Roblox wuerde der Start das offene Spiel schliessen.
                Log("Profil \"" + due.Name + "\" ist nicht gestartet: Es läuft schon Roblox, und Multi-Roblox ist aus.", "err");
                if (!Visible && Set.NotifyCrash) ShowTip(L.T("Ein geplantes Profil ist nicht gestartet, weil Roblox schon läuft.", "A scheduled preset didn't start because Roblox is already running."), ToolTipIcon.Warning);
                return;
            }
            Log("Profil \"" + due.Name + "\" startet nach Plan.", "");
            await RunPreset(due);
        }

        async Task RunPreset(Preset p)
        {
            List<Account> todo = store.Data.Accounts.Where(a => p.Accounts.Contains(a.UserId)).ToList();
            PrivateServer server = store.Data.Servers.FirstOrDefault(s => s.Id == p.ServerId);
            await StartGuard(() => StartPlace(todo, p.PlaceId == 0 ? "" : p.PlaceId.ToString(), server, p.PlaceId != 0, ""));
            PlanStop(p);
        }

        // ---------- Updates ----------

        /// forced: von Hand gesucht, dann kommt immer eine Antwort
        async Task CheckUpdate(bool forced)
        {
            if (!Set.UpdateCheck && !forced) return;
            nextCheck = DateTime.UtcNow.AddHours(6);
            UpdateInfo found;
            try { found = await Updates.CheckAsync(AppVersion); }
            catch (System.Net.WebException) { nextCheck = DateTime.UtcNow.AddMinutes(30); if (forced) Post(new { type = "updateChecked", result = "offline" }); return; }
            bool fresh = found != null && (update == null || update.Version != found.Version);
            update = found;
            if (forced)
            {
                badUpdate = "";
                PushState(); // die Meldung liest daraus
                Post(new { type = "updateChecked", result = found == null ? "none" : "found" });
            }
            if (fresh && !Visible && Set.NotifyUpdate && !Set.AutoUpdate) ShowTip(L.T("Version " + found.Version + " ist da.", "Version " + found.Version + " is available."), ToolTipIcon.Info);
            PushState();
        }

        /// Solange Roblox laeuft, bleibt die App offen: Ohne sie waere Multi-Roblox aus.
        bool Idle { get { return !launching && restarts.Count == 0 && tracker.Games().Count == 0; } }

        /// Von selbst nur beim Start oder versteckt, damit die App nicht mitten im Klicken neu startet
        async Task TryUpdate(bool begin)
        {
            if (update == null || update.Url == null || updating || busy) return;
            if (!updateWanted && !(Set.AutoUpdate && (begin || !Visible) && update.Version != badUpdate)) return;
            if (Idle) await Guard(InstallUpdate);
        }

        async Task InstallUpdate()
        {
            UpdateInfo u = update;
            updating = true;
            PushState();
            try
            {
                await Updates.DownloadAsync(u, ExeFile + ".new");
                if (!Idle) return; // inzwischen laeuft Roblox, dann spaeter
                Updates.Replace(ExeFile, ExeFile + ".new");
                try { StartExe(ExeFile, "--updated " + Process.GetCurrentProcess().Id + (Visible ? "" : " --tray") + Program.DataArgs); }
                catch (Exception) { Updates.Undo(ExeFile); throw; }
                replacing = exiting = true;
                Close();
            }
            catch (Exception ex)
            {
                badUpdate = u.Version;
                updateWanted = false;
                Log("Das Update hat nicht geklappt: " + (ex is System.Net.WebException ? L.T("GitHub ist gerade nicht erreichbar.", "GitHub can't be reached right now.") : ex.Message), "err");
            }
            finally { updating = false; }
        }


        // ---------- Spielzeit ----------

        /// range: 7 oder 30 Tage, 12 = Monate
        async Task SendPlaytime(int range)
        {
            DateTime now = DateTime.Now, first = new DateTime(now.Year, now.Month, 1);
            List<string> days = range == 12 ? Enumerable.Range(0, 12).Select(i => Short.Month(first.AddMonths(i - 11))).ToList()
                : Enumerable.Range(0, range = range == 30 ? 30 : 7).Select(i => Short.Day(now.AddDays(i + 1 - range))).ToList();
            // Ein Monat ist die Summe seiner Tage und dessen, was schon zusammengefasst ist.
            Func<string, string, bool> within = (key, d) => key == d || d.Length == 7 && key.StartsWith(d + "-");
            Func<KeyValuePair<string, Dictionary<string, double>>, bool> shown = x => days.Any(d => within(x.Key, d));
            List<long> ids = store.Data.Accounts.SelectMany(a => a.PlayedGames.Where(shown)).SelectMany(x => x.Value.Keys).Distinct().Select(long.Parse).ToList();
            foreach (long id in ids.Where(x => NameOf(x) == "").Take(10).ToList())
            {
                GameInfo g = await TryGame(id);
                if (g != null) store.Data.GameNames[id.ToString()] = g.Name;
            }
            // Grosse Spiele bestehen aus mehreren Orten mit eigener ID. Gleicher Name = ein Eintrag.
            Dictionary<string, string> same = ids.GroupBy(x => NameOf(x) == "" ? x.ToString() : NameOf(x)).SelectMany(g => g.Select(x => new { x, main = g.Min() })).ToDictionary(p => p.x.ToString(), p => p.main.ToString());
            ids = same.Values.Distinct().Select(long.Parse).ToList();
            var accounts = store.Data.Accounts.Select(a => new
            {
                id = a.UserId,
                days = days.Select(d => (int)Math.Round(a.PlayedDays.Where(x => within(x.Key, d)).Sum(x => x.Value) / 60)),
                games = a.PlayedGames.Where(shown).SelectMany(x => x.Value).GroupBy(g => same.ContainsKey(g.Key) ? same[g.Key] : g.Key)
                    .ToDictionary(g => g.Key, g => (int)Math.Round(g.Sum(x => x.Value) / 60))
            }).ToList();

            foreach (KeyValuePair<long, string> p in await RobloxApi.GameIconsAsync(ids.Where(x => !gameIcons.ContainsKey(x)))) gameIcons[p.Key] = p.Value;
            Post(new { type = "playtime", range = range, days = days, accounts = accounts, games = ids.Select(x => new { id = x, icon = IconOf(x),
                name = NameOf(x) == "" ? x.ToString() : NameOf(x) }) });
        }

        // ---------- Accounts ----------

        async Task AddAccount()
        {
            string profile = Store.NewProfileName();
            RobloxUser user;
            using (BrowserForm f = new BrowserForm(store.ProfilePath(profile), L.T("Bei Roblox einloggen", "Log in to Roblox"), true))
            {
                f.Show(this);
                await f.InitAsync();
                user = await f.LoginAsync();
                f.Close();
            }
            Account known = user == null ? null : store.Data.Accounts.FirstOrDefault(a => a.UserId == user.Id);
            if (user != null && known == null)
            {
                Account a = new Account { UserId = user.Id, Name = user.Name, Profile = profile };
                store.Data.Accounts.Add(a);
                store.Save();
                Log("{name} hinzugefügt.", "ok", a);
                await LoadAvatars();
                return;
            }
            if (known == null) Log("Login abgebrochen.", "");
            else Log("{name} ist schon in der Liste.", "err", known);
            await store.DeleteProfileAsync(profile);
        }

        async Task Relogin(Account a)
        {
            using (BrowserForm f = new BrowserForm(store.ProfilePath(a.Profile), L.T("Neu einloggen: ", "Log in again: ") + LabelOf(a), true))
            {
                f.Show(this);
                await f.InitAsync();
                RobloxUser user = await f.LoginAsync();
                f.Close();
                if (user == null) Log("Login abgebrochen.", "");
                else if (user.Id != a.UserId)
                    Fail(a, "login", "Hier ist ein anderer Account eingeloggt. Entferne {name} und füg den Account neu hinzu.");
                else
                {
                    a.Name = user.Name;
                    store.Save();
                    status.Remove(a.UserId);
                    Log("{name} ist eingeloggt.", "ok", a);
                }
            }
        }

        async Task RemoveAccount(Account a)
        {
            if (tracker.IsRunning(a.UserId) || Pending(a.UserId)) { Log("{name} läuft noch. Beende erst das Spiel.", "err", a); return; }
            if (!await store.DeleteProfileAsync(a.Profile))
            {
                Log("Die Login-Daten von {name} sind noch in Benutzung. Versuch es gleich nochmal.", "err", a);
                return;
            }
            store.Data.Accounts.Remove(a);
            foreach (Preset p in store.Data.Presets) p.Accounts.Remove(a.UserId);
            foreach (Folder f in store.Data.Folders) f.Accounts.Remove(a.UserId);
            status.Remove(a.UserId);
            DropRestart(a.UserId);
            store.Save();
            Log("Account entfernt.", "");
        }

        async Task EditAccount(Account a, Dictionary<string, object> m)
        {
            a.Nick = Clean(m["nick"], 40);
            a.Note = Clean(m["note"], 80);
            a.Color = Account.Colors.Contains((string)m["color"]) ? (string)m["color"] : "";
            a.HideName = (bool)m["hideName"];
            ChangeFolders(new List<Account> { a }, m);
            string own = Clean(m["own"], 500);
            long id = 0;
            if (own != "" && !PlaceInput.TryParse(own, out id)) Log("Das eigene Spiel von {name} ist keine gültige Place-ID.", "err", a);
            else if (id != a.OwnPlace) { a.OwnPlace = id; a.OwnPlaceName = ""; }
            store.Save();
            PushState();
            if (a.OwnPlace == 0 || !string.IsNullOrEmpty(a.OwnPlaceName)) return;
            GameInfo info = await TryGame(a.OwnPlace);
            if (info != null) { a.OwnPlaceName = info.Name; store.Save(); }
        }

        async Task<RobloxUser> AskRobloxWho(Account a)
        {
            using (BrowserForm f = new BrowserForm(store.ProfilePath(a.Profile), L.T("Login prüfen: ", "Check login: ") + LabelOf(a), false))
            {
                f.Show();
                await f.InitAsync();
                RobloxUser u = await f.GoAsync("https://www.roblox.com/home") ? await f.GetUserAsync() : null;
                f.Close();
                return u;
            }
        }

        /// Fragt zwei Accounts gleichzeitig ab, mehr wuerde den PC ausbremsen.
        async Task CheckLogins()
        {
            List<Account> all = store.Data.Accounts.ToList();
            int done = 0, expired = 0, silent = 0;
            System.Threading.SemaphoreSlim gate = new System.Threading.SemaphoreSlim(2);
            checking = "0/" + all.Count;
            PushState();
            try
            {
                await Task.WhenAll(all.Select(async a =>
                {
                    await gate.WaitAsync();
                    RobloxUser u = null;
                    try { u = await CheckUser(a); }
                    catch (Exception) { } // zaehlt als keine Antwort
                    finally { gate.Release(); }
                    if (u == null) silent++;
                    else if (u.Id == a.UserId) { a.Name = u.Name; if (StatusOf(a) == "login") status.Remove(a.UserId); }
                    else { expired++; if (!tracker.IsRunning(a.UserId)) status[a.UserId] = "login"; }
                    checking = ++done + "/" + all.Count;
                    PushState();
                }));
            }
            finally { checking = ""; }
            store.Save();
            if (silent > 0) Log("Login-Check, ohne Antwort von Roblox: " + silent + ". Versuch es später nochmal.", "err");
            if (expired > 0) Log("Login-Check, abgelaufene Logins: " + expired + ". Klick beim Account auf den Stift und dann auf \"Neu einloggen\".", "err");
            else if (silent == 0) Log("Login-Check: Alle Accounts sind eingeloggt.", "ok");
        }

        void MoveAccount(Account a, Account target, bool after)
        {
            if (a == target) return;
            List<Account> l = store.Data.Accounts;
            l.Remove(a);
            l.Insert(l.IndexOf(target) + (after ? 1 : 0), a);
            store.Save();
        }

        async Task LoadAvatars()
        {
            foreach (KeyValuePair<long, string> p in await RobloxApi.AvatarsAsync(
                store.Data.Accounts.Select(a => a.UserId).Where(id => !avatars.ContainsKey(id)).ToList())) avatars[p.Key] = p.Value;
            PushState();
        }

        // ---------- Spiele ----------

        async Task LoadGameIcons()
        {
            List<long> ids = store.Data.Places.Select(x => x.Id).Concat(store.Data.Servers.Select(x => x.PlaceId))
                .Concat(store.Data.Accounts.Select(x => x.OwnPlace)).Concat(store.Data.Folders.Select(x => x.PlaceId))
                .Concat(store.Data.Presets.Select(x => x.PlaceId)).Where(id => id > 0 && !gameIcons.ContainsKey(id)).Distinct().ToList();
            foreach (KeyValuePair<long, string> p in await RobloxApi.GameIconsAsync(ids)) gameIcons[p.Key] = p.Value;
            PushState();
        }

        /// null = nicht gefunden oder Roblox nicht erreichbar
        async Task<GameInfo> TryGame(long placeId)
        {
            try { return Remember(placeId, await RobloxApi.GameAsync(placeId)); }
            catch (System.Net.WebException) { return null; }
        }

        GameInfo Remember(long placeId, GameInfo g)
        {
            if (g == null) return null;
            gameNames[placeId] = g.Name;
            if (g.Icon != "") gameIcons[placeId] = g.Icon;
            return g;
        }

        string IconOf(long placeId) { return gameIcons.ContainsKey(placeId) ? gameIcons[placeId] : ""; }

        /// Vorschau zum eingegebenen Spiel. "text" geht zurueck, damit die Oberflaeche alte Antworten erkennt.
        async Task Lookup(string text)
        {
            long id;
            if (!PlaceInput.TryParse(text, out id)) { PostGame(text, 0, null, "invalid"); return; }
            GameInfo g;
            try { g = Remember(id, await RobloxApi.GameAsync(id)); }
            catch (System.Net.WebException) { PostGame(text, id, null, "offline"); return; }
            PostGame(text, id, g, g == null ? "missing" : "ok");
        }

        void PostGame(string text, long id, GameInfo g, string result)
        {
            g = g ?? new GameInfo();
            Post(new { type = "game", text = text, id = id, result = result, name = g.Name, icon = g.Icon, banner = g.Banner, playing = g.Playing });
        }

        async Task SearchGames(string text)
        {
            if (text == "" || !On("search")) return;
            List<FoundGame> found = null;
            try { found = await RobloxApi.SearchAsync(text); }
            catch (System.Net.WebException) { }
            Post(new { type = "search", text = text, offline = found == null, items = found ?? new List<FoundGame>() });
        }

        async Task FindPerson(string text)
        {
            FoundUser u = null;
            string result = "missing";
            try
            {
                if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^\w{3,20}$")) u = await RobloxApi.UserAsync(text);
                if (u != null) result = "ok";
            }
            catch (System.Net.WebException) { result = "offline"; }
            u = u ?? new FoundUser();
            Post(new { type = "person", text = text, result = result, id = u.Id, name = u.Name ?? "", display = u.Display ?? "", avatar = u.Avatar });
        }

        // ---------- Private Server ----------

        async Task AddServer(string link)
        {
            PrivateServer s = ServerLink.Parse(link);
            if (s == null) { Log("Das ist kein Privatserver-Link von Roblox.", "err"); return; }
            if (store.Data.Servers.Any(x => x.SameLink(s)))
            {
                Log("Diesen Privatserver hast du schon gespeichert.", "err");
                return;
            }
            s.Id = Store.NewProfileName();
            s.Name = "Server " + (store.Data.Servers.Count + 1);
            store.Data.Servers.Add(s);
            store.Save();
            Log("Privatserver gespeichert.", "ok");
            if (s.PlaceId == 0 && store.Data.Accounts.Count > 0) await Guard(() => CheckServer(s));
            else await FillServerGame(s);
        }

        async Task FillServerGame(PrivateServer s)
        {
            if (s.PlaceId == 0) return;
            GameInfo g = await TryGame(s.PlaceId);
            if (g != null) { s.GameName = g.Name; store.Save(); }
            PushState();
        }

        /// Ob ein Link noch gilt, verraet Roblox nur eingeloggt und nur bei den neuen Freigabe-Links.
        async Task CheckServer(PrivateServer s)
        {
            if (string.IsNullOrEmpty(s.ShareCode))
            {
                Log("Bei alten Privatserver-Links zeigt erst der Start, ob sie noch gehen.", "");
                await FillServerGame(s);
                return;
            }
            Account a = store.Data.Accounts.FirstOrDefault(x => !status.ContainsKey(x.UserId) || status[x.UserId] != "login");
            if (a == null) { Log("Zum Prüfen brauchst du mindestens einen eingeloggten Account.", "err"); return; }
            using (BrowserForm f = new BrowserForm(store.ProfilePath(a.Profile), L.T("Privatserver prüfen", "Check private server"), false))
            {
                f.Show();
                await f.InitAsync();
                await f.GoAsync("https://www.roblox.com/home");
                string problem = await Resolve(f, s);
                f.Close();
                if (problem != null) Log(problem, "err"); else Log("Privatserver-Link ist gültig.", "ok");
            }
            await FillServerGame(s);
        }

        /// Ermittelt Spiel und Code zu einem Freigabe-Link. null = geklappt, sonst die Fehlermeldung.
        async Task<string> Resolve(BrowserForm f, PrivateServer s)
        {
            ShareResult r = await f.ResolveShareAsync(s.ShareCode);
            if (r == null || r.Status == "Error" || r.Universe == 0)
                return "Roblox konnte den Privatserver-Link nicht auflösen. Ist der Account eingeloggt und stimmt der Link?";
            s.State = r.Status == "Valid" ? "ok" : "bad";
            store.Save();
            if (s.State == "bad") return "Der Privatserver-Link ist abgelaufen oder ungültig.";
            s.PlaceId = await RobloxApi.RootPlaceAsync(r.Universe);
            s.LinkCode = r.LinkCode;
            store.Save();
            return s.PlaceId == 0 || string.IsNullOrEmpty(s.LinkCode) ? "Zu diesem Privatserver gibt es kein Spiel mehr." : null;
        }

        // ---------- Multi-Roblox ----------

        void SetMulti(bool on)
        {
            Set.MultiRoblox = on;
            store.Save();
            if (!on) multi.Dispose();
            else if (!AcquireMulti()) multi.TryAcquire();
            Log(!on ? "Multi-Roblox ausgeschaltet." : multi.Active ? "Multi-Roblox ist aktiv."
                : "Multi-Roblox eingeschaltet. Es wird aktiv, sobald das offene Roblox zu ist.", on ? "ok" : "");
        }

        /// Dieser Account soll nicht mehr von selbst neu starten
        void DropRestart(long id)
        {
            List<ExitInfo> keep = restarts.Where(x => x.UserId != id).ToList();
            restarts.Clear();
            foreach (ExitInfo x in keep) restarts.Enqueue(x);
        }

        async Task CloseAllRoblox()
        {
            restarts.Clear(); // sonst geht gleich wieder einer auf
            bool any = tracker.Games().Count > 0;
            Unmute();
            tracker.KillAll();
            for (int i = 0; i < 20 && tracker.Snapshot().Count > 0; i++) await Task.Delay(250);
            int left = tracker.Snapshot().Count;
            if (left > 0) Log(left + " Roblox-Fenster ließen sich nicht schließen.", "err");
            else if (any) Log("Alle Roblox-Fenster geschlossen.", "");
        }

        async Task CloseIdle()
        {
            int before, left;
            tracker.Games(out before);
            tracker.KillIdle();
            await Task.Delay(400);
            tracker.Games(out left);
            if (left < before) Log("Roblox im Hintergrund beendet.", "");
        }

        // ---------- Letzte Runde ----------

        List<Account> RoundAccounts() { return store.Data.Accounts.Where(a => store.Data.Round.Any(r => r.UserId == a.UserId)).ToList(); }

        Target TargetOf(RoundItem r)
        {
            return new Target { PlaceId = r.PlaceId, Server = store.Data.Servers.FirstOrDefault(s => s.Id == r.ServerId), FollowId = r.FollowId, FollowName = r.FollowName, Menu = r.Menu, StopAfter = r.StopAfter };
        }

        /// Laeuft schon ein Account, gehoeren die neuen zur selben Runde.
        void RememberRound(List<Account> todo, Func<Account, Target> targetOf)
        {
            if (!launching && !store.Data.Accounts.Any(a => tracker.IsRunning(a.UserId))) store.Data.Round.Clear();
            foreach (Account a in todo)
            {
                Target t = targetOf(a);
                store.Data.Round.RemoveAll(r => r.UserId == a.UserId);
                store.Data.Round.Add(new RoundItem { UserId = a.UserId, PlaceId = t.Server == null ? t.PlaceId : t.Server.PlaceId, ServerId = t.Server == null ? "" : t.Server.Id, FollowId = t.FollowId, FollowName = t.FollowName, Menu = t.Menu,
                    Pick = t.Choice == null ? "" : t.Choice.Mode, StopAfter = t.StopAfter });
            }
            store.Save();
        }

        async Task StartRound(string mode)
        {
            Dictionary<long, Target> targets = store.Data.Round.ToDictionary(r => r.UserId, TargetOf);
            Dictionary<string, ServerChoice> picks = new Dictionary<string, ServerChoice>(); // wer damals zusammen gestartet ist, bleibt zusammen
            foreach (RoundItem r in store.Data.Round.Where(x => !string.IsNullOrEmpty(x.Pick)))
            {
                if (!picks.ContainsKey(r.Pick)) picks[r.Pick] = ServerChoice.From(r.Pick);
                targets[r.UserId].Choice = picks[r.Pick];
            }
            List<Account> todo = RoundAccounts().Where(a => targets[a.UserId].Menu || targets[a.UserId].PlaceId != 0 || targets[a.UserId].Server != null || targets[a.UserId].FollowId != 0).ToList();
            if (todo.Count > 0) await StartAccounts(todo, a => targets[a.UserId], mode);
        }

        // ---------- Fenster anordnen ----------

        async Task Arrange()
        {
            List<IntPtr> windows = store.Data.Accounts.OrderByDescending(a => a.Favorite).Select(a => tracker.WindowOf(a.UserId)).Where(h => h != IntPtr.Zero).ToList();
            Screen[] all = Screen.AllScreens;
            await WindowGrid.ArrangeAsync(windows, (Set.Monitor > 0 && Set.Monitor <= all.Length ? all[Set.Monitor - 1] : Screen.FromControl(this)).WorkingArea, Set.Layout);
        }

        /// Nach einem Neustart der App: Accounts wiederfinden, deren Fenster noch offen ist
        void FindRunning()
        {
            foreach (Account a in store.Data.Accounts.Where(x => !tracker.IsRunning(x.UserId)))
            {
                if (a.Run == null) continue;
                if (tracker.Adopt(a.UserId, a.Run, new Target { PlaceId = a.Run.PlaceId, Server = store.Data.Servers.FirstOrDefault(s => s.Id == a.Run.ServerId),
                    Menu = a.Run.PlaceId == 0 && string.IsNullOrEmpty(a.Run.ServerId) }))
                {
                    status[a.UserId] = "running";
                    if (a.Run.StopAt > 0) endAt[a.UserId] = new DateTime(a.Run.StopAt, DateTimeKind.Utc);
                }
                else a.Run = null;
            }
            if (Set.MultiRoblox) AcquireMulti();
        }

        /// Der Hintergrund-Prozess von Roblox blockiert Multi-Roblox, obwohl kein Spiel offen ist.
        bool AcquireMulti()
        {
            if (multi.TryAcquire()) return true;
            if (tracker.Games().Count == 0) tracker.KillIdle();
            return false;
        }

        // ---------- Starten und Beenden ----------

        /// force: alle ins angegebene Spiel, auch wenn ein Account ein eigenes hat.
        /// folderOf: in welchem Ordner geklickt wurde. Das eigene Spiel geht vor, ausser der ganze Ordner startet (whole).
        async Task StartPlace(List<Account> todo, string placeText, PrivateServer server, bool force, string mode, Func<Account, Folder> folderOf = null, bool whole = false, StartOptions extra = null)
        {
            long placeId = 0;
            Func<Account, Target> special = a =>
            {
                if (server != null) return new Target { Server = server };
                if (force) return null;
                Folder f = folderOf == null ? null : folderOf(a);
                PrivateServer home = f == null ? null : store.Data.Servers.FirstOrDefault(s => s.Id == f.ServerId);
                if (a.OwnPlace != 0 && !(whole && (home != null || f != null && f.PlaceId != 0))) return new Target { PlaceId = a.OwnPlace };
                return home != null ? new Target { Server = home } : f != null && f.PlaceId != 0 ? new Target { PlaceId = f.PlaceId } : null;
            };
            if (todo.Any(a => special(a) == null) && !PlaceInput.TryParse(placeText, out placeId)) { Log("Das ist keine gültige Place-ID und kein Spiel-Link.", "err"); return; }
            ServerChoice choice = extra == null ? null : ServerChoice.From(extra.Pick);
            await StartAccounts(todo, a => { Target t = special(a); return With(t ?? new Target { PlaceId = placeId }, extra, choice, t == null); }, mode);
        }

        /// Holt Accounts auf den Server, auf dem "host" gerade spielt
        async Task JoinTo(Account host, List<Account> guests)
        {
            Target t = tracker.TargetOf(host.UserId);
            GameLog g;
            if (!multi.Active) Log("Dafür muss Multi-Roblox aktiv sein.", "err");
            else if (t == null || !games.TryGetValue(host.UserId, out g) || g.JobId == "")
                Log("{name} ist gerade auf keinem Server. Warte, bis das Spiel geladen ist.", "err", host);
            else
            {
                Target same = t.Server != null ? new Target { Server = t.Server } : new Target { PlaceId = g.PlaceId, JobId = g.JobId };
                await StartAccounts(guests.Where(a => a != host).ToList(), a => same, "");
            }
        }

        /// hop: im selben Spiel auf einen anderen, moeglichst leeren Server
        async Task Reconnect(Account a, bool hop = false)
        {
            Target t = tracker.TargetOf(a.UserId);
            if (t == null) return;
            GameLog g;
            bool known = games.TryGetValue(a.UserId, out g);
            if (t.Menu && known && g.PlaceId != 0) t = new Target { PlaceId = g.PlaceId, StopAfter = t.StopAfter }; // im Menue selbst ein Spiel gewaehlt
            if (hop)
            {
                long here = CurrentPlace(a);
                if (here == 0 || t.Server != null) { Log("{name} kann hier nicht den Server wechseln.", "err", a); return; }
                t = new Target { PlaceId = here, StopAfter = t.StopAfter, Choice = new ServerChoice("empty") };
                if (known) t.Choice.Avoid.Add(g.JobId);
            }
            DateTime end;
            bool timed = endAt.TryGetValue(a.UserId, out end);
            Unmute(a);
            tracker.Stop(a.UserId);
            for (int i = 0; i < 20 && tracker.IsRunning(a.UserId); i++) await Task.Delay(250);
            // ohne JobId: der alte Server kann weg sein
            if (timed) endAt[a.UserId] = end; // die Uhr laeuft weiter
            await Relaunch(a, new Target { Server = t.Server, PlaceId = t.PlaceId, FollowId = t.FollowId, FollowName = t.FollowName, Menu = t.Menu, Choice = t.Choice, StopAfter = t.StopAfter });
        }

        Task Relaunch(Account a, Target t)
        {
            Enqueue(new List<Account> { a }, x => t, false); // nicht stumm schalten: da bleibt es, wie du es eingestellt hast
            return RunQueue();
        }

        bool Pending(long id) { return status.ContainsKey(id) && (status[id] == "queued" || status[id] == "starting" || status[id] == "cancelling"); }

        void Enqueue(List<Account> todo, Func<Account, Target> targetOf, bool quiet)
        {
            bool first = true;
            foreach (Account a in todo)
            {
                if (tracker.IsRunning(a.UserId)) { Log("{name} läuft schon.", "", a); continue; }
                if (Pending(a.UserId)) continue;
                Target t = targetOf(a);
                if (t.Choice != null) t.Choice.Of(t.PlaceId).Waiting++;
                queue.Add(new Job { A = a, T = t, Quiet = quiet, Wait = !first });
                status[a.UserId] = "queued";
                first = false;
            }
            PushState();
        }

        /// Startet nacheinander alles aus der Warteschlange. Waehrenddessen kann Neues dazukommen.
        async Task RunQueue()
        {
            launching = true;
            try
            {
                for (bool any = false; queue.Count > 0; )
                {
                    Job j = queue[0];
                    for (int s = 0; j.Wait && s < Set.DelaySeconds * 4 && queue.Contains(j); s++) await Task.Delay(250);
                    if (!queue.Contains(j)) continue;
                    if (any && !multi.Active) { Log("Für mehrere Accounts muss Multi-Roblox an sein.", "err"); break; } // sonst wuerde der vorige beendet
                    queue.Remove(j);
                    if (j.Quiet && Set.StartMuted && On("sound")) j.A.Muted = true;
                    current = j.A;
                    cancelCurrent = false;
                    await Launch(j.A, j.T);
                    current = null;
                    any = true;
                }
            }
            finally
            {
                foreach (Job j in queue) status.Remove(j.A.UserId);
                queue.Clear();
                current = null;
                launching = false;
            }
        }

        void CancelStart(List<Account> accounts)
        {
            foreach (Account a in accounts)
            {
                if (a == current) { cancelCurrent = true; status[a.UserId] = "cancelling"; }
                else if (queue.RemoveAll(j => j.A == a) > 0) { status.Remove(a.UserId); Log("{name}: Start abgebrochen.", "", a); }
            }
        }

        bool Cancelled(Account a)
        {
            if (!cancelCurrent) return false;
            status.Remove(a.UserId);
            Log("{name}: Start abgebrochen.", "", a);
            return true;
        }

        async Task StartAccounts(List<Account> todo, Func<Account, Target> targetOf, string mode)
        {
            if (launching) // stellt sich hinten an, RunQueue laeuft schon
            {
                if (multi.Active) { RememberRound(todo, targetOf); Enqueue(todo, targetOf, true); }
                else Log("Für mehrere Accounts muss Multi-Roblox an sein.", "err");
                return;
            }
            if (mode == "enable" || mode == "enableClose") SetMulti(true);
            if (mode == "close" || mode == "enableClose") await CloseAllRoblox();
            if (Set.MultiRoblox)
            {
                for (int i = 0; i < 32 && !AcquireMulti() && (i < 12 || tracker.Games().Count == 0); i++) await Task.Delay(250);
                if (!multi.Active)
                {
                    Log("Multi-Roblox konnte nicht aktiv werden, weil Roblox noch läuft. Schließ es, notfalls auch Roblox Studio.", "err");
                    return;
                }
            }
            else if (todo.Count > 1) { Log("Für mehrere Accounts muss Multi-Roblox an sein.", "err"); return; }

            RememberRound(todo, targetOf);
            Enqueue(todo, targetOf, true);
            await RunQueue();
        }

        void Fail(Account a, string state, string text)
        {
            status[a.UserId] = state;
            Log(text, "err", a);
        }

        async Task Launch(Account a, Target t)
        {
            status[a.UserId] = "starting";
            games.Remove(a.UserId);
            PushState();
            try
            {
                await ChooseServer(a, t);
                string uri = await GetLaunchUri(a, t);
                if (Cancelled(a) || uri == null) return; // Grund steht schon im Verlauf
                LogScan old = scan = scan != null && scan.Dir == LogDir ? scan : new LogScan(LogDir);
                await Task.Run(() => old.Mark());
                if (!multi.Active) tracker.ExpectExits();
                ICollection<int> before = tracker.Games().Keys;
                if (a.Muted && On("sound")) quietBefore = before;
                DateTime opened = DateTime.UtcNow; // vorher merken: hakt der PC beim Oeffnen, waere es sonst zu spaet
                OpenUri(uri);
                a.LastStarted = Store.NowMs();
                if (t.Server != null) { t.Server.LastUsed = a.LastStarted; t.PlaceId = t.Server.PlaceId; }
                if (t.PlaceId > 0) store.RememberPlace(t.PlaceId, gameNames.ContainsKey(t.PlaceId) ? gameNames[t.PlaceId] : "");
                Task icons = LoadGameIcons();
                if (!await tracker.AttachNewAsync(a.UserId, t, before, 45, opened))
                {
                    quietBefore = null;
                    Sound.Apply(tracker.Snapshot().Keys.Where(p => !before.Contains(p)).ToDictionary(p => p, p => false));
                    if (!Cancelled(a)) Fail(a, "error", "{name}: Roblox-Fenster nicht erkannt. Läuft gerade ein Update?");
                    return;
                }
                status[a.UserId] = "running";
                if (cancelCurrent) { StopAccounts(new List<Account> { a }); return; } // das Fenster war schon unterwegs
                a.Run = tracker.InfoOf(a.UserId);
                if (t.StopAfter == 0) endAt.Remove(a.UserId);
                else if (!endAt.ContainsKey(a.UserId)) endAt[a.UserId] = DateTime.UtcNow.AddMinutes(t.StopAfter);
                a.Run.StopAt = endAt.ContainsKey(a.UserId) ? endAt[a.UserId].Ticks : 0;
                store.Save();
                Log(t.Menu ? "{name} im Hauptmenü gestartet." : t.FollowId != 0 ? "{name} folgt " + t.FollowName + "." : t.Server == null ? "{name} gestartet." : "{name} auf \"" + t.Server.Name + "\" gestartet.", "ok", a);
            }
            catch (Exception ex) { Fail(a, "error", "{name}: " + Plain(ex)); }
            finally { quietBefore = null; if (!tracker.IsRunning(a.UserId)) endAt.Remove(a.UserId); }
        }

        /// Oeffnet die Roblox-Seite im Profil des Accounts und laesst sie den Startlink erzeugen.
        async Task<string> GetUriFromRoblox(Account a, Target t)
        {
            using (BrowserForm f = new BrowserForm(store.ProfilePath(a.Profile), L.T("Roblox starten: ", "Start Roblox: ") + LabelOf(a), false))
            {
                f.Show();
                await f.InitAsync();
                bool unresolved = t.Server != null && t.Server.PlaceId == 0, follow = t.FollowId != 0;
                long place = t.Menu ? AnyPlace : t.Server == null ? t.PlaceId : t.Server.PlaceId;
                if (!await f.GoAsync(unresolved || follow ? "https://www.roblox.com/home" : "https://www.roblox.com/games/start?placeId=" + place))
                {
                    Fail(a, "error", "{name}: Roblox-Seite nicht erreichbar (" + f.LastNavigation + "). Stimmt die Place-ID?");
                    return null;
                }
                RobloxUser user = await f.GetUserAsync();
                if (user == null) { Fail(a, "error", "{name}: Roblox hat nicht geantwortet."); return null; }
                if (user.Id != a.UserId)
                {
                    Fail(a, "login", "{name}: " + (user.Id == 0 ? "Login abgelaufen." : "Im Profil ist ein anderer Account eingeloggt.")
                        + " Klick auf den Stift und dann auf \"Neu einloggen\".");
                    return null;
                }
                if (unresolved)
                {
                    string problem = await Resolve(f, t.Server);
                    if (problem != null) { Fail(a, "error", problem); return null; }
                    place = t.Server.PlaceId;
                    await FillServerGame(t.Server);
                    await f.GoAsync("https://www.roblox.com/games/start?placeId=" + place);
                }
                if (follow)
                {
                    Presence p = await f.PresenceAsync(t.FollowId);
                    if (p != null && p.Type == 2 && p.Place != 0) t.PlaceId = p.Place;
                    else if (p != null && t.PlaceId != 0) t.FollowId = 0; // Neuverbinden, und der Spieler ist weg: zurueck ins gleiche Spiel
                    else if (p != null)
                    {
                        Fail(a, "error", "{name}: " + t.FollowName + (p.Type == 2 ? " lässt sich nicht folgen. Oft dürfen das nur Freunde." : " spielt gerade nicht."));
                        return null;
                    }
                    place = t.PlaceId != 0 ? t.PlaceId : AnyPlace;
                    await f.GoAsync("https://www.roblox.com/games/start?placeId=" + place);
                }
                if (!gameNames.ContainsKey(place)) gameNames[place] = f.PageGameName();
                string uri = await f.GetLaunchUriAsync(place, t.Server == null ? null : t.Server.LinkCode, t.JobId, t.FollowId,
                    () => Log("{name}: Roblox braucht dich kurz, schau ins Browserfenster.", "err", a));
                f.Close();
                if (uri == null) Fail(a, "error", "{name}: Start abgebrochen oder Zeit abgelaufen.");
                return uri != null && t.Menu ? BrowserForm.ToMenu(uri) : uri;
            }
        }

        void StopAccounts(List<Account> accounts)
        {
            foreach (Account a in accounts.Where(x => tracker.IsRunning(x.UserId)))
            {
                Unmute(a);
                try { tracker.Stop(a.UserId); Log("{name} beendet.", "", a); }
                catch (System.ComponentModel.Win32Exception ex) { Log("{name}: " + ex.Message, "err", a); }
            }
        }

        // ---------- Ueberwachung ----------

        async Task Tick()
        {
            foreach (ExitInfo x in tracker.CollectExited())
            {
                if (!Pending(x.UserId)) status.Remove(x.UserId); // wird gerade neu verbunden
                games.Remove(x.UserId);
                muted.Remove(x.Pid);
                eco.Remove(x.Pid);
                if (activePid == x.Pid) activePid = 0;
                Account a = store.Data.Accounts.FirstOrDefault(y => y.UserId == x.UserId);
                if (!Pending(x.UserId) && (!x.Crashed || !Set.AutoRestart)) endAt.Remove(x.UserId);
                if (a == null || !x.Crashed) continue;
                bool again = Set.AutoRestart && MayRestart(a.UserId);
                Fail(a, "crash", "{name} ist abgestürzt." + (again ? " Wird neu gestartet." : Set.AutoRestart ? " Zu oft abgestürzt, kein weiterer Neustart." : ""));
                eco.Remove(x.Pid);
                Balloon(a, L.T(" ist abgestürzt.", " crashed."));
                if (again) restarts.Enqueue(x);
            }
            if (quietBefore == null) Sound.Release(tracker.Games().Keys);
            WatchGames();
            CountPlaytime();
            ApplySound();
            ApplyEco();
            PushState();
            if (store.LogWaiting) store.SaveLog();
            if (DateTime.UtcNow > nextCheck) await CheckUpdate(false);
            await TryUpdate(false);
            if (replacing) return;
            await RunSchedule();
            if (busy || restarts.Count == 0) return;
            ExitInfo next = restarts.Dequeue();
            Account acc = store.Data.Accounts.FirstOrDefault(y => y.UserId == next.UserId);
            if (acc != null && next.Kicked && status.ContainsKey(acc.UserId) && status[acc.UserId] == "kicked") await Guard(() => Reconnect(acc));
            else if (acc != null && !next.Kicked && Set.AutoRestart && !tracker.IsRunning(acc.UserId)) await Guard(() => Relaunch(acc, next.Target));
        }

        void Balloon(Account a, string text)
        {
            if (!Visible && Set.NotifyCrash) ShowTip((locked ? L.T("Ein Account", "An account") : LabelOf(a)) + text, ToolTipIcon.Warning);
        }

        string StatusOf(Account a) { return status.ContainsKey(a.UserId) ? status[a.UserId] : ""; }

        /// Erkennt Accounts, die vom Server geflogen sind, obwohl ihr Fenster noch offen ist.
        void WatchGames()
        {
            List<KeyValuePair<long, DateTime>> missing = new List<KeyValuePair<long, DateTime>>(); // Account -> gestartet
            foreach (Account a in store.Data.Accounts.Where(x => tracker.IsRunning(x.UserId)).OrderBy(x => tracker.InfoOf(x.UserId).Launched).ToList())
            {
                GameLog g;
                if (!games.TryGetValue(a.UserId, out g))
                {
                    DateTime? since = tracker.SearchFrom(a.UserId);
                    // Aus dem Hauptmenue kann jederzeit ein Spiel starten. Die Suche nach dem naechsten Beitritt koennte den eines anderen Accounts erwischen.
                    if (tracker.TargetOf(a.UserId).Menu) g = GameLog.Find(LogDir, new DateTime(tracker.InfoOf(a.UserId).Started, DateTimeKind.Utc), games.Values.Select(x => x.FilePath).ToList());
                    else if (since != null) missing.Add(new KeyValuePair<long, DateTime>(a.UserId, since.Value));
                    if (g == null) { LearnName(tracker.TargetOf(a.UserId).PlaceId); continue; }
                    games[a.UserId] = g;
                }
                Follow(a, g);
            }
            if (missing.Count > 0 && !searching) SearchLogs(missing);
        }

        void Follow(Account a, GameLog g)
        {
            g.Update();
            LearnName(g.PlaceId);
            if (StatusOf(a) == "kicked" && (!g.Kicked || !On("kick"))) status[a.UserId] = "running";
            else if (StatusOf(a) == "running" && g.Kicked && On("kick"))
            {
                bool again = Set.AutoRestart && MayRestart(a.UserId);
                Fail(a, "kicked", "{name} wurde vom Server getrennt." + (again ? " Wird neu verbunden." : ""));
                Balloon(a, L.T(" wurde vom Server getrennt.", " was disconnected."));
                if (again) restarts.Enqueue(new ExitInfo { UserId = a.UserId, Kicked = true });
            }
        }

        /// Sucht im Hintergrund, damit die Oberflaeche dabei nicht ruckelt
        async void SearchLogs(List<KeyValuePair<long, DateTime>> missing)
        {
            searching = true;
            try
            {
                LogScan now = scan = scan != null && scan.Dir == LogDir ? scan : new LogScan(LogDir);
                List<string> taken = games.Values.Select(x => x.FilePath).ToList();
                Dictionary<long, GameLog> found = await Task.Run(() =>
                {
                    Dictionary<long, GameLog> r = new Dictionary<long, GameLog>();
                    foreach (KeyValuePair<long, DateTime> m in missing)
                    {
                        GameLog g = now.FindJoin(m.Value, taken);
                        if (g == null) continue;
                        taken.Add(g.FilePath);
                        r[m.Key] = g;
                    }
                    return r;
                });
                foreach (KeyValuePair<long, DateTime> m in missing.Where(x => found.ContainsKey(x.Key)))
                {
                    Account a = store.Data.Accounts.FirstOrDefault(x => x.UserId == m.Key);
                    GameLog g = found[m.Key];
                    // Inzwischen kann der Account beendet oder neu gestartet sein.
                    if (a == null || !tracker.IsRunning(m.Key) || tracker.SearchFrom(m.Key) != m.Value || games.ContainsKey(m.Key) || games.Values.Any(x => x.FilePath == g.FilePath)) continue;
                    games[m.Key] = g;
                    Follow(a, g);
                }
                if (found.Count > 0) PushState();
            }
            catch (Exception ex) { Complain(ex); }
            finally { searching = false; }
        }

        readonly HashSet<long> asked = new HashSet<long>(); // Spiele, deren Name schon angefragt ist

        async void LearnName(long place)
        {
            if (place <= 0 || NameOf(place) != "" || !asked.Add(place)) return;
            GameInfo g = await TryGame(place);
            if (g != null) PushState();
        }

        string NameOf(long place)
        {
            string name;
            if (gameNames.TryGetValue(place, out name) && name != "") return name;
            return store.Data.GameNames.TryGetValue(place.ToString(), out name) ? name : "";
        }

        /// Was ein laufender Account gerade spielt, leer = unbekannt
        string PlayingOf(Account a)
        {
            GameLog g;
            Target t = tracker.TargetOf(a.UserId);
            return t == null ? "" : games.TryGetValue(a.UserId, out g) && g.PlaceId != 0 ? NameOf(g.PlaceId) : NameOf(t.PlaceId);
        }

        bool InMenu(Account a)
        {
            GameLog g;
            Target t = tracker.TargetOf(a.UserId);
            bool known = games.TryGetValue(a.UserId, out g);
            return known && g.Left || t != null && t.Menu && (!known || g.JobId == "");
        }

        void CountPlaytime()
        {
            double seconds = (DateTime.UtcNow - lastCount).TotalSeconds;
            lastCount = DateTime.UtcNow;
            if (seconds <= 0 || seconds > 10 || !On("playtime")) return; // der PC hat geschlafen
            foreach (Account a in store.Data.Accounts.Where(x => StatusOf(x) == "running" && tracker.IsRunning(x.UserId)))
            {
                if (InMenu(a)) continue;
                long place = CurrentPlace(a);
                a.AddPlayed(DateTime.Now, seconds, place);
                if (place != 0 && NameOf(place) != "" && !store.Data.GameNames.ContainsKey(place.ToString())) store.Data.GameNames[place.ToString()] = NameOf(place);
                unsavedPlay += seconds;
            }
            if (unsavedPlay < 60) return;
            unsavedPlay = 0;
            store.Save();
        }

        // ---------- Ton ----------

        void FollowFocus()
        {
            if (quietBefore != null) ApplySound(); // schon stumm, bevor das Fenster erkannt ist
            int pid = WindowGrid.ForegroundPid();
            if (pid != foreground) { foreground = pid; ApplyEco(); }
            if (!Set.FocusSound || pid == activePid || pid == 0 || !store.Data.Accounts.Any(a => tracker.Pid(a.UserId) == pid)) return;
            activePid = pid;
            ApplySound();
        }

        /// Alles ausser dem Fenster, das du gerade benutzt, laeuft sparsam.
        void ApplyEco(bool off = false)
        {
            foreach (int pid in store.Data.Accounts.Select(a => tracker.Pid(a.UserId)).Where(p => p != 0))
            {
                bool want = Set.EcoMode && !off && pid != foreground, now;
                if ((eco.TryGetValue(pid, out now) && now) == want) continue;
                if (PowerSaver.Set(pid, want)) eco[pid] = want;
                else if (!ecoWarned) { ecoWarned = true; Log("Der Sparmodus geht bei Roblox hier nicht.", "err"); }
            }
        }

        void ApplySound()
        {
            Dictionary<int, bool> wanted = new Dictionary<int, bool>();
            foreach (Account a in store.Data.Accounts)
            {
                int pid = tracker.Pid(a.UserId);
                if (pid == 0) continue;
                bool mute = On("sound") && (a.Muted || (Set.FocusSound && activePid != 0 && pid != activePid)), now;
                // Was schon laut ist, bleibt in Ruhe. So kommt die App dem Windows-Mixer nicht in die Quere.
                if (mute || !muted.TryGetValue(pid, out now) || now) wanted[pid] = mute;
            }
            if (quietBefore != null) foreach (int pid in tracker.Snapshot().Keys.Where(p => !quietBefore.Contains(p) && !wanted.ContainsKey(p))) wanted[pid] = true;
            foreach (int pid in Sound.Apply(wanted)) muted[pid] = wanted[pid];
        }

        /// Windows merkt sich "stumm" fuer das naechste Roblox. Deshalb vor dem Beenden zuruecknehmen.
        void Unmute(Account only = null)
        {
            Dictionary<int, bool> loud = new Dictionary<int, bool>();
            foreach (Account a in store.Data.Accounts.Where(x => only == null || x == only))
            {
                int pid = tracker.Pid(a.UserId);
                bool now;
                if (pid != 0 && muted.TryGetValue(pid, out now) && now) loud[pid] = false;
            }
            Sound.Apply(loud);
        }

        bool MayRestart(long id)
        {
            if (!crashes.ContainsKey(id)) crashes[id] = new List<DateTime>();
            crashes[id].RemoveAll(t => t < DateTime.UtcNow.AddMinutes(-10));
            crashes[id].Add(DateTime.UtcNow);
            return crashes[id].Count <= MaxRestarts;
        }

        // ---------- Anzeige ----------

        async Task Guard(Func<Task> action)
        {
            if (busy) return;
            busy = true;
            PushState();
            try { await action(); }
            finally { busy = false; PushState(); }
        }

        /// Waehrend schon gestartet wird, kommen weitere Accounts in die Warteschlange.
        Task StartGuard(Func<Task> action) { return launching ? action() : Guard(action); }

        void PushState()
        {
            if (IsDisposed || view.CoreWebView2 == null) return;
            if (Set.MultiRoblox) multi.TryAcquire();
            if (locked) { PushLocked(); return; }
            DateTime today = DateTime.Now.Date, monday = today.AddDays(-((int)today.DayOfWeek + 6) % 7);
            int idle;
            Dictionary<int, long> processes = tracker.Games(out idle);
            List<RoundItem> round = store.Data.Round.Where(r => store.Data.Accounts.Any(a => a.UserId == r.UserId)).ToList();
            string state = json.Serialize(new
            {
                type = "state",
                busy = busy,
                launching = launching,
                next = queue.Select(j => j.A.UserId),
                multi = new { active = multi.Active, running = processes.Count, ram = processes.Values.Sum() / 1048576, idle = idle },
                free = Memory.FreeMb(),
                checking = checking,
                round = new { ids = round.Select(r => r.UserId), places = round.Select(r => r.Menu ? L.T("Hauptmenü", "Main menu") : r.FollowId != 0 ? "@" + r.FollowName : TargetOf(r).Server != null ? TargetOf(r).Server.Name : NameOf(r.PlaceId)).Distinct() },
                settings = new
                {
                    multi = Set.MultiRoblox, skipAsk = Set.SkipMultiAsk, startupCheck = Set.StartupCheck, autoRestart = Set.AutoRestart,
                    tray = Set.KeepInTray, hideNames = Set.HideNames, showAvatars = Set.ShowAvatars, keepLog = Set.KeepLog,
                    delay = Set.DelaySeconds, theme = Set.Theme, accent = Set.Accent, sort = Set.Sort,
                    notifyUpdate = Set.NotifyUpdate, autoUpdate = Set.AutoUpdate, closeRoblox = Set.CloseRoblox, skipRam = Set.SkipRamHint,
                    notifyTray = Set.NotifyTray, notifyCrash = Set.NotifyCrash, notifyApp = Set.NotifyApp,
                    focusSound = Set.FocusSound, startMuted = Set.StartMuted, autostart = autostart, pin = HasPin, eco = Set.EcoMode, compact = Set.Compact, favList = Set.FavList, skipStartHint = Set.SkipStartHint, updates = Set.UpdateCheck,
                    advanced = Set.Advanced, options = new { pick = Set.Start.Pick, job = Set.Start.JobId, stopAfter = Set.Start.StopAfter },
                    language = Set.Language, layout = Set.Layout, monitor = Set.Monitor, background = Set.Background, dim = Set.Dim, hidden = Set.Hidden
                },
                news = Set.NewsSeen != AppVersion,
                monitors = Screen.AllScreens.Length,
                image = File.Exists(store.BackgroundPath) ? File.GetLastWriteTimeUtc(store.BackgroundPath).Ticks.ToString() : "",
                update = update == null ? null : new { version = update.Version, notes = update.Notes, can = update.Url != null && update.Version != badUpdate, seen = Set.UpdateSeen == update.Version,
                    phase = updating ? "loading" : updateWanted ? "waiting" : "" },
                canUpdate = Updates.Repo != "",
                version = AppVersion,
                presets = store.Data.Presets.Select(p => new
                {
                    id = p.Id, name = p.Name ?? "", accounts = p.Accounts, place = p.PlaceId, placeName = p.PlaceName ?? "", server = p.ServerId ?? "",
                    at = p.StartAt, days = p.Days, stopAfter = p.StopAfter, ends = stops.ContainsKey(p.Id) ? Short.Time(stops[p.Id]) : "",
                    icon = IconOf(p.PlaceId)
                }),
                places = store.Data.Places.Select(p => new { id = p.Id, name = p.Name ?? "", last = p.LastPlayed, fav = p.Favorite, rank = p.Rank, icon = IconOf(p.Id) }),
                servers = store.Data.Servers.Select(s => new
                {
                    id = s.Id, name = s.Name ?? "", game = s.GameName ?? "", fav = s.Favorite, last = s.LastUsed, state = s.State ?? "", icon = IconOf(s.PlaceId)
                }),
                folders = store.Data.Folders.Select(f => new
                {
                    id = f.Id, name = f.Name, color = f.Color, closed = f.Closed, accounts = f.Accounts, place = f.PlaceId, placeName = f.PlaceName, server = f.ServerId,
                    icon = IconOf(f.PlaceId), pick = f.Options.Pick, stopAfter = f.Options.StopAfter
                }),
                accounts = store.Data.Accounts.Select(a => new
                {
                    id = a.UserId,
                    ends = endAt.ContainsKey(a.UserId) && tracker.IsRunning(a.UserId) ? Short.Time(endAt[a.UserId].ToLocalTime()) : "",
                    open = tracker.IsRunning(a.UserId) && tracker.TargetOf(a.UserId).Server == null, // auf einem oeffentlichen Server
                    label = LabelOf(a),
                    sub = !string.IsNullOrEmpty(a.Nick) && !NameHidden(a) ? a.Name : "",
                    nick = a.Nick ?? "",
                    note = a.Note ?? "", color = a.Color ?? "",
                    hideName = a.HideName,
                    fav = a.Favorite,

                    own = a.OwnPlace,
                    ownName = a.OwnPlaceName ?? "", ownIcon = IconOf(a.OwnPlace),
                    last = a.LastStarted,
                    status = StatusOf(a),
                    muted = a.Muted,
                    game = PlayingOf(a), lobby = InMenu(a),
                    onServer = games.ContainsKey(a.UserId) && games[a.UserId].JobId != "",
                    today = (int)(a.PlayedSince(today) / 60), week = (int)(a.PlayedSince(monday) / 60), total = (int)(a.PlayedTotal / 60),
                    ram = processes.ContainsKey(tracker.Pid(a.UserId)) ? processes[tracker.Pid(a.UserId)] / 1048576 : 0,
                    avatar = Set.ShowAvatars && avatars.ContainsKey(a.UserId) ? avatars[a.UserId] : ""
                })
            });
            SendState(state);
        }

        /// Gesperrt erfaehrt die Oberflaeche nichts ueber die Accounts.
        void PushLocked() { SendState(json.Serialize(new { type = "locked", theme = Set.Theme, accent = Set.Accent, language = Set.Language })); }

        void SendState(string state)
        {
            if (state == lastState) return;
            if (PostJson(state)) lastState = state;
        }

        /// Ist die Anzeige gerade abgestuerzt, geht die Nachricht verloren. Nach dem Neuladen kommt ohnehin alles neu.
        bool PostJson(string message)
        {
            try { view.CoreWebView2.PostWebMessageAsJson(message); return true; }
            catch (InvalidOperationException) { }
            catch (COMException) { }
            return false;
        }

        /// kind: "ok", "err" (erscheint auch in der Fusszeile oder als Kasten) oder leer
        void Log(string text, string kind, Account who = null)
        {
            LogEntry e = new LogEntry { T = Store.NowMs(), Text = text, Kind = kind, Who = who == null ? 0 : who.UserId };
            store.AddLog(e);
            PushState();
            if (!locked) Post(new { type = "log", reset = false, entries = new[] { e } });
        }

        void Post(object message)
        {
            if (!IsDisposed && view.CoreWebView2 != null) PostJson(json.Serialize(message));
        }

        // ---------- Fenster ----------

        public void ShowAgain()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && Set.KeepInTray && !exiting)
            {
                e.Cancel = true;
                Hide();
                Lock();
                if (Set.NotifyTray && !trayHintShown)
                {
                    ShowTip(L.T("Läuft hier unten weiter. Beenden per Rechtsklick.", "Still running down here. Right-click to quit."), ToolTipIcon.Info);
                    trayHintShown = true;
                }
            }
            else if (e.CloseReason == CloseReason.UserClosing && !replacing)
            {
                int running = tracker.Games().Count;
                string question = Set.CloseRoblox && running > 0 ? L.T("Es läuft noch Roblox. Beim Beenden werden alle Roblox-Fenster mit geschlossen.\n\nJetzt beenden?",
                        "Roblox is still running. Quitting also closes all Roblox windows.\n\nQuit now?")
                    : !Set.CloseRoblox && multi.Active && running > 1 ? L.T("Es laufen noch mehrere Roblox-Fenster. Ohne diese App ist Multi-Roblox aus.\n\nTrotzdem beenden?",
                        "Several Roblox windows are still running. Multi-Roblox stops without this app.\n\nQuit anyway?") : null;
                if (question != null && !Confirm(question)) { e.Cancel = true; exiting = false; }
                else killOnExit = Set.CloseRoblox;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            focusTimer.Stop();
            Unmute();
            Sound.Release(new int[0]);
            ApplyEco(true);
            if (killOnExit) tracker.KillAll(); // auch die ohne Fenster
            store.Save();
            tray.Dispose();
            multi.Dispose();
            view.Dispose();
            base.OnFormClosed(e);
        }
    }
}
