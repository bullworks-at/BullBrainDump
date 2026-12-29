using System;
using System.Linq;

namespace BullBrainDump.Core;

/// <summary>
/// Eine aus dem Browser kopierte SharePoint-Adresse. Site ist die Website ohne Schrägstrich am Ende,
/// Folder der entschlüsselte Pfad auf dem Server, zum Beispiel „/sites/Team/Freigegebene Dokumente“.
/// </summary>
public sealed record SharePointAddress(string Host, string Site, string Folder)
{
    /// <summary>Liefert null, wenn es keine Adresse von SharePoint Online ist. Nur dort wird die Anmeldung benutzt.</summary>
    public static SharePointAddress? Parse(string text)
    {
        text = text.Trim();
        if (text.Length == 0) return null;
        if (!text.Contains("://")) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length > 0
            || !uri.Host.EndsWith(".sharepoint.com", StringComparison.OrdinalIgnoreCase)) return null;

        string[] parts = Uri.UnescapeDataString(uri.AbsolutePath).Split('/', StringSplitOptions.RemoveEmptyEntries);
        // Freigabelinks: /:x:/r/sites/Team/… enthält den ganzen Pfad, /:x:/s/Team/… nur den Namen der Website
        if (parts.Length > 1 && parts[0].StartsWith(':') && parts[0].EndsWith(':'))
        {
            string? kind = parts[1] switch { "s" => "sites", "t" => "teams", "g" => "personal", _ => null };
            parts = kind == null ? parts.Skip(2).ToArray() : parts.Skip(2).Take(1).Prepend(kind).ToArray();
        }
        bool named = parts.Length > 1 && parts[0].ToLowerInvariant() is "sites" or "teams" or "personal";
        string site = "https://" + uri.Host.ToLowerInvariant() + (named ? "/" + parts[0] + "/" + Uri.EscapeDataString(parts[1]) : "");

        // In der Bibliothek steht der geöffnete Ordner im Parameter id
        string? id = uri.Query.TrimStart('?').Split('&').FirstOrDefault(p => p.StartsWith("id=", StringComparison.OrdinalIgnoreCase));
        string folder = id != null ? Uri.UnescapeDataString(id[3..].Replace('+', ' ')) : "/" + string.Join('/', parts);
        return new SharePointAddress(uri.Host.ToLowerInvariant(), site, folder);
    }
}
