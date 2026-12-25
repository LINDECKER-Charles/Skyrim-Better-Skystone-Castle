using System.Text.RegularExpressions;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The pedestals of the collections, that the patches place: each stands whatever theme is on, once, in the one look that they all have.</summary>
/// <remarks>Each follows the marker of the walls of the hall, <see cref="Supports.MarkerName"/>. A save made while a theme dressed these walls holds the
/// pedestals as disabled: without their enable parent, nothing turns them on again and they are lost for that player. The marker itself comes on when the
/// save loads. The statics of the dresses that the themes had until 2026-12-22 keep their numbers, and nothing may place them. On a draft of the works, what
/// <c>tools/supports.ps1</c> is about to put right is only noted.</remarks>
static partial class SupportChecks
{
    /// <summary>The trophy pedestals of Hearthfire themselves: a patch that names them needs their master.</summary>
    static readonly FormKey[] Raw = [FormKey.Factory("00A8F0:HearthFires.esm"), FormKey.Factory("00A8F1:HearthFires.esm")];

    static readonly FormKey Long = FormKey.Factory(Supports.Long);

    /// <param name="draft">These plugins are a draft of the works, before <c>tools/supports.ps1</c>.</param>
    public static void Run(PluginSet plugins, bool draft, Report report)
    {
        Action<string> mend = draft ? report.Note : report.Problem;
        var marker = FormKey.Factory(Supports.Marker);
        var statics = plugins.Main.Statics.Select(s => (s.FormKey, Name: PedestalName().Match(s.EditorID ?? ""))).Where(s => s.Name.Success).ToDictionary(s => s.FormKey, s => s.Name.Groups[1].Value);
        foreach (var patch in plugins.Ours.Where(m => m != plugins.Main))
        {
            var placed = patch.EnumerateMajorRecords<IPlacedObjectGetter>().Where(p => p.FormKey.ModKey == patch.ModKey && !p.IsDeleted).ToList();
            foreach (var raw in placed.Where(p => Raw.Contains(p.Base.FormKey))) report.Problem($"{raw} is the pedestal of Hearthfire itself: place BSC_Pedestal01Bare or BSC_Pedestal02Bare");
            var standing = new List<IPlacedObjectGetter>();
            foreach (var pedestal in placed.Where(p => statics.ContainsKey(p.Base.FormKey)))
                if (statics[pedestal.Base.FormKey] is var dress and not "Bare") mend($"{pedestal} is a pedestal dressed for {dress}: run tools/supports.ps1");
                else
                {
                    standing.Add(pedestal);
                    if (ThemeContext.IsHidden(pedestal)) report.Problem($"{pedestal} is disabled, its piece would float");
                    if (pedestal.EnableParent is not { } parent || parent.Reference.FormKey != marker || parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent))
                        mend($"{pedestal} does not follow {Supports.MarkerName} [{marker}]: a save that holds it as disabled would hide it for ever. Run tools/supports.ps1");
                }
            if (standing.Count > 0 && (!plugins.Records.TryGetValue(marker, out var walls) || walls.EditorID != Supports.MarkerName))
                report.Problem($"{patch.ModKey}: its pedestals follow {marker}, which is not {Supports.MarkerName}");
            foreach (var (one, other) in OpenJoints(standing)) mend($"{one} and {other} stand side by side with a groove between their tops, and the piece in the middle stands over it: run tools/supports.ps1");
            foreach (var twins in standing.GroupBy(Spot).Where(g => g.Count() > 1)) report.Problem($"{twins.First()} stands {twins.Count()} times in one place");
        }
    }

    /// <summary>The markers that the pedestals of the patches still follow, of walls that this draft no longer has.</summary>
    public static IReadOnlySet<FormKey> Left(PluginSet plugins)
    {
        var pedestals = plugins.Main.Statics.Where(s => PedestalName().IsMatch(s.EditorID ?? "")).Select(s => s.FormKey).ToHashSet();
        return plugins.Ours.Where(m => m != plugins.Main).SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Where(p => pedestals.Contains(p.Base.FormKey) && p.EnableParent != null)
            .Select(p => p.EnableParent.Reference.FormKey).Where(m => m.ModKey == plugins.Main.ModKey && !plugins.Records.ContainsKey(m)).ToHashSet();
    }

    static IEnumerable<(IPlacedObjectGetter, IPlacedObjectGetter)> OpenJoints(IEnumerable<IPlacedObjectGetter> standing)
    {
        var all = standing.Where(p => p.Base.FormKey == Long).Select(p => (Placed: p, At: new Supports.Pedestal(p.Placement.Position.X, p.Placement.Position.Y, p.Placement.Position.Z, p.Placement.Rotation.Z, p.Scale ?? 1))).ToList();
        return all.SelectMany((a, i) => all.Skip(i + 1).Where(b => Supports.Joint.Pairs(a.At, b.At) && !Supports.Joint.Closed(a.At, b.At)).Select(b => (a.Placed, b.Placed)));
    }

    static (FormKey, float, float, float, float, float, float, float) Spot(IPlacedObjectGetter pedestal)
    {
        var (at, turn) = (pedestal.Placement.Position, pedestal.Placement.Rotation);
        return (pedestal.Base.FormKey, at.X, at.Y, at.Z, turn.X, turn.Y, turn.Z, pedestal.Scale ?? 1);
    }

    [GeneratedRegex(@"^BSC_Pedestal\d\d([A-Za-z]+)$")]
    private static partial Regex PedestalName();
}
