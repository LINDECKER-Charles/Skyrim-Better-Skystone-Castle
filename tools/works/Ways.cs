using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The ways that people walk in the castle and outside, whose navigation meshes are the castle's: they stay as they are, and a box of
/// layer L_NAVCUT under each piece of a theme makes people walk around it as long as it shows. In the rooms of this mod, <c>tools/navmesh</c>
/// works the floor out around the pieces instead.</summary>
sealed class Ways
{
    /// What one steps over, and how high over the floor a body reaches.
    const float Step = 24, Reach = 140;

    /// What a box adds around a piece, for the shoulders of those who walk by, and under it, down to the low side of a slope.
    const float Beside = 16, UnderOutside = 96, UnderInside = 32;

    /// How far a piece may reach over the edge of the walkable floor: in a fire pit that people already walk around, a box would only widen the pit.
    const float Brush = 5;

    /// The height over the floor from which <c>tools/navmesh</c> lets a piece hang, and the top of an arch.
    const float Headroom = 250, Arch = 150;

    readonly ILinkCache masters;
    readonly Func<FormKey, IMajorRecordGetter> baseOf;
    readonly Lazy<Solids> solids;
    readonly List<Standing> placed = new();
    readonly Dictionary<FormKey, IReadOnlyList<P3Float[]>> floors = new();

    /// <param name="Home">Cell of the plugin that will hold the box.</param>
    /// <param name="Floor">The cell whose navigation meshes count. Null for the outside.</param>
    sealed record Standing(PluginBuilder Builder, string Name, Cell Home, FormKey? Floor, PlacedObject Piece);

    /// <param name="baseOf">A record of the masters or of the plugin.</param>
    public Ways(ILinkCache masters, Func<FormKey, IMajorRecordGetter> baseOf, Func<Solids> solids = null) =>
        (this.masters, this.baseOf, this.solids) = (masters, baseOf, new(solids ?? Solids.Read));

    /// <summary>Models that have no size anywhere, so that no box could be laid.</summary>
    public IReadOnlyCollection<string> Unmeasured => solids.IsValueCreated ? solids.Value.Unknown : [];

    /// <summary>Remembers a piece placed outside.</summary>
    public void AddOutside(PluginBuilder builder, string name, PlacedObject piece) => placed.Add(new(builder, name, null, null, piece));

    /// <summary>Remembers a piece placed in a room.</summary>
    public void Add(PluginBuilder builder, string name, Cell room, PlacedObject piece) => placed.Add(new(builder, name, room, room.FormKey, piece));

    /// <summary>Lays a box under each piece that stands in the way, or under each foot of an arch. It follows the marker of the piece: the way is open again when the piece goes.</summary>
    /// <returns>Number of boxes, inside and outside.</returns>
    public (int Inside, int Outside) Cut()
    {
        var count = (Inside: 0, Outside: 0);
        foreach (var piece in placed.ToList()) // A box laid outside is placed like any piece.
        {
            int boxes = Cut(piece);
            if (piece.Home == null) count.Outside += boxes;
            else count.Inside += boxes;
        }
        placed.Clear();
        return count;
    }

    int Cut(Standing standing)
    {
        var floor = FloorOf(standing.Floor);
        if (floor.Count == 0 || baseOf(standing.Piece.Base.FormKey) is not { } record) return 0;
        var parts = solids.Value.Of(record);
        if (parts.Count == 0) return 0;
        var feet = parts.Where(p => p.Low.Z <= parts[0].Low.Z).ToList();
        // Leaning, no foot stands under what it holds: one box, over the whole of it.
        if (standing.Piece.Placement.Rotation is { X: not 0 } or { Y: not 0 }) feet = [Around(parts.SelectMany(p => new[] { p.Low, p.High }).ToList())];
        else feet.AddRange(parts.Except(feet).Where(p => IsLow(standing.Piece, floor, p, feet[0].Low.Z, feet.Count > 1 ? Arch : Headroom)).Select(p => (p.Low with { Z = feet[0].Low.Z }, p.High)).ToList());
        return feet.Select((part, i) => Cut(standing, floor, part.Low, part.High, "way:" + standing.Name + (i == 0 ? "" : $":{i + 1}"))).Count(laid => laid);
    }

    /// <summary>Whether a part that hangs over the way leaves less than some headroom: people walk around what is under it too.</summary>
    /// <param name="foot">Height of the foot of the piece, in its own axes.</param>
    static bool IsLow(PlacedObject piece, IReadOnlyList<P3Float[]> floor, (P3Float Low, P3Float High) part, float foot, float headroom)
    {
        var (at, scale) = (piece.Placement.Position, piece.Scale ?? 1);
        var under = Meeting(floor, at, piece.Placement.Rotation, (part.Low with { Z = foot }) * scale, part.High * scale).ToList();
        return under.Count > 0 && at.Z + part.Low.Z * scale < under.Max(t => t.Max(p => p.Z)) + headroom;
    }

