using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The visits of the guests to the gallery: each room of the castle has its own hour, whoever stays there. A guest looks at three rooms of the collections, an hour in each, then
/// rests in the court until the visit is over. A room that does not show (<see cref="HallRoomsWriter"/>) is left out: its hour goes to the exhibition and the court, which always do.
/// The places come from the layout of the gallery alone.</summary>
sealed class GalleryVisits
{
    /// <summary>Hour of the first visit, hours that a visit spends walking, from the bed on, and at rest in the court.</summary>
    public const int Opens = 8, Tour = 3, Rest = 1;

    /// <summary>Seconds in front of each piece. An hour of the game is three minutes.</summary>
    public const float Look = 12;

    /// BrowseIdleMarker, of the market stalls: someone who looks closely at something, a hand on their chin at times.
    static readonly FormKey Browsing = GoodsFactory.Vanilla("0A2BBF");

    /// How near a stop someone has to come, as most patrols of the game, and what the court holds around the last stop: its benches.
    const float Near = 150;
    const uint Court = 700;

    static readonly string[] Sides = ["West", "East"];

    readonly PluginBuilder plugin;
    readonly FormKey served;
    readonly HallRoomsWriter hall;
    readonly IReadOnlyList<(FormKey First, FormKey Last)> ways;
    readonly IReadOnlyList<(string Room, FormKey First)> rings;
    readonly int rooms;

    /// <param name="served">Global that is 1 while a meal is on the table: nobody visits anything then.</param>
    /// <param name="rooms">How many rooms the guests have.</param>
    /// <param name="hall">Says which rooms of the gallery show.</param>
    public GalleryVisits(PluginBuilder plugin, Cell cell, GalleryWriter.Room gallery, FormKey served, int rooms, HallRoomsWriter hall)
    {
        (this.plugin, this.served, this.rooms, this.hall) = (plugin, served, rooms, hall);
        if (Opens + rooms - 1 + Tour + Rest > 22) throw new InvalidOperationException($"{rooms} guest rooms: the last visit to the gallery would end at night");
        ways = Ways(hall.Plan, gallery.Strolls, gallery.Arrival.At).Select(way => Lay(cell, gallery.OriginInCell, way)).ToList();
        rings = Rings(hall.Plan, gallery.Strolls).Select(ring => (ring.Room, Lay(cell, gallery.OriginInCell, ring.Stops).First)).ToList();
        if (!Enumerable.Range(0, Tour).Select(hour => RingOf(0, hour, rings.Count)).Distinct().Skip(Tour - 1).Any()) throw new InvalidOperationException($"{rings.Count} rooms of the gallery to visit: a guest would see one twice");
    }

    /// <summary>Two ways through the rooms that always show, one along each side. Those in the middle are for the east, which has fewer.
    /// In a room, the next stop is always the nearest one.</summary>
    /// <param name="arrival">Where the guests come in.</param>
    public static IReadOnlyList<IReadOnlyList<GalleryWriter.Stop>> Ways(HallPlan plan, IReadOnlyList<GalleryWriter.Stop> stops, float[] arrival)
    {
        if (stops.FirstOrDefault(s => !plan.Rooms.Any(r => r.Holds(s.Key))) is { } stray) throw new InvalidOperationException($"{stray.Key}: the gallery has no such room to visit");
        var always = plan.Rooms.Where(r => HallPlan.AlwaysShown.Contains(r.Key)).ToList();
        var open = stops.Where(s => always.Any(r => r.Holds(s.Key))).ToList();
        var ways = new[] { open.Where(s => s.At[0] < 0), open.Where(s => s.At[0] >= 0) }.Select(side => InOrder(always, side, arrival)).ToList();
        if (ways.Any(w => w.Count < 2 || !always[^1].Holds(w[^1].Key))) throw new InvalidOperationException("a way through the gallery needs two places to stop at least, the last one in the court");
        return ways;
    }

    /// <summary>The places to stop of each room that may close and that is built: a ring of its own, for no link of a reference changes in a game.</summary>
    public static IReadOnlyList<(string Room, IReadOnlyList<GalleryWriter.Stop> Stops)> Rings(HallPlan plan, IReadOnlyList<GalleryWriter.Stop> stops)
    {
        var rings = plan.Closable.Where(r => !r.New).Select(r => (r.Key, Stops: (IReadOnlyList<GalleryWriter.Stop>)stops.Where(s => r.Holds(s.Key)).ToList())).ToList();
        if (rings.FirstOrDefault(r => r.Stops.Count < 2) is { Key: { } poor }) throw new InvalidOperationException($"{poor}: a guest needs two places to stop in a room of the gallery");
        return rings;
    }

