using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

public enum FitMode { None, All, Width }

/// <summary>
/// Die Karte. Punkte und Linien werden selbst gezeichnet, damit auch große Karten flüssig bleiben;
/// nur zum Bearbeiten liegt ein Textfeld über dem Punkt.
/// </summary>
public sealed class MapView : Grid
{
    private const double MinZoom = 0.1, MaxZoom = 4, ToggleSpace = 24, TextWidth = 340, TagGap = 6;
    private const int MaxTags = 3;

    private sealed record Pill(FormattedText? Text, string Color, string Icon, double Width);
    private sealed record Look(string Key, FormattedText Text, bool HasDescription, List<Pill> Tags, FormattedText? More, double Width, double Height);
    private sealed record Kind(double PadX, double PadY, double FontSize, FontWeight Weight, double Radius);

    private static readonly Kind[] Kinds =
    {
        new(16, 10, 17, FontWeights.SemiBold, 10),
        new(12, 7, 14.5, FontWeights.SemiBold, 7),
        new(8, 4, 14, FontWeights.Normal, 5),
    };

    private readonly Workspace _workspace;
    private readonly AppSettings _settings;
    private readonly Dictionary<int, Look> _looks = new();
    private readonly TextBox _editor;
    private readonly ToolTip _tip = new() { Placement = PlacementMode.Mouse, MaxWidth = 420 };
    private readonly DispatcherTimer _tipTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private MapLayout _layout = new();
    private Vector _offset = new(40, 40);
    private double _zoom = 1, _fitLimit = MaxZoom;
    private FitMode _fit;
    private Rect? _covered;
    private string _filterKey = "";
    private (Vector Offset, double Zoom, FitMode Fit)? _beforeFilter;

    private Topic? _hover, _editing, _anchor;
    private bool _editingNew, _ownSelection, _hand, _space, _spaceUsed;

    // Maus: ziehen verschiebt die Ansicht oder Punkte
    private Point _down, _last;
    private bool _panning, _pressed, _dragging, _singleOnUp;
    private Topic? _pressedTopic, _dropTarget;
    private DropPlace _dropPlace;

    public event Action? ZoomChanged;

    /// <summary>Im Textfeld wurde Tab gedrückt: gleich einen Unterpunkt anlegen.</summary>
    public event Action? ChildRequested;

    public MapView(Workspace workspace, AppSettings settings)
    {
        _workspace = workspace;
        _settings = settings;
        Focusable = true;
        FocusVisualStyle = null;
        ClipToBounds = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

        _editor = new TextBox
        {
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            Padding = new Thickness(5, 3, 5, 3),
            MinHeight = 0, // folgt dem Zoom der Karte
        };
        _editor.PreviewKeyDown += OnEditorKey;
        _editor.LostKeyboardFocus += (_, _) => CommitEdit();
        Children.Add(_editor);

        _tipTimer.Tick += (_, _) => ShowTip();
        workspace.Changed += Relayout;
        workspace.SelectionChanged += InvalidateVisual;
        workspace.RevealRequested += topic =>
        {
            if (!_ownSelection) Reveal(topic);
        };
        ThemeManager.Changed += ResetLooks;
        Loaded += (_, _) => ResetLooks();
        SizeChanged += (_, _) => ApplyFit();
        LostKeyboardFocus += (_, _) => _space = false;
    }

    public double Zoom => _zoom;

    // ---------- Aussehen und Anordnung ----------

    public void ResetLooks()
    {
        _looks.Clear();
        Relayout();
    }

    private Brush Res(string name) => TryFindResource(name) as Brush ?? Brushes.Gray;

    private FormattedText Format(string text, double size, FontWeight weight, Brush brush)
    {
        var family = TryFindResource("bw-font") as FontFamily ?? new FontFamily("Segoe UI");
        return new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }

