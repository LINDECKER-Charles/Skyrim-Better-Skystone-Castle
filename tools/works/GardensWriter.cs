using System.Drawing;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The Terraced Gardens: a hall of two floors behind the garden of the castle, with a grotto at its end. It is bought in five parts, and
/// each one brings bare beds, where the player plants what he carries.</summary>
sealed class GardensWriter
{
    public const string CellName = "BSC_TerracedGardens", Title = "Terraced Gardens";

    /// <summary>The container that what is planted goes through, the list of each bed with its spots, and the plant of each crop: <c>BSC_GardenBag</c> looks them up.</summary>
    public const uint BagId = 0x0F0090, SpotsId = 0x0F0091, FloraId = 0x0F0092;

    const string Castle = "Garden", Door = "terraces:door", Arrival = "terraces:arrival";

    /// Of the plants of the first version, over the origin of a bed.
    const float FormerSoil = 41;

    /// <summary>Spots of a bed. The scripts count on it.</summary>
    public const int SpotCount = 3;

    /// Between two spots, over the origin of the bed, and the scale of the soil. The last two are those of the greenhouses of Hearthfire, which put a fourth spot in the same
    /// planter: with three, most crops stand clear of one another.
    const float SpotStep = 62, SpotHeight = 45, SoilScale = .5f;

    /// The fertile soil of Hearthfire, whose model is smooth or turned over.
    static readonly FormKey FertileSoil = FormKey.Factory("008240:HearthFires.esm");

    /// Away from the origin of the cell, like the other rooms of this mod.
    static readonly P3Float Origin = new(8192, 8192, 0);

    /// Under the floor of the hall: nobody sees the bag, but it is in the room of whoever opens it, as the planters of Hearthfire are.
    static readonly P3Float UnderFloor = new(0, 1500, -200);

    /// <param name="Arrival">Where the player arrives, in front of the door.</param>
    /// <param name="Pieces">What stands there from the start. The door that leads out is <c>door:inside</c>.</param>
    /// <param name="Store">Chest of the harvest.</param>
    /// <param name="Work">Around which the gardener spends the day.</param>
    /// <param name="Plans">The planting plan of each part. Whoever has not bought the part reads its price there.</param>
    /// <param name="Sites">What stands in a part until it is bought. The first part has none: its door is boarded up.</param>
    public sealed record Room(Layout.Piece Arrival, Layout.Piece[] Pieces, Layout.Piece Store, Layout.Piece Work, Plan[] Plans, Bed[] Beds, Site[] Sites)
    {
        public static Room Read() => Layout.Read<Room>("gardens");
    }

    /// <param name="Part">1 to 5.</param>
    public sealed record Plan(int Part, Layout.Piece Place);

    /// <param name="Moved">An earlier version had it elsewhere: see <see cref="PluginBuilder.Fix"/>.</param>
    public sealed record Bed(int Part, Layout.Piece Place, bool Moved = false);

    /// <param name="Boards">Planks that carry the offer.</param>
    /// <param name="Works">Stone, timber and tools.</param>
    public sealed record Site(int Part, Layout.Piece[] Boards, Layout.Piece[] Works);

    /// <param name="Marker">Shown once the part is bought. Null for the first one.</param>
    sealed record Part(FormKey Control, FormKey? Marker);

    readonly PluginBuilder plugin;
    readonly Cell cell;
    readonly Room room;
    readonly PlacedObject gardens;

    /// Each bed, then its spots.
    readonly List<FormKey> spots = [];
    FormKey soil;

    /// <param name="like">Room of this mod that gives its sounds.</param>
    public GardensWriter(PluginBuilder plugin, Cell like, Room room)
    {
        (this.plugin, this.room) = (plugin, room);
        cell = plugin.AddCell("TerracedGardens", CellName, Title, like);
        cell.Lighting = Daylight(like.Lighting);
        gardens = plugin.PlaceHidden(cell, Origin, "ref:Gardens", "BSC_GardensRef");
    }

