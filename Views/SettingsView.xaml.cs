using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using BullBrainDump.Core;
using Bullworks.Design;

namespace BullBrainDump.Views;

/// <summary>Eigenschaften (Zahnrad): Kategorien und Attribute pflegen, Darstellung, Sicherungen. Alles gilt sofort.</summary>
public partial class SettingsView : UserControl
{
    private readonly AppSettings _settings;
    private readonly Workspace _workspace;
    private readonly string _versionsFolder;
    private bool _hasMap;

    public event Action? Done;

    public SettingsView(AppSettings settings, Workspace workspace, string versionsFolder)
    {
        _settings = settings;
        _workspace = workspace;
        _versionsFolder = versionsFolder;
        InitializeComponent();
        foreach (var (text, place) in DetailPanel.PlaceNames)
        {
            var choice = new RadioButton { Content = text, GroupName = "Place", Tag = place, Margin = new Thickness(0, 0, 22, 8) };
            choice.Click += (_, _) => _settings.Detail.Place = place;
            Places.Children.Add(choice);
        }
        workspace.Changed += () =>
        {
            if (!IsVisible || MapScope.IsChecked != true) return;
            Categories.Refresh();
            Attributes.OnWorkspaceChanged();
        };
    }

    /// <summary>hasMap: Es ist eine Karte offen, deren Kategorien und Attribute sich pflegen lassen.</summary>
    public void Open(bool hasMap, string? category)
    {
        _hasMap = hasMap;
        MapScope.Visibility = hasMap ? Visibility.Visible : Visibility.Collapsed;
        MapScope.IsChecked = hasMap;
        DefaultScope.IsChecked = !hasMap;
        ShowScope(category);

        (_settings.Theme switch { AppTheme.Light => ThemeLight, AppTheme.Dark => ThemeDark, _ => ThemeSystem }).IsChecked = true;
        (_settings.CategoryDisplay switch
        {
            CategoryDisplay.IconAndLabel => ShowLabel,
            CategoryDisplay.IconOnly => ShowIcon,
            _ => ShowName,
        }).IsChecked = true;
        foreach (RadioButton choice in Places.Children) choice.IsChecked = (DetailPlace)choice.Tag == _settings.Detail.Place;
        ShowPage(CategoryTab);
    }

    private void ShowPage(ToggleButton page)
    {
        foreach (ToggleButton tab in new[] { CategoryTab, AttributeTab, LookTab, FileTab }) tab.IsChecked = tab == page;
        static Visibility If(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
        // Kategorien und Attribute teilen sich die Wahl zwischen dieser Karte und der Vorgabe
        ListPage.Visibility = If(page == CategoryTab || page == AttributeTab);
        Categories.Visibility = If(page == CategoryTab);
        Attributes.Visibility = If(page == AttributeTab);
        LookPage.Visibility = If(page == LookTab);
        FilePage.Visibility = If(page == FileTab);
    }

    private void ShowScope(string? category)
    {
        bool map = MapScope.IsChecked == true;
        CopyButton.Content = map ? "Als Vorgabe für neue Karten übernehmen" : "Vorgabe in diese Karte übernehmen";
        CopyButton.ToolTip = "Fehlendes kommt dazu, Gleichnamiges wird angepasst. Gelöscht wird nichts.";
        CopyButton.Visibility = _hasMap ? Visibility.Visible : Visibility.Collapsed;
        Categories.Show(Source(map), category);
        Attributes.Show(_workspace, _settings, map);
    }

    private ICategorySource Source(bool map) => map ? new MapCategories(_workspace) : new DefaultCategories(_settings);

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        bool map = MapScope.IsChecked == true;
        ICategorySource from = Source(map), to = Source(!map);
        int added = 0, updated = 0;
        if (AttributeTab.IsChecked == true)
        {
            List<AttributeDefinition> source = AttributeDefinition.Ordered(map ? _workspace.Document.Attributes : _settings.DefaultAttributes);
            List<AttributeDefinition> before = AttributeDefinition.Ordered(map ? _settings.DefaultAttributes : _workspace.Document.Attributes), target = before.ToList();
            foreach (AttributeDefinition s in source)
            {
                int index = target.FindIndex(t => t.Name == s.Name);
                // Was in der Karte angezeigt wird, blendet die Vorgabe nicht aus
                AttributeDefinition d = !map && index >= 0 && target[index].Enabled ? s with { Enabled = true } : s;
                if (index < 0)
                {
                    target.Add(d);
                    added++;
                }
                else if (target[index] != d)
                {
                    target[index] = d;
                    updated++;
                }
            }
            // Auch die Reihenfolge übernehmen; was es nur im Ziel gibt, bleibt dahinter
            List<string> order = source.Select(d => d.Name).ToList();
            target = target.OrderBy(d => d.IsStandard ? 0 : 1).ThenBy(d => order.IndexOf(d.Name) is >= 0 and int i ? i : int.MaxValue).ToList();
            bool moved = !target.Select(d => d.Name).SequenceEqual(before.Select(d => d.Name));
            if (map) _settings.DefaultAttributes = target;
            else if (!target.SequenceEqual(before)) _workspace.SetDefinitions(target);
            _workspace.EndMerge();
            ReportCopy(added, updated, moved && added == 0);
            return;
        }
        foreach (Category c in from.List.ToList())
        {
            Category? existing = to.List.FirstOrDefault(o => Category.Same(o.Name, c.Name));
            if (existing == null)
            {
                to.Add(c);
                added++;
            }
            else if (existing != c)
            {
                to.Update(existing.Name, c with { Name = existing.Name });
                updated++;
            }
        }
        ReportCopy(added, updated);
    }

