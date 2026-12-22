using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>Journeys of the Skyshard Arcanaeum. What the player points at on the map takes them to a marker out in the world, and one star, hidden
/// until then, waits there to bring them back. A crystal leads to the place of its own Skyshard, on a landing of the patch.</summary>
sealed class SkyTravelChecks
{
    const string Script = "BSC_SkyTravel", ShardScript = "BSC_ShardTravel", ReturnScript = "BSC_SkyReturn", MapScript = "BSC_SkyshardMap";
    const int Disabled = 0x800;

    /// XMarkerHeading, a place and the way to look. A map marker is none: it hangs over the middle of a town, and only the map follows its link to the
    /// place where travelers arrive.
    public static readonly FormKey Heading = FormKey.Factory("000034:Skyrim.esm");

    /// How far from its Skyshard, on the ground and in height, the player lands: further, and they would have to look for it.
    const float Furthest = 400, Highest = 160;

    /// Nearer, and they could land inside it.
    const float Nearest = 75;

    /// How far from the Skyshard, in degrees, the player may look on arrival: it stays in view. Some turn aside to leave room for the star.
    const float Aside = 35;

    readonly PluginSet plugins;
    readonly Report report;

    SkyTravelChecks(PluginSet plugins, Report report)
    {
        this.plugins = plugins;
        this.report = report;
    }

    public static void Run(PluginSet plugins, Report report)
    {
        var checks = new SkyTravelChecks(plugins, report);
        var journeys = plugins.Ours.SelectMany(m => m.Activators).Select(a => (Activator: a, Script: Journey(plugins, a))).Where(j => j.Script != null).ToList();
        foreach (var (activator, script) in journeys) checks.CheckJourney(activator, script);
        foreach (var star in journeys.Select(j => checks.Reference(j.Script.One("WayBack"))).Where(s => s != null).DistinctBy(s => s.FormKey)) checks.CheckStar(star);
        report.Note($"  {journeys.Count} journeys, one star to come back");
        foreach (var mod in plugins.Ours)
        {
            checks.CheckShards(mod);
            checks.CheckWorlds(mod);
        }
    }

    /// <summary>The script of an activator that takes the player away. Null when it does not.</summary>
    public static IScriptEntryGetter Journey(PluginSet plugins, IActivatorGetter activator) =>
        activator.VirtualMachineAdapter?.Scripts.FirstOrDefault(s => plugins.Sources.Extends(s.Name, Script));

    /// <summary>True for a reference that the player points at to travel.</summary>
    public static bool IsJourney(PluginSet plugins, IPlacedObjectGetter placed) =>
        plugins.Links.TryResolve<IActivatorGetter>(placed.Base.FormKey, out var activator) && Journey(plugins, activator) != null;

    /// <summary>True for a reference that leads to the place of a Skyshard.</summary>
    public static bool IsShard(PluginSet plugins, IPlacedObjectGetter placed) =>
        plugins.Links.TryResolve<IActivatorGetter>(placed.Base.FormKey, out var activator) && activator.Script(ShardScript) != null;

    void CheckJourney(IActivatorGetter activator, IScriptEntryGetter script)
    {
        foreach (string property in plugins.Sources.PropertiesOf(script.Name).Keys.Where(p => script.One(p).IsNull)) report.Problem($"{activator}: {script.Name} is not given its {property}");
        string name = activator.Name?.String;
        if (string.IsNullOrWhiteSpace(name)) report.Problem($"{activator} has no name: nothing tells where it leads");
        // Crystals stand close together: the question is the last chance to see that it is the wrong one.
        else if (plugins.Links.TryResolve<IMessageGetter>(script.One("ConfirmMessage"), out var question) && question.Description?.String?.Contains(name) != true)
            report.Problem($"{activator}: {question} does not say that the journey leads to {name}");
        if (Reference(script.One("Destination")) is { } destination)
        {
            if ((destination.MajorRecordFlagsRaw & Disabled) != 0) report.Problem($"{activator} leads to {destination}, which starts hidden");
            if (destination.Base.FormKey != Heading) report.Problem($"{activator} leads to {destination}, which is no arrival marker");
        }
    }

    void CheckStar(IPlacedObjectGetter star)
    {
        if ((star.MajorRecordFlagsRaw & (RecordChecks.PersistentFlag | Disabled)) != (RecordChecks.PersistentFlag | Disabled) || star.EnableParent != null)
            report.Problem($"{star} must be persistent, start hidden and follow nothing: it waits for the first journey");
        if (!plugins.Links.TryResolve<IActivatorGetter>(star.Base.FormKey, out var shown) || shown.Script(ReturnScript) == null) report.Problem($"{star} brings nobody back: its base has no {ReturnScript}");
        // The script asks BSC_Hall where to go: a property would keep, in a save, the place of an earlier version.
        if (ArcanaeumChecks.Entrance(plugins) == null) report.Problem($"{star} does not bring the player back to the arcanaeum: BSC_Hall finds no arrival marker in the Collection Hall");
    }

