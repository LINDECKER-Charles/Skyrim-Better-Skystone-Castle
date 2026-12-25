using System.Numerics;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>The counters of the merchants: their register and the contract that hires them lie wholly on the counter, and not on each other. Works on the bounds of the
/// records: what else lies there, in models whose bounds are wrong, is seen on a picture.</summary>
static class CounterChecks
{
    const string Offer = "BSC_WorksOffer", Merchant = "BSC_Merchant", Register = "BSC_StewardRegister";

    /// How far, in units, the bounds of a record may be from its model.
    const float Slack = 1;

    /// How far the bottom of a book may be from the top of what holds it.
    const float Lying = 3;

    readonly record struct Box(IPlacedObjectGetter Piece, Vector3 Low, Vector3 High)
    {
        public bool Holds(Box book) => MathF.Abs(High.Z - book.Low.Z) <= Lying && Low.X - Slack <= book.Low.X && Low.Y - Slack <= book.Low.Y && High.X + Slack >= book.High.X && High.Y + Slack >= book.High.Y;

        public bool Meets(Box other) => Low.X < other.High.X && other.Low.X < High.X && Low.Y < other.High.Y && other.Low.Y < High.Y && Low.Z < other.High.Z && other.Low.Z < High.Z;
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
            var boxes = placed.Select(p => Placing.Bounds(plugins.Links, p) is var (low, high) ? new Box(p, low, high) : default).Where(b => b.Piece != null).ToDictionary(b => b.Piece.FormKey);
            foreach (var book in offers.Concat(books))
                if (!boxes.TryGetValue(book.FormKey, out var box)) report.Problem($"{book} has no bounds: nothing tells whether it lies on its counter");
                else if (!boxes.Values.Any(b => b.Piece != book && b.Holds(box))) report.Problem($"{book} does not lie wholly on a counter");
            foreach (var offer in offers)
                foreach (var register in books)
                    if (boxes.TryGetValue(offer.FormKey, out var one) && boxes.TryGetValue(register.FormKey, out var other) && one.Meets(other)) report.Problem($"{offer}, the contract of a merchant, lies on the register {register}");
        }
        report.Note($"{contracts} contracts and {registers} registers on the counters of the merchants");
    }

    static bool Hires(PluginSet plugins, IPlacedObjectGetter placed) =>
        placed.Script(Offer) is { } offer && plugins.Records.TryGetValue(offer.One("Purchase"), out var sold) && sold is IPlacedObjectGetter purchase && purchase.Script(Merchant) != null;
}
