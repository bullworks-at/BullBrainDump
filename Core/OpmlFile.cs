using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace BullBrainDump.Core;

public sealed class OpmlException : Exception
{
    public OpmlException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>
/// Liest und schreibt OPML. Geschrieben wird immer Version 1.0: Dort darf ein outline-Element beliebige Attribute haben,
/// Version 2.0 würde für _longText, _categories und _attributes einen Namensraum verlangen, den andere Programme nicht lesen.
///   _longText        lange Bezeichnung des Punkts, die kurze steht in text
///   category         kurze Bezeichnungen der Kategorien des Punkts, mit Komma getrennt (so in OPML 2.0 festgelegt)
///   _categories      nur am ersten Hauptpunkt: alle Kategorien der Karte als kurz|lang|Icon|Farbe, mit ; getrennt
///   _attributes      nur am ersten Hauptpunkt: Attribute für den Detailbereich als Name|Bezeichnung|Typ|angezeigt|Werte|Icon, mit ; getrennt
///   _categoryColors  dasselbe in Version 1.0.0, nur kurz=Farbe; wird noch gelesen
///   expansionState   aufgeklappte Zeilen im Kopf (Teil der Spezifikation)
/// Unbekannte Attribute und Kopfzeilen bleiben erhalten.
/// </summary>
public static class OpmlFile
{
    private const string LongName = "_longText", ListName = "_categories", DefinitionsName = "_attributes", ColorsName = "_categoryColors", CategoryName = "category";

    public static MindDocument Read(byte[] bytes)
    {
        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
            using (var check = XmlReader.Create(new MemoryStream(bytes), settings))
                while (check.Read())
                    if (check.NodeType == XmlNodeType.Element && check.Depth > Topic.MaxLevels + 1) // Hauptpunkte stehen unter opml und body
                        throw new OpmlException($"Die Datei ist zu tief verschachtelt. Möglich sind {Topic.MaxLevels} Ebenen.");
            using var reader = XmlReader.Create(new MemoryStream(bytes), settings);
            return FromXml(XDocument.Load(reader));
        }
        catch (XmlException e)
        {
            throw new OpmlException("Die Datei ist kein gültiges OPML (XML-Fehler in Zeile " + e.LineNumber + ").", e);
        }
    }

    public static MindDocument FromXml(XDocument xml)
    {
        XElement? root = xml.Root;
        if (root?.Name.LocalName != "opml") throw new OpmlException("Die Datei ist kein OPML: Das Element <opml> fehlt.");
        XElement? body = root.Element("body");
        if (body == null) throw new OpmlException("Die OPML-Datei hat keinen Inhalt: Das Element <body> fehlt.");

        var doc = new MindDocument();
        string expansion = "";
        foreach (XElement item in root.Element("head")?.Elements() ?? Enumerable.Empty<XElement>())
        {
            if (item.Name == "title") doc.Title = item.Value.Trim();
            else if (item.Name == "expansionState") expansion = item.Value;
            else if (item.Name != "dateModified") doc.Head.Add(new XElement(item));
        }

        foreach (XElement outline in body.Elements("outline")) doc.Roots.Add(ReadTopic(outline, doc));
        if (doc.Roots.Count == 0) doc.Roots.Add(new Topic(string.IsNullOrEmpty(doc.Title) ? "Neue Karte" : doc.Title));
        if (string.IsNullOrEmpty(doc.Title) || doc.Title == doc.Roots[0].Text) doc.Title = null;
        doc.CollectCategories();
        doc.CollectAttributes();
        ApplyExpansion(doc, expansion);
        return doc;
    }

    private static Topic ReadTopic(XElement outline, MindDocument doc)
    {
        var topic = new Topic();
        foreach (XAttribute a in outline.Attributes())
        {
            if (a.IsNamespaceDeclaration) topic.Extra.Add(new XAttribute(a));
            else if (a.Name == "text") topic.Text = Lines(a.Value).Trim();
            else if (a.Name == LongName) topic.LongText = Lines(a.Value).Trim();
            else if (a.Name == ListName) ReadList(a.Value, doc);
            else if (a.Name == DefinitionsName) ReadDefinitions(a.Value, doc);
            else if (a.Name == ColorsName) ReadColors(a.Value, doc);
            else if (a.Name == CategoryName) topic.Categories.AddRange(ReadCategories(a.Value));
            else topic.Extra.Add(new XAttribute(a.Name, Lines(a.Value)));
        }
        foreach (XElement child in outline.Elements("outline")) topic.Add(ReadTopic(child, doc));
        return topic;
    }

    private static IEnumerable<string> ReadCategories(string value) => value.Split(',')
        .Select(Category.Clean).Where(c => c.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase);

    private static void ReadColors(string value, MindDocument doc)
    {
        foreach (string part in value.Split(','))
        {
            Match m = Regex.Match(part, @"^(.*)=(#[0-9a-fA-F]{6})\s*$", RegexOptions.Singleline);
            if (!m.Success) continue;
            string name = Category.Clean(m.Groups[1].Value);
            if (name.Length > 0 && doc.FindCategory(name) == null) doc.Categories.Add(new Category(name, m.Groups[2].Value.ToUpperInvariant()));
        }
    }

    private static void ReadList(string value, MindDocument doc)
    {
        foreach (string[] f in ReadFields(value, 4))
        {
            string name = Category.Clean(f[0]);
            if (name.Length == 0 || doc.FindCategory(name) != null) continue;
            doc.Categories.Add(new Category(name, Category.IsColor(f[3]) ? f[3].ToUpperInvariant() : Category.NextColor(doc.Categories),
                f[1].Trim(), Category.IsIcon(f[2]) ? f[2] : ""));
        }
    }

