using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Fixture = CastleWorks.CastleDecor.Fixture;
using Part = CastleWorks.CastleDecor.FixturePart;

namespace CastleAudit;

/// <summary>A save made while a theme dressed the walls again loads on solid ground, and gets the castle back: what <see cref="Delivered"/> names keeps the
/// marker that shows it again, no theme can take the castle's own walls away, and until they are back a spare wall stands on the spot of each, without any
/// script.</summary>
static class ThemeShellChecks
{
    /// <summary>What the rooms take out of the castle follows it: it is never on.</summary>
    const string Gone = "BSC_GoneMarker";

    const float SameSpot = .01f, SameTurn = .0001f;
    const int Far = Exterior.FullLod | Exterior.VisibleWhenDistant;

    public static void Run(ThemeContext themes)
    {
        CheckDelivered(themes);
        foreach (var marker in themes.States.Walls.Keys.Concat(themes.States.Spares.Keys))
            if (!themes.StartsOn(marker) || (themes.Plugins.Records[marker].MajorRecordFlagsRaw & RecordChecks.PersistentFlag) == 0)
                themes.Report.Problem($"{themes.Name(marker)} is not a persistent marker that starts on: a save loads without the floor that follows it");
        var spares = themes.States.Spares.ToDictionary(s => s.Value, s => s.Key);
        foreach (var (marker, zone) in themes.States.Walls)
        {
            var walls = themes.Plugins.Followers[marker].Where(w => !themes.States.Witnesses.Contains(w.FormKey) || w.FormKey.ModKey == themes.Plugins.Castle.ModKey).ToList();
            if (zone == Catalog.DeepArmory || walls.Count == 0) continue;
            if (!spares.TryGetValue(zone, out var spare)) themes.Report.Problem($"no spare wall carries the player in {zone} while a save loads that hides those of the castle");
            else CheckSpares(themes, zone, walls, themes.Plugins.Followers[spare].ToList());
        }
        CheckNames(themes);
        CheckScript(themes);
        CheckWaysOut(themes);
    }

    /// The controller, and any other script, turns off what it finds in its lists.
    static void CheckNames(ThemeContext themes)
    {
        var script = new HashSet<FormKey> { new(themes.Plugins.Main.ModKey, ShellWriter.SparesId) };
        foreach (var reference in themes.Carrying(ShellWriter.Script)) script.Add(reference.Script(ShellWriter.Script).One("Markers"));
        foreach (var list in themes.Plugins.Main.FormLists.Where(l => !script.Contains(l.FormKey)))
            foreach (var marker in list.Items.Select(i => i.FormKey).Where(i => themes.States.Walls.ContainsKey(i) || themes.States.Spares.ContainsKey(i)).Distinct())
                themes.Report.Problem($"{Owner(themes, list)} names {themes.Name(marker)}: nothing may take the walls of the castle away");
    }

    static string Owner(ThemeContext themes, IFormListGetter list) =>
        themes.Members.FirstOrDefault(m => m.Script.One("Carries") == list.FormKey || m.Script.One("Replaces") == list.FormKey)?.ToString() ?? list.EditorID;

