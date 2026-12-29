// bullworks-design/wpf: nicht im Projekt ändern, build.bat ersetzt diese Datei. Änderungen im Ordner bullworks-design machen.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Bullworks.Design;

/// <summary>
/// Überträgt die Vorlage bullworks-design.css auf WPF: Aus --bw-ink wird die Ressource "bw-ink" usw.
/// Die Steuerelemente in Theme.xaml verwenden nur diese Ressourcen und wechseln deshalb sofort mit.
/// </summary>
public static class ThemeManager
{
    private static readonly DesignTemplate Template = Load();
    private static AppTheme _theme = AppTheme.System;
    private static bool _watching;

    public static bool IsDark { get; private set; }

    /// <summary>Hell/Dunkel oder die Vorlage hat gewechselt; für selbst gezeichnete Ansichten.</summary>
    public static event Action? Changed;

    public static void Apply(AppTheme theme)
    {
        _theme = theme;
        if (!_watching)
        {
            _watching = true;
            SystemEvents.UserPreferenceChanged += (_, e) =>
            {
                if (e.Category == UserPreferenceCategory.General && _theme == AppTheme.System)
                    Application.Current?.Dispatcher.BeginInvoke(() => Apply(_theme));
            };
        }

        IsDark = theme == AppTheme.Dark || (theme == AppTheme.System && WindowsIsDark());
        ResourceDictionary resources = Application.Current.Resources;
        foreach (string name in Template.Names)
            if (Template.Color(name, IsDark) is Rgba c)
            {
                var brush = new SolidColorBrush(Color.FromArgb(c.A, c.R, c.G, c.B));
                brush.Freeze();
                resources[name] = brush;
            }
        resources["bw-radius"] = new CornerRadius(Template.Pixels("bw-radius", 6));
        resources["bw-radius-large"] = new CornerRadius(Template.Pixels("bw-radius-large", 10));
        resources["bw-text"] = Template.Pixels("bw-text", 14);
        resources["bw-font"] = new FontFamily(Template.Fonts("bw-font", "Segoe UI"));
        resources["bw-font-display"] = new FontFamily(Template.Fonts("bw-font-display", "Segoe UI"));
        resources["bw-font-mono"] = new FontFamily(Template.Fonts("bw-font-mono", "Consolas"));

        foreach (Window window in Application.Current.Windows) ColorTitleBar(window);
        Changed?.Invoke();
    }

    /// <summary>Passt die Windows-Titelleiste an hell oder dunkel an.</summary>
    public static void ColorTitleBar(Window window)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return; // Fenster ist noch nicht erzeugt
        int dark = IsDark ? 1 : 0;
        DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int)); // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE
    }

    private static DesignTemplate Load()
    {
        using Stream stream = typeof(ThemeManager).Assembly.GetManifestResourceStream("bullworks-design.css")
            ?? throw new InvalidOperationException("Die Designvorlage fehlt in der Anwendung.");
        using var reader = new StreamReader(stream);
        return DesignTemplate.Parse(reader.ReadToEnd());
    }

    private static bool WindowsIsDark() => Registry.GetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

    // Nur aus dem Windows-Ordner laden, nie eine gleichnamige Datei neben dem Programm
    [DllImport("dwmapi.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
