"use strict";
// Übersetzung: links Deutsch (so steht es im Code), rechts Englisch. {0}, {1} sind Platzhalter.
// Fehlt ein Eintrag, erscheint der deutsche Text.
const EN = {
  "Menü": "Menu", "Öffnet Roblox im Hauptmenü, ohne ein Spiel zu starten": "Opens Roblox in the main menu without starting a game", "Ins Hauptmenü starten": "Start in main menu",
  // Neu in 1.14
  "Letzte Runde": "Last round", "Startet dieselben Accounts nochmal, steht über den Profilen.": "Starts the same accounts again, shown above the presets.", "Dieselben Accounts nochmal starten": "Start the same accounts again",
  "Keine Farbe": "No color", "Gelb": "Yellow", "Starten": "Start", "Fenster nach vorn holen": "Bring window to front", "Username kopieren": "Copy username", "Notiz": "Note", "Farbe": "Color", "z. B. Trading, nicht verkaufen": "e.g. trading, don't sell",
  "Update wird geladen …": "Downloading update …", "Update, sobald Roblox zu ist": "Updates once Roblox is closed", "Version {0} ist da": "Version {0} is here", "Jetzt aktualisieren": "Update now", "Seite öffnen": "Open page", "Künftig automatisch aktualisieren": "Update automatically from now on",
  "Die App lädt das Update herunter und startet danach kurz neu. Deine Accounts bleiben erhalten.": "The app downloads the update and then restarts briefly. Your accounts are kept.", "Lade die neue Version von der Seite und ersetz damit die alte Datei.": "Download the new version from the page and replace the old file with it.",
  "Jetzt nach Updates suchen": "Check for updates now", "Du hast die neueste Version.": "You have the latest version.", "GitHub ist gerade nicht erreichbar.": "GitHub can't be reached right now.",
  "Automatisch aktualisieren": "Update automatically", "Beim Öffnen oder versteckt im Infobereich. Solange Roblox läuft, wartet die App damit.": "When opening, or while hidden in the tray. The app waits as long as Roblox is running.",
  "Roblox beim Beenden schließen": "Close Roblox when quitting", "Gilt nur, wenn du die App ganz beendest. Läuft noch ein Spiel, fragt sie vorher.": "Only when you quit the app completely. It asks first if a game is still running.",
  "Neue Version": "New version", "Windows-Hinweis, wenn es ein Update gibt und die App versteckt ist.": "Windows notification when there is an update and the app is hidden.",
  "Logins prüfen": "Check logins", "Schaut bei allen Accounts nach, wer sich neu einloggen muss.": "Checks which accounts have to log in again.", "Prüfen": "Check", "Prüfe {0} …": "Checking {0} …",
  "Roblox im Hintergrund": "Roblox in the background", "Aufräumen": "Clean up", "{0} ohne Fenster, braucht aber weiter Arbeitsspeicher.": "{0} without a window, still using memory.", "Gerade hängt nichts im Hintergrund.": "Nothing is stuck in the background right now.",
  "Bei wenig RAM warnen": "Warn when RAM is low", "Fragt vor dem Start nach, wenn der freie Arbeitsspeicher wahrscheinlich nicht reicht.": "Asks before starting when free memory probably isn't enough.",
  "Der Arbeitsspeicher wird knapp": "Memory is running low", "Frei sind gerade {0}, für {1} braucht Roblox ungefähr {2}. Dein PC kann dabei langsam werden.": "{0} is free right now, and Roblox needs about {2} for {1}. Your PC may slow down.", "Trotzdem starten": "Start anyway",
  "Zeitraum": "Period", "7 Tage": "7 days", "30 Tage": "30 days", "Jahr": "Year", "Monat": "Month", "In diesem Zeitraum hat hier niemand gespielt.": "Nobody played here in this period.",
  "Tastenkürzel": "Shortcuts", "Damit geht es schneller. Ein Rechtsklick auf einen Account zeigt außerdem alles, was du mit ihm machen kannst.": "These speed things up. Right-clicking an account also shows everything you can do with it.",
  "Strg + A wählt alle sichtbaren Accounts aus.": "Ctrl + A selects all visible accounts.", "Enter startet die ausgewählten Accounts.": "Enter starts the selected accounts.", "Strg + F springt in die Suche.": "Ctrl + F jumps to the search.", "Esc hebt die Auswahl auf.": "Esc clears the selection.",
  "Ein Rechtsklick auf das Symbol unten rechts startet Profile, ohne die App zu öffnen.": "Right-clicking the tray icon starts presets without opening the app.",
  // Neu in 1.16
  "Name": "Name",
  "Ordner": "Folders", "Neuer Ordner": "New folder", "Account hinzufügen": "Add account", "Alle Ordner zuklappen": "Collapse all folders", "Alle Ordner aufklappen": "Expand all folders", "Rückgängig": "Undo", "Strg + Z": "Ctrl + Z",
  "Kleine Schilder": "Small labels", "Eigenes Spiel und weitere Ordner eines Accounts.": "An account's own game and other folders.", "Eigenes Spiel: {0}": "Own game: {0}", "Auch in: {0}": "Also in: {0}",
  "Ziehen zum Sortieren oder in einen Ordner. Mit Strg bleibt er auch im alten.": "Drag to sort or into a folder. Hold Ctrl to keep it in the old one too.", "Zieh Accounts hierher, oder Rechtsklick auf einen Account und „Ordner“.": "Drag accounts here, or right-click an account and pick “Folders”.",
  "Aufklappen": "Expand", "Zuklappen": "Collapse", "{0} von {1} laufen": "{0} of {1} running", "Alle in „{0}“ starten": "Start all in “{0}”", "Alle im Ordner starten": "Start all in this folder", "Ordner bearbeiten": "Edit folder",
  "Einer läuft schon und bleibt, wie er ist.": "One is already running and stays as it is.", "{0} laufen schon und bleiben, wie sie sind.": "{0} are already running and stay as they are.",
  "Roblox entscheidet": "Roblox decides", "Möglichst leerer Server": "Emptiest server possible", "Alle auf denselben, möglichst leeren Server": "Everyone on the same, emptiest server", "Jeder auf einen anderen Server": "Everyone on a different server", "Bestimmter Server": "Specific server",
  "„{0}“ nehmen": "Use “{0}”", "Umbenennen": "Rename", "Ordner löschen, Accounts bleiben": "Delete folder, keep accounts", "In neuen Ordner legen": "Put in a new folder", "Server wechseln": "Switch server", "Server-ID kopieren": "Copy server ID",
  "Spiel (leer = das rechts gewählte)": "Game (empty = the one picked on the right)", "Serverwahl": "Server choice", "Server-ID": "Server ID", "Server-ID einfügen": "Paste server ID", "Zurücksetzen": "Reset", "Startoptionen": "Start options",
  "Kleines Zahnrad neben dem Startknopf, z. B. für leere Server.": "Small gear next to the start button, e.g. for empty servers.", "Das ist keine Server-ID. Kopieren kannst du sie per Rechtsklick auf einen laufenden Account.": "That's not a server ID. You can copy one by right-clicking a running account.",
  "Startet in „{0}“.": "Starts in “{0}”.", "Server: {0}": "Server: {0}", "Update ansehen": "View update", "{0} bearbeiten": "Edit {0}", "Gerade verschieden. Leer lassen ändert nichts.": "Different right now. Leaving it empty changes nothing.",
  "Ordner „{0}“ gelöscht.": "Folder “{0}” deleted.", "{0} nach „{1}“ verschoben.": "Moved {0} to “{1}”.", "{0} auch in „{1}“ gelegt.": "Added {0} to “{1}” too.", "{0} aus dem Ordner genommen.": "Took {0} out of the folder.",
  "Neu in Version {0}": "New in version {0}", "Alles klar": "Got it", "Ordner: Rechtsklick auf eine freie Stelle in der Accountliste. Deine Gruppen sind jetzt Ordner.": "Folders: right-click an empty spot in the account list. Your groups are now folders.",
  "Ein Ordner kann ein eigenes Spiel oder einen Privatserver haben und startet mit einem Klick.": "A folder can have its own game or private server and starts with one click.", "Startoptionen, zum Beispiel möglichst leere Server: einschalten unter Einstellungen, Anpassen, Rechte Seite.": "Start options, for example the emptiest servers: turn them on in Settings, Customize, Right side.", "Die Mini-Ansicht gibt es nicht mehr.": "The mini view is gone.",
  "Damit sortierst du deine Accounts und startest sie zusammen.": "Use them to sort your accounts and start them together.", "Rechtsklick auf eine freie Stelle in der Liste, dann „Neuer Ordner“.": "Right-click an empty spot in the list, then “New folder”.",
  "Zieh Accounts am Griff links hinein. Mit gedrückter Strg-Taste liegt ein Account in mehreren Ordnern.": "Drag accounts in by the handle on the left. Hold Ctrl to have an account in several folders.",
  "Der Stift am Ordner legt ein Spiel oder einen Privatserver fest. Ein Lieblingsspiel kannst du auch einfach auf den Ordner ziehen.": "The folder's pencil sets a game or private server. You can also drag a favorite game onto the folder.", "Play am Ordner startet alle, die noch nicht laufen.": "Play on the folder starts everyone who isn't running yet.",
  "Startest du nur einen Account, gilt zuerst sein eigenes Spiel, dann das vom Ordner und sonst das rechts gewählte.": "When you start a single account, its own game comes first, then the folder's, otherwise the one picked on the right.",
  "Stellst du über den Stift beim Account ein.": "Set it with the pencil on the account.", "Der Account startet dann immer dort, egal was rechts gewählt ist.": "The account then always starts there, no matter what is picked on the right.", "Startest du einen ganzen Ordner mit eigenem Spiel, gilt das Spiel vom Ordner.": "If you start a whole folder that has its own game, the folder's game counts.",
  "Das kleine Zahnrad neben dem Startknopf. Es leuchtet, solange etwas eingestellt ist.": "The small gear next to the start button. It lights up while something is set.", "Einschalten unter Einstellungen, Anpassen, Rechte Seite.": "Turn it on in Settings, Customize, Right side.",
  "Die Serverwahl gilt für öffentliche Server. Findet die App keinen passenden, entscheidet Roblox.": "The server choice applies to public servers. If the app finds no match, Roblox decides.", "Mit „Beenden nach“ schließt die App die Fenster nach dieser Zeit.": "With “Close after” the app closes the windows after that time.", "Ordner haben ihre eigenen Startoptionen.": "Folders have their own start options.",
  "F2 benennt den ausgewählten Account um.": "F2 renames the selected account.", "Strg + Z macht die letzte Änderung an Ordnern rückgängig.": "Ctrl + Z undoes the last folder change.", "Nicknames, Ordner, Profile, Server und Design. Logins sind nicht dabei, Privatserver-Links schon.": "Nicknames, folders, presets, servers and design. Logins are not included, private server links are.",
  // Kopf und Accounts
  "Gesperrt": "Locked", "Entsperren": "Unlock", "Sperren": "Lock", "Einstellungen": "Settings", "Suchen": "Search", "Accounts suchen": "Search accounts",
  "Multi-Roblox ein- oder ausschalten": "Turn Multi-Roblox on or off", "Wartet auf den Start": "Waiting to start", "Wird abgebrochen …": "Cancelling …", "Start abbrechen": "Cancel start", "Danach: {0}": "Next: {0}", "Spielzeit": "Playtime", "Mini-Ansicht": "Mini view",
  "Laufen gerade": "Running now", "Heute gespielt": "Played today", "Meldungen": "Alerts", "Benachrichtigungen unten rechts": "Notifications at the bottom right", "Abstürze und Rauswürfe": "Crashes and disconnects",
  "Windows-Hinweis, wenn ein Account rausfliegt und die App versteckt ist.": "Windows notification when an account drops out and the app is hidden.", "Läuft im Hintergrund weiter": "Keeps running in the background", "Windows-Hinweis, wenn du das Fenster mit dem X schließt.": "Windows notification when you close the window with the X.",
  "Fehler als Kasten zeigen": "Show errors as a box", "Ausgeschaltet stehen Fehler nur kurz unten links in der Fußzeile.": "When off, errors only appear briefly in the footer at the bottom left.", "Alles Wichtige findest du auch im Verlauf.": "You can also find everything important in the history.", "RAM von Roblox": "RAM used by Roblox",
  "Alle auswählen": "Select all", "Sortieren": "Sort", "Eigene Reihenfolge": "Custom order", "Nach Name": "By name", "Nach Status": "By status", "Zuletzt verwendet": "Last used",
  "Läuft": "Running", "Startet …": "Starting …", "Login nötig": "Login needed", "Start fehlgeschlagen": "Start failed", "Abgestürzt": "Crashed", "Vom Server getrennt": "Disconnected",
  "Offline": "Offline", "Offline · zuletzt {0}": "Offline · last used {0}", "{0} auswählen": "Select {0}", "Klick holt das Roblox-Fenster nach vorn": "Click to bring the Roblox window to the front",
  "Ziehen zum Sortieren": "Drag to sort", "Eigenes Spiel": "Own game", "Kein Favorit mehr": "Remove from favorites", "Als Favorit markieren": "Mark as favorite",
  "Ton einschalten": "Unmute", "Stummschalten": "Mute", "Ausgewählte Accounts auf diesen Server holen": "Bring selected accounts to this server",
  "Neu verbinden": "Reconnect", "Beenden": "Close", "Nur diesen starten": "Start only this one", "Bearbeiten": "Edit", "heute {0}": "{0} today",
  "Alle": "All", "Favoriten": "Favorites", "Weiteren Account hinzufügen": "Add another account", "Kein Account passt zu deiner Suche.": "No account matches your search.",
  "{0}, {1} ausgewählt": "{0}, {1} selected", "{0} von {1}": "{0} of {1}", "Favoriten starten": "Start favorites", 
  "gerade eben": "just now", "vor {0} Min.": "{0} min ago", "vor {0} Std.": "{0} h ago", "gestern": "yesterday", "vor {0} Tagen": "{0} days ago",
  "{0} Min.": "{0} min", "{0} Std. {1} Min.": "{0} h {1} min", "{0} Std.": "{0} h",
  // Startbildschirm
  "Alle deine Accounts an einem Ort": "All your accounts in one place",
  "Einmal einloggen, danach startest du jeden Account mit einem Klick. Auch mehrere gleichzeitig.": "Log in once, then start any account with one click. Several at a time, too.",
  "Ersten Account hinzufügen": "Add your first account", "Sicherung laden": "Load backup", "1. Einloggen": "1. Log in", "2. Spiel wählen": "2. Pick a game", "3. Loslegen": "3. Go",
  "Ganz normal bei Roblox. Dein Passwort sieht die App nie.": "On Roblox, as usual. The app never sees your password.",
  "Rechts nach dem Namen suchen oder einen Link einfügen.": "Search by name on the right, or paste a link.",
  "Play drücken, oder mehrere Accounts zusammen starten.": "Press play, or start several accounts together.",
  "Deine Farbe": "Your color", "Logo und Symbole ziehen mit.": "Logo and icons follow along.", "Farbe {0}": "Color {0}",
  "Blau": "Blue", "Türkis": "Teal", "Grün": "Green", "Lila": "Purple", "Pink": "Pink", "Rot": "Red", "Orange": "Orange", "Eigene": "Custom",
  // Spiel
  "Spiel suchen, Place-ID oder Link": "Search game, Place ID or link", "Place-ID oder Spiel-Link": "Place ID or game link", "Leeren": "Clear", "Eingabe leeren": "Clear input",
  "Spiele": "Games", "Zuletzt gespielt": "Recently played", "Lieblingsspiele": "Favorite games", "Spiel": "Game", "Aus der Liste nehmen": "Remove from list",
  "Hier landen die Spiele, die du startest.": "Games you start show up here.", "Als Lieblingsspiel anheften": "Pin as favorite game", "Nicht mehr anheften": "Unpin",
  "Suche Spiel …": "Looking up game …", "Suche …": "Searching …", "Treffer": "Results", "Nichts gefunden.": "Nothing found.", "Roblox ist gerade nicht erreichbar.": "Roblox can't be reached right now.",
  "Spiel wählen": "Pick a game", "{0} spielen gerade": "{0} playing now", "Such ein Spiel oder wähl eins aus der Liste.": "Search for a game or pick one from the list.",
  "Wähl ein Spiel aus den Treffern.": "Pick a game from the results.", 
  "Das ist keine Place-ID und kein Spiel-Link.": "That's not a Place ID or game link.", "Zu dieser ID gibt es kein Spiel.": "There is no game with this ID.",
  "Keine Vorschau, Roblox ist nicht erreichbar.": "No preview, Roblox can't be reached.", "Wähl zuerst ein Spiel aus der Liste.": "Pick a game from the list first.",
  "{0} starten": "Start {0}", "{0} beenden": "Close {0}", "Abbrechen": "Cancel", "Accounts auswählen": "Select accounts",
  // Seitenleiste
  "Profile": "Presets", "Server": "Servers", "Verlauf": "History", "Neues Start-Profil": "New preset", "Privatserver-Link einfügen": "Paste private server link",
  "Privatserver-Link": "Private server link", "Privatserver speichern": "Save private server", "Speichern": "Save", "Verlauf leeren": "Clear history",
  "Link gültig": "Link valid", "Link abgelaufen": "Link expired", "Noch nicht geprüft": "Not checked yet", "Ausgewählte Accounts hier starten": "Start selected accounts here",
  "Speicher hier Links zu Privatservern. Mit Play landen alle ausgewählten Accounts auf demselben Server.": "Save private server links here. Play sends all selected accounts to the same server.",
  "Wähl zuerst links die Accounts aus, die auf den Privatserver sollen.": "First select the accounts on the left that should join the private server.",
  "Eigene Spiele": "Own games", "Profil starten": "Start preset", "bis {0}": "until {0}",
  "Speicher Accounts, Spiel und Server als Paket, zum Beispiel „Abend-Farm“. Danach reicht ein Klick auf Play.": "Save accounts, game and server as one preset, for example “Evening farm”. Then one click on play is enough.",
  "Hier siehst du, was die App gemacht hat.": "This shows what the app has done.",
  // Fußzeile
  "{0} wird gestartet …": "Starting {0} …", "Einen Moment …": "One moment …", "Füg deinen ersten Account hinzu.": "Add your first account.",
  "Multi-Roblox wartet, bis alle Roblox-Fenster geschlossen sind.": "Multi-Roblox is waiting for all Roblox windows to close.", "Bereit zum Starten.": "Ready to start.",
  "Wähl Accounts aus oder drück bei einem auf Play.": "Select accounts or press play on one.", "{0} Roblox-Fenster, {1} RAM": "{0} Roblox windows, {1} RAM",
  "Multi-Roblox aktiv": "Multi-Roblox active", "Multi-Roblox wartet": "Multi-Roblox waiting", "Multi-Roblox aus": "Multi-Roblox off",
  "Fenster anordnen": "Arrange windows", "Andere Anordnung": "Other layout", "Alle laufenden Roblox-Fenster verteilen": "Arrange all running Roblox windows",
  "Nebeneinander": "Side by side", "Alle Fenster gleich groß.": "All windows the same size.", "Eins groß": "One big", "Favoriten zuerst, der Rest rechts daneben.": "Favorites first, the rest on the right.",
  "Gestapelt": "Stacked", "Versetzt übereinander.": "Cascaded on top of each other.", "Monitor": "Monitor", "Dort, wo die App ist": "Where the app is", "Monitor {0}": "Monitor {0}",
  // Mini-Ansicht und Spielzeit
  
  "Alle Accounts": "All accounts", "Pro Account": "Per account", "Pro Spiel": "Per game", "Als Tabelle": "As table", "Als Diagramm": "As chart", "Tag": "Day",
  "Wird gezählt, sobald du mit einem Account spielst.": "Counting starts as soon as you play on an account.",
  "{0}: {1}": "{0}: {1}", "Mo": "Mon", "Di": "Tue", "Mi": "Wed", "Do": "Thu", "Fr": "Fri", "Sa": "Sat", "So": "Sun",
  // Einstellungen
  "Schließen": "Close", "Anpassen": "Customize", "Daten": "Data", "Mehrere Accounts gleichzeitig laufen lassen. Ausgeschaltet verhält sich Roblox ganz normal.": "Run several accounts at once. When off, Roblox behaves as usual.",
  "Vor dem Einschalten fragen": "Ask before turning on", "Kurze Nachfrage beim Klick auf den Knopf oben.": "Short question when you click the button at the top.",
  "Pause zwischen Starts": "Pause between starts", "Sekunden zwischen zwei Accounts, wenn du mehrere auf einmal startest.": "Seconds between two accounts when you start several at once.", "Pause in Sekunden": "Pause in seconds",
  "Automatisch neu verbinden": "Reconnect automatically", "Nach einem Absturz oder Rauswurf, höchstens dreimal in 10 Minuten.": "After a crash or kick, at most three times in 10 minutes.",
  "Ton nur im aktiven Fenster": "Sound only in the active window", "Alle anderen gestarteten Accounts sind solange stumm.": "All other started accounts are muted meanwhile.",
  "Sparmodus": "Power saver", "Fenster, die du gerade nicht benutzt, bekommen weniger Leistung. Der PC bleibt kühler, sie können aber ruckeln.": "Windows you aren't using get less power. Your PC stays cooler, but they may stutter.",
  "Roblox-Fenster": "Roblox windows", "Alle schließen": "Close all", "{0} Fenster läuft gerade.": "{0} window is running.", "{0} Fenster laufen gerade.": "{0} windows are running.", "Gerade läuft keins.": "None running.",
  "Accountliste": "Account list", "Rechte Seite": "Right side", "Allgemein": "General", "Gruppen": "Groups", "RAM": "RAM", "Alles einschalten": "Turn everything on",
  "Kompakte Liste": "Compact list", "Kleinere Zeilen, mehr Accounts auf einen Blick.": "Smaller rows, more accounts at a glance.",
  "Usernames ausblenden": "Hide usernames", "Zeigt nur Nicknames, sonst „Account 1“.": "Shows nicknames only, otherwise “Account 1”.",
  "Profilbilder anzeigen": "Show profile pictures", "Ausgeschaltet rücken die Namen nach links.": "When off, the names move to the left.", "Doppelklick holt das Roblox-Fenster nach vorn": "Double-click to bring the Roblox window to the front", "Als Kacheln zeigen": "Show as tiles", "Als Liste zeigen": "Show as list", "Unter der Spielauswahl, als Kacheln oder Liste.": "Below the game selection, as tiles or a list.",
  "Übersicht oben": "Overview at the top", "Laufende Accounts, Spielzeit und RAM.": "Running accounts, playtime and RAM.", "Spielbild": "Game picture", "Das große Bild über der Spielauswahl.": "The large picture above the game picker.",
  "Start-Profile": "Presets", "Der Tab mit deinen Paketen.": "The tab with your saved sets.", "Privatserver": "Private servers", "Der Tab mit gespeicherten Links.": "The tab with saved links.",
  "Der Tab mit den letzten Ereignissen.": "The tab with recent events.", 
   "Wie lange ein laufender Account heute schon spielt.": "How long a running account has played today.", "Steht bei laufenden Accounts.": "Shown on running accounts.",
  "Fußzeile": "Footer", "Hinweise, RAM und „Fenster anordnen“.": "Hints, RAM and “Arrange windows”.",
  "Spielesuche": "Game search", "Spiele nach Namen suchen. Sonst gehen nur Place-ID und Link.": "Search games by name. Otherwise only Place ID and link work.",
  "Zeitplan": "Schedule", "Start-Profile zu einer Uhrzeit starten und beenden.": "Start and close presets at a set time.", "Spielzeit zählen": "Count playtime", "Nur auf diesem PC gespeichert.": "Stored on this PC only.",
  "Stumm starten": "Start muted", "Neue Roblox-Fenster haben erst mal keinen Ton. Der Lautsprecher beim Account schaltet ihn ein.": "New Roblox windows have no sound at first. The speaker next to the account turns it on.",
  "Wohin": "Where to", "Spiel": "Game", "Spieler folgen": "Follow player", "Einem Username auf seinen Server hinterher.": "Join the server a username is on.", "Username eingeben": "Enter username",
  "Gib den Username ein, dem du folgen willst.": "Enter the username you want to follow.", "Diesen Username gibt es nicht.": "This username doesn't exist.", "Suche Spieler …": "Searching player …",
  "Tipp den ganzen Username ein, ohne Leerzeichen.": "Type the full username, without spaces.", "Mit {0} folgen": "Follow with {0}", "Noch {0} starten": "Start {0} more",
  "Läuft schon": "Already running", "Laufen schon alle": "All already running", "Die ausgewählten Accounts laufen schon.": "The selected accounts are already running.",
  "Deine Accounts gehen auf den Server, auf dem jemand anderes gerade spielt.": "Your accounts join the server someone else is playing on.", "Stell rechts auf „Spieler folgen“ um und gib den Username ein.": "Switch to “Follow player” on the right and enter the username.",
  "Gemeint ist der Name mit dem @, nicht der Anzeigename.": "That's the name with the @, not the display name.", "Hak die Accounts an und klick auf den großen Knopf.": "Tick the accounts and click the big button.",
  "Klappt nur, wenn die Person gerade spielt und das Folgen erlaubt. Oft dürfen das nur Freunde, das stellt sie bei Roblox unter Privatsphäre ein. Auch ein voller Server kann im Weg sein.": "Only works while the person is playing and allows others to join. Often only friends may, they set that in their Roblox privacy settings. A full server can also get in the way.",
  "Meldung ausblenden": "Dismiss message",
  "Ton pro Account": "Sound per account", "Accounts einzeln stummschalten.": "Mute accounts individually.", "Zum Server holen": "Bring to server", "Andere Accounts auf denselben Server holen.": "Bring other accounts to the same server.",
  "Rauswurf erkennen": "Detect kicks", "Meldet, wenn ein Account vom Server fliegt.": "Tells you when an account gets disconnected.", "Anordnen in der Fußzeile.": "Arrange from the footer.",
  
  "Modus": "Mode", "Dunkel": "Dark", "Hell": "Light", "Akzentfarbe": "Accent color", "Such dir eine aus oder misch deine eigene.": "Pick one or mix your own.",
  "Hintergrund": "Background", "Leuchten": "Glow", "Punkte": "Dots", "Wellen": "Waves", "Schlicht": "Plain", "Eigenes Bild": "Own picture", "Anderes Bild": "Other picture", "Bild abdunkeln": "Soften picture",
  "Sprache": "Language", "Beim Start auf Roblox prüfen": "Check for Roblox at startup", "Weist dich darauf hin, wenn Roblox schon läuft.": "Tells you if Roblox is already running.",
  "Mit Windows starten": "Start with Windows", "Startet unsichtbar unten rechts im Infobereich.": "Starts hidden in the tray at the bottom right.", "Im Infobereich weiterlaufen": "Keep running in the tray",
  "Das X versteckt die App nur. Ganz beenden kannst du sie per Rechtsklick unten rechts.": "The X only hides the app. To quit, right-click its tray icon.",
  "Nach Updates suchen": "Check for updates", "Zeigt oben einen Hinweis, wenn es eine neue Version gibt.": "Shows a note at the top when there is a new version.", "Version {0}": "Version {0}", "Version {0} verfügbar": "Version {0} available",
  "PIN-Sperre": "PIN lock", "Fragt beim Öffnen nach einer PIN. Die Dateien auf der Festplatte verschlüsselt sie nicht.": "Asks for a PIN when opening. It does not encrypt the files on your disk.",
  "Sicherung": "Backup", 
  "Laden": "Load", "Verlauf speichern": "Save history", "Der Verlauf bleibt nach dem Neustart erhalten.": "The history is kept after a restart.", "Ausschalten": "Turn off", "PIN festlegen": "Set PIN", "Festlegen": "Set",
  // Dialoge
  "Eigenes Spiel (leer = das rechts gewählte)": "Own game (empty = the one picked on the right)",
  "Username ausblenden": "Hide username", "Nur bei diesem Account.": "Only for this account.", "Neu einloggen": "Log in again", "Entfernen": "Remove", "Link prüfen": "Check link", "Löschen": "Delete",
  "Insgesamt gespielt": "Played all time", "Diese Woche gespielt": "Played this week",
  "Start-Profil": "Preset", "z. B. Abend-Farm": "e.g. Evening farm", "Spiel (leer = jeder sein eigenes Spiel)": "Game (empty = each account's own game)", "Öffentlicher Server": "Public server",
  "Startet um (leer = nur von Hand)": "Starts at (empty = manually only)", "Beenden nach": "Close after", "Nie": "Never", "Kein Tag gewählt heißt: jeden Tag.": "No day selected means every day.",
  "Die App muss dafür laufen, der Infobereich reicht.": "The app has to be running, the tray is enough.", "Für mehrere Accounts muss Multi-Roblox an sein.": "Multi-Roblox has to be on for several accounts.",
  "Wähl mindestens einen Account aus.": "Select at least one account.", "Gib ein Spiel an. Nicht jeder dieser Accounts hat ein eigenes.": "Enter a game. Not every one of these accounts has its own.",
  "PIN, 4 bis 12 Ziffern": "PIN, 4 to 12 digits", "Nochmal eingeben": "Enter again", "PIN-Sperre ausschalten": "Turn off PIN lock", "Die PIN braucht 4 bis 12 Ziffern.": "The PIN needs 4 to 12 digits.",
  "Die beiden Eingaben sind verschieden.": "The two entries don't match.", "Die PIN stimmt nicht.": "Wrong PIN.", "Zu viele Versuche. Warte {0} Sekunden.": "Too many attempts. Wait {0} seconds.", "Nicht mehr fragen": "Don't ask again",
  "Hak zuerst die Accounts an, die zu {0} sollen. Sie dürfen noch nicht laufen.": "First tick the accounts that should join {0}. They must not be running yet.",
  "Dafür muss Multi-Roblox schon an sein, bevor du den ersten Account startest.": "Multi-Roblox has to be on before you start the first account.",
  "Multi-Roblox einschalten?": "Turn on Multi-Roblox?", "Damit laufen mehrere Accounts gleichzeitig.": "This lets several accounts run at once.", "Ja, einschalten": "Yes, turn on",
  " Gerade läuft schon Roblox. Aktiv wird es erst, wenn du das einmal schließt.": " Roblox is already running. It becomes active once you close it.",
  "Roblox läuft schon": "Roblox is already running", "Später": "Later",
  "Schließ bitte einmal alle Roblox-Fenster, damit alles über den Account Manager läuft. Nur so erkennt er, welcher Account gerade spielt. Laufende Spiele werden dabei beendet.":
    "Please close all Roblox windows once so everything runs through the Account Manager. That's how it knows which account is playing. Running games will end.",
  "{0} entfernen?": "Remove {0}?", "Der gespeicherte Login wird gelöscht. Dein Roblox-Account selbst bleibt bestehen.": "The saved login is deleted. Your Roblox account itself stays.",
  "Multi-Roblox ist aus": "Multi-Roblox is off", "Ohne Multi-Roblox kann nur ein Account gleichzeitig laufen.": "Without Multi-Roblox only one account can run at a time.",
  " Zum Einschalten wird auch das offene Roblox geschlossen.": " Turning it on also closes the open Roblox.", "Einschalten, Roblox schließen und starten": "Turn on, close Roblox and start", "Einschalten und starten": "Turn on and start",
  "Damit Multi-Roblox funktioniert, muss das offene Roblox einmal geschlossen werden.": "For Multi-Roblox to work, the open Roblox has to be closed once.", "Roblox schließen und starten": "Close Roblox and start",
  "Alle Roblox-Fenster schließen?": "Close all Roblox windows?", "Alle laufenden Spiele werden sofort beendet. Roblox Studio bleibt offen.": "All running games end immediately. Roblox Studio stays open.",
  "Privatserver löschen?": "Delete private server?", "Nur der gespeicherte Link wird gelöscht.": "Only the saved link is deleted.", "Start-Profil löschen?": "Delete preset?", "Die Accounts selbst bleiben erhalten.": "The accounts themselves stay.",
  "Ein Account": "An account",
  // Hilfe
  "Hilfe": "Help", "Kurzanleitung": "Quick guide", "Was ist das?": "What is this?", "Alle Tipps anzeigen": "Show all tips", "Hilfe: {0}": "Help: {0}", "Info-Knöpfe": "Info buttons", "Die kleinen i mit Erklärungen. Das Fragezeichen oben bleibt.": "The small i with explanations. The question mark at the top stays.",
  "Erste Schritte": "First steps", "So startest du zum ersten Mal einen Account.": "How to start an account for the first time.", "Füg links in der Liste einen Account hinzu und logg dich im Fenster normal bei Roblox ein.": "Add an account in the list on the left and log in to Roblox as usual in the window.",
  "Such rechts das Spiel nach Namen.": "Search for the game by name on the right.", "Klick auf einen Account, dann startet der große Knopf rechts nur ihn.": "Click an account, then the big button on the right starts only that one.",
  "Für mehrere hakst du vorne die Kreise an oder ziehst mit gedrückter linker Maustaste ein Rechteck auf.": "For several, tick the circles in front or hold the left mouse button and draw a rectangle.",
  "Spielt {0}": "Playing {0}", "Im Roblox-Menü": "In the Roblox menu",
  "Dein Passwort tippst du nur auf der echten Roblox-Seite ein. Die App sieht es nie.": "You only type your password on the real Roblox page. The app never sees it.",
  "Multi-Roblox": "Multi-Roblox", "Normalerweise lässt Roblox nur ein Fenster zu. Damit laufen mehrere Accounts gleichzeitig.": "Normally Roblox allows only one window. This lets several accounts run at once.",
  "Schalte es ein, bevor du den ersten Account startest.": "Turn it on before you start the first account.", "Läuft Roblox schon, schließ erst alle Fenster.": "If Roblox is already running, close all its windows first.",
  "Vor dem Start erinnern": "Remind before starting", "Fragt beim ersten Account nach, ob du Multi-Roblox brauchst.": "Asks on the first account whether you need Multi-Roblox.",
  "{0} läuft schon und würde dabei beendet.": "{0} is already running and would be closed.", "Roblox läuft schon und würde dabei beendet.": "Roblox is already running and would be closed.",
  " Sollen beide laufen, muss Multi-Roblox an sein. Dafür wird das offene Roblox einmal geschlossen.": " To run both, Multi-Roblox has to be on. The open Roblox is closed once for that.",
  "Willst du gleich mehrere Accounts spielen?": "Do you want to play several accounts?", "Dann schalte Multi-Roblox jetzt ein. Nachträglich geht es nur, wenn du Roblox noch einmal schließt.": "Then turn on Multi-Roblox now. Later it only works if you close Roblox again.",
  "Mit Multi-Roblox starten": "Start with Multi-Roblox", "Multi-Roblox ist aus. Für einen zweiten Account muss Roblox einmal neu starten.": "Multi-Roblox is off. For a second account, Roblox has to restart once.", "Klick oben auf „Multi-Roblox“, bis dort „aktiv“ steht.": "Click “Multi-Roblox” at the top until it says “active”.", "Starte deine Accounts über die App und lass sie offen.": "Start your accounts from the app and keep the app open.",
  "Jedes Roblox-Fenster braucht eigenen Arbeitsspeicher. Fang mit zwei an und schau, wie dein PC klarkommt.": "Every Roblox window needs its own memory. Start with two and see how your PC copes.",
  "Am einfachsten tippst du den Namen ein. Eine Place-ID oder ein Link gehen auch.": "The easiest way is to type the name. A Place ID or a link works too.", "Die Place-ID ist die Zahl im Link des Spiels, zum Beispiel roblox.com/games/1818.": "The Place ID is the number in the game's link, for example roblox.com/games/1818.",
  "Der Stern am Spielbild heftet das Spiel als Kachel an.": "The star on the game picture pins the game as a tile.", "Hat ein Account ein eigenes Spiel eingestellt, startet er immer dort.": "If an account has its own game set, it always starts there.",
  "Mit einem Privatserver-Link landen alle ausgewählten Accounts auf demselben Server. So kommst du an den Link:": "With a private server link, all selected accounts end up on the same server. This is how you get the link:",
  "Öffne auf roblox.com die Seite des Spiels und geh zum Bereich „Server“.": "Open the game's page on roblox.com and go to the “Servers” section.", "Klick bei deinem Privatserver auf die drei Punkte und dann auf „Konfigurieren“.": "Click the three dots next to your private server, then “Configure”.",
  "Erstell ganz unten den Link und kopier ihn.": "Generate the link at the very bottom and copy it.", "Füg ihn hier ein und klick auf das Plus.": "Paste it here and click the plus.", "Hak links die Accounts an und klick beim Server auf Play.": "Tick the accounts on the left and press play on the server.",
  "Noch keinen Privatserver? Im selben Bereich kannst du einen erstellen, falls das Spiel es erlaubt. Manche sind kostenlos, andere kosten jeden Monat Robux. Gib den Link nur Leuten, die mitspielen sollen.": "No private server yet? You can create one in the same section if the game allows it. Some are free, others cost Robux every month. Only give the link to people who should join.",
  "Ein Paket aus Accounts, Spiel und Server, das du mit einem Klick startest.": "A set of accounts, game and server that you start with one click.", "Klick auf „Neues Start-Profil“ und gib ihm einen Namen.": "Click “New preset” and give it a name.",
  "Wähl die Accounts und das Spiel oder einen Privatserver.": "Pick the accounts and the game or a private server.", "Speichern. Danach reicht ein Klick auf Play.": "Save. After that, one click on play is enough.", "Ein Klick auf das Profil öffnet es wieder zum Bearbeiten.": "Click the preset to edit it again.",
  "Startet ein Profil von selbst und beendet es wieder.": "Starts a preset by itself and closes it again.", "Öffne ein Start-Profil und stell die Uhrzeit ein.": "Open a preset and set the time.", "Wähl die Wochentage. Ohne Auswahl gilt der Plan jeden Tag.": "Pick the weekdays. Without a selection it applies every day.",
  "„Beenden nach“ schließt die Fenster nach dieser Zeit.": "“Close after” closes the windows after that time.", "PC und App müssen dafür an sein. Der Infobereich unten rechts reicht.": "Your PC and the app have to be on. The tray at the bottom right is enough.",
  
  
  "Bringt andere Accounts auf den Server, auf dem einer schon spielt.": "Brings other accounts to the server one of them is already on.", "Multi-Roblox einschalten und den ersten Account starten.": "Turn on Multi-Roblox and start the first account.", "Die anderen Accounts anhaken, aber noch nicht starten.": "Tick the other accounts, but don't start them yet.",
  "Beim laufenden Account auf das Symbol mit den zwei Personen klicken.": "Click the two-people icon on the running account.", "Ist der Server voll, klappt es nicht. Ein Privatserver ist sicherer.": "It won't work if the server is full. A private server is more reliable.",
  "Stürzt ein Account ab oder fliegt er vom Server, startet die App ihn wieder im selben Spiel.": "If an account crashes or gets kicked, the app starts it again in the same game.", "Höchstens dreimal in 10 Minuten, damit nichts endlos neu startet.": "At most three times in 10 minutes, so nothing restarts forever.", "Beendest du Roblox selbst, passiert nichts.": "If you close Roblox yourself, nothing happens.",
  "Gibt den Fenstern, die du gerade nicht benutzt, weniger Leistung.": "Gives less power to the windows you aren't using.", "Das Fenster, in dem du spielst, läuft normal weiter.": "The window you are playing in keeps running normally.", "Die anderen können ruckeln. Ruckelt es zu stark, schalte den Sparmodus aus.": "The others may stutter. If it's too much, turn power saver off.",
  "Genutzt wird die Energiesparfunktion von Windows. Roblox selbst wird nicht verändert.": "It uses the power saving feature of Windows. Roblox itself is not modified.",
  "Verteilt alle laufenden Roblox-Fenster ordentlich auf dem Bildschirm.": "Arranges all running Roblox windows neatly on the screen.", "Der Knopf steht unten rechts, sobald ein Account läuft.": "The button is at the bottom right once an account is running.", "Der kleine Pfeil daneben zeigt andere Anordnungen und deinen zweiten Monitor.": "The small arrow next to it shows other layouts and your second monitor.",
  "Roblox-Fenster haben eine Mindestgröße. Bei vielen Fenstern überlappen sie sich deshalb.": "Roblox windows have a minimum size, so they overlap when there are many.",
  
  "Sicherung und neuer PC": "Backup and new PC", "Nimmt deine Einstellungen auf einen anderen PC mit.": "Takes your settings to another PC.", "Hier auf „Speichern“ klicken und die Datei mitnehmen.": "Click “Save” here and take the file with you.", "Auf dem neuen PC „Laden“ wählen.": "Choose “Load” on the new PC.", "Dort jeden Account einmal neu einloggen.": "Log in to each account once there.",
  "Logins sind absichtlich nicht in der Datei. Deine Privatserver-Links schon, also schick sie nicht einfach weiter.": "Logins are left out on purpose. Your private server links are included, so don't just pass the file on.",
  "Schützt vor neugierigen Blicken, wenn jemand an deinen PC geht.": "Keeps curious people out when someone uses your PC.", "Die App fragt beim Öffnen nach der PIN.": "The app asks for the PIN when opening.", "Das Schloss oben rechts sperrt sofort.": "The lock at the top right locks it right away.",
  "Die Dateien auf der Festplatte verschlüsselt sie nicht. Gegen jemanden, der sich auskennt, hilft nur ein Windows-Passwort.": "It does not encrypt the files on your disk. Against someone who knows their way around, only a Windows password helps."
};

