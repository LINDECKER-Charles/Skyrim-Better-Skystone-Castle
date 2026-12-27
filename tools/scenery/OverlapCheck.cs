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
    /// How much a face looks up, at least, to bear what stands on it: a slope of one in one.
    const float Floor = .7f;
    static readonly Vector3[] Ways = { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };

    readonly IReadOnlyList<Piece> pieces;
    readonly IReadOnlyList<(Vector3 Low, Vector3 High)> bounds;
    /// The body of each piece on its own, by the piece itself: shared by the checks made from one another.
    readonly ConcurrentDictionary<Piece, Space> shapes;
    readonly Func<Piece, bool> isSolid;
    /// Pieces left out: a state made from another one hides them.
    readonly IReadOnlySet<int> hidden;

    /// <param name="isSolid">False for what may be anywhere: flames, glows...</param>
    public OverlapCheck(IReadOnlyList<Piece> pieces, Func<Piece, bool> isSolid)
        : this(pieces, isSolid, pieces.AsParallel().AsOrdered().Select(p => Solid.Bounds(p.Body)).ToList(), new(ReferenceEqualityComparer.Instance), new HashSet<int>()) { }

    OverlapCheck(IReadOnlyList<Piece> pieces, Func<Piece, bool> isSolid, IReadOnlyList<(Vector3, Vector3)> bounds, ConcurrentDictionary<Piece, Space> shapes, IReadOnlySet<int> hidden) =>
        (this.pieces, this.isSolid, this.bounds, this.shapes, this.hidden) = (pieces, isSolid, bounds, shapes, hidden);

    /// <summary>The same check on the same pieces, some hidden, others added after them.</summary>
    /// <param name="pieces">These pieces, then the added ones.</param>
    public OverlapCheck With(IReadOnlyList<Piece> pieces, IReadOnlySet<int> hidden) =>
        new(pieces, isSolid, bounds.Concat(pieces.Skip(bounds.Count).Select(p => Solid.Bounds(p.Body))).ToList(), shapes, hidden);

    /// <summary>Tells what a piece is inside of, or what is inside it. Null when it has its place for itself.</summary>
    public string Problem(int index)
    {
        for (int other = 0; other < pieces.Count; other++)
        {
            if (other == index || hidden.Contains(other) || !Touch(bounds[index], bounds[other]) || !isSolid(pieces[other])) continue;
            if (Share(index, other) is > Allowed and var sunk) return $"sunk: {sunk:0%} of it is inside {pieces[other]}";
            if (!pieces[other].IsOurs && Share(other, index) is > Allowed and var covered) return $"covers {pieces[other]}: {covered:0%} of that piece is inside it";
        }
        return null;
    }

    /// Part of the points of a piece that are inside another one.
    float Share(int index, int other)
    {
        var points = Solid.Points(pieces[index].Standing).ToList();
        int step = Math.Max(1, points.Count / Samples), inside = 0, tried = 0;
        for (int i = 0; i < points.Count; i += step, tried++)
            if (IsInside(points[i], other)) inside++;
        return tried == 0 ? 0 : (float)inside / tried;
    }

    bool IsInside(Vector3 point, int other)
    {
        var (low, high) = bounds[other];
        return Vector3.Clamp(point, low, high) == point && IsInside(point, pieces[other]);
    }

    /// <param name="Behind">Share of the piece that is behind the faces of the other.</param>
    public sealed record Cutting(float Behind, Piece By)
    {
        public override string ToString() => $"{Behind:0%} of it is behind {By}";
    }

    /// <summary>Tells what cuts through a piece: seen from its middle, a good part of it is behind the faces of another one. That also finds the walls and
    /// ribs, whose faces close nothing. Null when it is whole.</summary>
    /// <param name="isFellow">Pieces that may lie in it.</param>
    /// <param name="isRooted">What of the piece lies under a floor that its middle stands above is not behind it: a plinth goes down into the paving, a barrel into a
    /// slope. How deep it may go is for <see cref="PlacementCheck"/> to tell.</param>
    public Cutting Cut(int index, Func<Piece, bool> isFellow, bool isRooted = false)
    {
        var (low, high) = bounds[index];
        // A little aside: a sheet that goes right through the middle would be met at no distance.
        var middle = (low + high) / 2 + new Vector3(.13f, .17f, .11f);
        var points = Solid.Points(pieces[index].Body).ToList();
        var some = Enumerable.Range(0, Math.Min(Samples, points.Count)).Select(i => points[i * points.Count / Math.Min(Samples, points.Count)] - middle).Where(p => p.Length() > Skin).ToList();
        for (int other = 0; other < pieces.Count; other++)
        {
            if (other == index || hidden.Contains(other) || !Touch(bounds[index], bounds[other]) || !isSolid(pieces[other]) || isFellow(pieces[other])) continue;
            int behind = some.Count(p => Shape(pieces[other]).Cast(middle, Vector3.Normalize(p)) is var hit && hit.Distance < p.Length() - Skin && !(isRooted && !hit.IsBehind && hit.Normal.Z >= Floor));
            if (behind > Allowed * some.Count) return new((float)behind / some.Count, pieces[other]);
        }
        return null;
    }

    /// <summary>The body of a piece on its own.</summary>
    public Space Shape(Piece piece) => shapes.GetOrAdd(piece, p => new Space([(0, p.Body)]));

    /// <summary>Whether a point lies inside a piece, deeper than the skin of its surface.</summary>
    public bool IsInside(Vector3 point, Piece piece) =>
        Ways.All(way => Shape(piece).Cast(point, way) is { Owner: >= 0, IsBehind: true, Distance: > Skin });

    static bool Touch((Vector3 Low, Vector3 High) one, (Vector3 Low, Vector3 High) other) =>
        one.Low.X < other.High.X && other.Low.X < one.High.X && one.Low.Y < other.High.Y && other.Low.Y < one.High.Y && one.Low.Z < other.High.Z && other.Low.Z < one.High.Z;
}
