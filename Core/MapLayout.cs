using System;
using System.Collections.Generic;
using System.Linq;

namespace BullBrainDump.Core;

/// <summary>Lage eines Punkts auf der Karte.</summary>
public sealed record MapNode(Topic Topic, int Depth, double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double MiddleY => Y + Height / 2;
    public bool Contains(double x, double y) => x >= X && x <= Right && y >= Y && y <= Bottom;
}

/// <summary>Ordnet die Karte von links nach rechts an, jeder Punkt steht mittig vor seinen Unterpunkten.</summary>
public sealed class MapLayout
{
    private const double GapX = 46;
    private readonly Dictionary<int, MapNode> _byId = new();

    /// <summary>In der Reihenfolge der Gliederung.</summary>
    public List<MapNode> Nodes { get; } = new();
    public double Width { get; private set; }
    public double Height { get; private set; }

    public MapNode? Find(Topic topic) => _byId.GetValueOrDefault(topic.Id);
    public MapNode? At(double x, double y) => Nodes.FirstOrDefault(n => n.Contains(x, y));

    public static MapLayout Compute(IEnumerable<Topic> roots, Func<Topic, IReadOnlyList<Topic>> children,
        Func<Topic, int, (double Width, double Height)> measure)
    {
        var layout = new MapLayout();
        var sizes = new Dictionary<int, (double Width, double Height, double Branch)>();

        double Measure(Topic t, int depth)
        {
            (double width, double height) = measure(t, depth);
            IReadOnlyList<Topic> list = children(t);
            double below = list.Sum(c => Measure(c, depth + 1)) + Math.Max(0, list.Count - 1) * GapY(depth);
            sizes[t.Id] = (width, height, Math.Max(height, below));
            return sizes[t.Id].Branch;
        }

        void Place(Topic t, int depth, double x, double top)
        {
            var size = sizes[t.Id];
            var node = new MapNode(t, depth, x, top + (size.Branch - size.Height) / 2, size.Width, size.Height);
            layout.Nodes.Add(node);
            layout._byId[t.Id] = node;
            layout.Width = Math.Max(layout.Width, node.Right);
            layout.Height = Math.Max(layout.Height, top + size.Branch);

            IReadOnlyList<Topic> list = children(t);
            double below = list.Sum(c => sizes[c.Id].Branch) + Math.Max(0, list.Count - 1) * GapY(depth);
            double y = top + (size.Branch - below) / 2;
            foreach (Topic child in list)
            {
                Place(child, depth + 1, node.Right + GapX, y);
                y += sizes[child.Id].Branch + GapY(depth);
            }
        }

        double next = 0;
        foreach (Topic root in roots)
        {
            Measure(root, 0);
            Place(root, 0, 0, next);
            next = layout.Height + 48;
        }
        return layout;
    }

    private static double GapY(int depth) => depth == 0 ? 22 : depth == 1 ? 12 : 6;
}
