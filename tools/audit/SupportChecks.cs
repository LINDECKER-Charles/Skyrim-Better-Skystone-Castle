using System.Text.RegularExpressions;
using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The pedestals of the collections, that the patches place. Whatever the walls of the Collection Hall wear, each piece of a collection has
/// one pedestal under it, neither none nor two.</summary>
/// <remarks>The works number the markers of the walls that the pedestals follow, and <c>tools/supports.ps1</c> gives the patches their copies after
/// them. So on a draft of the works, what it is about to put right is only noted: it would stop the works before the markers exist.</remarks>
static partial class SupportChecks
{
    const string Hall = "CollectionHall", BareMarker = "BSC_Shell_" + Hall, BareDress = "Bare";

    /// <summary>The trophy pedestals of Hearthfire, as the game has them: they clash with the hall.</summary>
    static readonly FormKey[] Raw = [FormKey.Factory("00A8F0:HearthFires.esm"), FormKey.Factory("00A8F1:HearthFires.esm")];

    sealed record Support(IPlacedObjectGetter Reference, string Size, string Dress);

    /// <param name="draft">These plugins are a draft of the works, before <c>tools/supports.ps1</c>.</param>
    public static void Run(PluginSet plugins, bool draft, Report report)
    {
        var statics = plugins.Main.Statics.Select(s => (s.FormKey, Name: PedestalName().Match(s.EditorID ?? ""))).Where(s => s.Name.Success).ToDictionary(s => s.FormKey, s => (Size: s.Name.Groups[1].Value, Dress: s.Name.Groups[2].Value));
        var markers = Markers(plugins);
        foreach (var patch in plugins.Ours.Where(m => m != plugins.Main))
        {
            var placed = patch.EnumerateMajorRecords<IPlacedObjectGetter>().Where(p => p.FormKey.ModKey == patch.ModKey && !p.IsDeleted).ToList();
            foreach (var raw in placed.Where(p => Raw.Contains(p.Base.FormKey))) report.Problem($"{raw} is a pedestal of Hearthfire as the game has it: place BSC_Pedestal01Bare or BSC_Pedestal02Bare");
            var supports = placed.Where(p => statics.ContainsKey(p.Base.FormKey)).Select(p => new Support(p, statics[p.Base.FormKey].Size, statics[p.Base.FormKey].Dress)).ToList();
            if (supports.Count > 0) Check(patch, supports, markers, report, draft ? report.Note : report.Problem);
        }
    }

    /// <summary>The markers that the pedestals of the patches still follow, of walls that this draft no longer has.</summary>
    public static IReadOnlySet<FormKey> Left(PluginSet plugins)
    {
        var pedestals = plugins.Main.Statics.Where(s => PedestalName().IsMatch(s.EditorID ?? "")).Select(s => s.FormKey).ToHashSet();
        return plugins.Ours.Where(m => m != plugins.Main).SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Where(p => pedestals.Contains(p.Base.FormKey) && p.EnableParent != null)
            .Select(p => p.EnableParent.Reference.FormKey).Where(m => m.ModKey == plugins.Main.ModKey && !plugins.Records.ContainsKey(m)).ToHashSet();
    }

    /// <summary>What shows the walls of the hall, by dress.</summary>
    static IReadOnlyDictionary<string, FormKey> Markers(PluginSet plugins)
    {
        var found = new Dictionary<string, FormKey>(StringComparer.Ordinal);
        foreach (var record in plugins.Records.Values.OfType<IPlacedObjectGetter>())
            if (record.EditorID == BareMarker) found[BareDress] = record.FormKey;
            else if (ThemeMarker().Match(record.EditorID ?? "") is { Success: true } theme) found[theme.Groups[1].Value] = record.FormKey;
        return found;
    }

    static void Check(ISkyrimModGetter patch, List<Support> supports, IReadOnlyDictionary<string, FormKey> markers, Report report, Action<string> mend)
    {
        var bare = supports.Where(s => s.Dress == BareDress).ToList();
        // Marble in every theme: nothing is missing, but the walls change around it. So are the patches between a run of the works and tools/supports.ps1.
        if (supports.All(s => s.Dress == BareDress && s.Reference.EnableParent == null))
        {
            if (markers.Keys.Any(d => d != BareDress)) mend($"{patch.ModKey}: its {bare.Count} pedestals keep their marble while the walls of the hall change: run tools/supports.ps1");
            else report.Note($"{patch.ModKey}: its {bare.Count} pedestals keep their marble, no theme dresses the hall");
            return;
        }

        foreach (var support in supports)
            if (!markers.TryGetValue(support.Dress, out var marker)) mend($"{support.Reference} is dressed for {support.Dress}, whose walls the hall does not have: run tools/supports.ps1");
            else if (support.Reference.EnableParent is not { } parent || parent.Reference.FormKey != marker || parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent) || ThemeContext.IsHidden(support.Reference))
                mend($"{support.Reference} does not show with the walls of {support.Dress}: run tools/supports.ps1");
        foreach (string dress in markers.Keys.Where(d => d != BareDress))
        {
            var copies = supports.Where(s => s.Dress == dress).ToLookup(Spot);
            foreach (var pedestal in bare)
                if (copies[Spot(pedestal)].Count() is var count and not 1)
                    mend($"{pedestal.Reference} has {count} copies for {dress}, not one: {(count == 0 ? "its piece would float" : "they would flicker")}. Run tools/supports.ps1");
        }
        var spots = bare.Select(Spot).ToHashSet();
        foreach (var stray in supports.Where(s => s.Dress != BareDress && !spots.Contains(Spot(s)))) report.Problem($"{stray.Reference} stands where no pedestal of the bare hall does");
    }

    static (string Size, float X, float Y, float Z, float TurnX, float TurnY, float TurnZ, float Scale) Spot(Support support)
    {
        var (at, turn) = (support.Reference.Placement.Position, support.Reference.Placement.Rotation);
        return (support.Size, at.X, at.Y, at.Z, turn.X, turn.Y, turn.Z, support.Reference.Scale ?? 1);
    }

    [GeneratedRegex(@"^BSC_Pedestal(\d\d)([A-Za-z]+)$")]
    private static partial Regex PedestalName();

    [GeneratedRegex("^BSC_ThemeShell_([A-Za-z]+)_" + Hall + "$")]
    private static partial Regex ThemeMarker();
}