    private Look LookOf(Topic topic, int depth)
    {
        int level = Math.Min(depth, 2);
        List<Category> categories = topic.Categories.Select(c => _workspace.Document.FindCategory(c)).OfType<Category>().ToList();
        bool described = _workspace.Document.Description(topic).Length > 0;
        string key = $"{level}|{_settings.CategoryDisplay}|{described}|{string.Join("\u001F", categories)}|{topic.Text}";
        if (_looks.TryGetValue(topic.Id, out Look? known) && known.Key == key) return known;

        Kind kind = Kinds[level];
        FormattedText text = Format(topic.Text.Length > 0 ? topic.Text : " ", kind.FontSize, kind.Weight, Res(level == 0 ? "bw-on-primary" : "bw-ink"));
        text.MaxTextWidth = TextWidth;
        text.LineHeight = kind.FontSize * 1.35;

        Brush ink = Res("bw-ink");
        List<Pill> tags = categories.Take(MaxTags).Select(c =>
        {
            string shown = _settings.CategoryDisplay == CategoryDisplay.IconAndLabel && c.Label.Length > 0 ? c.Label : c.Name;
            FormattedText? name = _settings.CategoryDisplay != CategoryDisplay.IconOnly ? Format(shown, 11.5, FontWeights.Normal, ink) : null;
            if (name != null)
            {
                name.MaxTextWidth = 170;
                name.MaxLineCount = 1;
                name.Trimming = TextTrimming.CharacterEllipsis;
            }
            return new Pill(name, c.Color, c.Icon, name != null ? name.Width + 28 : 17);
        }).ToList();
        FormattedText? more = categories.Count > MaxTags ? Format("+" + (categories.Count - MaxTags), 11.5, FontWeights.SemiBold, Res(level == 0 ? "bw-on-primary" : "bw-muted")) : null;

        double width = 2 * kind.PadX + Math.Max(text.Width, 12) + (described ? 21 : 0)
            + tags.Sum(t => t.Width + TagGap) + (more != null ? more.Width + TagGap : 0);
        double height = 2 * kind.PadY + text.Height;
        return _looks[topic.Id] = new Look(key, text, described, tags, more, Math.Ceiling(width), Math.Ceiling(height));
    }

    private void Relayout()
    {
        MapLayout old = _layout;
        Vector oldOffset = _offset;
        _layout = MapLayout.Compute(_workspace.VisibleRoots, _workspace.VisibleChildren, (t, depth) =>
        {
            Look look = LookOf(t, depth);
            return (look.Width, look.Height);
        });

        // Der bearbeitete Punkt bleibt am Bildschirm stehen, auch wenn sich darüber etwas verschiebt
        Topic? anchor = _anchor ?? _workspace.Primary;
        if (anchor != null && old.Find(anchor) is MapNode before && _layout.Find(anchor) is MapNode after)
            _offset += new Vector(before.X - after.X, before.MiddleY - after.MiddleY) * _zoom;
        if (_looks.Count > 2 * _layout.Nodes.Count + 500) _looks.Clear();
        if (_hover != null && _layout.Find(_hover) == null) SetHover(null);
        FollowFilter(oldOffset);
        ApplyFit();
        InvalidateVisual();
    }

    /// <summary>Ein neuer Filter zeigt alle Treffer, beim Aufheben kommt die vorige Ansicht zurück.</summary>
    private void FollowFilter(Vector oldOffset)
    {
        string key = _workspace.IsFiltering ? string.Join(",", _workspace.Filter) + _workspace.FilterUncategorized : "";
        if (key == _filterKey) return;
        if (_filterKey.Length == 0) _beforeFilter = (oldOffset, _zoom, _fit);
        _filterKey = key;
        if (key.Length > 0) Fit(FitMode.All, 1);
        else if (_beforeFilter is var (offset, zoom, fit))
        {
            (_offset, _zoom, _fit, _fitLimit) = (offset, zoom, fit, MaxZoom);
            _beforeFilter = null;
            ViewChanged();
            if (_workspace.Primary != null) Reveal(_workspace.Primary);
        }
    }

