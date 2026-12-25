using System.Globalization;
using System.Numerics;

namespace CastleScenery;

/// <summary>Finds the small pieces that stand or lie on a piece of furniture and reach over its edge: a part of the foot in the void, far enough past the edge
/// to be seen, with a real drop under it.</summary>
/// <remarks><see cref="PlacementCheck"/> calls a piece held as soon as a fifth of its foot rests on something: feet are hollow, floors are rough. A register
/// that hangs a fifth of its width over its desk passes there. Here the underside is looked at on a grid, and only the part of it that is the foot: the arms
/// of a candlestick, the belly of a pot and the top of a leaning book are above it. What a floor holds is left out: a floor ends where the room does. So is the
/// part that lies inside another piece, where nobody sees it: the earth of a bed goes under its rim. A plant that is nothing but leaves hangs over its pot on every
/// side: its stem alone has to be held.</remarks>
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
        var foot = new List<(Vector3 At, float Below, int Owner, bool IsWithin)>();
        for (float x = low.X + step / 2; x < high.X; x += step)
            for (float y = low.Y + step / 2; y < high.Y; y += step)
            {
                if (Bottom(new(x, y)) is { } bottom) foot.Add(Under(new(x, y, bottom)));
            }
        // A flower in a globe of glass, which is no body, is above its pedestal as a whole: the void begins under what is beneath it, not under itself.
        float lift = foot.Count == 0 ? 0 : Math.Clamp(foot.Min(f => f.Below), 0, Sunk);
        var held = foot.Where(f => f.IsWithin || f.Below <= lift + Drop).Select(f => (At: new Vector2(f.At.X, f.At.Y), f.Owner)).ToList();
        var over = foot.Where(f => !f.IsWithin && f.Below > lift + Drop).Select(f => (At: new Vector2(f.At.X, f.At.Y), f.Below)).ToList();
        if (over.Count == 0 || held.Count == 0 || held.Count + over.Count < Fewest) return null;
        var on = pieces[held.CountBy(h => h.Owner).MaxBy(h => h.Value).Key];
        if (isGround(on) || (piece.Mesh.IsLeaves && IsHeld(new(piece.Position.X, piece.Position.Y)))) return null;
        float reach = over.Max(o => Reached(o.At));
        return new((float)over.Count / (held.Count + over.Count), reach, over.Select(o => o.Below).Order().ElementAt(over.Count / 2), on);

        // Seen from behind, the face is the underside of what the piece is sunk into.
        (Vector3 At, float Below, int Owner, bool IsWithin) Under(Vector3 at)
        {
            var under = space.Cast(at with { Z = at.Z + inside }, -Vector3.UnitZ, float.PositiveInfinity, index);
            return (at, under.Distance - inside, under.Owner, (under.Owner >= 0 && under.IsBehind) || IsInside(at));
        }

        // By the shortest way. The edge may run askew over the grid: the nearest point that is held is not always straight across it.
        float Reached(Vector2 off)
        {
            float nearest = held.Min(h => Vector2.Distance(h.At, off));
            return held.Where(h => Vector2.Distance(h.At, off) <= nearest + 2 * step).Min(h => PastEdge(off, h.At));
        }

        // The edge is somewhere between two points of the grid, and the foot goes on past the last one: as much as the grid is wide, for a piece that is wide.
        float PastEdge(Vector2 off, Vector2 on)
        {
            var way = Vector2.Normalize(off - on);
            float length = Vector2.Distance(off, on);
            float edge = Halve(0, length, d => Bottom(on + way * d) is { } z && Under(new(on + way * d, z)) is var u && (u.IsWithin || u.Below <= lift + Drop));
            return Halve(length, length + step, d => Bottom(on + way * d) != null) - edge;
        }

        // Where something stops being so, between a place where it is and one where it is not.
        static float Halve(float yes, float no, Func<float, bool> isSo)
        {
            for (int i = 0; i < 5; i++)
                if ((yes + no) / 2 is var middle && isSo(middle)) yes = middle;
                else no = middle;
            return yes;
        }

        // Of the foot. Null where there is none.
        float? Bottom(Vector2 at) => low.Z - 1 + shape.Cast(new(at, low.Z - 1), Vector3.UnitZ).Distance is var z && z <= top ? z : null;

        // Right under the upper side of another piece, seen from within. That piece goes down past this one: a sheet of paper on a book holds nothing.
        bool IsInside(Vector3 point) => space.Cast(point, Vector3.UnitZ, Sunk, index) is { Owner: >= 0, IsBehind: true } skin && Solid.Bounds(pieces[skin.Owner].Body).Low.Z < low.Z;

        bool IsHeld(Vector2 stem) => held.Min(h => Vector2.Distance(h.At, stem)) <= over.Min(o => Vector2.Distance(o.At, stem));
    }
}
