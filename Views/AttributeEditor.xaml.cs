using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Welche Attribute stehen im Detailbereich und in der Tabelle, und in welcher Reihenfolge? Zwei Listen: individuelle mit Bezeichnung und Typ und vorgegebene aus der OPML-Spezifikation, alle mit Icon.</summary>
public partial class AttributeEditor : UserControl
{
    private Workspace? _workspace;
    private AppSettings? _settings;
    private bool _map, _showing, _own;

    public AttributeEditor()
    {
        InitializeComponent();
        NewType.ItemsSource = AttributeDefinition.Types.Select(t => t.Text).ToList();
        NewType.SelectedIndex = 0;
    }

    /// <summary>map: Attribute der offenen Karte, sonst die Vorgabe für neue Karten.</summary>
    public void Show(Workspace workspace, AppSettings settings, bool map)
    {
        (_workspace, _settings, _map) = (workspace, settings, map);
        Refresh();
    }

    /// <summary>Alle Attribute in ihrer Reihenfolge, die vorgegebenen zuerst.</summary>
    private List<AttributeDefinition> List => AttributeDefinition.Ordered(_map ? _workspace!.Document.Attributes : _settings!.DefaultAttributes);

    private void Store(IEnumerable<AttributeDefinition> list, string? deleteValues = null)
    {
        _own = true;
        if (_map) _workspace!.SetDefinitions(list.ToList(), deleteValues);
        else _settings!.DefaultAttributes = list.ToList();
        _own = false;
    }

    /// <summary>Änderungen von außen, zum Beispiel Rückgängig. Eigene Änderungen lassen die Felder stehen, damit der Cursor bleibt.</summary>
    public void OnWorkspaceChanged()
    {
        if (_map && !_own) Refresh();
    }

    public void Refresh()
    {
        if (_settings == null) return;
        _showing = true;
        List<AttributeDefinition> own = List.Where(d => !d.IsStandard).ToList();
        OwnList.Children.Clear();
        if (own.Count > 0) OwnList.Children.Add(HeaderRow("Löschen"));
        foreach (AttributeDefinition d in own) OwnList.Children.Add(OwnRow(d));
        EmptyText.Visibility = own.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        FixedList.Children.Clear();
        FixedList.Children.Add(HeaderRow(""));
        foreach (AttributeDefinition d in List.Where(d => d.IsStandard)) FixedList.Children.Add(FixedRow(d));
        _showing = false;
        ShowHint();
    }

    private void Replace(AttributeDefinition changed) => Store(List.Select(d => d.Name == changed.Name ? changed : d));

    private int Count(string name) => _map ? _workspace!.Document.All().Count(t => !string.IsNullOrEmpty(t.Attribute(name))) : 0;

    private static string CountText(int count) => count == 1 ? "bei 1 Knoten" : $"bei {count} Knoten";

