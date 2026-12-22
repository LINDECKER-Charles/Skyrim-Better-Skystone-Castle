using System.Drawing;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The Deep Armory: a shaft three floors deep under the armory, crossed by stairs and bridges, with vaults at the end of its galleries. A
/// section to build, bought after the castle was delivered: the quest of a save does not list it, so it goes in <see cref="LaterId"/>.</summary>
sealed class DeepArmoryWriter
{
    /// <summary>The section, and the list of the purchases added since the first delivery: scripts look both up by number.</summary>
    public const uint SectionId = 0x0F0005, LaterId = 0x0F000B;

    /// <summary>The list, among the records of the plugin.</summary>
    public const string LaterName = "BSC_LaterPurchases";

    const string Workshop = "ArmoryWorkshop", Door = "deep:door", Arrival = "deep:arrival";

    /// <summary>Guildhall of Castle Volkihar: the same kit, as high a room, and a fog that starts far enough to see across it.</summary>
    static readonly FormKey Guildhall = FormKey.Factory("000803:Dawnguard.esm");

    /// The three models are as wide and as deep, and the tallest is a little under this.
    static readonly ObjectBounds ShelfBounds = PluginBuilder.Bounds(-126, -33, 0, 126, 23, 446);

    /// Away from the origin of the cell, like the other rooms of this mod.
    static readonly P3Float Origin = new(8192, 8192, 0);

    /// <param name="Arrival">Where the player arrives, in front of the door.</param>
    /// <param name="Pieces">The door that leads out is <c>door:inside</c>.</param>
    /// <param name="Walls">Boxes that nobody sees, along the edges: a railing alone can be jumped over, and the fall kills.</param>
    /// <param name="Storage">Shelves the player opens, each kind under its own name.</param>
    /// <param name="Racks">Racks the player fills with weapons.</param>
    public record Shaft(Layout.Piece Arrival, Layout.Piece[] Pieces, Layout.Piece[] Storage, Layout.Piece[] Racks, Layout.Box[] Walls);

    /// <summary>Shelves that are containers, by the model built for them.</summary>
    static readonly Dictionary<string, string> ShelfNames = new()
    {
        [@"BSC\Deep\ShelfWeapons.nif"] = "Weapon Shelves", [@"BSC\Deep\ShelfArmor.nif"] = "Armor Shelves", [@"BSC\Deep\ShelfTreasure.nif"] = "Treasure Shelves",
    };

    readonly PluginBuilder plugin;
    readonly FormKeyStore keys;
    readonly Cell cell;
    readonly Shaft shaft = Layout.Read<Shaft>("deeparmory");

    /// <param name="like">Room of this mod that gives its sounds.</param>
    public DeepArmoryWriter(PluginBuilder plugin, FormKeyStore keys, Cell like)
    {
        (this.plugin, this.keys) = (plugin, keys);
        cell = plugin.AddCell(Catalog.DeepArmory, "BSC_DeepArmory", "Deep Armory", like);
        var hall = plugin.Find<ICellGetter>(Guildhall);
        cell.LightingTemplate.SetTo(hall.LightingTemplate.FormKey);
        cell.Lighting = Light(hall.Lighting);
        cell.ImageSpace.SetTo(hall.ImageSpace.FormKey);
    }

    /// <summary>Writes the room and puts it up for sale.</summary>
    /// <returns>Purchase of the section.</returns>
    public FormKey Write(RoomWriter rooms, SectionWriter sections)
    {
        var goods = new GoodsFactory(plugin);
        var shelves = ShelfNames.ToDictionary(s => s.Key, s => goods.Chest("Deep" + Path.GetFileNameWithoutExtension(s.Key), s.Value, s.Key, ShelfBounds));
        PlacedObject inside = null;
        foreach (var piece in shaft.Pieces)
        {
            var placed = plugin.Place(cell, "deep", piece, Origin, persistent: piece.Key == "door:inside");
            if (piece.Key == "door:inside") inside = placed;
        }
        foreach (var shelf in shaft.Storage) plugin.Place(cell, "deep", shelf, Origin, shelves[shelf.Base], persistent: true);
        foreach (var rack in shaft.Racks) rooms.PlaceRack(cell, "deep", rack, Origin);
        foreach (var wall in shaft.Walls) plugin.Wall(cell, "deep:wall:" + wall.Key, Origin + wall.Middle, wall.Extent);
        new ArmoryDemoWriter(plugin, keys, cell).Write(shaft, Origin);

        inside.EditorID = "BSC_DeepArmoryDoorInside";
        var outside = rooms.PlaceUse(Workshop, rooms.Use(Workshop, Door), persistent: true);
        outside.EditorID = "BSC_DeepArmoryDoorOutside";
        var before = rooms.Spot(Workshop, Arrival);
        PluginBuilder.Connect(outside, (before.Position, before.Rotation.Z), inside, (Origin + shaft.Arrival.Position, shaft.Arrival.Rotation.Z));

        // Asked for first: the section writer then finds this number under the name.
        var section = Catalog.Sections.Single(s => s.Key == Catalog.DeepArmory);
        keys.Pin("ref:Section" + section.Key, SectionId);
        var control = sections.Write(section, outside, rooms.CellOf(Workshop), before.Position, "BSC_DeepArmory");
        plugin.FormList(keys.Fixed("flst:Later", LaterId), LaterName, [control]);
        Console.WriteLine($"{shaft.Pieces.Length} pieces, {shaft.Storage.Length} shelves to fill, {shaft.Racks.Length} racks and {shaft.Walls.Length} hidden walls in the Deep Armory");
        return control;
    }

    /// <summary>A cool dusk that leaves the warm light to the lamps, and a dark haze over the far side: the stairs lose themselves in it, but
    /// the player still sees where the next one starts. Nothing comes from the template: its amber haze is as bright as the lamps.</summary>
    static CellLighting Light(ICellLightingGetter like)
    {
        var light = like.DeepCopy();
        light.Inherits = 0;
        light.AmbientColor = Color.FromArgb(0, 80, 96, 106);
        light.DirectionalColor = Color.FromArgb(0, 0, 0, 0);
        var colors = light.AmbientColors;
        colors.DirectionalXPlus = colors.DirectionalYPlus = Color.FromArgb(0, 84, 100, 110);
        colors.DirectionalXMinus = colors.DirectionalYMinus = Color.FromArgb(0, 76, 92, 102);
        colors.DirectionalZPlus = Color.FromArgb(0, 58, 70, 78);
        colors.DirectionalZMinus = Color.FromArgb(0, 104, 118, 124);
        (light.FogNear, light.FogFar, light.FogPower, light.FogMax, light.FogClipDistance) = (1500, 9000, .8f, .8f, 0);
        (light.FogNearColor, light.FogFarColor) = (Color.FromArgb(0, 8, 11, 14), Color.FromArgb(0, 18, 25, 31));
        // Past the far corner of the shaft: a lamp never goes out as one walks away from it.
        (light.LightFadeBegin, light.LightFadeEnd) = (7000, 9000);
        return light;
    }
}
