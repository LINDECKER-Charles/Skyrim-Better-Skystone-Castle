using System.Numerics;

namespace CastleContainers;

/// <summary>What a lightened model lost of its outline: fewer faces must not show from the few steps away they are made for. Counting them does not tell: a handle can
/// come apart from its head and keep its share.</summary>
sealed class Outline
{
    /// <summary>Part of its outline that a model may lose.</summary>
    public const float MostLost = .12f;

    /// Points of the drawing along the longest side of the model, and how far a point may move across it, and away from who looks, before it counts as lost.
    const int Size = 160, Slack = 2, Sunk = 8, Side = Size + 2 * Slack + 1;

    readonly List<Vector3> whole = new(), left = new();

    /// <param name="before">Three points each, like <paramref name="after"/>.</param>
    public void Add(IReadOnlyList<Vector3> points, IReadOnlyList<int> before, IReadOnlyList<int> after)
    {
        whole.AddRange(before.Select(i => points[i]));
        left.AddRange(after.Select(i => points[i]));
    }

    public void Check(string model, float detail)
    {
        float lost = Lost();
        if (lost > MostLost)
            throw new InvalidOperationException($"{model} loses {lost * 100:0} % of its outline at \"detail\" {detail}: it comes apart or changes shape. Keep more of its faces, or take a simpler model");
    }

    /// <summary>The largest part of the drawing of the whole model that the lightened one leaves empty, or lets see through to what is behind, from each of the six
    /// sides.</summary>
    public float Lost()
    {
        if (whole.Count == 0) return 0;
        var low = whole.Aggregate(Vector3.Min);
        var size = whole.Aggregate(Vector3.Max) - low;
        float longest = Math.Max(size.X, Math.Max(size.Y, size.Z));
        if (longest == 0) return 0;
        return new[] { (0, 1, 2), (0, 2, 1), (1, 2, 0) }.SelectMany(axes => new[] { 1, -1 }.Select(side => (axes, side))).Max(from =>
        {
            var ((across, up, depth), side) = from;
            Vector3 On(Vector3 point)
            {
                var at = (point - low) * (Size / longest);
                return new(at[across] + Slack, at[up] + Slack, side * at[depth]);
            }
            var (before, after) = (Drawn(whole, On, 0), Drawn(left, On, Slack));
            int all = before.Count(d => d < float.MaxValue);
            // Seen along its edge, a flat model is a line.
            return all < 2 * Size ? 0 : (float)Enumerable.Range(0, before.Length).Count(i => before[i] < float.MaxValue && after[i] > before[i] + Sunk) / all;
        });
    }

    /// <summary>How far the nearest face is at each point of the drawing, nothing being the farthest.</summary>
    /// <param name="grown">Points added around each one drawn.</param>
    static float[] Drawn(IReadOnlyList<Vector3> faces, Func<Vector3, Vector3> on, int grown)
    {
        var drawn = new float[Side * Side];
        Array.Fill(drawn, float.MaxValue);
        for (int f = 0; f + 2 < faces.Count; f += 3)
        {
            var (a, b, c) = (on(faces[f]), on(faces[f + 1]), on(faces[f + 2]));
            // A face thinner than a point still shows its corners.
            foreach (var corner in new[] { a, b, c }) Mark((int)MathF.Round(corner.X), (int)MathF.Round(corner.Y), corner.Z);
            float turn = Cross(a, b, c);
            if (turn == 0) continue;
            var (low, high) = (Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
            for (int y = (int)MathF.Ceiling(low.Y); y <= high.Y; y++)
                for (int x = (int)MathF.Ceiling(low.X); x <= high.X; x++)
                {
                    var p = new Vector3(x, y, 0);
                    float ofA = Cross(b, c, p) / turn, ofB = Cross(c, a, p) / turn, ofC = Cross(a, b, p) / turn;
                    if (ofA >= 0 && ofB >= 0 && ofC >= 0) Mark(x, y, ofA * a.Z + ofB * b.Z + ofC * c.Z);
                }
        }
        return drawn;

        void Mark(int x, int y, float far)
        {
            for (int v = Math.Max(0, y - grown); v <= Math.Min(Side - 1, y + grown); v++)
                for (int u = Math.Max(0, x - grown); u <= Math.Min(Side - 1, x + grown); u++) drawn[v * Side + u] = Math.Min(drawn[v * Side + u], far);
        }
    }

    /// Twice the surface of a triangle of the drawing, below zero when it turns the other way.
    static float Cross(Vector3 a, Vector3 b, Vector3 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
}
