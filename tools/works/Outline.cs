namespace CastleWorks;

/// <summary>A convex polygon seen from above, its corners clockwise.</summary>
sealed class Outline(float[][] corners)
{
    public IReadOnlyList<(float X, float Y)> Corners { get; } = corners.Select(c => (c[0], c[1])).ToList();

    public ((float X, float Y) A, (float X, float Y) B) Side(int side) => (Corners[side], Corners[(side + 1) % Corners.Count]);

    public float Length(int side)
    {
        var (a, b) = Side(side);
        return MathF.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
    }

    /// <summary>Of length 1.</summary>
    public (float X, float Y) Outward(int side)
    {
        var (a, b) = Side(side);
        float length = Length(side);
        return ((a.Y - b.Y) / length, (b.X - a.X) / length);
    }

    /// <summary>How far a point is inside, below 0 outside.</summary>
    public float Depth(float x, float y) => Enumerable.Range(0, Corners.Count).Min(side => -Beyond(side, (x, y)));

    public bool IsConvex => Enumerable.Range(0, Corners.Count).All(side => Corners.All(c => Beyond(side, c) < 0.5f));

    /// <summary>The five numbers by which a script tells whether a thing lies in it: enough for a rectangle, and for an octagon whose corners are cut at 45 degrees.</summary>
    /// <param name="Sum">The most that the distances from the middle, one along each axis, add up to.</param>
    public readonly record struct Place(float X, float Y, float HalfX, float HalfY, float Sum)
    {
        public bool Holds(float x, float y) => MathF.Abs(x - X) <= HalfX && MathF.Abs(y - Y) <= HalfY && MathF.Abs(x - X) + MathF.Abs(y - Y) <= Sum;
    }

    /// <inheritdoc cref="Place"/>
    public Place Where
    {
        get
        {
            var (west, east, south, north) = (Corners.Min(c => c.X), Corners.Max(c => c.X), Corners.Min(c => c.Y), Corners.Max(c => c.Y));
            var (x, y) = ((west + east) / 2, (south + north) / 2);
            return new(x, y, (east - west) / 2, (north - south) / 2, Corners.Max(c => MathF.Abs(c.X - x) + MathF.Abs(c.Y - y)));
        }
    }

    /// <summary>Pushes each side out.</summary>
    public Outline Grown(Func<int, float> by)
    {
        int count = Corners.Count;
        var corners = new float[count][];
        for (int i = 0; i < count; i++)
        {
            int before = (i + count - 1) % count;
            var ((ax, ay), (bx, by2)) = (Outward(before), Outward(i));
            float a = ax * Corners[i].X + ay * Corners[i].Y + by(before), b = bx * Corners[i].X + by2 * Corners[i].Y + by(i), area = ax * by2 - ay * bx;
            corners[i] = [(a * by2 - b * ay) / area, (ax * b - bx * a) / area];
        }
        return new(corners);
    }

    /// <summary>How deep two outlines go into each other, 0 when some side of one keeps the other away.</summary>
    public float Overlap(Outline other) => MathF.Max(0, MathF.Min(Within(other), other.Within(this)));

    float Within(Outline other) => Enumerable.Range(0, Corners.Count).Min(side => -other.Corners.Min(c => Beyond(side, c)));

    float Beyond(int side, (float X, float Y) point)
    {
        var (x, y) = Outward(side);
        return (point.X - Corners[side].X) * x + (point.Y - Corners[side].Y) * y;
    }
}
