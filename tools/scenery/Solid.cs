using System.Numerics;

namespace CastleScenery;

/// <summary>Triangles as a flat list of corners, three by three.</summary>
static class Solid
{
    readonly record struct Side(Vector3 A, Vector3 B, Vector3 C)
    {
        public Vector3 Normal { get; } = Vector3.Normalize(Vector3.Cross(B - A, C - A));
        public float Above(Vector3 p) => Vector3.Dot(Normal, p - A);
        public IEnumerable<(Vector3 From, Vector3 To)> Edges => new[] { (A, B), (B, C), (C, A) };
    }

    /// <summary>The faces of the convex hull of a few points, grown one point after another. Flat sets of points give their box.</summary>
    public static IEnumerable<Vector3> Hull(IReadOnlyList<Vector3> points)
    {
        if (points.Count == 0) return Array.Empty<Vector3>();
        var (low, high) = Bounds(points);
        float same = Vector3.Distance(low, high) * 1e-4f;
        if (FirstSides(points, same) is not { } sides) return Box(low, high);

        foreach (var point in points)
        {
            var seen = sides.Where(s => s.Above(point) > same).ToList();
            if (seen.Count == 0) continue;
            var edges = seen.SelectMany(s => s.Edges).ToHashSet();
            sides.RemoveAll(seen.Contains);
            sides.AddRange(edges.Where(e => !edges.Contains((e.To, e.From))).Select(e => new Side(e.From, e.To, point)).Where(s => !float.IsNaN(s.Normal.X)));
        }
        return sides.SelectMany(s => new[] { s.A, s.B, s.C });
    }

    public static IEnumerable<Vector3> Box(Vector3 low, Vector3 high)
    {
        Vector3 Corner(int i) => new((i & 1) == 0 ? low.X : high.X, (i & 2) == 0 ? low.Y : high.Y, (i & 4) == 0 ? low.Z : high.Z);
        int[] corners = { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 };
        return corners.Select(Corner);
    }

    /// <summary>Corners, and middles of the faces and of their sides: a large face has few corners.</summary>
    public static IEnumerable<Vector3> Points(IReadOnlyList<Vector3> corners)
    {
        for (int i = 0; i + 2 < corners.Count; i += 3)
        {
            var (a, b, c) = (corners[i], corners[i + 1], corners[i + 2]);
            yield return a;
            yield return b;
            yield return c;
            yield return (a + b + c) / 3;
            yield return (a + b) / 2;
            yield return (b + c) / 2;
            yield return (c + a) / 2;
        }
    }

    public static (Vector3 Low, Vector3 High) Bounds(IEnumerable<Vector3> points)
    {
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        foreach (var p in points) (low, high) = (Vector3.Min(low, p), Vector3.Max(high, p));
        return (low, high);
    }

    /// A pyramid of four of the points, each side turned outwards. Null when they all lie in one plane.
    static List<Side> FirstSides(IReadOnlyList<Vector3> points, float same)
    {
        var a = points[0];
        var b = points.MaxBy(p => Vector3.Distance(p, a));
        var c = points.MaxBy(p => Vector3.Cross(p - a, b - a).Length());
        if (Vector3.Cross(c - a, b - a).Length() <= same * Vector3.Distance(a, b)) return null;
        var ground = new Side(a, b, c);
        var top = points.MaxBy(p => MathF.Abs(ground.Above(p)));
        if (MathF.Abs(ground.Above(top)) <= same) return null;
        if (ground.Above(top) > 0) (b, c) = (c, b);
        return new() { new(a, b, c), new(b, a, top), new(c, b, top), new(a, c, top) };
    }
}
