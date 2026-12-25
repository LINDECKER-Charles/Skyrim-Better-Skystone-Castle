using System.Text.Json;
using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>The wing of the new collections: what its layout says, and the room markers and the portal that the works write for it, one defect at a time.</summary>
public class HallWingTests
{
    static readonly HallWingWriter.Plan Wing = HallWingWriter.Plan.Read();
    static readonly HallPlan Plan = HallPlan.Read();
    static readonly GalleryWriter.Room Gallery = GalleryWriter.Room.Read();

    static readonly IReadOnlyList<string> OfTheWing = Plan.Rooms.Where(r => r.Key == "connecting" || r.Parent == "connecting").Select(r => r.Key).ToList();
    static readonly IReadOnlyList<HallPlan.Doorway> Doorways = Plan.Doorways.Where(d => d.Rooms.Any(OfTheWing.Contains)).ToList();

    // ---- The layout

    static bool Holds(HallWingWriter.Zone zone, float[] at) =>
        zone.Boxes.Any(b => Enumerable.Range(0, 3).All(a => Math.Abs(at[a] - b.At[a]) <= b.Size[a] / 2));

    static HallWingWriter.Zone Zone(string key) => Wing.Zones.Single(z => z.Key == key);

    [Fact]
    public void Every_piece_goes_with_a_room_or_a_doorway_of_the_plan()
    {
        var known = OfTheWing.Concat(Doorways.Select(d => d.Key)).ToHashSet();
        Assert.All(Wing.Pieces, p => Assert.Contains(p.Key.Split(':')[0], known));
        Assert.Equal(known.Order(), Wing.Pieces.Select(p => p.Key.Split(':')[0]).Distinct().Order());
        Assert.Equal(Wing.Pieces.Length, Wing.Pieces.Select(p => p.Key).Distinct().Count());
    }

    [Fact]
    public void Each_doorway_has_its_arch_where_the_plan_puts_it()
    {
        foreach (var doorway in Doorways)
        {
            var arch = Wing.Pieces.Single(p => p.Key == doorway.Key + ":arch");
            Assert.Equal((doorway.At[0], doorway.At[1], doorway.Scale), (arch.At[0], arch.At[1], arch.Scale));
            Assert.Equal(doorway.Turn, arch.Turn?[2] ?? 0);
        }
    }

    [Fact]
    public void What_the_gallery_has_is_in_its_zone_and_the_wing_in_the_other()
    {
        Assert.All(Wing.Pieces, p => Assert.True(Holds(Zone("wing"), p.At), p.Key));
        var pieces = Gallery.Pieces.Concat(Gallery.Decor).Concat(Gallery.Racks).Concat(Gallery.Plaques).Concat(Gallery.Cases).Concat(Gallery.Mannequins);
        // The grid of the floor was there before the wing, and goes under it.
        Assert.All(pieces, p => Assert.True(Holds(Zone("hall"), p.At) || p.Key.StartsWith("floor:", StringComparison.Ordinal) && Holds(Zone("wing"), p.At), p.Key));
    }

    /// <summary>What a piece is named after says the same as where it stands: the game shows it with that room. A tile goes with the room that it reaches into, an arch with its doorway.</summary>
    [Fact]
    public void Each_piece_shows_with_the_room_it_is_named_after() => Assert.All(Wing.Pieces.Where(p => !p.Key.Contains(":floor") && !p.Key.Contains(":arch")), p =>
    {
        string owner = p.Key.Split(':')[0], room = Plan.RoomAt(p.At[0], p.At[1]);
        Assert.True(room == owner, $"{p.Key} stands in {room}");
    });

    [Theory]
    [InlineData("BadGremlins", "gremlins")]
    [InlineData("StolenGoods", "stolenGoods")]
    [InlineData("DemonSkulls", "skullTower")]
    public void Each_piece_of_a_collection_stands_in_its_room(string patch, string room)
    {
        var layout = CollectionLayout.ReadAll().Single(l => l.Patch == patch);
        var rooms = Plan.Rooms.Where(r => r.Key.StartsWith(room, StringComparison.Ordinal)).ToList();
        Assert.All(layout.Pieces, p => Assert.True(rooms.Any(r => r.Inside.Depth(p.At[0], p.At[1]) > 0), $"{patch}: {p.Item}"));
        Assert.Equal(rooms.Sum(r => r.Pieces), layout.Pieces.Length);
    }

