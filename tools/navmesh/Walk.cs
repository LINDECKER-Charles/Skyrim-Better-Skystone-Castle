using System.Numerics;
using CastleScenery;
using Mutagen.Bethesda.Plugins;

namespace CastleNavmesh;

/// <summary>One navigation mesh, and the boxes over it that nobody passes.</summary>
/// <param name="Room">EditorID of its cell.</param>
sealed record Floor(FormKey Cell, string Room, Shape Shape, IReadOnlyList<Cut> Closed);

/// <summary>Somewhere in a cell.</summary>
sealed record Spot(FormKey Cell, Vector3 At);

/// <summary>Ways from one place to every other one, over the triangles that share an edge and through the load doors: two meshes that merely lie next to each other do not
/// lead to one another. A length goes by the middles of the edges, a little more than what people walk.</summary>
sealed class Walk
{
    /// <summary>How far beside a mesh a place may be.</summary>
    public const float Beside = 32;

    /// Distance between the points of a step that are looked at, and how high above the floor a box is met.
    const float Step = 8, Knee = 24;

    /// A place where a step ends: the middle of an edge, or the arrival at a load door.
    sealed record Node(int Floor, Vector3 At, FormKey Door);

    readonly IReadOnlyList<Floor> floors;
    readonly List<Node> nodes = new();
    readonly List<int[]> facesOf = new();
    /// By floor, then by face.
    readonly List<int>[][] onFace;
    /// The arrival on the other side of each door, by node.
    readonly Dictionary<int, int> across = new();
    readonly float[] length;
    readonly int[] before;
    readonly Spot from;
    readonly (int Floor, int Face) start;

    /// <param name="doors">The load doors that lead somewhere, by themselves. Those that nobody can use are left out.</param>
    public Walk(IReadOnlyList<Floor> floors, IReadOnlyDictionary<FormKey, Doorway> doors, Spot from)
    {
        (this.floors, this.from) = (floors, from);
        onFace = floors.Select(f => Enumerable.Range(0, f.Shape.Faces.Count).Select(_ => new List<int>()).ToArray()).ToArray();
        var arrivals = new Dictionary<FormKey, int>();
        for (int f = 0; f < floors.Count; f++)
        {
            var shape = floors[f].Shape;
            var neighbours = DerivedFields.Neighbours(shape.Faces);
            for (int face = 0; face < shape.Faces.Count; face++)
                for (int e = 0; e < 3; e++)
                    if (neighbours[face][e] is var next && next != DerivedFields.Border && next > face)
                        Add(f, (shape.Points[shape.Faces[face][e]] + shape.Points[shape.Faces[face][(e + 1) % 3]]) / 2, default, face, next);
            foreach (var door in shape.Doors)
                if (doors.TryGetValue(door.Door, out var way) && way.Cell == floors[f].Cell) arrivals[door.Door] = Add(f, way.Arrival, door.Door, door.Face);
        }
        foreach (var (door, node) in arrivals)
            if (arrivals.TryGetValue(doors[door].Other, out int other)) across[node] = other;

        length = Enumerable.Repeat(float.PositiveInfinity, nodes.Count).ToArray();
        before = Enumerable.Repeat(-1, nodes.Count).ToArray();
        start = Under(from);
        if (start.Floor >= 0) Spread();
    }

    /// <summary>Whether the start stands on a mesh, or right beside one.</summary>
    public bool Starts => start.Floor >= 0;

    int Add(int floor, Vector3 at, FormKey door, params int[] faces)
    {
        nodes.Add(new(floor, at, door));
        facesOf.Add(faces);
        foreach (int face in faces) onFace[floor][face].Add(nodes.Count - 1);
        return nodes.Count - 1;
    }

    void Spread()
    {
        var waiting = new PriorityQueue<int, float>();
        foreach (int node in onFace[start.Floor][start.Face])
            if (IsOpen(start.Floor, from.At, nodes[node].At)) Reach(node, Vector3.Distance(from.At, nodes[node].At), -1);
        while (waiting.TryDequeue(out int node, out float far))
        {
            if (far > length[node]) continue;
            var here = nodes[node];
            if (across.TryGetValue(node, out int other)) Reach(other, far, node);
            foreach (int next in facesOf[node].SelectMany(face => onFace[here.Floor][face]))
                if (far + Vector3.Distance(here.At, nodes[next].At) is var sum && sum < length[next] && IsOpen(here.Floor, here.At, nodes[next].At)) Reach(next, sum, node);
        }

        void Reach(int node, float far, int by)
        {
            if (far >= length[node]) return;
            (length[node], before[node]) = (far, by);
            waiting.Enqueue(node, far);
        }
    }

    /// <summary>The shortest way to a place.</summary>
    /// <returns>Its length, and the load doors that it goes through, each by the side it is entered from. Null when no way leads there.</returns>
    public (float Length, IReadOnlyList<FormKey> Doors)? To(Spot place)
    {
        var (floor, face) = Under(place);
        if (floor < 0 || !Starts) return null;
        if ((floor, face) == start && IsOpen(floor, from.At, place.At)) return (Vector3.Distance(from.At, place.At), []);
        var last = onFace[floor][face].Where(n => length[n] < float.PositiveInfinity && IsOpen(floor, nodes[n].At, place.At))
            .Select(n => (Node: n, Length: length[n] + Vector3.Distance(nodes[n].At, place.At))).OrderBy(n => n.Length).FirstOrDefault((-1, 0));
        if (last.Node < 0) return null;
        var doors = new List<FormKey>();
        for (int node = last.Node; node >= 0; node = before[node])
            if (before[node] is >= 0 and var previous && across.GetValueOrDefault(previous, -1) == node) doors.Insert(0, nodes[previous].Door);
        return (last.Length, doors);
    }

    /// The triangle under a place, or the nearest one right beside it.
    (int Floor, int Face) Under(Spot place)
    {
        var here = Enumerable.Range(0, floors.Count).Where(f => floors[f].Cell == place.Cell).ToList();
        foreach (int f in here)
            if (Patches.FaceNear(floors[f].Shape, place.At) is >= 0 and var face) return (f, face);
        return here.SelectMany(f => floors[f].Shape.Faces.Select((face, i) => (Floor: f, Face: i, Away: Enumerable.Range(0, 3)
                .Min(e => Patches.Distance(floors[f].Shape.Points[face[e]], floors[f].Shape.Points[face[(e + 1) % 3]], place.At)))))
            .Where(n => n.Away <= Beside).OrderBy(n => n.Away).Select(n => (n.Floor, n.Face)).FirstOrDefault((-1, -1));
    }

    bool IsOpen(int floor, Vector3 a, Vector3 b)
    {
        if (floors[floor].Closed.Count == 0) return true;
        int steps = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(a, b) / Step));
        return Enumerable.Range(0, steps + 1).Select(i => Vector3.Lerp(a, b, (float)i / steps) + new Vector3(0, 0, Knee)).All(p => floors[floor].Closed.All(c => !c.Holds(p)));
    }
}
