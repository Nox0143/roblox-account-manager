using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace RobloxManager
{
    /// Alles zu den Ordnern in der Accountliste
    public partial class MainForm
    {
        string undoFolders;   // Stand vor der letzten Aenderung, fuer "Rueckgaengig"
        List<long> undoOrder;

        Folder FindFolder(object id) { return store.Data.Folders.FirstOrDefault(f => f.Id == (id as string)); }

        static List<string> Texts(Dictionary<string, object> m, string key)
        {
            return m.ContainsKey(key) && m[key] != null ? ((IEnumerable)m[key]).Cast<object>().Select(x => x as string ?? "").ToList() : new List<string>();
        }

        /// true = war ein Ordner-Befehl
        async Task<bool> FolderCommand(string cmd, Dictionary<string, object> m)
        {
            List<Folder> all = store.Data.Folders;
            Folder f = m.ContainsKey("folder") ? FindFolder(m["folder"]) : null;
            switch (cmd)
            {
                case "newFolder":
                    f = new Folder { Id = Store.NewProfileName(), Name = FreeName(), Accounts = Ids(m).Select(a => a.UserId).Distinct().ToList() };
                    all.Add(f);
                    store.Save();
                    PushState();
                    Post(new { type = "newFolder", id = f.Id }); // die Oberflaeche laesst gleich den Namen eintippen
                    return true;
                case "renameFolder":
                    if (f != null && Clean(m["name"], 40) != "") f.Name = Clean(m["name"], 40);
                    break;
                case "editFolder": if (f != null) await EditFolder(f, m); break;
                case "folderGame": if (f != null) await SetFolderGame(f, Convert.ToInt64(m["id"]), Clean(m["name"], 100)); break;
                case "foldFolder": if (f != null) f.Closed = (bool)m["closed"]; break;
                case "foldAll": foreach (Folder x in all) x.Closed = (bool)m["closed"]; break;
                case "colorFolder": if (f != null) f.Color = Account.Colors.Contains((string)m["color"]) ? (string)m["color"] : ""; break;
                case "removeFolder":
                    if (f == null) break;
                    RememberFolders();
                    all.Remove(f);
                    OfferUndo("deleted", 0, f.Name);
                    break;
                case "moveFolder":
                    Folder target = FindFolder(m["target"]);
                    if (f == null || target == null || f == target) break;
                    all.Remove(f);
                    all.Insert(all.IndexOf(target) + ((bool)m["after"] ? 1 : 0), f);
                    break;
                case "place": PlaceAccounts(Ids(m), Texts(m, "from"), FindFolder(m["to"]), Convert.ToInt64(m["target"]), (bool)m["after"], (bool)m["copy"]); break;
                case "inFolder":
                    if (f == null) break;
                    List<long> who = Ids(m).Select(a => a.UserId).ToList();
                    RememberFolders();
                    f.Accounts.RemoveAll(who.Contains);
                    if ((bool)m["on"]) f.Accounts.AddRange(who);
                    else OfferUndo("out", who.Count, f.Name);
                    break;
                case "undo": Undo(); break;
                default: return false;
            }
            store.Save();
            return true;
        }

        string FreeName()
        {
            string name = L.T("Neuer Ordner", "New folder");
            for (int i = 2; store.Data.Folders.Any(f => f.Name == name); i++) name = L.T("Neuer Ordner ", "New folder ") + i;
            return name;
        }

        async Task EditFolder(Folder f, Dictionary<string, object> m)
        {
            string name = Clean(m["name"], 40), text = Clean(m["place"], 500);
            if (name != "") f.Name = name;
            f.Color = Account.Colors.Contains((string)m["color"]) ? (string)m["color"] : "";
            f.ServerId = store.Data.Servers.Any(s => s.Id == (string)m["server"]) ? (string)m["server"] : "";
            f.Options = ReadOptions(m);
            f.Repair(store.Data);
            long id = 0;
            if (text != "" && !PlaceInput.TryParse(text, out id)) { Log("Das ist keine gültige Place-ID und kein Spiel-Link.", "err"); return; }
            await SetFolderGame(f, id, "");
        }

        async Task SetFolderGame(Folder f, long id, string name)
        {
            if (id != f.PlaceId) f.PlaceName = name;
            f.PlaceId = Math.Max(0, id);
            if (f.PlaceId == 0) f.PlaceName = "";
            store.Save();
            PushState();
            if (f.PlaceId == 0 || f.PlaceName != "" && IconOf(id) != "") return;
            GameInfo g = await TryGame(f.PlaceId);
            if (g != null && f.PlaceId == id) f.PlaceName = g.Name;
        }

        /// Verschiebt oder kopiert Accounts. from: aus welchem Ordner jeder kommt. to = null: zurueck in die normale Liste.
        void PlaceAccounts(List<Account> who, List<string> from, Folder to, long target, bool after, bool copy)
        {
            List<long> ids = who.Select(a => a.UserId).ToList();
            RememberFolders();
            int moved = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                Folder old = i < from.Count ? FindFolder(from[i]) : null;
                if (old != to) moved++;
                if (old != null && old != to && !copy) old.Accounts.Remove(ids[i]);
            }
            if (to != null)
            {
                if (target == 0) to.Accounts.AddRange(ids.Where(i => !to.Accounts.Contains(i)).ToList());
                else if (!ids.Contains(target)) Insert(to.Accounts, ids, to.Accounts.Where(i => !ids.Contains(i)).ToList().IndexOf(target), after);
            }
            else if (target != 0 && !ids.Contains(target))
            {
                List<Account> l = store.Data.Accounts;
                l.RemoveAll(who.Contains);
                l.InsertRange(l.FindIndex(a => a.UserId == target) + (after ? 1 : 0), who);
            }
            if (moved > 0) OfferUndo(copy ? "copied" : to == null ? "loose" : "moved", moved, to == null ? "" : to.Name);
        }

        static void Insert(List<long> list, List<long> ids, int at, bool after)
        {
            list.RemoveAll(ids.Contains);
            list.InsertRange(at < 0 ? list.Count : at + (after ? 1 : 0), ids);
        }

        void RememberFolders()
        {
            undoFolders = json.Serialize(store.Data.Folders);
            undoOrder = store.Data.Accounts.Select(a => a.UserId).ToList();
        }

        /// what: "deleted", "moved", "copied", "loose" oder "out". Die Oberflaeche macht daraus einen Satz.
        void OfferUndo(string what, int count, string name) { Post(new { type = "undo", what = what, count = count, name = name }); }

        void Undo()
        {
            if (undoFolders == null) return;
            store.Data.Folders.Clear();
            store.Data.Folders.AddRange(json.Deserialize<List<Folder>>(undoFolders));
            foreach (Folder f in store.Data.Folders) f.Repair(store.Data); // inzwischen kann ein Account oder Server weg sein
            List<Account> order = store.Data.Accounts.OrderBy(a => undoOrder.Contains(a.UserId) ? undoOrder.IndexOf(a.UserId) : int.MaxValue).ToList();
            store.Data.Accounts.Clear();
            store.Data.Accounts.AddRange(order);
            undoFolders = null;
        }

        /// Haekchen aus den Bearbeiten-Fenstern
        void ChangeFolders(List<Account> who, Dictionary<string, object> m)
        {
            List<long> ids = who.Select(a => a.UserId).ToList();
            foreach (Folder f in Texts(m, "add").Select(FindFolder).Where(f => f != null)) f.Accounts.AddRange(ids.Where(i => !f.Accounts.Contains(i)).ToList());
            foreach (Folder f in Texts(m, "remove").Select(FindFolder).Where(f => f != null)) f.Accounts.RemoveAll(ids.Contains);
        }

        /// Mehrere auf einmal: nur was im Fenster geaendert wurde, steht in der Nachricht.
        async Task EditMany(List<Account> who, Dictionary<string, object> m)
        {
            ChangeFolders(who, m);
            if (m["color"] != null) foreach (Account a in who) a.Color = Account.Colors.Contains((string)m["color"]) ? (string)m["color"] : "";
            long id = 0;
            string own = m["own"] == null ? null : Clean(m["own"], 500);
            if (!string.IsNullOrEmpty(own) && !PlaceInput.TryParse(own, out id)) { Log("Das ist keine gültige Place-ID und kein Spiel-Link.", "err"); own = null; }
            if (own != null) foreach (Account a in who.Where(x => x.OwnPlace != id)) { a.OwnPlace = id; a.OwnPlaceName = ""; }
            store.Save();
            PushState();
            if (own == null || id == 0) return;
            GameInfo g = await TryGame(id);
            if (g == null) return;
            foreach (Account a in who.Where(x => x.OwnPlace == id)) a.OwnPlaceName = g.Name;
            store.Save();
        }
    }
}
