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

    public static P3Float Upright(float degrees) => new(0, 0, Wrapped(degrees * Degree));

    /// <summary>Rotation of an object that leans towards its reader once turned (radians). The game turns first and leans around the axes of the
    /// cell, so this only holds for quarter turns.</summary>
    public static P3Float Leaning(float lean, float turn) => new(-lean * MathF.Cos(turn), lean * MathF.Sin(turn), turn);

    public static float Wrapped(float angle) => ((angle % (2 * MathF.PI)) + 2 * MathF.PI) % (2 * MathF.PI);

    /// <summary>Heading from one point to another, rounded to a quarter turn.</summary>
    public static float QuarterTurn(P3Float from, P2Float to)
    {
        float x = to.X - from.X, y = to.Y - from.Y;
        if (MathF.Abs(x) > MathF.Abs(y)) return x > 0 ? 90 : 270;
        return y > 0 ? 0 : 180;
    }

    /// <summary>What a placed object covers, seen from above, from the bounds of its base object.</summary>
    public readonly record struct Footprint(P3Float Min, P3Float Max)
    {
        public bool Overlaps(Footprint other) =>
            Min.X < other.Max.X && other.Min.X < Max.X && Min.Y < other.Max.Y && other.Min.Y < Max.Y && Min.Z < other.Max.Z && other.Min.Z < Max.Z;

        /// <summary>How far it goes from a point, along a heading that is a quarter turn.</summary>
        public float Reach(P2Float from, float degrees) => ((int)MathF.Round(Wrapped(degrees * Degree) / (MathF.PI / 2)) % 4) switch
        {
            0 => Max.Y - from.Y,
            1 => Max.X - from.X,
            2 => from.Y - Min.Y,
            _ => from.X - Min.X,
        };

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
