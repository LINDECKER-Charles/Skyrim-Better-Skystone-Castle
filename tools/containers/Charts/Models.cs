using System.Numerics;
using CastleScenery;

namespace CastleContainers.Charts;

/// <summary>A model made of light.</summary>
/// <param name="Boxes">What the crosshair meets, as two opposite corners each.</param>
/// <param name="StopsPeople">The boxes stop the player too. Otherwise people walk through them, as through the flowers of the game.</param>
sealed record LightModel(IReadOnlyList<LightShape> Shapes, IReadOnlyList<(Vector3 Low, Vector3 High)> Boxes = null, bool StopsPeople = true);

/// <summary>Models of the observatory. Those of the floor are in the frame of the map, those of the sky in the frame of the sky chart, seen
/// from its +Z side with the north on top: each is placed exactly where its chart is.</summary>
sealed class Models
{
    /// How far above the relief, or in front of the chart, the light of a hold is drawn.
    const float Lift = 2.5f;

    /// Height of a crystal above the land: three levels, so that two neighbours do not merge.
    static readonly float[] Levels = [52, 78, 104];

    /// Two Skyshards closer than this do not stand at the same level.
    const float Crowded = 75;

    /// Half of the box of a crystal that the crosshair meets.
    static readonly Vector3 Pick = new(13, 13, 18);

    /// Height above a landmark of the crystals that would stand inside it: between its roof and its name.
    const float OverLandmark = PlinthTop + Tall + 22;

    static readonly Vector3 Ice = new(0.42f, 0.66f, 1), Gold = new(1, 0.80f, 0.46f);

    readonly Chart chart;
    readonly Survey survey;
    readonly string textures;
    readonly IReadOnlyList<string> names;
    readonly Lazy<Vector3[][]> shards;

    /// <param name="textures">Folder of the pictures, from textures\.</param>
    public Models(Survey survey, string textures)
    {
        (chart, this.survey, this.textures) = (survey.Chart, survey, textures);
        names = NamesOf(chart);
        shards = new(Shards);
    }

    /// <summary>Every name to write, once: the holds, then their capitals.</summary>
    public static IReadOnlyList<string> NamesOf(Chart chart) => chart.Holds.Select(h => h.Title).Concat(chart.Holds.Select(h => h.Capital.Name)).Distinct().ToList();

    string Picture(string name) => $@"{textures}\{name}.dds";

    LightShape Lights(string name, float brightness = 1) => new(name, Picture("Lights"), true, true, brightness);

    // ---- The floor

    public LightModel Map()
    {
        var relief = new LightShape("Relief", Picture("SkyMap"), false, false, 1.15f);
        for (int row = 0; row < survey.Rows; row++)
            for (int column = 0; column < survey.Columns; column++)
            {
                var corner = survey.Corner(column, row);
                relief.Add(corner, survey.OnPicture(new(corner.X, corner.Y)), Vector3.One);
                if (row == 0 || column == 0) continue;
                int here = row * survey.Columns + column, below = here - survey.Columns;
                relief.AddTriangle(below - 1, below, here);
                relief.AddTriangle(below - 1, here, here - 1);
            }
        return new([relief]);
    }

    Vector3 OnGround(Vector2 at, float above = 0) => new(at, survey.Ground(at) + above);

    /// <summary>Where the crystal of each Skyshard floats, by hold.</summary>
    public IReadOnlyList<IReadOnlyList<Vector3>> ShardPlaces => shards.Value;

    /// <summary>Where the landmark of a hold stands.</summary>
    public Vector3 CapitalPlace(Hold hold) => OnGround(chart.OnMap(hold.Capital.At));