    /// <summary>Rückfrage, bevor ein befülltes Attribut aus dem Detailbereich verschwindet.</summary>
    private bool ConfirmHide(AttributeDefinition definition)
    {
        int count = Count(definition.Name);
        return count == 0 || MessageBox.Show(Window.GetWindow(this)!,
            $"Das Attribut „{definition.Label}“ ist {CountText(count)} befüllt.\n\nWirklich ausblenden? Die Werte bleiben in der Datei, stehen aber nicht mehr im Detailbereich und in der Tabelle.",
            "BullBrainDump", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    /// <summary>Knopf mit dem Icon eines Attributs; ein Klick öffnet die Auswahl.</summary>
    private Button IconButton(Func<AttributeDefinition> current, Action<string> choose)
    {
        var image = new IconImage { Width = 22, Height = 22 };
        var button = new Button { Content = image, Width = 36, Height = 36, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
        button.SetResourceReference(StyleProperty, "FlatButton");
        AutomationProperties.SetName(button, "Icon für " + current().Label);

        void ShowIcon()
        {
            string icon = current().Icon;
            image.Icon = icon.Length > 0 ? icon : "add"; // ohne Icon ein blasses Plus
            image.SetResourceReference(IconImage.BrushProperty, icon.Length > 0 ? "bw-ink" : "bw-muted");
            image.Opacity = icon.Length > 0 ? 1 : 0.6;
            button.ToolTip = icon.Length > 0 ? $"Icon ändern ({icon})" : "Icon wählen";
        }

        button.Click += (_, _) =>
        {
            var picker = new IconPicker { Height = 340 };
            var none = new Button { Content = "Kein Icon", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 8), IsEnabled = current().Icon.Length > 0 };
            none.SetResourceReference(StyleProperty, "FlatButton");
            var content = new StackPanel();
            content.Children.Add(none);
            content.Children.Add(picker);
            var frame = new Border { Child = content, Width = 440, Padding = new Thickness(12), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) };
            frame.SetResourceReference(Border.BackgroundProperty, "bw-panel");
            frame.SetResourceReference(Border.BorderBrushProperty, "bw-line");
            frame.SetResourceReference(TextElement.ForegroundProperty, "bw-ink");
            var popup = new Popup { Child = frame, PlacementTarget = button, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
            void Choose(string icon)
            {
                popup.IsOpen = false;
                choose(icon);
                ShowIcon();
                button.Focus();
            }
            picker.Chosen += Choose;
            none.Click += (_, _) => Choose("");
            frame.PreviewKeyDown += (_, e) =>
            {
                if (e.Key != Key.Escape) return;
                e.Handled = true;
                popup.IsOpen = false;
                button.Focus();
            };
            popup.IsOpen = true;
            picker.Reset();
            picker.FocusSearch();
        };
        ShowIcon();
        return button;
    }

    // ---------- Zeilen: beide Listen haben dieselben Spalten ----------

    // Griff zum Verschieben, Icon, Bezeichnung (Rest), Typ, In der Datei, Befüllt, Anzeigen, Löschen
    private static readonly double[] Columns = { 28, 48, 0, 160, 170, 80, 84, 84 };

    private static Border Row(params UIElement?[] cells)
    {
        var grid = new Grid { MinHeight = 40 };
        for (int i = 0; i < Columns.Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = Columns[i] == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(Columns[i]) });
            if (cells[i] is not UIElement cell) continue;
            Grid.SetColumn(cell, i);
            grid.Children.Add(cell);
        }
        var row = new Border { Child = grid, BorderThickness = new Thickness(0, 0, 0, 1) };
        row.SetResourceReference(Border.BorderBrushProperty, "bw-line");
        return row;
    }

    private static Border HeaderRow(string last)
    {
        string[] titles = { "", "Icon", "Bezeichnung", "Typ", "In der Datei", "Befüllt", "Anzeigen", last };
        Border row = Row(titles.Select((title, i) =>
        {
            TextBlock text = Cell(title, muted: true);
            text.FontWeight = FontWeights.SemiBold;
            if (i >= 6)
            {
                text.HorizontalAlignment = HorizontalAlignment.Center;
                text.Margin = new Thickness(0);
            }
            return text;
        }).ToArray());
        ((Grid)row.Child).MinHeight = 30;
        return row;
    }

    // ---------- Reihenfolge: am Griff ziehen oder Pfeiltasten ----------

