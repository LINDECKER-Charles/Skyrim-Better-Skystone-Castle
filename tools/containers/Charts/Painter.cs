using System.Numerics;

namespace CastleContainers.Charts;

/// <summary>Paints the pictures of the observatory: the map, the sky chart, the zones of the holds, the deep sky, the names and the lights.</summary>
sealed class Painter
{
    static readonly Vector3 Gold = Rgb(255, 200, 104), Ice = Rgb(96, 206, 240), Night = Rgb(3, 5, 15);

    readonly Chart chart;
    readonly Survey survey;

    public Painter(Survey survey) => (chart, this.survey) = (survey.Chart, survey);

    static Vector3 Rgb(float r, float g, float b) => new Vector3(r, g, b) / 255;

    // ---- The map on the floor

    /// <summary>The relief seen from above, lit from the north west, with the coast, the borders and the names, fading into a night full of stars.</summary>
    public Canvas Map()
    {
        float density = survey.Density;
        var borders = Lines(survey.InnerLines, 16);
        var frontier = Lines(survey.OuterLines, 16);
        var names = new Field(survey.Width, survey.Height, 8 * density);
        foreach (var hold in chart.Holds) Title(names, hold, 40, 1.35f);
        var frame = Frame(out var rose);
        var night = new Night(77, 2.6f);
        return new Canvas(survey.Width, survey.Height).Paint((x, y) =>
        {
            var (province, outside, water, land) = survey.Distances(x, y);
            float height = survey.Land(x, y);
            int hold = survey.Hold(x, y);
            bool isLand = height > chart.Sea;
            float fading = Survey.Smooth(1 - province / 85);

            var colour = Night + (night.Stars(x, y) * 0.95f + Graticule(x, y)) * (1 - fading);
            if (isLand)
            {
                var ground = Slope(x, y, height);
                // The rim of the relief falls to the floor: its light dies with it.
                if (hold >= 0) colour = Vector3.Lerp(ground, chart.Holds[hold].Light * Luma(ground) * 1.4f, 0.24f) * (0.22f + 0.78f * Survey.Smooth(outside / 40));
                else colour += ground * 0.30f * fading;
                colour += Ice * 0.30f * MathF.Exp(-water / 2.2f) * fading;
            }
            else
            {
                float waves = new[] { 8f, 18, 31, 47, 66 }.Sum(d => 0.20f * (1 - d / 80) * Line(land - d, 0.7f));
                colour += (Rgb(7, 26, 56) * 0.9f + Ice * (0.62f * MathF.Exp(-land / 5) + waves)) * fading;
            }

            float gold = 0.95f * Line(borders[x, y] / density, 1.5f) + 0.30f * MathF.Exp(-borders[x, y] / density / 5);
            if (isLand && water > 4) gold += 0.95f * Line(frontier[x, y] / density, 1.9f) + 0.35f * MathF.Exp(-frontier[x, y] / density / 6);
            gold += 0.85f * Line(frame[x, y] / density, 0.8f) + 0.85f * Line(rose[x, y] / density, 0.9f);
            float name = names[x, y] / density;
            colour = Vector3.Lerp(colour, Rgb(2, 6, 14), 0.45f * Survey.Smooth(1 - (name - 2) / 5));
            return colour + Gold * gold + Rgb(255, 238, 206) * 0.88f * Line(name, 2.0f);
        });
    }

    /// The lines of a navigator, over what is not Skyrim.
    Vector3 Graticule(int x, int y)
    {
        const float Spacing = 96;
        var at = survey.OnMap(new(x + 0.5f, y + 0.5f)) / Spacing;
        float Off(float value) => MathF.Abs(value - MathF.Round(value)) * Spacing;
        return Ice * 0.13f * MathF.Max(Line(Off(at.X), 0.7f), Line(Off(at.Y), 0.7f));
    }

