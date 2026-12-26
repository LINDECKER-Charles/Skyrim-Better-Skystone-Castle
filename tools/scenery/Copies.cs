using System.Numerics;

namespace CastleScenery;

/// <summary>The walls of the castle that our plugin lays once more on the very same spot, for the saves where a theme had hidden them (<c>ShellWriter</c> of tools/works). They show what the castle
/// shows, and moving one would make it flicker against its original: what is wrong between such a copy and a piece of the castle is wrong in the castle without us.</summary>
static class Copies
{
    /// <summary>The same defects, those that the castle has by itself no longer ours.</summary>
    /// <param name="room">Everything that the state shows: a copy whose original is gone is a piece like the others.</param>
    public static IEnumerable<Defect> Told(IEnumerable<Defect> defects, IReadOnlyList<Piece> room)
    {
        var castle = room.Where(p => !p.IsOurs && !p.IsBox).ToLookup(p => p.Model, StringComparer.OrdinalIgnoreCase);
        bool IsCopy(Piece piece) => castle[piece.Model].Any(o => Vector3.Distance(o.Position, piece.Position) < 0.01f && MathF.Abs(o.Scale - piece.Scale) < 1e-4f && IsTurnedAs(o.Turn, piece.Turn));
        foreach (var defect in defects)
            yield return defect.IsOurs && defect.On.Any(p => p.IsOurs) && defect.On.All(p => !p.IsOurs || IsCopy(p)) ? defect with { IsOurs = false } : defect;
    }

    static bool IsTurnedAs(Matrix4x4 one, Matrix4x4 other) => Vector3.Distance(Vector3.TransformNormal(Vector3.UnitX, one), Vector3.TransformNormal(Vector3.UnitX, other)) < 1e-3f
        && Vector3.Distance(Vector3.TransformNormal(Vector3.UnitZ, one), Vector3.TransformNormal(Vector3.UnitZ, other)) < 1e-3f;
}
