using System;
using System.Collections.Generic;
using System.Linq;

namespace BullBrainDump.Core;

/// <summary>Eine Liste von Kategorien, die sich pflegen lässt: die der offenen Karte oder die Vorgabe für neue Karten.</summary>
public interface ICategorySource
{
    IReadOnlyList<Category> List { get; }

    /// <summary>Wie viele Punkte die Kategorie haben; null, wenn es keine Punkte gibt.</summary>
    int? Count(string name);

    /// <summary>Werden Kategorien zusammengelegt, wenn eine kurze Bezeichnung schon vergeben ist?</summary>
    bool CanMerge { get; }
    void Add(Category category);
    void Update(string name, Category changed);
    void Delete(string name);
}

public sealed class MapCategories : ICategorySource
{
    private readonly Workspace _workspace;

    public MapCategories(Workspace workspace) => _workspace = workspace;

    public IReadOnlyList<Category> List => _workspace.Document.Categories;
    public int? Count(string name) => _workspace.Document.All().Count(t => t.HasCategory(name));
    public bool CanMerge => true;
    public void Add(Category category) => _workspace.AddCategory(category);
    public void Update(string name, Category changed) => _workspace.UpdateCategory(name, changed);
    public void Delete(string name) => _workspace.DeleteCategory(name);
}

public sealed class DefaultCategories : ICategorySource
{
    private readonly AppSettings _settings;

    public DefaultCategories(AppSettings settings) => _settings = settings;

    public IReadOnlyList<Category> List => _settings.DefaultCategories;
    public int? Count(string name) => null;
    public bool CanMerge => false;

    public void Add(Category category)
    {
        if (Find(category.Name) < 0) _settings.DefaultCategories.Add(category);
    }

    public void Update(string name, Category changed)
    {
        int index = Find(name), other = Find(changed.Name);
        if (index >= 0 && changed.Name.Length > 0 && (other < 0 || other == index)) _settings.DefaultCategories[index] = changed;
    }

    public void Delete(string name) => _settings.DefaultCategories.RemoveAll(c => Category.Same(c.Name, name));

    private int Find(string name) => _settings.DefaultCategories.FindIndex(c => Category.Same(c.Name, name));
}
