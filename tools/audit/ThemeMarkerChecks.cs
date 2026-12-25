using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The markers of the themes: each element's own, the layers it carries, the fixtures it replaces, the lights it relights, and the
/// lists by which the controller applies them all.</summary>
static class ThemeMarkerChecks
{
    const string Chandeliers = CastleDecor.Chandeliers, Heraldry = CastleDecor.Heraldry;

    /// Every model that a theme may place, and nothing the player could use: no furniture, container, activator, door or flora.
    static readonly Type[] Placeable = [typeof(IStaticGetter), typeof(IMoveableStaticGetter), typeof(ILightGetter), typeof(ITreeGetter), typeof(ISoundMarkerGetter)];

    const Light.Flag Shadows = Light.Flag.ShadowSpotlight | Light.Flag.ShadowHemisphere | Light.Flag.ShadowOmnidirectional;

    public static void Run(ThemeContext themes)
    {
        foreach (var member in themes.Members) CheckMarker(themes, member);
        foreach (var theme in themes.States.Themes) CheckCarries(themes, theme);
        CheckReplaces(themes);
        CheckRelights(themes);
        CheckLists(themes);
        if (themes.Plugins.Keys == null) themes.Report.Note("decoration themes: no FormID files given, so the restyle and relight copies are not checked");
    }

    /// Rule 5.
    static void CheckMarker(ThemeContext themes, ThemeContext.Member member)
    {
        var report = themes.Report;
        var marker = member.Element.Marker;
        if (!themes.Plugins.Records.TryGetValue(marker, out var record) || record is not IPlacedObjectGetter placed || placed.Base.FormKey != PluginBuilder.Marker
            || (placed.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0 || themes.StartsOn(marker))
        {
            report.Problem($"{member}: its marker {themes.Name(marker)} is not a persistent XMarker that starts off");
            return;
        }

        var followers = themes.Plugins.Followers[marker].ToList();
        foreach (var piece in followers)
        {
            if (piece.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)) report.Problem($"{piece} hides when {member} shows");
            if (FormKeyStore.ThemeOf(piece.FormKey.ID) != member.Theme.Number) report.Problem($"{piece} follows {member} but lies outside the FormIDs of theme {member.Theme.Key}");
            if (!themes.Plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var model) || !IsPlaceable(model))
                report.Problem($"{piece} follows {member} but its base is no static, light, tree or sound: the player could use it");
        }

