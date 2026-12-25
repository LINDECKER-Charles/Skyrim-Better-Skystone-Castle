using System.Numerics;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Each unique item is shown in the section of its theme: the blade of the Nightingales with the Thieves Guild, never beside the banners of the war.</summary>
/// <remarks>The sections are those of the plan (<see cref="ArmoryPlan"/>).</remarks>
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
        foreach (string item in misplaced) report.Problem(item);
        report.Note($"  {shown.Count - misplaced.Count} of {shown.Count} unique items are in their section");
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
