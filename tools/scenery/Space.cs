using System.Numerics;

namespace CastleScenery;

/// <summary>Triangles of several pieces, sorted so that a ray only meets the ones on its way.</summary>
sealed class Space
{
    const int LeafSize = 8;
    /// <param name="Edge">How far past its sides a ray still meets it, as a part of them.</param>
    readonly record struct Face(Vector3 A, Vector3 B, Vector3 C, int Owner, float Edge)
    {
        public Vector3 Low => Vector3.Min(A, Vector3.Min(B, C));
        public Vector3 Normal => Vector3.Cross(B - A, C - A);
        public Vector3 High => Vector3.Max(A, Vector3.Max(B, C));
    }
    readonly record struct Node(Vector3 Low, Vector3 High, int First, int Count, int Right);

    readonly Face[] faces;
    readonly List<Node> nodes = new();
    /// A space made from another: the owners it hides, and what it adds on top.
    readonly Space under, added;
    readonly IReadOnlySet<int> hidden;

    /// <param name="pieces">Corners, three per triangle, and the number that a hit reports.</param>
    public Space(IEnumerable<(int Owner, IReadOnlyList<Vector3> Corners)> pieces)
    {
        faces = pieces.SelectMany(p => Enumerable.Range(0, p.Corners.Count / 3).Select(i => Side(p.Corners[3 * i], p.Corners[3 * i + 1], p.Corners[3 * i + 2], p.Owner))).ToArray();
        if (faces.Length > 0) Split(0, faces.Length);
    }

    /// A room far from the origin has its corners rounded to larger steps: a ray along the outline that two stacked pieces share would pass beside it.
    static Face Side(Vector3 a, Vector3 b, Vector3 c, int owner) =>
        new(a, b, c, owner, Math.Clamp(Rounding(a) / MathF.Max(MathF.Min(Vector3.Distance(a, b), Vector3.Distance(a, c)), 1e-3f), 1e-5f, 1e-2f));

    static float Rounding(Vector3 corner)
    {
        var size = Vector3.Abs(corner);
        return 2 * MathF.BitIncrement(MathF.Max(size.X, MathF.Max(size.Y, size.Z))) - 2 * MathF.Max(size.X, MathF.Max(size.Y, size.Z));
    }

    Space(Space under, Space added, IReadOnlySet<int> hidden) => (faces, this.under, this.added, this.hidden) = ([], under, added, hidden);

    /// <summary>This space with some owners hidden and other pieces added, without sorting its triangles again: one room seen in several states.</summary>
    /// <param name="added">Their owners must differ from those of this space.</param>
    public Space With(IEnumerable<(int Owner, IReadOnlyList<Vector3> Corners)> added, IReadOnlySet<int> hidden) =>
        under == null ? new(this, new Space(added), hidden) : throw new InvalidOperationException("a space is made from one that was sorted, not from another made one");

    /// <summary>First face on the way.</summary>
    /// <param name="ignored">Owner to look through.</param>
    /// <returns>Infinity when nothing is met before the limit. IsBehind tells that the face looks the other way, as seen from inside a piece.</returns>
    public (float Distance, int Owner, bool IsBehind) Cast(Vector3 from, Vector3 direction, float limit = float.PositiveInfinity, int ignored = -1)
    {
        if (under != null)
        {
            var top = added.Cast(from, direction, limit, ignored);
            var below = under.Cast(from, direction, MathF.Min(limit, top.Distance), ignored, hidden);
            return below.Owner >= 0 ? below : top;
        }
        return Cast(from, direction, limit, ignored, null);
    }

    (float Distance, int Owner, bool IsBehind) Cast(Vector3 from, Vector3 direction, float limit, int ignored, IReadOnlySet<int> skipped)
    {
        if (under != null) throw new InvalidOperationException("a space made from another one is cast through its own Cast");
        (float best, int met) = (limit, -1);
        if (faces.Length == 0) return (float.PositiveInfinity, -1, false);
        var inverse = new Vector3(1 / direction.X, 1 / direction.Y, 1 / direction.Z);
        Span<int> waiting = stackalloc int[64];
        int count = 0;
        waiting[count++] = 0;
        while (count > 0)
        {
            int index = waiting[--count];
            var node = nodes[index];
            if (!Meets(node, from, inverse, best)) continue;
            if (node.Count == 0)
            {
                waiting[count++] = node.Right;
                waiting[count++] = index + 1;
                continue;
            }
            for (int i = node.First; i < node.First + node.Count; i++)
                if (faces[i].Owner != ignored && skipped?.Contains(faces[i].Owner) != true && Meet(faces[i], from, direction) is var distance && distance < best) (best, met) = (distance, i);
        }
        return met < 0 ? (float.PositiveInfinity, -1, false) : (best, faces[met].Owner, Vector3.Dot(faces[met].Normal, direction) > 0);
    }

