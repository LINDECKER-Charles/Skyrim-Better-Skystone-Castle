using Mutagen.Bethesda.Plugins;
using Noggog;

namespace CastleWorks;

/// <summary>Which of the small things of a room go when the player asks for less detail. What touches goes or stays together: a row of books, a place
/// laid at a table, a pile, and so does what stands on one shelf of a case or in one dish. No case, no shelf on a wall and no dish that stays
/// is ever emptied: each case keeps a row, at the same height in all.</summary>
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

    /// <summary>A dish, a basket or a tray is no wider, and lower than a shelf is high.</summary>
    const float Dish = 130;

    /// <summary>How many times the room of its carrier a thing may take.</summary>
    const float Wider = 4;

    /// <summary>Height above the foot of a case that people look at first.</summary>
    const float Eye = 80;

    /// <summary>What stands on nothing known is shared out by squares of the floor.</summary>
    const float Square = 512;

    /// <param name="Group">What must keep its share: a layer, or the free pieces of a room. Null for what only carries.</param>
    /// <param name="Goes">False for what stays whatever the level.</param>
    /// <param name="Lost">Cannot be copied, so that it goes with its layer from level 2 on: the others make up for it.</param>
    /// <param name="Root">Where a plant grows, which its leaves do not tell: the pot around that place carries it.</param>
    /// <param name="Holds">Made to hold things, and sad without any: a bookcase, a shelf on a wall, a crate.</param>
    /// <param name="Last">The last level that shows it when someone decided it, 1 to 3; null to let the plan choose.</param>
    public sealed record Piece(FormKey Key, Geometry.Footprint Box, int Shapes, string Group, bool Goes, int? Last = null, bool Lost = false, P3Float? Root = null, bool Holds = false);

    /// <summary>Pieces that touch, and what carries them.</summary>
    /// <param name="InCase">Stands on a shelf, that would be sad without anything, rather than on a table.</param>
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
            changed = goes.RemoveWhere(k => pieces.First(p => p.Key == k) is var piece && staying.Any(s => LiesOn(s.Box, piece.Box) || s.Root is { } root && GrowsIn(root, piece.Box))) > 0;
        }
        return goes;
    }

    /// <summary>A skull lies on a book, a little sunk into it, or on the lowest books of a row: anywhere between its foot and its top. But a tray does not
    /// lie on the roll in its middle.</summary>
    static bool LiesOn(Geometry.Footprint one, Geometry.Footprint other) => Covers(other, one) && Floor(one) <= Wider * Floor(other) && one.Min.Z >= other.Min.Z - Rest && one.Min.Z <= other.Max.Z + 2 * Touch;

    static bool GrowsIn(P3Float root, Geometry.Footprint pot) => root.X > pot.Min.X && root.X < pot.Max.X && root.Y > pot.Min.Y && root.Y < pot.Max.Y && root.Z > pot.Min.Z - Rest && root.Z < pot.Max.Z + Rest;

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
        var cases = loose.ToDictionary(p => p.Key, p => CarrierOf(p.Box, carriers.Where(c => IsCaseOf(c, p.Box)))?.Key);
        var dishes = loose.ToDictionary(p => p.Key, p => CarrierOf(p.Box, carriers.Where(c => IsDishOf(c.Box, p.Box)))?.Key);
        var margin = new P3Float(Touch, Touch, Touch);
        var piles = new List<Pile>();
        while (loose.Count > 0)
        {
            // From the lowest up, so that a row starts at its board.
            var first = loose.MinBy(p => p.Box.Min.Z);
            var members = new List<Piece> { first };
            loose.Remove(first);
            for (int i = 0; i < members.Count; i++)
            {
                var one = members[i];
                var around = new Geometry.Footprint(one.Box.Min - margin, one.Box.Max + margin);
                members.AddRange(loose.Where(p => AreInOne(dishes, one, p) || (AreInOne(cases, one, p) ? AreLevel(first, p) || around.Overlaps(p.Box) && AreLevel(one, p) : around.Overlaps(p.Box))));
                loose.RemoveAll(members.Contains);
            }
            piles.Add(PileOf(members.OrderBy(p => p.Key.ToString(), StringComparer.Ordinal).ToList(), carriers));
        }
        return piles;

        static bool AreInOne(IReadOnlyDictionary<FormKey, FormKey?> carriers, Piece one, Piece other) => carriers[one.Key] is { } held && held == carriers[other.Key];

        // The books of a full shelf reach the board above, and the row that stands on it: touching is not enough.
        static bool AreLevel(Piece one, Piece other) => MathF.Abs(one.Box.Min.Z - other.Box.Min.Z) < Shelf;
    }

    /// <summary>The smallest that has the box over it or in it.</summary>
    static Piece CarrierOf(Geometry.Footprint box, IEnumerable<Piece> carriers) => carriers.Where(c => Covers(c.Box, box)).OrderBy(c => Size(c.Box)).FirstOrDefault();

    static bool IsUnder(Geometry.Footprint carrier, Geometry.Footprint box) => MathF.Abs(box.Min.Z - carrier.Max.Z) <= Rest;

    static bool IsAround(Geometry.Footprint carrier, Geometry.Footprint box) => carrier.Min.Z < box.Min.Z + Rest && carrier.Max.Z > box.Min.Z + Shelf;

    static bool IsBetween(Geometry.Footprint carrier, Geometry.Footprint box) => box.Min.Z >= carrier.Min.Z - Rest && box.Min.Z <= carrier.Max.Z + Rest;

    static bool IsCaseOf(Piece carrier, Geometry.Footprint box) => carrier.Holds && IsBetween(carrier.Box, box) && !IsOnTop(carrier.Box, box);

    /// <summary>On top of a high case, whose shelves are what must not be empty. The top of a shelf on a wall is all there is of it.</summary>
    static bool IsOnTop(Geometry.Footprint carrier, Geometry.Footprint box) => IsUnder(carrier, box) && carrier.Max.Z - carrier.Min.Z > 2 * Shelf;

    static bool IsDishOf(Geometry.Footprint carrier, Geometry.Footprint box) =>
        carrier.Max.X - carrier.Min.X <= Dish && carrier.Max.Y - carrier.Min.Y <= Dish && carrier.Max.Z - carrier.Min.Z < Shelf && IsBetween(carrier, box);

    static float Floor(Geometry.Footprint b) => (b.Max.X - b.Min.X) * (b.Max.Y - b.Min.Y);

    static float Size(Geometry.Footprint b) => Floor(b) * (b.Max.Z - b.Min.Z);

    static Pile PileOf(IReadOnlyList<Piece> members, IReadOnlyList<Piece> carriers)
    {
        var box = new Geometry.Footprint(new(members.Min(p => p.Box.Min.X), members.Min(p => p.Box.Min.Y), members.Min(p => p.Box.Min.Z)),
            new(members.Max(p => p.Box.Max.X), members.Max(p => p.Box.Max.Y), members.Max(p => p.Box.Max.Z)));
        var carrier = CarrierOf(box, carriers.Where(c => IsUnder(c.Box, box) || IsAround(c.Box, box) || IsCaseOf(c, box)));
        if (carrier == null) return new(members, $"{MathF.Floor(box.Min.X / Square)} {MathF.Floor(box.Min.Y / Square)}", false, 0);
        bool inCase = IsCaseOf(carrier, box) || carrier.Group != null && IsDishOf(carrier.Box, box);
        // What lies on top of a case does not fill it.
        return new(members, carrier.Key + (inCase ? "" : " top"), inCase, box.Min.Z - carrier.Box.Min.Z);
    }
}
