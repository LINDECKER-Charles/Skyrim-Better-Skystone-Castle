using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>What the sections close: doors of the castle, each one once. Lists what can be reached from outside with nothing built.</summary>
static class LockChecks
{
    public static void Run(PluginSet plugins, Report report)
    {
        var castle = new CastleMap(plugins.Castle, plugins.Main);
        var sections = PurchaseChecks.QuestScript(plugins).Many("Sections");
        var closing = sections.SelectMany(s => plugins.OnlyScript(s).Many("Doors").Select(door => (door, s))).ToLookup(x => x.door, x => x.s);
        foreach (var door in closing.Where(d => d.Count() > 1)) report.Problem($"door {door.Key} belongs to two sections");
        foreach (var door in closing.Where(d => !castle.HasDoor(d.Key))) report.Problem($"a section closes {door.Key}, which is not a door between two rooms");

        HashSet<FormKey> Open(params FormKey[] built) => castle.Reachable(door => closing[door].All(built.Contains));
        var start = Open();
        report.Note($"open at the start: {castle.Names(start)}");
        foreach (var section in sections)
        {
            var script = plugins.OnlyScript(section);
            var gained = Open(section).Except(start).ToList();
            report.Note($"  {script.Title()} ({script.Price()} gold): {(gained.Count > 0 ? castle.Names(gained) : "rooms inside an open cell")}");
        }
    }

    /// <summary>Cells of the castle and the doors between them.</summary>
    sealed class CastleMap
    {
        readonly Dictionary<FormKey, (FormKey Cell, FormKey Other)> doors = new();
        readonly Dictionary<FormKey, string> names = new();

        public CastleMap(params ISkyrimModGetter[] mods)
        {
            foreach (var cell in mods.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()))
            {
                // Null stands for the outside as a whole.
                var key = cell.Flags.HasFlag(Cell.Flag.IsInteriorCell) ? cell.FormKey : FormKey.Null;
                if (!key.IsNull) names[key] = cell.EditorID;
                foreach (var door in cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().Where(r => r.TeleportDestination != null))
                    doors[door.FormKey] = (key, door.TeleportDestination.Door.FormKey);
            }
        }

        public bool HasDoor(FormKey door) => doors.ContainsKey(door);

        public HashSet<FormKey> Reachable(Func<FormKey, bool> isOpen)
        {
            var seen = new HashSet<FormKey> { FormKey.Null };
            var queue = new Queue<FormKey>(seen);
            while (queue.TryDequeue(out var cell))
                foreach (var (door, (_, other)) in doors.Where(d => d.Value.Cell == cell && isOpen(d.Key)))
                    if (doors.TryGetValue(other, out var arrival) && seen.Add(arrival.Cell)) queue.Enqueue(arrival.Cell);
            return seen;
        }

        public string Names(IEnumerable<FormKey> cells) => string.Join(", ", cells.Where(c => !c.IsNull).Select(c => names[c]).Order());
    }
}
