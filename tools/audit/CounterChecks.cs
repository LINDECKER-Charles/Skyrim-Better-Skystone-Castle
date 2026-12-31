using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The counters of the merchants: their register and the contract that hires them lie wholly on the counter, and not on each other; nor does the contract lie on anything else on that counter. Works on the bounds of the
/// records, turned with their references: what else lies there, in models whose bounds are wrong, is seen on a picture.</summary>
static class CounterChecks
{
    const string Offer = "BSC_WorksOffer", Merchant = "BSC_Merchant", Register = "BSC_StewardRegister";

    /// How far, in units, the bounds of a record may be from its model.
    const float Slack = 1;

    /// How far the bottom of a book may be from the top of what holds it.
    const float Lying = 3;

    /// <summary>A model as placed: the corners of its bounds in the world, and those bounds in its own frame, at its scale. A counter set on a slant
    /// keeps its own edges: a box square to the world around it would reach over the floor and bring the books on it together.</summary>
    readonly record struct Box(IPlacedObjectGetter Piece, IReadOnlyList<Vector3> Corners, Vector3 Low, Vector3 High)
    {
        public static Box? Of(ILinkCache links, IPlacedObjectGetter placed)
        {
            var corners = Placing.Corners(links, placed);
            if (corners.Count == 0) return null;
            var own = corners.Select(c => Placing.Into(placed, c)).ToList();
            return new Box(placed, corners, own.Aggregate(Vector3.Min), own.Aggregate(Vector3.Max));
        }

        float Top => Corners.Max(Height);

        float Bottom => Corners.Min(Height);

        static float Height(Vector3 corner) => corner.Z;

        /// The book lies on the top of this piece, every corner of it within the edges of that top.
        public bool Holds(Box book)
        {
            var (piece, low, high) = (Piece, Low, High);
            return MathF.Abs(Top - book.Bottom) <= Lying && book.Corners.Select(c => Placing.Into(piece, c))
                .All(c => c.X >= low.X - Slack && c.X <= high.X + Slack && c.Y >= low.Y - Slack && c.Y <= high.Y + Slack);
        }

        /// No side of either box sets the two apart. The models lie flat: their sides and the floor are the only ones that can.
        public bool Meets(Box other)
        {
            var me = this;
            return Sides().Concat(other.Sides()).Append(Vector3.UnitZ).All(side => Overlap(me.Span(side), other.Span(side)));
        }

        IEnumerable<Vector3> Sides()
        {
            var turning = Placing.Turning(Piece.Placement.Rotation);
            return [Vector3.TransformNormal(Vector3.UnitX, turning), Vector3.TransformNormal(Vector3.UnitY, turning)];
        }

        (float Low, float High) Span(Vector3 side)
        {
            var spans = Corners.Select(c => Vector3.Dot(c, side)).ToList();
            return (spans.Min(), spans.Max());
        }

        static bool Overlap((float Low, float High) one, (float Low, float High) other) => one.Low < other.High && other.Low < one.High;
    }

    public static void Run(PluginSet plugins, Report report)
    {
        int contracts = 0, registers = 0;
        foreach (var cell in plugins.Main.EnumerateMajorRecords<ICellGetter>())
        {
            var placed = cell.Persistent.Concat(cell.Temporary).OfType<IPlacedObjectGetter>().Where(p => p.Placement != null).ToList();
            var offers = placed.Where(p => Hires(plugins, p)).ToList();
            var books = placed.Where(p => p.Script(Register) != null).ToList();
            if (offers.Count + books.Count == 0) continue;

            (contracts, registers) = (contracts + offers.Count, registers + books.Count);
            var boxes = placed.Select(p => Box.Of(plugins.Links, p)).OfType<Box>().ToDictionary(b => b.Piece.FormKey);
            foreach (var book in offers.Concat(books))
                if (!boxes.TryGetValue(book.FormKey, out var box)) report.Problem($"{book} has no bounds: nothing tells whether it lies on its counter");
                else if (!boxes.Values.Any(b => b.Piece != book && b.Holds(box))) report.Problem($"{book} does not lie wholly on a counter");
            foreach (var offer in offers)
            {
                if (!boxes.TryGetValue(offer.FormKey, out var one)) continue;
                foreach (var register in books)
                    if (boxes.TryGetValue(register.FormKey, out var other) && one.Meets(other)) report.Problem($"{offer}, the contract of a merchant, lies on the register {register}");
                // A register that is mere scenery, the fence's ledger, and the inkwell or candles beside it, are as much in the way.
                var counters = boxes.Values.Where(b => b.Piece != offer && b.Holds(one)).ToList();
                foreach (var other in boxes.Values.Where(b => b.Piece != offer && !books.Contains(b.Piece) && !counters.Contains(b) && !ShownWith(offer, b.Piece) && counters.Any(c => c.Holds(b))))
                    if (one.Meets(other)) report.Problem($"{offer}, the contract of a merchant, lies on {other.Piece}, on the same counter");
            }
        }
        report.Note($"{contracts} contracts and {registers} registers on the counters of the merchants");
    }

    /// The written page on the contract goes with it.
    static bool ShownWith(IPlacedObjectGetter offer, IPlacedObjectGetter piece) =>
        offer.EnableParent is { } parent && piece.EnableParent is { } other && parent.Reference.FormKey == other.Reference.FormKey;

    static bool Hires(PluginSet plugins, IPlacedObjectGetter placed) =>
        placed.Script(Offer) is { } offer && plugins.Records.TryGetValue(offer.One("Purchase"), out var sold) && sold is IPlacedObjectGetter purchase && purchase.Script(Merchant) != null;
}