    Vector3[][] Shards()
    {
        var placed = new List<(Vector2 At, int Level)>();
        return chart.Holds.Select(h => h.Shards.Select(s =>
        {
            var at = chart.OnMap(s);
            // The level that is the furthest from the crystals already there.
            int level = Enumerable.Range(0, Levels.Length).MaxBy(l => placed.Where(p => p.Level == l).Select(p => MathF.Min(Crowded, Vector2.Distance(p.At, at))).DefaultIfEmpty(Crowded).Min());
            placed.Add((at, level));
            var landmark = chart.Holds.Select(CapitalPlace).Cast<Vector3?>().FirstOrDefault(c => MathF.Max(MathF.Abs(c.Value.X - at.X), MathF.Abs(c.Value.Y - at.Y)) < Wide / 2 + Pick.X);
            return landmark is { } under ? new(at, under.Z + OverLandmark) : OnGround(at, Levels[level]);
        }).ToArray()).ToArray();
    }

    /// <summary>The Skyshards that are not found: a dull splinter each, on a thread of light.</summary>
    public LightModel MissingOnGround()
    {
        var gems = new LightShape("Splinters", Picture("Lights"), false, false);
        var threads = Lights("Threads");
        foreach (var place in ShardPlaces.SelectMany(s => s))
        {
            AddGem(gems, place, 3.2f, 8, new(0.20f, 0.27f, 0.40f));
            AddThread(threads, place, Levels[^1] + 10, 2.2f, Ice * 0.16f);
        }
        return new([gems, threads]);
    }

    /// <summary>A Skyshard that is found, in the colour of its hold. Its middle is at the origin; its thread of light goes down through the map. The player
    /// points at it and walks through it.</summary>
    public LightModel Shard(Hold hold)
    {
        var gem = new LightShape("Gem", Picture("Lights"), false, false, 1.4f);
        AddGem(gem, Vector3.Zero, 5.5f, 15, Vector3.Lerp(hold.Light, Vector3.One, 0.35f));
        var glow = Lights("Glow");
        foreach (var side in new[] { Vector3.UnitX, Vector3.UnitY })
        {
            glow.AddSprite(Vector3.Zero, side * 24, Vector3.UnitZ * 24, Painter.Halo, hold.Light * 0.55f);
            glow.AddSprite(Vector3.Zero, side * 30, Vector3.UnitZ * 30, Painter.Star, hold.Light * 0.8f);
        }
        glow.AddSprite(Vector3.Zero, Vector3.UnitX * 24, Vector3.UnitY * 24, Painter.Halo, hold.Light * 0.45f);
        AddThread(glow, Vector3.Zero, Levels[^1] + 10, 4, hold.Light * 0.85f);
        return new([gem, glow], [(-Pick, Pick)], false);
    }

    /// <summary>The star that waits where the player lands, to bring them back: a larger crystal under a beam that shows it from afar. Its middle is at the origin.</summary>
    public LightModel WayBack()
    {
        const float Foot = 90, Beam = 1400;
        var light = Vector3.Lerp(Ice, Vector3.One, 0.25f);
        var gem = new LightShape("Gem", Picture("Lights"), false, false, 1.6f);
        AddGem(gem, Vector3.Zero, 9, 24, light);
        var glow = Lights("Glow", 1.2f);
        foreach (var side in new[] { Vector3.UnitX, Vector3.UnitY })
        {
            glow.AddSprite(Vector3.Zero, side * 46, Vector3.UnitZ * 46, Painter.Halo, Ice * 0.55f);
            glow.AddSprite(Vector3.Zero, side * 62, Vector3.UnitZ * 62, Painter.Star, light * 0.8f);
            glow.AddBand([new(0, 0, Beam), new(0, 0, Beam / 2), Vector3.Zero], _ => side * 14, Painter.Beam, i => Ice * (0.22f * i));
        }
        AddThread(glow, Vector3.Zero, Foot, 6, Ice * 0.8f);
        glow.AddSprite(new(0, 0, 2 - Foot), Vector3.UnitX * 44, Vector3.UnitY * 44, Painter.Ring, Ice * 0.8f);
        return new([gem, glow], [(new(-16, -16, -30), new(16, 16, 30))], false);
    }