    private Thumb Grip(AttributeDefinition definition, StackPanel list)
    {
        var grip = new Thumb { Width = 24, Height = 32, Cursor = Cursors.SizeNS, Focusable = true, IsTabStop = true, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Ziehen oder Pfeiltasten: Reihenfolge ändern" };
        grip.SetResourceReference(TemplateProperty, "GripTemplate");
        AutomationProperties.SetName(grip, definition.Label + " verschieben");
        FrameworkElement[] rows = Array.Empty<FrameworkElement>(); // ohne Kopfzeile
        double[] tops = Array.Empty<double>();
        int from = 0, to = 0;
        double start = 0;

        grip.DragStarted += (_, _) =>
        {
            grip.Focus(); // beendet eine laufende Eingabe in der Liste
            rows = list.Children.Cast<FrameworkElement>().Skip(1).ToArray();
            tops = rows.Select(row => row.TranslatePoint(new Point(), list).Y).ToArray();
            from = to = Array.FindIndex(rows, row => row.IsAncestorOf(grip));
            start = Mouse.GetPosition(list).Y;
            Panel.SetZIndex(rows[from], 1);
            rows[from].Opacity = 0.75;
        };
        grip.DragDelta += (_, _) =>
        {
            double height = rows[from].ActualHeight;
            double top = Math.Clamp(tops[from] + Mouse.GetPosition(list).Y - start, tops[0], tops[^1] + rows[^1].ActualHeight - height);
            to = from;
            while (to > 0 && top < tops[to - 1] + rows[to - 1].ActualHeight / 2) to--;
            while (to < rows.Length - 1 && top + height > tops[to + 1] + rows[to + 1].ActualHeight / 2) to++;
            for (int i = 0; i < rows.Length; i++) // die anderen Zeilen machen Platz
                rows[i].RenderTransform = new TranslateTransform(0, i == from ? top - tops[from] : i > from && i <= to ? -height : i < from && i >= to ? height : 0);
            rows[from].BringIntoView();
        };
        grip.DragCompleted += (_, e) =>
        {
            foreach (FrameworkElement row in rows) row.RenderTransform = null;
            rows[from].Opacity = 1;
            Panel.SetZIndex(rows[from], 0);
            if (!e.Canceled && to != from) Move(definition.Name, to - from, list);
        };
        grip.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Up or Key.Down)) return;
            e.Handled = true;
            Move(definition.Name, e.Key == Key.Up ? -1 : 1, list);
        };
        return grip;
    }

    /// <summary>Verschiebt ein Attribut innerhalb seiner Gruppe um so viele Stellen.</summary>
    private void Move(string name, int by, StackPanel list)
    {
        List<AttributeDefinition> all = List;
        int from = all.FindIndex(d => d.Name == name), to = from + by;
        if (from < 0 || to < 0 || to >= all.Count || all[to].IsStandard != all[from].IsStandard) return;
        AttributeDefinition moved = all[from];
        all.RemoveAt(from);
        all.Insert(to, moved);
        _workspace?.EndMerge();
        Store(all);
        _workspace?.EndMerge();
        Refresh();
        // Der Griff behält den Fokus, damit man mit den Pfeiltasten weiterschieben kann
        int row = 1 + all.Where(d => d.IsStandard == moved.IsStandard).ToList().IndexOf(moved);
        UpdateLayout();
        (list.Children[row] as FrameworkElement)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    private static TextBlock Cell(string text, bool muted = false)
    {
        var block = new TextBlock { Text = text, ToolTip = text.Length > 20 ? text : null, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 8, 0) };
        block.SetResourceReference(TextBlock.ForegroundProperty, muted ? "bw-muted" : "bw-ink");
        return block;
    }

    private TextBlock CountCell(string name)
    {
        int count = Count(name);
        TextBlock cell = Cell(count == 0 ? "–" : count.ToString(), muted: true);
        cell.ToolTip = count == 0 ? null : "Befüllt " + CountText(count);
        return cell;
    }

    /// <summary>Auge zum Ein- und Ausblenden im Detailbereich. dimmed: Teile der Zeile, die ausgeblendet blass werden.</summary>
    private Button EyeButton(Func<AttributeDefinition> current, Action<bool> show, params UIElement[] dimmed)
    {
        Button eye = SmallButton();
        void ShowState()
        {
            bool shown = current().Enabled;
            eye.Content = shown ? "\uE7B3" : "\uED1A"; // Auge, durchgestrichenes Auge
            eye.ToolTip = shown ? "Im Detailbereich ausblenden" : "Im Detailbereich einblenden";
            AutomationProperties.SetName(eye, current().Label + (shown ? " ausblenden" : " einblenden"));
            foreach (UIElement e in dimmed) e.Opacity = shown ? 1 : 0.5;
        }
        eye.Click += (_, _) =>
        {
            if (current().Enabled && !ConfirmHide(current())) return;
            show(!current().Enabled);
            ShowState();
        };
        ShowState();
        return eye;
    }

    private static Button SmallButton()
    {
        var button = new Button();
        button.SetResourceReference(StyleProperty, "ToolButton");
        button.HorizontalAlignment = HorizontalAlignment.Center;
        button.VerticalAlignment = VerticalAlignment.Center;
        return button;
    }

    // ---------- Vorgegebene: nur Icon und Auge lassen sich ändern ----------

    private UIElement FixedRow(AttributeDefinition definition)
    {
        AttributeDefinition Current() => List.FirstOrDefault(d => d.Name == definition.Name) ?? definition;

        Button icon = IconButton(Current, chosen => Replace(Current() with { Icon = chosen }));
        TextBlock label = Cell(definition.Label), type = Cell(definition.TypeText);
        Button eye = EyeButton(Current, shown => Replace(Current() with { Enabled = shown }), icon, label, type);
        return Row(Grip(definition, FixedList), icon, label, type, Cell(definition.Name, muted: true), CountCell(definition.Name), eye, null);
    }

    // ---------- Individuelle ----------

    private UIElement OwnRow(AttributeDefinition definition)
    {
        string name = definition.Name;
        AttributeDefinition Current() => List.FirstOrDefault(d => d.Name == name) ?? definition;
        void Change(Func<AttributeDefinition, AttributeDefinition> change)
        {
            if (!_showing) Replace(change(Current()));
        }

        Button icon = IconButton(Current, chosen => Change(d => d with { Icon = chosen }));

        var label = new TextBox { Text = definition.Label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 8, 4) };
        AutomationProperties.SetName(label, "Bezeichnung");
        label.TextChanged += (_, _) =>
        {
            if (label.Text.Trim().Length > 0) Change(d => d with { Label = label.Text.Trim() });
        };
        label.LostKeyboardFocus += (_, _) =>
        {
            if (label.Text.Trim().Length == 0) label.Text = Current().Label;
            _workspace?.EndMerge();
        };
        string before = definition.Label;
        label.GotKeyboardFocus += (_, _) => before = Current().Label;
        label.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) label.Text = before; // Änderung verwerfen, die Seite bleibt offen
            else if (e.Key != Key.Enter) return;
            e.Handled = true;
            LeaveField();
        };

        var options = new TextBox { Text = definition.Options };
        AutomationProperties.SetName(options, "Werte der Auswahlliste");
        options.TextChanged += (_, _) => Change(d => d with { Options = options.Text });
        var optionRow = new DockPanel { Margin = new Thickness(76, 0, 8, 8), Visibility = definition.Type == AttributeType.Choice ? Visibility.Visible : Visibility.Collapsed };
        optionRow.Children.Add(Cell("Werte, mit Komma getrennt", muted: true));
        optionRow.Children.Add(options);

        var type = new ComboBox { ItemsSource = AttributeDefinition.Types.Select(t => t.Text).ToList(), SelectedItem = definition.TypeText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        AutomationProperties.SetName(type, "Typ");
        type.SelectionChanged += (_, _) =>
        {
            if (_showing || type.SelectedIndex < 0) return;
            AttributeType chosen = AttributeDefinition.Types[type.SelectedIndex].Type;
            optionRow.Visibility = chosen == AttributeType.Choice ? Visibility.Visible : Visibility.Collapsed;
            Change(d => d with { Type = chosen });
        };

        Button remove = SmallButton();
        remove.Content = "\uE74D";
        remove.ToolTip = "Löschen";
        AutomationProperties.SetName(remove, definition.Label + " löschen");
        remove.Click += (_, _) => Remove(Current());

        Button eye = EyeButton(Current, shown => Change(d => d with { Enabled = shown }), icon, label, type);
        Border row = Row(Grip(definition, OwnList), icon, label, type, Cell(name, muted: true), CountCell(name), eye, remove);
        UIElement cells = row.Child;
        var content = new StackPanel();
        row.Child = content;
        content.Children.Add(cells);
        content.Children.Add(optionRow);
        return row;
    }

    /// <summary>Beendet die Eingabe: weg vom Feld, danach die Liste neu anzeigen.</summary>
    private void LeaveField()
    {
        Focus();
        Refresh();
    }

    private void Remove(AttributeDefinition definition)
    {
        int count = Count(definition.Name);
        if (count > 0 && MessageBox.Show(Window.GetWindow(this)!,
                $"Das Attribut „{definition.Label}“ wird noch {CountText(count)} verwendet.\n\nMit OK werden das Attribut und diese Daten gelöscht.",
                "BullBrainDump", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
        Store(List.Where(d => d.Name != definition.Name), count > 0 ? definition.Name : null);
        _workspace?.EndMerge();
        Refresh();
    }

    // ---------- Neu ----------

    private void OnNewLabel(object sender, TextChangedEventArgs e) => ShowHint();

    private void ShowHint()
    {
        string label = NewLabel.Text.Trim(), name = AttributeDefinition.NameFrom(label);
        string? problem = label.Length == 0 ? null : Problem(label, name);
        Hint.Text = label.Length == 0 ? "Zum Beispiel „Kosten pro Jahr“ als Zahl oder „Fällig am“ als Datum." : problem ?? $"In der Datei: {name}";
        AddButton.IsEnabled = label.Length > 0 && problem == null;
    }

    private string? Problem(string label, string name)
    {
        if (name.Length == 0) return "Die Bezeichnung braucht mindestens einen Buchstaben oder eine Ziffer.";
        AttributeDefinition? standard = AttributeDefinition.Standard.FirstOrDefault(d => d.Name == name);
        if (standard != null) return $"„{name}“ gibt es schon als „{standard.Label}“.";
        if (!OpmlFile.IsAllowed(name)) return $"„{name}“ hat schon eine feste Bedeutung.";
        return List.Any(d => d.Name == name || d.Label.Equals(label, StringComparison.CurrentCultureIgnoreCase)) ? $"„{label}“ gibt es schon." : null;
    }

    private void OnNewKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        if (AddButton.IsEnabled) Add();
    }

    private void OnAdd(object sender, RoutedEventArgs e) => Add();

    private void Add()
    {
        string label = NewLabel.Text.Trim();
        Store(List.Append(new AttributeDefinition(AttributeDefinition.NameFrom(label), label, AttributeDefinition.Types[NewType.SelectedIndex].Type)));
        _workspace?.EndMerge();
        NewLabel.Clear();
        Refresh();
        NewLabel.Focus();
    }
}
