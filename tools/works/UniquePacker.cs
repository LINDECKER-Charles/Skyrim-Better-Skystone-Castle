using System.Numerics;
using CastleScenery;
using Hold = CastleWorks.Uniques.Hold;

namespace CastleWorks;

/// <summary>Fills the places that the room gives with the unique items of their part of the collection: a suit on each stand, the great relics alone in the niches, arms in even
/// rows on the walls, small things in rows in the cases.</summary>
sealed class UniquePacker
{
    /// Between two pieces, and between two rows.
    const float Gap = 6, RowGap = 8;
    /// Between the back of a piece and the wall: no two faces share a plane.
    const float OffWall = 0.5f;
    /// Where the lowest row of a wall starts, unless the bay says otherwise.
    const float FromFloor = 30;
    const string Stand = "stand", Wall = "wall", Case = "case", Shelf = "shelf", Niche = "niche", Pedestal = "pedestal";

    static readonly string[] Alone = [Niche, Pedestal, Stand];

    /// <summary>A place of the room for the collection. Its axes: +Y goes into the wall, the visitor stands on the side of -Y.</summary>
    /// <param name="Kind">wall, case, shelf, niche, pedestal or stand.</param>
    /// <param name="At">Middle of its back edge: on the floor, or on the surface that things lie on.</param>
    /// <param name="Size">Width, depth and height that are free.</param>
    /// <param name="Holds">Only these kinds of items.</param>
    /// <param name="Spots">How many pieces or suits stand side by side in it, one when left out: niches, pedestals and stands only.</param>
    /// <param name="From">Height of the lowest row of a wall.</param>
    public sealed record Bay(string Key, string Kind, string Stratum, float[] At, float[] Turn, float[] Size, string[] Holds = null, int Spots = 1, float? From = null)
    {
        public Matrix4x4 Frame => Piece.Rotation(0, 0, (Turn?[2] ?? 0) * Geometry.Degree) * Matrix4x4.CreateTranslation(At[0], At[1], At[2]);

        public bool Takes(Lot lot) => Stratum == lot.Stratum && (Holds == null || lot.Pieces.All(p => Holds.Contains(p.Item.Family)));
    }

    /// <summary>A model as it is shown: its turn, and the room that it takes from its own origin.</summary>
    public sealed record Shown(Uniques.Item Item, string Model, Matrix4x4 Turn, float Scale, Vector3 Low, Vector3 High);

    /// <summary>What takes one place: an item, or a suit.</summary>
    /// <param name="Hangs">How it hangs on a wall. Null when it does not.</param>
    /// <param name="Lies">How it stands or lies.</param>
    public sealed record Lot(string Key, string Stratum, int Tier, string[] Prefers, IReadOnlyList<Shown> Hangs, IReadOnlyList<Shown> Lies)
    {
        public IReadOnlyList<Shown> Pieces => Hangs ?? Lies;
        public bool IsSuit => Pieces[0].Item.Worn;
        public IReadOnlyList<Shown> In(Hold hold) => hold == Hold.Hangs ? Hangs : Lies;
    }

    /// <param name="Turn">Of the piece in the room.</param>
    public sealed record Placed(Uniques.Item Item, string Model, Vector3 At, Matrix4x4 Turn, float Scale, string Bay);

    /// <param name="Left">What no bay has room for.</param>
    public sealed record Result(IReadOnlyList<Placed> Placed, IReadOnlyList<Lot> Left);

    readonly List<Placed> placed = [];
    readonly List<Lot> left = [];

    /// <param name="lots">In the order of the catalogue: among equals, the first one gets the best place.</param>
    public static Result Fill(IReadOnlyList<Bay> bays, IReadOnlyList<Lot> lots)
    {
        var packer = new UniquePacker();
        foreach (var part in lots.GroupBy(l => l.Stratum)) packer.Fill(bays.Where(b => b.Stratum == part.Key).ToList(), part.ToList());
        return new(packer.placed, packer.left);
    }

