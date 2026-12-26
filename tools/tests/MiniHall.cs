using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The rooms of the real plan in the hall of the small castle, by their real writer: the arches of each doorway, and in each room a thing of its own, one that a layer shows and one
/// of a layer that starts off. A guest goes to see one of the rooms before the tour of what never closes.</summary>
sealed class MiniHall
{
    public const string Visited = "west";

    readonly MiniCastle castle;

    public HallPlan Plan { get; } = HallPlan.Read();
    public PlacedObject On { get; }
    public PlacedObject Off { get; }
    public IReadOnlyDictionary<string, PlacedObject> Things { get; }
    public IReadOnlyDictionary<string, PlacedObject> Layered { get; }
    public HallRoomsWriter.Written Written { get; }

    /// <summary>To the room <see cref="Visited"/>, from ten to eleven.</summary>
    public Package Visit { get; }
    public IReadOnlyList<PlacedObject> Stops { get; }

    public MiniHall(MiniCastle castle)
    {
        this.castle = castle;
        var (plugin, cell) = (castle.Builder, castle.Hall);
        var gallery = GalleryWriter.Room.Read() with { Origin = [MiniCastle.Here.X, MiniCastle.Here.Y, MiniCastle.Here.Z] };
        var writer = new HallRoomsWriter(plugin, castle.Keys, cell, gallery, Plan);
        (On, Off) = (plugin.PlaceHidden(cell, MiniCastle.Here, "marker:hall on", "BSC_HallOn"), plugin.PlaceHidden(cell, MiniCastle.Here, "marker:hall off", "BSC_HallOff", true));
        var built = Plan.ClosingDoorways.Where(d => !Plan.IsNew(d)).ToList();
        var parts = new HashSet<string>();
        // The wall that a later doorway goes through was there before it.
        foreach (var doorway in Plan.ClosingDoorways.Where(d => d.Wall != null)) parts.UnionWith([doorway.Wall, .. doorway.Walls[doorway.Rooms[0]].With]);
        foreach (var (prefix, piece) in gallery.Pieces.Select(p => ("gallery:", p)).Concat(HallWingWriter.Plan.Read().Pieces.Select(p => ("wing:", p))).Where(p => parts.Contains(p.p.Key) || built.Any(d => d.Has(p.p.Key))))
            plugin.Place(cell, prefix + piece.Key, plugin.BaseOf(piece), MiniCastle.Here + piece.Position, piece.Rotation, piece.Scale);
        Things = Closable.ToDictionary(r => r.Key, r => Put("thing", r, null));
        Layered = Closable.ToDictionary(r => r.Key, r => Put("layered", r, On));
        foreach (var room in Closable) Put("hidden", room, Off);
        Written = writer.Write(castle.SortChest.FormKey, new HashSet<FormKey> { On.FormKey, Off.FormKey }, new HashSet<FormKey> { On.FormKey });

        foreach (var stop in castle.Household.Stops) stop.Placement.Position = MiddleOf("court");
        Stops = [Stop("one", 0), Stop("other", 60)];
        Lead(Stops[0], Stops[1]);
        Lead(Stops[1], Stops[0]);
        Visit = plugin.Add(PackageFactory.Patrol(plugin.Key("pack:West"), "BSC_PackWest", Stops[0].FormKey, 150, Schedule.Between(10, 11), PackageCondition.GlobalIs(writer.Shows(Visited).Value, 1)));
        Day.Insert(0, new FormLink<IPackageGetter>(Visit.FormKey));

        PlacedObject Put(string name, HallPlan.Room room, PlacedObject layer)
        {
            var thing = plugin.Place(cell, $"{name}:{room.Key}", MiniCastle.Gravel, MiddleOf(room.Key), default);
            if (layer != null) thing.EnableParent = PluginBuilder.Follow(layer.FormKey);
            return thing;
        }

        PlacedObject Stop(string name, float beside)
        {
            var stop = plugin.Place(cell, "stop:west:" + name, PluginBuilder.Marker, MiddleOf(Visited) + new P3Float(beside, 0, 0), default, editorId: "BSC_GalleryStop_dolls_" + name, persistent: true);
            stop.Patrol = new Patrol { IdleTime = 12 };
            return stop;
        }
    }

    IReadOnlyList<HallPlan.Room> Closable => Plan.Closable.Where(r => !r.New).ToList();

    /// <summary>What the guest does, the first that may run first.</summary>
    public Noggog.ExtendedList<IFormLinkGetter<IPackageGetter>> Day => castle.Household.Quest.Aliases.Single(a => a.Name == "Guest").PackageData;

    /// <summary>In the cell.</summary>
    public P3Float MiddleOf(string room)
    {
        var outline = Plan[room].Outline;
        return MiniCastle.Here + new P3Float(outline.Average(p => p[0]), outline.Average(p => p[1]), Plan[room].Floor);
    }

    public static void Lead(PlacedObject from, PlacedObject to)
    {
        from.LinkedReferences.Clear();
        var link = new LinkedReferences();
        link.Reference.SetTo(to);
        from.LinkedReferences.Add(link);
    }

    public PlacedObject Placed(string editorId) => castle.Placed(editorId);

    /// <summary>A piece that the writer placed, by its key.</summary>
    public PlacedObject Piece(string key) => castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == castle.Keys.Find(key));

    public FormList List(string editorId) => castle.Main.FormLists.Single(l => l.EditorID == editorId);

    public PlacedObject Reference => Placed("BSC_HallRoomsRef");

    public HallRooms Read() => HallRooms.Read(castle.Main);
}
