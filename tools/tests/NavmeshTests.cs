extern alias navmesh;
using System.Buffers.Binary;
using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using navmesh::CastleNavmesh;

namespace CastleTests;

/// <summary>Fields that go with the points and the triangles of a mesh, as the records of the game have them.</summary>
public class NavmeshFieldTests
{
    static readonly FormKey Cell = FormKey.Factory("000800:Ours.esp"), Door = FormKey.Factory("000801:Ours.esp"), Mesh = FormKey.Factory("000802:Ours.esp");

    /// Two triangles that share the diagonal of a square of 100.
    static Shape Square(params DoorFace[] doors) => new([new(0, 0, 0), new(100, 0, 0), new(100, 100, 0), new(0, 100, 8)], [new(0, 1, 2), new(0, 2, 3)], doors);

    [Fact]
    public void Neighbours_know_each_other_and_the_other_edges_lead_nowhere()
    {
        var data = DerivedFields.Data(Square(), Cell);
        Assert.Equal(new short[] { -1, -1, 1 }, new[] { data.Triangles[0].EdgeLink_0_1, data.Triangles[0].EdgeLink_1_2, data.Triangles[0].EdgeLink_2_0 });
        Assert.Equal(new short[] { 0, -1, -1 }, new[] { data.Triangles[1].EdgeLink_0_1, data.Triangles[1].EdgeLink_1_2, data.Triangles[1].EdgeLink_2_0 });
        Assert.All(data.Triangles, t => Assert.Equal(NavmeshTriangle.Flag.Found, t.Flags));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(16, 1)]
    [InlineData(17, 2)]
    [InlineData(49, 2)]
    [InlineData(50, 3)]
    [InlineData(499, 11)]
    [InlineData(500, 12)]
    [InlineData(5000, 12)]
    public void The_grid_grows_with_the_triangles(int triangles, uint divisor) => Assert.Equal(divisor, DerivedFields.Divisor(triangles));

    [Fact]
    public void Each_square_lists_the_triangles_that_touch_it()
    {
        // The second triangle starts where the left column ends: it belongs to the right one only.
        var shape = new Shape([new(0, 0, 0), new(40, 0, 0), new(0, 40, 0), new(50, 0, 0), new(100, 0, 0), new(100, 100, 0)], [new(0, 1, 2), new(3, 4, 5)], []);
        Assert.Equal([[0], [1], [], [1]], Squares(DerivedFields.Grid(shape, Vector3.Zero, new(50, 50), 2)));
    }

    [Fact]
    public void A_mesh_with_a_door_is_not_an_island()
    {
        var data = DerivedFields.Data(Square(new DoorFace(1, Door)), Cell);
        var info = DerivedFields.Info(Mesh, Cell, data);
        Assert.True(data.Triangles[1].Flags.HasFlag(NavmeshTriangle.Flag.Door));
        Assert.Equal(Door, Assert.Single(info.LinkedDoors).Door.FormKey);
        Assert.Null(info.Island);
        Assert.Equal(0, info.Unknown);
        Assert.Equal((50f, 50f, 2f), (info.Point.X, info.Point.Y, info.Point.Z));
    }

    [Fact]
    public void A_mesh_without_doors_is_an_island_that_the_map_copies()
    {
        var info = DerivedFields.Info(Mesh, Cell, DerivedFields.Data(Square(), Cell));
        Assert.Equal(DerivedFields.IsIsland, info.Unknown);
        Assert.Equal(2, info.Island.Triangles.Count);
        Assert.Equal(4, info.Island.Vertices.Count);
        Assert.Empty(info.LinkedDoors);
    }

    static List<short[]> Squares(byte[] grid)
    {
        var squares = new List<short[]>();
        for (int at = 0; at < grid.Length;)
        {
            int count = BinaryPrimitives.ReadInt32LittleEndian(grid.AsSpan(at));
            squares.Add(Enumerable.Range(0, count).Select(i => BinaryPrimitives.ReadInt16LittleEndian(grid.AsSpan(at + 4 + 2 * i))).ToArray());
            at += 4 + 2 * count;
        }
        return squares;
    }
}

/// <summary>A room of 800 by 800, with a floor, four walls and what each test puts in it.</summary>
public class NavmeshFloorTests
{
    const float Half = 400;
    static readonly FormKey Cell = FormKey.Factory("000800:Ours.esp"), Door = FormKey.Factory("000801:Ours.esp"), Other = FormKey.Factory("000803:Ours.esp");
    static readonly Doorway Entrance = new(Door, Cell, new(0, -300, 0), Other);
    static readonly Vector3[] Table = Box(new(-60, -60, 0), new(60, 60, 70)), Heap = Box(new(100, 100, 0), new(180, 180, 15));

