using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleNavmesh;

/// <summary>The guests of the castle can walk from their beds to every place of our rooms that their day leads to, and nothing private lies on their way. What is
/// not bought yet stays closed, except what their package or their own room waits for.</summary>
sealed class VisitCheck
{
    const string Household = "BSC_HouseholdQuest", Guest = "Guest", GuestRoom = "BSC_GuestRoom";

    /// <summary>Rooms where no guest has any business, on their way or at the end of it.</summary>
    public static readonly IReadOnlySet<string> Private = new HashSet<string>(StringComparer.Ordinal)
        { "BSC_DeepArmory", "BSC_GreatLibrary", "BSC_CraftingWing", "BSC_Showroom", "BSC_VipQuarters" };

    /// <param name="Owned">Global that is 1 once it is bought.</param>
    /// <param name="Shown">Marker that it turns on: the boxes that follow it stand there until then.</param>
    /// <param name="Doors">Load doors that stay closed until then.</param>
    sealed record Section(FormKey Owned, FormKey Shown, IReadOnlyList<FormKey> Doors);

    readonly ISkyrimModGetter mod;
    readonly RoomReader reader;
    readonly IReadOnlyDictionary<FormKey, IPackageGetter> packages;
    readonly Dictionary<FormKey, ICellGetter> cells = new();
    readonly Dictionary<FormKey, (FormKey Cell, IPlacedGetter Reference)> placed = new();
    readonly IReadOnlyList<(FormKey Cell, string Room, Shape Shape)> shapes;
    readonly IReadOnlyList<Section> sections;
    readonly IReadOnlySet<FormKey> shown;
    readonly IReadOnlyDictionary<FormKey, IReadOnlyList<Cut>> boxes;
    readonly HallRooms hall;

    /// <summary>What people walk around while a doorway of the hall is a wall, by its marker.</summary>
    readonly IReadOnlyDictionary<string, IReadOnlyList<Cut>> walls;
    readonly List<string> problems = new();

