using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using nifly;
using Vector3 = System.Numerics.Vector3;

namespace CastleTests;

/// <summary>Boxes of activators without a model, the collision layers that the crosshair meets, and its reach.</summary>
public partial class SceneryTests
{
    /// The layers of the game that these tests use: the crosshair meets the click boxes, not the triggers nor the cuts of the navigation mesh.
    const int Click = 15, Trigger = 12, Cut = 49;
    static readonly CollisionLayers Crosshair = new(new HashSet<int> { 1, Click }, new Dictionary<int, string> { [1] = "L_STATIC", [Click] = "L_NONCOLLIDABLE", [Trigger] = "L_TRIGGER", [Cut] = "L_NAVCUT" });

    [Fact]
    public void A_named_box_near_the_door_can_be_used() => Assert.Empty(Reach(Crosshair, Box(new(0, 200, 100), Click)));

    [Fact]
    public void A_click_box_buried_behind_a_shelf_is_out_of_reach()
    {
        var shelf = Fixed(new(-Half, 300, 0), new(Half, 330, 150)) with { Name = "shelf" };
        Assert.Contains("out of reach: shelf is in the way", Assert.Single(Reach(Crosshair, shelf, Box(new(0, 350, 60), Click))));
    }

    [Theory]
    [InlineData(Trigger, "L_TRIGGER")]
    [InlineData(CollisionLayers.Unset, "a trigger")]
    public void A_named_box_that_the_crosshair_goes_through_cannot_be_used(int layer, string named)
    {
        var problem = Assert.Single(Reach(Crosshair, Box(new(0, 200, 100), layer)));
        Assert.Contains("cannot be used", problem);
        Assert.Contains(named, problem);
    }

    [Fact]
    public void A_model_whose_collision_the_crosshair_goes_through_cannot_be_used()
    {
        var shelf = Piece(Shelf, new(0, 200, 0));
        var mesh = shelf.Mesh with { Layers = Enumerable.Repeat(Trigger, shelf.Mesh.Collision.Count / 3).ToList() };
        Assert.Contains("its collision is on L_TRIGGER", Assert.Single(Reach(Crosshair, shelf with { Mesh = mesh })));
    }

    /// The castle puts boxes in front of what the player clicks: they catch the crosshair, whatever is behind them.
    [Theory]
    [InlineData(Click, true)]
    [InlineData(Cut, false)]
    public void A_box_of_the_castle_hides_what_is_behind_it_when_the_crosshair_meets_it(int layer, bool hides)
    {
        // The cupboard takes the whole wall: the player cannot look at it from the side.
        var cupboard = Piece(Shelf, new(0, 385, 0)) with { Mesh = Block(new(-Half, -15, 0), new(Half, 15, 120)) };
        var screen = Box(new(0, 360, 0), layer) with { Name = "screen", IsOurs = false, IsUsed = false, Mesh = BoxMesh(new(2 * Half, 16, 2 * Ceiling), layer) };
        var problems = Reach(Crosshair, screen, cupboard);
        if (hides) Assert.Contains("screen is in the way", Assert.Single(problems)); else Assert.Empty(problems);
    }

    [Fact]
    public void The_player_walks_through_a_box()
    {
        var screen = Box(new(0, 150, 0), Click) with { IsOurs = false, IsUsed = false, Mesh = BoxMesh(new(2 * Half, 10, 2 * Ceiling), Click) };
        Assert.Empty(Reach(Crosshair, screen, Piece(Shelf, new(0, 385, 0))));
    }

    /// An invisible model has a rigid body, as the click trigger of the plaques: it stops the player, unlike a box without a model. The barrier
    /// is higher than a step and lower than the eyes: only the walk can be in the way.
    [Theory]
    [InlineData("", false)]
    [InlineData(@"meshes\trigger.nif", true)]
    public void The_player_does_not_walk_through_an_invisible_model(string model, bool stops)
    {
        var screen = Box(new(0, 150, 0), 1) with { Model = model, IsOurs = false, IsUsed = false, Mesh = BoxMesh(new(2 * Half, 10, 160), 1) };
        var problems = Reach(Crosshair, screen, Piece(Shelf, new(0, 385, 0)));
        if (stops) Assert.Contains("out of reach", Assert.Single(problems)); else Assert.Empty(problems);
    }

    [Fact]
    public void A_box_has_no_front_to_check() =>
        Assert.Empty(new PlacementCheck(Room().Append(Box(new(0, 0, 150), Click)).ToList(), Seen).Problems());

