using System.Numerics;

namespace CastleContainers;

/// <summary>Takes triangles away where they matter least, by the quadric error of Garland and Heckbert. A corner only ever moves onto a
/// neighbour: every place on the texture that is left was in the model, and the pictures of the full model still fit. The seams of the
/// texture and the open sides hold.</summary>
sealed class Decimator
{
    /// A plane seen as ten numbers: the square of the distance to it is a polynomial of the point.
    struct Quadric
    {
        double xx, xy, xz, xw, yy, yz, yw, zz, zw, ww;
        public static Quadric Plane(Vector3 n, Vector3 at, double weight)
        {
            double w = -Vector3.Dot(n, at);
            return new() { xx = weight * n.X * n.X, xy = weight * n.X * n.Y, xz = weight * n.X * n.Z, xw = weight * n.X * w, yy = weight * n.Y * n.Y, yz = weight * n.Y * n.Z, yw = weight * n.Y * w, zz = weight * n.Z * n.Z, zw = weight * n.Z * w, ww = weight * w * w };
        }
        public static Quadric operator +(Quadric a, Quadric b) => new() { xx = a.xx + b.xx, xy = a.xy + b.xy, xz = a.xz + b.xz, xw = a.xw + b.xw, yy = a.yy + b.yy, yz = a.yz + b.yz, yw = a.yw + b.yw, zz = a.zz + b.zz, zw = a.zw + b.zw, ww = a.ww + b.ww };
        public readonly double At(Vector3 p) => p.X * (xx * p.X + 2 * (xy * p.Y + xz * p.Z + xw)) + p.Y * (yy * p.Y + 2 * (yz * p.Z + yw)) + p.Z * (zz * p.Z + 2 * zw) + ww;
    }

    /// Weight of the planes that hold the seams and the open sides.
    const double Held = 20;
    readonly Model model;
    /// Place of each corner: the corners that a seam sets apart share one.
    readonly int[] placeOf;
    readonly Vector3[] places;
    readonly Quadric[] errors;
    readonly List<int>[] around;
    readonly int[] faces;
    readonly int[] versions;
    readonly bool[] gone;
    int left;

    Decimator(Model model)
    {
        this.model = model;
        faces = (int[])model.Faces.Clone();
        placeOf = new int[model.Corners.Length];
        var known = new Dictionary<Vector3, int>();
        for (int i = 0; i < placeOf.Length; i++)
            if (!known.TryGetValue(model.Corners[i], out placeOf[i])) known[model.Corners[i]] = placeOf[i] = known.Count;
        places = known.OrderBy(p => p.Value).Select(p => p.Key).ToArray();
        errors = new Quadric[places.Length];
        around = Enumerable.Range(0, places.Length).Select(_ => new List<int>(8)).ToArray();
        versions = new int[places.Length];
        gone = new bool[faces.Length / 3];
        var sides = new Dictionary<(int, int), (int, int)>();
        for (int f = 0; f < gone.Length; f++)
        {
            int a = Place(f, 0), b = Place(f, 1), c = Place(f, 2);
            var across = Vector3.Cross(places[b] - places[a], places[c] - places[a]);
            if (a == b || b == c || c == a || across.LengthSquared() < 1e-14f) { gone[f] = true; continue; }
            left++;
            var plane = Quadric.Plane(Vector3.Normalize(across), places[a], across.Length() / 2);
            for (int k = 0; k < 3; k++)
            {
                errors[Place(f, k)] += plane;
                around[Place(f, k)].Add(f);
                sides[(Place(f, k), Place(f, (k + 1) % 3))] = (faces[3 * f + k], faces[3 * f + (k + 1) % 3]);
            }
        }
        for (int f = 0; f < gone.Length; f++)
            if (!gone[f])
                for (int k = 0; k < 3; k++)
                {
                    int from = Place(f, k), to = Place(f, (k + 1) % 3);
                    if (sides.TryGetValue((to, from), out var other) && other == (faces[3 * f + (k + 1) % 3], faces[3 * f + k])) continue;
                    var along = places[to] - places[from];
                    var wall = Quadric.Plane(Vector3.Normalize(Vector3.Cross(along, Normal(f, -1, default))), places[from], Held * along.LengthSquared());
                    errors[from] += wall;
                    errors[to] += wall;
                }
    }

