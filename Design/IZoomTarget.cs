// bullworks-design/wpf: nicht im Projekt ändern, build.bat ersetzt diese Datei. Änderungen im Ordner bullworks-design machen.
using System;

namespace Bullworks.Design;

/// <summary>All = „Ganzer Bildschirm“, Width = „Seitenbreite“.</summary>
public enum FitMode { All, Width }

/// <summary>
/// Der Hauptbereich eines Programms, den die Fußzeile bedient. Eigene Zeichenflächen und 3D-Ansichten
/// setzen das selbst um, für normale Inhalte gibt es <see cref="ZoomArea"/>.
/// Die Maus gehört zum Hauptbereich: Strg+Mausrad zoomt auf die Mausposition; verschoben wird mit der
/// mittleren Maustaste oder mit gedrückter Leertaste und der linken Maustaste.
/// </summary>
public interface IZoomTarget
{
    /// <summary>1 = Originalgröße.</summary>
    double Zoom { get; }

    /// <summary>Der Zoom hat sich geändert.</summary>
    event Action? ZoomChanged;

    /// <summary>Zoomt um die Mitte. Begrenzen mit <see cref="ZoomRange.Clamp"/>.</summary>
    void ZoomTo(double zoom);

    /// <summary>Passt einmal ein. Danach bleibt der Zoom, auch wenn sich die Fenstergröße ändert.</summary>
    void Fit(FitMode mode);
}

/// <summary>Grenzen und Schritte, in allen Programmen gleich (wie fusszeile-ausschnitt.html).</summary>
public static class ZoomRange
{
    public const double Min = 0.1, Max = 4;

    public static double Clamp(double zoom) => Math.Clamp(zoom, Min, Max);

    /// <summary>Der Regler (0 bis 100) hat 100 % in der Mitte, wie in Office.</summary>
    public static double FromSlider(double v) => v <= 50 ? Min + (1 - Min) * v / 50 : 1 + (Max - 1) * (v - 50) / 50;
    public static double ToSlider(double zoom) => zoom <= 1 ? (zoom - Min) / (1 - Min) * 50 : 50 + (zoom - 1) / (Max - 1) * 50;

    /// <summary>Nächster Zehnerschritt: 72 % wird zu 80 % oder 70 %.</summary>
    public static double Step(double zoom, int direction)
    {
        double percent = Math.Round(zoom * 100);
        return Clamp((direction > 0 ? Math.Floor(percent / 10) + 1 : Math.Ceiling(percent / 10) - 1) / 10);
    }

    /// <summary>Faktor für eine Bewegung des Mausrads.</summary>
    public static double WheelFactor(int delta) => Math.Exp(Math.Clamp(delta, -120, 120) * 0.0016);
}
