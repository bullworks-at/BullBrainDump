using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Der Editor: Gliederung links, daneben die Karte mit dem andockbaren Detailbereich, unten die Fußzeile, dazu die gemeinsamen Tastenkürzel.</summary>
public partial class EditorView : UserControl
{
    private readonly Workspace _workspace;
    private readonly AppSettings _settings;
    private readonly MapView _map;
    private readonly OutlineView _outline;
    private readonly DetailPanel _detail;
    private Box _resizeStart;
    private Point _resizeMouse;
    private bool _showingZoom;

    public event Action? StartRequested;
    public event Action? SaveRequested;
    public event Action? SaveAsRequested;

    /// <summary>Eigenschaften öffnen; mit kurzer Bezeichnung gleich bei dieser Kategorie.</summary>
    public event Action<string?>? SettingsRequested;

    public EditorView(Workspace workspace, AppSettings settings)
    {
        _workspace = workspace;
        _settings = settings;
        InitializeComponent();
        _map = new MapView(workspace, settings);
        _outline = new OutlineView(workspace);
        _detail = new DetailPanel(workspace);
        MapHost.Content = _map;
        OutlineHost.Content = _outline;
        DetailHost.Content = _detail;
        _map.ContextMenu = BuildMenu();
        _outline.ContextMenu = BuildMenu();

        OutlineColumn.MaxWidth = 900;
        PlaceOutline();
        LayoutUpdated += (_, _) =>
        {
            if (IsLoaded && OutlineColumn.ActualWidth >= 1) _settings.OutlineWidth = OutlineColumn.ActualWidth;
        };
        WireDetail();
        var filter = new CategoryPanel(workspace, filters: true);
        filter.Left += () => _map.Focus();
        FilterHost.Content = filter;

        _map.ZoomChanged += ShowZoom;
        ShowZoom();
        _map.ChildRequested += AddChild;
        _outline.EditRequested += topic => _map.StartEdit(topic);
        _map.KeyDown += (_, e) => OnTopicKey(e, inMap: true);
        _map.KeyUp += (_, e) =>
        {
            if (e.Key != Key.Space || _map.IsEditing) return;
            if (_map.ReleaseSpace()) ToggleCollapsed();
            e.Handled = true;
        };
        _outline.PreviewKeyDown += (_, e) => OnTopicKey(e, inMap: false);
        workspace.Changed += Refresh;
        workspace.SelectionChanged += Refresh;
        Refresh();
    }

    /// <summary>Nach dem Öffnen: Anfangsansicht der Karte.</summary>
    public void ShowMap()
    {
        SearchBox.Text = _workspace.Query;
        _map.ShowStart();
        _map.Focus();
    }

    /// <summary>Nach den Eigenschaften: geänderte Darstellung übernehmen.</summary>
    public void ApplySettings()
    {
        _map.ResetLooks();
        PlaceDetail();
        _map.Focus();
    }

    public void CommitEdit() => _map.CommitEdit();

    // ---------- Strukturbereich links: Suche und Gliederung ----------

    private void ShowOutline(bool visible)
    {
        bool hadFocus = OutlineArea.IsKeyboardFocusWithin;
        _settings.OutlineVisible = visible;
        PlaceOutline();
        if (!visible && hadFocus) _map.Focus();
    }

    private void PlaceOutline()
    {
        bool visible = _settings.OutlineVisible;
        OutlineToggle.IsChecked = visible;
        OutlineArea.Visibility = OutlineSplitter.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        OutlineColumn.MinWidth = visible ? 180 : 0;
        OutlineColumn.Width = new GridLength(visible ? _settings.OutlineWidth : 0);
    }

    // ---------- Detailbereich ----------

