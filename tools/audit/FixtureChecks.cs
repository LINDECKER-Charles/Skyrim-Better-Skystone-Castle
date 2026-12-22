using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleAudit;

/// <summary>Pieces that BSC_Fixture brings back to their place in an older save: the place is the reference they link to without a keyword, and it must be
/// where the plugin puts the piece, or the piece moves as soon as it loads.</summary>
static class FixtureChecks
{
    const string Fixture = "BSC_Fixture";

    /// Distance, in units, and angle, in radians, under which BSC_Fixture does not move the piece.
    const float Near = 0.5f, Turned = 0.01f;

    public static void Run(PluginSet plugins, Report report)
    {
        var fixtures = plugins.Records.Values.OfType<IPlacedObjectGetter>()
            .Where(r => r.VirtualMachineAdapter?.Scripts.Any(s => s.Name == Fixture) == true).ToList();
        foreach (var piece in fixtures)
        {
            // GetLinkedRef() without a keyword.
            var link = piece.LinkedReferences.FirstOrDefault(l => l.KeywordOrReference.IsNull);
            if (link == null || !plugins.Links.TryResolve<IPlacedObjectGetter>(link.Reference.FormKey, out var spot))
                report.Problem($"{piece}: {Fixture} without a linked reference to bring it back to");
            else if (spot.Placement is not { } at || piece.Placement is not { } placed)
                report.Problem($"{piece}: {Fixture} links to {spot}, which has no placement");
            else if ((at.Position - placed.Position).Magnitude > Near || Math.Abs(Angle(at.Rotation.Z - placed.Rotation.Z)) > Turned)
                report.Problem($"{piece}: stands at {placed.Position} turned {placed.Rotation.Z:0.###}, but {Fixture} moves it to {spot} at {at.Position} turned {at.Rotation.Z:0.###}");
        }
        report.Note($"{fixtures.Count} pieces brought back to their place in older saves");
    }

    /// Between -pi and pi.
    static float Angle(float radians) => MathF.IEEERemainder(radians, 2 * MathF.PI);
}
