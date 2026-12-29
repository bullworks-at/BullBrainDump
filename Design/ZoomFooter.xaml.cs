// bullworks-design/wpf: nicht im Projekt ändern, build.bat ersetzt diese Datei. Änderungen im Ordner bullworks-design machen.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Bullworks.Design;

/// <summary>
/// Standard-Fußzeile aller Windows-Programme. Target = Hauptbereich, der gezoomt und verschoben wird.
/// Strg+Plus, Strg+Minus, Strg+0 und Strg+1 gelten im ganzen Fenster.
/// </summary>
public partial class ZoomFooter : UserControl
{
    private IZoomTarget? _target;
    private Window? _window;
    private bool _showing;

    public ZoomFooter()
    {
        InitializeComponent();
        Loaded += (_, _) => Attach(Window.GetWindow(this));
        Unloaded += (_, _) => Attach(null);
    }

    public IZoomTarget? Target
    {
        get => _target;
        set
        {
            if (_target != null) _target.ZoomChanged -= ShowZoom;
            _target = value;
            Controls.IsEnabled = value != null;
            if (value == null) return;
            value.ZoomChanged += ShowZoom;
            ShowZoom();
        }
    }

    /// <summary>Meldung links, bei einem Fehler hervorgehoben.</summary>
    public void Status(string text, bool error = false)
    {
        StatusText.Text = text;
        StatusText.ToolTip = text.Length > 0 ? text : null;
        StatusText.FontWeight = error ? FontWeights.SemiBold : FontWeights.Normal;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, error ? "bw-danger" : "bw-muted");
    }

    private void ShowZoom()
    {
        if (_target == null) return;
        _showing = true;
        ZoomSlider.Value = ZoomRange.ToSlider(_target.Zoom);
        if (!ZoomBox.IsKeyboardFocused) ZoomBox.Text = $"{_target.Zoom * 100:0} %";
        _showing = false;
    }

    private void Step(int direction)
    {
        if (_target != null) _target.ZoomTo(ZoomRange.Step(_target.Zoom, direction));
    }

    private void OnFitAll(object sender, RoutedEventArgs e) => _target?.Fit(FitMode.All);
    private void OnFitWidth(object sender, RoutedEventArgs e) => _target?.Fit(FitMode.Width);
    private void OnFull(object sender, RoutedEventArgs e) => _target?.ZoomTo(1);
    private void OnZoomIn(object sender, RoutedEventArgs e) => Step(1);
    private void OnZoomOut(object sender, RoutedEventArgs e) => Step(-1);

    private void OnSlider(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_showing) _target?.ZoomTo(ZoomRange.FromSlider(e.NewValue));
    }

    private void OnBoxKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        // Beim Verlassen des Felds gilt der Wert. Der Hauptbereich bekommt die Tastatur zurück
        if (_target is not UIElement area || !area.Focus()) Keyboard.ClearFocus();
    }

    private void OnBoxLeft(object sender, KeyboardFocusChangedEventArgs e)
    {
        string text = ZoomBox.Text.Replace("%", "").Replace(',', '.').Trim();
        if (double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double percent) && percent > 0
            && Math.Round((_target?.Zoom ?? 0) * 100) != percent) _target?.ZoomTo(percent / 100);
        ShowZoom();
    }

    // ---------- Tasten ----------

    private void Attach(Window? window)
    {
        if (_window == window) return;
        if (_window != null) _window.KeyDown -= OnWindowKey;
        _window = window;
        if (_window != null) _window.KeyDown += OnWindowKey;
    }

    private void OnWindowKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || _target == null || !IsVisible) return;
        if ((Keyboard.Modifiers & ~ModifierKeys.Shift) != ModifierKeys.Control) return;
        switch (e.Key)
        {
            case Key.OemPlus or Key.Add: Step(1); break;
            case Key.OemMinus or Key.Subtract: Step(-1); break;
            case Key.D0 or Key.NumPad0: _target.Fit(FitMode.Width); break;
            case Key.D1 or Key.NumPad1: _target.ZoomTo(1); break;
            default: return;
        }
        e.Handled = true;
    }
}
