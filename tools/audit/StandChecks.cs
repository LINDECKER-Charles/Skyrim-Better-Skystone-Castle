using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The piles on the stands of the showroom: the real pieces, that follow the marker of their element, and the same pieces in glass,
/// that follow a marker which only BSC_Showroom turns on.</summary>
static class StandChecks
{
    /// <summary>What a theme may show in the showroom, everything bought or nothing, and how poor a stand may be.</summary>
    /// <remarks>Each piece of glass costs a script and four native calls each time the room loads.</remarks>
    public const int MostGlass = CastleWorks.PileWriter.MostGlass, MostReferences = 600, MostLights = 8, FewestPieces = 3, FewestGlass = 3;

    const int Persistent = 0x400;
    const float SameSpot = 0.1f;

    /// <summary>Model of the platform of a large stand, and how far its ledger may be from its middle.</summary>
    public const string DaisModel = @"dlc01\dungeons\castle\platforms\casplatfree01.nif";
    const float DaisReach = 300;

    /// <summary>The glass markers of each theme, in the order of the themes, as the controller of the showroom lists them. Empty without it.</summary>
    public static IReadOnlyList<IReadOnlyList<FormKey>> GlassMarkers(PluginSet plugins)
    {
        var controller = plugins.Records.Values.OfType<IPlacedObjectGetter>().FirstOrDefault(p => p.Script(PileWriter.ControllerScript) != null);
        return controller == null ? [] : ListOf(plugins, controller.Script(PileWriter.ControllerScript).One("Casts")).Select(list => ListOf(plugins, list)).ToList();
    }

    static IReadOnlyList<FormKey> ListOf(PluginSet plugins, FormKey key) =>
        plugins.Records.TryGetValue(key, out var record) && record is IFormListGetter list ? list.Items.Select(i => i.FormKey).ToList() : [];

