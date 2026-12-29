using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>
/// Alle Angaben zum ausgewählten Punkt: kurze und lange Bezeichnung, Kategorien und die in den Eigenschaften gewählten Attribute.
/// Verschieben, Andocken und Größe meldet er an den Editor, der ihn platziert.
/// </summary>
public partial class DetailPanel : UserControl
{
    private readonly Workspace _workspace;
    private readonly Dictionary<AttributeDefinition, AttributeField> _fields = new();
    private int _shownTopic = -1;
    private bool _showing, _dragging;
    private Point _grab;

    public event Action<MouseEventArgs, Point>? Dragged;
    public event Action<MouseEventArgs, Point>? Dropped;
    public event Action? DragCancelled;
    public event Action? ResizeStarted;

    /// <summary>An einer Seite oder Ecke gezogen, zum Beispiel „L“ oder „RB“; wie weit, misst der Editor an der Maus.</summary>
    public event Action<string>? Resized;
    public event Action<DetailPlace>? PlaceChosen;
    public event Action? CloseRequested;

    public CategoryPanel Categories { get; }

    public DetailPanel(Workspace workspace)
    {
        _workspace = workspace;
        InitializeComponent();
        Categories = new CategoryPanel(workspace, filters: false);
        CategoryHost.Content = Categories;
        foreach (Thumb grip in Grips.Children)
        {
            grip.DragStarted += (_, _) => ResizeStarted?.Invoke();
            grip.DragDelta += (_, _) => Resized?.Invoke((string)grip.Tag);
        }
        workspace.Changed += Refresh;
        workspace.SelectionChanged += Refresh;
        Refresh();
    }

    // ---------- Platz ----------

    /// <summary>Passt Rahmen, Ziehgriffe und Spalten an die Lage an.</summary>
    public void Adapt(DetailLayout layout, double width)
    {
        Frame.CornerRadius = new CornerRadius(layout.IsEdge ? 0 : 10);
        foreach (Thumb grip in Grips.Children)
        {
            string side = (string)grip.Tag;
            bool usable = side.All(c => c switch
            {
                'L' => layout.CanDragLeft,
                'R' => layout.CanDragRight,
                'T' => layout.CanDragTop,
                _ => layout.CanDragBottom,
            });
            grip.Visibility = usable ? Visibility.Visible : Visibility.Collapsed;
        }
        ShowColumns(layout.IsHorizontal && width >= 720);
        _place = layout.Place;
    }

    private DetailPlace _place;