    [Fact]
    public void The_floor_leaves_out_the_walls_and_the_furniture()
    {
        var floor = Assert.Single(Meshes(Table));
        Assert.Equal(-1, floor.FaceAt(Vector3.Zero));
        Assert.True(floor.FaceAt(new(0, 100, 0)) >= 0);
        Assert.Equal(-1, floor.FaceAt(new(0, Half - 5, 0)));
        Assert.Equal(Door, Assert.Single(floor.Doors).Door);
    }

    [Fact]
    public void Nobody_walks_over_a_heap_even_when_it_is_low() => Assert.Equal(-1, Assert.Single(Meshes(Heap)).FaceAt(new(140, 140, 0)));

    /// <summary>The tallest race of the game stands 138 high.</summary>
    [Theory]
    [InlineData(130, false)]
    [InlineData(144, true)]
    public void The_floor_stops_where_the_ceiling_is_too_low(float height, bool open)
    {
        var ceiling = Box(new(100, 100, height), new(220, 220, height + 20));
        Assert.Equal(open, Assert.Single(Meshes(ceiling)).FaceAt(new(160, 160, 0)) >= 0);
        Assert.Equal(open, new Ground([.. Shell, .. ceiling]).IsFree(new(160, 160, 0)));
    }

    [Fact]
    public void A_floor_has_neither_a_slit_nor_a_triangle_upside_down()
    {
        var things = Enumerable.Range(0, 9).SelectMany(i => Box(new(-250 + 170 * (i % 3), -200 + 170 * (i / 3), 0), new(-190 + 170 * (i % 3), -133 + 170 * (i / 3), 90))).ToArray();
        var floor = Assert.Single(Meshes(things));
        Assert.Empty(Verifier.Problems(Plugin(floor)));
        // Each stand is a hole, and the walls go round: any other border would be a slit.
        Assert.Equal(10, Loops(floor));
    }

    [Fact]
    public void Someone_behind_a_closed_counter_gets_an_island()
    {
        var counter = Box(new(-Half, 200, 0), new(Half, 230, 90));
        var clerk = new Stander("clerk", new(0, 320, 0), true);
        Assert.Single(Meshes(counter));
        var meshes = Meshes(counter, clerk);
        Assert.Equal(2, meshes.Count);
        Assert.Single(meshes[0].Doors);
        Assert.Empty(meshes[1].Doors);
        Assert.True(meshes[1].FaceAt(clerk.Place) >= 0);
    }

    [Fact]
    public void The_same_room_always_gives_the_same_mesh()
    {
        var (one, two) = (Assert.Single(Meshes(Table)), Assert.Single(Meshes(Table)));
        Assert.Equal(one.Points, two.Points);
        Assert.Equal(one.Faces, two.Faces);
    }

    [Fact]
    public void A_bridge_reaches_a_door_that_the_mesh_stops_short_of()
    {
        var arrival = new Vector3(0, -300, 0);
        var bridged = DoorBridge.Reach(Short, arrival, new Ground(Shell));
        Assert.Equal(Short.Faces.Count + 2, bridged.Faces.Count);
        Assert.Equal(Short.Points, bridged.Points.Take(Short.Points.Count));
        Assert.True(bridged.FaceAt(arrival) >= Short.Faces.Count);
        Assert.Single(Patches.Parts(bridged.Faces).Distinct());
        Assert.All(bridged.Faces, f => Assert.True(bridged.Area(f) > 0));
    }

    [Fact]
    public void A_bridge_does_not_go_through_a_wall() =>
        Assert.Null(DoorBridge.Reach(Short, new(0, -300, 0), new Ground([.. Shell, .. Box(new(-Half, -260, 0), new(Half, -250, 200))])));

    /// A bridge changes nothing in a mesh of the castle, but the edge it starts from.
    [Fact]
    public void A_mesh_keeps_what_it_had_when_it_is_extended()
    {
        var before = DerivedFields.Data(Short, Cell);
        before.Triangles[1].CoverFlags = 5;
        var after = before.DeepCopy();
        MeshRecords.Extend(after, DoorBridge.Reach(Short, new(0, -300, 0), new Ground(Shell)));
        Assert.Equal(1, Enumerable.Range(0, before.Triangles.Count).Count(i => !before.Triangles[i].Equals(after.Triangles[i])));
        Assert.Equal(5, after.Triangles[1].CoverFlags);
        Assert.True(MeshRecords.IsExtension(after, before));
        after.Vertices[0] = new(1, 2, 3);
        Assert.False(MeshRecords.IsExtension(after, before));
    }

