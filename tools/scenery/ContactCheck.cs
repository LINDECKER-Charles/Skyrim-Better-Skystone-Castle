using System.Numerics;

namespace CastleScenery;

/// <summary>Finds the pieces that touch nothing, and the chains and ribs of which one end touches nothing.</summary>
/// <remarks><see cref="PlacementCheck"/> asks each piece what its mount calls for: a wall behind it, a ceiling above it. That lets through a piece that
/// builds a room, which has no mount, one that hangs a little off its wall, and the loose end of what is held by the other. Here every piece must touch
/// the castle, or a piece that does, with the shapes that show.</remarks>
sealed class ContactCheck(IReadOnlyList<Piece> pieces, Reviews reviews, Space space, IReadOnlySet<int> hidden, Func<Piece, bool> isFixed)
{
    public const string Rule = "contact";

    /// What nobody sees between two pieces.
    const float Near = 6;
    /// Distance between the points looked at: a first look, that most pieces pass, then a close one, wider on a piece that would have too many.
    const float Coarse = 40, Fine = 5;
    const int Most = 30_000;
    /// The part of a chain that is one of its ends.
    const float End = 0.06f, LeastEnd = 4;
    /// A rib that stands on its foot, steeper than this, may rise free. A chain cannot stand.
    const float Upright = 0.5f;
    /// How far the nearest thing is looked for.
    const float Far = 400;

    readonly Dictionary<int, IReadOnlySet<int>> touched = new();

    /// <param name="asked">Numbers of the pieces to judge.</param>
    public IEnumerable<Defect> Find(IEnumerable<int> asked) => asked.Where(Holds).SelectMany(Judge);

    IEnumerable<Defect> Judge(int index)
    {
        var piece = pieces[index];
        var group = Group(index);
        if (group == null)
        {
            if (reviews[piece.Model] is { Ends: true } review)
            {
                var ends = Ends(piece).Select(e => (e.Way, Free: Nearest(index, e.Points))).ToList();
                bool isPlanted = review.Mount != Mount.Ceiling && ends.Any(e => e.Way.Z < -Upright && e.Free.Gap <= Near);
                foreach (var (way, (gap, name)) in ends)
                    if (gap > Near && !(isPlanted && way.Z > Upright)) yield return Of($"its end towards {PlacementCheck.Name(way)} touches nothing: {Told(gap, name)}", gap);
            }
        }
        else if (group.Count > 1) yield return Of($"touches only {group.Count - 1} piece(s) that nothing holds either", group.Count);
        else
        {
            var (gap, name) = Nearest(index, Points(piece.Body, Fine));
            if (gap > Room(piece)) yield return Of($"touches nothing: {Told(gap, name)}", gap);
        }

        Defect Of(string text, float measure) => new(Rule, $"{piece}: {text}", true, measure, measure, piece);
        static string Told(float gap, string name) => float.IsInfinity(gap) ? $"nothing within {Far:0} units" : $"{gap:0} units from {name}";
    }

    /// What may be left around a piece: a banner that hangs from a post has more, once someone drew it and said so.
    float Room(Piece piece) => reviews[piece.Model] is { Mount: Mount.Wall, Gap: > Review.UsualGap and var reviewed } ? reviewed : Near;

    /// Whether others may rest on it: not a flame, a box, nor what the state hides.
    bool Holds(int index) => !hidden.Contains(index) && !pieces[index].IsBox && pieces[index].Body.Count > 0 && reviews[pieces[index].Model] is not { Mount: Mount.Free };

    /// <returns>The pieces that hold one another with this one and nothing else. Null when the castle holds them.</returns>
    HashSet<int> Group(int index)
    {
        var met = new HashSet<int> { index };
        var waiting = new Stack<int>(met);
        while (waiting.TryPop(out int one))
            foreach (int other in Touched(one))
                if (isFixed(pieces[other])) return null;
                else if (met.Add(other)) waiting.Push(other);
        return met;
    }

    IReadOnlySet<int> Touched(int index)
    {
        if (touched.TryGetValue(index, out var known)) return known;
        var met = new HashSet<int>();
        foreach (float step in new[] { Coarse, Fine })
        {
            foreach (var point in Points(pieces[index].Body, step)) space.Around(point, Near, other => other != index && !met.Contains(other) && Holds(other), met);
            if (met.Any(other => isFixed(pieces[other]))) break;
        }
        return touched[index] = met;
    }

    (float Gap, string Name) Nearest(int index, IEnumerable<Vector3> points)
    {
        (float gap, int owner) = (Far, -1);
        foreach (var point in points)
            if (space.Nearest(point, gap, other => other != index && Holds(other)) is { Owner: >= 0 } found) (gap, owner) = found;
        return owner < 0 ? (float.PositiveInfinity, "") : (gap, pieces[owner].Name);
    }

    /// The two ends of a long piece, along the longest side of its model, and where each points.
    static IEnumerable<(Vector3 Way, IReadOnlyList<Vector3> Points)> Ends(Piece piece)
    {
        var (low, high) = Solid.Bounds(piece.Mesh.Body);
        var size = high - low;
        var way = Vector3.Normalize(piece.Direction(size.X >= size.Y && size.X >= size.Z ? Vector3.UnitX : size.Y >= size.Z ? Vector3.UnitY : Vector3.UnitZ));
        var points = Points(piece.Body, Fine);
        foreach (var side in new[] { way, -way })
        {
            float edge = points.Max(p => Vector3.Dot(p, side)), length = edge - points.Min(p => Vector3.Dot(p, side));
            yield return (side, points.Where(p => Vector3.Dot(p, side) >= edge - MathF.Max(LeastEnd, End * length)).ToList());
        }
    }

    /// Points spread over the faces, their corners among them, one per cube of half the step.
    static IReadOnlyList<Vector3> Points(IReadOnlyList<Vector3> corners, float step)
    {
        float area = 0;
        for (int i = 0; i + 2 < corners.Count; i += 3) area += Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]).Length() / 2;
        step = MathF.Max(step, MathF.Sqrt(area / Most));
        var seen = new HashSet<(int, int, int)>();
        var points = new List<Vector3>();
        for (int i = 0; i + 2 < corners.Count; i += 3)
        {
            var (a, b, c) = (corners[i], corners[i + 1] - corners[i], corners[i + 2] - corners[i]);
            int cuts = Math.Max(1, (int)MathF.Ceiling(MathF.Max(b.Length(), MathF.Max(c.Length(), (c - b).Length())) / step));
            for (int u = 0; u <= cuts; u++)
                for (int v = 0; u + v <= cuts; v++)
                {
                    var point = a + b * u / cuts + c * v / cuts;
                    var cube = point * 2 / step;
                    if (seen.Add(((int)MathF.Floor(cube.X), (int)MathF.Floor(cube.Y), (int)MathF.Floor(cube.Z)))) points.Add(point);
                }
        }
        return points;
    }
}
