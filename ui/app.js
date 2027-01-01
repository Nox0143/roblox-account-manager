"use strict";
// Die Oberfläche zeigt nur an. Alles Wichtige passiert in C# (src/MainForm.cs).
const $ = id => document.getElementById(id);
const send = (cmd, data) => chrome.webview.postMessage(JSON.stringify({ cmd, ...data }));
const set = (key, value) => send("set", { key, value });
const COLORS = [[T("Blau"), "#2f7bff"], [T("Türkis"), "#0f9fb8"], [T("Grün"), "#1f9d5c"], [T("Lila"), "#8b5cf6"], [T("Pink"), "#db4593"], [T("Rot"), "#e0454b"], [T("Orange"), "#e8741c"]];
const selected = new Set(), rows = new Map();
let state = null, filter = "", editId = 0, serverId = "", dragId = 0, greeted = false;
let presetId = "", presetPicks = new Set(), pinMode = "";
let renaming = "", drawing = false, undoText = "", undoTimer = 0, dragFrom = [], dragFolder = ""; // renaming: Schlüssel der Zeile, deren Name gerade getippt wird
const homes = new Map(); // Account -> Ordner, in dem er zuletzt angeklickt wurde
let hits = null, presetDays = new Set(), playtime = null, playAsTable = false;
const has = part => !state.settings.hidden.includes(part); // Widget sichtbar oder Funktion an?
// Was sich unter T("Anpassen") schalten lässt. Die Namen stehen auch in src/Core.cs (Settings.Parts).
const PARTS = {
  partsList: [
    ["tags", T("Kleine Schilder"), T("Eigenes Spiel und weitere Ordner eines Accounts.")], ["rowram", T("RAM"), T("Steht bei laufenden Accounts.")],
    ["rowtime", T("Spielzeit"), T("Wie lange ein laufender Account heute schon spielt.")],
    ["sound", T("Ton pro Account"), T("Accounts einzeln stummschalten.")], ["join", T("Zum Server holen"), T("Andere Accounts auf denselben Server holen.")]],
  partsSide: [
    ["hero", T("Spielbild"), T("Das große Bild über der Spielauswahl.")], ["search", T("Spielesuche"), T("Spiele nach Namen suchen. Sonst gehen nur Place-ID und Link.")],
    ["follow", T("Spieler folgen"), T("Einem Username auf seinen Server hinterher.")], ["favgames", T("Lieblingsspiele"), T("Unter der Spielauswahl, als Kacheln oder Liste.")],
    ["presets", T("Start-Profile"), T("Der Tab mit deinen Paketen.")], ["repeat", T("Letzte Runde"), T("Startet dieselben Accounts nochmal, steht über den Profilen.")], ["schedule", T("Zeitplan"), T("Start-Profile zu einer Uhrzeit starten und beenden.")],
    ["servers", T("Privatserver"), T("Der Tab mit gespeicherten Links.")], ["log", T("Verlauf"), T("Der Tab mit den letzten Ereignissen.")]],
  partsApp: [
    ["facts", T("Übersicht oben"), T("Laufende Accounts, Spielzeit und RAM.")], ["footer", T("Fußzeile"), T("Hinweise, RAM und „Fenster anordnen“.")],
    ["layout", T("Fenster anordnen"), T("Anordnen in der Fußzeile.")],
    ["playtime", T("Spielzeit zählen"), T("Nur auf diesem PC gespeichert.")], ["kick", T("Rauswurf erkennen"), T("Meldet, wenn ein Account vom Server fliegt.")],
    ["help", T("Info-Knöpfe"), T("Die kleinen i mit Erklärungen. Das Fragezeichen oben bleibt.")]]
};
let follow = false, person = null, personTimer = 0; // follow: einem Spieler hinterher statt in ein Spiel
let placeTouched = false, game = null, lookupTimer = 0, logEntries = [];

// Baut Elemente ohne innerHTML, damit Namen nie als HTML gelesen werden.
function h(tag, props, ...kids) {
  const e = Object.assign(document.createElement(tag), props);
  e.append(...kids.filter(k => k != null));
  return e;
}
function icon(name) {
  const ns = "http://www.w3.org/2000/svg", s = document.createElementNS(ns, "svg"), u = document.createElementNS(ns, "use");
  u.setAttribute("href", "#i-" + name);
  s.append(u);
  return s;
}
function iconBtn(name, title, cls, key, onclick, disabled) {
  const b = h("button", { className: "icon " + cls, title, onclick: e => { e.stopPropagation(); onclick(); }, disabled: !!disabled }, icon(name));
  b.setAttribute("aria-label", title);
  b.dataset.key = key;
  return b;
}
const plural = n => n + (n === 1 ? " Account" : " Accounts");
const gb = mb => mb < 1000 ? mb + " MB" : (mb / 1024).toLocaleString(LOCALE, { minimumFractionDigits: 1, maximumFractionDigits: 1 }) + " GB";
function ago(ms) {
  const m = Math.floor((Date.now() - ms) / 60000);
  return m < 1 ? T("gerade eben") : m < 60 ? T("vor {0} Min.", m) : m < 1440 ? T("vor {0} Std.", Math.floor(m / 60))
    : m < 2880 ? T("gestern") : T("vor {0} Tagen", Math.floor(m / 1440));
}

const span = min => min < 60 ? T("{0} Min.", min) : min >= 6000 ? T("{0} Std.", Math.floor(min / 60).toLocaleString(LOCALE)) : T("{0} Std. {1} Min.", Math.floor(min / 60), min % 60);

// ---------- Accounts ----------
const STATUS = {
  running: ["on", T("Läuft")], starting: ["busy", T("Startet …")], login: ["wait", T("Login nötig")],
  queued: ["next", T("Wartet auf den Start")], cancelling: ["busy", T("Wird abgebrochen …")], error: ["err", T("Start fehlgeschlagen")], crash: ["err", T("Abgestürzt")], kicked: ["err", T("Vom Server getrennt")]
};
const RANK = { running: 0, kicked: 1, starting: 2, cancelling: 2, queued: 2.5, login: 3, crash: 4, error: 5 };
const statusText = a => a.status !== "running" ? (STATUS[a.status] || ["", ""])[1] : a.lobby ? T("Im Roblox-Menü") : a.game ? T("Spielt {0}", a.game) : T("Läuft");
const live = a => a.status === "running" || a.status === "kicked"; // Fenster ist offen
const pending = a => a.status === "starting" || a.status === "queued" || a.status === "cancelling";
const canStart = () => !state.busy || state.launching && state.multi.active; // während ein Account lädt, stellt sich der nächste an
const byId = id => state.accounts.find(a => a.id === id);
const resting = a => !live(a) && !pending(a);
const filed = () => state.folders.length > 0 && !filter && !$("search").value.trim(); // beim Suchen und Filtern gibt es eine einfache Liste
const foldersOf = id => state.folders.filter(f => f.accounts.includes(id));
const members = f => sorted(f.accounts.map(byId).filter(Boolean));
// Der Ordner, der beim Starten zählt: wo zuletzt geklickt wurde, sonst der erste
function homeOf(id) {
  const all = foldersOf(id), f = all.find(x => x.id === homes.get(id)) || all[0];
  return f ? f.id : "";
}

// Alle sichtbaren Accounts, jeder nur einmal, in der Reihenfolge der Liste
function visible() {
  if (filed()) return [...new Set([...state.folders.flatMap(members), ...sorted(state.accounts)])];
  const q = $("search").value.trim().toLowerCase();
  return sorted(state.accounts.filter(a => (!filter || a.fav) && (!q || (a.label + " " + a.sub).toLowerCase().includes(q))));
}
function sorted(list) {
  const by = state.settings.sort;
  const cmp = { name: (a, b) => a.label.localeCompare(b.label, "de"), last: (a, b) => b.last - a.last,
    status: (a, b) => (RANK[a.status] ?? 9) - (RANK[b.status] ?? 9) }[by] || (() => 0);
  return list.sort((a, b) => b.fav - a.fav || cmp(a, b));
}

function accountRow(a, drag, home) {
  const key = home + ":" + a.id, others = foldersOf(a.id).filter(f => f.id !== home);
  const st = STATUS[a.status] || ["", a.last ? T("Offline · zuletzt {0}", ago(a.last)) : T("Offline")], on = live(a);
  const box = h("input", { type: "checkbox", onchange: () => toggle(a.id, home) });
  box.setAttribute("aria-label", T("{0} auswählen", a.label));
  box.dataset.key = "c" + key;
  const front = e => { e.stopPropagation(); if (!sweep.done) send("focus", { id: a.id }); };
  const el = h("div", { className: "acc " + st[0] + (on ? " live" : "") + (home ? " in" : ""), oncontextmenu: e => openCtx(e, a.id, home), onclick: e => { if (!sweep.done) e.ctrlKey ? toggle(a.id, home) : pickOnly(a.id, home); },
    ondblclick: e => { if (on && !e.target.closest("button, label")) front(e); }, title: on && !state.settings.showAvatars ? T("Doppelklick holt das Roblox-Fenster nach vorn") : "" },
    drag ? h("span", { className: "grip", title: state.folders.length ? T("Ziehen zum Sortieren oder in einen Ordner. Mit Strg bleibt er auch im alten.") : T("Ziehen zum Sortieren") }, icon("grip")) : null,
    h("label", { className: "check", onclick: e => e.stopPropagation() }, box, icon("check")),
    h("div", on ? { className: "avatar", title: T("Klick holt das Roblox-Fenster nach vorn"), onclick: front } : { className: "avatar" }, a.avatar ? h("img", { src: a.avatar, alt: "", draggable: false }) : a.label[0].toUpperCase()),
    h("div", { className: "who" },
      h("div", {}, a.color ? h("i", { className: "mark c-" + a.color }) : null, renaming === key ? nameInput(a.nick, a.label, 40, name => send("rename", { id: a.id, name })) : h("b", { textContent: a.label }), a.sub ? h("span", { textContent: a.sub }) : null,
        a.note ? h("span", { className: "note", textContent: a.note, title: a.note }) : null),
      h("div", { className: "stat", title: a.status === "running" ? statusText(a) : "" }, h("i", { className: "dot" }), statusText(a) || st[1], h("span", { className: "ram" }),
        a.status === "error" || a.status === "crash" ? iconBtn("close", T("Meldung ausblenden"), "dismiss", "d" + key, () => send("dismiss", { id: a.id })) : null)),
    h("div", { className: "tags" }, a.own ? h("span", { className: "tag own", title: T("Eigenes Spiel: {0}", a.ownName || a.own) }, a.ownIcon ? h("img", { src: a.ownIcon, alt: "" }) : icon("play"), h("span", { textContent: a.ownName || a.own })) : null,
      others.length ? h("span", { className: "tag in", title: (home ? T("Auch in: {0}", others.map(f => f.name).join(", ")) : others.map(f => f.name).join(", ")) }, icon("folder"), h("span", { textContent: home ? "+" + others.length : others[0].name + (others.length > 1 ? " +" + (others.length - 1) : "") })) : null),
    h("div", { className: "tools" },
      iconBtn("star", a.fav ? T("Kein Favorit mehr") : T("Als Favorit markieren"), "star" + (a.fav ? " on" : ""), "f" + key, () => send("favorite", { id: a.id })),
      on && has("sound") ? iconBtn(a.muted ? "mute" : "sound", a.muted ? T("Ton einschalten") : T("Stummschalten"), a.muted ? "off" : "", "m" + key, () => send("mute", { id: a.id })) : null,
      a.status === "running" && has("join") ? iconBtn("users", T("Ausgewählte Accounts auf diesen Server holen"), "", "j" + key, () => joinTo(a), !canStart() || !a.onServer) : null,
      a.status === "kicked" ? iconBtn("refresh", T("Neu verbinden"), "go", "r" + key, () => send("reconnect", { id: a.id }), state.busy) : null,
      on
        ? iconBtn("stop", T("Beenden"), "", "p" + key, () => send("stop", { ids: [a.id] }))
        : pending(a) ? iconBtn("close", T("Start abbrechen"), "", "p" + key, () => send("cancel", { ids: [a.id] }), a.status === "cancelling")
        : iconBtn("play", T("Nur diesen starten"), "go", "p" + key, () => { homes.set(a.id, home); startHere([a.id]); }, !canStart()),
      iconBtn("edit", T("Bearbeiten"), "", "e" + key, () => openEdit(a))));
  el.dataset.id = a.id;
  el.dataset.home = home;
  if (drag) makeDraggable(el, a.id, home);
  return el;
}

function grab(el) {
  const grip = el.querySelector(".grip");
  grip.onmousedown = () => el.draggable = true; // nur am Griff, sonst wählt Ziehen mehrere aus
  grip.onmouseup = () => el.draggable = false;
}
const lowerHalf = (e, el) => { const r = el.getBoundingClientRect(); return e.clientY > r.top + r.height / 2; };
const unmark = el => el.classList.remove("before", "after", "into");
// Legt die gezogenen Accounts ab. Normal heißt verschieben, mit Strg kommen sie zusätzlich dazu.
function drop(e, to, target = 0, after = false) {
  const ids = selected.has(dragId) && selected.size > 1 ? visible().filter(a => selected.has(a.id)).map(a => a.id) : [dragId];
  showUndo("");
  send("place", { ids, from: ids.map(id => id === dragId ? dragFrom : homeOf(id)), to, target, after, copy: e.ctrlKey && to !== "" });
}
function makeDraggable(el, id, home) {
  const order = state.settings.sort === "custom";
  grab(el);
  el.ondragstart = e => { dragId = id; dragFrom = home; e.dataTransfer.effectAllowed = "copyMove"; e.dataTransfer.setData("text/plain", ""); el.classList.add("drag"); };
  el.ondragend = () => { dragId = 0; el.draggable = false; el.classList.remove("drag"); };
  el.ondragover = e => {
    if (!dragId || dragId === id || !order && dragFrom === home) return;
    e.preventDefault();
    e.stopPropagation();
    e.dataTransfer.dropEffect = e.ctrlKey && home ? "copy" : "move";
    unmark(el);
    if (order) el.classList.add(lowerHalf(e, el) ? "after" : "before");
  };
  el.ondragleave = () => unmark(el);
  el.ondrop = e => { e.preventDefault(); e.stopPropagation(); unmark(el); if (dragId && dragId !== id) drop(e, home, order ? id : 0, lowerHalf(e, el)); };
}