    /// Six sides, two points, each face its own shade.
    static void AddGem(LightShape shape, Vector3 middle, float radius, float half, Vector3 colour)
    {
        var plain = (new Vector2(Painter.Plain.Left, Painter.Plain.Top) + new Vector2(Painter.Plain.Right, Painter.Plain.Bottom)) / 2;
        for (int side = 0; side < 6; side++)
        {
            Vector3 Edge(int i) => middle + new Vector3(radius * MathF.Cos(i * MathF.PI / 3), radius * MathF.Sin(i * MathF.PI / 3), half * 0.25f);
            foreach (int end in new[] { 1, -1 })
            {
                var corners = new[] { Edge(side), Edge(side + 1), middle + new Vector3(0, 0, end * half) };
                if (end < 0) (corners[0], corners[1]) = (corners[1], corners[0]);
                float shade = (side % 3) switch { 0 => 1, 1 => 0.72f, _ => 0.5f } * (end > 0 ? 1 : 0.7f);
                var ids = corners.Select(c => shape.Add(c, plain, colour * shade)).ToArray();
                shape.AddTriangle(ids[0], ids[1], ids[2]);
            }
        }
    }

    /// A vertical light under a crystal, dying away towards its foot.
    static void AddThread(LightShape shape, Vector3 top, float length, float width, Vector3 colour)
    {
        foreach (var side in new[] { Vector3.UnitX, Vector3.UnitY })
            shape.AddBand([top, top - length * 0.5f * Vector3.UnitZ, top - length * Vector3.UnitZ], _ => side * width, Painter.Thread, i => colour * (1 - 0.38f * i));
    }

    /// <summary>The light of a hold on the map: its outline over the hills, a ring around its capital, and the beam that rises from there to its place in the sky.</summary>
    public LightModel OnGround(Hold hold, bool isWhole)
    {
        var light = Lights("Light", isWhole ? 1.3f : 1);
        var outline = Evenly(chart.Outline(hold), 9);
        float turn = Area(outline) > 0 ? 1 : -1;
        Vector2 Inwards(int i) => turn * Vector2.Normalize(Left(outline[(i + 1) % outline.Count] - outline[(i + outline.Count - 1) % outline.Count]));
        var (inset, half) = isWhole ? (16f, 26f) : (5f, 9f);
        var line = Enumerable.Range(0, outline.Count + 1).Select(i => i % outline.Count).ToList();
        light.AddBand(line.Select(i => OnGround(outline[i] + inset * Inwards(i), Lift)).ToList(), i => new Vector3(half * Inwards(line[i]), 0), isWhole ? Painter.Beam : Painter.Thread, _ => hold.Light * (isWhole ? 0.45f : 0.95f));

        var capital = CapitalPlace(hold) + PlinthTop * Vector3.UnitZ;
        light.AddSprite(capital + (isWhole ? 3 : 2) * Vector3.UnitZ, Vector3.UnitX * PlinthRadius * (isWhole ? 1.9f : 1.45f), Vector3.UnitY * PlinthRadius * (isWhole ? 1.9f : 1.45f), Painter.Ring, hold.Light);
        AddBeam(light, capital, chart.Sky.Place(chart.OnMap(hold.Capital.At)), isWhole ? 34 : 13, hold.Light * (isWhole ? 0.34f : 0.60f));
        return new([light]);
    }

    static void AddBeam(LightShape shape, Vector3 from, Vector3 to, float width, Vector3 colour)
    {
        const int Pieces = 16;
        var along = Vector3.Normalize(to - from);
        var line = Enumerable.Range(0, Pieces + 1).Select(i => Vector3.Lerp(from, to, (float)i / Pieces)).ToList();
        for (int plane = 0; plane < 3; plane++)
        {
            float angle = plane * MathF.PI / 3;
            var side = MathF.Cos(angle) * Vector3.UnitX + MathF.Sin(angle) * Vector3.Cross(along, Vector3.UnitX);
            // Strong at both ends, thin in between: the constellation behind it stays easy to read.
            shape.AddBand(line, i => side * width * (0.55f + 0.45f * MathF.Abs(2f * i / Pieces - 1)), Painter.Beam, i => colour * (0.30f + 0.70f * MathF.Pow(MathF.Abs(2f * i / Pieces - 1), 1.5f)));
        }
    }

