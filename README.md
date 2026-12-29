# BullBrainDump

[English version](README.en.md)

> ## ⬇️ Installieren: [BullBrainDump-Setup.exe](https://github.com/bullworks-at/BullBrainDump/releases/latest/download/BullBrainDump-Setup.exe) herunterladen und ausführen
>
> Mehr ist nicht nötig, auch keine Admin-Rechte. Das Setup holt die neueste Version von GitHub und, falls es fehlt, .NET 10 von Microsoft.

Windows-Anwendung (C#, WPF, .NET 10) für Mindmaps: Alles aus dem Kopf in eine Karte. Karte und Gliederung stehen nebeneinander
und zeigen immer denselben Stand. Das Dateiformat ist [OPML](https://opml.org/), ein offenes Format, das viele andere Programme lesen.

## Funktionen

- Mindmap und Gliederung nebeneinander, mehrere Hauptpunkte je Karte
- Kurze und lange Bezeichnung je Punkt: Die kurze steht auf der Karte, die lange erscheint beim Darüberfahren
- Detailbereich mit den Angaben zum ausgewählten Punkt: kurze und lange Bezeichnung, Kategorien und wählbare Attribute. Er lässt sich an jeden Rand und in jede Ecke der Karte ziehen und in der Größe ändern
- Kategorien mit kurzer und langer Bezeichnung, Farbe und Icon (fast 4000 Google Material Symbols, Suche auf Deutsch und Englisch), als
  durchsuchbare Liste auch für viele Kategorien geeignet und vielen Punkten auf einmal zuweisbar
- Attribute nach Wahl: die von OPML vorgegebenen zum Ein- und Ausblenden und eigene mit Typ (Text, langer Text, Zahl, Datum, Ja / Nein, Link, Auswahlliste)
- Tabellen Ansicht aller Punkte mit allen sichtbaren Attributen: Werte direkt in der Zelle ändern, Sortieren mit Klick auf den Spaltenkopf
- Reihenfolge der Attribute in den Eigenschaften mit der Maus oder den Pfeiltasten festlegen; sie gilt für Detailbereich und Tabelle
- Filter nach einer oder mehreren Kategorien oder nach Punkten ohne Kategorie
- Suche in kurzer und langer Bezeichnung, Kategorien und Attributen
- Rückgängig und Wiederholen, Verschieben mit der Maus, Kopieren als eingerückter Text
- Automatische Sicherung und Warnung, wenn ein anderes Programm die Datei geändert hat
- Hell und Dunkel

## Installieren und aktualisieren

Voraussetzung ist Windows 10 oder 11 (64 Bit) und eine Internetverbindung. Das Mini-Setup installiert BullBrainDump nach
`%LocalAppData%\Programs\BullBrainDump` und legt einen Eintrag im Startmenü an. Mit dem Häkchen bei „.opml-Dateien“ öffnet ein Doppelklick
sie in BullBrainDump. War dafür in Windows schon ein anderes Programm festgelegt, dann einmal: Rechtsklick auf die Datei → *Öffnen mit* →
*Andere App auswählen* → BullBrainDump → *Immer*.

**Aktualisieren:** Das Setup noch einmal ausführen, es lädt immer die neueste Version. Karten und Einstellungen bleiben erhalten.

**Deinstallieren:** *Einstellungen → Apps → Installierte Apps → BullBrainDump*. Gespeicherte Karten bleiben immer erhalten.

**Ohne Setup:** An jedem [Release](https://github.com/bullworks-at/BullBrainDump/releases) hängt auch die einzelne `BullBrainDump.exe`. Sie braucht die
installierte [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).

**„Der Computer wurde durch Windows geschützt“:** Diese Warnung kommt bei Programmen ohne gekauftes Signaturzertifikat. Weiter geht es mit
„Weitere Informationen“ → „Trotzdem ausführen“. Lade das Setup nur von der Release-Seite: Dort baut GitHub es aus dem Code dieses Repositorys.

## Selbst bauen

Doppelklick auf `build.bat`. Die fertige EXE liegt danach in `publish\BullBrainDump.exe`. Nötig ist das
[.NET 10 SDK](https://dotnet.microsoft.com/download).

Eine Karte lässt sich auch in das Fenster ziehen oder über „Öffnen mit“ starten. Zum Ausprobieren: `Beispiele\Umzug.opml`.

## Bedienung

| Taste | Wirkung |
|---|---|
| Tab / Enter | Neuer Unterpunkt / neuer Punkt danach |
| F2 oder Doppelklick | Text bearbeiten (Umschalt+Enter = neue Zeile, Esc = abbrechen) |
| Pfeiltasten | Auswahl bewegen |
| Alt+Auf / Alt+Ab | Punkt nach oben / unten verschieben |
| Leertaste | Zweig ein- oder ausklappen; gedrückt halten und ziehen verschiebt die Ansicht |
| Strg+K | Kategorie zuweisen: Namen tippen, Enter |
| Strg+F | Suchen, Enter springt zum nächsten Treffer |
| Strg+Z / Strg+Y | Rückgängig / Wiederholen |
| Strg+C / X / V | Zweige kopieren, ausschneiden, einfügen (auch eingerückten Text) |
| Strg+S / Strg+Umschalt+S | Speichern / Speichern unter |
| F3 | Strukturbereich links (Suche und Gliederung) ein- oder ausblenden |
| F4 | Detailbereich ein- oder ausblenden |
| F5 | Hauptbereich zwischen Baumstruktur und Tabellen Ansicht umschalten |
| Strg+0 / Strg+1 | Seitenbreite / 100 % |
| Strg+Plus / Strg+Minus | Zoomen in Zehnerschritten |

**In der Tabellen Ansicht:**

| Taste | Wirkung |
|---|---|
| Pfeiltasten, Tab | Zelle wählen |
| Lostippen | Inhalt der Zelle ersetzen |
| F2, Enter oder noch ein Klick | Zelle bearbeiten; Enter geht danach eine Zeile tiefer, Tab nach rechts, Esc bricht ab |
| Leertaste | Kästchen bei Ja / Nein umschalten |
| Entf | Zelle leeren |
| Strg+C / X / V | Zelle kopieren, ausschneiden, einfügen |
| Einfg / Umschalt+Einfg | Neuer Punkt danach / neuer Unterpunkt |
| Strg+Entf | Punkt mit seinem Zweig löschen |

**Maus auf der Karte:** Strg+Mausrad zoomt, das Mausrad allein bewegt die Ansicht (mit Umschalt seitwärts). Ziehen am Hintergrund oder mit der
mittleren Taste verschiebt sie, Doppelklick auf den Hintergrund zeigt die ganze Karte.
Einen Punkt ziehen hängt ihn um: in die Mitte eines anderen Punkts als Unterpunkt, an dessen oberen oder unteren Rand davor oder danach.
Strg+Klick wählt mehrere Punkte aus, Umschalt+Klick den ganzen Zweig. Ein Rechtsklick auf einen Punkt klappt seinen Zweig ein oder aus und bietet weitere Befehle.

**Fußzeile:** Links steht der Stand der Karte, rechts die Standard-Fußzeile aus `bullworks-design`: Ganzer Bildschirm, Seitenbreite,
100 % und Zoom von 10 bis 400 %. Ganzer Bildschirm und Seitenbreite passen einmal ein, danach bleibt der Zoom.

**Detailbereich:** An der Titelzeile ziehen. An einem Rand rückt die Karte zur Seite, in einer Ecke oder frei schwebend liegt er darüber. Die Größe
ändert man an den freien Seiten und Ecken. Das Menü „…“ bietet dieselben Plätze.

**Kategorien:** Im Detailbereich ist „Kategorien“ eine Auswahlliste mit Mehrfachauswahl; die Haken gelten für alle ausgewählten Punkte.
Kategorien, die nur ein Teil der Auswahl hat, sind blass. Eintippen und Enter legt neue an. Die gleiche Liste in der Werkzeugleiste filtert die
Karte. „Kategorien pflegen“ oder das Zahnrad rechts oben öffnet die Eigenschaften mit kurzer und langer Bezeichnung, Farbe und Icon.
Die „Vorgabe für neue Karten“ ist eine eigene Liste, die jede neue Karte mitbekommt; beide Listen lassen sich ineinander übernehmen.
Bekommt eine Kategorie eine kurze Bezeichnung, die es schon gibt, legt BullBrainDump beide auf Wunsch zusammen.

**Attribute:** In den Eigenschaften unter „Attribute“ lässt sich festlegen, welche Felder im Detailbereich unter den Kategorien stehen,
für die offene Karte oder als Vorgabe für neue Karten. Die Felder sind alphabetisch sortiert, leere Felder kommen nicht in die Datei.
Art, Beschreibung, Erstellt am, Feed-Adresse, Kommentar, Link, Sprache, Titel, Version und Webseite stehen fest in der Liste „Vorgegebene Attribute“: Das Auge blendet sie ein und aus,
ändern oder löschen lassen sie sich nicht. Ein eigenes Icon kann jedes Attribut haben.
Beim Ausblenden eines befüllten Attributs fragt BullBrainDump nach und nennt die Zahl der befüllten Knoten. Die Werte bleiben in der Datei. Beim Löschen eines individuellen Attributs werden nach Rückfrage auch seine Werte gelöscht.
Enthält eine Datei individuelle Attribute, die noch nicht in der Liste stehen, nimmt BullBrainDump sie beim Öffnen auf. Den Typ erkennt es an den Werten.
Eine „Beschreibung“ ist auf der Karte an drei Strichen zu erkennen und steht in der Gliederung unter dem Punkt.

Notizen (`_note`) aus Karten von MindAtom oder aus älteren Versionen bleiben in der Datei und erscheinen als individuelles Attribut „Notiz“.

## OPML

Geschrieben wird OPML 1.0, UTF-8. In dieser Version darf ein `outline`-Element beliebige Attribute haben.

| Was | Wo |
|---|---|
| Kurze Bezeichnung | `text` |
| Lange Bezeichnung | `_longText` |
| Kategorien | `category` mit den kurzen Bezeichnungen, mehrere mit Komma getrennt; eine kurze Bezeichnung darf deshalb kein Komma enthalten |
| Lange Bezeichnung, Icon und Farbe der Kategorien | `_categories` am ersten Hauptpunkt: `kurz\|lang\|Icon\|Farbe`, mit `;` getrennt |
| Attribute | unter ihrem Namen, zum Beispiel `url` oder `Kosten_pro_Jahr`; Zahlen mit Punkt, Datum als `JJJJ-MM-TT`, `created` nach RFC 822 |
| Auswahl und Typ der Attribute | `_attributes` am ersten Hauptpunkt: `Name\|Bezeichnung\|Typ\|angezeigt\|Werte\|Icon`, mit `;` getrennt |
| Eingeklappte Zweige | `expansionState` im Kopf |

Attribute und Kopfzeilen anderer Programme bleiben beim Speichern erhalten. Umgekehrt gilt das nicht immer: Andere Programme können
Kategorien beim Speichern verwerfen. Karten aus Version 1.0.0 (`_categoryColors`) werden weiter gelesen. Dateien in OPML 2.0 werden gelesen und als 1.0 gespeichert.

## Sicherungen

Ungespeicherte Änderungen sichert BullBrainDump alle 15 Sekunden und bietet sie nach einem Absturz an. Beim Speichern hebt es außerdem
den vorigen Stand auf, die letzten zehn je Datei. Beides liegt in `%LocalAppData%\BullBrainDump`.

## Datenschutz

BullBrainDump überträgt nichts ins Internet. Einstellungen und die Liste der letzten Karten liegen in `%AppData%\BullBrainDump\settings.json`.
Das Fenster „Test o365“ verbindet sich mit Microsoft 365, sobald dort eine SharePoint-Adresse eingetragen ist. Sonst verbinden sich nur `build.bat`, `push.bat` und das Setup mit GitHub, das Setup bei fehlendem .NET auch mit Microsoft. Der Knopf neben der Versionsnummer öffnet die Projektseite im Browser.

Sicherungen und die letzten zehn Stände jeder Karte liegen unverschlüsselt in `%LocalAppData%\BullBrainDump`, lesbar nur für das eigene Windows-Konto
und Administratoren. Wer eine vertrauliche Karte löscht, sollte dort auch ihre alten Stände löschen.

Eigene Karten kommen nicht auf GitHub: Die `.gitignore` schließt den Ordner `privat` und alle `.opml`-Dateien außer den Beispielen aus.

Links öffnet BullBrainDump nur, wenn sie mit `http`, `https` oder `mailto` beginnen. Dateien über 64 MB oder mit mehr als 200 Ebenen werden abgelehnt.

## Design

BullBrainDump verwendet die gemeinsame Vorlage `bullworks-design`: Farben, Bausteine, Fußzeile und Versionsanzeige. `build.bat` prüft bei jedem Bauen, ob es eine
neue Fassung gibt. Dateien in `Design`, die mit `bullworks-design/wpf:` beginnen, kommen aus der Vorlage und werden dabei ersetzt. Änderungen gehören in den Ordner `bullworks-design`.

## Aufbau

| Ordner | Inhalt |
|---|---|
| `Core` | Karte, OPML, Rückgängig, Filter, Suche, Sicherung (ohne Oberfläche) |
| `Views` | Startseite, Editor, Karte, Gliederung, Detailbereich, Eigenschaften |
| `Design` | Designvorlage und ihre Umsetzung für WPF |
| `installer` | Mini-Setup (Inno Setup) und das Laden von GitHub und Microsoft |
| `Assets` | Programmicon und Icons für Kategorien und Attribute |
| `Beispiele` | Beispielkarte |

## Lizenz

[PolyForm Strict 1.0.0](LICENSE)

Die Icons für Kategorien und Attribute sind [Google Material Symbols](https://fonts.google.com/icons) unter der
[Apache-Lizenz 2.0](Assets/Icons/LICENSE-material-symbols.txt).
