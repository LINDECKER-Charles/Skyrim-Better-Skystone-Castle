using System.Numerics;

namespace CastleScenery;

/// <summary>Round shapes that our build draws, lit face by face where the game's are smooth. The shapes it copies from the game keep their light: a cut stone has
/// facets there too.</summary>
static class FacetCheck
{
    /// Two faces that meet at an angle between these, in degrees, stand for one round surface; flatter ones are one face, sharper ones an edge.
    const float Flat = 6, Sharp = 32;
    /// How far, in degrees, the light of one face may be from that of its neighbour along their common side.
    const float Smooth = 4;
    /// Share of the round sides that are lit as edges, and number of them, that make a shape look cut with a knife.
    public const float Share = 0.5f;
    public const int Least = 12;

    /// <summary>Judges each model once, wherever it stands.</summary>
    public static IEnumerable<Defect> Find(IReadOnlyList<Worn> room)
    {
        foreach (var worn in room.Where(w => GameFiles.IsOurs(w.Piece.Model) && IsDrawn(w.Shape.Name) && !w.Shape.Look.IsEffect && w.Shape.Normals != null).DistinctBy(w => (w.Piece.Model, w.Shape.Number, w.Shape.Name)))
        {
            var (round, cut) = Sides(worn.Shape);
            if (cut >= Least && cut > round * Share) yield return new("facets", $"{worn.Label}: {cut} of its {round} round sides are lit as edges", true, cut, cut, worn.Piece);
        }
    }

    /// As the build names what it draws itself; the others keep the name they have in the game.
    static bool IsDrawn(string shape) => shape.StartsWith("Own ", StringComparison.Ordinal) || shape.StartsWith("Flat ", StringComparison.Ordinal);

    /// <returns>How many sides belong to a round surface, and how many of them are lit as edges.</returns>
    public static (int Round, int Cut) Sides(LitShape shape)
    {
        var known = new Dictionary<(Vector3, Vector3), (Vector3 Face, Vector3 From, Vector3 To)>();
        var (round, cut) = (0, 0);
        for (int i = 0; i + 2 < shape.Corners.Length; i += 3)
        {
            var face = Vector3.Cross(shape.Corners[i + 1] - shape.Corners[i], shape.Corners[i + 2] - shape.Corners[i]);
            if (face.Length() < 1e-4f) continue;
            face = Vector3.Normalize(face);
            for (int side = 0; side < 3; side++)
            {
                int from = i + side, to = i + (side + 1) % 3;
                if (known.Remove((Key(shape.Corners[to]), Key(shape.Corners[from])), out var other))
                {
                    if (Angle(face, other.Face) is < Flat or > Sharp) continue;
                    round++;
                    if (Angle(shape.Normals[from], other.To) > Smooth && Angle(shape.Normals[to], other.From) > Smooth) cut++;
                }
                else known[(Key(shape.Corners[from]), Key(shape.Corners[to]))] = (face, shape.Normals[from], shape.Normals[to]);
            }
        }
        return (round, cut);
    }

    /// Two corners of one place may have been rounded apart.
    static Vector3 Key(Vector3 p) => new(MathF.Round(p.X * 50) / 50, MathF.Round(p.Y * 50) / 50, MathF.Round(p.Z * 50) / 50);

    static float Angle(Vector3 one, Vector3 other)
    {
        float lengths = one.Length() * other.Length();
        return lengths < 1e-6f ? 0 : MathF.Acos(Math.Clamp(Vector3.Dot(one, other) / lengths, -1, 1)) * 180 / MathF.PI;
    }
}
