using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using static CastleWorks.CastleDecor;

namespace CastleWorks;

/// <summary>Writes the decoration themes from their files: for each theme, its reference, its showroom set and its elements; for each element,
/// its purchase, its marker and what follows it, the lists the controller reads, and its ledger and sample on its stand. Then the controller
/// and its lists. Only the controller <c>BSC_DecorThemes</c> ever turns a marker on or off.</summary>
sealed class ThemeWriter
{
    const string ElementScript = "BSC_ThemeElement", ThemeScript = "BSC_Theme", StandScript = "BSC_ThemeStand", ControllerScript = "BSC_DecorThemes";

    /// <summary>The model of the ledgers of the stands.</summary>
    const string LedgerModel = @"Clutter\Quest\TGRBusinessLedger.nif";

    readonly PluginBuilder plugin;
    readonly CastleDecorWriter decor;
    readonly ShowroomWriter showroom;
    readonly ThemePlanner planner;
    readonly Func<string, FormKey> sectionOf;
    readonly ShellWriter shells;
    readonly AirWriter airs;
    readonly List<Written> themes = new();

    /// <summary>What was written of one theme.</summary>
    /// <param name="Showroom">Its showroom set: ledgers, samples and dressing follow it.</param>
    /// <param name="Elements">The references of its elements, in the order of the stands.</param>
    /// <param name="Markers">Their markers, in the same order.</param>
    sealed record Written(ThemePlanner.ThemePlan Plan, FormKey Reference, FormKey Showroom, IReadOnlyList<FormKey> Elements, IReadOnlyList<FormKey> Markers, IReadOnlyList<FormKey> Carried);

    /// <param name="plugin">The main builder. Each theme writes through its own scope.</param>
    /// <param name="sectionOf">The purchase of a section, by its key.</param>
    public ThemeWriter(PluginBuilder plugin, CastleDecorWriter decor, ShowroomWriter showroom, ThemePlanner planner, Func<string, FormKey> sectionOf)
    {
        if (plugin.Theme != null) throw new InvalidOperationException("the themes are written from the main builder");
        (this.plugin, this.decor, this.showroom, this.planner, this.sectionOf) = (plugin, decor, showroom, planner, sectionOf);
        shells = new(plugin, decor);
        airs = new(plugin, decor.CellOf, planner.Masters, (showroom.Cell, showroom.Origin));
    }

    /// <summary>The controller, once written.</summary>
    public FormKey Controller { get; private set; }

    /// <summary>Plans every theme, refuses what does not fit, then writes them all, and the controller with its lists.</summary>
    /// <param name="controller">FormID of the controller, which its script looks up by number (<see cref="Themes.ControllerId"/>).</param>
    /// <param name="delivered">What older saves may hold as hidden: <see cref="Delivered"/> by default, tests give their own.</param>
    /// <param name="levels">Writes the levels of detail, on what the themes and the older saves leave free. None by default.</param>
    /// <param name="rooms">Writes the rooms of the hall that may close, on everything the rest has decided, from the markers of the controller and those that start on. None by default.</param>
    public void Write(IReadOnlyList<Themes.Theme> files, FormKey controller, IReadOnlyList<Delivered.Group> delivered = null, DetailWriter levels = null,
        Func<IReadOnlySet<FormKey>, IReadOnlySet<FormKey>, HallRoomsWriter.Written> rooms = null)
    {
        delivered ??= Delivered.Read();
        var plans = planner.Plan(files, delivered);
        var alreadyOwned = plugin.Message("BSC_ThemeAlreadyOwned", "This is already part of the castle.");
        foreach (var plan in plans) themes.Add(Write(plan, alreadyOwned));
        shells.Write(showroom.Cell, showroom.Origin, delivered);
        airs.Write(themes.SelectMany(t => t.Plan.Elements.Zip(t.Elements).SelectMany(e => e.First.Airs.Select(a => new AirWriter.Air(a.Cell, t.Plan.Theme.Key, e.Second, a.Fog, a.Light)))),
            decor.Fixed("atmosphere", AirWriter.QuestId));
        var carried = themes.SelectMany(t => t.Carried).ToHashSet();
        WriteController(controller, levels?.Write(decor.Layers.Where(l => carried.Contains(l.Value))) ?? new([], []), rooms);
        showroom.WriteSelector(files.Select(t => t.Title).ToList(), planner.Elements);
        Summarize();
    }

