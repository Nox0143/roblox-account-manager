using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace RobloxManager
{
    public class GameInfo
    {
        public string Name = "";
        public string Icon = "";
        public string Banner = "";
        public long Playing;
    }

    /// Ein oeffentlicher Server
    public class OpenServer
    {
        public const int Page = 100;
        public string id { get; set; }
        public int maxPlayers { get; set; }
        public int? playing { get; set; }
        public int Players { get { return playing ?? 0; } }
        public int Free { get { return maxPlayers - Players; } }
    }

    public class FoundGame
    {
        public long id;
        public string name;
        public long playing;
        public string icon;
    }

    public class FoundUser
    {
        public long Id;
        public string Name;
        public string Display;
        public string Avatar = "";
    }

    /// Oeffentliche Roblox-Daten (Bilder, Spielnamen). Dafuer ist kein Login noetig.
    public static class RobloxApi
    {
        const string Thumbs = "https://thumbnails.roblox.com/v1/";

        public static int WaitMs = 5000; // danach ein zweiter Versuch, der doppelt so lange warten darf

        public static Task<string> TextAsync(string url) { return TextAsync(url, null); }

        /// Mit body wird er als JSON gesendet. WebClient hat selbst kein Zeitlimit und wuerde sonst ewig haengen.
        static async Task<string> TextAsync(string url, string body)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 12; // sonst nur zwei Anfragen pro Server gleichzeitig
            return await TryText(url, body, WaitMs) ?? await TryText(url, body, WaitMs * 2) ?? Expired();
        }

        static string Expired() { throw new WebException("Roblox antwortet nicht.", WebExceptionStatus.Timeout); }

        /// null = keine Antwort in der Zeit
        static async Task<string> TryText(string url, string body, int ms)
        {
            using (WebClient web = new WebClient { Encoding = Encoding.UTF8 })
            {
                web.Headers[HttpRequestHeader.UserAgent] = "AccountManager"; // GitHub verlangt irgendeinen Namen
                if (body != null) web.Headers[HttpRequestHeader.ContentType] = "application/json";
                Task<string> reply = body == null ? web.DownloadStringTaskAsync(url) : web.UploadStringTaskAsync(url, body);
                if (await Task.WhenAny(reply, Task.Delay(ms)) == reply) return await reply;
                Task ignore = reply.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted); // der Abbruch ist gewollt
                web.CancelAsync();
                return null;
            }
        }

        static async Task<T> Get<T>(string url) where T : class { return Parse<T>(await TextAsync(url)); }

        /// Im WLAN mit Anmeldeseite kommt statt der Daten irgendeine Webseite zurueck. Das ist dasselbe wie keine Antwort.
        static T Parse<T>(string reply) where T : class
        {
            T r = null;
            try { r = Json.Make().Deserialize<T>(reply); }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (FormatException) { }
            catch (OverflowException) { }
            if (r == null) throw new WebException("Roblox antwortet nicht richtig.");
            return r;
        }

        static async Task<List<T>> List<T>(string url)
        {
            List<T> data = (await Get<Reply<T>>(url)).data;
            if (data == null) throw new WebException("Roblox antwortet nicht richtig.");
            return data.Where(x => x != null).ToList();
        }

        /// Der Selbsttest ersetzt die Abfrage
        public static Func<long, Task<List<OpenServer>>> Servers = ServersAsync;

        /// Die leersten oeffentlichen Server eines Spiels, hoechstens 100. Wirft WebException, wenn Roblox nicht erreichbar ist.
        static async Task<List<OpenServer>> ServersAsync(long placeId)
        {
            return (await List<OpenServer>("https://games.roblox.com/v1/games/" + placeId + "/servers/Public?sortOrder=Asc&excludeFullGames=true&limit=" + OpenServer.Page))
                .Where(s => { Guid id; return Guid.TryParse(s.id, out id) && s.maxPlayers > 0; }).ToList();
        }

        /// Spiele nach Namen suchen. Wirft WebException, wenn Roblox nicht erreichbar ist.
        public static async Task<List<FoundGame>> SearchAsync(string text)
        {
            Found r = await Get<Found>("https://apis.roblox.com/search-api/omni-search?pageType=all&sessionId=" + Guid.NewGuid() + "&searchQuery=" + Uri.EscapeDataString(text));
            List<FoundGame> games = (r.searchResults ?? new List<FoundGroup>()).Where(g => g != null && g.contentGroupType == "Game" && g.contents != null).SelectMany(g => g.contents)
                .Where(g => g != null && (g.rootPlaceId ?? 0) > 0 && !(g.isSponsored ?? false)).GroupBy(g => g.rootPlaceId).Select(g => g.First()).Take(8)
                .Select(g => new FoundGame { id = g.rootPlaceId.Value, name = g.name ?? "", playing = g.playerCount ?? 0, icon = "" }).ToList();
            Dictionary<long, string> icons = await GameIconsAsync(games.Select(g => g.id));
            foreach (FoundGame g in games) if (icons.ContainsKey(g.id)) g.icon = icons[g.id];
            return games;
        }

        /// Spieler zum genauen Username, null = gibt es nicht. Wirft WebException, wenn Roblox nicht erreichbar ist.
        public static async Task<FoundUser> UserAsync(string name)
        {
            string reply = await TextAsync("https://users.roblox.com/v1/usernames/users", Json.Make().Serialize(new { usernames = new[] { name }, excludeBannedUsers = true }));
            User u = (Parse<Reply<User>>(reply).data ?? new List<User>()).FirstOrDefault(x => x != null);
            if (u == null) return null;
            FoundUser found = new FoundUser { Id = u.id, Name = u.name, Display = string.IsNullOrEmpty(u.displayName) ? u.name : u.displayName };
            Dictionary<long, string> pic = await AvatarsAsync(new[] { u.id });
            if (pic.ContainsKey(u.id)) found.Avatar = pic[u.id];
            return found;
        }

        public static Task<Dictionary<long, string>> AvatarsAsync(IEnumerable<long> userIds)
        {
            return Images("users/avatar-headshot?size=150x150&format=Png&userIds=", userIds);
        }

        public static Task<Dictionary<long, string>> GameIconsAsync(IEnumerable<long> placeIds)
        {
            return Images("places/gameicons?size=150x150&format=Png&placeIds=", placeIds);
        }

        /// Ohne Internet kommt eine leere Liste zurueck, die Oberflaeche zeigt dann Ersatzbilder.
        static async Task<Dictionary<long, string>> Images(string path, IEnumerable<long> ids)
        {
            Dictionary<long, string> result = new Dictionary<long, string>();
            List<long> all = ids.Distinct().ToList();
            for (int n = 0; n < all.Count; n += 100) // mehr nimmt Roblox nicht auf einmal
            {
                try
                {
                    foreach (Image i in await List<Image>(Thumbs + path + string.Join(",", all.Skip(n).Take(100))))
                        if (!string.IsNullOrEmpty(i.imageUrl)) result[i.targetId] = i.imageUrl;
                }
                catch (WebException) { }
            }
            return result;
        }

        /// null = Spiel gibt es nicht. Wirft WebException, wenn Roblox nicht erreichbar ist.
        public static async Task<GameInfo> GameAsync(long placeId)
        {
            long? universe = (await Get<Universe>("https://apis.roblox.com/universes/v1/places/" + placeId + "/universe")).universeId;
            if (universe == null) return null;
            Task<List<Game>> game = List<Game>("https://games.roblox.com/v1/games?universeIds=" + universe);
            Task<Dictionary<long, string>> icon = GameIconsAsync(new[] { placeId });
            Task<string> banner = Banner(universe.Value);
            await Task.WhenAll(game, icon, banner);
            Game g = game.Result.FirstOrDefault();
            if (g == null) return null;
            GameInfo info = new GameInfo { Name = g.name ?? "", Playing = g.playing ?? 0, Banner = banner.Result };
            if (icon.Result.ContainsKey(placeId)) info.Icon = icon.Result[placeId];
            return info;
        }

        /// Startplatz eines Spiels, 0 = nicht gefunden
        public static async Task<long> RootPlaceAsync(long universe)
        {
            Game g = (await List<Game>("https://games.roblox.com/v1/games?universeIds=" + universe)).FirstOrDefault();
            return g == null ? 0 : g.rootPlaceId;
        }

        static async Task<string> Banner(long universe)
        {
            try
            {
                List<BannerItem> r = await List<BannerItem>(Thumbs + "games/multiget/thumbnails?countPerUniverse=1&defaults=true&size=768x432&format=Png&universeIds=" + universe);
                return r.Where(x => x.thumbnails != null).SelectMany(x => x.thumbnails).Where(x => x != null).Select(x => x.imageUrl).FirstOrDefault() ?? "";
            }
            catch (WebException) { return ""; }
        }

        class Found { public List<FoundGroup> searchResults { get; set; } }
        class FoundGroup { public string contentGroupType { get; set; } public List<FoundItem> contents { get; set; } }
        class FoundItem { public long? rootPlaceId { get; set; } public string name { get; set; } public long? playerCount { get; set; } public bool? isSponsored { get; set; } }
        class Reply<T> { public List<T> data { get; set; } }
        class Image { public long targetId { get; set; } public string imageUrl { get; set; } }
        class User { public long id { get; set; } public string name { get; set; } public string displayName { get; set; } }
        class Universe { public long? universeId { get; set; } }
        class Game { public long rootPlaceId { get; set; } public string name { get; set; } public long? playing { get; set; } }
        class BannerItem { public List<Image> thumbnails { get; set; } }
    }
}
