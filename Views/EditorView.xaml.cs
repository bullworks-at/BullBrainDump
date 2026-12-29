using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Der Editor: Gliederung links, daneben Baumstruktur oder Tabelle mit dem andockbaren Detailbereich, unten die Fußzeile, dazu die gemeinsamen Tastenkürzel.</summary>
public partial class EditorView : UserControl
{
    private readonly Workspace _workspace;
    private readonly AppSettings _settings;
    private readonly MapView _map;
    private readonly TableView _table;
    private readonly OutlineView _outline;
    private readonly DetailPanel _detail;
    private Box _resizeStart;
    private Point _resizeMouse;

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
        _table = new TableView(workspace, settings);
        _outline = new OutlineView(workspace);
        _detail = new DetailPanel(workspace);
        MapHost.Content = _map;
        TableHost.Content = _table;
        OutlineHost.Content = _outline;
        DetailHost.Content = _detail;
        _map.ContextMenu = BuildMenu();
        _table.ContextMenu = BuildMenu(inTable: true);
        _outline.ContextMenu = BuildMenu();

        OutlineColumn.MaxWidth = 900;
        PlaceOutline();
        LayoutUpdated += (_, _) =>
        {
            if (IsLoaded && OutlineColumn.ActualWidth >= 1) _settings.OutlineWidth = OutlineColumn.ActualWidth;
        };
        WireDetail();
        var filter = new CategoryPanel(workspace, filters: true);
        filter.Left += () => FocusMain();
        FilterHost.Content = filter;

