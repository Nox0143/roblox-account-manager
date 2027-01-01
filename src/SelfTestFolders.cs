using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RobloxManager
{
    /// Tests zu Ordnern, Serverwahl und beschaedigten Dateien
    static partial class SelfTest
    {
        static OpenServer Srv(string id, int playing, int max) { return new OpenServer { id = id, playing = playing, maxPlayers = max }; }

        static void CoreNew()
        {
            string sd = Path.Combine(dir, "ordner"), file = Path.Combine(sd, "accounts.json");
            Directory.CreateDirectory(sd);
            File.WriteAllText(file, "{\"Accounts\":[{\"UserId\":7,\"Name\":\"A\",\"Profile\":\"aaaaaaaaaaaa\",\"Groups\":[\"Farm\"],\"PlayedGames\":{\"2027-01-01\":{\"1818\":5,\"quatsch\":3}}},{\"UserId\":8,\"Name\":\"B\",\"Profile\":\"bbbbbbbbbbbb\",\"Groups\":[\"farm\",\"Trading\"]}],\"Places\":[],\"Servers\":[],\"Presets\":[]}");
            Store st = new Store(sd);
            Check("Gruppen werden zu Ordnern", string.Join("|", st.Data.Folders.Select(f => f.Name + ":" + string.Join(",", f.Accounts))) == "Farm:7,8|Trading:8" && st.Data.Accounts.All(a => a.Groups.Count == 0));
            Check("Unbrauchbare Spiel-IDs fallen weg", st.Data.Accounts[0].PlayedGames["2027-01-01"].Count == 1);
            st.Save();
            st.Data.Accounts[0].Nick = "Neu";
            st.Save();
            Check("Ordner bleiben gespeichert, nicht doppelt", new Store(sd).Data.Folders.Count == 2);
            File.WriteAllText(file, "{\"Accounts\":[{\"UserId\":7,\"Na");
            File.WriteAllText(Path.Combine(sd, "log.json"), "[{]");
            Store rescued = new Store(sd);
            Check("Beschaedigte Datei: weiter mit der Sicherungskopie", rescued.Data.Accounts.Count == 2 && rescued.Data.Folders.Count == 2 && rescued.Trouble.Contains("Sicherungskopie") && File.Exists(file + ".defekt") && rescued.Log.Count == 0);
            rescued.Save();
            Check("Danach ist alles wieder normal", new Store(sd).Trouble == "");
            File.WriteAllText(file, "null");
            File.Delete(file + ".bak");
            rescued = new Store(sd);
            Check("Ganz ohne Kopie startet die App leer statt gar nicht", rescued.Data.Accounts.Count == 0 && rescued.Trouble != "");
            using (new FileStream(Path.Combine(sd, "log.json"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                rescued.AddLog(new LogEntry { T = 1, Text = "x", Kind = "" });
                Check("Gesperrter Verlauf stoert nicht", rescued.LogWaiting);
            }
            rescued.SaveLog();
            Check("Und wird spaeter nachgeholt", !rescued.LogWaiting && new Store(sd).Log.Count == 1);

            Check("Emoji werden nicht zerschnitten", Short.Clip("abc\U0001F600", 4) == "abc" && Short.Clip("abc\U0001F600", 5).Length == 5);
            CultureInfo old = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ar-SA");
            Check("Tage heissen in jedem Land gleich", Short.Day(new DateTime(2027, 1, 1)) == "2027-01-01" && Short.Month(new DateTime(2027, 1, 1)) == "2027-01");
            Thread.CurrentThread.CurrentCulture = old;

            List<OpenServer> open = new List<OpenServer> { Srv("a", 1, 3), Srv("b", 2, 12), Srv("c", 5, 12) };
            string note;
            ServerChoice c = new ServerChoice("together");
            c.Of(1).Waiting = 4;
            string first = c.Together(open, 1, 11, out note).id;
            Check("Alle zusammen: Server mit genug Platz", first == "b" && note == "" && Enumerable.Range(12, 3).All(u => c.Together(open, 1, u, out note).id == "b"));
            Check("Wer abstuerzt, kommt auf denselben zurueck", c.Together(open, 1, 12, out note).id == "b");
            c = new ServerChoice("together");
            c.Of(1).Waiting = 4;
            List<OpenServer> small = new List<OpenServer> { Srv("x", 0, 2), Srv("y", 1, 2), Srv("z", 0, 2) };
            List<string> got = new List<string>();
            string said = "";
            for (int u = 1; u <= 4; u++) { got.Add(c.Together(small, 1, u, out note).id); if (note != "" && said == "") said = note; if (u == 2) small.RemoveAt(0); }
            Check("Zu kleines Spiel: auf zwei Server verteilt, mit Hinweis", string.Join(",", got) == "x,x,z,z" && said.Contains("nur 2"));
            c = new ServerChoice("empty");
            Check("Moeglichst leer: jeder auf einen eigenen", c.Emptiest(open, new string[0]).id == "a" && c.Emptiest(open, new string[0]).id == "b" && c.Emptiest(open, new[] { "C" }) == null);
        }

        const string S1 = "11111111-1111-1111-1111-111111111111", S2 = "22222222-2222-2222-2222-222222222222", S3 = "33333333-3333-3333-3333-333333333333";

        static Task Folders()
        {
            return WithFake(false, async (f, st, process) =>
            {
                Func<long, Task<List<OpenServer>>> real = RobloxApi.Servers;
                int calls = 0;
                RobloxApi.Servers = place => { calls++; return Task.FromResult(new List<OpenServer> { Srv(S1, 1, 30), Srv(S2, 2, 30), Srv(S3, 9, 30) }); };
                string copied = "";
                f.CopyText = t => copied = t;
                try
                {
                    await Until(f, "document.querySelectorAll('.avatar img').length>=4", 12);
                    await Js(f, "window.fo=i=>state.folders[i];window.has2=(i,ids)=>fo(i)&&[...fo(i).accounts].sort((a,b)=>a-b).join()===ids;window.head=i=>document.querySelector('.folder[data-folder=\"'+fo(i).id+'\"]');window.row=(i,id)=>document.querySelector('.acc[data-home=\"'+(i<0?'':fo(i).id)+'\"][data-id=\"'+id+'\"]');"
                        + "window.pull=(a,b,y=.5,ctrl=false)=>{const r=b.getBoundingClientRect(),o={bubbles:true,cancelable:true,ctrlKey:ctrl,dataTransfer:new DataTransfer(),clientX:r.left+60,clientY:r.top+r.height*y};a.dispatchEvent(new DragEvent('dragstart',o));b.dispatchEvent(new DragEvent('dragover',o));b.dispatchEvent(new DragEvent('drop',o));a.dispatchEvent(new DragEvent('dragend',o))};"
                        + "window.menu=(e,t)=>{e.dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true,clientX:330,clientY:420}));if(t)[...$('ctx').querySelectorAll('button')].find(b=>b.textContent===t).click()};window.keyOn=(e,key,o)=>e.dispatchEvent(new KeyboardEvent('keydown',{key,bubbles:true,cancelable:true,...o}))");
                    Check("Ohne Ordner sieht die Liste aus wie vorher", await Js(f, "!document.querySelector('.folder')&&document.querySelectorAll('.list > *').length===7&&$('startMore').hidden&&$('undo').hidden") == "true");
                    await Js(f, "menu($('list'))");
                    await Shot(f, "1-freie-stelle");
                    await Js(f, "menu($('list'),'Neuer Ordner')");
                    Check("Neuer Ordner: Name laesst sich gleich tippen", await Until(f, "document.activeElement.classList.contains('rename')&&document.activeElement.value==='Neuer Ordner'"));
                    await Js(f, "document.activeElement.value='Haustiere'");
                    st.Data.Accounts[3].Nick = "Anders"; // die Liste zeichnet sich waehrend des Tippens neu
                    await Js(f, "send('favorite',{id:3})");
                    await Until(f, "state.accounts.some(a=>a.label==='Anders')");
                    Check("Neuzeichnen stoert das Tippen nicht", await Js(f, "document.activeElement.classList.contains('rename')&&document.activeElement.value==='Haustiere'") == "true");
                    await Js(f, "keyOn(document.activeElement,'Enter')");
                    Check("Name gespeichert", await Until(f, "fo(0).name==='Haustiere'&&!document.querySelector('.rename')") && new Store(Path.Combine(dir, "data")).Data.Folders[0].Name == "Haustiere");
                    await Shot(f, "2-leerer-ordner");

                    await Js(f, "pull(row(-1,261),head(0))");
                    Check("Account in den Ordner ziehen", await Until(f, "has2(0,'261')&&!row(-1,261)&&!!row(0,261)&&!$('undo').hidden"));
                    await Js(f, "selected.clear();selected.add(1);selected.add(156);render();pull(row(-1,156),row(0,261),.9)");
                    Check("Mehrere auf einmal hineinziehen", await Until(f, "has2(0,'1,156,261')&&fo(0).accounts[0]===261"));
                    await Js(f, "$('undo').click()");
                    Check("Rueckgaengig", await Until(f, "has2(0,'261')&&$('undo').hidden"));
                    await Js(f, "send('place',{ids:[1,156],from:['',''],to:fo(0).id,target:0,after:false,copy:false})");
                    await Until(f, "has2(0,'1,156,261')");
                    await Js(f, "send('newFolder',{ids:[13]})");
                    await Until(f, "state.folders.length===2&&document.querySelector('.rename')");
                    await Js(f, "document.querySelector('.rename').value='Trading';keyOn(document.querySelector('.rename'),'Enter')");
                    await Until(f, "fo(1).name==='Trading'");
                    await Js(f, "selected.clear();render();pull(row(0,1),head(1),.5,true)");
                    Check("Mit Strg in zwei Ordnern", await Until(f, "has2(1,'1,13')&&has2(0,'1,156,261')&&document.querySelectorAll('.acc[data-id=\"1\"]').length===2"));
                    await Js(f, "row(0,1).click()");
                    Check("Doppelter Account zaehlt einmal", await Js(f, "selected.size===1&&document.querySelectorAll('.acc.sel').length===2&&$('count').textContent==='6 Accounts, 1 ausgewählt'") == "true");
                    await Shot(f, "3-zwei-ordner");
                    await Js(f, "pull(head(1),head(0),.1)");
                    Check("Ordner verschieben", await Until(f, "fo(0).name==='Trading'"));
                    await Js(f, "pull(head(0),head(1),.9)");
                    await Until(f, "fo(1).name==='Trading'");

                    await Js(f, "send('favoritePlace',{id:1818,name:'Crossroads'})");
                    await Until(f, "document.querySelector('.favgame')");
                    await Js(f, "pull(document.querySelector('.favgame'),head(0))");
                    Check("Lieblingsspiel auf den Ordner ziehen", await Until(f, "fo(0).place===1818&&fo(0).placeName==='Crossroads'&&head(0).textContent.includes('Crossroads')"));
                    Check("Ordner zeigt das Bild vom Spiel", await Until(f, "!!head(0).querySelector('.fpic img')", 8));

                    await Js(f, "openFolder(fo(1).id);$('folderMore').open=true");
                    await Shot(f, "4-ordner-bearbeiten");
                    await Js(f, "$('folderName').value='Handel';$('folderColors').querySelector('.c-green').click();$('folderPick').value='together';$('folderStop').value='60';$('saveFolder').click()");
                    Check("Ordner bearbeiten speichert alles", await Until(f, "fo(1).name==='Handel'&&fo(1).color==='green'&&fo(1).pick==='together'&&fo(1).stopAfter===60&&!fo(1).place"));

                    await Js(f, "set('multi',true);setPlace('')");
                    await Until(f, "state.multi.active");
                    asked.Clear();
                    await Js(f, "row(0,1).querySelector('.go').click()");
                    Check("Einzelner Start nimmt das Spiel vom Ordner", await Until(f, "state.accounts.find(a=>a.id===1).status==='running'&&!state.busy", 15) && asked.Last() == "1:1818");
                    await Js(f, "showUndo('');pickOnly(261,fo(0).id)");
                    Check("Fusszeile sagt, wohin es geht", await Js(f, "$('hint').textContent.includes('Adopt Me')") == "true");
                    asked.Clear();
                    await Js(f, "head(0).querySelector('.go').click()");
                    Check("Ganzer Ordner: alle ins Ordnerspiel, Laufende bleiben", await Until(f, "$('hint').textContent!==''&&fo(0).accounts.every(id=>state.accounts.find(a=>a.id===id).status==='running')&&!state.busy", 25) && string.Join(",", asked.OrderBy(x => x)) == "156:1818,261:1818");
                    Check("Ordner zeigt, wie viele laufen", await Js(f, "head(0).querySelector('.fcount').textContent==='3 von 3 laufen'&&head(0).querySelector('.go').disabled&&$('factRun').textContent==='3 von 6'") == "true");
                    await Shot(f, "5-laufen");
                    await Until(f, "state.accounts.find(a=>a.id===1).onServer", 8);

                    asked.Clear();
                    await Js(f, "menu(row(0,1),'Server wechseln')");
                    Check("Server wechseln: anderer, leerer Server im selben Spiel", await Until(f, "state.accounts.find(a=>a.id===1).status==='running'&&!state.busy", 20) && await Wait(() => asked.Count == 1, 15) && asked[0] == "1:J" + S1);
                    await Until(f, "state.accounts.find(a=>a.id===1).status==='running'&&!state.busy", 15);

                    await Js(f, "set('advanced',true)");
                    Check("Zahnrad neben dem Startknopf", await Until(f, "!$('startMore').hidden&&$('startMore').offsetWidth>30&&!$('startMore').classList.contains('on')&&$('start').scrollWidth<=$('start').clientWidth"));
                    await Until(f, "state.accounts.find(a=>a.id===1).onServer", 8);
                    await Js(f, "menu(row(0,1),'Server-ID kopieren')");
                    Guid id;
                    Check("Server-ID kopiert", await Wait(() => Guid.TryParse(copied, out id)));
                    await Js(f, "$('startMore').click()");
                    await Shot(f, "6-startoptionen");
                    await Js(f, "$('optionsPick').value='id';$('optionsPick').onchange();$('optionsJob').value='quatsch';$('saveOptions').click()");
                    Check("Falsche Server-ID wird abgelehnt", await Js(f, "$('options').open&&$('optionsHint').textContent!==''") == "true");
                    await Js(f, "$('optionsPick').value='spread';$('optionsStop').value='30';$('saveOptions').click()");
                    Check("Zahnrad leuchtet, wenn etwas eingestellt ist", await Until(f, "$('startMore').classList.contains('on')&&state.settings.options.pick==='spread'"));
                    asked.Clear();
                    await Js(f, "selected.clear();selected.add(2);selected.add(3);setPlace('1818');render();$('start').click()");
                    Check("Jeder auf einen anderen Server, mit Ende", await Until(f, "[2,3].every(i=>state.accounts.find(a=>a.id===i).status==='running'&&state.accounts.find(a=>a.id===i).ends)&&!state.busy", 25) && string.Join(",", asked.Select(x => x.Split(':')[1]).Distinct()) == "J" + S1 + ",J" + S2);
                    f.endAt[2] = DateTime.UtcNow.AddSeconds(-1);
                    Check("Nach der Zeit wird beendet, nur dieser", await Until(f, "state.accounts.find(a=>a.id===2).status===''&&state.accounts.find(a=>a.id===3).status==='running'", 10));
                    await Js(f, "$('startMore').click();$('resetOptions').click()");
                    Check("Zuruecksetzen", await Until(f, "!$('startMore').classList.contains('on')&&!$('options').open"));

                    await Js(f, "send('stop',{ids:state.accounts.map(a=>a.id)})");
                    await Until(f, "state.multi.running===0&&!state.busy&&state.accounts.every(a=>a.status==='')", 10);
                    asked.Clear();
                    await Js(f, "head(1).querySelector('.go').click()");
                    Check("Ordner: alle auf denselben Server", await Until(f, "fo(1).accounts.every(i=>state.accounts.find(a=>a.id===i).status==='running')&&!state.busy", 25) && asked.Count == 2 && asked.Contains("13:J" + S1) && asked.Contains("1:J" + S1));

                    await Js(f, "head(0).click()");
                    Check("Zuklappen wird gemerkt", await Until(f, "fo(0).closed&&!row(0,1)&&!!row(1,1)") && new Store(Path.Combine(dir, "data")).Data.Folders[0].Closed);
                    await Js(f, "$('search').value='builder';render()");
                    Check("Suche findet auch in zugeklappten Ordnern", await Js(f, "document.querySelectorAll('.acc').length===1&&!document.querySelector('.folder')") == "true");
                    await Js(f, "$('search').value='';render();menu($('list'),'Alle Ordner zuklappen')");
                    Check("Alle zuklappen", await Until(f, "state.folders.every(x=>x.closed)"));
                    await Shot(f, "7-zugeklappt");
                    await Js(f, "menu($('list'),'Alle Ordner aufklappen')");
                    await Until(f, "state.folders.every(x=>!x.closed)");

                    await Js(f, "menu(row(0,156),'Ordner')");
                    await Task.Delay(200);
                    Check("Ordnerliste oeffnet an derselben Stelle", await Js(f, "Math.abs($('ctx').getBoundingClientRect().left-330)<3") == "true");
                    await Shot(f, "8-ordner-menue");
                    await Js(f, "[...$('ctx').querySelectorAll('button')].find(b=>b.textContent==='Handel').click()");
                    Check("Per Rechtsklick in einen Ordner", await Until(f, "has2(1,'1,13,156')&&has2(0,'1,156,261')"));
                    await Js(f, "document.activeElement.blur();pickOnly(261,fo(0).id);keyOn(document.body,'F2');document.activeElement.value='Katze';keyOn(document.activeElement,'Enter')");
                    Check("F2 benennt um", await Until(f, "state.accounts.find(a=>a.id===261).label==='Katze'"));
                    await Js(f, "openEditMany([2,3]);$('editFolders').children[0].click();$('own').value='1818';$('own').oninput()");
                    await Shot(f, "9-mehrere");
                    await Js(f, "$('saveEdit').click()");
                    Check("Mehrere auf einmal bearbeiten", await Until(f, "has2(0,'1,2,3,156,261')&&[2,3].every(i=>state.accounts.find(a=>a.id===i).own===1818&&state.accounts.find(a=>a.id===i).ownName)", 8));

                    await Js(f, "menu(head(0),'Ordner löschen, Accounts bleiben')");
                    Check("Ordner loeschen laesst die Accounts da", await Until(f, "state.folders.length===1&&state.accounts.length===6&&!!row(-1,261)"));
                    await Js(f, "keyOn(document.body,'z',{ctrlKey:true})");
                    Check("Strg+Z holt ihn zurueck", await Until(f, "state.folders.length===2&&fo(0).name==='Haustiere'&&has2(0,'1,2,3,156,261')"));

                    AppData copy = new AppData();
                    Store other = new Store(Path.Combine(dir, "zweit"));
                    Backup.Merge(other, Backup.Create(st.Data));
                    Backup.Merge(other, Backup.Create(st.Data));
                    Check("Sicherung nimmt Ordner mit, ohne Doppelte", other.Data.Folders.Count == 2 && other.Data.Folders[0].PlaceId == 1818 && other.Data.Folders[0].Accounts.Count == 5 && other.Data.Folders[1].Options.Pick == "together");

                    await Js(f, "send('remove',{id:1})");
                    Check("Laufender Account laesst sich nicht entfernen", await Until(f, "$('log').textContent.includes('Beende erst das Spiel')&&state.accounts.length===6"));
                    await Js(f, "send('closeAll')");
                    await Until(f, "state.multi.running===0&&!state.busy", 10);
                    await Js(f, "send('remove',{id:1})");
                    Check("Entfernt: auch aus allen Ordnern", await Until(f, "state.accounts.length===5&&state.folders.every(x=>!x.accounts.includes(1))", 15));

                    f.ClientSize = f.MinimumSize;
                    await Js(f, "$('toasts').replaceChildren()");
                    await Until(f, "innerWidth<1000");
                    await Task.Delay(300);
                    Check("Kleines Fenster: Ordner passen", await Js(f, "$('list').scrollWidth<=$('list').clientWidth&&[...document.querySelectorAll('.folder .tools')].every(t=>t.getBoundingClientRect().right<=$('list').getBoundingClientRect().right)&&$('start').scrollWidth<=$('start').clientWidth") == "true");
                    await Shot(f, "10-klein");
                    await Js(f, "set('theme','light')");
                    await Shot(f, "11-hell");
                }
                finally { RobloxApi.Servers = real; }
            });
        }
    }
}
