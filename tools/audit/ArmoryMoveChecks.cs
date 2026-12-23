using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The Deep Armory was built again on two storeys: what a save holds in the racks, shelves and mannequins that are gone must reach the chest by the
/// door. The script only empties what its list names, so whatever starts out of sight has to be on it.</summary>
static class ArmoryMoveChecks
{
    const int StartsDisabled = 0x800, Persistent = 0x400;
    const float Near = 0.5f;

    static readonly HashSet<FormKey> Supports = new[] { "06A4A3", "0E49CA", "0E49C8", "0E49CC", "0E946E", "0D505B" }.Select(id => FormKey.Factory(id + ":Skyrim.esm")).ToHashSet();

    /// <summary>Holders of the earlier room: linked like the ones in use, but nobody meets them.</summary>
    public static IReadOnlySet<FormKey> Retired(ISkyrimModGetter mod) => ListOf(mod, ArmoryMoveWriter.RetiredName).ToHashSet();

    /// <summary>The retired holders, and the chest that takes what they held.</summary>
    public static IReadOnlySet<FormKey> Unseen(ISkyrimModGetter mod) =>
        Movers(mod).Select(m => Value(m, "Chest")).Concat(ListOf(mod, ArmoryMoveWriter.RetiredName)).ToHashSet();

    public static void Run(PluginSet plugins, Report report)
    {
        if (plugins.Main.EnumerateMajorRecords<ICellGetter>().SingleOrDefault(c => c.EditorID == DisplayChecks.Furnished) is not { } room) return;
        var movers = Movers(plugins.Main).ToList();
        if (movers.Count != 1)
        {
            report.Problem($"{movers.Count} references carry {ArmoryMoveWriter.Script}, not one: what a save holds in the former Deep Armory stays there");
            return;
        }
        var mover = movers[0];
        if (!plugins.Sources.LookedUpBy(ArmoryMoveWriter.Script).Contains(mover.FormKey.ID)) report.Problem($"{mover} is not where {ArmoryMoveWriter.Script} looks for it");

        var placed = room.Persistent.Concat(room.Temporary).Where(p => !p.IsDeleted).ToDictionary(p => p.FormKey);
        var retired = List("Retired", ArmoryMoveWriter.RetiredName);
        var kept = List("Kept", ArmoryMoveWriter.KeptName);
        foreach (var piece in retired)
            if (!placed.TryGetValue(piece, out var found)) report.Problem($"{ArmoryMoveWriter.RetiredName} lists {piece}, which is not in {DisplayChecks.Furnished}");
            else if (!Has(found, Persistent) || !Has(found, StartsDisabled)) report.Problem($"{found} is retired: it must start out of sight and stay loaded");
        foreach (var piece in placed.Values.Where(p => Has(p, StartsDisabled) && Holds(p) && !retired.Contains(p.FormKey) && p.FormKey != Value(mover, "Chest")))
            report.Problem($"{piece} starts out of sight but {ArmoryMoveWriter.RetiredName} does not list it: what the player left there is lost");

        if (!placed.TryGetValue(Value(mover, "Chest"), out var chest) || !Holds(chest) || !Has(chest, Persistent)) report.Problem($"{mover} has no chest to put things in");
        else if (retired.Contains(chest.FormKey)) report.Problem($"{chest} takes what the former room held, and is retired with it");

        if (kept.Count % 2 != 0) report.Problem($"{ArmoryMoveWriter.KeptName} holds {kept.Count} references, not pieces and markers two by two");
        foreach (var pair in kept.Chunk(2).Where(p => p.Length == 2))
            if (!placed.TryGetValue(pair[0], out var piece) || !placed.TryGetValue(pair[1], out var spot)) report.Problem($"{ArmoryMoveWriter.KeptName}: {pair[0]} or its marker {pair[1]} is not in the room");
            else if ((piece.Placement.Position - spot.Placement.Position).Magnitude > Near) report.Problem($"{piece} is not where its marker {pair[1]} would bring it back");
        foreach (var piece in placed.Values.Where(p => !Has(p, StartsDisabled) && Holds(p) && !HasOwnMarker(p) && !kept.Where((_, i) => i % 2 == 0).Contains(p.FormKey)))
            report.Problem($"{piece} has no marker in {ArmoryMoveWriter.KeptName}: a save may show it where the former room had it");
        report.Note($"{retired.Count} references of the former Deep Armory are emptied into one chest, {kept.Count / 2} are brought to their new place");

        IReadOnlyList<FormKey> List(string property, string name)
        {
            var list = plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == name);
            if (list == null || Value(mover, property) != list.FormKey) report.Problem($"{mover}: {property} is not {name}");
            return ListOf(plugins.Main, name);
        }

        // The chests of the unique items are new, and each one goes to the marker that it is linked to.
        bool HasOwnMarker(IPlacedGetter piece) => piece is IPlacedObjectGetter o && o.Script(UniqueChecks.VaultScript) != null && o.LinkedReferences.Any(l => placed.ContainsKey(l.Reference.FormKey));

        bool Holds(IPlacedGetter piece) => piece switch
        {
            IPlacedObjectGetter o => Supports.Contains(o.Base.FormKey) || plugins.Links.TryResolve<IContainerGetter>(o.Base.FormKey, out _),
            IPlacedNpcGetter n => n.Base.FormKey == DisplayWriter.Mannequin,
            _ => false,
        };
    }

    static bool Has(IPlacedGetter piece, int flag) => (piece.MajorRecordFlagsRaw & flag) != 0;

    static IReadOnlyList<FormKey> ListOf(ISkyrimModGetter mod, string name) => mod.FormLists.SingleOrDefault(l => l.EditorID == name)?.Items.Select(i => i.FormKey).ToList() ?? [];

    static IEnumerable<IPlacedObjectGetter> Movers(ISkyrimModGetter mod) =>
        mod.EnumerateMajorRecords<IPlacedObjectGetter>().Where(p => p.VirtualMachineAdapter?.Scripts.Any(s => s.Name == ArmoryMoveWriter.Script) == true);

    static FormKey Value(IPlacedObjectGetter mover, string property) =>
        mover.VirtualMachineAdapter.Scripts.Single(s => s.Name == ArmoryMoveWriter.Script).Properties.OfType<IScriptObjectPropertyGetter>().FirstOrDefault(p => p.Name == property)?.Object.FormKey ?? FormKey.Null;
}
