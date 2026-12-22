using System.Numerics;

namespace CastleContainers.Charts;

/// <summary>For every pixel of a picture, how far the nearest line is, up to a limit.</summary>
sealed class Field
{
    readonly int width, height;
    readonly float reach;
    readonly float[] distances;

    /// <param name="reach">Past this distance the line is not looked for: a large number stands there.</param>
    public Field(int width, int height, float reach)
    {
        (this.width, this.height, this.reach) = (width, height, reach);
        distances = Enumerable.Repeat(1e6f, width * height).ToArray();
    }

    public float this[int x, int y] => distances[y * width + x];

    /// <param name="line">In pixels.</param>
    public Field Add(IReadOnlyList<Vector2> line)
    {
        for (int i = 0; i + 1 < line.Count; i++) Add(line[i], line[i + 1]);
        return this;
    }

    void Add(Vector2 a, Vector2 b)
    {
        var (low, high) = (Vector2.Min(a, b) - new Vector2(reach), Vector2.Max(a, b) + new Vector2(reach));
        var along = b - a;
        float length = MathF.Max(along.LengthSquared(), 1e-6f);
        for (int y = Math.Max(0, (int)low.Y); y <= Math.Min(height - 1, (int)high.Y); y++)
            for (int x = Math.Max(0, (int)low.X); x <= Math.Min(width - 1, (int)high.X); x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float off = Vector2.Distance(p, a + Math.Clamp(Vector2.Dot(p - a, along) / length, 0, 1) * along);
                if (off <= reach && off < distances[y * width + x]) distances[y * width + x] = off;
            }
    }

    /// <summary>Distance from every pixel to the nearest one of a mask, however far: Felzenszwalb and Huttenlocher's transform.</summary>
    public static float[] ToMask(bool[] mask, int width, int height)
    {
        const float Far = 1e12f;
        var squares = mask.Select(m => m ? 0 : Far).ToArray();
        Parallel.For(0, width, x => Sweep(squares, x, width, height));
        Parallel.For(0, height, y => Sweep(squares, y * width, 1, width));
        return squares.Select(MathF.Sqrt).ToArray();
    }

    static void Sweep(float[] squares, int start, int step, int count)
    {
        var (values, hills, edges) = (new float[count], new int[count], new float[count + 1]);
        for (int i = 0; i < count; i++) values[i] = squares[start + i * step];
        int last = 0;
        (edges[0], edges[1]) = (float.NegativeInfinity, float.PositiveInfinity);
        for (int q = 1; q < count; q++)
        {
            float Meeting(int hill) => (float)(((double)values[q] + (double)q * q - values[hill] - (double)hill * hill) / (2.0 * (q - hill)));
            float meeting = Meeting(hills[last]);
            while (meeting <= edges[last]) meeting = Meeting(hills[--last]);
            hills[++last] = q;
            (edges[last], edges[last + 1]) = (meeting, float.PositiveInfinity);
        }
        for (int q = 0, hill = 0; q < count; q++)
        {
            while (edges[hill + 1] < q) hill++;
            squares[start + q * step] = (float)(q - hills[hill]) * (q - hills[hill]) + values[hills[hill]];
        }
    }
}
