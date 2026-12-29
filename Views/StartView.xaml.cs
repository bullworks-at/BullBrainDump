using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Einstiegsseite mit den letzten Karten.</summary>
public partial class StartView : UserControl
{
    private readonly AppSettings _settings;

    public event Action? NewRequested;
    public event Action? OpenRequested;
    public event Action<string>? RecentSelected;
    public event Action? SettingsRequested;

    public StartView(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();
        Version.Show(Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "", "https://github.com/bullworks-at/BullBrainDump");
    }

    public void Refresh()
    {
        RecentList.Children.Clear();
        foreach (string path in _settings.Recent.ToList()) RecentList.Children.Add(Row(path));
        EmptyText.Visibility = _settings.Recent.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private UIElement Row(string path)
    {
        bool exists = File.Exists(path);
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = Path.GetFileNameWithoutExtension(path), FontSize = 15, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(Note(exists ? File.GetLastWriteTime(path).ToString("dd.MM.yyyy HH:mm") : "Datei nicht gefunden"));
        text.Children.Add(Note(Path.GetDirectoryName(path) ?? ""));

        var open = new Button { Content = text, IsEnabled = exists, MinWidth = 420, HorizontalContentAlignment = HorizontalAlignment.Left, ToolTip = path };
        open.SetResourceReference(StyleProperty, "CardButton");
        open.Click += (_, _) => RecentSelected?.Invoke(path);

        var forget = new Button { Content = "✕", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Aus der Liste entfernen, die Datei bleibt erhalten" };
        forget.SetResourceReference(StyleProperty, "IconButton");
        forget.Click += (_, _) =>
        {
            _settings.Forget(path);
            Refresh();
        };

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(forget, Dock.Right);
        row.Children.Add(forget);
        row.Children.Add(open);
        return row;
    }

    private static TextBlock Note(string text)
    {
        var block = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis };
        block.SetResourceReference(StyleProperty, "Note");
        block.TextWrapping = TextWrapping.NoWrap;
        return block;
    }

    private void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();
    private void OnNew(object sender, RoutedEventArgs e) => NewRequested?.Invoke();
    private void OnOpen(object sender, RoutedEventArgs e) => OpenRequested?.Invoke();
}
