# Roblox Account Manager

Verwaltet mehrere eigene Roblox-Accounts unter Windows: einmal einloggen, danach startest du jeden mit einem Klick, auf Wunsch mehrere gleichzeitig. Kein offizielles Programm von Roblox, Benutzung auf eigene Verantwortung.

*English: a Windows app to manage and launch your own Roblox accounts. The app itself is in English by default. Not affiliated with Roblox.*

## Herunterladen
**[App direkt herunterladen / Download](https://github.com/Nox0143/roblox-account-manager/releases/latest/download/Roblox.Account.Manager.exe)**. Die EXE ist eigenständig, du kannst sie überall hinlegen.

Über "Code" und "Download ZIP" geht es auch: entpacken und `Roblox Account Manager.exe` starten. Der Rest im ZIP ist der Quellcode, den brauchst du zum Benutzen nicht.

Neue Versionen gibt es bei https://github.com/Nox0143/roblox-account-manager/releases. Ab 1.14 kann die App sich selbst aktualisieren.

Windows warnt beim ersten Start, weil die App keine gekaufte Signatur hat: "Weitere Informationen", dann "Trotzdem ausführen". Nötig sind Windows 10 oder 11 (64 Bit) und Roblox.

Die App startet auf Englisch. Deutsch stellst du unter Settings, "App", "Language" ein.

## Benutzen
1. In der Liste "Account hinzufügen" und im Fenster normal bei Roblox einloggen. Für jeden Account wiederholen.
2. Spiel nach Namen suchen, oder Place-ID bzw. Link einfügen. Der Stern am Spielbild heftet es als Kachel an.
3. Beim Account auf Play klicken, oder mehrere anhaken und gemeinsam starten.

- **Multi-Roblox** ist standardmäßig aus (Knopf oben rechts). Es wird erst aktiv, wenn kein Roblox mehr läuft, und die App muss offen bleiben.
- **Spieler folgen:** Rechts auf "Spieler folgen" umstellen und den Username eingeben. Klappt nur, wenn die Person gerade spielt und das Folgen erlaubt.
- **Ton:** Accounts starten stumm, der Lautsprecher schaltet den Ton ein. Ändern unter Einstellungen, "Roblox", "Stumm starten".
- **Private Server:** Link einfügen, Accounts anhaken, beim Server auf Play klicken.
- **Start-Profile:** Accounts, Spiel und Server als Paket speichern und mit einem Klick starten.
- **Ordner:** Rechtsklick auf eine freie Stelle in der Liste, "Neuer Ordner". Accounts am Griff links hineinziehen, mit Strg liegt ein Account in mehreren Ordnern. Play am Ordner startet alle darin.
- **Spiel oder Privatserver für einen Ordner:** Stift am Ordner, oder ein Lieblingsspiel auf den Ordner ziehen. Startest du nur einen Account, gilt zuerst sein eigenes Spiel, dann das vom Ordner, sonst das rechts gewählte.
- **Startoptionen:** Einstellungen, "Anpassen", "Rechte Seite" einschalten. Dann gibt es neben dem Startknopf ein kleines Zahnrad: möglichst leerer Server, alle zusammen, jeder woanders, bestimmte Server-ID, und "Beenden nach". Ordner haben eigene Startoptionen.
- **Server wechseln:** Rechtsklick auf einen laufenden Account. Geht auf einen möglichst leeren Server im selben Spiel.
- **Auswählen:** Klick auf die Zeile wählt nur diesen Account. Für mehrere die Kreise anhaken oder mit gedrückter linker Maustaste ein Rechteck aufziehen. Mit Strg bleibt die bisherige Auswahl dabei.
- **Lieblingsspiele:** Mit der Maus verschieben. Der kleine Knopf darüber wechselt zwischen Kacheln und Liste.
- **Nur Roblox öffnen:** Der Knopf "Menü" neben dem großen Startknopf öffnet die ausgewählten Accounts im Hauptmenü, ohne ein Spiel zu starten.
- **Nacheinander starten:** Während ein Account noch lädt, kannst du mit Multi-Roblox schon den nächsten starten. Er stellt sich an.
- **Laufender Account:** Klick auf das Profilbild oder Doppelklick auf die Zeile holt sein Fenster. Daneben: Ton, Beenden und "Ausgewählte Accounts auf diesen Server holen".
- **Zeitplan:** Im Start-Profil Uhrzeit, Tage und "Beenden nach" einstellen. Die App muss dafür laufen, der Infobereich reicht. War sie zur Startzeit aus, holt sie den Start bis zu zehn Minuten nach.
- **Rechtsklick auf einen Account:** Starten, Beenden, Fenster holen, Ton, Username kopieren, Ordner, Bearbeiten und Farbe. Sind mehrere ausgewählt, gilt es für alle.
- **Rechtsklick auf das Symbol unten rechts:** Profile und letzte Runde starten, alle Roblox-Fenster schließen.
- **Letzte Runde:** Steht über den Profilen und startet dieselben Accounts nochmal im selben Spiel.
- **Notiz und Farbe:** Stift beim Account.
- **Tastenkürzel:** Strg+A wählt alle aus, Enter startet, Strg+F sucht, F2 benennt um, Strg+Z macht die letzte Änderung an Ordnern rückgängig, Esc hebt die Auswahl auf.
- **Logins prüfen:** Einstellungen, "Daten". Zeigt, wer sich neu einloggen muss.
- **Roblox beim Beenden schließen:** Einstellungen, "App", standardmäßig aus. Gilt nur für das echte Beenden, nicht für das X.
- **Roblox hängt im Hintergrund:** Einstellungen, "Roblox", "Aufräumen". Laufende Spiele bleiben offen.
- **Updates:** Die App meldet neue Versionen und spielt sie auf Klick ein. Von selbst macht sie es, wenn du unter Einstellungen, "App" "Automatisch aktualisieren" einschaltest. Solange Roblox läuft, wartet sie. Nach "Später" bleibt dafür oben ein Knopf, direkt links neben Multi-Roblox.
- **Fenster anordnen:** Unten rechts, sobald Accounts laufen. Der Pfeil daneben zeigt andere Anordnungen und den Monitor.
- **Spielzeit:** Symbol oben rechts.
- **Stört dich etwas?** Einstellungen, "Anpassen": Widgets ausblenden und Funktionen ausschalten.
- **Sparmodus:** Einstellungen, "Roblox". Nutzt die Energiesparfunktion von Windows, Roblox selbst wird nicht verändert.
- **Sprache:** Einstellungen, "App". Standard ist Englisch, Deutsch gibt es auch.
- **Benachrichtigungen:** Standardmäßig aus. Einschalten unter Einstellungen, "Meldungen".
- **Hilfe:** Fragezeichen oben rechts, oder die kleinen i neben den Funktionen.
- **PIN vergessen?** App beenden und in `accounts.json` (Ordner siehe unten) den Wert bei `"PinHash"` durch `null` ersetzen.
- **Nickname, eigenes Spiel:** Stift beim Account.
- **Datei beschädigt?** Die App macht von selbst mit der letzten Sicherungskopie weiter (`accounts.json.bak`).
- **Reihenfolge:** Accounts am Griff links ziehen (bei "Eigene Reihenfolge").

## Weitergeben
Schick den Link von oben oder nur `Roblox Account Manager.exe`. Deine Accounts stecken nicht darin.

### Neue Version verteilen
1. Die Nummer in `src/Extras.cs` erhöhen (zwei Stellen) und neu bauen.
2. Bei https://github.com/Nox0143/roblox-account-manager/releases ein neues Release mit gleichem Tag anlegen, zum Beispiel `v1.16`, und die EXE hochladen. Dieselbe EXE auch im Projekt selbst ersetzen, damit sie im ZIP aktuell ist. Der Text des Releases steht in der Update-Meldung der App.

Die App fragt beim Start und alle sechs Stunden bei GitHub nach. Sie lädt nur aus diesem Projekt und prüft vor dem Austauschen Prüfsumme und Version. Startet die neue Datei nicht, kommt die alte zurück.

## Selbst umbauen
| Datei | Inhalt |
|---|---|
| `ui/app.css` | Aussehen, Grundfarben ganz oben |
| `ui/index.html`, `ui/app.js` | Aufbau und Verhalten der Oberfläche |
| `ui/lang.js` | Englische Texte. Neue Texte in `app.js` als `T("...")` schreiben und hier übersetzen |
| `src/MainForm.cs` | Fenster, Startablauf, Neustart nach Absturz |
| `src/Folders.cs`, `src/Servers.cs` | Ordner, Serverwahl und "Beenden nach" |
| `src/BrowserForm.cs` | Login-Fenster und Start über die Roblox-Seite |
| `src/Processes.cs` | Laufende Spiele, RAM, Fenster-Anordnung, Sparmodus |
| `src/GameLog.cs` | Liest aus Roblox' Protokoll den Server und Verbindungsabbrüche |
| `src/Sound.cs` | Ton pro Account |
| `src/Extras.cs` | PIN, Sicherung, Start mit Windows, Updates, Versionsnummer |
| `src/Core.cs` | Gespeicherte Daten, Link-Erkennung, Multi-Roblox-Sperre |
| `src/Taskbar.cs` | Name und Logo im Rechtsklick-Menü der Taskleiste |
| `src/Logo.cs` | Logo in der Akzentfarbe (`src/app.ico` neu erzeugen: `--icon src\app.ico`) |
| `src/RobloxApi.cs` | Profilbilder, Spielnamen, Spielbilder |
| `src/Program.cs`, `src/Embedded.cs` | Programmstart, Dateien in der EXE |
| `src/SelfTest.cs`, `src/SelfTestFolders.cs`, `test.ps1` | Selbsttest: `.\test.ps1 -Exe "bin\Roblox Account Manager.exe" -Out test` |
| `lib/` | [WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2) von Microsoft, steckt danach in der EXE. Dafür gilt die Lizenz von Microsoft |

`build.cmd` braucht nichts außer Windows und legt die EXE in den Ordner `bin`. Davor App ganz beenden (Rechtsklick auf das Symbol unten rechts, "Beenden") und dann `build.cmd` doppelklicken. Der Compiler aus Windows kann C# 5, also z. B. kein `$"..."` und kein `?.`.

## Daten
Accounts, Logins und Verlauf liegen in `%USERPROFILE%\.roblox-manager`.
**Diesen Ordner nie weitergeben**, er enthält die eingeloggten Sitzungen.