        PlaceView();
        _map.ChildRequested += AddChild;
        _table.ManageRequested += () => SettingsRequested?.Invoke(_workspace.Primary?.Categories.FirstOrDefault());
        _outline.EditRequested += topic => StartEdit(topic);
        _map.KeyDown += (_, e) => OnTopicKey(e, inMap: true);
        _map.KeyUp += (_, e) =>
        {
            if (e.Key != Key.Space || _map.IsEditing) return;
            if (_map.ReleaseSpace()) ToggleCollapsed();
            e.Handled = true;
        };
        _outline.PreviewKeyDown += (_, e) => OnTopicKey(e, inMap: false);
        _table.PreviewKeyDown += (_, e) => OnTableKey(e);
        workspace.Changed += Refresh;
        workspace.SelectionChanged += Refresh;
        Refresh();
    }

    /// <summary>Nach dem Öffnen: Anfangsansicht der Karte.</summary>
    public void ShowMap()
    {
        SearchBox.Text = _workspace.Query;
        _map.ShowStart();
        FocusMain();
    }

    /// <summary>Nach den Eigenschaften: geänderte Darstellung übernehmen.</summary>
    public void ApplySettings()
    {
        _map.ResetLooks();
        PlaceDetail();
        FocusMain();
    }

    public void CommitEdit()
    {
        _map.CommitEdit();
        _table.CommitEdit();
    }

    // ---------- Hauptbereich: Baumstruktur oder Tabelle ----------

    private bool TableShown => _settings.TableVisible;

    private void ShowTable(bool table)
    {
        CommitEdit();
        _settings.TableVisible = table;
        PlaceView();
        UpdateLayout();
        // In der Tabelle sind auch Punkte aus eingeklappten Zweigen wählbar, auf der Karte wäre die Auswahl sonst unsichtbar
        if (!table && _workspace.Selected.Count == 1) _workspace.Select(_workspace.Primary!);
        FocusMain();
    }

    private void PlaceView()
    {
        // Die Karte bleibt nur verborgen und behält so ihre Größe und ihren Ausschnitt
        MapHost.Visibility = TableShown ? Visibility.Hidden : Visibility.Visible;
        TableHost.Visibility = TableShown ? Visibility.Visible : Visibility.Collapsed;
        ViewButton.Content = TableShown ? "Baumstruktur" : "Tabellen Ansicht";
        ViewButton.ToolTip = TableShown ? "Im Hauptbereich die Baumstruktur zeigen (F5)" : "Im Hauptbereich alle Punkte als Tabelle zeigen (F5)";
        Footer.Target = TableShown ? _table : _map;
        PlaceDetail();
    }

    private void FocusMain()
    {
        if (TableShown) _table.FocusSelection();
        else _map.Focus();
    }

    private void StartEdit(Topic topic, bool isNew = false)
    {
        if (TableShown) _table.StartEdit(topic, isNew: isNew);
        else _map.StartEdit(topic, isNew);
    }

    // ---------- Strukturbereich links: Suche und Gliederung ----------

    private void ShowOutline(bool visible)
    {
        bool hadFocus = OutlineArea.IsKeyboardFocusWithin;
        _settings.OutlineVisible = visible;
        PlaceOutline();
        if (!visible && hadFocus) FocusMain();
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
        _detail.Categories.Left += () => FocusMain();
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
        if (!visible) FocusMain();
    }

    /// <summary>Setzt den Detailbereich an seinen Platz. An einem Rand rückt die Karte zur Seite.</summary>
    private void PlaceDetail()
    {
        double width = Area.ActualWidth, height = Area.ActualHeight;
        DetailLayout detail = _settings.Detail;
        // In der Tabelle werden die Werte direkt bearbeitet
        bool visible = detail.Visible && !TableShown;
        DetailToggle.IsEnabled = !TableShown;
        DetailToggle.IsChecked = visible;
        DetailToggle.ToolTip = TableShown ? "In der Tabellen Ansicht bearbeitest du die Werte direkt in der Tabelle" : "Detailbereich ein- oder ausblenden (F4)";
        DetailHost.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (width < 1 || height < 1) return;

        Box b = detail.Bounds(width, height);
        Canvas.SetLeft(DetailHost, b.X0);
        Canvas.SetTop(DetailHost, b.Y0);
        DetailHost.Width = b.Width;
        DetailHost.Height = b.Height;
        _detail.Adapt(detail, b.Width);
        MapArea.Margin = !visible || !detail.IsEdge ? new Thickness() : detail.Place switch
        {
            DetailPlace.Top => new Thickness(0, b.Height, 0, 0),
            DetailPlace.Bottom => new Thickness(0, 0, 0, b.Height),
            DetailPlace.Left => new Thickness(b.Width, 0, 0, 0),
            _ => new Thickness(0, 0, b.Width, 0),
        };
        double bar = FilterBar.IsVisible ? FilterBar.ActualHeight : 0;
        _map.Covered = visible && !detail.IsEdge ? new Rect(b.X0, b.Y0 - bar, b.Width, b.Height) : null;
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
        Footer.Status($"{all} {(all == 1 ? "Punkt" : "Punkte")}" + (selected > 1 ? $"  ·  {selected} ausgewählt" : "")
            + $"  ·  {_workspace.FilePath ?? "noch nicht gespeichert"}" + (_workspace.IsDirty && _workspace.FilePath != null ? "  ·  geändert" : ""));

        SearchPlaceholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        HitText.Text = _workspace.Query.Length == 0 ? "" : $"{_workspace.HitNumber} / {_workspace.Hits.Count}";
    }

    // ---------- Befehle ----------

    private void AddChild()
    {
        CommitEdit();
        if (_workspace.Primary is Topic topic) StartEdit(_workspace.AddChild(topic), isNew: true);
    }

    private void AddSibling()
    {
        CommitEdit();
        if (_workspace.Primary is Topic topic) StartEdit(_workspace.AddSibling(topic), isNew: true);
    }

    private void AddRoot()
    {
        CommitEdit();
        StartEdit(_workspace.AddRoot(), isNew: true);
    }

    private void Edit()
    {
        if (_workspace.Primary is Topic topic) StartEdit(topic);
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
        CommitEdit();
        if (TableShown)
        {
            _table.EditCategories();
            return;
        }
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

    private ContextMenu BuildMenu(bool inTable = false)
    {
        var menu = new ContextMenu();
        MenuItem Item(string text, Action action)
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
            return item;
        }
        if (!inTable)
        {
            MenuItem collapse = Item("Zweig einklappen (Leertaste)", ToggleCollapsed);
            menu.Opened += (_, _) =>
            {
                Topic? topic = _workspace.Primary;
                collapse.Header = topic?.Collapsed == true ? "Zweig ausklappen (Leertaste)" : "Zweig einklappen (Leertaste)";
                collapse.IsEnabled = topic is { Children.Count: > 0 } && !_workspace.IsFiltering;
            };
            menu.Items.Add(new Separator());
        }
        Item(inTable ? "Unterpunkt (Umschalt+Einfg)" : "Unterpunkt (Tab)", AddChild);
        Item(inTable ? "Punkt danach (Einfg)" : "Punkt danach (Enter)", AddSibling);
        Item("Neuer Hauptpunkt", AddRoot);
        menu.Items.Add(new Separator());
        Item(inTable ? "Ganzen Zweig auswählen" : "Ganzen Zweig auswählen (Umschalt+Klick)", () =>
        {
            if (_workspace.Primary is not Topic topic) return;
            if (inTable) _workspace.SelectMany(topic.Branch().Where(_workspace.Matches).Reverse()); // der Punkt selbst zuletzt, er bleibt der maßgebliche
            else _map.SelectBranch(topic);
        });
        if (!inTable) Item("In die Mitte rücken", _map.ShowSelection);
        menu.Items.Add(new Separator());
        Item(inTable ? "Zweig ausschneiden" : "Ausschneiden (Strg+X)", Cut);
        Item(inTable ? "Zweig kopieren" : "Kopieren (Strg+C)", () => MapClipboard.Copy(_workspace));
        Item(inTable ? "Zweig löschen (Strg+Entf)" : "Löschen (Entf)", Delete);
        return menu;
    }

    // ---------- Tastatur ----------

    /// <summary>Tasten für ganze Punkte in der Tabelle; die für einzelne Zellen behandelt sie selbst.</summary>
    private void OnTableKey(KeyEventArgs e)
    {
        if (_table.IsEditing) return;
        switch (e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers)
        {
            case (Key.Up, ModifierKeys.Alt): _workspace.MoveSelected(-1); break;
            case (Key.Down, ModifierKeys.Alt): _workspace.MoveSelected(1); break;
            case (Key.Insert, ModifierKeys.None): AddSibling(); break;
            case (Key.Insert, ModifierKeys.Shift): AddChild(); break;
            case (Key.Delete, ModifierKeys.Control): Delete(); break;
            case (Key.Escape, ModifierKeys.None) when _workspace.IsFiltering: _workspace.ClearFilter(); break;
            default: return;
        }
        e.Handled = true;
    }

    /// <summary>Tasten für den ausgewählten Punkt, in Karte und Gliederung gleich.</summary>
    private void OnTopicKey(KeyEventArgs e, bool inMap)
    {
        if (_map.IsEditing || _table.IsEditing) return;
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
            if (!TableShown) ShowDetail(!_settings.Detail.Visible);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.F5 && Keyboard.Modifiers == ModifierKeys.None)
        {
            ShowTable(!TableShown);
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
                CommitEdit();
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
            FocusMain();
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
        CommitEdit();
        _workspace.Undo();
        FocusMain();
    }

    private void OnRedo(object sender, RoutedEventArgs e)
    {
        _workspace.Redo();
        FocusMain();
    }

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(null);
    private void OnOutlineToggle(object sender, RoutedEventArgs e) => ShowOutline(OutlineToggle.IsChecked == true);
    private void OnTestO365(object sender, RoutedEventArgs e) => new O365Window(Window.GetWindow(this)!, _settings).ShowDialog();
    private void OnViewToggle(object sender, RoutedEventArgs e) => ShowTable(!TableShown);
    private void OnDetailToggle(object sender, RoutedEventArgs e) => ShowDetail(DetailToggle.IsChecked == true);
    private void OnExpandAll(object sender, RoutedEventArgs e) => _workspace.SetCollapsed(_workspace.Document.All(), false);
    private void OnCollapseAll(object sender, RoutedEventArgs e) => _workspace.SetCollapsed(_workspace.Document.All(), true);
    private void OnClearFilter(object sender, RoutedEventArgs e) => _workspace.ClearFilter();
    private void OnNextHit(object sender, RoutedEventArgs e) => NextHit(1);
    private void OnPreviousHit(object sender, RoutedEventArgs e) => NextHit(-1);
}