    private void ShowColumns(bool columns)
    {
        if (columns == (Columns.Visibility == Visibility.Visible)) return;
        // Ein Element darf in WPF nur einen Platz haben, deshalb erst überall lösen
        StackHost.Children.Clear();
        Column0.Content = Column1.Content = Column2.Content = null;
        if (columns) (Column0.Content, Column1.Content, Column2.Content) = (NameSection, CategorySection, AttributeRows);
        else
        {
            StackHost.Children.Add(NameSection);
            StackHost.Children.Add(CategorySection);
            StackHost.Children.Add(AttributeRows);
        }
        Columns.Visibility = columns ? Visibility.Visible : Visibility.Collapsed;
        StackScroll.Visibility = columns ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnHeaderDown(object sender, MouseButtonEventArgs e)
    {
        _grab = e.GetPosition(this);
        _dragging = false;
        Header.CaptureMouse();
        e.Handled = true;
    }

    private void OnHeaderMove(object sender, MouseEventArgs e)
    {
        if (!Header.IsMouseCaptured) return;
        if (!_dragging && (e.GetPosition(this) - _grab).Length < 5) return;
        _dragging = true;
        Dragged?.Invoke(e, _grab);
    }

    private void OnHeaderUp(object sender, MouseButtonEventArgs e)
    {
        if (!Header.IsMouseCaptured) return;
        bool dropped = _dragging;
        _dragging = false;
        Header.ReleaseMouseCapture();
        if (dropped) Dropped?.Invoke(e, _grab);
    }

    private void OnHeaderLost(object sender, MouseEventArgs e)
    {
        _dragging = false;
        DragCancelled?.Invoke();
    }

    private void OnPlaceMenu(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = PlaceButton, Placement = PlacementMode.Bottom };
        foreach (var (text, place) in PlaceNames)
        {
            var item = new MenuItem { Header = text, IsChecked = _place == place };
            item.Click += (_, _) => PlaceChosen?.Invoke(place);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    public static readonly (string Text, DetailPlace Place)[] PlaceNames =
    {
        ("Rechts", DetailPlace.Right), ("Links", DetailPlace.Left), ("Oben", DetailPlace.Top), ("Unten", DetailPlace.Bottom),
        ("Ecke oben links", DetailPlace.TopLeft), ("Ecke oben rechts", DetailPlace.TopRight),
        ("Ecke unten links", DetailPlace.BottomLeft), ("Ecke unten rechts", DetailPlace.BottomRight), ("Frei schwebend", DetailPlace.Floating),
    };

    private void OnClose(object sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    // ---------- Inhalt ----------

    /// <summary>Bezeichnungen und Attribute gelten immer nur für einen Punkt, Kategorien auch für mehrere.</summary>
    private Topic? Single => _workspace.Selected.Count == 1 ? _workspace.Primary : null;

    private void Refresh()
    {
        Topic? topic = Single;
        int count = _workspace.Selected.Count;
        _showing = true;
        TitleText.Text = count > 1 ? $"Details: {count} Punkte" : "Details";
        // Beim Tippen steht am Ende vielleicht ein Leerzeichen, das der Punkt nicht übernimmt; das Feld dann in Ruhe lassen
        bool typing = ShortBox.IsKeyboardFocusWithin && topic?.Id == _shownTopic;
        if (!typing || Plain(ShortBox.Text).Trim() != topic!.Text.Trim() && ShortBox.Text.Trim().Length > 0) SetText(ShortBox, topic?.Text ?? "");
        SetText(LongBox, topic?.LongText ?? "");
        ShortBox.IsEnabled = LongBox.IsEnabled = topic != null;
        ShowAttributes(topic);
        _shownTopic = topic?.Id ?? -1;
        _showing = false;
    }

    /// <summary>Alle Beschriftungen gleich breit: 104 px, bei einem längeren Wort so viel wie nötig, höchstens 170.</summary>
    private void AlignLabels()
    {
        List<FieldRow> rows = AttributeRows.Children.OfType<FieldRow>().Concat(new[] { ShortRow, LongRow, CategorySection }).ToList();
        double width = Math.Clamp(rows.Max(r => r.NeededLabelWidth), 104, 170);
        foreach (FieldRow row in rows) row.LabelWidth = width;
    }

    private void ShowAttributes(Topic? topic)
    {
        List<AttributeDefinition> wanted = AttributeDefinition.Ordered(_workspace.Document.Attributes).Where(d => d.Enabled).ToList();
        if (!wanted.SequenceEqual(_fields.Keys))
        {
            _fields.Clear();
            AttributeRows.Children.Clear();
            foreach (AttributeDefinition d in wanted)
            {
                var field = new AttributeField(d);
                field.ValueChanged += value =>
                {
                    if (Single is Topic current && current.Id == _shownTopic) _workspace.SetAttribute(current, d.Name, value);
                };
                field.Left += _workspace.EndMerge;
                _fields[d] = field;
                AttributeRows.Children.Add(field);
            }
            AlignLabels();
        }
        foreach (var (d, field) in _fields)
        {
            field.IsEnabled = topic != null;
            field.Show(topic?.Attribute(d.Name) ?? "", keepTyping: topic?.Id == _shownTopic);
        }
    }

    private static string Plain(string text) => text.Replace("\r\n", "\n");

    private static void SetText(TextBox box, string text)
    {
        if (Plain(box.Text) != text) box.Text = text.Replace("\n", "\r\n");
    }

    private void OnShort(object sender, TextChangedEventArgs e)
    {
        if (!_showing && Single is Topic topic) _workspace.TypeText(topic, ShortBox.Text);
    }

    private void OnShortLeft(object sender, KeyboardFocusChangedEventArgs e)
    {
        // Leer bleibt nicht leer: dann gilt der letzte Text
        if (Single is Topic topic && topic.Id == _shownTopic) _workspace.SetText(topic, ShortBox.Text.Trim().Length > 0 ? ShortBox.Text : topic.Text);
        _workspace.EndMerge();
        Refresh();
    }

    private void OnLong(object sender, TextChangedEventArgs e)
    {
        if (!_showing && Single is Topic topic) _workspace.SetLongText(topic, LongBox.Text);
    }

    private void OnFieldLeft(object sender, KeyboardFocusChangedEventArgs e) => _workspace.EndMerge();
}
