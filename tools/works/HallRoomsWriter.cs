using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Makes the rooms of the Collection Hall show or hide with the patches that the player has: the marker of each room and of each doorway, the walls that close a doorway,
/// what people walk around while it is closed, and the script that turns the markers. The rule is <see cref="HallPlan"/>, the reasons are in docs/mods/hall-rooms.md.</summary>
/// <remarks>Everything starts open. A piece has one enable parent: one that a theme, a purchase of lights or a level of detail already shows follows a marker for the pair of
/// that layer and its room, which <c>BSC_DecorThemes</c> works out last.</remarks>
sealed class HallRoomsWriter
{
    /// <summary>FormIDs that the script and its lists have: the rooms and the doorways follow the order of the plan, those that are not built among them.</summary>
    public const uint RoomsFirst = 0x0F0380, RoomsId = 0x0F038D, DoorwaysId = 0x0F038E, VisitedId = 0x0F038F, DoorwaysFirst = 0x0F0390, ReferenceId = 0x0F039F;

    /// <summary>What the numbers leave room for.</summary>
    public const int MostRooms = (int)(RoomsId - RoomsFirst), MostDoorways = (int)(ReferenceId - DoorwaysFirst);

    /// <summary>The numbers in use or kept for a room that is not built.</summary>
    public static IEnumerable<uint> Ids => Enumerable.Range((int)RoomsFirst, (int)(ReferenceId - RoomsFirst) + 1).Select(i => (uint)i);

    /// <summary>How far the box that people walk around goes over the opening, over the depth of the passage, and its height.</summary>
    public const float Beside = 60, Beyond = 40, High = 200;

    /// <summary>Start of the names of what stands in a doorway while it is a wall, among the FormIDs.</summary>
    public const string WallKey = "hall:wall:", DressKey = "hall:dress:", BoxKey = "hall:box:";

    /// <summary>The tiles of the floor and of the ceiling: 512 on each side.</summary>
    static readonly HashSet<string> Tiles = ["0056EB:Dawnguard.esm", "0056EA:Dawnguard.esm", "00F3EF:Dawnguard.esm"];
    const float HalfTile = 256;

    const string GalleryPrefix = "gallery:";
    const int MarkersInRow = 8;

    /// <param name="Markers">The markers of the pairs: the controller of the themes must know them.</param>
    /// <param name="StartsOn">Those that start on.</param>
    public sealed record Written(IReadOnlyList<FormKey> Markers, IReadOnlyList<FormKey> StartsOn);

    readonly PluginBuilder plugin;
    readonly FormKeyStore keys;
    readonly Cell cell;
    readonly HallPlan plan;
    readonly GalleryWriter.Room gallery;

    /// <summary>What the walls and the arches of the hall are, by their key: the pieces of the gallery and those of the wing, with their name among the FormIDs.</summary>
    readonly IReadOnlyDictionary<string, (string Name, Layout.Piece Piece)> parts;
    readonly Dictionary<string, FormKey> visited = new();
    int markers;

    public HallRoomsWriter(PluginBuilder plugin, FormKeyStore keys, Cell cell, GalleryWriter.Room gallery = null, HallPlan plan = null, HallWingWriter.Plan wing = null)
    {
        (this.plugin, this.keys, this.cell, this.gallery, this.plan) = (plugin, keys, cell, gallery ?? GalleryWriter.Room.Read(), plan ?? HallPlan.Read());
        parts = this.gallery.Pieces.Select(p => (Name: GalleryPrefix + p.Key, Piece: p)).Concat((wing ?? HallWingWriter.Plan.Read()).Pieces.Select(p => (Name: $"{HallWingWriter.Prefix}:{p.Key}", Piece: p)))
            .ToDictionary(p => p.Piece.Key);
        if (this.plan.Closable.Count > MostRooms || this.plan.ClosingDoorways.Count > MostDoorways) throw new InvalidOperationException("the FormIDs kept for the rooms of the hall do not suffice");
        foreach (var room in Rooms) visited[room.Key] = plugin.Global("glob:hall:" + room.Key, "BSC_HallShows_" + room.Key, 1);
    }

    /// <summary>The rooms that may close and that are built.</summary>
    IReadOnlyList<HallPlan.Room> Rooms => plan.Closable.Where(r => !r.New).ToList();

    IReadOnlyList<HallPlan.Doorway> Doorways => plan.ClosingDoorways.Where(d => !plan.IsNew(d)).ToList();

    public HallPlan Plan => plan;

    /// <summary>The global that is 1 while a room shows, for the packages of those who go there. Null for a room that never closes.</summary>
    public FormKey? Shows(string room) => visited.TryGetValue(room, out var global) ? global : null;