    /// The player stands at most 128 units from the counter. The crosshair reaches 180 units from the eyes, as fActivatePickLength in the game.
    [Theory]
    [InlineData(175, true)]
    [InlineData(185, false)]
    public void The_crosshair_reaches_as_far_as_in_the_game(float distance, bool reached)
    {
        var counter = Fixed(new(-Half, 150, 0), new(Half, Half, 100));
        var piece = Piece(Flame, new(0, 128 + distance + 5, 100));
        var problems = Reach(Crosshair, counter, piece);
        if (reached) Assert.Empty(problems); else Assert.Contains("out of reach", Assert.Single(problems));
    }

    [Fact]
    public void The_crosshair_meets_the_layers_that_the_item_picker_lists()
    {
        var mod = new SkyrimMod(ModKey.FromFileName("Skyrim.esm"), SkyrimRelease.SkyrimSE);
        var layers = new[] { ("L_STATIC", 1u), ("L_TRIGGER", 12u), ("L_NONCOLLIDABLE", 15u), ("L_ITEMPICKER", 40u) }.Select(l =>
        {
            var layer = mod.CollisionLayers.AddNew(l.Item1);
            layer.Index = l.Item2;
            return layer;
        }).ToList();
        layers[3].CollidesWith = [layers[0].ToLinkGetter(), layers[2].ToLinkGetter()];
        layers[1].CollidesWith = [layers[3].ToLinkGetter()]; // A trigger lists the picker: what counts is what the picker lists.

        var read = CollisionLayers.Read([mod]);
        Assert.True(read.IsPicked(1));
        Assert.True(read.IsPicked(15));
        Assert.False(read.IsPicked(12));
        Assert.False(read.IsPicked(CollisionLayers.Unset));
        Assert.Equal("L_TRIGGER", read.Name(12));
    }

