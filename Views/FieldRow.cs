using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BullBrainDump.Views;

/// <summary>
/// Eine Zeile im Detailbereich wie .feld in BullWeb: links die Beschriftung mit 104 px, daneben das Eingabefeld über den restlichen Platz.
/// Das erste Kind ist die Beschriftung, das zweite das Eingabefeld.
/// </summary>
public class FieldRow : Panel
{
    private const double Gap = 6, LineHeight = 30;

    private readonly TextBlock _text = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly DockPanel _heading = new() { Background = Brushes.Transparent };
    private double _labelWidth = 104;

    public FieldRow()
    {
        Margin = new Thickness(0, 0, 0, 6);
        _text.SetResourceReference(StyleProperty, "FieldLabel");
        _heading.Children.Add(_text);
        Children.Add(_heading);
    }

    public string Label
    {
        get => _text.Text;
        set => _text.Text = value;
    }

    /// <summary>Breite der Beschriftung, in allen Zeilen gleich.</summary>
    public double LabelWidth
    {
        set
        {
            if (_labelWidth == value) return;
            _labelWidth = value;
            InvalidateMeasure();
        }
    }

    protected FrameworkElement Heading => _heading;

    /// <summary>Nur das Eingabefeld, für die Tabelle.</summary>
    protected void HideLabel()
    {
        _heading.Visibility = Visibility.Collapsed;
        Margin = new Thickness();
    }

    private double LabelSpace => _heading.Visibility == Visibility.Visible ? _labelWidth + Gap : 0;

    protected void SetIcon(string icon)
    {
        if (icon.Length == 0) return;
        var image = new IconImage { Icon = icon, Width = 18, Height = 18, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        image.SetResourceReference(IconImage.BrushProperty, "bw-muted");
        _heading.Children.Insert(0, image);
    }

    /// <summary>So breit muss die Beschriftung mindestens sein, damit sie nicht mitten im Wort umbricht.</summary>
    public double NeededLabelWidth => (_heading.Children.Count > 1 ? 24 : 0) + Label.Split(' ').Max(word =>
    {
        var probe = new TextBlock { Text = word };
        probe.SetResourceReference(StyleProperty, "FieldLabel");
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return Math.Ceiling(probe.DesiredSize.Width) + 1;
    });

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? 300 : available.Width;
        _heading.Measure(new Size(_labelWidth, double.PositiveInfinity));
        double height = _heading.DesiredSize.Height;
        if (Children.Count > 1)
        {
            Children[1].Measure(new Size(Math.Max(0, width - LabelSpace), double.PositiveInfinity));
            height = Math.Max(height, Children[1].DesiredSize.Height);
        }
        return new Size(width, Math.Max(height, LineHeight));
    }

    protected override Size ArrangeOverride(Size final)
    {
        // Neben einem mehrzeiligen Feld steht die Beschriftung auf Höhe der ersten Zeile, sonst in der Mitte
        double field = Children.Count > 1 ? Children[1].DesiredSize.Height : 0, label = _heading.DesiredSize.Height;
        double top = field > LineHeight + 12 && label <= field ? Math.Max(0, (LineHeight - Math.Min(label, LineHeight)) / 2) : (final.Height - label) / 2;
        _heading.Arrange(new Rect(0, top, _labelWidth, label));
        if (Children.Count > 1)
            Children[1].Arrange(new Rect(LabelSpace, (final.Height - field) / 2, Math.Max(0, final.Width - LabelSpace), field));
        return final;
    }
}
