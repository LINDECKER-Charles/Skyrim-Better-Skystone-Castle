using System.Numerics;
using CastleScenery;

namespace CastleContainers;

/// <summary>Solids without hollows around a model, that stop the player: the game needs no other data for them.</summary>
static class Hulls
{
    /// The hull is taken through the outermost points along this many directions: it stays small.
    const int Directions = 40;
    static readonly Vector3[] Around = Enumerable.Range(0, Directions).Select(i =>
    {
        float z = 1 - (2 * i + 1f) / Directions, turn = i * MathF.PI * (3 - MathF.Sqrt(5)), r = MathF.Sqrt(1 - z * z);
        return new Vector3(r * MathF.Cos(turn), r * MathF.Sin(turn), z);
    }).Concat([Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ]).ToArray();

    /// <returns>Triangles of each hull, as <see cref="Solid.Hull"/> gives them.</returns>
    /// <param name="most">Cuts the model again and again, where that takes most of the empty room away, up to this many hulls.</param>
    public static List<List<Vector3>> Cover(IReadOnlyList<Vector3> corners, int most)
    {
        var pieces = new List<(List<Vector3> Corners, List<Vector3> Hull)> { (corners.ToList(), Wrap(corners)) };
        while (pieces.Count < most)
        {
            var cuts = pieces.Select((p, i) => (Index: i, Cut: Best(p.Corners, Volume(p.Hull)))).Where(c => c.Cut.Low != null).ToList();
            if (cuts.Count == 0 || cuts.MaxBy(c => c.Cut.Gain) is var best && best.Cut.Gain < 0.01f * Volume(pieces[0].Hull)) break;
            pieces[best.Index] = (best.Cut.Low, Wrap(best.Cut.Low));
            pieces.Add((best.Cut.High, Wrap(best.Cut.High)));
        }
        return pieces.Select(p => p.Hull).ToList();
    }

    static (float Gain, List<Vector3> Low, List<Vector3> High) Best(List<Vector3> corners, float volume)
    {
        var (low, high) = Solid.Bounds(corners);
        (float Gain, List<Vector3> Low, List<Vector3> High) best = (0, null, null);
        for (int axis = 0; axis < 3; axis++)
            for (int step = 1; step < 6; step++)
            {
                float at = float.Lerp(low[axis], high[axis], step / 6f);
                var (under, over) = (new List<Vector3>(), new List<Vector3>());
                for (int i = 0; i < corners.Count; i += 3)
                {
                    Clip(corners, i, axis, at, 1, under);
                    Clip(corners, i, axis, at, -1, over);
                }
                if (under.Count == 0 || over.Count == 0) continue;
                float gain = volume - Volume(Wrap(under)) - Volume(Wrap(over));
                if (gain > best.Gain) best = (gain, under, over);
            }
        return best;
    }

    /// Adds the part of a triangle that lies on one side of a cut: whole, both hulls would reach over the cut and overlap.
    static void Clip(List<Vector3> corners, int first, int axis, float at, int side, List<Vector3> into)
    {
        Span<Vector3> kept = stackalloc Vector3[4];
        int count = 0;
        for (int k = 0; k < 3; k++)
        {
            var (a, b) = (corners[first + k], corners[first + (k + 1) % 3]);
            float da = side * (at - a[axis]), db = side * (at - b[axis]);
            if (da >= 0) kept[count++] = a;
            if (da > 0 != db > 0 && da != 0 && db != 0) kept[count++] = Vector3.Lerp(a, b, da / (da - db));
        }
        for (int k = 2; k < count; k++) into.AddRange([kept[0], kept[k - 1], kept[k]]);
    }

    static List<Vector3> Wrap(IReadOnlyList<Vector3> corners)
    {
        var outer = new int[Around.Length];
        var far = Enumerable.Repeat(float.MinValue, Around.Length).ToArray();
        for (int i = 0; i < corners.Count; i++)
            for (int d = 0; d < Around.Length; d++)
                if (Vector3.Dot(corners[i], Around[d]) is var reach && reach > far[d]) (far[d], outer[d]) = (reach, i);
        return Solid.Hull(outer.Distinct().Select(i => corners[i]).ToList()).ToList();
    }

    static float Volume(List<Vector3> hull)
    {
        float sum = 0;
        for (int i = 0; i + 2 < hull.Count; i += 3) sum += Vector3.Dot(hull[i] - hull[0], Vector3.Cross(hull[i + 1] - hull[0], hull[i + 2] - hull[0])) / 6;
        return MathF.Abs(sum);
    }

    /// <summary>Outward normals of the faces of a hull, once for those that lie in one plane.</summary>
    public static List<Vector3> Sides(List<Vector3> hull)
    {
        var sides = new List<Vector3>();
        for (int i = 0; i + 2 < hull.Count; i += 3)
        {
            var across = Vector3.Cross(hull[i + 1] - hull[i], hull[i + 2] - hull[i]);
            if (across.LengthSquared() < 1e-6f) continue;
            var normal = Vector3.Normalize(across);
            if (sides.All(s => Vector3.Dot(s, normal) < 0.9999f)) sides.Add(normal);
        }
        return sides;
    }
}
