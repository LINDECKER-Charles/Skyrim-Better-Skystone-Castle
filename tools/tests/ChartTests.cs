using System.Numerics;
using CastleContainers;
using CastleContainers.Charts;
using CastleScenery;
using nifly;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;

namespace CastleTests;

/// <summary>The chart of Skyrim, and the models and pictures that tools/containers makes of it, over a made-up land.</summary>
public sealed class ChartTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("chart").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    static string Assets => Path.Combine(Repository.Tools, "..", "assets");
    static Chart Skyrim => Chart.Load(Outputs.Charts(Assets).Single());

    /// Two square holds side by side, a small sea to the north.
    const string Small = """
        {
          "centre": [0, 0], "scale": 100, "floor": [640, 320], "sea": 0, "heights": 0.5,
          "sky": { "at": [0, 100, 300], "tilt": 70, "scale": 1 },
          "lines": {
            "Middle": [[0, -8000], [0, 8000]],
            "West": [[0, 8000], [-16000, 8000], [-16000, -8000], [0, -8000]],
            "East": [[0, 8000], [16000, 8000], [16000, -8000], [0, -8000]]
          },
          "holds": [
            { "name": "Left", "title": "Left", "colour": [255, 0, 0], "outline": ["Middle", "West"], "titleAt": [-8000, 0],
              "capital": { "name": "Ina", "at": [-8000, -4000], "nameAt": 100, "model": [{ "mesh": "table" }] }, "shards": [[-4000, 0], [-8000, 2000], [-12000, -2000]] },
            { "name": "Right", "title": "Right", "colour": [0, 0, 255], "outline": ["Middle", "East"], "titleAt": [8000, 0],
              "capital": { "name": "Ona", "at": [8000, -4000], "nameAt": 100, "model": [{ "mesh": "table" }] }, "shards": [[4000, 0], [8000, 2000]] }
          ]
        }
        """;

    Chart Read(string text)
    {
        string file = Path.Combine(folder, "chart.json");
        File.WriteAllText(file, text);
        return Chart.Load(file);
    }

    static Survey Over(Chart chart, Func<float, float, float> height) => new(chart, Land.Of(height, 6), 640);

    static bool Holds(IReadOnlyList<Vector2> outline, Vector2 at)
    {
        bool isIn = false;
        for (int i = 0; i < outline.Count; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
            if (a.Y > at.Y != b.Y > at.Y && at.X < a.X + (at.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X)) isIn = !isIn;
        }
        return isIn;
    }

    // ---- The chart

    [Fact]
    public void The_chart_of_Skyrim_has_nine_holds_and_all_their_shards()
    {
        var chart = Skyrim;
        Assert.Equal(9, chart.Holds.Count);
        Assert.Equal(108, chart.Holds.Sum(h => h.Shards.Length));
        Assert.All(chart.Holds, h => Assert.True(Holds(chart.Outline(h), chart.OnMap(h.Capital.At)), $"{h.Capital.Name} is outside {h.Name}"));
        Assert.All(chart.Holds, h => Assert.True(Holds(chart.Outline(h), chart.OnMap(h.TitleAt)), $"the name of {h.Name} is outside it"));
    }

    [Fact]
    public void Every_model_of_the_chart_has_been_looked_at()
    {
        var reviews = Reviews.Load(Path.Combine(Repository.Tools, "scenery", "models.json"));
        Assert.All(ChartFiles.Of(Skyrim).Where(f => !Outputs.IsTexture(f)), f => Assert.True(reviews[f.ToLowerInvariant()] != null, $"{f} needs its line in tools/scenery/models"));
    }

    [Fact]
    public void An_outline_that_does_not_close_is_refused() =>
        Assert.ThrowsAny<Exception>(() => Read(Small.Replace("""["Middle", "West"]""", """["West"]""")));

    [Fact]
    public void The_sky_chart_stands_upright_with_the_north_on_top()
    {
        var sky = Read(Small).Sky;
        var turn = Piece.Rotation(sky.TurnX, 0, 0);
        AssertNear(sky.Up, Vector3.TransformNormal(Vector3.UnitY, turn));
        Assert.True(sky.Up.Z > 0.9f);
        // Its face looks at the door, to the south, and down.
        var facing = Vector3.TransformNormal(Vector3.UnitZ, turn);
        Assert.True(facing.Y < -0.9f && facing.Z < 0);
    }

    // ---- The survey

    [Fact]
    public void Each_place_of_the_map_is_in_its_hold()
    {
        var survey = Over(Read(Small), (_, _) => 4000);
        int At(float x, float y) => survey.Hold((int)survey.ToPixel(new(x, y)).X, (int)survey.ToPixel(new(x, y)).Y);
        Assert.Equal((0, 1, -1), (At(-80, 0), At(80, 0), At(0, 120)));
        Assert.Equal(["Middle"], survey.InnerLines);
        Assert.Equal(["East", "West"], survey.OuterLines.Order());
    }

    [Fact]
    public void The_relief_rises_with_the_land_and_dies_at_the_frontier()
    {
        var survey = Over(Read(Small), (x, _) => x < 0 ? 4000 : 0);
        Assert.Equal(4000 / 100 * 0.5f, survey.Ground(new Vector2(-80, 0)), 1);
        Assert.Equal(0, survey.Ground(new Vector2(80, 0)), 1);
        Assert.Equal(0, survey.Ground(new Vector2(-250, 0)), 1);
    }

    [Fact]
    public void A_shard_floats_above_the_ground_apart_from_its_neighbour()
    {
        var chart = Read(Small.Replace("[4000, 0], [8000, 2000]", "[4000, 0], [4500, 0]").Replace("[8000, -4000]", "[12000, -4000]"));
        var survey = Over(chart, (_, _) => 4000);
        var places = new Models(survey, "x").ShardPlaces;
        for (int hold = 0; hold < 2; hold++)
            Assert.All(chart.Holds[hold].Shards.Zip(places[hold]), s =>
            {
                Assert.Equal(chart.OnMap(s.First), new Vector2(s.Second.X, s.Second.Y));
                Assert.True(s.Second.Z > survey.Ground(chart.OnMap(s.First)) + 20);
            });
        Assert.True(MathF.Abs(places[1][0].Z - places[1][1].Z) > 20);
    }

    [Fact]
    public void A_shard_in_the_middle_of_a_capital_floats_above_its_roof()
    {
        var chart = Read(Small.Replace("[4000, 0], [8000, 2000]", "[8000, 6000], [8000, -4000]"));
        var models = new Models(Over(chart, (_, _) => 4000), "x");
        Assert.True(models.ShardPlaces[1][1].Z > models.CapitalPlace(chart.Holds[1]).Z + 115);
        Assert.True(models.ShardPlaces[1][0].Z < models.CapitalPlace(chart.Holds[1]).Z + 110);
    }

    [Fact]
    public void Every_crystal_can_be_pointed_at()
    {
        var models = new Models(Over(Skyrim, (_, _) => 4000), "x");
        var (low, high) = Assert.Single(models.Shard(Skyrim.Holds[0]).Boxes);
        var boxes = models.ShardPlaces.SelectMany(s => s).Select(p => (Low: p + low, High: p + high)).ToList();
        // The room that a landmark takes at most.
        boxes.AddRange(Skyrim.Holds.Select(models.CapitalPlace).Select(c => (c + new Vector3(-48, -48, -50), c + new Vector3(48, 48, 100))));
        for (int a = 0; a < boxes.Count; a++)
            for (int b = a + 1; b < boxes.Count; b++)
                if (a < 108) Assert.False(Overlap(boxes[a], boxes[b]), $"crystal {a} is inside {(b < 108 ? "crystal" : "landmark")} {b % 108}");

        static bool Overlap((Vector3 Low, Vector3 High) a, (Vector3 Low, Vector3 High) b) =>
            a.Low.X < b.High.X && b.Low.X < a.High.X && a.Low.Y < b.High.Y && b.Low.Y < a.High.Y && a.Low.Z < b.High.Z && b.Low.Z < a.High.Z;
    }

    // ---- Constellations

    [Fact]
    public void A_constellation_holds_together_without_a_line_past_a_star()
    {
        Vector2[] line = [new(0, 0), new(20, 1), new(10, 0)];
        Assert.Equal([(0, 2), (1, 2)], Models.Figure(line).Order());
        foreach (var hold in Skyrim.Holds)
        {
            var figure = Models.Figure(hold.Shards.Select(Skyrim.OnMap).ToList());
            var reached = new HashSet<int> { 0 };
            for (int pass = 0; pass < hold.Shards.Length; pass++)
                foreach (var (a, b) in figure)
                    if (reached.Contains(a) || reached.Contains(b)) reached.UnionWith([a, b]);
            Assert.Equal(hold.Shards.Length, reached.Count);
        }
    }

    // ---- What is written

    [Fact]
    public void Every_name_of_the_chart_can_be_written() =>
        Assert.All(Models.NamesOf(Skyrim), n => Assert.InRange(Lettering.Write(n, Painter.NameLetters).Width, 1, Painter.NameWidth));

    [Fact]
    public void A_name_is_written_upright_from_left_to_right()
    {
        var (strokes, width) = Lettering.Write("L", 10);
        var points = strokes.SelectMany(s => s).ToList();
        Assert.Equal(-width / 2, points.Min(p => p.X), 2);
        // The bar of an L is at its foot.
        Assert.Equal(-5, points.MaxBy(p => p.X).Y, 1);
    }

    [Fact]
    public void A_picture_reads_back_as_it_was_painted()
    {
        string file = Path.Combine(folder, "picture.dds");
        Vector3 Colour(int x, int y) => new(x / 63f, y / 31f, 0.25f);
        new Canvas(64, 32).Paint(Colour).Write(file);
        using var image = Pfim.Pfimage.FromFile(file);
        Assert.Equal((64, 32), (image.Width, image.Height));
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 64; x++)
            {
                int at = y * image.Stride + x * image.BitsPerPixel / 8;
                var read = new Vector3(image.Data[at + 2], image.Data[at + 1], image.Data[at]) / 255;
                Assert.True(Vector3.Distance(read, Colour(x, y)) < 0.06f, $"{x}, {y}: {read}");
            }
        Assert.True(new FileInfo(file).Length > 64 * 32 * 4 / 3, "the smaller copies are missing");
    }

    [Fact]
    public void Light_is_added_to_what_is_behind_and_the_relief_hides_it()
    {
        var chart = Read(Small);
        var models = new Models(Over(chart, (_, _) => 4000), @"textures\x");
        Assert.All(Effects(models.InSky(chart.Holds[0], true)), e => Assert.Equal((4109, 0u), (e.Alpha, e.Second & 1)));
        var relief = Assert.Single(Effects(models.Map()));
        Assert.Equal((-1, 1u, 1u << 5), (relief.Alpha, relief.Second & 1, relief.Second & (1 << 5)));
        Assert.Equal(@"textures\x\SkyMap.dds", relief.Texture);
    }

    [Fact]
    public void The_zone_of_a_hold_covers_it_and_nothing_else()
    {
        var chart = Read(Small);
        var zone = new Models(Over(chart, (_, _) => 4000), "x").InSky(chart.Holds[1], false).Shapes[0];
        float area = zone.Triangles.Chunk(3).Sum(t => Vector3.Cross(zone.Corners[t[1]] - zone.Corners[t[0]], zone.Corners[t[2]] - zone.Corners[t[0]]).Z / 2);
        Assert.Equal(MathF.Abs(Polygon.Area(chart.Outline(chart.Holds[1]).ToList())), area, 0);
        Assert.All(zone.Corners, c => Assert.True(c.X >= -0.01f));
    }

    [Fact]
    public void The_player_bumps_into_a_capital_and_only_points_at_a_crystal()
    {
        ContainersTests.WriteModel(folder, "table", ("top", new(-50, -20, 0), new(50, 20, 40)));
        var chart = Read(Small);
        var models = new Models(Over(chart, (_, _) => 4000), "x");
        var files = new GameFiles([], folder);
        var capital = models.Capital(chart.Holds[0], new MeshReader(files));
        Assert.Equal([1], Back(capital).UsedLayers);
        // L_NONCOLLIDABLE, the layer of the flowers that the player picks and walks through.
        Assert.Equal([15], Back(models.Shard(chart.Holds[0])).UsedLayers);
        Assert.Equal([15], Back(models.WayBack()).UsedLayers);
        Assert.Throws<InvalidOperationException>(() => models.Capital(chart.Holds[0] with { Capital = chart.Holds[0].Capital with { Model = [new("nothing")] } }, new MeshReader(files)));
    }

    string Written(LightModel model)
    {
        string file = Path.Combine(folder, "meshes", "built.nif");
        new MeshWriter(new GameFiles([], folder)).Write("built", model, file);
        return file;
    }

    Mesh Back(LightModel model)
    {
        Written(model);
        return new MeshReader(new GameFiles([], folder))[@"meshes\built.nif"];
    }

    List<(int Alpha, uint Second, string Texture)> Effects(LightModel model)
    {
        using var nif = new NifFile(new vectoruchar(File.ReadAllBytes(Written(model))));
        var header = nif.GetHeader();
        return nif.GetShapes().Select(s =>
        {
            var shader = Assert.IsType<BSEffectShaderProperty>(header.GetBlockById(header.GetBlockID(nif.GetShader(s))));
            return (nif.GetAlphaProperty(s)?.flags ?? -1, shader.shaderFlags2, nif.GetTexturePathByIndex(s, 0));
        }).ToList();
    }

    static void AssertNear(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"{actual} instead of {expected}");
}
