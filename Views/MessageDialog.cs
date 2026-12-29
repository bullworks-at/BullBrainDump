using System.Windows;
using System.Windows.Controls;
using Bullworks.Design;

namespace BullBrainDump.Views;

/// <summary>Rückfrage oder Hinweis im eigenen Design statt des Windows-Meldungsfensters.</summary>
public sealed class MessageDialog : Window
{
    private MessageBoxResult _result;

    private MessageDialog(Window owner, string text, MessageBoxButton buttons, string yes, string no)
    {
        Owner = owner;
        Title = "BullBrainDump";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "bw-panel");
        SetResourceReference(ForegroundProperty, "bw-ink");
        SetResourceReference(FontFamilyProperty, "bw-font");
        SetResourceReference(FontSizeProperty, "bw-text");
        SourceInitialized += (_, _) => ThemeManager.ColorTitleBar(this);

        // Bei Fragen steht der erste Absatz als Überschrift
        string[] parts = buttons == MessageBoxButton.OK ? [text] : text.Split("\n\n", 2);
        var content = new StackPanel { Margin = new Thickness(20, 18, 20, 18) };
        for (int i = 0; i < parts.Length; i++)
        {
            var block = new TextBlock { Text = parts[i] };
            if (i == 0 && buttons != MessageBoxButton.OK) block.SetResourceReference(StyleProperty, "H2");
            block.TextWrapping = TextWrapping.Wrap;
            block.Margin = new Thickness(0, 0, 0, i == parts.Length - 1 ? 18 : 10);
            content.Children.Add(block);
        }

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        void Add(string label, MessageBoxResult result, bool cancel)
        {
            var button = new Button { Content = label, MinWidth = 90, IsDefault = row.Children.Count == 0, IsCancel = cancel };
            if (button.IsDefault)
            {
                button.SetResourceReference(StyleProperty, "PrimaryButton");
                Loaded += (_, _) => button.Focus();
            }
            else button.Margin = new Thickness(8, 0, 0, 0);
            button.Click += (_, _) =>
            {
                _result = result;
                DialogResult = true;
            };
            row.Children.Add(button);
            if (cancel) _result = result; // gilt auch für Esc und das X am Fenster
        }

        if (buttons == MessageBoxButton.OK) Add("OK", MessageBoxResult.OK, true);
        else
        {
            Add(yes, MessageBoxResult.Yes, false);
            Add(no, MessageBoxResult.No, buttons == MessageBoxButton.YesNo);
            if (buttons == MessageBoxButton.YesNoCancel) Add("Abbrechen", MessageBoxResult.Cancel, true);
        }
        content.Children.Add(row);
        Content = content;
    }

    /// <summary>Zeigt das Fenster. Esc und das X zählen wie der letzte Knopf (Abbrechen, Nein oder OK).</summary>
    public static MessageBoxResult Show(Window owner, string text, MessageBoxButton buttons, string yes = "Ja", string no = "Nein")
    {
        if (owner.WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(owner); // sonst bliebe die Frage unsichtbar
        var dialog = new MessageDialog(owner, text, buttons, yes, no);
        dialog.ShowDialog();
        return dialog._result;
    }
}
