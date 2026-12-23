using System.Numerics;

namespace CastleScenery;

/// <summary>Walks through a room from its door as the player would, and checks that everything meant to be used can be: the crosshair must meet
/// the piece before anything else, from a place where the player can stand.</summary>
sealed class ReachCheck
{
    /// Size of a step of the search, half width and height of the player, highest step the player climbs, height of the eyes.
    const float Stride = 16, HalfWidth = 20, Height = 120, Climb = 34, Eyes = 112;
    /// Reach of the crosshair: the setting fActivatePickLength:Interface, 180 in SkyrimSE.exe, that no master changes. The game casts a ray of that
    /// length from the camera along the crosshair, and takes the first thing it meets on a layer that the crosshair meets. See the README.
    public const float Reach = 180;
    const string Beyond = "out of reach: the player cannot come near it";
    static readonly Vector3[] Sole = { Vector3.Zero, new(5, 3, 0), new(-3, 5, 0), new(-5, -3, 0), new(3, -5, 0) };
    readonly IReadOnlyList<Piece> pieces;
    readonly CollisionLayers layers;
    /// What the crosshair meets, piece by piece.
    readonly IReadOnlyList<IReadOnlyList<Vector3>> picked;
    readonly Space space, floors;
    /// Boards of a section: they stand in front of what it opens until it is bought.
    readonly IReadOnlySet<string> boards;

    /// <param name="bought">The same room, with everything bought. Null when that is what the pieces are.</param>
    /// <param name="layers">The layers that the crosshair meets. Every one when left out.</param>
    public ReachCheck(IReadOnlyList<Piece> pieces, IReadOnlyList<Piece> bought = null, CollisionLayers layers = null)
    {
        this.pieces = pieces;
        this.layers = layers ??= CollisionLayers.Everything;
        boards = bought == null ? new HashSet<string>() : pieces.Select(p => p.Id).Except(bought.Select(p => p.Id)).ToHashSet();
        picked = pieces.Select(p => p.Picked(layers)).ToList();
        space = new(picked.Select((p, i) => (i, p)));
        // Doors open, and the boxes of activators without a model let the player through. An invisible model, such as a click trigger, stops them.
        floors = new(pieces.Select((p, i) => (i, p.IsDoor || (p.IsBox && p.Model == "") ? Array.Empty<Vector3>() : p.Collision)));
    }

    /// <param name="newGame">The room as a new game shows it.</param>
    /// <param name="bought">The same room, with everything bought.</param>
    /// <param name="arrivals">Where the doors of the room drop the player.</param>
    /// <param name="layers">The layers that the crosshair meets.</param>
    /// <param name="judged">The pieces to judge, among ours. All of them when left out.</param>
    public static IEnumerable<string> Problems(IReadOnlyList<Piece> newGame, IReadOnlyList<Piece> bought, IReadOnlyList<Vector3> arrivals, CollisionLayers layers = null, Func<Piece, bool> judged = null)
    {
        // Behind the boards of a section that is not built yet, a piece waits for the purchase.
        var waiting = bought.Select(p => $"{p}: {Beyond}").ToHashSet();
        return new ReachCheck(newGame, bought, layers).Problems(arrivals, judged).Where(p => !waiting.Contains(p)).Concat(new ReachCheck(bought, layers: layers).Problems(arrivals, judged));
    }

    /// <summary>Every place where the player can stand, walking from the doors of the room.</summary>
    public IReadOnlyList<Vector3> Standing(IReadOnlyList<Vector3> arrivals) => Walk(arrivals);

    /// <param name="arrivals">Where the doors of the room drop the player.</param>
    /// <param name="judged">The pieces to judge, among ours. All of them when left out.</param>
    public IEnumerable<string> Problems(IReadOnlyList<Vector3> arrivals, Func<Piece, bool> judged = null)
    {
        var asked = pieces.Select((p, i) => (Piece: p, Index: i)).Where(p => p.Piece.IsOurs && p.Piece.IsUsed && judged?.Invoke(p.Piece) != false).ToList();
        // A room without a door, such as what is left of a room that a save may still hold, has nobody to walk in: fine as long as nothing waits there.
        if (asked.Count == 0 && (judged != null || arrivals.Count == 0)) return [];
        var walked = Walk(arrivals);
        if (walked.Count == 0) return new[] { "the player cannot walk from any of its doors" };
        return asked.AsParallel().AsOrdered()
            .Select(p => Problem(p.Index, walked) is { } problem ? $"{p.Piece}: {problem}" : null).Where(p => p != null).ToList();
    }

