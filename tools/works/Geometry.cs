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

    public static float Wrapped(float angle) => ((angle % (2 * MathF.PI)) + 2 * MathF.PI) % (2 * MathF.PI);

    /// <summary>What a placed object covers, seen from above, from the bounds of its base object.</summary>
    public readonly record struct Footprint(P3Float Min, P3Float Max)
    {
        public bool Overlaps(Footprint other) =>
            Min.X < other.Max.X && other.Min.X < Max.X && Min.Y < other.Max.Y && other.Min.Y < Max.Y && Min.Z < other.Max.Z && other.Min.Z < Max.Z;

        public static Footprint Around(P3Float at, float radius, float height) =>
            new(new(at.X - radius, at.Y - radius, at.Z), new(at.X + radius, at.Y + radius, at.Z + height));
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
