using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The levels of detail: the lists that the controller reads side by side, the copies that take the place of a thinned layer, and what goes at a level. Whatever the
/// level, nothing the player uses goes, nothing is there twice, and what a theme shows keeps its share.</summary>
static class DetailChecks
{
    /// <summary>The script that reads the level. Until it is there, nothing looks the records up.</summary>
    const string Script = "BSC_Detail";

    const float SameSpot = .01f, SameTurn = .0001f, SameScale = .0001f;

    /// <summary>How far from what it is for a click trigger may stand.</summary>
    const float Reach = 8;

    const Light.Flag Shadows = Light.Flag.ShadowSpotlight | Light.Flag.ShadowHemisphere | Light.Flag.ShadowOmnidirectional;

    public static void Run(ThemeContext themes)
    {
        var levels = themes.States.Levels;
        if (levels == ThemeStates.Detail.None)
        {
            themes.Report.Note("no level of detail");
            return;
        }
        CheckNumbers(themes);
        CheckMarkers(themes, levels);
        CheckUntil(themes, levels);
        CheckPointedAt(themes, levels);
        CheckDelivered(themes, levels);
        CheckShares(themes, levels);
        if (themes.Plugins.Keys == null) themes.Report.Note("levels of detail: no FormID files given, so the copies are not compared with their originals");
        else CheckCopies(themes, levels);
    }

    static FormKey Numbered(ThemeContext themes, uint id) => new(themes.Plugins.Main.ModKey, id);

    static void CheckNumbers(ThemeContext themes)
    {
        (uint Id, string Name)[] numbers = [(Detail.LevelId, Detail.Level), (Detail.LayersId, Detail.Layers), (Detail.AlwaysId, Detail.Always), (Detail.FirstId, Detail.First), (Detail.HalfId, Detail.Half),
            (Detail.RestId, Detail.Rest), (Detail.NoExtenderId, Detail.NoExtender)];
        foreach (var (id, name) in numbers)
            if (themes.Plugins.Records.GetValueOrDefault(Numbered(themes, id))?.EditorID != name) themes.Report.Problem($"{name} is not the record {id:X6}, where the scripts look for it");
        if (themes.Plugins.Records.GetValueOrDefault(Numbered(themes, Detail.LevelId)) is IGlobalShortGetter { Data: not 0 }) themes.Report.Problem($"{Detail.Level} does not start at 0: a new game would not show the whole castle");
        var known = themes.Plugins.Sources.AllLookedUp.ToHashSet();
        if (!themes.Plugins.Sources.Knows(Script)) themes.Report.Note($"pending: levels of detail: no script {Script} reads them yet");
        else foreach (var (id, name) in numbers.Where(n => !known.Contains(n.Id))) themes.Report.Problem($"no script looks {name} up, by its number {id:X6}");
    }

