using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Das Zeichen einer Kategorie: Kreis in ihrer Farbe mit dem Icon darin, ohne Icon ein kleinerer Punkt.</summary>
public sealed class CategoryBadge : FrameworkElement
{
    private static readonly Dictionary<string, Geometry?> Icons = new();
    private static readonly Brush Dark = Rows.Brush("#1D2025");

    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(nameof(Color), typeof(string), typeof(CategoryBadge),
        new FrameworkPropertyMetadata("#6D7681", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(string), typeof(CategoryBadge),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public string Color
    {
        get => (string)GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    public string Icon
    {
        get => (string)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    protected override void OnRender(DrawingContext dc) => Draw(dc, new Point(ActualWidth / 2, ActualHeight / 2), ActualWidth, Color, Icon);

    public static void Draw(DrawingContext dc, Point center, double size, string color, string icon)
    {
        Geometry? shape = Shape(icon);
        double radius = shape != null ? size / 2 : size * 0.31;
        dc.DrawEllipse(Rows.Brush(color), null, center, radius, radius);
        if (shape != null) DrawIcon(dc, shape, center, size * 0.7, Category.NeedsWhite(color) ? Brushes.White : Dark);
    }

    public static void DrawIcon(DrawingContext dc, Geometry shape, Point center, double size, Brush brush)
    {
        double scale = size / 960;
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, center.X - size / 2, center.Y + size / 2)); // die Icons liegen im Feld 0 -960 960 960
        dc.DrawGeometry(brush, null, shape);
        dc.Pop();
    }

    public static Geometry? Shape(string icon)
    {
        if (icon.Length == 0) return null;
        if (Icons.TryGetValue(icon, out Geometry? known)) return known;
        Geometry? shape = null;
        if (IconCatalog.Path(icon) is string path)
        {
            shape = Geometry.Parse("F1 " + path);
            shape.Freeze();
        }
        return Icons[icon] = shape;
    }
}

/// <summary>Ein einzelnes Icon in einer Farbe des Designs, für die Icon-Auswahl.</summary>
public sealed class IconImage : FrameworkElement
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(string), typeof(IconImage),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(nameof(Brush), typeof(Brush), typeof(IconImage),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public string Icon
    {
        get => (string)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public Brush Brush
    {
        get => (Brush)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (CategoryBadge.Shape(Icon) is Geometry shape)
            CategoryBadge.DrawIcon(dc, shape, new Point(ActualWidth / 2, ActualHeight / 2), ActualWidth, Brush);
    }
}
