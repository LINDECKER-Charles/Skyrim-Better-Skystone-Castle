using System.Numerics;

namespace CastleContainers;

/// <summary>A cloth that hangs before a wall and shows a picture once: a tapestry. It is flat at its top, where the rod holds it, and folds more and more
/// towards its foot. Its front faces -Y; nothing collides with it.</summary>
/// <param name="Skin">Material of assets/materials.</param>
/// <param name="Size">Width and height.</param>
/// <param name="At">Where the middle of its top goes: the folds come forward from there, never behind.</param>
/// <param name="Folds">How many there are across.</param>
/// <param name="Depth">How far the folds come forward at the foot.</param>
sealed record Hanging(string Skin, float[] Size, float[] At = null, int Folds = 5, float Depth = 4)
{
    /// Cells of the cloth: across one fold, and from the top to the foot.
    const int PerFold = 8, Rows = 8;
    /// Share of the depth of the folds at the top.
    const float AtTop = 0.15f;

    public void Check(string file)
    {
        if (Skin == null || Size is not { Length: 2 } || Size.Any(s => s <= 0)) throw new InvalidOperationException($"{file}: a hanging needs a skin, and a size of two numbers above zero");
        if (At is { Length: not 3 }) throw new InvalidOperationException($"{file}: a hanging needs three numbers in \"at\"");
        if (Folds is < 1 or > 32 || Depth < 0) throw new InvalidOperationException($"{file}: a hanging has 1 to 32 folds, and no depth below zero");
    }

    public Model Shape()
    {
        int across = Folds * PerFold;
        var top = At is { } at ? new Vector3(at[0], at[1], at[2]) : Vector3.Zero;
        var (corners, uvs, faces) = (new List<Vector3>(), new List<Vector2>(), new List<int>());
        for (int row = 0; row <= Rows; row++)
            for (int column = 0; column <= across; column++)
            {
                float u = (float)column / across, v = (float)row / Rows;
                corners.Add(top + new Vector3((u - 0.5f) * Size[0], -Depth * float.Lerp(AtTop, 1, MathF.Sqrt(v)) * Forward(u), -v * Size[1]));
                uvs.Add(new(u, v));
                if (row == 0 || column == 0) continue;
                int here = corners.Count - 1, above = here - across - 1;
                faces.AddRange([above - 1, here - 1, here, above - 1, here, above]);
            }
        return new(corners.ToArray(), Model.Smooth(corners.ToArray(), faces.ToArray()), uvs.ToArray(), faces.ToArray());
    }

    /// From 0 to 1. Two waves that do not agree: no two folds are alike.
    float Forward(float u) => 0.5f - 0.32f * MathF.Cos(MathF.Tau * Folds * u) - 0.18f * MathF.Cos(MathF.Tau * (Folds * 0.63f * u + 0.21f));
}
