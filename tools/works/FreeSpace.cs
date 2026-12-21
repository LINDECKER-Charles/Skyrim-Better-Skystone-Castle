using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>What stands in a cell, patches included, to put new objects where nothing is.</summary>
sealed class FreeSpace
{
    const float FlatHeight = 12;
    const float ShellSize = 400;

    readonly List<(string Name, Geometry.Footprint Area)> obstacles = new();

    /// <param name="patches">Plugins that add their own furniture to the cell.</param>
    public FreeSpace(ICellGetter cell, IEnumerable<ISkyrimModGetter> patches, ILinkCache cache)
    {
        var sources = patches.SelectMany(p => p.EnumerateMajorRecords<ICellGetter>()).Where(c => c.FormKey == cell.FormKey).Prepend(cell);
        foreach (var placed in sources.SelectMany(c => c.Persistent.Concat(c.Temporary)))
        {
            if (placed is IPlacedNpcGetter { Placement: not null } npc)
                obstacles.Add((npc.EditorID ?? npc.FormKey.ToString(), Geometry.Footprint.Around(npc.Placement.Position, 30, 120)));
            else if (placed is IPlacedObjectGetter piece && Geometry.FootprintOf(piece, cache) is { } area && !IsShell(area))
                obstacles.Add((cache.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var named) ? named.EditorID : piece.Base.FormKey.ToString(), area));
        }
    }

    /// Walls and floors: their bounds cover the room itself.
    static bool IsShell(Geometry.Footprint area) => MathF.Max(area.Max.X - area.Min.X, area.Max.Y - area.Min.Y) >= ShellSize;

    static bool IsFlat(Geometry.Footprint area) => area.Max.Z - area.Min.Z < FlatHeight;

    /// <summary>Names of the objects in the way. What lies flat, such as a rug, can be stood on.</summary>
    public IReadOnlyList<string> Hits(Geometry.Footprint area) => Names(area, o => !IsFlat(o));

    /// <summary>Same on top of a piece of furniture, where the smallest object counts.</summary>
    public IReadOnlyList<string> HitsOnTop(Geometry.Footprint area) => Names(area, o => o.Min.Z > area.Min.Z - FlatHeight);

    IReadOnlyList<string> Names(Geometry.Footprint area, Func<Geometry.Footprint, bool> counts) =>
        obstacles.Where(o => counts(o.Area) && o.Area.Overlaps(area)).Select(o => o.Name).Distinct().ToList();
}
