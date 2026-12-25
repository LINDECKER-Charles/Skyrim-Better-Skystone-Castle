using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleNavmesh;

/// <summary>Someone who is placed in a room, or a marker where someone is sent.</summary>
sealed record Stander(string Name, Vector3 Place, bool IsPerson);

/// <summary>What the floor of a room is worked out from.</summary>
/// <param name="Shell">Triangles that can be walked on, when they are flat enough: walls, floors, stairs, rugs. Three corners each.</param>
/// <param name="Things">Triangles of everything else, which only stands in the way. A load door never opens: it is one of them. Other doors are left out.</param>
/// <param name="Doors">Load doors of the room that lead somewhere.</param>
sealed record Room(string Name, FormKey Cell, IReadOnlyList<Vector3> Shell, IReadOnlyList<Vector3> Things, IReadOnlyList<Doorway> Doors, IReadOnlyList<Stander> Standers)
{
    /// <summary>Everything that stops someone who walks.</summary>
    public IReadOnlyList<Vector3> Solids { get; } = [.. Shell, .. Things];
}

/// <summary>Reads the rooms with everything that may stand in them, bought or not, in any theme.</summary>
sealed class RoomReader
{
    const string MainName = "BetterSkystoneCastle";
    /// What is as thin as a rug, or as wide as a piece of a room, is part of the floor. A plinth or a heap of ore is not, however low.
    const float Thin = 8, Wide = 200;
    /// Models of the game that stay part of the floor when a room has them smaller than they were made: steps, and the rim of a pool. Never a platform nor a statue, which serve as plinths then.
    static readonly string[] Tiles = ["stairs", "casplatstair", "poolcor", "poolmid"];
    static readonly FormKey Mannequin = FormKey.Factory("089A85:Skyrim.esm");
    /// Half as wide as someone who stands still, and as high.
    static readonly Vector3 Body = new(20, 20, 120);
    readonly IReadOnlyList<ISkyrimModGetter> mods;
    readonly SceneReader scenes;
    readonly ILinkCache links;

    public RoomReader(IReadOnlyList<ISkyrimModGetter> mods, MeshReader meshes)
    {
        this.mods = mods;
        scenes = new(mods, meshes);
        links = mods.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        Doors = Doorways.Read(mods.Where(m => m.ModKey.Name.Contains("SkystoneCastle")));
    }

    /// <summary>Load doors of the castle and of our plugins.</summary>
    public IReadOnlyDictionary<FormKey, Doorway> Doors { get; }

    /// <summary>The scenes of the rooms, with the themes of the plugin.</summary>
    public SceneReader Scenes => scenes;

    /// <remarks>The union of the states that the scenery judges: a new game, everything bought with no element, each theme whole. An element
    /// alone, or a few of them, shows a part of its theme: its pieces are in the union already.</remarks>
    public Room Read(string name, FormKey cell)
    {
        var bought = scenes.Judged.Where(s => s.OthersBought).SelectMany(state => scenes.Read(name, state)).ToList();
        // What every purchase takes away for good (the boards in front of a section) does not close the way: its place is a floor afterwards.
        var kept = bought.Select(p => p.Id).ToHashSet();
        var doors = Doors.Values.Where(d => d.Cell == cell).OrderBy(d => d.Door.ToString(), StringComparer.Ordinal).ToList();
        var leading = doors.Select(d => d.Door.ToString()).ToHashSet();
        var pieces = scenes.Read(name, new ThemeState.NewGame()).Where(p => kept.Contains(p.Id)).Concat(bought).Where(p => !p.IsDoor || DisplayCase.Is(p) || leading.Contains(p.Id)).DistinctBy(p => p.Id).OrderBy(p => p.Id, StringComparer.Ordinal).ToLookup(IsShell);
        return new(name, cell, pieces[true].SelectMany(p => p.Collision).ToList(), pieces[false].SelectMany(p => p.Collision).Concat(Mannequins(cell)).ToList(), doors, Standers(cell));
    }

    static bool IsShell(Piece piece)
    {
        if (piece.IsDoor || piece.Collision.Count == 0) return false;
        var (low, high) = Solid.Bounds(piece.Collision);
        float wide = Tiles.Any(t => Path.GetFileName(piece.Model).Contains(t, StringComparison.OrdinalIgnoreCase)) ? Wide * Math.Min(1, piece.Scale) : Wide;
        return high.Z - low.Z <= Thin || (high.X - low.X >= wide && high.Y - low.Y >= wide);
    }

