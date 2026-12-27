using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The rooms of the Collection Hall that show with their patch: everything in one goes with it, each doorway that is a wall has a panel on every side that one can see and keeps
/// people out, the script finds the markers in the order of its tables, and nothing that the player fills is left behind a wall. The geometry is the one of <c>hallrooms.json</c>: see docs/mods/hall-rooms.md.</summary>
static class HallRoomsChecks
{
    const string Gallery = "BSC_CollectionHall";

    /// <summary>Where a piece is surely in a room: nearer to its walls, it may belong to a doorway.</summary>
    const float Inside = 30;

    /// <summary>L_NAVCUT.</summary>
    const uint NavCut = 49;

    /// <summary>What the name of a patch starts with, and the script of the chest of a collection.</summary>
    const string PatchPrefix = "BetterSkystoneCastle-", Vault = "BSC_CollectionVault";

    const float SameSpot = .5f, SameTurn = .001f, SameScale = .001f;

    /// <summary>Cosine between the way someone comes in and the way the reader of a lectern looks: 45 degrees at most by the main way in, a quarter turn by the others. The book of the whole hall was at 54
    /// degrees from the stairs of the castle, and looked turned away.</summary>
    const float Facing = .7f, Side = 0;

    const string RegisterStand = "BSC_RegisterStand";

    static readonly HashSet<string> Tiles = ["0056EB:Dawnguard.esm", "0056EA:Dawnguard.esm", "00F3EF:Dawnguard.esm"];
    const float HalfTile = 256;

    public static void Run(PluginSet plugins, Report report)
    {
        // Again, for its message: the other checks do without.
        var hall = HallRooms.Read(plugins.Main);
        if (hall == HallRooms.None)
        {
            report.Note("no room of the hall closes");
            return;
        }
        var plan = HallPlan.Read();
        var reference = (IPlacedObjectGetter)plugins.Records[hall.Reference.Value];
        var cell = plugins.Main.EnumerateMajorRecords<ICellGetter>().FirstOrDefault(c => c.EditorID == Gallery && c.Persistent.Any(p => p.FormKey == reference.FormKey));
        if (cell == null || !IsSteady(reference) || ThemeContext.IsHidden(reference)) report.Problem($"{reference} is not a persistent reference of the hall that follows nothing: its script would not run");
        if (cell == null) return;
        CheckNumbers(plugins, report, hall, plan, reference);
        CheckMarkers(plugins, report, hall);
        var placed = cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().Where(p => p.Placement != null).ToList();
        CheckRooms(report, hall, plan, placed, reference.Placement.Position);
        CheckWalls(report, hall, plan, placed, reference.Placement.Position);
        CheckHolders(plugins, report, hall, plan, cell.FormKey, reference.Placement.Position);
        CheckLecterns(plugins, report, plan, cell.FormKey, reference.Placement.Position);
        CheckChests(plugins, report, plan, cell.FormKey, reference.Placement.Position);
        report.Note($"{hall.Rooms.Count} rooms and {hall.Doorways.Count} doorways of the hall may close, {hall.Pairs.Count} pairs of a layer and a room");
    }

    static bool IsSteady(IPlacedObjectGetter placed) => (placed.MajorRecordFlagsRaw & RecordChecks.PersistentFlag) != 0 && placed.EnableParent == null;

