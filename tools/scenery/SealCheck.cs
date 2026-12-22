using System.Numerics;

namespace CastleScenery;

/// <summary>Doors that do not close their opening: seen from where the player stands, the eye passes beside the door and lands far behind it,
/// or on nothing. A door that stands in front of a wall instead of in a doorway shows the gap behind it and its bare sides.</summary>
sealed class SealCheck
{
    /// How far past the edges of the door the eye looks, how deep behind its back it may land, and the height of the eyes above the feet.
    const float Grown = 4, Behind = 12, EyeHeight = 112;
    /// Distances of the eyes from the door, horizontally: one to three metres.
    const float Near = 70, Far = 210;
    /// Eyes kept per door, and points along each edge of its outline.
    const int MostEyes = 24, Steps = 5;

    readonly IReadOnlyList<Piece> pieces;
    readonly IReadOnlyList<Vector3> standing;
    readonly Space sight;

    /// <param name="standing">Where the player can stand in the room.</param>
    public SealCheck(IReadOnlyList<Piece> pieces, IReadOnlyList<Vector3> standing)
    {
        this.pieces = pieces;
        this.standing = standing;
        sight = new(pieces.Select((p, i) => (i, p.Body)));
    }

    /// <summary>Checks the doors that our plugins placed.</summary>
    public IEnumerable<string> Problems() => pieces.Select((p, i) => (Piece: p, Index: i)).Where(p => p.Piece.IsOurs && p.Piece.IsDoor && !DisplayCase.Is(p.Piece) && p.Piece.Body.Count > 0)
        .Select(p => Problem(p.Index) is { } problem ? $"{p.Piece}: {problem}" : null).Where(p => p != null).ToList();

    string Problem(int index)
    {
        var door = pieces[index];
        var (low, high) = Solid.Bounds(door.Mesh.Body);
        // A door is thin: its thinnest side is the way through it.
        bool throughX = high.X - low.X < high.Y - low.Y;
        var (through, across) = throughX ? (Vector3.UnitX, Vector3.UnitY) : (Vector3.UnitY, Vector3.UnitX);
        float middle = (Vector3.Dot(low, through) + Vector3.Dot(high, through)) / 2;
        var outline = Outline(Vector3.Dot(low, across) - Grown, Vector3.Dot(high, across) + Grown, low.Z, high.Z + Grown)
            .Select(p => door.ToRoom(p.X * across + middle * through + p.Y * Vector3.UnitZ)).ToList();
        var centre = door.ToRoom((Vector3.Dot(low, across) + Vector3.Dot(high, across)) / 2 * across + middle * through + (low.Z + high.Z) / 2 * Vector3.UnitZ);
        var normal = door.Direction(through);
        normal = Vector3.Normalize(new(normal.X, normal.Y, 0));

        var eyes = Eyes(centre, normal);
        if (eyes.Count == 0) return null; // Nobody comes near it: the reach check tells.
        int leaks = 0, looks = 0;
        float worst = 0;
        foreach (var eye in eyes)
        {
            var side = Vector3.Dot(eye - centre, normal) > 0 ? normal : -normal;
            float back = door.Body.Min(p => Vector3.Dot(p, side));
            foreach (var target in outline)
            {
                looks++;
                var way = Vector3.Normalize(target - eye);
                var hit = sight.Cast(eye, way);
                float depth = hit.Owner < 0 ? float.PositiveInfinity : back - Vector3.Dot(eye + way * hit.Distance, side);
                if (depth <= Behind) continue;
                leaks++;
                worst = MathF.Max(worst, depth);
            }
        }
        return leaks == 0 ? null : $"leaves a gap: {leaks} of {looks} looks past its edges land {(float.IsInfinity(worst) ? "on nothing" : $"{worst:0} units")} behind it";
    }

    /// Where the eyes of the player can be, one to three metres from the door on either side, facing it rather than grazing it.
    List<Vector3> Eyes(Vector3 centre, Vector3 normal)
    {
        var found = standing.Select(p => p + Vector3.UnitZ * EyeHeight).Where(e =>
        {
            var flat = new Vector3(e.X - centre.X, e.Y - centre.Y, 0);
            float distance = flat.Length();
            return distance >= Near && distance <= Far && MathF.Abs(Vector3.Dot(flat, normal)) >= distance / 2;
        }).OrderBy(e => e.X).ThenBy(e => e.Y).ThenBy(e => e.Z).ToList();
        return found.Count <= MostEyes ? found : Enumerable.Range(0, MostEyes).Select(i => found[i * found.Count / MostEyes]).ToList();
    }

    /// Points along the sides and the top of the outline, in the plane of the door: across, then up.
    static IEnumerable<Vector2> Outline(float left, float right, float bottom, float top)
    {
        for (int i = 1; i <= Steps; i++)
        {
            float up = bottom + (top - bottom) * i / Steps;
            yield return new(left, up);
            yield return new(right, up);
        }
        for (int i = 1; i < Steps; i++) yield return new(left + (right - left) * i / Steps, top);
    }
}
