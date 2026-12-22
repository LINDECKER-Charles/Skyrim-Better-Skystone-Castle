using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Show pieces of the Deep Armory: every place that stands empty until the player fills it has one, nothing of them can be taken, and all of them wait for the
/// option of the menu. The places are read from the room, never from what the writer was given.</summary>
static class ArmoryDemoChecks
{
    const string Script = "BSC_ArmoryDemo", Room = "BSC_DeepArmory", Markers = "BSC_ArmoryDemoMarkers", Racks = "BSC_ArmoryDemoRacks", Models = @"BSC\Demo\";
    const int StartsDisabled = 0x800, Persistent = 0x400;

    /// What the player activates on a weapon rack.
    static readonly FormKey RackHandle = FormKey.Factory("06A4A4:Skyrim.esm");

    /// A show piece stands where its rack or its shelf does.
    const float Near = 1;

    public static void Run(PluginSet plugins, Report report)
    {
        // A plugin without the room has nothing to fill.
        if (plugins.Main.EnumerateMajorRecords<ICellGetter>().SingleOrDefault(c => c.EditorID == Room) is not { } room) return;
        var quests = plugins.Main.Quests.Where(q => q.VirtualMachineAdapter?.Scripts.Any(s => s.Name == Script) == true).ToList();
        var lookedUp = plugins.Sources.LookedUpBy(Script);
        if (quests.Count != 1) report.Problem($"{quests.Count} quests carry {Script}, not one");
        foreach (var quest in quests.Where(q => !lookedUp.Contains(q.FormKey.ID))) report.Problem($"{quest} is not where {Script} looks for it");

        var placed = room.Persistent.Concat(room.Temporary).OfType<IPlacedObjectGetter>().ToDictionary(r => r.FormKey);
        var markers = ListOf(Markers);
        var racks = ListOf(Racks);
        var handles = placed.Values.Where(r => r.Base.FormKey == RackHandle).ToList();
        foreach (var marker in markers)
            if (!placed.TryGetValue(marker, out var found)) report.Problem($"{Markers} lists {marker}, which is not in {Room}");
            else if ((found.MajorRecordFlagsRaw & StartsDisabled) == 0 || (found.MajorRecordFlagsRaw & Persistent) == 0 || found.EnableParent != null)
                report.Problem($"{found}: a marker of {Script} starts disabled, stays loaded and follows nothing, or the room fills itself");
        if (markers.Count != racks.Count + 1) report.Problem($"{Markers} holds {markers.Count} markers for {racks.Count} racks: one more is needed, for everything else");
        if (markers.Distinct().Count() != markers.Count) report.Problem($"{Markers} lists a marker twice");
        if (!racks.Order(Comparer<FormKey>.Create((a, b) => a.ID.CompareTo(b.ID))).SequenceEqual(handles.Select(h => h.FormKey).Order(Comparer<FormKey>.Create((a, b) => a.ID.CompareTo(b.ID)))))
            report.Problem($"{Racks} lists {racks.Count} racks, but not exactly the {handles.Count} of {Room}");

        int own = 0;
        for (int i = 0; i < racks.Count && i + 1 < markers.Count; i++)
            if (placed.TryGetValue(racks[i], out var rack)) CheckPlace(rack, markers[i + 1]);
        // A kind of container either stands empty, and each has a show piece, or shows what it holds by its own model, and none has.
        foreach (var kind in placed.Values.Where(r => markers.Count > 0 && plugins.Links.TryResolve<IContainerGetter>(r.Base.FormKey, out _)).GroupBy(r => r.Base.FormKey))
            if (kind.Any(c => ShownAt(c, markers[0]) > 0))
                foreach (var shelf in kind) CheckPlace(shelf, markers[0]);
            else own += kind.Count();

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
        report.Note($"{shown} show pieces in the Deep Armory, {racks.Count} of them on racks; {own} containers show what they hold by themselves");

        IReadOnlyList<FormKey> ListOf(string name)
        {
            var list = plugins.Main.FormLists.SingleOrDefault(l => l.EditorID == name);
            if (list == null) report.Problem($"{Script}: the list {name} is missing");
            else if (!lookedUp.Contains(list.FormKey.ID)) report.Problem($"{list} is not where {Script} looks for it");
            return list?.Items.Select(i => i.FormKey).ToList() ?? [];
        }

        void CheckPlace(IPlacedObjectGetter place, FormKey marker)
        {
            int here = ShownAt(place, marker);
            if (here != 1) report.Problem($"{place} has {here} show pieces, not one");
        }

        int ShownAt(IPlacedObjectGetter place, FormKey marker) =>
            plugins.Followers[marker].Count(p => (p.Placement.Position - place.Placement.Position).Magnitude < Near);
    }

    static bool IsShow(IStaticGetter item) => item.Model?.File.GivenPath.Contains(Models, StringComparison.OrdinalIgnoreCase) == true;
}
