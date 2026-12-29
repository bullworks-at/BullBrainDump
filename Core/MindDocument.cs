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