    public static void Run(ThemeContext themes)
    {
        var showroom = themes.Plugins.Main.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.EditorID == ShowroomChecks.Cell);
        if (showroom == null) return;
        var pieces = showroom.Persistent.Concat(showroom.Temporary).OfType<IPlacedObjectGetter>().ToList();
        if (!CheckController(themes, pieces)) return;
        var glass = GlassMarkers(themes.Plugins);
        if (glass.Count != themes.States.Themes.Count)
        {
            themes.Report.Problem($"the controller of the showroom lists the glass of {glass.Count} themes, not of {themes.States.Themes.Count}");
            return;
        }
        for (int i = 0; i < glass.Count; i++) CheckTheme(themes, themes.States.Themes[i], glass[i], pieces);
    }

    static bool CheckController(ThemeContext themes, IReadOnlyList<IPlacedObjectGetter> pieces)
    {
        var report = themes.Report;
        var controllers = themes.Carrying(PileWriter.ControllerScript).ToList();
        if (controllers.Count != 1)
        {
            report.Problem($"{controllers.Count} references carry {PileWriter.ControllerScript}, not one: nothing would turn to glass in the showroom");
            return false;
        }
        var controller = controllers[0];
        if (!themes.Plugins.Sources.LookedUpBy(PileWriter.ControllerScript).SequenceEqual([controller.FormKey.ID])) report.Problem($"{PileWriter.ControllerScript}.Get looks for another reference than {controller}");
        if ((controller.MajorRecordFlagsRaw & Persistent) == 0 || !themes.StartsOn(controller.FormKey) || controller.EnableParent != null || !pieces.Any(p => p.FormKey == controller.FormKey))
            report.Problem($"{controller} must be persistent, always enabled and in the showroom: the visit starts it");

        var script = controller.Script(PileWriter.ControllerScript);
        int stands = themes.States.Themes.Select(t => t.Elements.Count).DefaultIfEmpty().Max();
        var spots = ListOf(themes.Plugins, script.One("Spots"));
        if (spots.Count < stands || spots.Any(s => pieces.All(p => p.FormKey != s))) report.Problem($"the sign of a trial has {spots.Count} spots in the showroom for {stands} stands");
        var sign = pieces.FirstOrDefault(p => p.FormKey == script.One("TrialSign"));
        if (sign == null || themes.StartsOn(sign.FormKey) || (sign.MajorRecordFlagsRaw & Persistent) == 0) report.Problem("the sign of a trial must be a persistent reference of the showroom that starts disabled");
        return true;
    }

    static void CheckTheme(ThemeContext themes, ThemeStates.Theme theme, IReadOnlyList<FormKey> glass, IReadOnlyList<IPlacedObjectGetter> pieces)
    {
        var report = themes.Report;
        if (glass.Count != theme.Elements.Count)
        {
            report.Problem($"theme {theme.Key} has {glass.Count} glass markers for {theme.Elements.Count} elements");
            return;
        }
        var applied = themes.ControllerList("Markers").Concat(theme.Elements.Select(e => e.Marker)).ToHashSet();
        foreach (var marker in glass.Where(m => pieces.FirstOrDefault(p => p.FormKey == m) is not { } placed || themes.StartsOn(m) || (placed.MajorRecordFlagsRaw & Persistent) == 0 || applied.Contains(m)))
            report.Problem($"the glass marker {themes.Name(marker)} of theme {theme.Key} must be a persistent reference of the showroom that starts disabled and that no other script applies");
        foreach (var twice in glass.GroupBy(m => m).Where(g => g.Count() > 1)) report.Problem($"two elements of theme {theme.Key} share the glass marker {themes.Name(twice.Key)}");

        var followers = pieces.Where(p => p.EnableParent != null).ToLookup(p => p.EnableParent.Reference.FormKey);
        int real = followers[theme.Showroom].Count(), casts = 0;
        var lights = followers[theme.Showroom].Where(p => IsLight(themes, p)).ToList();
        var platforms = pieces.Where(p => p.Placement != null && themes.Plugins.Links.TryResolve<IStaticGetter>(p.Base.FormKey, out var shown)
            && string.Equals(shown.Model?.File.GivenPath, DaisModel, StringComparison.OrdinalIgnoreCase)).ToList();
        var ledgers = themes.Carrying(ShowroomChecks.StandScript).ToLookup(l => l.Script(ShowroomChecks.StandScript).One("Element"));
        for (int i = 0; i < glass.Count; i++)
        {
            var element = theme.Elements[i];
            var (pile, cast) = (followers[element.Marker].ToList(), followers[glass[i]].ToList());
            real += pile.Count;
            casts += cast.Count;
            lights.AddRange(pile.Where(p => IsLight(themes, p)));
            foreach (var piece in cast) CheckGlass(themes, piece, pile);
            foreach (var piece in pile.Where(p => !IsHarmless(themes, p)))
                report.Problem($"{piece} is on the stand of {theme.Key}.{element.Key} but its base is no static, light or tree: the player could use it");
            bool brings = element.Carries.Append(element.Marker).Any(m => themes.Plugins.Followers[m].Any());
            if (brings && (pile.Count < FewestPieces || cast.Count < FewestGlass))
                report.Problem($"the stand of {theme.Key}.{element.Key} looks empty: {pile.Count} pieces and {cast.Count} of glass, at least {FewestPieces} and {FewestGlass} are needed");
            else if (cast.Count > 0 && ledgers[element.Reference].FirstOrDefault()?.Placement is { } ledger
                && platforms.Select(s => s.Placement.Position).Where(s => Across(s, ledger.Position) < DaisReach).OrderBy(s => Across(s, ledger.Position)).Select(s => (P3Float?)s).FirstOrDefault() is { } platform
                && cast.All(p => BottomOf(themes, p) > platform.Z + PileMaker.EyeLevel))
                report.Problem($"the platform of {theme.Key}.{element.Key} looks empty: all of its glass hangs more than {PileMaker.EyeLevel} above it");
        }
        if (casts > MostGlass) report.Problem($"theme {theme.Key} has {casts} pieces of glass in the showroom, more than {MostGlass}");
        if (real + casts > MostReferences) report.Problem($"theme {theme.Key} has {real + casts} references in the showroom, more than {MostReferences}");
        if (lights.Count > MostLights) report.Problem($"theme {theme.Key} has {lights.Count} lights in the showroom, more than {MostLights}");
    }

    static float Across(P3Float one, P3Float other) => MathF.Sqrt((one.X - other.X) * (one.X - other.X) + (one.Y - other.Y) * (one.Y - other.Y));

    /// The floor of the cell for a piece without bounds: nothing is said against what cannot be measured.
    static float BottomOf(ThemeContext themes, IPlacedObjectGetter piece) =>
        piece.Placement is { } at && Geometry.BoxOf(piece.Base.FormKey, at.Position, at.Rotation, piece.Scale ?? 1, themes.Plugins.Links) is { } box ? box.Min.Z : float.MinValue;

    static bool IsHarmless(ThemeContext themes, IPlacedObjectGetter piece) =>
        themes.Plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(piece.Base.FormKey, out var shown) && shown is IStaticGetter or IMoveableStaticGetter or ILightGetter or ITreeGetter;

    static bool IsLight(ThemeContext themes, IPlacedObjectGetter piece) => themes.Plugins.Links.TryResolve<ILightGetter>(piece.Base.FormKey, out _);

    /// A piece of glass is a real piece of the same pile, in the pale stone of the casts, with the script that makes glass of it.
    static void CheckGlass(ThemeContext themes, IPlacedObjectGetter piece, IReadOnlyList<IPlacedObjectGetter> pile)
    {
        var report = themes.Report;
        if (piece.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)) report.Problem($"{piece} hides when the glass of its stand shows");
        if (piece.Script(PileWriter.GlassScript) == null) report.Problem($"{piece} would stay stone: it does not carry {PileWriter.GlassScript}");
        var stone = themes.Plugins.Main.TextureSets.First(t => t.EditorID == "BSC_CastStone").FormKey;
        if (!themes.Plugins.Links.TryResolve<IStaticGetter>(piece.Base.FormKey, out var shown) || shown.Model?.AlternateTextures is not { Count: > 0 } textures
            || textures.Any(t => t.NewTexture.FormKey != stone))
            report.Problem($"{piece} does not wear BSC_CastStone from end to end: BSC_GlassPiece cannot make glass of it");
        if (!pile.Any(p => p.Placement != null && piece.Placement != null && (p.Placement.Position - piece.Placement.Position).Magnitude < SameSpot
            && (p.Placement.Rotation - piece.Placement.Rotation).Magnitude < SameSpot && Math.Abs((p.Scale ?? 1) - (piece.Scale ?? 1)) < 0.01f))
            report.Problem($"{piece} is glass of nothing: no real piece of its stand is in its place");
    }
}
