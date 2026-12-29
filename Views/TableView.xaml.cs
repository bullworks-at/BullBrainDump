using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BullBrainDump.Core;
using Bullworks.Design;

namespace BullBrainDump.Views;

/// <summary>Eine Zeile der Tabelle. Values enthält die Attribute als ein Text, damit gleiche Zeilen als gleich erkannt werden.</summary>
public sealed record TableRow(int Id, int Depth, string Name, string? Path, string LongText, string Tags, string Values, bool IsHit)
{
    private const char Field = '\u001F';

    public static string Pack(IEnumerable<string> values) => string.Join(Field, values);

    public Thickness Indent => new(8 + Depth * 18, 0, 6, 0);
    public FontWeight Weight => IsHit ? FontWeights.Bold : Depth == 0 && Path == null ? FontWeights.SemiBold : FontWeights.Normal;
    public string LongLine => LongText.Replace('\n', ' ');
    public string[] Lines => Values.Replace('\n', ' ').Split(Field);
    public string[] Cells => Values.Split(Field);
    public IEnumerable<CategoryTag> TagList => OutlineRow.Unpack(Tags);
}

/// <summary>
/// Alle Punkte als Tabelle: Bezeichnungen, Kategorien und die im Detailbereich sichtbaren Attribute. Eingeklappte Zweige stehen immer mit darin.
/// Jede Zelle lässt sich direkt bearbeiten: anklicken und tippen, F2 oder noch einmal klicken.
/// In der Reihenfolge der Baumstruktur eingerückt; sortiert oder gefiltert ohne Einrückung, der Weg zum Punkt steht dann im Hinweis.
/// </summary>
public partial class TableView : Grid, IZoomTarget
{
    // Schlüssel der festen Spalten, wie die Attribute in der Datei heißen
    public const string NameKey = "text", LongKey = "_longText", CategoryKey = "category";
    private const double RowHeight = 32, HeadHeight = 34;

    private readonly Workspace _workspace;
    private readonly AppSettings _settings;
    private readonly ObservableCollection<TableRow> _rows = new();
    private readonly List<(string Key, string Label, string Icon, GridViewColumn Column)> _columns = new();
    private readonly ScaleTransform _scale = new(1, 1);
    private List<AttributeDefinition>? _attributes;
    private Dictionary<int, Topic> _topics = new();
    private ScrollViewer? _scroll;
    private string? _sortKey;
    private bool _descending, _syncing, _panning;
    private readonly CategoryPanel _categories;
    private Topic? _editing;
    private string _editKey = "";
    private bool _editingNew;
    private AttributeField? _field;
    private Action<bool>? _finish;
    private Point _last;

    /// <summary>„Kategorien pflegen“ in der Auswahlliste.</summary>
    public event Action? ManageRequested;
    public event Action? ZoomChanged;

    // Die ausgewählte Zelle; der Rahmen darin hängt an diesen beiden Werten
    private static readonly DependencyProperty CurrentRowProperty = DependencyProperty.Register(nameof(CurrentRow), typeof(int), typeof(TableView), new PropertyMetadata(-1));
    private static readonly DependencyProperty CurrentColumnProperty = DependencyProperty.Register(nameof(CurrentColumn), typeof(int), typeof(TableView), new PropertyMetadata(0));

    private int CurrentRow
    {
        get => (int)GetValue(CurrentRowProperty);
        set => SetValue(CurrentRowProperty, value);
    }

    private int CurrentColumn
    {
        get => (int)GetValue(CurrentColumnProperty);
        set => SetValue(CurrentColumnProperty, value);
    }