    /// <summary>To call last, once everything of the hall is placed and follows what decides of it.</summary>
    /// <param name="chest">Where what the player left in a room that closes goes.</param>
    /// <param name="known">The markers that the controller of the themes turns, and those of them that start on.</param>
    public Written Write(FormKey chest, IReadOnlySet<FormKey> known, IReadOnlySet<FormKey> startsOn)
    {
        var rooms = Rooms.ToDictionary(r => r.Key, r => Marker("room:" + r.Key, RoomsFirst + (uint)IndexOf(plan.Closable, r), HallRooms.RoomStart + r.Key));
        var doorways = Doorways.ToDictionary(d => d.Key, d => Marker("doorway:" + d.Key, DoorwaysFirst + (uint)IndexOf(plan.ClosingDoorways, d), HallRooms.DoorwayStart + string.Join('_', d.Rooms)));
        var pairs = new Dictionary<(string Room, FormKey Layer), FormKey>();
        var names = parts.Where(p => keys.Find(p.Value.Name) != null).ToDictionary(p => keys.Find(p.Value.Name).Value, p => p.Key);
        var arches = Doorways.SelectMany(d => (d.Pieces ?? []).SelectMany(p => new[] { (Key: p, Doorway: d), (Key: p + ":above", Doorway: d) })).ToDictionary(p => p.Key, p => p.Doorway.Key);
        var count = (Rooms: 0, Pairs: 0, Doorways: 0);
        foreach (var piece in cell.Persistent.Concat(cell.Temporary).OfType<PlacedObject>().Where(p => p.Placement != null && !IsMarker(p)).ToList())
        {
            if (names.TryGetValue(piece.FormKey, out string part) && arches.TryGetValue(part, out string doorway))
            {
                if (piece.EnableParent != null) throw new InvalidOperationException($"hall: {part} is a part of a doorway, and something else shows or hides it");
                piece.EnableParent = PluginBuilder.Follow(doorways[doorway]);
                count.Doorways++;
            }
            else if (RoomOf(piece) is { } room)
            {
                if (piece.EnableParent is not { } parent)
                {
                    piece.EnableParent = PluginBuilder.Follow(rooms[room]);
                    count.Rooms++;
                    continue;
                }
                var layer = parent.Reference.FormKey;
                if (!known.Contains(layer) || parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent))
                    throw new InvalidOperationException($"hall: {piece.FormKey} stands in {room} and follows {layer} in a way that no marker of a pair can stand for");
                if (!pairs.TryGetValue((room, layer), out var pair)) pairs[(room, layer)] = pair = Pair(room, layer, startsOn.Contains(layer));
                piece.EnableParent = PluginBuilder.Follow(pair);
                count.Pairs++;
            }
        }
        int walls = Doorways.Sum(d => Close(d, doorways[d.Key]));

