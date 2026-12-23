using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

static class Geometry
{
    public const float Degree = MathF.PI / 180;

    /// <summary>Offset given in the local axes of an object turned by <paramref name="angle"/> (radians, clockwise from north).</summary>
    public static P3Float Turned(float x, float y, float angle) =>
        new(x * MathF.Cos(angle) + y * MathF.Sin(angle), -x * MathF.Sin(angle) + y * MathF.Cos(angle), 0);

    /// <summary>A vector given in the local axes of an object, in the axes of its cell. The game turns about z, then y, then x, the axes of the
    /// cell, each one clockwise seen from its positive end: <c>Rx(-x) * Ry(-y) * Rz(-z)</c>, like <c>CastleScenery.Piece.Rotation</c>.
    /// Measured on 11,352 objects of Skyrim that lean with the ground: 63% follow its slope within 8 degrees, and 2% the other way round.</summary>
    public static P3Float Rotated(P3Float local, P3Float rotation)
    {
        var (x, y, z) = (local.X, local.Y, local.Z);
        float cx = MathF.Cos(rotation.X), sx = MathF.Sin(rotation.X), cy = MathF.Cos(rotation.Y), sy = MathF.Sin(rotation.Y), cz = MathF.Cos(rotation.Z), sz = MathF.Sin(rotation.Z);
        (x, y) = (x * cz + y * sz, -x * sz + y * cz);
        (x, z) = (x * cy - z * sy, x * sy + z * cy);
        (y, z) = (y * cx + z * sx, -y * sx + z * cx);
        return new(x, y, z);
    }

    /// <summary>The box, in the axes of the cell, that holds the bounds of a base placed there. Null when it has none.</summary>
    public static Footprint? BoxOf(FormKey piece, P3Float position, P3Float rotation, float scale, ILinkCache cache)
    {
        return cache.TryResolve<IObjectBoundedGetter>(piece, out var bounded) ? BoxOf(bounded, position, rotation, scale) : null;
    }

    /// <inheritdoc cref="BoxOf(FormKey, P3Float, P3Float, float, ILinkCache)"/>
    public static Footprint? BoxOf(IObjectBoundedGetter piece, P3Float position, P3Float rotation, float scale)
    {
        if (piece.ObjectBounds is not { } bounds || (bounds.First == P3Int16.Origin && bounds.Second == P3Int16.Origin)) return null;
        return BoxOf(new(bounds.First.X, bounds.First.Y, bounds.First.Z), new(bounds.Second.X, bounds.Second.Y, bounds.Second.Z), position, rotation, scale);
    }

    /// <inheritdoc cref="BoxOf(FormKey, P3Float, P3Float, float, ILinkCache)"/>
    /// <param name="low">Lowest corner of the object, in its own axes, and <paramref name="high"/> the highest.</param>
    public static Footprint BoxOf(P3Float low, P3Float high, P3Float position, P3Float rotation, float scale)
    {
        var corners = (from x in new[] { low.X, high.X }
                       from y in new[] { low.Y, high.Y }
                       from z in new[] { low.Z, high.Z }
                       select position + Rotated(new P3Float(x, y, z) * scale, rotation)).ToList();
        return new(new(corners.Min(c => c.X), corners.Min(c => c.Y), corners.Min(c => c.Z)), new(corners.Max(c => c.X), corners.Max(c => c.Y), corners.Max(c => c.Z)));
    }

    public static float Wrapped(float angle) => ((angle % (2 * MathF.PI)) + 2 * MathF.PI) % (2 * MathF.PI);

    /// <summary>What a placed object covers, seen from above, from the bounds of its base object.</summary>
    public readonly record struct Footprint(P3Float Min, P3Float Max)
    {
        public bool Overlaps(Footprint other) =>
            Min.X < other.Max.X && other.Min.X < Max.X && Min.Y < other.Max.Y && other.Min.Y < Max.Y && Min.Z < other.Max.Z && other.Min.Z < Max.Z;

        public static Footprint Around(P3Float at, float radius, float height) =>
            new(new(at.X - radius, at.Y - radius, at.Z), new(at.X + radius, at.Y + radius, at.Z + height));
    }

    /// <summary>The corners of the part of a triangle that lies over or under a footprint, whatever its height. Empty when they do not meet.</summary>
    public static IReadOnlyList<P3Float> Above(IReadOnlyList<P3Float> triangle, Footprint box)
    {
        var part = Cut(triangle, p => p.X - box.Min.X);
        part = Cut(part, p => box.Max.X - p.X);
        part = Cut(part, p => p.Y - box.Min.Y);
        return Cut(part, p => box.Max.Y - p.Y);
    }

    /// <param name="inside">Distance to the line of the cut, positive on the side that is kept.</param>
    static List<P3Float> Cut(IReadOnlyList<P3Float> polygon, Func<P3Float, float> inside)
    {
        var kept = new List<P3Float>();
        for (int i = 0; i < polygon.Count; i++)
        {
            var (from, to) = (polygon[i], polygon[(i + 1) % polygon.Count]);
            var (before, after) = (inside(from), inside(to));
            if (before >= 0) kept.Add(from);
            if (before * after < 0) kept.Add(from + (to - from) * (before / (before - after)));
        }
        return kept;
    }

    /// <summary>Null when the base object has no bounds: lights, markers and most effects.</summary>
    public static Footprint? FootprintOf(IPlacedObjectGetter placed, ILinkCache cache)
    {
        return placed.Placement is null ? null : FootprintOf(placed.Base.FormKey, placed.Placement.Position, placed.Placement.Rotation, placed.Scale ?? 1, cache);
    }

    public static Footprint? FootprintOf(FormKey piece, P3Float position, P3Float rotation, float scale, ILinkCache cache)
    {
        if (!cache.TryResolve<IObjectBoundedGetter>(piece, out var bounded)) return null;
        var bounds = bounded.ObjectBounds;
        if (bounds is null || (bounds.First == P3Int16.Origin && bounds.Second == P3Int16.Origin)) return null;

        var corners = from x in new[] { bounds.First.X, bounds.Second.X }
                      from y in new[] { bounds.First.Y, bounds.Second.Y }
                      select position + Turned(x * scale, y * scale, rotation.Z);
        var all = corners.ToList();
        return new(new(all.Min(c => c.X), all.Min(c => c.Y), position.Z + bounds.First.Z * scale),
            new(all.Max(c => c.X), all.Max(c => c.Y), position.Z + bounds.Second.Z * scale));
    }
}
