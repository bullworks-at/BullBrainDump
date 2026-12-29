using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace BullBrainDump.Core;

/// <summary>Eine Sicherung, die nach einem Absturz übrig geblieben ist.</summary>
public sealed record RecoveredMap(string File, string? OriginalPath, string? FileHash, DateTime Time);

/// <summary>
/// Automatische Sicherung unter %LocalAppData%\BullBrainDump:
///   Offen      ungespeicherte Änderungen der laufenden Sitzung, beim normalen Beenden gelöscht
///   Versionen  der jeweils vorige Stand beim Speichern, die letzten zehn je Datei
/// </summary>
public sealed class Recovery : IDisposable
{
    private const int KeepVersions = 10;
    private sealed record Info(string? OriginalPath, string? FileHash);

    private readonly string _openFolder, _oldFolder, _file;
    private readonly FileStream? _lock;

    public Recovery(string? folder = null)
    {
        folder ??= DefaultFolder;
        _openFolder = Path.Combine(folder, "Offen");
        _oldFolder = Path.Combine(folder, "Versionen");
        _file = Path.Combine(_openFolder, Guid.NewGuid().ToString("N"));
        try
        {
            // Die gesperrte Datei zeigt anderen BullBrainDump-Fenstern, dass diese Sicherung noch in Gebrauch ist
            Directory.CreateDirectory(_openFolder);
            _lock = new FileStream(_file + ".lock", FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Ohne Sicherung weiterarbeiten
        }
    }

    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BullBrainDump");

    public string OldVersionsFolder => _oldFolder;

    public void Write(Workspace workspace)
    {
        try
        {
            Directory.CreateDirectory(_openFolder);
            File.WriteAllBytes(_file + ".opml", OpmlFile.Write(workspace.Document, DateTime.Now));
            string? hash = workspace.FileHash != null ? Convert.ToHexString(workspace.FileHash) : null;
            File.WriteAllText(_file + ".json", JsonSerializer.Serialize(new Info(workspace.FilePath, hash)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Nächster Versuch bei der nächsten Sicherung
        }
    }

    /// <summary>Nichts mehr zu sichern: gespeichert oder bewusst verworfen.</summary>
    public void Clear() => Delete(_file + ".opml");

    /// <summary>Sicherungen früherer Sitzungen, die nicht normal beendet wurden, die neueste zuerst.</summary>
    public List<RecoveredMap> FindLeftovers()
    {
        var result = new List<RecoveredMap>();
        try
        {
            foreach (string file in Directory.GetFiles(_openFolder, "*.opml"))
            {
                string name = Path.ChangeExtension(file, null);
                if (name == _file || InUse(name + ".lock")) continue;
                Info info = new(null, null);
                try
                {
                    if (File.Exists(name + ".json")) info = JsonSerializer.Deserialize<Info>(File.ReadAllText(name + ".json")) ?? info;
                }
                catch (JsonException)
                {
                    // Die Karte selbst ist trotzdem brauchbar
                }
                result.Add(new RecoveredMap(file, info.OriginalPath, info.FileHash, File.GetLastWriteTime(file)));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Dann gibt es nichts wiederherzustellen
        }
        return result.OrderByDescending(r => r.Time).ToList();
    }

    public static void Delete(RecoveredMap map) => Delete(map.File);

    private static void Delete(string opml)
    {
        try
        {
            File.Delete(opml);
            File.Delete(Path.ChangeExtension(opml, ".json"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Bleibt liegen und wird beim nächsten Start noch einmal angeboten
        }
    }

    private static bool InUse(string lockFile)
    {
        if (!File.Exists(lockFile)) return false;
        try
        {
            File.Delete(lockFile);
            return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>Hebt den Stand auf, der gleich überschrieben wird.</summary>
    public void KeepOldVersion(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            Directory.CreateDirectory(_oldFolder);
            string name = Path.GetFileNameWithoutExtension(path);
            File.Copy(path, Path.Combine(_oldFolder, $"{name} {DateTime.Now:yyyy-MM-dd HH-mm-ss}.opml"), overwrite: true);
            const int stamp = 20; // Leerzeichen und Zeitpunkt
            foreach (string old in Directory.GetFiles(_oldFolder, "*.opml")
                         .Where(f => Path.GetFileNameWithoutExtension(f) is var n && n.Length == name.Length + stamp && n.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase))
                         .OrderByDescending(f => f, StringComparer.Ordinal).Skip(KeepVersions))
                File.Delete(old);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Speichern soll daran nicht scheitern
        }
    }

    public void Dispose()
    {
        Clear();
        _lock?.Dispose();
    }
}
