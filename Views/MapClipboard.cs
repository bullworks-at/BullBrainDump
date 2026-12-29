using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using BullBrainDump.Core;

namespace BullBrainDump.Views;

/// <summary>Zweige über die Zwischenablage: intern als OPML mit Kategorien und Attributen, für andere Programme als eingerückter Text.</summary>
public static class MapClipboard
{
    private const string OpmlFormat = "BullBrainDump.OPML";

    public static bool Copy(Workspace workspace)
    {
        List<Topic> branches = workspace.SelectedBranches();
        if (branches.Count == 0) return false;
        var part = new MindDocument();
        part.Roots.AddRange(branches.Select(b => b.Clone(keepIds: false)));
        part.Categories.AddRange(workspace.Document.Categories.Where(c => part.All().Any(t => t.HasCategory(c.Name))));
        part.Attributes.AddRange(workspace.Document.Attributes.Where(d => !d.IsStandard && part.All().Any(t => t.Attribute(d.Name) != null)));
        var data = new DataObject();
        data.SetData(OpmlFormat, Encoding.UTF8.GetString(OpmlFile.Write(part, DateTime.Now)));
        data.SetData(DataFormats.UnicodeText, OutlineText.Write(branches));
        try
        {
            Clipboard.SetDataObject(data, copy: true);
            return true;
        }
        catch (ExternalException)
        {
            return false; // gerade von einem anderen Programm belegt
        }
    }

    public static void Paste(Workspace workspace)
    {
        try
        {
            // Typisiert lesen: So wird aus der Zwischenablage nie ein anderes Objekt als Text erzeugt
            Clipboard.TryGetData(OpmlFormat, out string? opml);
            string text = Clipboard.ContainsText() ? Clipboard.GetText() : "";
            if (opml == null && text.TrimStart().StartsWith('<') && text.Contains("<opml", StringComparison.Ordinal)) opml = text;
            if (opml != null)
            {
                MindDocument part = OpmlFile.Read(Encoding.UTF8.GetBytes(opml));
                workspace.Paste(part.Roots, part.Categories, part.Attributes);
            }
            else workspace.Paste(OutlineText.Read(text), Array.Empty<Category>(), Array.Empty<AttributeDefinition>());
        }
        catch (Exception e) when (e is ExternalException or OpmlException)
        {
            // Nichts Brauchbares in der Zwischenablage
        }
    }
}