    void Fill(List<Bay> bays, List<Lot> lots)
    {
        var singles = bays.Where(b => Alone.Contains(b.Kind)).SelectMany(b => Enumerable.Range(0, b.Spots).Select(i => new Single(b, i))).ToList();
        var rows = bays.Where(b => !Alone.Contains(b.Kind)).Select(b => new Rows(b)).ToList();
        // The great ones choose first, then the big ones: a small piece fits in what is left.
        foreach (var lot in lots.OrderBy(l => l.IsSuit ? 0 : l.Tier == 1 ? 1 : 2).ThenBy(l => Array.IndexOf(Order, l.Pieces[0].Item.Family)).ThenByDescending(Tallest))
            if (!(lot.IsSuit ? IntoSingle(lot, Stand) : lot.Tier == 1 ? lot.Prefers.Where(Alone.Contains).Concat([Niche, Pedestal]).Any(k => IntoSingle(lot, k)) || IntoRows(lot) : IntoRows(lot)))
                left.Add(lot);
        // What found no row may still stand alone, once the great relics have chosen.
        foreach (var lot in left.Where(l => !l.IsSuit && l.Stratum == lots[0].Stratum).ToList())
            if (IntoSingle(lot, Niche) || IntoSingle(lot, Pedestal)) left.Remove(lot);
        foreach (var bay in rows) placed.AddRange(bay.Place());

        bool IntoSingle(Lot lot, string kind)
        {
            var place = singles.Where(s => !s.Taken && s.Bay.Kind == kind && s.Bay.Takes(lot) && s.HoldOf(lot) != null).OrderBy(s => s.Bay.Size[2]).FirstOrDefault();
            if (place == null) return false;
            placed.AddRange(place.Put(lot));
            return true;
        }

        bool IntoRows(Lot lot) => lot.Prefers.Any(kind => rows.Any(r => r.Bay.Kind == kind && r.Bay.Takes(lot) && r.TryAdd(lot)));
    }

    /// Kinds that hang or lie beside one another.
    static readonly string[] Order = ["greatsword", "battleaxe", "warhammer", "staff", "bow", "crossbow", "sword", "axe", "mace", "dagger", "ammo", "shield", "mask", "helmet", "cuirass", "robe", "gauntlets", "boots",
        "claw", "book", "scroll", "relic", "other", "gem", "circlet", "amulet", "ring"];

    static float Tallest(Lot lot) => lot.Pieces.Max(p => p.High.Z) - lot.Pieces.Min(p => p.Low.Z);

    static (Vector3 Low, Vector3 High) BoxOf(IReadOnlyList<Shown> pieces) => (pieces.Select(p => p.Low).Aggregate(Vector3.Min), pieces.Select(p => p.High).Aggregate(Vector3.Max));

    /// <param name="at">Middle of the underside of the box of the lot, in the axes of the bay.</param>
    static IEnumerable<Placed> PutAt(Bay bay, IReadOnlyList<Shown> pieces, Vector3 at)
    {
        var (low, high) = BoxOf(pieces);
        var origin = at - new Vector3((low.X + high.X) / 2, (low.Y + high.Y) / 2, low.Z);
        return pieces.Select(p => new Placed(p.Item, p.Model, Vector3.Transform(origin, bay.Frame), p.Turn * Piece.Rotation(0, 0, (bay.Turn?[2] ?? 0) * Geometry.Degree), p.Scale, bay.Key)).ToList();
    }

    /// <summary>A place for one lot.</summary>
    sealed class Single(Bay bay, int index)
    {
        public Bay Bay { get; } = bay;
        public bool Taken { get; private set; }
        float Width => Bay.Size[0] / Bay.Spots;