    /// <summary>The tables of the script count the rooms and the doorways in the order of the plan, and the script finds itself by its number.</summary>
    static void CheckNumbers(PluginSet plugins, Report report, HallRooms hall, HallPlan plan, IPlacedObjectGetter reference)
    {
        if (reference.FormKey.ID != HallRoomsWriter.ReferenceId || !plugins.Sources.LookedUpBy(HallRooms.Script).Contains(reference.FormKey.ID)) report.Problem($"{reference} is not where {HallRooms.Script} looks for it");
        var (rooms, doorways) = (plan.Closable, plan.ClosingDoorways);
        if (!hall.Rooms.Select(r => r.Key).SequenceEqual(rooms.Where(r => !r.New).Select(r => r.Key))) report.Problem("the rooms of the hall are not in the order of the plan: the script would close others");
        if (!hall.Doorways.Select(d => (d.One, d.Other)).SequenceEqual(doorways.Where(d => !plan.IsNew(d)).Select(d => (d.Rooms[0], d.Rooms[1])))) report.Problem("the doorways of the hall are not in the order of the plan: the script would close others");
        for (int i = 0; i < hall.Rooms.Count; i++)
            if (hall.Rooms[i].Marker.ID != HallRoomsWriter.RoomsFirst + i) report.Problem($"the marker of the room {hall.Rooms[i].Key} is {hall.Rooms[i].Marker}, not {HallRoomsWriter.RoomsFirst + i:X6}");
        for (int i = 0; i < hall.Doorways.Count; i++)
            if (hall.Doorways[i].Marker.ID != HallRoomsWriter.DoorwaysFirst + i) report.Problem($"the marker of the doorway {hall.Doorways[i].One}-{hall.Doorways[i].Other} is {hall.Doorways[i].Marker}, not {HallRoomsWriter.DoorwaysFirst + i:X6}");
        var script = reference.Script(HallRooms.Script);
        foreach (var (property, id) in new[] { ("Rooms", HallRoomsWriter.RoomsId), ("Doorways", HallRoomsWriter.DoorwaysId), ("Visited", HallRoomsWriter.VisitedId) })
            if (script.One(property).ID != id) report.Problem($"{property} of {HallRooms.Script} is {script.One(property)}, not {id:X6}");
        foreach (var global in hall.Shows.Select(g => plugins.Records.GetValueOrDefault(g)).Where(g => g is not IGlobalShortGetter { Data: 1 })) report.Problem($"{global} does not start at 1: the guests would keep away from a room that shows until the script has run");
        if (plugins.Records.GetValueOrDefault(script.One("Chest")) is not IPlacedObjectGetter) report.Problem($"{reference} has no chest: what lies behind a wall would stay there");
    }

    /// <summary>Everything starts open, and nothing but the scripts turns a marker.</summary>
    static void CheckMarkers(PluginSet plugins, Report report, HallRooms hall)
    {
        foreach (var marker in hall.Markers.Concat(hall.Pairs.Keys))
            if (plugins.Records.GetValueOrDefault(marker) is not IPlacedObjectGetter placed || placed.Base.FormKey != PluginBuilder.Marker || !IsSteady(placed)) report.Problem($"{marker}, a marker of the rooms of the hall, is not a persistent XMarker that follows nothing");
            else if (!hall.Pairs.TryGetValue(marker, out var pair))
            {
                if (ThemeContext.IsHidden(placed)) report.Problem($"{placed} starts off: without its script, the hall would have a wall in a passage, or a room missing");
            }
            else if (plugins.Records.GetValueOrDefault(pair.Layer) is not IPlacedObjectGetter layer) report.Problem($"{placed} stands for {pair.Layer}, which does not exist");
            else if (ThemeContext.IsHidden(placed) != ThemeContext.IsHidden(layer)) report.Problem($"{placed} does not start as {layer}, the layer it stands for");
        foreach (var twice in hall.Pairs.GroupBy(p => p.Value).Where(g => g.Count() > 1)) report.Problem($"{twice.Count()} markers stand for {twice.Key.Layer} in the room {hall.Rooms[twice.Key.Room].Key}");
    }

