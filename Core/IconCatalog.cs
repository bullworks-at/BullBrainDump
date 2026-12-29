using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace BullBrainDump.Core;

/// <summary>
/// Google Material Symbols (Rounded, gefüllt), Apache-Lizenz 2.0. Die Datei liegt in der EXE: je Zeile Name und SVG-Pfad.
/// Die Namen sind englisch; für die Suche gibt es dazu häufige deutsche Begriffe.
/// </summary>
public static class IconCatalog
{
    private static readonly Lazy<Dictionary<string, string>> Paths = new(Load);

    /// <summary>Alle Namen, alphabetisch.</summary>
    public static IEnumerable<string> Names => Paths.Value.Keys;

    /// <summary>SVG-Pfad im Feld 0 -960 960 960 oder null.</summary>
    public static string? Path(string name) => Paths.Value.GetValueOrDefault(name);

    private static Dictionary<string, string> Load()
    {
        using Stream packed = typeof(IconCatalog).Assembly.GetManifestResourceStream("material-symbols.txt.gz")
            ?? throw new InvalidOperationException("Die Icons fehlen in der Anwendung.");
        using var reader = new StreamReader(new GZipStream(packed, CompressionMode.Decompress));
        var paths = new Dictionary<string, string>(4000);
        while (reader.ReadLine() is string line)
            if (line.IndexOf('\t') is int tab and > 0) paths[line[..tab]] = line[(tab + 1)..];
        return paths;
    }

    /// <summary>Ohne Suchbegriff eine Auswahl häufiger Icons, sonst alle passenden, die besten zuerst.</summary>
    public static List<string> Search(string query)
    {
        string[] words = query.Trim().ToLowerInvariant().Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return Common.Where(Paths.Value.ContainsKey).ToList();
        var terms = words.Select(w => (Word: w, English: German.Where(g => g.Key.StartsWith(w, StringComparison.Ordinal)).SelectMany(g => g.Value.Split(' ')).ToHashSet())).ToList();

        // 0 = ganzer Name oder deutscher Begriff, 1 = ganzes Wort im Namen, 2 = Wortanfang, 3 = irgendwo
        int Rank(string name)
        {
            string[] parts = name.Split('_');
            int worst = 0;
            foreach (var (word, english) in terms)
            {
                int rank = name == word || english.Contains(name) ? 0
                    : parts.Contains(word) || parts.Any(english.Contains) ? 1
                    : parts.Any(p => p.StartsWith(word, StringComparison.Ordinal)) ? 2
                    : word.Length > 2 && name.Contains(word, StringComparison.Ordinal) ? 3 : -1;
                if (rank < 0) return -1;
                worst = Math.Max(worst, rank);
            }
            return worst;
        }
        return Names.Select(n => (Name: n, Rank: Rank(n))).Where(x => x.Rank >= 0)
            .OrderBy(x => x.Rank).ThenBy(x => x.Name.Length).ThenBy(x => x.Name, StringComparer.Ordinal).Select(x => x.Name).ToList();
    }

    private static readonly string[] Common =
    {
        "apartment", "computer", "group", "person", "engineering", "handyman", "build", "construction", "factory", "warehouse",
        "dns", "router", "lan", "wifi", "hub", "storage", "cloud", "security", "lock", "key",
        "badge", "videocam", "call", "support_agent", "local_fire_department", "bolt", "thermostat", "water_drop", "elevator", "door_front",
        "train", "directions_car", "local_shipping", "map", "location_on", "home", "domain", "store", "meeting_room", "event",
        "schedule", "alarm", "flag", "star", "favorite", "bookmark", "label", "priority_high", "warning", "error",
        "info", "help", "lightbulb", "check_circle", "cancel", "block", "pending", "hourglass_top", "task_alt", "checklist",
        "assignment", "description", "folder", "inventory_2", "shopping_cart", "payments", "euro", "receipt_long", "contract", "gavel",
        "account_balance", "school", "science", "psychology", "forum", "mail", "print", "settings", "code", "bug_report",
        "database", "analytics", "trending_up", "speed", "eco", "recycling", "public", "language", "visibility", "photo_camera",
        "palette", "music_note", "restaurant", "medical_services", "health_and_safety", "pets", "sports_esports", "rocket_launch", "celebration", "handshake",
    };