    /// <summary>Adds the owners that have a face near a point.</summary>
    /// <param name="counts">Owners to look at; the others are looked through.</param>
    public void Around(Vector3 point, float within, Func<int, bool> counts, ISet<int> met)
    {
        under?.Around(point, within, counts, met);
        added?.Around(point, within, counts, met);
        Walk(point, () => within, face => { if (counts(face.Owner) && Distance(face, point) <= within) met.Add(face.Owner); });
    }

    /// <summary>The nearest face to a point.</summary>
    /// <param name="counts">Owners to look at; the others are looked through.</param>
    /// <returns>Owner -1 when none is nearer than the limit.</returns>
    public (float Distance, int Owner) Nearest(Vector3 point, float limit, Func<int, bool> counts)
    {
        (float Distance, int Owner) best = (limit, -1);
        foreach (var space in new[] { under, added })
            if (space?.Nearest(point, best.Distance, counts) is { Owner: >= 0 } found) best = found;
        Walk(point, () => best.Distance, face => { if (counts(face.Owner) && Distance(face, point) is var distance && distance < best.Distance) best = (distance, face.Owner); });
        return best;
    }

    /// Goes through the faces of the leaves that are nearer to a point than a limit, which may shrink on the way.
    void Walk(Vector3 point, Func<float> limit, Action<Face> look)
    {
        if (faces.Length == 0) return;
        Span<int> waiting = stackalloc int[64];
        int count = 0;
        waiting[count++] = 0;
        while (count > 0)
        {
            int index = waiting[--count];
            var node = nodes[index];
            if (Vector3.Distance(Vector3.Clamp(point, node.Low, node.High), point) > limit()) continue;
            if (node.Count == 0)
            {
                waiting[count++] = node.Right;
                waiting[count++] = index + 1;
            }
            else for (int i = node.First; i < node.First + node.Count; i++) look(faces[i]);
        }
    }

    /// From a point to a triangle: inside it, straight to its plane, or to the nearest of its sides.
    static float Distance(in Face face, Vector3 point)
    {
        var (normal, a, b, c) = (face.Normal, face.A, face.B, face.C);
        if (normal.LengthSquared() > 1e-12f && Left(a, b) && Left(b, c) && Left(c, a)) return MathF.Abs(Vector3.Dot(point - a, normal)) / normal.Length();
        return MathF.Min(Side(a, b), MathF.Min(Side(b, c), Side(c, a)));

        bool Left(Vector3 from, Vector3 to) => Vector3.Dot(Vector3.Cross(to - from, point - from), normal) >= 0;

        float Side(Vector3 from, Vector3 to)
        {
            var way = to - from;
            float length = way.LengthSquared();
            return Vector3.Distance(point, from + way * (length < 1e-12f ? 0 : Math.Clamp(Vector3.Dot(point - from, way) / length, 0, 1)));
        }
    }

    int Split(int first, int count)
    {
        var part = faces.AsSpan(first, count);
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        foreach (var face in part) (low, high) = (Vector3.Min(low, face.Low), Vector3.Max(high, face.High));
        int index = nodes.Count;
        (low, high) = (low - new Vector3(Rounding(low)), high + new Vector3(Rounding(high)));
        nodes.Add(new(low, high, first, count, 0));
        if (count <= LeafSize) return index;

        var size = high - low;
        int axis = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2;
        part.Sort((a, b) => (a.A[axis] + a.B[axis] + a.C[axis]).CompareTo(b.A[axis] + b.B[axis] + b.C[axis]));
        int half = count / 2;
        Split(first, half);
        int right = Split(first + half, count - half);
        nodes[index] = new(low, high, 0, 0, right);
        return index;
    }

    static bool Meets(in Node node, Vector3 from, Vector3 inverse, float limit)
    {
        Vector3 one = (node.Low - from) * inverse, other = (node.High - from) * inverse;
        Vector3 near = Vector3.Min(one, other), far = Vector3.Max(one, other);
        float enter = MathF.Max(near.X, MathF.Max(near.Y, near.Z)), leave = MathF.Min(far.X, MathF.Min(far.Y, far.Z));
        return leave >= MathF.Max(enter, 0) && enter <= limit;
    }

    static float Meet(in Face face, Vector3 from, Vector3 direction)
    {
        float edge = face.Edge;
        Vector3 one = face.B - face.A, other = face.C - face.A, across = Vector3.Cross(direction, other);
        float slope = Vector3.Dot(one, across);
        if (MathF.Abs(slope) < 1e-9f) return float.PositiveInfinity;
        var start = from - face.A;
        float u = Vector3.Dot(start, across) / slope;
        if (u < -edge || u > 1 + edge) return float.PositiveInfinity;
        var turned = Vector3.Cross(start, one);
        float v = Vector3.Dot(direction, turned) / slope;
        if (v < -edge || u + v > 1 + edge) return float.PositiveInfinity;
        float distance = Vector3.Dot(other, turned) / slope;
        return distance > 0 ? distance : float.PositiveInfinity;
    }
}