    /// <param name="low">With <paramref name="high"/>, the corners of the piece or of one foot of it, in its own axes.</param>
    /// <param name="name">Of the box.</param>
    static bool Cut(Standing standing, IReadOnlyList<P3Float[]> floor, P3Float low, P3Float high, string name)
    {
        var piece = standing.Piece;
        var (at, turn, scale) = (piece.Placement.Position, piece.Placement.Rotation, piece.Scale ?? 1);
        // Upright, the box turns with the piece; leaning, it holds what people meet of it, and not what goes over their heads.
        if (turn.X != 0 || turn.Y != 0)
        {
            var corners = Corners(low * scale, high * scale).Select(c => Geometry.Rotated(c, turn)).ToArray();
            (turn, scale) = (default, 1);
            (low, high) = Around(corners);
            var met = Under().ToList();
            if (met.Count == 0) return false;
            (low, high) = Around(Below(corners, met.Max(t => t.Max(p => p.Z)) + Headroom - at.Z));
        }
        var under = Under().ToList();
        if (under.Count == 0) return false;

        // Down to the floor, for a piece that hangs over it.
        var (bottom, top) = (at.Z + low.Z * scale, at.Z + high.Z * scale);
        bottom = Math.Min(bottom, under.Min(t => t.Min(p => p.Z))) - (standing.Home == null ? UnderOutside : UnderInside);
        var middle = at + Geometry.Rotated(new P3Float(low.X + high.X, low.Y + high.Y, 0) * (scale / 2), turn);
        var cut = standing.Builder.Block(standing.Home ?? standing.Builder.CellOf(Exterior.PersistentCell), name, new(middle.X, middle.Y, (bottom + top) / 2),
            new((high.X - low.X) * scale + 2 * Beside, (high.Y - low.Y) * scale + 2 * Beside, top - bottom), turn.Z);
        if (piece.EnableParent != null) cut.EnableParent = PluginBuilder.Follow(piece.EnableParent.Reference.FormKey);
        return true;

        IEnumerable<P3Float[]> Under() => Meeting(floor, at, turn, low * scale, high * scale);
    }

    /// <summary>The triangles of a floor where people meet a box, <paramref name="low"/> and <paramref name="high"/> being its corners from its origin, before it turns.</summary>
    static IEnumerable<P3Float[]> Meeting(IReadOnlyList<P3Float[]> floor, P3Float at, P3Float turn, P3Float low, P3Float high)
    {
        // Higher than a step, and low enough to meet people. A cup on a table is neither.
        if (high.Z - low.Z <= Step) return [];
        var (aside, back) = (Math.Min(Brush, (high.X - low.X) / 4), Math.Min(Brush, (high.Y - low.Y) / 4));
        var within = new[] { (low.X + aside, low.Y + back), (high.X - aside, low.Y + back), (high.X - aside, high.Y - back), (low.X + aside, high.Y - back) }
            .Select(c => at + Geometry.Rotated(new P3Float(c.Item1, c.Item2, 0), turn)).ToArray();
        return floor.Where(t => at.Z + high.Z > t.Min(p => p.Z) + Step && at.Z + low.Z < t.Max(p => p.Z) + Reach && Overlap(within, t));
    }

    static (P3Float Low, P3Float High) Around(IReadOnlyCollection<P3Float> points) =>
        (new(points.Min(c => c.X), points.Min(c => c.Y), points.Min(c => c.Z)), new(points.Max(c => c.X), points.Max(c => c.Y), points.Max(c => c.Z)));

    /// <summary>The corners of what lies under a height, of a box whose corners are in the order of <see cref="Corners"/>.</summary>
    static List<P3Float> Below(P3Float[] corners, float height)
    {
        var kept = corners.Where(c => c.Z <= height).ToList();
        // An edge joins two corners whose numbers differ by one binary digit.
        for (int from = 0; from < corners.Length; from++)
            foreach (int side in new[] { 1, 2, 4 })
                if ((from & side) == 0 && corners[from] is var a && corners[from | side] is var b && a.Z <= height != b.Z <= height)
                    kept.Add(a + (b - a) * ((height - a.Z) / (b.Z - a.Z)));
        return kept;
    }

    static IEnumerable<P3Float> Corners(P3Float low, P3Float high) =>
        from x in new[] { low.X, high.X } from y in new[] { low.Y, high.Y } from z in new[] { low.Z, high.Z } select new P3Float(x, y, z);

    /// The triangles of the navigation meshes of a cell, or of the cells around the castle, as the last master that has each mesh gives it.
    IReadOnlyList<P3Float[]> FloorOf(FormKey? cell)
    {
        var key = cell ?? Exterior.WorldKey;
        if (floors.TryGetValue(key, out var known)) return known;
        var cells = cell is { } room ? masters.ResolveAll<ICellGetter>(room) : Exterior.CellsAround(masters);
        return floors[key] = cells.SelectMany(c => c.NavigationMeshes).DistinctBy(m => m.FormKey).Where(m => !m.IsDeleted && m.Data != null)
            .SelectMany(m => m.Data.Triangles.Select(t => new[] { m.Data.Vertices[t.Vertices.X], m.Data.Vertices[t.Vertices.Y], m.Data.Vertices[t.Vertices.Z] })).ToList();
    }

    /// <summary>Whether two convex shapes share some ground, seen from above: no side of either parts them.</summary>
    static bool Overlap(P3Float[] one, P3Float[] other)
    {
        return !Parts(one) && !Parts(other);

        bool Parts(P3Float[] shape) => Enumerable.Range(0, shape.Length).Any(i =>
        {
            var (from, to) = (shape[i], shape[(i + 1) % shape.Length]);
            var (x, y) = (to.Y - from.Y, from.X - to.X);
            float Along(P3Float p) => p.X * x + p.Y * y;
            return one.Max(Along) <= other.Min(Along) || other.Max(Along) <= one.Min(Along);
        });
    }
}
