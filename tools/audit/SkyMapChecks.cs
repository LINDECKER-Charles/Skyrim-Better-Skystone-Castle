using System.Numerics;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>What stands on the map of the Skyshard Arcanaeum: the flag of each capital and, from a Skyshard patch, one crystal per Skyshard,
/// far enough from one another to be pointed at. The script of the map lights the crystals of its Lights list only: they start hidden, and
/// each has a dull twin that shows in its place until then. The bookcases of a hold follow its two markers, whose script knows which Skyshards
/// are its own, and the map shows its crystals in gold once it has them all.</summary>
sealed class SkyMapChecks
{
    const string ZoneScript = "BSC_SkyZone", MissingScript = "BSC_MissingShard", MapScript = "BSC_SkyshardMap", Lit = "_Lit", Known = "_Known";

    /// How far below the paper, and above it, the foot of a crystal or of a flag may be. The highest crest of the relief, at the scale of the map, is at 12.5.
    const float Under = 1, Above = 13;

    /// Between two crystals, and between a crystal and a flag, along the map: nearer, the player would point at the wrong one.
    const float BetweenShards = 7.5f, FromFlags = 6;

    /// Between a crystal and its twin.
    const float SamePlace = 0.01f;

    /// What the bounds of the golden crystals may differ from the crystals they stand around: they are whole numbers.
    const float Rounding = 1.01f;

    const int Disabled = 0x800;

    readonly PluginSet plugins;
    readonly Report report;
    readonly IReadOnlyList<IPlacedObjectGetter> hall;
    readonly IPlacedObjectGetter map;
    readonly IStaticGetter chart;

    SkyMapChecks(PluginSet plugins, Report report)
    {
        this.plugins = plugins;
        this.report = report;
        hall = ArcanaeumChecks.InRoom(plugins).OfType<IPlacedObjectGetter>().ToList();
        map = ArcanaeumChecks.Map(plugins);
        if (map != null) plugins.Links.TryResolve(map.Base.FormKey, out chart);
    }

    /// <param name="Place">Along the map, in units of the hall.</param>
    sealed record Standing(IPlacedObjectGetter Placed, Vector2 Place);

    public static void Run(PluginSet plugins, Report report)
    {
        var checks = new SkyMapChecks(plugins, report);
        var flags = checks.CheckFlags();
        foreach (var mod in plugins.Ours)
        {
            var lights = mod.FormLists.Where(l => l.EditorID?.EndsWith("_Lights") == true).SelectMany(l => l.Items.Select(i => i.FormKey)).ToHashSet();
            if (lights.Count == 0) continue;
            checks.CheckLights(mod, lights, flags);
            checks.CheckZones(mod);
            checks.CheckGolds(mod);
            checks.CheckNumbers(mod);
        }
    }

    // ---- What a save knows

    /// A save keeps the place of a reference that it knows, and what the script of the lectern found: a number of the arcanaeum that the Collection Hall held
    /// would bring its piece back there.
    void CheckNumbers(ISkyrimModGetter mod)
    {
        foreach (var placed in mod.EnumerateMajorRecords<IPlacedGetter>().Where(p => p.FormKey.ModKey == mod.ModKey && ShardMapWriter.WasInTheHall(p.FormKey.ID)))
            report.Problem($"{placed} has the number of a piece of the former arcanaeum: a save would put it back in the Collection Hall");
    }

    // ---- The map

    IReadOnlyList<Standing> CheckFlags()
    {
        var flags = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Where(r => SkyTravelChecks.IsJourney(plugins, r) && !SkyTravelChecks.IsShard(plugins, r))
            .GroupBy(r => r.FormKey).Select(g => g.Last()).ToList();
        foreach (var flag in flags.Where(f => ThemeContext.IsHidden(f) || f.EnableParent != null)) report.Problem($"{flag} must show from the start and follow nothing: the map is always lit");
        return Stand(flags);
    }

