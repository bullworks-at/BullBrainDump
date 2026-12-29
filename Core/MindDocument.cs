using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace BullBrainDump.Core;

/// <summary>Der Inhalt einer Karte: ein oder mehrere Hauptpunkte und die Liste der Kategorien.</summary>
public sealed class MindDocument
{
    public List<Topic> Roots { get; } = new();
    public List<Category> Categories { get; } = new();

    /// <summary>Attribute für den Detailbereich: die eigenen und die angehakten aus der OPML-Spezifikation.</summary>
    public List<AttributeDefinition> Attributes { get; } = new();

    /// <summary>Beschreibung des Punkts für Karte und Gliederung; leer, wenn das Attribut nicht angehakt ist.</summary>
    public string Description(Topic topic) =>
        Attributes.Any(d => d.Name == "description" && d.Enabled) ? topic.Attribute("description") ?? "" : "";

    /// <summary>Titel aus dem OPML-Kopf; null = wie der erste Hauptpunkt.</summary>
    public string? Title { get; set; }

    /// <summary>Weitere Kopfzeilen der Datei, zum Beispiel dateCreated oder ownerName.</summary>
    public List<XElement> Head { get; } = new();

    public static MindDocument CreateNew(IEnumerable<Category>? categories = null, IEnumerable<AttributeDefinition>? attributes = null)
    {
        var doc = new MindDocument();
        doc.Roots.Add(new Topic("Neue Karte"));
        if (categories != null) doc.Categories.AddRange(categories);
        if (attributes != null) doc.Attributes.AddRange(attributes);
        doc.Head.Add(new XElement("dateCreated", OpmlFile.Date(DateTime.Now)));
        return doc;
    }

    public IEnumerable<Topic> All() => Roots.SelectMany(r => r.Branch());
    public Topic? Find(int id) => All().FirstOrDefault(t => t.Id == id);
    public Category? FindCategory(string name) => Categories.FirstOrDefault(c => Category.Same(c.Name, name));

    public Category EnsureCategory(string name)
    {
        Category? found = FindCategory(name);
        if (found != null) return found;
        var created = new Category(name, Category.NextColor(Categories));
        Categories.Add(created);
        return created;
    }

    /// <summary>Nimmt Kategorien, die nur an Punkten stehen, in die Liste auf.</summary>
    public void CollectCategories()
    {
        foreach (Topic t in All())
            for (int i = 0; i < t.Categories.Count; i++)
                t.Categories[i] = EnsureCategory(t.Categories[i]).Name;
    }

    /// <summary>So viele neu gefundene Attribute kommen gleich in den Detailbereich; bei mehr stehen sie vorerst nur ausgeblendet in der Liste.</summary>
    private const int MaxNewVisible = 30;

    /// <summary>
    /// Nimmt individuelle Attribute, die nur an Punkten stehen, in die Liste auf, zum Beispiel aus einem anderen Programm. Der Typ richtet sich nach den Werten.
    /// </summary>
    public void CollectAttributes()
    {
        HashSet<string> known = Attributes.Concat(AttributeDefinition.Standard).Select(d => d.Name).ToHashSet();
        var found = All().SelectMany(t => t.Extra)
            .Where(a => !a.IsNamespaceDeclaration && a.Name.NamespaceName.Length == 0 && a.Value.Length > 0 && !known.Contains(a.Name.LocalName))
            .GroupBy(a => a.Name.LocalName, a => a.Value).Where(g => OpmlFile.IsAllowed(g.Key)).ToList();
        HashSet<string> labels = Attributes.Concat(AttributeDefinition.Standard).Select(d => d.Label).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        foreach (var group in found)
        {
            string label = AttributeDefinition.LabelFrom(group.Key);
            if (!labels.Add(label)) label = group.Key; // zwei gleiche Bezeichnungen wären nicht zu unterscheiden
            Attributes.Add(new AttributeDefinition(group.Key, label, AttributeDefinition.GuessType(group.ToList()), found.Count <= MaxNewVisible));
        }
    }

    public void Detach(Topic topic)
    {
        if (topic.Parent != null) topic.Parent.Remove(topic);
        else Roots.Remove(topic);
    }

    public MindDocument Clone()
    {
        var copy = new MindDocument { Title = Title };
        copy.Roots.AddRange(Roots.Select(r => r.Clone(keepIds: true)));
        copy.Categories.AddRange(Categories);
        copy.Attributes.AddRange(Attributes);
        copy.Head.AddRange(Head.Select(h => new XElement(h)));
        return copy;
    }
}
