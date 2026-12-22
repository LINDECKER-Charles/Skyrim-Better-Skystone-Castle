using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>What may not go from a room: what people walk on or along, and what somebody uses. The writers and the audit ask the same questions.</summary>
static class Ground
{
    /// <summary>How far above and below a piece somebody would still miss it.</summary>
    const float Headroom = 128;

    /// <summary>How far from the top of a piece the mesh of those who stand on it may lie.</summary>
    const float Sole = 12;

    /// <summary>What a theme may hide of the bare castle: it is looked at or heard, and nobody uses it.</summary>
    public static bool IsScenery(ISkyrimMajorRecordGetter piece) => piece is IStaticGetter or IMoveableStaticGetter or ISoundMarkerGetter or ILightGetter;

    /// <summary>What the player uses or takes.</summary>
    public static bool IsUsed(ISkyrimMajorRecordGetter piece) => piece is IFurnitureGetter or IContainerGetter or IActivatorGetter { Model: not null } or IDoorGetter or IFloraGetter or IMiscItemGetter
        or ISoulGemGetter or IIngestibleGetter or IIngredientGetter or IBookGetter or IWeaponGetter or IArmorGetter;

    /// <summary>True when people walk over a piece, under it or along it: it is ground, or a wall that keeps them in. Also when its base has no bounds to
    /// tell.</summary>
    /// <param name="meshes">Navigation meshes of its room.</param>
    public static bool IsWalked(IPlacedObjectGetter piece, IEnumerable<INavigationMeshGetter> meshes, ILinkCache cache)
    {
        if (Geometry.BoxOf(piece.Base.FormKey, piece.Placement.Position, piece.Placement.Rotation, piece.Scale ?? 1, cache) is not { } box) return true;
        var near = new Geometry.Footprint(box.Min - new P3Float(1, 1, Headroom), box.Max + new P3Float(1, 1, Headroom));
        return meshes.Select(m => m.Data).Where(d => d != null)
            .Any(mesh => mesh.Triangles.Any(t => near.Overlaps(Around(mesh.Vertices[t.Vertices.X], mesh.Vertices[t.Vertices.Y], mesh.Vertices[t.Vertices.Z]))));
    }

    /// <summary>True when people stand on a piece that makes no wall nor floor of the castle: a platform, a pedestal, a grate. Rugs too, on purpose: a mesh lies as
    /// close to them as to the grate over a pit. Narrower than <see cref="IsWalked"/>, which refuses a fire because people walk around it. A box of collision has
    /// nothing to look at, and is there to carry or to stop somebody. A model without bounds, such as a banner, is taken for scenery.</summary>
    /// <param name="meshes">Navigation meshes of its room.</param>
    public static bool IsStoodOn(IPlacedObjectGetter piece, IEnumerable<INavigationMeshGetter> meshes, ILinkCache cache)
    {
        if (piece.Primitive != null) return true;
        if (Geometry.BoxOf(piece.Base.FormKey, piece.Placement.Position, piece.Placement.Rotation, piece.Scale ?? 1, cache) is not { } box) return false;
        return meshes.Select(m => m.Data).Where(d => d != null)
            .Any(mesh => mesh.Triangles.Any(t => Geometry.Above([mesh.Vertices[t.Vertices.X], mesh.Vertices[t.Vertices.Y], mesh.Vertices[t.Vertices.Z]], box).Any(at => MathF.Abs(at.Z - box.Max.Z) <= Sole)));
    }

    static Geometry.Footprint Around(P3Float a, P3Float b, P3Float c) =>
        new(new(MathF.Min(a.X, MathF.Min(b.X, c.X)), MathF.Min(a.Y, MathF.Min(b.Y, c.Y)), MathF.Min(a.Z, MathF.Min(b.Z, c.Z)) - 1),
            new(MathF.Max(a.X, MathF.Max(b.X, c.X)), MathF.Max(a.Y, MathF.Max(b.Y, c.Y)), MathF.Max(a.Z, MathF.Max(b.Z, c.Z)) + 1));
}
