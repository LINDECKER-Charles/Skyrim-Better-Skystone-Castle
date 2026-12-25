using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleAudit;

/// <summary>The registers of the collections, open books on a lectern: each lies on its desk as <see cref="Lectern.Book"/> says. On any other lectern the desk is
/// not the one that was measured, and the book goes through it or hangs over its edges.</summary>
static class RegisterChecks
{
    const string Register = "BSC_CollectionRegister";

    /// How far around a register its lectern is looked for, how far the book may be from its place, in units, and how much it may be turned, in radians.
    const float Around = 40, Near = 1, Turned = .02f;

    public static void Run(PluginSet plugins, Report report)
    {
        if (plugins.Main.Activators.SingleOrDefault(a => a.EditorID == Register) is not { } book) return;
        int seen = 0;
        foreach (var cell in plugins.Ours.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>()).GroupBy(c => c.FormKey))
        {
            var placed = cell.SelectMany(c => c.Persistent.Concat(c.Temporary)).OfType<IPlacedObjectGetter>().Where(p => !p.IsDeleted && p.Placement != null).ToList();
            foreach (var register in placed.Where(p => p.Base.FormKey == book.FormKey))
            {
                var at = register.Placement.Position;
                var desks = placed.Where(p => Flat(p.Placement.Position - at) < Around && ModelOf(p).Contains("lectern", StringComparison.OrdinalIgnoreCase)).ToList();
                if (desks.Count == 0) continue;
                seen++;
                if (!desks.Any(d => ModelOf(d).EndsWith("noblelectern01.nif", StringComparison.OrdinalIgnoreCase) && Lies(register, d)))
                    report.Problem($"{register} does not lie on the desk of {desks[0]}: it needs a NobleLectern01 under it, and the place and turn that Lectern.Book gives for it");
            }
        }
        report.Note($"{seen} registers lie on their lectern");

        string ModelOf(IPlacedObjectGetter p) => p.Base.FormKey == Lectern.Model ? "noblelectern01.nif"
            : plugins.Links.TryResolve<ISkyrimMajorRecordGetter>(p.Base.FormKey, out var record) && record is IModeledGetter { Model.File.GivenPath: { } path } ? path : "";
    }

    static bool Lies(IPlacedObjectGetter register, IPlacedObjectGetter desk)
    {
        var (position, rotation, scale) = Lectern.Book(desk.Placement.Position, desk.Placement.Rotation.Z, desk.Scale ?? 1);
        var turn = register.Placement.Rotation;
        return (register.Placement.Position - position).Magnitude < Near && (register.Scale ?? 1) < scale + .01f
            && new[] { turn.X - rotation.X, turn.Y - rotation.Y, turn.Z - rotation.Z }.All(a => Math.Abs(MathF.IEEERemainder(a, 2 * MathF.PI)) < Turned);
    }

    static float Flat(P3Float offset) => MathF.Sqrt(offset.X * offset.X + offset.Y * offset.Y);
}