    [Theory]
    [InlineData("points to nothing")]
    [InlineData("its neighbour is")]
    [InlineData("missing in its grid")]
    [InlineData("flat or upside down")]
    [InlineData("the map does not have its doors")]
    [InlineData("missing in the map")]
    [InlineData("is linked to 0 triangles")]
    [InlineData("do not arrive on its triangle")]
    [InlineData("does not name the triangle that leads to it")]
    [InlineData("placed away from the navigation mesh")]
    [InlineData("nobody can walk there")]
    public void A_broken_mesh_is_refused(string problem)
    {
        var mod = Plugin(Assert.Single(Meshes([])));
        Assert.Empty(Verifier.Problems(mod));
        var cell = mod.Cells.Records[0].SubBlocks[0].Cells[0];
        var data = cell.NavigationMeshes[0].Data;
        switch (problem)
        {
            case "points to nothing": data.Triangles[0].Vertices = new(0, 1, 9999); break;
            case "its neighbour is": data.Triangles.First(t => t.EdgeLink_0_1 >= 0).EdgeLink_0_1 = -1; break;
            case "missing in its grid": data.NavmeshGrid = new byte[4 * data.NavmeshGridDivisor * data.NavmeshGridDivisor]; break;
            case "flat or upside down": data.Triangles[0].Vertices = new(data.Triangles[0].Vertices.Y, data.Triangles[0].Vertices.X, data.Triangles[0].Vertices.Z); break;
            case "the map does not have its doors": mod.NavigationMeshInfoMaps.Single().MapInfos[0].LinkedDoors.Clear(); break;
            case "missing in the map": mod.NavigationMeshInfoMaps.Clear(); break;
            case "is linked to 0 triangles": data.DoorTriangles.Clear(); break;
            case "do not arrive on its triangle": ((IPlacedObject)cell.Persistent.Single(r => r.FormKey == Other)).TeleportDestination.Position = new(250, 250, 0); break;
            case "does not name the triangle that leads to it": ((IPlacedObject)cell.Persistent.Single(r => r.FormKey == Door)).NavigationDoorLink = null; break;
            case "placed away from the navigation mesh": ((IPlacedNpc)cell.Persistent.Single(r => r is IPlacedNpc)).Placement.Position = new(2000, 0, 0); break;
            default: cell.NavigationMeshes.Clear(); break;
        }
        Assert.Contains(Verifier.Problems(mod), p => p.Contains(problem));
    }

    /// Only the mannequin of the game: anyone else at the same place is refused.
    [Theory]
    [InlineData("089A85:Skyrim.esm", 0)]
    [InlineData("089A86:Skyrim.esm", 1)]
    public void Only_a_mannequin_may_stand_away_from_the_mesh(string who, int problems)
    {
        var mod = Plugin(Assert.Single(Meshes([])));
        var person = mod.Cells.Records[0].SubBlocks[0].Cells[0].Persistent.OfType<PlacedNpc>().Single();
        person.Base.SetTo(FormKey.Factory(who));
        person.Placement.Position = new(2000, 0, 0);
        Assert.Equal(problems, Verifier.Problems(mod).Count(p => p.Contains("placed away from the navigation mesh")));
    }

