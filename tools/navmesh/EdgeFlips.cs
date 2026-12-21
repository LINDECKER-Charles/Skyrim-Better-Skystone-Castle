using System.Numerics;

namespace CastleNavmesh;

/// <summary>Turns the edge that two triangles share, wherever this makes them less thin. Removing a triangle as flat as a line instead would leave a
/// slit in the floor that nobody could cross.</summary>
static class EdgeFlips
{
    /// How far the floor may move when an edge turns, on a slope or on stairs.
    const float Drift = 3;
    const int Rounds = 50;

    public static Shape Apply(Shape shape)
    {
        var faces = shape.Faces.ToArray();
        for (int round = 0; round < Rounds; round++)
        {
            var neighbours = DerivedFields.Neighbours(faces);
            var moved = new HashSet<int>();
            for (int face = 0; face < faces.Length; face++)
                for (int e = 0; e < 3 && !moved.Contains(face); e++)
                {
                    int other = neighbours[face][e];
                    // What was known of the neighbours of a triangle that has just changed is out of date.
                    if (other == DerivedFields.Border || moved.Contains(other) || Turned(shape.Points, faces[face], e, faces[other]) is not { } better) continue;
                    if (neighbours[face].Concat(neighbours[other]).Any(n => moved.Contains(n))) continue;
                    (faces[face], faces[other]) = better;
                    moved.UnionWith([face, other]);
                }
            if (moved.Count == 0) break;
        }
        return shape with { Faces = faces };
    }

    /// The same four corners, cut the other way. Null when that is not possible or not better.
    static (Face, Face)? Turned(IReadOnlyList<Vector3> points, Face face, int edge, Face other)
    {
        var (a, b, c) = (face[edge], face[(edge + 1) % 3], face[(edge + 2) % 3]);
        int d = Enumerable.Range(0, 3).Select(i => other[i]).Single(p => p != a && p != b);
        Face one = new(a, d, c), two = new(d, b, c);
        float was = MathF.Min(Roundness(points, face), Roundness(points, other)), now = MathF.Min(Roundness(points, one), Roundness(points, two));
        return now > was + 1e-4f && Gap(points[a], points[b], points[c], points[d]) < Drift ? (one, two) : null;
    }

    /// 1 for a triangle with three equal sides, 0 for a flat one, less when it is upside down.
    static float Roundness(IReadOnlyList<Vector3> points, Face face)
    {
        var (a, b, c) = (points[face.A], points[face.B], points[face.C]);
        float sides = Side(a, b) + Side(b, c) + Side(c, a);
        return 2 * MathF.Sqrt(3) * Shape.Area(a, b, c) / sides;

        static float Side(Vector3 p, Vector3 q) => new Vector2(p.X - q.X, p.Y - q.Y).LengthSquared();
    }

    /// Difference of height between both edges, where they cross.
    static float Gap(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        float across = Shape.Area(a, d, c) + Shape.Area(d, b, c);
        if (across <= 0) return 0;
        float along = Shape.Area(a, d, c) / across, cut = Shape.Area(a, b, c) / (Shape.Area(a, b, c) + Shape.Area(b, a, d));
        return MathF.Abs(Vector3.Lerp(a, b, along).Z - Vector3.Lerp(c, d, cut).Z);
    }
}
