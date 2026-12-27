using System.Drawing;
using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The Deep Armory: storeys that go down around a shaft under the armory, each part of the collection in a place of its own (<see cref="ArmoryPlan"/>), and the rooms
/// of the Princes at the bottom. A section to build, bought after the castle was delivered: the quest of a save does not list it, so it goes in <see cref="LaterId"/>.</summary>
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
    /// <param name="Walls">Boxes that nobody sees, where a railing is not enough.</param>
    /// <param name="Storage">Shelves the player opens, each kind under its own name.</param>
    /// <param name="Chests">Containers sorted by what they hold, and the tall shelves of the galleries.</param>
    /// <param name="Racks">Racks the player fills with weapons.</param>
    /// <param name="Plaques">Plaques for a shield and two weapons.</param>
    /// <param name="Cases">Glass cases: for a weapon, a dagger, or what is laid in them.</param>
    /// <param name="Mannequins">Mannequins the player dresses, by the place of their base.</param>
    /// <param name="MoveChest">Where <see cref="ArmoryMoveWriter"/> puts what the player left in the retired holders.</param>
    /// <param name="Laid">Where <see cref="ShaftMoveWriter"/> lays what the player left lying about: the south-west corner of a free floor.</param>
    /// <param name="Retired">Holders of the earlier room that this one has not. A save may still have the things of the player in them.</param>
    /// <param name="Desks">The register of each section of the room.</param>
    /// <param name="Coffers">The chests of the collection, one for each people that its items come from.</param>
    /// <param name="Register">For the whole collection at once, where the player arrives.</param>
    public record Shaft(Layout.Piece Arrival, Layout.Piece[] Pieces, Layout.Piece[] Storage, Chest[] Chests, Layout.Piece[] Racks, Layout.Piece[] Plaques,
        Layout.Piece[] Cases, Layout.Piece[] Mannequins, Layout.Box[] Walls, Layout.Piece MoveChest = null, Holders Retired = null, Bay[] Bays = null, Desk[] Desks = null, Coffer[] Coffers = null,
        float[] Glass = null, MasterRegister Register = null, Layout.Piece Laid = null);

    /// <summary>The dressing of one storey, in a file of its own under <c>layouts/deeparmory</c>.</summary>
    public record Part(Layout.Piece[] Pieces, Bay[] Bays, Desk[] Desks);

    /// <summary>A finished piece of furniture, or a stretch of wall, with free room for things on show. Its own +Y goes into the wall, whoever looks stands at -Y.</summary>
    /// <param name="Kind">wall, case, niche, stand, pedestal or shelf.</param>
    /// <param name="Section">What the things on show are about: a theme of the catalogue.</param>
    /// <param name="At">Middle of the back edge: at floor level for a wall, a niche or a stand, on the surface for the others.</param>
    /// <param name="Size">Width, depth, height.</param>
    /// <param name="From">Walls only: height above the floor where the usable area starts.</param>
    /// <param name="Holds">What is wanted there first: origins, families, sets or keys of the catalogue.</param>
    /// <param name="Spots">Fixed places, in the axes of the bay.</param>
    /// <param name="Lean">Degrees by which the surface comes down towards the visitor, about its back edge: the top of a lectern. What stands there leans with it.</param>
    /// <param name="Scale">Of what stands there, beside its own: a stand smaller than what it shows.</param>
    /// <param name="Moved">How many times what stands there changed place since it was published (<see cref="MarkerOf"/>).</param>
    public record Bay(string Key, string Kind, string Section, float[] At, float[] Size, float[] Turn = null, float From = 0, string[] Holds = null, float[][] Spots = null,
        float Lean = 0, float Scale = 1, int Moved = 0)
    {
        /// <summary>The four corners that it covers, seen from above. What hangs needs no floor.</summary>
        public Vector2[] Corners => new[] { (-.5f, 0f), (.5f, 0f), (.5f, -1f), (-.5f, -1f) }.Select(c => Vector3.Transform(new(c.Item1 * Size[0], c.Item2 * Size[1], 0), Piece.Rotation(0, 0, (Turn?[2] ?? 0) * Geometry.Degree)))
            .Select(p => new Vector2(p.X + At[0], p.Y + At[1])).ToArray();

        public float Low => At[2] + From;
        public float High => At[2] + From + Size[2];
    }

    /// <summary>Where the register of a section stands, on its <see cref="Lectern"/>.</summary>
    public record Desk(string Section, float[] At, float[] Turn = null);

    /// <summary>The chest of the items that come from one people, whatever section they are shown in. It always held the same ones, and it always will.</summary>
    /// <param name="Moved">See <see cref="MarkerOf"/>.</param>
    public record Coffer(string Stratum, float[] At, float[] Turn = null, int Moved = 0);

    /// <summary>Name of the marker that a save follows to the place of today (<see cref="PluginBuilder.Fix"/>). A save keeps a marker, too, where it first met it: each move
    /// takes a new one.</summary>
    /// <param name="moved">How many times the place changed since it was published. The first marker has the bare name.</param>
    public static string MarkerOf(string name, int moved) => moved > 1 ? $"{name}:{moved}" : name;

    /// <summary>The room and its dressing.</summary>
    public static Shaft Read()
    {
        var room = Layout.Read<Shaft>("deeparmory");
        var parts = Layout.ReadAll("deeparmory", Layout.Parse<Part>);
        return room with { Pieces = [.. room.Pieces, .. parts.SelectMany(p => p.Pieces)], Bays = [.. parts.SelectMany(p => p.Bays)], Desks = [.. parts.SelectMany(p => p.Desks)] };
    }

    /// <summary>Everything the player puts things in, under the key it always had: a key is a FormID, and a save finds its content by that number.</summary>
    public record Holders(Layout.Piece[] Storage, Chest[] Chests, Layout.Piece[] Racks, Layout.Piece[] Plaques, Layout.Piece[] Cases, Layout.Piece[] Mannequins);

    /// <param name="Kind">Name of its record. Chests of a kind share it, each with its own content.</param>
    /// <param name="Model">Built by tools/containers.</param>
    /// <param name="Bounds">Of the model: two opposite corners.</param>
    /// <param name="Moved">How many times it changed place since it was published (<see cref="MarkerOf"/>).</param>
    public record Chest(string Key, string Kind, string Name, string Model, short[] Bounds, float[] At, float[] Turn = null, float Scale = 1, int Moved = 0)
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
    readonly Shaft shaft = Read();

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

    /// <summary>Shows the unique items in the bays of the room, and gives it the workbench of the ones that a quest takes back.</summary>
    /// <param name="catalogue">With the replicas (<see cref="Replicas.Add"/>).</param>
    public void Collect(IReadOnlyList<ISkyrimModGetter> masters, Uniques.Catalogue catalogue, Replicas.Set replicas, StandModels models)
    {
        // A replica belongs to no quest, whatever its original does.
        var known = catalogue.Items.SelectMany(i => i.Forms.Select(f => (Form: f, Marked: i.QuestItem && f != i.Copy))).ToDictionary(f => f.Form, f => f.Marked);
        var marks = new QuestMarks(masters, known.Keys.ToHashSet());
        var chests = new UniqueWriter(plugin, cell, Origin, catalogue, models, form => marks.Of(form, known[form]), Hints.Read(Hints.Uniques)).Write(shaft);
        if (catalogue.Enabled) new ReplicaWriter(plugin, cell, Origin, replicas, catalogue).Write(chests);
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
        var chests = shaft.Chests.Concat(shaft.Retired.Chests).GroupBy(c => (c.Kind, c.Name, c.Model))
            .ToDictionary(kind => kind.Key.Kind, kind => goods.Chest("Deep" + kind.Key.Kind, kind.Key.Name, kind.Key.Model, kind.First().Box));
        var displays = new DisplayWriter(plugin, rooms, cell, "deep", Origin);
        var kept = Added(() =>
        {
            Hold(new(shaft.Storage, shaft.Chests, shaft.Racks, shaft.Plaques, shaft.Cases, shaft.Mannequins));
            foreach (var glass in shaft.Cases) displays.Case(glass);
        });
        var retired = Added(() =>
        {
            Hold(shaft.Retired);
            foreach (var glass in shaft.Retired.Cases) displays.RackOf(glass);
        });
        new ArmoryMoveWriter(plugin, keys, cell).Write(retired, kept, Origin, shaft.Arrival, shaft.MoveChest);
        new ShaftMoveWriter(plugin, keys, cell).Write(kept.OfType<PlacedObject>().Where(p => RoomWriter.IsRack(p.Base.FormKey)), Origin, shaft.Arrival, shaft.Laid);
        foreach (var wall in shaft.Walls) plugin.Wall(cell, "deep:wall:" + wall.Key, Origin + wall.Middle, wall.Extent);

        inside.EditorID = "BSC_DeepArmoryDoorInside";
        var outside = rooms.PlaceUse(Workshop, rooms.Use(Workshop, Door), persistent: true);
        outside.EditorID = "BSC_DeepArmoryDoorOutside";
        var before = rooms.Spot(Workshop, Arrival);
        PluginBuilder.Connect(outside, (before.Position, before.Rotation.Z), inside, (Origin + shaft.Arrival.Position, shaft.Arrival.Rotation.Z));

        // Asked for first: the section writer then finds this number under the name.
        var section = Catalog.Sections.Single(s => s.Key == Catalog.DeepArmory);
        keys.Pin("ref:Section" + section.Key, SectionId);
        var control = sections.Write(section, outside, rooms.CellOf(Workshop), before.Position, "BSC_DeepArmory");
        Console.WriteLine($"{shaft.Pieces.Length} pieces, {shaft.Storage.Length + shaft.Chests.Length} shelves and chests to fill, {shaft.Racks.Length} racks, {shaft.Plaques.Length} plaques, "
            + $"{shaft.Cases.Length} glass cases, {shaft.Mannequins.Length} mannequins and {shaft.Walls.Length} hidden walls in the Deep Armory");
        return control;

        void Hold(Holders holders)
        {
            foreach (var shelf in holders.Storage) plugin.Place(cell, "deep", shelf, Origin, shelves[shelf.Base], persistent: true);
            foreach (var chest in holders.Chests)
            {
                var placed = plugin.Place(cell, "deep", chest.Piece, Origin, chests[chest.Kind], persistent: true);
                // ArmoryMoveWriter moves each holder once, in a save that comes from the earlier room: this follows any later change.
                if (chest.Moved > 0) plugin.Fix(cell, placed, MarkerOf("deep:fixture:" + chest.Key, chest.Moved));
            }
            foreach (var rack in holders.Racks) rooms.PlaceRack(cell, "deep", rack, Origin);
            foreach (var plaque in holders.Plaques) displays.Plaque(plaque);
            foreach (var mannequin in holders.Mannequins) displays.Stand(mannequin, onBase: false);
        }
    }

    /// <summary>What a step places in the room.</summary>
    IReadOnlyList<IPlaced> Added(Action step)
    {
        var before = cell.Persistent.Concat(cell.Temporary).ToHashSet();
        step();
        return cell.Persistent.Concat(cell.Temporary).Where(p => !before.Contains(p)).ToList();
    }

    /// <summary>A soft grey light in which every bay can be read, warmer than the stone, and a haze that only the far side of the room meets: the lamps do the
    /// rest. Nothing comes from the template: its amber haze is as bright as the lamps.</summary>
    static CellLighting Light(ICellLightingGetter like)
    {
        var light = like.DeepCopy();
        light.Inherits = 0;
        light.AmbientColor = Color.FromArgb(0, 138, 133, 125);
        light.DirectionalColor = Color.FromArgb(0, 0, 0, 0);
        var colors = light.AmbientColors;
        colors.DirectionalXPlus = colors.DirectionalYPlus = Color.FromArgb(0, 143, 138, 129);
        colors.DirectionalXMinus = colors.DirectionalYMinus = Color.FromArgb(0, 132, 128, 121);
        colors.DirectionalZPlus = Color.FromArgb(0, 104, 101, 97);
        colors.DirectionalZMinus = Color.FromArgb(0, 158, 152, 142);
        (light.FogNear, light.FogFar, light.FogPower, light.FogMax, light.FogClipDistance) = (1500, 6500, .8f, .6f, 0);
        (light.FogNearColor, light.FogFarColor) = (Color.FromArgb(0, 12, 12, 12), Color.FromArgb(0, 26, 26, 27));
        // Past the far corner of the room: a lamp never goes out as one walks away from it.
        (light.LightFadeBegin, light.LightFadeEnd) = (5000, 6500);
        return light;
    }
}
