using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The boxes that people walk around in the rooms of the castle.</summary>
public class WaysTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    static readonly FormKey Room = FormKey.Factory("000100:SkystoneCastle.esp"), Column = FormKey.Factory("000801:Skyrim.esm"), Hanging = FormKey.Factory("000802:Skyrim.esm");

    readonly SkyrimMod game = new(ModKey.FromFileName("Skyrim.esm"), Release), castle = new(ModKey.FromFileName("SkystoneCastle.esp"), Release), main = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), Release);
    readonly PluginBuilder builder;
    readonly FormKey marker;

    public WaysTests()
    {
        Static(Column, @"Clutter\Column.nif", PluginBuilder.Bounds(-200, -200, 0, 200, 200, 200));
        Static(Hanging, @"clutter\cloth.nif", PluginBuilder.Bounds(-40, -4, -100, 40, 4, 0));
        var room = new Cell(Room, Release) { EditorID = "00Room", Flags = Cell.Flag.IsInteriorCell };
        // A floor of 1000 by 1000, cut along its diagonal: the corner at (0, 1000) has none.
        room.NavigationMeshes.Add(Floor(new(0, 0, 0), new(1000, 0, 0), new(1000, 1000, 0)));
        castle.Cells.Records.Add(new CellBlock { BlockNumber = 0, GroupType = GroupTypeEnum.InteriorCellBlock, SubBlocks = { new CellSubBlock { BlockNumber = 0, GroupType = GroupTypeEnum.InteriorCellSubBlock, Cells = { room } } } });
        builder = new(main, new FormKeyStore("no such file", main.ModKey), new ISkyrimModGetter[] { game, castle }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>(), Zones.Parse("""{"zones": [{"key": "Room", "cell": "00Room"}]}"""),
            new Solids(new Dictionary<string, float[]> { [@"clutter\column.nif"] = [-20, -20, 0, 20, 20, 200], [@"clutter\cloth.nif"] = null, [@"bsc\boiler.nif"] = [-50, -50, 0, 50, 50, 250], [@"bsc\arch.nif"] = [-120, -10, 0, -80, 10, 300, 80, -10, 0, 120, 10, 300, -79, -10, 200, 79, 10, 300],
                [@"bsc\vault.nif"] = [-20, -20, 0, 20, 20, 400, -80, -20, 260, 80, 20, 400] }));
        marker = builder.Place(Home, "marker", PluginBuilder.Marker, default, default, persistent: true, disabled: true).FormKey;
    }

    Cell Home => builder.CellOf(Room);

    PlacedObject Place(string name, FormKey piece, P3Float at, P3Float turn = default, float scale = 1)
    {
        var placed = builder.Place(Home, name, piece, at, turn, scale);
        placed.EnableParent = PluginBuilder.Follow(marker);
        builder.Bypass(Home, name, placed);
        return placed;
    }

    IPlacedObjectGetter Box => Assert.Single(main.EnumerateMajorRecords<IPlacedObjectGetter>(), p => p.CollisionLayer == (uint)BoxLayer.Path);

    /// <summary>As wide as its collision, not as the bounds of its record, which its capital makes wider.</summary>
    [Fact]
    public void A_piece_on_the_floor_gets_a_box_that_follows_its_marker()
    {
        Place("column", Column, new(700, 300, 0), new(0, 0, 1), scale: 2);
        Assert.Equal((1, 0), builder.CutWays());
        Assert.Equal((marker, 1f), (Box.EnableParent.Reference.FormKey, Box.Placement.Rotation.Z));
        Assert.Equal(new P3Float(80 + 32, 80 + 32, 400 + 32), Box.Primitive.Bounds);
        Assert.Equal(new P3Float(700, 300, 184), Box.Placement.Position);
        Assert.Contains(Home.Temporary, p => p.FormKey == Box.FormKey);
    }

    [Fact]
    public void A_piece_that_lies_down_is_held_whole()
    {
        Place("column", Column, new(700, 300, 20), new(MathF.PI / 2, 0, 0));
        Assert.Equal(1, builder.CutWays().Inside);
        Assert.Equal(200 + 32, Box.Primitive.Bounds.Y, 1);
        Assert.Equal(default, Box.Placement.Rotation);
    }

    /// <summary>A rib that goes from the wall to the vault: people walk under its upper end.</summary>
    [Fact]
    public void A_piece_that_leans_far_is_only_walked_around_where_people_meet_it()
    {
        Place("rib", Column, new(600, 300, 0), new(0, MathF.PI / 4, 0), scale: 5);
        Assert.Equal(1, builder.CutWays().Inside);
        var (box, at) = (Box.Primitive.Bounds, Box.Placement.Position);
        // 1000 long at 45 degrees: 250 over the floor, its lower face is 391 aside of its foot, its end 778.
        Assert.Equal(250, at.Z + box.Z / 2, 0);
        Assert.InRange(box.X, 400, 500);
        Assert.Equal(200 + 32, box.Y, 1);
    }

    [Theory]
    [InlineData(300, 700, 0)] // Where the floor stops, though within the square that holds its triangle.
    [InlineData(700, 300, 160)] // Over the heads.
    [InlineData(700, 300, -190)] // Lower than a step.
    [InlineData(700, 300, -400)] // Under the floor.
    public void What_is_not_in_the_way_cuts_nothing(float x, float y, float z)
    {
        Place("column", Column, new(x, y, z));
        Assert.Equal((0, 0), builder.CutWays());
    }

    /// <summary>A brazier in a fire pit of the castle, which the floor already leaves out: the box would close the way beside the pit.</summary>
    [Theory]
    [InlineData(1016, 0)] // 4 units over the edge of the floor.
    [InlineData(1010, 1)] // 10 units.
    public void What_only_brushes_the_edge_of_the_floor_cuts_nothing(float x, int boxes)
    {
        Place("column", Column, new(x, 500, 0));
        Assert.Equal((boxes, 0), builder.CutWays());
    }

    /// <summary>People pass between the feet of an arch: one box over the whole of it would close the way.</summary>
    [Fact]
    public void An_arch_gets_a_box_under_each_foot()
    {
        Place("arch", builder.BaseOf(new("arch", @"BSC\Arch.nif", [0, 0, 0])), new(700, 300, 0));
        Assert.Equal(2, builder.CutWays().Inside);
        var boxes = main.EnumerateMajorRecords<IPlacedObjectGetter>().Where(p => p.CollisionLayer == (uint)BoxLayer.Path).OrderBy(p => p.Placement.Position.X).ToList();
        Assert.Equal([600f, 800f], boxes.Select(b => b.Placement.Position.X));
        Assert.All(boxes, b => Assert.Equal((40 + 32, marker), ((int)b.Primitive.Bounds.X, b.EnableParent.Reference.FormKey)));
    }

    /// <summary>Placed smaller than its model, an arch or a vault comes down to those who pass.</summary>
    [Theory]
    [InlineData("Arch", 1, 2)]
    [InlineData("Arch", .75f, 2)] // 150 free, more than the 140 of a body.
    [InlineData("Arch", .65f, 3)]
    [InlineData("Vault", 1, 1)]
    [InlineData("Vault", .9f, 2)]
    public void What_a_small_scale_brings_down_is_walked_around(string model, float scale, int boxes)
    {
        Place("piece", builder.BaseOf(new("piece", $@"BSC\{model}.nif", [0, 0, 0])), new(700, 300, 0), default, scale);
        Assert.Equal(boxes, builder.CutWays().Inside);
    }

    [Fact]
    public void What_hangs_low_is_walked_around_from_the_floor_up()
    {
        Place("column", Column, new(700, 300, 100));
        Assert.Equal(1, builder.CutWays().Inside);
        Assert.Equal(-32, Box.Placement.Position.Z - Box.Primitive.Bounds.Z / 2);
    }

    [Fact]
    public void What_one_walks_through_cuts_nothing()
    {
        Place("cloth", Hanging, new(700, 300, 100));
        Assert.Equal((0, 0), builder.CutWays());
    }

    /// <summary>A model that no record of the game uses: its size only comes from the file.</summary>
    [Fact]
    public void A_model_of_ours_is_measured_by_the_file_and_told_when_it_is_not_there()
    {
        Place("boiler", builder.BaseOf(new("boiler", @"BSC\Boiler.nif", [0, 0, 0])), new(700, 300, 0));
        Place("lost", builder.BaseOf(new("lost", @"BSC\Lost.nif", [0, 0, 0])), new(800, 100, 0));
        Assert.Equal(1, builder.CutWays().Inside);
        Assert.Equal(100 + 32, Box.Primitive.Bounds.X);
        Assert.Equal([@"bsc\lost.nif"], builder.Unmeasured);
    }

    /// <summary>A static never plays the behaviour graph of its model. The same model may stand still elsewhere: two records.</summary>
    [Fact]
    public void A_model_that_moves_is_no_static()
    {
        var turning = builder.BaseOf(new("gear", @"BSC\Boiler.nif", [0, 0, 0], Moves: true));
        var still = builder.BaseOf(new("scrap", @"BSC\Boiler.nif", [0, 0, 0]));
        Assert.Equal(turning, builder.BaseOf(new("other", @"BSC\Boiler.nif", [0, 0, 0], Moves: true)));
        Assert.Equal((@"BSC\Boiler.nif", "BSC_Moving_Boiler"), (((IMoveableStaticGetter)builder.RecordOf(turning)).Model.File.GivenPath, builder.RecordOf(turning).EditorID));
        Assert.Equal("BSC_Static_Boiler", ((IStaticGetter)builder.RecordOf(still)).EditorID);
        Place("gear", turning, new(700, 300, 0));
        Assert.Equal(1, builder.CutWays().Inside);
    }

    /// <summary>tools/navmesh works the floor of our rooms out around the pieces.</summary>
    [Fact]
    public void In_a_room_of_ours_nothing_is_cut()
    {
        var own = builder.AddCell("Own", "BSC_Own", "Own", Home);
        builder.Bypass(own, "column", builder.Place(own, "column", Column, new(700, 300, 0), default));
        Assert.Equal((0, 0), builder.CutWays());
    }

    void Static(FormKey key, string model, ObjectBounds bounds) => game.Statics.Add(new Static(key, Release) { EditorID = Path.GetFileNameWithoutExtension(model), Model = new Model { File = model }, ObjectBounds = bounds });

    NavigationMesh Floor(params P3Float[] corners)
    {
        var data = new NavigationMeshData { Parent = new CellNavmeshParent() };
        data.Vertices.AddRange(corners);
        data.Triangles.Add(new NavmeshTriangle { Vertices = new(0, 1, 2) });
        return new NavigationMesh(new FormKey(castle.ModKey, 0x000A11), Release) { Data = data };
    }
}
