using System.Drawing;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The Terraced Gardens: a hall of two floors behind the garden of the castle, with a grotto at its end. It is bought in five parts, and
/// each one brings beds where the player chooses what grows.</summary>
sealed class GardensWriter
{
    public const string CellName = "BSC_TerracedGardens", Title = "Terraced Gardens";

    const string Castle = "Garden", Door = "terraces:door", Arrival = "terraces:arrival";

    /// Of the soil, over the origin of a bed.
    const float Soil = 41;

    /// Away from the origin of the cell, like the other rooms of this mod.
    static readonly P3Float Origin = new(8192, 8192, 0);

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

    /// <param name="Crop">What grows there when the part is bought.</param>
    public sealed record Bed(int Part, string Crop, Layout.Piece Place);

    /// <param name="Boards">Planks that carry the offer.</param>
    /// <param name="Works">Stone, timber and tools.</param>
    public sealed record Site(int Part, Layout.Piece[] Boards, Layout.Piece[] Works);

    /// <param name="Marker">Shown once the part is bought. Null for the first one.</param>
    sealed record Part(FormKey Control, FormKey? Marker);

    readonly PluginBuilder plugin;
    readonly Cell cell;
    readonly Room room;
    readonly PlacedObject gardens;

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
        var parts = Catalog.Terraces.Select((key, index) => WritePart(index + 1, key, bed, crops, sections, outside, rooms.CellOf(Castle), before.Position)).ToList();
        WriteStore(parts, gardener, crops);
        WritePlans(parts);
        SendGardener(household);
        Console.WriteLine($"{room.Beds.Length} beds in {parts.Count} parts and {crops.Count} crops in the Terraced Gardens");
        return parts.Select(p => p.Control).ToList();
    }

    // ---- Crops

    /// Each crop is a reference that the lists of the menus hold: what a save already knows of the gardens does not have to change for a new one.
    Dictionary<string, FormKey> WriteCrops() => GardenCrops.All.ToDictionary(c => c.Key, crop =>
    {
        var plant = plugin.Activator("gardenplant:" + crop.Key, "BSC_GardenPlant" + crop.Key, crop.Name, "Tend", FormKey.Factory(crop.Plant));
        ((Mutagen.Bethesda.Skyrim.Activator)plugin.Written.Activators[plant]).VirtualMachineAdapter = Scripts.Attach("BSC_GardenPlant");
        var placed = plugin.PlaceHidden(cell, Origin, "ref:Crop" + crop.Key, $"BSC_Crop{crop.Key}Ref");
        placed.VirtualMachineAdapter = Scripts.Attach("BSC_Crop", Scripts.Of("Item", FormKey.Factory(crop.Item)), Scripts.Of("Yield", crop.Yield), Scripts.Of("Plant", plant), Scripts.Of("Size", crop.Size));
        return placed.FormKey;
    });

    // ---- Parts

    Part WritePart(int number, string key, FormKey bed, IReadOnlyDictionary<string, FormKey> crops, SectionWriter sections, PlacedObject door, Cell castle, P3Float side)
    {
        var section = Catalog.Sections.Single(s => s.Key == key);
        var beds = room.Beds.Where(b => b.Part == number).Select(b => (b.Crop, Placed: plugin.Place(cell, "gardens", b.Place, Origin, bed, persistent: true))).ToList();
        var list = Scripts.Of("Beds", plugin.FormList("Beds" + key, $"BSC_{key}Beds", beds.Select(b => b.Placed.FormKey)));

        Part part;
        if (room.Sites.SingleOrDefault(s => s.Part == number) is { } site)
        {
            var (control, marker) = sections.Write(section, cell, Origin, site.Boards, "BSC_GardenPart", list);
            foreach (var (_, placed) in beds) placed.EnableParent = PluginBuilder.Follow(marker);
            foreach (var piece in site.Works) plugin.Place(cell, "gardens:works", piece, Origin).EnableParent = PluginBuilder.Follow(marker, opposite: true);
            part = new(control, marker);
        }
        else part = new(sections.Write(section, door, castle, side, "BSC_GardenPart", list), null);

        foreach (var (crop, placed) in beds)
            placed.VirtualMachineAdapter = Scripts.Attach("BSC_GardenBed", Scripts.Of("Gardens", gardens.FormKey), Scripts.Of("Part", part.Control), Scripts.Of("FirstCrop", crops[crop]), Scripts.Of("Height", Soil));
        return part;
    }

    // ---- What the parts share

    void WriteStore(IReadOnlyList<Part> parts, FormKey gardener, IReadOnlyDictionary<string, FormKey> crops)
    {
        var chest = new GoodsFactory(plugin).Chest("HarvestStore", "Harvest Store", room.Store.Base, PluginBuilder.Bounds(-66, -47, 0, 61, 34, 62));
        var store = plugin.Place(cell, "gardens", room.Store, Origin, chest, persistent: true);
        store.VirtualMachineAdapter = Scripts.Attach("BSC_GardenStore", Scripts.Of("Gardens", gardens.FormKey));

        const string question = "What should grow here?";
        gardens.VirtualMachineAdapter = Scripts.Attach("BSC_Gardens",
            Scripts.Of("Parts", plugin.FormList("GardenParts", "BSC_GardenParts", parts.Select(p => p.Control))),
            Scripts.Of("Gardener", gardener), Scripts.Of("Store", store.FormKey),
            Scripts.Of("FamilyMenu", plugin.Message("BSC_GardenFamilies", question, Title, [.. GardenCrops.Families.Select(f => f.Name), "Leave it"])),
            Scripts.Of("CropMenus", plugin.FormList("GardenMenus", "BSC_GardenMenus",
                GardenCrops.Families.Select(f => plugin.Message("BSC_GardenFamily" + f.Key, question, f.Name, [.. f.Crops.Select(c => c.Name), "Back"])).ToList())),
            Scripts.Of("Families", plugin.FormList("GardenFamilies", "BSC_GardenFamilyLists",
                GardenCrops.Families.Select(f => plugin.FormList("Garden" + f.Key, "BSC_GardenCrops" + f.Key, f.Crops.Select(c => crops[c.Key]))).ToList())));
    }

    void WritePlans(IReadOnlyList<Part> parts)
    {
        var plan = plugin.Activator("gardenplan", "BSC_GardenPlan", "Planting Plan", "Read", room.Plans[0].Place.Object);
        var menu = plugin.Message("BSC_GardenPlanMenu", "Every bed of this part of the gardens.", "Planting Plan", "Gather the harvest", "Plant the same crop everywhere", "Plant the first selection again", "Leave");
        var nothing = plugin.Message("BSC_GardenNothingRipe", "Nothing is ripe yet.");
        var planted = plugin.Message("BSC_GardenPlanted", "The beds are planted. The first harvest is for tomorrow.");
        foreach (var (part, place) in room.Plans)
            plugin.Place(cell, "gardens", place, Origin, plan, persistent: true).VirtualMachineAdapter = Scripts.Attach("BSC_GardenPlan",
                Scripts.Of("Gardens", gardens.FormKey), Scripts.Of("Part", parts[part - 1].Control), Scripts.Of("Menu", menu), Scripts.Of("NothingMessage", nothing), Scripts.Of("PlantedMessage", planted));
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