    /// The land by its height, its slopes and lines of equal height.
    Vector3 Slope(int x, int y, float height)
    {
        const int Reach = 2;
        float run = 2 * Reach / survey.Density * chart.Scale;
        var slope = new Vector2(survey.Land(x + Reach, y) - survey.Land(x - Reach, y), survey.Land(x, y - Reach) - survey.Land(x, y + Reach)) / run;
        var normal = Vector3.Normalize(new Vector3(-slope * 1.5f, 1));
        float shade = MathF.Max(0.16f, Vector3.Dot(normal, Vector3.Normalize(new Vector3(-0.62f, 0.62f, 0.62f))) * 1.55f);
        float up = Math.Clamp((height - chart.Sea) / 40000, 0, 1);
        var ramp = Ramp(up, Rgb(16, 52, 84), Rgb(30, 90, 118), Rgb(78, 142, 166), Rgb(168, 206, 222), Rgb(244, 250, 255));
        const float Interval = 2600;
        float steep = MathF.Max(slope.Length(), 0.02f), level = height / Interval;
        float contour = MathF.Abs(level - MathF.Round(level)) * Interval / steep / chart.Scale;
        return ramp * shade * 0.74f + Ice * 0.13f * Line(contour, 0.45f) * Survey.Smooth(1.4f - steep);
    }

    static Vector3 Ramp(float at, params Vector3[] colours)
    {
        float place = MathF.Pow(at, 0.8f) * (colours.Length - 1);
        int from = Math.Min((int)place, colours.Length - 2);
        return Vector3.Lerp(colours[from], colours[from + 1], place - from);
    }

    /// A ruled frame around the map, and a compass rose in its south west corner.
    Field Frame(out Field rose)
    {
        float density = survey.Density;
        var frame = new Field(survey.Width, survey.Height, 4 * density);
        var half = new Vector2(chart.Floor[0], chart.Floor[1]) / 2;
        foreach (float inset in new[] { 14f, 26f })
        {
            var (x, y) = (half.X - inset, half.Y - inset);
            frame.Add(new[] { new Vector2(-x, -y), new(x, -y), new(x, y), new(-x, y), new(-x, -y) }.Select(survey.ToPixel).ToList());
        }
        const float Tick = 48;
        for (float x = Tick / 2; x < half.X - 26; x += Tick)
            foreach (int side in new[] { -1, 1 })
                foreach (int end in new[] { -1, 1 }) frame.Add([survey.ToPixel(new(side * x, end * (half.Y - 14))), survey.ToPixel(new(side * x, end * (half.Y - 26)))]);
        for (float y = Tick / 2; y < half.Y - 26; y += Tick)
            foreach (int side in new[] { -1, 1 })
                foreach (int end in new[] { -1, 1 }) frame.Add([survey.ToPixel(new(end * (half.X - 14), side * y)), survey.ToPixel(new(end * (half.X - 26), side * y))]);

        rose = new Field(survey.Width, survey.Height, 5 * density);
        var middle = new Vector2(-half.X + 200, -half.Y + 190);
        List<Vector2> Ring(float radius) => Enumerable.Range(0, 65).Select(i => survey.ToPixel(middle + radius * Around(i * 360f / 64))).ToList();
        foreach (float radius in new[] { 20f, 78, 86 }) rose.Add(Ring(radius));
        for (int point = 0; point < 16; point++)
        {
            float angle = point * 22.5f, reach = point % 4 == 0 ? 122 : point % 2 == 0 ? 78 : 50;
            Vector2 left = middle + 20 * Around(angle - 11), right = middle + 20 * Around(angle + 11), tip = middle + reach * Around(angle);
            rose.Add([survey.ToPixel(left), survey.ToPixel(tip), survey.ToPixel(right)]);
            if (point % 2 == 0) rose.Add([survey.ToPixel(middle), survey.ToPixel(tip)]);
        }
        foreach (var stroke in Lettering.Write("N", 26).Strokes) rose.Add(stroke.Select(p => survey.ToPixel(middle + new Vector2(0, 142) + p)).ToList());
        return frame;
    }

    static Vector2 Around(float degrees) => new(MathF.Sin(degrees * MathF.PI / 180), MathF.Cos(degrees * MathF.PI / 180));