    int Place(int face, int corner) => placeOf[faces[3 * face + corner]];

    /// Normal of a triangle, with one of its places moved.
    Vector3 Normal(int face, int moved, Vector3 to)
    {
        Vector3 At(int k) => Place(face, k) == moved ? to : places[Place(face, k)];
        var across = Vector3.Cross(At(1) - At(0), At(2) - At(0));
        return across.LengthSquared() < 1e-14f ? Vector3.Zero : Vector3.Normalize(across);
    }

    public static Model Reduce(Model model, int triangles)
    {
        if (model.Triangles <= triangles) return model;
        var work = new Decimator(model);
        work.Run(triangles);
        return (model with { Faces = work.faces }).Picked(Enumerable.Range(0, work.gone.Length).Where(f => !work.gone[f]));
    }

    void Run(int wanted)
    {
        var queue = new PriorityQueue<(int From, int To, int Stamp), double>();
        // On a flat side, where nothing is lost, the shortest move comes first.
        void Offer(int from, int to) =>
            queue.Enqueue((from, to, versions[from] + versions[to]), (errors[from] + errors[to]).At(places[to]) + 1e-9 * Vector3.DistanceSquared(places[from], places[to]));
        foreach (var (a, b) in Enumerable.Range(0, gone.Length).Where(f => !gone[f])
                     .SelectMany(f => new[] { (Place(f, 0), Place(f, 1)), (Place(f, 1), Place(f, 2)), (Place(f, 2), Place(f, 0)) }).Distinct())
        {
            Offer(a, b);
            Offer(b, a);
        }
        while (left > wanted && queue.TryDequeue(out var move, out _))
        {
            var (from, to, stamp) = move;
            if (versions[from] < 0 || versions[to] < 0 || stamp != versions[from] + versions[to] || !Move(from, to)) continue;
            foreach (int near in around[to].SelectMany(f => new[] { Place(f, 0), Place(f, 1), Place(f, 2) }).Distinct().Where(p => p != to).ToList())
            {
                Offer(near, to);
                Offer(to, near);
            }
        }
    }

    bool Move(int from, int to)
    {
        around[from].RemoveAll(f => gone[f]);
        around[to].RemoveAll(f => gone[f]);
        var shared = around[from].Where(f => Place(f, 0) == to || Place(f, 1) == to || Place(f, 2) == to).ToList();
        if (shared.Count is 0 or > 2) return false;
        // Two places with more neighbours in common than triangles would pinch the surface.
        IEnumerable<int> Near(int p) => around[p].SelectMany(f => new[] { Place(f, 0), Place(f, 1), Place(f, 2) }).Where(q => q != from && q != to).Distinct();
        if (Near(from).Intersect(Near(to)).Count() != shared.Count) return false;
        // Each corner of the place that goes becomes the one its own side of the seam has there. A side without one cannot follow.
        var becomes = new Dictionary<int, int>();
        foreach (int f in shared)
        {
            int own = 0, other = 0;
            for (int k = 0; k < 3; k++)
                if (Place(f, k) == from) own = faces[3 * f + k];
                else if (Place(f, k) == to) other = faces[3 * f + k];
            if (becomes.TryGetValue(own, out int already) && already != other) return false;
            becomes[own] = other;
        }
        foreach (int f in around[from])
        {
            if (shared.Contains(f)) continue;
            for (int k = 0; k < 3; k++) if (Place(f, k) == from && !becomes.ContainsKey(faces[3 * f + k])) return false;
            if (Vector3.Dot(Normal(f, -1, default), Normal(f, from, places[to])) < 0.3f) return false;
        }
        foreach (int f in shared) gone[f] = true;
        left -= shared.Count;
        foreach (int f in around[from])
        {
            if (gone[f]) continue;
            for (int k = 0; k < 3; k++) if (Place(f, k) == from) faces[3 * f + k] = becomes[faces[3 * f + k]];
            around[to].Add(f);
        }
        errors[to] += errors[from];
        versions[from] = int.MinValue;
        versions[to]++;
        return true;
    }
}
