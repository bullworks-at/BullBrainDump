using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Xml.Linq;

namespace BullBrainDump.Core;

public enum DropPlace { Before, Inside, After }

/// <summary>
/// Die offene Karte mit Auswahl, Rückgängig, Filter und Suche. Karte, Gliederung und Seitenleiste zeigen denselben
/// Workspace an und ändern ihn nur über diese Klasse.
/// </summary>
public sealed class Workspace
{
    private sealed record Snapshot(MindDocument Document, int[] Selection, int Version);

    private const int MaxUndo = 200;
    private readonly List<Snapshot> _undo = new();
    private readonly List<Snapshot> _redo = new();
    private readonly List<Topic> _selected = new();
    private readonly HashSet<string> _filter = new(StringComparer.CurrentCultureIgnoreCase);
    private readonly HashSet<int> _shown = new(), _matching = new();
    private List<Topic> _hits = new();
    private int _version, _lastVersion, _savedVersion;
    private string? _mergeKey;
    private byte[]? _fileHash;

    public MindDocument Document { get; private set; } = MindDocument.CreateNew();
    public string? FilePath { get; private set; }
    public string Name => FilePath != null ? Path.GetFileNameWithoutExtension(FilePath) : "Neue Karte";
    public bool IsDirty => _version != _savedVersion;

    /// <summary>Ändert sich mit jeder Bearbeitung, für die automatische Sicherung.</summary>
    public int Version => _version;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>Inhalt, Klappzustand, Filter oder Suche haben sich geändert.</summary>
    public event Action? Changed;
    public event Action? SelectionChanged;

    /// <summary>Der Punkt soll auf der Karte sichtbar werden.</summary>
    public event Action<Topic>? RevealRequested;

    public Workspace() => Load(MindDocument.CreateNew(), null, null);

    // ---------- Datei ----------

    public void New(IEnumerable<Category> categories, IEnumerable<AttributeDefinition> attributes) =>
        Load(MindDocument.CreateNew(categories, attributes), null, null);

    public void Open(string path)
    {
        byte[] bytes = ReadFile(path);
        Load(OpmlFile.Read(bytes), path, SHA256.HashData(bytes));
    }

    /// <summary>Stellt eine automatische Sicherung wieder her. Sie gilt als ungespeichert.</summary>
    public void Restore(MindDocument document, string? path, byte[]? fileHash)
    {
        Load(document, path, fileHash);
        _version = ++_lastVersion;
        Changed?.Invoke();
    }

    public byte[]? FileHash => _fileHash;