// Baut eine Zeile nur neu, wenn sich etwas geändert hat. So laufen Animationen sauber durch.
function rowFor(a, home = "") {
  const drag = state.settings.sort === "custom" || filed(), key = home + ":" + a.id;
  const sig = JSON.stringify([{ ...a, ram: 0, today: 0, week: 0, total: 0 }, state.busy, canStart(), ago(a.last), drag, state.settings.sort, state.settings.hidden, state.settings.showAvatars, foldersOf(a.id).map(f => f.name), state.folders.length > 0, renaming === key]);
  let r = rows.get(key);
  if (!r || r.sig !== sig && !(renaming === key && r.el.querySelector(".rename"))) {
    const el = accountRow(a, drag, home);
    if (!r) {
      el.classList.add("new");
      el.style.animationDelay = Math.min(rows.size, 10) * 45 + "ms";
      el.onanimationend = e => { if (e.target === el) el.classList.remove("new"); };
    }
    rows.set(key, r = { sig, el });
  }
  const on = selected.has(a.id);
  r.el.classList.toggle("sel", on);
  r.el.querySelector(".check input").checked = on;
  r.el.querySelector(".ram").textContent = (a.ram && has("rowram") ? " · " + gb(a.ram) + " RAM" : "") + (a.status === "running" && a.today && has("rowtime") ? " · " + T("heute {0}", span(a.today)) : "") + (a.ends ? " · " + T("bis {0}", a.ends) : "");
  return r.el;
}
function toggle(id, home = "") {
  selected.has(id) ? selected.delete(id) : selected.add(id);
  homes.set(id, home);
  render();
}

// ---------- Umbenennen direkt in der Zeile ----------
function nameInput(value, hint, max, save) {
  let over = false;
  const done = ok => {
    if (over || drawing) return; // beim Neuzeichnen der Liste verliert das Feld kurz den Fokus
    over = true;
    renaming = "";
    if (ok && input.value.trim() !== value) save(input.value.trim());
    render();
  };
  const input = h("input", { className: "rename", value, placeholder: hint, maxLength: max, spellcheck: false, autocomplete: "off", onblur: () => done(true), onclick: e => e.stopPropagation(), ondblclick: e => e.stopPropagation(),
    onkeydown: e => { e.stopPropagation(); if (e.key === "Enter") done(true); else if (e.key === "Escape") done(false); } });
  input.setAttribute("aria-label", T("Name"));
  return input;
}
function rename(key) {
  renaming = key;
  render();
  const input = document.querySelector(".rename");
  if (!input) { renaming = ""; return false; }
  input.scrollIntoView({ block: "nearest" });
  input.focus();
  input.select();
  return true;
}

// ---------- Ordner ----------
const heads = new Map();
const serverOf = f => state.servers.find(s => s.id === f.server);
const PICKS = { "": T("Roblox entscheidet"), empty: T("Möglichst leerer Server"), together: T("Alle auf denselben, möglichst leeren Server"), spread: T("Jeder auf einen anderen Server"), id: T("Bestimmter Server") };
const folderGoal = f => { const s = serverOf(f); return s ? s.name || T("Privatserver") : f.place ? f.placeName || String(f.place) : ""; };
function folderRow(f) {
  const list = members(f), run = list.filter(live).length, idle = list.some(resting), key = "F" + f.id, s = serverOf(f), pic = s ? s.icon : f.icon, goal = folderGoal(f);
  const el = h("div", { className: "folder c-" + f.color + (f.closed ? " closed" : ""), oncontextmenu: e => openFolderCtx(e, f.id), onclick: () => { if (!sweep.done && renaming !== key) fold(f); } },
    h("span", { className: "grip", title: T("Ziehen zum Sortieren") }, icon("grip")),
    iconBtn("down", f.closed ? T("Aufklappen") : T("Zuklappen"), "small fold", "t" + f.id, () => fold(f)),
    h("span", { className: "fpic" }, pic ? h("img", { src: pic, alt: "", draggable: false }) : icon("folder")),
    h("div", { className: "who" }, h("div", {}, renaming === key ? nameInput(f.name, f.name, 40, name => send("renameFolder", { folder: f.id, name })) : h("b", { textContent: f.name }), goal ? h("span", { textContent: goal, title: goal }) : null)),
    h("span", { className: "fcount" + (run ? " run" : ""), textContent: run ? T("{0} von {1} laufen", run, list.length) : plural(list.length) }),
    h("div", { className: "tools" },
      iconBtn("play", goal ? T("Alle in „{0}“ starten", goal) : T("Alle im Ordner starten"), "go", "fs" + f.id, () => startFolder(f.id), !idle || !canStart()),
      iconBtn("edit", T("Ordner bearbeiten"), "", "fe" + f.id, () => openFolder(f.id))));
  el.dataset.folder = f.id;
  grab(el);
  el.ondragstart = e => { dragFolder = f.id; e.dataTransfer.effectAllowed = "move"; e.dataTransfer.setData("text/plain", ""); el.classList.add("drag"); };
  el.ondragend = () => { dragFolder = ""; el.draggable = false; el.classList.remove("drag"); };
  dropInto(el, f.id);
  return el;
}
// Hier kann man Accounts, ein Lieblingsspiel oder einen anderen Ordner loslassen
function dropInto(el, id) {
  el.ondragover = e => {
    if (!dragId && !dragFav && (!dragFolder || dragFolder === id)) return;
    e.preventDefault();
    e.stopPropagation();
    e.dataTransfer.dropEffect = dragId && e.ctrlKey ? "copy" : "move";
    unmark(el);
    el.classList.add(!dragFolder ? "into" : lowerHalf(e, el) ? "after" : "before");
  };
  el.ondragleave = () => unmark(el);
  el.ondrop = e => {
    e.preventDefault();
    e.stopPropagation();
    unmark(el);
    if (dragId) drop(e, id);
    else if (dragFav) send("folderGame", { folder: id, id: dragFav, name: (state.places.find(p => p.id === dragFav) || { name: "" }).name });
    else if (dragFolder && dragFolder !== id) send("moveFolder", { folder: dragFolder, target: id, after: lowerHalf(e, el) });
  };
}
const fold = f => send("foldFolder", { folder: f.id, closed: !f.closed });
function folderParts(f) {
  const list = members(f), key = "F" + f.id, sig = JSON.stringify([f, list.map(a => live(a) ? 2 : pending(a) ? 1 : 0), serverOf(f), canStart(), renaming === key]);
  let r = heads.get(f.id);
  if (!r) {
    heads.set(f.id, r = { empty: h("div", { className: "fempty", textContent: T("Zieh Accounts hierher, oder Rechtsklick auf einen Account und „Ordner“.") }) });
    dropInto(r.empty, f.id);
  }
  if (r.sig !== sig && !(renaming === key && r.el && r.el.querySelector(".rename"))) { r.el = folderRow(f); r.sig = sig; }
  return [r.el, ...(f.closed ? [] : list.length ? list.map(a => rowFor(a, f.id)) : [r.empty])];
}
function startFolder(id) {
  const f = state.folders.find(x => x.id === id), list = members(f), ids = list.filter(resting).map(a => a.id);
  if (!ids.length) return;
  if (ids.length < list.length) say(list.length - ids.length === 1 ? T("Einer läuft schon und bleibt, wie er ist.") : T("{0} laufen schon und bleiben, wie sie sind.", list.length - ids.length));
  if (follow && !f.place && !serverOf(f)) return startHere(ids);
  start(ids, "", undefined, false, "", null, "", f);
}
let folderId = "", folderColor = "";
const stopTimes = now => [...new Set([0, 30, 60, 120, 180, 240, 360, 480, 720, now])].sort((a, b) => a - b).map(t => h("option", { value: t, textContent: !t ? T("Nie") : t % 60 ? span(t) : T("{0} Std.", t / 60) }));
function openFolder(id) {
  const f = state.folders.find(x => x.id === id);
  folderId = id;
  $("folderName").value = f.name;
  $("folderPlace").value = f.place || "";
  $("folderGame").textContent = f.placeName;
  $("folderUse").hidden = !game || game.result !== "ok" || game.id === f.place;
  $("folderUse").textContent = game && game.result === "ok" ? T("„{0}“ nehmen", game.name) : "";
  $("folderServer").replaceChildren(h("option", { value: "", textContent: T("Öffentlicher Server") }), ...state.servers.map(s => h("option", { value: s.id, textContent: s.name })));
  $("folderServer").value = serverOf(f) ? f.server : "";
  $("folderPick").replaceChildren(...["", "empty", "together", "spread"].map(k => h("option", { value: k, textContent: PICKS[k] })));
  $("folderPick").value = f.pick;
  $("folderStop").replaceChildren(...stopTimes(f.stopAfter));
  $("folderStop").value = f.stopAfter;
  $("folderMore").open = !!(f.pick || f.stopAfter);
  const colors = color => { folderColor = color; $("folderColors").replaceChildren(...markButtons(color, colors)); };
  colors(f.color);
  folderFields();
  $("folder").showModal();
  $("folderName").select();
}
function folderFields() { $("folderPublic").hidden = $("folderPickBox").hidden = !!$("folderServer").value; }
function saveFolder() {
  send("editFolder", { folder: folderId, name: $("folderName").value, color: folderColor, server: $("folderServer").value, place: $("folderPlace").value, pick: $("folderPick").value, stopAfter: +$("folderStop").value });
  $("folder").close();
}
function removeFolder(id) { send("removeFolder", { folder: id }); } // ohne Rückfrage, dafür mit „Rückgängig“

// Steht in der Fußzeile, bis etwas Neues passiert oder die Zeit um ist. Strg + Z geht auch.
function showUndo(text) {
  clearTimeout(undoTimer);
  undoText = text;
  if (text) undoTimer = setTimeout(() => showUndo(""), 15000);
  render();
}
function undo() { showUndo(""); send("undo"); }

// ---------- Rechtsklick-Menü ----------
const MARKS = [["", T("Keine Farbe")], ["red", T("Rot")], ["orange", T("Orange")], ["yellow", T("Gelb")], ["green", T("Grün")], ["blue", T("Blau")], ["purple", T("Lila")], ["pink", T("Pink")]];
function markButtons(current, pick) {
  return MARKS.map(([key, name]) => {
    const b = h("button", { type: "button", className: "mark c-" + key, title: name, onclick: () => pick(key) });
    b.setAttribute("role", "radio");
    b.setAttribute("aria-label", name);
    b.setAttribute("aria-checked", key === current);
    return b;
  });
}
function closeCtx() { $("ctx").hidden = true; $("ctx").replaceChildren(); }
function ctxItem(ic, text, fn, disabled) {
  const b = h("button", { onclick: () => { closeCtx(); fn(); }, disabled: !!disabled }, ic ? icon(ic) : h("span", { className: "noicon" }), h("span", { textContent: text }));
  b.setAttribute("role", "menuitem");
  return b;
}
function showCtx(e, parts) {
  e.preventDefault();
  const box = $("ctx"), key = !e.clientX && !e.clientY, r = (e.currentTarget || $("list")).getBoundingClientRect();
  ctxAt(key ? r.left + 60 : e.clientX, key ? r.top + 20 : e.clientY, parts);
}
let ctxSpot = [0, 0];
function ctxAt(x, y, parts) {
  const box = $("ctx");
  ctxSpot = [x, y];
  box.replaceChildren(...parts);
  box.hidden = false;
  box.style.left = clamp(x, 8, innerWidth - box.offsetWidth - 8) + "px";
  box.style.top = clamp(y, 8, Math.max(8, innerHeight - box.offsetHeight - 8)) + "px";
  const first = box.querySelector("button:enabled");
  if (first) first.focus({ focusVisible: false });
}
// Rechtsklick auf eine freie Stelle
function openFreeCtx(e) {
  if (!state || !state.accounts.length || e.target.closest(".acc, .folder, input, select, #ctx")) return;
  const open = state.folders.some(f => !f.closed);
  showCtx(e, [ctxItem("folder", T("Neuer Ordner"), () => send("newFolder", { ids: [] })), ctxItem("plus", T("Account hinzufügen"), () => send("add"), state.busy), ctxItem("check", T("Alle auswählen"), selectAll),
    state.folders.length ? ctxItem(open ? "fold" : "unfold", open ? T("Alle Ordner zuklappen") : T("Alle Ordner aufklappen"), () => send("foldAll", { closed: open })) : null,
    undoText ? ctxItem("undo", T("Rückgängig"), undo) : null].filter(Boolean));
}
function selectAll() { for (const a of visible()) selected.add(a.id); render(); }
function openFolderCtx(e, id) {
  const f = state.folders.find(x => x.id === id), list = members(f), on = list.filter(live), fresh = list.filter(resting);
  showCtx(e, [h("div", { className: "menuhead", textContent: f.name }),
    fresh.length ? ctxItem("play", T("{0} starten", plural(fresh.length)), () => startFolder(id), !canStart()) : null,
    on.length ? ctxItem("stop", T("{0} beenden", plural(on.length)), () => send("stop", { ids: on.map(a => a.id) })) : null,
    list.length ? ctxItem("check", T("Accounts auswählen"), () => { selected.clear(); for (const a of list) { selected.add(a.id); homes.set(a.id, id); } render(); }) : null,
    h("hr", {}), ctxItem("edit", T("Bearbeiten"), () => openFolder(id)), ctxItem("keys", T("Umbenennen"), () => rename("F" + id)), ctxItem("trash", T("Ordner löschen, Accounts bleiben"), () => removeFolder(id)),
    h("div", { className: "marks" }, ...markButtons(f.color, color => { closeCtx(); send("colorFolder", { folder: id, color }); }))].filter(Boolean));
}
// Liste mit Häkchen: in welchen Ordnern liegen diese Accounts?
function openFolderList(ids) {
  setTimeout(() => ctxAt(...ctxSpot, [h("div", { className: "menuhead", textContent: T("Ordner") }),
    h("div", { className: "ctxlist" }, ...state.folders.map(f => { const all = ids.every(i => f.accounts.includes(i)); return ctxItem(all ? "check" : "", f.name, () => send("inFolder", { folder: f.id, ids, on: !all })); })),
    h("hr", {}), ctxItem("plus", T("Neuer Ordner"), () => send("newFolder", { ids }))]));
}
// Auf einer Auswahl mit mehreren Accounts gilt das Menü für alle, sonst nur für die Zeile
function openCtx(e, id, home = "") {
  e.preventDefault();
  const a = state.accounts.find(x => x.id === id), many = selected.has(id) && selected.size > 1;
  if (!many) pickOnly(id, home);
  const list = state.accounts.filter(x => many ? selected.has(x.id) : x === a), ids = list.map(x => x.id), on = list.filter(live), wait = list.filter(pending), fresh = list.filter(x => !live(x) && !pending(x)).map(x => x.id);
  const item = ctxItem;
  const parts = [h("div", { className: "menuhead", textContent: many ? plural(ids.length) : a.label })];
  if (fresh.length) parts.push(item("play", many ? T("{0} starten", plural(fresh.length)) : T("Starten"), () => startHere(fresh), !canStart()), item("home", T("Ins Hauptmenü starten"), () => startMenu(fresh), !canStart()));
  if (wait.length) parts.push(item("close", T("Start abbrechen"), () => send("cancel", { ids: wait.map(x => x.id) })));
  if (!many && on.length) {
    parts.push(item("expand", T("Fenster nach vorn holen"), () => send("focus", { id })));
    if (has("sound")) parts.push(item(a.muted ? "sound" : "mute", a.muted ? T("Ton einschalten") : T("Stummschalten"), () => send("mute", { id })));
    if (a.status === "kicked") parts.push(item("refresh", T("Neu verbinden"), () => send("reconnect", { id }), state.busy));
    else if (a.open && a.onServer) parts.push(item("refresh", T("Server wechseln"), () => send("hop", { id }), state.busy));
    if (state.settings.advanced && a.onServer) parts.push(item("server", T("Server-ID kopieren"), () => send("copyServer", { id })));
  }
  if (on.length) parts.push(item("stop", many ? T("{0} beenden", plural(on.length)) : T("Beenden"), () => send("stop", { ids: on.map(x => x.id) })));
  parts.push(h("hr", {}));
  if (!many) parts.push(item("star", a.fav ? T("Kein Favorit mehr") : T("Als Favorit markieren"), () => send("favorite", { id })), item("copy", T("Username kopieren"), () => send("copyName", { id })));
  parts.push(state.folders.length ? item("folder", T("Ordner"), () => openFolderList(ids)) : item("folder", T("In neuen Ordner legen"), () => send("newFolder", { ids })));
  parts.push(item("edit", T("Bearbeiten"), () => many ? openEditMany(ids) : openEdit(a)));
  parts.push(h("div", { className: "marks" }, ...markButtons(list.every(x => x.color === a.color) ? a.color : null, color => { closeCtx(); send("color", { ids, color }); })));
  showCtx(e, parts);
}

