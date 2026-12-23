using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The Terraced Gardens: each part is sold and has its beds, its plan and its place in the harvest; each button of the menus plants what it says.</summary>
sealed class GardenChecks
{
    const string PartScript = "BSC_GardenPart", BedScript = "BSC_GardenBed", CropScript = "BSC_Crop";

    /// The scripts count the items of a part in arrays of this length.
    const int MostKinds = 32;

    /// A message box shows no more.
    const int MostButtons = 10;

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

    void Check()
    {
        var crops = CheckMenus();
        var parts = List(plugins, gardens.One("Parts"));
        if (!parts.ToHashSet().SetEquals(Placed(plugins, PartScript).Select(p => p.FormKey)) || parts.Distinct().Count() != parts.Count) report.Problem("the gardener does not go round every part of the gardens once");
        foreach (var part in parts) CheckPart(part, crops);

        int beds = parts.Sum(p => Beds(plugins, plugins.OnlyScript(p)).Count);
        if (beds != Placed(plugins, BedScript).Count()) report.Problem("a bed of the gardens belongs to no part, or to two");
        if (!HouseholdChecks.Staff(plugins).Contains(gardens.One("Gardener"))) report.Problem("nobody can be hired to tend the gardens");
        CheckStore();
        report.Note($"{beds} beds in {parts.Count} parts of the gardens, {crops.Count} crops");
    }

    // ---- What can grow

    HashSet<FormKey> CheckMenus()
    {
        var families = List(plugins, gardens.One("Families"));
        var menus = List(plugins, gardens.One("CropMenus"));
        CheckButtons(gardens.One("FamilyMenu"), families.Count);
        if (menus.Count != families.Count) report.Problem("a family of crops has no menu of its own");
        foreach (var (family, menu) in families.Zip(menus)) CheckButtons(menu, List(plugins, family).Count);

        var crops = families.SelectMany(f => List(plugins, f)).ToList();
        if (crops.Distinct().Count() != crops.Count) report.Problem("a crop is on two buttons");
        foreach (var crop in crops) CheckCrop(crop);
        foreach (var twice in crops.GroupBy(c => plugins.OnlyScript(c).One("Item")).Where(g => g.Count() > 1)) report.Problem($"two crops give {twice.Key}");
        return crops.ToHashSet();
    }

    /// One button each, then the one that leaves.
    void CheckButtons(FormKey menu, int choices)
    {
        var message = (IMessageGetter)plugins.Records[menu];
        if (message.MenuButtons.Count != choices + 1) report.Problem($"{message} does not have a button for each choice and one to leave");
        if (message.MenuButtons.Count > MostButtons) report.Problem($"{message} has more buttons than the game shows");
    }

    void CheckCrop(FormKey key)
    {
        var crop = plugins.OnlyScript(key);
        if (!plugins.Links.TryResolve<IItemGetter>(crop.One("Item"), out _)) report.Problem($"{plugins.Records[key]} gives nothing");
        if (crop.Number("Yield") < 1) report.Problem($"{plugins.Records[key]} has no yield");
        if (crop.Number("Size") <= 0) report.Problem($"{plugins.Records[key]} has no size");
        if (plugins.Records.GetValueOrDefault(crop.One("Plant")) is not IActivatorGetter plant || plant.Script("BSC_GardenPlant") == null) report.Problem($"{plugins.Records[key]}: its plant does not lead to its bed");
    }

    // ---- Where it grows

    void CheckPart(FormKey key, HashSet<FormKey> crops)
    {
        var part = plugins.OnlyScript(key);
        var beds = List(plugins, part.One("Beds"));
        if (beds.Count == 0 || beds.Count > MostKinds) report.Problem($"{part.Title()} has {beds.Count} beds");
        // A part that stands behind the door of another one has no boards of its own to hide its beds.
        bool building = part.Many("Doors").Count == 0;
        foreach (var bed in beds.Select(b => (IPlacedObjectGetter)plugins.Records[b]))
        {
            var script = bed.Script(BedScript);
            if (script?.One("Part") != key || script.One("Gardens") != hub.FormKey) report.Problem($"{bed} is not a bed of {part.Title()}");
            else if (!crops.Contains(script.One("FirstCrop"))) report.Problem($"{bed}: what grows there first is in no menu");
            var parent = bed.EnableParent;
            if (building ? parent?.Reference.FormKey != part.One("Shown") || parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent) : parent != null)
                report.Problem($"{bed} does not show when {part.Title()} is bought");
        }

        var plans = Placed(plugins, "BSC_GardenPlan").Where(p => p.Script("BSC_GardenPlan").One("Part") == key).ToList();
        if (plans.Count != 1 || plans[0].Script("BSC_GardenPlan").One("Gardens") != hub.FormKey) report.Problem($"{part.Title()} does not have one planting plan");
        else if (((IMessageGetter)plugins.Records[plans[0].Script("BSC_GardenPlan").One("Menu")]).MenuButtons.Count != 4) report.Problem($"{part.Title()}: the menu of its plan does not have 4 buttons");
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