    Field Lines(IEnumerable<string> names, float reach)
    {
        var field = new Field(survey.Width, survey.Height, reach * survey.Density);
        foreach (string name in names) field.Add(chart.Line(name).Select(survey.ToPixel).ToList());
        return field;
    }

    /// <param name="stretch">How much taller the letters are made: a floor is seen at a grazing angle, as the signs painted on a road.</param>
    void Title(Field field, Hold hold, float height, float stretch)
    {
        foreach (var stroke in Lettering.Write(hold.Title, height).Strokes)
            field.Add(stroke.Select(p => survey.ToPixel(chart.OnMap(hold.TitleAt) + new Vector2(p.X, p.Y * stretch))).ToList());
    }

    // ---- The chart in the sky

    /// <summary>What shows of every hold, known or not: the coast, the borders and a haze, to be added to the stars behind.</summary>
    public Canvas Sky()
    {
        float density = survey.Density;
        var borders = Lines(survey.InnerLines, 24);
        var frontier = Lines(survey.OuterLines, 24);
        return new Canvas(survey.Width, survey.Height).Paint((x, y) =>
        {
            var (province, outside, water, land) = survey.Distances(x, y);
            bool isLand = survey.Land(x, y) > chart.Sea;
            float line = MathF.Min(borders[x, y], frontier[x, y]) / density;
            float light = 0.34f * Line(line, 1.5f) + 0.12f * MathF.Exp(-line / 7);
            var colour = Rgb(150, 190, 255) * light;
            if (survey.Hold(x, y) >= 0) colour += Rgb(26, 44, 92) * (isLand ? 0.42f : 0.20f);
            if (isLand && province < 30) colour += Rgb(110, 170, 230) * 0.20f * MathF.Exp(-water / 2) * Survey.Smooth(1 - province / 30);
            return colour;
        });
    }

    /// <summary>The zone of every hold in white, to be tinted by each: a bright outline that fades inwards, and the shape of its land.</summary>
    public Canvas Zones()
    {
        float density = survey.Density;
        var edges = Lines(survey.InnerLines.Concat(survey.OuterLines), 90);
        return new Canvas(survey.Width, survey.Height).Paint((x, y) =>
        {
            if (survey.Hold(x, y) < 0 && survey.Distances(x, y).Province > 3) return Vector3.Zero;
            float edge = edges[x, y] / density;
            float height = survey.Land(x, y);
            float land = height > chart.Sea ? 0.10f + 0.16f * Math.Clamp((height - chart.Sea) / 40000, 0, 1) : 0.03f;
            return Vector3.One * MathF.Min(1, 0.80f * Line(edge - 1.8f, 1.6f) + 0.30f * MathF.Exp(-edge / 9) + 0.16f * MathF.Exp(-edge / 34) + land);
        });
    }

    // ---- The deep sky

    /// <summary>A dome of night seen from below, its zenith in the middle: clouds of light along a great band, and dust.</summary>
    public static Canvas Nebula(int size)
    {
        var noise = new Noise(4217);
        return new Canvas(size, size).Paint((x, y) =>
        {
            var at = new Vector2(x + 0.5f, y + 0.5f) / size * 2 - Vector2.One;
            float cloud = noise.Cloud(at * 2.1f + new Vector2(5, 3), 6), wisps = noise.Cloud(at * 5.3f + new Vector2(cloud * 1.6f, 9), 5), dust = noise.Cloud(at * 3.4f + new Vector2(11, cloud * 2), 6);
            // From the south west to the north east, a little to the side of the zenith.
            float across = Vector2.Dot(at, Vector2.Normalize(new Vector2(0.55f, 0.83f))) + 0.12f + 0.30f * (cloud - 0.5f);
            float band = MathF.Exp(-across * across / 0.055f);
            var colour = Rgb(4, 6, 20) + Rgb(10, 20, 62) * cloud * 0.9f;
            colour += Rgb(46, 66, 158) * band * Rise(wisps, 0.30f, 0.85f) * 0.85f;
            colour += Rgb(126, 74, 176) * band * Rise(dust, 0.48f, 0.88f) * 0.75f;
            colour += Rgb(22, 122, 138) * Rise(noise.Cloud(at * 2.6f + new Vector2(31, 17), 5), 0.56f, 0.92f) * 0.55f;
            colour += Rgb(255, 212, 180) * MathF.Pow(band, 3) * Rise(wisps, 0.52f, 0.95f) * 0.42f;
            // Black at the horizon: from inside the room it only shows through the joints of the walls.
            float fromZenith = at.Length() * Models.DomeEnd;
            return Survey.Smooth((88 - fromZenith) / 12) * colour * (1 - 0.72f * band * Rise(noise.Cloud(at * 6.5f + new Vector2(2, 40), 6), 0.50f, 0.74f));
        });
    }