    static void CheckMarkers(ThemeContext themes, ThemeStates.Detail levels)
    {
        foreach (var twice in levels.Markers.Concat(levels.Layers).GroupBy(m => m).Where(g => g.Count() > 1)) themes.Report.Problem($"the levels of detail name {themes.Name(twice.Key)} {twice.Count()} times");
        foreach (var marker in levels.Markers.Distinct())
            if (themes.Plugins.Records.GetValueOrDefault(marker) is not IPlacedObjectGetter placed || placed.Base.FormKey != PluginBuilder.Marker || (placed.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0
                || themes.StartsOn(marker) != levels.Until.Contains(marker))
                themes.Report.Problem($"{themes.Name(marker)} is not a persistent XMarker that starts {(levels.Until.Contains(marker) ? "on" : "off")}, as level 0 wants it");
        var carried = themes.Members.SelectMany(m => m.Element.Carries).ToHashSet();
        foreach (var layer in levels.Layers.Where(l => !carried.Contains(l))) themes.Report.Problem($"the levels of detail thin {themes.Name(layer)}, which no element carries");
        var decided = themes.Members.SelectMany(m => m.Element.Carries.Concat(m.Element.Replaces)).ToHashSet();
        foreach (var both in levels.Markers.Where(decided.Contains)) themes.Report.Problem($"an element shows or hides {themes.Name(both)}, which only a level of detail decides");
    }

    /// <summary>What goes at a level is looked at, and nobody uses it. A light only gives way to the same one without its shadow.</summary>
    static void CheckUntil(ThemeContext themes, ThemeStates.Detail levels)
    {
        foreach (var marker in levels.Until)
        {
            var followers = themes.Plugins.Followers[marker].Concat(Patched(themes, marker)).ToList();
            var twins = followers.Where(IsOpposite).ToList();
            foreach (var piece in followers.Where(p => !IsOpposite(p)))
            {
                var model = themes.Plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var found) ? found : null;
                if (model is ILightGetter light)
                {
                    if (!twins.Any(t => IsOnSpotOf(t, piece) && themes.Plugins.Links.TryResolve<ILightGetter>(t.Base.FormKey, out var plain) && plain.Radius == light.Radius))
                        themes.Report.Problem($"{piece} goes out with {themes.Name(marker)}, and no light takes its place");
                }
                else CheckScenery(themes, piece, model, themes.Name(marker));
            }
            foreach (var twin in twins)
                if (!themes.Plugins.Links.TryResolve<ILightGetter>(twin.Base.FormKey, out var light) || (light.Flags & Shadows) != 0) themes.Report.Problem($"{twin} shows once {themes.Name(marker)} is off, and is no light without shadow");
        }
    }