    // ---- The landmarks

    const float PlinthRadius = 50, PlinthTop = 6, PlinthFoot = -50;

    /// Size of a landmark: as tall as this, unless it is too wide for its plinth.
    const float Tall = 94, Wide = 96;

    /// <summary>The capital of a hold, small and golden, on a round plinth with its name above, for the place where it stands on the map. It stops the player and the crosshair.</summary>
    public LightModel Capital(Hold hold, MeshReader meshes)
    {
        var shapes = new Dictionary<string, LightShape>();
        var faces = Miniature(hold.Capital, meshes);
        var (low, high) = Solid.Bounds(faces.SelectMany(f => f.Corners));
        float scale = MathF.Min(Tall / (high.Z - low.Z), Wide / MathF.Max(high.X - low.X, high.Y - low.Y));
        var middle = new Vector3((low.X + high.X) / 2, (low.Y + high.Y) / 2, low.Z);
        var sun = Vector3.Normalize(new Vector3(-0.55f, -0.75f, 0.60f));
        foreach (var (texture, hasHoles, corners, at) in faces)
        {
            if (!shapes.TryGetValue(texture, out var shape)) shapes[texture] = shape = new($"Capital {shapes.Count}", texture, false, true, 2.8f, (byte)(hasHoles ? 110 : 0));
            var normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]);
            float light = normal.Length() < 1e-9f ? 0 : Vector3.Dot(Vector3.Normalize(normal), sun);
            var ids = corners.Select((c, i) =>
            {
                float up = (c.Z - low.Z) / (high.Z - low.Z);
                float shade = (0.30f + 0.85f * MathF.Max(hasHoles ? MathF.Abs(light) : light, 0)) * (0.65f + 0.5f * up);
                return shape.Add((c - middle) * scale + PlinthTop * Vector3.UnitZ, at[i], Vector3.Min(Vector3.Lerp(Gold, Vector3.One, 0.25f) * shade, Vector3.One));
            }).ToArray();
            shape.AddTriangle(ids[0], ids[1], ids[2]);
        }

        float top = PlinthTop + (high.Z - low.Z) * scale;
        var (reachX, reachY) = ((high.X - low.X) / 2 * scale, (high.Y - low.Y) / 2 * scale);
        var ring = Lights("Ring");
        ring.AddSprite(new(0, 0, PlinthTop + 1), Vector3.UnitX * PlinthRadius, Vector3.UnitY * PlinthRadius, Painter.Ring, Gold * 0.85f);
        float name = MathF.Max(top + 8, hold.Capital.NameAt - CapitalPlace(hold).Z);
        AddThread(ring, new(0, 0, name), name - top * 0.8f, 1.6f, Gold * 0.5f);
        return new([.. shapes.Values, Plinth(), ring, Label(hold.Capital.Name, name, 1), Label(hold.Capital.Name, name, -1)],
            [(new(-PlinthRadius * 0.7f, -PlinthRadius * 0.7f, PlinthFoot), new(PlinthRadius * 0.7f, PlinthRadius * 0.7f, PlinthTop)), (new(-reachX, -reachY, PlinthTop), new(reachX, reachY, top))]);
    }

    static List<(string Texture, bool HasHoles, Vector3[] Corners, Vector2[] At)> Miniature(Capital capital, MeshReader meshes)
    {
        var faces = new List<(string, bool, Vector3[], Vector2[])>();
        foreach (var piece in capital.Model)
        {
            var part = new Part(piece.Mesh, null, [0, 0, piece.Turn]);
            var mesh = meshes[part.File];
            if (mesh.Parts.Count == 0) throw new InvalidOperationException($"{part.File} is not in the base game, or shows nothing");
            var turned = mesh.Parts.Where(p => !p.IsGlow).Select(p => (Part: p, Corners: p.Corners.Select(c => Vector3.Transform(c, part.Pose) * piece.Size).ToArray())).ToList();
            var (low, high) = Solid.Bounds(turned.SelectMany(t => t.Corners));
            // Around the first piece, on the same ground.
            var move = new Vector3((piece.At?[0] ?? 0) - (low.X + high.X) / 2, (piece.At?[1] ?? 0) - (low.Y + high.Y) / 2, -low.Z);
            foreach (var (shown, corners) in turned)
                for (int i = 0; i + 2 < corners.Length; i += 3)
                    faces.Add((shown.Texture, shown.HasHoles, corners[i..(i + 3)].Select(c => c + move).ToArray(), shown.TextureAt[i..(i + 3)]));
        }
        return faces;
    }

    LightShape Plinth()
    {
        const int Sides = 24;
        var shape = new LightShape("Plinth", Picture("Lights"), false, false);
        var plain = (new Vector2(Painter.Plain.Left, Painter.Plain.Top) + new Vector2(Painter.Plain.Right, Painter.Plain.Bottom)) / 2;
        Vector3 top = new(0.020f, 0.036f, 0.080f), rim = new(0.55f, 0.44f, 0.26f), foot = new(0.01f, 0.02f, 0.05f);
        Vector3 Edge(int i, float radius, float z) => new(radius * MathF.Cos(i * MathF.Tau / Sides), radius * MathF.Sin(i * MathF.Tau / Sides), z);
        int middle = shape.Add(new(0, 0, PlinthTop), plain, top);
        for (int i = 0; i < Sides; i++)
        {
            shape.AddTriangle(middle, shape.Add(Edge(i, PlinthRadius, PlinthTop), plain, top), shape.Add(Edge(i + 1, PlinthRadius, PlinthTop), plain, top));
            int a = shape.Add(Edge(i, PlinthRadius + 3, PlinthFoot), plain, foot), b = shape.Add(Edge(i + 1, PlinthRadius + 3, PlinthFoot), plain, foot);
            int c = shape.Add(Edge(i + 1, PlinthRadius, PlinthTop), plain, rim), d = shape.Add(Edge(i, PlinthRadius, PlinthTop), plain, rim);
            shape.AddTriangle(a, b, c);
            shape.AddTriangle(a, c, d);
        }
        return shape;
    }

    // ---- Names

    /// A name that stands upright: one side for those who look north, one for those who look south, so that nobody reads it backwards.
    LightShape Label(string name, float foot, int side)
    {
        var shape = new LightShape(side > 0 ? "Name" : "Name behind", Picture("Names"), true, false, 1.25f);
        AddName(shape, name, new(0, 0, foot + 11), side * Vector3.UnitX, Vector3.UnitZ, 21, Vector3.Lerp(Gold, Vector3.One, 0.45f));
        return shape;
    }

    void AddName(LightShape shape, string name, Vector3 middle, Vector3 right, Vector3 up, float height, Vector3 colour)
    {
        int place = Enumerable.Range(0, names.Count).First(i => names[i] == name), rows = (names.Count + Painter.NameColumns - 1) / Painter.NameColumns;
        float width = Lettering.Write(name, Painter.NameLetters).Width + 56, scale = height / Painter.NameLetters;
        float u = (place % Painter.NameColumns + 0.5f) / Painter.NameColumns, half = width / 2 / (Painter.NameColumns * Painter.NameWidth);
        int row = place / Painter.NameColumns;
        shape.AddSprite(middle, right * (width / 2 * scale), up * (Painter.NameHeight / 2f * scale), new(u - half, (float)row / rows, u + half, (row + 1f) / rows), colour);
    }

    // ---- The sky chart

    /// <summary>The coast, the borders and the names of every hold, faint.</summary>
    public LightModel Sky()
    {
        var picture = new LightShape("Chart", Picture("SkyChart"), true);
        picture.AddPicture(new(-chart.Floor[0] / 2, -chart.Floor[1] / 2, 0), chart.Floor[0] * Vector3.UnitX, chart.Floor[1] * Vector3.UnitY, Region.All, Vector3.One);
        var written = new LightShape("Names", Picture("Names"), true);
        foreach (var hold in chart.Holds) AddTitle(written, hold, Ice * 0.42f);
        return new([picture, written]);
    }

    void AddTitle(LightShape shape, Hold hold, Vector3 colour) => AddName(shape, hold.Title, new(chart.OnMap(hold.TitleAt), Lift), Vector3.UnitX, Vector3.UnitY, 34, colour);

    /// <summary>Every constellation as someone sees it who has found nothing: faint stars, and lines that can be guessed.</summary>
    public LightModel MissingInSky()
    {
        var light = Lights("Constellations");
        foreach (var hold in chart.Holds)
        {
            foreach (var shard in hold.Shards) light.AddSprite(new(chart.OnMap(shard), Lift), Vector3.UnitX * 11, Vector3.UnitY * 11, Painter.Halo, Vector3.Lerp(Ice, Vector3.One, 0.4f) * 0.55f);
            AddFigure(light, hold, 2.2f, Vector3.Lerp(Ice, hold.Light, 0.3f) * 0.24f);
        }
        return new([light]);
    }

    /// <summary>A Skyshard that is found: a star in the colour of its hold, its middle at the origin.</summary>
    public LightModel Star(Hold hold)
    {
        var light = Lights("Star", 1.5f);
        light.AddSprite(new(0, 0, Lift), Vector3.UnitX * 38, Vector3.UnitY * 38, Painter.Star, Vector3.Lerp(hold.Light, Vector3.One, 0.30f));
        light.AddSprite(new(0, 0, Lift), Vector3.UnitX * 24, Vector3.UnitY * 24, Painter.Halo, hold.Light * 0.45f);
        return new([light]);
    }

    /// <summary>The zone of a hold in its colour, with its name and its constellation; once more, whiter and with a halo at each star, when it is whole.</summary>
    public LightModel InSky(Hold hold, bool isWhole)
    {
        var zone = new LightShape("Zone", Picture("SkyZones"), true, true, isWhole ? 1.1f : 1);
        var outline = chart.Outline(hold).ToList();
        if (Polygon.Area(outline) < 0) outline.Reverse();
        foreach (var corner in outline) zone.Add(new(corner, 1), survey.OnPicture(corner), isWhole ? Vector3.Lerp(hold.Light, Vector3.One, 0.25f) : hold.Light);
        zone.Triangles.AddRange(Polygon.Triangles(outline));

        var written = new LightShape("Name", Picture("Names"), true);
        AddTitle(written, hold, Vector3.Lerp(hold.Light, Vector3.One, isWhole ? 0.7f : 0.35f) * (isWhole ? 0.6f : 0.9f));

        var light = Lights("Constellation", 1.3f);
        AddFigure(light, hold, isWhole ? 11 : 4.2f, Vector3.Lerp(hold.Light, Vector3.One, 0.35f) * (isWhole ? 0.45f : 0.85f));
        if (isWhole)
            foreach (var shard in hold.Shards) light.AddSprite(new(chart.OnMap(shard), Lift), Vector3.UnitX * 60, Vector3.UnitY * 60, Painter.Star, Vector3.Lerp(hold.Light, Vector3.One, 0.5f) * 0.55f);
        return new([zone, written, light]);
    }

    void AddFigure(LightShape shape, Hold hold, float width, Vector3 colour)
    {
        const float Room = 13; // left dark around a star
        var stars = hold.Shards.Select(chart.OnMap).ToList();
        foreach (var (a, b) in Figure(stars))
        {
            var along = Vector2.Normalize(stars[b] - stars[a]);
            if (Vector2.Distance(stars[a], stars[b]) < 2.5f * Room) continue;
            var side = new Vector3(Left(along) * width, 0);
            shape.AddBand([new(stars[a] + Room * along, Lift), new(stars[b] - Room * along, Lift)], _ => side, Painter.Thread, _ => colour);
        }
    }

    /// <summary>Lines of a constellation: two stars are joined when no third one is closer to both. All stars hold together, no two lines cross.</summary>
    public static IReadOnlyList<(int A, int B)> Figure(IReadOnlyList<Vector2> stars)
    {
        var lines = new List<(int, int)>();
        for (int a = 0; a < stars.Count; a++)
            for (int b = a + 1; b < stars.Count; b++)
            {
                float length = Vector2.Distance(stars[a], stars[b]);
                if (Enumerable.Range(0, stars.Count).All(c => c == a || c == b || MathF.Max(Vector2.Distance(stars[a], stars[c]), Vector2.Distance(stars[b], stars[c])) >= length)) lines.Add((a, b));
            }
        return lines;
    }

    // ---- The deep sky

    /// Radius of the dome, and how far down it goes below the horizon, in degrees.
    const float DomeRadius = 2900, StarsEnd = 80;
    public const float DomeEnd = 104;

    /// <summary>The night around the room, its middle at the origin, with stars of its own in front of the clouds.</summary>
    public LightModel Dome()
    {
        const int Rings = 16, Sides = 48, Stars = 2600;
        static Vector3 Towards(float fromZenith, float around) =>
            new(MathF.Sin(fromZenith) * MathF.Sin(around), MathF.Sin(fromZenith) * MathF.Cos(around), MathF.Cos(fromZenith));
        const float End = DomeEnd * MathF.PI / 180;
        var night = new LightShape("Night", Picture("Nebula"), false);
        for (int ring = 0; ring <= Rings; ring++)
            for (int side = 0; side <= Sides; side++)
            {
                float down = (float)ring / Rings, around = side * MathF.Tau / Sides;
                night.Add(Towards(down * End, around) * DomeRadius, new(0.5f + 0.499f * down * MathF.Sin(around), 0.5f - 0.499f * down * MathF.Cos(around)), Vector3.One);
                if (ring == 0 || side == 0) continue;
                int here = ring * (Sides + 1) + side, above = here - Sides - 1;
                night.AddTriangle(above - 1, here - 1, here);
                night.AddTriangle(above - 1, here, above);
            }

        var stars = Lights("Stars", 1.2f);
        var random = new Random(20261222);
        for (int i = 0; i < Stars; i++)
        {
            // None where the walls hide the sky, for the same reason as the picture of the clouds.
            var at = Towards(MathF.Acos(1 - random.NextSingle() * (1 - MathF.Cos(StarsEnd * MathF.PI / 180))), random.NextSingle() * MathF.Tau);
            float bright = MathF.Pow(random.NextSingle(), 4);
            var right = Vector3.Normalize(Vector3.Cross(MathF.Abs(at.Z) > 0.99f ? Vector3.UnitX : Vector3.UnitZ, at));
            var up = Vector3.Cross(at, right);
            float size = 6 + 34 * bright;
            var colour = Vector3.Lerp(new(0.60f, 0.76f, 1), new(1, 0.84f, 0.66f), random.NextSingle()) * (0.45f + 0.55f * bright);
            stars.AddSprite(at * (DomeRadius * 0.98f), right * size, up * size, bright > 0.35f ? Painter.Star : Painter.Halo, colour);
        }
        return new([night, stars]);
    }

    // ---- Lines

    static Vector2 Left(Vector2 along) => new(-along.Y, along.X);

    static float Area(IReadOnlyList<Vector2> outline) => Polygon.Area(outline);

    /// A closed line cut into pieces of about the same length, so that it follows the hills.
    static List<Vector2> Evenly(IReadOnlyList<Vector2> outline, float length)
    {
        var line = new List<Vector2>();
        for (int i = 0; i < outline.Count; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
            int pieces = Math.Max(1, (int)MathF.Round(Vector2.Distance(a, b) / length));
            for (int piece = 0; piece < pieces; piece++) line.Add(Vector2.Lerp(a, b, (float)piece / pieces));
        }
        return line;
    }
}
