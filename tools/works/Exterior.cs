using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The outside of the castle, in the world of Skyrim: which cells may enter the plugin, and what kind of reference each piece becomes.
/// The layouts name the whole world as one cell, <see cref="World"/>, whose coordinates are those of the world.</summary>
sealed class Exterior
{
    /// <summary>Name of the world in the layouts and in <c>zones.json</c>. No cell bears it.</summary>
    public const string World = "Tamriel";

    public static readonly FormKey WorldKey = FormKey.Factory("00003C:Skyrim.esm");

    /// <summary>Holds every persistent reference of the world, wherever it stands.</summary>
    public static readonly FormKey PersistentCell = FormKey.Factory("000D74:Skyrim.esm");

    /// <summary>The cells the castle stands on: the only ones that may hold temporary references of ours.</summary>
    public static readonly IReadOnlyDictionary<P2Int, FormKey> CastleCells = new Dictionary<P2Int, FormKey>
    {
        [new(-4, -7)] = FormKey.Factory("009A8D:Skyrim.esm"),
        [new(-3, -7)] = FormKey.Factory("009A8C:Skyrim.esm"),
        [new(-4, -6)] = FormKey.Factory("009A6C:Skyrim.esm"),
        [new(-3, -6)] = FormKey.Factory("009A6B:Skyrim.esm"),
    };

    /// The cells of the castle, its road and its cliffs: what the themes may decorate.
    static readonly P2Int FirstCell = new(-5, -8), LastCell = new(-2, -5);

    /// <summary>Drawn whole at any distance. The game only heeds it on a persistent reference.</summary>
    public const int FullLod = 0x10000;

    /// <summary>What is smaller than this in every direction is not worth drawing from afar.</summary>
    public const int FarSize = 128;

    const int IsMarker = 0x800000, CellSize = 4096;

    /// How far over the ground of the navigation mesh a piece may start and still be in the way, and what one steps over.
    const float Reach = 100, Step = 24;

    /// What a box adds around a piece, for the shoulders of those who walk by, and under it, down to the low side of a slope.
    const float Beside = 16, Under = 96;

    public enum Keeping { Temporary, Persistent, Far }

    readonly Zones zones;
    readonly ILinkCache masters;
    readonly List<(PluginBuilder Builder, string Name, PlacedObject Piece)> placed = new();
    IReadOnlyList<P3Float[]> ways;

    public Exterior(Zones zones, ILinkCache masters) => (this.zones, this.masters) = (zones, masters);

    public static P2Int GridOf(P3Float at) => new((int)MathF.Floor(at.X / CellSize), (int)MathF.Floor(at.Y / CellSize));

    /// <summary>True for a cell of the world that the works may copy into the plugin.</summary>
    public static bool MayHold(FormKey cell) => cell == PersistentCell || CastleCells.Values.Contains(cell);

    /// <summary>What the castle itself placed on its ground, in the order of its records. The rocks and trees of the game that it changed are
    /// not its own.</summary>
    public static IReadOnlyList<IPlacedObjectGetter> OwnReferences(ISkyrimModGetter castle) => castle.Worldspaces.Where(w => w.FormKey == WorldKey)
        .SelectMany(w => w.EnumerateMajorRecords<ICellGetter>()).Where(c => MayHold(c.FormKey)).SelectMany(c => c.Persistent.Concat(c.Temporary))
        .OfType<IPlacedObjectGetter>().Where(p => p.FormKey.ModKey == castle.ModKey).ToList();

    /// <summary>Temporary on the ground of the castle, where the cells load together; persistent elsewhere, so that no other cell of the world
    /// enters the plugin; drawn from afar in the zones that are seen from afar, for what is large enough to be seen.</summary>
    public Keeping KeepingOf(FormKey piece, P3Float at, float scale)
    {
        if (zones[zones.Of(World, at)].Far && IsSeenFromAfar(piece, scale)) return Keeping.Far;
        return CastleCells.ContainsKey(GridOf(at)) ? Keeping.Temporary : Keeping.Persistent;
    }

