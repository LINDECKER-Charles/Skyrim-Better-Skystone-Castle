using System.IO;
using System.Numerics;
using CastleContainers;
using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>The defects of texture that a player notices, each rule with what breaks it and what comes near without breaking it.</summary>
public class DefectCheckTests
{
    const string Wood = @"textures\wood.dds", Stone = @"textures\stone.dds", Relief = @"textures\wood_n.dds";

    static readonly TextureScale Game = new(new Dictionary<string, TextureScale.Range> { [Wood] = new(12, 1 / 256f, 1 / 128f, 1.5f) });

    /// A board that faces up, 100 units square, its texture repeated so many units.
    static LitShape Board(string texture = Wood, float repeat = 200, float along = 1, LitShape.Finish look = null, string name = "Board")
    {
        Vector3[] corners = [new(0, 0, 0), new(100, 0, 0), new(100, 100, 0), new(0, 0, 0), new(100, 100, 0), new(0, 100, 0)];
        return new(0, name, corners, corners.Select(c => new Vector2(c.X / along, c.Y) / repeat).ToArray(), corners.Select(_ => Vector3.UnitZ).ToArray(), look ?? new(), Slots(texture, Relief));
    }

    static string[] Slots(params string[] files) => files.Concat(Enumerable.Repeat("", 8 - files.Length)).ToArray();

    static Worn Stands(LitShape shape, Vector3 at, string id = "000801:Ours.esp", string model = @"meshes\board.nif", string set = null, float scale = 1, float turn = 0) =>
        new(new Piece(id, "Board", model, Mesh.Empty, at, Piece.Rotation(turn, 0, 0), scale, true, false, false), shape, set);

    static IReadOnlyList<Defect> Flickers(params Worn[] room) => FlickerCheck.Find(room, (_, _) => true).ToList();

    [Fact]
    public void Two_textures_in_one_plane_flicker()
    {
        var found = Assert.Single(Flickers(Stands(Board(), Vector3.Zero), Stands(Board(Stone), new(50, 0, 0.02f))));
        Assert.Equal(5000, found.Size, 1f);
        Assert.Contains("lie in one plane over 5000 square units", found.Text);
    }

    /// Two slabs of one stone: its joints jump from one place to the other. Within one model, it is as its author drew it.
    [Fact]
    public void One_texture_drawn_in_two_places_flickers()
    {
        var floor = Stands(Board(), Vector3.Zero);
        Assert.Equal(5000, Assert.Single(Flickers(floor, Stands(Board(), new(50, 0, 0), id: "000802:Ours.esp"))).Size, 1f);
        Assert.Equal(10000, Assert.Single(Flickers(floor, Stands(Board(repeat: 100), Vector3.Zero, id: "000802:Ours.esp"))).Size, 1f);
        Assert.Empty(Flickers(floor, Stands(Board(), new(50, 0, 0))));
    }

    /// <summary>Two walls a hair apart share no X, or no Y: the walls and the pillars beside the doors of the armory.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Two_walls_a_hair_apart_flicker(int axis)
    {
        LitShape Wall(string texture) => new(0, "Wall", Board().Corners.Select(c => axis == 0 ? new Vector3(0, c.X, c.Y) : new Vector3(c.Y, 0, c.X)).ToArray(), Board().TextureAt, Board().Normals, new(), Slots(texture, Relief));
        var away = axis == 0 ? Vector3.UnitX : Vector3.UnitY;
        Assert.Equal(10000, Assert.Single(Flickers(Stands(Wall(Wood), Vector3.Zero), Stands(Wall(Stone), away * 0.001f))).Size, 1f);
        Assert.Empty(Flickers(Stands(Wall(Wood), Vector3.Zero), Stands(Wall(Stone), away * 0.08f)));
    }

