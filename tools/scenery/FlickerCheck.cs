using System.Numerics;

namespace CastleScenery;

/// <summary>Two faces in one place, turned the same way, that do not show the same: the game draws one, then the other, as the camera moves. In one texture too: two slabs of
/// one stone, a little apart, make its joints jump.</summary>
static class FlickerCheck
{
    /// Distance between the two faces, in units, up to which they fight for the same pixels. The game keeps its table cloths 0.08 above their tables; from
    /// the other end of a hall, its depths are 0.04 apart.
    public const float Apart = 0.05f;
    /// Smallest area, in square units, that anyone notices: a palm of the hand.
    public const float Least = 150;
    /// Cosine of the angle between two faces that lie in one plane.
    const float Aligned = 0.9998f;
    /// Faces smaller than this are left out: they are never seen one by one, and there are hundreds of thousands of them.
    const float Speck = 2;
    /// How far apart, as a share of one repeat, the drawings of two faces may be and still look the same: two units on a wall.
    const float Shift = 0.01f;
    const float Box = 96;

    readonly record struct Face(int Owner, Vector3 A, Vector3 B, Vector3 C, Vector3 Normal, Vector3 Low, Vector3 High, Vector2 AtA, Vector2 AtB, Vector2 AtC)
    {
        /// <summary>Where the texture is, at a point of the face.</summary>
        public Vector2 TextureAt(Vector3 point)
        {
            var (along, aside, from) = (B - A, C - A, point - A);
            float whole = Vector3.Dot(Vector3.Cross(along, aside), Normal);
            float b = Vector3.Dot(Vector3.Cross(from, aside), Normal) / whole, c = Vector3.Dot(Vector3.Cross(along, from), Normal) / whole;
            return AtA + (AtB - AtA) * b + (AtC - AtA) * c;
        }
    }