    Written Write(ThemePlanner.ThemePlan plan, FormKey alreadyOwned)
    {
        var theme = plan.Theme;
        string id = $"BSC_Theme{theme.Key}";
        var scope = plugin.For(theme.Key, theme.Number);
        var set = scope.PlaceHidden(showroom.Cell, showroom.Origin, "marker:Showroom", id + "ShowroomMarker", disabled: theme.Number != 1).FormKey;
        var chosen = scope.Message(id + "Chosen", $"The castle now follows the {theme.Title}.");
        var references = new List<FormKey>();
        var markers = new List<FormKey>();
        var carried = new List<FormKey>();
        for (int i = 0; i < plan.Elements.Count; i++)
        {
            var element = plan.Elements[i];
            var (one, marker, layers) = Write(scope, theme, element, set, i < showroom.Layout.Stands.Length ? showroom.Layout.Stands[i] : null, alreadyOwned);
            references.Add(one);
            markers.Add(marker);
            carried.AddRange(layers);
        }
        foreach (var piece in theme.Dressing)
            Follow(scope.Place(showroom.Cell, $"showroom:dressing:{piece.Key}", scope.BaseOf(Mesh(piece.ToLayout())), piece.ToLayout().Position, piece.ToLayout().Rotation, piece.Scale), set, piece.Radius);

        var elements = scope.FormList("Elements", id + "Elements", references);
        var reference = scope.PlaceHidden(showroom.Cell, showroom.Origin, "theme", id + "Ref");
        reference.VirtualMachineAdapter = Scripts.Attach(ThemeScript, Scripts.Of("Number", theme.Number), Scripts.Of("Title", theme.Title), Scripts.Of("Elements", elements),
            Scripts.Of("Showroom", set), Scripts.Of("ChosenMessage", chosen));
        return new Written(plan, reference.FormKey, set, references, markers, carried);
    }

    /// <param name="stand">None while the showroom has fewer stands than the themes have elements.</param>
    (FormKey Reference, FormKey Marker, IReadOnlyList<FormKey> Layers) Write(PluginBuilder scope, Themes.Theme theme, ThemePlanner.ElementPlan plan, FormKey set, Stand stand, FormKey alreadyOwned)
    {
        var element = plan.Element;
        string id = $"BSC_Theme{theme.Key}{element.Key}";
        var marker = scope.PlaceHidden(showroom.Cell, showroom.Origin, "marker:" + element.Key, id + "Marker", disabled: true).FormKey;

        var layers = plan.Carries.Select(g => g.IsOriginal ? decor.Layers[g] : decor.Variant(g)).ToList();
        foreach (var copy in plan.Restyles)
            Follow(scope.Place(decor.CellOf(copy.Original.Cell), $"restyle:{element.Key}:{copy.Original.FormKey}", copy.Base, copy.Position, copy.Rotation, copy.Scale), marker);
        foreach (var relit in plan.Relights)
        {
            decor.Lights(relit.Light.Zone, planner.Lights[relit.Light.Zone]);
            var original = relit.Light.Reference;
            var copy = scope.Place(decor.CellOf(relit.Light.Cell), $"relight:{element.Key}:{relit.Light.FormKey}", relit.Base, original.Placement.Position, original.Placement.Rotation,
                original.Scale ?? 1);
            copy.Radius = relit.Radius;
            if (original.LightData?.DeepCopy() is { } light)
            {
                if (relit.Fade is { } fade) light.FadeOffset = fade;
                copy.LightData = light;
            }
            else if (relit.Fade is { } fade) copy.LightData = new LightData { FadeOffset = fade };
            Follow(copy, marker);
        }
        foreach (var piece in plan.Pieces)
        {
            var layout = Mesh(piece.Piece.ToLayout());
            var (room, name) = (decor.CellOf(piece.Cell), $"piece:{element.Key}:{piece.Piece.Key}");
            var placed = scope.Place(room, name, scope.BaseOf(layout), layout.Position, layout.Rotation, layout.Scale);
            Follow(placed, marker, piece.Piece.Radius);
            scope.Bypass(room, name, placed);
        }

        foreach (var thing in plan.Hides) decor.Hide(thing);
        var replaces = plan.Replaces.Select(f => decor.Fixtures[f]).ToList();
        var carries = scope.FormList("Carries" + element.Key, id + "Carries", layers);
        var hides = scope.FormList("Replaces" + element.Key, id + "Replaces", replaces);
        var needs = scope.FormList("Needs" + element.Key, id + "Needs", plan.Needs.Select(sectionOf).ToList());
        var reference = scope.PlaceHidden(showroom.Cell, showroom.Origin, "ref:" + element.Key, id + "Ref");
        reference.VirtualMachineAdapter = Scripts.Attach(ElementScript,
            scope.Priced($"Theme{theme.Key}{element.Key}", element.Title, element.Price, element.Text, "Buy", "Try it for two hours", "Not now").Concat(new[]
            {
                Scripts.Of("Theme", theme.Number),
                Scripts.Of("Marker", marker),
                Scripts.Of("Carries", carries),
                Scripts.Of("Replaces", hides),
                Scripts.Of("Needs", needs),
            }).ToArray());

        if (stand != null) Show(scope, element, id, reference.FormKey, set, stand, alreadyOwned);
        return (reference.FormKey, marker, layers);
    }