// Meldungen aus C#. Gespeichert werden sie auf Deutsch, übersetzt wird erst beim Anzeigen.
const LOG = {
  "Die Datei mit deinen Accounts war beschädigt. Es geht mit der letzten Sicherungskopie weiter.": "The file with your accounts was damaged. Continuing with the last backup copy.",
  "Die Datei mit deinen Accounts war beschädigt und es gibt keine Sicherungskopie. Füg deine Accounts bitte neu hinzu.": "The file with your accounts was damaged and there is no backup copy. Please add your accounts again.",
  "Auf einen Server passen hier nur {0} Accounts. Die anderen kommen auf einen zweiten.": "Only {0} accounts fit on one server here. The others go to a second one.", "Der Server ist voll. Die restlichen Accounts kommen auf einen anderen.": "The server is full. The remaining accounts go to another one.",
  "Gerade kein passender Server gefunden. Roblox sucht selbst einen aus.": "No matching server found right now. Roblox picks one itself.", "{name}: Die eingestellte Zeit ist um.": "{name}: The set time is up.", "{name} kann hier nicht den Server wechseln.": "{name} can't switch servers here.",
  "{name} läuft noch. Beende erst das Spiel.": "{name} is still running. Close the game first.", "Profil \"{0}\" ist nicht gestartet: Es läuft schon Roblox, und Multi-Roblox ist aus.": "Preset \"{0}\" didn't start: Roblox is already running and Multi-Roblox is off.",
  "Fehler: Roblox ist gerade nicht erreichbar.": "Error: Roblox can't be reached right now.", "{name}: Roblox ist gerade nicht erreichbar.": "{name}: Roblox can't be reached right now.",
  "{name} im Hauptmenü gestartet.": "{name} started in the main menu.",
  "Auf Version {0} aktualisiert.": "Updated to version {0}.", "Das Update hat nicht geklappt: {0}": "The update didn't work: {0}", "Roblox im Hintergrund beendet.": "Closed Roblox in the background.",
  "Login-Check: Alle Accounts sind eingeloggt.": "Login check: all accounts are logged in.", "Login-Check, ohne Antwort von Roblox: {0}. Versuch es später nochmal.": "Login check, no answer from Roblox: {0}. Try again later.",
  "Login-Check, abgelaufene Logins: {0}. Klick beim Account auf den Stift und dann auf \"Neu einloggen\".": "Login check, expired logins: {0}. Click the account's pencil, then \"Log in again\".",
  "{name} hinzugefügt.": "{name} added.", "{name} ist schon in der Liste.": "{name} is already in the list.", "{name} ist eingeloggt.": "{name} is logged in.", "Login abgebrochen.": "Login cancelled.",
  "{name} folgt {0}.": "{name} is following {0}.", "{name} kann sich nicht selbst folgen.": "{name} can't follow itself.", "{name}: {0} spielt gerade nicht.": "{name}: {0} isn't playing right now.",
  "{name}: {0} lässt sich nicht folgen. Oft dürfen das nur Freunde.": "{name}: {0} can't be followed. Often only friends may.",
  "{name} gestartet.": "{name} started.", "{name} auf \"{0}\" gestartet.": "{name} started on \"{0}\".", "{name} beendet.": "{name} closed.", "{name} läuft schon.": "{name} is already running.",
  "{name} ist abgestürzt.": "{name} crashed.", "{name} ist abgestürzt. Wird neu gestartet.": "{name} crashed. Restarting.", "{name} ist abgestürzt. Zu oft abgestürzt, kein weiterer Neustart.": "{name} crashed. Too many crashes, not restarting again.", "{name} wurde vom Server getrennt.": "{name} was disconnected.", "{name} wurde vom Server getrennt. Wird neu verbunden.": "{name} was disconnected. Reconnecting.",
  "{name} hat gerade kein Fenster.": "{name} has no window right now.", "{name} ist gerade auf keinem Server. Warte, bis das Spiel geladen ist.": "{name} is not on a server right now. Wait until the game has loaded.",
  "Die Login-Daten von {name} sind noch in Benutzung. Versuch es gleich nochmal.": "The login data of {name} is still in use. Try again in a moment.", "Account entfernt.": "Account removed.",
  "Das eigene Spiel von {name} ist keine gültige Place-ID.": "The own game of {name} is not a valid Place ID.", "{name}: Start abgebrochen.": "{name}: Start cancelled.",
  "Das ist keine gültige Place-ID und kein Spiel-Link.": "That's not a valid Place ID or game link.", "Das ist kein Privatserver-Link von Roblox.": "That's not a Roblox private server link.",
  "Diesen Privatserver hast du schon gespeichert.": "You already saved this private server.", "Privatserver gespeichert.": "Private server saved.", "Privatserver-Link ist gültig.": "Private server link is valid.",
  "Bei alten Privatserver-Links zeigt erst der Start, ob sie noch gehen.": "With old private server links, only starting shows whether they still work.",
  "Zum Prüfen brauchst du mindestens einen eingeloggten Account.": "You need at least one logged-in account to check.", "Der Privatserver-Link ist abgelaufen oder ungültig.": "The private server link has expired or is invalid.",
  "Roblox konnte den Privatserver-Link nicht auflösen. Ist der Account eingeloggt und stimmt der Link?": "Roblox couldn't resolve the private server link. Is the account logged in and the link correct?",
  "Zu diesem Privatserver gibt es kein Spiel mehr.": "The game for this private server no longer exists.", "Multi-Roblox ausgeschaltet.": "Multi-Roblox turned off.", "Multi-Roblox ist aktiv.": "Multi-Roblox is active.",
  "Multi-Roblox eingeschaltet. Es wird aktiv, sobald das offene Roblox zu ist.": "Multi-Roblox turned on. It becomes active once the open Roblox is closed.", "Dafür muss Multi-Roblox aktiv sein.": "Multi-Roblox has to be active for this.",
  "Multi-Roblox konnte nicht aktiv werden, weil Roblox noch läuft. Schließ es, notfalls auch Roblox Studio.": "Multi-Roblox couldn't become active because Roblox is still running. Close it, and Roblox Studio too if needed.",
  "Für mehrere Accounts muss Multi-Roblox an sein.": "Multi-Roblox has to be on for several accounts.", "{0} Roblox-Fenster ließen sich nicht schließen.": "{0} Roblox windows couldn't be closed.", "Alle Roblox-Fenster geschlossen.": "All Roblox windows closed.",
  "PIN-Sperre eingeschaltet.": "PIN lock turned on.", "PIN-Sperre ausgeschaltet.": "PIN lock turned off.", "Die PIN stimmt nicht, oder du musst kurz warten.": "Wrong PIN, or you have to wait a moment.",
  "Das Bild konnte nicht gelesen werden.": "The picture couldn't be read.", "Sicherung gespeichert.": "Backup saved.", "Das ist keine Sicherung vom Account Manager.": "That's not an Account Manager backup.", "Sicherung geladen.": "Backup loaded.",
  "Sicherung geladen. Neue Accounts musst du einmal einloggen (Stift, \"Neu einloggen\").": "Backup loaded. New accounts need to log in once (pencil, \"Log in again\").",
  "Profil \"{0}\" startet nach Plan.": "Preset \"{0}\" is starting on schedule.", "Profil \"{0}\" ist nach Plan beendet.": "Preset \"{0}\" was closed on schedule.", "Der Sparmodus geht bei Roblox hier nicht.": "Power saver doesn't work with Roblox here.",
  "{name}: Roblox-Fenster nicht erkannt. Läuft gerade ein Update?": "{name}: Roblox window not detected. Is an update running?", "{name}: Roblox-Seite nicht erreichbar ({0}). Stimmt die Place-ID?": "{name}: Roblox page can't be reached ({0}). Is the Place ID correct?",
  "{name}: Roblox hat nicht geantwortet.": "{name}: Roblox didn't respond.", "{name}: Login abgelaufen. Klick auf den Stift und dann auf \"Neu einloggen\".": "{name}: Login expired. Click the pencil, then \"Log in again\".",
  "{name}: Im Profil ist ein anderer Account eingeloggt. Klick auf den Stift und dann auf \"Neu einloggen\".": "{name}: A different account is logged in here. Click the pencil, then \"Log in again\".",
  "{name}: Roblox braucht dich kurz, schau ins Browserfenster.": "{name}: Roblox needs you for a moment, check the browser window.", "{name}: Start abgebrochen oder Zeit abgelaufen.": "{name}: Start cancelled or timed out.",
  "{name}: Roblox ist auf diesem PC nicht installiert. Hol es dir auf roblox.com.": "{name}: Roblox is not installed on this PC. Get it at roblox.com.", "Fehler: {0}": "Error: {0}"
};