    string Problem(int index, List<Vector3> walked)
    {
        var piece = pieces[index];
        if (piece.Collision.Count == 0)
            return "cannot be used: the crosshair goes through it" + (!piece.IsBox ? "" : piece.Model == "" ? ", it has neither a model nor a box" : $", {piece.Model} is missing or has no collision");
        if (picked[index].Count == 0)
            return $"cannot be used: the crosshair goes through it, its collision is on {string.Join(", ", piece.Mesh.UsedLayers.Order().Select(layers.Name))}";
        var (low, high) = Solid.Bounds(picked[index]);
        var centre = (low + high) / 2;
        // The middle of a double door is the seam between its leaves: the middles of its largest faces are aimed at too.
        var targets = new[] { centre, new(centre.X, centre.Y, high.Z - (high.Z - low.Z) * 0.15f), new(centre.X, centre.Y, low.Z + (high.Z - low.Z) * 0.25f) }
            .Concat(LargestFaces(piece.Collision, 4)).ToArray();
        var near = walked.Select(p => p + Vector3.UnitZ * Eyes).Where(e => Vector3.Distance(e, Vector3.Clamp(e, low, high)) < Reach).ToList();
        if (near.Count == 0) return Beyond;

        var blockers = new Dictionary<int, int>();
        foreach (var eye in near)
            foreach (var target in targets)
            {
                var hit = space.Cast(eye, Vector3.Normalize(target - eye), Reach);
                if (hit.Owner == index) return null;
                if (hit.Owner >= 0) blockers[hit.Owner] = blockers.GetValueOrDefault(hit.Owner) + 1;
            }
        if (blockers.Count == 0) return "out of reach: too far from where the player can stand";
        var blocker = pieces[blockers.MaxBy(b => b.Value).Key];
        return boards.Contains(blocker.Id) ? null : $"out of reach: {blocker.Name} is in the way";
    }

    static IEnumerable<Vector3> LargestFaces(IReadOnlyList<Vector3> corners, int count) =>
        Enumerable.Range(0, corners.Count / 3).Select(i => (A: corners[3 * i], B: corners[3 * i + 1], C: corners[3 * i + 2]))
            .OrderByDescending(f => Vector3.Cross(f.B - f.A, f.C - f.A).LengthSquared()).Take(count).Select(f => (f.A + f.B + f.C) / 3);

    /// Every place the player can stand, one step after another. One grid for all the doors: they mostly lead to the same floors.
    List<Vector3> Walk(IReadOnlyList<Vector3> arrivals)
    {
        var walked = new Dictionary<(int, int, int), Vector3>();
        var tried = new HashSet<(int, int, int)>();
        var steps = arrivals.Select(a => (X: (int)MathF.Round(a.X / Stride), Y: (int)MathF.Round(a.Y / Stride), From: a.Z)).ToList();
        while (steps.Count > 0)
        {
            var reached = steps.Where(s => tried.Add((s.X, s.Y, Level(s.From)))).ToList().AsParallel().AsOrdered()
                .Select(s => (s.X, s.Y, Foot: Stand(s.X * Stride, s.Y * Stride, s.From))).Where(s => s.Foot != null).ToList();
            steps = reached.Where(s => walked.TryAdd((s.X, s.Y, Level(s.Foot.Value.Z)), s.Foot.Value))
                .SelectMany(s => new[] { (s.X + 1, s.Y, s.Foot.Value.Z), (s.X - 1, s.Y, s.Foot.Value.Z), (s.X, s.Y + 1, s.Foot.Value.Z), (s.X, s.Y - 1, s.Foot.Value.Z) }).ToList();
        }
        return walked.Values.ToList();

        static int Level(float z) => (int)MathF.Round(z / 16);
    }

    /// Where the feet land when the player steps there from a given height. Null when there is no floor or no room.
    Vector3? Stand(float x, float y, float from)
    {
        // A foot is not a point: it does not fall between two slabs.
        var above = new Vector3(x, y, from + Climb);
        float drop = Sole.Min(toe => floors.Cast(above + toe, -Vector3.UnitZ, 200).Distance);
        if (float.IsInfinity(drop)) return null;
        var foot = above - Vector3.UnitZ * drop;
        return Fits(foot) ? foot : null;
    }

    /// The body of the player, above the highest step it climbs, touches nothing.
    bool Fits(Vector3 foot)
    {
        for (float z = Climb + 6; z <= Height; z += 20)
            for (int side = 0; side < 8; side++)
            {
                var way = new Vector3(MathF.Cos(side * MathF.PI / 4), MathF.Sin(side * MathF.PI / 4), 0);
                if (floors.Cast(foot + Vector3.UnitZ * z, way, HalfWidth).Owner >= 0) return false;
            }
        return true;
    }
}