    /// A reference whose marker was off when a save was made keeps a disabled state of its own there. Cut from that marker, or given to another, it stays hidden for ever: nothing else
    /// tells it to show. And the marker itself must be one that a script turns on when no theme needs it off.
    static void CheckDelivered(ThemeContext themes)
    {
        var plugins = themes.Plugins;
        var applied = themes.ControllerList("Markers").Concat(themes.ControllerList("IdleLayers")).ToHashSet();
        var fixtures = themes.ControllerList("Fixtures").ToHashSet();
        var gone = plugins.Main.EnumerateMajorRecords<IPlacedObjectGetter>().Where(p => p.EditorID == Gone).Select(p => p.FormKey).ToHashSet();
        foreach (var group in themes.Rules.Delivered)
        {
            var id = new FormKey(plugins.Main.ModKey, group.Id);
            // Those of a mod that has no patch any more, and the pieces of ours that are no longer made, are in no save.
            var left = group.References.Where(r => plugins.Links.TryResolve<IPlacedObjectGetter>(r, out _)).Select(r => plugins.Links.Resolve<IPlacedObjectGetter>(r)).ToList();
            if (left.Count == 0 && group.Fixture?.Part != Part.Shell) continue;
            if (!plugins.Records.TryGetValue(id, out var marker) || marker.EditorID != group.Marker)
                themes.Report.Problem($"{group.Marker} is gone from {id}: a save that turned it off keeps the {left.Count} pieces behind it hidden");
            else if (!(themes.States.Walls.ContainsKey(id) || applied.Contains(id) && (themes.States.Layers.ContainsKey(id) || fixtures.Contains(id))))
                themes.Report.Problem($"nothing turns {group.Marker} on again: a save that turned it off keeps the {left.Count} pieces behind it hidden");
            foreach (var placed in left)
            {
                var parent = placed.EnableParent;
                if (parent != null && (parent.Reference.FormKey == id && !parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent) || gone.Contains(parent.Reference.FormKey)) || IsTakenOut(placed)) continue;
                string problem = $"{placed} no longer follows {group.Marker}: a save that hid it with that marker never shows it again";
                if (themes.Rules.Draft && placed.FormKey.ModKey != plugins.Main.ModKey && placed.FormKey.ModKey != plugins.Castle.ModKey) themes.Report.Note(problem + ". Run tools/supports.ps1");
                else themes.Report.Problem(problem);
            }
        }
    }

    /// The rooms take it away on purpose.
    static bool IsTakenOut(IPlacedObjectGetter placed) => placed.EnableParent == null && ThemeContext.IsHidden(placed);

    static void CheckSpares(ThemeContext themes, string zone, IReadOnlyList<IPlacedObjectGetter> walls, IReadOnlyList<IPlacedObjectGetter> spares)
    {
        var bySpot = spares.Where(s => !ThemeContext.IsHidden(s) && !s.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)).ToLookup(Spot);
        var outside = themes.Zones.Contains(zone) && themes.Zones[zone].Cell == Exterior.World;
        foreach (var wall in walls)
        {
            var there = bySpot[Spot(wall)].Where(s => IsSameAs(s, wall)).ToList();
            // The castle has a few walls twice on one spot, of which one is drawn from afar.
            if (there.Count < walls.Count(w => Spot(w) == Spot(wall) && IsSameAs(w, wall))) themes.Report.Problem($"{wall}, a wall of {zone}, has no spare one on its spot: a save that hid it loads without it");
            else if (outside && !there.Any(s => (s.MajorRecordFlagsRaw & Far) == (wall.MajorRecordFlagsRaw & Far))) themes.Report.Problem($"{there[0]} is not seen from as far as {wall}, whose place it holds");
        }
        if (outside)
        {
            var told = themes.Plugins.Followers[walls[0].EnableParent.Reference.FormKey].Where(w => (w.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) != 0).Select(w => Exterior.GridOf(w.Placement.Position)).ToHashSet();
            foreach (var cell in walls.Select(w => Exterior.GridOf(w.Placement.Position)).Distinct().Where(c => !told.Contains(c)))
                themes.Report.Problem($"no witness for the walls of {zone} in the cell {cell}: the spare ones would go before they stand");
        }
        if (spares.Count > walls.Count) themes.Report.Problem($"{zone} has {spares.Count} spare walls for {walls.Count}: some stand where the castle has none");
    }

    /// <summary>What two walls that hold one place have in common: the very same static, hence the same textures, and about the same place.</summary>
    static (FormKey Base, int X, int Y, int Z) Spot(IPlacedObjectGetter wall)
    {
        var at = wall.Placement?.Position ?? default;
        return (wall.Base.FormKey, (int)MathF.Round(at.X), (int)MathF.Round(at.Y), (int)MathF.Round(at.Z));
    }

    /// <summary>Same place, turn and scale.</summary>
    static bool IsSameAs(IPlacedObjectGetter one, IPlacedObjectGetter other) =>
        (one.Placement.Position - other.Placement.Position).Magnitude <= SameSpot && (one.Placement.Rotation - other.Placement.Rotation).Magnitude <= SameTurn
        && MathF.Abs((one.Scale ?? 1) - (other.Scale ?? 1)) <= SameTurn;

    /// The script reads its lists side by side, and takes spare walls away once the witnesses of both stand.
    static void CheckScript(ThemeContext themes)
    {
        var report = themes.Report;
        var references = themes.Carrying(ShellWriter.Script).ToList();
        if (references.Count != 1)
        {
            report.Problem($"{references.Count} references carry {ShellWriter.Script}: a save needs one to get its walls back");
            return;
        }
        uint[] numbers = [ShellWriter.ReferenceId, ShellWriter.SparesId, ShellWriter.SpareWitnessesId, ShellWriter.WaysOutId];
        if (!themes.Plugins.Sources.LookedUpBy(ShellWriter.Script).Order().SequenceEqual(numbers) || references[0].FormKey.ID != ShellWriter.ReferenceId)
            report.Problem($"{ShellWriter.Script} does not look for its reference and its lists where the works put them");
        var script = references[0].Script(ShellWriter.Script);
        var markers = themes.List(script.One("Markers")) ?? [];
        var own = themes.List(script.One("Witnesses")) ?? [];
        var spares = Looked(themes, ShellWriter.SparesId) ?? [];
        var told = Looked(themes, ShellWriter.SpareWitnessesId) ?? [];
        foreach (var missing in themes.States.Walls.Keys.Except(markers)) report.Problem($"{ShellWriter.Script}.Markers lacks {themes.Name(missing)}: a save that hid its walls keeps them hidden");
        foreach (var stray in markers.Except(themes.States.Walls.Keys)) report.Problem($"{ShellWriter.Script}.Markers holds {themes.Name(stray)}, which is no marker of the castle's walls");
        foreach (var missing in themes.States.Spares.Keys.Except(spares)) report.Problem($"nothing takes {themes.Name(missing)} away: its walls stay in those of the castle");
        if (own.Count != spares.Count || told.Count != spares.Count || spares.Count > markers.Count
            || spares.Where((s, i) => themes.States.Spares.GetValueOrDefault(s) is not { } zone || zone != themes.States.Walls.GetValueOrDefault(markers[i])).Any())
        {
            report.Problem($"the lists of {ShellWriter.Script} do not go side by side: spare walls would go while others stand");
            return;
        }
        for (int i = 0; i < spares.Count; i++)
        {
            var (mine, extra) = (Witnesses(themes, own[i], markers[i]), Witnesses(themes, told[i], spares[i]));
            if (mine.Count == 0 || mine.Count != extra.Count || mine.Zip(extra).Any(p => p.First == null || p.Second == null || Spot(p.First) != Spot(p.Second)))
                report.Problem($"the witnesses of {themes.Name(markers[i])} and of {themes.Name(spares[i])} are not persistent pieces that follow them, on the same spots");
        }
    }

    /// <returns>Null for each that is not a persistent piece that follows the marker.</returns>
    static IReadOnlyList<IPlacedObjectGetter> Witnesses(ThemeContext themes, FormKey list, FormKey marker) => (themes.List(list) ?? []).Select(w =>
        themes.Plugins.Records.GetValueOrDefault(w) is IPlacedObjectGetter placed && (placed.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) != 0 && placed.EnableParent?.Reference.FormKey == marker ? placed : null).ToList();

    static IReadOnlyList<FormKey> Looked(ThemeContext themes, uint id) => themes.List(new FormKey(themes.Plugins.Main.ModKey, id));

    /// Whoever saved in the Deep Armory before it was built again must not stay there.
    static void CheckWaysOut(ThemeContext themes)
    {
        var ways = Looked(themes, ShellWriter.WaysOutId).Chunk(2).ToList();
        foreach (string name in ShellWriter.Rebuilt)
            if (themes.Plugins.Main.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.EditorID == name) is { } room && room.Persistent.Any(IsDoor)
                && ways.Count(w => w.Length == 2 && room.Persistent.Any(p => p.FormKey == w[0] && IsDoor(p)) && room.Persistent.All(p => p.FormKey != w[1]) && themes.Plugins.Records.ContainsKey(w[1])) != 1)
                themes.Report.Problem($"BSC_WaysOut does not name the door of {name} and a marker outside it: a save made there would have no floor");

        static bool IsDoor(IPlacedGetter placed) => placed is IPlacedObjectGetter { TeleportDestination: not null };
    }
}
