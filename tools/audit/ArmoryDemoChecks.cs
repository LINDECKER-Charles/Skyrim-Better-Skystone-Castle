using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>Show pieces of the Deep Armory: every place that stands empty until the player fills it has one, nothing of them can be taken, and all of them wait for the
/// option of the menu. The places are read from the room, never from what the writer was given.</summary>
static class ArmoryDemoChecks
{
    const string Script = "BSC_ArmoryDemo", Markers = "BSC_ArmoryDemoMarkers", Areas = "BSC_ArmoryDemoAreas", Models = @"BSC\Demo\";
    const int StartsDisabled = 0x800, Persistent = 0x400;

    /// <summary>Containers whose own model shows what they are for: they look full without a show piece. Any other one needs its own.</summary>
    public static readonly IReadOnlySet<string> LookFull = new HashSet<string>
    {
        "BSC_DeepAmmo", "BSC_DeepBooks", "BSC_DeepBows", "BSC_DeepClothing", "BSC_DeepEnchantedArmor", "BSC_DeepEnchantedClothing",
        "BSC_DeepEnchantedWeapons", "BSC_DeepGems", "BSC_DeepHeavyArmor", "BSC_DeepIngots", "BSC_DeepJewelry", "BSC_DeepLightArmor", "BSC_DeepMisc",
        "BSC_DeepOneHanded", "BSC_DeepShields", "BSC_DeepSoulGems", "BSC_DeepStaves", "BSC_DeepTools", "BSC_DeepTwoHanded",
    };

    /// <summary>What the player fills by hand: the handles of a rack, of the three parts of a plaque, of a large case and of a dagger case, then a mannequin. And the
    /// case that takes whatever is laid in it.</summary>
    public static readonly IReadOnlySet<FormKey> Handles = new[] { "06A4A4", "0E49CB", "0E49C9", "0E49CD", "0E946D", "0D5081" }.Select(Vanilla).ToHashSet();
    public static readonly FormKey Mannequin = Vanilla("089A85"), FlatCase = Vanilla("0C5892");

    /// A show piece stands where its rack or its shelf does. On a mannequin, it stands where its feet do.
    const float Near = 1;

