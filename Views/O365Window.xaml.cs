using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using BullBrainDump.Core;
using Bullworks.Design;
using Microsoft.Web.WebView2.Core;

namespace BullBrainDump.Views;

/// <summary>
/// Probe für die Zusammenarbeit: legt eine SharePoint-Liste und eine Excel-Datei mit Testzeilen an.
/// Die Anmeldung macht Edge (WebView2) mit dem Windows-Konto. Geschrieben wird mit den Rechten des Benutzers aus der geöffneten SharePoint-Seite heraus,
/// das Programm bekommt weder Kennwort noch Zugangsschlüssel zu sehen.
/// </summary>
public partial class O365Window : Window
{
    private readonly AppSettings _settings;
    private readonly string _script;
    private readonly DispatcherTimer _patience = new() { Interval = TimeSpan.FromSeconds(6) };
    private CoreWebView2Controller? _browser;
    private SharePointAddress? _connecting;
    private TaskCompletionSource<string>? _connected;
    private (string Id, TaskCompletionSource<JsonElement> Answer)? _running;
    private string _connectedSite = "", _result = "";
    private bool _closed;

    public O365Window(Window owner, AppSettings settings)
    {
        _settings = settings;
        Owner = owner;
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeManager.ColorTitleBar(this);
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("o365-test.js")!);
        _script = reader.ReadToEnd();
        ListSite.Text = settings.TestListSite;
        FileSite.Text = settings.TestFileSite;
        _patience.Tick += (_, _) =>
        {
            _patience.Stop();
            ShowBrowser(true); // in der Firmendomäne nicht nötig, sonst Reserve
            Say("Bitte unten bei Microsoft anmelden.");
        };
        Closed += (_, _) =>
        {
            _closed = true;
            _patience.Stop();
            _connected?.TrySetCanceled();
            _running?.Answer.TrySetCanceled();
            _browser?.Close();
        };
        Loaded += (_, _) =>
        {
            // Mit der zuletzt benutzten Adresse gleich anmelden
            if (SharePointAddress.Parse(ListSite.Text.Length > 0 ? ListSite.Text : FileSite.Text) is SharePointAddress known) Run(known, () => Task.CompletedTask);
            else ListSite.Focus();
        };
    }

    // ---------- Anlegen ----------

    private static readonly (string Title, string Category, double Cost, bool Done)[] Samples =
    {
        ("Knoten 1", "Haus", 120.5, true), ("Knoten 2", "Geld", 80, false), ("Knoten 3", "Haus", 42.9, false), ("Knoten 4", "Garten", 15, true), ("Knoten 5", "Geld", 230, false),
    };

    private static string NewName => $"BullBrainDump-Test {DateTime.Now:yyyy-MM-dd HH-mm-ss}";

    private void OnList(object sender, RoutedEventArgs e)
    {
        if (Address(ListSite) is not SharePointAddress site) return;
        _settings.TestListSite = ListSite.Text.Trim();
        string name = NewName;
        Run(site, async () =>
        {
            Say("Lege die Liste an …");
            JsonElement answer = await Execute(site, new Dictionary<string, object>
            {
                ["action"] = "list",
                ["name"] = name,
                ["fields"] = new[]
                {
                    "<Field Type='Text' Name='Kategorie' StaticName='Kategorie' DisplayName='Kategorie'/>",
                    "<Field Type='Number' Name='Kosten' StaticName='Kosten' DisplayName='Kosten'/>",
                    "<Field Type='Boolean' Name='Erledigt' StaticName='Erledigt' DisplayName='Erledigt'><Default>0</Default></Field>",
                },
                ["rows"] = Samples.Select(s => new Dictionary<string, object> { ["Title"] = s.Title, ["Kategorie"] = s.Category, ["Kosten"] = s.Cost, ["Erledigt"] = s.Done }).ToArray(),
            });
            Done($"Die Liste „{name}“ mit {Samples.Length} Zeilen ist angelegt.", answer);
        });
    }

    private void OnFile(object sender, RoutedEventArgs e)
    {
        if (Address(FileSite) is not SharePointAddress site) return;
        _settings.TestFileSite = FileSite.Text.Trim();
        string name = NewName + ".xlsx";
        Run(site, async () =>
        {
            Say("Lege die Excel-Datei an …");
            var rows = new List<IReadOnlyList<object>> { new object[] { "Titel", "Kategorie", "Kosten", "Erledigt" } };
            rows.AddRange(Samples.Select(s => new object[] { s.Title, s.Category, s.Cost, s.Done }));
            JsonElement answer = await Execute(site, new Dictionary<string, object>
            {
                ["action"] = "file",
                ["name"] = name,
                ["folder"] = site.Folder,
                ["content"] = Convert.ToBase64String(ExcelFile.Write("Knoten", rows)),
            });
            Done($"Die Datei „{name}“ mit {Samples.Length} Zeilen liegt in der Bibliothek „{answer.GetProperty("library").GetString()}“.", answer);
        });
    }

    private SharePointAddress? Address(TextBox box)
    {
        if (SharePointAddress.Parse(box.Text) is SharePointAddress address) return address;
        Say("Bitte eine Adresse von SharePoint eintragen, zum Beispiel https://firma.sharepoint.com/sites/Team.", error: true);
        box.Focus();
        return null;
    }

    /// <summary>Meldet an und führt dann work aus; solange sind die Knöpfe gesperrt.</summary>
    private async void Run(SharePointAddress site, Func<Task> work)
    {
        ListButton.IsEnabled = FileButton.IsEnabled = false;
        LinkText.Visibility = Visibility.Collapsed;
        try
        {
            await Connect(site);
            Say("");
            await work();
        }
        catch (OperationCanceledException)
        {
            // Fenster geschlossen
        }
        catch (WebView2RuntimeNotFoundException)
        {
            Say("Auf diesem PC fehlt die Microsoft Edge WebView2 Runtime. Sie gehört zu Windows 11 und lässt sich bei Microsoft herunterladen.", error: true);
        }
        catch (Exception error)
        {
            if (!_closed) Say(error.Message, error: true);
        }
        finally
        {
            _patience.Stop();
            if (!_closed)
            {
                ShowBrowser(false);
                ListButton.IsEnabled = FileButton.IsEnabled = true;
            }
        }
    }

    // ---------- Anmelden ----------

    private async Task Connect(SharePointAddress site)
    {
        if (_connectedSite == site.Site) return;
        Say("Melde mich mit deinem Windows-Konto an …");
        if (_browser == null) await StartBrowser();
        _connecting = site;
        _connected = new TaskCompletionSource<string>();
        _patience.Start();
        _browser!.CoreWebView2.Navigate(site.Site + "/_layouts/15/viewlsts.aspx");
        string user = await _connected.Task;
        _connecting = null;
        _patience.Stop();
        ShowBrowser(false);
        _connectedSite = site.Site;
        UserText.Text = $"Angemeldet als {user}";
    }

    private async Task StartBrowser()
    {
        // Das ist die Übernahme des Windows-Kontos, wie in Edge
        var options = new CoreWebView2EnvironmentOptions { AllowSingleSignOnUsingOSPrimaryAccount = true };
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BullBrainDump", "WebView2");
        CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(null, folder, options);
        CoreWebView2Controller browser = await environment.CreateCoreWebView2ControllerAsync(new WindowInteropHelper(this).Handle);
        if (_closed)
        {
            browser.Close();
            throw new OperationCanceledException();
        }
        _browser = browser;
        browser.IsVisible = false;
        CoreWebView2 view = browser.CoreWebView2;
        view.Settings.AreDevToolsEnabled = false;
        view.Settings.AreHostObjectsAllowed = false;
        view.Settings.IsPasswordAutosaveEnabled = false;
        view.Settings.IsGeneralAutofillEnabled = false;
        view.NewWindowRequested += (_, e) => e.Handled = true;
        view.DownloadStarting += (_, e) => e.Cancel = true;
        view.NavigationCompleted += OnNavigated;
        view.WebMessageReceived += OnMessage;
    }

    /// <summary>
    /// Auf dem Weg kommen mehrere Seiten: SharePoint, Anmeldung, wieder SharePoint. Fertig ist es, wenn SharePoint den Benutzer nennt.
    /// </summary>
    private async void OnNavigated(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (_connecting is not SharePointAddress site || _connected is not { Task.IsCompleted: false } connected) return;
        if (!e.IsSuccess && e.HttpStatusCode == 0 && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
        {
            connected.TrySetException(new InvalidOperationException($"{site.Host} ist nicht erreichbar ({e.WebErrorStatus}). Bitte Adresse und Internetverbindung prüfen."));
            return;
        }
        if (!Uri.TryCreate(_browser!.CoreWebView2.Source, UriKind.Absolute, out Uri? now) || now.Host != site.Host) return;
        if (e.HttpStatusCode == 404)
        {
            connected.TrySetException(new InvalidOperationException("Diese SharePoint-Site gibt es nicht. Bitte die Adresse prüfen."));
            return;
        }
        try
        {
            JsonElement answer = await Execute(site, new Dictionary<string, object> { ["action"] = "user" });
            connected.TrySetResult(answer.GetProperty("user").GetString() ?? "");
        }
        catch (OperationCanceledException)
        {
            // Zwischenseite wurde schon verlassen
        }
        catch (InvalidOperationException)
        {
            if (e.HttpStatusCode == 403) connected.TrySetException(new InvalidOperationException("Dein Konto hat keinen Zugriff auf diese SharePoint-Site."));
        }
    }

    private void ShowBrowser(bool show)
    {
        if (_browser == null || _browser.IsVisible == show) return;
        Height = show ? Math.Max(Height, 860) : 430;
        _browser.IsVisible = show;
        UpdateLayout();
        PlaceBrowser();
    }

    private void OnBrowserArea(object sender, SizeChangedEventArgs e) => PlaceBrowser();

    private void PlaceBrowser()
    {
        if (_browser == null) return;
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        System.Windows.Point at = BrowserArea.TranslatePoint(new System.Windows.Point(), (UIElement)VisualTreeHelper.GetChild(this, 0));
        _browser.Bounds = new Rectangle((int)(at.X * dpi.DpiScaleX), (int)(at.Y * dpi.DpiScaleY),
            Math.Max(1, (int)(BrowserArea.ActualWidth * dpi.DpiScaleX)), Math.Max(1, (int)(BrowserArea.ActualHeight * dpi.DpiScaleY)));
    }

    // ---------- Aufträge an die SharePoint-Seite ----------

    private async Task<JsonElement> Execute(SharePointAddress site, Dictionary<string, object> job)
    {
        CoreWebView2 view = _browser!.CoreWebView2;
        if (!Uri.TryCreate(view.Source, UriKind.Absolute, out Uri? now) || now.Host != site.Host) throw new InvalidOperationException("Die Anmeldung ist abgelaufen. Bitte noch einmal versuchen.");
        _running?.Answer.TrySetCanceled();
        string id = Guid.NewGuid().ToString("N");
        var answer = new TaskCompletionSource<JsonElement>();
        _running = (id, answer);
        job["id"] = id;
        job["site"] = site.Site;
        await view.ExecuteScriptAsync($"({_script.Trim()})({JsonSerializer.Serialize(job)})");
        Task first = await Task.WhenAny(answer.Task, Task.Delay(TimeSpan.FromSeconds(60)));
        if (first != answer.Task) throw new InvalidOperationException("SharePoint antwortet nicht. Bitte noch einmal versuchen.");
        JsonElement result = await answer.Task;
        return result.GetProperty("ok").GetBoolean() ? result : throw new InvalidOperationException(result.GetProperty("error").GetString());
    }

    private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_running is not { } running) return;
        try
        {
            JsonElement answer = JsonDocument.Parse(e.TryGetWebMessageAsString()).RootElement;
            if (answer.ValueKind == JsonValueKind.Object && answer.TryGetProperty("id", out JsonElement id) && id.ValueEquals(running.Id)) running.Answer.TrySetResult(answer);
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            // Nachricht der Seite selbst, nicht für uns
        }
    }

    // ---------- Anzeige ----------

    private void Done(string text, JsonElement answer)
    {
        Say(text);
        _result = answer.GetProperty("url").GetString() ?? "";
        LinkText.Visibility = Visibility.Visible;
    }

    private void Say(string text, bool error = false)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, error ? "bw-danger" : "bw-ink");
    }

    private void OnOpen(object sender, RoutedEventArgs e) => Browser.Open(_result);
}
