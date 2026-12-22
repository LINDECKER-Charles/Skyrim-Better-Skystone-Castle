using System.Text.RegularExpressions;
using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Decoration themes: one controller, its themes, their elements and the menu pages. The markers, the castle left bare, and the
/// showroom have their own classes; each rule is stated as the problem it reports.</summary>
static class ThemeChecks
{
    public const string ConfigScript = "BSC_ConfigMenu";

    static readonly string[] Lists = ["Carries", "Replaces", "Needs"];

    public static void Run(PluginSet plugins, ThemeRules rules, Report report)
    {
        var controllers = plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(p => p.Script(ThemeStates.ControllerScript) != null).ToList();
        if (controllers.Count != 1)
        {
            report.Problem($"{controllers.Count} references carry {ThemeStates.ControllerScript}: the decoration themes need one controller");
            return;
        }
        var looked = plugins.Sources.LookedUpBy(ThemeStates.ControllerScript);
        if (looked.Count != 1 || looked[0] != controllers[0].FormKey.ID) report.Problem($"the controller {controllers[0]} is not where {ThemeStates.ControllerScript}.Get() looks for it");
        if (!ListsAreThere(plugins, report)) return;

        var themes = new ThemeContext(plugins, rules, report, controllers[0]);
        CheckGlobal(themes);
        CheckThemes(themes);
        CheckElements(themes);
        CheckMenu(themes);
        ThemeMarkerChecks.Run(themes);
        ThemeShellChecks.Run(themes);
        FacadeChecks.Run(themes);
        ThemeHideChecks.Run(themes);
        ThemeAirChecks.Run(themes);
        BareCastleCheck.Run(themes);
        ShowroomChecks.Run(themes);
        report.Note($"decoration themes: {string.Join(", ", themes.States.Themes.Select(t => $"{t.Key} {t.Elements.Count} elements"))}; {themes.States.Layers.Count} layers, "
            + $"{themes.States.Fixtures.Count} fixtures, {themes.Decor.Count} pieces of decoration");
    }

    /// Carries, Replaces and Needs: always there, even empty. A save keeps the property that names a list, never what the list holds.
    static bool ListsAreThere(PluginSet plugins, Report report)
    {
        bool complete = true;
        foreach (var element in plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(p => p.Script(ThemeStates.ElementScript) != null))
            foreach (string list in Lists)
            {
                var property = element.Script(ThemeStates.ElementScript).Properties.OfType<IScriptObjectPropertyGetter>().FirstOrDefault(p => p.Name == list);
                if (property == null || property.Object.IsNull) report.Problem($"{element.EditorID ?? element.ToString()}: {list} is None, where the list must be, even empty");
                complete &= property != null;
            }
        return complete;
    }

    /// Rule 2.
    static void CheckGlobal(ThemeContext themes)
    {
        var global = themes.ControllerScript.One("Theme");
        if (!themes.Plugins.Records.TryGetValue(global, out var record) || record is not IGlobalShortGetter { Data: 1 })
            themes.Report.Problem($"the active theme, {themes.Name(global)}, is not a short global that starts at 1");
    }

    /// Rule 3.
    static void CheckThemes(ThemeContext themes)
    {
        var report = themes.Report;
        int count = themes.Rules.Themes;
        var listed = themes.ControllerList("Themes");
        var numbers = listed.Select(k => themes.States.Themes.FirstOrDefault(t => t.Reference == k)?.Number ?? 0).ToList();
        if (!numbers.SequenceEqual(Enumerable.Range(1, count)) || themes.States.Themes.Count != count)
            report.Problem($"the controller's Themes do not hold the {count} {ThemeStates.ThemeScript} references numbered 1 to {count} in order");
        foreach (var theme in themes.States.Themes.Where(t => string.IsNullOrWhiteSpace(t.Title))) report.Problem($"theme {theme.Key} has no title");
        foreach (var title in themes.States.Themes.Where(t => !string.IsNullOrWhiteSpace(t.Title)).GroupBy(t => t.Title).Where(g => g.Count() > 1))
            report.Problem($"themes {string.Join(" and ", title.Select(t => t.Key))} are both titled \"{title.Key}\"");

        foreach (var theme in themes.States.Themes.Where(t => t.Elements.Count != themes.Rules.Elements))
            report.Problem($"theme {theme.Key} has {theme.Elements.Count} elements, not {themes.Rules.Elements}");
        var lists = themes.Members.ToLookup(m => m.Element.Reference);
        foreach (var element in themes.Carrying(ThemeStates.ElementScript))
        {
            var among = lists[element.FormKey].ToList();
            if (among.Count == 0) report.Problem($"{themes.Name(element.FormKey)} is in the Elements of no theme");
            else if (among.Count > 1) report.Problem($"{themes.Name(element.FormKey)} is listed {among.Count} times, in {string.Join(" and ", among.Select(m => m.Theme.Key))}");
        }
        foreach (var member in themes.Members.Where(m => m.Element.Theme != m.Theme.Number))
            report.Problem($"{member}: its Theme is {member.Element.Theme}, but theme {member.Theme.Number} lists it");
    }

