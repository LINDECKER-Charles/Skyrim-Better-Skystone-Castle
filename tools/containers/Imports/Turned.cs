using System.Numerics;

namespace CastleContainers;

/// <summary>A piece turned on a lathe, or with few flat sides a plinth or a pillar, in one material that repeats.</summary>
/// <param name="Profile">Distance to the axis and height of each point, from the bottom to the top.</param>
/// <param name="Skin">Material of assets/materials.</param>
/// <param name="Sides">Four and <paramref name="Flat"/>: a square plinth, its sides facing x and y.</param>
/// <param name="Flat">Each side is flat, instead of round.</param>
/// <param name="At">Where its axis meets the floor, or the point at height 0 of its axis when it is turned.</param>
/// <param name="Turn">Degrees around x, then y, then z: a pipe that lies along a wall.</param>
/// <param name="Solid">It stops the player, as one solid without hollows.</param>
sealed record Turned(float[][] Profile, string Skin, int Sides = 32, bool Flat = false, float[] At = null, float[] Turn = null, bool Solid = true)
{
    public void Check(string file)
    {
        if (Skin == null) throw new InvalidOperationException($"{file}: a turned piece needs a skin");
        if (Profile is not { Length: >= 2 } || Profile.Any(p => p is not { Length: 2 } || p[0] < 0) || Profile.All(p => p[0] == 0) || Sides is < 3 or > 256)
            throw new InvalidOperationException($"{file}: a turned piece needs two points or more, of a distance to the axis and a height, and 3 to 256 sides");
        if (At is { Length: not 3 } || Turn is { Length: not 3 }) throw new InvalidOperationException($"{file}: a turned piece needs three numbers in \"at\" and in \"turn\"");
    }

    /// <param name="tile">Units covered by one repeat of the material.</param>
    public Model Shape(float tile)
    {
        float corner = Flat ? 1 / MathF.Cos(MathF.PI / Sides) : 1, widest = Profile.Max(p => p[0]);
        // A whole number of repeats around, so that the texture closes; it shrinks with the piece towards the axis.
        float around = MathF.Max(1, MathF.Round(2 * MathF.PI * widest / tile));
        var (corners, normals, uvs, faces) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>());
        float down = 0;
        for (int i = 0; i + 1 < Profile.Length; i++)
        {
            var (low, high) = (new Vector2(Profile[i][0], Profile[i][1]), new Vector2(Profile[i + 1][0], Profile[i + 1][1]));
            float length = Vector2.Distance(low, high);
            if (length < 1e-4f) continue;
            var side = new Vector2(high.Y - low.Y, low.X - high.X) / length;
            // The profile bends softly where two parts of it turn less than 40 degrees.
            Vector2 Bend(int other) => other < 0 || other + 1 >= Profile.Length ? side
                : Vector2.Normalize(new(Profile[other + 1][1] - Profile[other][1], Profile[other][0] - Profile[other + 1][0])) is var next && Vector2.Dot(next, side) > 0.77f ? Vector2.Normalize(next + side) : side;
            var (first, last) = (Bend(i - 1), Bend(i + 1));
            for (int s = 0; s < Sides; s++)
            {
                int start = corners.Count;
                foreach (var (step, point, lean, v) in new[] { (s, low, first, down), (s + 1, low, first, down), (s + 1, high, last, down + length), (s, high, last, down + length) })
                {
                    float angle = (step + (Flat ? 0.5f : 0)) * 2 * MathF.PI / Sides, facing = Flat ? (s + 1) * 2 * MathF.PI / Sides : angle;
                    corners.Add(new Vector3(MathF.Cos(angle) * point.X * corner, MathF.Sin(angle) * point.X * corner, point.Y));
                    normals.Add(Vector3.Normalize(new(MathF.Cos(facing) * lean.X, MathF.Sin(facing) * lean.X, lean.Y)));
                    uvs.Add(new(around * step / Sides, -v / tile));
                }
                faces.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);
            }
            down += length;
        }
        var model = new Model(corners.ToArray(), normals.ToArray(), uvs.ToArray(), faces.ToArray());
        // A side that ends on the axis is a triangle: the other half of it has no surface.
        float Doubled(int f) => Vector3.Cross(model.Corners[faces[3 * f + 1]] - model.Corners[faces[3 * f]], model.Corners[faces[3 * f + 2]] - model.Corners[faces[3 * f]]).Length();
        return model.Picked(Enumerable.Range(0, model.Triangles).Where(f => Doubled(f) > 1e-4f)).Placed(Part.Turned(Turn) * Matrix4x4.CreateTranslation(At is { } at ? new(at[0], at[1], at[2]) : Vector3.Zero));
    }
}
