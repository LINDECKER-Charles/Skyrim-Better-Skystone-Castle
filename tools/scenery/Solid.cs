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

    /// <summary>What people step over, the height that they need under an arch, the height from which a piece is in nobody's way, and the least
    /// width between the feet of an arch.</summary>
    public const float Step = 24, Head = 140, High = 250, Passage = 90;
    /// <summary>How far a piece may reach over the edge of the walkable floor and still be out of the way: in a fire pit that people already walk
    /// around, a box would only widen the pit.</summary>
    public const float Brush = 5;

    /// Thinner than that, a foot is only one face of a block whose collision has no ends.
    const float Thick = 8;

    static readonly Func<Vector3, float>[] Sides = [p => p.X, p => p.Y];

    /// <summary>What people walk around: the bounds of a body, or those of each foot when they pass under it. What they step over, the sill of an
    /// arch or the floor that comes with a wall, takes no room, nor does what is higher than <see cref="High"/>, a vault: see <see cref="Overhead"/>.</summary>
    /// <param name="corners">Triangles, three corners each.</param>
    public static IReadOnlyList<(Vector3 Low, Vector3 High)> Feet(IReadOnlyList<Vector3> corners)
    {
        var (low, high) = Bounds(corners);
        var standing = Triangles(corners).Select(t => Cut(Cut(t, Height, low.Z + Step, -1), Height, low.Z + High, 1)).Where(t => t.Count > 0).ToList();
        if (standing.Count == 0) return [(low, high)];
        var met = standing.Select(t => Cut(t, Height, low.Z + Head, 1)).Where(t => t.Count > 0).ToList();
        if (high.Z - low.Z > Head)
            foreach (var along in Sides)
            {
                float reached = float.NaN; // Nothing yet: the first triangle opens no gap.
                foreach (var next in met.OrderBy(t => t.Min(along)))
                {
                    float from = next.Min(along);
                    if (from - reached >= Passage && Foot(met.Where(t => t.Min(along) < from)) is var one && Foot(met.Where(t => t.Min(along) >= from)) is var other
                        && along(one.High - one.Low) >= Thick && along(other.High - other.Low) >= Thick) return [one, other];
                    reached = float.IsNaN(reached) ? next.Max(along) : MathF.Max(reached, next.Max(along));
                }
            }
        return [Foot(standing)];

        (Vector3 Low, Vector3 High) Foot(IEnumerable<List<Vector3>> part)
        {
            var (least, most) = Bounds(part.SelectMany(t => t));
            return (least with { Z = low.Z }, most with { Z = high.Z });
        }
    }

    /// <summary>What hangs beside the feet, over the heads of those who pass: the top of an arch, the vault that comes with a wall. A piece placed
    /// smaller than its model may bring it down to them.</summary>
    /// <param name="feet">Of the same body, by <see cref="Feet"/>.</param>
    /// <returns>Its bounds, from its lowest point. Null when there is none.</returns>
    public static (Vector3 Low, Vector3 High)? Overhead(IReadOnlyList<Vector3> corners, IReadOnlyList<(Vector3 Low, Vector3 High)> feet)
    {
        float from = feet[0].Low.Z + (feet.Count > 1 ? Head : High);
        var (low, high) = Bounds(feet.SelectMany(f => new[] { f.Low, f.High }));
        var beside = new List<Vector3>();
        foreach (var part in Triangles(corners).Select(t => Cut(t, Height, from, -1)).Where(t => t.Count > 0))
            foreach (var along in Sides)
            {
                beside.AddRange(Cut(part, along, along(low) - 1, 1));
                beside.AddRange(Cut(part, along, along(high) + 1, -1));
                if (feet.Count > 1 && along(feet[1].Low) - along(feet[0].High) >= Passage) beside.AddRange(Cut(Cut(part, along, along(feet[0].High) + 1, -1), along, along(feet[1].Low) - 1, 1));
            }
        return beside.Count == 0 ? null : Bounds(beside);
    }

    static float Height(Vector3 point) => point.Z;

    static IEnumerable<Vector3[]> Triangles(IReadOnlyList<Vector3> corners) => Enumerable.Range(0, corners.Count / 3).Select(i => new[] { corners[3 * i], corners[3 * i + 1], corners[3 * i + 2] });

    /// <summary>The part of a flat shape that lies on one side of a limit.</summary>
    /// <param name="shape">Its corners, in order.</param>
    /// <param name="side">1 for what lies under the limit, -1 for what lies above.</param>
    static List<Vector3> Cut(IReadOnlyList<Vector3> shape, Func<Vector3, float> along, float limit, int side)
    {
        var kept = new List<Vector3>();
        for (int i = 0; i < shape.Count; i++)
        {
            var (here, next) = (shape[i], shape[(i + 1) % shape.Count]);
            bool isKept = (limit - along(here)) * side >= 0;
            if (isKept) kept.Add(here);
            if (isKept != (limit - along(next)) * side >= 0) kept.Add(Vector3.Lerp(here, next, (limit - along(here)) / (along(next) - along(here))));
        }
        return kept;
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
