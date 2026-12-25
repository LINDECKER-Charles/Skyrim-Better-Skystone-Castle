extern alias navmesh;
using System.Numerics;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using navmesh::CastleNavmesh;

namespace CastleTests;

/// <summary>A guest walks from a bedroom to a stop of the gallery through a load door, then one thing at a time stands in the way.</summary>
public class WalkTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const uint BoxLayer = 49;

    readonly SkyrimMod mod = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), Release), castle = new(ModKey.FromFileName("SkystoneCastle.esp"), Release);
    readonly CellSubBlock rooms = new() { GroupType = GroupTypeEnum.InteriorCellSubBlock };
    readonly Cell bedroom, gallery;
    readonly PlacedObject stop, last;
    readonly Package tour;
    uint next = 0x000900;

    public WalkTests()
    {
        mod.Cells.Records.Add(new CellBlock { GroupType = GroupTypeEnum.InteriorCellBlock, SubBlocks = { rooms } });
        (bedroom, gallery) = (Room("BSC_Bedroom"), Room("BSC_CollectionHall"));
        Join(bedroom, gallery);
        (stop, last) = (Place(gallery, new(50, 350, 0)), Place(gallery, new(350, 350, 0)));
        Lead(stop, last);
        Lead(last, stop);

        var guest = new PlacedNpc(Next(), Release) { Placement = new Placement { Position = new(350, 50, 0) } };
        bedroom.Persistent.Add(guest);
        tour = PackageFactory.Patrol(Next(), "BSC_PackTour", stop.FormKey, 150);
        mod.Packages.Add(tour);
        var household = new Quest(Next(), Release) { EditorID = "BSC_HouseholdQuest" };
        var alias = new QuestAlias { ID = 20, Name = "Guest1" };
        alias.ForcedReference.SetTo(guest);
        alias.PackageData.Add(tour);
        household.Aliases.Add(alias);
        mod.Quests.Add(household);
    }

    FormKey Next() => new(mod.ModKey, next++);

    Cell Room(string name)
    {
        var cell = new Cell(Next(), Release) { EditorID = name, Flags = Cell.Flag.IsInteriorCell };
        rooms.Cells.Add(cell);
        return cell;
    }

    PlacedObject Place(Cell cell, Vector3 at)
    {
        var placed = new PlacedObject(Next(), Release) { MajorRecordFlagsRaw = 0x400, Placement = new Placement { Position = new(at.X, at.Y, at.Z) } };
        cell.Persistent.Add(placed);
        return placed;
    }

    static void Lead(PlacedObject from, PlacedObject to)
    {
        var link = new LinkedReferences();
        link.Reference.SetTo(to);
        from.LinkedReferences.Add(link);
    }

    /// A square of 400 with its doors on the first triangle, beside x = 0 and y = 0.
    void Pave(Cell cell, float from = 0, params PlacedObject[] doors)
    {
        var shape = new Shape([new(from, 0, 0), new(from + 400, 0, 0), new(from + 400, 400, 0), new(from, 400, 0)], [new(0, 1, 2), new(0, 2, 3)], doors.Select(d => new DoorFace(0, d.FormKey)).ToList());
        cell.NavigationMeshes.Add(new NavigationMesh(Next(), Release) { Data = DerivedFields.Data(shape, cell.FormKey) });
    }

    /// Two doors that lead to each other, on the floors of their rooms.
    void Join(Cell one, Cell other, float x = 200)
    {
        var (here, there) = (Place(one, new(x, 0, 0)), Place(other, new(x, 0, 0)));
        foreach (var (from, to) in new[] { (here, there), (there, here) })
        {
            from.TeleportDestination = new TeleportDestination { Position = new(x, 40, 0) };
            from.TeleportDestination.Door.SetTo(to);
        }
        foreach (var (cell, door) in new[] { (one, here), (other, there) })
        {
            var old = cell.NavigationMeshes.SelectMany(m => m.Data.DoorTriangles).Select(d => d.Door.FormKey).ToHashSet();
            cell.NavigationMeshes.Clear();
            Pave(cell, 0, [.. cell.Persistent.OfType<PlacedObject>().Where(p => old.Contains(p.FormKey)), door]);
        }
    }

    IReadOnlyList<string> Problems() => VisitCheck.Run(mod, castle, new RoomReader([castle, mod], new MeshReader(new Dictionary<string, Mesh>())));

    void Finds(string text) => Assert.Contains(Problems(), p => p.Contains(text));

    [Fact]
    public void A_way_through_a_door_has_no_problem() => Assert.Empty(Problems());

    [Fact]
    public void A_stop_beside_the_floor()
    {
        last.Placement.Position = new P3Float(600, 200, 0);
        Finds("no way leads there");
    }

    /// The floors touch, but no triangle of one knows a triangle of the other.
    [Fact]
    public void A_stop_on_an_island()
    {
        Pave(gallery, 400);
        last.Placement.Position = new P3Float(600, 200, 0);
        Finds("no way leads there");
    }

    [Fact]
    public void A_door_that_the_floor_does_not_know()
    {
        gallery.NavigationMeshes.Clear();
        Pave(gallery);
        Finds("no way leads there");
    }

    [Fact]
    public void A_guest_who_stands_beside_the_floor()
    {
        bedroom.Persistent.OfType<PlacedNpc>().Single().Placement.Position = new P3Float(900, 0, 0);
        Finds("the guest stands away from the floor");
    }

    [Theory]
    [InlineData("BSC_DeepArmory")]
    [InlineData("BSC_GreatLibrary")]
    public void A_visit_to_a_private_room(string room)
    {
        gallery.EditorID = room;
        Finds("no guest goes to " + room);
    }

    [Fact]
    public void A_way_through_a_private_room()
    {
        foreach (var door in new[] { bedroom, gallery }.SelectMany(c => c.Persistent).OfType<PlacedObject>()) door.TeleportDestination = null;
        var vault = Room("BSC_DeepArmory");
        Join(bedroom, vault);
        Join(vault, gallery);
        Finds("the way there goes through BSC_DeepArmory");
    }

    /// The way of the plugin as it starts is sound, and a shorter one leads through a private room once a script shows its door.
    [Fact]
    public void A_door_shown_later_on_that_leads_through_a_private_room()
    {
        var hall = Room("BSC_Passage");
        foreach (var door in new[] { bedroom, gallery }.SelectMany(c => c.Persistent).OfType<PlacedObject>()) door.TeleportDestination = null;
        Join(bedroom, hall);
        Join(hall, gallery, 380);
        Assert.Empty(Problems());
        var vault = Room("BSC_DeepArmory");
        Join(bedroom, vault);
        Join(vault, gallery);
        foreach (var door in bedroom.Persistent.OfType<PlacedObject>().Where(d => d.TeleportDestination?.Door.FormKey is { } to && vault.Persistent.Any(v => v.FormKey == to))) door.MajorRecordFlagsRaw |= 0x800;
        Finds("the way there goes through BSC_DeepArmory");
    }

    /// The boards of a section across the room: the way is open once it is bought, and the package waits for that.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_way_that_boards_close(bool waits)
    {
        var owned = new GlobalFloat(Next(), Release) { EditorID = "BSC_OwnsWing" };
        mod.Globals.Add(owned);
        var marker = Place(gallery, default);
        marker.MajorRecordFlagsRaw |= 0x800;
        Place(gallery, default).VirtualMachineAdapter = Scripts.Attach("BSC_Section", Scripts.Of("Owned", owned.FormKey), Scripts.Of("Shown", marker.FormKey));
        var boards = Place(gallery, new(200, 200, 0));
        boards.CollisionLayer = BoxLayer;
        boards.Primitive = new PlacedPrimitive { Type = PlacedPrimitive.TypeEnum.Box, Bounds = new(1000, 60, 300) };
        boards.EnableParent = PluginBuilder.Follow(marker.FormKey, opposite: true);
        if (waits) tour.Conditions.Add(PackageCondition.GlobalIs(owned.FormKey, 1));
        Assert.Equal(waits, Problems().Count == 0);
    }

    // ---- The rooms of the hall

    /// Two rooms one behind the other in the gallery, from the south to the north, each behind a doorway across it: the stops are in the last one, "west".
    /// <param name="second">The doorway of "west" stands between it and the hall instead, and "banquet" is beside the way.</param>
    (FormKey West, FormKey Banquet, IReadOnlyList<PlacedObject> Boxes) CloseRooms(bool second = false)
    {
        FormKey Listed(string name, params FormKey[] items)
        {
            var list = new FormList(Next(), Release) { EditorID = "BSC_" + name };
            foreach (var item in items) list.Items.Add(new FormLink<ISkyrimMajorRecordGetter>(item));
            mod.FormLists.Add(list);
            return list.FormKey;
        }
        FormKey Named(string name)
        {
            var marker = Place(gallery, default);
            marker.EditorID = name;
            return marker.FormKey;
        }
        FormKey Global(string room)
        {
            var global = new GlobalShort(Next(), Release) { EditorID = "BSC_HallShows_" + room, Data = 1 };
            mod.Globals.Add(global);
            return global.FormKey;
        }
        PlacedObject Wall(FormKey doorway, float y)
        {
            var box = Place(gallery, new(200, y, 0));
            box.CollisionLayer = BoxLayer;
            box.Primitive = new PlacedPrimitive { Type = PlacedPrimitive.TypeEnum.Box, Bounds = new(1000, 40, 300) };
            box.EnableParent = PluginBuilder.Follow(doorway, opposite: true);
            return box;
        }
        var (banquet, west) = (Global("banquet"), Global("west"));
        var doorways = new[] { Named("BSC_HallDoorway_court_banquet"), Named(second ? "BSC_HallDoorway_court_west" : "BSC_HallDoorway_banquet_west") };
        IReadOnlyList<PlacedObject> boxes = [Wall(doorways[0], second ? 5000 : 100), Wall(doorways[1], 220)];
        var none = Listed("None");
        Place(gallery, default).VirtualMachineAdapter = Scripts.Attach("BSC_HallRooms", Scripts.Of("Rooms", Listed("Rooms", Named("BSC_HallRoom_banquet"), Named("BSC_HallRoom_west"))),
            Scripts.Of("Doorways", Listed("Doorways", doorways)), Scripts.Of("Visited", Listed("Visited", banquet, west)), Scripts.Of("Layers", Listed("Layers", none, none)), Scripts.Of("Pairs", Listed("Pairs", none, none)));
        return (west, banquet, boxes);
    }

    void WaitFor(FormKey global) => tour.Conditions.Add(PackageCondition.GlobalIs(global, 1));

    [Fact]
    public void A_way_through_the_rooms_that_lead_there()
    {
        WaitFor(CloseRooms().West);
        Assert.Empty(Problems());
    }

    /// A game where nothing shows but what always does.
    [Fact]
    public void A_way_that_goes_through_a_room_which_may_be_closed()
    {
        CloseRooms();
        Finds("no way leads there");
    }

    /// The last room does not show: that the first one does is not enough.
    [Fact]
    public void A_way_that_waits_for_the_wrong_room()
    {
        WaitFor(CloseRooms().Banquet);
        Finds("no way leads there");
    }

    [Fact]
    public void A_box_that_a_doorway_does_not_take_away()
    {
        var (west, _, boxes) = CloseRooms();
        WaitFor(west);
        boxes[1].EnableParent = null;
        Finds("no way leads there");
    }

    [Fact]
    public void A_doorway_without_its_box()
    {
        var (west, _, boxes) = CloseRooms();
        WaitFor(west);
        gallery.Persistent.Remove(boxes[1]);
        Finds("nothing keeps people from the wall");
    }

    /// The other room is beside the way: closed, it stops nobody.
    [Fact]
    public void A_room_beside_the_way_may_be_closed()
    {
        WaitFor(CloseRooms(second: true).West);
        Assert.Empty(Problems());
    }
}