    // ---- The Skyshards

    void CheckShards(ISkyrimModGetter mod)
    {
        const string Shards = "_Shards", Lights = "_Lights";
        var lists = mod.FormLists.Where(l => l.EditorID != null).ToDictionary(l => l.EditorID);
        foreach (var (name, shards) in lists.Where(l => l.Key.EndsWith(Shards)))
        {
            if (!lists.TryGetValue(name.Replace(Shards, Lights), out var lights)) continue;
            var recorded = mod.EnumerateMajorRecords<IPlacedObjectGetter>().Select(r => r.Script(MapScript)).FirstOrDefault(s => s != null && s.One("Shards") == shards.FormKey)?.One("AbsorbedShards");
            var titles = new HashSet<string>();
            var landings = new HashSet<FormKey>();
            foreach (var (shard, light) in shards.Items.Zip(lights.Items))
            {
                if (Reference(light.FormKey) is not { } crystal || Reference(shard.FormKey) is not { } goal) continue;
                var script = plugins.Links.TryResolve<IActivatorGetter>(crystal.Base.FormKey, out var activator) ? activator.Script(ShardScript) : null;
                if (script == null)
                {
                    report.Problem($"{crystal} leads nowhere: its base has no {ShardScript}");
                    continue;
                }
                if (script.One("Shard") != shard.FormKey) report.Problem($"{crystal} asks whether {script.One("Shard")} is found, not {goal}");
                if (recorded is { } list && script.One("AbsorbedShards") != list) report.Problem($"{crystal} looks for its Skyshard in another list than the map");
                if (!titles.Add(activator.Name?.String ?? "")) report.Problem($"{crystal}: another Skyshard is called \"{activator.Name?.String}\" too");
                if (Reference(script.One("Destination")) is not { } landing) continue;
                if (!landings.Add(landing.FormKey)) report.Problem($"{crystal}: another Skyshard leads to {landing} too");
                CheckLanding(mod, landing, goal);
            }
        }
    }

    void CheckLanding(ISkyrimModGetter mod, IPlacedObjectGetter landing, IPlacedObjectGetter shard)
    {
        if (!mod.Worldspaces.Any(w => w.TopCell?.Persistent.Any(r => r.FormKey == landing.FormKey) == true))
            report.Problem($"{landing} is not in the persistent cell of a world of {mod.ModKey}: a landing is a marker of our own, out in the world");
        if ((landing.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0 || landing.EnableParent != null) report.Problem($"{landing} must be persistent and follow nothing");
        var way = Placing.ToVector(shard.Placement.Position) - Placing.ToVector(landing.Placement.Position);
        float away = new Vector2(way.X, way.Y).Length();
        if (away is < Nearest or > Furthest || MathF.Abs(way.Z) > Highest) report.Problem($"{landing} is {away:0} away from {shard} and {-way.Z:0} above it");
        // The game counts turns clockwise from the north.
        float turn = (landing.Placement.Rotation.Z - MathF.Atan2(way.X, way.Y)) * 180 / MathF.PI;
        if (MathF.Abs(MathF.IEEERemainder(turn, 360)) > Aside) report.Problem($"{landing} does not face {shard}");
    }

    /// The last plugin loaded decides what a world is like: a patch that only adds markers to it must repeat what those before it say.
    void CheckWorlds(ISkyrimModGetter mod)
    {
        if (mod == plugins.Main) return;
        var world = new Worldspace.TranslationMask(true) { TopCell = false, SubCells = false };
        var cell = new Cell.TranslationMask(true) { Persistent = false, Temporary = false, NavigationMeshes = false, Landscape = false };
        foreach (var copy in mod.Worldspaces.Where(w => w.FormKey.ModKey != mod.ModKey))
        {
            var known = plugins.Masters.Append(plugins.Main).SelectMany(m => m.Worldspaces).LastOrDefault(w => w.FormKey == copy.FormKey);
            if (known == null || !known.Equals(copy, world) || known.TopCell != null && copy.TopCell != null && !known.TopCell.Equals(copy.TopCell, cell))
                report.Problem($"{mod.ModKey} describes {copy} otherwise than the plugins before it: it would undo them");
        }
    }

    IPlacedObjectGetter Reference(FormKey key) => plugins.Links.TryResolve<IPlacedObjectGetter>(key, out var placed) ? placed : null;
}