    private static string WriteList(MindDocument doc)
    {
        return string.Join(";", doc.Categories.Select(c => WriteFields(c.Name, c.Label, c.Icon, c.Color)));
    }

    private static void ReadDefinitions(string value, MindDocument doc)
    {
        foreach (string[] f in ReadFields(value, 5))
            if (IsAllowed(f[0]) && doc.Attributes.All(d => d.Name != f[0]) && Enum.TryParse(f[2], out AttributeType type) && Enum.IsDefined(type))
                doc.Attributes.Add(new AttributeDefinition(f[0], f[1], type, f[3] == "1", f[4],
                    f.Length > 5 ? f[5] : AttributeDefinition.Standard.FirstOrDefault(s => s.Name == f[0])?.Icon ?? "").Checked()); // bis 1.5.0 ohne Icon
    }

    private static string WriteDefinitions(MindDocument doc) =>
        string.Join(";", doc.Attributes.Select(d => WriteFields(d.Name, d.Label, d.Type.ToString(), d.Enabled ? "1" : "0", d.Options, d.Icon)));

    private static IEnumerable<string[]> ReadFields(string value, int count) => value.Split(';')
        .Select(e => e.Split('|').Select(p => p.Replace("%7C", "|").Replace("%3B", ";").Replace("%25", "%")).ToArray()).Where(f => f.Length >= count);

    private static string WriteFields(params string[] fields) =>
        string.Join("|", fields.Select(t => t.Replace("%", "%25").Replace("|", "%7C").Replace(";", "%3B").Replace('\n', ' ')));

    /// <summary>Kann ein Attribut dieses Namens im Detailbereich gepflegt werden? Einige haben schon eine eigene Bedeutung.</summary>
    public static bool IsAllowed(string name)
    {
        if (name.Length == 0 || name is "text" or LongName or CategoryName or ListName or ColorsName or DefinitionsName or "xmlns") return false;
        try
        {
            XmlConvert.VerifyNCName(name);
            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    private static string Lines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    public static byte[] Write(MindDocument doc, DateTime now)
    {
        using var stream = new MemoryStream();
        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true, IndentChars = "  ", NewLineChars = "\r\n" };
        using (var writer = XmlWriter.Create(stream, settings)) ToXml(doc, now).Save(writer);
        return stream.ToArray();
    }

    public static XDocument ToXml(MindDocument doc, DateTime now)
    {
        var head = new XElement("head", new XElement("title", Valid(doc.Title ?? doc.Roots[0].Text)));
        head.Add(doc.Head.Select(h => new XElement(h)));
        head.Add(new XElement("dateModified", Date(now)));
        if (doc.All().Any(t => t.Collapsed && t.Children.Count > 0)) head.Add(new XElement("expansionState", Expansion(doc)));

        var body = new XElement("body", doc.Roots.Select(WriteTopic));
        if (doc.Categories.Count > 0)
            body.Elements().First().SetAttributeValue(ListName, Valid(WriteList(doc)));
        if (doc.Attributes.Count > 0) body.Elements().First().SetAttributeValue(DefinitionsName, Valid(WriteDefinitions(doc)));
        return new XDocument(new XDeclaration("1.0", "UTF-8", null), new XElement("opml", new XAttribute("version", "1.0"), head, body));
    }

    /// <summary>Datum nach RFC 822, wie in der Spezifikation.</summary>
    public static string Date(DateTime time) => time.ToUniversalTime().ToString("r", CultureInfo.InvariantCulture);

    private static XElement WriteTopic(Topic topic)
    {
        var outline = new XElement("outline", new XAttribute("text", Valid(topic.Text)));
        if (topic.LongText.Length > 0) outline.Add(new XAttribute(LongName, Valid(topic.LongText)));
        if (topic.Categories.Count > 0) outline.Add(new XAttribute(CategoryName, Valid(string.Join(",", topic.Categories))));
        foreach (XAttribute a in topic.Extra) outline.Add(a.IsNamespaceDeclaration ? new XAttribute(a) : new XAttribute(a.Name, Valid(a.Value)));
        foreach (Topic child in topic.Children) outline.Add(WriteTopic(child));
        return outline;
    }

    /// <summary>Entfernt Steuerzeichen, die in XML nicht erlaubt sind (kommen beim Einfügen aus anderen Programmen vor).</summary>
    private static string Valid(string text)
    {
        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            if (i + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[i + 1], text[i])) result.Append(text[i]).Append(text[++i]);
            else if (XmlConvert.IsXmlChar(text[i])) result.Append(text[i]);
        }
        return result.ToString();
    }

    // expansionState: Nummern der aufgeklappten Zeilen, gezählt über die jeweils sichtbaren Zeilen ab 1

    private static string Expansion(MindDocument doc)
    {
        var expanded = new List<int>();
        int line = 0;
        void Visit(Topic t)
        {
            line++;
            if (t.Collapsed || t.Children.Count == 0) return;
            expanded.Add(line);
            foreach (Topic child in t.Children) Visit(child);
        }
        doc.Roots.ForEach(Visit);
        return string.Join(",", expanded);
    }

    private static void ApplyExpansion(MindDocument doc, string state)
    {
        var expanded = new HashSet<int>();
        foreach (string part in state.Split(','))
            if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) expanded.Add(n);
        if (expanded.Count == 0) return; // leer oder nicht vorhanden: alles aufgeklappt

        int line = 0;
        void Visit(Topic t, bool visible)
        {
            if (visible) line++;
            t.Collapsed = visible && t.Children.Count > 0 && !expanded.Contains(line);
            bool open = visible && !t.Collapsed;
            foreach (Topic child in t.Children) Visit(child, open);
        }
        foreach (Topic root in doc.Roots) Visit(root, true);
    }
}
