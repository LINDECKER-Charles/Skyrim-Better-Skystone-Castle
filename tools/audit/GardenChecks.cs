using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The Terraced Gardens: each part is sold and has its beds, its plan and its place in the harvest; each thing that can be planted gives the crop it comes from, and grows as a plant
/// of the game that gives it back.</summary>
sealed class GardenChecks
{
    const string PartScript = "BSC_GardenPart", BedScript = "BSC_GardenBed", CropScript = "BSC_Crop", BagScript = "BSC_GardenBag", SoilScript = "BSC_GardenSoil";

    /// Of the things that the plants of the greenhouses of Hearthfire give: it puts the real ones in the bag of the player.
    const string HiddenScript = "BYOHHiddenObjectScript";

    /// Spots of a bed, for the scripts.
    const int Spots = 3;

    /// The scripts hold the beds of a part, and what they give, in arrays of this length.
    const int MostBeds = 32;

    /// From the middle of a bed to where someone stands beside it, and between the floor of the one and of the other.
    const float Beside = 150, SameFloor = 45;

    readonly PluginSet plugins;
    readonly Report report;
    readonly IPlacedObjectGetter hub;
    readonly IScriptEntryGetter gardens;

    GardenChecks(PluginSet plugins, Report report, IPlacedObjectGetter hub) => (this.plugins, this.report, this.hub, gardens) = (plugins, report, hub, hub.Script("BSC_Gardens"));

    /// <param name="draft">The navigation meshes are written after these plugins: they are not looked at.</param>
    public static void Run(PluginSet plugins, bool draft, Report report)
    {
        var hubs = Placed(plugins, "BSC_Gardens").ToList();
        if (hubs.Count == 0)
        {
            if (Placed(plugins, PartScript).Any()) report.Problem("the parts of the gardens have nothing in common");
            return;
        }
        if (hubs.Count > 1) report.Problem("the gardens are there twice");
        var checks = new GardenChecks(plugins, report, hubs[0]);
        checks.Check();
        if (!draft) checks.CheckWays();
    }

    /// <summary>Beds of a section, shown once it is paid for. Empty for the other sections.</summary>
    public static IReadOnlySet<FormKey> Beds(PluginSet plugins, IScriptEntryGetter section) =>
        section.Name == PartScript ? List(plugins, section.One("Beds")).ToHashSet() : [];

    /// <summary>The same with the spots of these beds, which show with them.</summary>
    public static IReadOnlySet<FormKey> Shown(PluginSet plugins, IScriptEntryGetter section)
    {
        var beds = Beds(plugins, section);
        return beds.Count == 0 ? beds : beds.Concat(Placed(plugins, SoilScript).Where(s => beds.Contains(s.Script(SoilScript).One("Bed"))).Select(s => s.FormKey)).ToHashSet();
    }

    void Check()
    {
        int crops = CheckBag();
        var parts = List(plugins, gardens.One("Parts"));
        if (!parts.ToHashSet().SetEquals(Placed(plugins, PartScript).Select(p => p.FormKey)) || parts.Distinct().Count() != parts.Count) report.Problem("the gardener does not go round every part of the gardens once");
        foreach (var part in parts) CheckPart(part);

        int beds = parts.Sum(p => Beds(plugins, plugins.OnlyScript(p)).Count);
        if (beds != Placed(plugins, BedScript).Count()) report.Problem("a bed of the gardens belongs to no part, or to two");
        if (!HouseholdChecks.Staff(plugins).Contains(gardens.One("Gardener"))) report.Problem("nobody can be hired to tend the gardens");
        CheckSpots(parts.SelectMany(p => Beds(plugins, plugins.OnlyScript(p))).ToHashSet());
        CheckStore();
        report.Note($"{beds} beds in {parts.Count} parts of the gardens, {crops} crops");
    }

    // ---- What can grow

