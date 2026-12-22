using System.Numerics;

namespace CastleScenery;

/// <summary>What a visitor would call badly placed: a piece that shows its back, lies on its side, hangs in the air or is sunk into another one.</summary>
sealed class PlacementCheck
{
    /// Gap that nobody sees under a piece.
    const float RestingGap = 3;
    /// Share of the back of a piece that must have the wall behind it, and of a foot that must have a floor below it.
    const float BackHeld = 0.5f, FootHeld = 0.2f;
    /// Ceilings are made of blocks, and a chain often ends on the joint between two of them.
    const float Joint = 4;
    /// How deep a piece may be sunk into what holds it.
    const float Sunk = 24;
    /// Room needed to look at a piece from the front.
    const float Clearance = 60;
    const int Samples = 60;

    readonly Reviews reviews;
    readonly IReadOnlyList<Piece> pieces;
    readonly Space space;
    readonly OverlapCheck overlaps;

    public PlacementCheck(IReadOnlyList<Piece> pieces, Reviews reviews)
    {
        this.pieces = pieces;
        this.reviews = reviews;
        space = new(pieces.Select((p, i) => (i, p.Body)));
        overlaps = new(pieces, p => !p.IsBox && reviews[p.Model] is not { Mount: Mount.Free });
    }

    /// <summary>Checks the pieces that our plugins placed, against everything in the room. Boxes are left out: nothing shows, and they have no front.</summary>
    /// <param name="known">Pieces that were already checked. Those of this room are added to it.</param>
    /// <param name="accepted">Places where a piece may be held by nothing.</param>
    public IEnumerable<string> Problems(ISet<string> known = null, IReadOnlySet<Vector3> accepted = null) => Enumerable.Range(0, pieces.Count).Where(i => pieces[i].IsOurs && !pieces[i].IsBox && known?.Add(pieces[i].Id) != false && accepted?.Contains(pieces[i].Position) != true).ToList()
        .AsParallel().AsOrdered().Select(i => Problem(i) is { } problem ? $"{pieces[i]}: {problem}" : null).Where(p => p != null).ToList();

    /// <summary>Where the castle itself hangs something that this check would refuse: what takes its place there is no worse.</summary>
    public IReadOnlySet<Vector3> Accepted(IEnumerable<Vector3> places)
    {
        var asked = places.ToHashSet();
        return Enumerable.Range(0, pieces.Count).Where(i => !pieces[i].IsOurs && asked.Contains(pieces[i].Position) && reviews[pieces[i].Model] != null)
            .Where(i => Problem(i) != null).Select(i => pieces[i].Position).ToHashSet();
    }

    string Problem(int index) => reviews[pieces[index].Model] switch
    {
        null => $"nobody has looked at {pieces[index].Model} yet",
        { Mount: Mount.Free or Mount.Room } => null,
        var review => Problem(index, pieces[index], review) ?? overlaps.Problem(index),
    };

    string Problem(int index, Piece piece, Review review)
    {
        var front = review.FrontAxis is { } axis ? piece.Direction(axis) : (Vector3?)null;
        bool lies = review.Mount == Mount.Wall && front is { Z: > 0.9f };
        if (!lies && review.UpAxis is { } up && piece.Direction(up).Z < MathF.Cos(review.Lean * MathF.PI / 180)) return $"leans: its top points to {Name(piece.Direction(up))}";
        if (Gap(index, piece, review, front) is { } gap)
            return $"{(review.Mount == Mount.Stands ? "floats" : "hangs in the air")}: {(float.IsInfinity(gap) ? "nothing" : $"{gap:0} units")} {review.Mount switch { Mount.Stands => "under it", Mount.Ceiling => "above it", Mount.Flat => "from its flat sides", _ => "behind it" }}";
        // A piece on a wall has its back to that wall, or it would hang in the air.
        return review.Mount is Mount.Stands or Mount.Ceiling && front is { } facing && InFront(index, piece, facing) is { } blocker
            ? $"shows its back: its front points to {Name(facing)}, against {blocker.Name}" : null;
    }

    /// Room between a piece and what should hold it. Null when it is held.
    float? Gap(int index, Piece piece, Review review, Vector3? front)
    {
        var (sides, allowed, share) = review.Mount switch
        {
            Mount.Wall when front.Value.Z > 0.9f => (new[] { -Vector3.UnitZ }, RestingGap, FootHeld),
            Mount.Wall => (new[] { -front.Value }, review.Gap, BackHeld),
            Mount.Flat => (new[] { -Vector3.UnitZ, front.Value, -front.Value }, review.Gap, FootHeld),
            Mount.Ceiling => (new[] { Vector3.UnitZ }, RestingGap, 0),
            _ => (new[] { -Vector3.UnitZ }, RestingGap, FootHeld),
        };
        float gap = sides.Min(side => Gap(index, piece, side, share, review.Mount == Mount.Ceiling ? float.PositiveInfinity : Sunk));
        return gap <= allowed ? null : gap;
    }

    /// <param name="share">Part of that side that must have something behind it.</param>
    /// <param name="sunk">How deep the piece may be inside what holds it: a chain goes a long way into a vault.</param>
    float Gap(int index, Piece piece, Vector3 side, float share, float sunk)
    {
        float edge = piece.Body.Max(p => Vector3.Dot(p, side));
        float depth = edge - piece.Body.Min(p => Vector3.Dot(p, side));
        float inside = float.IsInfinity(sunk) ? depth : Math.Clamp(depth / 2, 1, sunk);
        var outer = Spread(Solid.Points(piece.Body).Where(p => Vector3.Dot(p, side) > edge - MathF.Max(1.5f, depth * 0.1f)).ToList());
        if (float.IsInfinity(sunk)) outer.AddRange(outer.SelectMany(p => new[] { p + new Vector3(Joint, Joint, 0), p - new Vector3(Joint, Joint, 0) }).ToList());
        var distances = outer.Select(p => space.Cast(p - side * inside, side, float.PositiveInfinity, index).Distance - inside - (edge - Vector3.Dot(p, side))).OrderBy(d => d).ToList();
        return distances[(int)(share * (distances.Count - 1))];
    }

    /// What stands right in front of a piece whose back is freer. Null when it faces the open side.
    Piece InFront(int index, Piece piece, Vector3 front)
    {
        front = new(front.X, front.Y, 0);
        if (front.Length() < 0.5f) return null; // Lies flat and shows its top.
        front = Vector3.Normalize(front);
        var (low, high) = Solid.Bounds(piece.Body);
        var centre = (low + high) / 2;
        var (ahead, blocker) = Open(front);
        return ahead < Clearance && Open(-front).Room > ahead ? pieces[blocker] : null;

        (float Room, int Blocker) Open(Vector3 way)
        {
            var hit = space.Cast(centre, way, float.PositiveInfinity, index);
            return (hit.Distance - piece.Body.Max(p => Vector3.Dot(p - centre, way)), hit.Owner);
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
