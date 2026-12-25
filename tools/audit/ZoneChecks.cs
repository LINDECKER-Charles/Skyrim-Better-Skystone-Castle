using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The room markers and the portals: what the game does not draw. A piece outside every room is not drawn at all once the player is in one, and one on the wrong side of a portal goes with
/// what he does not see: each piece of the cell, of whichever plugin of ours, has to stand in one group of linked rooms. Whether the game then draws less is not for this check.</summary>
static class ZoneChecks
{
    static readonly FormKey RoomMarker = FormKey.Factory("00001F:Skyrim.esm"), PortalMarker = FormKey.Factory("000020:Skyrim.esm");

    /// <summary>Of the statics that the engine knows by their number: markers, that nobody sees.</summary>
    const uint LastMarker = 0x7FF;

    /// Boxes that share a face, and a portal on that face.
    const float Near = .5f;

    /// Further than this from every room, nobody comes: the models that scripts copy, and the ring of the former arcanaeum.
    const float Aside = 8192;

    /// <summary>One group of rooms that count as one.</summary>
    sealed record Room(IPlacedObjectGetter Marker, P3Float Low, P3Float High)
    {
        public int Group { get; set; } = -1;

        public bool Holds(P3Float at, float over = 0) =>
            at.X >= Low.X - over && at.X <= High.X + over && at.Y >= Low.Y - over && at.Y <= High.Y + over && at.Z >= Low.Z - over && at.Z <= High.Z + over;

        /// <summary>By how much two of them run into each other: negative when they are apart.</summary>
        public float Shares(Room other) => Math.Min(Math.Min(Math.Min(High.X, other.High.X) - Math.Max(Low.X, other.Low.X), Math.Min(High.Y, other.High.Y) - Math.Max(Low.Y, other.Low.Y)),
            Math.Min(High.Z, other.High.Z) - Math.Max(Low.Z, other.Low.Z));
    }