    /// A model without bounds, one that a layout names by its path, counts as large.
    bool IsSeenFromAfar(FormKey piece, float scale)
    {
        if (masters.TryResolve<ISkyrimMajorRecordGetter>(piece, out var item) && (item is ILightGetter || (item.MajorRecordFlagsRaw & IsMarker) != 0)) return false;
        if (item is not IObjectBoundedGetter { ObjectBounds: { } bounds } || (bounds.First == P3Int16.Origin && bounds.Second == P3Int16.Origin)) return true;
        return Math.Max(bounds.Second.X - bounds.First.X, Math.Max(bounds.Second.Y - bounds.First.Y, bounds.Second.Z - bounds.First.Z)) * scale >= FarSize;
    }

    /// <summary>Remembers a piece placed outside, for <see cref="CutWays"/>. Nobody bumps into a light.</summary>
    public void Add(PluginBuilder builder, string name, PlacedObject piece)
    {
        if (!masters.TryResolve<ILightGetter>(piece.Base.FormKey, out _)) placed.Add((builder, name, piece));
    }

    /// <summary>Lays a box that people walk around under each piece that stands in their way. It follows the marker of the piece: the way is open
    /// again when the piece goes.</summary>
    /// <returns>Number of boxes.</returns>
    public int CutWays()
    {
        int boxes = 0;
        foreach (var (builder, name, piece) in placed.ToList())
        {
            var (at, turn, scale) = (piece.Placement.Position, piece.Placement.Rotation, piece.Scale ?? 1);
            if (Geometry.BoxOf(piece.Base.FormKey, at, turn, scale, masters) is not { } box || !IsInTheWay(box)) continue;
            // Upright, the box turns with the piece; leaning, it holds the whole of it.
            bool upright = turn.X == 0 && turn.Y == 0;
            var middle = new P3Float((box.Min.X + box.Max.X) / 2, (box.Min.Y + box.Max.Y) / 2, (box.Min.Z + box.Max.Z) / 2);
            var size = new P3Float(box.Max.X - box.Min.X, box.Max.Y - box.Min.Y, box.Max.Z - box.Min.Z);
            if (upright)
            {
                var bounds = masters.Resolve<IObjectBoundedGetter>(piece.Base.FormKey).ObjectBounds;
                var (low, high) = (bounds.First, bounds.Second);
                middle = at + Geometry.Rotated(new P3Float(low.X + high.X, low.Y + high.Y, low.Z + high.Z) * (scale / 2), turn);
                size = new P3Float(high.X - low.X, high.Y - low.Y, high.Z - low.Z) * scale;
            }
            var cut = builder.Block(builder.CellOf(PersistentCell), "way:" + name, middle - new P3Float(0, 0, Under / 2), size + new P3Float(2 * Beside, 2 * Beside, Under), upright ? turn.Z : 0);
            if (piece.EnableParent != null) cut.EnableParent = PluginBuilder.Follow(piece.EnableParent.Reference.FormKey);
            boxes++;
        }
        return boxes;
    }

    /// <summary>A solid volume over the ground that people walk on: higher than a step, and low enough to meet them. A cup on a table is
    /// neither.</summary>
    bool IsInTheWay(Geometry.Footprint box)
    {
        if (box.Max.Z - box.Min.Z <= Step) return false;
        ways ??= ReadWays();
        return ways.Any(t => t.Min(p => p.X) < box.Max.X && t.Max(p => p.X) > box.Min.X && t.Min(p => p.Y) < box.Max.Y && t.Max(p => p.Y) > box.Min.Y
            && box.Max.Z > t.Min(p => p.Z) + Step && box.Min.Z < t.Max(p => p.Z) + Reach);
    }

    /// The triangles of the navigation meshes around the castle, as the last master that has each one gives it.
    IReadOnlyList<P3Float[]> ReadWays() => masters.PriorityOrder.OfType<ISkyrimModGetter>()
        .SelectMany(m => m.Worldspaces).Where(w => w.FormKey == WorldKey).SelectMany(w => w.SubCells).SelectMany(b => b.Items).SelectMany(s => s.Items)
        .Where(c => c.Grid?.Point is { } at && at.X >= FirstCell.X && at.X <= LastCell.X && at.Y >= FirstCell.Y && at.Y <= LastCell.Y)
        .SelectMany(c => c.NavigationMeshes).DistinctBy(m => m.FormKey).Where(m => !m.IsDeleted && m.Data != null)
        .SelectMany(m => m.Data.Triangles.Select(t => new[] { m.Data.Vertices[t.Vertices.X], m.Data.Vertices[t.Vertices.Y], m.Data.Vertices[t.Vertices.Z] })).ToList();
}