    /// <summary>Writes the room and puts its parts up for sale.</summary>
    /// <param name="gardener">Contract of the gardener, who tends every bed once hired.</param>
    /// <param name="household">Quest that tells everyone how to spend their day.</param>
    /// <returns>Purchase of each part.</returns>
    public IReadOnlyList<FormKey> Write(RoomWriter rooms, SectionWriter sections, FormKey gardener, Quest household)
    {
        PlacedObject inside = null;
        foreach (var piece in room.Pieces)
        {
            var placed = plugin.Place(cell, "gardens", piece, Origin, persistent: piece.Key == "door:inside");
            if (piece.Key == "door:inside") inside = placed;
        }
        var outside = rooms.PlaceUse(Castle, rooms.Use(Castle, Door), persistent: true);
        var before = rooms.Spot(Castle, Arrival);
        PluginBuilder.Connect(outside, (before.Position, before.Rotation.Z), inside, (Origin + room.Arrival.Position, room.Arrival.Rotation.Z));
        (outside.EditorID, inside.EditorID) = ("BSC_TerracedGardensDoorOutside", "BSC_TerracedGardensDoorInside");

        var crops = WriteCrops();
        var bed = plugin.Activator("gardenbed", "BSC_GardenBed", "Garden Bed", "Tend", room.Beds[0].Place.Object);
        soil = plugin.Activator("gardensoil", "BSC_GardenSoil", "Fertile Soil", "Tend", FertileSoil);
        var parts = Catalog.Terraces.Select((key, index) => WritePart(index + 1, key, bed, sections, outside, rooms.CellOf(Castle), before.Position)).ToList();
        WriteStore(parts, gardener);
        WriteBag(crops);
        plugin.FormList(plugin.Fixed("flst:GardenSpots", SpotsId), "BSC_GardenSpots", spots);
        plugin.FormList(plugin.Fixed("flst:GardenFlora", FloraId), "BSC_GardenFlora", GardenCrops.All.Select(c => FormKey.Factory(c.Plant)));
        WritePlans(parts);
        SendGardener(household);
        Console.WriteLine($"{room.Beds.Length} beds in {parts.Count} parts and {crops.Count} crops in the Terraced Gardens");
        return parts.Select(p => p.Control).ToList();
    }

    // ---- Crops

    /// Each crop is a reference that a list holds: what a save already knows of the gardens does not have to change for a new one. The activators are the
    /// plants of the first version: nothing places them any more, but a save holds some, which their script and their beds take away.
    IReadOnlyList<FormKey> WriteCrops() => GardenCrops.All.Select(crop =>
    {
        var plant = plugin.Activator("gardenplant:" + crop.Key, "BSC_GardenPlant" + crop.Key, crop.Name, "Tend", FormKey.Factory(crop.Plant));
        ((Mutagen.Bethesda.Skyrim.Activator)plugin.Written.Activators[plant]).VirtualMachineAdapter = Scripts.Attach("BSC_GardenPlant");
        var placed = plugin.PlaceHidden(cell, Origin, "ref:Crop" + crop.Key, $"BSC_Crop{crop.Key}Ref");
        placed.VirtualMachineAdapter = Scripts.Attach("BSC_Crop", Scripts.Of("Item", FormKey.Factory(crop.Item)), Scripts.Of("Yield", crop.Yield), Scripts.Of("Plant", plant), Scripts.Of("Size", crop.Size));
        return placed.FormKey;
    }).ToList();

