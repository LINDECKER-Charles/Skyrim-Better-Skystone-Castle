using System.Numerics;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Each unique item is shown in the section of its theme: the blade of the Nightingales with the Thieves Guild, never beside the banners of the war.</summary>
/// <remarks>The sections are those of the plan (<see cref="ArmoryPlan"/>). As long as its <c>built</c> is false the plugin holds the room of the strata, which was never made for that: the rule says
/// how many items it would refuse, and refuses none. It asks to be switched on as soon as there is none left, so that it cannot stay off by oversight.</remarks>
static class SectionChecks
{
    const string Room = "BSC_DeepArmory", PieceScript = "BSC_CollectionPiece";

    /// Where the layouts of the room are counted from.
    static readonly Vector3 Origin = new(8192, 8192, 0);

    public static void Run(PluginSet plugins, Report report) => Judge(ArmoryPlan.Read(), ShownIn(plugins, Uniques.Read()), report);

    /// <param name="shown">Nothing: a plugin without the collection.</param>
    public static void Judge(ArmoryPlan.Room plan, IReadOnlyList<ArmoryPlan.Shown> shown, Report report)
    {
        if (shown.Count == 0) return;
        var misplaced = ArmoryPlan.Misplaced(plan, shown);
        if (plan.Built)
        {
            foreach (string item in misplaced) report.Problem(item);
            report.Note($"  {shown.Count - misplaced.Count} of {shown.Count} unique items are in their section");
        }
        else if (misplaced.Count == 0) report.Problem("every unique item is in its section: the room is rebuilt, so \"built\" must be true in armoryplan.json");
        else report.Note($"  OFF: sections of the Deep Armory. The room is not rebuilt yet; the rule would refuse {misplaced.Count} of its {shown.Count} unique items (\"built\" in armoryplan.json)");
    }

    static IReadOnlyList<ArmoryPlan.Shown> ShownIn(PluginSet plugins, Uniques.Catalogue catalogue)
    {
        var items = catalogue.Items.SelectMany(i => i.Forms.Select(f => (Form: f, Item: i))).ToDictionary(p => p.Form, p => p.Item);
        return plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).Where(c => c.EditorID == Room).SelectMany(c => c.Persistent.Concat(c.Temporary)).OfType<IPlacedObjectGetter>()
            .Where(p => !p.IsDeleted && p.Placement != null).Select(p => (Placed: p, Item: ItemOf(p))).Where(p => p.Item != null)
            .Select(p => new ArmoryPlan.Shown(p.Item.Key, p.Item.Theme, new Vector3(p.Placed.Placement.Position.X, p.Placed.Placement.Position.Y, p.Placed.Placement.Position.Z) - Origin)).ToList();

        // A place names its item, or the list of the versions of it.
        Uniques.Item ItemOf(IPlacedObjectGetter placed) =>
            plugins.Links.TryResolve<IActivatorGetter>(placed.Base.FormKey, out var piece) && piece.Script(PieceScript) is { } script && script.One("Item") is var entry
                ? (plugins.Links.TryResolve<IFormListGetter>(entry, out var versions) ? versions.Items.Select(v => v.FormKey) : [entry]).Select(f => items.GetValueOrDefault(f)).FirstOrDefault(i => i != null) : null;
    }
}
