using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Hilfen für Listen, die bei jeder Änderung neu berechnet, aber nur dort ausgetauscht werden, wo sich etwas ändert.</summary>
public static class Rows
{
    private static readonly ConcurrentDictionary<string, Brush> Brushes = new();

    /// <summary>Gleiche Zeilen am Anfang und Ende bleiben stehen, damit Bildlauf und Fokus nicht springen.</summary>
    public static void Update<T>(ObservableCollection<T> shown, IReadOnlyList<T> wanted) where T : notnull
    {
        int start = 0;
        while (start < shown.Count && start < wanted.Count && shown[start].Equals(wanted[start])) start++;
        int end = 0;
        while (end < shown.Count - start && end < wanted.Count - start && shown[shown.Count - 1 - end].Equals(wanted[wanted.Count - 1 - end])) end++;

        int replace = Math.Min(shown.Count, wanted.Count) - start - end;
        for (int i = start; i < start + replace; i++)
            if (!shown[i].Equals(wanted[i])) shown[i] = wanted[i];
        while (shown.Count > wanted.Count) shown.RemoveAt(start + replace);
        for (int i = start + replace; shown.Count < wanted.Count; i++) shown.Insert(i, wanted[i]);
    }

    public static Brush Brush(string color) => Brushes.GetOrAdd(color, c =>
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));
        brush.Freeze();
        return brush;
    });
}

public sealed record CategoryTag(string Name, string Color, string Icon, string Tip);

/// <summary>Eine Zeile der Gliederung. Tags enthält die Kategorien als Text, damit gleiche Zeilen als gleich erkannt werden.</summary>
public sealed record OutlineRow(int Id, int Depth, string Text, string Description, string Tags, bool HasChildren, bool IsOpen, bool IsDimmed, bool IsHit)
{
    private const char Field = '\u001F', Entry = '\u001E';

    public Thickness Indent => new(6 + Depth * 16, 0, 6, 0);
    public string Arrow => IsOpen ? "\uE70D" : "\uE76C";
    public Visibility ArrowVisibility => HasChildren ? Visibility.Visible : Visibility.Hidden;
    public Visibility DescriptionVisibility => Description.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility TagsVisibility => Tags.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    public double Opacity => IsDimmed ? 0.5 : 1;
    public FontWeight Weight => IsHit ? FontWeights.Bold : Depth == 0 ? FontWeights.SemiBold : FontWeights.Normal;

    public static string PackTags(IEnumerable<Category> categories) =>
        string.Join(Entry, categories.Select(c => string.Join(Field, c.Name, c.Color, c.Icon, c.FullName)));

    public IEnumerable<CategoryTag> TagList => Unpack(Tags);

    public static IEnumerable<CategoryTag> Unpack(string tags) => tags.Length == 0 ? Array.Empty<CategoryTag>()
        : tags.Split(Entry).Select(t => t.Split(Field)).Select(f => new CategoryTag(f[0], f[1], f[2], f[3]));
}

/// <summary>Eine Zeile der Auswahlliste. Checked ist null, wenn nur ein Teil der ausgewählten Punkte die Kategorie hat.</summary>
public sealed record CategoryRow(Category Category, int Count, bool? Checked, bool IsEnabled)
{
    public string Name => Category.Name;
    public string Label => Category.Label;
    public string Color => Category.Color;
    public string Icon => Category.Icon;
    public string FullName => Category.FullName;
}

/// <summary>Eine gewählte Kategorie im geschlossenen Auswahlfeld, blass, wenn nur ein Teil der ausgewählten Punkte sie hat.</summary>
public sealed record CategoryChip(Category Category, bool IsPartial)
{
    public double Opacity => IsPartial ? 0.5 : 1;
}
