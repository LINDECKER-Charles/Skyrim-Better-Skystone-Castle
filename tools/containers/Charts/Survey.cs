using System.Numerics;

namespace CastleContainers.Charts;

/// <summary>The chart laid over the land of the game: for each pixel, the height of the land, the hold it is in and how far the borders are.</summary>
sealed class Survey
{
    /// Distance between two corners of the relief, in units of the map: about sixty thousand triangles for the floor of the room.
    const float Spacing = 11;

    /// The relief rises from the floor over this distance past the frontier.
    const float Slope = 44;

    public Chart Chart { get; }
    public int Width { get; }
    public int Height { get; }

    /// Pixels per unit of the map.
    public float Density { get; }

    readonly float[] land;
    readonly int[] holds;
    readonly float[] toProvince, toOutside, toWater, toLand;
    readonly float[,] ground;

    /// <param name="width">Of the picture, in pixels.</param>
    public Survey(Chart chart, Land world, int width)
    {
        (Chart, Width, Density) = (chart, width, width / chart.Floor[0]);
        Height = (int)MathF.Round(chart.Floor[1] * Density / 32) * 32;
        land = new float[Width * Height];
        Parallel.For(0, Height, y =>
        {
            for (int x = 0; x < Width; x++)
            {
                var at = OnMap(new(x + 0.5f, y + 0.5f));
                land[y * Width + x] = world.Height(chart.Centre[0] + at.X * chart.Scale, chart.Centre[1] + at.Y * chart.Scale) ?? chart.Sea - 2000;
            }
        });
        holds = Holds();
        toProvince = Distance(i => holds[i] >= 0);
        toOutside = Distance(i => holds[i] < 0);
        toWater = Distance(i => land[i] <= chart.Sea);
        toLand = Distance(i => land[i] > chart.Sea && toProvince[i] < 90);
        ground = Ground();
    }

    float[] Distance(Func<int, bool> isIn) => Field.ToMask(Enumerable.Range(0, Width * Height).Select(isIn).ToArray(), Width, Height).Select(d => d / Density).ToArray();

    public Vector2 OnMap(Vector2 pixel) => new(pixel.X / Density - Chart.Floor[0] / 2, Chart.Floor[1] / 2 - pixel.Y / Density);

    public Vector2 ToPixel(Vector2 onMap) => new((onMap.X + Chart.Floor[0] / 2) * Density, (Chart.Floor[1] / 2 - onMap.Y) * Density);

    /// <summary>Place on the picture, from 0 to 1.</summary>
    public Vector2 OnPicture(Vector2 onMap) => new(onMap.X / Chart.Floor[0] + 0.5f, 0.5f - onMap.Y / Chart.Floor[1]);

    /// <summary>Height of the land in the world.</summary>
    public float Land(int x, int y) => land[Math.Clamp(y, 0, Height - 1) * Width + Math.Clamp(x, 0, Width - 1)];

    /// <summary>Number of the hold, -1 outside the province.</summary>
    public int Hold(int x, int y) => holds[y * Width + x];

    /// <summary>Distances in units of the map: to the province, to what is outside, to the nearest water and to the nearest land of the province or off its coast.</summary>
    public (float Province, float Outside, float Water, float Land) Distances(int x, int y) => (toProvince[y * Width + x], toOutside[y * Width + x], toWater[y * Width + x], toLand[y * Width + x]);

    /// <summary>Lines that only one hold follows: the frontier and the coast.</summary>
    public IEnumerable<string> OuterLines => LinesUsed(1);

    /// <summary>Lines between two holds.</summary>
    public IEnumerable<string> InnerLines => LinesUsed(2);

    IEnumerable<string> LinesUsed(int times) => Chart.Holds.SelectMany(h => h.Outline).GroupBy(l => l.TrimStart('-')).Where(g => g.Count() == times).Select(g => g.Key);

    int[] Holds()
    {
        var found = Enumerable.Repeat(-1, Width * Height).ToArray();
        for (int hold = 0; hold < Chart.Holds.Count; hold++)
        {
            var outline = Chart.Outline(Chart.Holds[hold]).Select(ToPixel).ToList();
            for (int y = 0; y < Height; y++)
            {
                var crossings = new List<float>();
                for (int i = 0; i < outline.Count; i++)
                {
                    var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
                    if (a.Y > y + 0.5f != b.Y > y + 0.5f) crossings.Add(a.X + (y + 0.5f - a.Y) / (b.Y - a.Y) * (b.X - a.X));
                }
                crossings.Sort();
                for (int i = 0; i + 1 < crossings.Count; i += 2)
                    for (int x = Math.Max(0, (int)MathF.Ceiling(crossings[i] - 0.5f)); x < Width && x + 0.5f < crossings[i + 1]; x++) found[y * Width + x] = hold;
            }
        }
        return found;
    }

    // ---- The relief

    public int Columns => (int)MathF.Ceiling(Chart.Floor[0] / Spacing) + 1;
    public int Rows => (int)MathF.Ceiling(Chart.Floor[1] / Spacing) + 1;

    /// <summary>A corner of the relief, from the south west.</summary>
    public Vector3 Corner(int column, int row)
    {
        var at = new Vector2(Chart.Floor[0] * ((float)column / (Columns - 1) - 0.5f), Chart.Floor[1] * ((float)row / (Rows - 1) - 0.5f));
        return new(at, ground[column, row]);
    }

    float[,] Ground()
    {
        var heights = new float[Columns, Rows];
        int around = (int)(Spacing * Density / 2);
        Parallel.For(0, Rows, row =>
        {
            for (int column = 0; column < Columns; column++)
            {
                var pixel = ToPixel(new(Chart.Floor[0] * ((float)column / (Columns - 1) - 0.5f), Chart.Floor[1] * ((float)row / (Rows - 1) - 0.5f)));
                var (sum, count) = (0f, 0);
                for (int y = (int)pixel.Y - around; y <= (int)pixel.Y + around; y += 2)
                    for (int x = (int)pixel.X - around; x <= (int)pixel.X + around; x += 2)
                    {
                        if (x < 0 || y < 0 || x >= Width || y >= Height) continue;
                        float height = MathF.Max(0, Land(x, y) - Chart.Sea) / Chart.Scale * Chart.Heights;
                        sum += height * Smooth(toOutside[y * Width + x] / Slope);
                        count++;
                    }
                heights[column, row] = count == 0 ? 0 : sum / count;
            }
        });
        return heights;
    }

    /// <summary>Height of the relief above its foot.</summary>
    public float Ground(Vector2 onMap)
    {
        float u = Math.Clamp((onMap.X / Chart.Floor[0] + 0.5f) * (Columns - 1), 0, Columns - 1.001f), v = Math.Clamp((onMap.Y / Chart.Floor[1] + 0.5f) * (Rows - 1), 0, Rows - 1.001f);
        var (column, row) = ((int)u, (int)v);
        return float.Lerp(float.Lerp(ground[column, row], ground[column + 1, row], u - column), float.Lerp(ground[column, row + 1], ground[column + 1, row + 1], u - column), v - row);
    }

    /// <summary>From 0 to 1 without a kink at either end.</summary>
    public static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
