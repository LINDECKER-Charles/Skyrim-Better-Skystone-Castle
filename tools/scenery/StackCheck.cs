using System.Numerics;

namespace CastleScenery;

/// <summary>Blocks of architecture sunk into one another where someone sees them, their faces a hair apart: slabs piled up to fill a hole, whose edges stick out of each other. A mason
/// lays stones side by side. A platform that rises out of a floor by a step is none of these.</summary>
static class StackCheck
{
    /// <summary>Share of a block that may lie inside another one.</summary>
    public const float Allowed = 0.2f;
    /// Points looked at on each block, spread by area.
    const int Samples = 400;
    /// What lies this deep under every face of the other block is in it. Nearer, the two faces fight for the same pixels: see <see cref="FlickerCheck"/>.
    const float Skin = 0.1f;
    /// Two faces that look the same way are a hair apart up to here, and nobody would take it for a step.
    const float Hair = 6;
    /// Share of the two blocks, together, that has the face of the other one a hair away.
    const float Flush = 0.05f;
    /// Shapeless things are heaped: they have no joints.
    static readonly string[] Heaped = ["rock", "cave", "dirt", "snow", "ice", "rubble", "debris", "moss", "hay", "ruinsrub"];
    static readonly Vector3[] Ways = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];

    sealed record Block(Piece Piece, Vector3 Low, Vector3 High, Space Shape, IReadOnlyList<(Vector3 At, Vector3 Normal)> Points);

    /// <param name="isArchitecture">Part of the walls and floors.</param>
    /// <param name="isSeen">Whether someone in the room sees a point of a face that looks that way.</param>
    public static IEnumerable<Defect> Find(IReadOnlyList<Piece> pieces, Func<Piece, bool> isArchitecture, Func<Vector3, Vector3, bool> isSeen)
    {
        var blocks = pieces.Where(p => !p.IsBox && p.Body.Count > 0 && isArchitecture(p) && !Heaped.Any(h => p.Model.Contains(h, StringComparison.OrdinalIgnoreCase))).AsParallel().AsOrdered().Select(Of).ToList();
        // A stone is one shape, of the same kind as its neighbour: a pillar goes through a floor, a wall stands in it.
        return Enumerable.Range(0, blocks.Count).AsParallel().AsOrdered().SelectMany(i => Enumerable.Range(i + 1, blocks.Count - i - 1).Select(j => Judge(blocks[i], blocks[j], isSeen))).Where(d => d != null).ToList();
    }

    static Defect Judge(Block one, Block other, Func<Vector3, Vector3, bool> isSeen)
    {
        if (one.Piece.Model != other.Piece.Model || !Touch(one, other)) return null;
        var (sunk, holder, share) = Share(one, other) is var first && Share(other, one) is var second && first >= second ? (one, other, first) : (other, one, second);
        if (share <= Allowed || Nearly(one, other) + Nearly(other, one) <= Flush) return null;
        // Where the two meet: what is left of each one, near the other.
        if (!Joint(sunk, holder).Any(p => isSeen(p.At, p.Normal)) || !Joint(holder, sunk).Any(p => isSeen(p.At, p.Normal))) return null;
        return new("stacked", $"{sunk.Piece} has {share:0%} of it inside {holder.Piece}, another {Path.GetFileNameWithoutExtension(sunk.Piece.Model.Replace('\\', '/'))}", sunk.Piece.IsOurs || holder.Piece.IsOurs, 1000 * share, share, sunk.Piece, holder.Piece);
    }

    static float Share(Block one, Block other) => one.Points.Count == 0 ? 0 : (float)one.Points.Count(p => IsInside(p.At, other)) / one.Points.Count;

    static float Nearly(Block one, Block other) => one.Points.Count == 0 ? 0 : (float)one.Points.Count(p => IsInside(p.At, other) && other.Shape.Cast(p.At, p.Normal).Distance <= Hair) / one.Points.Count;

    /// The points of a block that stand out of the other one, no further than a stride.
    static IEnumerable<(Vector3 At, Vector3 Normal)> Joint(Block one, Block other)
    {
        const float Stride = 64;
        return one.Points.Where(p => Vector3.Distance(Vector3.Clamp(p.At, other.Low, other.High), p.At) < Stride && !IsInside(p.At, other));
    }

    static bool IsInside(Vector3 at, Block other) => Vector3.Clamp(at, other.Low, other.High) == at && Ways.All(way => other.Shape.Cast(at, way) is { Owner: >= 0, IsBehind: true, Distance: > Skin });

    static bool Touch(Block one, Block other) => one.Low.X < other.High.X && other.Low.X < one.High.X && one.Low.Y < other.High.Y && other.Low.Y < one.High.Y && one.Low.Z < other.High.Z && other.Low.Z < one.High.Z;

    static Block Of(Piece piece)
    {
        var body = piece.Body;
        var (low, high) = Solid.Bounds(body);
        var areas = Enumerable.Range(0, body.Count / 3).Select(i => Vector3.Cross(body[3 * i + 1] - body[3 * i], body[3 * i + 2] - body[3 * i]).Length()).ToArray();
        float step = areas.Sum() / Samples, next = step / 2, passed = 0;
        var points = new List<(Vector3, Vector3)>();
        for (int i = 0; i < areas.Length; i++)
        {
            for (int k = 0; step > 0 && next < passed + areas[i]; next += step, k++)
            {
                var (a, b, c) = (body[3 * i], body[3 * i + 1], body[3 * i + 2]);
                // Spread over the triangle by two steps that never fall in line; the same from one run to the next.
                var (u, v) = ((k * .7548777f + .37f) % 1, (k * .5698403f + .61f) % 1);
                if (u + v > 1) (u, v) = (1 - u, 1 - v);
                points.Add((a + (b - a) * u + (c - a) * v, Vector3.Cross(b - a, c - a) / areas[i]));
            }
            passed += areas[i];
        }
        return new(piece, low, high, new([(0, body)]), points);
    }
}