    private void WireDetail()
    {
        _detail.Categories.Left += () => _map.Focus();
        _detail.Categories.ManageRequested += () => SettingsRequested?.Invoke(_workspace.Primary?.Categories.FirstOrDefault());
        _detail.CloseRequested += () => ShowDetail(false);
        _detail.PlaceChosen += place =>
        {
            _settings.Detail.Place = place;
            PlaceDetail();
            ShowPrimary();
        };
        _detail.Dragged += (e, grab) => ShowGhost(DropTarget(e, grab));
        _detail.Dropped += (e, grab) =>
        {
            _settings.Detail = DropTarget(e, grab);
            Ghost.Visibility = Visibility.Collapsed;
            PlaceDetail();
            ShowPrimary();
        };
        _detail.DragCancelled += () => Ghost.Visibility = Visibility.Collapsed;
        _detail.ResizeStarted += () =>
        {
            _resizeStart = _settings.Detail.Bounds(Area.ActualWidth, Area.ActualHeight);
            _resizeMouse = Mouse.GetPosition(Area);
        };
        _detail.Resized += side =>
        {
            Vector moved = Mouse.GetPosition(Area) - _resizeMouse;
            _settings.Detail.Resize(_resizeStart, side.Contains('L'), side.Contains('R'), side.Contains('T'), side.Contains('B'),
                moved.X, moved.Y, Area.ActualWidth, Area.ActualHeight);
            PlaceDetail();
        };
    }

    /// <summary>Der ausgewählte Punkt soll nach dem Andocken nicht unter dem Detailbereich liegen.</summary>
    private void ShowPrimary() => Dispatcher.BeginInvoke(() =>
    {
        if (_workspace.Primary != null) _map.Reveal(_workspace.Primary);
    }, System.Windows.Threading.DispatcherPriority.Loaded);

    private void ShowDetail(bool visible)
    {
        _settings.Detail.Visible = visible;
        PlaceDetail();
        if (!visible) _map.Focus();
    }

    /// <summary>Setzt den Detailbereich an seinen Platz. An einem Rand rückt die Karte zur Seite.</summary>
    private void PlaceDetail()
    {
        double width = Area.ActualWidth, height = Area.ActualHeight;
        DetailLayout detail = _settings.Detail;
        DetailToggle.IsChecked = detail.Visible;
        DetailHost.Visibility = detail.Visible ? Visibility.Visible : Visibility.Collapsed;
        if (width < 1 || height < 1) return;

        Box b = detail.Bounds(width, height);
        Canvas.SetLeft(DetailHost, b.X0);
        Canvas.SetTop(DetailHost, b.Y0);
        DetailHost.Width = b.Width;
        DetailHost.Height = b.Height;
        _detail.Adapt(detail, b.Width);
        MapArea.Margin = !detail.Visible || !detail.IsEdge ? new Thickness() : detail.Place switch
        {
            DetailPlace.Top => new Thickness(0, b.Height, 0, 0),
            DetailPlace.Bottom => new Thickness(0, 0, 0, b.Height),
            DetailPlace.Left => new Thickness(b.Width, 0, 0, 0),
            _ => new Thickness(0, 0, b.Width, 0),
        };
        double bar = FilterBar.IsVisible ? FilterBar.ActualHeight : 0;
        _map.Covered = detail.Visible && !detail.IsEdge ? new Rect(b.X0, b.Y0 - bar, b.Width, b.Height) : null;
    }

    /// <summary>So läge der Bereich, wenn er jetzt losgelassen würde.</summary>
    private DetailLayout DropTarget(MouseEventArgs e, Point grab)
    {
        Point p = e.GetPosition(Area);
        DetailLayout layout = _settings.Detail.Clone();
        layout.Place = DetailLayout.Target(p.X, p.Y, Area.ActualWidth, Area.ActualHeight);
        // War der Bereich breiter angedockt, soll das kleinere Fenster trotzdem unter der Maus liegen
        layout.X = Math.Max(0, Math.Min(p.X - Math.Min(grab.X, layout.Width / 2), Area.ActualWidth - layout.Width));
        layout.Y = Math.Max(0, Math.Min(p.Y - Math.Min(grab.Y, 30), Area.ActualHeight - layout.Height));
        return layout;
    }