    /// <summary>The ledger that sells an element, and its sample, on its stand.</summary>
    void Show(PluginBuilder scope, Themes.Element element, string id, FormKey reference, FormKey set, Stand stand, FormKey alreadyOwned)
    {
        var (at, turn) = stand.LedgerAt(showroom.Origin);
        var book = scope.Activator("ledger:" + element.Key, id + "Ledger", element.Title, "Consult", LedgerModel, PluginBuilder.Bounds(-20, -14, 0, 20, 14, 6));
        var ledger = scope.Place(showroom.Cell, $"showroom:{element.Key}:ledger", book, at, turn, stand.LedgerScale, id + "LedgerRef");
        ledger.VirtualMachineAdapter = Scripts.Attach(StandScript, Scripts.Of("Element", reference), Scripts.Of("AlreadyOwned", alreadyOwned),
            Scripts.Of("ChangedMessage", showroom.Changed));
        Follow(ledger, set);
        foreach (var sample in element.Sample)
        {
            var (position, rotation) = stand.Place(sample, showroom.Origin);
            Follow(scope.Place(showroom.Cell, $"showroom:{element.Key}:{sample.Key}", scope.BaseOf(Mesh(sample.ToLayout())), position, rotation, sample.Scale), set, sample.Radius);
        }
    }

