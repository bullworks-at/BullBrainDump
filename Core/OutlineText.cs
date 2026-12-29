using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace BullBrainDump.Core;

/// <summary>Eingerückter Text für die Zwischenablage: eine Zeile je Punkt, Unterpunkte mit Tabulator oder Leerzeichen.</summary>
public static class OutlineText
{
    public static string Write(IEnumerable<Topic> topics)
    {
        var text = new StringBuilder();
        void Visit(Topic t, int depth)
        {
            text.Append('\t', depth).Append(t.Text.Replace('\n', ' ')).Append("\r\n");
            foreach (Topic child in t.Children) Visit(child, depth + 1);
        }
        foreach (Topic t in topics) Visit(t, 0);
        return text.ToString();
    }

    public static List<Topic> Read(string text)
    {
        var result = new List<Topic>();
        var open = new Stack<(int Indent, Topic Topic)>();
        foreach (string line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            string content = line.Trim();
            if (content.Length == 0) continue;
            int indent = line.TakeWhile(char.IsWhiteSpace).Sum(c => c == '\t' ? 4 : 1);
            if (content.Length > 2 && content[0] is ('-' or '*' or '•') && content[1] == ' ') content = content[2..].Trim();
            var topic = new Topic(content);
            while (open.Count > 0 && open.Peek().Indent >= indent) open.Pop();
            if (open.Count == Topic.MaxLevels) open.Pop(); // tiefer geht es nicht, dann auf derselben Ebene
            if (open.Count > 0) open.Peek().Topic.Add(topic);
            else result.Add(topic);
            open.Push((indent, topic));
        }
        return result;
    }
}
