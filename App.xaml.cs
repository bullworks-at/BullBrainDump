using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;

namespace BullBrainDump;

public partial class App : Application
{
    // Daran erkennt BullBrainDump-Setup.exe, dass BullBrainDump noch offen ist (gleicher Name in installer/BullBrainDump-Setup.iss)
    private readonly Mutex _running = new(false, "BullBrainDump-bullworks-at");

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.ToString(), "BullBrainDump – unerwarteter Fehler",
                MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        // Die Oberfläche ist deutsch: Zahlen und Datum auch auf einem anderssprachigen Windows deutsch schreiben. Österreich und Schweiz bleiben.
        if (CultureInfo.CurrentCulture.TwoLetterISOLanguageName != "de")
            CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        base.OnStartup(e);
        // Eine Datei auf der Befehlszeile (Öffnen mit …) wird gleich geöffnet
        new MainWindow(e.Args.FirstOrDefault()).Show();
    }
}
