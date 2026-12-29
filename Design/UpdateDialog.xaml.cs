// bullworks-design/wpf: nicht im Projekt ändern, build.bat ersetzt diese Datei. Änderungen im Ordner bullworks-design machen.
using System;
using System.Threading;
using System.Windows;

namespace Bullworks.Design;

/// <summary>Dialog „Neue Version verfügbar“, wird von <see cref="VersionBar"/> geöffnet.</summary>
public partial class UpdateDialog : Window
{
    private readonly string _repo;
    private readonly InstallUpdate? _install;
    private readonly CancellationTokenSource _cancel = new();

    public UpdateDialog(string version, string newer, string repo, InstallUpdate? install)
    {
        _repo = repo;
        _install = install;
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeManager.ColorTitleBar(this);
        Closed += (_, _) => _cancel.Cancel();
        InstalledText.Text = version;
        LatestText.Text = newer;
        RepoText.Text = repo.Replace("https://", "");
        InstallButton.Content = install != null ? "Aktualisieren" : "Auf GitHub herunterladen";
    }

    private void OnRepo(object sender, RoutedEventArgs e) => VersionBar.Open(_repo);

    private async void OnInstall(object sender, RoutedEventArgs e)
    {
        if (_install == null)
        {
            VersionBar.Open(_repo + "/releases/latest");
            return;
        }
        InstallButton.IsEnabled = false;
        Bar.Value = 0;
        Bar.Visibility = Visibility.Visible;
        Say("Lade die neue Version herunter …", "bw-ink");
        try
        {
            Say(await _install(new Progress<double>(p => Bar.Value = p), _cancel.Token), "bw-ink");
        }
        catch (OperationCanceledException) when (_cancel.IsCancellationRequested)
        {
            return; // Dialog wurde geschlossen
        }
        catch (Exception error)
        {
            Say(error.Message, "bw-danger");
        }
        Bar.Visibility = Visibility.Collapsed;
        InstallButton.IsEnabled = true;
    }

    private void Say(string text, string color)
    {
        MessageText.Text = text;
        MessageText.SetResourceReference(ForegroundProperty, color);
        MessageText.Visibility = Visibility.Visible;
    }
}
