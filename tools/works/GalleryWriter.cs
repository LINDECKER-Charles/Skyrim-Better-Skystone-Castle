using System.Drawing;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The gallery of the guests, in the cell of the former Collection Hall: a room where the player shows arms and armor, then the collections, around an
/// octagonal court. It takes the place of the Display Hall of the castle: its two doors stand where that hall had its own. The collections themselves come with
/// their patches (<see cref="Regroup"/>).</summary>
sealed class GalleryWriter
{
    /// <summary>Where one enters: scripts look it up by number.</summary>
    public const uint EntranceId = 0x0F0082;

    public const string Script = "BSC_GalleryEntrance";

    /// <summary>Start of the EditorIDs of the register that serves every collection.</summary>
    public const string RegisterName = "BSC_HallRegister";

    /// <summary>The doors inside. The first one, towards the stairs, is the way out of a save made before the gallery.</summary>
    public static readonly string StairsDoor = ShellWriter.DoorOf(Rooms.Collections.Cell);
    public const string ArmoryDoor = "BSC_GalleryArmoryDoorInside";

    /// <summary>The door of the armory: it shares its doorway with the one of the Display Hall (<see cref="HallMoveWriter"/>).</summary>
    public const string ArmoryDoorOutside = "BSC_GalleryArmoryDoorOutside";

    /// <summary>Start of the names of <see cref="Room.Decor"/> among the FormIDs: the audit knows by it what a theme may change.</summary>
    public const string DecorPrefix = "gallery:decor";

    const string Prefix = "gallery", Stairs = "GalleryStairs", Armory = "GalleryArmory", DoorKey = "door", ArrivalKey = "arrival", StairsKey = "door:stairs", ArmoryKey = "door:armory";

    /// <param name="Origin">Middle of the court, on its floor, in the cell: far from the former hall, whose floors a save may still hold.</param>
    /// <param name="Arrival">In front of the door to the stairs.</param>
    /// <param name="Armory">In front of the door to the armory.</param>
    /// <param name="Decor">Chandeliers and lamps, that a decoration theme may change (<see cref="CastleDecorWriter"/>).</param>
    /// <param name="MovedStands">Mannequins that an earlier version had elsewhere, by their key.</param>
    /// <param name="Walled">By doorway (<c>hallrooms.json</c>), the pieces that show only while it is a wall. They start hidden: every room starts open.</param>
    /// <param name="Strolls">Where a guest stops to look at something.</param>
    /// <param name="MoveChest">For what the player left in the rooms that are gone.</param>
    /// <param name="Register">For all the collections at once, in sight of both doors.</param>
    public record Room(float[] Origin, Layout.Piece Arrival, Layout.Piece Armory, Layout.Piece[] Pieces, Layout.Piece[] Decor, Layout.Piece[] Racks, Layout.Piece[] Plaques, Layout.Piece[] Cases,
        Layout.Piece[] Mannequins, string[] MovedStands, IReadOnlyDictionary<string, string[]> Walled, Stop[] Strolls, Layout.Piece MoveChest, MasterRegister Register)
    {
        public static Room Read() => Layout.Read<Room>("gallery");

        public P3Float OriginInCell => new(Origin[0], Origin[1], Origin[2]);
    }

    /// <param name="Key">Room, then what one looks at.</param>
    /// <param name="Turn">Degrees, clockwise from north.</param>
    public record Stop(string Key, float[] At, float Turn);

    readonly PluginBuilder plugin;
    readonly FormKeyStore keys;
    readonly Cell cell;
    readonly Room room = Room.Read();

    public GalleryWriter(PluginBuilder plugin, FormKeyStore keys, Cell cell) => (this.plugin, this.keys, this.cell) = (plugin, keys, cell);

    P3Float Origin => room.OriginInCell;

    /// <summary>Takes what the player left in a room that is gone, or that closed. Once written.</summary>
    public FormKey Chest { get; private set; }

    /// <summary>Hangs the lamps, before the decoration of the castle is looked at.</summary>
    /// <returns>What a theme may change.</returns>
    public IReadOnlySet<FormKey> Light()
    {
        cell.Lighting = Haze(cell.Lighting);
        return room.Decor.Select(piece => plugin.Place(cell, DecorPrefix, piece, Origin).FormKey).ToHashSet();
    }