    /// <summary>Someone who never walks, whom others walk around: a mannequin of a player's house.</summary>
    public static bool IsMannequin(IPlacedNpcGetter person) => person.Base.FormKey == Mannequin;

    /// The mannequins of our plugins as solids. The scenes have no people, and a mannequin is a person whose mind is off.
    IEnumerable<Vector3> Mannequins(FormKey cell) => Ours(cell).OfType<IPlacedNpcGetter>().Where(p => IsMannequin(p) && p.Placement != null)
        .Select(p => new Vector3(p.Placement.Position.X, p.Placement.Position.Y, p.Placement.Position.Z)).SelectMany(at => Solid.Box(at - Body with { Z = 0 }, at + Body));

    /// The marker that a mannequin comes back to is no place for people either.
    IReadOnlyList<Stander> Standers(FormKey cell)
    {
        var ours = Ours(cell);
        var still = ours.OfType<IPlacedNpcGetter>().Where(IsMannequin).SelectMany(p => p.LinkedReferences.Select(l => l.Reference.FormKey).Append(p.FormKey)).ToHashSet();
        return ours.Where(r => !still.Contains(r.FormKey)).Select(Read).Where(s => s != null).ToList();
    }

    /// Ours only: what the castle placed stands on the meshes of the castle.
    IReadOnlyList<IPlacedGetter> Ours(FormKey cell)
    {
        var placed = new SortedDictionary<string, IPlacedGetter>(StringComparer.Ordinal);
        foreach (var reference in mods.SelectMany(m => m.Cells.Records).SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).Where(c => c.FormKey == cell)
                     .SelectMany(c => c.Persistent.Concat(c.Temporary)).Where(r => r.FormKey.ModKey.Name.StartsWith(MainName, StringComparison.Ordinal)))
            placed[reference.FormKey.ToString()] = reference;
        return placed.Values.Where(r => !r.IsDeleted).ToList();
    }

    /// <summary>What people walk to in a cell of the castle, and stand at: beds, workbenches, the people themselves and the markers where they
    /// are sent. Seats are left out: one sits down beside a column too.</summary>
    public IReadOnlyList<WayMap.Place> Posts(FormKey cell)
    {
        var placed = new SortedDictionary<string, IPlacedGetter>(StringComparer.Ordinal);
        foreach (var reference in mods.SelectMany(m => m.Cells.Records).SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells).Where(c => c.FormKey == cell).SelectMany(c => c.Persistent.Concat(c.Temporary)))
            placed[reference.FormKey.ToString()] = reference;
        return placed.Values.Where(r => !r.IsDeleted).Select(PostOf).Where(p => p != null).ToList();
    }

    WayMap.Place PostOf(IPlacedGetter reference)
    {
        if (reference is IPlacedObjectGetter { Placement: { } spot } piece && links.TryResolve<IFurnitureGetter>(piece.Base.FormKey, out var furniture))
            return IsWorkbench(furniture) || IsBed(furniture) ? new($"{furniture.EditorID} [{piece.FormKey}]", new(spot.Position.X, spot.Position.Y, spot.Position.Z)) : null;
        return Read(reference) is { } stander ? new(stander.Name, stander.Place) : null;

        static bool IsWorkbench(IFurnitureGetter furniture) => furniture.WorkbenchData is { } bench && bench.BenchType != WorkbenchData.Type.None;
        // Furniture to lie down on, as the Creation Kit ticks it.
        static bool IsBed(IFurnitureGetter furniture) => ((uint)(furniture.Flags ?? 0) & 0x80000000) != 0;
    }

    Stander Read(IPlacedGetter reference)
    {
        if (reference is IPlacedNpcGetter { Placement: { } place } person)
            return new($"{(links.TryResolve<INpcGetter>(person.Base.FormKey, out var npc) ? npc.EditorID : "?")} [{person.FormKey}]", new(place.Position.X, place.Position.Y, place.Position.Z), true);
        // A plain XMarker also serves to show and hide pieces: only the ones with a heading are places to stand.
        if (reference is IPlacedObjectGetter { Placement: { } spot } marker && links.TryResolve<IStaticGetter>(marker.Base.FormKey, out var kind) && kind.EditorID == "XMarkerHeading")
            return new($"{marker.EditorID ?? "marker"} [{marker.FormKey}]", new(spot.Position.X, spot.Position.Y, spot.Position.Z), false);
        return null;
    }
}
