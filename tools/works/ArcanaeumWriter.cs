using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The Skyshard Arcanaeum: the middle of the Great Library, at the bottom of its well. The war map of the game lies on the table, with a flag on each
/// capital: the flags take the player there. The Skyshards themselves come with their patch (<see cref="ShardMapWriter"/>).</summary>
/// <remarks>It was a room of the Collection Hall before 2026-12-23. What a save knows of that room, its entrance and its door, is gone with it: the numbers
/// 0F0040 to 0F0042 never serve again. Its bookcases stay in the plugin, out of sight: a save may have the things of the player in them, which
/// <c>BSC_ArcanaeumMove</c> brings to one bookcase of the library.</remarks>
static class ArcanaeumWriter
{
    /// <summary>Where the star of the way back and the saves of the former rooms bring the player: scripts look it up by number.</summary>
    public const uint EntranceId = 0x0F0060;

    /// <summary>The map, which the audit looks for.</summary>
    public const uint MapId = 0x0F0061;

    /// <summary>The bookcase that takes what the former ones held: the one that hears of a loaded game looks it up by number.</summary>
    public const uint MoveId = 0x0F0064;
    public const string MoveScript = "BSC_ArcanaeumMove", RetiredName = "BSC_ArcanaeumRetired";

    static readonly ObjectBounds BookcaseBounds = PluginBuilder.Bounds(-41, -14, 0, 41, 18, 201);

    /// <summary>Activators of the journeys, one per hold, written with the first version of the mod: <c>BSC_SkyCapital&lt;Hold&gt;</c>.</summary>
    const string Capital = "BSC_SkyCapital";

    /// <param name="Entrance">In front of the map.</param>
    /// <param name="Map">Lies on the table, not turned: the places of the capitals and of the Skyshards were measured on it.</param>
    /// <param name="Capitals">By hold, on the crests that the map draws.</param>
    /// <param name="Bookcase">Takes what the former ones held.</param>
    /// <param name="Former">Bookcases of the room that the Collection Hall had, from the middle of the hall.</param>
    public record Room(Layout.Piece Entrance, Layout.Piece Map, Layout.Piece[] Capitals, Layout.Piece Bookcase = null, Layout.Piece[] Former = null)
    {
        public static Room Read() => Layout.Read<Room>("arcanaeum");
    }

    /// <summary>Keeps the bookcases of the former room, under the numbers that a save knows, and the one that empties them.</summary>
    /// <param name="hall">The Collection Hall, with the middle of its hall.</param>
    public static void Retire(PluginBuilder plugin, Cell hall, P3Float middle, Cell library, P3Float origin, Room room)
    {
        var former = room.Former.Select(p => plugin.Place(hall, "arcanaeum", p, middle, persistent: true)).ToList();
        foreach (var bookcase in former) bookcase.MajorRecordFlagsRaw |= (int)PluginBuilder.DisabledFlag;
        var kind = new GoodsFactory(plugin).Chest("ArcanaeumMoved", "From the Former Arcanaeum", room.Bookcase.Base, BookcaseBounds);
        var bookcaseNow = plugin.Place(library, plugin.Fixed("library:arcanaeum:" + room.Bookcase.Key, MoveId), kind, origin + room.Bookcase.Position, room.Bookcase.Rotation, 1, "BSC_ArcanaeumMovedRef", persistent: true);
        bookcaseNow.MajorRecordFlagsRaw |= (int)PluginBuilder.DisabledFlag;
        bookcaseNow.VirtualMachineAdapter = Scripts.Attach(MoveScript, Scripts.Of("Retired", plugin.FormList("ArcanaeumRetired", RetiredName, former.Select(p => p.FormKey))));
    }

    /// <param name="cell">The Great Library.</param>
    /// <param name="origin">Middle of its hall.</param>
    public static void Write(PluginBuilder plugin, Cell cell, P3Float origin, Room room)
    {
        // Not the prefix of the former room: a name gives a FormID, and a save remembers where a persistent reference stood.
        const string Prefix = "library:arcanaeum";
        Named(room.Entrance, EntranceId, "BSC_ArcanaeumEntrance");
        Named(room.Map, MapId, "BSC_ArcanaeumMap");
        var journeys = plugin.Written.Activators.Where(a => a.EditorID?.StartsWith(Capital, StringComparison.Ordinal) == true).ToDictionary(a => a.EditorID[Capital.Length..], a => a.FormKey);
        foreach (var flag in room.Capitals)
        {
            if (!journeys.Remove(flag.Key, out var journey)) throw new InvalidOperationException($"arcanaeum: no {Capital}{flag.Key} leads anywhere");
            plugin.Place(cell, Prefix + ":capital", flag, origin, journey).EditorID = $"{Capital}{flag.Key}Ref";
        }
        if (journeys.Count > 0) throw new InvalidOperationException($"arcanaeum: no flag for {string.Join(", ", journeys.Keys)}");
        Console.WriteLine($"the map of the Skyshard Arcanaeum and {room.Capitals.Length} capitals in the Great Library");

        void Named(Layout.Piece piece, uint id, string editorId) =>
            plugin.Place(cell, plugin.Fixed($"{Prefix}:{piece.Key}", id), piece.Object, origin + piece.Position, piece.Rotation, piece.Scale, editorId, persistent: true);
    }
}