    /// <summary>Deutscher Begriff → Wörter in den englischen Namen.</summary>
    private static readonly Dictionary<string, string> German = new()
    {
        ["abfall"] = "delete recycling", ["ablage"] = "folder inventory archive", ["achtung"] = "warning priority_high", ["akku"] = "battery", ["alarm"] = "alarm notifications siren",
        ["analyse"] = "analytics query_stats monitoring", ["anlage"] = "factory precision_manufacturing", ["antenne"] = "cell_tower antenna", ["apotheke"] = "pharmacy", ["arbeit"] = "work", ["archiv"] = "archive inventory",
        ["arzt"] = "stethoscope medical", ["aufgabe"] = "task assignment checklist", ["aufzug"] = "elevator", ["auge"] = "visibility eye", ["ausweis"] = "badge id", ["auto"] = "car",
        ["bahn"] = "train tram railway", ["bank"] = "account_balance", ["batterie"] = "battery", ["bau"] = "construction architecture", ["baum"] = "park forest nature", ["bearbeiten"] = "edit",
        ["benutzer"] = "person account", ["berg"] = "landscape mountain", ["bericht"] = "report summarize description", ["besprechung"] = "meeting_room groups", ["bestellung"] = "shopping_cart orders", ["bild"] = "image photo",
        ["blitz"] = "bolt flash", ["blume"] = "local_florist", ["brand"] = "local_fire_department fire", ["brief"] = "mail", ["buch"] = "book menu_book", ["büro"] = "apartment corporate_fare desk",
        ["bus"] = "directions_bus", ["computer"] = "computer desktop laptop", ["dach"] = "roofing", ["datei"] = "description draft file", ["daten"] = "database storage", ["datenbank"] = "database", ["datum"] = "calendar event",
        ["diagramm"] = "chart bar_chart", ["dokument"] = "description article", ["drucker"] = "print", ["dusche"] = "shower", ["einkauf"] = "shopping", ["einstellung"] = "settings tune", ["energie"] = "bolt energy", ["erledigt"] = "check_circle task_alt done",
        ["essen"] = "restaurant", ["fabrik"] = "factory", ["fahne"] = "flag", ["fahrrad"] = "bike pedal_bike", ["familie"] = "family_restroom", ["farbe"] = "palette format_paint", ["fehler"] = "error bug_report", ["fenster"] = "window",
        ["fernseher"] = "tv", ["feuer"] = "fire local_fire_department", ["filter"] = "filter", ["finanzen"] = "payments account_balance savings", ["firewall"] = "security shield", ["firma"] = "business apartment domain", ["flagge"] = "flag", ["flugzeug"] = "flight",
        ["foto"] = "photo camera", ["frage"] = "help question", ["garten"] = "yard grass", ["gebäude"] = "apartment domain location_city", ["gefahr"] = "warning dangerous", ["geld"] = "payments euro money", ["gerät"] = "devices", ["geschenk"] = "redeem featured_seasonal_and_gifts",
        ["gesetz"] = "gavel balance", ["gespräch"] = "forum chat", ["gesundheit"] = "health favorite", ["glocke"] = "notifications", ["gruppe"] = "group groups", ["hand"] = "hand pan_tool", ["haus"] = "home house", ["heizung"] = "thermostat heat",
        ["herz"] = "favorite heart", ["hilfe"] = "help support", ["hund"] = "pets", ["idee"] = "lightbulb", ["information"] = "info", ["internet"] = "public language", ["kabel"] = "cable", ["kaffee"] = "coffee", ["kalender"] = "calendar event",
        ["kamera"] = "camera videocam", ["karte"] = "map", ["katze"] = "pets", ["kiste"] = "package inventory", ["klima"] = "ac_unit hvac", ["koffer"] = "luggage work", ["kopf"] = "psychology face", ["kosten"] = "payments euro", ["krank"] = "sick", ["kunde"] = "person support_agent",
        ["küche"] = "kitchen countertops", ["labor"] = "science", ["lager"] = "warehouse inventory", ["lampe"] = "lightbulb light", ["lautsprecher"] = "speaker volume campaign", ["leiter"] = "tools_ladder", ["licht"] = "light lightbulb", ["lieferung"] = "local_shipping", ["liste"] = "list checklist",
        ["lkw"] = "local_shipping", ["löschen"] = "delete", ["lüftung"] = "mode_fan air", ["maschine"] = "precision_manufacturing", ["medizin"] = "medical medication", ["mensch"] = "person", ["mitarbeiter"] = "badge groups engineering", ["mikrofon"] = "mic", ["musik"] = "music",
        ["müll"] = "delete recycling", ["nachricht"] = "chat mail sms", ["natur"] = "nature eco forest", ["netzwerk"] = "lan hub router network", ["notfall"] = "emergency sos", ["notiz"] = "note sticky_note", ["ordner"] = "folder", ["ort"] = "location_on place", ["paket"] = "package",
        ["parken"] = "parking", ["person"] = "person", ["pfeil"] = "arrow", ["pflanze"] = "potted_plant eco", ["plan"] = "map architecture event_note", ["planung"] = "architecture calendar", ["polizei"] = "local_police", ["präsentation"] = "slideshow co_present", ["problem"] = "report warning", ["produktion"] = "factory manufacturing",
        ["projekt"] = "assignment rocket_launch", ["prüfung"] = "fact_check rule", ["rad"] = "settings bike", ["rakete"] = "rocket", ["rechner"] = "calculate computer", ["rechnung"] = "receipt request_quote", ["recht"] = "gavel balance", ["reise"] = "travel luggage flight", ["reparatur"] = "build handyman", ["roboter"] = "robot smart_toy",
        ["schere"] = "content_cut", ["schiff"] = "directions_boat", ["schild"] = "shield", ["schloss"] = "lock", ["schlüssel"] = "key vpn_key", ["schnee"] = "ac_unit snowing", ["schranke"] = "gate parking", ["schraube"] = "build tools", ["schule"] = "school", ["schutz"] = "shield security", ["server"] = "dns storage host",
        ["sicherheit"] = "security shield lock", ["software"] = "terminal code apps", ["sonne"] = "sunny", ["speichern"] = "save", ["spiel"] = "sports_esports casino", ["sport"] = "sports fitness_center", ["sprache"] = "language translate", ["standort"] = "location_on place", ["haken"] = "check done task_alt", ["etikett"] = "label sell tag", ["stern"] = "star", ["steuer"] = "receipt percent",
        ["stopp"] = "block stop_circle front_hand", ["straße"] = "road", ["strom"] = "bolt electric power", ["suche"] = "search", ["team"] = "groups diversity", ["technik"] = "engineering precision_manufacturing", ["telefon"] = "call phone mobile", ["temperatur"] = "thermostat", ["termin"] = "event schedule", ["test"] = "science labs",
        ["tier"] = "pets", ["tor"] = "garage gate", ["treppe"] = "stairs", ["tür"] = "door", ["uhr"] = "schedule watch alarm", ["umwelt"] = "eco recycling", ["update"] = "update", ["urlaub"] = "beach_access", ["verbindung"] = "link cable", ["verbot"] = "block", ["verkehr"] = "traffic", ["vertrag"] = "contract handshake",
        ["video"] = "videocam movie", ["virus"] = "coronavirus", ["wald"] = "forest", ["warten"] = "hourglass pending", ["wartung"] = "build handyman engineering", ["wasser"] = "water", ["werkstatt"] = "handyman garage", ["werkzeug"] = "build handyman construction", ["wetter"] = "cloudy sunny thunderstorm rainy", ["wichtig"] = "priority_high star",
        ["wissen"] = "school menu_book psychology", ["wlan"] = "wifi", ["wohnung"] = "apartment home", ["wolke"] = "cloud", ["zahl"] = "123 pin", ["zeit"] = "schedule timer hourglass", ["ziel"] = "flag target sports_score", ["zug"] = "train", ["zutritt"] = "badge door key", ["zähler"] = "speed counter gas_meter",
    };
}
