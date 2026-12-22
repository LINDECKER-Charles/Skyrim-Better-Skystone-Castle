using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The walls that a theme dresses again outside. The castle is seen from the road and walked upon: a copy is seen from as far as its
/// original, both zones change together, only walls go, and the controller can tell that the new ones stand before the former ones go.</summary>
static class FacadeChecks
{
    const int Persistent = (int)RecordChecks.PersistentFlag, Kept = Persistent | Exterior.FullLod | Exterior.VisibleWhenDistant;

    public static void Run(ThemeContext themes)
    {
        var bare = themes.States.Fixtures.Where(f => f.Value.Part == nameof(CastleDecor.FixturePart.Shell) && themes.Zones.Contains(f.Value.Zone) && themes.Zones[f.Value.Zone].Cell == Exterior.World)
            .ToDictionary(f => f.Key, f => f.Value.Zone);
        foreach (var member in themes.Members)
        {
            var hidden = ThemeShellChecks.Hidden(themes, member).Where(bare.ContainsKey).ToList();
            if (hidden.Count > 0 && hidden.Count < bare.Count)
                themes.Report.Problem($"{member} dresses the walls of {string.Join(", ", hidden.Select(h => bare[h]))} and not of {string.Join(", ", bare.Keys.Except(hidden).Select(h => bare[h]))}: the outside changes all at once");
        }
        foreach (var marker in bare.Keys)
        {
            foreach (var wall in themes.Plugins.Followers[marker]) CheckWall(themes, wall);
            foreach (var shell in themes.States.Shells.Where(s => s.Value.Zone == bare[marker]))
                CheckCopies(themes, themes.Plugins.Followers[marker].ToList(), themes.Plugins.Followers[shell.Key].ToList());
        }
        CheckNames(themes, bare.Keys.SelectMany(m => themes.Plugins.Followers[m]).Select(w => w.FormKey).ToHashSet());
        CheckWitnesses(themes, bare);
    }

    /// <summary>A door, a button or a piece that a script moves would be gone with its marker.</summary>
    static void CheckWall(ThemeContext themes, IPlacedObjectGetter wall)
    {
        if (!themes.Plugins.Links.TryResolve<IStaticGetter>(wall.Base.FormKey, out _) || wall.TeleportDestination != null || wall.VirtualMachineAdapter != null)
            themes.Report.Problem($"{wall} would go with the walls outside, and is no mere wall");
    }

    /// <summary>What looks for a wall (a script, a quest, a linked reference, something that follows it) would find it gone. Only the lists of witnesses may
    /// name one: they are there to ask whether it stands. A cell also gives the links of what it holds, which speaks for itself.</summary>
    static void CheckNames(ThemeContext themes, IReadOnlySet<FormKey> walls)
    {
        var told = themes.Carrying(ShellWriter.Script).SelectMany(r => themes.List(r.Script(ShellWriter.Script).One("Witnesses")) ?? []).ToHashSet();
        foreach (var record in new[] { themes.Plugins.Castle, themes.Plugins.Main }.SelectMany(m => m.EnumerateMajorRecords()).Where(r => r is not (ICellGetter or IWorldspaceGetter) && !told.Contains(r.FormKey)))
            foreach (var wall in record.EnumerateFormLinks().Select(l => l.FormKey).Where(walls.Contains).Distinct())
                themes.Report.Problem($"{record} names the wall {wall}, which goes when a theme dresses the outside");
    }

    static void CheckCopies(ThemeContext themes, IReadOnlyList<IPlacedObjectGetter> walls, IReadOnlyList<IPlacedObjectGetter> copies)
    {
        var bySpot = copies.ToLookup(c => ThemeShellChecks.Spot(themes, c));
        foreach (var wall in walls.Where(w => w.FormKey.ModKey == themes.Plugins.Castle.ModKey))
        {
            // The castle has a few walls twice on one spot, one of them drawn from afar. None at all is told by ThemeShellChecks.
            var there = bySpot[ThemeShellChecks.Spot(themes, wall)].Where(c => ThemeShellChecks.IsSameAs(c, wall)).ToList();
            if (there.Count > 0 && !there.Any(c => IsSeenLike(c, wall))) themes.Report.Problem($"{there[0]} is not seen from as far as {wall}, whose place it takes");
        }
    }

    /// A witness is persistent whatever its original is.
    static bool IsSeenLike(IPlacedObjectGetter copy, IPlacedObjectGetter wall)
    {
        int asked = wall.MajorRecordFlagsRaw & Kept, has = copy.MajorRecordFlagsRaw & Kept;
        return has == asked || has == (asked | Persistent);
    }

    static void CheckWitnesses(ThemeContext themes, IReadOnlyDictionary<FormKey, string> bare)
    {
        var report = themes.Report;
        if (themes.Carrying(ShellWriter.Script).ToList() is not [var reference]) return; // Told by ThemeShellChecks.
        var script = reference.Script(ShellWriter.Script);
        if (!(themes.List(script.One("Outside")) ?? []).ToHashSet().SetEquals(bare.Keys)) report.Problem($"{ShellWriter.Script}.Outside does not name the walls outside: the controller would take them for a room");
        if (script.One("World") != Exterior.WorldKey) report.Problem($"{ShellWriter.Script}.World is not the world of the castle");

        var markers = themes.List(script.One("Markers")) ?? [];
        var lists = themes.List(script.One("Witnesses")) ?? [];
        if (markers.Count != lists.Count) return;
        var witnesses = markers.Zip(lists).GroupBy(p => p.First).ToDictionary(g => g.Key, g => (themes.List(g.First().Second) ?? []).Select(w => themes.Plugins.Records.GetValueOrDefault(w) as IPlacedObjectGetter)
            .Where(w => w?.Placement != null).ToList());
        foreach (var (marker, zone) in bare)
        {
            if (!witnesses.TryGetValue(marker, out var stand)) continue;
            foreach (var wall in themes.Plugins.Followers[marker].Where(w => (w.MajorRecordFlagsRaw & Persistent) != 0 && !stand.Any(s => s.FormKey == w.FormKey)))
                report.Problem($"{wall} tells nobody that it stands: the controller must know every wall of {zone} that is drawn from afar");
            var told = stand.Where(s => s.FormKey.ModKey != themes.Plugins.Castle.ModKey).GroupBy(s => Exterior.GridOf(s.Placement.Position)).ToDictionary(g => g.Key, g => g.Count());
            foreach (var cell in themes.Plugins.Followers[marker].Where(w => (w.MajorRecordFlagsRaw & Persistent) == 0).GroupBy(w => Exterior.GridOf(w.Placement.Position)))
                if (told.GetValueOrDefault(cell.Key) < Math.Min(ShellWriter.CellWitnesses, cell.Count()))
                    report.Problem($"{told.GetValueOrDefault(cell.Key)} witnesses for the {cell.Count()} walls of {zone} in the cell {cell.Key}: the controller would not know that they stand");
            foreach (var shell in themes.States.Shells.Where(s => s.Value.Zone == zone && witnesses.ContainsKey(s.Key)))
                if (stand.Count != witnesses[shell.Key].Count || stand.Zip(witnesses[shell.Key]).Any(p => !ThemeShellChecks.IsSameAs(p.First, p.Second)))
                    report.Problem($"the witnesses of {themes.Name(shell.Key)} do not go one by one with those of {themes.Name(marker)}");
        }
    }
}
