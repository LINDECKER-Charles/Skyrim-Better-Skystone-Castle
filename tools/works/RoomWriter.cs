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

    /// What the player activates on a weapon rack. Its script shows and hides it: it must follow nothing.
    static readonly FormKey RackHandle = FormKey.Factory("06A4A4:Skyrim.esm");

    readonly PluginBuilder plugin;
    readonly Dictionary<string, Layout.Room> rooms;
    readonly Dictionary<string, FormKey> cells;
    readonly Dictionary<string, FormKey> statics = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, FormKey> markers = new();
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
            foreach (var piece in room.Pieces ?? []) plugin.Place(cell, room.Key, piece, default, BaseOf(piece), outside);
            foreach (var rack in room.Racks ?? []) PlaceRack(cell, room.Key, rack);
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

    /// <summary>Where a marker stands.</summary>
    public Layout.Piece Spot(string room, string key) => rooms[room].Markers.Single(m => m.Key == key);

    /// <summary>Places a use as it is in the layout: the page of a contract, the plaque of a room...</summary>
    public PlacedObject PlaceUse(string room, Layout.Piece use, bool persistent = false) => plugin.Place(CellOf(room), room, use, default, BaseOf(use), persistent);

    /// <summary>Stops when the layout holds something nobody gave a use to.</summary>
    public void CheckUses()
    {
        if (waiting.Count > 0) throw new InvalidOperationException($"nothing uses {string.Join(", ", waiting)}");
    }

    static string Name(string room, string key) => $"{room}:{key}";

    /// Base of a piece: an object of the masters, or a mesh that none of them uses as mere scenery.
    FormKey BaseOf(Layout.Piece piece)
    {
        if (!piece.Base.EndsWith(".nif", StringComparison.OrdinalIgnoreCase)) return piece.Object;
        if (statics.TryGetValue(piece.Base, out var known)) return known;
        string name = Path.GetFileNameWithoutExtension(piece.Base);
        return statics[piece.Base] = plugin.Add(new Static(plugin.Key("stat:" + name), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Static_" + name, Model = new Model { File = piece.Base } }).FormKey;
    }

    void PlaceRack(Cell cell, string room, Layout.Piece rack)
    {
        var support = plugin.Place(cell, room, rack, default, persistent: true);
        var handle = plugin.Place(cell, $"{room}:handle:{rack.Key}", RackHandle, rack.Position, rack.Rotation, rack.Scale, persistent: true, disabled: true);
        Link(support, handle, RackToHandle);
        Link(handle, support, HandleToRack);

        static void Link(PlacedObject from, PlacedObject to, FormKey keyword)
        {
            var link = new LinkedReferences();
            link.KeywordOrReference.SetTo(keyword);
            link.Reference.SetTo(to);
            from.LinkedReferences.Add(link);
        }
    }
}