    /// <summary>The ring that the guests of a room follow during an hour of their visit. Those who are in the gallery at the same time never look at the same room.</summary>
    /// <param name="from">Hour at which their visit starts.</param>
    /// <param name="hour">Of the visit, from 0.</param>
    public static int RingOf(int from, int hour, int rings) => (from + 3 * hour) % rings;

    static List<GalleryWriter.Stop> InOrder(IReadOnlyList<HallPlan.Room> rooms, IEnumerable<GalleryWriter.Stop> side, float[] arrival)
    {
        var (way, here) = (new List<GalleryWriter.Stop>(), arrival);
        foreach (var room in rooms)
            for (var left = side.Where(s => room.Holds(s.Key)).ToList(); left.Count > 0; left.Remove(way[^1]))
            {
                way.Add(left.MinBy(s => MathF.Pow(s.At[0] - here[0], 2) + MathF.Pow(s.At[1] - here[1], 2)));
                here = way[^1].At;
            }
        return way;
    }

    /// <summary>Hour at which the visits of a room start. The first half of the rooms takes every other hour, the other half the ones between: a wing that is let alone
    /// has someone in the gallery all day too.</summary>
    /// <param name="room">Its place among the <paramref name="rooms"/> guest rooms, from 0.</param>
    public static int HourOf(int room, int rooms)
    {
        int half = (rooms + 1) / 2;
        return Opens + (room < half ? 2 * room : 2 * (room - half) + 1);
    }

    /// <summary>What comes first in the day of the guests of a room. A save that holds a guest already finds it like any change to a day: see docs/HOUSEHOLD.md.</summary>
    public IEnumerable<FormKey> Of(int room, Func<string, Func<FormKey, string, Package>, FormKey> once)
    {
        int side = room % ways.Count, from = HourOf(room, rooms), rest = from + Tour;
        for (int hour = from; hour < rest; hour++)
        {
            var (name, first) = rings[RingOf(from, hour - from, rings.Count)];
            var hours = Schedule.Between(hour, hour + 1);
            yield return once($"GalleryVisit_{name}{hour}to{hour + 1}", (form, title) => PackageFactory.Patrol(form, title, first, Near, hours, [.. When(), PackageCondition.GlobalIs(hall.Shows(name).Value, 1)]));
        }
        // For the hours of the rooms that do not show.
        yield return once($"GalleryTour{Sides[side]}{from}to{rest}", (form, name) => PackageFactory.Patrol(form, name, ways[side].First, Near, Schedule.Between(from, rest), When()));
        yield return once($"GalleryRest{Sides[side]}{rest}to{rest + Rest}", (form, name) => PackageFactory.Sandbox(form, name, PackageArea.Near(ways[side].Last, Court), Schedule.Between(rest, rest + Rest),
            new(Eat: false, Sleep: false, SpecialFurniture: false), When()));
    }

    /// The gallery is never boarded up. What leads there from the beds is: the dining hall.
    Condition[] When() => [PackageCondition.GlobalIs(served, 0), plugin.WhenOwned("SectionDiningHall")];

    /// Each stop leads to the next, and the last one to the first.
    (FormKey First, FormKey Last) Lay(Cell cell, P3Float origin, IReadOnlyList<GalleryWriter.Stop> way)
    {
        var placed = way.Select(stop =>
        {
            var marker = plugin.Place(cell, "gallery:stop:" + stop.Key, Browsing, origin + new P3Float(stop.At[0], stop.At[1], stop.At[2]), new(0, 0, stop.Turn * Geometry.Degree),
                editorId: "BSC_GalleryStop_" + stop.Key.Replace(":", "_"), persistent: true);
            marker.Patrol = new Patrol { IdleTime = Look };
            marker.Patrol.Topics.Add(new TopicReference());
            return marker;
        }).ToList();
        for (int i = 0; i < placed.Count; i++)
        {
            var next = new LinkedReferences();
            next.Reference.SetTo(placed[(i + 1) % placed.Count].FormKey);
            placed[i].LinkedReferences.Add(next);
        }
        return (placed[0].FormKey, placed[^1].FormKey);
    }
}
