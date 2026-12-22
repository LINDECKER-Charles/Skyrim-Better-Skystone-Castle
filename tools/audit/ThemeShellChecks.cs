using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The walls that the themes dress again. Whatever is bought, whichever theme the castle follows, solid ground is never missing: an element
/// that hides the walls of a zone shows a copy of each of them, the same model at the same place. And the controller has what it needs to wait
/// for the new walls before it takes the former ones away.</summary>
static class ThemeShellChecks
{
    const string Shell = nameof(CastleDecor.FixturePart.Shell);
    const float SameSpot = .01f, SameTurn = .0001f;

    public static void Run(ThemeContext themes)
    {
        foreach (var member in themes.Members) CheckMember(themes, member);
        foreach (var theme in themes.States.Themes)
            foreach (var twice in themes.Members.Where(m => m.Theme == theme).SelectMany(m => Hidden(themes, m).Select(f => (Fixture: f, Member: m))).GroupBy(h => h.Fixture).Where(g => g.Count() > 1))
                themes.Report.Problem($"theme {theme.Key} dresses the walls of {themes.States.Fixtures[twice.Key].Zone} twice: {string.Join(" and ", twice.Select(t => t.Member))}");
        foreach (var idle in themes.States.Shells.Keys.Except(themes.Members.SelectMany(m => m.Element.Carries)))
            themes.Report.Problem($"{themes.Name(idle)} is carried by no element: nothing would ever show those walls");
        CheckReference(themes);
    }

    /// <summary>The shell fixtures that an element hides.</summary>
    public static IEnumerable<FormKey> Hidden(ThemeContext themes, ThemeContext.Member member) =>
        member.Element.Replaces.Where(r => themes.States.Fixtures.TryGetValue(r, out var fixture) && fixture.Part == Shell);

    static void CheckMember(ThemeContext themes, ThemeContext.Member member)
    {
        var report = themes.Report;
        var hidden = Hidden(themes, member).ToDictionary(f => themes.States.Fixtures[f].Zone);
        var shown = member.Element.Carries.Where(themes.States.Shells.ContainsKey).ToLookup(s => themes.States.Shells[s].Zone);
        foreach (var marker in shown.SelectMany(s => s).Where(m => themes.States.Shells[m].Theme != member.Theme.Key)) report.Problem($"{member} carries {themes.Name(marker)}, the walls of another theme");
        foreach (var zone in shown.Where(s => !hidden.ContainsKey(s.Key))) report.Problem($"{member} shows walls in {zone.Key} without replacing Shell@{zone.Key}: they would stand in one another");
        foreach (var (zone, fixture) in hidden)
        {
            var copies = shown[zone].SelectMany(m => themes.Plugins.Followers[m]).Where(c => Solid(c)).ToLookup(c => Spot(themes, c));
            foreach (var wall in themes.Plugins.Followers[fixture])
                if (!copies[Spot(themes, wall)].Any(c => IsSameAs(c, wall)))
                    report.Problem($"{member} hides {wall}, a wall of {zone}, and shows no copy of it: the floor or a wall would be missing");
            // Two textures on one spot would flicker. The castle itself has a few walls twice, and so do their copies.
            var walls = themes.Plugins.Followers[fixture].ToLookup(w => Spot(themes, w));
            foreach (var twice in copies.Where(c => c.Count() > walls[c.Key].Count()))
                report.Problem($"{member} shows {twice.Count()} copies of one wall of {zone}: {string.Join(" and ", twice.Take(3))}");
        }
    }

    /// <summary>The marker of the castle's own walls in the zone of a shell marker.</summary>
    public static FormKey BareOf(ThemeContext themes, FormKey marker)
    {
        if (!themes.States.Shells.TryGetValue(marker, out var shell)) return marker;
        return themes.States.Fixtures.FirstOrDefault(f => f.Value.Part == Shell && f.Value.Zone == shell.Zone).Key;
    }

    /// It shows with its marker, neither hidden for good nor the other way round.
    static bool Solid(IPlacedObjectGetter copy) => !ThemeContext.IsHidden(copy) && !copy.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);

    /// <summary>What two walls that may replace one another have in common: the model, whatever its textures, and about the same place.</summary>
    public static (string Model, int X, int Y, int Z) Spot(ThemeContext themes, IPlacedObjectGetter wall)
    {
        string model = themes.Plugins.Links.TryResolve<IStaticGetter>(wall.Base.FormKey, out var still) ? still.Model?.File.GivenPath : null;
        var at = wall.Placement?.Position ?? default;
        return (model == null ? wall.Base.FormKey.ToString() : Shells.PathOf(model), (int)MathF.Round(at.X), (int)MathF.Round(at.Y), (int)MathF.Round(at.Z));
    }

    /// <summary>Same place, turn and scale.</summary>
    public static bool IsSameAs(IPlacedObjectGetter copy, IPlacedObjectGetter wall) =>
        (copy.Placement.Position - wall.Placement.Position).Magnitude <= SameSpot && (copy.Placement.Rotation - wall.Placement.Rotation).Magnitude <= SameTurn
        && MathF.Abs((copy.Scale ?? 1) - (wall.Scale ?? 1)) <= SameTurn;

    /// The reference that BSC_DecorThemes asks before it hides walls: its two lists go together, and every witness is a persistent piece that
    /// follows its marker.
    static void CheckReference(ThemeContext themes)
    {
        var report = themes.Report;
        var references = themes.Carrying(ShellWriter.Script).ToList();
        if (references.Count != 1)
        {
            report.Problem($"{references.Count} references carry {ShellWriter.Script}: the controller needs one");
            return;
        }
        var looked = themes.Plugins.Sources.LookedUpBy(ShellWriter.Script);
        if (looked.Count != 1 || looked[0] != references[0].FormKey.ID) report.Problem($"{references[0]} is not where {ShellWriter.Script}.Get() looks for it");
        var script = references[0].Script(ShellWriter.Script);
        var markers = themes.List(script.One("Markers")) ?? [];
        var witnesses = themes.List(script.One("Witnesses")) ?? [];
        var expected = themes.States.Shells.Keys.Concat(themes.States.Fixtures.Where(f => f.Value.Part == Shell).Select(f => f.Key)).ToHashSet();
        foreach (var missing in expected.Except(markers)) report.Problem($"{ShellWriter.Script}.Markers lacks {themes.Name(missing)}: its walls would go before the others stand");
        foreach (var stray in markers.Except(expected)) report.Problem($"{ShellWriter.Script}.Markers holds {themes.Name(stray)}, which is no marker of walls");
        if (markers.Count != witnesses.Count)
        {
            report.Problem($"{ShellWriter.Script} has {markers.Count} markers and {witnesses.Count} lists of witnesses");
            return;
        }
        var zones = themes.List(script.One("Zones")) ?? [];
        if (!zones.SequenceEqual(markers.Select(m => BareOf(themes, m)))) report.Problem($"{ShellWriter.Script}.Zones does not give the castle's own walls of the zone of each marker");
        for (int i = 0; i < markers.Count; i++)
        {
            var pieces = themes.List(witnesses[i]) ?? [];
            if (pieces.Count == 0) report.Problem($"{themes.Name(markers[i])} has no witness: the controller would not wait for its walls");
            foreach (var piece in pieces)
                if (!themes.Plugins.Records.TryGetValue(piece, out var record) || record is not IPlacedObjectGetter placed || (placed.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0
                    || placed.EnableParent?.Reference.FormKey != markers[i])
                    report.Problem($"the witness {themes.Name(piece)} of {themes.Name(markers[i])} is not a persistent piece that follows it");
        }
    }
}
