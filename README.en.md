# BullBrainDump

[Deutsche Version](README.md)

> ## ⬇️ Install: download and run [BullBrainDump-Setup.exe](https://github.com/bullworks-at/BullBrainDump/releases/latest/download/BullBrainDump-Setup.exe)
>
> That is all, no admin rights needed. The setup fetches the latest version from GitHub and, if missing, .NET 10 from Microsoft.

A Windows application (C#, WPF, .NET 10) for mind maps: get everything out of your head and onto a map. Map and outline sit side by side
and always show the same state. Files are plain [OPML](https://opml.org/), an open format many other programs can read. The user
interface is in German.

## Features

- Mind map and outline side by side, several main topics per map
- Detail panel with everything about the selected topic (short and long name, categories, attributes of your choice); docks to every
  edge and corner of the map and can be resized
- Categories with short name, long name, color and icon (almost 4000 Google Material Symbols), as a searchable list built for large
  numbers; managed under the gear icon, with a separate default list for new maps
- Attributes: show or hide the ones defined by OPML, or add your own with a type (text, long text, number, date, yes/no, link, list) and an icon
- Filter by one or more categories, or by topics without a category
- Search in text, categories and attributes
- Undo and redo, drag and drop, copy as indented text
- Automatic backup, and a warning when another program has changed the file
- Light and dark theme

## Installing and updating

Requires Windows 10 or 11 (64-bit) and an internet connection. The mini setup installs to `%LocalAppData%\Programs\BullBrainDump`. With the
“.opml files” box ticked, a double-click opens them in BullBrainDump. If another program was already set for them in Windows, do this once:
right-click the file → *Open with* → *Choose another app* → BullBrainDump → *Always*.

To update, run the setup again; it always fetches the latest version. Maps and settings are kept. Uninstall under *Settings → Apps*.

Windows warns about programs without a purchased certificate: “More info” → “Run anyway”. Only download the setup from the
[releases page](https://github.com/bullworks-at/BullBrainDump/releases).

## Build and run

Double-click `build.bat`. The finished program is `publish\BullBrainDump.exe`. You need the
[.NET 10 SDK](https://dotnet.microsoft.com/download). Try it with `Beispiele\Umzug.opml`.

## Keys

| Key | Action |
|---|---|
| Tab / Enter | New subtopic / new topic after this one |
| F2 or double-click | Edit text (Shift+Enter = new line, Esc = cancel) |
| Alt+Up / Alt+Down | Move topic up / down |
| Space | Collapse or expand branch |
| Ctrl+K | Assign category: type a name, press Enter |
| Ctrl+F | Search |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| F3 | Show or hide the outline on the left |
| F4 | Show or hide the detail panel |
| F5 | Switch the main area between the mind map and a table of all topics; in the table, type to replace a cell, F2 or Enter to edit it |
| Ctrl+0 / Ctrl+1 | Fit width / 100 % |

Ctrl+wheel zooms, the wheel alone scrolls, dragging the background (or holding Space) moves the view, dragging a topic moves it. Ctrl+click selects several topics,
Shift+click a whole branch.

## OPML

Files are written as OPML 1.0, which allows arbitrary attributes on `outline` elements: `text` for the short name, `_longText` for the long name, `category` for
the short names of categories (separated by commas), `_categories` on the first main topic for description, icon and color, `_attributes` in the same place for the attributes shown in the detail panel, and `expansionState` in the head for
collapsed branches. Attributes written by other programs are kept. Other programs may drop categories when they save the file.

## Privacy

BullBrainDump sends nothing to the internet. Backups are stored in `%LocalAppData%\BullBrainDump`, settings in
`%AppData%\BullBrainDump\settings.json`. Only `build.bat` and `push.bat` connect to GitHub.

## License

[PolyForm Strict 1.0.0](LICENSE). Category icons: Google Material Symbols,
[Apache License 2.0](Assets/Icons/LICENSE-material-symbols.txt).