const ENGLISH = new URLSearchParams(location.search).get("lang") === "en", LOCALE = ENGLISH ? "en-US" : "de-DE";
const untranslated = new Set(); // liest der Selbsttest
const fill = (text, args) => text.replace(/\{(\d)\}/g, (_, i) => args[i]);
function T(text, ...args) {
  if (ENGLISH && !(text in EN)) untranslated.add(text);
  return fill(ENGLISH && EN[text] || text, args);
}
const LOG_RULES = Object.entries(LOG).filter(([de]) => de.includes("{0}")).map(([de, en]) =>
  [new RegExp("^" + de.split("{0}").map(s => s.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")).join("(.+)") + "$"), en]);
function translateLog(text) {
  if (!ENGLISH) return text;
  if (LOG[text]) return LOG[text];
  for (const [rule, en] of LOG_RULES) { const m = text.match(rule); if (m) return fill(en, m.slice(1)); }
  return text;
}
// Farbe und Modus stehen in der Adresse, damit schon das Startbild stimmt
const startAccent = new URLSearchParams(location.search).get("accent");
if (/^[0-9a-f]{6}$/i.test(startAccent)) document.documentElement.style.setProperty("--accent", "#" + startAccent);
document.documentElement.classList.toggle("light", new URLSearchParams(location.search).get("theme") === "light");
document.getElementById("splashLogo").src = "logo.png?" + startAccent;

// Feste Texte aus index.html
if (ENGLISH) {
  document.documentElement.lang = "en";
  const same = new Set(["Account Manager", "PIN", "Accounts", "Name", "Nickname", "Design", "App", "Multi-Roblox", "Roblox", "Deutsch", "English"]);
  const put = text => { const k = text.trim(); return !k || same.has(k) ? text : text.replace(k, () => T(k)); };
  const walk = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  while (walk.nextNode()) if (walk.currentNode.parentNode.tagName !== "SCRIPT") walk.currentNode.data = put(walk.currentNode.data);
  for (const a of ["title", "placeholder", "aria-label"]) for (const e of document.querySelectorAll(`[${a}]`)) e.setAttribute(a, put(e.getAttribute(a)));
}