    [Fact]
    public void What_comes_near_a_flicker()
    {
        var floor = Stands(Board(), Vector3.Zero);
        Assert.Empty(Flickers(floor, Stands(Board(Stone), new(0, 0, 0.08f)))); // A cloth on a table of the game.
        Assert.Empty(Flickers(floor, Stands(Board(), Vector3.Zero, id: "000802:Ours.esp"))); // The same drawing: nobody sees which is drawn.
        Assert.Empty(Flickers(Stands(Board(repeat: 50), Vector3.Zero), Stands(Board(repeat: 50), new(50, 0, 0), id: "000802:Ours.esp"))); // One whole repeat further: the same again.
        Assert.Empty(Flickers(floor, Stands(Board(Stone), new(100, 0, 0)))); // Side by side.
        Assert.Empty(Flickers(floor, Stands(Board(Stone), new(0, 100, 0), turn: MathF.PI))); // Back to back.
        Assert.Empty(Flickers(floor, Stands(Board(Stone, look: new(IsDecal: true)), Vector3.Zero)));
        Assert.Empty(FlickerCheck.Find([floor, Stands(Board(Stone), Vector3.Zero)], (_, _) => false));
    }

    /// <summary>The wall and the pillar beside the doors of the armory: the door hides the middle of what they share, not the strip in front of it.</summary>
    [Fact]
    public void Two_faces_whose_middle_is_hidden()
    {
        Worn[] room = [Stands(Board(), Vector3.Zero), Stands(Board(Stone), Vector3.Zero)];
        var strip = Assert.Single(FlickerCheck.Find(room, (at, _) => at.X < 25));
        Assert.InRange(strip.Size, FlickerCheck.Least, 5000);
        Assert.Empty(FlickerCheck.Find(room, (at, _) => at.X < 1)); // Nothing but the edge.
    }

    static Piece Slab(string id, Vector3 at, string model = @"meshes\slab.nif") => new(id, "Slab", model, MiniModels.MeshOf(Solid.Box(new(0, 0, -20), new(100, 100, 0)).ToArray()), at, Matrix4x4.Identity, 1, true, false, false);

    static IReadOnlyList<Defect> Stacked(Vector3 second, string model = @"meshes\slab.nif", bool isArchitecture = true, bool isSeen = true) =>
        StackCheck.Find([Slab("000801:Ours.esp", Vector3.Zero), Slab("000802:Ours.esp", second, model)], _ => isArchitecture, (_, _) => isSeen).ToList();

    /// Our plugin lays some walls of the castle once more on the same spot. The castle has the defect without us; a piece of ours that meets the copy does not.
    [Fact]
    public void A_copy_on_the_spot_of_a_wall_of_the_castle_has_the_defects_of_the_castle()
    {
        Worn Of(string id, Vector3 at, bool isOurs) => Stands(Board(), at, id) is var worn ? worn with { Piece = worn.Piece with { IsOurs = isOurs } } : null;
        Worn neighbour = Of("000801:Castle.esp", Vector3.Zero, false), original = Of("000802:Castle.esp", new(50, 0, 0), false), copy = Of("000803:Ours.esp", new(50, 0, 0), true), beside = Of("000804:Ours.esp", new(60, 0, 0), true);
        IEnumerable<string> Ours(params Worn[] room) => Copies.Told(FlickerCheck.Find(room, (_, _) => true), room.Select(w => w.Piece).ToList()).Where(d => d.IsOurs).Select(d => d.Text);

        Assert.Empty(Ours(neighbour, original, copy));
        Assert.Single(Ours(neighbour, copy)); // The original is gone: the copy takes its place, and its defects.
        Assert.Equal(3, Ours(neighbour, original, beside, copy).Count()); // Ten units aside, it is a piece like the others, against each of the three.
    }

    /// A slab laid half into its neighbour, a little higher so that no two faces share a plane.
    [Fact]
    public void Slabs_sunk_into_one_another_are_refused() => Assert.Contains("% of it inside Slab [", Assert.Single(Stacked(new(40, 0, -3))).Text);

