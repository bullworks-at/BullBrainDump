// bullworks-design/wpf: nicht im Projekt ändern, build.bat ersetzt diese Datei. Änderungen im Ordner bullworks-design machen.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Bullworks.Design;

/// <summary>Installiert ein Update, meldet den Fortschritt (0 bis 100) und liefert den Text, der danach im Dialog steht.</summary>
public delegate Task<string> InstallUpdate(IProgress<double> progress, CancellationToken cancel);

/// <summary>Versionsnummer und GitHub-/Update-Knopf für oben rechts. Ob es eine neue Version gibt, prüft das Programm selbst.</summary>
public partial class VersionBar : UserControl
{
    private string _version = "", _repo = "";
    private string? _newer;
    private InstallUpdate? _install;

    public VersionBar() => InitializeComponent();

    /// <param name="version">Installierte Version.</param>
    /// <param name="repo">Projekt auf GitHub, z. B. https://github.com/bullworks-at/BullBox.</param>
    /// <param name="newer">Neuere Version, sonst null.</param>
    /// <param name="error">Meldung, wenn die Update-Prüfung nicht geklappt hat.</param>
    /// <param name="install">Eigener Updater. Ohne ihn öffnet der Dialog die Release-Seite auf GitHub.</param>
    public void Show(string version, string repo, string? newer = null, string? error = null, InstallUpdate? install = null)
    {
        if (!repo.StartsWith("https://github.com/", StringComparison.Ordinal))
            throw new ArgumentException("Die Adresse muss mit https://github.com/ beginnen.", nameof(repo));
        (_version, _repo, _newer, _install) = (version, repo, newer, install);

        VersionText.Text = "Version " + version;
        string tip = newer != null ? $"Neue Version {newer} verfügbar"
            : "Projekt auf GitHub öffnen" + (error != null ? $" (Update-Prüfung: {error})" : "");
        UpdateButton.ToolTip = tip;
        AutomationProperties.SetName(UpdateButton, tip);
        UpdateDot.Visibility = newer != null ? Visibility.Visible : Visibility.Collapsed;
        if (newer != null)
        {
            UpdateButton.SetResourceReference(ForegroundProperty, "bw-ink");
            UpdateButton.SetResourceReference(BorderBrushProperty, "bw-accent");
        }
        else
        {
            UpdateButton.ClearValue(ForegroundProperty);
            UpdateButton.ClearValue(BorderBrushProperty);
        }
    }

    private void OnClick(object sender, RoutedEventArgs e)
    {
        if (_repo.Length == 0) return;
        if (_newer == null) Open(_repo);
        else new UpdateDialog(_version, _newer, _repo, _install) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    /// <summary>Öffnet eine Adresse im Standardbrowser.</summary>
    internal static void Open(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            MessageBox.Show("Der Browser ließ sich nicht öffnen. Die Adresse lautet:\n\n" + url, "GitHub", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
