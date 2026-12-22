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
    /// <param name="Chests">Containers sorted by what they hold, and the tall shelves of the galleries.</param>
    /// <param name="Racks">Racks the player fills with weapons.</param>
    /// <param name="Plaques">Plaques for a shield and two weapons.</param>
    /// <param name="Cases">Glass cases: for a weapon, a dagger, or what is laid in them.</param>
    /// <param name="Mannequins">Mannequins the player dresses, by the place of their base.</param>
    public record Shaft(Layout.Piece Arrival, Layout.Piece[] Pieces, Layout.Piece[] Storage, Chest[] Chests, Layout.Piece[] Racks, Layout.Piece[] Plaques,
        Layout.Piece[] Cases, Layout.Piece[] Mannequins, Layout.Box[] Walls);

    /// <param name="Kind">Name of its record. Chests of a kind share it, each with its own content.</param>
    /// <param name="Model">Built by tools/containers.</param>
    /// <param name="Bounds">Of the model: two opposite corners.</param>
    public record Chest(string Key, string Kind, string Name, string Model, short[] Bounds, float[] At, float[] Turn = null, float Scale = 1)
    {
        public ObjectBounds Box => PluginBuilder.Bounds(Bounds[0], Bounds[1], Bounds[2], Bounds[3], Bounds[4], Bounds[5]);
        public Layout.Piece Piece => new(Key, Model, At, Turn, Scale);
    }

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
        foreach (var kind in shaft.Chests.GroupBy(c => (c.Kind, c.Name, c.Model)))
        {
            var chest = goods.Chest("Deep" + kind.Key.Kind, kind.Key.Name, kind.Key.Model, kind.First().Box);
            foreach (var one in kind) plugin.Place(cell, "deep", one.Piece, Origin, chest, persistent: true);
        }
        foreach (var rack in shaft.Racks) rooms.PlaceRack(cell, "deep", rack, Origin);
        var displays = new DisplayWriter(plugin, rooms, cell, "deep", Origin);
        foreach (var plaque in shaft.Plaques) displays.Plaque(plaque);
        foreach (var glass in shaft.Cases) displays.Case(glass);
        foreach (var mannequin in shaft.Mannequins) displays.Stand(mannequin);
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
        Console.WriteLine($"{shaft.Pieces.Length} pieces, {shaft.Storage.Length + shaft.Chests.Length} shelves and chests to fill, {shaft.Racks.Length} racks, {shaft.Plaques.Length} plaques, "
            + $"{shaft.Cases.Length} glass cases, {shaft.Mannequins.Length} mannequins and {shaft.Walls.Length} hidden walls in the Deep Armory");
        return control;
    }

    /// <summary>A cool dusk that leaves the warm light to the lamps but shows what the shelves hold, and a dark haze over the far side: the stairs lose themselves in it, but
    /// the player still sees where the next one starts. Nothing comes from the template: its amber haze is as bright as the lamps.</summary>
    static CellLighting Light(ICellLightingGetter like)
    {
        var light = like.DeepCopy();
        light.Inherits = 0;
        light.AmbientColor = Color.FromArgb(0, 112, 124, 130);
        light.DirectionalColor = Color.FromArgb(0, 0, 0, 0);
        var colors = light.AmbientColors;
        colors.DirectionalXPlus = colors.DirectionalYPlus = Color.FromArgb(0, 117, 128, 134);
        colors.DirectionalXMinus = colors.DirectionalYMinus = Color.FromArgb(0, 107, 119, 126);
        colors.DirectionalZPlus = Color.FromArgb(0, 84, 94, 100);
        colors.DirectionalZMinus = Color.FromArgb(0, 134, 144, 148);
        (light.FogNear, light.FogFar, light.FogPower, light.FogMax, light.FogClipDistance) = (1500, 9000, .8f, .8f, 0);
        (light.FogNearColor, light.FogFarColor) = (Color.FromArgb(0, 8, 11, 14), Color.FromArgb(0, 18, 25, 31));
        // Past the far corner of the shaft: a lamp never goes out as one walks away from it.
        (light.LightFadeBegin, light.LightFadeEnd) = (7000, 9000);
        return light;
    }
}