    /// Rule 4. The globals and the offers of the elements are purchases: <see cref="PurchaseChecks"/> sees to them.
    static void CheckElements(ThemeContext themes)
    {
        var report = themes.Report;
        foreach (var theme in themes.Members.GroupBy(m => m.Theme))
            foreach (var title in theme.GroupBy(m => m.Script.Title()).Where(g => g.Count() > 1))
                report.Problem($"theme {theme.Key.Key}: {string.Join(" and ", title)} are both titled \"{title.Key}\"");

        foreach (var member in themes.Members)
        {
            int price = member.Script.Price();
            if (price is < ThemeRules.LowestPrice or > ThemeRules.HighestPrice || price % ThemeRules.PriceStep != 0)
                report.Problem($"{member} costs {price}, not a multiple of {ThemeRules.PriceStep} from {ThemeRules.LowestPrice} to {ThemeRules.HighestPrice}");
        }
        var totals = themes.States.Themes.Select(t => (Theme: t, Total: themes.Members.Where(m => m.Theme == t).Sum(m => m.Script.Price()))).ToList();
        if (totals.Count > 0)
        {
            double mean = totals.Average(t => t.Total);
            foreach (var (theme, total) in totals.Where(t => Math.Abs(t.Total - mean) > ThemeRules.TotalSpread * mean))
                report.Problem($"theme {theme.Key} costs {total} in all, more than {ThemeRules.TotalSpread * 100:0}% from the mean of the themes, {mean:0}");
        }

        var sections = PurchaseChecks.QuestScript(themes.Plugins).Many("Sections").ToHashSet();
        foreach (var member in themes.Members)
        {
            foreach (var twice in member.Element.Needs.GroupBy(n => n).Where(g => g.Count() > 1)) report.Problem($"{member} needs {themes.Name(twice.Key)} {twice.Count()} times");
            foreach (var need in member.Element.Needs.Where(n => !sections.Contains(n))) report.Problem($"{member} needs {themes.Name(need)}, which is not a section of the works");
            if (member.Element.Needs.Count == 0 && BehindBoards(themes, member) is { Count: > 0 } closed)
                report.Problem($"{member} lies wholly behind boards, in {string.Join(", ", closed)}, but needs nothing: bought on a new game, it would show nowhere the player can go");
        }
    }

    /// <summary>The zones of what an element shows, when none of them is open from the start; otherwise none. Pieces outside the cells that
    /// have zones count as open.</summary>
    static IReadOnlyList<string> BehindBoards(ThemeContext themes, ThemeContext.Member member)
    {
        var zones = themes.Plugins.Followers[member.Element.Marker].Select(themes.ZoneOf)
            .Concat(member.Element.Carries.Select(c => themes.States.Layers.TryGetValue(c, out var layer) ? layer.Zone : themes.States.Shells.TryGetValue(c, out var shell) ? shell.Zone : null).Where(z => z != null)
                .Select(z => themes.Zones.Contains(z) ? themes.Zones[z] : null)).ToList();
        return zones.Count == 0 || zones.Any(z => z?.Section == null) ? [] : zones.Select(z => z.Key).Distinct().Order(StringComparer.Ordinal).ToList();
    }

    /// Rule 15. The pages are literals of the menu, never read from the plugin: on the first load of an old save, a new reference may not
    /// have its script yet.
    static void CheckMenu(ThemeContext themes)
    {
        foreach (var theme in themes.States.Themes)
        {
            string page = themes.Plugins.Sources.Literal(ConfigScript, $"Theme{theme.Number}Page");
            if (page != theme.Title)
                themes.Report.Problem($"{ConfigScript}.Theme{theme.Number}Page is {(page == null ? "missing" : $"\"{page}\"")}, not the title of theme {theme.Key}, \"{theme.Title}\"");
        }
    }

    /// <summary>Number of <c>%.0f</c> that a message receives.</summary>
    public static int Blanks(IMessageGetter message) => Regex.Matches(message.Description?.String ?? "", "%.0f").Count;
}