    /// <summary>Everything else. What stands here is the room's own: no theme takes it away.</summary>
    public void Write(RoomWriter rooms)
    {
        var doors = new Dictionary<string, PlacedObject>();
        var walled = room.Walled.Values.SelectMany(keys => keys).ToHashSet();
        if (walled.Except(room.Pieces.Select(p => p.Key)).FirstOrDefault() is { } unknown) throw new InvalidOperationException($"the gallery has no piece {unknown} to hide with a doorway");
        foreach (var piece in room.Pieces)
        {
            bool isDoor = piece.Key is StairsKey or ArmoryKey;
            var placed = plugin.Place(cell, Prefix, piece, Origin, persistent: isDoor);
            if (walled.Contains(piece.Key)) placed.MajorRecordFlagsRaw |= (int)PluginBuilder.DisabledFlag;
            if (isDoor) doors.Add(piece.Key, placed);
        }
        var displays = new DisplayWriter(plugin, rooms, cell, Prefix, Origin);
        foreach (var rack in room.Racks) rooms.PlaceRack(cell, Prefix, rack, Origin);
        foreach (var plaque in room.Plaques) displays.Plaque(plaque);
        foreach (var glass in room.Cases) displays.Case(glass);
        foreach (var mannequin in room.Mannequins) displays.Stand(mannequin, moved: room.MovedStands.Contains(mannequin.Key));

        room.Register.Write(plugin, cell, Prefix, Origin, RegisterName, "Register of the Whole Hall", "collection", "I carry nothing that has a place in this hall.", "BSC_CollectionMaster");

        var move = new HallMoveWriter(plugin, keys);
        var chest = Chest = move.WriteChest(cell, Origin, room.MoveChest);
        var entrance = plugin.Place(cell, keys.Fixed("gallery:entrance", EntranceId), PluginBuilder.Heading, Origin + room.Arrival.Position, room.Arrival.Rotation, 1, "BSC_GalleryEntrance", persistent: true);
        entrance.VirtualMachineAdapter = Scripts.Attach(Script, Scripts.Of("Chest", chest));

        Join(rooms, doors[StairsKey], StairsDoor, room.Arrival, Stairs, "BSC_GalleryStairsDoorOutside");
        var outside = Join(rooms, doors[ArmoryKey], ArmoryDoor, room.Armory, Armory, ArmoryDoorOutside);
        move.Write(chest, outside, cell);
        Console.WriteLine($"{room.Pieces.Length + room.Decor.Length} pieces, {room.Mannequins.Length} mannequins, {room.Racks.Length} racks, {room.Plaques.Length} plaques, {room.Cases.Length} glass cases "
            + $"and {room.Strolls.Length} places to stop in the gallery");
    }

    /// <returns>The door outside.</returns>
    PlacedObject Join(RoomWriter rooms, PlacedObject inside, string name, Layout.Piece arrival, string place, string outsideName)
    {
        inside.EditorID = name;
        var outside = rooms.PlaceUse(place, rooms.Use(place, DoorKey), persistent: true);
        outside.EditorID = outsideName;
        var before = rooms.Spot(place, ArrivalKey);
        PluginBuilder.Connect(outside, (before.Position, before.Rotation.Z), inside, (Origin + arrival.Position, arrival.Rotation.Z));
        return outside;
    }

    /// <summary>The warm light of the former hall, and a haze that only the far end of the long view meets, dark: the lamps do the rest.</summary>
    static CellLighting Haze(ICellLightingGetter like)
    {
        var light = like.DeepCopy();
        (light.FogNear, light.FogFar, light.FogPower, light.FogMax, light.FogClipDistance) = (2500, 9000, .8f, .5f, 0);
        (light.FogNearColor, light.FogFarColor) = (Color.FromArgb(0, 14, 13, 12), Color.FromArgb(0, 30, 29, 27));
        // From one end of the gallery to the other: a lamp never goes out as one walks away from it.
        (light.LightFadeBegin, light.LightFadeEnd) = (6500, 7500);
        return light;
    }
}