    void CheckLights(ISkyrimModGetter mod, IReadOnlySet<FormKey> lights, IReadOnlyList<Standing> flags)
    {
        var placed = lights.Select(k => plugins.Links.TryResolve<IPlacedObjectGetter>(k, out var light) ? light : null).Where(l => l != null).ToList();
        foreach (var light in placed.Where(l => !StartsHidden(l))) report.Problem($"{light} must be persistent, start hidden and follow nothing: only its Skyshard lights it");
        var standing = Stand(placed);
        for (int i = 0; i < standing.Count; i++)
        {
            foreach (var other in standing.Skip(i + 1)) CheckApart(standing[i], other, BetweenShards);
            foreach (var flag in flags) CheckApart(standing[i], flag, FromFlags);
        }

        var followers = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Where(r => r.EnableParent != null).ToLookup(r => r.EnableParent.Reference.FormKey);
        foreach (var light in placed) CheckMissing(light, followers[light.FormKey].ToList());
        foreach (var stray in mod.EnumerateMajorRecords<IPlacedObjectGetter>().Where(r => SkyTravelChecks.IsShard(plugins, r) && !lights.Contains(r.FormKey)
            || MissingOf(r) != null && (r.EnableParent == null || !lights.Contains(r.EnableParent.Reference.FormKey))))
            report.Problem($"{stray} stands for no Skyshard of the lists: nothing would light it, nor hide it");
        report.Note($"  {mod.ModKey}: {standing.Count} crystals on the map, {flags.Count} flags");
    }

    void CheckApart(Standing one, Standing other, float least)
    {
        float apart = Vector2.Distance(one.Place, other.Place);
        if (apart < least) report.Problem(FormattableString.Invariant($"{one.Placed} is {apart:0.0} away from {other.Placed} on the map, less than {least:0.0}: the player would point at the wrong one"));
    }

    /// <summary>Those that stand on the map. The others are reported.</summary>
    IReadOnlyList<Standing> Stand(IReadOnlyList<IPlacedObjectGetter> pieces)
    {
        var standing = new List<Standing>();
        var inHall = hall.Select(r => r.FormKey).ToHashSet();
        foreach (var piece in pieces)
            if (inHall.Contains(piece.FormKey) && PlaceOf(piece) is { } place) standing.Add(new(piece, place));
            else report.Problem($"{piece} does not stand on the map of the arcanaeum");
        return standing;
    }

    /// The map in its own frame, at the size it is shown at.
    Vector2? PlaceOf(IPlacedObjectGetter piece)
    {
        if (chart?.ObjectBounds is not { } bounds) return null;
        float scale = map.Scale ?? 1;
        var at = Placing.Into(map, Placing.ToVector(piece.Placement.Position));
        bool inside = at.X >= bounds.First.X * scale && at.X <= bounds.Second.X * scale && at.Y >= bounds.First.Y * scale && at.Y <= bounds.Second.Y * scale;
        return inside && at.Z is >= -Under and <= Above ? new Vector2(at.X, at.Y) : null;
    }

    // ---- The missing ones

