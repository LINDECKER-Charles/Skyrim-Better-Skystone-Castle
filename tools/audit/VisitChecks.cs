using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The visits of the guests to the gallery: everyone goes there by day, few at a time, along ways that never break off and that pass every place to stop.
/// Whether their feet can follow is for <c>tools/navmesh -Check</c>.</summary>
static class VisitChecks
{
    const string Gallery = "BSC_CollectionHall", StopStart = "BSC_GalleryStop_";

    /// Patrol template of the game: from one marker to the next, along the links without a keyword.
    static readonly FormKey PatrolTemplate = FormKey.Factory("017723:Skyrim.esm");
    static readonly FormKey SleepTemplate = FormKey.Factory("019717:Skyrim.esm");

    /// <summary>Most guests who may be in the gallery at once: the rest of the castle has to stay alive.</summary>
    public const int Crowd = 4;

    public static void Run(PluginSet plugins, Report report)
    {
        var household = (IQuestGetter)plugins.Records[PurchaseChecks.QuestScript(plugins).One("Household")];
        var days = household.Aliases.ToLookup(a => a.ForcedReference.FormKey, a => a.PackageData.Select(p => (IPackageGetter)plugins.Records[p.FormKey]).ToList());
        var inside = plugins.Main.EnumerateMajorRecords<ICellGetter>().Where(c => c.EditorID == Gallery).SelectMany(c => c.Persistent.Concat(c.Temporary)).Select(r => r.FormKey).ToHashSet();
        var stops = plugins.Records.Values.OfType<IPlacedObjectGetter>().Where(r => r.EditorID?.StartsWith(StopStart, StringComparison.Ordinal) == true).ToDictionary(r => r.FormKey, r => r);
        var passed = new HashSet<FormKey>();
        var crowds = new int[24];
        foreach (var room in household.Script("BSC_Household").Many("Rooms"))
        {
            // One guest at a time lives in a room: the hours of its candidates count once.
            var busy = new HashSet<int>();
            foreach (var guest in plugins.OnlyScript(room).Many("Guests"))
            {
                var day = days[guest].SelectMany(d => d).ToList();
                var visits = day.Where(p => HouseholdChecks.Places(p).Concat(Stops(plugins, p)).Any(stops.ContainsKey)).ToList();
                if (!visits.Any(p => p.PackageTemplate.FormKey == PatrolTemplate)) report.Problem($"{plugins.Records[guest]} never visits the gallery");
                var nights = day.Where(p => p.PackageTemplate.FormKey == SleepTemplate && p.ScheduleHour >= 0).SelectMany(BedChecks.Hours).ToHashSet();
                foreach (var visit in visits)
                {
                    if (visit.ScheduleHour < 0) report.Problem($"{visit} has no hours: {plugins.Records[guest]} would never leave the gallery");
                    else if (BedChecks.Hours(visit).Any(nights.Contains)) report.Problem($"{visit} keeps {plugins.Records[guest]} from sleeping");
                    busy.UnionWith(BedChecks.Hours(visit));
                    passed.UnionWith(Stops(plugins, visit));
                }
            }
            foreach (int hour in busy) crowds[hour]++;
        }
        if (crowds.Max() is > Crowd and var most) report.Problem($"{most} guests visit the gallery at {Array.IndexOf(crowds, most)}:00, with room for {Crowd}");

        foreach (var package in plugins.Main.Packages.Where(p => p.PackageTemplate.FormKey == PatrolTemplate)) CheckWay(plugins, report, package);
        foreach (var stop in stops.Values)
        {
            if (!inside.Contains(stop.FormKey)) report.Problem($"{stop} is not in the gallery");
            if (!passed.Contains(stop.FormKey)) report.Problem($"{stop}: no guest passes there");
        }
        report.Note($"{passed.Count} places where guests stop in the gallery, {crowds.Max()} guests there at most, from {Array.FindIndex(crowds, c => c > 0)}:00 to {Array.FindLastIndex(crowds, c => c > 0) + 1}:00");
    }

    /// Someone who reaches a marker without patrol data does not stop there, and one without a link ends the way.
    static void CheckWay(PluginSet plugins, Report report, IPackageGetter package)
    {
        var stops = Stops(plugins, package).ToList();
        if (stops.Count < 2) report.Problem($"{package} is a patrol that goes nowhere");
        foreach (var stop in stops.Select(s => plugins.Records.GetValueOrDefault(s) as IPlacedObjectGetter).Where(s => s != null && s.Patrol == null)) report.Problem($"{package}: nobody stops at {stop}, which has no patrol data");
        if (stops.Count > 0 && Next(plugins, stops[^1]) != stops[0]) report.Problem($"{package}: the way breaks off at {plugins.Records.GetValueOrDefault(stops[^1])?.ToString() ?? stops[^1].ToString()}");
    }

    /// <summary>Markers of a patrol, from the first one along the links. None for another package.</summary>
    public static IEnumerable<FormKey> Stops(PluginSet plugins, IPackageGetter package)
    {
        var known = new HashSet<FormKey>();
        foreach (var target in package.Data.Values.OfType<IPackageDataTargetGetter>().Select(d => d.Target).OfType<IPackageTargetSpecificReferenceGetter>())
            for (var stop = target.Reference.FormKey; !stop.IsNull && known.Add(stop); stop = Next(plugins, stop)) yield return stop;
    }

    static FormKey Next(PluginSet plugins, FormKey stop) => plugins.Links.TryResolve<IPlacedObjectGetter>(stop, out var marker)
        ? marker.LinkedReferences.FirstOrDefault(l => l.KeywordOrReference.IsNull)?.Reference.FormKey ?? default : default;
}