    static float Rise(float value, float from, float to) => Survey.Smooth((value - from) / (to - from));

    // ---- Names

    public const int NameColumns = 2, NameWidth = 1024, NameHeight = 128;

    /// How tall the first letters are in their row, in pixels.
    public const float NameLetters = 74;

    /// <summary>One name per place of the picture, white with a halo.</summary>
    public static Canvas Names(IReadOnlyList<string> names)
    {
        int rows = (names.Count + NameColumns - 1) / NameColumns;
        var field = new Field(NameColumns * NameWidth, rows * NameHeight, 40);
        for (int i = 0; i < names.Count; i++)
        {
            var middle = new Vector2((i % NameColumns + 0.5f) * NameWidth, (i / NameColumns + 0.5f) * NameHeight);
            var (strokes, width) = Lettering.Write(names[i], NameLetters);
            if (width > NameWidth - 60) throw new InvalidOperationException($"{names[i]} is too long for its place");
            foreach (var stroke in strokes) field.Add(stroke.Select(p => middle + new Vector2(p.X, -p.Y)).ToList());
        }
        return new Canvas(NameColumns * NameWidth, rows * NameHeight).Paint((x, y) =>
        {
            // The halo ends before the next row.
            float edge = Survey.Smooth(MathF.Min(y % NameHeight, NameHeight - 1 - y % NameHeight) / 14f);
            return Vector3.One * (Line(field[x, y], 4.6f) + 0.30f * MathF.Exp(-field[x, y] / 6) * edge);
        });
    }

    // ---- Lights

    /// Places of the lights in their picture, a little inside so that the smaller copies do not mix them.
    public static readonly Region Star = Cell(0, 0, 2), Halo = Cell(2, 0, 2), Ring = Cell(0, 2, 2), Beam = Cell(2, 2, 1), Thread = Cell(3, 2, 1), Plain = new(0.80f, 0.80f, 0.95f, 0.95f);

    static Region Cell(int column, int row, int size)
    {
        const float Quarter = 0.25f, Inside = 0.008f;
        return new(column * Quarter + Inside, row * Quarter + Inside, (column + size) * Quarter - Inside, (row + size) * Quarter - Inside);
    }

    /// <summary>A star with four rays, a halo, a ring, two profiles of bands and plain white.</summary>
    public static Canvas Lights() => new Canvas(1024, 1024).Paint((x, y) =>
    {
        var at = new Vector2(x + 0.5f, y + 0.5f) / 1024;
        Vector2 In(Region r) => new((at.X - r.Left) / (r.Right - r.Left) * 2 - 1, (at.Y - r.Top) / (r.Bottom - r.Top) * 2 - 1);
        static float Fade(float edge) => Survey.Smooth((1 - edge) / 0.25f);
        float light = 0;
        if (at.X < 0.5f && at.Y < 0.5f)
        {
            var p = In(Star);
            float off = p.Length();
            float Ray(Vector2 q) => MathF.Exp(-MathF.Abs(q.Y) / (0.012f + 0.030f * MathF.Max(0, 1 - MathF.Abs(q.X)))) * MathF.Pow(MathF.Max(0, 1 - MathF.Abs(q.X)), 2.2f);
            var turned = new Vector2(p.X + p.Y, p.X - p.Y) * 0.7071f;
            light = (MathF.Exp(-off * off / 0.0062f) + 0.34f * MathF.Exp(-off / 0.13f) + 0.75f * (Ray(p) + Ray(new(p.Y, p.X))) + 0.20f * (Ray(turned * 1.9f) + Ray(new Vector2(turned.Y, turned.X) * 1.9f))) * Fade(off);
        }
        else if (at.Y < 0.5f)
        {
            float off = In(Halo).Length();
            light = MathF.Exp(-off * off / 0.10f) * Fade(off);
        }
        else if (at.X < 0.5f)
        {
            float off = In(Ring).Length();
            light = (0.9f * Line((off - 0.80f) * 60, 1) + 0.55f * Line((off - 0.66f) * 60, 0.5f) + 0.28f * MathF.Exp(-MathF.Abs(off - 0.80f) / 0.06f)) * Fade(off);
        }
        else if (at.Y < 0.75f)
        {
            float off = MathF.Abs(In(at.X < 0.75f ? Beam : Thread).Y);
            light = at.X < 0.75f ? (0.55f * MathF.Exp(-off * off / 0.10f) + 0.45f * MathF.Exp(-off * off / 0.006f)) * Fade(off) : (MathF.Exp(-off * off / 0.030f) + 0.22f * MathF.Exp(-off / 0.3f)) * Fade(off);
        }
        else if (at.X > 0.77f && at.Y > 0.77f) light = 1;
        return Vector3.One * MathF.Min(light, 1);
    });

