using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Kategorien pflegen: kurze und lange Bezeichnung, Farbe und Icon. Änderungen gelten sofort.</summary>
public partial class CategoryEditor : UserControl
{
    private readonly ObservableCollection<Category> _rows = new();
    private ICategorySource? _source;
    private string? _selected;
    private bool _showing;

    /// <summary>Die Farbe wird über ein eigenes Feld eingegeben.</summary>
    private readonly TextBox _colorBox = new() { Width = 92, Margin = new Thickness(8, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Eigene Farbe als #RRGGBB" };

    public CategoryEditor()
    {
        InitializeComponent();
        List.ItemsSource = _rows;
        Icons.Chosen += icon => Change(c => c with { Icon = icon });
        foreach (string color in Category.Palette)
        {
            var swatch = new Button { Tag = color, Width = 32, Height = 32, Content = new Ellipse { Width = 20, Height = 20, Fill = Rows.Brush(color) } };
            swatch.SetResourceReference(StyleProperty, "PlainIconButton");
            AutomationProperties.SetName(swatch, "Farbe " + color);
            swatch.Click += (_, _) => Change(c => c with { Color = color });
            Colors.Children.Add(swatch);
        }
        AutomationProperties.SetName(_colorBox, "Eigene Farbe");
        _colorBox.TextChanged += (_, _) =>
        {
            string color = _colorBox.Text.Trim();
            if (!color.StartsWith('#')) color = "#" + color;
            if (!_showing && Category.IsColor(color)) Change(c => c with { Color = color.ToUpperInvariant() });
        };
        _colorBox.LostKeyboardFocus += (_, _) => Refresh();
        Colors.Children.Add(_colorBox);
    }

    /// <summary>Zeigt eine Liste an und wählt eine Kategorie aus.</summary>
    public void Show(ICategorySource source, string? name)
    {
        _source = source;
        _selected = name ?? source.List.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).FirstOrDefault()?.Name;
        SearchBox.Clear();
        Icons.Reset();
        Refresh();
        if (_rows.FirstOrDefault(IsSelected) is Category row) List.ScrollIntoView(row);
    }

    private Category? Current => _selected == null ? null : _source?.List.FirstOrDefault(IsSelected);
    private bool IsSelected(Category c) => _selected != null && Category.Same(c.Name, _selected);

    public void Refresh()
    {
        if (_source == null) return;
        string query = SearchBox.Text.Trim();
        _showing = true;
        Rows.Update(_rows, _source.List
            .Where(c => c.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) || c.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = _source.List.Count == 0 ? "Noch keine Kategorien. „Neu“ legt die erste an." : "Keine passende Kategorie.";
        List.SelectedItem = _rows.FirstOrDefault(IsSelected);

        Category? c = Current;
        Form.Visibility = c != null ? Visibility.Visible : Visibility.Hidden;
        if (c != null)
        {
            Preview.Color = c.Color;
            Preview.Icon = c.Icon;
            PreviewText.Text = c.FullName;
            CountText.Text = _source.Count(c.Name) is int n ? n == 1 ? "An 1 Punkt" : $"An {n} Punkten" : "Vorgabe für neue Karten";
            if (!NameBox.IsKeyboardFocused) NameBox.Text = c.Name;
            if (LabelBox.Text != c.Label) LabelBox.Text = c.Label;
            if (!_colorBox.IsKeyboardFocused) _colorBox.Text = c.Color;
            foreach (Button swatch in Colors.Children.OfType<Button>())
                swatch.SetResourceReference(BorderBrushProperty, c.Color.Equals((string)swatch.Tag, StringComparison.OrdinalIgnoreCase) ? "bw-accent" : "bw-panel");
            IconText.Text = c.Icon.Length > 0 ? c.Icon : "keines gewählt";
            NoIcon.IsEnabled = c.Icon.Length > 0;
        }
        _showing = false;
    }

    private void Change(Func<Category, Category> change)
    {
        if (_source == null || Current is not Category c) return;
        _source.Update(c.Name, change(c));
        Refresh();
    }

    private void OnSearch(object sender, TextChangedEventArgs e) => Refresh();

    private void OnSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_showing || List.SelectedItem is not Category c) return;
        _selected = c.Name;
        NameProblem.Visibility = Visibility.Collapsed;
        Refresh();
    }

    private void OnNew(object sender, RoutedEventArgs e)
    {
        if (_source == null) return;
        string name = "Neu";
        for (int i = 2; _source.List.Any(c => Category.Same(c.Name, name)); i++) name = "Neu " + i;
        _source.Add(new Category(name, Category.NextColor(_source.List)));
        _selected = name;
        SearchBox.Clear();
        NameProblem.Visibility = Visibility.Collapsed;
        Refresh();
        if (List.SelectedItem != null) List.ScrollIntoView(List.SelectedItem);
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (_source == null || Current is not Category c) return;
        int count = _source.Count(c.Name) ?? 0;
        if (count > 0 && MessageBox.Show(Window.GetWindow(this)!, $"Kategorie „{c.Name}“ löschen und von {count} {(count == 1 ? "Punkt" : "Punkten")} entfernen?\n\nDie Punkte selbst bleiben.",
                "BullBrainDump", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        int index = List.SelectedIndex;
        _source.Delete(c.Name);
        Category? next = _rows.Where(r => !IsSelected(r)).ElementAtOrDefault(Math.Max(0, Math.Min(index, _rows.Count - 2)));
        _selected = next?.Name;
        Refresh();
    }

    // ---------- Kurze Bezeichnung: gilt beim Verlassen des Felds, weil sie überall umbenannt wird ----------

    private void OnNameKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) LabelBox.Focus();
        else if (e.Key == Key.Escape)
        {
            NameBox.Text = Current?.Name ?? "";
            LabelBox.Focus();
        }
        else return;
        e.Handled = true;
    }

    private void OnNameLeft(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_source == null || Current is not Category c) return;
        string name = Category.Clean(NameBox.Text);
        NameProblem.Visibility = Visibility.Collapsed;
        if (name.Length > 0 && name != c.Name)
        {
            Category? other = _source.List.FirstOrDefault(o => o != c && Category.Same(o.Name, name));
            if (other == null || _source.CanMerge && Merge(c, other))
            {
                _selected = other?.Name ?? name;
                _source.Update(c.Name, c with { Name = name });
            }
            else
            {
                NameProblem.Text = $"„{other.Name}“ gibt es schon. Die kurze Bezeichnung bleibt „{c.Name}“.";
                NameProblem.Visibility = Visibility.Visible;
            }
        }
        NameBox.Text = Current?.Name ?? "";
        Refresh();
    }

    private bool Merge(Category c, Category other) => MessageBox.Show(Window.GetWindow(this)!,
        $"„{other.Name}“ gibt es schon. Beide Kategorien zusammenlegen?\n\nAlle Punkte mit „{c.Name}“ bekommen „{other.Name}“, Farbe und Icon von „{other.Name}“ bleiben.",
        "BullBrainDump", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private void OnLabel(object sender, TextChangedEventArgs e)
    {
        if (!_showing) Change(c => c with { Label = LabelBox.Text });
    }

    private void OnFieldLeft(object sender, KeyboardFocusChangedEventArgs e) => Refresh();

    private void OnNoIcon(object sender, RoutedEventArgs e) => Change(c => c with { Icon = "" });
}
