using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Makes sure that the themes are judged at all: a check that finds no theme piece would pass in silence.</summary>
/// <remarks>Worked out on the whole plugin from its records alone, whatever cells are checked. The elements are counted by their script,
/// apart from <see cref="ThemeStates"/>: a renamed controller gives a plugin without themes, and that must not pass.</remarks>
static class ThemeCoverage
{
    public static IReadOnlyList<string> Problems(SceneReader reader, ISkyrimModGetter main)
    {
        int elements = main.EnumerateMajorRecords<IPlacedObjectGetter>()
            .Count(r => r.VirtualMachineAdapter?.Scripts.Any(s => s.Name.Equals(ThemeStates.ElementScript, StringComparison.OrdinalIgnoreCase)) == true);
        if (elements == 0) return [];
        if (!reader.Themes.HasThemes)
            return [$"the plugin has {elements} {ThemeStates.ElementScript} reference(s) and no {ThemeStates.ControllerScript}: no state shows a theme piece"];

        var parents = reader.ElementMarkers.Keys.Concat(reader.Carried).ToHashSet();
        var cells = reader.Cells.ToList();
        var problems = new List<string>();
        var bare = Shown(new ThemeState.Bare());
        if (reader.Themes.Themes.All(t => !Shown(new ThemeState.Theme(t.Number)).Any(Follows)))
            problems.Add("no state shows a theme piece: nothing follows the marker of an element, nor a layer that one carries");
        foreach (var theme in reader.Themes.Themes)
            if (Shown(new ThemeState.Theme(theme.Number)).Select(r => r.FormKey).ToHashSet().SetEquals(bare.Select(r => r.FormKey)))
                problems.Add($"theme {theme.Number} ({theme.Key}) with all its elements shows the same as the bare castle");
        return problems;

        // The markers themselves show nothing.
        List<IPlacedObjectGetter> Shown(ThemeState state) => cells.SelectMany(c => reader.Shown(c, state)).Where(r => !reader.Themes.Markers.Contains(r.FormKey) && !reader.Themes.Hall.Pairs.ContainsKey(r.FormKey)).ToList();
        bool Follows(IPlacedObjectGetter reference) => reference.EnableParent is { } parent && parents.Contains(reader.Themes.Hall.StandsFor(parent.Reference.FormKey));
    }
}
