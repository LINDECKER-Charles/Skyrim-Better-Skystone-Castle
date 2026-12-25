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
    /// How much further than the depth of a wall a piece may stand out: nothing is in front of it.
    const float StandsOut = 10;
    const string Stand = "stand", Wall = "wall", Case = "case", Shelf = "shelf", Niche = "niche", Pedestal = "pedestal";

    /// <summary>What a bay may ask for, beside a family, an origin, a suit or an item by its name.</summary>
    public const string Arms = "arms", Shields = "shield", Small = "small", Relics = "relic", Guild = "guild";

    static readonly Dictionary<string, string[]> Groups = new()
    {
        [Arms] = ["greatsword", "battleaxe", "warhammer", "staff", "bow", "sword", "axe", "mace", "dagger", "ammo"],
        [Small] = ["mask", "claw", "book", "scroll", "gem", "circlet", "amulet", "ring"],
        [Relics] = ["trophy", "map", "helmet", "cuirass", "robe", "gauntlets", "boots", "relic", "other"],
    };

    /// <summary>A place of the room, in its own axes: +Y goes into the wall, the visitor stands on the side of -Y.</summary>
    sealed class Bay(DeepArmoryWriter.Bay given)
    {
        public string Kind => given.Kind;
        public string Key => given.Key;
        public float Wide => given.Size[0];
        public float Deep => given.Size[1] + (given.Kind == Wall ? StandsOut : 0);
        public float High => given.Size[2];
        public float From => given.From;
        public float Scale => given.Scale;
        public Matrix4x4 Turn { get; } = Matrix4x4.CreateRotationX(given.Lean * Geometry.Degree) * Piece.Rotation(0, 0, (given.Turn?[2] ?? 0) * Geometry.Degree);
        public Vector3 InRoom(Vector3 at) => Vector3.Transform(at, Turn) + new Vector3(given.At[0], given.At[1], given.At[2]);

        /// <summary>Its fixed places. One, in its middle, when it is made for one thing.</summary>
        public IReadOnlyList<Vector3> Spots { get; } = given.Spots is { Length: > 0 } spots ? spots.Select(s => new Vector3(s[0], s[1], s[2])).ToList()
            : given.Kind is Niche or Pedestal or Stand ? [new(0, -given.Size[1] / 2, 0)] : [];

        public bool Names(Lot lot) => given.Holds?.Contains(lot.Pieces[0].Item.Key) == true;

        /// <summary>The lowest is the best: what was made for this lot, then what asks for nothing, then what waits for something else. Each time, the things of a guild go to its
        /// own places first, and the others elsewhere.</summary>
        public int Rank(Lot lot)
        {
            int wanted = given.Holds is not { Length: > 0 } ? 1 : given.Holds.Any(lot.Is) ? 0 : 2;
            return 2 * wanted + (given.Key.StartsWith(Guild + ":", StringComparison.Ordinal) == lot.Is(Guild) ? 0 : 1);
        }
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

        /// <summary>Whether a word that a bay asks for means it.</summary>
        public bool Is(string word) => Pieces.Any(p => word == p.Item.Key || word == p.Item.Set || word == p.Item.Origin || word == p.Item.Family || Groups.TryGetValue(word, out var group) && group.Contains(p.Item.Family));

        public IReadOnlyList<Shown> In(Hold hold) => hold == Hold.Hangs ? Hangs : Lies;
    }

    /// <param name="Turn">Of the piece in the room.</param>
    public sealed record Placed(Uniques.Item Item, string Model, Vector3 At, Matrix4x4 Turn, float Scale, string Bay);

    /// <param name="Left">What no bay has room for.</param>
    public sealed record Result(IReadOnlyList<Placed> Placed, IReadOnlyList<Lot> Left);

    /// <summary>Share of a row, and of a bay, that things may take: as little as is enough, so that no bay is crammed while the next one is empty.</summary>
    static readonly float[] Loads = [.2f, .25f, .3f, .35f, .4f, .45f, .5f, .55f, .6f, .65f, .7f, .75f, .8f, .85f, .9f, 1];

    readonly List<Placed> placed = [];
    readonly List<Lot> left = [];

    /// <param name="lots">In the order of the catalogue: among equals, the first one gets the best place.</param>
    public static Result Fill(IReadOnlyList<DeepArmoryWriter.Bay> bays, IReadOnlyList<Lot> lots)
    {
        var parts = lots.GroupBy(l => l.Stratum).Select(part => Loads.Select(load => new UniquePacker().Fill(bays.Where(b => b.Stratum == part.Key).Select(b => new Bay(b)).ToList(), part.ToList(), load))
            .Aggregate((best, next) => best.left.Count <= next.left.Count ? best : next)).ToList();
        return new(parts.SelectMany(p => p.placed).ToList(), parts.SelectMany(p => p.left).ToList());
    }

    UniquePacker Fill(List<Bay> bays, List<Lot> lots, float load)
    {
        var singles = bays.SelectMany(b => b.Spots.Select(s => new Single(b, s))).ToList();
        var rows = bays.Where(b => b.Spots.Count == 0).Select(b => new Rows(b, load)).ToList();
        // The great ones choose first, then the big ones: a small piece fits in what is left.
        foreach (var lot in lots.OrderBy(l => l.IsSuit ? 0 : l.Tier == 1 ? 1 : 2).ThenBy(l => Array.IndexOf(Order, l.Pieces[0].Item.Family)).ThenByDescending(Tallest))
            if (!(lot.IsSuit ? Alone(lot, Stand) : lot.Tier == 1 ? Named(lot) || Alone(lot, Niche, Pedestal) || InRow(lot) || Alone(lot, Wall, Case, Shelf) : Named(lot) || Alone(lot, Wall, Case, Shelf) || InRow(lot)))
                left.Add(lot);
        // What found no row may still stand alone, once the great relics have chosen.
        left.RemoveAll(lot => !lot.IsSuit && Alone(lot, Niche, Pedestal));
        foreach (var bay in rows) placed.AddRange(bay.Place());
        return this;

        // A place that names the item keeps it, whatever kind of place it is.
        bool Named(Lot lot) => Into(lot, s => s.Bay.Names(lot));

        bool Alone(Lot lot, params string[] kinds) => Into(lot, s => kinds.Contains(s.Bay.Kind));

        bool Into(Lot lot, Func<Single, bool> wanted)
        {
            var place = singles.Where(s => !s.Taken && wanted(s) && s.HoldOf(lot) != null).OrderBy(s => s.Bay.Rank(lot)).ThenBy(s => s.Bay.High).FirstOrDefault();
            if (place != null) placed.AddRange(place.Put(lot));
            return place != null;
        }

        // Where it is wanted first, whatever the kind of place, then where nothing else is waited for.
        bool InRow(Lot lot) => rows.Where(r => lot.Prefers.Contains(r.Bay.Kind)).OrderBy(r => r.Bay.Rank(lot)).ThenBy(r => Array.IndexOf(lot.Prefers, r.Bay.Kind)).Any(r => r.TryAdd(lot));
    }

    /// Kinds that hang or lie beside one another.
    static readonly string[] Order = ["greatsword", "battleaxe", "warhammer", "staff", "bow", "sword", "axe", "mace", "dagger", "ammo", "shield", "mask", "helmet", "cuirass", "robe", "gauntlets", "boots",
        "trophy", "claw", "map", "book", "scroll", "relic", "other", "gem", "circlet", "amulet", "ring"];

    static float Tallest(Lot lot) => lot.Pieces.Max(p => p.High.Z) - lot.Pieces.Min(p => p.Low.Z);

    static (Vector3 Low, Vector3 High) BoxOf(IReadOnlyList<Shown> pieces) => (pieces.Select(p => p.Low).Aggregate(Vector3.Min), pieces.Select(p => p.High).Aggregate(Vector3.Max));

    /// <param name="at">Middle of the underside of the box of the lot, in the axes of the bay.</param>
    static IEnumerable<Placed> PutAt(Bay bay, IReadOnlyList<Shown> pieces, Vector3 at)
    {
        var (low, high) = BoxOf(pieces);
        var origin = at - new Vector3((low.X + high.X) / 2, (low.Y + high.Y) / 2, low.Z) * bay.Scale;
        return pieces.Select(p => new Placed(p.Item, p.Model, bay.InRoom(origin), p.Turn * bay.Turn, p.Scale * bay.Scale, bay.Key)).ToList();
    }

    /// <summary>A place for one lot.</summary>
    sealed class Single(Bay bay, Vector3 at)
    {
        public Bay Bay { get; } = bay;
        public bool Taken { get; private set; }

        /// <summary>What hangs has the back of a niche, or a wall; on a pedestal nothing does.</summary>
        public Hold? HoldOf(Lot lot) => new[] { Hold.Hangs, Hold.Lies }.Where(h => (h == Hold.Hangs ? Bay.Kind is Niche or Wall : Bay.Kind != Wall) && lot.In(h) is { } pieces && Fits(pieces))
            .Select(h => (Hold?)h).FirstOrDefault();

        bool Fits(IReadOnlyList<Shown> pieces)
        {
            var size = BoxOf(pieces) is var (low, high) ? high - low : default;
            return size.X <= Bay.Wide / Bay.Spots.Count && size.Y <= Bay.Deep && size.Z <= Bay.High;
        }

        public IEnumerable<Placed> Put(Lot lot)
        {
            Taken = true;
            var hold = HoldOf(lot).Value;
            var pieces = lot.In(hold);
            var size = BoxOf(pieces) is var (low, high) ? high - low : default;
            return PutAt(Bay, pieces, hold == Hold.Hangs ? new(at.X, -OffWall - size.Y / 2, (at.Z > 0 ? at.Z : Bay.From + Bay.High / 2) - size.Z / 2) : at);
        }
    }

    /// <summary>A wall, a case or a shelf: rows of pieces, each row in its middle. A row goes along the wall; the next one is above it, or in front of it on a table.</summary>
    sealed class Rows(Bay bay, float load)
    {
        sealed class Row { public float Across, Along; public List<Lot> Lots = []; }

        readonly List<Row> rows = [];
        public Bay Bay { get; } = bay;
        bool Hangs => Bay.Kind == Wall;
        float Start => Hangs ? Bay.From : 0;
        float Whole => Hangs ? Bay.High : Bay.Deep;
        float Used => rows.Sum(r => r.Across + RowGap);

        Vector3 SizeOf(Lot lot) => BoxOf(lot.In(Hangs ? Hold.Hangs : Hold.Lies)) is var (low, high) ? high - low : default;

        public bool TryAdd(Lot lot)
        {
            if (lot.In(Hangs ? Hold.Hangs : Hold.Lies) == null) return false;
            var size = SizeOf(lot);
            var (across, along, over) = Hangs ? (size.Z, size.X, size.Y) : (size.Y, size.X, size.Z);
            if (over > (Hangs ? Bay.Deep : Bay.High) || along > Bay.Wide) return false;
            // A row holds pieces of about one height: a ring does not hang among swords.
            var row = rows.FirstOrDefault(r => across <= r.Across && across >= r.Across * 0.6f && r.Along + Gap + along <= Bay.Wide * load);
            if (row == null)
            {
                // The first row takes what it needs.
                if (across + Used > Whole * (rows.Count == 0 ? 1 : load) || Bay.Kind == Shelf && rows.Count > 0) return false;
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
            float free = (Whole - rows.Sum(r => r.Across)) / (rows.Count + 1), at = Start + free;
            // On a table, the tall ones stand behind.
            foreach (var row in Hangs ? rows : rows.OrderByDescending(r => r.Lots.Max(l => SizeOf(l).Z)).ToList())
            {
                float gap = (Bay.Wide - row.Lots.Sum(l => SizeOf(l).X)) / (row.Lots.Count + 1), x = -Bay.Wide / 2 + gap;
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
