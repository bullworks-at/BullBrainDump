using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;

namespace BullBrainDump.Views;

/// <summary>Öffnet eine Adresse aus der Karte im Standardbrowser. Nur Webadressen und E-Mail, damit eine fremde Karte keine Programme starten kann.</summary>
public static class Browser
{
    public static void Open(string address)
    {
        if (address.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) address = "https://" + address;
        if (!Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("http" or "https" or "mailto"))
        {
            MessageBox.Show("Das ist keine Webadresse. Sie muss mit https:// oder http:// beginnen.", "BullBrainDump", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            MessageBox.Show("Der Browser ließ sich nicht öffnen. Die Adresse lautet:\n\n" + uri.AbsoluteUri, "BullBrainDump", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
