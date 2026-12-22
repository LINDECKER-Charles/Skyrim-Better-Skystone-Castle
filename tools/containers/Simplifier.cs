using System.Numerics;

namespace CastleContainers;

/// <summary>Takes faces out of a shape where they show least: an item seen from three steps away does not need the faces it has in the hands of the
/// player. No point moves and none is made: a point goes onto one of its neighbours, and with it the place on the texture and the normal that the
/// neighbour already has.</summary>
/// <remarks>Quadric error metric of Garland and Heckbert, on half edges. The points on a seam of the texture are one place for several points: a place
/// only goes onto another one when each of its points has a neighbour there, so that a seam only shortens along itself. A shape of flat faces, such
/// as a cut stone, is nothing but seams: when that rule leaves too many faces, the rest goes across them. Edges of an open shape
/// hold by a plane across them. Each piece of the shape keeps its part of the faces, or the thin ones would go first: the handle before the blade.
/// It keeps its length as well: a weapon is made of pieces pushed into one another, and one that gets shorter leaves a gap.</remarks>
static class Simplifier
{
    /// An open edge is worth that many faces: the outline of a blade is what one sees of it.
    const double EdgeWeight = 20;
    /// Cosine between a face before and after, below which it turned over or folded.
    const float LeastTurn = .4f;
    /// The same against the face as it was given: step by step, a handle would end up flat, and be seen from one side only.
    const float LeastTurnInAll = .3f;
    /// Part of the share that each piece of the shape keeps, whatever it is worth.
    const float LeastOfPiece = .6f;
    /// Part of the length of a piece, from each end, whose points stay at that end.
    const float End = .02f;
    /// A tube of three sides.
    const int LeastFaces = 6;

    /// <param name="faces">Three points each.</param>
    /// <param name="share">Of the faces to keep, 0 to 1.</param>
    /// <returns>The faces left, on the points given. More than the share when the shape cannot lose any without a hole.</returns>
    public static int[] Reduce(IReadOnlyList<Vector3> points, IReadOnlyList<int> faces, float share)
    {
        int target = (int)Math.Ceiling(faces.Count / 3 * share);
        if (faces.Count / 3 <= target) return faces.ToArray();
        return new Shape(points, faces, share * LeastOfPiece).Run(target);
    }

    /// <summary>Squared distance to a set of planes, each with its weight.</summary>
    struct Quadric
    {
        double xx, xy, xz, xw, yy, yz, yw, zz, zw, ww;

        public void Add(Vector3 normal, Vector3 on, double weight)
        {
            double x = normal.X, y = normal.Y, z = normal.Z, w = -((double)normal.X * on.X + (double)normal.Y * on.Y + (double)normal.Z * on.Z);
            xx += weight * x * x; xy += weight * x * y; xz += weight * x * z; xw += weight * x * w;
            yy += weight * y * y; yz += weight * y * z; yw += weight * y * w;
            zz += weight * z * z; zw += weight * z * w; ww += weight * w * w;
        }

        public void Add(in Quadric o)
        {
            xx += o.xx; xy += o.xy; xz += o.xz; xw += o.xw; yy += o.yy; yz += o.yz; yw += o.yw; zz += o.zz; zw += o.zw; ww += o.ww;
        }

        public readonly double At(Vector3 p) => xx * p.X * p.X + yy * p.Y * p.Y + zz * p.Z * p.Z + ww
            + 2 * (xy * p.X * p.Y + xz * p.X * p.Z + yz * p.Y * p.Z + xw * p.X + yw * p.Y + zw * p.Z);
    }

    sealed class Shape
    {
        readonly int[] corner;
        /// Place of each point: points of a seam share one.
        readonly int[] placeOf;
        readonly List<Vector3> places = new();
        readonly List<HashSet<int>> facesAt = new();
        readonly Quadric[] error;
        readonly int[] version;
        readonly bool[] gone;
        /// Where each face looked at first. Nothing for a face without a surface.
        readonly Vector3[] facing;
        /// Pieces of the shape that hold together by their places: the one of each place, then the faces left and the fewest to keep.
        readonly int[] pieceOf, leftOf, leastOf;
        /// Which end of its piece a place is at, along the longest side: -1, 1, or 0 between them.
        readonly int[] endOf;
        int left;
        /// Whether points may go across the seams.
        bool across;
        readonly PriorityQueue<(int From, int To, int FromVersion, int ToVersion), double> queue = new();