    /// <param name="crops">In the order of <see cref="GardenCrops.All"/>.</param>
    void WriteBag(IReadOnlyList<FormKey> crops)
    {
        // The model and the box of the planters of Hearthfire, which open without a sound.
        var kind = new GoodsFactory(plugin).Chest("GardenBag", "Garden Bed", @"Markers\Misc\InvisibleCollision01.nif", PluginBuilder.Bounds(-8, -47, 0, 8, 47, 16));
        var container = (Container)plugin.Written.Containers[kind];
        container.OpenSound.Clear();
        container.CloseSound.Clear();
        var bag = plugin.Place(cell, plugin.Fixed("ref:gardens:bag", BagId), kind, Origin + UnderFloor, default, 1, "BSC_GardenBagRef", persistent: true);
        bag.VirtualMachineAdapter = Scripts.Attach("BSC_GardenBag",
            Scripts.Of("Items", plugin.FormList("GardenItems", "BSC_GardenItems", GardenCrops.All.Select(c => FormKey.Factory(c.Item)))),
            Scripts.Of("Crops", plugin.FormList("GardenCrops", "BSC_GardenCrops", crops)),
            Scripts.Of("PlantedMessage", plugin.Message("BSC_GardenPlanted", "Planted. It will have grown by tomorrow.")),
            Scripts.Of("SomeBackMessage", plugin.Message("BSC_GardenSomeBack", "Beds planted: %.0f. I have the rest back.")),
            Scripts.Of("RefusedMessage", plugin.Message("BSC_GardenRefused", "Nothing new to plant there. I have it all back.")),
            Scripts.Of("FullMessage", plugin.Message("BSC_GardenFull", "Every bed is planted already.")),
            Scripts.Of("BedMenu", plugin.Message("BSC_GardenBedMenu", "This bed is planted.", "Garden Bed", "Replant", "Clear", "Leave")),
            Scripts.Of("ClearedMessage", plugin.Message("BSC_GardenCleared", "Cleared. I have back what was planted.")));
    }

    // ---- Parts

    Part WritePart(int number, string key, FormKey bed, SectionWriter sections, PlacedObject door, Cell castle, P3Float side)
    {
        var section = Catalog.Sections.Single(s => s.Key == key);
        var beds = room.Beds.Where(b => b.Part == number).Select(b => plugin.Place(cell, "gardens", b.Place, Origin, bed, persistent: true)).ToList();
        var list = Scripts.Of("Beds", plugin.FormList("Beds" + key, $"BSC_{key}Beds", beds.Select(b => b.FormKey)));

        Part part;
        if (room.Sites.SingleOrDefault(s => s.Part == number) is { } site)
        {
            var (control, marker) = sections.Write(section, cell, Origin, site.Boards, "BSC_GardenPart", list);
            foreach (var placed in beds) placed.EnableParent = PluginBuilder.Follow(marker);
            foreach (var piece in site.Works) plugin.Place(cell, "gardens:works", piece, Origin).EnableParent = PluginBuilder.Follow(marker, opposite: true);
            part = new(control, marker);
        }
        else part = new(sections.Write(section, door, castle, side, "BSC_GardenPart", list), null);

        foreach (var (placed, drawn) in beds.Zip(room.Beds.Where(b => b.Part == number)))
        {
            placed.VirtualMachineAdapter = Scripts.Attach("BSC_GardenBed", Scripts.Of("Gardens", gardens.FormKey), Scripts.Of("Part", part.Control), Scripts.Of("Height", FormerSoil));
            if (drawn.Moved) plugin.Fix(cell, placed, $"gardens:fixture:{drawn.Place.Key}");
            WriteSpots(drawn, placed);
        }
        return part;
    }

    /// The soils of a bed, which show with it. A plant is turned as its soil is: the wide ones across the bed, and never as the next one.
    void WriteSpots(Bed drawn, PlacedObject bed)
    {
        spots.Add(bed.FormKey);
        for (int spot = 0; spot < SpotCount; spot++)
        {
            var at = bed.Placement.Position + Geometry.Turned((spot - (SpotCount - 1) / 2f) * SpotStep, 0, bed.Placement.Rotation.Z) + new P3Float(0, 0, SpotHeight);
            var turn = new P3Float(0, 0, Geometry.Wrapped(bed.Placement.Rotation.Z + (90 + (spots.Count / (SpotCount + 1) + spot) % 2 * 180) * Geometry.Degree));
            var placed = plugin.Place(cell, $"gardens:{drawn.Place.Key}:soil:{spot}", soil, at, turn, SoilScale, persistent: true);
            placed.EnableParent = bed.EnableParent?.DeepCopy();
            placed.VirtualMachineAdapter = Scripts.Attach("BSC_GardenSoil", Scripts.Of("Bed", bed.FormKey));
            if (drawn.Moved) plugin.Fix(cell, placed, $"gardens:fixture:{drawn.Place.Key}:soil:{spot}");
            spots.Add(placed.FormKey);
        }
    }

