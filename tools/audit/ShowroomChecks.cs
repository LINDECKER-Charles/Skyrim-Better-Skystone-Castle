using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>Rules 11 and 12: the showroom shows the catalogue of the active theme, one ledger per element on the stand of its rank, and the
/// lectern where the theme is chosen.</summary>
static class ShowroomChecks
{
    public const string Cell = "BSC_Showroom", StandScript = "BSC_ThemeStand", SelectorScript = "BSC_ThemeSelector";

    /// Two ledgers this close stand on one stand.
    const float SameSpot = 1;

    public static void Run(ThemeContext themes)
    {
        CheckSets(themes);
        CheckLedgers(themes);
        CheckSamples(themes);
        CheckSelector(themes);
        StandChecks.Run(themes);
    }

    static void CheckSets(ThemeContext themes)
    {
        foreach (var theme in themes.States.Themes)
            if (!themes.Plugins.Records.ContainsKey(theme.Showroom)) themes.Report.Problem($"the showroom set of theme {theme.Key} does not exist");
            else if (themes.StartsOn(theme.Showroom) != (theme.Number == 1))
                themes.Report.Problem($"the showroom set of theme {theme.Key} starts {(theme.Number == 1 ? "off" : "on")}: only the first theme's is on in a new game");
    }

    static void CheckLedgers(ThemeContext themes)
    {
        var report = themes.Report;
        var ledgers = themes.Carrying(StandScript).ToLookup(l => l.Script(StandScript).One("Element"));
        var spots = new Dictionary<int, List<IPlacedObjectGetter>>();
        foreach (var member in themes.Members)
        {
            var own = ledgers[member.Element.Reference].ToList();
            if (own.Count != 1)
            {
                report.Problem($"{member} has {own.Count} ledgers, not one");
                continue;
            }
            var ledger = own[0];
            if (ledger.EnableParent is not { } parent || parent.Reference.FormKey != member.Theme.Showroom || parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent))
                report.Problem($"the ledger {ledger} of {member} does not follow the showroom set of theme {member.Theme.Key}");
            string name = themes.Plugins.Links.TryResolve<IActivatorGetter>(ledger.Base.FormKey, out var book) ? book.Name?.String : null;
            if (name != member.Script.Title()) report.Problem($"the ledger {ledger} is named \"{name}\", not after {member}, \"{member.Script.Title()}\"");
            int rank = member.Theme.Elements.ToList().IndexOf(member.Element);
            (spots.TryGetValue(rank, out var list) ? list : spots[rank] = new()).Add(ledger);
        }

        // Stand i holds the ledger of element i of each theme: the ledgers of one rank share their spot, and no two ranks share one.
        var places = new List<(int Rank, P3Float At)>();
        foreach (var (rank, list) in spots.OrderBy(s => s.Key))
        {
            var first = list[0].Placement?.Position ?? default;
            if (list.Any(l => ((l.Placement?.Position ?? default) - first).Magnitude > SameSpot))
                report.Problem($"the ledgers of element {rank + 1} of the themes do not stand on one stand: {string.Join(", ", list)}");
            foreach (var other in places.Where(p => (p.At - first).Magnitude <= SameSpot))
                report.Problem($"elements {other.Rank + 1} and {rank + 1} have their ledgers on the same stand");
            places.Add((rank, first));
        }
    }

    /// What a theme shows in the showroom follows its set, or, for the pile of a stand and its glass, a marker of an element.
    static void CheckSamples(ThemeContext themes)
    {
        var showroom = themes.Plugins.Main.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.EditorID == Cell);
        if (showroom == null) return;
        var glass = StandChecks.GlassMarkers(themes.Plugins);
        foreach (var (theme, rank) in themes.States.Themes.Select((t, i) => (t, i)))
        {
            var markers = theme.Elements.Select(e => e.Marker).Concat(rank < glass.Count ? glass[rank] : []).Append(theme.Showroom).ToHashSet();
            var own = markers.Concat(theme.Elements.Select(e => e.Reference)).Append(theme.Reference).ToHashSet();
            foreach (var piece in showroom.Persistent.Concat(showroom.Temporary).OfType<IPlacedObjectGetter>()
                .Where(p => p.FormKey.ModKey == themes.Plugins.Main.ModKey && CastleWorks.FormKeyStore.ThemeOf(p.FormKey.ID) == theme.Number && !own.Contains(p.FormKey)))
                if (piece.EnableParent is not { } parent || !markers.Contains(parent.Reference.FormKey) || parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent))
                    themes.Report.Problem($"{piece}, of theme {theme.Key} in the showroom, follows {(piece.EnableParent == null ? "nothing" : themes.Name(piece.EnableParent.Reference.FormKey))} rather than its showroom set or an element of the theme");
        }
    }

    static void CheckSelector(ThemeContext themes)
    {
        var report = themes.Report;
        var selectors = themes.Carrying(SelectorScript).ToList();
        if (selectors.Count != 1)
        {
            report.Problem($"{selectors.Count} references carry {SelectorScript}: the showroom needs one lectern to choose the theme");
            return;
        }
        var selector = selectors[0];
        if (selector.EnableParent != null) report.Problem($"the theme selector {selector} follows {themes.Name(selector.EnableParent.Reference.FormKey)}: it must always be there");
        int themesCount = themes.Rules.Themes;
        if (!themes.Plugins.Records.TryGetValue(selector.Script(SelectorScript).One("Menu"), out var record) || record is not IMessageGetter menu
            || menu.MenuButtons.Count != themesCount + 1 || ThemeChecks.Blanks(menu) != themesCount)
            report.Problem($"the menu of the theme selector needs {themesCount + 1} buttons, a title per theme then Leave, and {themesCount} %.0f for the elements owned");
    }
}