    [Fact]
    public void Slabs_a_hair_apart_are_refused() => Assert.Single(Stacked(new(40, 0, -0.7f)));

    [Fact]
    public void What_comes_near_a_stack()
    {
        Assert.Empty(Stacked(new(100, 0, 0))); // Side by side.
        Assert.Empty(Stacked(new(90, 0, -3))); // A joint: a tenth of it.
        Assert.Empty(Stacked(new(40, 0, 20))); // One on the other.
        Assert.Empty(Stacked(new(20, 0, 9))); // A platform that rises out of a floor by a step.
        Assert.Empty(Stacked(new(40, 0, -3), @"meshes\pillar.nif")); // A pillar goes through a floor.
        Assert.Empty(Stacked(new(40, 0, -3), isArchitecture: false)); // Two books in a heap.
        Assert.Empty(Stacked(new(40, 0, -3), isSeen: false));
    }

    static IReadOnlyList<Defect> Stretched(Worn worn, (int, int)? size = null) => StretchCheck.Find([worn], Game, _ => size).ToList();

    /// The game draws one repeat of that wood over 128 to 256 units.
    [Theory]
    [InlineData(200, null)]
    [InlineData(400, null)]
    [InlineData(500, "2.0 times too large")]
    [InlineData(80, null)]
    [InlineData(64, "2.0 times too small")]
    public void A_texture_drawn_out_of_the_sizes_of_the_game(float repeat, string problem)
    {
        var found = Stretched(Stands(Board(repeat: repeat), Vector3.Zero, model: @"meshes\bsc\board.nif"));
        if (problem == null) Assert.Empty(found);
        else Assert.Contains(problem, Assert.Single(found).Text.Replace(',', '.'));
    }

    [Fact]
    public void A_texture_longer_one_way_than_the_other() =>
        Assert.Contains("4.0 times longer", Assert.Single(Stretched(Stands(Board(repeat: 100, along: 4), Vector3.Zero, set: "BSC_Skin"))).Text.Replace(',', '.'));

    /// Its author chose the size of its texture; the scale of the reference is ours.
    [Fact]
    public void A_model_of_the_game_in_its_own_textures_is_judged_by_its_scale()
    {
        Assert.Empty(Stretched(Stands(Board(repeat: 600), Vector3.Zero)));
        Assert.Empty(Stretched(Stands(Board(repeat: 600), Vector3.Zero, scale: 1.6f)));
        Assert.Contains("at scale", Assert.Single(Stretched(Stands(Board(repeat: 200), Vector3.Zero, scale: 3))).Text);
        Assert.Empty(Stretched(Stands(Board(repeat: 200), Vector3.Zero, scale: 0.4f))); // Shrunk: finer grain, that hardly shows.
    }

    [Fact]
    public void A_texture_of_ours_has_no_size_in_the_game_but_enough_texels()
    {
        var wall = Stands(Board(@"textures\bsc\wall.dds", repeat: 256), Vector3.Zero, model: @"meshes\bsc\wall.nif");
        Assert.Empty(Stretched(wall, (1024, 1024)));
        Assert.Contains("texels per unit", Assert.Single(Stretched(wall, (256, 256))).Text);
    }

    static IReadOnlyList<string> Worn(LitShape shape, string set = null, string model = @"meshes\bsc\board.nif", string missing = null) =>
        SkinCheck.Find([Stands(shape, Vector3.Zero, set: set, model: model)], path => path != missing).Select(d => d.Text).ToList();

    [Fact]
    public void A_shape_with_all_its_files_and_directions() => Assert.Empty(Worn(Board()));

    [Fact]
    public void A_missing_file_shows_purple() => Assert.Contains("purple", Assert.Single(Worn(Board(), missing: Wood)));

    [Fact]
    public void A_shape_without_normal_map()
    {
        var bare = Board() with { Slots = Slots(Wood) };
        Assert.Contains("no normal map", Assert.Single(Worn(bare)));
        Assert.Contains("no normal map", Assert.Single(Worn(bare, "BSC_Skin", @"meshes\board.nif")));
        Assert.Empty(Worn(bare, model: @"meshes\board.nif")); // The game has a few.
    }