function pickOnly(id, home = "") {
  selected.clear();
  selected.add(id);
  homes.set(id, home);
  render();
}
// Auswahlrechteck wie in Windows: mit gedrückter linker Maustaste aufziehen, auch von einer leeren Stelle aus.
// Beginnt man auf einem Kreis oder mit Strg, bleibt die bisherige Auswahl dabei.
const sweep = { on: false, done: false, x: 0, y: 0, top: 0, anchor: 0, base: null, px: 0, py: 0, timer: 0, box: h("div", { id: "marquee", hidden: true }) };
document.body.append(sweep.box);
const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));
function endSweep() {
  sweep.on = false;
  sweep.box.hidden = true;
  clearInterval(sweep.timer);
  setTimeout(() => sweep.done = false); // der Klick direkt danach zählt nicht mehr
}
function drawSweep() {
  if (!state) return endSweep();
  const list = $("list"), area = list.getBoundingClientRect(), card = document.querySelector(".accounts").getBoundingClientRect();
  const x = clamp(sweep.px, card.left, card.right), y = clamp(sweep.py, card.top, card.bottom), moved = list.scrollTop - sweep.top;
  const left = Math.min(x, sweep.x), right = Math.max(x, sweep.x), from = clamp(sweep.y - moved, card.top, card.bottom);
  Object.assign(sweep.box.style, { left: left + "px", width: right - left + "px", top: Math.min(from, y) + "px", height: Math.abs(y - from) + "px" });
  // Für die Auswahl zählt nur der Teil innerhalb der Liste, auch der schon weggescrollte
  const start = sweep.anchor - list.scrollTop, now = clamp(y, area.top, area.bottom), top = Math.min(start, now), bottom = Math.max(start, now);
  const next = new Set(sweep.base);
  for (const row of list.querySelectorAll(".acc")) {
    const r = row.getBoundingClientRect();
    if (top < bottom + .5 && r.top < bottom && r.bottom > top && r.left <= right && r.right >= left) { if (!next.has(+row.dataset.id)) homes.set(+row.dataset.id, row.dataset.home); next.add(+row.dataset.id); }
  }
  if (next.size === selected.size && [...next].every(id => selected.has(id))) return;
  selected.clear();
  for (const id of next) selected.add(id);
  render();
}
document.querySelector(".accounts").addEventListener("pointerdown", e => {
  const list = $("list"), area = list.getBoundingClientRect();
  sweep.on = sweep.done = false;
  if (e.button || !state || !state.accounts.length || e.target.closest("button:not(.addrow), select, .search, .grip, .rename")) return;
  if (e.target === list && e.offsetX >= list.clientWidth) return; // Scrollbalken
  Object.assign(sweep, { on: true, x: e.clientX, y: e.clientY, px: e.clientX, py: e.clientY, top: list.scrollTop,
    anchor: clamp(e.clientY, area.top, area.bottom) + list.scrollTop, base: e.ctrlKey || e.target.closest(".acc .check") ? new Set(selected) : new Set() });
});
document.addEventListener("pointermove", e => {
  if (!sweep.on) return;
  if (!(e.buttons & 1)) return endSweep();
  sweep.px = e.clientX;
  sweep.py = e.clientY;
  if (!sweep.done) {
    if (Math.hypot(e.clientX - sweep.x, e.clientY - sweep.y) < 6) return; // kleines Wackeln bleibt ein Klick
    sweep.done = true;
    sweep.box.hidden = false;
    clearInterval(sweep.timer);
    sweep.timer = setInterval(() => { // am Rand scrollt die Liste mit
      const list = $("list"), r = list.getBoundingClientRect(), before = list.scrollTop;
      list.scrollTop += sweep.py < r.top + 24 && sweep.py < sweep.y ? -9 : sweep.py > r.bottom - 24 && sweep.py > sweep.y ? 9 : 0; // nur in Ziehrichtung
      if (list.scrollTop !== before) drawSweep();
    }, 16);
  }
  drawSweep();
});
document.addEventListener("pointerup", () => { if (sweep.on) endSweep(); });
document.addEventListener("click", e => { if (sweep.done) { e.preventDefault(); e.stopPropagation(); } }, true);
function renderChips() {
  const favs = state.accounts.filter(a => a.fav).length;
  if (!favs) filter = "";
  const chip = (key, text, n) => {
    const b = h("button", { className: "chip" + (filter === key ? " on" : ""), textContent: text + "  " + n, onclick: () => { filter = key; render(); } });
    b.setAttribute("aria-pressed", filter === key);
    b.dataset.key = "g" + key;
    return b;
  };
  $("chips").replaceChildren(chip("", T("Alle"), state.accounts.length), ...(favs ? [chip("*", T("Favoriten"), favs)] : []));
}

// ---------- Startbildschirm ohne Accounts ----------
let welcome = null, addRow = null;
function buildWelcome() {
  const ghost = cls => h("div", { className: "ghost " + cls }, h("span", { className: "gface" }, icon("user")),
    h("span", { className: "glines" }, h("i", {}), h("i", {})), h("span", { className: "gplay" }, icon("play")));
  const art = h("div", { className: "art" }, ghost("g1"), ghost("g2"), ghost("g3"));
  art.setAttribute("aria-hidden", "true");
  const step = (ic, title, text) => h("div", { className: "step" }, h("span", { className: "bubble" }, icon(ic)), h("b", { textContent: title }), h("p", { textContent: text }));
  const colors = COLORS.map(([name, c]) => {
    const b = h("button", { className: "color mini" + (c === state.settings.accent ? " on" : ""), title: name, onclick: () => set("accent", c) }, icon("check"));
    b.setAttribute("aria-label", T("Farbe {0}", name));
    b.dataset.color = c;
    b.style.background = c;
    return b;
  });
  return h("div", { className: "welcome" },
    h("div", { className: "stage" },
      h("div", { className: "pitch" }, h("h2", { textContent: T("Alle deine Accounts an einem Ort") }),
        h("p", { textContent: T("Einmal einloggen, danach startest du jeden Account mit einem Klick. Auch mehrere gleichzeitig.") }),
        h("div", { className: "pair" },
          h("button", { className: "btn primary cta", id: "firstAccount", onclick: () => send("add") }, icon("plus"), T("Ersten Account hinzufügen")),
          h("button", { className: "btn cta", onclick: () => send("restore") }, T("Sicherung laden")))),
      art),
    h("div", { className: "steps" },
      step("login", T("1. Einloggen"), T("Ganz normal bei Roblox. Dein Passwort sieht die App nie.")),
      step("game", T("2. Spiel wählen"), T("Rechts nach dem Namen suchen oder einen Link einfügen.")),
      step("play", T("3. Loslegen"), T("Play drücken, oder mehrere Accounts zusammen starten."))),
    h("div", { className: "taste" }, h("div", {}, h("b", { textContent: T("Deine Farbe") }), h("p", { textContent: T("Logo und Symbole ziehen mit.") })), h("div", { className: "minis" }, ...colors)));
}
function emptyPane(ic, text) { return h("div", { className: "blank" }, h("span", { className: "bubble" }, icon(ic)), h("p", { textContent: text })); }
function renderFacts() {
  const sum = key => state.accounts.reduce((n, a) => n + a[key], 0), n = state.accounts.filter(live).length;
  $("factRun").textContent = T("{0} von {1}", n, state.accounts.length);
  $("factToday").textContent = span(sum("today"));
  $("factTotal").textContent = span(sum("total"));
  $("factRam").textContent = gb(state.multi.ram);
  document.querySelector(".facts").classList.toggle("running", n > 0);
}

// ---------- Alles zeichnen ----------
function render() {
  if (!state) return;
  const key = document.activeElement && document.activeElement.dataset.key, s = state.settings, m = state.multi;
  const ids = new Set(state.accounts.map(a => a.id));
  for (const k of rows.keys()) { const [home, id] = k.split(":"), f = state.folders.find(x => x.id === home); if (!ids.has(+id) || home && !(f && f.accounts.includes(+id))) rows.delete(k); }
  for (const id of heads.keys()) if (!state.folders.some(f => f.id === id)) heads.delete(id);
  for (const id of [...selected]) if (!ids.has(id)) selected.delete(id);
  applyParts();
  renderChips();
  const shown = visible(), list = $("list"), total = state.accounts.length;

  if (!total) {
    if (!welcome) welcome = buildWelcome();
    if (list.firstChild !== welcome) list.replaceChildren(welcome);
    $("firstAccount").disabled = state.busy;
  }
  else if (!shown.length) list.replaceChildren(h("div", { className: "empty" }, T("Kein Account passt zu deiner Suche.")));
  else {
    const els = filed() ? [...state.folders.flatMap(folderParts), ...sorted(state.accounts.filter(a => !foldersOf(a.id).length)).map(a => rowFor(a))] : shown.map(a => rowFor(a));
    if (!addRow) addRow = h("button", { className: "addrow", onclick: () => send("add") }, h("span", { className: "avatar" }, icon("plus")), T("Weiteren Account hinzufügen"));
    addRow.disabled = state.busy;
    if (!filter && !$("search").value.trim()) els.push(addRow);
    if (els.length !== list.children.length || els.some((e, i) => e !== list.children[i])) {
      const typing = document.activeElement && document.activeElement.classList.contains("rename") ? document.activeElement : null, at = typing ? [typing.selectionStart, typing.selectionEnd] : null;
      drawing = true;
      list.replaceChildren(...els);
      if (typing && typing.isConnected) { typing.focus(); typing.setSelectionRange(...at); }
      drawing = false;
    }
  }

  const chosen = state.accounts.filter(a => selected.has(a.id)), n = chosen.length, run = chosen.filter(live).length, wait = chosen.filter(pending), fresh = n - run - wait.length;
  $("count").textContent = total ? n ? T("{0}, {1} ausgewählt", plural(total), n) : plural(total) : "";
  const inView = shown.filter(a => selected.has(a.id)).length;
  $("all").checked = shown.length > 0 && inView === shown.length;
  $("all").indeterminate = inView > 0 && inView < shown.length;
  $("all").disabled = !shown.length;
  $("sort").value = s.sort;
  document.querySelector(".accounts").classList.toggle("none", !total);
  $("startGroup").hidden = !filter || !shown.length;
  $("startGroup").disabled = !canStart() || !shown.some(a => !live(a) && !pending(a));
  $("startGroup").replaceChildren(icon("play"), filter === "*" ? T("Favoriten starten") : "");

  // Abbrechen gibt es nur, wenn genau die ausgewählten Accounts gerade starten oder warten.
  const b = $("start"), stopping = !fresh && wait.length > 0;
  b.dataset.mode = stopping ? "cancel" : "start";
  b.replaceChildren(icon(stopping ? "close" : "play"), stopping ? T("Abbrechen") : !n ? T("Accounts auswählen") : !fresh ? (n === 1 ? T("Läuft schon") : T("Laufen schon alle"))
    : follow ? T("Mit {0} folgen", plural(fresh)) : run || wait.length ? T("Noch {0} starten", plural(fresh)) : T("{0} starten", plural(n)));
  b.className = "btn big" + (stopping ? "" : " primary");
  b.disabled = stopping ? wait.every(a => a.status === "cancelling") : !canStart() || !fresh;
  $("startMenu").hidden = stopping;
  $("startMenu").disabled = !canStart() || !fresh;
  $("startMore").hidden = !s.advanced || follow;
  $("startMore").classList.toggle("on", !!(s.options.pick || s.options.stopAfter));
  $("stop").hidden = !run;
  $("stop").lastElementChild.textContent = run ? T("{0} beenden", plural(run)) : T("Beenden");

  const pill = $("pill");
  pill.className = "pill" + (s.multi ? (m.active ? " on" : " wait") : "");
  pill.lastElementChild.textContent = s.multi ? (m.active ? T("Multi-Roblox aktiv") : T("Multi-Roblox wartet")) : T("Multi-Roblox aus");
  pill.setAttribute("aria-pressed", s.multi);

  const starting = state.accounts.find(a => a.status === "starting"), own = state.accounts.filter(live).length;
  const next = state.next.map(id => state.accounts.find(a => a.id === id)).filter(Boolean).map(a => a.label);
  $("hint").textContent = starting ? T("{0} wird gestartet …", starting.label) + (next.length ? " " + T("Danach: {0}", next.slice(0, 2).join(", ") + (next.length > 2 ? " +" + (next.length - 2) : "")) : "") : state.busy ? T("Einen Moment …") : !total ? T("Füg deinen ersten Account hinzu.")
    : s.multi && !m.active ? T("Multi-Roblox wartet, bis alle Roblox-Fenster geschlossen sind.") : !s.multi && own && total > 1 ? T("Multi-Roblox ist aus. Für einen zweiten Account muss Roblox einmal neu starten.") : fresh ? readyText(chosen.filter(resting)) : n ? T("Die ausgewählten Accounts laufen schon.") : T("Wähl Accounts aus oder drück bei einem auf Play.");
  $("hint").classList.toggle("bad", !!notice && noticeBad);
  if (undoText) $("hint").textContent = undoText;
  if (notice) $("hint").textContent = notice;
  $("undo").hidden = !undoText || !!notice;
  $("usage").textContent = m.running ? T("{0} Roblox-Fenster, {1} RAM", m.running, gb(m.ram)) : "";
  $("tileBox").hidden = !own || !has("layout");
  $("tileIcon").setAttribute("href", s.layout === "grid" ? "#i-grid" : "#i-l-" + s.layout);

  $("lockNow").hidden = !s.pin;
  $("openPlay").hidden = !has("playtime") || !total;
  $("update").hidden = !state.update;
  const up = state.update || {};
  $("update").lastElementChild.textContent = up.phase === "loading" ? T("Update wird geladen …") : up.phase === "waiting" ? T("Update, sobald Roblox zu ist") : T("Version {0} verfügbar", up.version);
  $("update").disabled = !!up.phase;
  renderFavGames();
  renderFacts();
  renderSettings();
  if (!placeTouched && state.places.length) setPlace(state.places[0].id);
  renderMenu();
  renderServers();
  renderPresets();
  renderLog();
  if ($("ask").open && $("ask").dataset.kind === "startup" && !m.running) $("ask").close();
  if (key) { const e = document.querySelector(`[data-key="${CSS.escape(key)}"]`); if (e && e !== document.activeElement) e.focus(); }
}