    public void Save(string path)
    {
        EndMerge();
        byte[] bytes = OpmlFile.Write(Document, DateTime.Now);
        try
        {
            File.WriteAllBytes(path, bytes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new OpmlException("Die Datei ließ sich nicht speichern: " + e.Message, e);
        }
        FilePath = path;
        _fileHash = SHA256.HashData(bytes);
        _savedVersion = _version;
        Changed?.Invoke();
    }

    /// <summary>Hat ein anderes Programm oder OneDrive den Inhalt der Datei geändert? Nur der Zeitstempel zählt nicht.</summary>
    public bool FileChangedOutside()
    {
        if (FilePath == null || _fileHash == null || !File.Exists(FilePath)) return false;
        try
        {
            return !SHA256.HashData(ReadFile(FilePath)).AsSpan().SequenceEqual(_fileHash);
        }
        catch (OpmlException)
        {
            return false; // gerade gesperrt, zum Beispiel während OneDrive synchronisiert
        }
    }

    /// <summary>Den geänderten Stand der Datei hinnehmen, ohne neu zu laden. Die Karte gilt danach als ungespeichert.</summary>
    public void KeepOwnVersion()
    {
        if (FilePath != null) _fileHash = SHA256.HashData(ReadFile(FilePath));
        _savedVersion = -1;
        Changed?.Invoke();
    }

    private const long MaxFileSize = 64L << 20;

    private static byte[] ReadFile(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > MaxFileSize) throw new OpmlException($"Die Datei ist größer als {MaxFileSize >> 20} MB und wird nicht geöffnet.");
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new OpmlException("Die Datei ließ sich nicht öffnen: " + e.Message, e);
        }
    }

    private void Load(MindDocument document, string? path, byte[]? hash)
    {
        Document = document;
        FilePath = path;
        _fileHash = hash;
        _undo.Clear();
        _redo.Clear();
        _filter.Clear();
        FilterUncategorized = false;
        Query = "";
        _mergeKey = null;
        _version = _savedVersion = ++_lastVersion;
        _selected.Clear();
        _selected.Add(document.Roots[0]);
        Refresh();
        SelectionChanged?.Invoke();
    }

    // ---------- Bearbeiten und Rückgängig ----------

    /// <summary>Führt eine Änderung aus. Aufeinanderfolgende Änderungen mit gleichem mergeKey werden ein Schritt.</summary>
    private void Edit(Action change, string? mergeKey = null)
    {
        if (mergeKey == null || mergeKey != _mergeKey)
        {
            _undo.Add(TakeSnapshot());
            if (_undo.Count > MaxUndo) _undo.RemoveAt(0);
        }
        _redo.Clear();
        _mergeKey = mergeKey;
        change();
        _version = ++_lastVersion;
        Refresh();
    }

    /// <summary>Die nächste Änderung wird ein eigener Schritt.</summary>
    public void EndMerge() => _mergeKey = null;

    private Snapshot TakeSnapshot() => new(Document.Clone(), _selected.Select(t => t.Id).ToArray(), _version);

    public void Undo() => Step(_undo, _redo);
    public void Redo() => Step(_redo, _undo);

    private void Step(List<Snapshot> from, List<Snapshot> to)
    {
        if (from.Count == 0) return;
        Snapshot target = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(TakeSnapshot());
        Document = target.Document;
        _version = target.Version;
        _mergeKey = null;
        _filter.RemoveWhere(c => Document.FindCategory(c) == null);
        var byId = Document.All().ToDictionary(t => t.Id);
        SetSelection(target.Selection.Select(id => byId.GetValueOrDefault(id)).OfType<Topic>());
        Refresh();
        SelectionChanged?.Invoke();
        if (Primary != null) RevealRequested?.Invoke(Primary);
    }

    /// <summary>Beim Tippen im Detailbereich: Zwischenstände werden zu einem Rückgängig-Schritt zusammengefasst.</summary>
    public void TypeText(Topic topic, string text)
    {
        text = text.Replace("\r\n", "\n");
        if (text.Trim().Length > 0 && text != topic.Text) Edit(() => topic.Text = text, "text" + topic.Id);
    }

    public void SetText(Topic topic, string text)
    {
        text = text.Replace("\r\n", "\n").Trim();
        if (text != topic.Text) Edit(() => topic.Text = text, "text" + topic.Id);
        EndMerge();
    }

    public void SetLongText(Topic topic, string text)
    {
        text = text.Replace("\r\n", "\n");
        if (text != topic.LongText) Edit(() => topic.LongText = text, "long" + topic.Id);
    }

    /// <summary>Setzt ein Attribut des Punkts; ein leerer Wert entfernt es.</summary>
    public void SetAttribute(Topic topic, string name, string value)
    {
        int index = topic.Extra.FindIndex(a => a.Name == name);
        if ((index >= 0 ? topic.Extra[index].Value : "") == value) return;
        Edit(() =>
        {
            if (value.Length == 0) topic.Extra.RemoveAt(index);
            else if (index >= 0) topic.Extra[index] = new XAttribute(name, value);
            else topic.Extra.Add(new XAttribute(name, value));
        }, $"attribute{topic.Id} {name}");
    }

    /// <summary>Ändert, welche Attribute im Detailbereich stehen. deleteValues: dieses Attribut auch an allen Punkten löschen.</summary>
    public void SetDefinitions(IReadOnlyList<AttributeDefinition> definitions, string? deleteValues = null) => Edit(() =>
    {
        Document.Attributes.Clear();
        Document.Attributes.AddRange(definitions);
        if (deleteValues == null) return;
        foreach (Topic t in Document.All()) t.Extra.RemoveAll(a => a.Name == deleteValues);
    }, deleteValues == null ? "definitions" : null);

    /// <summary>Neuer Unterpunkt. Der danach eingegebene Text gehört zum selben Rückgängig-Schritt.</summary>
    public Topic AddChild(Topic parent) => parent.Level >= Topic.MaxLevels ? AddSibling(parent) : AddNew(topic =>
    {
        parent.Collapsed = false;
        parent.Add(topic);
    });

    /// <summary>Neuer Punkt direkt danach; bei einem Hauptpunkt ein Unterpunkt.</summary>
    public Topic AddSibling(Topic topic) => topic.Parent is not Topic parent
        ? AddChild(topic)
        : AddNew(created => parent.Insert(parent.IndexOf(topic) + 1, created));

    public Topic AddRoot() => AddNew(topic => Document.Roots.Add(topic));

    private Topic AddNew(Action<Topic> insert)
    {
        var topic = new Topic();
        // Sonst wäre der neue Punkt durch einen aktiven Filter sofort unsichtbar
        if (IsFiltering && !FilterUncategorized) topic.Categories.AddRange(_filter.Take(1).Select(n => Document.EnsureCategory(n).Name));
        Edit(() => insert(topic));
        _mergeKey = "text" + topic.Id;
        Select(topic);
        return topic;
    }

    /// <summary>Verwirft einen eben angelegten, leer gebliebenen Punkt spurlos.</summary>
    public void CancelNew()
    {
        Undo();
        _redo.Clear();
        Changed?.Invoke();
    }

    /// <summary>Ausgewählte Punkte ohne solche, deren übergeordneter Punkt schon ausgewählt ist, in Reihenfolge der Gliederung.</summary>
    public List<Topic> SelectedBranches()
    {
        var ids = _selected.Select(t => t.Id).ToHashSet();
        return Document.All().Where(t => ids.Contains(t.Id) && !t.Ancestors().Any(a => ids.Contains(a.Id))).ToList();
    }

    /// <summary>Löscht die ausgewählten Zweige. Liefert false, wenn dabei kein Hauptpunkt übrig bliebe.</summary>
    public bool DeleteSelected()
    {
        List<Topic> branches = SelectedBranches();
        if (branches.Count == 0) return true;
        if (Document.Roots.All(branches.Contains)) return false;
        Topic next = Neighbour(branches[0], branches);
        Edit(() => branches.ForEach(Document.Detach));
        Select(next);
        return true;
    }

    private Topic Neighbour(Topic topic, List<Topic> without)
    {
        IReadOnlyList<Topic> siblings = topic.Parent?.Children ?? Document.Roots;
        int index = siblings.ToList().IndexOf(topic);
        return siblings.Skip(index + 1).FirstOrDefault(t => !without.Contains(t))
            ?? siblings.Take(index).LastOrDefault(t => !without.Contains(t))
            ?? topic.Parent ?? Document.Roots[0];
    }

    public bool CanDrop(Topic target, DropPlace place)
    {
        List<Topic> branches = SelectedBranches();
        if (branches.Count == 0 || branches.Contains(target) || target.Ancestors().Any(branches.Contains)) return false;
        int level = place == DropPlace.Inside ? target.Level : target.Level - 1;
        if (level + branches.Max(b => b.Height) > Topic.MaxLevels) return false;
        return place == DropPlace.Inside || target.Parent != null;
    }

    /// <summary>Verschiebt die ausgewählten Zweige zu einem anderen Punkt.</summary>
    public void DropSelected(Topic target, DropPlace place)
    {
        if (!CanDrop(target, place)) return;
        List<Topic> branches = SelectedBranches();
        Edit(() =>
        {
            branches.ForEach(Document.Detach);
            if (Document.Roots.Count == 0) throw new InvalidOperationException("Karte ohne Hauptpunkt");
            if (place == DropPlace.Inside)
            {
                target.Collapsed = false;
                branches.ForEach(target.Add);
                return;
            }
            Topic parent = target.Parent!;
            int index = parent.IndexOf(target) + (place == DropPlace.After ? 1 : 0);
            foreach (Topic t in branches) parent.Insert(index++, t);
        });
    }

    /// <summary>Verschiebt den Punkt unter seinen Geschwistern um eine Stelle nach oben (-1) oder unten (+1).</summary>
    public void MoveSelected(int direction)
    {
        if (_selected.Count != 1 || Primary is not Topic topic) return;
        IReadOnlyList<Topic> siblings = topic.Parent?.Children ?? Document.Roots;
        int index = siblings.ToList().IndexOf(topic) + direction;
        if (index < 0 || index >= siblings.Count) return;
        Edit(() =>
        {
            Topic? parent = topic.Parent;
            Document.Detach(topic);
            if (parent != null) parent.Insert(index, topic);
            else Document.Roots.Insert(index, topic);
        });
        RevealRequested?.Invoke(topic);
    }

    /// <summary>Hängt Punkte unter den ausgewählten Punkt. Unbekannte Kategorien kommen in die Liste.</summary>
    public void Paste(IReadOnlyList<Topic> topics, IEnumerable<Category> categories, IEnumerable<AttributeDefinition> attributes)
    {
        if (Primary is not Topic target || topics.Count == 0 || target.Level + topics.Max(t => t.Height) > Topic.MaxLevels) return;
        Edit(() =>
        {
            foreach (Category c in categories)
                if (topics.Any(t => t.Branch().Any(b => b.HasCategory(c.Name))) && Document.FindCategory(c.Name) == null) Document.Categories.Add(c);
            target.Collapsed = false;
            foreach (Topic t in topics) target.Add(t);
            Document.Attributes.AddRange(attributes.Where(a => !a.IsStandard && Document.Attributes.All(d => d.Name != a.Name)).ToList());
            Document.CollectCategories();
            Document.CollectAttributes();
        });
        SetSelection(topics);
        SelectionChanged?.Invoke();
        RevealRequested?.Invoke(topics[0]);
    }

    // ---------- Kategorien ----------

    /// <summary>true = alle ausgewählten Punkte haben die Kategorie, null = nur einige.</summary>
    public bool? IsAssigned(string name)
    {
        int count = _selected.Count(t => t.HasCategory(name));
        return count == 0 ? false : count == _selected.Count ? true : null;
    }

    public void Assign(string name, bool assign)
    {
        name = Category.Clean(name);
        if (name.Length == 0 || _selected.Count == 0) return;
        Edit(() =>
        {
            string stored = Document.EnsureCategory(name).Name;
            foreach (Topic t in _selected)
            {
                if (!assign) t.Categories.RemoveAll(c => Category.Same(c, stored));
                else if (!t.HasCategory(stored)) t.Categories.Add(stored);
            }
        });
    }

    public void ClearCategories(Topic topic)
    {
        if (topic.Categories.Count > 0) Edit(topic.Categories.Clear);
    }

    public void AddCategory(Category category)
    {
        if (Document.FindCategory(category.Name) == null) Edit(() => Document.Categories.Add(category));
    }

    /// <summary>
    /// Ändert eine Kategorie. Eine neue kurze Bezeichnung wird überall übernommen; gibt es sie schon, werden beide zusammengelegt.
    /// </summary>
    public void UpdateCategory(string oldName, Category changed)
    {
        Category? old = Document.FindCategory(oldName);
        string newName = Category.Clean(changed.Name);
        if (old == null || newName.Length == 0 || changed == old) return;
        changed = changed with { Name = newName };
        if (newName == old.Name)
        {
            Edit(() => Document.Categories[Document.Categories.IndexOf(old)] = changed, "category" + newName);
            return;
        }
        Edit(() =>
        {
            Category? other = Document.FindCategory(newName);
            if (other != null && other != old)
            {
                Document.Categories.Remove(old);
                newName = other.Name;
            }
            else Document.Categories[Document.Categories.IndexOf(old)] = changed;
            foreach (Topic t in Document.All())
            {
                int index = t.Categories.FindIndex(c => Category.Same(c, oldName));
                if (index < 0) continue;
                t.Categories[index] = newName;
                for (int i = t.Categories.Count - 1; i > 0; i--)
                    if (t.Categories.FindIndex(c => Category.Same(c, t.Categories[i])) < i) t.Categories.RemoveAt(i);
            }
            if (_filter.Remove(oldName)) _filter.Add(newName);
        });
    }

    public void DeleteCategory(string name) => Edit(() =>
    {
        Document.Categories.RemoveAll(c => Category.Same(c.Name, name));
        foreach (Topic t in Document.All()) t.Categories.RemoveAll(c => Category.Same(c, name));
        _filter.Remove(name);
    });

    // ---------- Filter, Suche, Klappen ----------

    public bool FilterUncategorized { get; private set; }
    public bool IsFiltering => _filter.Count > 0 || FilterUncategorized;
    public IReadOnlyCollection<string> Filter => _filter;
    public int MatchingCount => _matching.Count;

    public void ToggleFilter(string name)
    {
        if (!_filter.Remove(name)) _filter.Add(name);
        Refresh();
    }

    public void ToggleFilterUncategorized()
    {
        FilterUncategorized = !FilterUncategorized;
        Refresh();
    }

    public void ClearFilter()
    {
        _filter.Clear();
        FilterUncategorized = false;
        Refresh();
    }

    /// <summary>Entspricht der Punkt selbst dem Filter? Die übrigen sichtbaren zeigen nur den Weg dorthin.</summary>
    public bool Matches(Topic topic) => !IsFiltering || _matching.Contains(topic.Id);

    /// <summary>Unterpunkte ohne Rücksicht auf den Klappzustand, aber nach Filter.</summary>
    public IReadOnlyList<Topic> FilteredChildren(Topic topic) =>
        IsFiltering ? topic.Children.Where(c => _shown.Contains(c.Id)).ToList() : topic.Children;

    /// <summary>Unterpunkte, die gerade zu sehen sind. Ein Filter zeigt auch Treffer in eingeklappten Zweigen.</summary>
    public IReadOnlyList<Topic> VisibleChildren(Topic topic) =>
        IsFiltering ? FilteredChildren(topic) : topic.Collapsed ? Array.Empty<Topic>() : topic.Children;

    public IEnumerable<Topic> VisibleRoots => IsFiltering ? Document.Roots.Where(r => _shown.Contains(r.Id)) : Document.Roots;

    public string Query { get; private set; } = "";
    public IReadOnlyList<Topic> Hits => _hits;
    public bool IsHit(Topic topic) => Query.Length > 0 && Contains(topic, Query);

    /// <summary>Nummer des ausgewählten Treffers ab 1, sonst 0.</summary>
    public int HitNumber => Primary == null ? 0 : _hits.IndexOf(Primary) + 1;

    public void Search(string query)
    {
        Query = query.Trim();
        Refresh();
    }

    /// <summary>Springt zum nächsten (+1) oder vorigen (-1) Treffer.</summary>
    public void NextHit(int direction)
    {
        if (_hits.Count == 0) return;
        int current = Primary == null ? -1 : _hits.IndexOf(Primary);
        if (current < 0 && Primary != null)
        {
            // Vom ausgewählten Punkt aus weitersuchen
            List<Topic> all = Document.All().ToList();
            int here = all.IndexOf(Primary);
            int following = _hits.FindIndex(h => all.IndexOf(h) > here);
            current = direction > 0 ? (following < 0 ? _hits.Count : following) - 1 : following < 0 ? _hits.Count : following;
        }
        Select(_hits[((current + direction) % _hits.Count + _hits.Count) % _hits.Count]);
    }

    private static bool Contains(Topic topic, string query) =>
        topic.Text.Contains(query, StringComparison.CurrentCultureIgnoreCase)
        || topic.LongText.Contains(query, StringComparison.CurrentCultureIgnoreCase)
        || topic.Categories.Any(c => c.Contains(query, StringComparison.CurrentCultureIgnoreCase))
        || topic.Extra.Any(a => !a.IsNamespaceDeclaration && a.Value.Contains(query, StringComparison.CurrentCultureIgnoreCase));

    public void ToggleCollapsed(Topic topic)
    {
        if (topic.Children.Count == 0 || IsFiltering) return;
        topic.Collapsed = !topic.Collapsed;
        // Eine Auswahl im eingeklappten Zweig wäre unsichtbar
        if (topic.Collapsed && _selected.Any(s => s.Ancestors().Contains(topic))) Select(topic);
        Refresh();
    }

    public void SetCollapsed(IEnumerable<Topic> topics, bool collapsed)
    {
        foreach (Topic t in topics.ToList()) t.Collapsed = collapsed && t.Children.Count > 0 && t.Parent != null;
        if (Primary is Topic p && p.Ancestors().LastOrDefault(a => a.Collapsed) is Topic hidden) Select(hidden);
        Refresh();
    }

    private void Refresh()
    {
        _shown.Clear();
        _matching.Clear();
        if (IsFiltering)
            foreach (Topic t in Document.All())
            {
                bool match = t.Categories.Count == 0 ? FilterUncategorized : t.Categories.Any(_filter.Contains);
                if (!match) continue;
                _matching.Add(t.Id);
                _shown.Add(t.Id);
                foreach (Topic a in t.Ancestors())
                    if (!_shown.Add(a.Id)) break;
            }
        _hits = Query.Length == 0 ? new List<Topic>()
            : Document.All().Where(t => (!IsFiltering || _shown.Contains(t.Id)) && Contains(t, Query)).ToList();
        Changed?.Invoke();
    }

    // ---------- Auswahl ----------

    public IReadOnlyList<Topic> Selected => _selected;

    /// <summary>Der zuletzt gewählte Punkt, auf den sich Tastatur und Detailbereich beziehen.</summary>
    public Topic? Primary => _selected.Count > 0 ? _selected[^1] : null;

    public bool IsSelected(Topic topic) => _selected.Contains(topic);

    /// <summary>Wählt einen Punkt aus, klappt den Weg dorthin auf und zeigt ihn.</summary>
    public void Select(Topic topic)
    {
        SetSelection(new[] { topic });
        bool opened = false;
        foreach (Topic a in topic.Ancestors().Where(a => a.Collapsed))
        {
            a.Collapsed = false;
            opened = true;
        }
        if (opened) Refresh();
        SelectionChanged?.Invoke();
        RevealRequested?.Invoke(topic);
    }

    public void SelectMany(IEnumerable<Topic> topics)
    {
        SetSelection(topics);
        SelectionChanged?.Invoke();
    }

    public void ToggleSelected(Topic topic)
    {
        if (!_selected.Remove(topic)) _selected.Add(topic);
        SelectionChanged?.Invoke();
    }

    private void SetSelection(IEnumerable<Topic> topics)
    {
        List<Topic> list = topics.Distinct().ToList();
        _selected.Clear();
        _selected.AddRange(list);
    }
}