    /// A line of light: 1 within its width, soft on its sides.
    static float Line(float distance, float width) => Survey.Smooth(1 - (MathF.Abs(distance) - width * 0.5f) / (width * 0.9f));

    static float Luma(Vector3 colour) => Vector3.Dot(colour, new(0.3f, 0.55f, 0.15f));
}

/// <summary>Small stars painted in a picture, always the same ones.</summary>
/// <param name="room">Pixels for one star, on average, in thousands.</param>
sealed class Night(int seed, float room)
{
    readonly int cell = (int)MathF.Sqrt(room * 1000);

    public Vector3 Stars(int x, int y)
    {
        var random = new Random(HashCode(x / cell, y / cell));
        var at = new Vector2(random.NextSingle() * 0.8f + 0.1f, random.NextSingle() * 0.8f + 0.1f) * cell;
        float size = 0.8f + 2.2f * MathF.Pow(random.NextSingle(), 5);
        float off = Vector2.Distance(at, new(x % cell + 0.5f, y % cell + 0.5f)) / size;
        return Vector3.Lerp(new(0.62f, 0.75f, 1), new(1, 0.86f, 0.70f), random.NextSingle()) * MathF.Exp(-off * off) * (0.35f + 0.65f * random.NextSingle());
    }

    /// Not System.HashCode: it changes from one run to the next, and the picture with it.
    int HashCode(int x, int y) => unchecked((x * 73856093 ^ y * 19349663 ^ seed * 83492791) & int.MaxValue);
}

/// <summary>Clouds: smooth noise added up at smaller and smaller sizes.</summary>
sealed class Noise
{
    const int Size = 256;
    readonly float[] values;

    public Noise(int seed)
    {
        var random = new Random(seed);
        values = Enumerable.Range(0, Size * Size).Select(_ => random.NextSingle()).ToArray();
    }

    /// <returns>From 0 to 1, about 0.5 on average.</returns>
    public float Cloud(Vector2 at, int octaves)
    {
        var (sum, weight, total) = (0f, 1f, 0f);
        for (int i = 0; i < octaves; i++)
        {
            sum += weight * Smooth(at);
            total += weight;
            (weight, at) = (weight * 0.52f, at * 2.03f + new Vector2(17.3f, 9.1f));
        }
        return Math.Clamp((sum / total - 0.5f) * 1.7f + 0.5f, 0, 1);
    }

    float Smooth(Vector2 at)
    {
        var (x, y) = ((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y));
        var (u, v) = (Survey.Smooth(at.X - x), Survey.Smooth(at.Y - y));
        float At(int dx, int dy) => values[(y + dy & Size - 1) * Size + (x + dx & Size - 1)];
        return float.Lerp(float.Lerp(At(0, 0), At(1, 0), u), float.Lerp(At(0, 1), At(1, 1), u), v);
    }
}
