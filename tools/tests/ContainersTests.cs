using System.Numerics;
using CastleContainers;
using CastleContainers.Lights;
using CastleContainers.Shards;
using CastleScenery;
using CastleWorks;
using nifly;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;

namespace CastleTests;

/// <summary>Builds containers, flat faces, glows and textures from made-up models, and reads them back as the game would.</summary>
public sealed class ContainersTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("containers").FullName;
    readonly GameFiles files;
    readonly MeshReader meshes;

    public ContainersTests()
    {
        files = new(Array.Empty<string>(), folder);
        meshes = new(files);
        WriteModel("table", ("top", new(-50, -20, 0), new(50, 20, 40)));
        WriteModel("rod", ("rod", new(-1, -30, -1), new(1, 10, 1)), ("BloodRod", new(-9, -9, -9), new(9, 9, 9)));
        WriteTexture(@"textures\stone.dds", @"textures\stone_n.dds", @"textures\map.dds");
    }

    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public void A_piece_without_a_height_falls_onto_the_ones_before_it()
    {
        var (low, high) = Built(new Part("table", new float[] { 0, 0, 0 }), new Part("rod", new float[] { 10, 0 }));
        AssertNear(new(-50, -20, 0), low);
        AssertNear(new(50, 20, 42), high);
    }

    [Fact]
    public void A_piece_beside_the_others_falls_to_the_floor() =>
        AssertNear(new(101, 20, 40), Built(new Part("table", new float[] { 0, 0, 0 }), new Part("rod", new float[] { 100, 0 })).High);

    [Fact]
    public void A_piece_is_turned_then_put_by_the_middle_of_its_underside()
    {
        // Upright, twice as large: 80 high and 4 wide.
        var (low, high) = Built(new Part("rod", new float[] { 5, 6, 7 }, new float[] { 90, 0, 0 }, 2));
        AssertNear(new(3, 4, 7), low);
        AssertNear(new(7, 8, 87), high);
    }

    [Fact]
    public void Turns_go_the_same_way_as_in_the_game()
    {
        var part = new Part("rod", new float[] { 0, 0, 0 }, new float[] { 0, 0, 90 });
        AssertNear(Vector3.TransformNormal(Vector3.UnitY, Piece.Rotation(0, 0, MathF.PI / 2)), Vector3.TransformNormal(Vector3.UnitY, part.Pose));
    }

    /// The rod is turned about its own origin, 10 from one end and 30 from the other, wherever its middle is.
    [Fact]
    public void A_piece_placed_by_its_own_origin()
    {
        var (low, high) = Built(new Part("rod", new float[] { 5, 0, 100 }, new float[] { 90, 0, 0 }, Own: true));
        AssertNear(new(4, -1, 70), low);
        AssertNear(new(6, 1, 110), high);
    }

    [Fact]
    public void A_piece_with_less_detail_keeps_its_outline()
    {
        WriteSheet("grid", 12);
        var full = Written(new(new[] { new Part("grid", new float[] { 0, 0, 0 }) }));
        var less = Written(new(new[] { new Part("grid", new float[] { 0, 0, 0 }, Detail: .25f) }));
        int Faces(Mesh mesh) => mesh.Parts.Sum(p => p.Corners.Length / 3);
        Assert.Equal(288, Faces(full));
        Assert.InRange(Faces(less), 2, 72);
        Assert.Equal(Solid.Bounds(full.Parts.SelectMany(p => p.Corners)), Solid.Bounds(less.Parts.SelectMany(p => p.Corners)));
    }

    [Fact]
    public void Copies_of_a_model_become_one_shape_and_blood_is_left_out()
    {
        var mesh = Written(new(new[] { new Part("rod", new float[] { 0, 0, 0 }), new Part("rod", new float[] { 20, 0, 0 }), new Part("rod", new float[] { 40, 0, 0 }) }));
        Assert.Equal(3 * 12 * 3, Assert.Single(mesh.Parts).Corners.Length);
    }

    [Fact]
    public void Unwanted_shapes_are_left_out()
    {
        WriteModel("pair", ("lid", new(0, 0, 0), new(1, 1, 1)), ("box", new(0, 0, 0), new(9, 9, 9)));
        Assert.StartsWith("box", Assert.Single(Written(new(new[] { new Part("pair", new float[] { 0, 0, 0 }, Without: new[] { "Lid" }) })).Parts).Name);
    }

    /// The boots and the mask of Miraak dissolve: a clock moves the threshold of their transparency. Once copied, it pointed at a block that the new model
    /// does not have, and the game stopped while the armoury loaded.
    [Fact]
    public void What_moved_a_piece_does_not_come_along()
    {
        WriteModel("mask", ("face", new(-5, -5, 0), new(5, 5, 20)));
        string file = Path.Combine(folder, "meshes", "mask.nif");
        using (var mask = new NifFile(new vectoruchar(File.ReadAllBytes(file))))
        {
            var face = mask.GetShapes().Single();
            using var alpha = new NiAlphaProperty { flags = 4844, threshold = 90 };
            mask.AssignAlphaProperty(face, (NiAlphaProperty)alpha.Clone());
            face.controllerRef.index = Clock(mask, face);
            mask.GetShader(face).controllerRef.index = Clock(mask, mask.GetShader(face));
            mask.GetAlphaProperty(face).controllerRef.index = Clock(mask, mask.GetAlphaProperty(face));
            mask.Save(file);
        }
        Assert.Equal(6, Blocks(new(new vectoruchar(File.ReadAllBytes(file)))).Count(IsClock));

        using var nif = Read(Written(new([new Part("mask", [0, 0, 0], Own: true)])));
        Assert.DoesNotContain(Blocks(nif), IsClock);
        var kept = nif.GetAlphaProperty(Assert.Single(nif.GetShapes()));
        Assert.Equal((4844, 90), (kept.flags, kept.threshold));

        static uint Clock(NifFile nif, NiObject moved)
        {
            var header = nif.GetHeader();
            using var value = new NiBlendFloatInterpolator();
            using var clock = new BSNiAlphaPropertyTestRefController();
            clock.interpolatorRef.index = header.AddBlock(value.Clone());
            clock.targetRef.index = header.GetBlockID(moved);
            return header.AddBlock(clock.Clone());
        }
    }

    [Fact]
    public void A_model_that_would_stop_the_game_is_refused()
    {
        string file = Path.Combine(folder, "meshes", "table.nif");
        using var table = new NifFile(new vectoruchar(File.ReadAllBytes(file)));
        var header = table.GetHeader();
        MeshWriter.CheckLinks(table);

        var top = (NiAVObject)table.GetShapes().Single();
        top.collisionRef.index = header.GetNumBlocks();
        Assert.Contains($"block {header.GetNumBlocks()}", Assert.Throws<InvalidOperationException>(() => MeshWriter.CheckLinks(table)).Message);
        top.collisionRef.Clear();
        MeshWriter.CheckLinks(table);

        using var clock = new BSNiAlphaPropertyTestRefController();
        clock.targetRef.index = 0; // a block that is there, by chance
        header.AddBlock(clock.Clone());
        Assert.Contains("BSNiAlphaPropertyTestRefController", Assert.Throws<InvalidOperationException>(() => MeshWriter.CheckLinks(table)).Message);
    }

    static IEnumerable<NiObject> Blocks(NifFile nif) => Enumerable.Range(0, (int)nif.GetHeader().GetNumBlocks()).Select(i => nif.GetHeader().GetBlockById((uint)i));

    static bool IsClock(NiObject block) => block is NiTimeController or NiInterpolator;

    [Fact]
    public void One_box_around_everything_stops_the_player_by_default()
    {
        var (low, high) = Solid.Bounds(Written(new(new[] { new Part("table", new float[] { 0, 0, 0 }) })).Collision);
        AssertNear(new(-50, -20, 0), low, Skin);
        AssertNear(new(50, 20, 40), high, Skin);
    }

    [Fact]
    public void The_boxes_of_the_recipe_stop_the_player()
    {
        var mesh = Written(new(new[] { new Part("table", new float[] { 0, 0, 0 }) }, new[] { new float[] { -50, -20, 0, 0, 20, 40 }, new float[] { 0, -20, 0, 50, 20, 90 } }));
        Assert.Equal(2 * 12 * 3, mesh.Collision.Count);
        AssertNear(new(50, 20, 90), Solid.Bounds(mesh.Collision).High, Skin);
    }

    [Fact]
    public void A_floor_sounds_like_stone_when_the_recipe_says_so()
    {
        Written(new(new[] { new Part("table", new float[] { 0, 0, 0 }) }, Material: Material.Stone));
        using var nif = new NifFile(new vectoruchar(File.ReadAllBytes(Path.Combine(folder, "built.nif"))));
        var header = nif.GetHeader();
        var box = Assert.Single(Enumerable.Range(0, (int)header.GetNumBlocks()).Select(i => header.GetBlockById((uint)i)).OfType<bhkBoxShape>());
        Assert.Equal(3741512247, box.GetMaterial());
    }

    [Fact]
    public void A_model_that_does_not_exist_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => Built(new Part("nothing", new float[] { 0, 0, 0 })));

    [Theory]
    [InlineData("""{ "parts": [] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table" }] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0] }] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0, 0], "turn": [90] }] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0, 0] }], "collision": [[0, 0, 0]] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0, 0], "trun": [90, 0, 0] }] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0, 0], "own": true }] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0, 0], "detail": 0 }] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0, 0], "detail": 1.5 }] }""")]
    public void A_faulty_recipe_is_refused(string text)
    {
        string file = Path.Combine(folder, "faulty.json");
        File.WriteAllText(file, text);
        Assert.ThrowsAny<Exception>(() => Recipe.Load(file));
    }

    /// Recipes and reviews are written by hand, far from each other.
    [Fact]
    public void Every_recipe_reads_well_and_someone_has_looked_at_its_model()
    {
        var reviews = Reviews.Load(Path.Combine(Repository.Tools, "scenery", "models.json"));
        var recipes = Outputs.Of(Assets).ToList();
        Assert.Contains(recipes, r => r.Built.StartsWith(@"meshes\BSC\Containers\"));
        Assert.All(recipes.Where(r => Outputs.IsTexture(r.Built)), r => TextureRecipe.Load(r.Recipe));
        Assert.All(recipes.Where(r => !Outputs.IsTexture(r.Built)), r =>
        {
            Recipe.Load(r.Recipe);
            string model = r.Built.ToLowerInvariant();
            var review = reviews[model];
            Assert.True(review != null, $"{model} needs its line in models.json");
            // A chest out of sight is nobody's to open.
            if (model.StartsWith(@"meshes\bsc\containers\") && review.Mount != Mount.Free) Assert.True(review is { Mount: Mount.Stands, Front: "-Y" } or { Mount: Mount.Room }, $"{model}: a container stands with its front to -Y");
        });
    }

    [Fact]
    public void Each_folder_of_assets_is_built_at_its_place_in_Data()
    {
        foreach (var file in new[] { "containers/Box.json", "meshes/BSC/Seals/Seal.json", "textures/BSC/Clear.json", "meshes/Loose.json" })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, "assets", file)));
            File.WriteAllText(Path.Combine(folder, "assets", file), "{}");
        }
        Assert.Equal(new[] { @"meshes\BSC\Containers\Box.nif", @"meshes\BSC\Seals\Seal.nif", @"meshes\Loose.nif", @"textures\BSC\Clear.dds" },
            Outputs.Of(Path.Combine(folder, "assets")).Select(r => r.Built).OrderBy(b => b, StringComparer.Ordinal));
    }

    [Fact]
    public void A_flat_faces_the_way_its_corners_turn_even_when_it_has_a_notch()
    {
        // Seen from -Y: a square with a notch cut into its top.
        var flat = new Flat(new[] { P(0, 5, 0), P(40, 5, 0), P(40, 5, 40), P(25, 5, 40), P(20, 5, 20), P(15, 5, 40), P(0, 5, 40) }, "stone", DoubleSided: true);
        using var nif = Read(Written(new(Flats: new[] { flat })));
        var shape = Assert.Single(nif.GetShapes());
        var corners = Corners(nif, shape);
        Assert.Equal(5 * 3, corners.Count);
        for (int i = 0; i < corners.Count; i += 3)
            AssertNear(-Vector3.UnitY, Vector3.Normalize(Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i])));
        float area = 0;
        for (int i = 0; i < corners.Count; i += 3) area += Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]).Length() / 2;
        Assert.Equal(40 * 40 - 10 * 20 / 2f, area, 2);

        var shader = Lighting(nif, shape);
        Assert.True(shader.IsDoubleSided());
        Assert.False(shader.HasVertexColors());
        Assert.False(shape.HasVertexColors());
        Assert.Equal(@"textures\stone.dds", nif.GetTexturePathByIndex(shape, 0));
        Assert.Equal(@"textures\stone_n.dds", nif.GetTexturePathByIndex(shape, 1));
        Assert.True(shape.HasTangents());
    }

    [Fact]
    public void Nothing_collides_with_flats_and_glows()
    {
        var mesh = Written(new(Flats: new[] { new Flat(new[] { P(0, 0, 0), P(10, 0, 0), P(10, 0, 10) }, "stone") }, Glows: new[] { new Glow("map", new float[] { 20, 10 }) }));
        Assert.Empty(mesh.Collision);
        using var nif = Read(mesh);
        var header = nif.GetHeader();
        Assert.Empty(Enumerable.Range(0, (int)header.GetNumBlocks()).Select(i => header.GetBlockById((uint)i)).OfType<BSXFlags>());
    }

    [Fact]
    public void A_ramp_carries_the_player_along_a_slope()
    {
        // Climbs 30 over 40, towards +y.
        var mesh = Written(new(new[] { new Part("table", P(0, 0, 0)) }, [], Ramps: [new Ramp(P(5, 0, 10), P(5, 40, 40), 20, 8)]));
        var up = new Vector3(0, -.6f, .8f);
        Assert.Equal(12 * 3, mesh.Collision.Count);
        var top = mesh.Collision.Chunk(3).Where(t => t.All(p => Vector3.Dot(p - new Vector3(5, 0, 10), up) > -Skin)).SelectMany(t => t).ToList();
        Assert.Equal(2 * 3, top.Count);
        AssertNear(new(-5, 0, 10), Solid.Bounds(top).Low, 2 * Skin);
        AssertNear(new(15, 40, 40), Solid.Bounds(top).High, 2 * Skin);
        Assert.All(mesh.Collision, p => Assert.InRange(Vector3.Dot(p - new Vector3(5, 0, 10), up), -8 - Skin, Skin));
    }

    [Theory]
    [InlineData("""{ "from": [0, 0, 0], "to": [0, 0, 40], "width": 20, "depth": 8 }""", "goes somewhere")]
    [InlineData("""{ "from": [0, 0], "to": [0, 9, 40], "width": 20, "depth": 8 }""", "two points")]
    [InlineData("""{ "from": [0, 0, 0], "to": [0, 9, 40], "depth": 8 }""", "a width")]
    public void A_ramp_that_leads_nowhere_is_refused(string ramp, string reason)
    {
        string file = Path.Combine(folder, "ramp.json");
        File.WriteAllText(file, $$"""{ "parts": [{ "mesh": "table", "at": [0, 0, 0] }], "ramps": [{{ramp}}] }""");
        Assert.Contains(reason, Assert.Throws<InvalidOperationException>(() => Recipe.Load(file)).Message);
    }

    /// <summary>Laid end to end along a curve, tilted boxes stick out of each other: whoever climbs stops there.</summary>
    [Theory]
    [InlineData(0, null)]
    [InlineData(1, null)]
    [InlineData(4, "a lip of 4.0")]
    public void Ramps_that_meet_with_a_lip_are_refused(float lip, string reason)
    {
        string file = Path.Combine(folder, "lip.json");
        string Ramp(float from, float up, float width) => FormattableString.Invariant($$"""{ "from": [0, {{from}}, {{from / 2 + up}}], "to": [0, {{from + 100}}, {{from / 2 + 50 + up}}], "width": {{width}}, "depth": 8 }""");
        void Write(float width) => File.WriteAllText(file, $$"""{ "parts": [{ "mesh": "table", "at": [0, 0, 0] }], "ramps": [{{Ramp(0, 0, 100)}}, {{Ramp(90, lip, width)}}] }""");
        Write(100);
        if (reason == null) Recipe.Load(file);
        else Assert.Contains(reason, Assert.Throws<InvalidOperationException>(() => Recipe.Load(file)).Message);
        Write(18); // a railing
        Recipe.Load(file);
    }

    /// <summary>The player climbed the shaft in jerks: the flight stopped him at each step, and nothing told the game that it is a stair.</summary>
    [Fact]
    public void The_flights_of_the_deep_armory_climb_as_a_slope()
    {
        var recipe = Recipe.Load(Path.Combine(Assets, "meshes", "BSC", "Deep", "Flight.json"));
        Assert.Equal(Material.StoneStairs, recipe.Material);
        const float Floor = 0, Head = 375, Rise = 360;
        // The floor at its foot, and the slab at its head.
        var around = new[] { Solid.Box(new(-400, -400, -20), new(400, 0, Floor)), Solid.Box(new(-400, Head, Rise - 80), new(400, Head + 400, Rise)) }.SelectMany(b => b);
        var steps = recipe.Collision.SelectMany(b => Solid.Box(new(b[0], b[1], b[2]), new(b[3], b[4], b[5])));
        var space = new Space([(0, recipe.Ramps.SelectMany(r => r.Body).Concat(steps).Concat(around).ToList())]);
        foreach (float x in new[] { -100f, 0f, 100f })
        {
            float before = Floor;
            for (float y = -40.3f; y < Head + 20; y++)
            {
                float height = 500 - space.Cast(new(x, y, 500), -Vector3.UnitZ, 1000).Distance;
                Assert.InRange(height - before, -.1f, 1);
                before = height;
            }
            Assert.Equal(Rise, before, 1f);
        }
    }

    /// <summary>The flights of the tower go from ring to ring: from the edge of the floor, over the well, to the edge of the ring on the other side.</summary>
    [Theory]
    [InlineData("TowerFlight")]
    [InlineData("TowerFlightGround")]
    public void The_flights_of_the_tower_climb_as_a_slope(string name)
    {
        var recipe = Recipe.Load(Path.Combine(Assets, "meshes", "BSC", "Tower", name + ".json"));
        Assert.Equal(Material.StoneStairs, recipe.Material);
        // Its twenty steps are seen from above: a face the wrong way round does not show.
        var treads = recipe.Flats.Where(f => f.Texture.EndsWith("castlestairstone01")).Select(f => f.Corners.Select(c => new Vector3(c[0], c[1], c[2])).ToArray()).Where(c => c.All(p => p.Z == c[0].Z)).ToList();
        Assert.Equal(20, treads.Count);
        Assert.All(treads, c => Assert.True(Vector3.Cross(c[1] - c[0], c[2] - c[0]).Z > 0));
        const float Edge = 460, Rise = 340;
        // Seen by who climbs it: towards -Y.
        var around = new[] { Solid.Box(new(-400, Edge, -20), new(400, Edge + 300, 0)), Solid.Box(new(-400, -Edge - 300, Rise - 20), new(400, -Edge, Rise)) }.SelectMany(b => b);
        var boxes = recipe.Collision.SelectMany(b => Solid.Box(new(b[0], b[1], b[2]), new(b[3], b[4], b[5])));
        var space = new Space([(0, recipe.Ramps.SelectMany(r => r.Body).Concat(boxes).Concat(around).ToList())]);
        foreach (float x in new[] { -80f, 0f, 80f })
        {
            float before = 0;
            for (float y = Edge + 40.3f; y > -Edge - 40; y--)
            {
                float height = 800 - space.Cast(new(x, y, 800), -Vector3.UnitZ, 1000).Distance;
                Assert.InRange(height - before, -.1f, .5f);
                before = height;
            }
            Assert.Equal(Rise, before, 1f);
        }
    }

    /// <summary>A quarter turn in six solids: no foot meets anything from one to the next, and nothing is turned by its node.</summary>
    [Fact]
    public void A_flight_climbs_a_curve_without_a_lip()
    {
        const int Steps = 6;
        float[] Edge(int i)
        {
            var (sin, cos) = MathF.SinCos(MathF.PI / 2 * i / Steps);
            return [200 * cos, 200 * sin, 20 * i, 300 * cos, 300 * sin, 20 * i];
        }
        var mesh = Written(new(new[] { new Part("table", P(0, 0, 0)) }, [], Flights: [new Flight(Enumerable.Range(0, Steps + 1).Select(Edge).ToArray(), 18)]));

        using (var nif = Read(mesh))
        {
            var header = nif.GetHeader();
            var blocks = Enumerable.Range(0, (int)header.GetNumBlocks()).Select(i => header.GetBlockById((uint)i)).ToList();
            Assert.Equal(Steps, blocks.OfType<bhkConvexVerticesShape>().Count());
            Assert.Single(blocks.OfType<bhkRigidBody>());
            Assert.Empty(blocks.OfType<bhkBoxShape>());
        }
        var space = new Space([(0, mesh.Collision)]);
        foreach (float radius in new[] { 205f, 250f, 295f })
        {
            float before = 0;
            for (float turn = .5f; turn < 89.5f; turn += .25f)
            {
                var (sin, cos) = MathF.SinCos(turn * MathF.PI / 180);
                float height = 500 - space.Cast(new(radius * cos, radius * sin, 500), -Vector3.UnitZ, 1000).Distance;
                Assert.InRange(height, 120 * turn / 90 - 2, 120 * turn / 90 + 2);
                Assert.InRange(height - before, 0, 1);
                before = height;
            }
        }
    }

    [Theory]
    [InlineData("""{ "edges": [[0, 0, 0, 9, 0, 0]], "depth": 8 }""", "two edges")]
    [InlineData("""{ "edges": [[0, 0, 0, 9, 0, 1], [0, 9, 4, 9, 9, 4]], "depth": 8 }""", "level")]
    [InlineData("""{ "edges": [[0, 0, 0, 9, 0, 0], [0, 9, 4, 9, 9, 4]] }""", "a depth")]
    [InlineData("""{ "edges": [[0, 0, 0, 9, 0, 0], [9, 9, 4, 0, 9, 4]], "depth": 8 }""", "the same side")]
    public void A_flight_that_nobody_can_climb_is_refused(string flight, string reason)
    {
        string file = Path.Combine(folder, "flight.json");
        File.WriteAllText(file, $$"""{ "parts": [{ "mesh": "table", "at": [0, 0, 0] }], "flights": [{{flight}}] }""");
        Assert.Contains(reason, Assert.Throws<InvalidOperationException>(() => Recipe.Load(file)).Message);
    }

    /// The game lights skin by a map of its own directions, that a recipe cannot turn: a suit stands on wood instead, at the place of the skin and lit by its shape.
    [Fact]
    public void The_bare_skin_of_a_suit_is_refused_or_becomes_the_wood_of_a_mannequin()
    {
        WriteModel("suit", ("coat", new(-10, -5, 0), new(10, 5, 40)), ("arm", new(10, -2, 20), new(20, 2, 24)));
        string file = Path.Combine(folder, "meshes", "suit.nif");
        using (var suit = new NifFile(new vectoruchar(File.ReadAllBytes(file))))
        {
            var arm = suit.GetShapes().Single(s => s.name.get() == "arm");
            suit.SetTextureSlot(arm, @"textures\actors\character\male\malehands_1.dds", 0);
            arm.SetNormals(false);
            suit.Save(file);
        }
        const string Wood = @"textures\actors\character\manekin\";
        WriteTexture(Wood + "ManakinHandM.dds", Wood + "ManakinMaleHead_n.dds");
        Recipe Worn(bool mannequin) => new([new Part("suit", [0, 0, 0], Own: true, Mannequin: mannequin)]);

        Assert.Throws<InvalidOperationException>(() => Written(Worn(false)));

        using var nif = Read(Written(Worn(true)));
        Assert.Equal(2, nif.GetShapes().Count);
        var wood = nif.GetShapes().Single(s => s.name.get().StartsWith("arm"));
        Assert.Equal(Wood + "ManakinHandM.dds", nif.GetTexturePathByIndex(wood, 0));
        AssertNear(new(10, -2, 20), Solid.Bounds(Corners(nif, wood)).Low);
        AssertNear(new(20, 2, 24), Solid.Bounds(Corners(nif, wood)).High);
        Assert.All(nif.GetNormalsForShape(wood), n => Assert.Equal(1, n.length(), 2));
    }

    /// The box is given in the model: it is cut first, then turned and put at its place.
    [Fact]
    public void Only_the_part_of_a_piece_that_lies_in_the_box_is_kept()
    {
        var (low, high) = Built(new Part("table", P(100, 0, 0), P(0, 0, 90), Own: true, Within: [-10, -100, 10, 60, 100, 30]));
        AssertNear(new(80, -50, 10), low);
        AssertNear(new(120, 10, 30), high);
    }

    [Fact]
    public void A_cut_goes_through_the_faces_with_their_texture()
    {
        Corner At(float x, float y) => new(new(x, y, 0), Vector3.UnitZ, new(x / 100, y / 100), new(x / 100, 0, 0, 1));
        var kept = Clipper.Inside([At(0, 0), At(100, 0), At(0, 100)], [-10, -10, -1, 50, 40, 1]);
        Assert.Equal(0, kept.Count % 3);
        Assert.All(kept, c => Assert.True(c.At is { X: >= 0 and <= 50, Y: >= 0 and <= 40 }));
        Assert.All(kept, c => Assert.Equal(c.At.X / 100, c.Uv.X, 4));
        Assert.All(kept, c => Assert.Equal(c.At.X / 100, c.Colour.X, 4));
        // The square of 50 by 40, all of it under the slope of the triangle.
        Assert.Equal(50 * 40, kept.Chunk(3).Sum(t => Vector3.Cross(t[1].At - t[0].At, t[2].At - t[0].At).Z / 2), 1);
    }

    [Theory]
    [InlineData("\"own\": true, \"within\": [0, 0, 0, 10, 10]")]
    [InlineData("\"own\": true, \"within\": [10, 0, 0, 0, 10, 10]")]
    [InlineData("\"within\": [0, 0, 0, 10, 10, 10]")]
    [InlineData("\"own\": true, \"detail\": 0.5, \"within\": [0, 0, 0, 10, 10, 10]")]
    [InlineData("\"own\": true, \"mannequin\": true, \"within\": [0, 0, 0, 10, 10, 10]")]
    public void A_faulty_cut_is_refused(string cut)
    {
        string file = Path.Combine(folder, "cut.json");
        File.WriteAllText(file, $$"""{ "parts": [{ "mesh": "table", "at": [0, 0, 0], {{cut}} }] }""");
        Assert.Contains("within", Assert.Throws<InvalidOperationException>(() => Recipe.Load(file)).Message);
    }

    /// Along its own axes first: turned by a quarter, what is longer runs along y.
    [Fact]
    public void A_piece_is_stretched_then_turned()
    {
        var (low, high) = Built(new Part("table", P(0, 0, 5), P(0, 0, 90), Own: true, Stretch: [1.5f, 1, 0.5f]));
        AssertNear(new(-20, -75, 5), low);
        AssertNear(new(20, 75, 25), high);
    }

    /// A railing along a stair: what stands upright still does, and what lay flat is lit as the slope that it became.
    [Fact]
    public void A_sloped_piece_climbs_and_keeps_its_upright_sides()
    {
        using var nif = Read(Written(new([new Part("table", P(0, 0, 100), P(0, 0, 90), Own: true, Slope: [0, 0.5f])])));
        var shape = Assert.Single(nif.GetShapes());
        // Turned, it is 40 wide and 100 long.
        var corners = Corners(nif, shape);
        Assert.All(corners, c => Assert.Contains(c.Z - 100 - 0.5f * c.Y, new[] { 0f, 40f }, new Near()));
        Assert.All(corners, c => Assert.Equal(20, MathF.Abs(c.X), 2));
        var square = Vector3.Normalize(new(0, -0.5f, 1));
        Assert.All(nif.GetNormalsForShape(shape), n => AssertNear(square, new(n.x, n.y, n.z)));
        // Its faces still look outwards: nothing was turned over.
        var middle = corners.Aggregate(Vector3.Zero, (sum, c) => sum + c) / corners.Count;
        Assert.All(corners.Chunk(3), t => Assert.True(Vector3.Dot(Vector3.Cross(t[1] - t[0], t[2] - t[0]), (t[0] + t[1] + t[2]) / 3 - middle) > 0));
    }

    sealed class Near : IEqualityComparer<float>
    {
        public bool Equals(float one, float other) => MathF.Abs(one - other) < 0.02f;
        public int GetHashCode(float value) => 0;
    }

    [Theory]
    [InlineData("\"stretch\": [1, 2]", "stretch")]
    [InlineData("\"stretch\": [1, 0, 1]", "stretch")]
    [InlineData("\"stretch\": [1, -1, 1]", "stretch")]
    [InlineData("\"slope\": [1]", "slope")]
    public void A_faulty_stretch_or_slope_is_refused(string field, string named)
    {
        string file = Path.Combine(folder, "bent.json");
        File.WriteAllText(file, $$"""{ "parts": [{ "mesh": "table", "at": [0, 0, 0], {{field}} }] }""");
        Assert.Contains(named, Assert.Throws<InvalidOperationException>(() => Recipe.Load(file)).Message);
    }

    [Fact]
    public void Flats_of_the_same_texture_make_one_shape()
    {
        WriteTexture(@"textures\wood.dds", @"textures\wood_n.dds");
        Flat Square(float x, string texture) => new([P(x, 0, 0), P(x + 10, 0, 0), P(x + 10, 0, 10), P(x, 0, 10)], texture);
        using var nif = Read(Written(new(Flats: [Square(0, "stone"), Square(20, "wood"), Square(40, "stone")])));
        Assert.Equal(new[] { 2 * 3, 4 * 3 }, nif.GetShapes().Select(s => Corners(nif, s).Count).Order());
        Assert.Equal(50, nif.GetShapes().SelectMany(s => Corners(nif, s)).Max(p => p.X), 2);
    }

    [Fact]
    public void The_texture_is_laid_upright_from_the_offset()
    {
        var flat = new Flat(new[] { P(0, 0, 0), P(128, 0, 0), P(128, 0, 64), P(0, 0, 64) }, "stone", Tile: 128, Offset: new[] { 0.25f, 0.5f });
        using var nif = Read(Written(new(Flats: new[] { flat })));
        var shape = nif.GetShapes()[0];
        var (points, uvs) = (nif.GetVertsForShape(shape), nif.GetUvsForShape(shape));
        for (int i = 0; i < points.Count; i++)
        {
            Assert.Equal(points[i].x / 128 + 0.25f, uvs[i].u, 3);
            Assert.Equal(-points[i].z / 128 + 0.5f, uvs[i].v, 3);
        }
    }

    [Theory]
    [InlineData("""{ "flats": [{ "corners": [[0, 0, 0], [10, 0, 0]], "texture": "stone" }] }""")]
    [InlineData("""{ "flats": [{ "corners": [[0, 0, 0], [10, 0, 0], [10, 0, 10]] }] }""")]
    [InlineData("""{ "flats": [{ "corners": [[0, 0, 0], [10, 0, 0], [10, 0, 10], [0, 5, 10]], "texture": "stone" }] }""")]
    [InlineData("""{ "flats": [{ "corners": [[0, 0, 0], [10, 0, 10], [10, 0, 0], [0, 0, 10]], "texture": "stone" }] }""")]
    [InlineData("""{ "flats": [{ "corners": [[0, 0, 0], [10, 0, 0], [20, 0, 0]], "texture": "stone" }] }""")]
    [InlineData("""{ "glows": [{ "texture": "map", "size": [10] }] }""")]
    [InlineData("""{ "glows": [{ "texture": "map", "size": [10, 10], "uv": [0, 0, 1] }] }""")]
    [InlineData("""{ "glows": [{ "texture": "map", "size": [10, 10], "cutout": 300 }] }""")]
    [InlineData("""{ "flats": [{ "corners": [[0, 0, 0], [10, 0, 0], [10, 0, 10]], "skin": "MarbleWhite", "glass": { "opacity": 0.4, "reflection": "cubemaps/shinyglass_e" } }] }""")]
    [InlineData("""{ "flats": [{ "corners": [[0, 0, 0], [10, 0, 0], [10, 0, 10]], "texture": "stone", "glass": { "opacity": 0.4, "edge": 0.8, "reflection": "cubemaps/shinyglass_e" } }] }""")]
    public void A_faulty_flat_or_glow_is_refused(string text)
    {
        string file = Path.Combine(folder, "faulty.json");
        File.WriteAllText(file, text);
        Assert.ThrowsAny<Exception>(() => Recipe.Load(file));
    }

    [Fact]
    public void A_texture_that_the_game_does_not_have_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => Written(new(Flats: new[] { new Flat(new[] { P(0, 0, 0), P(10, 0, 0), P(10, 0, 10) }, "nothing") })));

    [Fact]
    public void A_glow_shows_its_part_of_the_picture_unlit_and_from_both_sides()
    {
        using var nif = Read(Written(new(Glows: new[] { new Glow("map", new float[] { 100, 50 }, new[] { 0.1f, 0.2f, 0.9f, 0.7f }, 200, 1.5f) })));
        var shape = Assert.Single(nif.GetShapes());
        var header = nif.GetHeader();
        var shader = Assert.IsType<BSEffectShaderProperty>(header.GetBlockById(header.GetBlockID(nif.GetShader(shape))));
        Assert.True(shader.IsDoubleSided());
        Assert.Equal(1u, shader.shaderFlags2 & 1); // it hides what is behind it
        Assert.Equal(@"textures\map.dds", shader.sourceTexture.get());
        Assert.Equal((1f, 1f, 1f, 1f), (shader.baseColor.r, shader.baseColor.g, shader.baseColor.b, shader.baseColor.a));
        Assert.Equal(1.5f, shader.baseColorScale);
        var alpha = nif.GetAlphaProperty(shape);
        Assert.Equal(200, alpha.threshold);
        Assert.Equal(0x200, alpha.flags & 0x201); // tested, not blended

        var (points, uvs) = (nif.GetVertsForShape(shape), nif.GetUvsForShape(shape));
        for (int i = 0; i < points.Count; i++)
        {
            Assert.Equal(0, points[i].z);
            Assert.Equal(points[i].x < 0 ? 0.1f : 0.9f, uvs[i].u, 3); // kept on 16 bits
            Assert.Equal(points[i].y > 0 ? 0.2f : 0.7f, uvs[i].v, 3);
        }
        AssertNear(new(-50, -25, 0), Solid.Bounds(Corners(nif, shape)).Low);
        AssertNear(new(50, 25, 0), Solid.Bounds(Corners(nif, shape)).High);
    }

    [Fact]
    public void A_texture_of_one_colour_reads_back_as_that_colour()
    {
        string file = Path.Combine(folder, "plain.dds");
        new TextureRecipe(new[] { 8, 4 }, new[] { 255, 128, 0, 0 }).Write(file);
        using var image = Pfim.Pfimage.FromFile(file);
        Assert.Equal((8, 4), (image.Width, image.Height));
        Assert.Equal(Pfim.ImageFormat.Rgba32, image.Format);
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                int at = y * image.Stride + x * 4;
                Assert.Equal((0, 130, 255, 0), (image.Data[at], image.Data[at + 1], image.Data[at + 2], image.Data[at + 3])); // blue, green, red, alpha; green on six bits
            }
    }

    [Fact]
    public void The_clear_texture_hides_everything_it_is_laid_on()
    {
        var (recipe, built) = Outputs.Of(Assets).Single(r => r.Built == @"textures\BSC\Clear.dds");
        string file = Path.Combine(folder, built);
        TextureRecipe.Load(recipe).Write(file);
        using var image = Pfim.Pfimage.FromFile(file);
        Assert.Equal((4, 4), (image.Width, image.Height));
        Assert.All(Enumerable.Range(0, 16), i => Assert.Equal(0, image.Data[i / 4 * image.Stride + i % 4 * 4 + 3]));
    }

    [Theory]
    [InlineData("{ \"size\": [6, 4], \"colour\": [0, 0, 0, 0] }")]
    [InlineData("{ \"size\": [4, 4], \"colour\": [0, 0, 0] }")]
    [InlineData("{ \"size\": [4, 4], \"colour\": [0, 0, 0, 256] }")]
    public void A_faulty_texture_recipe_is_refused(string text)
    {
        string file = Path.Combine(folder, "faulty.json");
        File.WriteAllText(file, text);
        Assert.ThrowsAny<Exception>(() => TextureRecipe.Load(file));
    }

    [Fact]
    public void The_star_of_the_way_back_is_light_that_the_player_points_at_and_walks_through()
    {
        WayBack.Write(new MeshWriter(files), folder, _ => { });
        // L_NONCOLLIDABLE, the layer of the flowers that the player picks and walks through.
        Assert.Equal([15], meshes[WayBack.Model].UsedLayers);

        using var nif = new NifFile(new vectoruchar(File.ReadAllBytes(Path.Combine(folder, WayBack.Model))));
        var header = nif.GetHeader();
        var shapes = nif.GetShapes().Select(s =>
        {
            var shader = Assert.IsType<BSEffectShaderProperty>(header.GetBlockById(header.GetBlockID(nif.GetShader(s))));
            Assert.Equal(WayBack.Picture, nif.GetTexturePathByIndex(s, 0));
            return (nif.GetAlphaProperty(s)?.flags ?? -1, shader.shaderFlags2);
        }).ToList();
        // The crystal hides what is behind it; the glows are added to it, from both sides, without writing the depths.
        Assert.Equal([(-1, 0x21u), (4109, 0x30u)], shapes);

        using var picture = Pfim.Pfimage.FromFile(Path.Combine(folder, WayBack.Picture));
        Assert.Equal((1024, 1024), (picture.Width, picture.Height));
        Assert.Equal(255, picture.Data[900 * picture.Stride + 900 * picture.BitsPerPixel / 8]); // the plain white of the crystal
    }

    [Fact]
    public void Someone_has_looked_at_the_star_of_the_way_back() =>
        Assert.NotNull(Reviews.Load(Path.Combine(Repository.Tools, "scenery", "models.json"))[WayBack.Model.ToLowerInvariant()]);

    // ---- The golden Skyshards

    void WriteGold()
    {
        WriteTexture(@"textures\clutter\gold01.dds", @"textures\clutter\gold01_n.dds", @"textures\cubemaps\bronze_e.dds");
        GoldShards.Write(new MeshWriter(files), GoldShards.Layout(Assets), folder, _ => { });
    }

    /// <summary>One bunch around each crystal of the hold, where the works stand it on the map, and nothing that the player could hit in its place.</summary>
    [Fact]
    public void The_gold_of_a_hold_stands_around_each_of_its_crystals_and_stops_nothing()
    {
        WriteGold();
        Assert.Equal(ShardMapWriter.OnMap, GoldShards.OnMap);
        Assert.Equal(@"meshes\" + ShardMapWriter.LargeGold, GoldShards.Large);
        var one = Corners(GoldShards.Large);
        var map = ShardMapWriter.Map.Read();
        foreach (var hold in map.Whole.Select(w => w.Key))
        {
            Assert.Equal(@"meshes\" + ShardMapWriter.GoldModel(hold), GoldShards.ModelOf(hold));
            var crystals = map.Crystals.Where(c => c.Key.TrimEnd("0123456789".ToCharArray()) == hold).ToList();
            var (low, high) = Solid.Bounds(Corners(GoldShards.ModelOf(hold)));
            var bounds = ShardMapWriter.GoldBoundsAround(crystals.Select(c => c.Position));
            Assert.Equal(one.Count * crystals.Count, Corners(GoldShards.ModelOf(hold)).Count);
            Assert.True(low.X >= bounds.First.X && low.Y >= bounds.First.Y && low.Z >= bounds.First.Z && high.X <= bounds.Second.X && high.Y <= bounds.Second.Y && high.Z <= bounds.Second.Z, $"{hold}: {low} {high}");
            var corners = Corners(GoldShards.ModelOf(hold)).Select(p => new Vector2(p.X, p.Y)).ToList();
            Assert.All(crystals, c => Assert.InRange(corners.Count(p => Vector2.Distance(p, new(c.At[0], c.At[1])) < 40 * GoldShards.OnMap), one.Count, int.MaxValue));
        }
        // It stands on a bookcase: nothing of it goes through the top.
        Assert.InRange(Solid.Bounds(one).Low.Z, -9, -8.9f);
        Assert.All(one.Where(p => p.Z < 0), p => Assert.True(MathF.Abs(p.Y) * map.Whole[0].Scale < 17.5f, $"{p} hangs over the edge of the bookcase"));
        foreach (string model in map.Whole.Select(w => GoldShards.ModelOf(w.Key)).Append(GoldShards.Large)) Assert.Empty(meshes[model].UsedLayers);

        List<Vector3> Corners(string model) => meshes[model].Parts.SelectMany(p => p.Corners).ToList();
    }

    /// <summary>The gold is turned by the builder of the models, the crystal inside by the game: the other way round, the crystal would stick out of it.</summary>
    [Fact]
    public void The_gold_is_turned_as_the_game_turns_the_crystal_inside()
    {
        var crystals = ShardMapWriter.Map.Read().Crystals;
        Assert.Contains(crystals, c => MathF.Abs(MathF.Sin(c.Rotation.Z)) > .5f);
        foreach (var (hold, places) in GoldShards.Places(GoldShards.Layout(Assets)))
        {
            var own = crystals.Where(c => c.Key.TrimEnd("0123456789".ToCharArray()) == hold).ToList();
            Assert.Equal(own.Count, places.Count);
            foreach (var (crystal, place) in own.Zip(places))
            {
                var corner = new Vector3(28, -13, 48);
                AssertNear(Vector3.Transform(corner * ShardMapWriter.OnMap, CastleAudit.Placing.Turning(crystal.Rotation)) + CastleAudit.Placing.ToVector(crystal.Position), Vector3.Transform(corner, place));
            }
        }
    }

    /// <summary>Opaque, lit by itself and without a clock: nothing of the violet crystal inside shows through, and nothing has to run for the hold to look finished.</summary>
    [Fact]
    public void The_gold_is_opaque_shines_by_itself_and_never_moves()
    {
        WriteGold();
        using var nif = new NifFile(new vectoruchar(File.ReadAllBytes(Path.Combine(folder, GoldShards.Large))));
        var header = nif.GetHeader();
        var shape = Assert.Single(nif.GetShapes());
        Assert.Null(nif.GetAlphaProperty(shape));
        var shader = Assert.IsType<BSLightingShaderProperty>(header.GetBlockById(header.GetBlockID(nif.GetShader(shape))));
        Assert.True(shader.emissiveMultiple >= 1);
        Assert.True(shader.emissiveColor.x > 2 * shader.emissiveColor.z, "that light is not gold");
        Assert.All(Enumerable.Range(0, (int)header.GetNumBlocks()), i => Assert.DoesNotContain("Controller", header.GetBlockTypeStringById((uint)i)));
        // From the game itself, never from the repository nor from the Skyshards mod.
        Assert.All(Enumerable.Range(0, 9).Select(i => nif.GetTexturePathByIndex(shape, (uint)i)).Where(t => t.Length > 0), t => Assert.True(files.Has(t), t));
    }

    [Fact]
    public void Someone_has_looked_at_the_golden_Skyshards()
    {
        var reviews = Reviews.Load(Path.Combine(Repository.Tools, "scenery", "models.json"));
        Assert.All(ShardMapWriter.Map.Read().Whole.Select(w => GoldShards.ModelOf(w.Key)).Append(GoldShards.Large), m => Assert.NotNull(reviews[m.ToLowerInvariant()]));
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

    /// BSC_Glass copies this material. It is the one of the wayshrine water used before, except for a light of its own that no animation of the shape brings back.
    [Fact]
    public void The_glass_template_is_the_wayshrine_water_without_a_light()
    {
        var recipe = Recipe.Load(Path.Combine(Assets, "meshes", "BSC", "Glass", "GlassTemplate.json"));
        foreach (var flat in recipe.Flats) WriteTexture(flat.ColourPath, flat.NormalsPath, flat.Glass.ReflectionPath);
        var mesh = Written(recipe);
        Assert.Empty(mesh.Collision);
        using var nif = Read(mesh);
        var shape = Assert.Single(nif.GetShapes());
        Assert.Equal("Flat 0", shape.name.get()); // BSC_GlassTemplate gives its texture to that name
        var shader = Lighting(nif, shape);
        Assert.Equal(1u, shader.GetShaderType());
        Assert.Equal(0.42f, shader.alpha, 3);
        Assert.Equal(1, shader.environmentMapScale);
        Assert.Equal((0x82400380u, 0x8001u), (shader.shaderFlags1, shader.shaderFlags2)); // one-sided, depth written
        Assert.Equal((3.4388f, 3.4388f), (MathF.Round(shader.uvScale.u, 4), MathF.Round(shader.uvScale.v, 4)));
        Assert.Equal((0f, 0f, 0f, 0f), (shader.emissiveColor.x, shader.emissiveColor.y, shader.emissiveColor.z, shader.emissiveMultiple));
        Assert.Equal(@"textures\cubemaps\shinyglass_e.dds", nif.GetTexturePathByIndex(shape, 4));
        Assert.True(shape.HasNormals());
    }

    [Theory]
    [InlineData("""{ "opacity": 1, "reflection": "stone" }""")]
    [InlineData("""{ "opacity": 0, "reflection": "stone" }""")]
    [InlineData("""{ "opacity": 0.5 }""")]
    [InlineData("""{ "opacity": 0.5, "reflection": "stone", "repeat": 0 }""")]
    public void A_faulty_glass_is_refused(string glass)
    {
        string file = Path.Combine(folder, "faulty.json");
        File.WriteAllText(file, """{ "flats": [{ "corners": [[0, 0, 0], [10, 0, 0], [10, 0, 10]], "texture": "stone", "glass": GLASS }] }""".Replace("GLASS", glass));
        Assert.Throws<InvalidOperationException>(() => Recipe.Load(file));
    }

    /// The books of the Great Library that the player does not have: no script has to touch them.
    [Fact]
    public void A_part_of_glass_is_one_shape_that_blends_by_itself()
    {
        var glass = new GlassLook(0.42f, "map", 2, "stone", "stone_n");
        var mesh = Written(new Recipe([new Part("rod", [1, 2, 3], Own: true, Glass: glass)]));
        using var nif = Read(mesh);
        var shape = Assert.Single(nif.GetShapes());
        var shader = Lighting(nif, shape);
        Assert.Equal((1u, 0.42f), (shader.GetShaderType(), shader.alpha));
        Assert.Equal((0x82400380u, 0x8001u), (shader.shaderFlags1, shader.shaderFlags2));
        Assert.Equal(4333, nif.GetAlphaProperty(shape).flags); // as the glass of the alchemy table
        Assert.Equal(new[] { @"textures\stone.dds", @"textures\stone_n.dds", @"textures\map.dds" }, new uint[] { 0, 1, 4 }.Select(i => nif.GetTexturePathByIndex(shape, i)));
        Assert.True(shape.HasNormals());
        var (low, high) = Solid.Bounds(Corners(nif, shape));
        AssertNear(new(0, -28, 2), low);
        AssertNear(new(2, 12, 4), high);
        Assert.NotEmpty(mesh.Collision); // the crosshair meets it
    }

    /// <summary>One material for all of it, and its corners say where it is thick: whole along the edges of its box, fainter in the middle of its faces.</summary>
    [Fact]
    public void Glass_with_an_edge_is_stronger_there_than_on_its_faces()
    {
        string file = Path.Combine(folder, "meshes", "rod.nif");
        using (var rod = new NifFile(new vectoruchar(File.ReadAllBytes(file))))
        {
            foreach (var part in rod.GetShapes()) rod.SetTextureSlot(part, @"textures\embossed_n.dds", 1);
            rod.Save(file);
        }
        var mesh = Written(new Recipe([new Part("rod", [0, 0, 0], Own: true, Glass: new GlassLook(0.2f, "map", 1, "stone", Edge: 0.8f, Rim: 0.5f))]));
        using var nif = Read(mesh);
        var shape = Assert.Single(nif.GetShapes());
        var shader = Lighting(nif, shape);
        Assert.Equal(0.8f, shader.alpha);
        Assert.Equal((0x82400389u, 0x8021u), (shader.shaderFlags1, shader.shaderFlags2)); // the glass above, with highlights and the opacity of its corners
        Assert.Equal(4333, nif.GetAlphaProperty(shape).flags);
        Assert.Equal(@"textures\embossed_n.dds", nif.GetTexturePathByIndex(shape, 1)); // its own relief

        using var colours = new nifly.vectorColor4();
        Assert.True(nif.GetColorsForShape(shape, colours));
        var corners = nif.GetVertsForShape(shape).Select(v => new Vector3(v.x, v.y, v.z)).ToList();
        var (low, high) = Solid.Bounds(corners);
        Assert.Equal(corners.Count, colours.Count);
        var opacity = corners.Zip(colours, (at, colour) => (Sides: Enumerable.Range(0, 3).Count(a => MathF.Min(at[a] - low[a], high[a] - at[a]) < 0.01f), Seen: colour.a * shader.alpha)).ToList();
        Assert.All(opacity.Where(o => o.Sides >= 2), o => Assert.InRange(o.Seen, 0.79f, 0.81f));
        Assert.Contains(opacity, o => o.Sides == 1 && MathF.Abs(o.Seen - 0.2f) < 0.01f);
        Assert.All(opacity, o => Assert.InRange(o.Seen, 0.19f, 0.81f));
    }

    /// <summary>The points of a gem are painted, and the glass of a cast would keep their colour. How opaque they are stays.</summary>
    [Theory]
    [InlineData(true, 1, .1f, .2f)]
    [InlineData(false, 1, 1, 1)]
    public void A_piece_may_lose_the_colours_of_its_points(bool keeps, float red, float green, float blue)
    {
        WriteModel("gem", ("Gem", new(-5, -5, 0), new(5, 5, 10)));
        string file = Path.Combine(folder, "meshes", "gem.nif");
        using (var nif = new NifFile(new vectoruchar(File.ReadAllBytes(file))))
        {
            var shape = nif.GetShapes().Single();
            shape.SetVertexColors(true);
            var painted = new vectorColor4();
            for (int i = 0; i < shape.GetNumVertices(); i++) painted.Add(new Color4(1, .1f, .2f, .5f));
            nif.SetColorsForShape(shape, painted);
            nif.Save(file);
        }
        Written(new([new("gem", P(0, 0, 0), Colours: keeps)]));
        using var built = Read(null);
        var tints = MeshReader.Tints(built, built.GetShapes().Single());
        Assert.All(tints, t =>
        {
            Assert.Equal((red, green, blue), (t.r, t.g, t.b), (a, b) => MathF.Abs(a.Item1 - b.Item1) + MathF.Abs(a.Item2 - b.Item2) + MathF.Abs(a.Item3 - b.Item3) < .02f);
            Assert.Equal(.5f, t.a, .01f);
        });
        Assert.Equal(!keeps, GlassShapes.Read(File.ReadAllBytes(BuiltFile)).Select(n => n.Shape).Single(s => s != null).Colour < GlassShapes.Shape.Coloured);
    }

    [Theory]
    [InlineData("""{ "mesh": "rod", "at": [0, 0, 0], "glass": { "opacity": 0.4, "edge": 0.3, "reflection": "map", "texture": "stone" } }""")]
    [InlineData("""{ "mesh": "rod", "at": [0, 0, 0], "glass": { "opacity": 0.4, "edge": 0.8, "rim": 0, "reflection": "map", "texture": "stone" } }""")]
    [InlineData("""{ "mesh": "rod", "at": [0, 0, 0], "glass": { "opacity": 0.4, "reflection": "map" } }""")]
    [InlineData("""{ "mesh": "rod", "at": [0, 0, 0], "glass": { "opacity": 2, "reflection": "map", "texture": "stone", "normals": "stone_n" } }""")]
    [InlineData("""{ "mesh": "rod", "at": [0, 0, 0], "detail": 0.5, "glass": { "opacity": 0.4, "reflection": "map", "texture": "stone", "normals": "stone_n" } }""")]
    public void A_faulty_part_of_glass_is_refused(string part)
    {
        string file = Path.Combine(folder, "faulty.json");
        File.WriteAllText(file, """{ "parts": [PART] }""".Replace("PART", part));
        Assert.Throws<InvalidOperationException>(() => Recipe.Load(file));
    }

    /// The end of a column of the Collection Hall (SERuinsRmPartition01Endcap01) has a plinth that the walls it ends (SERuinsRmWall01,
    /// SERuinsRmCorIn01) do not have: from |x| = 92 to the outline of the plinth, its back at y = 0 is open, and the room shows through.
    [Fact]
    public void The_endcap_seal_closes_the_back_of_the_plinth_without_showing_beyond_it()
    {
        var recipe = Recipe.Load(Path.Combine(Assets, "meshes", "BSC", "Seals", "EndcapSeal.json"));
        foreach (var flat in recipe.Flats) WriteTexture(flat.ColourPath, flat.NormalsPath);
        var mesh = Written(recipe);
        Assert.Empty(mesh.Collision);
        using var nif = Read(mesh);
        var (back, returns) = (new List<Vector3>(), new List<Vector3>());
        foreach (var triangle in nif.GetShapes().SelectMany(s => Corners(nif, s)).Chunk(3))
        {
            var facing = Vector3.Normalize(Vector3.Cross(triangle[1] - triangle[0], triangle[2] - triangle[0]));
            if (Vector3.Distance(facing, -Vector3.UnitY) < 1e-3f) back.AddRange(triangle);
            else if (triangle.All(p => MathF.Abs(p.X) is > 91 and < 92 && Vector3.Distance(facing, Vector3.UnitX * MathF.Sign(p.X)) < 1e-3f)) returns.AddRange(triangle);
            else Assert.Fail($"a triangle of the seal faces {facing}, neither the chapels nor away from the wall");
        }
        Assert.All(back, p => Assert.InRange(p.Y, 0.01f, 0.25f)); // just inside the cap
        Assert.All(back, p => Assert.True(MathF.Abs(p.X) <= Plinth(p.Z) + 0.01f, $"{p} sticks out of the plinth"));
        Assert.All(returns, p => Assert.InRange(p.Y, -2.5f, 0.25f)); // inside the wall, but for the gap up to the seal
        float seal = back.Max(p => p.Y);

        for (float z = 0.5f; z < 72; z += 1)
            foreach (float side in new[] { -1f, 1f })
            {
                for (float x = 92.25f; x < Plinth(z); x += 0.5f)
                    Assert.True(Covered(back, side * x, z, p => p.X), $"the back of the plinth is open at x {side * x}, z {z}");
                // Between the end of the wall at y = 0 and the seal, a glance along the wall would pass.
                for (float y = 0.005f; y < seal; y += 0.01f)
                    Assert.True(Covered(returns.Where(p => MathF.Sign(p.X) == side).ToList(), y, z, p => p.Y), $"the end of the wall is open at side {side}, y {y}, z {z}");
            }
    }

    /// Half-width of the plinth at its back, measured on the model of the game; 92 above it, as the wall.
    static float Plinth(float z) => z <= 60 ? 124 : z <= 64 ? 124 - (z - 60) : z <= 68 ? 108 : z <= 72 ? 108 - (z - 68) : 92;

    /// Whether a triangle holds the point, seen along the axis that is left out.
    static bool Covered(IReadOnlyList<Vector3> triangles, float across, float z, Func<Vector3, float> axis)
    {
        var p = new Vector2(across, z);
        for (int i = 0; i < triangles.Count; i += 3)
        {
            var (a, b, c) = (new Vector2(axis(triangles[i]), triangles[i].Z), new Vector2(axis(triangles[i + 1]), triangles[i + 1].Z), new Vector2(axis(triangles[i + 2]), triangles[i + 2].Z));
            float Side(Vector2 from, Vector2 to) => (to.X - from.X) * (p.Y - from.Y) - (to.Y - from.Y) * (p.X - from.X);
            var (ab, bc, ca) = (Side(a, b), Side(b, c), Side(c, a));
            if ((ab >= 0 && bc >= 0 && ca >= 0) || (ab <= 0 && bc <= 0 && ca <= 0)) return true;
        }
        return false;
    }

    static string Assets => Path.Combine(Repository.Tools, "..", "assets");

    (Vector3 Low, Vector3 High) Built(params Part[] parts) => Assembly.Build(new(parts), meshes).Boxes.Single();

    Mesh Written(Recipe recipe)
    {
        new MeshWriter(files).Write("built", Assembly.Build(recipe, meshes), BuiltFile);
        return MeshReader.Read(File.ReadAllBytes(BuiltFile));
    }

    string BuiltFile => Path.Combine(folder, "built.nif");

    /// The model that was just written, as nifly reads it.
    NifFile Read(Mesh _) => new(new vectoruchar(File.ReadAllBytes(BuiltFile)));

    static float[] P(float x, float y, float z) => new[] { x, y, z };

    /// Three corners per triangle, in their order.
    static List<Vector3> Corners(NifFile nif, NiShape shape)
    {
        var (points, faces) = (nif.GetVertsForShape(shape), new vectorTriangle());
        shape.GetTriangles(faces);
        return faces.SelectMany(f => new[] { f.p1, f.p2, f.p3 }).Select(i => new Vector3(points[i].x, points[i].y, points[i].z)).ToList();
    }

    static BSLightingShaderProperty Lighting(NifFile nif, NiShape shape)
    {
        var header = nif.GetHeader();
        return Assert.IsType<BSLightingShaderProperty>(header.GetBlockById(header.GetBlockID(nif.GetShader(shape))));
    }

    void WriteTexture(params string[] paths)
    {
        foreach (var path in paths)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, path)));
            File.WriteAllBytes(Path.Combine(folder, path), Array.Empty<byte>());
        }
    }

    void WriteModel(string name, params (string Name, Vector3 Low, Vector3 High)[] shapes) => WriteModel(folder, name, shapes);

    internal static void WriteModel(string folder, string name, params (string Name, Vector3 Low, Vector3 High)[] shapes)
    {
        using var nif = new NifFile();
        nif.CreateNamedBSFadeNode(NiVersion.getSSE(), name);
        foreach (var shape in shapes)
        {
            var (corners, normals, uvs, faces) = (new vectorVector3(), new vectorVector3(), new vectorVector2(), new vectorTriangle());
            foreach (var corner in Solid.Box(shape.Low, shape.High))
            {
                corners.Add(new nifly.Vector3(corner.X, corner.Y, corner.Z));
                normals.Add(new nifly.Vector3(0, 0, 1));
                uvs.Add(new nifly.Vector2(0, 0));
            }
            for (int i = 0; i < corners.Count; i += 3) faces.Add(new Triangle((ushort)i, (ushort)(i + 1), (ushort)(i + 2)));
            nif.CreateShapeFromData(shape.Name, corners, faces, uvs, normals);
        }
        Directory.CreateDirectory(Path.Combine(folder, "meshes"));
        nif.Save(Path.Combine(folder, "meshes", name + ".nif"));
    }

    /// A flat square of n by n cells, two faces each, whose faces share their points.
    void WriteSheet(string name, int n)
    {
        using var nif = new NifFile();
        nif.CreateNamedBSFadeNode(NiVersion.getSSE(), name);
        var (corners, normals, uvs, faces) = (new vectorVector3(), new vectorVector3(), new vectorVector2(), new vectorTriangle());
        for (int i = 0; i < (n + 1) * (n + 1); i++)
        {
            corners.Add(new nifly.Vector3(i % (n + 1), i / (n + 1), 0));
            normals.Add(new nifly.Vector3(0, 0, 1));
            uvs.Add(new nifly.Vector2(i % (n + 1) / (float)n, i / (n + 1) / (float)n));
        }
        for (int i = 0; i < n * n; i++)
        {
            int a = i / n * (n + 1) + i % n, d = a + n + 1;
            faces.Add(new Triangle((ushort)a, (ushort)(a + 1), (ushort)(d + 1)));
            faces.Add(new Triangle((ushort)a, (ushort)(d + 1), (ushort)d));
        }
        nif.CreateShapeFromData("sheet", corners, faces, uvs, normals);
        Directory.CreateDirectory(Path.Combine(folder, "meshes"));
        nif.Save(Path.Combine(folder, "meshes", name + ".nif"));
    }

    /// Havok keeps a skin of 0.7 units around a box, that the box itself leaves room for.
    const float Skin = 1.5f;

    static void AssertNear(Vector3 expected, Vector3 found, float gap = 0.05f) => Assert.True(Vector3.Distance(expected, found) < gap, $"expected {expected}, found {found}");
}
