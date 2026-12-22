using System.Numerics;

namespace CastleScenery;

/// <summary>Where people can walk from one place to another, on navigation meshes that boxes cut.</summary>
/// <param name="ways">Triangles, three corners each.</param>
/// <param name="places">What people walk to: doors, beds, posts.</param>
sealed class WayMap(IReadOnlyList<Vector3[]> ways, IReadOnlyList<WayMap.Place> places)
{
    /// <param name="Name">As a problem names it: "the door".</param>
    public sealed record Place(string Name, Vector3 At)
    {
        public override string ToString() => $"{Name} at ({At.X:0}, {At.Y:0}, {At.Z:0})";
    }

    /// <summary>Half width of someone who walks.</summary>
    public const float HalfWidth = 16;

    /// Distance between the points looked at, the highest step from one to the next, and the height at which a box is met.
    const float Grid = 32, Climb = 40, Low = 24;

    /// <summary>Whether a place lies on a way at all, or a little beside it.</summary>
    public bool Holds(Place place) => Islands(ways, [place], [], HalfWidth)[0] >= 0;

    /// <summary>Places that people could walk between, and no longer can once the ways are cut.</summary>
    /// <param name="margin">Half the width that a way must keep. Places that no way so wide joined before are left out.</param>
    public IEnumerable<string> Closed(IReadOnlyList<Cut> cuts, float margin = HalfWidth)
    {
        if (cuts.Count == 0) yield break;
        var (open, cut) = (Islands(ways, places, [], margin), Islands(ways, places, cuts, margin));
        for (int i = 0; i < places.Count; i++)
        {
            if (open[i] < 0) continue;
            if (cut[i] < 0) yield return $"people can no longer stand at {places[i]}";
            else if (Enumerable.Range(0, i).FirstOrDefault(j => open[j] == open[i] && cut[j] >= 0 && cut[j] != cut[i], -1) is >= 0 and var other)
                yield return $"people can no longer walk from {places[other]} to {places[i]}";
        }
    }

    /// The part of the ways that each place lies on, -1 beside them.
    static IReadOnlyList<int> Islands(IReadOnlyList<Vector3[]> ways, IReadOnlyList<Place> places, IReadOnlyList<Cut> cuts, float margin)
    {
        var points = new Dictionary<(int X, int Y), List<(float Z, int Island)>>();
        foreach (var way in ways)
        {
            var (from, to) = Solid.Bounds(way);
            foreach (var point in PointsOf(way, Grid, from, to))
            {
                var key = Key(point);
                if (!points.TryGetValue(key, out var there)) points[key] = there = new();
                if (!there.Any(t => MathF.Abs(t.Z - point.Z) < 1)) there.Add((point.Z, -1));
            }
        }
        // On a wide way, the edge of the mesh is as far as a box: the points near it go.
        int rim = (int)MathF.Round((margin - HalfWidth) / Grid);
        if (rim > 0)
        {
            var inner = points.Select(p => (p.Key, There: p.Value.Where(t => Around(rim).All(o => points.TryGetValue((p.Key.X + o.X, p.Key.Y + o.Y), out var next)
                && next.Any(n => MathF.Abs(n.Z - t.Z) <= Climb * rim))).ToList())).Where(p => p.There.Count > 0).ToDictionary(p => p.Key, p => p.There);
            points = inner;
        }
        // Only now the boxes, which keep the margin themselves: cut before, they would count as an edge too and take it twice.
        if (cuts.Count > 0)
            foreach (var (at, there) in points)
                there.RemoveAll(t => cuts.Any(c => c.Holds(new(at.X * Grid, at.Y * Grid, t.Z + Low), margin)));
        int islands = 0;
        foreach (var (start, there) in points)
            for (int i = 0; i < there.Count; i++)
            {
                if (there[i].Island >= 0) continue;
                there[i] = (there[i].Z, islands);
                var waiting = new Stack<((int X, int Y) At, float Z)>([(start, there[i].Z)]);
                while (waiting.TryPop(out var place))
                    foreach (var (x, y) in new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        var key = (place.At.X + x, place.At.Y + y);
                        if (!points.TryGetValue(key, out var next)) continue;
                        for (int n = 0; n < next.Count; n++)
                            if (next[n].Island < 0 && MathF.Abs(next[n].Z - place.Z) <= Climb)
                            {
                                next[n] = (next[n].Z, islands);
                                waiting.Push((key, next[n].Z));
                            }
                    }
                islands++;
            }
        return places.Select(p => IslandAt(p.At)).ToList();

        static IEnumerable<(int X, int Y)> Around(int far) => from x in new[] { -far, 0, far } from y in new[] { -far, 0, far } select (x, y);

        static (int X, int Y) Key(Vector3 p) => ((int)MathF.Round(p.X / Grid), (int)MathF.Round(p.Y / Grid));

        // A door often drops the player a little beside the ways.
        int IslandAt(Vector3 at)
        {
            var (x, y) = Key(at);
            return Enumerable.Range(-2 - rim, 5 + 2 * rim).SelectMany(i => Enumerable.Range(-2 - rim, 5 + 2 * rim).Select(j => (I: i, J: j))).OrderBy(o => o.I * o.I + o.J * o.J)
                .SelectMany(o => points.GetValueOrDefault((x + o.I, y + o.J)) ?? []).Where(p => MathF.Abs(p.Z - at.Z) < 2 * Climb).Select(p => (int?)p.Island).FirstOrDefault() ?? -1;
        }
    }

    /// <summary>The points of a grid that lie on a triangle, between two corners seen from above.</summary>
    public static IEnumerable<Vector3> PointsOf(Vector3[] triangle, float step, Vector3 low, Vector3 high)
    {
        var (a, b, c) = (triangle[0], triangle[1], triangle[2]);
        float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
        if (MathF.Abs(area) < 1e-3f) yield break;
        const float Rim = 0.001f;
        for (float x = MathF.Ceiling(low.X / step) * step; x <= high.X; x += step)
            for (float y = MathF.Ceiling(low.Y / step) * step; y <= high.Y; y += step)
            {
                float v = ((x - a.X) * (c.Y - a.Y) - (c.X - a.X) * (y - a.Y)) / area, w = ((b.X - a.X) * (y - a.Y) - (x - a.X) * (b.Y - a.Y)) / area;
                if (v >= -Rim && w >= -Rim && v + w <= 1 + Rim) yield return new(x, y, a.Z + v * (b.Z - a.Z) + w * (c.Z - a.Z));
            }
    }
}
