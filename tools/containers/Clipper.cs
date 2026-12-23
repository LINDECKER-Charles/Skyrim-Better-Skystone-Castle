using System.Numerics;

namespace CastleContainers;

/// <summary>A corner of a shape, with all that its material reads.</summary>
readonly record struct Corner(Vector3 At, Vector3 Normal, Vector2 Uv, Vector4 Colour)
{
    /// <param name="share">0 for the first corner, 1 for the second.</param>
    public static Corner Between(Corner a, Corner b, float share) => new(Vector3.Lerp(a.At, b.At, share), Vector3.Normalize(Vector3.Lerp(a.Normal, b.Normal, share)),
        Vector2.Lerp(a.Uv, b.Uv, share), Vector4.Lerp(a.Colour, b.Colour, share));
}

/// <summary>Cuts a shape along the faces of a box, and keeps what lies inside: one arch of a wall that comes with a whole staircase.</summary>
static class Clipper
{
    /// Closer than this to a face of the box, a corner lies on it: no sliver is cut off.
    const float Near = 0.01f;

    /// <param name="box">x, y, z of its lowest corner, then of its highest one.</param>
    /// <returns>Three corners for each triangle.</returns>
    public static IReadOnlyList<Corner> Inside(IReadOnlyList<Corner> triangles, float[] box)
    {
        var kept = new List<Corner>();
        for (int i = 0; i < triangles.Count; i += 3)
        {
            var polygon = new List<Corner> { triangles[i], triangles[i + 1], triangles[i + 2] };
            for (int axis = 0; axis < 3 && polygon.Count > 0; axis++)
            {
                polygon = Beyond(polygon, axis, box[axis], 1);
                polygon = Beyond(polygon, axis, box[axis + 3], -1);
            }
            for (int k = 2; k < polygon.Count; k++) kept.AddRange([polygon[0], polygon[k - 1], polygon[k]]);
        }
        return kept;
    }

    /// <summary>Cuts every triangle that crosses a plane, and keeps both halves.</summary>
    public static IReadOnlyList<Corner> Split(IReadOnlyList<Corner> triangles, int axis, float limit)
    {
        var kept = new List<Corner>();
        for (int i = 0; i < triangles.Count; i += 3)
        {
            var triangle = new List<Corner> { triangles[i], triangles[i + 1], triangles[i + 2] };
            bool crosses = triangle.Any(c => c.At[axis] < limit - Near) && triangle.Any(c => c.At[axis] > limit + Near);
            foreach (var half in crosses ? [Beyond(triangle, axis, limit, 1), Beyond(triangle, axis, limit, -1)] : new[] { triangle })
                for (int k = 2; k < half.Count; k++) kept.AddRange([half[0], half[k - 1], half[k]]);
        }
        return kept;
    }

    /// <param name="side">1 to keep what is above the limit, -1 what is below.</param>
    static List<Corner> Beyond(List<Corner> polygon, int axis, float limit, int side)
    {
        float Depth(Corner c) => (c.At[axis] - limit) * side;
        if (polygon.All(c => Depth(c) >= -Near)) return polygon;
        var kept = new List<Corner>();
        for (int i = 0; i < polygon.Count; i++)
        {
            var (from, to) = (polygon[i], polygon[(i + 1) % polygon.Count]);
            var (before, after) = (Depth(from), Depth(to));
            if (before >= 0) kept.Add(from);
            if (before > 0 != after > 0 && before != 0 && after != 0) kept.Add(Corner.Between(from, to, before / (before - after)));
        }
        return kept.Count < 3 ? [] : kept;
    }
}
