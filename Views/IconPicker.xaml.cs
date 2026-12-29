using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Icon-Auswahl mit Suche, für Kategorien und Attribute.</summary>
public partial class IconPicker : UserControl
{
    private const double IconCell = 46;

    private List<string> _icons = new();
    private int _perRow;

    public event Action<string>? Chosen;

    public IconPicker() => InitializeComponent();

    /// <summary>Leert die Suche und zeigt wieder die Auswahl vom Anfang.</summary>
    public void Reset()
    {
        IconSearch.Clear();
        FindIcons();
    }

    public void FocusSearch() => IconSearch.Focus();

    private void OnIconSearch(object sender, TextChangedEventArgs e) => FindIcons();

    private void FindIcons()
    {
        IconHint.Visibility = IconSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _icons = IconCatalog.Search(IconSearch.Text);
        NoHit.Visibility = _icons.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ArrangeIcons();
    }

    private void OnIconSize(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged && Fitting != _perRow) ArrangeIcons();
    }

    private int Fitting => Math.Max(4, (int)((IconRows.ActualWidth - 14) / IconCell));

    private void ArrangeIcons()
    {
        if (IconRows.ActualWidth < 1) return;
        _perRow = Fitting;
        IconRows.ItemsSource = _icons.Chunk(_perRow).ToList();
    }

    private void OnIcon(object sender, RoutedEventArgs e) => Chosen?.Invoke((string)((FrameworkElement)sender).DataContext);
}
