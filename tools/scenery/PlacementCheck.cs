using System.Numerics;

namespace CastleScenery;

/// <summary>What a visitor would call badly placed: a piece that shows its back, lies on its side or hangs in the air.</summary>
sealed class PlacementCheck
{
    /// Gap that nobody sees under a piece, and behind one that hangs on an uneven wall.
    const float RestingGap = 3, WallGap = 16;
    /// Share of the back of a piece that must have the wall behind it, and of a foot that must have a floor below it.
    const float BackHeld = 0.5f, FootHeld = 0.2f;
    /// How deep a piece may be sunk into what holds it.
    const float Sunk = 24;
    /// Room needed to look at a piece from the front.
    const float Clearance = 60;
    const int Samples = 60;

    readonly Reviews reviews;
    readonly IReadOnlyList<Piece> pieces;
    readonly Space space;

    public PlacementCheck(IReadOnlyList<Piece> pieces, Reviews reviews)
    {
        this.pieces = pieces;
        this.reviews = reviews;
        space = new(pieces.Select((p, i) => (i, p.Body)));
    }

    /// <summary>Checks the pieces that our plugins placed, against everything in the room.</summary>
    public IEnumerable<string> Problems() => Enumerable.Range(0, pieces.Count).Where(i => pieces[i].IsOurs)
        .AsParallel().AsOrdered().Select(i => Problem(i) is { } problem ? $"{pieces[i]}: {problem}" : null).Where(p => p != null).ToList();

    string Problem(int index) => reviews[pieces[index].Model] switch
    {
        null => $"nobody has looked at {pieces[index].Model} yet",
        { Mount: Mount.Free or Mount.Room } => null,
        var review => Problem(index, pieces[index], review),
    };

    string Problem(int index, Piece piece, Review review)
    {
        var front = review.FrontAxis is { } axis ? piece.Direction(axis) : (Vector3?)null;
        bool lies = review.Mount == Mount.Wall && front is { Z: > 0.9f };
        if (!lies && review.UpAxis is { } up && piece.Direction(up).Z < MathF.Cos(review.Lean * MathF.PI / 180)) return $"leans: its top points to {Name(piece.Direction(up))}";
        if (Gap(index, piece, review.Mount, front) is { } gap)
            return $"{(review.Mount == Mount.Stands ? "floats" : "hangs in the air")}: {(float.IsInfinity(gap) ? "nothing" : $"{gap:0} units")} {review.Mount switch { Mount.Stands => "under it", Mount.Ceiling => "above it", Mount.Flat => "from its flat sides", _ => "behind it" }}";
        return review.Mount != Mount.Flat && front is { } facing && ShowsItsBack(index, piece, facing) ? $"shows its back: its front points to {Name(facing)}, where there is no room" : null;
    }

    /// Room between a piece and what should hold it. Null when it is held.
    float? Gap(int index, Piece piece, Mount mount, Vector3? front)
    {
        var (sides, allowed, share) = mount switch
        {
            Mount.Wall => (new[] { -front.Value }, WallGap, BackHeld),
            Mount.Flat => (new[] { -Vector3.UnitZ, front.Value, -front.Value }, WallGap, FootHeld),
            Mount.Ceiling => (new[] { Vector3.UnitZ }, RestingGap, 0),
            _ => (new[] { -Vector3.UnitZ }, RestingGap, FootHeld),
        };
        float gap = sides.Min(side => Gap(index, piece, side, share, mount == Mount.Ceiling ? float.PositiveInfinity : Sunk));
        return gap <= allowed ? null : gap;
    }

    /// <param name="share">Part of that side that must have something behind it.</param>
    /// <param name="sunk">How deep the piece may be inside what holds it: a chain goes a long way into a vault.</param>
    float Gap(int index, Piece piece, Vector3 side, float share, float sunk)
    {
        float edge = piece.Body.Max(p => Vector3.Dot(p, side));
        float depth = edge - piece.Body.Min(p => Vector3.Dot(p, side));
        float inside = Math.Clamp(depth / 2, 1, sunk);
        var outer = Spread(Points(piece.Body).Where(p => Vector3.Dot(p, side) > edge - MathF.Max(1.5f, depth * 0.1f)).ToList());
        var distances = outer.Select(p => space.Cast(p - side * inside, side, float.PositiveInfinity, index).Distance - inside - (edge - Vector3.Dot(p, side))).OrderBy(d => d).ToList();
        return distances[(int)(share * (distances.Count - 1))];
    }

    /// Against a wall or in a corner, the open side is the one to face.
    bool ShowsItsBack(int index, Piece piece, Vector3 front)
    {
        front = new(front.X, front.Y, 0);
        if (front.Length() < 0.5f) return false; // Lies flat and shows its top.
        front = Vector3.Normalize(front);
        var (low, high) = Solid.Bounds(piece.Body);
        var centre = (low + high) / 2;
        float ahead = Open(front), behind = Open(-front);
        return ahead < Clearance && behind > ahead;

        float Open(Vector3 way) => space.Cast(centre, way, float.PositiveInfinity, index).Distance - piece.Body.Max(p => Vector3.Dot(p - centre, way));
    }

    /// Corners and middles of the faces: a large face has few corners.
    static IEnumerable<Vector3> Points(IReadOnlyList<Vector3> corners)
    {
        for (int i = 0; i + 2 < corners.Count; i += 3)
        {
            var (a, b, c) = (corners[i], corners[i + 1], corners[i + 2]);
            yield return a;
            yield return b;
            yield return c;
            yield return (a + b + c) / 3;
            yield return (a + b) / 2;
            yield return (b + c) / 2;
            yield return (c + a) / 2;
        }
    }

    static List<Vector3> Spread(List<Vector3> points) =>
        points.Count <= Samples ? points : Enumerable.Range(0, Samples).Select(i => points[(int)((long)i * points.Count / Samples)]).ToList();

    static string Name(Vector3 way)
    {
        var size = Vector3.Abs(way);
        if (size.Z > size.X && size.Z > size.Y) return way.Z > 0 ? "the ceiling" : "the floor";
        return size.X > size.Y ? way.X > 0 ? "the east" : "the west" : way.Y > 0 ? "the north" : "the south";
    }
}