// ---------- Updates ----------
function openUpdate() {
  const u = state.update;
  send("updateSeen");
  ask(T("Version {0} ist da", u.version), (u.notes ? u.notes + "\n\n" : "") + (u.can ? T("Die App lädt das Update herunter und startet danach kurz neu. Deine Accounts bleiben erhalten.") : T("Lade die neue Version von der Seite und ersetz damit die alte Datei.")),
    [u.can ? [T("Jetzt aktualisieren"), "primary", () => { if ($("askCheck").checked) set("autoUpdate", true); send("installUpdate"); }] : [T("Seite öffnen"), "primary", () => send("openUpdate")]],
    { kind: "update", cancel: T("Später"), check: u.can && !state.settings.autoUpdate, checkText: T("Künftig automatisch aktualisieren") });
}
// Sagt, wohin es geht, wenn nicht das rechts gewählte Spiel gilt
function readyText(list) {
  const goals = [...new Set(list.map(a => { const f = state.folders.find(x => x.id === homeOf(a.id)); return a.own ? a.ownName || String(a.own) : f ? folderGoal(f) : ""; }))], o = state.settings.options;
  if (!follow && goals.length === 1 && goals[0]) return T("Startet in „{0}“.", goals[0]);
  if (!follow && state.settings.advanced && o.pick) return T("Bereit zum Starten.") + " " + T("Server: {0}", PICKS[o.pick]);
  return T("Bereit zum Starten.");
}

// Einmal nach dem Update. Neue Nutzer sehen das nicht.
function showNews() {
  if (!state.news || state.busy || document.querySelector("dialog[open]")) return;
  state.news = false;
  send("newsSeen");
  ask(T("Neu in Version {0}", state.version), [T("Ordner: Rechtsklick auf eine freie Stelle in der Accountliste. Deine Gruppen sind jetzt Ordner."), T("Ein Ordner kann ein eigenes Spiel oder einen Privatserver haben und startet mit einem Klick."), T("Startoptionen, zum Beispiel möglichst leere Server: einschalten unter Einstellungen, Anpassen, Rechte Seite."), T("Die Mini-Ansicht gibt es nicht mehr.")].map(x => "•  " + x).join("\n\n"), [], { kind: "news", cancel: T("Alles klar") });
}

// Meldet sich pro Version einmal von selbst, danach bleibt der Knopf oben
function offerUpdate() {
  const u = state.update;
  if (u && !u.seen && !u.phase && !state.busy && !(state.settings.autoUpdate && u.can) && !document.querySelector("dialog[open]")) openUpdate();
}

// ---------- Anpassen: Widgets und Funktionen ----------
function buildParts(target, parts) {
  $(target).append(...parts.map(([key, title, text]) => {
    const box = h("input", { type: "checkbox", className: "switch", onchange: () => set("hidden", box.checked ? state.settings.hidden.filter(x => x !== key) : [...state.settings.hidden, key]) });
    box.setAttribute("role", "switch");
    box.dataset.part = key;
    return h("label", { className: "row" }, h("div", {}, h("b", { textContent: title }), h("p", { textContent: text })), box);
  }));
}
function applyParts() {
  const s = state.settings, side = [["presets", "tabPresets"], ["servers", "tabServers"], ["log", "tabLog"]];
  for (const [key] of Object.values(PARTS).flat()) document.body.classList.toggle("no-" + key, !has(key));
  for (const e of document.querySelectorAll("[data-part]")) e.checked = has(e.dataset.part);
  $("allParts").hidden = !s.hidden.length;
  document.body.classList.toggle("compact", s.compact);
  document.body.classList.toggle("no-avatars", !s.showAvatars);
  $("focusRow").hidden = $("quietRow").hidden = !has("sound");
  $("mode").hidden = !has("follow");
  if (follow && !has("follow")) setFollow(false);
  for (const [key, tab] of side) $(tab).hidden = !has(key);
  const open = side.map(x => $(x[1])).filter(t => !t.hidden);
  document.querySelector(".side").hidden = !open.length;
  if (open.length && !open.some(t => t.getAttribute("aria-selected") === "true")) open[0].click();
}

// ---------- Hilfe ----------
// Thema: Symbol, Titel, Erklärung, Schritte, Tipp. Die i-Knöpfe in index.html verweisen mit data-help darauf.
const HELP = {
  start: ["login", T("Erste Schritte"), T("So startest du zum ersten Mal einen Account."),
    [T("Füg links in der Liste einen Account hinzu und logg dich im Fenster normal bei Roblox ein."), T("Such rechts das Spiel nach Namen."), T("Klick auf einen Account, dann startet der große Knopf rechts nur ihn."), T("Für mehrere hakst du vorne die Kreise an oder ziehst mit gedrückter linker Maustaste ein Rechteck auf.")],
    T("Dein Passwort tippst du nur auf der echten Roblox-Seite ein. Die App sieht es nie.")],
  multi: ["users", T("Multi-Roblox"), T("Normalerweise lässt Roblox nur ein Fenster zu. Damit laufen mehrere Accounts gleichzeitig."),
    [T("Schalte es ein, bevor du den ersten Account startest."), T("Läuft Roblox schon, schließ erst alle Fenster."), T("Klick oben auf „Multi-Roblox“, bis dort „aktiv“ steht."), T("Starte deine Accounts über die App und lass sie offen.")],
    T("Jedes Roblox-Fenster braucht eigenen Arbeitsspeicher. Fang mit zwei an und schau, wie dein PC klarkommt.")],
  game: ["game", T("Spiel wählen"), T("Am einfachsten tippst du den Namen ein. Eine Place-ID oder ein Link gehen auch."),
    [T("Die Place-ID ist die Zahl im Link des Spiels, zum Beispiel roblox.com/games/1818."), T("Der Stern am Spielbild heftet das Spiel als Kachel an.")],
    T("Hat ein Account ein eigenes Spiel eingestellt, startet er immer dort.")],
  servers: ["server", T("Privatserver"), T("Mit einem Privatserver-Link landen alle ausgewählten Accounts auf demselben Server. So kommst du an den Link:"),
    [T("Öffne auf roblox.com die Seite des Spiels und geh zum Bereich „Server“."), T("Klick bei deinem Privatserver auf die drei Punkte und dann auf „Konfigurieren“."), T("Erstell ganz unten den Link und kopier ihn."), T("Füg ihn hier ein und klick auf das Plus."), T("Hak links die Accounts an und klick beim Server auf Play.")],
    T("Noch keinen Privatserver? Im selben Bereich kannst du einen erstellen, falls das Spiel es erlaubt. Manche sind kostenlos, andere kosten jeden Monat Robux. Gib den Link nur Leuten, die mitspielen sollen.")],
  follow: ["users", T("Spieler folgen"), T("Deine Accounts gehen auf den Server, auf dem jemand anderes gerade spielt."),
    [T("Stell rechts auf „Spieler folgen“ um und gib den Username ein."), T("Gemeint ist der Name mit dem @, nicht der Anzeigename."), T("Hak die Accounts an und klick auf den großen Knopf.")],
    T("Klappt nur, wenn die Person gerade spielt und das Folgen erlaubt. Oft dürfen das nur Freunde, das stellt sie bei Roblox unter Privatsphäre ein. Auch ein voller Server kann im Weg sein.")],
  presets: ["bolt", T("Start-Profile"), T("Ein Paket aus Accounts, Spiel und Server, das du mit einem Klick startest."),
    [T("Klick auf „Neues Start-Profil“ und gib ihm einen Namen."), T("Wähl die Accounts und das Spiel oder einen Privatserver."), T("Speichern. Danach reicht ein Klick auf Play.")],
    T("Ein Klick auf das Profil öffnet es wieder zum Bearbeiten.")],
  schedule: ["clock", T("Zeitplan"), T("Startet ein Profil von selbst und beendet es wieder."),
    [T("Öffne ein Start-Profil und stell die Uhrzeit ein."), T("Wähl die Wochentage. Ohne Auswahl gilt der Plan jeden Tag."), T("„Beenden nach“ schließt die Fenster nach dieser Zeit.")],
    T("PC und App müssen dafür an sein. Der Infobereich unten rechts reicht.")],
  keys: ["keys", T("Tastenkürzel"), T("Damit geht es schneller. Ein Rechtsklick auf einen Account zeigt außerdem alles, was du mit ihm machen kannst."),
    [T("Strg + A wählt alle sichtbaren Accounts aus."), T("Enter startet die ausgewählten Accounts."), T("Strg + F springt in die Suche."), T("Esc hebt die Auswahl auf."), T("F2 benennt den ausgewählten Account um."), T("Strg + Z macht die letzte Änderung an Ordnern rückgängig.")],
    T("Ein Rechtsklick auf das Symbol unten rechts startet Profile, ohne die App zu öffnen.")],
  folders: ["folder", T("Ordner"), T("Damit sortierst du deine Accounts und startest sie zusammen."),
    [T("Rechtsklick auf eine freie Stelle in der Liste, dann „Neuer Ordner“."), T("Zieh Accounts am Griff links hinein. Mit gedrückter Strg-Taste liegt ein Account in mehreren Ordnern."), T("Der Stift am Ordner legt ein Spiel oder einen Privatserver fest. Ein Lieblingsspiel kannst du auch einfach auf den Ordner ziehen."), T("Play am Ordner startet alle, die noch nicht laufen.")],
    T("Startest du nur einen Account, gilt zuerst sein eigenes Spiel, dann das vom Ordner und sonst das rechts gewählte.")],
  account: ["edit", T("Eigenes Spiel"), T("Stellst du über den Stift beim Account ein."),
    [T("Der Account startet dann immer dort, egal was rechts gewählt ist."), T("Startest du einen ganzen Ordner mit eigenem Spiel, gilt das Spiel vom Ordner.")], ""],
  options: ["gear", T("Startoptionen"), T("Das kleine Zahnrad neben dem Startknopf. Es leuchtet, solange etwas eingestellt ist."),
    [T("Einschalten unter Einstellungen, Anpassen, Rechte Seite."), T("Die Serverwahl gilt für öffentliche Server. Findet die App keinen passenden, entscheidet Roblox."), T("Mit „Beenden nach“ schließt die App die Fenster nach dieser Zeit.")],
    T("Ordner haben ihre eigenen Startoptionen.")],
  join: ["users", T("Zum Server holen"), T("Bringt andere Accounts auf den Server, auf dem einer schon spielt."),
    [T("Multi-Roblox einschalten und den ersten Account starten."), T("Die anderen Accounts anhaken, aber noch nicht starten."), T("Beim laufenden Account auf das Symbol mit den zwei Personen klicken.")],
    T("Ist der Server voll, klappt es nicht. Ein Privatserver ist sicherer.")],
  kick: ["refresh", T("Automatisch neu verbinden"), T("Stürzt ein Account ab oder fliegt er vom Server, startet die App ihn wieder im selben Spiel."),
    [T("Höchstens dreimal in 10 Minuten, damit nichts endlos neu startet."), T("Beendest du Roblox selbst, passiert nichts.")], ""],
  eco: ["chip", T("Sparmodus"), T("Gibt den Fenstern, die du gerade nicht benutzt, weniger Leistung."),
    [T("Das Fenster, in dem du spielst, läuft normal weiter."), T("Die anderen können ruckeln. Ruckelt es zu stark, schalte den Sparmodus aus.")],
    T("Genutzt wird die Energiesparfunktion von Windows. Roblox selbst wird nicht verändert.")],
  layout: ["grid", T("Fenster anordnen"), T("Verteilt alle laufenden Roblox-Fenster ordentlich auf dem Bildschirm."),
    [T("Der Knopf steht unten rechts, sobald ein Account läuft."), T("Der kleine Pfeil daneben zeigt andere Anordnungen und deinen zweiten Monitor.")],
    T("Roblox-Fenster haben eine Mindestgröße. Bei vielen Fenstern überlappen sie sich deshalb.")],

  backup: ["login", T("Sicherung und neuer PC"), T("Nimmt deine Einstellungen auf einen anderen PC mit."),
    [T("Hier auf „Speichern“ klicken und die Datei mitnehmen."), T("Auf dem neuen PC „Laden“ wählen."), T("Dort jeden Account einmal neu einloggen.")],
    T("Logins sind absichtlich nicht in der Datei. Deine Privatserver-Links schon, also schick sie nicht einfach weiter.")],
  pin: ["lock", T("PIN-Sperre"), T("Schützt vor neugierigen Blicken, wenn jemand an deinen PC geht."),
    [T("Die App fragt beim Öffnen nach der PIN."), T("Das Schloss oben rechts sperrt sofort.")],
    T("Die Dateien auf der Festplatte verschlüsselt sie nicht. Gegen jemanden, der sich auskennt, hilft nur ein Windows-Passwort.")]
};
// single: nur dieses eine Thema als kleines Fenster, so öffnen es die i-Knöpfe
function openHelp(key, single = false) {
  $("helpDialog").classList.toggle("single", single);
  $("allHelp").onclick = () => openHelp(key);
  const [pic, title, text, steps, tip] = HELP[key];
  $("helpTopics").replaceChildren(...Object.entries(HELP).map(([k, x]) => {
    const b = h("button", { className: k === key ? "on" : "", onclick: () => openHelp(k) }, icon(x[0]), h("span", { textContent: x[1] }));
    b.setAttribute("aria-current", k === key);
    return b;
  }));
  $("helpText").replaceChildren(h("span", { className: "bubble" }, icon(pic)), h("h2", { textContent: title }), h("p", { textContent: text }),
    h("ol", {}, ...steps.map(s => h("li", { textContent: s }))), ...(tip ? [h("p", { className: "hint", textContent: tip })] : []));
  $("helpText").scrollTop = 0;
  if (!$("helpDialog").open) $("helpDialog").showModal();
  if (single) return;
  const cur = $("helpTopics").querySelector(".on");
  cur.scrollIntoView({ block: "nearest" });
  cur.focus({ preventScroll: true });
}
for (const b of document.querySelectorAll("[data-help]")) {
  b.type = "button";
  b.className = "info";
  b.replaceChildren(icon("info"));
  b.title = T("Was ist das?");
  b.setAttribute("aria-label", T("Hilfe: {0}", HELP[b.dataset.help][1]));
  b.onclick = e => { e.preventDefault(); e.stopPropagation(); openHelp(b.dataset.help, true); };
}

