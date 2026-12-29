using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Xml.Linq;

namespace BullBrainDump.Core;

/// <summary>Ein Punkt der Karte, entspricht einem outline-Element in OPML.</summary>
public sealed class Topic
{
    /// <summary>
    /// So viele Ebenen darf eine Karte haben. Karte und Gliederung arbeiten rekursiv: Eine absichtlich endlos verschachtelte Datei
    /// würde das Programm sonst ohne Fehlermeldung beenden.
    /// </summary>
    public const int MaxLevels = 200;

    private static int _lastId;
    private readonly List<Topic> _children = new();

    public Topic(string text = "") : this(Interlocked.Increment(ref _lastId)) => Text = text;
    private Topic(int id) => Id = id;

    /// <summary>Nur zur Laufzeit; bleibt beim Rückgängigmachen gleich, damit die Auswahl erhalten bleibt.</summary>
    public int Id { get; }
    /// <summary>Die kurze Bezeichnung, sie steht auf der Karte.</summary>
    public string Text { get; set; } = "";

    /// <summary>Die lange Bezeichnung.</summary>
    public string LongText { get; set; } = "";
    public List<string> Categories { get; } = new();
    public bool Collapsed { get; set; }

    /// <summary>Attribute anderer Programme: werden unverändert wieder gespeichert.</summary>
    public List<XAttribute> Extra { get; } = new();

    public string? Attribute(string name) => Extra.FirstOrDefault(a => a.Name == name)?.Value;

    public Topic? Parent { get; private set; }
    public IReadOnlyList<Topic> Children => _children;

    public void Insert(int index, Topic child)
    {
        child.Parent = this;
        _children.Insert(Math.Clamp(index, 0, _children.Count), child);
    }

    public void Add(Topic child) => Insert(_children.Count, child);

    public void Remove(Topic child)
    {
        if (_children.Remove(child)) child.Parent = null;
    }

    public int IndexOf(Topic child) => _children.IndexOf(child);

    public bool HasCategory(string name) => Categories.Any(c => Category.Same(c, name));

    /// <summary>Der Punkt selbst und alles darunter, in der Reihenfolge der Gliederung.</summary>
    public IEnumerable<Topic> Branch()
    {
        yield return this;
        foreach (Topic child in _children)
            foreach (Topic t in child.Branch())
                yield return t;
    }

    /// <summary>Ebene des Punkts, Hauptpunkte haben 1.</summary>
    public int Level => Ancestors().Count() + 1;

    /// <summary>Anzahl der Ebenen des Zweigs, ohne Unterpunkte 1.</summary>
    public int Height => _children.Count == 0 ? 1 : _children.Max(c => c.Height) + 1;

    public IEnumerable<Topic> Ancestors()
    {
        for (Topic? t = Parent; t != null; t = t.Parent) yield return t;
    }

    /// <summary>Tiefe Kopie. keepIds: für Rückgängig; ohne: für Kopieren und Einfügen.</summary>
    public Topic Clone(bool keepIds)
    {
        Topic copy = keepIds ? new Topic(Id) : new Topic();
        copy.Text = Text;
        copy.LongText = LongText;
        copy.Collapsed = Collapsed;
        copy.Categories.AddRange(Categories);
        copy.Extra.AddRange(Extra.Select(a => new XAttribute(a)));
        foreach (Topic child in _children) copy.Add(child.Clone(keepIds));
        return copy;
    }
}

/// <summary>
/// Eine Kategorie: Name ist die kurze Bezeichnung und der Schlüssel (Groß- und Kleinschreibung zählt nicht), Label die lange Bezeichnung,
/// Icon der Name eines Symbols aus Material Symbols oder leer, Color #RRGGBB.
/// </summary>
public sealed record Category(string Name, string Color, string Label = "", string Icon = "")
{
    // Kräftige, gut unterscheidbare Farben, die auf hellem und dunklem Grund sichtbar sind
    public static readonly string[] Palette =
    {
        "#3F51B5", "#EF6C00", "#2E9E4F", "#C2185B", "#00897B", "#8E5BD0", "#D4A017", "#0288D1",
        "#D32F2F", "#7A9A01", "#8D6E63", "#5C7C99", "#E573A6", "#26A69A", "#B26A00", "#6D7681",
    };

    public static bool Same(string a, string b) => string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase);

    /// <summary>Das Komma trennt im OPML-Attribut category die Kategorien und ist im Namen nicht erlaubt. Schrägstriche bleiben (Unterkategorien).</summary>
    public static string Clean(string name) =>
        string.Join(" ", name.Replace(',', ' ').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Kurze und, falls vorhanden, lange Bezeichnung.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string FullName => Label.Length > 0 ? $"{Name} – {Label}" : Name;

    public static bool IsColor(string color) => System.Text.RegularExpressions.Regex.IsMatch(color, @"^#[0-9a-fA-F]{6}\z");
    public static bool IsIcon(string icon) => System.Text.RegularExpressions.Regex.IsMatch(icon, @"^[a-z0-9_]*\z");

    /// <summary>Ist auf dieser Farbe weiße Schrift besser lesbar als dunkle?</summary>
    public static bool NeedsWhite(string color)
    {
        static double Part(string hex)
        {
            double c = Convert.ToInt32(hex, 16) / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        double light = 0.2126 * Part(color[1..3]) + 0.7152 * Part(color[3..5]) + 0.0722 * Part(color[5..7]);
        return light < 0.32;
    }

    /// <summary>Nächste freie Farbe. Sind alle vergeben, werden weitere Farbtöne berechnet.</summary>
    public static string NextColor(IReadOnlyCollection<Category> used)
    {
        foreach (string color in Palette)
            if (used.All(c => !c.Color.Equals(color, StringComparison.OrdinalIgnoreCase))) return color;
        return FromHue(used.Count * 137.508 % 360);
    }

    private static string FromHue(double hue)
    {
        const double saturation = 0.6, light = 0.48;
        double amplitude = saturation * Math.Min(light, 1 - light);
        int Part(double n)
        {
            double k = (n + hue / 30) % 12;
            return (int)Math.Round(255 * (light - amplitude * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1))));
        }
        return $"#{Part(0):X2}{Part(8):X2}{Part(4):X2}";
    }
}
