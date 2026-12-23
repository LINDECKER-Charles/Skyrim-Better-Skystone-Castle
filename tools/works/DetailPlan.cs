using Mutagen.Bethesda.Plugins;
using Noggog;

namespace CastleWorks;

/// <summary>Which of the small things of a room go when the player asks for less detail. What touches goes or stays together: a row of books, a place
/// laid at a table, a pile. A bookcase is never emptied while its neighbour is full: each one keeps a row, on the same shelf in every case.</summary>
/// <remarks>Geometry only: it knows nothing of plugins. The same pieces give the same answer, whatever their order.</remarks>
static class DetailPlan
{
    /// <summary>The last level, that shows the least.</summary>
    public const int Lowest = 3;

    /// <summary>Pieces this close touch one another.</summary>
    const float Touch = 1.5f;

    /// <summary>How far the bottom of a pile may be from the top of what carries it.</summary>
    const float Rest = 6;

    /// <summary>Wider than this, a box is a part of the room rather than a table or a case.</summary>
    const float Widest = 420;

    /// <summary>A case is at least this high above what stands in it, and the height of one of its shelves.</summary>
    const float Shelf = 24;

    /// <summary>Height above the foot of a case that people look at first.</summary>
    const float Eye = 80;

    /// <summary>What stands on nothing known is shared out by squares of the floor.</summary>
    const float Square = 512;

    /// <param name="Group">What must keep its share: a layer, or the free pieces of a room. Null for what only carries.</param>
    /// <param name="Goes">False for what stays whatever the level.</param>
    /// <param name="Lost">Cannot be copied, so that it goes with its layer from level 2 on: the others make up for it.</param>
    /// <param name="Last">The last level that shows it when someone decided it, 1 to 3; null to let the plan choose.</param>
    public sealed record Piece(FormKey Key, Geometry.Footprint Box, int Shapes, string Group, bool Goes, int? Last = null, bool Lost = false);

    /// <summary>Pieces that touch, and what carries them.</summary>
    /// <param name="InCase">Stands inside its carrier, on a shelf, rather than on top of it.</param>
    /// <param name="Above">Height above the foot of the carrier.</param>
    sealed record Pile(IReadOnlyList<Piece> Pieces, string Carrier, bool InCase, float Above)
    {
        public string Key => Pieces[0].Key.ToString();
        public double Cost => (double)Pieces.Sum(p => p.Shapes) / Pieces.Count;
    }

    /// <param name="shares">Share of each group that the levels 2 and 3 keep.</param>
    /// <returns>For each piece that goes, the last level that shows it: 1 or 2.</returns>
    public static IReadOnlyDictionary<FormKey, int> Of(IEnumerable<Piece> room, IReadOnlyDictionary<int, double> shares)
    {
        var all = room.OrderBy(p => p.Key.ToString(), StringComparer.Ordinal).ToList();
        var counts = all.Where(p => p.Group != null).GroupBy(p => p.Group).ToDictionary(g => g.Key, g => g.Count());
        var pieces = all.Where(p => !p.Lost).ToList();
        var goes = Loose(pieces);
        var kept = pieces.Where(p => p.Group != null && !goes.Contains(p.Key)).GroupBy(p => p.Group).ToDictionary(g => g.Key, g => g.Count());
        var last = new Dictionary<FormKey, int>();
        // Each carrier in its turn, the cheapest piles first.
        var left = Piles(pieces, goes).GroupBy(p => p.Carrier).SelectMany(g => InOrder(g).Select((pile, turn) => (Pile: pile, Turn: turn)))
            .OrderBy(p => p.Turn).ThenBy(p => p.Pile.Cost).ThenBy(p => p.Pile.Key, StringComparer.Ordinal).ToList();
        for (int level = Lowest; level > 1; level--)
            foreach (var one in left.ToList())
            {
                bool shown = one.Pile.Pieces.Max(p => p.Last) is { } asked ? asked >= level
                    : one.Pile.InCase && one.Turn == 0 || one.Pile.Pieces.Any(p => kept.GetValueOrDefault(p.Group) < Math.Ceiling(counts[p.Group] * shares[level]));
                if (!shown) continue;
                left.Remove(one);
                foreach (var piece in one.Pile.Pieces)
                {
                    kept[piece.Group] = kept.GetValueOrDefault(piece.Group) + 1;
                    if (level < Lowest) last[piece.Key] = level;
                }
            }
        foreach (var piece in left.SelectMany(p => p.Pile.Pieces)) last[piece.Key] = 1;
        return last;
    }

