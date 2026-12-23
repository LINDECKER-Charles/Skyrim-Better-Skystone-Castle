using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The Skyshard Arcanaeum: a round library of the College of Winterhold behind the treasury of the Collection Hall, in the same cell, so that its
/// door opens without a loading screen. The war map of the game lies on the table in the middle, with a flag on each capital: the flags take the player
/// there. The Skyshards themselves come with their patch (<see cref="ShardMapWriter"/>).</summary>
static class ArcanaeumWriter
{
    /// <summary>Where the star of the way back and the saves of the former observatory bring the player: scripts look it up by number.</summary>
    public const uint EntranceId = 0x0F0040;

    /// <summary>The map and the door, which the audit looks for.</summary>
    public const uint MapId = 0x0F0041, DoorId = 0x0F0042;

    /// <summary>Activators of the journeys, one per hold, written with the first version of the mod: <c>BSC_SkyCapital&lt;Hold&gt;</c>.</summary>
    const string Capital = "BSC_SkyCapital";

    /// <param name="Origin">Middle of the room, on its floor, from the origin of the Collection Hall.</param>
    /// <param name="Map">Lies on the table, not turned: the places of the capitals and of the Skyshards were measured on it.</param>
    /// <param name="Capitals">By hold, on the crests that the map draws.</param>
    public record Room(float[] Origin, Layout.Piece Entrance, Layout.Piece Door, Layout.Piece Map, Layout.Piece[] Pieces, Layout.Piece[] Capitals, Layout.Piece[] Lights)
    {
        public static Room Read() => Layout.Read<Room>("arcanaeum");

        public P3Float OriginIn(P3Float hall) => hall + new P3Float(Origin[0], Origin[1], Origin[2]);
    }

    /// <param name="halls">Origin of the Collection Hall in its cell.</param>
    public static void Write(PluginBuilder plugin, Cell cell, P3Float halls, Room room)
    {
        const string Prefix = "arcanaeum";
        var origin = room.OriginIn(halls);
        Named(room.Entrance, EntranceId, "BSC_ArcanaeumEntrance");
        Named(room.Door, DoorId, "BSC_ArcanaeumDoor");
        Named(room.Map, MapId, "BSC_ArcanaeumMap");
        foreach (var piece in room.Pieces.Concat(room.Lights)) plugin.Place(cell, Prefix, piece, origin);
        var journeys = plugin.Written.Activators.Where(a => a.EditorID?.StartsWith(Capital, StringComparison.Ordinal) == true).ToDictionary(a => a.EditorID[Capital.Length..], a => a.FormKey);
        foreach (var flag in room.Capitals)
        {
            if (!journeys.Remove(flag.Key, out var journey)) throw new InvalidOperationException($"arcanaeum: no {Capital}{flag.Key} leads anywhere");
            plugin.Place(cell, Prefix + ":capital", flag, origin, journey).EditorID = $"{Capital}{flag.Key}Ref";
        }
        if (journeys.Count > 0) throw new InvalidOperationException($"arcanaeum: no flag for {string.Join(", ", journeys.Keys)}");
        Console.WriteLine($"{room.Pieces.Length} pieces, {room.Lights.Length} lights and {room.Capitals.Length} capitals in the Skyshard Arcanaeum");

        void Named(Layout.Piece piece, uint id, string editorId) =>
            plugin.Place(cell, plugin.Fixed($"{Prefix}:{piece.Key}", id), piece.Object, origin + piece.Position, piece.Rotation, piece.Scale, editorId, persistent: true);
    }
}