    public static void Run(PluginSet plugins, Report report)
    {
        foreach (var cell in plugins.Main.EnumerateMajorRecords<ICellGetter>())
        {
            var placed = plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).Where(c => c.FormKey == cell.FormKey)
                .SelectMany(c => c.Persistent.Concat(c.Temporary)).OfType<IPlacedObjectGetter>().Where(p => !p.IsDeleted && p.Placement != null).ToList();
            var rooms = placed.Where(p => p.Base.FormKey == RoomMarker).ToDictionary(p => p.FormKey, Read);
            var portals = placed.Where(p => p.Base.FormKey == PortalMarker).ToList();
            if (rooms.Count + portals.Count == 0) continue;
            int groups = Group(cell, rooms, report);
            foreach (var portal in portals) CheckPortal(cell, rooms, portal, report);
            int drawn = 0;
            foreach (var piece in placed.Where(p => IsDrawn(p) && rooms.Values.Any(r => r.Holds(p.Placement.Position, Aside))))
            {
                drawn++;
                var around = rooms.Values.Where(r => r.Holds(piece.Placement.Position)).Select(r => r.Group).ToHashSet();
                if (around.Count == 0) report.Problem($"{cell.EditorID}: {piece} at {piece.Placement.Position} stands in no room marker: the game never draws it from inside");
                else if (around.Count > 1 && !portals.Any(p => IsFrame(piece, p))) report.Problem($"{cell.EditorID}: {piece} at {piece.Placement.Position} stands on both sides of a portal");
            }
            report.Note($"{cell.EditorID}: {drawn} pieces in {rooms.Count} room markers, {groups} that the player sees apart, and {portals.Count} portals");
        }
    }

    static Room Read(IPlacedObjectGetter marker)
    {
        var (at, half) = (marker.Placement.Position, (marker.Primitive?.Bounds ?? default) / 2);
        return new(marker, at - half, at + half);
    }

    static int Group(ICellGetter cell, IReadOnlyDictionary<FormKey, Room> rooms, Report report)
    {
        int groups = 0;
        foreach (var start in rooms.Values.Where(r => r.Group < 0))
        {
            var next = new Stack<Room>([start]);
            var members = new List<Room>();
            while (next.TryPop(out var room))
            {
                if (room.Group >= 0) continue;
                room.Group = groups;
                members.Add(room);
                foreach (var link in room.Marker.LinkedRooms)
                {
                    if (!rooms.TryGetValue(link.FormKey, out var other)) report.Problem($"{cell.EditorID}: {room.Marker} is linked to {link.FormKey}, which is not a room of the cell");
                    else if (!other.Marker.LinkedRooms.Any(l => l.FormKey == room.Marker.FormKey)) report.Problem($"{cell.EditorID}: {room.Marker} is linked to {other.Marker}, which does not link back");
                    else
                    {
                        if (room.Shares(other) < -Near) report.Problem($"{cell.EditorID}: {room.Marker} is linked to {other.Marker}, and does not touch it");
                        next.Push(other);
                    }
                }
            }
            if (members.Count > 1 && members.Count(m => m.Marker.Unknown == 1) != 1) report.Problem($"{cell.EditorID}: {members.Count(m => m.Marker.Unknown == 1)} of the {members.Count} rooms linked to {start.Marker} lead the others, instead of one");
            groups++;
        }
        foreach (var room in rooms.Values)
        {
            if (room.Marker.Primitive?.Type != PlacedPrimitive.TypeEnum.Box || room.Marker.Placement.Rotation != default) report.Problem($"{cell.EditorID}: {room.Marker} is not a straight box");
            foreach (var other in rooms.Values.Where(o => o.Group > room.Group && o.Shares(room) > Near)) report.Problem($"{cell.EditorID}: {room.Marker} and {other.Marker} overlap, and are not linked");
        }
        return groups;
    }

    /// <summary>Upright, turned by a quarter at most, on the face that its two rooms share, and no wider than it.</summary>
    static void CheckPortal(ICellGetter cell, IReadOnlyDictionary<FormKey, Room> rooms, IPlacedObjectGetter portal, Report report)
    {
        string name = $"{cell.EditorID}: portal {portal.FormKey}";
        if (portal.Portals is not { Count: 1 } sides || !rooms.TryGetValue(sides[0].Origin.FormKey, out var from) || !rooms.TryGetValue(sides[0].Destination.FormKey, out var to))
        {
            report.Problem($"{name} does not join two rooms of the cell");
            return;
        }
        if (from.Group == to.Group) report.Problem($"{name} joins two rooms that already count as one");
        if (portal.Primitive is not { Type: PlacedPrimitive.TypeEnum.PortalBox } box)
        {
            report.Problem($"{name} has no opening");
            return;
        }
        var (at, turn) = (portal.Placement.Position, portal.Placement.Rotation.Z);
        var half = new P3Float((float)Math.Abs(Math.Cos(turn)) * box.Bounds.X / 2, (float)Math.Abs(Math.Sin(turn)) * box.Bounds.X / 2, box.Bounds.Z / 2);
        foreach (var room in new[] { from, to })
            if (!room.Holds(at - half, Near) || !room.Holds(at + half, Near))
                report.Problem($"{name} is not on the edge of {room.Marker}: one would see the other side through a wall, or not through the opening");
    }

    /// <summary>The arch around a portal belongs to both sides.</summary>
    static bool IsFrame(IPlacedObjectGetter piece, IPlacedObjectGetter portal)
    {
        var away = piece.Placement.Position - portal.Placement.Position;
        return Math.Abs(away.X) < Near && Math.Abs(away.Y) < Near;
    }

    static bool IsDrawn(IPlacedObjectGetter piece) =>
        !(piece.Base.FormKey.ID <= LastMarker && piece.Base.FormKey.ModKey == RoomMarker.ModKey) && (piece.Primitive == null || piece.Primitive.Type == PlacedPrimitive.TypeEnum.None);
}
