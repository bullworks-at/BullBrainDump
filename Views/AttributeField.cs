using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Eingabefeld für ein Attribut im Detailbereich oder in der Tabelle, passend zu seinem Typ.</summary>
public sealed class AttributeField : FieldRow
{
    private readonly AttributeDefinition _definition;
    private readonly TextBox? _text;
    private readonly CheckBox? _check;
    private readonly ComboBox? _choice;
    private string _value = "";
    private bool _showing;

    /// <summary>Neuer Wert, wie er in der Datei steht; leer entfernt das Attribut.</summary>
    public event Action<string>? ValueChanged;
    public event Action? Left;

    /// <summary>Der Kalender ist offen; dann hat das Feld den Fokus nur vorübergehend abgegeben.</summary>
    public bool IsPicking { get; private set; }

    /// <summary>Die Auswahlliste ist aufgeklappt und braucht Enter und Esc selbst.</summary>
    public bool IsListOpen => _choice?.IsDropDownOpen == true;

    /// <summary>Etwas aus Kalender oder Auswahlliste gewählt oder die Liste geschlossen.</summary>
    public event Action? Picked;

    public AttributeField(AttributeDefinition definition, bool withLabel = true)
    {
        _definition = definition;
        if (!withLabel) HideLabel();
        Label = definition.Label;
        SetIcon(definition.Icon);
        Heading.ToolTip = $"In der Datei: {definition.Name}";
        if (definition.Type == AttributeType.YesNo)
        {
            _check = new CheckBox { HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(_check, definition.Label);
            _check.Click += (_, _) => Change(_check.IsChecked == true ? "true" : "");
            Heading.MouseLeftButtonUp += (_, _) => // wie ein label in HTML: Ein Klick auf die Beschriftung schaltet um
            {
                _check.IsChecked = _check.IsChecked != true;
                Change(_check.IsChecked == true ? "true" : "");
            };
            Children.Add(_check);
            return;
        }

        if (definition.Type == AttributeType.Choice)
        {
            _choice = new ComboBox();
            AutomationProperties.SetName(_choice, definition.Label);
            _choice.SelectionChanged += (_, _) =>
            {
                if (!_showing && _choice.SelectedItem is string chosen) Change(_choice.SelectedIndex == 0 ? "" : chosen);
            };
            _choice.DropDownClosed += (_, _) => Picked?.Invoke();
            Children.Add(_choice);
            return;
        }

        _text = new TextBox();
        AutomationProperties.SetName(_text, definition.Label);
        _text.TextChanged += (_, _) => OnText();
        _text.LostKeyboardFocus += (_, _) =>
        {
            ShowText(); // eine ungültige oder anders geschriebene Eingabe durch den gültigen Wert ersetzen
            Left?.Invoke();
        };
        if (definition.Type == AttributeType.LongText)
        {
            _text.AcceptsReturn = true;
            _text.TextWrapping = TextWrapping.Wrap;
            _text.MinHeight = 60;
            _text.MaxHeight = 200;
            _text.VerticalContentAlignment = VerticalAlignment.Top;
            _text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        }

        Button? button = definition.Type switch
        {
            AttributeType.Date => SmallButton("\uE787", "Datum wählen", OpenCalendar),
            AttributeType.Link => SmallButton("\uE8A7", "Im Browser öffnen", () => Browser.Open(_value.Trim())),
            _ => null,
        };
        if (button == null)
        {
            Children.Add(_text);
            return;
        }
        var row = new DockPanel();
        DockPanel.SetDock(button, Dock.Right);
        row.Children.Add(button);
        row.Children.Add(_text);
        Children.Add(row);
    }

    /// <summary>Zeigt einen Wert aus der Datei. keepTyping: Der Punkt ist derselbe, eine laufende Eingabe nicht überschreiben.</summary>
    public void Show(string value, bool keepTyping)
    {
        _value = value;
        _showing = true;
        if (_check != null) _check.IsChecked = value.Equals("true", StringComparison.OrdinalIgnoreCase);
        if (_choice != null)
        {
            // Ein Wert, der nicht mehr in der Liste steht, bleibt wählbar
            var items = new List<string> { "–" };
            items.AddRange(_definition.Choices);
            if (value.Length > 0 && !_definition.Choices.Contains(value)) items.Add(value);
            if (_choice.ItemsSource is not List<string> known || !known.SequenceEqual(items)) _choice.ItemsSource = items;
            _choice.SelectedIndex = value.Length == 0 ? 0 : items.LastIndexOf(value);
        }
        _showing = false;
        if (_text != null && !(keepTyping && _text.IsKeyboardFocusWithin && Plain(_definition.Parse(Plain(_text.Text))) == value)) ShowText();
    }

    /// <summary>Setzt den Tastaturfokus in das Eingabefeld. typed: ersetzt den Text, wenn schon ein Zeichen getippt wurde.</summary>
    public void FocusInput(string? typed)
    {
        if (_choice != null)
        {
            _choice.Focus();
            _choice.IsDropDownOpen = true;
        }
        if (_text == null) return;
        _text.Focus();
        if (typed == null) _text.SelectAll();
        else
        {
            _text.Text = typed;
            _text.CaretIndex = typed.Length;
        }
    }

    private static string Plain(string? text) => text?.Replace("\r\n", "\n") ?? "";

    private void ShowText()
    {
        string shown = Plain(_definition.Display(_value)).Replace("\n", "\r\n");
        _showing = true;
        if (_text!.Text != shown) _text.Text = shown;
        _showing = false;
        MarkValid(true);
    }

    private void OnText()
    {
        if (_showing) return;
        string? value = _definition.Parse(Plain(_text!.Text));
        MarkValid(value != null);
        if (value != null) Change(value);
    }

    private void MarkValid(bool valid)
    {
        if (valid)
        {
            _text!.ClearValue(Control.BorderBrushProperty);
            _text.ToolTip = null;
            return;
        }
        _text!.SetResourceReference(Control.BorderBrushProperty, "bw-danger");
        _text.ToolTip = _definition.Type == AttributeType.Date ? "Kein gültiges Datum, zum Beispiel 24.12.2026" : "Keine gültige Zahl";
    }

    private void Change(string value)
    {
        if (value == _value) return;
        _value = value;
        ValueChanged?.Invoke(value);
    }

    private void OpenCalendar()
    {
        DateTime? date = AttributeDefinition.ParseStoredDate(_value);
        var calendar = new Calendar { SelectedDate = date, DisplayDate = date ?? DateTime.Today };
        var popup = new Popup { Child = calendar, PlacementTarget = _text, Placement = PlacementMode.Bottom, StaysOpen = false };
        calendar.SelectedDatesChanged += (_, _) =>
        {
            if (calendar.SelectedDate is not DateTime chosen) return;
            Change(_definition.StoreDate(chosen.Date + (date?.TimeOfDay ?? TimeSpan.Zero))); // die Uhrzeit von „Erstellt am“ bleibt
            ShowText();
            popup.IsOpen = false;
            Left?.Invoke();
            Picked?.Invoke();
        };
        popup.Closed += (_, _) =>
        {
            IsPicking = false;
            if (_text!.IsVisible) _text.Focus();
        };
        IsPicking = true;
        popup.IsOpen = true;
    }

    private static Button SmallButton(string glyph, string tip, Action action)
    {
        var button = new Button { Content = glyph, ToolTip = tip };
        button.SetResourceReference(StyleProperty, "ToolButton");
        button.Width = button.Height = 30;
        button.VerticalAlignment = VerticalAlignment.Top;
        button.Margin = new Thickness(4, 0, 0, 0);
        AutomationProperties.SetName(button, tip);
        button.Click += (_, _) => action();
        return button;
    }
}
