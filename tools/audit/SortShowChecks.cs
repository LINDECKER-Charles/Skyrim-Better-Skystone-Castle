using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>What shows while the castle sorts: a marker where the script looks for it over each place that sorts, and goods that start hidden, that nobody can touch and that follow nothing else.</summary>
static class SortShowChecks
{
    const string Script = SortShowWriter.Script;
    const int Disabled = 0x800;

    /// <summary>What <c>BSC_SortShow</c> has room for: its steps before the same thing leaves again.</summary>
    const int Most = 10;

    /// <summary>Models that <c>tools/works</c> has read, and refused when something collides with them.</summary>
    const string Folder = @"BSC\Show\";

    public static void Run(PluginSet plugins, Report report)
    {
        var homes = plugins.Main.EnumerateMajorRecords<ICellGetter>().SelectMany(c => c.Persistent.Concat(c.Temporary).OfType<IPlacedObjectGetter>().Select(p => (Cell: c, Placed: p)))
            .ToDictionary(p => p.Placed.FormKey, p => p.Cell.FormKey);
        var placed = plugins.Records.Values.OfType<IPlacedObjectGetter>().ToList();
        var shown = new HashSet<FormKey>();
        int shows = 0;
        foreach (var place in SortShowWriter.Places)
        {
            var (function, id, name) = (place.Key, place.Id, place.Source);
            var source = placed.SingleOrDefault(p => p.EditorID == name);
            var marker = placed.SingleOrDefault(p => p.FormKey.ID == id);
            if (source == null && marker == null) continue;
            if (marker?.Script(Script) is not { } show) report.Problem($"{name} sorts, and {id:X6} is no {Script}: nothing shows (BSC_SortShow.{function})");
            else if (source == null || show.One("Source") != source.FormKey) report.Problem($"{marker} does not stand over {name}");
            else if (homes[marker.FormKey] != homes[source.FormKey]) report.Problem($"{marker} is not in the room of {name}: the player is never there to see it");
            else
            {
                shows++;
                CheckGoods(plugins, marker, show, homes, shown, report);
                CheckClosing(plugins, marker, new(plugins.Main.ModKey, SortShowWriter.ClosingId(place)), report);
            }
        }

        foreach (var stray in placed.Where(p => p.Script(Script) != null && SortShowWriter.Places.All(s => s.Id != p.FormKey.ID))) report.Problem($"{stray} is a {Script} that no script looks for");
        foreach (var stray in placed.Where(p => BaseOf(plugins, p)?.Model?.File.GivenPath.StartsWith(Folder, StringComparison.OrdinalIgnoreCase) == true && !shown.Contains(p.FormKey)))
            report.Problem($"{stray} is made for a show that does not have it");
        report.Note($"{shows} shows while the castle sorts, {shown.Count} goods");
    }

    /// <summary>The script finds the sound by its number, and says nothing when there is none.</summary>
    static void CheckClosing(PluginSet plugins, IPlacedObjectGetter marker, FormKey closing, Report report)
    {
        if (!plugins.Records.TryGetValue(closing, out var record) || record is not ISoundMarkerGetter sound) report.Problem($"{marker} ends in silence: {closing.ID:X6} is no sound");
        else if (!plugins.Links.TryResolve<ISoundDescriptorGetter>(sound.SoundDescriptor.FormKey, out var heard) || heard.SoundFiles.Count == 0) report.Problem($"{marker} ends in silence: {sound} has no file");
    }

    static void CheckGoods(PluginSet plugins, IPlacedObjectGetter marker, IScriptEntryGetter show, IReadOnlyDictionary<FormKey, FormKey> homes, HashSet<FormKey> shown, Report report)
    {
        var goods = show.Many("Goods");
        float reach = show.Number("Reach"), rise = show.Number("Rise");
        if (goods.Count is 0 or > Most) report.Problem($"{marker} has {goods.Count} goods: its script takes 1 to {Most}");
        if (show.Many("Noises").Count != goods.Count) report.Problem($"{marker} has {show.Many("Noises").Count} noises for {goods.Count} goods");
        if (reach is <= 0 or > 64 || rise is <= 0 or > 128) report.Problem($"{marker} sends its goods {reach} away and {rise} up: they would fly off");

        foreach (var key in goods)
        {
            if (!plugins.Records.TryGetValue(key, out var record) || record is not IPlacedObjectGetter good)
            {
                report.Problem($"{marker} shows {key}, which is not placed");
                continue;
            }
            if (!shown.Add(key)) report.Problem($"{good} is shown twice");
            if (homes[key] != homes[marker.FormKey]) report.Problem($"{good} is not in the room of {marker}");
            else if (Far(good.Placement.Position, marker.Placement.Position) > 64) report.Problem($"{good} starts far from {marker}");
            if ((good.MajorRecordFlagsRaw & Disabled) == 0) report.Problem($"{good} hangs in the air from the start: it must be initially disabled");
            if (good.EnableParent != null || plugins.Followers.Contains(key)) report.Problem($"{good} shows with something else: it belongs to {marker} alone");
            if (good.Placement.Rotation != default(P3Float)) report.Problem($"{good} does not start upright: it would swing round as it leaves");
            if (BaseOf(plugins, good) is not { } piece) report.Problem($"{good} is no activator: the game may not move it");
            else if (piece.Model?.File.GivenPath.StartsWith(Folder, StringComparison.OrdinalIgnoreCase) != true) report.Problem($"{good} may collide: only the models of {Folder} are known not to");
            else if (!string.IsNullOrEmpty(piece.Name?.String) || piece.VirtualMachineAdapter != null) report.Problem($"{good} can be used: a picture has neither a name nor a script");
        }
    }

    static IActivatorGetter BaseOf(PluginSet plugins, IPlacedObjectGetter placed) => plugins.Links.TryResolve<IActivatorGetter>(placed.Base.FormKey, out var piece) ? piece : null;

    static float Far(P3Float one, P3Float other) => (one - other).Magnitude;
}
