using CastleScenery;
using CastleWorks;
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
                CheckRooms(plugins, report, plugins.Records[guest], day, visits, stops);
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

    /// <summary>A room of the hall may be a wall in a game: whoever goes there waits for the global that tells whether it shows, and has somewhere else to spend the same hours. The first
    /// package that may run is the one that does, so what always shows comes after.</summary>
    static void CheckRooms(PluginSet plugins, Report report, Mutagen.Bethesda.Plugins.Records.IMajorRecordGetter guest, IReadOnlyList<IPackageGetter> day, IReadOnlyList<IPackageGetter> visits, IReadOnlyDictionary<FormKey, IPlacedObjectGetter> stops)
    {
        if (plugins.Hall == HallRooms.None) return;
        var plan = HallPlan.Read();
        var origin = ((IPlacedObjectGetter)plugins.Records[plugins.Hall.Reference.Value]).Placement.Position;
        var order = day.Select(p => p.FormKey).ToList();
        var always = visits.Where(v => RoomsOf(v).All(r => r < 0) && WaitsFor(v).Count == 0).ToDictionary(v => v.FormKey);
        foreach (var visit in visits.Where(v => !always.ContainsKey(v.FormKey)))
        {
            var (rooms, waits) = (RoomsOf(visit), WaitsFor(visit));
            if (rooms.Count > 1) report.Problem($"{visit} leads through several rooms of the hall that may close apart: {guest} would walk into a wall");
            else if (!rooms.SetEquals(waits)) report.Problem($"{visit} leads {guest} to {Named(rooms)} of the hall and waits for {Named(waits)} to show");
            foreach (int hour in BedChecks.Hours(visit).Where(h => !always.Any(a => order.IndexOf(a.Key) > order.IndexOf(visit.FormKey) && BedChecks.Hours(a.Value).Contains(h))))
                report.Problem($"{visit}: {guest} has nowhere to go at {hour}:00 in the hall when that room does not show");
        }

        string Named(IEnumerable<int> rooms) => rooms.Any(r => r >= 0) ? string.Join(", ", rooms.Where(r => r >= 0).Select(r => plugins.Hall.Rooms[r].Key)) : "no room";

        // By place in the lists of the hall; -1 for a part of it that always shows.
        HashSet<int> RoomsOf(IPackageGetter visit) => HouseholdChecks.Places(visit).Concat(Stops(plugins, visit)).Where(stops.ContainsKey).Select(s => stops[s].Placement.Position - origin)
            .Select(at => plan.Rooms.FirstOrDefault(r => r.Inside.Depth(at.X, at.Y) > 0)?.Key).Select(key => plugins.Hall.Rooms.ToList().FindIndex(r => r.Key == key)).ToHashSet();

        HashSet<int> WaitsFor(IPackageGetter visit) => visit.Conditions.OfType<IConditionFloatGetter>().Where(c => c.CompareOperator == CompareOperator.EqualTo && c.ComparisonValue == 1).Select(c => c.Data)
            .OfType<IGetGlobalValueConditionDataGetter>().Select(d => plugins.Hall.Shows.ToList().IndexOf(d.Global.Link.FormKey)).Where(r => r >= 0).ToHashSet();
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
