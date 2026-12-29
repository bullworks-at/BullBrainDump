using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml;

namespace BullBrainDump.Core;

/// <summary>Wie ein Attribut im Detailbereich eingegeben wird.</summary>
public enum AttributeType { Text, LongText, Number, Date, YesNo, Link, Choice }

/// <summary>
/// Ein Attribut, das im Detailbereich an jedem Punkt gepflegt werden kann. Name steht in der OPML-Datei, Label in der Oberfläche.
/// Options sind die Werte einer Auswahlliste, mit Komma getrennt, Icon ist der Name eines Google-Icons.
/// </summary>
public sealed record AttributeDefinition(string Name, string Label, AttributeType Type, bool Enabled = true, string Options = "", string Icon = "")
{
    /// <summary>
    /// Attribute eines outline-Elements laut OPML-Spezifikation. Sie stehen fest in der Liste: ein- und ausblenden und ein anderes Icon, sonst nichts.
    /// text und category haben im Detailbereich eigene Felder, isBreakpoint (für Programmcode) fehlt mit Absicht.
    /// </summary>
    public static readonly IReadOnlyList<AttributeDefinition> Standard = new AttributeDefinition[]
    {
        new("created", "Erstellt am", AttributeType.Date, false, "", "calendar_today"),
        new("description", "Beschreibung", AttributeType.LongText, false, "", "notes"),
        new("htmlUrl", "Webseite", AttributeType.Link, false, "", "public"),
        new("isComment", "Kommentar", AttributeType.YesNo, false, "", "comment"),
        new("language", "Sprache", AttributeType.Text, false, "", "language"),
        new("title", "Titel", AttributeType.Text, false, "", "title"),
        new("type", "Art", AttributeType.Text, false, "", "label"),
        new("url", "Link", AttributeType.Link, false, "", "link"),
        new("version", "Version", AttributeType.Text, false, "", "history"),
        new("xmlUrl", "Feed-Adresse", AttributeType.Link, false, "", "rss_feed"),
    };

    public static readonly IReadOnlyList<(AttributeType Type, string Text)> Types = new[]
    {
        (AttributeType.Text, "Text"), (AttributeType.LongText, "Langer Text"), (AttributeType.Number, "Zahl"), (AttributeType.Date, "Datum"),
        (AttributeType.YesNo, "Ja / Nein"), (AttributeType.Link, "Link"), (AttributeType.Choice, "Auswahlliste"),
    };

    [System.Text.Json.Serialization.JsonIgnore] public bool IsStandard => Standard.Any(s => s.Name == Name);
    [System.Text.Json.Serialization.JsonIgnore] public string TypeText => Types.First(t => t.Type == Type).Text;

    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<string> Choices => Options.Split(',').Select(o => o.Trim()).Where(o => o.Length > 0).Distinct().ToList();

    /// <summary>Gelesene Angaben in Ordnung bringen: Bei den vorgegebenen zählen nur Sichtbarkeit und Icon.</summary>
    public AttributeDefinition Checked()
    {
        string icon = Icon != null && Category.IsIcon(Icon) ? Icon : "";
        return Standard.FirstOrDefault(s => s.Name == Name) is AttributeDefinition standard
            ? standard with { Enabled = Enabled, Icon = icon }
            : this with { Label = string.IsNullOrWhiteSpace(Label) ? Name : Label.Trim(), Options = Options ?? "", Icon = icon };
    }

    public static IEnumerable<AttributeDefinition> Sort(IEnumerable<AttributeDefinition> list) =>
        list.OrderBy(d => d.Label, StringComparer.CurrentCultureIgnoreCase).ThenBy(d => d.Name, StringComparer.Ordinal);

    /// <summary>
    /// Macht aus einer Bezeichnung einen Attributnamen, wie XML ihn erlaubt: „Kosten pro Jahr“ wird „Kosten_pro_Jahr“.
    /// Leer, wenn nichts Brauchbares übrig bleibt.
    /// </summary>
    public static string NameFrom(string label)
    {
        var name = new StringBuilder();
        foreach (char c in label.Trim())
            if (char.IsWhiteSpace(c) || c is '/' or '\\') name.Append('_');
            else if (XmlConvert.IsNCNameChar(c)) name.Append(c);
        if (name.Length == 0 || name.ToString().All(c => c == '_')) return "";
        if (!XmlConvert.IsStartNCNameChar(name[0]) || name.ToString().StartsWith("xml", StringComparison.OrdinalIgnoreCase)) name.Insert(0, '_');
        return name.ToString();
    }

    // ---------- Werte: in der Datei unabhängig von Sprache und Zeitzone, in der Oberfläche in der des Benutzers ----------

    /// <summary>created verlangt laut Spezifikation RFC 822 mit Uhrzeit, eigene Datumsfelder stehen als JJJJ-MM-TT in der Datei.</summary>
    private bool WithTime => Name == "created";

    public string Display(string stored)
    {
        if (Type == AttributeType.Date && ParseStoredDate(stored) is DateTime date) return FormatDate(date);
        if (Type == AttributeType.Number && double.TryParse(stored, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
            return number.ToString("0.##########", CultureInfo.CurrentCulture);
        if (Type == AttributeType.YesNo) return stored.Equals("true", StringComparison.OrdinalIgnoreCase) ? "Ja" : "Nein";
        return stored;
    }

    /// <summary>Eingabe in den Wert für die Datei umwandeln; null, wenn sie nicht zum Typ passt.</summary>
    public string? Parse(string entered)
    {
        string text = entered.Trim();
        if (text.Length == 0) return "";
        switch (Type)
        {
            case AttributeType.Number:
                return double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double number) && double.IsFinite(number)
                    ? number.ToString("0.##########", CultureInfo.InvariantCulture) : null;
            case AttributeType.Date:
                return DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.AssumeLocal, out DateTime date) ? StoreDate(date) : null;
            default:
                return entered;
        }
    }

    public string StoreDate(DateTime date) => WithTime ? OpmlFile.Date(date) : date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string FormatDate(DateTime date) => date.ToString(WithTime ? "g" : "d", CultureInfo.CurrentCulture);

    public static DateTime? ParseStoredDate(string stored) =>
        DateTime.TryParse(stored, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTime date) ? date : null;
}
