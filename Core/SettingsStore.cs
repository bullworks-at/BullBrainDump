using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BullBrainDump.Core;

public enum AppTheme { System, Light, Dark }

/// <summary>Wie Kategorien auf der Karte stehen.</summary>
public enum CategoryDisplay { IconAndName, IconAndLabel, IconOnly }

public sealed class AppSettings
{
    private const int MaxRecent = 12;

    /// <summary>Zuletzt gespeicherte oder geöffnete Karten, die neueste zuerst.</summary>
    public List<string> Recent { get; set; } = new();
    public AppTheme Theme { get; set; } = AppTheme.System;
    public double OutlineWidth { get; set; } = 320;
    public bool OutlineVisible { get; set; } = true;
    public DetailLayout Detail { get; set; } = new();
    public CategoryDisplay CategoryDisplay { get; set; } = CategoryDisplay.IconAndName;

    /// <summary>Kategorien, mit denen neue Karten beginnen.</summary>
    public List<Category> DefaultCategories { get; set; } = new();

    /// <summary>Attribute, mit denen neue Karten beginnen.</summary>
    public List<AttributeDefinition> DefaultAttributes { get; set; } = new();

    public void AddRecent(string path)
    {
        Forget(path);
        Recent.Insert(0, path);
        if (Recent.Count > MaxRecent) Recent.RemoveRange(MaxRecent, Recent.Count - MaxRecent);
    }

    public void Forget(string path) => Recent.RemoveAll(p => p.Equals(path, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Voreinstellungen unter %AppData%\BullBrainDump\settings.json.</summary>
public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BullBrainDump", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Options) is AppSettings loaded)
            {
                loaded.Recent = (loaded.Recent ?? new List<string>()).Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
                if (!(loaded.OutlineWidth is >= 180 and <= 900)) loaded.OutlineWidth = 320;
                if (loaded.Detail?.IsValid() != true) loaded.Detail = new DetailLayout();
                if (!Enum.IsDefined(loaded.CategoryDisplay)) loaded.CategoryDisplay = CategoryDisplay.IconAndName;
                loaded.DefaultAttributes = (loaded.DefaultAttributes ?? new List<AttributeDefinition>())
                    .Where(d => d?.Name != null && OpmlFile.IsAllowed(d.Name) && Enum.IsDefined(d.Type))
                    .Select(d => d.Checked()).ToList();
                loaded.DefaultCategories = (loaded.DefaultCategories ?? new List<Category>())
                    .Where(c => !string.IsNullOrWhiteSpace(c?.Name) && c.Color != null && Category.IsColor(c.Color))
                    .Select(c => c with { Label = c.Label ?? "", Icon = c.Icon ?? "" }).ToList();
                return loaded;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Unlesbare Datei: mit Standardwerten weiterarbeiten
        }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, Options));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Speichern ist nicht lebenswichtig
        }
    }
}
