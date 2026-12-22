using System.Numerics;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The Skyshard maps of the observatory: the relief on the floor and the chart in the sky show the same picture. Every crystal of a
/// Skyshard patch stands over one of them, and the other holds its star at the same place of the picture, turned the same way. The map lights
/// the crystals of its Lights list only: they start hidden, and their stars follow them. The light of a hold is drawn for a whole map, and
/// lies exactly on it: it follows one of the two markers of the hold, whose script knows which Skyshards are its own.</summary>
sealed class SkyMapChecks
{
    /// Bases of the maps, in the main plugin, and how far above each a crystal may stand: over the hills on the relief, flat in the sky.
    static readonly IReadOnlyDictionary<string, float> Charts = new Dictionary<string, float> { ["BSC_SkyMapPlane"] = 240, ["BSC_SkyChart"] = 2 };

    /// XMarker: shows nothing, so it is no crystal wherever it stands.
    static readonly FormKey Marker = FormKey.Factory("00003B:Skyrim.esm");

    const string ZoneScript = "BSC_SkyZone", Lit = "_Lit";

    /// How far a crystal may sink into its map, and a light drawn for the whole map lie from it.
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
            if (lights.Count == 0) continue;
            checks.CheckPatch(mod, lights);
            checks.CheckZones(mod);
        }
    }

    void CheckPatch(ISkyrimModGetter mod, IReadOnlySet<FormKey> lights)
    {
        var placedLights = new HashSet<FormKey>();
        foreach (var cell in mod.EnumerateMajorRecords<ICellGetter>())
        {
            var maps = Maps(cell);
            var pictured = Placed(cell).Where(r => r.FormKey.ModKey == mod.ModKey && IsPictured(r)).ToList();
            placedLights.UnionWith(pictured.Where(r => lights.Contains(r.FormKey) && maps.Count > 0).Select(r => r.FormKey));
            if (maps.Count == 0) continue;
            CheckSizes(maps);

            var crystals = new List<Crystal>();
            foreach (var placed in pictured)
            {
                if (maps.Any(m => LiesOn(placed, m))) continue;
                if (Rest(placed, maps) is { } crystal) crystals.Add(crystal);
                else report.Problem($"{placed} does not stand on the picture of a Skyshard map");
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
            if (!StartsHidden(light))
                report.Problem($"{light} must be persistent, start hidden and follow nothing: only its Skyshard lights it");
        }
    }

    /// What belongs on the picture: everything that only shows, and the crystals that the player points at to travel. The stand is neither.
    bool IsPictured(IPlacedObjectGetter placed) =>
        placed.Base.FormKey != Marker && plugins.Links.TryResolve<IStaticGetter>(placed.Base.FormKey, out _) || SkyTravelChecks.IsJourney(plugins, placed);

    void CheckTwin(Crystal crystal, IPlacedObjectGetter map, IReadOnlyList<Crystal> crystals, IReadOnlySet<FormKey> lights)
    {
        var twin = crystals.Where(c => c.Map.FormKey == map.FormKey)
            .OrderBy(c => Vector2.Distance(c.Place, crystal.Place)).FirstOrDefault();
        if (twin == null || Vector2.Distance(twin.Place, crystal.Place) > SamePlace)
        {
            report.Problem($"{crystal.Placed} has no twin at its place on {map}: the two maps would not show the same Skyshards");
            return;
        }
        if (!SameTurn(Placing.TurnedFrom(crystal.Map, crystal.Placed), Placing.TurnedFrom(map, twin.Placed)))
            report.Problem($"{twin.Placed} is turned otherwise than its twin {crystal.Placed}");
        if (!lights.Contains(crystal.Placed.FormKey)) return;
        string hold = HoldOf(crystal.Placed.EditorID);
        foreach (var lit in new[] { crystal.Placed, twin.Placed }.Where(p => !ModelOf(p).EndsWith(hold))) report.Problem($"{lit} shows the model {ModelOf(lit)}, not that of {hold}");
        if (twin.Placed.EnableParent?.Reference.FormKey != crystal.Placed.FormKey || twin.Placed.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent))
            report.Problem($"{twin.Placed} does not follow {crystal.Placed}: it would not light up with its Skyshard");
    }

    /// The hold in the name of a light, BSC_&lt;TAG&gt;_Lit&lt;Hold&gt;&lt;number&gt;.
    static string HoldOf(string light) => (light ?? "").Split(Lit).Last().TrimEnd("0123456789".ToCharArray());

    /// Each hold has its own crystal and star, in its colour: their models end with its name.
    string ModelOf(IPlacedObjectGetter placed) =>
        plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(placed.Base.FormKey, out var shown) && shown is IModeledGetter { Model: { } model } ? Path.GetFileNameWithoutExtension(model.File.GivenPath) : "";

    /// <summary>The map that the crystal stands on: the nearest one whose picture holds it. Null when no map does.</summary>
    Crystal Rest(IPlacedObjectGetter placed, IReadOnlyList<IPlacedObjectGetter> maps)
    {
        Crystal nearest = null;
        float closest = float.MaxValue;
        foreach (var map in maps)
        {
            var chart = plugins.Links.Resolve<IStaticGetter>(map.Base.FormKey);
            var at = Placing.Into(map, Placing.ToVector(placed.Placement.Position)) / (map.Scale ?? 1);
            var bounds = chart.ObjectBounds;
            bool inside = at.X >= bounds.First.X && at.X <= bounds.Second.X && at.Y >= bounds.First.Y && at.Y <= bounds.Second.Y;
            if (!inside || at.Z < -Resting || at.Z > Charts[chart.EditorID] || Math.Abs(at.Z) >= closest) continue;
            (nearest, closest) = (new(placed, map, new Vector2(at.X, at.Y)), Math.Abs(at.Z));
        }
        return nearest;
    }

    /// <summary>A light drawn for the whole map, in the frame of its model.</summary>
    static bool LiesOn(IPlacedObjectGetter placed, IPlacedObjectGetter map) =>
        Placing.Into(map, Placing.ToVector(placed.Placement.Position)).Length() <= Resting && (placed.Scale ?? 1) == (map.Scale ?? 1)
        && SameTurn(Placing.TurnedFrom(map, placed), Matrix4x4.Identity);

    /// The same picture, whatever the size it is shown at: a place on one is the same place on the other.
    void CheckSizes(IReadOnlyList<IPlacedObjectGetter> maps)
    {
        static (int, int, int, int) Size(IObjectBoundsGetter b) => (b.First.X, b.First.Y, b.Second.X, b.Second.Y);
        if (maps.Select(m => Size(plugins.Links.Resolve<IStaticGetter>(m.Base.FormKey).ObjectBounds)).Distinct().Count() > 1)
            report.Problem($"the Skyshard maps {string.Join(" and ", maps)} do not show the same picture: their models differ in size");
    }

    // ---- The holds

    /// <summary>Every zone of the BSC_&lt;TAG&gt;_Zones list lights the outline of its hold on each map, and each Skyshard counts in one of them.</summary>
    void CheckZones(ISkyrimModGetter mod)
    {
        const string Known = "_Known";
        var lists = mod.FormLists.Where(l => l.EditorID != null).ToDictionary(l => l.EditorID);
        foreach (var (name, zones) in lists.Where(l => l.Key.EndsWith("_Zones")))
        {
            var lights = lists[name.Replace("_Zones", "_Lights")].Items.Select(i => plugins.Links.Resolve<IPlacedObjectGetter>(i.FormKey).EditorID ?? "").ToList();
            var counted = new int[lights.Count];
            foreach (var zone in zones.Items.Select(i => plugins.Links.Resolve<IPlacedObjectGetter>(i.FormKey)))
            {
                if (zone.Script(ZoneScript) is not { } script)
                {
                    report.Problem($"{zone} has no {ZoneScript}: its hold would never light up");
                    continue;
                }
                string hold = zone.EditorID?.Split(Known).Last();
                foreach (int member in script.Numbers("Members"))
                    if (member < 0 || member >= lights.Count) report.Problem($"{zone} counts Skyshard {member}, and {name.Replace("_Zones", "_Lights")} has {lights.Count}");
                    else
                    {
                        counted[member]++;
                        if (HoldOf(lights[member]) != hold) report.Problem($"{zone} counts {lights[member]}, of another hold");
                    }
                CheckMarker(mod, zone);
                if (plugins.Links.TryResolve<IPlacedObjectGetter>(script.One("WholeMarker"), out var whole)) CheckMarker(mod, whole);
                else report.Problem($"{zone} has no marker for a hold that is whole");
            }
            for (int i = 0; i < counted.Length; i++)
                if (counted[i] != 1) report.Problem($"{lights[i]} counts in {counted[i]} zones of {name}, not in one");
            report.Note($"  {name}: {zones.Items.Count} holds");
        }
    }

    void CheckMarker(ISkyrimModGetter mod, IPlacedObjectGetter marker)
    {
        if (!StartsHidden(marker)) report.Problem($"{marker} must be persistent, start hidden and follow nothing: only its Skyshards light it");
        var cell = mod.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => Placed(c).Any(r => r.FormKey == marker.FormKey));
        if (cell == null) return;
        var followers = Placed(cell).Where(r => r.EnableParent?.Reference.FormKey == marker.FormKey && !r.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)).ToList();
        foreach (var map in Maps(cell).Where(m => !followers.Any(f => LiesOn(f, m)))) report.Problem($"{marker} lights nothing on {map}");
    }

    static bool StartsHidden(IPlacedObjectGetter placed) =>
        (placed.MajorRecordFlagsRaw & (RecordChecks.PersistentFlag | Disabled)) == (RecordChecks.PersistentFlag | Disabled) && placed.EnableParent == null;

    /// <summary>The maps placed in the cell, by any of our plugins.</summary>
    List<IPlacedObjectGetter> Maps(ICellGetter cell) =>
        plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>().Where(c => c.FormKey == cell.FormKey)).SelectMany(Placed)
            .Where(r => plugins.Links.TryResolve<IStaticGetter>(r.Base.FormKey, out var shown) && Charts.ContainsKey(shown.EditorID ?? "")).ToList();

    static IEnumerable<IPlacedObjectGetter> Placed(ICellGetter cell) => cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>();

    static bool SameTurn(Matrix4x4 one, Matrix4x4 other)
    {
        var difference = one - other;
        return new[] { difference.M11, difference.M12, difference.M13, difference.M21, difference.M22, difference.M23, difference.M31, difference.M32, difference.M33 }
            .All(d => Math.Abs(d) <= TurnTolerance);
    }
}