        FormKey List(string name, uint? id, IEnumerable<FormKey> items) => id is { } fixedId ? plugin.FormList(keys.Fixed("flst:" + name, fixedId), "BSC_" + name, items) : plugin.FormList(name, "BSC_" + name, items);
        FormKey ByRoom(string name, Func<KeyValuePair<(string Room, FormKey Layer), FormKey>, FormKey> one) =>
            List(name, null, Rooms.Select(r => List($"{name}_{r.Key}", null, pairs.Where(p => p.Key.Room == r.Key).Select(one))).ToList());
        var reference = plugin.Place(cell, keys.Fixed("ref:HallRooms", ReferenceId), PluginBuilder.Marker, gallery.OriginInCell, default, 1, "BSC_HallRoomsRef", persistent: true);
        reference.VirtualMachineAdapter = Scripts.Attach(HallRooms.Script,
            Scripts.Of("Chest", chest),
            Scripts.Of("Rooms", List("HallRooms", RoomsId, Rooms.Select(r => rooms[r.Key]))),
            Scripts.Of("Doorways", List("HallDoorways", DoorwaysId, Doorways.Select(d => doorways[d.Key]))),
            Scripts.Of("Visited", List("HallVisited", VisitedId, Rooms.Select(r => visited[r.Key]))),
            Scripts.Of("Layers", ByRoom("HallLayers", p => p.Key.Layer)),
            Scripts.Of("Pairs", ByRoom("HallPairs", p => p.Value)));
        Console.WriteLine($"rooms of the hall: {rooms.Count} may close, with {count.Rooms} pieces of their own and {count.Pairs} behind {pairs.Count} pairs; {doorways.Count} doorways, with {count.Doorways} pieces and {walls} for their walls");
        return new(pairs.Values.ToList(), pairs.Where(p => startsOn.Contains(p.Key.Layer)).Select(p => p.Value).ToList());
    }

    static int IndexOf<T>(IReadOnlyList<T> all, T one) => all.ToList().IndexOf(one);

    /// <summary>Someone stops there, a script looks for it, or the game itself reads it: nothing to show nor to hide.</summary>
    public static bool IsMarker(IPlacedObjectGetter piece) => Markers.Contains(piece.Base.FormKey) || piece.Patrol != null;

    static readonly HashSet<FormKey> Markers = [PluginBuilder.Marker, PluginBuilder.Heading, HallWingWriter.RoomMarker, HallWingWriter.PortalMarker];

    /// <summary>The room that may close and that a piece goes with. Null for one that always shows.</summary>
    string RoomOf(PlacedObject piece)
    {
        var at = piece.Placement.Position - gallery.OriginInCell;
        string room = Tiles.Contains(piece.Base.FormKey.ToString()) ? plan.RoomOfTile(at.X, at.Y, HalfTile * (piece.Scale ?? 1)) : plan.RoomAt(at.X, at.Y);
        return room != null && visited.ContainsKey(room) ? room : null;
    }

    FormKey Marker(string name, uint id, string editorId) => plugin.Place(cell, keys.Fixed("marker:hall:" + name, id), PluginBuilder.Marker, NextSpot(), default, 1, editorId, persistent: true).FormKey;

    FormKey Pair(string room, FormKey layer, bool startsOn)
    {
        string name = plugin.Written.EnumerateMajorRecords<IPlacedObjectGetter>().First(p => p.FormKey == layer).EditorID["BSC_".Length..];
        return plugin.Place(cell, $"marker:hall:pair:{room}:{name}", PluginBuilder.Marker, NextSpot(), default, 1, $"BSC_HallPair_{room}_{name}", persistent: true, disabled: !startsOn).FormKey;
    }

    /// <summary>In rows of their own, beside those of the other markers of the hall, which stay where a save knows them.</summary>
    P3Float NextSpot()
    {
        var at = CastleWorks.Rooms.Collections.OriginIn(cell) + new P3Float(-4000 - 64 * (markers % MarkersInRow), 64 * (markers / MarkersInRow), 0);
        markers++;
        return at;
    }

    /// <summary>What stands in a doorway while it is a wall: on each side that one can see, the wall that this side would have had, dressed as one of those beside it, and a box
    /// that keeps people from walking there.</summary>
    /// <returns>Number of pieces.</returns>
    int Close(HallPlan.Doorway doorway, FormKey marker)
    {
        int count = 0;
        foreach (string room in plan.Faces(doorway))
        {
            var look = doorway.Walls?.GetValueOrDefault(room) ?? throw new InvalidOperationException($"hall: nothing says what the wall of {doorway.Key} looks like in {room}");
            if (look.Like == doorway.Wall)
            {
                foreach (var piece in (look.With ?? []).SelectMany(Hung).Prepend(Piece(look.Like))) Behind(Standing(piece));
                continue;
            }
            var like = Piece(look.Like);
            var wall = plan.Closing(doorway, room);
            Behind(plugin.Place(cell, keys[wall.Key], FormKey.Factory(like.Base), gallery.OriginInCell + wall.Position, wall.Rotation, wall.Scale));
            foreach (string name in look.With ?? [])
                foreach (var piece in Hung(name))
                {
                    var (at, rotation) = Regroup.Carry(piece.Position, piece.Rotation, FootOf(like), FootOf(wall), wall.Rotation.Z - like.Rotation.Z);
                    Behind(plugin.Place(cell, $"{DressKey}{doorway.Key}:{room}:{piece.Key}", plugin.BaseOf(piece), gallery.OriginInCell + at, rotation, piece.Scale));
                }
        }
        float floor = doorway.Rooms.Min(r => plan[r].Floor);
        Behind(plugin.Block(cell, BoxKey + doorway.Key, gallery.OriginInCell + new P3Float(doorway.At[0], doorway.At[1], floor + High / 2), new(doorway.Width + Beside, doorway.Depth + Beyond, High), doorway.Turn * Geometry.Degree));
        return count;

        void Behind(PlacedObject piece)
        {
            piece.EnableParent = PluginBuilder.Follow(marker, opposite: true);
            count++;
        }

        // Where the face of a panel meets the floor: two panels of another scale have only that in common.
        static P3Float FootOf(Layout.Piece panel)
        {
            float scale = panel.Scale, half = HallPlan.PanelThickness / 2 * scale, turn = panel.Rotation.Z;
            return panel.Position - new P3Float(MathF.Sin(turn) * half, MathF.Cos(turn) * half, HallPlan.PanelFoot * scale);
        }

        // The wall that was there before the doorway, and what hangs on it: they keep their numbers.
        PlacedObject Standing(Layout.Piece piece)
        {
            var key = keys.Find(parts[piece.Key].Name);
            var placed = cell.Temporary.OfType<PlacedObject>().FirstOrDefault(p => p.FormKey == key) ?? throw new InvalidOperationException($"hall: {piece.Key}, on the wall of {doorway.Key}, is not placed");
            return placed.EnableParent == null ? placed : throw new InvalidOperationException($"hall: {piece.Key} hangs on the wall of {doorway.Key}, and something else shows or hides it");
        }

        IReadOnlyList<Layout.Piece> Hung(string name) => parts.Values.Select(p => p.Piece).Where(p => p.Key == name || p.Key.StartsWith(name + ":", StringComparison.Ordinal)).ToList() is { Count: > 0 } pieces ? pieces : [Piece(name)];

        Layout.Piece Piece(string key) => parts.TryGetValue(key, out var part) ? part.Piece : throw new InvalidOperationException($"hall: neither the gallery nor its wing has {key} for the wall of {doorway.Key}");
    }
}
