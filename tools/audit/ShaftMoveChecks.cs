using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The Deep Armory goes down around its shaft since 0.4.0: what the player left lying about in the room before may be on a floor that is gone, and one script lays it by the entrance.
/// What hangs on the racks stays there: it must know them all.</summary>
static class ShaftMoveChecks
{
    const int Persistent = 0x400, StartsDisabled = 0x800;
    static readonly FormKey Rack = FormKey.Factory("06A4A3:Skyrim.esm");

    public static void Run(PluginSet plugins, Report report)
    {
        if (plugins.Main.EnumerateMajorRecords<ICellGetter>().SingleOrDefault(c => c.EditorID == DisplayChecks.Furnished) is not { } room) return;
        var placed = room.Persistent.Concat(room.Temporary).OfType<IPlacedObjectGetter>().Where(p => !p.IsDeleted).ToDictionary(p => p.FormKey);
        var movers = placed.Values.Where(p => p.Script(ShaftMoveWriter.Script) != null).ToList();
        if (movers.Count != 1)
        {
            report.Problem($"{movers.Count} references carry {ShaftMoveWriter.Script}, not one: what lies about in the Deep Armory of an earlier version stays under its floors");
            return;
        }
        var (mover, script) = (movers[0], movers[0].Script(ShaftMoveWriter.Script));
        if (!plugins.Sources.LookedUpBy(ShaftMoveWriter.Script).Contains(mover.FormKey.ID)) report.Problem($"{mover} is not where {ShaftMoveWriter.Script} looks for it");
        if (!placed.TryGetValue(script.One("Chest"), out var place) || (place.MajorRecordFlagsRaw & Persistent) == 0) report.Problem($"{mover} has no place in its room to lay things");
        var known = plugins.Links.TryResolve<IFormListGetter>(script.One("Racks"), out var list) ? list.Items.Select(i => i.FormKey).ToHashSet() : [];
        foreach (var rack in placed.Values.Where(p => p.Base.FormKey == Rack && (p.MajorRecordFlagsRaw & StartsDisabled) == 0 && !known.Contains(p.FormKey))) report.Problem($"{mover} does not know the rack {rack}: it would take what hangs there");
    }
}
