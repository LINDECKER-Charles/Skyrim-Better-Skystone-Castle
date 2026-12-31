using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The crafting wing is rebuilt with new walls: what the player left lying about in the wing of 1.0 may be under one of them or over the void, and one script lays
/// it by the entrance of the sorting hall.</summary>
static class WingMoveChecks
{
    const int Persistent = 0x400;

    public static void Run(PluginSet plugins, Report report)
    {
        if (plugins.Main.EnumerateMajorRecords<ICellGetter>().SingleOrDefault(c => c.EditorID == Rooms.Crafting.Cell) is not { } room) return;
        var placed = room.Persistent.Concat(room.Temporary).OfType<IPlacedObjectGetter>().Where(p => !p.IsDeleted).ToDictionary(p => p.FormKey);
        var movers = placed.Values.Where(p => p.Script(WingMoveWriter.Script) != null).ToList();
        if (movers.Count != 1)
        {
            report.Problem($"{movers.Count} references carry {WingMoveWriter.Script}, not one: what lies about in the crafting wing of an earlier version stays under its walls");
            return;
        }
        var (mover, script) = (movers[0], movers[0].Script(WingMoveWriter.Script));
        if (!plugins.Sources.LookedUpBy(WingMoveWriter.Script).Contains(mover.FormKey.ID)) report.Problem($"{mover} is not where {WingMoveWriter.Script} looks for it");
        if (!placed.TryGetValue(script.One("Chest"), out var place) || (place.MajorRecordFlagsRaw & Persistent) == 0) report.Problem($"{mover} has no place in its room to lay things");
    }
}