    public TableView(Workspace workspace, AppSettings settings)
    {
        _workspace = workspace;
        _settings = settings;
        InitializeComponent();
        _categories = new CategoryPanel(workspace, filters: false);
        _categories.Closed += () =>
        {
            if (_editKey == CategoryKey) EndEdit(keep: true, refocus: true);
        };
        _categories.ManageRequested += () => ManageRequested?.Invoke();
        List.ItemsSource = _rows;
        List.Loaded += (_, _) => FindScroller();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) Refresh();
        };
        workspace.Changed += () => Refresh();
        workspace.SelectionChanged += ShowSelection;
        workspace.RevealRequested += Reveal;
    }

    // ---------- Inhalt ----------

    private void Refresh(bool keepPlace = true)
    {
        if (!IsVisible) return;
        List<AttributeDefinition> attributes = AttributeDefinition.Ordered(_workspace.Document.Attributes).Where(d => d.Enabled).ToList();
        if (_attributes == null || !attributes.SequenceEqual(_attributes)) BuildColumns(attributes);

        bool flat = _sortKey != null || _workspace.IsFiltering;
        List<Topic> topics = _workspace.Document.All().Where(_workspace.Matches).ToList();
        if (_sortKey != null) topics = Sort(topics, _sortKey, _descending);
        List<TableRow> wanted = topics.Select(t => RowOf(t, flat)).ToList();

        bool focused = List.IsKeyboardFocusWithin;
        _syncing = true;
        _topics = topics.ToDictionary(t => t.Id);
        Rows.Update(_rows, wanted);
        _syncing = false;
        ShowSelection();
        // Eine ausgetauschte Zeile verliert den Fokus, die Pfeiltasten sollen trotzdem weitergehen
        if (focused && keepPlace) Dispatcher.BeginInvoke(() =>
        {
            if (IsVisible && !IsEditing && (List.IsKeyboardFocusWithin || Keyboard.FocusedElement is null or Window)) FocusSelection();
        }, DispatcherPriority.Input);
    }

    private TableRow RowOf(Topic t, bool flat)
    {
        string name = t.Text.Replace('\n', ' ');
        string? path = flat ? string.Join("  ›  ", t.Ancestors().Reverse().Append(t).Select(a => a.Text.Replace('\n', ' '))) : null;
        return new TableRow(t.Id, flat ? 0 : t.Level - 1, name, path, t.LongText,
            OutlineRow.PackTags(t.Categories.Select(_workspace.Document.FindCategory).OfType<Category>()),
            TableRow.Pack(_attributes!.Select(d => Shown(d, t))), _workspace.IsHit(t));
    }

    private static string Shown(AttributeDefinition d, Topic t) => t.Attribute(d.Name) is { Length: > 0 } value ? d.Display(value).Replace("\r\n", "\n") : "";

    // ---------- Spalten ----------

    private void BuildColumns(List<AttributeDefinition> attributes)
    {
        _attributes = attributes;
        _columns.Clear();
        View.Columns.Clear();
        AddColumn(NameKey, "Kurze Bezeichnung", "", 260, Cell(Templated("NameCell")));
        AddColumn(LongKey, "Lange Bezeichnung", "", 240, Cell(Text(nameof(TableRow.LongLine), nameof(TableRow.LongText), false)));
        AddColumn(CategoryKey, "Kategorien", "", 180, Cell(Templated("CategoryCell")));
        for (int i = 0; i < attributes.Count; i++)
        {
            AttributeDefinition d = attributes[i];
            double width = d.Type switch
            {
                AttributeType.LongText => 280,
                AttributeType.Link => 200,
                AttributeType.Number or AttributeType.YesNo => 110,
                AttributeType.Date => 130,
                _ => 150,
            };
            AddColumn(d.Name, d.Label, d.Icon, width, Cell(d.Type == AttributeType.YesNo ? Check(i)
                : Text($"{nameof(TableRow.Lines)}[{i}]", $"{nameof(TableRow.Cells)}[{i}]", d.Type == AttributeType.Number)));
        }
        if (_columns.All(c => c.Key != _sortKey)) _sortKey = null;
        CurrentColumn = Math.Min(CurrentColumn, _columns.Count - 1);
        ShowHeaders();
    }

    private void AddColumn(string key, string label, string icon, double width, DataTemplate template)
    {
        var column = new GridViewColumn { CellTemplate = template, Width = _settings.TableWidths.GetValueOrDefault(key, width) };
        ((INotifyPropertyChanged)column).PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(GridViewColumn.Width) || double.IsNaN(column.Width)) return; // NaN: Doppelklick auf den Rand passt die Breite an
            if (column.Width < 50) column.Width = 50;
            else _settings.TableWidths[key] = column.Width;
        };
        _columns.Add((key, label, icon, column));
        View.Columns.Add(column);
    }

    /// <summary>Zelle mit Inhalt und dem Rahmen der ausgewählten Zelle.</summary>
    private DataTemplate Cell(FrameworkElementFactory content)
    {
        var frame = new FrameworkElementFactory(typeof(Border));
        frame.SetResourceReference(Border.BorderBrushProperty, "bw-accent");
        frame.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        frame.SetValue(MarginProperty, new Thickness(-6, 0, -6, 0)); // so viel Abstand lässt GridView links und rechts
        frame.SetValue(IsHitTestVisibleProperty, false);
        var shown = new MultiBinding { Converter = IsCurrent.Instance, ConverterParameter = _columns.Count };
        shown.Bindings.Add(new Binding(nameof(TableRow.Id)));
        shown.Bindings.Add(new Binding { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(TableView), 1), Path = new PropertyPath(CurrentRowProperty) });
        shown.Bindings.Add(new Binding { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(TableView), 1), Path = new PropertyPath(CurrentColumnProperty) });
        frame.SetBinding(VisibilityProperty, shown);
        var cell = new FrameworkElementFactory(typeof(Grid));
        cell.AppendChild(content);
        cell.AppendChild(frame);
        return new DataTemplate { VisualTree = cell };
    }

    private FrameworkElementFactory Templated(string template)
    {
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetBinding(ContentPresenter.ContentProperty, new Binding());
        content.SetValue(ContentPresenter.ContentTemplateProperty, Resources[template]);
        return content;
    }

    /// <summary>Einzeiliger Text, der ganze steht im Hinweis.</summary>
    private static FrameworkElementFactory Text(string line, string full, bool right)
    {
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new Binding(line));
        text.SetBinding(ToolTipProperty, new Binding(full) { Converter = WrappedTip.Instance });
        text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        text.SetValue(MarginProperty, new Thickness(2, 0, right ? 6 : 0, 0));
        text.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        if (right) text.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Right);
        return text;
    }

    private static FrameworkElementFactory Check(int index)
    {
        var check = new FrameworkElementFactory(typeof(CheckBox));
        check.SetBinding(ToggleButton.IsCheckedProperty, new Binding($"{nameof(TableRow.Cells)}[{index}]") { Converter = IsYes.Instance, Mode = BindingMode.OneWay });
        check.SetValue(FocusableProperty, false);
        check.SetValue(MarginProperty, new Thickness(2, 0, 0, 0));
        check.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
        check.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        return check;
    }

    private void ShowHeaders()
    {
        foreach (var (key, label, icon, column) in _columns)
        {
            var header = new StackPanel { Orientation = Orientation.Horizontal, ToolTip = "Klick: aufsteigend, absteigend, wieder wie in der Baumstruktur" };
            if (icon.Length > 0)
            {
                var image = new IconImage { Icon = icon, Width = 16, Height = 16, Margin = new Thickness(0, 0, 6, 0) };
                image.SetResourceReference(IconImage.BrushProperty, "bw-muted");
                header.Children.Add(image);
            }
            header.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold });
            if (key == _sortKey) header.Children.Add(new TextBlock { Text = _descending ? "▼" : "▲", FontSize = 9, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            column.Header = header;
        }
    }

    private void OnHeaderClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not GridViewColumnHeader { Column: GridViewColumn column }) return;
        CommitEdit();
        string key = _columns.First(c => c.Column == column).Key;
        if (key != _sortKey) (_sortKey, _descending) = (key, false);
        else if (!_descending) _descending = true;
        else _sortKey = null;
        ShowHeaders();
        Refresh(keepPlace: false);
        List.Focus();
        _scroll?.ScrollToVerticalOffset(0);
    }

    /// <summary>Sortiert Zahlen und Datumsangaben nach ihrem Wert, sonst nach dem Text; Punkte ohne Angabe stehen immer am Ende.</summary>
    private List<Topic> Sort(List<Topic> topics, string key, bool descending)
    {
        AttributeDefinition? d = _attributes!.FirstOrDefault(a => a.Name == key);
        string TextOf(Topic t) => key switch
        {
            NameKey => t.Text,
            LongKey => t.LongText,
            CategoryKey => string.Join(", ", t.Categories),
            _ => d != null ? Shown(d, t) : "",
        };
        double? NumberOf(Topic t) => d?.Type switch
        {
            AttributeType.Number or AttributeType.Text or AttributeType.Choice when double.TryParse(t.Attribute(key), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) => n,
            AttributeType.Date when AttributeDefinition.ParseStoredDate(t.Attribute(key) ?? "") is DateTime date => date.Ticks,
            _ => null,
        };
        var values = topics.Select(t => (Topic: t, Number: NumberOf(t), Text: TextOf(t))).ToList();
        var filled = values.Where(v => v.Text.Length > 0);
        var sorted = descending
            ? filled.OrderByDescending(v => v.Number.HasValue).ThenByDescending(v => v.Number).ThenByDescending(v => v.Text, StringComparer.CurrentCultureIgnoreCase)
            : filled.OrderByDescending(v => v.Number.HasValue).ThenBy(v => v.Number).ThenBy(v => v.Text, StringComparer.CurrentCultureIgnoreCase);
        return sorted.Concat(values.Where(v => v.Text.Length == 0)).Select(v => v.Topic).ToList();
    }

    // ---------- Auswahl ----------

    private void ShowSelection()
    {
        CurrentRow = _workspace.Primary?.Id ?? -1;
        if (_syncing || !IsVisible) return;
        _syncing = true;
        var wanted = _workspace.Selected.Select(t => t.Id).ToHashSet();
        foreach (TableRow row in List.SelectedItems.Cast<TableRow>().Where(r => !wanted.Contains(r.Id)).ToList()) List.SelectedItems.Remove(row);
        var shown = List.SelectedItems.Cast<TableRow>().Select(r => r.Id).ToHashSet();
        foreach (TableRow row in _rows.Where(r => wanted.Contains(r.Id) && !shown.Contains(r.Id)).ToList()) List.SelectedItems.Add(row);
        _syncing = false;
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        // Nicht Workspace.Select: Das würde beim Durchgehen der Tabelle eingeklappte Zweige aufklappen
        _workspace.SelectMany(List.SelectedItems.Cast<TableRow>().Select(r => _topics.GetValueOrDefault(r.Id)).OfType<Topic>());
        _syncing = false;
    }

    private TableRow? RowFor(Topic? topic) => topic == null ? null : _rows.FirstOrDefault(r => r.Id == topic.Id);
    private Topic? TopicOf(object source) => (source as FrameworkElement)?.DataContext is TableRow row ? _topics.GetValueOrDefault(row.Id) : null;

    private void Reveal(Topic topic)
    {
        if (!IsVisible || RowFor(topic) is not TableRow row) return;
        List.ScrollIntoView(row);
        if (List.IsKeyboardFocusWithin) FocusSelection();
    }

    /// <summary>Tastaturfokus in die Zeile des ausgewählten Punkts, damit die Pfeiltasten dort weitergehen.</summary>
    public void FocusSelection()
    {
        if (RowFor(_workspace.Primary) is TableRow row)
        {
            List.ScrollIntoView(row);
            List.UpdateLayout();
            if (List.ItemContainerGenerator.ContainerFromItem(row) is ListViewItem item)
            {
                item.Focus();
                return;
            }
        }
        List.Focus();
    }

    // ---------- Maus ----------

    /// <summary>Spalte unter der Maus oder -1.</summary>
    private int ColumnAt(MouseEventArgs e)
    {
        double x = e.GetPosition(_scroll).X / Zoom + _scroll!.HorizontalOffset;
        for (int i = 0; i < _columns.Count; i++)
            if ((x -= _columns[i].Column.ActualWidth) < 0) return i;
        return -1;
    }

    /// <summary>Der erste Klick wählt die Zelle aus, ein weiterer (auch als Doppelklick) bearbeitet sie. Kästchen schalten sofort um.</summary>
    private void OnCellDown(object sender, MouseButtonEventArgs e)
    {
        if (_scroll == null || TopicOf(e.OriginalSource) is not Topic topic || ColumnAt(e) is not (>= 0 and int column)) return;
        bool wasEditing = IsEditing;
        CommitEdit();
        bool current = !wasEditing && column == CurrentColumn && _workspace.Selected.Count == 1 && _workspace.Primary == topic;
        CurrentColumn = column;
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        if (Definition(_columns[column].Key)?.Type == AttributeType.YesNo)
        {
            bool onBox = false;
            for (DependencyObject? d = e.OriginalSource as DependencyObject; d is Visual && !onBox; d = VisualTreeHelper.GetParent(d)) onBox = d is CheckBox;
            if (!onBox) return;
            _workspace.SelectMany(new[] { topic });
            Toggle(topic, _columns[column].Key);
            FocusSelection();
        }
        else if (current) StartEdit(topic, _columns[column].Key);
        else return;
        e.Handled = true;
    }

    /// <summary>Ein Rechtsklick auf einen ausgewählten Punkt soll die Mehrfachauswahl nicht aufheben.</summary>
    private void OnRightDown(object sender, MouseButtonEventArgs e)
    {
        if (TopicOf(e.OriginalSource) is not Topic topic) return;
        CommitEdit();
        if (_scroll != null && ColumnAt(e) is >= 0 and int column) CurrentColumn = column;
        if (!_workspace.IsSelected(topic)) _workspace.SelectMany(new[] { topic });
        FocusSelection();
        e.Handled = true;
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            ZoomAt(Zoom * ZoomRange.WheelFactor(e.Delta), e.GetPosition(this));
            e.Handled = true;
        }
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            ScrollSideways(-e.Delta);
            e.Handled = true;
        }
        base.OnPreviewMouseWheel(e);
    }

    // Verschieben mit der mittleren Maustaste oder mit Leertaste und linker Maustaste, wie auf der Karte
    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        if (IsEditing || e.ChangedButton != MouseButton.Middle && !(e.ChangedButton == MouseButton.Left && Keyboard.IsKeyDown(Key.Space))) return;
        if (!CaptureMouse()) return;
        _panning = true;
        _last = e.GetPosition(this);
        Cursor = Cursors.SizeAll;
        e.Handled = true;
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);
        if (!_panning || _scroll == null) return;
        Point now = e.GetPosition(this);
        _scroll.ScrollToHorizontalOffset(_scroll.HorizontalOffset - (now.X - _last.X) / Zoom);
        _scroll.ScrollToVerticalOffset(_scroll.VerticalOffset - (now.Y - _last.Y) / Zoom);
        _last = now;
        e.Handled = true;
    }

    protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseUp(e);
        if (!_panning) return;
        ReleaseMouseCapture();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (!_panning) return;
        _panning = false;
        Cursor = null;
    }

    private void ScrollSideways(double distance) => _scroll?.ScrollToHorizontalOffset(_scroll.HorizontalOffset + distance / Zoom);

    // ---------- Zoom ----------

    public double Zoom => _scale.ScaleX;

    private void FindScroller()
    {
        if (_scroll != null || List.Template.FindName("Scroll", List) is not ScrollViewer scroll) return;
        scroll.ApplyTemplate();
        _scroll = scroll;
        ((FrameworkElement)scroll.Template.FindName("Head", scroll)).LayoutTransform = _scale;
        ((FrameworkElement)scroll.Template.FindName("PART_ScrollContentPresenter", scroll)).LayoutTransform = _scale;
    }

    public void ZoomTo(double zoom) => ZoomAt(zoom, new Point(0, HeadHeight * Zoom));

    /// <summary>Zoomt so, dass die Stelle unter <paramref name="point"/> stehen bleibt.</summary>
    private void ZoomAt(double zoom, Point point)
    {
        CommitEdit();
        double old = Zoom;
        zoom = ZoomRange.Clamp(zoom);
        if (_scroll == null || Math.Abs(zoom - old) < 1e-6) return;
        double x = _scroll.HorizontalOffset + point.X / old, y = _scroll.VerticalOffset + point.Y / old;
        _scale.ScaleX = _scale.ScaleY = zoom;
        UpdateLayout();
        _scroll.ScrollToHorizontalOffset(x - point.X / zoom);
        _scroll.ScrollToVerticalOffset(y - point.Y / zoom);
        ZoomChanged?.Invoke();
    }

    public void Fit(FitMode mode)
    {
        const double bar = 14;
        double width = _columns.Sum(c => c.Column.ActualWidth) + 4, height = HeadHeight + _rows.Count * RowHeight;
        if (width < 10 || ActualWidth < 50 || ActualHeight < 50) return;
        double across = (ActualWidth - bar) / width, down = (ActualHeight - bar) / height;
        ZoomTo(mode == FitMode.All ? Math.Min(across, down) : across);
        _scroll?.ScrollToHorizontalOffset(0);
        if (mode == FitMode.All) _scroll?.ScrollToVerticalOffset(0);
    }

    // ---------- Zellen: Tastatur ----------

    private AttributeDefinition? Definition(string key) => _attributes?.FirstOrDefault(d => d.Name == key);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (IsEditing || _columns.Count == 0 || _workspace.Primary is not Topic topic) return;
        string key = _columns[CurrentColumn].Key;
        ModifierKeys modifiers = Keyboard.Modifiers;
        bool control = modifiers == ModifierKeys.Control, plain = modifiers == ModifierKeys.None;
        switch (e.Key)
        {
            case Key.Left when plain: MoveColumn(-1); break;
            case Key.Right when plain: MoveColumn(1); break;
            case Key.Tab when plain: MoveColumn(1); break;
            case Key.Tab when modifiers == ModifierKeys.Shift: MoveColumn(-1); break;
            case Key.F2 or Key.Enter when plain: StartEdit(topic, key); break;
            case Key.Space when plain: // mit gedrückter Leertaste verschiebt Ziehen die Tabelle
                if (!e.IsRepeat && Definition(key)?.Type == AttributeType.YesNo) Toggle(topic, key);
                break;
            case Key.Delete when plain: Clear(topic, key); break;
            case Key.C when control: Copy(topic, key); break;
            case Key.X when control:
                if (Copy(topic, key)) Clear(topic, key);
                break;
            case Key.V when control:
                Paste(topic, key);
                break;
            default: return;
        }
        e.Handled = true;
    }

    /// <summary>Lostippen ersetzt den Inhalt der Zelle, wie in einer Tabellenkalkulation.</summary>
    private void OnTyped(object sender, TextCompositionEventArgs e)
    {
        if (IsEditing || string.IsNullOrWhiteSpace(e.Text) || char.IsControl(e.Text[0]) || _columns.Count == 0 || _workspace.Primary is not Topic topic) return;
        string key = _columns[CurrentColumn].Key;
        if (Definition(key)?.Type != AttributeType.YesNo) StartEdit(topic, key, e.Text);
        e.Handled = true;
    }

    private void MoveColumn(int by)
    {
        CurrentColumn = Math.Clamp(CurrentColumn + by, 0, _columns.Count - 1);
        ShowColumn(CurrentColumn);
    }

    private double LeftOf(int column) => _columns.Take(column).Sum(c => c.Column.ActualWidth);

    private void ShowColumn(int column)
    {
        if (_scroll == null) return;
        double left = LeftOf(column), right = left + _columns[column].Column.ActualWidth;
        if (left < _scroll.HorizontalOffset || right - left > _scroll.ViewportWidth) _scroll.ScrollToHorizontalOffset(left);
        else if (right > _scroll.HorizontalOffset + _scroll.ViewportWidth) _scroll.ScrollToHorizontalOffset(right - _scroll.ViewportWidth);
    }

    private void Toggle(Topic topic, string key) =>
        Set(topic, key, topic.Attribute(key)?.Equals("true", StringComparison.OrdinalIgnoreCase) == true ? "" : "true");

    private void Set(Topic topic, string key, string value)
    {
        _workspace.EndMerge();
        if (key == LongKey) _workspace.SetLongText(topic, value);
        else _workspace.SetAttribute(topic, key, value);
        _workspace.EndMerge();
    }

    /// <summary>Leert die Zelle. Die kurze Bezeichnung bleibt, ein Punkt braucht einen Text.</summary>
    private void Clear(Topic topic, string key)
    {
        if (key == CategoryKey) _workspace.ClearCategories(topic);
        else if (key != NameKey) Set(topic, key, "");
    }

    private bool Copy(Topic topic, string key)
    {
        string text = key switch
        {
            NameKey => topic.Text,
            LongKey => topic.LongText,
            CategoryKey => string.Join(", ", topic.Categories),
            _ => Definition(key) is AttributeDefinition d ? Shown(d, topic) : "",
        };
        try
        {
            if (text.Length > 0) Clipboard.SetText(text.Replace("\n", "\r\n"));
            return text.Length > 0;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            return false; // die Zwischenablage ist gerade von einem anderen Programm belegt
        }
    }

    /// <summary>Text aus der Zwischenablage in die Zelle. Passt er nicht zum Typ der Spalte, bleibt der alte Wert.</summary>
    private void Paste(Topic topic, string key)
    {
        string text;
        try
        {
            text = Clipboard.GetText().Replace("\r\n", "\n").TrimEnd('\n');
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            return;
        }
        if (text.Length == 0 || key == CategoryKey) return;
        if (key == NameKey)
        {
            _workspace.EndMerge();
            if (text.Trim().Length > 0) _workspace.SetText(topic, text);
            return;
        }
        if (Definition(key) is AttributeDefinition d)
        {
            string? value = d.Type switch
            {
                AttributeType.YesNo => text.Trim().ToLowerInvariant() switch { "ja" or "true" or "x" => "true", "nein" or "false" => "", _ => null },
                AttributeType.Choice => d.Choices.FirstOrDefault(c => c.Equals(text.Trim(), StringComparison.CurrentCultureIgnoreCase)),
                _ => d.Parse(text),
            };
            if (value == null) return;
            text = value;
        }
        Set(topic, key, text);
    }

    // ---------- Zellen: Eingabefeld ----------

    public bool IsEditing => _editing != null;

    /// <summary>Kategorien der ausgewählten Punkte, auch mehrerer.</summary>
    public void EditCategories()
    {
        if (_workspace.Primary is Topic topic) StartEdit(topic, CategoryKey);
    }

    /// <summary>
    /// Öffnet das Eingabefeld über der Zelle, passend zum Typ der Spalte. typed: das schon getippte Zeichen, es ersetzt den Inhalt.
    /// isNew: Bleibt der eben angelegte Punkt ohne Text, verschwindet er wieder.
    /// </summary>
    public void StartEdit(Topic topic, string key = NameKey, string? typed = null, bool isNew = false)
    {
        CommitEdit();
        int column = _columns.FindIndex(c => c.Key == key);
        AttributeDefinition? definition = Definition(key);
        if (key != CategoryKey && _workspace.Selected.Count != 1) _workspace.SelectMany(new[] { topic });
        if (_scroll == null || column < 0 || RowFor(topic) is not TableRow row)
        {
            if (isNew) _workspace.CancelNew();
            return;
        }
        CurrentColumn = column;
        if (definition?.Type == AttributeType.YesNo)
        {
            Toggle(topic, key);
            return;
        }
        List.ScrollIntoView(row);
        UpdateLayout();
        ShowColumn(column);
        UpdateLayout();
        if (List.ItemContainerGenerator.ContainerFromItem(row) is not ListViewItem item)
        {
            if (isNew) _workspace.CancelNew();
            return;
        }

        Action focus;
        if (key == CategoryKey)
        {
            Editor.Child = _categories;
            _finish = _ => _categories.Close();
            focus = () => _categories.Open(typed ?? "");
        }
        else if (definition != null)
        {
            var field = new AttributeField(definition, withLabel: false);
            string? changed = null;
            field.Show(topic.Attribute(key) ?? "", keepTyping: false);
            field.ValueChanged += value => changed = value;
            field.Picked += () => EndEdit(keep: true, refocus: true);
            Editor.Child = _field = field;
            _finish = keep =>
            {
                if (keep && changed != null) Set(topic, key, changed);
            };
            focus = () => field.FocusInput(typed);
        }
        else
        {
            bool isName = key == NameKey;
            var box = new TextBox { Text = (isName ? topic.Text : topic.LongText).Replace("\n", "\r\n"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            System.Windows.Automation.AutomationProperties.SetName(box, _columns[column].Label);
            Editor.Child = box;
            _finish = keep =>
            {
                string text = box.Text.Replace("\r\n", "\n").Trim();
                if (!isName)
                {
                    if (keep) Set(topic, key, text);
                }
                else if (isNew && (!keep || text.Length == 0)) _workspace.CancelNew();
                else if (keep && text.Length > 0) _workspace.SetText(topic, text);
                else _workspace.EndMerge();
            };
            focus = () =>
            {
                box.Focus();
                if (typed == null) box.SelectAll();
                else
                {
                    box.Text = typed;
                    box.CaretIndex = typed.Length;
                }
            };
        }
        (_editing, _editKey, _editingNew) = (topic, key, isNew);

        // Bei kleinem Zoom bleibt das Feld lesbar und ragt über die Zelle hinaus
        double scale = Math.Max(Zoom, 0.9), indent = key == NameKey ? row.Indent.Left - 4 : 0;
        double least = definition?.Type is AttributeType.LongText || key == LongKey ? 320 : key == CategoryKey ? 200 : definition?.Type is AttributeType.Date or AttributeType.Link ? 160 : 90;
        Point at = item.TranslatePoint(new Point(LeftOf(column) + indent, 0), this);
        Editor.LayoutTransform = new ScaleTransform(scale, scale);
        Editor.Width = Math.Max(least, (_columns[column].Column.ActualWidth - indent) * Zoom / scale);
        Editor.MinHeight = RowHeight;
        Editor.Visibility = Visibility.Visible;
        Editor.UpdateLayout();
        Canvas.SetLeft(Editor, Math.Max(0, Math.Min(at.X, ActualWidth - 14 - Editor.Width * scale)));
        Canvas.SetTop(Editor, Math.Max(0, Math.Min(at.Y, ActualHeight - 14 - Editor.ActualHeight * scale)));
        focus();
    }

    public void CommitEdit() => EndEdit(keep: true);

    private void EndEdit(bool keep, bool refocus = false)
    {
        if (_editing == null) return;
        refocus |= Editor.IsKeyboardFocusWithin;
        Action<bool>? finish = _finish;
        _editing = null; // zuerst, weil das Ausblenden den Fokus wegnimmt
        _finish = null;
        Editor.Visibility = Visibility.Collapsed;
        finish?.Invoke(keep);
        Editor.Child = null;
        _field = null;
        if (refocus && IsVisible) FocusSelection();
    }

    private void OnEditorKey(object sender, KeyEventArgs e)
    {
        // Die Auswahllisten brauchen ihre Tasten selbst
        if (_editing == null || _editKey == CategoryKey || _field?.IsListOpen == true && e.Key != Key.Tab) return;
        switch (e.Key)
        {
            case Key.Enter when !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift):
                // Weiter in der Zeile darunter, wie in einer Tabellenkalkulation; vor dem Übernehmen gemerkt, weil sich die Sortierung ändern kann
                int index = _rows.ToList().FindIndex(r => r.Id == _editing.Id);
                Topic? below = !_editingNew && index >= 0 && index + 1 < _rows.Count ? _topics.GetValueOrDefault(_rows[index + 1].Id) : null;
                EndEdit(keep: true);
                if (below != null)
                {
                    _workspace.SelectMany(new[] { below });
                    FocusSelection();
                }
                break;
            case Key.Tab:
                EndEdit(keep: true);
                MoveColumn(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1);
                break;
            case Key.Escape:
                EndEdit(keep: false);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    private void OnEditorFocus(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!Editor.IsKeyboardFocusWithin && _editKey != CategoryKey && _field?.IsPicking != true) EndEdit(keep: true);
    }

    /// <summary>Beim Scrollen würde das Eingabefeld sonst über einer anderen Zeile stehen.</summary>
    private void OnScroll(object sender, ScrollChangedEventArgs e)
    {
        if ((e.VerticalChange != 0 || e.HorizontalChange != 0) && _editKey != CategoryKey) CommitEdit();
    }

    private sealed class IsCurrent : IMultiValueConverter
    {
        public static readonly IsCurrent Instance = new();

        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
            values[0] is int id && values[1] is int row && values[2] is int column && id == row && column == (int)parameter ? Visibility.Visible : Visibility.Collapsed;

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    private sealed class IsYes : IValueConverter
    {
        public static readonly IsYes Instance = new();
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is "Ja";
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>Hinweis mit Zeilenumbruch, für lange Texte.</summary>
    private sealed class WrappedTip : IValueConverter
    {
        public static readonly WrappedTip Instance = new();

        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is string { Length: > 12 } text ? new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 480 } : null;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