    public static void Run(PluginSet plugins, Report report)
    {
        // A plugin without the room has nothing to fill.
        if (plugins.Main.EnumerateMajorRecords<ICellGetter>().SingleOrDefault(c => c.EditorID == DisplayChecks.Furnished) is not { } room) return;
        var quests = plugins.Main.Quests.Where(q => q.VirtualMachineAdapter?.Scripts.Any(s => s.Name == Script) == true).ToList();
        var lookedUp = plugins.Sources.LookedUpBy(Script);
        if (quests.Count != 1) report.Problem($"{quests.Count} quests carry {Script}, not one");
        foreach (var quest in quests.Where(q => !lookedUp.Contains(q.FormKey.ID))) report.Problem($"{quest} is not where {Script} looks for it");

        // What the earlier room held things in, and the chest that takes them, are no places to show anything.
        var unseen = ArmoryMoveChecks.Unseen(plugins.Main);
        var all = room.Persistent.Concat(room.Temporary).Where(p => !p.IsDeleted && !unseen.Contains(p.FormKey)).ToList();
        var objects = all.OfType<IPlacedObjectGetter>().ToDictionary(r => r.FormKey);
        // What the player fills by hand, and what the script asks whether it is in use.
        var filled = objects.Values.Where(r => Handles.Contains(r.Base.FormKey)).Select(r => (r.FormKey, At: r.Placement.Position))
            .Concat(all.OfType<IPlacedNpcGetter>().Where(p => p.Base.FormKey == Mannequin).Select(p => (p.FormKey, At: p.Placement.Position))).ToDictionary(p => p.FormKey, p => p.At);
        var markers = ListOf(Markers);
        var places = PlacesByArea();
        foreach (var marker in markers)
            if (!objects.TryGetValue(marker, out var found)) report.Problem($"{Markers} lists {marker}, which is not in {DisplayChecks.Furnished}");
            else if ((found.MajorRecordFlagsRaw & StartsDisabled) == 0 || (found.MajorRecordFlagsRaw & Persistent) == 0 || found.EnableParent != null)
                report.Problem($"{found}: a marker of {Script} starts disabled, stays loaded and follows nothing, or the room fills itself");
        if (!markers.Skip(1).ToHashSet().SetEquals(places.Select(p => p.Marker)) || markers.Count != places.Count + 1)
            report.Problem($"{Markers} holds {markers.Count} markers, not one for everything else then the {places.Count} of {Areas}");
        if (markers.Distinct().Count() != markers.Count) report.Problem($"{Markers} lists a marker twice");
        if (places.Count != filled.Count || !places.Select(p => p.Place).ToHashSet().SetEquals(filled.Keys))
            report.Problem($"{Areas} lists {places.Count} places, but not exactly the {filled.Count} racks and mannequins of {DisplayChecks.Furnished}");
        foreach (var (place, marker) in places)
            if (filled.TryGetValue(place, out var at)) CheckPlace(place.ToString(), at, marker);
        int own = 0;
        if (markers.Count > 0)
            foreach (var piece in objects.Values)
                if (piece.Base.FormKey == FlatCase) CheckPlace($"the flat case {piece}", piece.Placement.Position, markers[0]);
                else if (!plugins.Links.TryResolve<IContainerGetter>(piece.Base.FormKey, out var container)) continue;
                else if (LookFull.Contains(container.EditorID)) own++;
                else CheckPlace($"{container.EditorID} {piece}", piece.Placement.Position, markers[0]);

        int shown = 0;
        foreach (var piece in markers.Distinct().SelectMany(m => plugins.Followers[m]))
        {
            shown++;
            if (!plugins.Links.TryResolve<IStaticGetter>(piece.Base.FormKey, out var item)) report.Problem($"{piece} is a show piece, but {piece.Base.FormKey} is not scenery: the player could take or open it");
            else if (!IsShow(item)) report.Problem($"{piece} is a show piece on a model of the game, {item.Model?.File}: only ours are without collision");
            if (piece.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)) report.Problem($"{piece} is a show piece that shows while the option is off");
            if (piece.VirtualMachineAdapter?.Scripts.Count > 0) report.Problem($"{piece} is a show piece with a script");
        }
        foreach (var stray in plugins.Records.Values.OfType<IPlacedObjectGetter>())
            if (plugins.Links.TryResolve<IStaticGetter>(stray.Base.FormKey, out var item) && IsShow(item) && (stray.EnableParent == null || !markers.Contains(stray.EnableParent.Reference.FormKey)))
                report.Problem($"{stray} is a show piece that no marker of {Script} hides");
        report.Note($"{shown} show pieces in the Deep Armory, {places.Count} of them on racks and mannequins; {own} containers look full by themselves");

        IReadOnlyList<FormKey> ListOf(string name)
        {
            var list = plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == name);
            if (list == null) report.Problem($"{Script}: the list {name} is missing");
            else if (!lookedUp.Contains(list.FormKey.ID)) report.Problem($"{list} is not where {Script} looks for it");
            return list?.Items.Select(i => i.FormKey).ToList() ?? [];
        }

        // Each place, right before its marker.
        IReadOnlyList<(FormKey Place, FormKey Marker)> PlacesByArea() => ListOf(Areas).SelectMany(area =>
        {
            var items = plugins.Main.FormLists.SingleOrDefault(l => l.FormKey == area)?.Items.Select(i => i.FormKey).ToList() ?? [];
            if (items.Count == 0 || items.Count % 2 != 0) report.Problem($"{Areas}: {area} holds {items.Count} references, not places and markers two by two");
            return items.Chunk(2).Where(p => p.Length == 2).Select(p => (p[0], p[1]));
        }).ToList();

        void CheckPlace(string name, P3Float at, FormKey marker)
        {
            int here = plugins.Followers[marker].Count(p => (p.Placement.Position - at).Magnitude < Near);
            if (here != 1) report.Problem($"{name} has {here} show pieces, not one");
        }
    }

    static FormKey Vanilla(string id) => FormKey.Factory(id + ":Skyrim.esm");

    static bool IsShow(IStaticGetter item) => item.Model?.File.GivenPath.Contains(Models, StringComparison.OrdinalIgnoreCase) == true;
}