    /// Its FormID is not in the file of ours: someone drew it in the Creation Kit.
    [Fact]
    public void A_mesh_made_by_hand_is_left_alone()
    {
        var castle = new SkyrimMod(ModKey.FromFileName("SkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
        castle.NavigationMeshInfoMaps.Add(new NavigationMeshInfoMap(FormKey.Factory("012FB4:Skyrim.esm"), SkyrimRelease.SkyrimSE) { PreferredPathing = new() });
        var ours = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
        var cell = new Cell(new(ours.ModKey, 0x800), SkyrimRelease.SkyrimSE) { EditorID = "Room", Flags = Mutagen.Bethesda.Skyrim.Cell.Flag.IsInteriorCell };
        var (door, other) = (new PlacedObject(new(ours.ModKey, 0x802), SkyrimRelease.SkyrimSE), new PlacedObject(new(ours.ModKey, 0x803), SkyrimRelease.SkyrimSE));
        (door.TeleportDestination, other.TeleportDestination) = (new() { Door = { FormKey = other.FormKey } }, new() { Door = { FormKey = door.FormKey } });
        cell.Persistent.AddRange([door, other]);
        var byHand = MeshRecords.New(new(ours.ModKey, 0x801), cell.FormKey, Short with { Doors = [new(1, door.FormKey)] });
        cell.NavigationMeshes.Add(byHand);
        ours.Cells.Records.Add(new CellBlock { SubBlocks = { new CellSubBlock { Cells = { cell } } } });

        var writer = new NavmeshWriter(ours, castle, new RoomReader([castle, ours], new MeshReader(new GameFiles([]))), Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"));
        writer.Write();
        Assert.Empty(writer.Problems);
        Assert.Same(byHand, Assert.Single(cell.NavigationMeshes));
        Assert.Equal((byHand.FormKey, (short)1), (door.NavigationDoorLink.NavMesh.FormKey, door.NavigationDoorLink.TeleportMarkerTriangle));
        Assert.Null(other.NavigationDoorLink);
        Assert.Equal(byHand.FormKey, Assert.Single(ours.NavigationMeshInfoMaps.Single().MapInfos).NavigationMesh.FormKey);
    }

    /// The text of a plugin does not keep the order of its cells.
    [Fact]
    public void The_order_of_the_cells_does_not_matter()
    {
        var castle = new SkyrimMod(ModKey.FromFileName("SkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
        castle.NavigationMeshInfoMaps.Add(new NavigationMeshInfoMap(FormKey.Factory("012FB4:Skyrim.esm"), SkyrimRelease.SkyrimSE) { PreferredPathing = new() });
        List<uint> Map(params uint[] cells)
        {
            var ours = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
            var block = new CellSubBlock();
            foreach (uint id in cells)
            {
                var cell = new Cell(new(ours.ModKey, id), SkyrimRelease.SkyrimSE) { EditorID = $"Room{id}", Flags = Mutagen.Bethesda.Skyrim.Cell.Flag.IsInteriorCell };
                cell.NavigationMeshes.Add(MeshRecords.New(new(ours.ModKey, id + 1), cell.FormKey, Short));
                block.Cells.Add(cell);
            }
            ours.Cells.Records.Add(new CellBlock { SubBlocks = { block } });
            new NavmeshWriter(ours, castle, new RoomReader([castle, ours], new MeshReader(new GameFiles([]))), Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json")).Write();
            return ours.NavigationMeshInfoMaps.Single().MapInfos.Select(i => i.NavigationMesh.FormKey.ID).ToList();
        }
        Assert.Equal(Map(0x800, 0x900), Map(0x900, 0x800));
    }

    /// The whole floor but a strip of 150 in front of the entrance.
    static Shape Short => new([new(-300, -250, 0), new(300, -250, 0), new(300, 300, 0), new(-300, 300, 0)], [new(0, 1, 2), new(0, 2, 3)], []);

    static Vector3[] Shell =>
    [
        .. Box(new(-Half, -Half, -20), new(Half, Half, 0)), .. Box(new(-Half - 20, -Half, 0), new(-Half, Half, 300)), .. Box(new(Half, -Half, 0), new(Half + 20, Half, 300)),
        .. Box(new(-Half, -Half - 20, 0), new(Half, -Half, 300)), .. Box(new(-Half, Half, 0), new(Half, Half + 20, 300)),
    ];

    static Vector3[] Box(Vector3 low, Vector3 high) => Solid.Box(low, high).ToArray();

    static IReadOnlyList<Shape> Meshes(Vector3[] things, params Stander[] standers) => Patches.Keep(FloorMesh.Build(new("room", Cell, Shell, things, [Entrance], standers)), [Entrance], standers);

    /// How many times one goes round when following the borders of a mesh.
    static int Loops(Shape shape)
    {
        var neighbours = DerivedFields.Neighbours(shape.Faces);
        var next = shape.Faces.SelectMany((f, i) => Enumerable.Range(0, 3).Where(e => neighbours[i][e] == DerivedFields.Border).Select(e => (From: f[e], To: f[(e + 1) % 3]))).ToDictionary(e => e.From, e => e.To);
        int loops = 0;
        for (; next.Count > 0; loops++)
            for (int at = next.Keys.First(); next.Remove(at, out int to); at = to) { }
        return loops;
    }

    /// Our plugin with that room, a load door from it to itself and back, and someone in the middle.
    static SkyrimMod Plugin(Shape floor)
    {
        var mod = new SkyrimMod(Cell.ModKey, SkyrimRelease.SkyrimSE);
        var cell = new Cell(Cell, SkyrimRelease.SkyrimSE) { EditorID = "Room", Flags = Mutagen.Bethesda.Skyrim.Cell.Flag.IsInteriorCell };
        foreach (var (door, to) in new[] { (Door, Other), (Other, Door) })
            cell.Persistent.Add(new PlacedObject(door, SkyrimRelease.SkyrimSE) { Placement = new(), TeleportDestination = new() { Door = { FormKey = to }, Position = new(0, -300, 0) } });
        cell.Persistent.Add(new PlacedNpc(FormKey.Factory("000804:Ours.esp"), SkyrimRelease.SkyrimSE) { Placement = new() { Position = new(0, -200, 0) } });
        floor = floor with { Doors = [floor.Doors[0], new(floor.Doors[0].Face, Other)] };
        var mesh = MeshRecords.New(FormKey.Factory("000802:Ours.esp"), Cell, floor);
        cell.NavigationMeshes.Add(mesh);
        foreach (var door in cell.Persistent.OfType<PlacedObject>()) door.NavigationDoorLink = new() { NavMesh = { FormKey = mesh.FormKey }, TeleportMarkerTriangle = (short)floor.Doors[0].Face };
        var block = new CellBlock { SubBlocks = { new CellSubBlock { Cells = { cell } } } };
        mod.Cells.Records.Add(block);
        mod.NavigationMeshInfoMaps.Add(new NavigationMeshInfoMap(FormKey.Factory("012FB4:Skyrim.esm"), SkyrimRelease.SkyrimSE) { MapInfos = { DerivedFields.Info(mesh.FormKey, Cell, mesh.Data) } });
        return mod;
    }
}

/// <summary>Two storeys, 360 apart, with a load door on the upper one, a flight of stairs between them and a chest on each.</summary>
public class StoreyCheckTests
{
    const float Storey = 360, Tread = 20;
    static readonly FormKey Cell = FormKey.Factory("000800:Ours.esp"), Door = FormKey.Factory("000801:Ours.esp"), Other = FormKey.Factory("000803:Ours.esp");
    static readonly StoreyCheck.Thing Above = new("the chest above", new(300, -100, 0)), Below = new("the chest below", new(300, 500, -Storey)), OnTheWall = new("the sword below", new(-380, 500, -Storey + 200));

    [Fact]
    public void Both_storeys_are_walked_to_over_the_stairs() => Assert.Empty(Problems(steps: 20));

    /// <summary>What the mesh had wrong, nothing else told: it is whole, only shorter.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void A_storey_that_nobody_can_walk_to_is_refused(int steps)
    {
        var floor = Assert.Single(Meshes(steps));
        Assert.True(floor.Points.Min(p => p.Z) > -Storey / 2);
        Assert.Contains("2 thing(s) to use at height -360 to -160: the chest below at 300, 500, the sword below at -380, 500", Assert.Single(Problems(steps)));
    }

    /// <summary>Someone who stands there makes an island of the storey: they walk, nobody comes.</summary>
    [Fact]
    public void An_island_is_no_way_to_a_storey()
    {
        var clerk = new Stander("clerk", new(0, 700, -Storey), true);
        Assert.Equal(2, Meshes(0, clerk).Count);
        Assert.Single(StoreyCheck.Problems(Meshes(0, clerk), [Above, Below]));
    }

    [Fact]
    public void Each_storey_is_named_by_itself() =>
        Assert.Equal(2, StoreyCheck.Problems(Meshes(0), [Above, Below, new("a chest at the bottom", new(300, 500, -2 * Storey))]).Count);

    [Fact]
    public void A_room_without_a_mesh_has_no_way_to_anything() => Assert.Contains("2 thing(s)", Assert.Single(StoreyCheck.Problems([], [Above, new("another chest", new(0, -100, 0))])));

    static IReadOnlyList<string> Problems(int steps) => StoreyCheck.Problems(Meshes(steps), [Above, Below, OnTheWall]);

    static IReadOnlyList<Shape> Meshes(int steps, params Stander[] standers)
    {
        var entrance = new Doorway(Door, Cell, new(0, -300, 0), Other);
        var shell = Solid.Box(new(-400, -400, -20), new(400, 0, 0)).Concat(Solid.Box(new(-400, 0, -Storey - 20), new(400, 800, -Storey))).ToList();
        for (int i = 0; i < steps; i++) shell.AddRange(Solid.Box(new(-150, i * Tread, -Storey), new(150, (i + 1) * Tread, -(i + 1) * Storey / steps)));
        return Patches.Keep(FloorMesh.Build(new("room", Cell, shell, [], [entrance], standers)), [entrance], standers);
    }
}

/// <summary>The pieces of the themes: in our rooms, the floor goes round them in any theme; in the castle's, they keep out of the way of the
/// people who walk on its own meshes.</summary>
public class ClearanceTests
{
    /// A floor of 400 by 400 at height 0, two triangles.
    static readonly Shape Floor = new([new(0, 0, 0), new(400, 0, 0), new(400, 400, 0), new(0, 400, 0)], [new(0, 1, 2), new(0, 2, 3)], []);

    static Piece Block(string id, Vector3 at, float height, bool isOurs = true)
    {
        var corners = Solid.Box(new(-20, -20, 0), new(20, 20, height)).ToArray();
        return new(id, "block", @"meshes\block.nif", new(Array.Empty<MeshPart>(), corners), at, Matrix4x4.Identity, 1, isOurs, false, false);
    }

    static ClearanceCheck.Result Run(Piece piece, params Piece[] castle) => ClearanceCheck.Run([Floor], [piece], castle);

    [Theory]
    [InlineData(100, true)]
    [InlineData(300, false)]
    [InlineData(0, true)] // Stands on the floor, and rises into the band.
    public void A_piece_in_the_height_of_a_body_above_a_walkable_triangle_is_reported(float height, bool reported)
    {
        var problems = Run(Block("000010", new(200, 200, height), 40)).Problems;
        if (reported) Assert.Contains("stands where the people of the castle walk", Assert.Single(problems)); else Assert.Empty(problems);
    }

    /// <summary>The works lay no box under what only brushes the edge of the floor.</summary>
    [Theory]
    [InlineData(-16, false)] // 4 units over the edge.
    [InlineData(-10, true)] // 10 units.
    public void A_piece_that_brushes_the_edge_of_the_floor_is_in_nobodys_way(float x, bool reported) =>
        Assert.Equal(reported ? 1 : 0, Run(Block("000010", new(x, 200, 0), 200)).Problems.Count);

    /// <summary>Its feet stand on both sides of the floor.</summary>
    [Theory]
    [InlineData(130, 1)]
    [InlineData(160, 0)]
    public void An_arch_leaves_room_for_a_body_under_it(float height, int reported)
    {
        var corners = new[] { Solid.Box(new(-60, 180, 0), new(-20, 220, 300)), Solid.Box(new(420, 180, 0), new(460, 220, 300)), Solid.Box(new(-60, 180, height), new(460, 220, 300)) }.SelectMany(b => b).ToArray();
        Piece arch = new("000010", "arch", @"meshes\arch.nif", new(Array.Empty<MeshPart>(), corners), default, Matrix4x4.Identity, 1, true, false, false);
        Assert.Equal(reported, Run(arch).Problems.Count);
    }

    [Fact]
    public void A_pillar_through_the_whole_band_is_reported() => Assert.Single(Run(Block("000010", new(200, 200, 0), 400)).Problems);

    /// The collision of a model, cut into strips, does not tell which side faces out: the check does not ask.
    [Theory]
    [InlineData(300, false)]
    [InlineData(0, true)]
    public void Faces_turned_inward_change_nothing(float height, bool reported)
    {
        var block = Block("000010", new(200, 200, height), 400);
        var inward = block.Mesh.Collision.Chunk(3).SelectMany(t => new[] { t[0], t[2], t[1] }).ToArray();
        Assert.Equal(reported, Run(block with { Mesh = new(Array.Empty<MeshPart>(), inward) }).Problems.Count == 1);
    }

    [Fact]
    public void A_rug_passes() => Assert.Empty(Run(Block("000010", new(200, 200, 0), 4)).Problems);

    [Fact]
    public void A_piece_beside_the_mesh_passes() => Assert.Empty(Run(Block("000010", new(600, 200, 100), 40)).Problems);

    [Fact]
    public void A_piece_without_collision_passes() =>
        Assert.Empty(Run(Block("000010", new(200, 200, 100), 40) with { Mesh = new(Array.Empty<MeshPart>(), Array.Empty<Vector3>()) }).Problems);

    /// Lazz's post stands in the band: its restyle copy passes, even wider than it; a piece 40 units away does not.
    [Theory]
    [InlineData(0, 20, true)]
    [InlineData(0, 120, true)]
    [InlineData(40, 20, false)]
    public void A_restyle_of_a_piece_of_the_castle_that_stands_in_the_way_passes(float away, float half, bool passes)
    {
        var post = Block("000001", new(100, 100, 0), 200, isOurs: false);
        var copy = Block("000010", new(100 + away, 100, 0), 180) with { Mesh = new(Array.Empty<MeshPart>(), Solid.Box(new(-half, -half, 0), new(half, half, 180)).ToArray()) };
        var result = ClearanceCheck.Run([Floor], [copy], [post], new Dictionary<string, string> { ["000010"] = "000001" });
        Assert.Equal(passes, result.Problems.Count == 0);
        Assert.Equal(passes ? 1 : 0, result.Exempted.Count);
        if (passes) Assert.Contains("000001", Assert.Single(result.Exempted));
    }

    /// At the very origin of Lazz's post, a new piece is no restyle: wider than the post, it stands in the way.
    [Theory]
    [InlineData(20, true)]
    [InlineData(120, false)]
    public void A_new_piece_at_the_origin_of_a_piece_of_the_castle_keeps_to_its_column(float half, bool passes)
    {
        var post = Block("000001", new(100, 100, 0), 200, isOurs: false);
        var piece = Block("000010", new(100, 100, 0), 180) with { Mesh = new(Array.Empty<MeshPart>(), Solid.Box(new(-half, -half, 0), new(half, half, 180)).ToArray()) };
        Assert.Equal(passes, Run(piece, post).Problems.Count == 0);
    }

    [Theory]
    [InlineData(10, 30, true)] // Near its origin, within its column.
    [InlineData(10, 120, false)] // Near its origin, wider than its column.
    public void A_new_piece_at_the_anchor_of_the_castle_passes_inside_its_column(float away, float width, bool passes)
    {
        var post = Block("000001", new(100, 100, 0), 200, isOurs: false) with
        {
            Mesh = new(Array.Empty<MeshPart>(), Solid.Box(new(-40, -40, 0), new(40, 40, 200)).ToArray()),
        };
        var banner = Block("000010", new(100 + away, 100, 0), 40) with { Mesh = new(Array.Empty<MeshPart>(), Solid.Box(new(-width / 2, -10, 100), new(width / 2, 10, 140)).ToArray()) };
        Assert.Equal(passes, Run(banner, post).Problems.Count == 0);
    }

    [Fact]
    public void Floors_over_one_another_are_each_looked_at()
    {
        var upper = new Shape([new(0, 0, 400), new(400, 0, 400), new(400, 400, 400), new(0, 400, 400)], [new(0, 1, 2), new(0, 2, 3)], []);
        // 300 above the lower floor, 100 below the upper one: only the lower floor sees it.
        Assert.Single(ClearanceCheck.Run([upper, Floor], [Block("000010", new(200, 200, 230), 40)], []).Problems);
    }

    static readonly WayMap.Place West = new("the door", new(20, 200, 0)), East = new("the door", new(380, 200, 0));

    static Cut Around(string parent, Vector3 at, Vector3 half) => new(parent, Matrix4x4.Identity, at, half);

    /// <summary>The box counts for the piece it shows with, and for no other.</summary>
    [Theory]
    [InlineData("Element", 36, true)]
    [InlineData("Another", 36, false)]
    [InlineData("Element", 10, false)] // Narrower than the piece.
    public void A_piece_that_people_walk_around_passes(string parent, float half, bool passes)
    {
        var piece = Block("000010", new(200, 200, 0), 200) with { Parent = "Element" };
        Assert.Equal(passes, ClearanceCheck.Run([Floor], [piece], [], null, [Around(parent, new(200, 200, 90), new(half, half, 120))]).Problems.Count == 0);
    }

    [Fact]
    public void A_box_with_room_around_it_closes_nothing() =>
        Assert.Empty(ClearanceCheck.Closed([Floor], [Around("Element", new(200, 40, 90), new(20, 20, 120))], [West, East], []));

    [Fact]
    public void A_box_beside_a_door_or_a_post_is_reported()
    {
        var cuts = new[] { Around("Element", new(200, 40, 90), new(20, 20, 120)) };
        Assert.Contains("a piece stands 80 units from Anvil at (200, 140, 0): leave 160", ClearanceCheck.Closed([Floor], cuts, [], [new("Anvil", new(200, 140, 0))]));
        // On the floor above.
        Assert.Empty(ClearanceCheck.Closed([Floor], cuts, [], [new("Anvil", new(200, 140, 400))]));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(60, null)]
    [InlineData(150, "on a way 160 wide")]
    [InlineData(200, "people can no longer walk from the door at (20, 200, 0) to the door at (380, 200, 0)")]
    public void Boxes_leave_a_wide_way_between_the_doors(float half, string problem)
    {
        var problems = ClearanceCheck.Closed([Floor], half == 0 ? [] : [Around("Element", new(200, half == 200 ? 200 : 100, 90), new(10, half, 120))], [West, East], []).ToList();
        if (problem == null) Assert.DoesNotContain(problems, p => p.Contains("no longer")); else Assert.Contains(problems, p => p.Contains(problem));
    }

    /// Two boxes that face each other over the way: what counts is the room between them.
    [Theory]
    [InlineData(200, true)]
    [InlineData(120, false)]
    public void Two_boxes_leave_their_whole_gap_to_the_way(float gap, bool passes)
    {
        float half = (400 - gap) / 4;
        var cuts = new[] { Around("Element", new(200, half, 90), new(10, half, 120)), Around("Element", new(200, 400 - half, 90), new(10, half, 120)) };
        Assert.Equal(passes, !ClearanceCheck.Closed([Floor], cuts, [West, East], []).Any(p => p.Contains("on a way 160 wide")));
    }

    /// A floor piece that only theme 2 shows still stands in one of our rooms: the floor goes round it.
    [Fact]
    public void A_floor_piece_of_another_theme_cuts_the_mesh_of_our_room()
    {
        var room = new ThemedRoom();
        var table = room.Block("table", new(-60, -60, 0), new(60, 60, 100));
        var (hunters, imperial) = (room.Element("Hunters", 1, "Rug"), room.Element("Imperial", 2, "Desk"));
        room.Place(table, new(0, 0, 0), imperial.Marker);
        room.Theme("Hunters", 1, hunters.Reference);
        room.Theme("Imperial", 2, imperial.Reference);
        room.Controller();
        var read = new RoomReader([room.Mod], new MeshReader(new Dictionary<string, Mesh>
        {
            [ThemedRoom.Path("table")] = ThemedRoom.Mesh(Solid.Box(new(-60, -60, 0), new(60, 60, 100)).ToArray()),
        })).Read(ThemedRoom.Cell, room.CellKey);
        Assert.Equal(12 * 3, read.Things.Count);
    }

    /// Steps placed at 60 percent are still steps: the same block under another name is a plinth.
    [Theory]
    [InlineData("stairs01", true)]
    [InlineData("platform01", false)]
    public void Only_a_tile_is_part_of_the_floor_when_it_is_smaller(string name, bool isFloor)
    {
        var room = new ThemedRoom();
        room.Place(room.Block(name, new(-150, -150, 0), new(150, 150, 40)), Vector3.Zero);
        var placed = room.Mod.EnumerateMajorRecords<PlacedObject>().Last();
        placed.Scale = .6f;
        var read = new RoomReader([room.Mod], new MeshReader(new Dictionary<string, Mesh> { [ThemedRoom.Path(name)] = ThemedRoom.Mesh(Solid.Box(new(-150, -150, 0), new(150, 150, 40)).ToArray()) })).Read(ThemedRoom.Cell, room.CellKey);
        Assert.Equal((isFloor ? 36 : 0, isFloor ? 0 : 36), (read.Shell.Count, read.Things.Count));
    }

    /// Others walk around a mannequin, and nobody is sent to it nor to the marker that it comes back to.
    [Theory]
    [InlineData("089A85:Skyrim.esm", 12 * 3, 0)]
    [InlineData("089A86:Skyrim.esm", 0, 1)]
    public void Only_a_mannequin_is_a_solid(string who, int corners, int standers)
    {
        var room = new ThemedRoom();
        room.Stand(FormKey.Factory(who), new(100, 100, 0));
        var read = new RoomReader([room.Mod], new MeshReader(new Dictionary<string, Mesh>())).Read(ThemedRoom.Cell, room.CellKey);
        Assert.Equal((corners, standers), (read.Things.Count, read.Standers.Count(s => s.IsPerson)));
    }
}
