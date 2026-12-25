using CastleWorks;

namespace CastleTests;

/// <summary>The rooms of the Collection Hall in the small castle: the markers that <c>BSC_HallRooms</c> turns, and those of what a layer has in one of these rooms, which <c>BSC_DecorThemes</c>
/// turns. Every rule that the player could see broken is looked at each time that a wall comes or goes.</summary>
sealed partial class MiniDetail
{
    sealed record Other;

    /// <summary>Something that lies in the hall, from the middle of the court.</summary>
    public sealed record Dropped(double X, double Y);

    public static readonly Room Collections = new("BSC_CollectionHall");

    readonly Dictionary<Marker, (Marker Layer, int Room)> pairs = [];

    /// <summary>Whether what follows a marker shows: a save holds a state of its own for it, that lasts until the marker changes or is cycled with the calls that wait.</summary>
    readonly Dictionary<Marker, bool> pieces = [];

    HallPlan plan;
    IReadOnlyList<HallPlan.Room> hallRooms = [];
    IReadOnlyList<HallPlan.Doorway> doorways = [];
    Setting[] shows = [];

    /// <summary>The script of the hall. Null in a castle without these rooms.</summary>
    public Papyrus.Instance Walls { get; private set; }
    public Marker[] RoomMarkers { get; private set; } = [];
    public Marker[] DoorwayMarkers { get; private set; } = [];
    public HashSet<string> Patches { get; } = [];

    /// <summary>How many times a marker of the hall was turned.</summary>
    public int Walled { get; private set; }

    IReadOnlyList<Marker> BuildHall(HallPlan hall, IReadOnlyList<Marker> all, Random random)
    {
        plan = hall;
        (hallRooms, doorways) = (hall.Closable.Where(r => !r.New).ToList(), hall.ClosingDoorways.Where(d => !hall.IsNew(d)).ToList());
        (RoomMarkers, DoorwayMarkers) = (hallRooms.Select(On).ToArray(), doorways.Select(On).ToArray());
        shows = hallRooms.Select(_ => new Setting { Value = 1 }).ToArray();
        for (int room = 0; room < hallRooms.Count; room++)
            foreach (var layer in all.Where(_ => random.Next(6) == 0)) pairs[new($"Pair {hallRooms[room].Key} {layer}")] = (layer, room);
        Walls = new([Source("BSC_LastVisit"), Source("BSC_HallRooms")], this);
        List ByRoom(Func<KeyValuePair<Marker, (Marker Layer, int Room)>, object> one) => new([.. hallRooms.Select((_, room) => new List([.. pairs.Where(p => p.Value.Room == room).Select(one)]))]);
        (Walls["Rooms"], Walls["Doorways"], Walls["Visited"]) = (new List([.. RoomMarkers]), new List([.. DoorwayMarkers]), new List([.. shows]));
        (Walls["Layers"], Walls["Pairs"], Walls["Chest"]) = (ByRoom(p => p.Value.Layer), ByRoom(p => p.Key), "the chest");
        records[0x0F039F] = Walls;
        updates.Add(Walls); // its OnInit
        return [.. pairs.Keys];

        static Marker On(object of) => new(of switch { HallPlan.Room room => room.Key, HallPlan.Doorway doorway => doorway.Key, _ => null }) { On = true };
    }

    bool StartsOn(Marker marker) => fixtures.Contains(marker) || always.Contains(marker);

    bool IsWall(Marker marker) => RoomMarkers.Contains(marker) || DoorwayMarkers.Contains(marker);

    static object OfOthers(string plugin) => plugin == "SkystoneCastle.esp" ? new Other() : null;

    bool IsInstalled(string plugin) => Patches.Contains(plugin["BetterSkystoneCastle-".Length..^".esp".Length]);

    object AnswerWall(Marker wall, string function)
    {
        if (function == "IsDisabled")
        {
            Interrupt(Moment.Asking);
            return !wall.On;
        }
        Interrupt(Moment.Walling);
        bool on = function switch { "EnableNoWait" => true, "DisableNoWait" => false, _ => throw new NotSupportedException(function) };
        Assert.True(on || Where != Collections, $"{wall} closes before the eyes of the player");
        wall.On = on;
        Walled++;
        for (int i = 0; i < doorways.Count; i++)
            if (DoorwayMarkers[i].On)
                foreach (string key in doorways[i].Rooms)
                    if (hallRooms.ToList().FindIndex(r => r.Key == key) is >= 0 and var room) Assert.True(RoomMarkers[room].On, $"{doorways[i].Key} opens on {key}, which is not there");
        return null;
    }

    object AnswerHall(string function) => function switch
    {
        "GetParentCell" => Collections,
        "GetFormID" => 0x05000001,
        "GetPositionX" or "GetPositionY" => 0.0,
        _ => throw new NotSupportedException(function),
    };

    /// <summary>The rooms as the patches ask. With the player in the hall, one that is to close is still there.</summary>
    public void HallIsAsWanted()
    {
        var shown = plan.Shown(Patches);
        for (int i = 0; i < hallRooms.Count; i++)
        {
            bool wanted = shown.Contains(hallRooms[i].Key);
            Assert.True(RoomMarkers[i].On == wanted || Where == Collections && !wanted, $"{hallRooms[i].Key} is {(wanted ? "not there" : "still there")} with {string.Join(", ", Patches)}");
            Assert.Equal(wanted ? 1 : 0, shows[i].Value);
        }
        for (int i = 0; i < doorways.Count; i++)
        {
            bool wanted = HallPlan.IsOpen(doorways[i], shown);
            Assert.True(DoorwayMarkers[i].On == wanted || Where == Collections && !wanted, $"{doorways[i].Key} is {(wanted ? "closed" : "open")} with {string.Join(", ", Patches)}");
        }
        var astray = pairs.Keys.Where(p => pieces.TryGetValue(p, out bool on) && on != p.On).ToList();
        Assert.True(astray.Count == 0, $"what follows {string.Join(", ", astray)} does not");
    }
}