    private void ReportCopy(int added, int updated, bool moved = false) =>
        MessageBox.Show(Window.GetWindow(this)!, added + updated == 0 ? moved ? "Reihenfolge übernommen." : "Beide Listen sind schon gleich." : $"{added} hinzugefügt, {updated} aktualisiert.",
            "BullBrainDump", MessageBoxButton.OK, MessageBoxImage.Information);

    private void OnScope(object sender, RoutedEventArgs e) => ShowScope(null);
    private void OnCategoryTab(object sender, RoutedEventArgs e) => ShowPage(CategoryTab);
    private void OnAttributeTab(object sender, RoutedEventArgs e) => ShowPage(AttributeTab);
    private void OnLookTab(object sender, RoutedEventArgs e) => ShowPage(LookTab);
    private void OnFileTab(object sender, RoutedEventArgs e) => ShowPage(FileTab);

    private void OnLook(object sender, RoutedEventArgs e)
    {
        AppTheme theme = ThemeLight.IsChecked == true ? AppTheme.Light : ThemeDark.IsChecked == true ? AppTheme.Dark : AppTheme.System;
        _settings.CategoryDisplay = ShowLabel.IsChecked == true ? CategoryDisplay.IconAndLabel : ShowIcon.IsChecked == true ? CategoryDisplay.IconOnly : CategoryDisplay.IconAndName;
        if (theme == _settings.Theme) return;
        _settings.Theme = theme;
        ThemeManager.Apply(theme);
    }

    private void OnVersions(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_versionsFolder);
            Process.Start(new ProcessStartInfo(_versionsFolder) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            MessageBox.Show(Window.GetWindow(this)!, "Der Ordner ließ sich nicht öffnen:\n\n" + _versionsFolder, "BullBrainDump", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnDone(object sender, RoutedEventArgs e) => Finish();

    private void Finish()
    {
        Keyboard.ClearFocus(); // eine noch offene kurze Bezeichnung gilt beim Verlassen des Felds
        Done?.Invoke();
    }

    /// <summary>Ein Klick neben die Felder beendet die Eingabe.</summary>
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if (!e.Handled) Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        bool control = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (e.Key == Key.Enter && e.OriginalSource is TextBox) Focus(); // Eingabe übernehmen und das Feld verlassen
        else if (e.Key == Key.Escape) Finish();
        else if (_hasMap && control && e.Key == Key.Z) _workspace.Undo();
        else if (_hasMap && control && e.Key == Key.Y) _workspace.Redo();
        else return;
        e.Handled = true;
    }
}