// Startbild ausblenden, sobald darunter alles gezeichnet ist
let booted = false;
function finishBoot() {
  if (booted) return;
  booted = true;
  const wait = ms => new Promise(r => setTimeout(r, ms)), frame = () => Promise.race([new Promise(r => requestAnimationFrame(r)), wait(150)]);
  Promise.race([Promise.all([$("splashLogo").decode(), $("logo").decode()]).catch(() => {}), wait(600)]).then(frame).then(frame).then(async () => {
    send("shown");
    await wait(60);
    const splash = $("splash"), faded = new Promise(r => splash.ontransitionend = e => { if (e.target === splash) r(); });
    splash.classList.add("gone");
    await Promise.race([faded, wait(3000)]); // der Browser beginnt erst, wenn der Inhalt darunter gezeichnet ist
    splash.remove();
  });
}


// ---------- Fenster anordnen ----------
function arrange(layout) {
  $("layoutDialog").close();
  send("tile", { layout, monitor: +$("monitor").value || 0 });
}
function openLayouts() {
  const s = state.settings;
  for (const b of document.querySelectorAll("[data-layout]")) b.classList.toggle("on", b.dataset.layout === s.layout);
  $("monitor").replaceChildren(h("option", { value: 0, textContent: T("Dort, wo die App ist") }), ...Array.from({ length: state.monitors }, (_, i) => h("option", { value: i + 1, textContent: T("Monitor {0}", i + 1) })));
  $("monitor").value = s.monitor <= state.monitors ? s.monitor : 0;
  $("monitorRow").hidden = state.monitors < 2;
  $("layoutDialog").showModal();
}

// ---------- Spielzeit ----------
const DAYS = [T("Mo"), T("Di"), T("Mi"), T("Do"), T("Fr"), T("Sa"), T("So")];
const dayName = iso => DAYS[(new Date(iso + "T12:00").getDay() + 6) % 7];
const dateOf = key => new Date(key + (key.length === 7 ? "-15" : "") + "T12:00");
// Name eines Balkens: ganz ausgeschrieben, und kurz für unter den Balken
const longDay = key => playtime.range === 12 ? dateOf(key).toLocaleDateString(LOCALE, { month: "long", year: "numeric" })
  : playtime.range === 30 ? dayName(key) + ", " + dateOf(key).toLocaleDateString(LOCALE, { day: "numeric", month: "long" }) : dayName(key);
const shortDay = (key, i) => playtime.range === 12 ? dateOf(key).toLocaleDateString(LOCALE, { month: "short" }).replace(".", "")
  : playtime.range === 30 ? (29 - i) % 5 ? "" : dateOf(key).toLocaleDateString(LOCALE, { day: "numeric", month: "numeric" }) : dayName(key);
const sumOf = list => list.reduce((n, x) => n + x, 0);
let playRange = 7;
function openPlay() {
  playAsTable = false;
  send("playtime", { range: playRange });
  if (!$("playDialog").open) $("playDialog").showModal();
}
function renderPlay() {
  if (!playtime) return; // die Zahlen sind noch unterwegs
  for (const b of document.querySelectorAll("[data-range]")) b.setAttribute("aria-checked", +b.dataset.range === playtime.range);
  const pick = $("playFilter").value, label = id => (state.accounts.find(a => a.id === id) || { label: "" }).label;
  $("playFilter").replaceChildren(h("option", { value: "", textContent: T("Alle Accounts") }), ...playtime.accounts.map(a => h("option", { value: a.id, textContent: label(a.id) })));
  $("playFilter").value = playtime.accounts.some(a => String(a.id) === pick) ? pick : "";
  const shown = playtime.accounts.filter(a => !$("playFilter").value || String(a.id) === $("playFilter").value);
  const days = playtime.days.map((d, i) => sumOf(shown.map(a => a.days[i]))), total = sumOf(days), games = {};
  for (const a of shown) for (const [id, min] of Object.entries(a.games)) games[id] = (games[id] || 0) + min;
  $("playSum").textContent = span(total);
  $("playTable").textContent = playAsTable ? T("Als Diagramm") : T("Als Tabelle");
  $("playTable").hidden = !total;
  $("playTip").hidden = true;
  $("playChart").replaceChildren(!total ? emptyPane("chart", playtime.accounts.some(a => sumOf(a.days)) ? T("In diesem Zeitraum hat hier niemand gespielt.") : T("Wird gezählt, sobald du mit einem Account spielst."))
    : playAsTable ? dayTable(days) : dayChart(days, shown, label));
  const bars = (target, items) => {
    const top = Math.max(1, ...items.map(x => x.min));
    $(target).replaceChildren(...items.filter(x => x.min).sort((a, b) => b.min - a.min).slice(0, 5).map(x => {
      const fillBar = h("i", {});
      fillBar.style.width = x.min / top * 100 + "%";
      return h("div", { className: "share" }, x.pic, h("div", {}, h("span", { textContent: x.name, title: x.name }), h("b", { textContent: span(x.min) }), h("div", { className: "track" }, fillBar)));
    }));
  };
  bars("playAccounts", shown.map(a => { const s = state.accounts.find(x => x.id === a.id) || {}; return { name: label(a.id), min: sumOf(a.days), pic: gamePic(s.avatar, "user") }; }));
  bars("playGames", playtime.games.map(g => ({ name: g.name, min: games[g.id] || 0, pic: gamePic(g.icon, "play") })));
}
function dayTable(days) {
  return h("table", {}, h("thead", {}, h("tr", {}, h("th", { textContent: playtime.range === 12 ? T("Monat") : T("Tag") }), h("th", { textContent: T("Spielzeit") }))),
    h("tbody", {}, ...days.map((min, i) => h("tr", {}, h("td", { textContent: playtime.range === 12 ? longDay(playtime.days[i]) : dayName(playtime.days[i]) + ", " + dateOf(playtime.days[i]).toLocaleDateString(LOCALE) }), h("td", { textContent: span(min) })))));
}
function dayChart(days, shown, label) {
  const max = Math.max(...days), step = [5, 10, 15, 30, 60, 120, 180, 240, 360, 480, 720, 1440].find(s => max / s <= 4) || Math.ceil(max / 240) * 60, top = Math.ceil(max / step) * step;
  const grid = [];
  for (let v = 0; v <= top; v += step) {
    const line = h("div", { className: "gridline" }, h("span", { textContent: v && step % 60 === 0 ? T("{0} Std.", v / 60) : T("{0} Min.", v) }));
    line.style.bottom = v / top * 100 + "%";
    grid.push(line);
  }
  const best = days.indexOf(max), last = days.length - 1, both = days.length < 20 || last - best > 4; // bei schmalen Balken würden sich die Zahlen überdecken
  const cols = days.map((min, i) => {
    const bar = h("i", {}), col = h("button", { className: "col" + (i === last ? " today" : "") }, min && (i === best || i === last && both) ? h("b", { textContent: span(min) }) : null, bar);
    bar.style.height = min / top * 100 + "%";
    col.setAttribute("aria-label", T("{0}: {1}", longDay(playtime.days[i]), span(min)));
    const show = () => {
      const tip = $("playTip"), box = col.getBoundingClientRect(), dlg = $("playDialog").getBoundingClientRect();
      tip.replaceChildren(h("b", { textContent: longDay(playtime.days[i]) + " · " + span(min) }),
        ...shown.filter(a => a.days[i]).sort((a, b) => b.days[i] - a.days[i]).slice(0, 4).map(a => h("span", { textContent: T("{0}: {1}", label(a.id), span(a.days[i])) })));
      tip.hidden = false;
      tip.style.left = Math.min(dlg.width - tip.offsetWidth - 14, Math.max(14, box.left - dlg.left + box.width / 2 - tip.offsetWidth / 2)) + "px";
      tip.style.top = Math.max(8, box.top - dlg.top + $("playDialog").scrollTop - tip.offsetHeight + 14) + "px";
    };
    col.onmouseenter = col.onfocus = show;
    col.onmouseleave = col.onblur = () => $("playTip").hidden = true;
    return col;
  });
  const plot = h("div", { className: "plot" }, h("div", { className: "area" }, ...grid, h("div", { className: "cols" }, ...cols)),
    h("div", { className: "days" }, ...playtime.days.map((d, i) => h("span", { className: i === last ? "today" : "", textContent: shortDay(d, i) }))));
  plot.style.setProperty("--n", days.length);
  return plot;
}

// ---------- Einstellungen und Design ----------
function renderSettings() {
  const s = state.settings, m = state.multi;
  for (const e of document.querySelectorAll("[data-set]")) e.checked = s[e.dataset.set] !== ("invert" in e.dataset);
  for (const e of document.querySelectorAll("[data-theme-set]")) e.setAttribute("aria-checked", e.dataset.themeSet === s.theme);
  for (const e of document.querySelectorAll("[data-lang]")) e.setAttribute("aria-checked", e.dataset.lang === s.language);
  for (const e of document.querySelectorAll("[data-bg]")) e.setAttribute("aria-checked", e.dataset.bg === s.background);
  for (const b of ["glow", "dots", "waves", "image"]) document.body.classList.toggle("bg-" + b, s.background === b);
  const root = document.documentElement.style, photo = state.image ? `url("${location.origin}/background.jpg?${state.image}")` : "none";
  if (root.getPropertyValue("--photo") !== photo) root.setProperty("--photo", photo);
  root.setProperty("--dim", s.dim + "%");
  if (document.activeElement !== $("dim")) $("dim").value = s.dim;
  $("dimRow").hidden = s.background !== "image";
  $("pickImage").hidden = !state.image;
  $("updatesRow").hidden = $("autoRow").hidden = $("checkUpdate").hidden = !state.canUpdate;
  $("idleText").textContent = m.idle ? T("{0} ohne Fenster, braucht aber weiter Arbeitsspeicher.", m.idle) : T("Gerade hängt nichts im Hintergrund.");
  $("closeIdle").disabled = !m.idle || state.busy;
  $("checkLogins").textContent = state.checking ? T("Prüfe {0} …", state.checking) : T("Prüfen");
  $("checkLogins").disabled = state.busy || !state.accounts.length;
  $("running").textContent = m.running ? T(m.running === 1 ? "{0} Fenster läuft gerade." : "{0} Fenster laufen gerade.", m.running) : T("Gerade läuft keins.");
  $("closeAll").disabled = !m.running || state.busy;
  if (document.activeElement !== $("delay")) $("delay").value = s.delay;
  $("pinButton").textContent = s.pin ? T("Ausschalten") : T("PIN festlegen");
  $("restore").disabled = state.busy;
  $("version").textContent = T("Version {0}", state.version);
  applyDesign(s.theme, s.accent);
}
let design = "";
function applyDesign(theme, accent) {
  if (design === theme + accent) return;
  design = theme + accent;
  const root = document.documentElement;
  root.classList.toggle("light", theme === "light");
  root.style.setProperty("--accent", accent);
  // Schrift auf der Akzentfarbe: dunkel, wenn die Farbe sehr hell ist
  const [r, g, b] = [1, 3, 5].map(i => parseInt(accent.slice(i, i + 2), 16) / 255).map(c => c <= .04045 ? c / 12.92 : ((c + .055) / 1.055) ** 2.4);
  root.style.setProperty("--on-accent", .2126 * r + .7152 * g + .0722 * b > .42 ? "#10151f" : "#fff");
  for (const c of document.querySelectorAll(".color")) c.classList.toggle("on", c.dataset.color === accent);
  $("ownColor").value = accent;
  $("logo").src = $("lockLogo").src = "logo.png?" + accent.slice(1); // neue Adresse, damit das Bild neu gezeichnet wird
  // Titelleiste von Windows in der gleichen Farbe
  const ctx = h("canvas", { width: 1, height: 1 }).getContext("2d");
  ctx.fillStyle = getComputedStyle(document.body).backgroundColor;
  ctx.fillRect(0, 0, 1, 1);
  const px = ctx.getImageData(0, 0, 1, 1).data;
  send("caption", { color: "#" + [px[0], px[1], px[2]].map(v => v.toString(16).padStart(2, "0")).join(""), dark: theme !== "light" });
}
function buildColors() {
  $("colors").append(...COLORS.map(([name, c]) => {
    const b = h("button", { className: "color", title: name, onclick: () => set("accent", c) }, icon("check"));
    b.setAttribute("aria-label", name);
    b.dataset.color = c;
    b.style.background = c;
    return b;
  }), h("label", { className: "own-color" }, h("input", { type: "color", id: "ownColor", onchange: e => set("accent", e.target.value) }), T("Eigene")));
}

