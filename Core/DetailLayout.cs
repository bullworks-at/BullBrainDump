using System;
using System.Linq;

namespace BullBrainDump.Core;

public enum DetailPlace { Right, Left, Top, Bottom, TopLeft, TopRight, BottomLeft, BottomRight, Floating }

public readonly record struct Box(double X0, double Y0, double X1, double Y1)
{
    public double Width => X1 - X0;
    public double Height => Y1 - Y0;
}

/// <summary>
/// Lage und Größe des Detailbereichs im Hauptbereich. An einem Rand füllt er dessen ganze Länge und die Karte macht Platz.
/// In einer Ecke oder frei schwebend hat er eine eigene Größe und liegt über der Karte.
/// </summary>
public sealed class DetailLayout
{
    public const double MinWidth = 260, MinHeight = 170, Gap = 8;
    private const double EdgeRange = 56, CornerRange = 110;

    public bool Visible { get; set; } = true;
    public DetailPlace Place { get; set; } = DetailPlace.Right;
    public double X { get; set; } = 40;
    public double Y { get; set; } = 40;
    public double Width { get; set; } = 340;
    public double Height { get; set; } = 460;

    /// <summary>Breite bzw. Höhe an einem Rand.</summary>
    public double DockedWidth { get; set; } = 330;
    public double DockedHeight { get; set; } = 260;

    public bool IsHorizontal => Place is DetailPlace.Top or DetailPlace.Bottom;
    public bool IsEdge => IsHorizontal || Place is DetailPlace.Left or DetailPlace.Right;
    private bool AtLeft => Place is DetailPlace.TopLeft or DetailPlace.BottomLeft;
    private bool AtRight => Place is DetailPlace.TopRight or DetailPlace.BottomRight;
    private bool AtTop => Place is DetailPlace.TopLeft or DetailPlace.TopRight;
    private bool AtBottom => Place is DetailPlace.BottomLeft or DetailPlace.BottomRight;

    // Welche Seiten lassen sich ziehen? Die angedockten bleiben fest.
    public bool CanDragLeft => Place == DetailPlace.Right || !IsEdge && !AtLeft;
    public bool CanDragRight => Place == DetailPlace.Left || !IsEdge && !AtRight;
    public bool CanDragTop => Place == DetailPlace.Bottom || !IsEdge && !AtTop;
    public bool CanDragBottom => Place == DetailPlace.Top || !IsEdge && !AtBottom;

    /// <summary>Wohin der Bereich beim Loslassen kommt; x/y ist die Maus im Hauptbereich.</summary>
    public static DetailPlace Target(double x, double y, double areaWidth, double areaHeight)
    {
        double left = x, right = areaWidth - x, top = y, bottom = areaHeight - y;
        bool nearLeft = left < Math.Min(CornerRange, areaWidth / 3), nearRight = right < Math.Min(CornerRange, areaWidth / 3);
        bool nearTop = top < Math.Min(CornerRange, areaHeight / 3), nearBottom = bottom < Math.Min(CornerRange, areaHeight / 3);
        if (nearTop && nearLeft) return DetailPlace.TopLeft;
        if (nearTop && nearRight) return DetailPlace.TopRight;
        if (nearBottom && nearLeft) return DetailPlace.BottomLeft;
        if (nearBottom && nearRight) return DetailPlace.BottomRight;
        double nearest = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
        if (nearest > EdgeRange) return DetailPlace.Floating;
        return nearest == left ? DetailPlace.Left : nearest == right ? DetailPlace.Right : nearest == top ? DetailPlace.Top : DetailPlace.Bottom;
    }

    /// <summary>Rechteck des Bereichs, immer vollständig im Hauptbereich.</summary>
    public Box Bounds(double areaWidth, double areaHeight)
    {
        if (IsEdge)
        {
            double w = Fit(DockedWidth, MinWidth, areaWidth * 0.7), h = Fit(DockedHeight, MinHeight, areaHeight * 0.7);
            return Place switch
            {
                DetailPlace.Top => new Box(0, 0, areaWidth, h),
                DetailPlace.Bottom => new Box(0, areaHeight - h, areaWidth, areaHeight),
                DetailPlace.Left => new Box(0, 0, w, areaHeight),
                _ => new Box(areaWidth - w, 0, areaWidth, areaHeight),
            };
        }
        double width = Fit(Width, MinWidth, areaWidth - 2 * Gap), height = Fit(Height, MinHeight, areaHeight - 2 * Gap);
        double x = AtLeft ? Gap : AtRight ? areaWidth - Gap - width : Fit(X, 0, areaWidth - width);
        double y = AtTop ? Gap : AtBottom ? areaHeight - Gap - height : Fit(Y, 0, areaHeight - height);
        return new Box(x, y, x + width, y + height);
    }

    /// <summary>Zieht an Seiten oder Ecken, ausgehend vom Rechteck zu Beginn.</summary>
    public void Resize(Box start, bool left, bool right, bool top, bool bottom, double dx, double dy, double areaWidth, double areaHeight)
    {
        var (x0, y0, x1, y1) = (start.X0, start.Y0, start.X1, start.Y1);
        if (left && CanDragLeft) x0 = Fit(x0 + dx, 0, x1 - MinWidth);
        if (right && CanDragRight) x1 = Fit(x1 + dx, x0 + MinWidth, areaWidth);
        if (top && CanDragTop) y0 = Fit(y0 + dy, 0, y1 - MinHeight);
        if (bottom && CanDragBottom) y1 = Fit(y1 + dy, y0 + MinHeight, areaHeight);
        if (IsHorizontal) DockedHeight = y1 - y0;
        else if (IsEdge) DockedWidth = x1 - x0;
        else (X, Y, Width, Height) = (x0, y0, x1 - x0, y1 - y0);
    }

    public DetailLayout Clone() => (DetailLayout)MemberwiseClone();

    public bool IsValid() => Enum.IsDefined(Place) && new[] { X, Y, Width, Height, DockedWidth, DockedHeight }.All(double.IsFinite);

    private static double Fit(double v, double min, double max) => Math.Max(min, Math.Min(v, Math.Max(min, max)));
}