    /// <returns>Number of crops.</returns>
    int CheckBag()
    {
        var bags = Placed(plugins, BagScript).ToList();
        if (bags.Count != 1)
        {
            report.Problem($"{bags.Count} bags for what is planted in the gardens, not one");
            return 0;
        }
        if (bags[0].FormKey.ID != GardensWriter.BagId) report.Problem($"{bags[0]} is not where the beds look for the bag");
        if (!plugins.Links.TryResolve<IContainerGetter>(bags[0].Base.FormKey, out var kind)) report.Problem($"{bags[0]} is no container: nothing can be planted");
        else if (kind.Flags.HasFlag(Container.Flag.Respawns) || kind.Items is { Count: > 0 }) report.Problem($"{kind} does not only hold what the player puts there");
        if (ThemeContext.IsHidden(bags[0]) || bags[0].EnableParent != null) report.Problem($"{bags[0]} is not always there to be opened");

        var bag = bags[0].Script(BagScript);
        var (items, crops) = (List(plugins, bag.One("Items")), List(plugins, bag.One("Crops")));
        if (items.Count != crops.Count || items.Zip(crops).Any(p => CropOf(p.Second)?.One("Item") != p.First)) report.Problem("a crop of the gardens does not come from what is planted");
        if (!crops.ToHashSet().SetEquals(Placed(plugins, CropScript).Select(p => p.FormKey)) || crops.Distinct().Count() != crops.Count) report.Problem("a crop of the gardens cannot be planted, or in two ways");
        foreach (var twice in items.GroupBy(i => i).Where(g => g.Count() > 1)) report.Problem($"two crops give {twice.Key}");
        foreach (var crop in crops.Where(c => CropOf(c) != null)) CheckCrop(crop);
        var flora = List(plugins, LookedUp(GardensWriter.FloraId));
        if (flora.Count != items.Count) report.Problem($"{flora.Count} plants for {items.Count} things to plant in the gardens");
        foreach (var (item, plant) in items.Zip(flora)) CheckPlant(item, plant);
        CheckButtons(bag.One("BedMenu"), 3);
        return crops.Count;
    }

    IScriptEntryGetter CropOf(FormKey key) => (plugins.Records.GetValueOrDefault(key) as IPlacedObjectGetter)?.Script(CropScript);

    void CheckButtons(FormKey menu, int count)
    {
        var message = (IMessageGetter)plugins.Records[menu];
        if (message.MenuButtons.Count != count) report.Problem($"{message} does not have {count} buttons");
    }

    void CheckCrop(FormKey key)
    {
        var crop = plugins.OnlyScript(key);
        if (!plugins.Links.TryResolve<IItemGetter>(crop.One("Item"), out _)) report.Problem($"{plugins.Records[key]} gives nothing");
        if (crop.Number("Yield") < 1) report.Problem($"{plugins.Records[key]} has no yield");
        if (crop.Number("Size") <= 0) report.Problem($"{plugins.Records[key]} has no size");
        if (plugins.Records.GetValueOrDefault(crop.One("Plant")) is not IActivatorGetter plant || plant.Script("BSC_GardenPlant") == null) report.Problem($"{plugins.Records[key]}: the plant that an older save may hold does not lead to its bed");
    }

    FormKey LookedUp(uint id) => new(plugins.Main.ModKey, id);

    /// <summary>What the player picks is what was planted: the game gives it, no script of ours.</summary>
    void CheckPlant(FormKey item, FormKey key)
    {
        plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(key, out var plant);
        var given = plant switch { ITreeGetter tree => tree.Ingredient.FormKey, IFloraGetter flora => flora.Ingredient.FormKey, _ => FormKey.Null };
        if (given.IsNull) report.Problem($"{plant?.ToString() ?? key.ToString()} is no plant that can be picked: {item} cannot grow in the gardens");
        else if (given != item && !Hides(given, item)) report.Problem($"{plant} grows from {item} but gives {given}");
    }

    bool Hides(FormKey thing, FormKey item) => plugins.Links.TryResolve<IMiscItemGetter>(thing, out var hidden) && hidden.Script(HiddenScript) is { } script
        && new[] { script.One("itemToAddIngredient"), script.One("itemToAddPotion") }.Where(i => !i.IsNull).SequenceEqual([item]) && script.Number("ItemCount") >= 1;

    // ---- Where it grows

