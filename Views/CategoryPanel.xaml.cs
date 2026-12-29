using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>
/// Auswahlliste für Kategorien mit Mehrfachauswahl. Im Detailbereich weist sie den ausgewählten Punkten Kategorien zu,
/// in der Werkzeugleiste filtert sie die Karte. Gepflegt werden Kategorien in den Eigenschaften.
/// </summary>
public partial class CategoryPanel : UserControl
{
    private readonly Workspace _workspace;
    private readonly bool _filters;
    private readonly ObservableCollection<CategoryRow> _rows = new();
    private readonly ObservableCollection<CategoryChip> _chips = new();

    /// <summary>Mit Esc geschlossen: zurück zur Karte.</summary>
    public event Action? Left;

    /// <summary>Die Liste ist zugeklappt.</summary>
    public event Action? Closed;

    public event Action? ManageRequested;

    public CategoryPanel(Workspace workspace, bool filters)
    {
        _workspace = workspace;
        _filters = filters;
        InitializeComponent();
        List.ItemsSource = _rows;
        Chips.ItemsSource = _chips;
        AutomationProperties.SetName(Box, filters ? "Filter nach Kategorien" : "Kategorien");
        Box.ToolTip = filters ? "Karte nach Kategorien filtern" : "Kategorien wählen (Strg+K)";
        Placeholder.Text = filters ? "Suchen" : "Suchen oder neu anlegen";
        WithoutBox.Visibility = ClearButton.Visibility = filters ? Visibility.Visible : Visibility.Collapsed;
        ManageButton.Visibility = filters ? Visibility.Collapsed : Visibility.Visible;
        workspace.Changed += Refresh;
        workspace.SelectionChanged += Refresh;
        Refresh();
    }

    /// <summary>Klappt die Liste auf und setzt den Cursor ins Suchfeld. typed: gleich danach suchen.</summary>
    public void Open(string typed = "")
    {
        if (!Box.IsEnabled) return;
        Input.Text = typed;
        Input.CaretIndex = typed.Length;
        Box.IsChecked = true;
        DropList.IsOpen = true;
    }

    public void Close() => DropList.IsOpen = false;

    // ---------- Anzeige ----------

    private string Typed => Category.Clean(Input.Text);

    private void Refresh()
    {
        MindDocument doc = _workspace.Document;
        List<Category> sorted = doc.Categories.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        int selected = _workspace.Selected.Count;
        bool? Checked(Category c) => _filters ? _workspace.Filter.Contains(c.Name) : selected > 0 ? _workspace.IsAssigned(c.Name) : false;

        Box.IsEnabled = _filters || selected > 0;
        Rows.Update(_chips, sorted.Select(c => (Category: c, Checked: Checked(c))).Where(x => x.Checked != false)
            .Select(x => new CategoryChip(x.Category, x.Checked == null)).ToList());
        bool without = _filters && _workspace.FilterUncategorized;
        BoxText.Text = _chips.Count > 0 ? "" : without ? "Ohne Kategorie" : _filters ? "Filter: alle" : selected == 0 ? "Kein Punkt ausgewählt" : "Kategorien wählen";
        if (!DropList.IsOpen) return; // die Liste wird erst beim Aufklappen gebraucht

        var counts = new Dictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
        foreach (string c in doc.All().SelectMany(t => t.Categories)) counts[c] = counts.GetValueOrDefault(c) + 1;
        string typed = Typed;
        Rows.Update(_rows, sorted
            .Where(c => c.Name.Contains(typed, StringComparison.CurrentCultureIgnoreCase) || c.Label.Contains(typed, StringComparison.CurrentCultureIgnoreCase))
            .Select(c => new CategoryRow(c, counts.GetValueOrDefault(c.Name), Checked(c), _filters || selected > 0)).ToList());

        WithoutBox.IsChecked = without;
        WithoutCount.Text = doc.All().Count(t => t.Categories.Count == 0).ToString();
        ClearButton.IsEnabled = _workspace.IsFiltering;
        EmptyText.Text = _rows.Count > 0 ? ""
            : typed.Length > 0 ? _filters ? "Keine passende Kategorie." : $"Enter legt „{typed}“ neu an."
            : _filters ? "Noch keine Kategorien." : "Noch keine Kategorien. Oben eintippen und Enter drücken.";
        EmptyText.Visibility = EmptyText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Placeholder.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------- Auf- und zuklappen ----------

    private void OnToggle(object sender, RoutedEventArgs e) => DropList.IsOpen = Box.IsChecked == true;

    private void OnOpened(object? sender, EventArgs e)
    {
        // Ein Klick auf das offene Feld schließt die Liste; ohne das würde er sie gleich wieder öffnen
        Box.IsHitTestVisible = false;
        ((FrameworkElement)DropList.Child).Width = Math.Max(300, Box.ActualWidth);
        Refresh();
        Dispatcher.BeginInvoke(() => Keyboard.Focus(Input), DispatcherPriority.Input);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        Box.IsChecked = false;
        Dispatcher.BeginInvoke(() => Box.IsHitTestVisible = true, DispatcherPriority.Input);
        Input.Clear();
        Closed?.Invoke();
    }

    private void OnDropKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DropList.IsOpen = false;
            Left?.Invoke();
        }
        else if (e.Key == Key.Enter && Input.IsKeyboardFocused) Accept();
        else return;
        e.Handled = true;
    }

    // ---------- Auswählen ----------

    private void OnInput(object sender, TextChangedEventArgs e) => Refresh();

    /// <summary>
    /// Enter im Suchfeld: Haken bei der eingetippten Kategorie umschalten. Zuweisen legt eine unbekannte an, der Filter nimmt die erste passende.
    /// </summary>
    private void Accept()
    {
        string typed = Typed;
        if (typed.Length == 0) return;
        MindDocument doc = _workspace.Document;
        string? name = (doc.FindCategory(typed) ?? doc.Categories.FirstOrDefault(c => Category.Same(c.Label, typed)))?.Name
            ?? (_filters ? _rows.FirstOrDefault()?.Name : typed);
        if (name == null) return;
        Input.Clear();
        Toggle(name);
    }

    private void Toggle(string name)
    {
        if (_filters) _workspace.ToggleFilter(name);
        else _workspace.Assign(name, _workspace.IsAssigned(name) != true);
    }

    private void OnCheck(object sender, RoutedEventArgs e) => Toggle(((CategoryRow)((FrameworkElement)sender).DataContext).Name);
    private void OnWithout(object sender, RoutedEventArgs e) => _workspace.ToggleFilterUncategorized();
    private void OnClear(object sender, RoutedEventArgs e) => _workspace.ClearFilter();

    private void OnManage(object sender, RoutedEventArgs e)
    {
        DropList.IsOpen = false;
        ManageRequested?.Invoke();
    }
}
