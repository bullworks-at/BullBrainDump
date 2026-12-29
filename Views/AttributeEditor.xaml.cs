using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Welche Attribute stehen im Detailbereich? Feste aus der OPML-Spezifikation zum Ein- und Ausblenden und eigene mit Bezeichnung und Typ, alle mit Icon.</summary>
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

    private IReadOnlyList<AttributeDefinition> List => _map ? _workspace!.Document.Attributes : _settings!.DefaultAttributes;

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
        OwnList.Children.Clear();
        foreach (AttributeDefinition d in AttributeDefinition.Sort(List.Where(d => !d.IsStandard).Concat(Found()).Concat(AttributeDefinition.Standard)))
            OwnList.Children.Add(d.IsStandard ? FixedRow(d) : OwnRow(d));
        _showing = false;
        ShowHint();
    }

    /// <summary>Attribute anderer Programme, die in der Karte vorkommen, aber noch nicht eingerichtet sind.</summary>
    private IEnumerable<AttributeDefinition> Found() => !_map ? Enumerable.Empty<AttributeDefinition>()
        : _workspace!.Document.All().SelectMany(t => t.Extra).Where(a => !a.IsNamespaceDeclaration && a.Name.NamespaceName.Length == 0)
            .Select(a => a.Name.LocalName).Distinct()
            .Where(n => OpmlFile.IsAllowed(n) && List.All(d => d.Name != n) && AttributeDefinition.Standard.All(d => d.Name != n))
            .Select(n => new AttributeDefinition(n, n, AttributeType.Text, false));

    private int Count(string name) => _map ? _workspace!.Document.All().Count(t => !string.IsNullOrEmpty(t.Attribute(name))) : 0;

    private static string CountText(int count) => count == 0 ? "" : count == 1 ? "bei 1 Knoten" : $"bei {count} Knoten";

    /// <summary>Rückfrage, bevor ein befülltes Attribut aus dem Detailbereich verschwindet.</summary>
    private bool ConfirmHide(AttributeDefinition definition)
    {
        int count = Count(definition.Name);
        return count == 0 || MessageBox.Show(Window.GetWindow(this)!,
            $"Das Attribut „{definition.Label}“ ist {CountText(count)} befüllt.\n\nWirklich ausblenden? Die Werte bleiben in der Datei, stehen aber nicht mehr im Detailbereich.",
            "BullBrainDump", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    /// <summary>Knopf mit dem Icon eines Attributs; ein Klick öffnet die Auswahl.</summary>
    private Button IconButton(Func<AttributeDefinition> current, Action<string> choose)
    {
        var image = new IconImage { Width = 22, Height = 22 };
        var button = new Button { Content = image, Width = 36, Height = 36, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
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

    // ---------- Feste: nur das Auge und das Icon lassen sich ändern ----------

    private UIElement FixedRow(AttributeDefinition definition)
    {
        AttributeDefinition Current() => List.FirstOrDefault(d => d.Name == definition.Name) ?? definition;
        void Change(AttributeDefinition changed) => Store(List.Where(d => d.Name != definition.Name).Append(changed));

        Button icon = IconButton(Current, chosen => Change(Current() with { Icon = chosen }));
        icon.Margin = new Thickness(24, 0, 8, 0);
        var label = new TextBlock { Text = definition.Label, VerticalAlignment = VerticalAlignment.Center };
        var type = new TextBlock { Text = definition.TypeText, Width = 143, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(17, 0, 0, 0) };
        var eye = new Button();
        eye.SetResourceReference(StyleProperty, "ToolButton");
        eye.Margin = new Thickness(6, 0, 0, 0);

        void ShowState()
        {
            bool shown = Current().Enabled;
            eye.Content = shown ? "\uE7B3" : "\uED1A"; // Auge, durchgestrichenes Auge
            eye.ToolTip = shown ? "Im Detailbereich ausblenden" : "Im Detailbereich einblenden";
            AutomationProperties.SetName(eye, definition.Label + (shown ? " ausblenden" : " einblenden"));
            icon.Opacity = label.Opacity = type.Opacity = shown ? 1 : 0.5;
        }
        eye.Click += (_, _) =>
        {
            if (Current().Enabled && !ConfirmHide(definition)) return;
            Change(Current() with { Enabled = !Current().Enabled });
            ShowState();
        };
        ShowState();

        var first = new DockPanel { MinHeight = 32 };
        DockPanel.SetDock(eye, Dock.Right);
        DockPanel.SetDock(type, Dock.Right);
        DockPanel.SetDock(icon, Dock.Left);
        foreach (UIElement e in new UIElement[] { eye, type, icon, label }) first.Children.Add(e);
        TextBlock note = Muted($"In der Datei: {definition.Name}{(Count(definition.Name) is > 0 and var n ? "  ·  " + CountText(n) : "")}");
        note.Margin = new Thickness(68, 0, 0, 0);
        var row = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        row.Children.Add(first);
        row.Children.Add(note);
        return row;
    }

    // ---------- Eigene ----------

    private UIElement OwnRow(AttributeDefinition definition)
    {
        string name = definition.Name;
        AttributeDefinition Current() => List.FirstOrDefault(d => d.Name == name) ?? definition;
        void Change(Func<AttributeDefinition, AttributeDefinition> change)
        {
            if (_showing) return;
            AttributeDefinition changed = change(Current());
            Store(List.Where(d => d.Name != name).Append(changed));
        }

        var check = new CheckBox { IsChecked = definition.Enabled, VerticalAlignment = VerticalAlignment.Center, Width = 24, ToolTip = "Im Detailbereich anzeigen" };
        AutomationProperties.SetName(check, definition.Label + " im Detailbereich anzeigen");
        check.Click += (_, _) =>
        {
            if (check.IsChecked != true && !ConfirmHide(Current())) check.IsChecked = true;
            else Change(d => d with { Enabled = check.IsChecked == true });
        };

        var label = new TextBox { Text = definition.Label, VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(label, "Bezeichnung");
        label.TextChanged += (_, _) =>
        {
            if (label.Text.Trim().Length > 0) Change(d => d with { Label = label.Text.Trim() });
        };
        label.LostKeyboardFocus += (_, _) =>
        {
            if (label.Text.Trim().Length == 0) label.Text = Current().Label;
        };

        var options = new TextBox { Text = definition.Options };
        AutomationProperties.SetName(options, "Werte der Auswahlliste");
        options.TextChanged += (_, _) => Change(d => d with { Options = options.Text });
        var optionRow = new DockPanel { Margin = new Thickness(68, 6, 38, 0), Visibility = definition.Type == AttributeType.Choice ? Visibility.Visible : Visibility.Collapsed };
        TextBlock optionLabel = Muted("Werte, mit Komma getrennt");
        optionLabel.Margin = new Thickness(0, 0, 8, 0);
        optionRow.Children.Add(optionLabel);
        optionRow.Children.Add(options);

        var type = new ComboBox { ItemsSource = AttributeDefinition.Types.Select(t => t.Text).ToList(), SelectedItem = definition.TypeText, Width = 152, Margin = new Thickness(8, 0, 0, 0) };
        AutomationProperties.SetName(type, "Typ");
        type.SelectionChanged += (_, _) =>
        {
            if (_showing || type.SelectedIndex < 0) return;
            AttributeType chosen = AttributeDefinition.Types[type.SelectedIndex].Type;
            optionRow.Visibility = chosen == AttributeType.Choice ? Visibility.Visible : Visibility.Collapsed;
            Change(d => d with { Type = chosen });
        };

        var remove = new Button { Content = "\uE74D", ToolTip = "Löschen", IsEnabled = List.Any(d => d.Name == name) || Count(name) > 0 };
        remove.SetResourceReference(StyleProperty, "ToolButton");
        remove.Margin = new Thickness(6, 0, 0, 0);
        AutomationProperties.SetName(remove, definition.Label + " löschen");
        remove.Click += (_, _) => Remove(Current());

        var first = new DockPanel();
        DockPanel.SetDock(remove, Dock.Right);
        DockPanel.SetDock(type, Dock.Right);
        DockPanel.SetDock(check, Dock.Left);
        Button icon = IconButton(Current, chosen => Change(d => d with { Icon = chosen }));
        DockPanel.SetDock(icon, Dock.Left);
        foreach (UIElement e in new UIElement[] { remove, type, check, icon, label }) first.Children.Add(e);
        var row = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        row.Children.Add(first);
        row.Children.Add(optionRow);
        TextBlock note = Muted($"In der Datei: {name}{(Count(name) is > 0 and var n ? "  ·  " + CountText(n) : "")}");
        note.Margin = new Thickness(68, 4, 0, 0);
        row.Children.Add(note);
        return row;
    }

    private void Remove(AttributeDefinition definition)
    {
        string? deleteValues = null;
        int count = Count(definition.Name);
        if (count > 0)
        {
            MessageBoxResult answer = MessageBox.Show(Window.GetWindow(this)!,
                $"„{definition.Label}“ ist {CountText(count)} befüllt. Auch diese Werte löschen?\n\nNein: Die Werte bleiben in der Datei, stehen aber nicht mehr im Detailbereich.",
                "BullBrainDump", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Cancel) return;
            if (answer == MessageBoxResult.Yes) deleteValues = definition.Name;
        }
        Store(List.Where(d => d.Name != definition.Name), deleteValues);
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

    private static TextBlock Muted(string text)
    {
        var block = new TextBlock { Text = text, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, "bw-muted");
        return block;
    }
}