    /// <summary>An invisible trigger stays whatever the level. What it is for must stay too: the player would point at nothing.</summary>
    static void CheckPointedAt(ThemeContext themes, ThemeStates.Detail levels)
    {
        string invisible = ModelOf(themes, PluginBuilder.ClickTrigger);
        foreach (var cell in themes.Plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).GroupBy(c => c.FormKey))
        {
            var placed = cell.SelectMany(c => c.Persistent.Concat(c.Temporary)).OfType<IPlacedObjectGetter>().Where(p => p.Placement != null).ToList();
            var triggers = placed.Where(p => p.VirtualMachineAdapter != null && invisible != null && ModelOf(themes, p.Base.FormKey) == invisible).ToList();
            foreach (var piece in placed.Where(p => p.EnableParent is { } parent && levels.Until.Contains(parent.Reference.FormKey) && !IsOpposite(p)))
                if (triggers.FirstOrDefault(t => (t.Placement.Position - piece.Placement.Position).Magnitude <= Reach) is { } trigger)
                    themes.Report.Problem($"{piece} follows {themes.Name(piece.EnableParent.Reference.FormKey)}, but the player points at it: {trigger} stands over it and stays");
        }
    }

    static string ModelOf(ThemeContext themes, FormKey key) => themes.Plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(key, out var found) ? (found as IModeledGetter)?.Model?.File.GivenPath : null;

    static bool IsOpposite(IPlacedObjectGetter piece) => piece.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);

    static IEnumerable<IPlacedObjectGetter> Patched(ThemeContext themes, FormKey marker) =>
        themes.Plugins.Ours.Where(m => m != themes.Plugins.Main).SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>()).Where(p => p.EnableParent?.Reference.FormKey == marker);

    static void CheckScenery(ThemeContext themes, IPlacedObjectGetter piece, ISkyrimMajorRecordGetter model, string marker)
    {
        if (model is not (IStaticGetter or IMoveableStaticGetter) && !(model is ITreeGetter tree && tree.Ingredient.IsNull)) themes.Report.Problem($"{piece} follows {marker}, but it is no mere scenery: the player could use it");
        if (piece.VirtualMachineAdapter != null || piece.LinkedReferences.Count > 0) themes.Report.Problem($"{piece} follows {marker}, but has a script or a link");
    }

    /// <summary>A save made at a low level holds them as hidden.</summary>
    static void CheckDelivered(ThemeContext themes, ThemeStates.Detail levels)
    {
        foreach (var (key, level) in themes.Rules.DeliveredDetail)
            if (themes.Plugins.Links.TryResolve<IPlacedObjectGetter>(key, out var placed) && (placed.EnableParent?.Reference.FormKey != levels.Until[level - 1] || IsOpposite(placed)))
                themes.Report.Problem($"{placed} no longer follows {themes.Name(levels.Until[level - 1])}: a save made at level {level} never shows it again");
    }

    static void CheckShares(ThemeContext themes, ThemeStates.Detail levels)
    {
        for (int i = 0; i < levels.Layers.Count; i++)
        {
            int all = themes.Plugins.Followers[levels.Layers[i]].Count(), first = themes.Plugins.Followers[levels.First[i]].Count(), half = first + themes.Plugins.Followers[levels.Half[i]].Count();
            foreach (var (level, kept) in new[] { (3, first), (2, half) })
                if (kept < all * themes.Rules.Detail.Shares[level]) themes.Report.Problem($"level {level} keeps {kept} of the {all} pieces of {themes.Name(levels.Layers[i])}, less than {themes.Rules.Detail.Shares[level]:P0}");
            if (i < levels.Rest.Count && half + themes.Plugins.Followers[levels.Rest[i]].Count() is var whole && whole != all)
                themes.Report.Problem($"level 1 shows {whole} of the {all} pieces of {themes.Name(levels.Layers[i])}: it only gives their books a lighter model");
        }
    }

    /// <summary>The key files tell what each copy stands for.</summary>
    static void CheckCopies(ThemeContext themes, ThemeStates.Detail levels)
    {
        var report = themes.Report;
        var parents = new Dictionary<FormKey, (int Layer, char Set)>();
        foreach (var (set, markers) in new[] { ('A', levels.First), ('B', levels.Half), ('C', levels.Rest) })
            for (int i = 0; i < markers.Count; i++) parents.TryAdd(markers[i], (i, set));
        var seen = new HashSet<FormKey>();
        foreach (var copy in parents.Keys.SelectMany(m => themes.Plugins.Followers[m]))
        {
            var (layer, set) = parents[copy.EnableParent.Reference.FormKey];
            string marker = themes.Name(copy.EnableParent.Reference.FormKey);
            if (!themes.Plugins.Keys.Names.TryGetValue(copy.FormKey.ID, out string key) || Detail.CopyOf(key) is not { } what)
            {
                report.Problem($"{copy} follows {marker} without the key of a copy: nothing tells what it stands for");
                continue;
            }
            if (what.Set != set) report.Problem($"{copy} is a copy of the set {what.Set} and follows {marker}");
            if (!seen.Add(what.Original)) report.Problem($"{what.Original} is copied twice for the levels of detail");
            if (!themes.Plugins.Links.TryResolve<IPlacedObjectGetter>(what.Original, out var original) || original.EnableParent?.Reference.FormKey != levels.Layers[layer])
            {
                report.Problem($"{copy} stands for {what.Original}, which is no piece of {themes.Name(levels.Layers[layer])}");
                continue;
            }
            if (IsOpposite(copy)) report.Problem($"{copy} shows when {marker} is off");
            var model = themes.Plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(copy.Base.FormKey, out var found) ? found : null;
            CheckScenery(themes, copy, model, marker);
            float scale = original.Scale ?? 1;
            if (copy.Base.FormKey != original.Base.FormKey)
            {
                string path = themes.Plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(original.Base.FormKey, out var was) ? (was as IModeledGetter)?.Model?.File.GivenPath : null;
                if (themes.Rules.Detail.TwinOf(path) is not { } twin || !string.Equals((model as IModeledGetter)?.Model?.File.GivenPath, twin.Model, StringComparison.OrdinalIgnoreCase))
                {
                    report.Problem($"{copy} stands for {original} and does not look like it: {(model as IModeledGetter)?.Model?.File.GivenPath} is not its lighter model");
                    continue;
                }
                scale *= twin.Scale;
            }
            if (!IsOnSpotOf(copy, original) || MathF.Abs((copy.Scale ?? 1) - scale) > SameScale) report.Problem($"{copy} does not stand as {original}, whose place it takes");
        }
    }

    static bool IsOnSpotOf(IPlacedObjectGetter one, IPlacedObjectGetter other) =>
        (one.Placement.Position - other.Placement.Position).Magnitude <= SameSpot && (one.Placement.Rotation - other.Placement.Rotation).Magnitude <= SameTurn;
}