    private void ShowGhost(DetailLayout target)
    {
        Box b = target.Bounds(Area.ActualWidth, Area.ActualHeight);
        Canvas.SetLeft(Ghost, b.X0);
        Canvas.SetTop(Ghost, b.Y0);
        Ghost.Width = b.Width;
        Ghost.Height = b.Height;
        Ghost.Visibility = Visibility.Visible;
    }

    private void OnAreaSize(object sender, SizeChangedEventArgs e) => PlaceDetail();

    // ---------- Anzeige ----------

    private void ShowZoom()
    {
        _showingZoom = true;
        ZoomSlider.Value = _map.SliderValue;
        if (!ZoomBox.IsKeyboardFocused) ZoomBox.Text = $"{_map.Zoom * 100:0} %";
        FitAllButton.IsChecked = _map.FitMode == FitMode.All;
        FitWidthButton.IsChecked = _map.FitMode == FitMode.Width;
        _showingZoom = false;
    }

    private void Refresh()
    {
        UndoButton.IsEnabled = _workspace.CanUndo;
        RedoButton.IsEnabled = _workspace.CanRedo;

        FilterBar.Visibility = _workspace.IsFiltering ? Visibility.Visible : Visibility.Collapsed;
        if (_workspace.IsFiltering)
        {
            var names = _workspace.Filter.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase)
                .Concat(_workspace.FilterUncategorized ? new[] { "ohne Kategorie" } : Array.Empty<string>());
            FilterText.Text = $"Filter: {string.Join(" oder ", names)}  ·  {_workspace.MatchingCount} {(_workspace.MatchingCount == 1 ? "Punkt" : "Punkte")}";
            FilterText.ToolTip = FilterText.Text;
        }

        int all = _workspace.Document.All().Count(), selected = _workspace.Selected.Count;
        StatusText.Text = $"{all} {(all == 1 ? "Punkt" : "Punkte")}" + (selected > 1 ? $"  ·  {selected} ausgewählt" : "")
            + $"  ·  {_workspace.FilePath ?? "noch nicht gespeichert"}" + (_workspace.IsDirty && _workspace.FilePath != null ? "  ·  geändert" : "");
        StatusText.ToolTip = _workspace.FilePath;

        SearchPlaceholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        HitText.Text = _workspace.Query.Length == 0 ? "" : $"{_workspace.HitNumber} / {_workspace.Hits.Count}";
    }

    // ---------- Befehle ----------

    private void AddChild()
    {
        _map.CommitEdit();
        if (_workspace.Primary is Topic topic) _map.StartEdit(_workspace.AddChild(topic), isNew: true);
    }

    private void AddSibling()
    {
        _map.CommitEdit();
        if (_workspace.Primary is Topic topic) _map.StartEdit(_workspace.AddSibling(topic), isNew: true);
    }

    private void AddRoot()
    {
        _map.CommitEdit();
        _map.StartEdit(_workspace.AddRoot(), isNew: true);
    }

    private void Edit()
    {
        if (_workspace.Primary is Topic topic) _map.StartEdit(topic);
    }

    private void Delete()
    {
        if (!_workspace.DeleteSelected())
            MessageBox.Show(Window.GetWindow(this)!, "Der letzte Hauptpunkt kann nicht gelöscht werden.", "BullBrainDump", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Cut()
    {
        if (MapClipboard.Copy(_workspace)) Delete();
    }

    private void ChooseCategory()
    {
        _map.CommitEdit();
        if (!_settings.Detail.Visible) ShowDetail(true);
        UpdateLayout();
        _detail.Categories.Open();
    }

    private void ToggleCollapsed()
    {
        if (_workspace.Primary is Topic topic) _workspace.ToggleCollapsed(topic);
    }

    private void SelectAll()
    {
        System.Collections.Generic.IEnumerable<Topic> Visible(Topic t) => _workspace.VisibleChildren(t).SelectMany(Visible).Prepend(t);
        _workspace.SelectMany(_workspace.VisibleRoots.SelectMany(Visible).Where(_workspace.Matches));
    }

    private ContextMenu BuildMenu()
    {
        var menu = new ContextMenu();
        MenuItem Item(string text, Action action)
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
            return item;
        }
        MenuItem collapse = Item("Zweig einklappen (Leertaste)", ToggleCollapsed);
        menu.Opened += (_, _) =>
        {
            Topic? topic = _workspace.Primary;
            collapse.Header = topic?.Collapsed == true ? "Zweig ausklappen (Leertaste)" : "Zweig einklappen (Leertaste)";
            collapse.IsEnabled = topic is { Children.Count: > 0 } && !_workspace.IsFiltering;
        };
        menu.Items.Add(new Separator());
        Item("Unterpunkt (Tab)", AddChild);
        Item("Punkt danach (Enter)", AddSibling);
        Item("Neuer Hauptpunkt", AddRoot);
        menu.Items.Add(new Separator());
        Item("Ganzen Zweig auswählen (Umschalt+Klick)", () =>
        {
            if (_workspace.Primary is Topic topic) _map.SelectBranch(topic);
        });
        Item("In die Mitte rücken", _map.ShowSelection);
        menu.Items.Add(new Separator());
        Item("Ausschneiden (Strg+X)", Cut);
        Item("Kopieren (Strg+C)", () => MapClipboard.Copy(_workspace));
        Item("Löschen (Entf)", Delete);
        return menu;
    }

    // ---------- Tastatur ----------

    /// <summary>Tasten für den ausgewählten Punkt, in Karte und Gliederung gleich.</summary>
    private void OnTopicKey(KeyEventArgs e, bool inMap)
    {
        if (_map.IsEditing) return;
        bool control = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), alt = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        switch (key)
        {
            case Key.Up when alt: _workspace.MoveSelected(-1); break;
            case Key.Down when alt: _workspace.MoveSelected(1); break;
            case Key.C when control: MapClipboard.Copy(_workspace); break;
            case Key.X when control: Cut(); break;
            case Key.V when control: MapClipboard.Paste(_workspace); break;
            case Key.A when control: SelectAll(); break;
            case var _ when control || alt: return;
            case Key.Enter: AddSibling(); break;
            case Key.Tab when !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift): AddChild(); break;
            case Key.F2: Edit(); break;
            case Key.Delete: Delete(); break;
            case Key.Space when inMap: _map.PressSpace(); break; // kurz getippt klappt beim Loslassen, siehe unten
            case Key.Space: ToggleCollapsed(); break;
            case Key.Escape when _map.CancelDrag(): break;
            case Key.Escape when _workspace.IsFiltering: _workspace.ClearFilter(); break;
            case Key.Left or Key.Right or Key.Up or Key.Down when inMap: _map.MoveSelection(key); break;
            case Key.Left when _workspace.Primary is Topic t:
                if (!t.Collapsed && t.Children.Count > 0 && !_workspace.IsFiltering) _workspace.ToggleCollapsed(t);
                else if (t.Parent != null) _workspace.Select(t.Parent);
                _outline.FocusSelection();
                break;
            case Key.Right when _workspace.Primary is Topic t:
                if (t.Collapsed) _workspace.ToggleCollapsed(t);
                else if (_workspace.VisibleChildren(t).FirstOrDefault() is Topic child) _workspace.Select(child);
                _outline.FocusSelection();
                break;
            default: return;
        }
        e.Handled = true;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.F3 && Keyboard.Modifiers == ModifierKeys.None)
        {
            ShowOutline(!_settings.OutlineVisible);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.F4 && Keyboard.Modifiers == ModifierKeys.None)
        {
            ShowDetail(!_settings.Detail.Visible);
            e.Handled = true;
            return;
        }
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) return;
        bool inText = Keyboard.FocusedElement is TextBox; // dort gilt das Rückgängig des Textfelds
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        switch (e.Key)
        {
            case Key.Z when !inText && shift: _workspace.Redo(); break;
            case Key.Z when !inText: _workspace.Undo(); break;
            case Key.Y when !inText: _workspace.Redo(); break;
            case Key.F:
                _map.CommitEdit();
                if (!_settings.OutlineVisible)
                {
                    ShowOutline(true); // die Suche steht im Strukturbereich
                    UpdateLayout();
                }
                SearchBox.Focus();
                SearchBox.SelectAll();
                break;
            case Key.K:
                ChooseCategory();
                break;
            case Key.D0 or Key.NumPad0: _map.Fit(FitMode.Width); break;
            case Key.OemPlus or Key.Add: _map.ZoomStep(1); break;
            case Key.OemMinus or Key.Subtract: _map.ZoomStep(-1); break;
            case Key.D1 or Key.NumPad1: _map.ZoomTo(1); break;
            default: return;
        }
        e.Handled = true;
    }

    // ---------- Suche ----------

    private void OnSearch(object sender, TextChangedEventArgs e)
    {
        if (SearchBox.Text.Trim() != _workspace.Query) _workspace.Search(SearchBox.Text);
        else Refresh();
    }

    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) NextHit(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1);
        else if (e.Key == Key.Escape)
        {
            SearchBox.Clear();
            _map.Focus();
        }
        else return;
        e.Handled = true;
    }

    private void NextHit(int direction) => _workspace.NextHit(direction);

    // ---------- Knöpfe ----------

    private void OnStart(object sender, RoutedEventArgs e) => StartRequested?.Invoke();
    private void OnSave(object sender, RoutedEventArgs e) => SaveRequested?.Invoke();
    private void OnSaveAs(object sender, RoutedEventArgs e) => SaveAsRequested?.Invoke();

    private void OnUndo(object sender, RoutedEventArgs e)
    {
        _map.CommitEdit();
        _workspace.Undo();
        _map.Focus();
    }

    private void OnRedo(object sender, RoutedEventArgs e)
    {
        _workspace.Redo();
        _map.Focus();
    }

    private void OnFitAll(object sender, RoutedEventArgs e) => _map.Fit(FitMode.All);
    private void OnFitWidth(object sender, RoutedEventArgs e) => _map.Fit(FitMode.Width);
    private void OnHand(object sender, RoutedEventArgs e) => _map.HandMode = HandButton.IsChecked == true;
    private void OnZoomIn(object sender, RoutedEventArgs e) => _map.ZoomStep(1);
    private void OnZoomOut(object sender, RoutedEventArgs e) => _map.ZoomStep(-1);
    private void OnZoomReset(object sender, RoutedEventArgs e) => _map.ZoomTo(1);

    private void OnZoomSlider(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_showingZoom && _map != null) _map.ZoomTo(MapView.FromSlider(e.NewValue));
    }

    private void OnZoomKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        _map.Focus(); // beim Verlassen des Felds gilt der Wert
    }

    private void OnZoomEntered(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (double.TryParse(ZoomBox.Text.Replace("%", "").Trim(), out double percent) && percent > 0) _map.ZoomTo(percent / 100);
        ShowZoom();
    }

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(null);
    private void OnOutlineToggle(object sender, RoutedEventArgs e) => ShowOutline(OutlineToggle.IsChecked == true);
    private void OnDetailToggle(object sender, RoutedEventArgs e) => ShowDetail(DetailToggle.IsChecked == true);
    private void OnExpandAll(object sender, RoutedEventArgs e) => _workspace.SetCollapsed(_workspace.Document.All(), false);
    private void OnCollapseAll(object sender, RoutedEventArgs e) => _workspace.SetCollapsed(_workspace.Document.All(), true);
    private void OnClearFilter(object sender, RoutedEventArgs e) => _workspace.ClearFilter();
    private void OnNextHit(object sender, RoutedEventArgs e) => NextHit(1);
    private void OnPreviousHit(object sender, RoutedEventArgs e) => NextHit(-1);
}
