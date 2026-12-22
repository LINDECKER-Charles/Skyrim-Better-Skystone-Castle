using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>The outside of the castle, in the world of Skyrim: which cells may enter the plugin, and what kind of reference each piece becomes.
/// The layouts name the whole world as one cell, <see cref="World"/>, whose coordinates are those of the world.</summary>
sealed class Exterior
{
    /// <summary>Name of the world in the layouts and in <c>zones.json</c>. No cell bears it.</summary>
    public const string World = "Tamriel";

    /// <summary>The one switch of the walls outside: false leaves out every <c>facade</c> of the themes, and the castle keeps its grey walls. The rest of
    /// the themes does not change. The markers of the grey walls go as well: a save in which a theme has hidden those may not show them again.</summary>
    public static readonly bool DressesWalls = true;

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

    /// <summary>Has a far model of its own.</summary>
    public const int VisibleWhenDistant = 0x8000;

    /// <summary>What is smaller than this in every direction is not worth drawing from afar.</summary>
    public const int FarSize = 128;

    const int IsMarker = 0x800000, CellSize = 4096;

    public enum Keeping { Temporary, Persistent, Far }

    readonly Zones zones;
    readonly Func<FormKey, IMajorRecordGetter> baseOf;

    /// <param name="baseOf">A record of the masters or of the plugin.</param>
    public Exterior(Zones zones, Func<FormKey, IMajorRecordGetter> baseOf) => (this.zones, this.baseOf) = (zones, baseOf);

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
    public Keeping KeepingOf(FormKey piece, P3Float at, P3Float turn, float scale)
    {
        var item = baseOf(piece);
        if (zones[zones.Of(World, MiddleOf(item, at, turn, scale))].Far && IsSeenFromAfar(item, scale)) return Keeping.Far;
        return CastleCells.ContainsKey(GridOf(at)) ? Keeping.Temporary : Keeping.Persistent;
    }

    /// <summary>Middle of a placed piece, which tells whether it is seen from afar: the origin of many models lies far below their foot, or above
    /// them. The origin when the piece has no bounds.</summary>
    public static P3Float MiddleOf(IMajorRecordGetter piece, P3Float at, P3Float turn, float scale) =>
        piece is IObjectBoundedGetter bounded && Geometry.BoxOf(bounded, at, turn, scale) is { } box ? (box.Min + box.Max) / 2 : at;

    /// A model without bounds counts as large.
    static bool IsSeenFromAfar(IMajorRecordGetter item, float scale)
    {
        if (item is ILightGetter || (item != null && (item.MajorRecordFlagsRaw & IsMarker) != 0)) return false;
        if (item is not IObjectBoundedGetter { ObjectBounds: { } bounds } || (bounds.First == P3Int16.Origin && bounds.Second == P3Int16.Origin)) return true;
        return Math.Max(bounds.Second.X - bounds.First.X, Math.Max(bounds.Second.Y - bounds.First.Y, bounds.Second.Z - bounds.First.Z)) * scale >= FarSize;
    }

    /// <summary>The cells of the castle, its road and its cliffs, the last master first.</summary>
    public static IEnumerable<ICellGetter> CellsAround(ILinkCache masters) => masters.PriorityOrder.OfType<ISkyrimModGetter>()
        .SelectMany(m => m.Worldspaces).Where(w => w.FormKey == WorldKey).SelectMany(w => w.SubCells).SelectMany(b => b.Items).SelectMany(s => s.Items)
        .Where(c => c.Grid?.Point is { } at && at.X >= FirstCell.X && at.X <= LastCell.X && at.Y >= FirstCell.Y && at.Y <= LastCell.Y);
}
