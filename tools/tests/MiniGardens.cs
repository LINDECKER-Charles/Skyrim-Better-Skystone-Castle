using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The smallest Terraced Gardens that pass every check: a part behind a door and a part under boards, one bed and one plan each, and a bag for two crops.</summary>
sealed class MiniGardens
{
    readonly PluginBuilder plugin;
    readonly Cell hall;
    readonly P3Float here;

    public PlacedObject Hub { get; }
    public PlacedObject Store { get; }
    public FormList Parts { get; }

    /// <summary>What is planted goes through it: its base, what grows, and from what.</summary>
    public PlacedObject Bag { get; }
    public Container BagKind { get; }
    public FormList Items { get; }
    public FormList Planted { get; }

    /// <summary>The two parts, their beds and their plans, in the same order.</summary>
    public IReadOnlyList<PlacedObject> Sections { get; }
    public IReadOnlyList<PlacedObject> Beds { get; }
    public IReadOnlyList<PlacedObject> Plans { get; }
    public IReadOnlyList<PlacedObject> Crops { get; }

    /// <param name="gardener">Contract of whoever tends the beds.</param>
    /// <param name="door">Door that leads to the first part.</param>
    /// <param name="items">What the two crops give.</param>
    public MiniGardens(PluginBuilder plugin, Cell hall, P3Float here, FormKey gardener, FormKey door, params FormKey[] items)
    {
        (this.plugin, this.hall, this.here) = (plugin, hall, here);
        Hub = plugin.PlaceHidden(hall, here, "ref:Gardens", "BSC_GardensRef");
        Crops = items.Select(AddCrop).ToList();
        Sections = new[] { AddSection(0), AddSection(1) };
        Beds = Sections.Select((section, i) => Place("garden:bed" + i, "BSC_GardenBed", Scripts.Of("Gardens", Hub.FormKey), Scripts.Of("Part", section.FormKey))).ToList();
        var shown = plugin.PlaceHidden(hall, here, "marker:Gardens1", "BSC_Gardens1Marker", true).FormKey;
        Beds[1].EnableParent = PluginBuilder.Follow(shown);
        AddBoards(1, shown);
        var shownFirst = plugin.PlaceHidden(hall, here, "marker:Gardens0", "BSC_Gardens0Marker", true).FormKey;
        AddBoards(0, shownFirst);
        Attach(0, shownFirst, Scripts.Of("Doors", new[] { door }));
        Attach(1, shown);

        var menu = plugin.Message("BSC_MiniPlanMenu", "Beds.", "Plan", "Plant", "Harvest", "Clear", "Leave");
        Plans = Sections.Select((section, i) => Place("garden:plan" + i, "BSC_GardenPlan", Scripts.Of("Gardens", Hub.FormKey), Scripts.Of("Part", section.FormKey), Scripts.Of("Menu", menu),
            Scripts.Of("NothingMessage", menu))).ToList();
        Store = Place("garden:store", "BSC_GardenStore", Scripts.Of("Gardens", Hub.FormKey));

        Parts = List("GardenParts", Sections.Select(s => s.FormKey));
        Hub.VirtualMachineAdapter = Scripts.Attach("BSC_Gardens", Scripts.Of("Parts", Parts.FormKey), Scripts.Of("Gardener", gardener), Scripts.Of("Store", Store.FormKey));

        BagKind = (Container)plugin.Written.Containers[new GoodsFactory(plugin).Chest("MiniBag", "Bed", "thing.nif", PluginBuilder.Bounds(-1, -1, -1, 1, 1, 1))];
        Bag = plugin.Place(hall, plugin.Fixed("ref:gardens:bag", GardensWriter.BagId), BagKind.FormKey, here, default, 1, "BSC_GardenBagRef", persistent: true);
        (Items, Planted) = (List("GardenItems", items), List("GardenCrops", Crops.Select(c => c.FormKey)));
        Bag.VirtualMachineAdapter = Scripts.Attach("BSC_GardenBag", [Scripts.Of("Items", Items.FormKey), Scripts.Of("Crops", Planted.FormKey), Scripts.Of("BedMenu", plugin.Message("BSC_MiniBedMenu", "Planted.", "Bed", "Replant", "Clear", "Leave")),
            .. new[] { "Planted", "SomeBack", "Refused", "Full", "Cleared" }.Select(m => Scripts.Of(m + "Message", menu))]);
    }

    FormList List(string name, IEnumerable<FormKey> items)
    {
        var key = plugin.FormList(name, "BSC_" + name, items);
        return (FormList)plugin.Written.FormLists[key];
    }

    PlacedObject Place(string key, string script, params ScriptProperty[] properties)
    {
        var activator = plugin.Activator(key, "BSC_" + key.Replace(":", ""), key, "Use", "thing.nif", PluginBuilder.Bounds(-1, -1, -1, 1, 1, 1));
        var placed = plugin.Place(hall, "ref:" + key, activator, here, default, persistent: true);
        placed.VirtualMachineAdapter = Scripts.Attach(script, properties);
        return placed;
    }

    PlacedObject AddCrop(FormKey item, int index)
    {
        var plant = plugin.Activator("garden:plant" + index, "BSC_MiniPlant" + index, "Plant", "Tend", "thing.nif", PluginBuilder.Bounds(-1, -1, -1, 1, 1, 1));
        ((Mutagen.Bethesda.Skyrim.Activator)plugin.Written.Activators[plant]).VirtualMachineAdapter = Scripts.Attach("BSC_GardenPlant");
        var crop = plugin.PlaceHidden(hall, here, "ref:Crop" + index, "BSC_MiniCrop" + index);
        crop.VirtualMachineAdapter = Scripts.Attach("BSC_Crop", Scripts.Of("Item", item), Scripts.Of("Yield", 2), Scripts.Of("Plant", plant), Scripts.Of("Size", 1f));
        return crop;
    }

    PlacedObject AddSection(int index) => plugin.PlaceHidden(hall, here, "ref:Gardens" + index, $"BSC_Gardens{index}Ref");

    void AddBoards(int index, FormKey shown)
    {
        var boards = Place("garden:boards" + index, "BSC_WorksOffer", Scripts.Of("Purchase", Sections[index].FormKey));
        boards.EnableParent = PluginBuilder.Follow(shown, opposite: true);
    }

    void Attach(int index, FormKey shown, params ScriptProperty[] more) => Sections[index].VirtualMachineAdapter = Scripts.Attach("BSC_GardenPart",
        [.. plugin.Priced("SectionGardens" + index, "Part " + index, 100, "Plant it?", "Build it", "Not now"), Scripts.Of("Shown", shown), Scripts.Of("Beds", List("Beds" + index, [Beds[index].FormKey]).FormKey), .. more]);
}
