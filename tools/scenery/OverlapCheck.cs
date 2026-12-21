using System.Collections.Concurrent;
using System.Numerics;

namespace CastleScenery;

/// <summary>Pieces sunk into one another. A point is inside a piece when every way out goes through one of its faces from behind.</summary>
sealed class OverlapCheck
{
    /// Share of a piece that may be inside another one: feet in a carpet, a plant in its pot, a frame in a rough wall.
    const float Allowed = 0.2f;
    /// What rests on a rough or soft surface goes this deep into it, and nobody sees it.
    const float Skin = 1.5f;
    const int Samples = 48;
    static readonly Vector3[] Ways = { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };

    readonly IReadOnlyList<Piece> pieces;
    readonly IReadOnlyList<(Vector3 Low, Vector3 High)> bounds;
    readonly ConcurrentDictionary<int, Space> shapes = new();
    readonly Func<Piece, bool> isSolid;

    /// <param name="isSolid">False for what may be anywhere: flames, glows...</param>
    public OverlapCheck(IReadOnlyList<Piece> pieces, Func<Piece, bool> isSolid)
    {
        this.pieces = pieces;
        this.isSolid = isSolid;
        bounds = pieces.AsParallel().AsOrdered().Select(p => Solid.Bounds(p.Body)).ToList();
    }

    /// <summary>Tells what a piece is inside of, or what is inside it. Null when it has its place for itself.</summary>
    public string Problem(int index)
    {
        for (int other = 0; other < pieces.Count; other++)
        {
            if (other == index || !Touch(bounds[index], bounds[other]) || !isSolid(pieces[other])) continue;
            if (Share(index, other) is > Allowed and var sunk) return $"sunk: {sunk:0%} of it is inside {pieces[other]}";
            if (!pieces[other].IsOurs && Share(other, index) is > Allowed and var hidden) return $"covers {pieces[other]}: {hidden:0%} of that piece is inside it";
        }
        return null;
    }

    /// Part of the points of a piece that are inside another one.
    float Share(int index, int other)
    {
        var points = Solid.Points(pieces[index].Body).ToList();
        int step = Math.Max(1, points.Count / Samples), inside = 0, tried = 0;
        for (int i = 0; i < points.Count; i += step, tried++)
            if (IsInside(points[i], other)) inside++;
        return tried == 0 ? 0 : (float)inside / tried;
    }

    bool IsInside(Vector3 point, int other)
    {
        var (low, high) = bounds[other];
        if (Vector3.Clamp(point, low, high) != point) return false;
        var shape = shapes.GetOrAdd(other, i => new Space([(i, pieces[i].Body)]));
        return Ways.All(way => shape.Cast(point, way) is { Owner: >= 0, IsBehind: true, Distance: > Skin });
    }

    static bool Touch((Vector3 Low, Vector3 High) one, (Vector3 Low, Vector3 High) other) =>
        one.Low.X < other.High.X && other.Low.X < one.High.X && one.Low.Y < other.High.Y && other.Low.Y < one.High.Y && one.Low.Z < other.High.Z && other.Low.Z < one.High.Z;
}
