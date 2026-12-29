# BullBrainDump

[English version](README.en.md)

Windows-Anwendung (C#, WPF, .NET 10) für Mindmaps: Alles aus dem Kopf in eine Karte. Karte und Gliederung stehen nebeneinander
und zeigen immer denselben Stand. Das Dateiformat ist [OPML](https://opml.org/), ein offenes Format, das viele andere Programme lesen.

## Funktionen

- Mindmap und Gliederung nebeneinander, mehrere Hauptpunkte je Karte
- Kurze und lange Bezeichnung je Punkt: Die kurze steht auf der Karte, die lange erscheint beim Darüberfahren
- Detailbereich mit den Angaben zum ausgewählten Punkt: kurze und lange Bezeichnung, Kategorien und wählbare Attribute. Er lässt sich an jeden Rand und in jede Ecke der Karte ziehen und in der Größe ändern
- Kategorien mit kurzer und langer Bezeichnung, Farbe und Icon (fast 4000 Google Material Symbols, Suche auf Deutsch und Englisch), als
  durchsuchbare Liste auch für viele Kategorien geeignet und vielen Punkten auf einmal zuweisbar
- Attribute nach Wahl: die von OPML vorgegebenen zum Ein- und Ausblenden und eigene mit Typ (Text, langer Text, Zahl, Datum, Ja / Nein, Link, Auswahlliste)
- Filter nach einer oder mehreren Kategorien oder nach Punkten ohne Kategorie
- Suche in kurzer und langer Bezeichnung, Kategorien und Attributen
- Rückgängig und Wiederholen, Verschieben mit der Maus, Kopieren als eingerückter Text
- Automatische Sicherung und Warnung, wenn ein anderes Programm die Datei geändert hat
- Hell und Dunkel

## Bauen und starten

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
| Strg+0 / Strg+1 | Seitenbreite / 100 % |
| Strg+Plus / Strg+Minus | Zoomen in Zehnerschritten |

**Maus auf der Karte:** Strg+Mausrad zoomt, das Mausrad allein bewegt die Ansicht (mit Umschalt seitwärts). Ziehen am Hintergrund oder mit der
mittleren Taste verschiebt sie, Doppelklick auf den Hintergrund zeigt die ganze Karte.
Einen Punkt ziehen hängt ihn um: in die Mitte eines anderen Punkts als Unterpunkt, an dessen oberen oder unteren Rand davor oder danach.
Strg+Klick wählt mehrere Punkte aus, Umschalt+Klick den ganzen Zweig. Ein Rechtsklick auf einen Punkt klappt seinen Zweig ein oder aus und bietet weitere Befehle.

**Fußzeile:** Links steht der Stand der Karte, rechts die Standard-Fußzeile aus `bullworks-design`: Verschieben, Ganzer Bildschirm, Seitenbreite,
100 % und Zoom von 10 bis 400 %. Eine Einpassung bleibt aktiv, bis man selbst zoomt.

**Detailbereich:** An der Titelzeile ziehen. An einem Rand rückt die Karte zur Seite, in einer Ecke oder frei schwebend liegt er darüber. Die Größe
ändert man an den freien Seiten und Ecken. Das Menü „…“ bietet dieselben Plätze.

**Kategorien:** Im Detailbereich ist „Kategorien“ eine Auswahlliste mit Mehrfachauswahl; die Haken gelten für alle ausgewählten Punkte.
Kategorien, die nur ein Teil der Auswahl hat, sind blass. Eintippen und Enter legt neue an. Die gleiche Liste in der Werkzeugleiste filtert die
Karte. „Kategorien pflegen“ oder das Zahnrad rechts oben öffnet die Eigenschaften mit kurzer und langer Bezeichnung, Farbe und Icon.
Die „Vorgabe für neue Karten“ ist eine eigene Liste, die jede neue Karte mitbekommt; beide Listen lassen sich ineinander übernehmen.
Bekommt eine Kategorie eine kurze Bezeichnung, die es schon gibt, legt BullBrainDump beide auf Wunsch zusammen.

**Attribute:** In den Eigenschaften unter „Attribute“ lässt sich festlegen, welche Felder im Detailbereich unter den Kategorien stehen,
für die offene Karte oder als Vorgabe für neue Karten. Die Felder sind alphabetisch sortiert, leere Felder kommen nicht in die Datei.
Art, Beschreibung, Erstellt am, Feed-Adresse, Kommentar, Link, Sprache, Titel, Version und Webseite stehen fest in der Liste: Das Auge blendet sie ein und aus,
ändern oder löschen lassen sie sich nicht. Ein eigenes Icon kann jedes Attribut haben.
Beim Ausblenden eines befüllten Attributs fragt BullBrainDump nach und nennt die Zahl der befüllten Knoten. Die Werte bleiben in der Datei.
Eine „Beschreibung“ ist auf der Karte an drei Strichen zu erkennen und steht in der Gliederung unter dem Punkt.

Notizen (`_note`) aus Karten von MindAtom oder aus älteren Versionen bleiben in der Datei. Unter „Meine Attribute“ steht dann `_note` zum Anhaken.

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
Nur `build.bat` und `push.bat` verbinden sich mit GitHub.

Sicherungen und die letzten zehn Stände jeder Karte liegen unverschlüsselt in `%LocalAppData%\BullBrainDump`, lesbar nur für das eigene Windows-Konto
und Administratoren. Wer eine vertrauliche Karte löscht, sollte dort auch ihre alten Stände löschen.

Eigene Karten kommen nicht auf GitHub: Die `.gitignore` schließt den Ordner `privat` und alle `.opml`-Dateien außer den Beispielen aus.

Links öffnet BullBrainDump nur, wenn sie mit `http`, `https` oder `mailto` beginnen. Dateien über 64 MB oder mit mehr als 200 Ebenen werden abgelehnt.

## Design

BullBrainDump verwendet die gemeinsame Vorlage `bullworks-design`. `build.bat` prüft bei jedem Bauen, ob es eine neue Fassung gibt.

## Aufbau

| Ordner | Inhalt |
|---|---|
| `Core` | Karte, OPML, Rückgängig, Filter, Suche, Sicherung (ohne Oberfläche) |
| `Views` | Startseite, Editor, Karte, Gliederung, Detailbereich, Eigenschaften |
| `Design` | Designvorlage und ihre Umsetzung für WPF |
| `Assets` | Programmicon und Icons für Kategorien und Attribute |
| `Beispiele` | Beispielkarte |

## Lizenz

[PolyForm Strict 1.0.0](LICENSE)

Die Icons für Kategorien und Attribute sind [Google Material Symbols](https://fonts.google.com/icons) unter der
[Apache-Lizenz 2.0](Assets/Icons/LICENSE-material-symbols.txt).