        public Shape(IReadOnlyList<Vector3> points, IReadOnlyList<int> faces, float leastShare)
        {
            corner = faces.ToArray();
            placeOf = new int[points.Count];
            var known = new Dictionary<Vector3, int>();
            for (int i = 0; i < points.Count; i++)
            {
                if (!known.TryGetValue(points[i], out int place))
                {
                    known[points[i]] = place = places.Count;
                    places.Add(points[i]);
                    facesAt.Add(new());
                }
                placeOf[i] = place;
            }
            error = new Quadric[places.Count];
            version = new int[places.Count];
            gone = new bool[corner.Length / 3];
            facing = new Vector3[gone.Length];
            for (int f = 0; f < gone.Length; f++)
            {
                var (a, b, c) = Places(f);
                if (a == b || b == c || a == c) { gone[f] = true; continue; }
                left++;
                foreach (int place in new[] { a, b, c }) facesAt[place].Add(f);
                var across = Vector3.Cross(places[b] - places[a], places[c] - places[a]);
                float size = across.Length();
                if (size > 0) facing[f] = across / size;
                if (size > 0) foreach (int place in new[] { a, b, c }) error[place].Add(across / size, places[a], size / 2);
            }
            for (int f = 0; f < gone.Length; f++)
                if (!gone[f])
                    for (int i = 0; i < 3; i++) HoldEdge(f, Place(f, i), Place(f, (i + 1) % 3));
            pieceOf = Pieces();
            leftOf = new int[places.Count];
            for (int f = 0; f < gone.Length; f++) if (!gone[f]) leftOf[pieceOf[Place(f, 0)]]++;
            endOf = Ends();
            leastOf = leftOf.Select(n => Math.Min(n, Math.Max(LeastFaces, (int)Math.Ceiling(n * leastShare)))).ToArray();
        }

        /// The piece of each place, named by one of its places.
        int[] Pieces()
        {
            var piece = Enumerable.Repeat(-1, places.Count).ToArray();
            var ahead = new Stack<int>();
            for (int first = 0; first < places.Count; first++)
            {
                if (piece[first] >= 0) continue;
                piece[first] = first;
                ahead.Push(first);
                while (ahead.TryPop(out int place))
                    foreach (int next in Neighbours(place).Where(n => piece[n] < 0).ToList())
                    {
                        piece[next] = first;
                        ahead.Push(next);
                    }
            }
            return piece;
        }

        int[] Ends()
        {
            var ends = new int[places.Count];
            foreach (var piece in Enumerable.Range(0, places.Count).GroupBy(p => pieceOf[p]))
            {
                var low = piece.Select(p => places[p]).Aggregate(Vector3.Min);
                var size = piece.Select(p => places[p]).Aggregate(Vector3.Max) - low;
                int along = Enumerable.Range(0, 3).MaxBy(a => size[a]);
                foreach (int place in piece)
                {
                    float at = size[along] > 0 ? (places[place][along] - low[along]) / size[along] : .5f;
                    ends[place] = at < End ? -1 : at > 1 - End ? 1 : 0;
                }
            }
            return ends;
        }

        int Place(int face, int i) => placeOf[corner[3 * face + i]];
        (int, int, int) Places(int face) => (Place(face, 0), Place(face, 1), Place(face, 2));

        void HoldEdge(int face, int a, int b)
        {
            if (facesAt[a].Count(facesAt[b].Contains) != 1) return;
            var (p, q, r) = Places(face);
            var along = places[b] - places[a];
            var wall = Vector3.Cross(along, Vector3.Cross(places[q] - places[p], places[r] - places[p]));
            if (wall.LengthSquared() == 0) return;
            wall = Vector3.Normalize(wall);
            error[a].Add(wall, places[a], EdgeWeight * along.LengthSquared());
            error[b].Add(wall, places[a], EdgeWeight * along.LengthSquared());
        }