    /// <param name="isSeen">Whether someone in the room sees a point of a face that looks that way.</param>
    public static IEnumerable<Defect> Find(IReadOnlyList<Worn> room, Func<Vector3, Vector3, bool> isSeen)
    {
        var faces = new List<Face>();
        for (int owner = 0; owner < room.Count; owner++)
        {
            var look = room[owner].Shape.Look;
            // A decal is drawn over what it lies on. What is seen through and what is only light do not hide each other.
            if (look.IsEffect || look.IsDecal || look.IsBlended) continue;
            var (corners, places) = (room[owner].Corners, room[owner].Shape.TextureAt);
            for (int i = 0; i + 2 < corners.Length; i += 3)
            {
                var (a, b, c) = (corners[i], corners[i + 1], corners[i + 2]);
                var across = Vector3.Cross(b - a, c - a);
                float twice = across.Length();
                if (twice < 2 * Speck) continue;
                faces.Add(new(owner, a, b, c, across / twice, Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)), places[i], places[i + 1], places[i + 2]));
            }
        }
        var boxes = new Dictionary<(int, int, int, int), List<int>>();
        for (int i = 0; i < faces.Count; i++)
        {
            var (low, high) = (Cell(faces[i].Low - new Vector3(Apart)), Cell(faces[i].High + new Vector3(Apart)));
            // By the side it looks to: two faces of one plane may fall on both sides of a limit, so each goes to every side it nearly looks to.
            foreach (int side in Sides(faces[i].Normal))
                for (int x = low.X; x <= high.X; x++)
                    for (int y = low.Y; y <= high.Y; y++)
                        for (int z = low.Z; z <= high.Z; z++)
                        {
                            if (!boxes.TryGetValue((x, y, z, side), out var held)) boxes[(x, y, z, side)] = held = new();
                            held.Add(i);
                        }
        }

        var met = boxes.AsParallel().SelectMany(b => Pairs(b.Key, b.Value)).ToList();
        foreach (var pair in met.DistinctBy(m => (m.One, m.Other)).GroupBy(m => (faces[m.One].Owner, faces[m.Other].Owner)).OrderBy(g => g.Key))
        {
            var (one, other) = (room[pair.Key.Item1], room[pair.Key.Item2]);
            float all = pair.Sum(p => p.Area);
            if (all < Least) continue;
            var seen = pair.OrderByDescending(p => p.Area).Take(400).Select(p => Seen(p.Area, p.Shared, faces[p.One].Normal)).Where(s => s.Area > 0).ToList();
            float area = seen.Sum(s => s.Area);
            if (area < Least) continue;
            var at = seen[0].At;
            yield return new("flicker", $"{one.Label} and {(other.Piece.Id == one.Piece.Id ? $"its own #{other.Shape.Number} {other.Shape.Name}" : other.Label)} lie in one plane over {area:0} square units, {pair.Max(p => p.Gap):0.00} apart, at {Place(at)}: {File(one)} against {File(other)}",
                one.Piece.IsOurs || other.Piece.IsOurs, area, area, one.Piece, other.Piece);
        }

        // The middle may be behind something while a strip along the edge shows, as beside a door: then each part counts for its share.
        (float Area, Vector3 At) Seen(float area, List<Vector3> shared, Vector3 normal)
        {
            var middle = Middle(shared);
            if (isSeen(middle, normal)) return (area, middle);
            var parts = Parts(shared, middle).ToList();
            var shown = parts.Where(p => isSeen(p, normal)).ToList();
            return shown.Count == 0 ? (0, middle) : (area * shown.Count / parts.Count, shown[0]);
        }

        IEnumerable<(int One, int Other, float Area, float Gap, List<Vector3> Shared)> Pairs((int X, int Y, int Z, int Side) box, List<int> held)
        {
            for (int i = 0; i < held.Count; i++)
                for (int j = i + 1; j < held.Count; j++)
                {
                    var (one, other) = (faces[held[i]], faces[held[j]]);
                    if (one.Owner == other.Owner) continue;
                    if (Vector3.Dot(one.Normal, other.Normal) < Aligned || MathF.Abs(Vector3.Dot(one.Normal, other.A - one.A)) > 4 * Apart) continue;
                    if (IsPast(one.Low, other.High) || IsPast(other.Low, one.High)) continue;
                    bool alike = IsSame(room[one.Owner], room[other.Owner]);
                    // One model is as its author drew it.
                    if (alike && room[one.Owner].Piece.Id == room[other.Owner].Piece.Id) continue;
                    var shared = Shared(one, other);
                    float area = Area(shared, one.Normal);
                    if (area < Speck) continue;
                    float gap = shared.Max(p => MathF.Abs(Vector3.Dot(other.Normal, p - other.A)));
                    if (gap > Apart || alike && shared.All(p => IsRepeat(one.TextureAt(p) - other.TextureAt(p)))) continue;
                    yield return (held[i], held[j], area, gap, shared);
                }
        }
    }

    /// Further apart than two faces that fight, along any axis: two walls a hair apart share no X, or no Y.
    static bool IsPast(Vector3 low, Vector3 high) => low.X - Apart > high.X || low.Y - Apart > high.Y || low.Z - Apart > high.Z;

    static Vector3 Middle(List<Vector3> shape) => shape.Aggregate(Vector3.Zero, (s, p) => s + p) / shape.Count;

    /// Points spread over a polygon: towards each corner and the middle of each side, never on the edge itself, which touches the next face.
    static IEnumerable<Vector3> Parts(List<Vector3> shape, Vector3 middle)
    {
        for (int i = 0; i < shape.Count; i++)
        {
            yield return Vector3.Lerp(middle, shape[i], 0.8f);
            yield return Vector3.Lerp(middle, (shape[i] + shape[(i + 1) % shape.Count]) / 2, 0.8f);
        }
    }

    static bool IsSame(Worn one, Worn other) => one.Shape.Slots[LitShape.Diffuse] == other.Shape.Slots[LitShape.Diffuse];

    /// Nothing, or whole repeats of the texture: the two drawings lie on each other.
    static bool IsRepeat(Vector2 apart) => MathF.Abs(apart.X - MathF.Round(apart.X)) < Shift && MathF.Abs(apart.Y - MathF.Round(apart.Y)) < Shift;

    static string File(Worn worn) => Path.GetFileNameWithoutExtension(worn.Shape.Slots[LitShape.Diffuse].Replace('\\', '/'));

    public static string Place(Vector3 at) => $"({at.X:0}, {at.Y:0}, {at.Z:0})";

    static (int X, int Y, int Z) Cell(Vector3 p) => ((int)MathF.Floor(p.X / Box), (int)MathF.Floor(p.Y / Box), (int)MathF.Floor(p.Z / Box));

    static IEnumerable<int> Sides(Vector3 normal)
    {
        float most = MathF.Max(MathF.Abs(normal.X), MathF.Max(MathF.Abs(normal.Y), MathF.Abs(normal.Z)));
        for (int axis = 0; axis < 3; axis++)
            if (MathF.Abs(normal[axis]) > most - 0.03f) yield return 2 * axis + (normal[axis] > 0 ? 1 : 0);
    }

    /// The part of a face that the other covers, as a polygon in the plane of the first.
    static List<Vector3> Shared(in Face one, in Face other)
    {
        var shape = new List<Vector3> { one.A, one.B, one.C };
        Span<Vector3> corners = [other.A, other.B, other.C];
        for (int side = 0; side < 3 && shape.Count > 2; side++)
        {
            var from = corners[side];
            var inwards = Vector3.Cross(other.Normal, corners[(side + 1) % 3] - from);
            var left = new List<Vector3>(shape.Count + 1);
            for (int i = 0; i < shape.Count; i++)
            {
                var (p, q) = (shape[i], shape[(i + 1) % shape.Count]);
                float here = Vector3.Dot(inwards, p - from), there = Vector3.Dot(inwards, q - from);
                if (here >= 0) left.Add(p);
                if (here >= 0 != there >= 0) left.Add(Vector3.Lerp(p, q, here / (here - there)));
            }
            shape = left;
        }
        return shape;
    }

    static float Area(List<Vector3> shape, Vector3 normal)
    {
        if (shape.Count < 3) return 0;
        var sum = Vector3.Zero;
        for (int i = 1; i + 1 < shape.Count; i++) sum += Vector3.Cross(shape[i] - shape[0], shape[i + 1] - shape[0]);
        return MathF.Abs(Vector3.Dot(sum, normal)) / 2;
    }
}