        // A relight copy follows the marker too: an element with neither follower nor layer brings nothing at all.
        string pending = themes.Rules.PendingOf(member.Theme.Key, member.Element.Key);
        if (pending != null) report.Note($"pending: {member}: {pending}");
        else if (followers.Count == 0 && member.Element.Carries.Count == 0) report.Problem($"{member} shows nothing: no piece follows its marker, and it carries no layer");
    }

    static bool IsPlaceable(ISkyrimMajorRecordGetter piece) =>
        Placeable.Any(t => t.IsInstanceOfType(piece)) && (piece is not ITreeGetter tree || tree.Ingredient.IsNull);

    /// Rule 6, for one theme.
    static void CheckCarries(ThemeContext themes, ThemeStates.Theme theme)
    {
        var report = themes.Report;
        var members = themes.Members.Where(m => m.Theme == theme).ToList();
        foreach (var member in members)
            foreach (var entry in member.Element.Carries.Where(c => !themes.States.Layers.ContainsKey(c)))
                report.Problem($"{member} carries {themes.Name(entry)}, which is not a layer marker");
        foreach (var twice in members.SelectMany(m => m.Element.Carries).Where(themes.States.Layers.ContainsKey).GroupBy(c => c).Where(g => g.Count() > 1))
            report.Problem($"theme {theme.Key} carries {themes.Name(twice.Key)} {twice.Count()} times");

        // What stands on the family spots of each kind and zone: Built, a variant, or the restyle copies.
        var styles = new Dictionary<(string Kind, string Zone), HashSet<string>>();
        var banners = new HashSet<string>();
        void Add(string kind, string zone, string style) => (styles.TryGetValue((kind, zone), out var set) ? set : styles[(kind, zone)] = new()).Add(style);
        foreach (var member in members)
        {
            var restyled = Restyled(themes, member).ToList();
            foreach (var layer in member.Element.Carries.Where(themes.States.Layers.ContainsKey).Select(c => themes.States.Layers[c]).Where(l => l.Style is not (CastleDecor.Common or CastleDecor.Posts)))
            {
                Add(layer.Kind, layer.Zone, layer.Style);
                if (layer.Kind == Heraldry) banners.Add(layer.Zone);
            }
            foreach (var piece in restyled)
            {
                Add(piece.Kind, piece.Zone, "restyle");
                if (piece.Kind == Heraldry && piece.Family == 0) banners.Add(piece.Zone);
            }

            var chandeliers = member.Element.Carries.Where(themes.States.Layers.ContainsKey).Select(c => themes.States.Layers[c]).Where(l => l.Kind == Chandeliers && !l.IsOriginal).Select(l => l.Zone)
                .Concat(restyled.Where(p => p.Kind == Chandeliers).Select(p => p.Zone)).Distinct();
            var replaced = member.Element.Replaces.Where(themes.States.Fixtures.ContainsKey).Select(r => themes.States.Fixtures[r]).ToHashSet();
            foreach (var zone in chandeliers.Where(z => !replaced.Contains(new ThemeStates.Fixture(nameof(CastleDecor.FixturePart.Built), z))))
                report.Problem($"{member} restyles the chandeliers of {zone} without replacing Fixture.Built@{zone}");
        }
        foreach (var ((kind, zone), set) in styles.Where(s => s.Value.Count > 1))
            report.Problem($"theme {theme.Key} shows {string.Join(" and ", set.Order())} of {kind} in {zone}: two family styles on the same spots");

        var posts = members.SelectMany(m => m.Element.Carries).Where(themes.States.Layers.ContainsKey).Select(c => themes.States.Layers[c])
            .Where(l => l.Kind == Heraldry && l.Style == CastleDecor.Posts).Select(l => l.Zone).ToHashSet();
        var withPosts = themes.States.Layers.Values.Where(l => l.Kind == Heraldry && l.Style == CastleDecor.Posts).Select(l => l.Zone).ToHashSet();
        // Without the key files, the banners of a restyle are not known: the posts that hold them would seem empty.
        if (themes.Plugins.Keys != null)
            foreach (var zone in posts.Where(z => !banners.Contains(z))) report.Problem($"theme {theme.Key} shows the banner posts of {zone} without banners");
        foreach (var zone in banners.Where(z => withPosts.Contains(z) && !posts.Contains(z))) report.Problem($"theme {theme.Key} shows banners in {zone} without their posts");
    }

    /// The castle's pieces that an element restyles; a copy of anything else is a problem.
    static IEnumerable<ThemeContext.Decorated> Restyled(ThemeContext themes, ThemeContext.Member member)
    {
        foreach (var copy in themes.Restyles.Where(c => c.Element == member))
        {
            var original = themes.DecorOf(copy.Key.Original);
            if (original == null || original.Family < 0) themes.Report.Problem($"{copy.Placed} restyles {copy.Key.Original}, which is no piece of a family of the castle's decoration");
            else yield return original;
        }
    }

    /// Rule 7.
    static void CheckReplaces(ThemeContext themes)
    {
        foreach (var member in themes.Members)
            foreach (var entry in member.Element.Replaces.Where(r => !themes.States.Fixtures.ContainsKey(r)))
                themes.Report.Problem($"{member} replaces {themes.Name(entry)}, which is not a fixture marker");
        var listed = themes.ControllerList("Fixtures").ToHashSet();
        foreach (var fixture in themes.States.Fixtures.Keys)
        {
            if (!themes.StartsOn(fixture)) themes.Report.Problem($"the fixture {themes.Name(fixture)} does not start on");
            if (!listed.Contains(fixture)) themes.Report.Problem($"the fixture {themes.Name(fixture)} is missing from the controller's Fixtures");
        }
    }

    /// Rule 8. The copies come from the key files, the only place that tells which light each one stands for.
    static void CheckRelights(ThemeContext themes)
    {
        var report = themes.Report;
        foreach (var copy in themes.Relights)
        {
            if (!themes.Plugins.Links.TryResolve<IPlacedObjectGetter>(copy.Key.Original, out var original)) report.Problem($"{copy.Placed} relights {copy.Key.Original}, which does not exist");
            else if (original.Placement == null || copy.Placed.Placement == null || (original.Placement.Position - copy.Placed.Placement.Position).Magnitude > .01f)
                report.Problem($"{copy.Placed} does not stand exactly where {original}, the light it replaces, stands");
            if (themes.Plugins.Links.TryResolve<ILightGetter>(copy.Placed.Base.FormKey, out var light) && (light.Flags & Shadows) != 0)
                report.Problem($"{copy.Placed} casts shadows: {light.EditorID} must not");
        }
        foreach (var twice in themes.Relights.GroupBy(c => (c.Theme, c.Key.Original)).Where(g => g.Count() > 1))
            report.Problem($"theme {twice.Key.Theme.Key} relights {twice.Key.Original} {twice.Count()} times");

        if (themes.Plugins.Keys == null) return;
        foreach (var member in themes.Members)
            foreach (var lights in member.Element.Replaces.Where(r => themes.States.Fixtures.TryGetValue(r, out var f) && f.Part == nameof(CastleDecor.FixturePart.Lights)))
            {
                var relit = themes.Relights.Where(c => c.Element == member).Select(c => c.Key.Original).ToHashSet();
                foreach (var dark in themes.Plugins.Followers[lights].Where(l => !relit.Contains(l.FormKey)))
                    report.Problem($"{member} replaces {themes.Name(lights)} but leaves {dark} dark: no copy of it");
            }
    }

    /// Rule 9.
    static void CheckLists(ThemeContext themes)
    {
        var states = themes.States;
        var carried = themes.Members.SelectMany(m => m.Element.Carries).ToHashSet();
        var expected = states.Themes.Select(t => t.Showroom).Concat(states.Fixtures.Keys).Concat(themes.Members.Select(m => m.Element.Marker)).Concat(carried).Concat(states.Levels.Markers).Concat(states.Hall.Pairs.Keys).ToHashSet();
        var idle = states.Layers.Where(l => l.Value.IsOriginal && !carried.Contains(l.Key)).Select(l => l.Key).ToHashSet();
        var markers = themes.ControllerList("Markers").ToHashSet();
        var listedIdle = themes.ControllerList("IdleLayers").ToHashSet();
        Compare(themes, "Markers", markers, expected);
        Compare(themes, "IdleLayers", listedIdle, idle);
        Compare(themes, "Fixtures", themes.ControllerList("Fixtures").ToHashSet(), states.Fixtures.Keys.ToHashSet(), missing: false);
        foreach (var both in markers.Intersect(listedIdle)) themes.Report.Problem($"{themes.Name(both)} is both in the controller's Markers and in its IdleLayers");
        foreach (var neither in states.Layers.Keys.Concat(states.Fixtures.Keys).Where(m => !markers.Contains(m) && !listedIdle.Contains(m)))
            themes.Report.Problem($"{themes.Name(neither)} is neither in the controller's Markers nor in its IdleLayers: nothing would ever apply it");
        Compare(themes, "StartsOn", themes.ControllerList("StartsOn").ToHashSet(), markers.Where(m => themes.Plugins.Records.ContainsKey(m) && themes.StartsOn(m)).ToHashSet());
    }

    /// <param name="missing">Also report what the list lacks; <see cref="CheckReplaces"/> already reports missing fixtures.</param>
    static void Compare(ThemeContext themes, string list, IReadOnlySet<FormKey> listed, IReadOnlySet<FormKey> expected, bool missing = true)
    {
        if (missing)
            foreach (var key in expected.Where(k => !listed.Contains(k))) themes.Report.Problem($"the controller's {list} lacks {themes.Name(key)}");
        foreach (var key in listed.Where(k => !expected.Contains(k))) themes.Report.Problem($"the controller's {list} holds {themes.Name(key)}, which does not belong there");
    }
}
