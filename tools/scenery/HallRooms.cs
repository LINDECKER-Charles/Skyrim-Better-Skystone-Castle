using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>The rooms of the Collection Hall that show or hide with the installed patches, as the plugin holds them: the lists of the reference that carries
/// <see cref="Script"/>. See docs/mods/hall-rooms.md. Worked out once, here, for the scenery, the navigation meshes and the audit.</summary>
/// <remarks>What stands in such a room follows the marker of the room, or, when a theme or a level of detail also decides of it, the marker of the pair of that layer and that
/// room. For whoever asks what a layer shows, such a piece still belongs to the layer: <see cref="StandsFor"/>.</remarks>
sealed class HallRooms
{
    public const string Script = "BSC_HallRooms";

    /// <summary>Start of the EditorIDs of the markers. Behind it, the key of the room, or those of the two rooms that a doorway joins.</summary>
    public const string RoomStart = "BSC_HallRoom_", DoorwayStart = "BSC_HallDoorway_";

    /// <summary>The marker of a pair.</summary>
    /// <param name="Room">Place of its room in <see cref="Rooms"/>.</param>
    public readonly record struct Pair(FormKey Layer, int Room);

    /// <summary>None: a plugin made before the rooms closed.</summary>
    public static readonly HallRooms None = new(null, [], [], [], new Dictionary<FormKey, Pair>());

    HallRooms(FormKey? reference, IReadOnlyList<(FormKey, string)> rooms, IReadOnlyList<FormKey> shows, IReadOnlyList<(FormKey, string, string)> doorways, IReadOnlyDictionary<FormKey, Pair> pairs) =>
        (Reference, Rooms, Shows, Doorways, Pairs, open) = (reference, rooms, shows, doorways, pairs, new(() => Markers.ToHashSet()));

    /// <summary>What carries the script.</summary>
    public FormKey? Reference { get; }

    /// <summary>Marker and key of each room that may close.</summary>
    public IReadOnlyList<(FormKey Marker, string Key)> Rooms { get; }

    /// <summary>Beside each room, the global that is 1 while it shows: the packages of those who go there wait for it.</summary>
    public IReadOnlyList<FormKey> Shows { get; }

    /// <summary>Marker of each doorway that may close, and the keys of its two rooms: one that never closes is not in <see cref="Rooms"/>.</summary>
    public IReadOnlyList<(FormKey Marker, string One, string Other)> Doorways { get; }

    public IReadOnlyDictionary<FormKey, Pair> Pairs { get; }

    /// <summary>The markers of the rooms and of the doorways: all start on, and only the script turns them.</summary>
    public IEnumerable<FormKey> Markers => Rooms.Select(r => r.Marker).Concat(Doorways.Select(d => d.Marker));

    /// <summary>The marker that a piece follows, whatever the room it stands in: the layer for a pair, itself otherwise.</summary>
    public FormKey StandsFor(FormKey marker) => Pairs.TryGetValue(marker, out var pair) ? pair.Layer : marker;

    /// <summary>What decides of a piece apart from its room. Null when nothing does.</summary>
    public FormKey? Decides(IEnableParentGetter parent) => parent == null || !IsOpposite(parent) && open.Value.Contains(parent.Reference.FormKey) ? null : StandsFor(parent.Reference.FormKey);

    readonly Lazy<IReadOnlySet<FormKey>> open;

    static bool IsOpposite(IEnableParentGetter parent) => parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);

    /// <summary>Turns the markers as the rooms that show want it, once every layer is decided.</summary>
    /// <param name="shown">Keys of the rooms, by commas; null for all of them.</param>
    public void Apply(IDictionary<FormKey, bool> wanted, string shown)
    {
        var keys = shown?.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        if (keys?.FirstOrDefault(k => Rooms.All(r => r.Key != k)) is { } unknown) throw new InvalidOperationException($"the hall has no room {unknown} that may close");
        foreach (var (marker, key) in Rooms) wanted[marker] = Shows(key);
        foreach (var (marker, one, other) in Doorways) wanted[marker] = Shows(one) && Shows(other);
        foreach (var (marker, pair) in Pairs) wanted[marker] = wanted.TryGetValue(pair.Layer, out bool on) && on && Shows(Rooms[pair.Room].Key);

        bool Shows(string key) => keys == null || keys.Contains(key) || Rooms.All(r => r.Key != key);
    }

    /// <param name="main">The main plugin.</param>
    public static HallRooms Read(ISkyrimModGetter main) => Read(main.EnumerateMajorRecords<IPlacedObjectGetter>().ToList(),
        main.FormLists.ToDictionary(l => l.FormKey, l => (IReadOnlyList<FormKey>)l.Items.Select(i => i.FormKey).ToList()));

    /// <param name="placed">Every reference of the main plugin.</param>
    /// <param name="lists">Its FormLists.</param>
    public static HallRooms Read(IReadOnlyList<IPlacedObjectGetter> placed, IReadOnlyDictionary<FormKey, IReadOnlyList<FormKey>> lists)
    {
        var carriers = placed.Select(p => (Reference: p, Script: p.VirtualMachineAdapter?.Scripts.FirstOrDefault(s => s.Name == Script))).Where(p => p.Script != null).ToList();
        if (carriers.Count == 0) return None;
        if (carriers.Count > 1) throw new InvalidOperationException($"{carriers.Count} references carry {Script}");
        var names = placed.GroupBy(p => p.FormKey).ToDictionary(p => p.Key, p => p.First().EditorID ?? "");
        var rooms = List("Rooms").Select(m => (m, Named(m, RoomStart))).ToList();
        var doorways = List("Doorways").Select(m => (Marker: m, Ends: Named(m, DoorwayStart).Split('_')))
            .Select(d => d.Ends.Length == 2 ? (d.Marker, d.Ends[0], d.Ends[1]) : throw new InvalidOperationException($"{names[d.Marker]} does not name two rooms")).ToList();
        var (shows, layers, markers) = (List("Visited"), List("Layers"), List("Pairs"));
        if (shows.Count != rooms.Count || layers.Count != rooms.Count || markers.Count != rooms.Count) throw new InvalidOperationException($"the lists of {Script} do not go side by side");
        var pairs = new Dictionary<FormKey, Pair>();
        for (int room = 0; room < rooms.Count; room++)
        {
            var (of, own) = (Items(layers[room]), Items(markers[room]));
            if (of.Count != own.Count) throw new InvalidOperationException($"the pairs of the room {rooms[room].Item2} do not go side by side");
            for (int i = 0; i < of.Count; i++)
                if (!pairs.TryAdd(own[i], new(of[i], room))) throw new InvalidOperationException($"{names.GetValueOrDefault(own[i], own[i].ToString())} stands for two layers of the rooms of the hall");
        }
        return new(carriers[0].Reference.FormKey, rooms, shows, doorways, pairs);

        IReadOnlyList<FormKey> List(string property) => Items(carriers[0].Script.Properties.OfType<IScriptObjectPropertyGetter>().FirstOrDefault(p => p.Name == property)?.Object.FormKey
            ?? throw new InvalidOperationException($"{Script} has no property {property}"));
        IReadOnlyList<FormKey> Items(FormKey list) => lists.TryGetValue(list, out var items) ? items : throw new InvalidOperationException($"{Script} names {list}, which is not a FormList of the plugin");
        string Named(FormKey marker, string start) => names.GetValueOrDefault(marker, "").StartsWith(start, StringComparison.Ordinal) ? names[marker][start.Length..]
            : throw new InvalidOperationException($"{Script} names {marker}, which is no marker {start}*");
    }
}