    void CheckMissing(IPlacedObjectGetter light, IReadOnlyList<IPlacedObjectGetter> followers)
    {
        if (followers.Select(f => f.FormKey).Distinct().Count() != 1)
        {
            report.Problem($"{followers.Count} pieces follow {light}, not one: the place of a missing Skyshard");
            return;
        }
        var missing = followers[^1];
        if (!missing.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)) report.Problem($"{missing} would show with {light}, not until then");
        if ((missing.Placement.Position - light.Placement.Position).Magnitude > SamePlace || hall.All(r => r.FormKey != missing.FormKey)) report.Problem($"{missing} is not where {light} is");
        if (MissingOf(missing) is not { } script) report.Problem($"{missing} says nothing: its base has no {MissingScript}");
        else if (script.One("NotFoundMessage").IsNull) report.Problem($"{missing}: {MissingScript} is not given its NotFoundMessage");
        if (NameOf(missing) != NameOf(light)) report.Problem($"{missing} is named \"{NameOf(missing)}\", and its Skyshard \"{NameOf(light)}\"");
    }

    IScriptEntryGetter MissingOf(IPlacedObjectGetter placed) => plugins.Links.TryResolve<IActivatorGetter>(placed.Base.FormKey, out var shown) ? shown.Script(MissingScript) : null;

    string NameOf(IPlacedObjectGetter placed) => plugins.Links.TryResolve<IActivatorGetter>(placed.Base.FormKey, out var shown) ? shown.Name?.String : null;

    /// The hold in the name of a light, BSC_&lt;TAG&gt;_Lit&lt;Hold&gt;&lt;number&gt;.
    static string HoldOf(string light) => (light ?? "").Split(Lit).Last().TrimEnd("0123456789".ToCharArray());

    // ---- The holds

    /// <summary>Every zone of the BSC_&lt;TAG&gt;_Zones list shows something in the room, and each Skyshard counts in one of them.</summary>
    void CheckZones(ISkyrimModGetter mod)
    {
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
                CheckMarker(zone);
                if (plugins.Links.TryResolve<IPlacedObjectGetter>(script.One("WholeMarker"), out var whole)) CheckMarker(whole);
                else report.Problem($"{zone} has no marker for a hold that is whole");
            }
            for (int i = 0; i < counted.Length; i++)
                if (counted[i] != 1) report.Problem($"{lights[i]} counts in {counted[i]} zones of {name}, not in one");
            report.Note($"  {name}: {zones.Items.Count} holds");
        }
    }

    /// <summary>The BSC_&lt;TAG&gt;_Golds list, in the order of the zones: the script of the map takes one by its place in the other. No enable parent shows a hold in gold, only the script does.</summary>
    void CheckGolds(ISkyrimModGetter mod)
    {
        var lists = mod.FormLists.Where(l => l.EditorID != null).ToDictionary(l => l.EditorID);
        foreach (var (name, zones) in lists.Where(l => l.Key.EndsWith("_Zones")))
        {
            string named = name.Replace("_Zones", "_Golds");
            if (!lists.TryGetValue(named, out var golds))
            {
                report.Problem($"{mod.ModKey} has no {named}: a hold that is whole would never turn to gold");
                continue;
            }
            if (!plugins.Sources.OptionalLookups.Any(l => l.Script == MapScript && l.Record.ID == golds.FormKey.ID)) report.Problem($"{golds} is not where {MapScript} looks for it");
            if (golds.Items.Count != zones.Items.Count) report.Problem($"{name} has {zones.Items.Count} entries, {named} has {golds.Items.Count}");
            var lights = lists[name.Replace("_Zones", "_Lights")].Items.Select(i => plugins.Links.Resolve<IPlacedObjectGetter>(i.FormKey)).ToLookup(l => HoldOf(l.EditorID));
            foreach (var (zone, gold) in zones.Items.Zip(golds.Items, (z, g) => (plugins.Links.Resolve<IPlacedObjectGetter>(z.FormKey), plugins.Links.Resolve<IPlacedObjectGetter>(g.FormKey))))
                CheckGold(gold, zone.EditorID?.Split(Known).Last(), lights);
        }
    }

    void CheckGold(IPlacedObjectGetter gold, string hold, ILookup<string, IPlacedObjectGetter> lights)
    {
        if (gold.EditorID?.Split("_Gold").Last() != hold) report.Problem($"{gold} stands where the gold of {hold} is looked for");
        if (!StartsHidden(gold)) report.Problem($"{gold} must be persistent, start hidden and follow nothing: only the map shows it");
        if (!plugins.Links.TryResolve<IStaticGetter>(gold.Base.FormKey, out var shown) || shown.ObjectBounds is not { } bounds)
        {
            report.Problem($"{gold} shows no static: nothing else is sure not to come between the player and the crystals");
            return;
        }
        if (shown.Model?.File.GivenPath.Equals(ShardMapWriter.GoldModel(hold), StringComparison.OrdinalIgnoreCase) != true) report.Problem($"{gold} shows {shown.Model?.File.GivenPath}, not the crystals of {hold}");
        if ((gold.Scale ?? 1) != 1 || gold.Placement.Rotation != default || hall.All(r => r.FormKey != gold.FormKey)) report.Problem($"{gold} must stand in the arcanaeum as it was made: neither turned nor resized");
        var around = ShardMapWriter.GoldBoundsAround(lights[hold ?? ""].Select(l => l.Placement.Position - gold.Placement.Position));
        if (Off(around.First, bounds.First) || Off(around.Second, bounds.Second)) report.Problem($"{gold} is not around the crystals of {hold}: some would stay violet");

        static bool Off(P3Int16 one, P3Int16 other) => Math.Max(Math.Abs(one.X - other.X), Math.Max(Math.Abs(one.Y - other.Y), Math.Abs(one.Z - other.Z))) > Rounding;
    }

    void CheckMarker(IPlacedObjectGetter marker)
    {
        if (!StartsHidden(marker)) report.Problem($"{marker} must be persistent, start hidden and follow nothing: only its Skyshards light it");
        if (!hall.Any(r => r.EnableParent?.Reference.FormKey == marker.FormKey && !r.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)))
            report.Problem($"{marker} lights nothing in the arcanaeum");
    }

    static bool StartsHidden(IPlacedObjectGetter placed) =>
        (placed.MajorRecordFlagsRaw & (RecordChecks.PersistentFlag | Disabled)) == (RecordChecks.PersistentFlag | Disabled) && placed.EnableParent == null;
}
