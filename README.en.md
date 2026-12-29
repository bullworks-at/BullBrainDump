# BullBrainDump

[Deutsche Version](README.md)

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
