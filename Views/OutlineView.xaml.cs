using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Die Karte als Gliederung, immer im selben Zustand wie die Karte.</summary>
public partial class OutlineView : UserControl
{
    private readonly Workspace _workspace;
    private readonly ObservableCollection<OutlineRow> _rows = new();
    private Dictionary<int, Topic> _topics = new();
    private bool _syncing;

    public event Action<Topic>? EditRequested;

    public OutlineView(Workspace workspace)
    {
        _workspace = workspace;
        InitializeComponent();
        List.ItemsSource = _rows;
        workspace.Changed += Refresh;
        workspace.SelectionChanged += ShowSelection;
        workspace.RevealRequested += topic =>
        {
            if (_rows.FirstOrDefault(r => r.Id == topic.Id) is OutlineRow row) List.ScrollIntoView(row);
        };
        Refresh();
    }

    private void Refresh()
    {
        var wanted = new List<OutlineRow>();
        var topics = new Dictionary<int, Topic>();
        void Visit(Topic t, int depth)
        {
            topics[t.Id] = t;
            IReadOnlyList<Topic> children = _workspace.VisibleChildren(t);
            wanted.Add(new OutlineRow(t.Id, depth, t.Text.Length > 0 ? t.Text : " ", _workspace.Document.Description(t).Replace('\n', ' '),
                OutlineRow.PackTags(t.Categories.Select(_workspace.Document.FindCategory).OfType<Category>()),
                _workspace.FilteredChildren(t).Count > 0, children.Count > 0, !_workspace.Matches(t), _workspace.IsHit(t)));
            foreach (Topic child in children) Visit(child, depth + 1);
        }
        foreach (Topic root in _workspace.VisibleRoots) Visit(root, 0);

        _syncing = true;
        _topics = topics;
        Rows.Update(_rows, wanted);
        _syncing = false;
        ShowSelection();
    }

    private void ShowSelection()
    {
        if (_syncing) return;
        _syncing = true;
        var wanted = _workspace.Selected.Select(t => t.Id).ToHashSet();
        foreach (OutlineRow row in List.SelectedItems.Cast<OutlineRow>().Where(r => !wanted.Contains(r.Id)).ToList()) List.SelectedItems.Remove(row);
        var shown = List.SelectedItems.Cast<OutlineRow>().Select(r => r.Id).ToHashSet();
        if (!wanted.SetEquals(shown))
            foreach (OutlineRow row in _rows.Where(r => wanted.Contains(r.Id) && !shown.Contains(r.Id)).ToList()) List.SelectedItems.Add(row);
        _syncing = false;
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        List<Topic> selected = List.SelectedItems.Cast<OutlineRow>().Select(r => _topics.GetValueOrDefault(r.Id)).OfType<Topic>().ToList();
        if (selected.Count == 1) _workspace.Select(selected[0]);
        else _workspace.SelectMany(selected);
        _syncing = false;
    }

    private Topic? TopicOf(object source) => (source as FrameworkElement)?.DataContext is OutlineRow row ? _topics.GetValueOrDefault(row.Id) : null;

    private void OnToggle(object sender, MouseButtonEventArgs e)
    {
        if (TopicOf(sender) is not Topic topic) return;
        _workspace.ToggleCollapsed(topic);
        e.Handled = true;
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (TopicOf(e.OriginalSource) is Topic topic) EditRequested?.Invoke(topic);
    }

    /// <summary>Ein Rechtsklick auf einen ausgewählten Punkt soll die Mehrfachauswahl nicht aufheben.</summary>
    private void OnRightDown(object sender, MouseButtonEventArgs e)
    {
        if (TopicOf(e.OriginalSource) is Topic topic && !_workspace.IsSelected(topic)) _workspace.Select(topic);
        List.Focus();
        e.Handled = true;
    }

    /// <summary>Setzt den Tastaturfokus in die Zeile des ausgewählten Punkts, damit die Pfeiltasten dort weitergehen.</summary>
    public void FocusSelection()
    {
        if (_workspace.Primary is Topic t && _rows.FirstOrDefault(r => r.Id == t.Id) is OutlineRow row
            && List.ItemContainerGenerator.ContainerFromItem(row) is ListBoxItem item) item.Focus();
        else List.Focus();
    }
}