    VisitCheck(ISkyrimModGetter mod, ISkyrimModGetter castle, RoomReader rooms)
    {
        (this.mod, reader, packages) = (mod, rooms, mod.Packages.ToDictionary(p => p.FormKey, p => p));
        var meshes = new Dictionary<FormKey, (FormKey Cell, string Room, Shape Shape)>();
        foreach (var cell in new[] { castle, mod }.SelectMany(m => m.Cells.Records).SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells))
        {
            cells[cell.FormKey] = cell;
            foreach (var reference in cell.Persistent.Concat(cell.Temporary)) placed[reference.FormKey] = (cell.FormKey, reference);
            foreach (var mesh in cell.NavigationMeshes.Where(m => m.Data is { Triangles.Count: > 0 })) meshes[mesh.FormKey] = (cell.FormKey, cell.EditorID, Shape.Of(mesh.Data));
        }
        shapes = meshes.Values.ToList();
        sections = placed.Values.Select(p => p.Reference).OfType<IPlacedObjectGetter>().Where(p => p.VirtualMachineAdapter != null).SelectMany(p => p.VirtualMachineAdapter.Scripts)
            .Where(s => !One(s, "Owned").IsNull && !One(s, "Shown").IsNull).Select(s => new Section(One(s, "Owned"), One(s, "Shown"), Many(s, "Doors"))).ToList();
        // A new game: whatever a purchase opens is still closed.
        var seen = shapes.Select(s => (s.Cell, s.Room)).Distinct().ToDictionary(s => s.Cell, s => rooms.Scenes.Shown(s.Room));
        shown = seen.Values.SelectMany(s => s).Select(r => r.FormKey).ToHashSet();
        boxes = seen.ToDictionary(s => s.Key, s => Cut.Among(s.Value));
        hall = HallRooms.Read(mod);
        var doorways = hall.Doorways.Select(d => d.Marker).ToHashSet();
        walls = Cut.Among(placed.Values.Select(p => p.Reference).OfType<IPlacedObjectGetter>().Where(p => p.EnableParent is { } parent && doorways.Contains(parent.Reference.FormKey) && parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent)))
            .GroupBy(c => c.Parent).ToDictionary(g => g.Key, g => (IReadOnlyList<Cut>)g.ToList());
        foreach (var (marker, one, other) in hall.Doorways.Where(d => !walls.ContainsKey(d.Marker.ToString()))) problems.Add($"{one}-{other}: nothing keeps people from the wall that stands there while one of these rooms does not show");
    }

    /// <returns>Problems found, none when all is well.</returns>
    public static IReadOnlyList<string> Run(ISkyrimModGetter mod, ISkyrimModGetter castle, RoomReader rooms)
    {
        if (mod.Quests.FirstOrDefault(q => q.EditorID == Household) is not { } household) return [];
        var check = new VisitCheck(mod, castle, rooms);
        var guests = household.Aliases.Where(a => a.Name?.StartsWith(Guest, StringComparison.Ordinal) == true && check.placed.ContainsKey(a.ForcedReference.FormKey)).ToList();
        foreach (var guest in guests) check.Check(guest);
        if (check.longest.Place != null)
            Console.WriteLine($"{guests.Count} guests, {check.visited.Count} places of our rooms on their way, the farthest {check.longest.Length:0} from a bed: {check.longest.Place}. Ways: {string.Join("; ", check.crossed)}");
        return check.problems;
    }

    readonly HashSet<FormKey> visited = new();
    readonly SortedSet<string> crossed = new(StringComparer.Ordinal);
    readonly Dictionary<string, Walk> walks = new();
    (float Length, string Place) longest;

    void Check(IQuestAliasGetter guest)
    {
        var (home, person) = placed[guest.ForcedReference.FormKey];
        var bed = new Spot(home, At(person));
        var room = placed.Values.Select(p => p.Reference).OfType<IPlacedObjectGetter>().SelectMany(p => p.VirtualMachineAdapter?.Scripts ?? []).Where(s => s.Name == GuestRoom)
            .FirstOrDefault(s => Many(s, "Guests").Contains(person.FormKey));
        var quarters = room == null || !placed.TryGetValue(One(room, "Quarters"), out var section) ? default : ((IPlacedObjectGetter)section.Reference).VirtualMachineAdapter.Scripts.Select(s => One(s, "Owned")).FirstOrDefault(k => !k.IsNull);
        foreach (var package in guest.PackageData.Select(p => packages.GetValueOrDefault(p.FormKey)).Where(p => p != null))
            foreach (var place in Places(package).Where(p => cells[placed[p].Cell].FormKey.ModKey == mod.ModKey))
            {
                string name = $"{placed[place].Reference.EditorID ?? place.ToString()} ({guest.Name}, {package.EditorID})";
                if (Private.Contains(cells[placed[place].Cell].EditorID))
                {
                    problems.Add($"{name}: no guest goes to {cells[placed[place].Cell].EditorID}");
                    continue;
                }
                var bought = package.Conditions.OfType<IConditionFloatGetter>().Where(c => c.CompareOperator == CompareOperator.EqualTo && c.ComparisonValue == 1).Select(c => c.Data)
                    .OfType<IGetGlobalValueConditionDataGetter>().Select(d => d.Global.Link.FormKey).Append(quarters).ToHashSet();
                foreach (var rooms in Ways(bought)) Follow(name + (rooms.Count == 0 ? "" : $", by {string.Join(", ", rooms.Order(StringComparer.Ordinal))}"), bed, new(placed[place].Cell, At(placed[place].Reference)), place, bought, rooms);
            }
    }

    /// <summary>The fewest rooms of the hall that may show when a package runs: none of them, or, when it waits for one, those on each way that leads to it from what always shows. Every other
    /// doorway is a wall. More rooms only open more ways.</summary>
    IReadOnlyList<IReadOnlySet<string>> Ways(IReadOnlySet<FormKey> waits)
    {
        var ways = new List<IReadOnlySet<string>>();
        var closable = hall.Rooms.Select(r => r.Key).ToHashSet();
        foreach (var (_, room) in hall.Rooms.Where((_, i) => waits.Contains(hall.Shows[i]))) From(room, []);
        return ways.Count == 0 ? [new HashSet<string>()] : ways.DistinctBy(w => string.Join(",", w.Order(StringComparer.Ordinal))).ToList();

        void From(string room, IReadOnlyList<string> behind)
        {
            if (!closable.Contains(room)) ways.Add(behind.ToHashSet());
            else if (!behind.Contains(room))
                foreach (var next in hall.Doorways.Where(d => d.One == room || d.Other == room).Select(d => d.One == room ? d.Other : d.One)) From(next, [.. behind, room]);
        }
    }

    void Follow(string name, Spot bed, Spot place, FormKey marker, IReadOnlySet<FormKey> bought, IReadOnlySet<string> open)
    {
        var walk = WalkFrom(bed, bought, open);
        if (!walk.Starts) problems.Add($"{name}: the guest stands away from the floor, at {bed.At.X:0}, {bed.At.Y:0}, {bed.At.Z:0}");
        else if (walk.To(place) is not { } way) problems.Add($"{name}: no way leads there from the bed of the guest, at {place.At.X:0}, {place.At.Y:0}, {place.At.Z:0}");
        else
        {
            visited.Add(marker);
            foreach (var through in new[] { Through(way), Through(WalkFrom(bed, bought, open, hidden: true).To(place)) })
            {
                if (through.FirstOrDefault(Private.Contains) is { } room) problems.Add($"{name}: the way there goes through {room}");
                crossed.Add(string.Join(" > ", through));
            }
            if (way.Length > longest.Length) longest = (way.Length, name);
        }
    }

    /// The cells on the way, the one of the start left out.
    IReadOnlyList<string> Through((float Length, IReadOnlyList<FormKey> Doors)? way) => way?.Doors.Select(d => cells[reader.Doors[reader.Doors[d].Other].Cell].EditorID).ToList() ?? [];

    /// One walk for all that starts at the same bed with the same rooms bought.
    /// <param name="rooms">The rooms of the hall that show, among those that may close.</param>
    /// <param name="hidden">With the doors that a script shows or hides later on: a shorter way may open.</param>
    Walk WalkFrom(Spot bed, IReadOnlySet<FormKey> bought, IReadOnlySet<string> rooms, bool hidden = false)
    {
        string name = $"{bed}{hidden}{string.Join(",", rooms.Order(StringComparer.Ordinal))};{string.Join(",", bought.Select(b => b.ToString()).Order(StringComparer.Ordinal))}";
        if (walks.TryGetValue(name, out var known)) return known;
        var (open, closed) = (sections.Where(s => bought.Contains(s.Owned)).ToList(), sections.Where(s => !bought.Contains(s.Owned)).ToList());
        var opened = open.Select(s => s.Shown.ToString()).ToHashSet();
        var shut = closed.SelectMany(s => s.Doors).ToHashSet();
        var closing = hall.Doorways.Where(d => !Shows(d.One) || !Shows(d.Other)).SelectMany(d => walls.GetValueOrDefault(d.Marker.ToString(), [])).ToList();
        var home = hall.Reference is { } reference ? placed[reference].Cell : default;
        var doors = reader.Doors.Where(d => (hidden || shown.Contains(d.Key)) && !shut.Contains(d.Key)).ToDictionary(d => d.Key, d => d.Value);
        return walks[name] = new(shapes.Select(s => new Floor(s.Cell, s.Room, s.Shape, boxes[s.Cell].Where(b => b.Parent == null || !opened.Contains(b.Parent)).Concat(s.Cell == home ? closing : []).ToList())).ToList(), doors, bed);

        bool Shows(string room) => rooms.Contains(room) || hall.Rooms.All(r => r.Key != room);
    }

    /// <summary>The references that a package leads to: its place, and every marker of a patrol, from the first one along the links.</summary>
    IEnumerable<FormKey> Places(IPackageGetter package)
    {
        var known = new HashSet<FormKey>();
        foreach (var data in package.Data.Values)
            if (data is IPackageDataLocationGetter { Location.Target: ILocationTargetGetter near }) known.Add(near.Link.FormKey);
            else if (data is IPackageDataTargetGetter { Target: IPackageTargetSpecificReferenceGetter first })
                for (var stop = first.Reference.FormKey; placed.ContainsKey(stop) && known.Add(stop);) stop = Next(placed[stop].Reference);
        return known.Where(placed.ContainsKey);

        static FormKey Next(IPlacedGetter stop) => stop is IPlacedObjectGetter marker ? marker.LinkedReferences.FirstOrDefault(l => l.KeywordOrReference.IsNull)?.Reference.FormKey ?? default : default;
    }

    static Vector3 At(IPlacedGetter reference)
    {
        var at = reference switch { IPlacedObjectGetter thing => thing.Placement.Position, IPlacedNpcGetter person => person.Placement.Position, _ => throw new InvalidOperationException($"{reference} stands nowhere") };
        return new(at.X, at.Y, at.Z);
    }

    static FormKey One(IScriptEntryGetter script, string property) => script.Properties.OfType<IScriptObjectPropertyGetter>().FirstOrDefault(p => p.Name == property)?.Object.FormKey ?? default;

    static IReadOnlyList<FormKey> Many(IScriptEntryGetter script, string property) =>
        script.Properties.OfType<IScriptObjectListPropertyGetter>().FirstOrDefault(p => p.Name == property)?.Objects.Select(o => o.Object.FormKey).ToList() ?? [];
}