    [Fact]
    public void A_set_and_a_shader_that_do_not_go_together()
    {
        var reflecting = Board(look: new(Kind: 1));
        Assert.Contains("reads a cube map, and BSC_Skin has none", Assert.Single(Worn(reflecting, "BSC_Skin")));
        Assert.Contains("gives a cube map that the shader of the shape does not read", Assert.Single(Worn(Board() with { Slots = Slots(Wood, Relief, "", "", @"textures\cube.dds") }, "BSC_Skin")));
        Assert.Empty(Worn(reflecting with { Slots = Slots(Wood, Relief, "", "", @"textures\cube.dds") }, "BSC_Skin"));
    }

    /// What the record of a cast wears is only seen without the script that turns it to glass.
    [Theory]
    [InlineData("BSC_CollectionSpot", true)]
    [InlineData("BSC_UniqueSpot", true)]
    [InlineData("BSC_UniqueLedger", false)]
    public void The_empty_places_of_both_collections_are_casts(string script, bool isCast)
    {
        var plugin = new SkyrimMod(ModKey.FromFileName("Casts.esp"), SkyrimRelease.SkyrimSE);
        var spot = plugin.Activators.AddNew();
        spot.VirtualMachineAdapter = new() { Scripts = { new ScriptEntry { Name = script } } };
        Assert.Equal(isCast, GlassCheck.IsCast(new PlacedObject(plugin), spot));
    }

    [Fact]
    public void A_shape_of_ours_that_cannot_be_lit()
    {
        Assert.Contains("no normals", Assert.Single(Worn(Board() with { Normals = null })));
        Assert.Contains("no tangents", Assert.Single(Worn(Board(look: new(HasTangents: false)))));
        Assert.Contains("black", Assert.Single(Worn(Board(look: new(IsBlack: true)))));
        Assert.Empty(Worn(Board() with { Normals = null }, model: @"meshes\board.nif"));
    }

    /// A column of so many sides: facets when each side has its own light.
    static LitShape Column(int sides, bool smooth)
    {
        var (corners, normals) = (new List<Vector3>(), new List<Vector3>());
        Vector3 Way(float side) => new(MathF.Cos(side * MathF.Tau / sides), MathF.Sin(side * MathF.Tau / sides), 0);
        for (int i = 0; i < sides; i++)
            foreach (var (side, z) in new[] { (i, 0), (i + 1, 0), (i + 1, 100), (i, 0), (i + 1, 100), (i, 100) })
            {
                corners.Add(Way(side) * 30 + Vector3.UnitZ * z);
                normals.Add(smooth ? Way(side) : Way(i + 0.5f));
            }
        return new(0, "Own 0", corners.ToArray(), new Vector2[corners.Count], normals.ToArray(), new(), Slots(Wood, Relief));
    }

    [Theory]
    [InlineData(24, false, true)]
    [InlineData(24, true, false)]
    [InlineData(6, false, false)] // Six sides are edges, not a round.
    public void A_round_column_lit_side_by_side(int sides, bool smooth, bool found)
    {
        var column = Stands(Column(sides, smooth), Vector3.Zero, model: @"meshes\bsc\column.nif");
        Assert.Equal(found, FacetCheck.Find([column]).Any());
        Assert.Empty(FacetCheck.Find([column with { Shape = column.Shape with { Name = "Gem:0" } }])); // Copied from the game, as it is there.
    }