// ---------- Spiel ----------
const gamePic = (src, fallback) => src ? h("img", { className: "gpic", src, alt: "", draggable: false }) : h("span", { className: "gpic" }, icon(fallback));
function renderMenu() {
  $("clearPlace").hidden = !$("place").value;
  if ($("menu").hidden) return;
  const cur = game ? game.id : 0, head = text => h("div", { className: "menuhead", textContent: text }), isFav = id => state.places.some(p => p.id === id && p.fav);
  const item = (p, small, close) => h("div", { className: "item" + (cur === p.id ? " cur" : "") },
    h("button", { className: "pick", title: p.name, onclick: () => { setPlace(p.id); openMenu(false); } }, gamePic(p.icon, "play"),
      h("span", { className: "gtext" }, h("b", { textContent: p.name || T("Spiel") }), h("small", { textContent: small }))),
    iconBtn("star", isFav(p.id) ? T("Nicht mehr anheften") : T("Als Lieblingsspiel anheften"), "small star" + (isFav(p.id) ? " on" : ""), "fp" + p.id, () => send("favoritePlace", { id: p.id, name: p.name })),
    close ? iconBtn("close", T("Aus der Liste nehmen"), "small", "x" + p.id, () => send("removePlace", { id: p.id })) : null);
  const text = $("place").value.trim();
  if (text && searches(text)) {
    const found = hits && hits.text === query(text) ? hits : null;
    $("menu").replaceChildren(head(T("Treffer")), ...(found && found.items.length ? found.items.map(g => item(g, T("{0} spielen gerade", g.playing.toLocaleString(LOCALE)), false))
      : [h("p", { className: "muted", textContent: !found ? T("Suche …") : found.offline ? T("Roblox ist gerade nicht erreichbar.") : T("Nichts gefunden.") })]));
    return;
  }
  const when = p => p.id + (p.last ? " · " + ago(p.last) : ""), favs = favPlaces(), rest = state.places.filter(p => !p.fav);
  $("menu").replaceChildren(...(favs.length ? [head(T("Lieblingsspiele")), ...favs.map(p => item(p, when(p), false))] : []),
    ...(rest.length ? [head(T("Zuletzt gespielt")), ...rest.map(p => item(p, when(p), true))]
      : favs.length ? [] : [h("p", { className: "muted", textContent: T("Hier landen die Spiele, die du startest.") })]));
}
// Zahl oder Link ist ein Spiel, alles andere eine Suche nach dem Namen
const isPlace = v => /^\d+$/.test(v) || /[/=]|roblox\.com/i.test(v);
const searches = v => has("search") && !isPlace(v);
const query = v => v.slice(0, 60).trim();
let favSig = "", dragFav = 0;
const favPlaces = () => state.places.filter(p => p.fav).sort((a, b) => a.rank - b.rank);
function sortable(el, id) {
  const clear = () => el.classList.remove("before", "after");
  const after = e => { const r = el.getBoundingClientRect(); return state.settings.favList ? e.clientY > r.top + r.height / 2 : e.clientX > r.left + r.width / 2; };
  el.draggable = true;
  el.ondragstart = e => { dragFav = id; e.dataTransfer.effectAllowed = "move"; e.dataTransfer.setData("text/plain", ""); el.classList.add("drag"); };
  el.ondragend = () => { dragFav = 0; el.classList.remove("drag"); };
  el.ondragover = e => {
    if (!dragFav || dragFav === id) return;
    e.preventDefault();
    clear();
    el.classList.add(after(e) ? "after" : "before");
  };
  el.ondragleave = clear;
  el.ondrop = e => { e.preventDefault(); clear(); if (dragFav && dragFav !== id) send("movePlace", { id: dragFav, target: id, after: after(e) }); };
}
function renderFavGames() {
  const rowsOn = state.settings.favList, favs = favPlaces(), cur = game ? game.id : 0, pin = $("pinGame"), pinned = favs.some(p => p.id === cur), sig = JSON.stringify([favs, cur, has("favgames"), rowsOn]);
  pin.hidden = follow || !game || game.result !== "ok";
  pin.classList.toggle("star", pinned);
  pin.classList.toggle("on", pinned);
  pin.title = pinned ? T("Nicht mehr anheften") : T("Als Lieblingsspiel anheften");
  pin.setAttribute("aria-label", pin.title);
  if (sig === favSig) return;
  favSig = sig;
  $("favGames").hidden = $("favHead").hidden = !favs.length || !has("favgames");
  $("favGames").classList.toggle("rows", rowsOn);
  $("favView").replaceChildren(icon(rowsOn ? "grid" : "list"));
  $("favView").title = rowsOn ? T("Als Kacheln zeigen") : T("Als Liste zeigen");
  $("favView").setAttribute("aria-label", $("favView").title);
  $("favGames").replaceChildren(...favs.map(p => {
    const b = h("button", { className: "favgame" + (p.id === cur ? " cur" : ""), title: p.name, onclick: () => { setPlace(p.id); openMenu(false); } }, gamePic(p.icon, "play"), h("span", { textContent: p.name || T("Spiel") }));
    b.dataset.key = "pg" + p.id;
    sortable(b, p.id);
    return b;
  }));
}
function openMenu(on) {
  $("menu").hidden = !on;
  $("openMenu").classList.toggle("open", on);
  if (on) renderMenu();
}
function setPlace(v) {
  placeTouched = true;
  v = String(v).trim();
  if ($("place").value.trim() !== v) $("place").value = v;
  $("place").parentElement.classList.remove("bad");
  $("clearPlace").hidden = !v;
  clearTimeout(lookupTimer);
  if (!v) { showGame(null); if (!$("menu").hidden) renderMenu(); }
  else if (state && searches(v)) {
    showGame(null);
    $("gameHint").textContent = T("Wähl ein Spiel aus den Treffern.");
    openMenu(true);
    lookupTimer = setTimeout(() => send("search", { text: query(v) }), 400);
  }
  else {
    $("gameHint").textContent = T("Suche Spiel …");
    lookupTimer = setTimeout(() => send("lookup", { text: v }), 350);
  }
}
function showGame(g) {
  game = g;
  paintTarget();
  if (state) { renderMenu(); renderFavGames(); }
}
// Das Bild oben zeigt das Spiel oder den Spieler, dem du folgst
function paintTarget() {
  const g = follow ? person : game, ok = g && g.result === "ok";
  for (const [id, url] of [["banner", ok && g.banner], ["gameIcon", ok && (follow ? g.avatar : g.icon)]]) {
    const img = $(id);
    img.hidden = !url;
    if (url && img.src !== url) img.src = url;
    if (!url) img.removeAttribute("src");
  }
  $("clearPerson").hidden = !$("person").value;
  if (follow) {
    $("gameName").textContent = ok ? g.display : T("Spieler folgen");
    $("gameHint").textContent = ok ? "@" + g.name : !g ? T("Gib den Username ein, dem du folgen willst.") : g.result === "missing" ? T("Diesen Username gibt es nicht.") : T("Roblox ist gerade nicht erreichbar.");
    return;
  }
  $("gameName").textContent = ok ? g.name : T("Spiel wählen");
  $("gameHint").textContent = ok ? T("{0} spielen gerade", g.playing.toLocaleString(LOCALE))
    : !g ? T("Such ein Spiel oder wähl eins aus der Liste.")
    : g.result === "invalid" ? T("Das ist keine Place-ID und kein Spiel-Link.")
    : g.result === "missing" ? T("Zu dieser ID gibt es kein Spiel.") : T("Keine Vorschau, Roblox ist nicht erreichbar.");
}

// ---------- Spieler folgen ----------
const personText = () => $("person").value.trim().replace(/^@/, "");
function setFollow(on) {
  follow = on;
  document.body.classList.toggle("follow", on);
  $("toGame").setAttribute("aria-checked", !on);
  $("toPerson").setAttribute("aria-checked", on);
  $("personField").hidden = !on;
  document.querySelector(".picker").hidden = on;
  document.querySelector(".heroart use").setAttribute("href", on ? "#i-users" : "#i-game");
  openMenu(false);
  if (on && !$("person").value) setPerson(localStorage.getItem("person") || "");
  paintTarget();
  if (state) render();
}
function setPerson(v) {
  if ($("person").value !== v) $("person").value = v;
  $("personField").classList.remove("bad");
  person = null;
  paintTarget();
  clearTimeout(personTimer);
  const text = personText();
  if (!text) return;
  if (!/^\w{3,20}$/.test(text)) { $("gameHint").textContent = T("Tipp den ganzen Username ein, ohne Leerzeichen."); return; }
  $("gameHint").textContent = T("Suche Spieler …");
  personTimer = setTimeout(() => send("person", { text }), 400);
}

// ---------- Private Server ----------
const SERVER_STATE = { ok: T("Link gültig"), bad: T("Link abgelaufen"), "": T("Noch nicht geprüft") };
let serverSig = "";
function renderServers() {
  const sig = JSON.stringify([state.servers, canStart(), state.servers.map(s => ago(s.last))]);
  if (sig === serverSig) return;
  serverSig = sig;
  const list = [...state.servers].sort((a, b) => b.fav - a.fav || b.last - a.last);
  $("serverList").replaceChildren(...(list.length ? list.map(s => h("div", { className: "item" },
    h("button", { className: "pick", title: T("Bearbeiten"), onclick: () => openServer(s) }, gamePic(s.icon, "server"),
      h("span", { className: "gtext" }, h("b", { textContent: s.name || T("Server") }),
        h("small", { className: s.state === "bad" ? "bad" : "", textContent: (s.state === "bad" ? SERVER_STATE.bad : s.game || SERVER_STATE[s.state]) + (s.last ? " · " + ago(s.last) : "") }))),
    iconBtn("star", s.fav ? T("Kein Favorit mehr") : T("Als Favorit markieren"), "small star" + (s.fav ? " on" : ""), "sf" + s.id, () => send("favoriteServer", { id: s.id })),
    iconBtn("play", T("Ausgewählte Accounts hier starten"), "small", "sp" + s.id, () => startOnServer(s), !canStart())))
    : [emptyPane("server", T("Speicher hier Links zu Privatservern. Mit Play landen alle ausgewählten Accounts auf demselben Server."))]));
}
function openServer(s) {
  serverId = s.id;
  $("serverName").value = s.name;
  $("serverState").textContent = [s.game, SERVER_STATE[s.state]].filter(Boolean).join(" · ");
  $("checkServer").disabled = state.busy;
  $("server").showModal();
  $("serverName").select();
}
function startOnServer(s) {
  const ids = state.accounts.filter(a => selected.has(a.id)).map(a => a.id);
  if (!ids.length) return toast(T("Wähl zuerst links die Accounts aus, die auf den Privatserver sollen."));
  start(ids, s.id);
}

// ---------- Start-Profile ----------
let presetSig = "";
const presetServer = p => state.servers.find(s => s.id === p.server);
function renderPresets() {
  const ids = has("repeat") ? state.round.ids : [], idle = ids.some(id => { const a = state.accounts.find(x => x.id === id); return a && !live(a) && !pending(a); });
  const sig = JSON.stringify([state.presets, state.servers, canStart(), has("schedule"), ids, state.round.places, idle]);
  if (sig === presetSig) return;
  presetSig = sig;
  const again = !ids.length ? null : h("div", { className: "item" }, h("button", { className: "pick", title: T("Dieselben Accounts nochmal starten"), onclick: startRound, disabled: !idle || !canStart() }, gamePic("", "refresh"),
    h("span", { className: "gtext" }, h("b", { textContent: T("Letzte Runde") }), h("small", { textContent: plural(ids.length) + " · " + state.round.places.join(", ") }))),
    iconBtn("play", T("Dieselben Accounts nochmal starten"), "small", "round", startRound, !idle || !canStart()));
  $("presetList").replaceChildren(...(again ? [again] : []), ...(state.presets.length ? state.presets.map(p => {
    const s = presetServer(p);
    return h("div", { className: "item" },
      h("button", { className: "pick", title: T("Bearbeiten"), onclick: () => openPreset(p) }, gamePic(s ? s.icon : p.icon, "bolt"),
        h("span", { className: "gtext" }, h("b", { textContent: p.name }),
          h("small", { textContent: plural(p.accounts.length) + " · " + (s ? s.name : p.place ? p.placeName || p.place : T("Eigene Spiele")) + (!has("schedule") ? "" : p.ends ? " · " + T("bis {0}", p.ends) : p.at ? " · " + p.at : "") }))),
      iconBtn("play", T("Profil starten"), "small", "pp" + p.id, () => startPreset(p), !canStart()));
  }) : [emptyPane("bolt", T("Speicher Accounts, Spiel und Server als Paket, zum Beispiel „Abend-Farm“. Danach reicht ein Klick auf Play."))]));
}
function openPreset(p) {
  presetId = p ? p.id : "";
  presetPicks = new Set(p ? p.accounts : selected);
  $("presetName").value = p ? p.name : "";
  $("presetPlace").value = p ? p.place || "" : $("place").value.trim();
  $("presetServer").replaceChildren(h("option", { value: "", textContent: T("Öffentlicher Server") }), ...state.servers.map(s => h("option", { value: s.id, textContent: s.name })));
  $("presetServer").value = p && presetServer(p) ? p.server : "";
  $("presetAt").value = p ? p.at : "";
  presetDays = new Set(p ? p.days : []);
  const stop = p ? p.stopAfter : 0, times = stopTimes(stop);
  $("presetStop").replaceChildren(...times);
  $("presetStop").value = stop;
  $("removePreset").hidden = !p;
  renderPresetPicks();
  $("preset").showModal();
  $("presetName").focus();
}
function renderPresetPicks() {
  $("presetHint").textContent = "";
  $("presetGame").hidden = !!$("presetServer").value;
  $("presetPlan").hidden = !has("schedule");
  $("presetDays").hidden = !$("presetAt").value;
  $("presetDays").replaceChildren(...DAYS.map((d, i) => {
    const b = h("button", { className: "chip" + (presetDays.has(i + 1) ? " on" : ""), textContent: d, onclick: () => { presetDays.has(i + 1) ? presetDays.delete(i + 1) : presetDays.add(i + 1); renderPresetPicks(); } });
    b.setAttribute("aria-pressed", presetDays.has(i + 1));
    return b;
  }));
  $("planHint").textContent = !$("presetAt").value ? "" : [T("Die App muss dafür laufen, der Infobereich reicht."), !presetDays.size ? T("Kein Tag gewählt heißt: jeden Tag.") : "",
    presetPicks.size > 1 && !state.settings.multi ? T("Für mehrere Accounts muss Multi-Roblox an sein.") : ""].filter(Boolean).join(" ");
  $("presetAccounts").replaceChildren(...state.accounts.map(a => {
    const b = h("button", { className: "chip" + (presetPicks.has(a.id) ? " on" : ""), textContent: a.label, onclick: () => { presetPicks.has(a.id) ? presetPicks.delete(a.id) : presetPicks.add(a.id); renderPresetPicks(); } });
    b.setAttribute("aria-pressed", presetPicks.has(a.id));
    return b;
  }));
}
const lacksGame = (ids, server, place) => !server && !place && state.accounts.some(a => ids.includes(a.id) && !a.own);
function savePreset() {
  const accounts = [...presetPicks], server = $("presetServer").value, place = server ? "" : $("presetPlace").value.trim();
  const problem = !accounts.length ? T("Wähl mindestens einen Account aus.") : lacksGame(accounts, server, place) ? T("Gib ein Spiel an. Nicht jeder dieser Accounts hat ein eigenes.") : "";
  $("presetHint").textContent = problem;
  if (problem) return;
  send("savePreset", { id: presetId, name: $("presetName").value, ids: accounts, server, place, at: $("presetAt").value, days: [...presetDays], stopAfter: +$("presetStop").value });
  $("preset").close();
}
function startPreset(p) {
  const s = presetServer(p);
  if (!p.accounts.length || lacksGame(p.accounts, s, p.place)) { openPreset(p); savePreset(); return; }
  start(p.accounts, s ? s.id : "", p.place ? String(p.place) : "", !!p.place, p.id);
}
function startRound() { start(state.round.ids, "", "", false, "", null, "repeat"); }
// Nur Roblox öffnen, ohne Spiel
function startMenu(ids) {
  ids = ids.filter(id => { const a = state.accounts.find(x => x.id === id); return a && !live(a) && !pending(a); });
  if (ids.length) start(ids, "", "", false, "", null, "startMenu");
}
function joinTo(host) {
  const ids = state.accounts.filter(a => selected.has(a.id) && a.id !== host.id && !live(a) && !pending(a)).map(a => a.id);
  if (!ids.length) return toast(T("Hak zuerst die Accounts an, die zu {0} sollen. Sie dürfen noch nicht laufen.", host.label));
  if (!state.multi.active) return toast(T("Dafür muss Multi-Roblox schon an sein, bevor du den ersten Account startest."));
  send("joinTo", { id: host.id, ids });
}

