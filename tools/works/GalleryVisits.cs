using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The visits of the guests to the gallery: each room of the castle has its own hour, whoever stays there. A guest follows a way from one piece to
/// the next, stops before each, then rests in the court until the visit is over. The places come from the layout of the gallery alone.</summary>
sealed class GalleryVisits
{
    /// <summary>Hour of the first visit, hours that a visit spends walking, from the bed on, and at rest in the court.</summary>
    public const int Opens = 8, Tour = 3, Rest = 1;

    /// <summary>Seconds in front of each piece. An hour of the game is three minutes: about one to come from the bed, and two for a way.</summary>
    public const float Look = 12;

    /// <summary>The rooms in the order of a visit, from the door of the stairs. The court comes last: people rest there.</summary>
    public static readonly string[] Circuit = ["exhibition", "hall", "ducks", "eggs", "dolls", "globes", "lovecraft", "jars", "banquet", "treasury", "court"];

    /// BrowseIdleMarker, of the market stalls: someone who looks closely at something, a hand on their chin at times.
    static readonly FormKey Browsing = GoodsFactory.Vanilla("0A2BBF");

    /// How near a stop someone has to come, as most patrols of the game, and what the court holds around the last stop: its benches.
    const float Near = 150;
    const uint Court = 700;

    static readonly string[] Sides = ["West", "East"];

    readonly PluginBuilder plugin;
    readonly FormKey served;
    readonly IReadOnlyList<(FormKey First, FormKey Last)> ways;
    readonly int rooms;

    /// <param name="served">Global that is 1 while a meal is on the table: nobody visits anything then.</param>
    /// <param name="rooms">How many rooms the guests have.</param>
    public GalleryVisits(PluginBuilder plugin, Cell cell, GalleryWriter.Room gallery, FormKey served, int rooms)
    {
        (this.plugin, this.served, this.rooms) = (plugin, served, rooms);
        if (Opens + rooms - 1 + Tour + Rest > 22) throw new InvalidOperationException($"{rooms} guest rooms: the last visit to the gallery would end at night");
        ways = Ways(gallery.Strolls, gallery.Arrival.At).Select(way => Lay(cell, gallery.OriginInCell, way)).ToList();
    }

    /// <summary>Two ways through the same rooms, one along each side: every place to stop is on one of them. Those in the middle are for the east, which has fewer.
    /// In a room, the next stop is always the nearest one.</summary>
    /// <param name="arrival">Where the guests come in.</param>
    public static IReadOnlyList<IReadOnlyList<GalleryWriter.Stop>> Ways(IReadOnlyList<GalleryWriter.Stop> stops, float[] arrival)
    {
        if (stops.FirstOrDefault(s => Array.IndexOf(Circuit, RoomOf(s)) < 0) is { } stray) throw new InvalidOperationException($"{stray.Key}: no visit goes through this room of the gallery");
        var ways = new[] { stops.Where(s => s.At[0] < 0), stops.Where(s => s.At[0] >= 0) }.Select(side => InOrder(side, arrival)).ToList();
        if (ways.Any(w => w.Count < 2 || RoomOf(w[^1]) != Circuit[^1])) throw new InvalidOperationException("a way through the gallery needs two places to stop at least, the last one in the court");
        return ways;
    }

    static List<GalleryWriter.Stop> InOrder(IEnumerable<GalleryWriter.Stop> side, float[] arrival)
    {
        var (way, here) = (new List<GalleryWriter.Stop>(), arrival);
        foreach (var room in side.GroupBy(RoomOf).OrderBy(r => Array.IndexOf(Circuit, r.Key)))
            for (var left = room.ToList(); left.Count > 0; left.Remove(way[^1]))
            {
                way.Add(left.MinBy(s => MathF.Pow(s.At[0] - here[0], 2) + MathF.Pow(s.At[1] - here[1], 2)));
                here = way[^1].At;
            }
        return way;
    }

    static string RoomOf(GalleryWriter.Stop stop) => stop.Key.Split(':')[0];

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
