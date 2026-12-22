using System.Numerics;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The Skyshard maps of the observatory, one on the floor and one on the ceiling. Every crystal of a Skyshard patch rests on the
/// picture of a map, and each other map of the room holds its twin at the same place of the picture, turned the same way. The map lights the
/// crystals of its Lights list only: they start hidden, and their twins follow them.</summary>
sealed class SkyMapChecks
{
    /// Base of the maps, in the main plugin.
    const string MapPlane = "BSC_SkyMapPlane";

    /// How far a crystal may sink into its map, or rest above it.
    const float Resting = 2;

    /// How far, on the picture, a twin may stand from the place of its crystal.
    const float SamePlace = 2;

    /// Difference allowed between two turns, entry by entry of their matrices.
    const float TurnTolerance = 0.01f;

    const int Disabled = 0x800;

    readonly PluginSet plugins;
    readonly Report report;

    SkyMapChecks(PluginSet plugins, Report report)
    {
        this.plugins = plugins;
        this.report = report;
    }

    sealed record Crystal(IPlacedObjectGetter Placed, IPlacedObjectGetter Map, Vector2 Place);

    public static void Run(PluginSet plugins, Report report)
    {
        var checks = new SkyMapChecks(plugins, report);
        foreach (var mod in plugins.Ours)
        {
            var lights = mod.FormLists.Where(l => l.EditorID?.EndsWith("_Lights") == true).SelectMany(l => l.Items.Select(i => i.FormKey)).ToHashSet();
            if (lights.Count > 0) checks.CheckPatch(mod, lights);
        }
    }

    void CheckPatch(ISkyrimModGetter mod, IReadOnlySet<FormKey> lights)
    {
        var placedLights = new HashSet<FormKey>();
        foreach (var cell in mod.EnumerateMajorRecords<ICellGetter>())
        {
            var maps = Maps(cell);
            var statics = Placed(cell).Where(r => r.FormKey.ModKey == mod.ModKey && plugins.Links.TryResolve<IStaticGetter>(r.Base.FormKey, out _)).ToList();
            placedLights.UnionWith(statics.Where(r => lights.Contains(r.FormKey) && maps.Count > 0).Select(r => r.FormKey));
            if (maps.Count == 0) continue;

            var crystals = new List<Crystal>();
            foreach (var placed in statics)
            {
                if (Rest(placed, maps) is { } crystal) crystals.Add(crystal);
                else report.Problem($"{placed} does not rest on the picture of a Skyshard map");
            }
            foreach (var crystal in crystals)
                foreach (var other in maps.Where(m => m.FormKey != crystal.Map.FormKey))
                    CheckTwin(crystal, other, crystals, lights);
            report.Note($"  {cell.EditorID}: {crystals.Count} crystals on {maps.Count} maps");
        }

        foreach (var key in lights)
        {
            if (!plugins.Links.TryResolve<IPlacedObjectGetter>(key, out var light)) continue;
            if (!placedLights.Contains(key)) report.Problem($"{light} is not on a Skyshard map");
            if ((light.MajorRecordFlagsRaw & (RecordChecks.PersistentFlag | Disabled)) != (RecordChecks.PersistentFlag | Disabled) || light.EnableParent != null)
                report.Problem($"{light} must be persistent, start hidden and follow nothing: only its Skyshard lights it");
        }
    }

    void CheckTwin(Crystal crystal, IPlacedObjectGetter map, IReadOnlyList<Crystal> crystals, IReadOnlySet<FormKey> lights)
    {
        var twin = crystals.Where(c => c.Map.FormKey == map.FormKey && c.Placed.Base.FormKey == crystal.Placed.Base.FormKey)
            .OrderBy(c => Vector2.Distance(c.Place, crystal.Place)).FirstOrDefault();
        if (twin == null || Vector2.Distance(twin.Place, crystal.Place) > SamePlace)
        {
            report.Problem($"{crystal.Placed} has no twin at its place on {map}: the two maps would not show the same Skyshards");
            return;
        }
        if (!SameTurn(Placing.TurnedFrom(crystal.Map, crystal.Placed), Placing.TurnedFrom(map, twin.Placed)))
            report.Problem($"{twin.Placed} is turned otherwise than its twin {crystal.Placed}");
        if (lights.Contains(crystal.Placed.FormKey)
            && (twin.Placed.EnableParent?.Reference.FormKey != crystal.Placed.FormKey || twin.Placed.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)))
            report.Problem($"{twin.Placed} does not follow {crystal.Placed}: it would not light up with its Skyshard");
    }

    /// <summary>The map whose picture holds the whole crystal, and the middle of the crystal on it. Null when no map does.</summary>
    Crystal Rest(IPlacedObjectGetter placed, IReadOnlyList<IPlacedObjectGetter> maps)
    {
        var corners = Placing.Corners(plugins.Links, placed);
        if (corners.Count == 0) corners = [Placing.ToVector(placed.Placement.Position)];
        foreach (var map in maps)
        {
            var bounds = plugins.Links.Resolve<IStaticGetter>(map.Base.FormKey).ObjectBounds;
            float scale = map.Scale ?? 1;
            var local = corners.Select(c => Placing.Into(map, c)).ToList();
            bool inside = local.All(p => p.X >= bounds.First.X * scale && p.X <= bounds.Second.X * scale && p.Y >= bounds.First.Y * scale && p.Y <= bounds.Second.Y * scale);
            float foot = local.Min(p => p.Z);
            if (inside && Math.Abs(foot) <= Resting)
                return new(placed, map, new Vector2(local.Average(p => p.X), local.Average(p => p.Y)));
        }
        return null;
    }

    /// <summary>The maps placed in the cell, by any of our plugins.</summary>
    List<IPlacedObjectGetter> Maps(ICellGetter cell) =>
        plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>().Where(c => c.FormKey == cell.FormKey)).SelectMany(Placed)
            .Where(r => plugins.Links.TryResolve<IStaticGetter>(r.Base.FormKey, out var shown) && shown.EditorID == MapPlane).ToList();

    static IEnumerable<IPlacedObjectGetter> Placed(ICellGetter cell) => cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>();

    static bool SameTurn(Matrix4x4 one, Matrix4x4 other)
    {
        var difference = one - other;
        return new[] { difference.M11, difference.M12, difference.M13, difference.M21, difference.M22, difference.M23, difference.M31, difference.M32, difference.M33 }
            .All(d => Math.Abs(d) <= TurnTolerance);
    }
}