        /// <summary>What hangs has the back of a niche; on a pedestal nothing does.</summary>
        public Hold? HoldOf(Lot lot) => new[] { Hold.Hangs, Hold.Lies }.Where(h => (h == Hold.Lies || Bay.Kind == Niche) && lot.In(h) is { } pieces && Fits(pieces)).Select(h => (Hold?)h).FirstOrDefault();

        bool Fits(IReadOnlyList<Shown> pieces)
        {
            var size = BoxOf(pieces) is var (low, high) ? high - low : default;
            return size.X <= Width && size.Y <= Bay.Size[1] && size.Z <= Bay.Size[2];
        }

        public IEnumerable<Placed> Put(Lot lot)
        {
            Taken = true;
            var hold = HoldOf(lot).Value;
            var pieces = lot.In(hold);
            var size = BoxOf(pieces) is var (low, high) ? high - low : default;
            float x = -Bay.Size[0] / 2 + Width * (index + 0.5f);
            return PutAt(Bay, pieces, hold == Hold.Hangs ? new(x, -OffWall - size.Y / 2, (Bay.Size[2] - size.Z) / 2) : new(x, -Bay.Size[1] / 2, 0));
        }
    }

    /// <summary>A wall, a case or a shelf: rows of pieces, each row in its middle. A row goes along the wall; the next one is above it, or in front of it on a table.</summary>
    sealed class Rows(Bay bay)
    {
        sealed class Row { public float Across, Along; public List<Lot> Lots = []; }

        readonly List<Row> rows = [];
        public Bay Bay { get; } = bay;
        bool Hangs => Bay.Kind == Wall;
        float Start => Hangs ? Bay.From ?? FromFloor : 0;
        float Room => (Hangs ? Bay.Size[2] - Start : Bay.Size[1]) - rows.Sum(r => r.Across + RowGap);

        Vector3 SizeOf(Lot lot) => BoxOf(lot.In(Hangs ? Hold.Hangs : Hold.Lies)) is var (low, high) ? high - low : default;

        public bool TryAdd(Lot lot)
        {
            if (lot.In(Hangs ? Hold.Hangs : Hold.Lies) == null) return false;
            var size = SizeOf(lot);
            var (across, along, over) = Hangs ? (size.Z, size.X, size.Y) : (size.Y, size.X, size.Z);
            if (over > (Hangs ? Bay.Size[1] : Bay.Size[2]) || along > Bay.Size[0]) return false;
            // A row holds pieces of about one height: a ring does not hang among swords.
            var row = rows.FirstOrDefault(r => across <= r.Across && across >= r.Across * 0.6f && r.Along + Gap + along <= Bay.Size[0]);
            if (row == null)
            {
                if (across > Room || Bay.Kind == Shelf && rows.Count > 0) return false;
                rows.Add(row = new() { Across = across, Along = -Gap });
            }
            row.Along += Gap + along;
            row.Lots.Add(lot);
            return true;
        }

        public IEnumerable<Placed> Place()
        {
            if (rows.Count == 0) yield break;
            // What is left goes evenly between the rows, above and below.
            float free = (Room + RowGap * rows.Count) / (rows.Count + 1), at = Start + free;
            // On a table, the tall ones stand behind.
            foreach (var row in Hangs ? rows : rows.OrderByDescending(r => r.Lots.Max(l => SizeOf(l).Z)).ToList())
            {
                float gap = (Bay.Size[0] - row.Lots.Sum(l => SizeOf(l).X)) / (row.Lots.Count + 1), x = -Bay.Size[0] / 2 + gap;
                foreach (var lot in row.Lots)
                {
                    var size = SizeOf(lot);
                    foreach (var piece in PutAt(Bay, lot.In(Hangs ? Hold.Hangs : Hold.Lies), Hangs
                        ? new(x + size.X / 2, -OffWall - size.Y / 2, at + (row.Across - size.Z) / 2) : new(x + size.X / 2, -at - row.Across / 2, 0))) yield return piece;
                    x += size.X + gap;
                }
                at += row.Across + free;
            }
        }
    }
}