    [Fact]
    public void The_collision_of_a_model_keeps_the_layer_of_its_body()
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".nif");
        try
        {
            WriteBoxModel(file, Trigger);
            var mesh = MeshReader.Read(File.ReadAllBytes(file));
            Assert.Equal(12 * 3, mesh.Collision.Count);
            Assert.Equal([Trigger], mesh.UsedLayers);
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// A scope of cells brings the cells that a reference joins to them, either way: where people arrive in a room is read from the door of the other one,
    /// and a piece of a theme shows with its enable parent, in the showroom.
    [Fact]
    public void The_neighbours_of_a_cell_are_the_cells_its_references_join_it_to()
    {
        var mod = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
        var door = mod.Doors.AddNew("BSC_Door");
        Cell Room(string name) => new(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE) { EditorID = name, Flags = Mutagen.Bethesda.Skyrim.Cell.Flag.IsInteriorCell };
        PlacedObject Door(Cell room)
        {
            var placed = new PlacedObject(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE) { Base = door.ToNullableLink<IPlaceableObjectGetter>(), Placement = new(), TeleportDestination = new TeleportDestination() };
            room.Temporary.Add(placed);
            return placed;
        }
        var (hall, wing, cellar, attic, loft) = (Room("Hall"), Room("Wing"), Room("Cellar"), Room("Attic"), Room("Loft"));
        var (toWing, toHall) = (Door(hall), Door(wing));
        toWing.TeleportDestination.Door.SetTo(toHall);
        toHall.TeleportDestination.Door.SetTo(toWing);
        Door(cellar).TeleportDestination.Door.SetTo(Door(hall)); // A door of the hall that leads nowhere: only the cellar's side knows it.
        attic.Temporary.Add(new PlacedObject(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE) { Base = door.ToNullableLink<IPlaceableObjectGetter>(), Placement = new() });
        var follower = new PlacedObject(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE) { Base = door.ToNullableLink<IPlaceableObjectGetter>(), Placement = new(), EnableParent = new EnableParent() };
        follower.EnableParent.Reference.SetTo(toHall.FormKey);
        loft.Temporary.Add(follower);
        mod.Cells.Records.Add(new CellBlock { SubBlocks = { new CellSubBlock { Cells = { hall, wing, cellar, attic, loft } } } });
        var reader = new SceneReader([mod], new MeshReader(new GameFiles([])));

        Assert.Equal(new[] { "Wing", "Cellar" }, reader.Neighbours("Hall"));
        Assert.Equal(new[] { "Hall", "Loft" }, reader.Neighbours("Wing"));
        Assert.Equal(new[] { "Wing" }, reader.Neighbours("Loft"));
        Assert.Equal(new[] { "Hall" }, reader.Neighbours("Cellar"));
        Assert.Empty(reader.Neighbours("Attic"));
        Assert.Empty(reader.Neighbours("Elsewhere"));
    }

    [Fact]
    public void An_activator_without_a_model_is_read_as_a_box_only_when_asked()
    {
        var mod = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
        var page = mod.Activators.AddNew("BSC_Page");
        page.Name = "Read";
        var cell = new Cell(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE) { EditorID = "Room", Flags = Mutagen.Bethesda.Skyrim.Cell.Flag.IsInteriorCell };
        cell.Temporary.Add(new PlacedObject(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE)
        {
            Base = page.ToNullableLink<IPlaceableObjectGetter>(), Placement = new() { Position = new(100, 200, 300) }, CollisionLayer = Click,
            Primitive = new() { Type = PlacedPrimitive.TypeEnum.Box, Bounds = new(20, 10, 30) },
        });
        mod.Cells.Records.Add(new CellBlock { SubBlocks = { new CellSubBlock { Cells = { cell } } } });
        var reader = new SceneReader([mod], new MeshReader(new GameFiles([])));

        Assert.Empty(reader.Read("Room"));
        var box = Assert.Single(reader.Read("Room", withBoxes: true));
        Assert.True(box.IsBox && box.IsUsed && box.IsOurs);
        Assert.Equal((new Vector3(90, 195, 285), new Vector3(110, 205, 315)), Solid.Bounds(box.Picked(Crosshair)));
    }

    /// The game keeps its sheets of water among the activators: nobody clicks them.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_sheet_of_water_is_not_used(bool water)
    {
        var sheet = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE).Activators.AddNew("Sheet");
        if (water) sheet.WaterType.SetTo(new FormKey(ModKey.FromFileName("Skyrim.esm"), 0x18));
        Assert.Equal(!water, SceneReader.IsUsed(sheet));
    }

    /// <summary>The chests that hold the books of the library are under its floor on purpose. Any other one must be reached.</summary>
    [Fact]
    public void Only_the_chests_of_the_library_are_out_of_sight()
    {
        var mod = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
        var cell = new Cell(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE) { EditorID = "Room", Flags = Mutagen.Bethesda.Skyrim.Cell.Flag.IsInteriorCell };
        var chests = Enumerable.Range(0, 2).Select(_ => new PlacedObject(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE)).ToList();
        cell.Persistent.AddRange(chests);
        mod.Cells.Records.Add(new CellBlock { SubBlocks = { new CellSubBlock { Cells = { cell } } } });
        mod.FormLists.AddNew("BSC_LibraryVaults").Items.Add(chests[0].FormKey);

        Assert.Equal(chests[1].FormKey, Assert.Single(new SceneReader([mod], new MeshReader(new GameFiles([]))).Shown("Room")).FormKey);
    }

    /// <summary>The fence of the crafting wing keeps the stolen pieces under the floor while he works: his chest is out of sight on purpose, and no other.</summary>
    [Fact]
    public void Only_the_hold_of_the_fence_is_out_of_sight()
    {
        var mod = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
        var cell = new Cell(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE) { EditorID = "Room", Flags = Mutagen.Bethesda.Skyrim.Cell.Flag.IsInteriorCell };
        var chests = Enumerable.Range(0, 2).Select(_ => new PlacedObject(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE)).ToList();
        cell.Persistent.AddRange(chests);
        var fence = new PlacedNpc(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE)
        {
            VirtualMachineAdapter = new VirtualMachineAdapter
            {
                Scripts = { new ScriptEntry { Name = SceneReader.FenceScript, Properties = { new ScriptObjectProperty { Name = "Hold", Object = chests[0].ToLink<ISkyrimMajorRecordGetter>() } } } },
            },
        };
        cell.Persistent.Add(fence);
        mod.Cells.Records.Add(new CellBlock { SubBlocks = { new CellSubBlock { Cells = { cell } } } });

        Assert.Equal(chests[1].FormKey, Assert.Single(new SceneReader([mod], new MeshReader(new GameFiles([]))).Shown("Room")).FormKey);
    }

    /// The pages, keys and plates of the castle are clicked through the invisible model of a click trigger: it is read as a box, and must be reached.
    [Fact]
    public void An_invisible_click_trigger_buried_behind_a_shelf_is_out_of_reach()
    {
        string folder = Directory.CreateTempSubdirectory("bsc-trigger-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "meshes", "test"));
            WriteBoxModel(Path.Combine(folder, "meshes", "test", "trigger.nif"), 1);
            var mod = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
            var page = mod.Activators.AddNew("BSC_Page");
            page.Name = "Read";
            page.Model = new Model { File = @"test\trigger.nif" };
            var cell = new Cell(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE) { EditorID = "Room", Flags = Mutagen.Bethesda.Skyrim.Cell.Flag.IsInteriorCell };
            cell.Temporary.Add(new PlacedObject(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE)
            {
                Base = page.ToNullableLink<IPlaceableObjectGetter>(), Placement = new() { Position = new(0, 370, 60) }, Scale = 0.4f,
            });
            mod.Cells.Records.Add(new CellBlock { SubBlocks = { new CellSubBlock { Cells = { cell } } } });
            var reader = new SceneReader([mod], new MeshReader(new GameFiles([], folder)));

            Assert.Empty(reader.Read("Room"));
            var trigger = Assert.Single(reader.Read("Room", withBoxes: true));
            Assert.True(trigger.IsBox && trigger.IsUsed && trigger.IsOurs);
            Assert.Empty(Reach(Crosshair, trigger));
            var shelf = Fixed(new(-Half, 300, 0), new(Half, 330, 150)) with { Name = "shelf" };
            Assert.Contains("out of reach: shelf is in the way", Assert.Single(Reach(Crosshair, shelf, trigger)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// A named activator of ours that the crosshair cannot meet is reported, not left out: an invisible model without collision, a missing model,
    /// no model and no box. One without a name is not used, and stays out.
    [Theory]
    [InlineData("empty", "Read", @"meshes\test\empty.nif is missing or has no collision")]
    [InlineData("missing", "Read", @"meshes\test\missing.nif is missing or has no collision")]
    [InlineData("", "Read", "it has neither a model nor a box")]
    [InlineData("empty", "", null)]
    [InlineData("", "", null)]
    public void A_named_activator_that_nothing_can_meet_cannot_be_used(string model, string name, string problem)
    {
        string folder = Directory.CreateTempSubdirectory("bsc-unseen-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "meshes", "test"));
            using (var nif = new NifFile())
            {
                nif.CreateNamedBSFadeNode(NiVersion.getSSE(), "empty");
                Assert.Equal(0, nif.Save(Path.Combine(folder, "meshes", "test", "empty.nif")));
            }
            var mod = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
            var page = mod.Activators.AddNew("BSC_Page");
            page.Name = name == "" ? null : name;
            if (model != "") page.Model = new Model { File = $@"test\{model}.nif" };
            var cell = new Cell(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE) { EditorID = "Room", Flags = Mutagen.Bethesda.Skyrim.Cell.Flag.IsInteriorCell };
            cell.Temporary.Add(new PlacedObject(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE)
            {
                Base = page.ToNullableLink<IPlaceableObjectGetter>(), Placement = new() { Position = new(0, 200, 100) },
            });
            mod.Cells.Records.Add(new CellBlock { SubBlocks = { new CellSubBlock { Cells = { cell } } } });
            var pieces = new SceneReader([mod], new MeshReader(new GameFiles([], folder))).Read("Room", withBoxes: true);

            if (problem == null) Assert.Empty(pieces);
            else Assert.Contains($"cannot be used: the crosshair goes through it, {problem}", Assert.Single(Reach(Crosshair, pieces.ToArray())));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    static IReadOnlyList<string> Reach(CollisionLayers layers, params Piece[] pieces) => new ReachCheck(Room().Concat(pieces).ToList(), layers: layers).Problems(new[] { Door }).ToList();

    /// One of ours, with a name: the player clicks it.
    static Piece Box(Vector3 at, int layer) => new("000003", "box", "", BoxMesh(new(20, 10, 30), layer), at, Matrix4x4.Identity, 1, true, true, false, true);

    static Mesh BoxMesh(Vector3 size, int layer)
    {
        var corners = Solid.Box(-size / 2, size / 2).ToList();
        return new(Array.Empty<MeshPart>(), corners, Enumerable.Repeat(layer, corners.Count / 3).ToList());
    }

    /// A model with nothing to see and one box of collision, on that layer.
    static void WriteBoxModel(string file, int layer)
    {
        using var nif = new NifFile();
        nif.CreateNamedBSFadeNode(NiVersion.getSSE(), "box");
        var header = nif.GetHeader();
        var node = nif.AddNode("Collision", new MatTransform(), nif.GetRootNode());
        using var shape = new bhkBoxShape { radius = 0.01f, dimensions = new nifly.Vector3(0.5f, 0.5f, 0.5f) };
        using var body = new bhkRigidBody
        {
            shapeRef = new NiBlockRefbhkShape(header.AddBlock(shape.Clone())),
            collisionFilter = new HavokFilter { layer = (byte)layer }, collisionFilterCopy = new HavokFilter { layer = (byte)layer },
        };
        using var collision = new bhkCollisionObject { flags = 129 };
        collision.bodyRef.index = header.AddBlock(body.Clone());
        collision.targetRef.index = header.GetBlockID(node);
        node.collisionRef.index = header.AddBlock(collision.Clone());
        if (nif.Save(file) != 0) throw new InvalidOperationException($"cannot write {file}");
    }
}