    /// <summary>The controller and its lists: every marker it decides, the fixtures among them, the layers that nothing carries, and the
    /// markers that the plugin starts on. Those of the levels of detail come after them, then the pairs of the rooms of the hall.</summary>
    void WriteController(FormKey key, DetailWriter.Written levels, Func<IReadOnlySet<FormKey>, IReadOnlySet<FormKey>, HallRoomsWriter.Written> rooms)
    {
        var sets = themes.Select(t => t.Showroom).ToList();
        var fixtures = decor.Fixtures.OrderBy(f => f.Key.Name, StringComparer.Ordinal).Select(f => f.Value).ToList();
        var carried = themes.SelectMany(t => t.Carried).Distinct().ToHashSet();
        var layers = decor.Layers.OrderBy(l => l.Key.Name, StringComparer.Ordinal).ToList();
        var shown = layers.Where(l => carried.Contains(l.Value)).Select(l => l.Value).ToList();
        var markers = sets.Concat(fixtures).Concat(themes.SelectMany(t => t.Markers)).Concat(shown).Concat(levels.Until).Concat(levels.Sets).ToList();
        var idle = layers.Where(l => l.Key.IsOriginal && !carried.Contains(l.Value)).Select(l => l.Value).ToList();
        var startsOn = sets.Take(1).Concat(fixtures).Concat(levels.Until).ToList();
        if (rooms?.Invoke(markers.ToHashSet(), startsOn.ToHashSet()) is { } pairs)
        {
            markers.AddRange(pairs.Markers);
            startsOn.AddRange(pairs.StartsOn);
        }

        var theme = plugin.Global("glob:DecorTheme", "BSC_DecorTheme", 1);
        var controller = plugin.PlaceHidden(showroom.Cell, showroom.Origin, key, "BSC_DecorThemesRef");
        controller.VirtualMachineAdapter = Scripts.Attach(ControllerScript,
            Scripts.Of("Theme", theme),
            Scripts.Of("Themes", plugin.FormList("Themes", "BSC_Themes", themes.Select(t => t.Reference))),
            Scripts.Of("Markers", plugin.FormList("ThemeMarkers", "BSC_ThemeMarkers", markers)),
            Scripts.Of("Fixtures", plugin.FormList("ThemeFixtures", "BSC_ThemeFixtures", fixtures)),
            Scripts.Of("IdleLayers", plugin.FormList("ThemeIdle", "BSC_ThemeIdleMarkers", idle)),
            Scripts.Of("StartsOn", plugin.FormList("ThemeStartsOn", "BSC_ThemeStartsOn", startsOn)),
            Scripts.Of("TryingMessage", plugin.Message("BSC_ThemeTrying", "For two hours, the castle shows it as if it were yours.")));
        Controller = controller.FormKey;
    }

    /// <summary>Per theme: what it brings and costs. Then what no theme shows: a note for the authors, not an error.</summary>
    void Summarize()
    {
        Console.WriteLine($"themes: {shells.Count} walls of the castle in {shells.Zones} zones that older saves may hide, {themes.Sum(t => t.Plan.Elements.Sum(e => e.Airs.Count))} rooms given another air");
        foreach (var written in themes)
        {
            var plan = written.Plan;
            var elements = plan.Elements;
            Console.WriteLine($"theme {plan.Theme.Number} {plan.Theme.Key} \"{plan.Theme.Title}\": {elements.Count} elements, {elements.Sum(e => e.Element.Price)} gold, "
                + $"{elements.Sum(e => e.Pieces.Count)} pieces, {elements.Sum(e => e.Restyles.Count)} restyled, {elements.Sum(e => e.Relights.Count)} relit, "
                + $"{elements.Sum(e => e.Carries.Count)} layers carried, {plan.Theme.Dressing.Length} dressing");
            foreach (var element in elements.Where(e => e.Needs.Count > 0)) Console.WriteLine($"  {element.Element.Key} needs {string.Join(" and ", element.Needs)}");
            foreach (var element in elements.Where(e => e.Element.Pending != null)) Console.WriteLine($"  pending: {element.Element.Key}: {element.Element.Pending}");
        }
        var carried = themes.SelectMany(t => t.Plan.Elements).SelectMany(e => e.Carries).ToHashSet();
        var restyled = themes.SelectMany(t => t.Plan.Elements).SelectMany(e => e.Restyles).Select(c => c.Original.FormKey).ToHashSet();
        var idle = decor.Groups.Where(g => g.IsOriginal && !carried.Contains(g)).ToList();
        var unseen = idle.SelectMany(decor.In).Count(p => !restyled.Contains(p.FormKey));
        Console.WriteLine($"themes: {idle.Count} layers of originals that no element carries, {unseen} of Lazz's pieces that no theme shows");
    }

    /// <summary>A model under meshes becomes a static whose model is given from inside the folder of meshes.</summary>
    public static Layout.Piece Mesh(Layout.Piece piece) =>
        PluginBuilder.IsMesh(piece.Base) && piece.Base.StartsWith(@"meshes\", StringComparison.OrdinalIgnoreCase) ? piece with { Base = piece.Base[@"meshes\".Length..] } : piece;

    static void Follow(PlacedObject piece, FormKey parent, float? radius = null)
    {
        if (radius != null) piece.Radius = radius;
        piece.EnableParent = PluginBuilder.Follow(parent);
    }
}