// ---------- PIN ----------
function openPin() {
  pinMode = state.settings.pin ? "removePin" : "setPin";
  $("pinTitle").textContent = state.settings.pin ? T("PIN-Sperre ausschalten") : T("PIN festlegen");
  $("pinSave").textContent = state.settings.pin ? T("Ausschalten") : T("Festlegen");
  $("pinAgain").hidden = state.settings.pin;
  $("pin1").value = $("pin2").value = $("pinHint").textContent = "";
  $("pinDialog").showModal();
}
function savePin(e) {
  e.preventDefault();
  const pin = $("pin1").value;
  $("pinHint").textContent = !/^[0-9]{4,12}$/.test(pin) ? T("Die PIN braucht 4 bis 12 Ziffern.") : pinMode === "setPin" && pin !== $("pin2").value ? T("Die beiden Eingaben sind verschieden.") : "";
  if ($("pinHint").textContent) return;
  send(pinMode, { pin });
  $("pinDialog").close();
}
function showLock(on) {
  if (document.body.classList.contains("locked") === on) return;
  closeCtx();
  document.body.classList.toggle("locked", on);
  $("lock").hidden = !on;
  $("lockPin").value = $("lockHint").textContent = "";
  if (!on) return;
  // Nichts von den Accounts im Fenster behalten
  for (const d of document.querySelectorAll("dialog[open]")) d.close();
  state = null;
  notice = $("hint").textContent = "";
  logEntries = [];
  logSig = serverSig = presetSig = favSig = "";
  playtime = null;
  rows.clear();
  heads.clear();
  homes.clear();
  renaming = undoText = "";
  for (const id of ["list", "log", "serverList", "presetList", "toasts", "chips", "editTitle", "askTitle", "askText", "editFolders", "played", "presetAccounts", "presetServer", "folderServer", "folderGame", "folderUse", "playFilter", "playChart", "playTip", "playAccounts", "playGames"]) $(id).replaceChildren();
  for (const id of ["nick", "note", "own", "folderName", "folderPlace", "optionsJob", "search", "presetName", "serverName", "person"]) $(id).value = "";
  person = null;
  setFollow(false);
  $("lockPin").focus();
}

// ---------- Verlauf und Benachrichtigungen ----------
function logText(e) {
  const a = e.Who && state ? state.accounts.find(x => x.id === e.Who) : null;
  return translateLog(e.Text).replace("{name}", () => a ? a.label : T("Ein Account"));
}
let logSig = "";
function renderLog() {
  const sig = JSON.stringify([logEntries.length && logEntries[logEntries.length - 1].T, logEntries.length, state.accounts.map(a => a.label), Math.floor(Date.now() / 60000)]);
  if (sig === logSig) return;
  logSig = sig;
  $("log").replaceChildren(...(logEntries.length ? [...logEntries].reverse().map(e => h("div", { className: e.Kind },
    h("i", { className: "dot" }), h("span", { textContent: logText(e) }), h("time", { textContent: ago(e.T) })))
    : [emptyPane("clock", T("Hier siehst du, was die App gemacht hat."))]));
  $("clearLog").hidden = !logEntries.length;
}
// Sind die Kästen aus, steht der Fehler kurz in der Fußzeile.
let notice = "", noticeBad = false, noticeTimer = 0;
function say(text, bad = false) { // kurz in der Fußzeile
  notice = text;
  noticeBad = bad;
  clearTimeout(noticeTimer);
  noticeTimer = setTimeout(() => { notice = ""; render(); }, 8000);
  render();
}
function toast(text) {
  if (state && !state.settings.notifyApp) return say(text, true);
  const t = h("div", { className: "toast" }, icon("warn"), h("span", { textContent: text }), iconBtn("close", T("Schließen"), "small", "", () => t.remove()));
  $("toasts").append(t);
  while ($("toasts").children.length > 3) $("toasts").firstChild.remove();
  setTimeout(() => t.remove(), 8000);
}

// ---------- Dialoge ----------
function ask(title, text, buttons, opt = {}) {
  $("ask").dataset.kind = opt.kind || "";
  $("askCheckRow").hidden = !opt.check;
  $("askCheck").checked = false;
  $("askCheckText").textContent = opt.checkText || T("Nicht mehr fragen");
  $("askTitle").textContent = title;
  $("askText").textContent = text;
  $("askActions").replaceChildren(h("button", { className: "btn", textContent: opt.cancel || T("Abbrechen"), onclick: () => $("ask").close() }),
    ...buttons.map(([t, cls, fn]) => h("button", { className: "btn " + cls, textContent: t, onclick: () => { $("ask").close(); fn(); } })));
  if (!$("ask").open) $("ask").showModal();
}
function toggleMulti() {
  const s = state.settings;
  if (s.multi) return set("multi", false);
  if (s.skipAsk) return set("multi", true);
  ask(T("Multi-Roblox einschalten?"), T("Damit laufen mehrere Accounts gleichzeitig.") +
    (state.multi.running ? T(" Gerade läuft schon Roblox. Aktiv wird es erst, wenn du das einmal schließt.") : ""),
    [[T("Ja, einschalten"), "primary", () => { if ($("askCheck").checked) set("skipAsk", true); set("multi", true); }]], { check: true });
}
function askStartup() {
  ask(T("Roblox läuft schon"), T("Schließ bitte einmal alle Roblox-Fenster, damit alles über den Account Manager läuft. Nur so erkennt er, welcher Account gerade spielt. Laufende Spiele werden dabei beendet."),
    [[T("Alle schließen"), "primary", () => send("closeAll")]], { kind: "startup", cancel: T("Später") });
}
function askRemove(a) {
  ask(T("{0} entfernen?", a.label), T("Der gespeicherte Login wird gelöscht. Dein Roblox-Account selbst bleibt bestehen."),
    [[T("Entfernen"), "danger", () => send("remove", { id: a.id })]]);
}
let editColor = "", editIds = [], editMoves = {}, ownTouched = false; // editMoves: Ordner -> soll drin sein oder nicht
function renderEditFolders() {
  $("editFolderBox").hidden = !state.folders.length;
  $("editFolders").replaceChildren(...state.folders.map(f => {
    const on = f.id in editMoves ? editMoves[f.id] : editIds.every(i => f.accounts.includes(i));
    const b = h("button", { className: "chip" + (on ? " on" : ""), textContent: f.name, onclick: () => { editMoves[f.id] = !on; renderEditFolders(); } });
    b.setAttribute("aria-pressed", on);
    return b;
  }));
}
const same = (list, key) => list.every(x => x[key] === list[0][key]) ? list[0][key] : null;
// Mehrere Accounts auf einmal. Was man nicht anfasst, bleibt bei jedem, wie es war.
function openEditMany(ids) {
  const list = state.accounts.filter(a => ids.includes(a.id));
  editIds = ids;
  editMoves = {};
  ownTouched = false;
  editColor = null;
  $("edit").classList.add("many");
  $("editTitle").textContent = T("{0} bearbeiten", plural(ids.length));
  const colors = color => { editColor = color; $("editColors").replaceChildren(...markButtons(color, colors)); };
  $("editColors").replaceChildren(...markButtons(same(list, "color"), colors));
  const own = same(list, "own");
  $("own").value = own || "";
  $("ownName").textContent = own === null ? T("Gerade verschieden. Leer lassen ändert nichts.") : own ? list[0].ownName : "";
  renderEditFolders();
  $("edit").showModal();
}
function openEdit(row) {
  const a = state.accounts.find(x => x.id === row.id);
  editId = a.id;
  editIds = [a.id];
  editMoves = {};
  $("edit").classList.remove("many");
  $("played").replaceChildren(...[[T("Heute gespielt"), a.today], [T("Diese Woche gespielt"), a.week], [T("Insgesamt gespielt"), a.total]].map(([t, min]) => h("div", {}, h("span", { textContent: t }), h("b", { textContent: span(min) }))));
  $("editTitle").textContent = a.label;
  $("nick").value = a.nick;
  $("note").value = a.note;
  const colors = color => { editColor = color; $("editColors").replaceChildren(...markButtons(color, colors)); };
  colors(a.color);

  $("own").value = a.own || "";
  $("ownName").textContent = a.ownName;
  $("hideName").checked = a.hideName;
  $("relogin").disabled = $("removeAccount").disabled = state.busy || live(a);
  renderEditFolders();
  $("edit").showModal();
  $("nick").select();
}
function saveEdit() {
  const moves = { add: Object.keys(editMoves).filter(k => editMoves[k]), remove: Object.keys(editMoves).filter(k => !editMoves[k]) };
  if ($("edit").classList.contains("many")) send("editMany", { ids: editIds, color: editColor, own: ownTouched ? $("own").value : null, ...moves });
  else send("edit", { id: editId, nick: $("nick").value, note: $("note").value, color: editColor, hideName: $("hideName").checked, own: $("own").value, ...moves });
  $("edit").close();
}
function saveServer() {
  send("renameServer", { id: serverId, name: $("serverName").value });
  $("server").close();
}

// ---------- Startoptionen ----------
function openOptions() {
  const o = state.settings.options;
  $("optionsPick").replaceChildren(...Object.entries(PICKS).map(([k, t]) => h("option", { value: k, textContent: t })));
  $("optionsPick").value = o.pick;
  $("optionsJob").value = o.job;
  $("optionsStop").replaceChildren(...stopTimes(o.stopAfter));
  $("optionsStop").value = o.stopAfter;
  $("optionsHint").textContent = "";
  optionFields();
  $("options").showModal();
}
function optionFields() { $("optionsJobBox").hidden = $("optionsPick").value !== "id"; }
function saveOptions() {
  const pick = $("optionsPick").value, job = $("optionsJob").value.trim();
  if (pick === "id" && !/[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}/i.test(job)) { $("optionsHint").textContent = T("Das ist keine Server-ID. Kopieren kannst du sie per Rechtsklick auf einen laufenden Account."); return; }
  send("options", { pick, job, stopAfter: +$("optionsStop").value });
  $("options").close();
}

// ---------- Starten ----------
// Schätzt, ob der freie Arbeitsspeicher für die neuen Accounts reicht, und fragt sonst nach
function checkRam(ids, freed, go) {
  const now = state.accounts.filter(a => live(a) && a.ram > 300).map(a => a.ram), each = now.length ? Math.max(...now) : 1300;
  const n = ids.filter(id => state.accounts.some(a => a.id === id && (freed || !live(a)))).length, free = state.free + (freed ? state.multi.ram : 0);
  if (state.settings.skipRam || !state.free || n * each <= free) return go();
  ask(T("Der Arbeitsspeicher wird knapp"), T("Frei sind gerade {0}, für {1} braucht Roblox ungefähr {2}. Dein PC kann dabei langsam werden.", gb(free), plural(n), gb(n * each)),
    [[T("Trotzdem starten"), "primary", () => { if ($("askCheck").checked) set("skipRam", true); go(); }]], { check: true, kind: "ram" });
}
// force: alle ins angegebene Spiel, auch wenn ein Account ein eigenes hat. cmd: eigener Befehl, der kein Spiel braucht
function start(ids, server = "", place = $("place").value.trim(), force = false, preset = "", who = null, cmd = "", box = null) {
  const s = state.settings, m = state.multi, from = server || force || preset || who || cmd ? [] : ids.map(id => box ? box.id : homeOf(id));
  // Wer weder ein eigenes Spiel noch einen Ordner mit Spiel hat, braucht das rechts gewählte
  const open = !who && !cmd && !server && ids.filter((id, i) => { const a = byId(id), f = state.folders.find(x => x.id === from[i]); return a && !a.own && !(f && (f.place || serverOf(f))); });
  if (open && open.length && !place) {
    $("place").parentElement.classList.add("bad");
    $("place").focus();
    return;
  }
  if (open && open.length && searches(place)) { openMenu(true); return toast(T("Wähl zuerst ein Spiel aus der Liste.")); }
  const go = mode => checkRam(ids, mode === "close" || mode === "enableClose" || !s.multi && !mode, () => cmd ? send(cmd, { ids, mode }) : who ? send("follow", { ids, user: who.id, name: who.name, mode }) : send("start", { ids, place, server, force, mode, preset, homes: from, whole: !!box }));
  if (!s.multi && ids.length > 1)
    return ask(T("Multi-Roblox ist aus"), T("Ohne Multi-Roblox kann nur ein Account gleichzeitig laufen.") +
      (m.running ? T(" Zum Einschalten wird auch das offene Roblox geschlossen.") : ""),
      [[m.running ? T("Einschalten, Roblox schließen und starten") : T("Einschalten und starten"), "primary", () => go(m.running ? "enableClose" : "enable")]]);
  // Mit Multi aus gilt: ein zweiter Account verdrängt den ersten, und nachträglich einschalten geht nur mit Neustart.
  const others = state.accounts.filter(a => live(a) && !ids.includes(a.id));
  if (!s.multi && m.running)
    return ask(T("Multi-Roblox ist aus"), (others.length ? T("{0} läuft schon und würde dabei beendet.", others[0].label) : T("Roblox läuft schon und würde dabei beendet.")) +
      T(" Sollen beide laufen, muss Multi-Roblox an sein. Dafür wird das offene Roblox einmal geschlossen."),
      [[T("Nur diesen starten"), "", () => go("")], [T("Einschalten, Roblox schließen und starten"), "primary", () => go("enableClose")]]);
  if (!s.multi && !s.skipStartHint && state.accounts.length > 1) {
    const pick = mode => () => { if ($("askCheck").checked) set("skipStartHint", true); go(mode); };
    return ask(T("Willst du gleich mehrere Accounts spielen?"), T("Dann schalte Multi-Roblox jetzt ein. Nachträglich geht es nur, wenn du Roblox noch einmal schließt."),
      [[T("Nur diesen starten"), "", pick("")], [T("Mit Multi-Roblox starten"), "primary", pick("enable")]], { check: true });
  }
  if (s.multi && !m.active)
    return ask(T("Roblox läuft schon"), T("Damit Multi-Roblox funktioniert, muss das offene Roblox einmal geschlossen werden."),
      [[T("Roblox schließen und starten"), "primary", () => go("close")]]);
  go("");
}

