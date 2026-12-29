// bullworks-design/wpf: nicht im Projekt ändern, build.bat ersetzt diese Datei. Änderungen im Ordner bullworks-design machen.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Bullworks.Design;

/// <summary>
/// Fertiger Hauptbereich für normale Inhalte (wie .bw-stage): scrollt und vergrößert den Inhalt als Ganzes.
/// Der Inhalt braucht eine feste Breite oder richtet sich nach dem, was darin liegt.
/// </summary>
public sealed class ZoomArea : ScrollViewer, IZoomTarget
{
    private const double Space = 24, ScrollBarSpace = 16;

    private readonly ScaleTransform _scale = new(1, 1);
    private FrameworkElement? _body;
    private Window? _window;
    private bool _spaceKey, _dragging;
    private Point _start;
    private Vector _startOffset;

    public ZoomArea()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        SetResourceReference(BackgroundProperty, "bw-bench");
        Loaded += (_, _) => Attach(Window.GetWindow(this));
        Unloaded += (_, _) => Attach(null);
    }

    public event Action? ZoomChanged;

    public double Zoom => _scale.ScaleX;

    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        if (_body != null) _body.LayoutTransform = Transform.Identity;
        _body = newContent as FrameworkElement;
        if (_body == null) return;
        _body.Margin = new Thickness(Space);
        _body.HorizontalAlignment = HorizontalAlignment.Center;
        _body.VerticalAlignment = VerticalAlignment.Top;
        _body.LayoutTransform = _scale;
    }

    // ---------- Zoom ----------

    public void ZoomTo(double zoom) => ZoomAt(zoom, new Point(ViewportWidth / 2, ViewportHeight / 2));

    /// <summary>Passt einmal ein. Wirkt erst, wenn das Fenster geladen ist.</summary>
    public void Fit(FitMode mode)
    {
        if (_body == null || _body.ActualWidth < 1 || _body.ActualHeight < 1) return;
        double across = (ActualWidth - 2 * Space - ScrollBarSpace) / _body.ActualWidth;
        double down = (ActualHeight - 2 * Space - ScrollBarSpace) / _body.ActualHeight;
        SetScale(mode == FitMode.All ? Math.Min(across, down) : across);
        ScrollToHorizontalOffset(0);
        if (mode == FitMode.All) ScrollToVerticalOffset(0);
    }

    private void SetScale(double zoom)
    {
        zoom = ZoomRange.Clamp(zoom);
        if (Math.Abs(zoom - Zoom) < 1e-6) return;
        _scale.ScaleX = _scale.ScaleY = zoom;
        ZoomChanged?.Invoke();
    }

    /// <summary>Zoomt so, dass die Stelle unter <paramref name="point"/> stehen bleibt.</summary>
    private void ZoomAt(double zoom, Point point)
    {
        if (_body == null) return;
        Point inside = TranslatePoint(point, _body);
        SetScale(zoom);
        UpdateLayout();
        Point after = _body.TranslatePoint(inside, this);
        ScrollToHorizontalOffset(HorizontalOffset + after.X - point.X);
        ScrollToVerticalOffset(VerticalOffset + after.Y - point.Y);
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            ZoomAt(Zoom * ZoomRange.WheelFactor(e.Delta), e.GetPosition(this));
            e.Handled = true;
        }
        base.OnPreviewMouseWheel(e);
    }

    // ---------- Verschieben ----------

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        if (e.ChangedButton != MouseButton.Middle && !(e.ChangedButton == MouseButton.Left && _spaceKey)) return;
        // Die Bildlaufleisten bleiben dabei bedienbar
        Point p = e.GetPosition(this);
        if (p.X > ViewportWidth || p.Y > ViewportHeight || !CaptureMouse()) return;
        _dragging = true;
        _start = p;
        _startOffset = new Vector(HorizontalOffset, VerticalOffset);
        e.Handled = true;
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);
        if (!_dragging) return;
        Vector moved = e.GetPosition(this) - _start;
        ScrollToHorizontalOffset(_startOffset.X - moved.X);
        ScrollToVerticalOffset(_startOffset.Y - moved.Y);
        e.Handled = true;
    }

    protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseUp(e);
        if (!_dragging) return;
        ReleaseMouseCapture();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _dragging = false;
    }

    private void Attach(Window? window)
    {
        if (_window == window) return;
        if (_window != null)
        {
            _window.PreviewKeyDown -= OnWindowKeyDown;
            _window.PreviewKeyUp -= OnWindowKeyUp;
            _window.Deactivated -= OnWindowDeactivated;
        }
        _window = window;
        if (_window == null) return;
        _window.PreviewKeyDown += OnWindowKeyDown;
        _window.PreviewKeyUp += OnWindowKeyUp;
        _window.Deactivated += OnWindowDeactivated;
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        // Leertaste nur über dem Hauptbereich, nie beim Tippen oder auf Knöpfen
        if (e.Key != Key.Space || !(_spaceKey || IsMouseOver)) return;
        if (Keyboard.FocusedElement is TextBoxBase or PasswordBox or ButtonBase or Selector or ComboBoxItem or ListBoxItem) return;
        SetSpace(true);
        e.Handled = true;
    }

    private void OnWindowKeyUp(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || !_spaceKey) return;
        SetSpace(false);
        e.Handled = true;
    }

    private void OnWindowDeactivated(object? sender, EventArgs e) => SetSpace(false);

    private void SetSpace(bool down)
    {
        _spaceKey = down;
        Cursor = down ? Cursors.SizeAll : null;
        ForceCursor = down;
    }
}
