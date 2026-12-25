using System.Globalization;
using System.Numerics;

namespace CastleScenery;

/// <summary>Finds the small pieces that stand or lie on a piece of furniture and reach over its edge: a part of the foot in the void, far enough past the edge
/// to be seen, with a real drop under it.</summary>
/// <remarks><see cref="PlacementCheck"/> calls a piece held as soon as a fifth of its foot rests on something: feet are hollow, floors are rough. A register
/// that hangs a fifth of its width over its desk passes there. Here the underside is looked at on a grid, and only the part of it that is the foot: the arms
/// of a candlestick, the belly of a pot and the top of a leaning book are above it. What a floor holds is left out: a floor ends where the room does.</remarks>
/// <param name="isGround">Floors, and what is as large as one.</param>
sealed class EdgeCheck(IReadOnlyList<Piece> pieces, Space space, OverlapCheck overlaps, Func<Piece, bool> isGround)
{
    public const string Rule = "edge";

    /// Points along the longest side of a piece, and the least distance between two of them.
    const int Along = 24;
    const float LeastStep = .75f;
    /// How high the foot reaches over the lowest point, in units and as a share of the height.
    const float Foot = 3, FootShare = .06f;
    /// How deep a piece may be sunk into what holds it.
    const float Sunk = 24;
    /// Fewer points tell nothing: a piece that touches the ground by a tip.
    const int Fewest = 6;
    /// Under the part that hangs over: less is a step, a plate or the book below.
    const float Drop = 12;
    /// Refused when more of the foot than this hangs over, further than that.
    const float Share = .08f, Reach = 3;

    /// <param name="Over">Share of the foot in the void.</param>
    /// <param name="Out">How far the foot reaches past what holds it.</param>
    /// <param name="Below">The usual drop under that part. Infinity when nothing is below.</param>
    /// <param name="On">What holds the rest.</param>
    public sealed record Overhang(float Over, float Out, float Below, Piece On)
    {
        public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"reaches over the edge: {Over:0%} of its foot is in the void, up to {Out:0.#} units past {On}, {(float.IsInfinity(Below) ? "with nothing below" : $"{Below:0} units above what is below")}");
    }

    /// <returns>Null when the piece lies wholly on what holds it, or nearly.</returns>
    public Overhang Problem(int index) => Measure(index) is { Over: >= Share, Out: >= Reach } found ? found : null;

    /// <returns>Null when nothing hangs over, or when a floor holds the piece.</returns>
    Overhang Measure(int index)
    {
        var piece = pieces[index];
        var (low, high) = Solid.Bounds(piece.Body);
        var size = high - low;

        float step = MathF.Max(LeastStep, MathF.Max(size.X, size.Y) / Along), top = low.Z + MathF.Max(Foot, FootShare * size.Z), inside = Math.Clamp(size.Z / 2, 1, Sunk);
        var shape = overlaps.Shape(piece);
        var (held, over) = (new List<(Vector2 At, int Owner)>(), new List<(Vector2 At, float Below)>());
        for (float x = low.X + step / 2; x < high.X; x += step)
            for (float y = low.Y + step / 2; y < high.Y; y += step)
            {
                float bottom = low.Z - 1 + shape.Cast(new(x, y, low.Z - 1), Vector3.UnitZ).Distance;
                if (bottom > top) continue;
                var under = space.Cast(new(x, y, bottom + inside), -Vector3.UnitZ, float.PositiveInfinity, index);
                // Seen from behind, the face is the underside of what the piece is sunk into.
                if (under.Owner >= 0 && (under.IsBehind || under.Distance - inside <= Drop)) held.Add((new(x, y), under.Owner));
                else over.Add((new(x, y), under.Distance - inside));
            }
        if (over.Count == 0 || held.Count == 0 || held.Count + over.Count < Fewest) return null;
        var on = pieces[held.CountBy(h => h.Owner).MaxBy(h => h.Value).Key];
        if (isGround(on)) return null;
        float reach = over.Max(o => held.Min(h => Vector2.Distance(h.At, o.At)));
        return new((float)over.Count / (held.Count + over.Count), reach, over.Select(o => o.Below).Order().ElementAt(over.Count / 2), on);
    }
}
