using System.Text.RegularExpressions;
using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The pedestals of the collections, that the patches place: each stands whatever theme is on, once, in the one look that they all have.</summary>
/// <remarks>The statics of the dresses that the themes had until 2026-12-22 keep their numbers, and nothing may place them. On a draft of the works, what
/// <c>tools/supports.ps1</c> is about to put right is only noted.</remarks>
static partial class SupportChecks
{
    /// <summary>The trophy pedestals of Hearthfire themselves: a patch that names them needs their master.</summary>
    static readonly FormKey[] Raw = [FormKey.Factory("00A8F0:HearthFires.esm"), FormKey.Factory("00A8F1:HearthFires.esm")];

    /// <param name="draft">These plugins are a draft of the works, before <c>tools/supports.ps1</c>.</param>
    public static void Run(PluginSet plugins, bool draft, Report report)
    {
        Action<string> mend = draft ? report.Note : report.Problem;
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
                    if (pedestal.EnableParent != null || ThemeContext.IsHidden(pedestal)) mend($"{pedestal} does not always show, its piece would float: run tools/supports.ps1");
                }
            foreach (var twins in standing.GroupBy(Spot).Where(g => g.Count() > 1)) report.Problem($"{twins.First()} stands {twins.Count()} times in one place");
        }
    }

    static (FormKey, float, float, float, float, float, float, float) Spot(IPlacedObjectGetter pedestal)
    {
        var (at, turn) = (pedestal.Placement.Position, pedestal.Placement.Rotation);
        return (pedestal.Base.FormKey, at.X, at.Y, at.Z, turn.X, turn.Y, turn.Z, pedestal.Scale ?? 1);
    }

    [GeneratedRegex(@"^BSC_Pedestal\d\d([A-Za-z]+)$")]
    private static partial Regex PedestalName();
}
