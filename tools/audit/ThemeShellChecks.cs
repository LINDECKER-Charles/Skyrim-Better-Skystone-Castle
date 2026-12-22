using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Fixture = CastleWorks.CastleDecor.Fixture;
using Part = CastleWorks.CastleDecor.FixturePart;

namespace CastleAudit;

/// <summary>A save made while a theme dressed the walls again loads on solid ground, and gets the castle back: what <see cref="Delivered"/> names is shown
/// by a marker again, no theme can take the castle's own walls away, and until they are back a spare wall stands on the spot of each, without any
/// script.</summary>
static class ThemeShellChecks
{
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
        CheckWayOut(themes);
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

    /// The marker is on in a save that hid the reference: a wall by <c>BSC_ThemeShells</c>, the rest by the controller.
    static void CheckDelivered(ThemeContext themes)
    {
        var fixtures = themes.ControllerList("Fixtures").ToHashSet();
        foreach (var (name, references) in themes.Rules.Delivered)
        {
            var (part, zone) = Delivered.Parse(name);
            if (part == Part.Shell && !themes.States.Walls.Values.Contains(zone))
                themes.Report.Problem($"{new Fixture(part, zone).EditorId} is gone: a save that turned it off keeps the walls of {zone} hidden");
            foreach (var key in references)
            {
                if (!themes.Plugins.Links.TryResolve<IPlacedObjectGetter>(key, out var placed)) continue; // A piece of ours that is no longer made.
                var parent = placed.EnableParent;
                if (parent == null || parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)) themes.Report.Problem($"{placed} of {name} follows no marker: a save that hid it never shows it again");
                else if (part == Part.Shell && !themes.States.Walls.ContainsKey(parent.Reference.FormKey) && !fixtures.Contains(parent.Reference.FormKey) && themes.StartsOn(parent.Reference.FormKey))
                    themes.Report.Problem($"{placed}, a wall of {zone}, follows {themes.Name(parent.Reference.FormKey)}: nothing turns that marker on in a save that hid the wall");
            }
        }
    }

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
        uint[] numbers = [ShellWriter.ReferenceId, ShellWriter.SparesId, ShellWriter.SpareWitnessesId, ShellWriter.WayOutId];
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
    static void CheckWayOut(ThemeContext themes)
    {
        var rooms = themes.Plugins.Main.EnumerateMajorRecords<ICellGetter>().Where(c => c.EditorID != null).ToList();
        if (rooms.FirstOrDefault(c => c.EditorID == "BSC_DeepArmory") is not { } armory) return;
        if (Looked(themes, ShellWriter.WayOutId) is not [var door, var way] || armory.Persistent.All(p => p.FormKey != door) || armory.Persistent.Any(p => p.FormKey == way) || !themes.Plugins.Records.ContainsKey(way))
            themes.Report.Problem("BSC_DeepArmoryWay does not name the door of the Deep Armory and a marker outside it: a save made there would have no floor");
    }
}