// Startet, was rechts eingestellt ist. Laufende Accounts bleiben dabei in Ruhe.
function startHere(ids) {
  if (state.multi.active) ids = ids.filter(id => { const a = state.accounts.find(x => x.id === id); return !live(a) && !pending(a); });
  if (!ids.length) return;
  if (!follow) return start(ids);
  if (!person || person.result !== "ok") {
    $("personField").classList.add("bad");
    $("person").focus();
    return;
  }
  localStorage.setItem("person", person.name);
  start(ids, "", "", false, "", person);
}

// ---------- Ereignisse ----------
function tabs(buttons, pages) {
  buttons.forEach((b, i) => b.onclick = () => buttons.forEach((x, j) => { x.setAttribute("aria-selected", i === j); pages[j].hidden = i !== j; }));
}
tabs([$("tabPresets"), $("tabServers"), $("tabLog")], [$("presets"), $("servers"), $("logPane")]);
const pageTabs = [...document.querySelectorAll("[data-page]")];
tabs(pageTabs, pageTabs.map(b => $(b.dataset.page)));
buildColors();
for (const key in PARTS) buildParts(key, PARTS[key]);
tabs([...document.querySelectorAll("#partTabs [role=tab]")], Object.keys(PARTS).map(key => $(key)));
// Nach dem Sprachwechsel lädt die Seite neu, die Einstellungen bleiben dabei offen.
const reopen = sessionStorage.getItem("reopen");
sessionStorage.removeItem("reopen");

$("search").oninput = render;
$("favView").onclick = () => set("favList", !state.settings.favList);
$("favGames").onwheel = e => { if (!state.settings.favList) $("favGames").scrollLeft += e.deltaY; }; // Kacheln mit dem Mausrad schieben
$("all").onchange = e => { for (const a of visible()) e.target.checked ? selected.add(a.id) : selected.delete(a.id); render(); };
$("sort").onchange = e => set("sort", e.target.value);
$("startGroup").onclick = () => startHere(visible().map(a => a.id));
$("toGame").onclick = () => setFollow(false);
$("toPerson").onclick = () => { setFollow(true); $("person").focus(); };
$("person").oninput = e => setPerson(e.target.value);
$("person").onkeydown = e => { if (e.key === "Enter" && person && !$("start").disabled && $("start").dataset.mode === "start") $("start").click(); };
$("clearPerson").onclick = () => { setPerson(""); $("person").focus(); };
$("place").oninput = e => { openMenu(false); setPlace(e.target.value); };
$("place").onclick = () => openMenu(true);
$("place").onkeydown = e => { if (e.key === "Enter" && !$("menu").hidden && searches($("place").value.trim())) { const first = $("menu").querySelector(".pick"); if (first) first.click(); } else if (e.key === "Enter" && !$("start").disabled && $("start").dataset.mode === "start") $("start").click(); };
$("openMenu").onclick = () => openMenu($("menu").hidden);
$("clearPlace").onclick = () => { setPlace(""); $("place").focus(); };
$("start").onclick = () => $("start").dataset.mode === "cancel" ? send("cancel", { ids: state.accounts.filter(a => selected.has(a.id) && pending(a)).map(a => a.id) }) : startHere(visible().concat(state.accounts.filter(a => !visible().includes(a))).filter(a => selected.has(a.id)).map(a => a.id));
$("startMenu").onclick = () => startMenu(visible().concat(state.accounts).filter((a, i, all) => selected.has(a.id) && all.indexOf(a) === i).map(a => a.id));
$("stop").onclick = () => send("stop", { ids: [...selected] });
$("tile").onclick = () => send("tile", { layout: state.settings.layout, monitor: state.settings.monitor });
$("tileMore").onclick = openLayouts;
for (const b of document.querySelectorAll("[data-layout]")) b.onclick = () => arrange(b.dataset.layout);
$("pinGame").onclick = () => send("favoritePlace", { id: game.id, name: game.name });
$("startMore").onclick = openOptions;
$("optionsPick").onchange = optionFields;
$("saveOptions").onclick = saveOptions;
$("resetOptions").onclick = () => { send("options", { pick: "", job: "", stopAfter: 0 }); $("options").close(); };
$("undo").onclick = undo;
$("saveFolder").onclick = saveFolder;
$("folderServer").onchange = folderFields;
$("folderPlace").oninput = () => $("folderGame").textContent = "";
$("folderUse").onclick = () => { $("folderPlace").value = game.id; $("folderGame").textContent = game.name; $("folderUse").hidden = true; };
for (const id of ["folderName", "folderPlace"]) $(id).onkeydown = e => { if (e.key === "Enter") saveFolder(); };
$("removeFolder").onclick = () => { $("folder").close(); removeFolder(folderId); };
document.querySelector(".accounts").addEventListener("contextmenu", openFreeCtx);
// Loslassen auf einer freien Stelle nimmt den Account aus seinem Ordner
$("list").ondragover = e => { if (dragId && dragFrom) { e.preventDefault(); e.dataTransfer.dropEffect = "move"; } };
$("list").ondrop = e => { e.preventDefault(); if (dragId && dragFrom) drop(e, ""); };
$("openPlay").onclick = openPlay;
$("openHelp").onclick = () => openHelp("start");
for (const b of document.querySelectorAll(".facts button")) b.onclick = openPlay;
$("playFilter").onchange = renderPlay;
$("playTable").onclick = () => { playAsTable = !playAsTable; renderPlay(); };
$("update").onclick = openUpdate;
$("checkUpdate").onclick = () => { $("updateNote").textContent = T("Suche …"); send("checkUpdate"); };
$("checkLogins").onclick = () => send("checkLogins");
$("closeIdle").onclick = () => send("closeIdle");
for (const b of document.querySelectorAll("[data-range]")) b.onclick = () => send("playtime", { range: playRange = +b.dataset.range });
document.addEventListener("mousedown", e => { if (!e.target.closest("#ctx")) closeCtx(); });
window.addEventListener("resize", closeCtx);
$("list").addEventListener("scroll", closeCtx);
// Kürzel gelten nur in der Hauptansicht, nicht in Dialogen
document.addEventListener("keydown", e => {
  if (!state) return;
  const key = e.key.toLowerCase(), ctrl = e.ctrlKey && !e.altKey && !e.shiftKey;
  if (!$("ctx").hidden) {
    const all = [...$("ctx").querySelectorAll("button:enabled")], step = { arrowdown: 1, arrowup: -1, tab: e.shiftKey ? -1 : 1 }[key];
    if (key === "escape") closeCtx();
    else if (step) all[(all.indexOf(document.activeElement) + step + all.length) % all.length].focus();
    else return;
    return e.preventDefault();
  }
  if (document.querySelector("dialog[open]")) return;
  if (ctrl && key === "f") { e.preventDefault(); $("search").focus(); $("search").select(); return; }
  if (e.target === $("search") && key === "escape") { $("search").value = ""; $("search").blur(); return render(); }
  if (e.target.closest("input:not([type=checkbox]), select")) return;
  if (ctrl && key === "a") { e.preventDefault(); selectAll(); }
  else if (ctrl && key === "z") { e.preventDefault(); undo(); }
  else if (key === "f2" && selected.size === 1) { e.preventDefault(); const id = [...selected][0]; if (!rename((filed() ? homeOf(id) : "") + ":" + id)) openEdit(byId(id)); }
  else if (key === "escape" && selected.size) { selected.clear(); render(); }
  else if (key === "enter" && !e.repeat && !e.target.closest("button") && !$("start").disabled && $("start").dataset.mode === "start") $("start").click();
});
$("allParts").onclick = () => set("hidden", []);
for (const e of document.querySelectorAll("[data-lang]")) e.onclick = () => { if (e.dataset.lang !== state.settings.language) { sessionStorage.setItem("reopen", "p-app"); set("language", e.dataset.lang); } };
for (const e of document.querySelectorAll("[data-bg]")) e.onclick = () => e.dataset.bg === "image" && !state.image ? send("pickImage") : set("background", e.dataset.bg);
$("pickImage").onclick = () => send("pickImage");
$("dim").oninput = e => document.documentElement.style.setProperty("--dim", e.target.value + "%");
$("dim").onchange = e => { set("dim", +e.target.value); e.target.blur(); };
$("presetAt").oninput = renderPresetPicks;
$("pill").onclick = toggleMulti;
$("openSettings").onclick = () => $("settings").showModal();
for (const e of document.querySelectorAll("[data-set]")) e.onchange = () => set(e.dataset.set, e.checked !== ("invert" in e.dataset));
for (const e of document.querySelectorAll("[data-theme-set]")) e.onclick = () => set("theme", e.dataset.themeSet);
$("delay").onchange = e => { const v = Math.min(120, Math.max(2, Math.round(+e.target.value) || 4)); e.target.value = v; set("delay", v); };
$("closeAll").onclick = () => ask(T("Alle Roblox-Fenster schließen?"), T("Alle laufenden Spiele werden sofort beendet. Roblox Studio bleibt offen."),
  [[T("Alle schließen"), "danger", () => send("closeAll")]]);
$("own").oninput = () => { ownTouched = true; $("ownName").textContent = ""; };
$("saveEdit").onclick = saveEdit;
for (const id of ["nick", "note", "own"]) $(id).onkeydown = e => { if (e.key === "Enter") saveEdit(); };
$("removeAccount").onclick = () => { $("edit").close(); askRemove(state.accounts.find(a => a.id === editId)); };
$("relogin").onclick = () => { $("edit").close(); send("relogin", { id: editId }); };
function addServer() { const v = $("serverLink").value.trim(); if (v) { send("addServer", { link: v }); $("serverLink").value = ""; } }
$("addServer").onclick = addServer;
$("serverLink").onkeydown = e => { if (e.key === "Enter") addServer(); };
$("saveServer").onclick = saveServer;
$("serverName").onkeydown = e => { if (e.key === "Enter") saveServer(); };
$("checkServer").onclick = () => { saveServer(); send("checkServer", { id: serverId }); };
$("removeServer").onclick = () => { $("server").close(); ask(T("Privatserver löschen?"), T("Nur der gespeicherte Link wird gelöscht."), [[T("Löschen"), "danger", () => send("removeServer", { id: serverId })]]); };
$("newPreset").onclick = () => openPreset(null);
$("presetServer").onchange = renderPresetPicks;
$("savePreset").onclick = savePreset;
for (const id of ["presetName", "presetPlace"]) $(id).onkeydown = e => { if (e.key === "Enter") savePreset(); };
$("removePreset").onclick = () => { $("preset").close(); ask(T("Start-Profil löschen?"), T("Die Accounts selbst bleiben erhalten."), [[T("Löschen"), "danger", () => send("removePreset", { id: presetId })]]); };
$("pinButton").onclick = openPin;
$("pinForm").onsubmit = savePin;
$("lockNow").onclick = () => send("lock");
$("lockForm").onsubmit = e => { e.preventDefault(); send("unlock", { pin: $("lockPin").value }); };
$("backup").onclick = () => send("backup");
$("restore").onclick = () => send("restore");
$("clearLog").onclick = () => send("clearLog");
document.addEventListener("mousedown", e => { if (!e.target.closest(".picker")) openMenu(false); });
document.querySelector(".picker").onkeydown = e => { if (e.key === "Escape") openMenu(false); };
for (const b of document.querySelectorAll("[data-close]")) b.onclick = () => b.closest("dialog").close();
for (const d of document.querySelectorAll("dialog")) d.onmousedown = e => {
  const r = d.getBoundingClientRect();
  if (e.target === d && (e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom)) d.close();
};
window.onblur = () => document.documentElement.classList.add("idle");
window.onfocus = () => document.documentElement.classList.remove("idle");

chrome.webview.addEventListener("message", e => {
  const m = e.data;
  if (m.type === "locked") {
    showLock(true);
    applyDesign(m.theme, m.accent);
    finishBoot();
  } else if (m.type === "wrongPin") {
    $("lockHint").textContent = m.wait ? T("Zu viele Versuche. Warte {0} Sekunden.", m.wait) : T("Die PIN stimmt nicht.");
    $("lockPin").select();
  } else if (m.type === "state") {
    showLock(false);
    const added = state ? m.accounts.filter(a => !state.accounts.some(b => b.id === a.id)) : [];
    if (added.length) { selected.clear(); for (const a of added) selected.add(a.id); }
    state = m;
    render();
    finishBoot();
    if (!greeted && reopen) { $("settings").showModal(); document.querySelector(`[data-page=${reopen}]`).click(); }
    else if (!greeted && m.settings.startupCheck && m.multi.running && !m.accounts.some(live)) askStartup();
    greeted = true;
    offerUpdate();
    showNews();
  } else if (m.type === "updateChecked") {
    $("updateNote").textContent = m.result === "none" ? T("Du hast die neueste Version.") : m.result === "offline" ? T("GitHub ist gerade nicht erreichbar.") : "";
    if (m.result === "found" && state && state.update) { $("settings").close(); openUpdate(); }
  } else if (m.type === "fromTray") {
    const p = state && state.presets.find(x => x.id === m.id);

    if (p) startPreset(p); else if (state && state.round.ids.length) startRound();
  } else if (m.type === "newFolder") {
    if (state) { $("search").value = filter = ""; rename("F" + m.id); }
  } else if (m.type === "undo") {
    showUndo(m.what === "deleted" ? T("Ordner „{0}“ gelöscht.", m.name) : m.what === "moved" ? T("{0} nach „{1}“ verschoben.", plural(m.count), m.name)
      : m.what === "copied" ? T("{0} auch in „{1}“ gelegt.", plural(m.count), m.name) : T("{0} aus dem Ordner genommen.", plural(m.count)));
  } else if (m.type === "game") {
    if (m.text === $("place").value.trim()) showGame(m);
  } else if (m.type === "person") {
    if (m.text === personText()) { person = m; paintTarget(); }
  } else if (m.type === "search") {
    hits = m;
    if (state) renderMenu();
  } else if (m.type === "playtime") {
    playtime = m;
    if (state) renderPlay();
  } else if (m.type === "log") {
    logEntries = (m.reset ? m.entries : [...logEntries, ...m.entries]).slice(-200);
    if (state) renderLog();
    if (!m.reset) for (const x of m.entries) if (x.Kind === "err") toast(logText(x));
  }
});
setInterval(render, 60000);
showGame(null);
send("ready");
