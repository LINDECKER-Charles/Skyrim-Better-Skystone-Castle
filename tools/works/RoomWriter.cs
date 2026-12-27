using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Turns rooms of the castle into something else: takes out what was there, brings in the furniture, and keeps the places where
/// the other writers put what the player uses. It is done for good: whoever has not bought the room does not see it.</summary>
sealed class RoomWriter
{
    /// <summary>Faction of everyone who lives in the castle.</summary>
    public static readonly FormKey Residents = FormKey.Factory("6B9EEC:SkystoneCastle.esp");

    static readonly FormKey RackToHandle = FormKey.Factory("06D95F:Skyrim.esm"), HandleToRack = FormKey.Factory("06D95E:Skyrim.esm");

    /// <summary>What the player activates, by the kind of support: a rack for one weapon, the middle, left and right of a plaque, the large case and the
    /// dagger case. Its script shows and hides it: it must follow nothing.</summary>
    static readonly Dictionary<FormKey, FormKey> RackHandles = new[]
    {
        ("06A4A3", "06A4A4"), ("0E49CA", "0E49CB"), ("0E49C8", "0E49C9"), ("0E49CC", "0E49CD"), ("0E946E", "0E946D"), ("0D505B", "0D5081"),
    }.ToDictionary(k => GoodsFactory.Vanilla(k.Item1), k => GoodsFactory.Vanilla(k.Item2));

    readonly PluginBuilder plugin;
    readonly Dictionary<string, Layout.Room> rooms;
    readonly Dictionary<string, FormKey> cells;
    readonly Dictionary<string, FormKey> markers = new();
    readonly Dictionary<string, List<(PlacedObject Support, PlacedObject Handle)>> racks = new();
    readonly HashSet<string> waiting;

    public RoomWriter(PluginBuilder plugin, ISkyrimModGetter castle)
    {
        this.plugin = plugin;
        rooms = Layout.Read<Layout.Room[]>("rooms").ToDictionary(r => r.Key);
        cells = castle.EnumerateMajorRecords<ICellGetter>().Where(c => c.EditorID != null).ToDictionary(c => c.EditorID, c => c.FormKey);
        waiting = rooms.Values.SelectMany(r => (r.Uses ?? []).Select(u => Name(r.Key, u.Key))).ToHashSet();
    }

    /// <param name="gone">Marker that nothing ever shows.</param>
    public void Write(FormKey gone)
    {
        foreach (var room in rooms.Values)
        {
            var cell = CellOf(room.Key);
            // Outside, a reference that is not persistent belongs to the cell of its place in the world.
            bool outside = !cell.Flags.HasFlag(Cell.Flag.IsInteriorCell);
            foreach (var reference in room.Gone ?? []) plugin.Borrow(FormKey.Factory(reference), gone);
            foreach (var piece in room.Pieces ?? []) plugin.Place(cell, room.Key, piece, default, persistent: outside);
            racks[room.Key] = (room.Racks ?? []).Select(rack => PlaceRack(cell, room.Key, rack, default)).ToList();
            foreach (var box in room.Blocked ?? []) plugin.Block(cell, $"{room.Key}:path:{box.Key}", box.Middle, box.Extent);
            foreach (var bed in room.Beds ?? []) plugin.Reserve(FormKey.Factory(bed), room.Key, Residents);
            foreach (var marker in room.Moved ?? []) plugin.Move(marker.Object, marker.Key, marker.Position, marker.Rotation);
            foreach (var marker in room.Markers ?? [])
                markers[Name(room.Key, marker.Key)] = plugin.Place(cell, $"{room.Key}:marker:{marker.Key}", marker.Object, marker.Position, marker.Rotation,
                    editorId: $"BSC_{room.Key}_{marker.Key.Replace(":", "_")}", persistent: true).FormKey;
        }
        Console.WriteLine($"{rooms.Count} rooms changed, {rooms.Values.Sum(r => r.Gone?.Length ?? 0)} pieces of the castle out, {rooms.Values.Sum(r => r.Pieces?.Length ?? 0)} in");
    }

    public Cell CellOf(string room) => plugin.CellOf(rooms[room].Cell is var name && cells.TryGetValue(name, out var key) ? key : FormKey.Factory(name));

    /// <summary>Place of something the player uses. Each one is asked for once.</summary>
    public Layout.Piece Use(string room, string key)
    {
        if (!waiting.Remove(Name(room, key))) throw new InvalidOperationException($"the layout has no use {Name(room, key)}, or it was asked for twice");
        return rooms[room].Uses.Single(u => u.Key == key);
    }

    public IReadOnlyList<Layout.Piece> Plates(string room) => rooms[room].Plates;

    public FormKey Marker(string room, string key) => markers.TryGetValue(Name(room, key), out var marker) ? marker : throw new InvalidOperationException($"the layout has no marker {Name(room, key)}");

    /// <summary>The weapon racks of the layout, in its order.</summary>
    public IReadOnlyList<(PlacedObject Support, PlacedObject Handle)> Racks(string room) => racks[room];

    /// <summary>Where a marker stands.</summary>
    public Layout.Piece Spot(string room, string key) => rooms[room].Markers.Single(m => m.Key == key);

    /// <summary>Places a use as it is in the layout: the page of a contract, the plaque of a room...</summary>
    public PlacedObject PlaceUse(string room, Layout.Piece use, bool persistent = false) => plugin.Place(CellOf(room), room, use, default, persistent: persistent);

    /// <summary>Stops when the layout holds something nobody gave a use to.</summary>
    public void CheckUses()
    {
        if (waiting.Count > 0) throw new InvalidOperationException($"nothing uses {string.Join(", ", waiting)}");
    }

    static string Name(string room, string key) => $"{room}:{key}";

    public static bool IsRack(FormKey piece) => RackHandles.ContainsKey(piece) || RackHandles.ContainsValue(piece);

    /// <summary>A weapon rack that the player fills: its support, and what they activate.</summary>
    /// <param name="origin">Where the room of the layout stands in the cell.</param>
    public (PlacedObject Support, PlacedObject Handle) PlaceRack(Cell cell, string room, Layout.Piece rack, P3Float origin)
    {
        if (!RackHandles.TryGetValue(rack.Object, out var use)) throw new InvalidOperationException($"{rack.Key}: {rack.Base} is not a rack for a player's house");
        var support = plugin.Place(cell, room, rack, origin, persistent: true);
        var handle = plugin.Place(cell, $"{room}:handle:{rack.Key}", use, origin + rack.Position, rack.Rotation, rack.Scale, persistent: true, disabled: true);
        Link(support, handle, RackToHandle);
        Link(handle, support, HandleToRack);
        return (support, handle);

        static void Link(PlacedObject from, PlacedObject to, FormKey keyword)
        {
            var link = new LinkedReferences();
            link.KeywordOrReference.SetTo(keyword);
            link.Reference.SetTo(to);
            from.LinkedReferences.Add(link);
        }
    }
}
