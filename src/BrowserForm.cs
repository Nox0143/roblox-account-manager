using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace RobloxManager
{
    public class RobloxUser
    {
        public long Id;
        public string Name;
    }

    public class ShareResult
    {
        public string Status;
        public long Universe;
        public string LinkCode;
    }

    public class Presence
    {
        public int Type;     // 2 = im Spiel
        public long Place;   // 0 = Roblox verraet das Spiel nicht, dann geht auch Folgen nicht
    }

    /// Ein Browserfenster mit eigenem Profil pro Account. So bleibt jeder Account getrennt eingeloggt.
    public class BrowserForm : Form
    {
        const string AuthScript =
            "fetch('https://users.roblox.com/v1/users/authenticated',{credentials:'include'})" +
            ".then(r=>r.ok?r.json():(r.status===401?{id:0}:Promise.reject()))" +
            ".then(u=>chrome.webview.postMessage(JSON.stringify({id:u.id||0,name:u.name||''})))" +
            ".catch(()=>chrome.webview.postMessage(JSON.stringify({id:-1,name:''})));";

        // Wartet, bis die Roblox-Seite ihre Startfunktion geladen hat, und ruft sie auf.
        const string JoinScript =
            "(()=>{let n=0;const t=setInterval(()=>{const g=window.Roblox&&Roblox.GameLauncher;" +
            "if(g&&g.joinMultiplayerGame&&g.joinPrivateGame&&g.joinGameInstance&&g.gameLaunchInterface){clearInterval(t);%JOIN%}" +
            "else if(++n>60)clearInterval(t);},250);})();";

        // Loest einen Freigabe-Link so auf, wie es die Roblox-Seite selbst macht.
        const string ShareScript =
            "(async()=>{const go=t=>fetch('https://apis.roblox.com/sharelinks/v1/resolve-link',{method:'POST',credentials:'include'," +
            "headers:{'content-type':'application/json','x-csrf-token':t},body:JSON.stringify({linkId:'%CODE%',linkType:'Server'})});" +
            "let r=await go('');if(r.status===403)r=await go(r.headers.get('x-csrf-token')||'');" +
            "const d=r.ok?(await r.json()).privateServerInviteData:null;" +
            "return{status:d?String(d.status):'Error',universe:d&&d.universeId||0,link:d&&d.linkCode||''}})()" +
            ".catch(()=>({status:'Error',universe:0,link:''})).then(x=>chrome.webview.postMessage(JSON.stringify(x)));";

        // Spielt jemand gerade, und darf dieser Account das sehen?
        const string PresenceScript =
            "(async()=>{const go=t=>fetch('https://presence.roblox.com/v1/presence/users',{method:'POST',credentials:'include'," +
            "headers:{'content-type':'application/json','x-csrf-token':t},body:JSON.stringify({userIds:[%ID%]})});" +
            "let r=await go('');if(r.status===403)r=await go(r.headers.get('x-csrf-token')||'');" +
            "const p=r.ok?((await r.json()).userPresences||[])[0]:null;" +
            "return{presence:p?p.userPresenceType:-1,place:p&&(p.rootPlaceId||p.placeId)||0}})()" +
            ".catch(()=>({presence:-1,place:0})).then(x=>chrome.webview.postMessage(JSON.stringify(x)));";

        readonly string profileDir;
        readonly WebView2 view = new WebView2 { Dock = DockStyle.Fill };
        readonly TaskCompletionSource<bool> closed = new TaskCompletionSource<bool>();
        TaskCompletionSource<RobloxUser> authReply;
        TaskCompletionSource<ShareResult> shareReply;
        TaskCompletionSource<Presence> presenceReply;
        TaskCompletionSource<bool> navigated;
        TaskCompletionSource<string> launchUri;
        public string LastNavigation = "keine Antwort";

        public BrowserForm(string profileDir, string title, bool visible)
        {
            this.profileDir = profileDir;
            Text = title;
            ClientSize = new Size(1000, 760);
            Theme.Apply(this);
            Controls.Add(view);
            if (visible) StartPosition = FormStartPosition.CenterScreen;
            else
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(-32000, -32000);
                ShowInTaskbar = false;
            }
        }

        protected override bool ShowWithoutActivation { get { return !ShowInTaskbar; } }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            closed.TrySetResult(true);
            view.Dispose();
            base.OnFormClosed(e);
        }

        public async Task InitAsync()
        {
            CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, profileDir);
            await view.EnsureCoreWebView2Async(env);
            view.CoreWebView2.NavigationCompleted += (s, e) =>
            {
                LastNavigation = e.WebErrorStatus + ", HTTP " + e.HttpStatusCode;
                // Roblox leitet beim ersten Laden um. Dann bricht der erste Aufruf ab und der naechste zaehlt.
                if (e.WebErrorStatus == CoreWebView2WebErrorStatus.ConnectionAborted ||
                    e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;
                if (navigated != null) navigated.TrySetResult(e.IsSuccess);
            };
            view.CoreWebView2.WebMessageReceived += OnMessage;
            view.CoreWebView2.LaunchingExternalUriScheme += OnExternalUri;
        }

        void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!IsRobloxPage(e.Source)) return;
            try
            {
                Dictionary<string, object> d = new JavaScriptSerializer()
                    .Deserialize<Dictionary<string, object>>(e.TryGetWebMessageAsString());
                if (d.ContainsKey("presence"))
                {
                    if (presenceReply != null) presenceReply.TrySetResult(new Presence { Type = Convert.ToInt32(d["presence"]), Place = Convert.ToInt64(d["place"]) });
                }
                else if (d.ContainsKey("universe"))
                {
                    if (shareReply != null) shareReply.TrySetResult(new ShareResult
                        { Status = Convert.ToString(d["status"]), Universe = Convert.ToInt64(d["universe"]), LinkCode = Convert.ToString(d["link"]) });
                }
                else if (authReply != null) authReply.TrySetResult(new RobloxUser { Id = Convert.ToInt64(d["id"]), Name = Convert.ToString(d["name"]) });
            }
            catch (Exception) { /* fremde Nachricht der Seite */ }
        }

        /// Die Seite uebergibt den Start als "roblox-player:"-Link. Wir fangen ihn ab, statt den Browser fragen zu lassen.
        void OnExternalUri(object sender, CoreWebView2LaunchingExternalUriSchemeEventArgs e)
        {
            e.Cancel = true;
            if (launchUri != null && IsAccountLaunchUri(e.Uri)) launchUri.TrySetResult(e.Uri);
        }

        /// Nur Links mit Anmelde-Ticket: Ohne Ticket wuerde Roblox den zuletzt benutzten Account nehmen.
        public static bool IsAccountLaunchUri(string uri)
        {
            if (uri == null || !uri.StartsWith("roblox-player:", StringComparison.OrdinalIgnoreCase)) return false;
            int i = uri.IndexOf("+gameinfo:", StringComparison.OrdinalIgnoreCase);
            return i >= 0 && i + 10 < uri.Length && uri[i + 10] != '+';
        }

        /// Macht aus dem Startlink fuer ein Spiel einen fuers Hauptmenue: gleiches Anmelde-Ticket, kein Ziel.
        public static string ToMenu(string uri)
        {
            List<string> parts = new List<string>();
            foreach (string p in uri.Split('+'))
            {
                string key = p.Split(':')[0].ToLowerInvariant();
                if (key == "launchmode") parts.Add("launchmode:app");
                else if (key != "placelauncherurl" && key != "launchexp") parts.Add(p);
            }
            parts.Add("LaunchExp:InApp");
            return string.Join("+", parts);
        }

        public static bool IsRobloxPage(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" &&
                   (u.Host == "www.roblox.com" || u.Host == "roblox.com");
        }

        public async Task<bool> GoAsync(string url)
        {
            navigated = new TaskCompletionSource<bool>();
            view.CoreWebView2.Navigate(url);
            await Task.WhenAny(navigated.Task, closed.Task, Task.Delay(30000));
            return navigated.Task.IsCompleted && navigated.Task.Result;
        }

        /// Id 0 = nicht eingeloggt, null = keine Antwort oder Netzwerkfehler.
        public async Task<RobloxUser> GetUserAsync()
        {
            if (closed.Task.IsCompleted || !IsRobloxPage(view.CoreWebView2.Source)) return null;
            authReply = new TaskCompletionSource<RobloxUser>();
            await view.CoreWebView2.ExecuteScriptAsync(AuthScript);
            await Task.WhenAny(authReply.Task, closed.Task, Task.Delay(10000));
            return authReply.Task.IsCompleted && authReply.Task.Result.Id >= 0 ? authReply.Task.Result : null;
        }

        /// null = keine Antwort
        public async Task<ShareResult> ResolveShareAsync(string code)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(code, @"^\w+$")) return null;
            shareReply = new TaskCompletionSource<ShareResult>();
            await view.CoreWebView2.ExecuteScriptAsync(ShareScript.Replace("%CODE%", code));
            await Task.WhenAny(shareReply.Task, closed.Task, Task.Delay(15000));
            return shareReply.Task.IsCompleted ? shareReply.Task.Result : null;
        }

        /// null = Roblox hat nichts verraten
        public async Task<Presence> PresenceAsync(long userId)
        {
            presenceReply = new TaskCompletionSource<Presence>();
            await view.CoreWebView2.ExecuteScriptAsync(PresenceScript.Replace("%ID%", userId.ToString()));
            await Task.WhenAny(presenceReply.Task, closed.Task, Task.Delay(10000));
            return presenceReply.Task.IsCompleted && presenceReply.Task.Result.Type >= 0 ? presenceReply.Task.Result : null;
        }

        /// Zeigt die Roblox-Loginseite, bis der Nutzer eingeloggt ist. null = Fenster geschlossen.
        public async Task<RobloxUser> LoginAsync()
        {
            await GoAsync("https://www.roblox.com/login");
            while (!closed.Task.IsCompleted)
            {
                Uri page;
                if (Uri.TryCreate(view.CoreWebView2.Source, UriKind.Absolute, out page) &&
                    !page.AbsolutePath.ToLowerInvariant().Contains("/login"))
                {
                    RobloxUser u = await GetUserAsync();
                    if (u != null && u.Id > 0) return u;
                }
                await Task.WhenAny(closed.Task, Task.Delay(3000));
            }
            return null;
        }

        public string PageGameName()
        {
            string t = view.CoreWebView2.DocumentTitle ?? "";
            int i = t.LastIndexOf(" | ");
            return i > 0 ? t.Substring(0, i) : "";
        }

        /// Loest den Start auf der Roblox-Seite aus. null = vom Nutzer geschlossen oder Zeit abgelaufen.
        public async Task<string> GetLaunchUriAsync(long placeId, string linkCode, string jobId, long followId, Action needsUser)
        {
            if (!string.IsNullOrEmpty(linkCode) && !System.Text.RegularExpressions.Regex.IsMatch(linkCode, @"^[\w\-]+$"))
                throw new ArgumentException("Ungültiger Privatserver-Code");
            Guid job;
            string join = followId != 0 ? "g.followPlayerIntoGame(" + followId + ");" : Guid.TryParse(jobId, out job) ? "g.joinGameInstance(" + placeId + ",'" + job + "');"
                : string.IsNullOrEmpty(linkCode) ? "g.joinMultiplayerGame(" + placeId + ",true,false);"
                : "g.joinPrivateGame(" + placeId + ",null,'" + linkCode + "');";
            await WaitForLauncherAsync();
            if (closed.Task.IsCompleted) return null;
            launchUri = new TaskCompletionSource<string>();
            await view.CoreWebView2.ExecuteScriptAsync(JoinScript.Replace("%JOIN%", join));
            await Task.WhenAny(launchUri.Task, closed.Task, Task.Delay(30000));
            if (!launchUri.Task.IsCompleted && !closed.Task.IsCompleted)
            {
                // Die Seite will etwas vom Nutzer (Captcha, Altershinweis ...): Fenster zeigen.
                needsUser();
                ShowInTaskbar = true;
                Rectangle area = Screen.PrimaryScreen.WorkingArea;
                Location = new Point(area.X + Math.Max(0, (area.Width - Width) / 2), area.Y + Math.Max(0, (area.Height - Height) / 2));
                Activate();
                await Task.WhenAny(launchUri.Task, closed.Task, Task.Delay(180000));
            }
            return launchUri.Task.IsCompleted ? launchUri.Task.Result : null;
        }

        // Nur fuer den Selbsttest
        public Task BreakLauncherAsync() { return view.CoreWebView2.ExecuteScriptAsync("window.Roblox.GameLauncher=undefined"); }

        // Nur fuer den Selbsttest
        public async Task<string> CaptureTestUriAsync(string uri)
        {
            launchUri = new TaskCompletionSource<string>();
            await view.CoreWebView2.ExecuteScriptAsync("location.href=" + new JavaScriptSerializer().Serialize(uri));
            await Task.WhenAny(launchUri.Task, Task.Delay(5000));
            return launchUri.Task.IsCompleted ? launchUri.Task.Result : null;
        }

        // Nur fuer den Selbsttest
        public async Task<bool> CanFollowAsync() { return await view.CoreWebView2.ExecuteScriptAsync("typeof Roblox.GameLauncher.followPlayerIntoGame==='function'") == "true"; }

        public int Reloads;

        /// Manchmal laedt die Roblox-Seite ihre Startfunktion nicht. Neu laden hilft dann.
        public async Task<bool> WaitForLauncherAsync()
        {
            for (int i = 1; i <= 96 && !closed.Task.IsCompleted; i++)
            {
                string r = await view.CoreWebView2.ExecuteScriptAsync(
                    "!!(window.Roblox&&Roblox.GameLauncher&&Roblox.GameLauncher.joinMultiplayerGame&&Roblox.GameLauncher.joinPrivateGame&&Roblox.GameLauncher.joinGameInstance&&Roblox.GameLauncher.gameLaunchInterface)");
                if (r == "true") return true;
                await Task.Delay(250);
                if (i % 32 != 0 || i == 96 || closed.Task.IsCompleted) continue;
                Reloads++;
                await GoAsync(view.CoreWebView2.Source);
            }
            return false;
        }
    }
}
