// bullworks-design/wpf: nicht im Projekt ändern, build.bat ersetzt diese Datei. Änderungen im Ordner bullworks-design machen.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Bullworks.Design;

/// <summary>Einstellung für Hell und Dunkel; System folgt Windows.</summary>
public enum AppTheme { System, Light, Dark }

public readonly record struct Rgba(byte R, byte G, byte B, byte A);

/// <summary>
/// Liest die Variablen (--bw-…) der gemeinsamen Vorlage bullworks-design.css.
/// Dunkel enthält nur Abweichungen, alles andere gilt aus Hell weiter.
/// </summary>
public sealed class DesignTemplate
{
    private readonly Dictionary<string, string> _light, _dark;

    private DesignTemplate(string version, Dictionary<string, string> light, Dictionary<string, string> dark) =>
        (Version, _light, _dark) = (version, light, dark);

    public string Version { get; }
    public IEnumerable<string> Names => _light.Keys.Union(_dark.Keys);

    public static DesignTemplate Parse(string css)
    {
        string version = Regex.Match(css, @"bullworks-design\s+(\d+\.\d+\.\d+)").Groups[1].Value;
        string plain = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);
        return new DesignTemplate(version, Block(plain, @":root"), Block(plain, @":root\[data-theme=[""']dark[""']\]"));
    }

    public string? Text(string name, bool dark) =>
        dark && _dark.TryGetValue(name, out string? d) ? d : _light.TryGetValue(name, out string? l) ? l : null;

    /// <summary>Farbe als #RGB, #RRGGBB oder rgb()/rgba(); null, wenn die Variable keine Farbe ist.</summary>
    public Rgba? Color(string name, bool dark)
    {
        string? text = Text(name, dark);
        if (text == null) return null;

        Match hex = Regex.Match(text, "^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$");
        if (hex.Success)
        {
            string h = hex.Groups[1].Value;
            if (h.Length == 3) h = string.Concat(h.Select(c => $"{c}{c}"));
            byte Part(int i) => byte.Parse(h.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new Rgba(Part(0), Part(2), Part(4), 255);
        }

        Match rgb = Regex.Match(text, @"^rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*(?:,\s*([\d.]+)\s*)?\)$");
        if (!rgb.Success) return null;
        byte Channel(int i) => (byte)Math.Min(255, int.Parse(rgb.Groups[i].Value, CultureInfo.InvariantCulture));
        double alpha = rgb.Groups[4].Success ? double.Parse(rgb.Groups[4].Value, CultureInfo.InvariantCulture) : 1;
        return new Rgba(Channel(1), Channel(2), Channel(3), (byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255));
    }

    /// <summary>Länge in Pixeln, sonst der Ersatzwert.</summary>
    public double Pixels(string name, double fallback)
    {
        Match m = Regex.Match(Text(name, false) ?? "", @"^([\d.]+)px$");
        return m.Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : fallback;
    }

    /// <summary>Schriftliste ohne die nur im Browser gültigen Namen.</summary>
    public string Fonts(string name, string fallback)
    {
        var fonts = (Text(name, false) ?? "").Split(',')
            .Select(f => f.Trim().Trim('"', '\''))
            .Where(f => f.Length > 0 && f is not ("system-ui" or "sans-serif" or "serif" or "monospace")).ToList();
        return fonts.Count > 0 ? string.Join(", ", fonts) : fallback;
    }

    private static Dictionary<string, string> Block(string css, string selector)
    {
        var values = new Dictionary<string, string>();
        Match block = Regex.Match(css, @"(?:^|\})\s*" + selector + @"\s*\{([^}]*)\}");
        foreach (Match m in Regex.Matches(block.Groups[1].Value, @"--(bw-[\w-]+)\s*:\s*([^;]+);"))
            values[m.Groups[1].Value] = m.Groups[2].Value.Trim();
        return values;
    }
}
