using System.Numerics;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>A box of layer L_NAVCUT, which people walk around, and the marker it follows.</summary>
sealed record Cut(string Parent, Matrix4x4 Turn, Vector3 At, Vector3 Half)
{
    const uint Layer = 49;

    public bool Holds(Vector3 point, float margin = 0)
    {
        var local = Vector3.Abs(Local(point));
        return local.X <= Half.X + margin && local.Y <= Half.Y + margin && local.Z <= Half.Z + margin;
    }

    /// <summary>How far a point is from the box, seen from above. 0 inside.</summary>
    public float Beside(Vector3 point)
    {
        var local = Vector3.Max(Vector3.Abs(Local(point)) - Half, Vector3.Zero);
        return new Vector2(local.X, local.Y).Length();
    }

    /// <summary>The boxes among the references that a state shows.</summary>
    public static IReadOnlyList<Cut> Among(IEnumerable<IPlacedObjectGetter> shown) => shown.Where(r => r.CollisionLayer == Layer && r.Primitive != null).Select(Of).ToList();

    Vector3 Local(Vector3 point) => Vector3.TransformNormal(point - At, Matrix4x4.Transpose(Turn));

    static Cut Of(IPlacedObjectGetter box)
    {
        var (at, turn, size) = (box.Placement.Position, box.Placement.Rotation, box.Primitive.Bounds);
        return new(box.EnableParent?.Reference.FormKey.ToString(), Piece.Rotation(turn.X, turn.Y, turn.Z), new(at.X, at.Y, at.Z), new Vector3(size.X, size.Y, size.Z) / 2);
    }
}
