using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>What the audit says of the visits to the gallery, one defect at a time, and how the works lay them out.</summary>
public class VisitTests
{
    readonly MiniCastle castle = new();

    MiniHousehold House => castle.Household;

    IReadOnlyList<string> Problems()
    {
        var report = new Report();
        VisitChecks.Run(castle.Set(), report);
        return report.Problems;
    }

    void Finds(string text) => Assert.Contains(Problems(), p => p.Contains(text));

    [Fact]
    public void A_ring_of_stops_by_day_has_no_problem() => Assert.Empty(Problems());

    [Fact]
    public void A_guest_who_never_goes()
    {
        House.Quest.Aliases.Single(a => a.Name == "Guest").PackageData.RemoveAll(p => p.FormKey == House.Tour.FormKey);
        Finds("never visits the gallery");
        Finds("BSC_GalleryStop_East");
    }

    [Fact]
    public void A_visit_without_hours()
    {
        House.Tour.ScheduleHour = -1;
        Finds("would never leave the gallery");
    }

    [Fact]
    public void A_visit_at_night()
    {
        var sleep = castle.Builder.Add(PackageFactory.Sleep(castle.Builder.Key("pack:Night"), "BSC_PackNight", PackageArea.Near(House.Table.FormKey, 500), Schedule.Between(22, 6)));
        House.Quest.Aliases.Single(a => a.Name == "Guest").PackageData.Insert(1, new FormLink<IPackageGetter>(sleep.FormKey));
        Assert.Empty(Problems());
        House.Tour.ScheduleHour = 5;
        Finds("from sleeping");
    }

    [Fact]
    public void A_way_that_breaks_off()
    {
        House.Stops[1].LinkedReferences.Clear();
        Finds("the way breaks off at");
    }

    [Fact]
    public void A_patrol_that_goes_nowhere()
    {
        House.Stops[0].LinkedReferences.Clear();
        Finds("is a patrol that goes nowhere");
        Finds("no guest passes there");
    }

    [Fact]
    public void A_stop_that_nobody_stops_at()
    {
        House.Stops[1].Patrol = null;
        Finds("which has no patrol data");
    }

    [Fact]
    public void A_stop_that_the_game_may_not_know()
    {
        House.Stops[1].MajorRecordFlagsRaw = 0;
        var report = new Report();
        HouseholdChecks.Run(castle.Set(), report);
        Assert.Contains(report.Problems, p => p.Contains("which is not a persistent reference"));
    }

    [Fact]
    public void Too_many_guests_at_once()
    {
        var rooms = House.Quest.VirtualMachineAdapter.Scripts.Single().Properties.OfType<ScriptObjectListProperty>().Single(p => p.Name == "Rooms");
        for (int i = 0; i < VisitChecks.Crowd; i++) rooms.Objects.Add(rooms.Objects[0].DeepCopy());
        Finds($"{VisitChecks.Crowd + 1} guests visit the gallery at 10:00");
    }

    static readonly HallPlan Plan = HallPlan.Read();

    /// <summary>A ring for each room that may close, and two ways through those that never do.</summary>
    [Fact]
    public void Every_place_to_stop_is_on_one_way_and_those_that_never_close_end_in_the_court()
    {
        var gallery = GalleryWriter.Room.Read();
        var (stops, ways, rings) = (gallery.Strolls, GalleryVisits.Ways(Plan, gallery.Strolls, gallery.Arrival.At), GalleryVisits.Rings(Plan, gallery.Strolls));
        Assert.Equal(2, ways.Count);
        Assert.Equal(stops.Select(s => s.Key).Order(), ways.SelectMany(w => w).Concat(rings.SelectMany(r => r.Stops)).Select(s => s.Key).Order());
        Assert.All(ways, w => Assert.StartsWith("court:", w[^1].Key));
        Assert.All(ways.SelectMany(w => w), s => Assert.True(RoomAt(s) is { } room && HallPlan.AlwaysShown.Contains(room), s.Key));
        Assert.Equal(Plan.Closable.Where(r => !r.New).Select(r => r.Key), rings.Select(r => r.Room));
        Assert.All(rings, r => Assert.All(r.Stops, s => Assert.Equal(r.Room, RoomAt(s))));

        static string RoomAt(GalleryWriter.Stop stop) => Plan.Rooms.SingleOrDefault(r => r.Inside.Depth(stop.At[0], stop.At[1]) > 0)?.Key;
    }

    [Fact]
    public void In_a_room_the_nearest_piece_comes_next()
    {
        GalleryWriter.Stop[] stops = [new("hall:far", [-10, 300, 0], 0), new("hall:near", [-10, 100, 0], 0), new("court:west", [-10, 900, 0], 0), new("hall:east", [10, 0, 0], 0), new("court:east", [10, 900, 0], 0)];
        Assert.Equal(["hall:near", "hall:far", "court:west"], GalleryVisits.Ways(Plan, stops, [0, 0, 0])[0].Select(s => s.Key));
    }

    [Fact]
    public void A_place_to_stop_in_an_unknown_room_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => GalleryVisits.Ways(Plan, [.. GalleryWriter.Room.Read().Strolls, new("cellar:cask", [0, 0, 0], 0)], [0, 0, 0]));

    [Fact]
    public void A_room_with_a_single_place_to_stop_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => GalleryVisits.Rings(Plan, GalleryWriter.Room.Read().Strolls.Where(s => s.Key != "jars:shelf").ToList()));

    /// <summary>Over a day, every room is seen, no guest sees one twice in a visit, and two who are there at the same time never look at the same one. With the rooms of today, and with those to come.</summary>
    [Theory]
    [InlineData(8)]
    [InlineData(13)]
    public void The_rooms_are_shared_out(int rings)
    {
        const int Rooms = 10;
        var seen = Enumerable.Range(0, Rooms).Select(r => GalleryVisits.HourOf(r, Rooms))
            .SelectMany(from => Enumerable.Range(0, GalleryVisits.Tour).Select(hour => (From: from, Hour: from + hour, Ring: GalleryVisits.RingOf(from, hour, rings)))).ToList();
        Assert.Equal(rings, seen.Select(s => s.Ring).Distinct().Count());
        Assert.All(seen.GroupBy(s => s.From), v => Assert.Equal(GalleryVisits.Tour, v.Select(s => s.Ring).Distinct().Count()));
        Assert.All(seen.GroupBy(s => s.Hour), h => Assert.Equal(h.Count(), h.Select(s => s.Ring).Distinct().Count()));
    }

    /// Ten rooms, an hour each: the first five and the last five both spread over the day.
    [Theory]
    [InlineData(10)]
    [InlineData(7)]
    public void Each_room_has_its_own_hour(int rooms) =>
        Assert.Equal(Enumerable.Range(GalleryVisits.Opens, rooms), Enumerable.Range(0, rooms).Select(r => GalleryVisits.HourOf(r, rooms)).Order());
}
