using System.Windows;
using System.Windows.Controls;
using Bullworks.Design;

namespace BullBrainDump.Views;

/// <summary>Kleine Rückfrage nach einem Text.</summary>
public sealed class TextDialog : Window
{
    private readonly TextBox _input;

    private TextDialog(Window owner, string title, string label, string text)
    {
        Owner = owner;
        Title = title;
        Width = 400;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "bw-panel");
        SetResourceReference(ForegroundProperty, "bw-ink");
        SetResourceReference(FontFamilyProperty, "bw-font");
        SetResourceReference(FontSizeProperty, "bw-text");
        SourceInitialized += (_, _) => ThemeManager.ColorTitleBar(this);

        _input = new TextBox { Text = text, Margin = new Thickness(0, 6, 0, 16) };
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 90 };
        ok.SetResourceReference(StyleProperty, "PrimaryButton");
        ok.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = "Abbrechen", IsCancel = true, MinWidth = 90, Margin = new Thickness(8, 0, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var content = new StackPanel { Margin = new Thickness(20, 18, 20, 18) };
        content.Children.Add(new TextBlock { Text = label });
        content.Children.Add(_input);
        content.Children.Add(buttons);
        Content = content;
        Loaded += (_, _) =>
        {
            _input.Focus();
            _input.SelectAll();
        };
    }

    /// <summary>Liefert den Text oder null bei Abbrechen.</summary>
    public static string? Ask(Window owner, string title, string label, string text)
    {
        var dialog = new TextDialog(owner, title, label, text);
        return dialog.ShowDialog() == true ? dialog._input.Text : null;
    }
}