    /// <summary>In a case the shelf at the height of the eyes first, on a table what makes a whole; a thing alone comes last.</summary>
    static IEnumerable<Pile> InOrder(IEnumerable<Pile> piles) => piles.OrderBy(p => p.InCase ? MathF.Round(MathF.Abs(p.Above - Eye) / Shelf) : 0)
        .ThenBy(p => p.Pieces.Count == 1).ThenBy(p => p.Cost).ThenBy(p => p.Key, StringComparer.Ordinal);

    /// <summary>What may go: not what carries something that stays.</summary>
    static HashSet<FormKey> Loose(IReadOnlyList<Piece> pieces)
    {
        var goes = pieces.Where(p => p.Goes).Select(p => p.Key).ToHashSet();
        bool changed = true;
        while (changed)
        {
            var staying = pieces.Where(p => !goes.Contains(p.Key)).ToList();
            changed = goes.RemoveWhere(k => pieces.First(p => p.Key == k) is var piece && staying.Any(s => LiesOn(s.Box, piece.Box))) > 0;
        }
        return goes;
    }

    static bool LiesOn(Geometry.Footprint one, Geometry.Footprint other) => Covers(other, one) && MathF.Abs(one.Min.Z - other.Max.Z) <= 2 * Touch;

    /// <summary>True when the middle of a box lies over another one, seen from above.</summary>
    static bool Covers(Geometry.Footprint under, Geometry.Footprint box)
    {
        var (x, y) = ((box.Min.X + box.Max.X) / 2, (box.Min.Y + box.Max.Y) / 2);
        return x > under.Min.X && x < under.Max.X && y > under.Min.Y && y < under.Max.Y;
    }

    static List<Pile> Piles(IReadOnlyList<Piece> pieces, IReadOnlySet<FormKey> goes)
    {
        var loose = pieces.Where(p => goes.Contains(p.Key)).ToList();
        var carriers = pieces.Where(p => !goes.Contains(p.Key) && p.Box.Max.X - p.Box.Min.X <= Widest && p.Box.Max.Y - p.Box.Min.Y <= Widest).ToList();
        var margin = new P3Float(Touch, Touch, Touch);
        var piles = new List<Pile>();
        while (loose.Count > 0)
        {
            var members = new List<Piece> { loose[0] };
            loose.RemoveAt(0);
            for (int i = 0; i < members.Count; i++)
            {
                var around = new Geometry.Footprint(members[i].Box.Min - margin, members[i].Box.Max + margin);
                members.AddRange(loose.Where(p => around.Overlaps(p.Box)));
                loose.RemoveAll(members.Contains);
            }
            piles.Add(PileOf(members.OrderBy(p => p.Key.ToString(), StringComparer.Ordinal).ToList(), carriers));
        }
        return piles;
    }

    static Pile PileOf(IReadOnlyList<Piece> members, IReadOnlyList<Piece> carriers)
    {
        var box = new Geometry.Footprint(new(members.Min(p => p.Box.Min.X), members.Min(p => p.Box.Min.Y), members.Min(p => p.Box.Min.Z)),
            new(members.Max(p => p.Box.Max.X), members.Max(p => p.Box.Max.Y), members.Max(p => p.Box.Max.Z)));
        var carrier = carriers.Where(c => Covers(c.Box, box) && (IsUnder(c.Box) || IsAround(c.Box))).OrderBy(c => Size(c.Box)).FirstOrDefault();
        return carrier == null ? new(members, $"{MathF.Floor(box.Min.X / Square)} {MathF.Floor(box.Min.Y / Square)}", false, 0)
            : new(members, carrier.Key.ToString(), IsAround(carrier.Box), box.Min.Z - carrier.Box.Min.Z);

        bool IsUnder(Geometry.Footprint other) => MathF.Abs(box.Min.Z - other.Max.Z) <= Rest;
        bool IsAround(Geometry.Footprint other) => other.Min.Z < box.Min.Z + Rest && other.Max.Z > box.Min.Z + Shelf;
        static float Size(Geometry.Footprint b) => (b.Max.X - b.Min.X) * (b.Max.Y - b.Min.Y) * (b.Max.Z - b.Min.Z);
    }
}
