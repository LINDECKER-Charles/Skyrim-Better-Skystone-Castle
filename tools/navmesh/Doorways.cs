using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleNavmesh;

/// <param name="Arrival">Where someone who comes through the door stands, in its own cell.</param>
/// <param name="Other">The door on the other side.</param>
sealed record Doorway(FormKey Door, FormKey Cell, Vector3 Arrival, FormKey Other);

/// <summary>The load doors of a few plugins, the last one winning.</summary>
static class Doorways
{
    public static IReadOnlyDictionary<FormKey, Doorway> Read(IEnumerable<ISkyrimModGetter> mods)
    {
        var doors = new Dictionary<FormKey, (FormKey Cell, ITeleportDestinationGetter Target)>();
        foreach (var cell in mods.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()))
            foreach (var door in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().Where(r => r.TeleportDestination != null && !r.IsDeleted))
                doors[door.FormKey] = (cell.FormKey, door.TeleportDestination);

        // A door holds the place it sends to: where one arrives at a door is written in the door on the other side.
        return doors.Where(d => doors.ContainsKey(d.Value.Target.Door.FormKey)).Select(d =>
        {
            var (side, target) = (d.Value.Target.Door.FormKey, d.Value.Target.Position);
            return new Doorway(side, doors[side].Cell, new Vector3(target.X, target.Y, target.Z), d.Key);
        }).GroupBy(d => d.Door).ToDictionary(g => g.Key, g => g.Last());
    }
}
