using System.Drawing;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The Great Library: the Hall of the Elements of the College of Winterhold with two galleries, behind the east alcove of the armory. Bookcases stand
/// on three floors around a well where the war map lies (<see cref="ArcanaeumWriter"/>). A section to build, bought after the castle was delivered. The books
/// and their containers are not its own: it says where they go.</summary>
sealed class LibraryWriter(PluginBuilder plugin, FormKeyStore keys)
{
    /// <summary>The section, which scripts look up by number.</summary>
    public const uint SectionId = 0x0F0063;

    public const string CellName = "BSC_GreatLibrary", Title = "Great Library";

    const string Workshop = "ArmoryWorkshop", Door = "library:door", Arrival = "library:arrival", Prefix = "library";

    /// <summary>Hall of the Elements: the same stone, as high a room.</summary>
    static readonly FormKey Elements = FormKey.Factory("01380E:Skyrim.esm");

    /// Away from the origin of the cell, like the other rooms of this mod.
    static readonly P3Float Origin = new(8192, 8192, 0);

    /// <param name="Arrival">Where the player arrives, in front of the door.</param>
    /// <param name="Pieces">The door that leads out is <c>door:inside</c>.</param>
    /// <param name="Walls">Boxes that nobody sees, where a railing is not enough.</param>
    /// <param name="Shelves">Every board that books stand on.</param>
    /// <param name="Places">Where the containers of the reception stand.</param>
    public record Room(Layout.Piece Arrival, Layout.Piece[] Pieces, Layout.Piece[] Lights, Layout.Box[] Walls, Shelf[] Shelves, Place[] Places)
    {
        public static Room Read() => Layout.Read<Room>("library");
    }

    /// <summary>One board of a bookcase.</summary>
    /// <param name="Bay">The bookcase.</param>
    /// <param name="Level">From the bottom, 0 first.</param>
    /// <param name="At">Middle of its back edge, on the surface that the books stand on. Its own +Y goes into the wall, the visitor stands at -Y.</param>
    /// <param name="Turn">In degrees.</param>
    /// <param name="Height">Free above the board.</param>
    public record Shelf(string Key, string Bay, int Level, float[] At, float[] Turn, float Width, float Height, float Depth);

    /// <param name="Kind">drop, spare, archive, register or vault.</param>
    /// <param name="At">Middle of its back edge, turned like a <see cref="Shelf"/>.</param>
    public record Place(string Key, string Kind, float[] At, float[] Turn);

    /// <param name="Control">Purchase of the section.</param>
    public record Built(Cell Cell, P3Float Origin, Room Layout, FormKey Control);

    /// <summary>Writes the room and puts it up for sale.</summary>
    /// <param name="like">Room of this mod that gives its sounds.</param>
    public Built Write(RoomWriter rooms, SectionWriter sections, Cell like, Room room = null)
    {
        room ??= Room.Read();
        var cell = plugin.AddCell(Catalog.GreatLibrary, CellName, Title, like);
        var hall = plugin.Find<ICellGetter>(Elements);
        cell.LightingTemplate.SetTo(hall.LightingTemplate.FormKey);
        cell.Lighting = Light(hall.Lighting);
        cell.ImageSpace.SetTo(hall.ImageSpace.FormKey);

        PlacedObject inside = null;
        foreach (var piece in room.Pieces.Concat(room.Lights))
        {
            var placed = plugin.Place(cell, Prefix, piece, Origin, persistent: piece.Key == "door:inside");
            if (piece.Key == "door:inside") inside = placed;
        }
        foreach (var wall in room.Walls) plugin.Wall(cell, $"{Prefix}:wall:{wall.Key}", Origin + wall.Middle, wall.Extent);

        inside.EditorID = ShellWriter.DoorOf(CellName);
        var outside = rooms.PlaceUse(Workshop, rooms.Use(Workshop, Door), persistent: true);
        outside.EditorID = CellName + "DoorOutside";
        var before = rooms.Spot(Workshop, Arrival);
        PluginBuilder.Connect(outside, (before.Position, before.Rotation.Z), inside, (Origin + room.Arrival.Position, room.Arrival.Rotation.Z));

        // Asked for first: the section writer then finds this number under the name.
        var section = Catalog.Sections.Single(s => s.Key == Catalog.GreatLibrary);
        keys.Pin("ref:Section" + section.Key, SectionId);
        var control = sections.Write(section, outside, rooms.CellOf(Workshop), before.Position, "BSC_Section");
        Console.WriteLine($"{room.Pieces.Length} pieces, {room.Lights.Length} lights, {room.Shelves.Select(s => s.Bay).Distinct().Count()} bookcases with {room.Shelves.Length} boards "
            + $"and {room.Places.Length} places for containers in the Great Library");
        return new(cell, Origin, room, control);
    }

    /// <summary>A warm light in which every title can be read, and a haze that only the far side of the hall meets. Nothing comes from the template.</summary>
    static CellLighting Light(ICellLightingGetter like)
    {
        var light = like.DeepCopy();
        light.Inherits = 0;
        light.AmbientColor = Color.FromArgb(0, 108, 94, 76);
        light.DirectionalColor = Color.FromArgb(0, 0, 0, 0);
        var colors = light.AmbientColors;
        colors.DirectionalXPlus = colors.DirectionalYPlus = Color.FromArgb(0, 113, 99, 80);
        colors.DirectionalXMinus = colors.DirectionalYMinus = Color.FromArgb(0, 102, 89, 72);
        colors.DirectionalZPlus = Color.FromArgb(0, 82, 71, 58);
        colors.DirectionalZMinus = Color.FromArgb(0, 122, 107, 87);
        (light.FogNear, light.FogFar, light.FogPower, light.FogMax, light.FogClipDistance) = (1500, 6500, .8f, .5f, 0);
        (light.FogNearColor, light.FogFarColor) = (Color.FromArgb(0, 14, 13, 11), Color.FromArgb(0, 30, 28, 25));
        // Past the far side of the hall: a lamp never goes out as one walks away from it.
        (light.LightFadeBegin, light.LightFadeEnd) = (5000, 6500);
        return light;
    }
}