        public int[] Run(int target)
        {
            foreach (bool seams in new[] { false, true })
            {
                across = seams;
                queue.Clear();
                for (int place = 0; place < places.Count; place++) Offer(place);
                while (left > target && queue.TryDequeue(out var move, out _))
                    if (version[move.From] == move.FromVersion && version[move.To] == move.ToVersion && Onto(move.From, move.To) is { } onto) Collapse(move.From, move.To, onto);
            }
            return Enumerable.Range(0, gone.Length).Where(f => !gone[f]).SelectMany(f => new[] { corner[3 * f], corner[3 * f + 1], corner[3 * f + 2] }).ToArray();
        }

        IEnumerable<int> Neighbours(int place) => facesAt[place].SelectMany(f => new[] { Place(f, 0), Place(f, 1), Place(f, 2) }).Where(p => p != place).Distinct();

        void Offer(int from)
        {
            foreach (int to in Neighbours(from).ToList())
            {
                Offer(from, to);
                Offer(to, from);
            }
        }

        void Offer(int from, int to)
        {
            var both = error[from];
            both.Add(error[to]);
            queue.Enqueue((from, to, version[from], version[to]), both.At(places[to]));
        }

        /// The point that each point of the place becomes. Null when the move would open a seam, turn a face over, fold the shape onto itself, take
        /// too much of a piece, or make it shorter.
        Dictionary<int, int> Onto(int from, int to)
        {
            if (endOf[from] != 0 && endOf[to] != endOf[from]) return null;
            int shared = facesAt[from].Count(facesAt[to].Contains);
            if (leftOf[pieceOf[to]] - shared < leastOf[pieceOf[to]] || Neighbours(from).Intersect(Neighbours(to)).Count() > shared) return null;
            var onto = new Dictionary<int, int>();
            foreach (int f in facesAt[from])
            {
                int moved = -1, there = -1;
                for (int i = 0; i < 3; i++)
                    if (Place(f, i) == from) moved = corner[3 * f + i];
                    else if (Place(f, i) == to) there = corner[3 * f + i];
                if (there >= 0 && !onto.TryAdd(moved, there) && onto[moved] != there && !across) return null;
            }
            if (across)
                foreach (int f in facesAt[from])
                    for (int i = 0; i < 3; i++)
                        if (Place(f, i) == from) onto.TryAdd(corner[3 * f + i], Closest(f, to));
            foreach (int f in facesAt[from])
            {
                var (a, b, c) = Places(f);
                for (int i = 0; i < 3; i++) if (Place(f, i) == from && !onto.ContainsKey(corner[3 * f + i])) return null;
                if (a == to || b == to || c == to) continue;
                Vector3 At(int place) => places[place == from ? to : place];
                var before = Vector3.Cross(places[b] - places[a], places[c] - places[a]);
                var after = Vector3.Cross(At(b) - At(a), At(c) - At(a));
                if (after.LengthSquared() == 0 || Vector3.Dot(before, after) < LeastTurn * before.Length() * after.Length()) return null;
                if (facing[f] != Vector3.Zero && Vector3.Dot(facing[f], after) < LeastTurnInAll * after.Length()) return null;
            }
            return onto;
        }

        /// The point of the place on the face that looks most the way of this one.
        int Closest(int face, int place)
        {
            int alike = facesAt[place].MaxBy(f => Vector3.Dot(facing[f], facing[face]));
            return corner[3 * alike + Enumerable.Range(0, 3).First(i => Place(alike, i) == place)];
        }

        void Collapse(int from, int to, Dictionary<int, int> onto)
        {
            foreach (int f in facesAt[from].ToList())
            {
                var (a, b, c) = Places(f);
                if (a == to || b == to || c == to)
                {
                    gone[f] = true;
                    left--;
                    leftOf[pieceOf[to]]--;
                    foreach (int place in new[] { a, b, c }) facesAt[place].Remove(f);
                    continue;
                }
                for (int i = 0; i < 3; i++) if (Place(f, i) == from) corner[3 * f + i] = onto[corner[3 * f + i]];
                facesAt[to].Add(f);
            }
            facesAt[from].Clear();
            error[to].Add(error[from]);
            version[from]++;
            version[to]++;
            Offer(to);
        }
    }
}
