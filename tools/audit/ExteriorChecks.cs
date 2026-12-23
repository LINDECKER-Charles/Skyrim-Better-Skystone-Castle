using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>What our plugins do to the world outside: they add pieces to the castle, and leave the rest of it to the game and to the other
/// mods. A cell, a ground or a rock taken into a plugin of ours would undo what a mod loaded before did to it.</summary>
static class ExteriorChecks
{
    const int FullLod = 0x10000;
    const uint NavCut = 49;
    const float CellSize = 4096;

    static readonly FormKey World = FormKey.Factory("00003C:Skyrim.esm"), Persistent = FormKey.Factory("000D74:Skyrim.esm");

    /// The four cells the castle stands on, by their place in the grid.
    static readonly Dictionary<FormKey, P2Int> Castle = new()
    {
        [FormKey.Factory("009A8D:Skyrim.esm")] = new(-4, -7), [FormKey.Factory("009A8C:Skyrim.esm")] = new(-3, -7),
        [FormKey.Factory("009A6C:Skyrim.esm")] = new(-4, -6), [FormKey.Factory("009A6B:Skyrim.esm")] = new(-3, -6),
    };

    public static void Run(PluginSet plugins, Report report)
    {
        var zones = Layout.Zones();
        int pieces = 0, far = 0;
        foreach (var (mod, world) in plugins.Ours.SelectMany(m => m.Worldspaces.Select(w => (m, w))))
        {
            if (world.FormKey != World)
            {
                // The arrivals of the observatory: SkyTravelChecks judges them, and that the patch repeats the world as it was.
                if (mod == plugins.Main || world.EnumerateMajorRecords<IPlacedGetter>().Any(p => !IsArrival(p)))
                    report.Problem($"{world}: our plugins only add to the world of Skyrim, and a patch its arrivals to the others");
                continue;
            }
            foreach (var cell in world.EnumerateMajorRecords<ICellGetter>())
            {
                if (cell.FormKey != Persistent && !Castle.ContainsKey(cell.FormKey)) report.Problem($"{cell} is no cell of the castle: what stands there must be persistent");
                if (cell.Landscape != null) report.Problem($"{cell} carries the ground: it would undo what other mods did to it");
                if (cell.NavigationMeshes.Count > 0) report.Problem($"{cell} carries {cell.NavigationMeshes.Count} navigation mesh(es): boxes cut the ways outside");
                foreach (var placed in cell.Persistent.Concat(cell.Temporary))
                {
                    pieces++;
                    CheckPlace(plugins, zones, cell, placed, report);
                    if ((placed.MajorRecordFlagsRaw & FullLod) == 0) continue;
                    far++;
                    CheckFar(plugins, zones, placed, report);
                }
            }
        }
        report.Note($"{pieces} references outside, {far} drawn from afar");
    }

    static bool IsArrival(IPlacedGetter placed) => placed is IPlacedObjectGetter piece && piece.Base.FormKey == SkyTravelChecks.Heading;

    static void CheckPlace(PluginSet plugins, Zones zones, ICellGetter cell, IPlacedGetter placed, Report report)
    {
        bool isOurs = plugins.Ours.Any(m => m.ModKey == placed.FormKey.ModKey);
        if (!isOurs)
        {
            if (placed.FormKey.ModKey != plugins.Castle.ModKey) report.Problem($"{placed} belongs to {placed.FormKey.ModKey}: outside, only the castle's own references may change");
            return;
        }
        if (placed.Placement is not { } at) return;
        if (Castle.TryGetValue(cell.FormKey, out var grid) && GridOf(at.Position) != grid) report.Problem($"{placed} stands in the cell {GridOf(at.Position)}, not in {cell} that holds it");
        if (FormKeyStore.ThemeOf(placed.FormKey.ID) == 0) return;
        if (placed is IPlacedObjectGetter { Base.FormKey: var piece } && plugins.Main.Statics.TryGetValue(piece) is { ObjectBounds: null or { First: { X: 0, Y: 0, Z: 0 }, Second: { X: 0, Y: 0, Z: 0 } } } made)
            report.Problem($"{made} has no bounds, so nothing tells whether it is seen from afar: run tools/scenery.ps1 -Solids, then the works");
        if (zones[zones.Of(Exterior.World, at.Position)] is { Themed: false } zone) report.Problem($"{placed} is a piece of a theme in {zone.Key}, which no theme decorates");
        if (placed is IPlacedObjectGetter { CollisionLayer: NavCut, EnableParent: null }) report.Problem($"{placed} cuts the way even when its theme does not show");
    }

    static void CheckFar(PluginSet plugins, Zones zones, IPlacedGetter placed, Report report)
    {
        if ((placed.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0) report.Problem($"{placed} is drawn from afar but not persistent: the game would not know it from afar");
        if (placed is not IPlacedObjectGetter piece) return;
        if (plugins.Links.TryResolve<ILightGetter>(piece.Base.FormKey, out _)) report.Problem($"{placed} is a light drawn from afar");
        // A wall is seen from as far as its author wanted, and the spare one on its spot too (ThemeShellChecks).
        if (piece.FormKey.ModKey == plugins.Castle.ModKey || (piece.EnableParent is { } parent && plugins.Records.TryGetValue(parent.Reference.FormKey, out var marker) && ThemeStates.IsWall(marker.EditorID))) return;
        if (placed.Placement is not { } at) return;
        plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var item);
        string zone = zones.Of(Exterior.World, Exterior.MiddleOf(item, at.Position, at.Rotation, piece.Scale ?? 1));
        if (!zones[zone].Far) report.Problem($"{placed} is drawn from afar in {zone}, which nobody sees from there");
    }

    static P2Int GridOf(P3Float at) => new((int)MathF.Floor(at.X / CellSize), (int)MathF.Floor(at.Y / CellSize));
}