    /// A closed box of walls that look inside.
    static Vector3[] Walls()
    {
        var corners = Solid.Box(new(-400, -400, 0), new(400, 400, 300)).ToArray();
        // The faces of the box look outside or inside, one by one: all are turned to the middle.
        for (int i = 0; i < corners.Length; i += 3)
            if (Vector3.Dot(Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]), new Vector3(0, 0, 150) - corners[i]) < 0) (corners[i + 1], corners[i + 2]) = (corners[i + 2], corners[i + 1]);
        return corners;
    }

    static LitShape Wall(IEnumerable<Vector3> points, LitShape.Finish finish = null) => new(0, "Wall", points.ToArray(), new Vector2[points.Count()], null, finish ?? new(), Slots(Wood, Relief));

    /// Places all over the floor of the box.
    static IEnumerable<Vector3> Walk() => Enumerable.Range(0, 25).Select(i => new Vector3(i % 5 * 128 - 256, i / 5 * 128 - 256, 0));

    /// Someone walks in the box; one of its walls may look the other way, or be missing.
    static IReadOnlyList<Defect> SeenIn(bool turned = false, bool open = false, LitShape.Finish look = null)
    {
        var corners = Walls();
        bool IsWall(int i) => corners[i].X > 399 && corners[i + 1].X > 399 && corners[i + 2].X > 399;
        var faces = Enumerable.Range(0, corners.Length / 3).Select(i => 3 * i).ToLookup(IsWall, i => corners[i..(i + 3)]);
        var room = new List<Worn> { Stands(Wall(faces[false].SelectMany(f => f)), Vector3.Zero) };
        if (!open) room.Add(Stands(Wall(faces[true].SelectMany(f => turned ? f.Reverse() : f), look), Vector3.Zero, "000802:Ours.esp"));
        return new BackCheck(room, Walk().ToList()).Find().ToList();
    }

    /// The walk goes through the leaf of the door that leads out: nobody stands there.
    [Fact]
    public void What_shows_only_from_outside_the_walls_is_not_seen()
    {
        var sight = new BackCheck([Stands(Wall(Walls()), Vector3.Zero)], [.. Walk(), new(900, 0, 0)]);
        Assert.Equal(1, sight.LeftOut);
        Assert.False(sight.IsSeen(new(500, 0, 100), Vector3.UnitX));
        Assert.True(sight.IsSeen(new(0, 0, 0), Vector3.UnitZ));
    }

    [Fact]
    public void A_wall_seen_from_behind_and_a_wall_that_is_missing()
    {
        Assert.Empty(SeenIn());
        Assert.Contains("000802:Ours.esp", Assert.Single(SeenIn(turned: true), d => d.Rule == "back").Text);
        Assert.Empty(SeenIn(turned: true, look: new(IsDoubleSided: true)));
        Assert.Single(SeenIn(open: true), d => d.Rule == "void");
        Assert.Empty(SeenIn(look: new(IsEffect: true))); // The sky closes it.
    }

    [Fact]
    public void A_face_behind_a_wall_is_not_seen()
    {
        var wall = Stands(Board(), new(0, 0, 60), "000802:Ours.esp"); // Above the floor, turned up: it hides the floor from an eye above.
        var floor = Stands(Board(), Vector3.Zero);
        Vector3[] standing = [new(50, 50, 0)];
        Assert.True(new BackCheck([floor], standing).IsSeen(new(50, 50, 0), Vector3.UnitZ));
        Assert.False(new BackCheck([floor, wall], standing).IsSeen(new(50, 50, 0), Vector3.UnitZ));
        Assert.False(new BackCheck([floor], standing).IsSeen(new(50, 50, 0), -Vector3.UnitZ));
        var leaf = Stands(Board(look: new(HasHoles: true)), new(0, 0, 30), "000803:Ours.esp"); // Through its holes one sees the floor, but no further than the wall.
        Assert.True(new BackCheck([floor, leaf], standing).IsSeen(new(50, 50, 0), Vector3.UnitZ));
        Assert.False(new BackCheck([floor, leaf, wall], standing).IsSeen(new(50, 50, 0), Vector3.UnitZ));
    }

    [Fact]
    public void The_usual_size_of_a_texture_leaves_out_the_odd_shapes()
    {
        var shapes = Enumerable.Range(1, 20).Select(i => new TextureScale.Measure(i, 1, 100)).ToList();
        Assert.Equal((20, 3f, 18f), (TextureScale.RangeOf(shapes).Shapes, TextureScale.RangeOf(shapes).Low, TextureScale.RangeOf(shapes).High));
        Assert.Equal((1f, 3f), (TextureScale.RangeOf(shapes.Take(3).ToList()).Low, TextureScale.RangeOf(shapes.Take(3).ToList()).High));
    }

    /// The quick reader of thousands of models finds what the full one does.
    [Fact]
    public void Both_readers_of_a_model_agree()
    {
        using var mini = new MiniAssets();
        string recipes = Directory.CreateDirectory(Path.Combine(mini.Folder, "recipe")).FullName, file = Path.Combine(recipes, "Board.json"), built = Path.Combine(recipes, "Board.nif");
        File.WriteAllText(file, """{ "flats": [{ "corners": [[0, 0, 0], [60, 0, 0], [60, 0, 90], [0, 0, 90]], "texture": "stone", "tile": 75 }, { "corners": [[0, 9, 0], [30, 9, 0], [30, 9, 30]], "texture": "plain", "normals": "stone_n" }] }""");
        new MeshWriter(mini.Game).Write("Board", Assembly.Build(Recipe.Load(file), new MeshReader(mini.Game)), built);
        byte[] model = File.ReadAllBytes(built);
        var (quick, full) = (TextureLayout.Of(model), LitShape.Of(model));
        Assert.Equal([@"textures\plain.dds", @"textures\stone.dds"], quick.Select(s => s.Texture).Order());
        foreach (var shape in full)
        {
            var same = quick.Single(q => q.Texture == shape.Slots[LitShape.Diffuse]);
            Assert.Equal(shape.Corners, same.Corners);
            Assert.Equal(shape.TextureAt, same.TextureAt);
            Assert.True(shape.Look.HasTangents);
            Assert.NotNull(shape.Normals);
        }
        Assert.Equal(1 / 75f, TextureScale.Of(quick.Single(q => q.Texture.Contains("stone")).Corners, quick.Single(q => q.Texture.Contains("stone")).TextureAt).Value.Repeats, 1e-4f);
    }

    [Fact]
    public void A_board_is_measured_in_the_room() => Assert.Equal(1 / 400f, TextureScale.Of(Stands(Board(repeat: 200), Vector3.Zero, scale: 2).Corners, Board(repeat: 200).TextureAt).Value.Repeats, 1e-5f);

    [Fact]
    public void An_accepted_defect_is_refused_again_once_it_grows_or_meets_another_piece()
    {
        var worn = Stands(Board(), Vector3.Zero);
        var other = worn with { Piece = worn.Piece with { Name = "Rug" } };
        static Defect Of(float measure, params Worn[] on) => new("flicker", "", true, measure, measure, [.. on.Select(w => w.Piece)]);
        var accepted = new Accepted([new("flicker", ["Board"], 200, "Behind the bed", "Room")]);
        Assert.NotNull(accepted.For("Room", Of(200, worn, worn)));
        Assert.Null(accepted.For("Room", Of(201, worn, worn)));
        Assert.Null(accepted.For("Room", Of(200, worn, other)));
        Assert.Null(accepted.For("Hall", Of(200, worn, worn)));
        Assert.Null(accepted.For("Room", Of(200) with { Rule = "void" }));
    }

    [Fact]
    public void An_accepted_defect_says_why()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, """[{ "rule": "stretch", "pieces": ["Board"], "upTo": 2 }]""");
            Assert.Throws<InvalidOperationException>(() => Accepted.Load(file));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Every_accepted_defect_of_the_castle_can_be_read() =>
        Assert.Empty(Accepted.Load(Path.Combine(AppContext.BaseDirectory, "accepted.json")).Unused.GroupBy(l => (l.Rule, l.Cell, string.Join(',', l.Pieces))).Where(g => g.Count() > 1));
}
