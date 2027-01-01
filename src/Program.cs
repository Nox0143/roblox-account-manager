using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace RobloxManager
{
    static class Program
    {
        public static string DataArgs = ""; // geht nach einem Update an die neue Version weiter

        [STAThread]
        static int Main(string[] args)
        {
            Embedded.Register();
            return Run(args);
        }

        // Eigene Methode, damit WebView2 erst nach Embedded.Register() gebraucht wird
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Run(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // erzeugt src\app.ico neu, falls das Logo geaendert wurde
            if (args.Length == 2 && args[0] == "--icon") { File.WriteAllBytes(args[1], Logo.Ico(System.Drawing.ColorTranslator.FromHtml(new Settings().Accent))); return 0; }
            if (args.Length == 3 && args[0] == "--selftest") return SelfTest.Run(args[1], args[2]);
            if (args.Length >= 3 && args[0].StartsWith("--fake")) return SelfTest.FakeRoblox(args);

            // "--data ORDNER" benutzt einen anderen Datenordner und laeuft neben der normalen App
            int d = Array.IndexOf(args, "--data"), u = Array.IndexOf(args, "--updated");
            string custom = d >= 0 && d + 1 < args.Length ? Path.GetFullPath(args[d + 1]).TrimEnd('\\') : null, suffix = custom == null ? "" : "_" + custom.ToLowerInvariant().GetHashCode().ToString("x");
            if (custom != null) DataArgs = " --data \"" + custom + "\"";
            if (u >= 0 && u + 1 < args.Length) WaitFor(args[u + 1]);

            bool first, hidden = args.Contains("--tray"); // so startet die App mit Windows
            using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, "RobloxAccountManager_Show" + suffix))
            using (Mutex single = new Mutex(false, "RobloxAccountManager_App" + suffix, out first))
            {
                if (!first) { if (!hidden) show.Set(); return 0; } // laeuft schon: das vorhandene Fenster nach vorn holen
                string dir = custom ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".roblox-manager");
                try
                {
                    Store store = new Store(dir);
                    UseLoader(store);
                    if (!HasBrowser()) return 1;
                    Autostart.Refresh();
                    MainForm form = new MainForm(store, MultiRobloxLock.RobloxNames, ProcessTracker.Roblox) { JustUpdated = u >= 0 };
                    if (hidden && store.Data.Settings.KeepInTray) form.StartHidden();
                    RegisteredWaitHandle wait = ThreadPool.RegisterWaitForSingleObject(show, (s, timeout) =>
                    {
                        if (form.IsHandleCreated) form.BeginInvoke(new Action(form.ShowAgain));
                    }, null, -1, false);
                    Application.Run(form);
                    wait.Unregister(null);
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, "Roblox Account Manager", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
            }
            return 0;
        }

        /// Nach einem Update: warten, bis die alte Version zu ist
        static void WaitFor(string pid)
        {
            int id;
            if (!int.TryParse(pid, out id)) return;
            try { using (Process old = Process.GetProcessById(id)) old.WaitForExit(20000); }
            catch (ArgumentException) { } // schon weg
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        /// WebView2 gehoert zu Windows 11 und fast jedem Windows 10. Fehlt es, hilft der Link zu Microsoft.
        static bool HasBrowser()
        {
            try { CoreWebView2Environment.GetAvailableBrowserVersionString(); return true; }
            catch (WebView2RuntimeNotFoundException) { }
            if (MessageBox.Show(new Settings().Language == "de" ? "Auf diesem PC fehlt \"WebView2\" von Microsoft. Ohne kann die App nichts anzeigen.\n\nDownload-Seite von Microsoft öffnen?"
                : "This PC is missing Microsoft \"WebView2\". The app can't show anything without it.\n\nOpen Microsoft's download page?",
                "Roblox Account Manager", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/").Dispose();
            return false;
        }

        public static void UseLoader(Store store)
        {
            CoreWebView2Environment.SetLoaderDllFolderPath(Embedded.ExtractLoader(store.RuntimeDir));
        }
    }
}
