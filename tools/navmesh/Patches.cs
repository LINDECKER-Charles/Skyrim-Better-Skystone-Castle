using System.Numerics;

namespace CastleNavmesh;

/// <summary>Sorts the patches of a floor: the ones that the doors lead to, the ones where someone stands apart, and the rest, which is the top
/// of the furniture and what lies behind the walls.</summary>
static class Patches
{
    /// Thinner than this, a triangle is a crack in the floor.
    const float Thinnest = 0.5f;

    /// <param name="doors">Load doors of the room. One that no patch lies under is left for <see cref="DoorBridge"/>.</param>
    /// <param name="standers">People and markers. Those that stand on something else than a floor are ignored.</param>
    /// <returns>One shape per patch: first the ones with doors, then the ones without, each time from the lowest X and Y.</returns>
    public static IReadOnlyList<Shape> Keep(Shape floor, IReadOnlyList<Doorway> doors, IReadOnlyList<Stander> standers)
    {
        floor = floor with { Faces = floor.Faces.Where(f => Thickness(floor, f) > Thinnest).ToList() };
        var parts = Parts(floor.Faces);
        var linked = doors.Select(d => (Face: FaceNear(floor, d.Arrival), d.Door)).Where(d => d.Face >= 0).ToList();
        var occupied = standers.Select(s => FaceNear(floor, s.Place)).Where(f => f >= 0).Select(f => parts[f]).ToHashSet();
        var reached = linked.Select(d => parts[d.Face]).ToHashSet();
        return reached.Concat(occupied.Except(reached)).Select(p => (IsReached: reached.Contains(p), Shape: Part(p)))
            .OrderByDescending(p => p.IsReached).ThenBy(p => p.Shape.Points.Min(q => q.X)).ThenBy(p => p.Shape.Points.Min(q => q.Y)).Select(p => p.Shape).ToList();

        Shape Part(int part)
        {
            var faces = Enumerable.Range(0, floor.Faces.Count).Where(f => parts[f] == part).ToList();
            var points = faces.SelectMany(f => new[] { floor.Faces[f].A, floor.Faces[f].B, floor.Faces[f].C }).Distinct().OrderBy(p => p).ToList();
            var numbers = points.Select((p, i) => (p, i)).ToDictionary(p => p.p, p => p.i);
            return new(points.Select(p => floor.Points[p]).ToList(), faces.Select(f => floor.Faces[f]).Select(f => new Face(numbers[f.A], numbers[f.B], numbers[f.C])).ToList(),
                linked.Where(d => parts[d.Face] == part).Select(d => new DoorFace(faces.IndexOf(d.Face), d.Door)).ToList());
        }
    }

    /// <summary>The face under someone's feet. -1 when the nearest is not within a step.</summary>
    public static int FaceNear(Shape shape, Vector3 feet)
    {
        int face = shape.FaceAt(feet);
        return face >= 0 && MathF.Abs(shape.Height(face, feet).Value - feet.Z) <= Ground.Climb ? face : -1;
    }

    /// <summary>For each face, the number of the patch it belongs to: one can walk from any face of a patch to any other.</summary>
    public static int[] Parts(IReadOnlyList<Face> faces)
    {
        var neighbours = DerivedFields.Neighbours(faces);
        var parts = Enumerable.Repeat(-1, faces.Count).ToArray();
        for (int first = 0, part = 0; first < faces.Count; first++)
        {
            if (parts[first] >= 0) continue;
            var waiting = new Stack<int>([first]);
            parts[first] = part;
            while (waiting.TryPop(out int face))
                foreach (int next in neighbours[face].Where(n => n != DerivedFields.Border && parts[n] < 0))
                {
                    parts[next] = part;
                    waiting.Push(next);
                }
            part++;
        }
        return parts;
    }

    /// <summary>Smallest height of a face, as seen from above.</summary>
    public static float Thickness(Shape shape, Face face)
    {
        float longest = Enumerable.Range(0, 3).Max(e => Vector2.Distance(Flat(shape.Points[face[e]]), Flat(shape.Points[face[(e + 1) % 3]])));
        return 2 * MathF.Abs(shape.Area(face)) / longest;
    }

    /// <summary>From a point to an edge.</summary>
    public static float Distance(Vector3 a, Vector3 b, Vector3 point)
    {
        var along = b - a;
        return Vector3.Distance(point, a + along * Math.Clamp(Vector3.Dot(point - a, along) / MathF.Max(along.LengthSquared(), 1e-6f), 0, 1));
    }

    static Vector2 Flat(Vector3 p) => new(p.X, p.Y);
}