    // ---- What the parts share

    void WriteStore(IReadOnlyList<Part> parts, FormKey gardener)
    {
        var chest = new GoodsFactory(plugin).Chest("HarvestStore", "Harvest Store", room.Store.Base, PluginBuilder.Bounds(-66, -47, 0, 61, 34, 62));
        var store = plugin.Place(cell, "gardens", room.Store, Origin, chest, persistent: true);
        store.VirtualMachineAdapter = Scripts.Attach("BSC_GardenStore", Scripts.Of("Gardens", gardens.FormKey));

        gardens.VirtualMachineAdapter = Scripts.Attach("BSC_Gardens",
            Scripts.Of("Parts", plugin.FormList("GardenParts", "BSC_GardenParts", parts.Select(p => p.Control))),
            Scripts.Of("Gardener", gardener), Scripts.Of("Store", store.FormKey));
    }

    void WritePlans(IReadOnlyList<Part> parts)
    {
        var plan = plugin.Activator("gardenplan", "BSC_GardenPlan", "Planting Plan", "Read", room.Plans[0].Place.Object);
        var menu = plugin.Message("BSC_GardenPlanMenu", "Every bed of this part of the gardens.", "Planting Plan", "Plant", "Clear", "Leave");
        foreach (var (part, place) in room.Plans)
            plugin.Place(cell, "gardens", place, Origin, plan, persistent: true).VirtualMachineAdapter = Scripts.Attach("BSC_GardenPlan",
                Scripts.Of("Part", parts[part - 1].Control), Scripts.Of("Menu", menu));
    }

    /// The night comes first, then the day here once there is something to tend. The only way goes through the private chambers and the garden.
    void SendGardener(Quest household)
    {
        var work = plugin.Place(cell, "gardens", room.Work, Origin, persistent: true);
        work.EditorID = "BSC_TerracedGardens_work";
        string[] way = ["PrivateChambers", Castle, Catalog.Terraces[0]];
        var day = plugin.Add(PackageFactory.Sandbox(plugin.Key("pack:TendTerraces"), "BSC_PackTendTerraces", PackageArea.Near(work.FormKey, 1500), Schedule.Between(8, 18),
            new(Sleep: false, Wander: true), [.. way.Select(s => plugin.WhenOwned("Section" + s))]));
        household.Aliases.Single(a => a.Name == "Gardener").PackageData.Insert(1, day.FormKey.ToLink<IPackageGetter>());
    }

    // ---- Light

    /// <summary>The clear light of a day under glass, the same everywhere: the lamps under the skylights and in front of the windows do the rest.</summary>
    static CellLighting Daylight(ICellLightingGetter like)
    {
        var light = like.DeepCopy();
        light.Inherits = 0;
        light.AmbientColor = Color.FromArgb(0, 153, 156, 151);
        light.DirectionalColor = Color.FromArgb(0, 0, 0, 0);
        var colors = light.AmbientColors;
        colors.DirectionalXPlus = colors.DirectionalYPlus = Color.FromArgb(0, 158, 161, 156);
        colors.DirectionalXMinus = colors.DirectionalYMinus = Color.FromArgb(0, 146, 149, 145);
        colors.DirectionalZPlus = Color.FromArgb(0, 118, 121, 117);
        colors.DirectionalZMinus = Color.FromArgb(0, 184, 187, 181);
        (light.FogNear, light.FogFar, light.FogPower, light.FogMax, light.FogClipDistance) = (1800, 8000, .8f, .45f, 0);
        (light.FogNearColor, light.FogFarColor) = (Color.FromArgb(0, 18, 21, 22), Color.FromArgb(0, 46, 54, 56));
        // Past the far end of the grotto: a lamp never goes out as one walks away from it.
        (light.LightFadeBegin, light.LightFadeEnd) = (6000, 7500);
        return light;
    }
}
