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
        Keepers(plugins, room, report);
    }

    /// <summary>Each keeper of a stall is a person of the room that the script looks up, so that it sends him back to his stall and not to the entrance.</summary>
    static void Keepers(PluginSet plugins, ICellGetter room, Report report)
    {
        var looked = plugins.Sources.LookedUpIn(WingMoveWriter.Script, "Keepers");
        var people = room.Persistent.OfType<IPlacedNpcGetter>().Where(p => !p.IsDeleted).ToList();
        foreach (var keeper in WingMoveWriter.Keepers)
            if (people.SingleOrDefault(p => p.EditorID == keeper) is not { } person) report.Problem($"{keeper} is no person kept in {room.EditorID}: {WingMoveWriter.Script} looks for the keepers of the stalls there");
            else if (!looked.Contains(person.FormKey.ID)) report.Problem($"{WingMoveWriter.Script} does not look up {keeper} ({person.FormKey.ID:X6}): the move sends him to the entrance, away from his stall");
        if (looked.Count != WingMoveWriter.Keepers.Count) report.Problem($"{WingMoveWriter.Script} looks up {looked.Count} keepers, not {WingMoveWriter.Keepers.Count}");
    }
}