    static bool IsOpposite(IPlacedObjectGetter piece) => piece.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent);

    /// <summary>What stands in a room goes with it, a light above all: a wall does not stop it.</summary>
    static void CheckRooms(Report report, HallRooms hall, HallPlan plan, IReadOnlyList<IPlacedObjectGetter> placed, P3Float origin)
    {
        var rooms = hall.Rooms.Select((r, i) => (r.Marker, r.Key, i)).ToDictionary(r => r.Marker, r => r.Key);
        foreach (var (marker, pair) in hall.Pairs) rooms[marker] = hall.Rooms[pair.Room].Key;
        var doorways = hall.Doorways.Select(d => d.Marker).ToHashSet();
        foreach (var piece in placed.Where(p => !HallRoomsWriter.IsMarker(p) && p.CollisionLayer != NavCut))
        {
            var at = piece.Placement.Position - origin;
            var parent = piece.EnableParent?.Reference.FormKey ?? default;
            if (doorways.Contains(parent)) continue; // CheckWalls
            string follows = rooms.GetValueOrDefault(parent);
            if (follows != null && IsOpposite(piece)) report.Problem($"{piece} shows once the room {follows} is closed");
            string stands = Tiles.Contains(piece.Base.FormKey.ToString()) ? plan.RoomOfTile(at.X, at.Y, HalfTile * (piece.Scale ?? 1))
                : plan.Rooms.Where(r => !r.New).FirstOrDefault(r => r.Inside.Depth(at.X, at.Y) > Inside)?.Key;
            if (stands == null && !Tiles.Contains(piece.Base.FormKey.ToString())) continue;
            if (stands != null && hall.Rooms.All(r => r.Key != stands)) stands = null;
            if (follows != stands) report.Problem($"{piece} at {at.X:0}, {at.Y:0} {(stands == null ? "is in a part of the hall that never closes" : $"is in the room {stands}")} and {(follows == null ? "does not go with it" : $"goes with the room {follows}")}");
        }
    }

    /// <summary>Nothing brings out what is in a chest or on a stand of a room that closes: only the chest of a collection may stand there, in a room of its own patch, for it goes with that patch and never
    /// without. Whatever the plugin that places it.</summary>
    static void CheckHolders(PluginSet plugins, Report report, HallRooms hall, HallPlan plan, FormKey cell, P3Float origin)
    {
        foreach (var plugin in plugins.Ours)
            foreach (var piece in plugin.EnumerateMajorRecords<ICellGetter>().Where(c => c.FormKey == cell).SelectMany(c => c.Persistent.Concat(c.Temporary)).Where(p => p.Placement != null && !p.IsDeleted))
            {
                if (Holders.KindOf(plugins, piece) is not { } kind) continue;
                var at = piece.Placement.Position - origin;
                string where = plan.Doorways.FirstOrDefault(d => hall.Doorways.Any(h => h.One == d.Rooms[0] && h.Other == d.Rooms[1]) && d.Holds(at.X, at.Y))?.Key, room = plan.RoomAt(at.X, at.Y);
                if (where == null && hall.Rooms.All(r => r.Key != room)) continue;
                if (where == null && plan[room].Patch is { } patch && plugin.ModKey.Name == PatchPrefix + patch && piece is IPlacedObjectGetter { VirtualMachineAdapter: { } adapter }
                    && adapter.Scripts.Any(s => plugins.Sources.Extends(s.Name, Vault))) continue;
                report.Problem($"{piece}, a {kind} of {plugin.ModKey}, stands in {(where == null ? $"the room {room}" : $"the doorway {where}")}: what the player puts there would stay behind a wall");
            }
    }

    /// <summary>Whoever comes into a room sees the book of its register: nearly straight on from the way in, the doorway from the room before it, or for the first room the stairs of the castle. Any other way
    /// in, another door of the castle or a doorway that leads round, may see it from the side, never from behind. What comes back from a room further on is not looked at.</summary>
    static void CheckLecterns(PluginSet plugins, Report report, HallPlan plan, FormKey cell, P3Float origin)
    {
        foreach (var plugin in plugins.Ours)
            foreach (var lectern in Standing(plugin, cell).Where(IsLectern))
            {
                var at = lectern.Placement.Position - origin;
                if (plan.RoomAt(at.X, at.Y) is not { } room) continue;
                bool first = true;
                foreach (var (key, way) in WaysInto(plan, room))
                {
                    // The reader stands at -Y of the model, and looks the other way.
                    var (sin, cos) = MathF.SinCos(lectern.Placement.Rotation.Z);
                    float x = at.X - way[0], y = at.Y - way[1];
                    if (x * sin + y * cos < (first ? Facing : Side) * MathF.Sqrt(x * x + y * y))
                        report.Problem($"{lectern}, a lectern of {plugin.ModKey}, {(first ? "does not show its book" : "turns its back")} to whoever comes into the room {room} by {key}");
                    first = false;
                }
            }
    }

    /// <summary>Whoever comes into a room by its main way sees the lock of the chest of the collection, never its back.</summary>
    static void CheckChests(PluginSet plugins, Report report, HallPlan plan, FormKey cell, P3Float origin)
    {
        foreach (var plugin in plugins.Ours)
            foreach (var chest in Standing(plugin, cell).Where(p => p.VirtualMachineAdapter?.Scripts.Any(s => plugins.Sources.Extends(s.Name, Vault)) == true))
            {
                var at = chest.Placement.Position - origin;
                if (plan.RoomAt(at.X, at.Y) is not { } room || WaysInto(plan, room).FirstOrDefault() is not { Key: { } key } way) continue;
                // Its lock is at +Y of the model.
                var (sin, cos) = MathF.SinCos(chest.Placement.Rotation.Z);
                if ((way.At[0] - at.X) * sin + (way.At[1] - at.Y) * cos < 0) report.Problem($"{chest}, a chest of {plugin.ModKey}, turns its back to whoever comes into the room {room} by {key}");
            }
    }

    static IEnumerable<IPlacedObjectGetter> Standing(ISkyrimModGetter plugin, FormKey cell) => plugin.EnumerateMajorRecords<ICellGetter>().Where(c => c.FormKey == cell)
        .SelectMany(c => c.Persistent.Concat(c.Temporary)).OfType<IPlacedObjectGetter>().Where(p => p.Placement != null && !p.IsDeleted);

    /// The one of the whole hall is an activator that looks like the others: its script tells it.
    static bool IsLectern(IPlacedObjectGetter placed) => placed.Base.FormKey == Lectern.Model || placed.VirtualMachineAdapter?.Scripts.Any(s => s.Name == RegisterStand) == true;

    /// <returns>The main one first.</returns>
    static IEnumerable<(string Key, float[] At)> WaysInto(HallPlan plan, string room)
    {
        string Other(HallPlan.Doorway doorway) => doorway.Rooms[0] == room ? doorway.Rooms[1] : doorway.Rooms[0];
        return plan.Entrances.Where(e => e.Room == room).Select(e => (e.Key, e.At))
            .Concat(plan.Doorways.Where(d => d.Rooms.Contains(room) && plan[Other(d)].Parent != room).OrderBy(d => Other(d) == plan[room].Parent ? 0 : 1).Select(d => (d.Key, d.At)));
    }

    static void CheckWalls(Report report, HallRooms hall, HallPlan plan, IReadOnlyList<IPlacedObjectGetter> placed, P3Float origin)
    {
        foreach (var (marker, one, other) in hall.Doorways)
        {
            var doorway = plan.Doorways.First(d => d.Rooms[0] == one && d.Rooms[1] == other);
            var followers = placed.Where(p => p.EnableParent?.Reference.FormKey == marker).ToList();
            var walls = followers.Where(IsOpposite).ToList();
            int arches = followers.Count(p => !IsOpposite(p) && p.Base.FormKey.ToString() == HallPlan.Arch);
            if (arches == 0) report.Problem($"{doorway.Key}: its arch does not follow it: it would show in the wall");
            foreach (string room in plan.Faces(doorway))
            {
                var panel = plan.Closing(doorway, room);
                if (!walls.Any(w => w.Base.FormKey.ToString() is HallPlan.Panel or HallPlan.WindowPanel && (w.Placement.Position - origin - panel.Position).Magnitude < SameSpot
                    && MathF.Abs(MathF.IEEERemainder(w.Placement.Rotation.Z - panel.Rotation.Z, 2 * MathF.PI)) < SameTurn && MathF.Abs((w.Scale ?? 1) - panel.Scale) < SameScale))
                    report.Problem($"{doorway.Key}: no wall closes it on the side of {room}");
            }
            var boxes = placed.Where(p => p.CollisionLayer == NavCut && (p.Placement.Position - origin is var at) && MathF.Abs(at.X - doorway.At[0]) < SameSpot && MathF.Abs(at.Y - doorway.At[1]) < SameSpot).ToList();
            if (boxes.Count != 1 || boxes[0].EnableParent?.Reference.FormKey != marker || !IsOpposite(boxes[0])) report.Problem($"{doorway.Key}: people would walk into its wall, or never through it: one box must keep them out, that shows with the wall");
            else if (boxes[0].Primitive?.Bounds is not { } size || size.X < doorway.Width || size.Y < doorway.Depth
                || MathF.Abs(MathF.IEEERemainder(boxes[0].Placement.Rotation.Z - doorway.Turn * MathF.PI / 180, MathF.PI)) > SameTurn) report.Problem($"{doorway.Key}: the box that keeps people out does not fill the passage");
        }
    }
}