    /// <summary>Four places, and the numbers that a save knows them by.</summary>
    [Fact]
    public void The_suit_of_honour_keeps_its_references()
    {
        var keys = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Tools, "works", "formkeys.json"))).RootElement;
        Assert.Equal((0x23947, 0x23948, 0x23949, 0x2394A), (Key("base:"), Key("marker:"), Key("box:"), Key("")));
        Assert.Equal(new[] { "stand:10" }, Gallery.MovedStands);

        int Key(string part) => keys.GetProperty($"gallery:{part}stand:10").GetInt32();
    }

    // ---- What the works write

    readonly MiniCastle castle = new();

    static readonly HallWingWriter.Plan Small = new(
        [new("hall", [new("north", [0, 300, 0], [400, 200, 400]), new("south", [0, 100, 0], [400, 200, 400])]), new("wing", [new("gallery", [-400, 100, 0], [400, 200, 400])])],
        [new("west", [-200, 100, 0], [100, 200], 90, "hall:south", "wing:gallery")],
        [new("connecting:rock", "000804:Skyrim.esm", [-300, 100, 0])], [new("drop", [-500, 100, 0], [10, 200, 100])]);

    /// The first room of the made-up castle that is ours alone.
    IReadOnlyList<string> Problems(HallWingWriter.Plan plan = null, Action<IReadOnlyList<PlacedObject>> change = null)
    {
        var cell = castle.Builder.AddCell("wing", "BSC_WingTest", "Wing", castle.Hall);
        new HallWingWriter(castle.Builder, cell, MiniCastle.Here).Write(plan ?? Small);
        change?.Invoke(cell.Persistent.Concat(cell.Temporary).OfType<PlacedObject>().ToList());
        var report = new Report();
        ZoneChecks.Run(castle.Set(), report);
        return report.Problems;
    }

    static PlacedObject Portal(IReadOnlyList<PlacedObject> placed) => placed.Single(p => p.Base.FormKey == HallWingWriter.PortalMarker);

    static IReadOnlyList<PlacedObject> Rooms(IReadOnlyList<PlacedObject> placed) => placed.Where(p => p.Base.FormKey == HallWingWriter.RoomMarker).ToList();

    [Fact]
    public void What_the_works_write_has_no_problem() => Assert.Empty(Problems(change: placed =>
    {
        Assert.Equal(3, Rooms(placed).Count);
        Assert.All(Rooms(placed), r => Assert.Equal(0x400, r.MajorRecordFlagsRaw));
        Assert.Equal(0, Portal(placed).MajorRecordFlagsRaw);
        Assert.Single(Rooms(placed), r => r.Unknown == 1);
    }));

    [Fact]
    public void A_piece_that_nobody_would_see() =>
        Assert.Contains(Problems(change: placed => placed.Single(p => p.Base.FormKey.ID == 0x804).Placement.Position = MiniCastle.Here + new Noggog.P3Float(0, 0, 900)), p => p.Contains("stands in no room marker"));

    [Fact]
    public void A_piece_on_the_portal() =>
        Assert.Contains(Problems(change: placed => placed.Single(p => p.Base.FormKey.ID == 0x804).Placement.Position = MiniCastle.Here + new Noggog.P3Float(-200, 160, 0)), p => p.Contains("both sides of a portal"));

    [Fact]
    public void The_arch_around_the_portal() =>
        Assert.Empty(Problems(change: placed => placed.Single(p => p.Base.FormKey.ID == 0x804).Placement.Position = MiniCastle.Here + new Noggog.P3Float(-200, 100, 0)));

    [Fact]
    public void A_model_kept_far_from_the_rooms() =>
        Assert.Empty(Problems(change: placed => placed.Single(p => p.Base.FormKey.ID == 0x804).Placement.Position = MiniCastle.Here + new Noggog.P3Float(20000, 0, 0)));

    [Fact]
    public void A_portal_away_from_the_edge() =>
        Assert.Contains(Problems(change: placed => Portal(placed).Placement.Position = MiniCastle.Here + new Noggog.P3Float(-190, 100, 0)), p => p.Contains("is not on the edge"));

    [Fact]
    public void A_portal_turned_the_wrong_way() => Assert.Contains(Problems(change: placed => Portal(placed).Placement.Rotation = default), p => p.Contains("is not on the edge"));

    [Fact]
    public void A_portal_inside_one_room() =>
        Assert.Contains(Problems(change: placed => Portal(placed).Portals[0].Destination.SetTo(Rooms(placed)[0].FormKey)), p => p.Contains("already count as one"));

    [Fact]
    public void Rooms_that_only_link_one_way() => Assert.Contains(Problems(change: placed => Rooms(placed)[1].LinkedRooms.Clear()), p => p.Contains("does not link back"));

    [Fact]
    public void A_group_that_no_room_leads() => Assert.Contains(Problems(change: placed => Rooms(placed)[0].Unknown = 0), p => p.Contains("lead the others"));

    [Fact]
    public void Two_groups_that_overlap() =>
        Assert.Contains(Problems(Small with { Zones = [Small.Zones[0], new("wing", [new("gallery", [-350, 100, 0], [400, 200, 400])])] }), p => p.Contains("overlap, and are not linked"));
}