    /// <summary>The scripts find the spots of a bed right after it in one list.</summary>
    void CheckSpots(IReadOnlySet<FormKey> beds)
    {
        var list = List(plugins, LookedUp(GardensWriter.SpotsId));
        var groups = list.Chunk(Spots + 1).ToList();
        if (groups.Count != beds.Count || !groups.Select(g => g[0]).ToHashSet().SetEquals(beds)) report.Problem("the list of the spots does not hold each bed of the gardens once");
        var soils = groups.SelectMany(g => g.Skip(1)).ToList();
        if (soils.Count != beds.Count * Spots || soils.Distinct().Count() != soils.Count || soils.Count != Placed(plugins, SoilScript).Count()) report.Problem($"{soils.Distinct().Count()} spots listed for {beds.Count} beds of the gardens, {Spots} each");
        foreach (var group in groups)
        {
            var bed = plugins.Records.GetValueOrDefault(group[0]) as IPlacedObjectGetter;
            foreach (var soil in group.Skip(1).Select(s => plugins.Records.GetValueOrDefault(s) as IPlacedObjectGetter))
            {
                if (soil?.Script(SoilScript)?.One("Bed") != group[0]) report.Problem($"{soil} is not a spot of {bed}");
                else if (soil.EnableParent?.Reference.FormKey != bed?.EnableParent?.Reference.FormKey || soil.EnableParent?.Flags != bed?.EnableParent?.Flags) report.Problem($"{soil} does not show with its bed");
            }
        }
    }

    void CheckPart(FormKey key)
    {
        var part = plugins.OnlyScript(key);
        var beds = List(plugins, part.One("Beds"));
        if (beds.Count == 0 || beds.Count > MostBeds) report.Problem($"{part.Title()} has {beds.Count} beds");
        // A part that stands behind the door of another one has no boards of its own to hide its beds.
        bool building = part.Many("Doors").Count == 0;
        foreach (var bed in beds.Select(b => (IPlacedObjectGetter)plugins.Records[b]))
        {
            var script = bed.Script(BedScript);
            if (script?.One("Part") != key || script.One("Gardens") != hub.FormKey) report.Problem($"{bed} is not a bed of {part.Title()}");
            var parent = bed.EnableParent;
            if (building ? parent?.Reference.FormKey != part.One("Shown") || parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent) : parent != null)
                report.Problem($"{bed} does not show when {part.Title()} is bought");
        }

        var plans = Placed(plugins, "BSC_GardenPlan").Where(p => p.Script("BSC_GardenPlan").One("Part") == key).ToList();
        if (plans.Count != 1) report.Problem($"{part.Title()} does not have one planting plan");
        else CheckButtons(plans[0].Script("BSC_GardenPlan").One("Menu"), 3);
    }

    void CheckStore()
    {
        if (plugins.Records.GetValueOrDefault(gardens.One("Store")) is not IPlacedObjectGetter store || store.Script("BSC_GardenStore")?.One("Gardens") != hub.FormKey)
            report.Problem("the harvest of the gardens goes nowhere");
        else if (plugins.Links.TryResolve<IContainerGetter>(store.Base.FormKey, out var chest) && chest.Flags.HasFlag(Container.Flag.Respawns)) report.Problem($"{chest} would lose the harvest");
    }

    /// <summary>The gardener and the followers get to every bed. A mesh without islands does not say so: a floor that nobody can climb to has none at all.</summary>
    void CheckWays()
    {
        var cell = plugins.Main.EnumerateMajorRecords<ICellGetter>().Single(c => c.Persistent.Concat(c.Temporary).Any(r => r.FormKey == hub.FormKey));
        var floor = cell.NavigationMeshes.Where(m => m.Data != null).SelectMany(m => m.Data.Triangles.SelectMany(t =>
        {
            P3Float a = m.Data.Vertices[t.Vertices.X], b = m.Data.Vertices[t.Vertices.Y], c = m.Data.Vertices[t.Vertices.Z];
            return new[] { a, b, c, (a + b + c) / 3 };
        })).ToList();
        // tools/navmesh.ps1 -Check asks for a mesh in every room.
        if (floor.Count == 0) return;
        foreach (var place in Placed(plugins, BedScript).Concat(Placed(plugins, "BSC_GardenPlan")))
        {
            var at = place.Placement.Position;
            if (!floor.Any(p => MathF.Abs(p.Z - at.Z) < SameFloor && MathF.Sqrt((p.X - at.X) * (p.X - at.X) + (p.Y - at.Y) * (p.Y - at.Y)) < Beside)) report.Problem($"nobody can walk to {place}");
        }
    }

    static IEnumerable<IPlacedObjectGetter> Placed(PluginSet plugins, string script) => plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(p => p.Script(script) != null);

    static IReadOnlyList<FormKey> List(PluginSet plugins, FormKey key) => plugins.Records.GetValueOrDefault(key) is IFormListGetter list ? list.Items.Select(i => i.FormKey).ToList() : [];
}
