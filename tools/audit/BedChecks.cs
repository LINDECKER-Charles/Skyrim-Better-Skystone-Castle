using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>People for hire who sleep near the same marker at the same hour never outnumber the places to lie down there that belong to them or
/// to one of their factions: the one left over wanders all night. Counted as if everyone were hired, hour by hour, places and not beds, since a
/// double bed sleeps two. Areas are told apart by their marker: two markers whose areas overlap are counted apart.</summary>
static class BedChecks
{
    /// Sleep template of the game: the actor lies down in a free bed of the area that it owns.
    static readonly FormKey SleepTemplate = FormKey.Factory("019717:Skyrim.esm");

    /// Furniture to lie down on, as the Creation Kit ticks it; seats have 0x40000000.
    const uint Sleeping = 0x80000000;

    /// <param name="hired">Actors of the people for hire.</param>
    public static void Run(PluginSet plugins, Report report, IReadOnlySet<FormKey> hired)
    {
        var nights = plugins.Main.Quests.SelectMany(q => q.Aliases).Where(a => hired.Contains(a.ForcedReference.FormKey))
            .SelectMany(a => a.PackageData.Select(p => (Actor: a.ForcedReference.FormKey, Package: plugins.Links.Resolve<IPackageGetter>(p.FormKey))))
            .Where(n => n.Package.PackageTemplate.FormKey == SleepTemplate)
            .Select(n => (n.Actor, Hours: Hours(n.Package).ToHashSet(), Area: AreaOf(n.Package)))
            .Where(n => n.Area.Marker != FormKey.Null)
            .GroupBy(n => n.Area).ToList();
        if (nights.Count == 0) return;

        var placed = Placed(plugins);
        foreach (var area in nights)
        {
            int sleepers = Enumerable.Range(0, 24).Max(hour => area.Where(n => n.Hours.Contains(hour)).Select(n => n.Actor).Distinct().Count());
            var owners = area.SelectMany(n => OwnersOf(plugins, n.Actor)).ToHashSet();
            int places = Places(plugins, placed, area.Key.Marker, area.Key.Radius, owners);
            if (sleepers > places) report.Problem($"{sleepers} people for hire sleep near {Name(plugins, area.Key.Marker)} at the same hour, with {places} places of theirs to lie down");
        }
    }

    static string Name(PluginSet plugins, FormKey marker) => plugins.Records.TryGetValue(marker, out var record) && record.EditorID != null ? $"{record.EditorID} ({marker})" : marker.ToString();

    static (FormKey Marker, float Radius) AreaOf(IPackageGetter package) =>
        package.Data.Values.OfType<IPackageDataLocationGetter>().Select(d => d.Location).Where(l => l.Target is ILocationTargetGetter)
            .Select(l => (((ILocationTargetGetter)l.Target).Link.FormKey, (float)l.Radius)).FirstOrDefault();

    /// <summary>Hours of the day the package runs at, from 0 to 23.</summary>
    public static IEnumerable<int> Hours(IPackageGetter package) =>
        package.ScheduleHour < 0 ? Enumerable.Range(0, 24)
            : Enumerable.Range(0, Math.Max(1, (int)Math.Ceiling(package.ScheduleDurationInMinutes / 60.0))).Select(h => (package.ScheduleHour + h) % 24);

    /// <summary>The actor itself and its factions: a bed may belong to either.</summary>
    static IEnumerable<FormKey> OwnersOf(PluginSet plugins, FormKey actor)
    {
        var npc = plugins.Links.Resolve<INpcGetter>(plugins.Links.Resolve<IPlacedNpcGetter>(actor).Base.FormKey);
        return npc.Factions.Select(f => f.Faction.FormKey).Append(npc.FormKey);
    }

    /// <summary>References by cell, the last plugin that changes one winning: our beds are references of the castle that we give an owner.</summary>
    static Dictionary<FormKey, Dictionary<FormKey, IPlacedObjectGetter>> Placed(PluginSet plugins)
    {
        var cells = new Dictionary<FormKey, Dictionary<FormKey, IPlacedObjectGetter>>();
        foreach (var cell in new[] { plugins.Castle, plugins.Main }.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()))
        {
            if (!cells.TryGetValue(cell.FormKey, out var known)) cells[cell.FormKey] = known = new();
            foreach (var reference in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>()) known[reference.FormKey] = reference;
        }
        return cells;
    }

    static int Places(PluginSet plugins, Dictionary<FormKey, Dictionary<FormKey, IPlacedObjectGetter>> placed, FormKey marker, float radius, IReadOnlySet<FormKey> owners)
    {
        var cell = placed.Values.FirstOrDefault(c => c.ContainsKey(marker));
        if (cell == null || cell[marker].Placement is not { } centre) return 0;
        return cell.Values.Where(r => r.Placement != null && owners.Contains(r.Owner.FormKey) && (r.Placement.Position - centre.Position).Magnitude <= radius)
            .Select(r => plugins.Links.TryResolve<IFurnitureGetter>(r.Base.FormKey, out var bed) ? bed : null)
            .Where(bed => bed != null && ((uint)bed.Flags & Sleeping) != 0)
            .Sum(bed => Math.Max(1, bed.Markers?.Count(m => m.Enabled) ?? 0));
    }
}
