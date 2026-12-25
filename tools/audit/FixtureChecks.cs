using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Pieces that BSC_Fixture, or BSC_FixtureBody for a mannequin, brings back to their place in an older save: the place is the reference they link to without a keyword, and it must be
/// where the plugin puts the piece, or the piece moves as soon as it loads.</summary>
static class FixtureChecks
{
    const string Fixture = "BSC_Fixture", Body = "BSC_FixtureBody";

    /// Distance, in units, and angle, in radians, under which BSC_Fixture does not move the piece.
    const float Near = 0.5f, Turned = 0.01f;

    public static void Run(PluginSet plugins, Report report)
    {
        // A mannequin is someone, all the rest are things.
        var fixtures = plugins.Records.Values.OfType<IPlacedObjectGetter>().Select(r => (Piece: (IPlacedGetter)r, r.VirtualMachineAdapter, r.LinkedReferences, r.Placement))
            .Concat(plugins.Records.Values.OfType<IPlacedNpcGetter>().Select(r => (Piece: (IPlacedGetter)r, r.VirtualMachineAdapter, r.LinkedReferences, r.Placement)))
            .Where(r => r.VirtualMachineAdapter?.Scripts.Any(s => s.Name is Fixture or Body) == true).ToList();
        foreach (var (piece, _, links, place) in fixtures)
        {
            // GetLinkedRef() without a keyword.
            var link = links.FirstOrDefault(l => l.KeywordOrReference.IsNull);
            if (link == null || !plugins.Links.TryResolve<IPlacedObjectGetter>(link.Reference.FormKey, out var spot))
                report.Problem($"{piece}: {Fixture} without a linked reference to bring it back to");
            else if (spot.Placement is not { } at || place is not { } placed)
                report.Problem($"{piece}: {Fixture} links to {spot}, which has no placement");
            else if ((at.Position - placed.Position).Magnitude > Near || Math.Abs(Angle(at.Rotation.Z - placed.Rotation.Z)) > Turned)
                report.Problem($"{piece}: stands at {placed.Position} turned {placed.Rotation.Z:0.###}, but {Fixture} moves it to {spot} at {at.Position} turned {at.Rotation.Z:0.###}");
        }
        report.Note($"{fixtures.Count} pieces brought back to their place in older saves");
    }

    /// Between -pi and pi.
    static float Angle(float radians) => MathF.IEEERemainder(radians, 2 * MathF.PI);
}