    // ---------- Zeichnen ----------

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Res("bw-bench"), null, new Rect(RenderSize));
        dc.PushTransform(new MatrixTransform(_zoom, 0, 0, _zoom, _offset.X, _offset.Y));
        var view = new Rect(ToMap(new Point(0, 0)), ToMap(new Point(ActualWidth, ActualHeight)));

        Pen line = NewPen("bw-line-strong", 1.6), active = NewPen("bw-accent", 2.2);
        var path = _workspace.Primary?.Ancestors().Select(a => a.Id).Append(_workspace.Primary.Id).ToHashSet() ?? new HashSet<int>();
        foreach (MapNode node in _layout.Nodes)
        {
            if (node.Topic.Parent is not Topic parent || _layout.Find(parent) is not MapNode from) continue;
            var start = new Point(from.Right, from.MiddleY);
            var end = new Point(node.X, node.MiddleY);
            if (!view.IntersectsWith(new Rect(start, end))) continue;
            double bend = (end.X - start.X) * 0.55;
            var curve = new StreamGeometry();
            using (StreamGeometryContext g = curve.Open())
            {
                g.BeginFigure(start, false, false);
                g.BezierTo(new Point(start.X + bend, start.Y), new Point(end.X - bend, end.Y), end, true, false);
            }
            curve.Freeze();
            dc.DrawGeometry(null, path.Contains(node.Topic.Id) ? active : line, curve);
        }

        foreach (MapNode node in _layout.Nodes)
            if (view.IntersectsWith(new Rect(node.X - 8, node.Y - 8, node.Width + ToggleSpace + 16, node.Height + 16))) DrawNode(dc, node);
        if (_dragging) DrawDrop(dc);
        dc.Pop();
    }

    private Pen NewPen(string brush, double width)
    {
        var pen = new Pen(Res(brush), width);
        pen.Freeze();
        return pen;
    }

    private void DrawNode(DrawingContext dc, MapNode node)
    {
        Look look = LookOf(node.Topic, node.Depth);
        int level = Math.Min(node.Depth, 2);
        Kind kind = Kinds[level];
        var box = new Rect(node.X, node.Y, node.Width, node.Height);
        bool selected = _workspace.IsSelected(node.Topic), hit = _workspace.IsHit(node.Topic);

        bool dimmed = !_workspace.Matches(node.Topic) || _dragging && selected;
        if (dimmed) dc.PushOpacity(0.45);
        if (selected) dc.DrawRoundedRectangle(Res("bw-accent-soft"), null, Rect.Inflate(box, 5, 5), kind.Radius + 5, kind.Radius + 5);
        Brush? fill = level == 0 ? Res("bw-primary") : level == 1 ? Res("bw-surface") : ReferenceEquals(node.Topic, _hover) ? Res("bw-hover") : null;
        Pen? border = selected || hit ? NewPen("bw-accent", 2) : level == 1 ? NewPen("bw-line", 1) : null;
        dc.DrawRoundedRectangle(fill, border, box, kind.Radius, kind.Radius);
        if (hit) dc.DrawRoundedRectangle(Res("bw-accent-soft"), null, box, kind.Radius, kind.Radius);

        double x = node.X + kind.PadX, middle = node.MiddleY;
        dc.DrawText(look.Text, new Point(x, middle - look.Text.Height / 2));
        x += Math.Max(look.Text.Width, 12);
        if (look.HasDescription)
        {
            Pen pen = NewPen(level == 0 ? "bw-on-primary" : "bw-muted", 1.4);
            for (int i = -1; i <= 1; i++) dc.DrawLine(pen, new Point(x + 9, middle + i * 4), new Point(x + (i == 1 ? 16 : 21), middle + i * 4));
            x += 21;
        }
        foreach (Pill tag in look.Tags)
        {
            x += TagGap;
            if (tag.Text == null) CategoryBadge.Draw(dc, new Point(x + 8.5, middle), 17, tag.Color, tag.Icon);
            else
            {
                dc.DrawRoundedRectangle(Res("bw-surface"), NewPen("bw-line", 1), new Rect(x, middle - 9, tag.Width, 18), 9, 9);
                CategoryBadge.Draw(dc, new Point(x + 10, middle), 15, tag.Color, tag.Icon);
                dc.DrawText(tag.Text, new Point(x + 20, middle - tag.Text.Height / 2));
            }
            x += tag.Width;
        }
        if (look.More != null) dc.DrawText(look.More, new Point(x + TagGap, middle - look.More.Height / 2));

        // Knopf zum Klappen: eingeklappt immer mit Anzahl, sonst nur beim Darüberfahren
        if (node.Topic.Children.Count > 0 && !_workspace.IsFiltering && (node.Topic.Collapsed || ReferenceEquals(node.Topic, _hover)))
        {
            Point center = ToggleCenter(node);
            dc.DrawEllipse(Res("bw-panel"), NewPen("bw-line-strong", 1.2), center, 9, 9);
            if (node.Topic.Collapsed)
            {
                int count = node.Topic.Children.Count;
                FormattedText number = Format(count > 99 ? "…" : count.ToString(CultureInfo.CurrentCulture), 10.5, FontWeights.SemiBold, Res("bw-ink"));
                dc.DrawText(number, new Point(center.X - number.Width / 2, center.Y - number.Height / 2));
            }
            else dc.DrawLine(NewPen("bw-ink", 1.4), center + new Vector(-4, 0), center + new Vector(4, 0));
        }
        if (dimmed) dc.Pop();
    }

    private void DrawDrop(DrawingContext dc)
    {
        if (_dropTarget != null && _layout.Find(_dropTarget) is MapNode target)
        {
            Pen pen = NewPen("bw-accent", 3);
            if (_dropPlace == DropPlace.Inside)
                dc.DrawRoundedRectangle(Res("bw-accent-soft"), pen, Rect.Inflate(new Rect(target.X, target.Y, target.Width, target.Height), 4, 4), 8, 8);
            else
            {
                double y = _dropPlace == DropPlace.Before ? target.Y - 3 : target.Bottom + 3;
                dc.DrawLine(pen, new Point(target.X, y), new Point(target.Right, y));
            }
        }
        List<Topic> moved = _workspace.SelectedBranches();
        FormattedText label = Format(moved.Count == 1 ? moved[0].Text : moved.Count + " Punkte", 13, FontWeights.SemiBold, Res("bw-ink"));
        label.MaxTextWidth = 260;
        label.MaxLineCount = 1;
        label.Trimming = TextTrimming.CharacterEllipsis;
        Point at = ToMap(_last) + new Vector(14, 10);
        dc.DrawRoundedRectangle(Res("bw-surface"), NewPen("bw-accent", 1.5), new Rect(at.X, at.Y, label.Width + 16, label.Height + 8), 5, 5);
        dc.DrawText(label, at + new Vector(8, 4));
    }

    // ---------- Ansicht ----------

    private Point ToMap(Point p) => new((p.X - _offset.X) / _zoom, (p.Y - _offset.Y) / _zoom);
    private static Point ToggleCenter(MapNode node) => new(node.Right + 12, node.MiddleY);

    /// <summary>Anfangsansicht: 100 %, der erste Hauptpunkt links in der Mitte. Kleine Karten ganz.</summary>
    public void ShowStart()
    {
        _zoom = 1;
        _fit = FitMode.None;
        if (_layout.Width + 80 <= ActualWidth && _layout.Height + 80 <= ActualHeight) Center();
        else if (_layout.Nodes.Count > 0) _offset = new Vector(32, ActualHeight / 2 - _layout.Nodes[0].MiddleY);
        if (_layout.Nodes.Count > 0) Uncover(_layout.Nodes[0]);
        ViewChanged();
    }

    /// <summary>Welche Einpassung aktiv ist. Sie bleibt es, bis man selbst zoomt, und folgt Fenstergröße und Inhalt.</summary>
    public FitMode FitMode => _fit;

    /// <summary>„Ganzer Bildschirm“ und „Seitenbreite“ aus der Fußzeile der Designvorlage. limit: höchstens so stark vergrößern.</summary>
    public void Fit(FitMode mode, double limit = MaxZoom)
    {
        CommitEdit();
        (_fit, _fitLimit) = (mode, limit);
        ApplyFit();
    }

    private void ApplyFit()
    {
        if (_fit == FitMode.None || _layout.Nodes.Count == 0 || ActualWidth < 1 || ActualHeight < 1) return;
        const double space = 24;
        double middle = ToMap(new Point(0, ActualHeight / 2)).Y;
        // Liegt der Detailbereich in einer Ecke, zählt nur der freie Teil daneben, solange dort genug Platz ist
        double left = 0, right = ActualWidth;
        if (Covered is Rect cover)
        {
            if (cover.Left > ActualWidth - cover.Right) right = cover.Left;
            else left = cover.Right;
            if (right - left < ActualWidth * 0.4) (left, right) = (0, ActualWidth);
        }
        double across = (right - left - 2 * space) / (_layout.Width + ToggleSpace), down = (ActualHeight - 2 * space) / _layout.Height;
        _zoom = Math.Clamp(Math.Min(_fit == FitMode.All ? Math.Min(across, down) : across, _fitLimit), MinZoom, MaxZoom);
        _offset = new Vector(left + (right - left - _layout.Width * _zoom) / 2, (ActualHeight - _layout.Height * _zoom) / 2);
        // Auf Seitenbreite bleibt die Höhe, auf die man gerade schaut
        if (_fit == FitMode.Width && _layout.Height * _zoom > ActualHeight) _offset.Y = ActualHeight / 2 - Math.Clamp(middle, 0, _layout.Height) * _zoom;
        ViewChanged();
    }

    private void Center() => _offset = new Vector((ActualWidth - _layout.Width * _zoom) / 2, (ActualHeight - _layout.Height * _zoom) / 2);

    public void ZoomBy(double factor) => ZoomAt(factor, new Point(ActualWidth / 2, ActualHeight / 2));

    public void ZoomTo(double zoom) => ZoomBy(zoom / _zoom);

    /// <summary>Zum nächsten Zehnerschritt.</summary>
    public void ZoomStep(int direction)
    {
        double percent = Math.Round(_zoom * 100);
        ZoomTo((direction > 0 ? Math.Floor(percent / 10) + 1 : Math.Ceiling(percent / 10) - 1) / 10);
    }

    // Der Regler geht von 0 bis 100 und hat 100 % in der Mitte, wie in Office
    public static double FromSlider(double v) => v <= 50 ? MinZoom + (1 - MinZoom) * v / 50 : 1 + (MaxZoom - 1) * (v - 50) / 50;
    public double SliderValue => _zoom <= 1 ? (_zoom - MinZoom) / (1 - MinZoom) * 50 : 50 + (_zoom - 1) / (MaxZoom - 1) * 50;

    /// <summary>Verschieben: Ziehen bewegt überall die Ansicht, Punkte werden dabei nicht angefasst.</summary>
    public bool HandMode
    {
        get => _hand;
        set
        {
            _hand = value;
            Cursor = null;
            SetHover(null);
        }
    }

    private bool Panning => _hand || _space;

    /// <summary>Solange die Leertaste gedrückt ist, verschiebt Ziehen die Ansicht.</summary>
    public void PressSpace()
    {
        if (!_space) _spaceUsed = false;
        _space = true;
        SetHover(null);
        Cursor = Cursors.SizeAll;
    }

    /// <summary>Leertaste losgelassen. Liefert true, wenn sie nur kurz getippt und nichts verschoben wurde.</summary>
    public bool ReleaseSpace()
    {
        bool tapped = _space && !_spaceUsed;
        _space = false;
        Cursor = null;
        return tapped;
    }

    /// <summary>Der Detailbereich liegt in einer Ecke über der Karte; dort soll kein ausgewählter Punkt verschwinden.</summary>
    public Rect? Covered
    {
        get => _covered;
        set
        {
            if (_covered == value) return;
            _covered = value;
            ApplyFit();
        }
    }

    /// <summary>Rückt den ausgewählten Punkt in die Mitte.</summary>
    public void ShowSelection()
    {
        if (_workspace.Primary == null || _layout.Find(_workspace.Primary) is not MapNode node) return;
        CommitEdit();
        _offset = new Vector(ActualWidth / 2 - (node.X + node.Width / 2) * _zoom, ActualHeight / 2 - node.MiddleY * _zoom);
        Uncover(node);
        InvalidateVisual();
    }

    private void Uncover(MapNode node)
    {
        if (Covered is not Rect cover) return;
        var box = new Rect(node.X * _zoom + _offset.X - 8, node.Y * _zoom + _offset.Y - 8, (node.Width + ToggleSpace) * _zoom + 16, node.Height * _zoom + 16);
        if (!box.IntersectsWith(cover)) return;
        // Auf die freie Seite daneben, wenn dort Platz ist, sonst darüber oder darunter
        bool coverIsLeft = cover.X + cover.Width / 2 < ActualWidth / 2, coverIsTop = cover.Y + cover.Height / 2 < ActualHeight / 2;
        double free = coverIsLeft ? ActualWidth - cover.Right : cover.Left;
        if (box.Width <= free) _offset.X += coverIsLeft ? cover.Right - box.Left : cover.Left - box.Right;
        else _offset.Y += coverIsTop ? cover.Bottom - box.Top : cover.Top - box.Bottom;
    }

    private void ZoomAt(double factor, Point fixedPoint)
    {
        CommitEdit();
        _fit = FitMode.None;
        Point map = ToMap(fixedPoint);
        _zoom = Math.Clamp(_zoom * factor, MinZoom, MaxZoom);
        _offset = new Vector(fixedPoint.X - map.X * _zoom, fixedPoint.Y - map.Y * _zoom);
        ViewChanged();
    }

    private void ViewChanged()
    {
        InvalidateVisual();
        ZoomChanged?.Invoke();
    }

    /// <summary>Schiebt die Ansicht so weit, dass der Punkt ganz zu sehen ist.</summary>
    public void Reveal(Topic topic)
    {
        if (_layout.Find(topic) is not MapNode node || ActualWidth < 1) return;
        const double margin = 28;
        static double Shift(double low, double high, double size)
        {
            if (high - low > size - 2 * margin || low < margin) return margin - low;
            return high > size - margin ? size - margin - high : 0;
        }
        _offset += new Vector(
            Shift(node.X * _zoom + _offset.X, (node.Right + ToggleSpace) * _zoom + _offset.X, ActualWidth),
            Shift(node.Y * _zoom + _offset.Y, node.Bottom * _zoom + _offset.Y, ActualHeight));
        Uncover(node);
        InvalidateVisual();
    }

    // ---------- Text bearbeiten ----------

    public void StartEdit(Topic topic, bool isNew = false)
    {
        CommitEdit();
        Reveal(topic);
        if (_layout.Find(topic) is not MapNode node)
        {
            // Durch einen Filter ausgeblendet: nicht unsichtbar bearbeiten
            if (isNew) _workspace.CancelNew();
            return;
        }
        Kind kind = Kinds[Math.Min(node.Depth, 2)];
        _editing = topic;
        _editingNew = isNew;
        _editor.Text = topic.Text.Replace("\n", "\r\n");
        _editor.FontSize = Math.Max(11, kind.FontSize * _zoom);
        _editor.FontWeight = kind.Weight;
        _editor.MinWidth = Math.Max(140, node.Width * _zoom + 12);
        _editor.MaxWidth = Math.Max(_editor.MinWidth, (TextWidth + 40) * _zoom);
        _editor.Margin = new Thickness(node.X * _zoom + _offset.X + (kind.PadX * _zoom - 8), node.Y * _zoom + _offset.Y + kind.PadY * _zoom - 5, 0, 0);
        _editor.Visibility = Visibility.Visible;
        HideTip();
        _editor.UpdateLayout();
        _editor.Focus();
        _editor.SelectAll();
    }

    public bool IsEditing => _editing != null;

    public void CommitEdit() => EndEdit(keep: true);

    private void EndEdit(bool keep)
    {
        if (_editing is not Topic topic) return;
        bool isNew = _editingNew, focused = _editor.IsKeyboardFocusWithin;
        string text = _editor.Text.Replace("\r\n", "\n").Trim();
        _editing = null; // zuerst, weil das Ausblenden LostKeyboardFocus auslöst
        _editor.Visibility = Visibility.Collapsed;
        if (focused) Focus();
        if (isNew && (!keep || text.Length == 0)) _workspace.CancelNew();
        else if (keep && text.Length > 0) _workspace.SetText(topic, text);
        else _workspace.EndMerge();
    }

    private void OnEditorKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter when !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift):
                EndEdit(keep: true);
                break;
            case Key.Tab:
                bool empty = _editor.Text.Trim().Length == 0;
                EndEdit(keep: true);
                if (!empty) ChildRequested?.Invoke();
                break;
            case Key.Escape:
                EndEdit(keep: false);
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    // ---------- Maus ----------

    private Topic? TopicAt(Point p)
    {
        Point m = ToMap(p);
        return _layout.At(m.X, m.Y)?.Topic;
    }

    private Topic? ToggleAt(Point p)
    {
        if (_workspace.IsFiltering) return null;
        Point m = ToMap(p);
        return _layout.Nodes.FirstOrDefault(n => n.Topic.Children.Count > 0 && (ToggleCenter(n) - m).Length <= 11)?.Topic;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.OriginalSource != this) return; // im Textfeld
        CommitEdit();
        Focus();
        HideTip();
        _down = _last = e.GetPosition(this);
        Topic? topic = TopicAt(_down);

        if (e.ChangedButton == MouseButton.Right)
        {
            if (topic != null && !_workspace.IsSelected(topic)) SelectHere(topic);
            return; // das Menü öffnet WPF beim Loslassen
        }
        if (e.ChangedButton != MouseButton.Left && e.ChangedButton != MouseButton.Middle) return;
        e.Handled = true;

        if (e.ChangedButton == MouseButton.Middle || Panning || topic == null && ToggleAt(_down) == null)
        {
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2 && !Panning) Fit(FitMode.All);
            else
            {
                _panning = true;
                CaptureMouse();
            }
            return;
        }
        if (topic == null)
        {
            _anchor = ToggleAt(_down);
            _workspace.ToggleCollapsed(_anchor!);
            _anchor = null;
            return;
        }
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            _workspace.ToggleSelected(topic);
            return;
        }
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            SelectBranch(topic);
            return;
        }
        if (e.ClickCount == 2)
        {
            SelectHere(topic);
            StartEdit(topic);
            return;
        }
        _singleOnUp = _workspace.IsSelected(topic) && _workspace.Selected.Count > 1;
        if (!_singleOnUp) SelectHere(topic);
        _pressed = true;
        _pressedTopic = topic;
        CaptureMouse();
    }

    /// <summary>Auswählen, ohne die Ansicht unter dem Mauszeiger zu verschieben.</summary>
    private void SelectHere(Topic topic)
    {
        _ownSelection = true;
        _workspace.Select(topic);
        _ownSelection = false;
    }

    /// <summary>Wählt den Punkt mit allen sichtbaren Unterpunkten aus.</summary>
    public void SelectBranch(Topic topic)
    {
        IEnumerable<Topic> Visible(Topic t) => _workspace.VisibleChildren(t).SelectMany(Visible).Append(t);
        _workspace.SelectMany(Visible(topic));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point now = e.GetPosition(this);
        if (_panning)
        {
            _offset += now - _last;
            _last = now;
            _spaceUsed = true;
            Cursor = Cursors.SizeAll;
            InvalidateVisual();
            return;
        }
        _last = now;
        if (_pressed && !_dragging && (now - _down).Length > 6) _dragging = true;
        if (_dragging)
        {
            // Am Rand mitschieben
            double x = now.X < 24 ? 14 : now.X > ActualWidth - 24 ? -14 : 0, y = now.Y < 24 ? 14 : now.Y > ActualHeight - 24 ? -14 : 0;
            _offset += new Vector(x, y);
            FindDropTarget(now);
            Cursor = _dropTarget != null ? Cursors.Arrow : Cursors.No;
            InvalidateVisual();
            return;
        }
        if (Panning)
        {
            Cursor = Cursors.SizeAll;
            return;
        }
        Topic? toggle = ToggleAt(now);
        SetHover(toggle ?? TopicAt(now));
        Cursor = toggle != null || _hover != null ? Cursors.Hand : null;
    }

    private void FindDropTarget(Point p)
    {
        Point m = ToMap(p);
        MapNode? node = _layout.At(m.X, m.Y);
        _dropTarget = null;
        if (node == null) return;
        double part = (m.Y - node.Y) / node.Height;
        _dropPlace = node.Topic.Parent == null ? DropPlace.Inside : part < 0.25 ? DropPlace.Before : part > 0.75 ? DropPlace.After : DropPlace.Inside;
        if (_workspace.CanDrop(node.Topic, _dropPlace)) _dropTarget = node.Topic;
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_panning && !_pressed) return;
        Topic? target = _dragging ? _dropTarget : null;
        Topic? single = !_dragging && _singleOnUp ? _pressedTopic : null;
        DropPlace place = _dropPlace;
        EndMouse();
        if (target != null) _workspace.DropSelected(target, place);
        else if (single != null) SelectHere(single);
        e.Handled = true;
    }

    private void EndMouse()
    {
        _panning = _pressed = _dragging = _singleOnUp = false;
        _pressedTopic = _dropTarget = null;
        Cursor = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
        InvalidateVisual();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_panning || _pressed) EndMouse();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(null);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        // Wie in jedem Hauptbereich der Designvorlage: Strg+Mausrad zoomt, das Mausrad allein bewegt die Ansicht
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) ZoomAt(Math.Exp(Math.Clamp(e.Delta, -120, 120) * 0.0016), e.GetPosition(this));
        else
        {
            CommitEdit();
            _offset += Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? new Vector(e.Delta * 0.7, 0) : new Vector(0, e.Delta * 0.7);
            HideTip();
            InvalidateVisual();
        }
        e.Handled = true;
    }

    /// <summary>Bricht das Verschieben von Punkten ab. Liefert false, wenn gerade nichts gezogen wird.</summary>
    public bool CancelDrag()
    {
        if (!_dragging) return false;
        EndMouse();
        return true;
    }

    // ---------- Kurzhinweis mit langer Bezeichnung, Kategorien und Attributen ----------

    private void SetHover(Topic? topic)
    {
        if (ReferenceEquals(topic, _hover)) return;
        _hover = topic;
        HideTip();
        if (topic != null && (topic.LongText.Length > 0 || topic.Extra.Count > 0 || topic.Categories.Count > 0)) _tipTimer.Start();
        InvalidateVisual();
    }

    private void ShowTip()
    {
        _tipTimer.Stop();
        if (_hover == null || !IsMouseOver || _editing != null) return;
        string text = string.Join("\n\n", new[]
        {
            _hover.LongText,
            string.Join("\n", _hover.Categories.Select(c => _workspace.Document.FindCategory(c)?.FullName ?? c)),
            string.Join("\n", AttributeDefinition.Sort(_workspace.Document.Attributes).Where(d => d.Enabled && _hover.Attribute(d.Name) != null)
                .Select(d => $"{d.Label}: {Shorten(d.Display(_hover.Attribute(d.Name)!))}")),
        }.Where(p => p.Length > 0));
        if (text.Length == 0) return;
        _tip.Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        _tip.PlacementTarget = this;
        _tip.IsOpen = true;
    }

    private static string Shorten(string text) => text.Length > 700 ? text[..700] + " …" : text;

    private void HideTip()
    {
        _tipTimer.Stop();
        _tip.IsOpen = false;
    }

    // ---------- Tastatur ----------

    /// <summary>Pfeiltasten: links zum übergeordneten Punkt, rechts zum ersten Unterpunkt, auf und ab in derselben Spalte.</summary>
    public void MoveSelection(Key key)
    {
        if (_workspace.Primary is not Topic topic || _layout.Find(topic) is not MapNode node)
        {
            if (_layout.Nodes.Count > 0) _workspace.Select(_layout.Nodes[0].Topic);
            return;
        }
        if (key == Key.Right && topic.Collapsed) _workspace.ToggleCollapsed(topic);
        List<MapNode> column = _layout.Nodes.Where(n => n.Depth == node.Depth).ToList();
        int index = column.FindIndex(n => n.Topic == topic);
        Topic? next = key switch
        {
            Key.Left => topic.Parent,
            Key.Right => NearestChild(topic, node),
            Key.Up => column.ElementAtOrDefault(index - 1)?.Topic,
            Key.Down => column.ElementAtOrDefault(index + 1)?.Topic,
            _ => null,
        };
        if (next != null) _workspace.Select(next);
    }

    private Topic? NearestChild(Topic topic, MapNode node) => _workspace.VisibleChildren(topic)
        .Select(_layout.Find).OfType<MapNode>().OrderBy(n => Math.Abs(n.MiddleY - node.MiddleY)).FirstOrDefault()?.Topic;
}
