using System.Numerics;

namespace CastleNavmesh;

/// <summary>Carries a mesh to the place where the visitors of a load door arrive, when it stops short of it.</summary>
static class DoorBridge
{
    /// How far a mesh may stop from the arrival, and distance between the places that are tried out on the way.
    const float Longest = 256, Sample = 8;
    /// Floor beyond the arrival, and half of the width at the end, the best first.
    static readonly float[] Beyond = { 24, 12, 4 }, HalfWidths = { 64, 40, 24, 12 };

    /// <summary>Two triangles more, from an edge of the mesh to a little further than the arrival. They share that whole edge, so that nothing of the mesh is cut.</summary>
    /// <returns>Null when every way there is blocked.</returns>
    public static Shape Reach(Shape shape, Vector3 arrival, Ground ground)
    {
        var neighbours = DerivedFields.Neighbours(shape.Faces);
        var borders = shape.Faces.SelectMany((f, i) => Enumerable.Range(0, 3).Where(e => neighbours[i][e] == DerivedFields.Border).Select(e => (From: f[e], To: f[(e + 1) % 3])))
            .Select(e => (e.From, e.To, Distance: Patches.Distance(shape.Points[e.From], shape.Points[e.To], arrival))).Where(e => e.Distance < Longest).OrderBy(e => e.Distance);
        foreach (var (from, to, _) in borders)
            foreach (float beyond in Beyond)
                foreach (float half in HalfWidths)
                    if (Extended(shape, from, to, arrival, beyond, half, ground) is { } reached) return reached;
        return null;
    }

    static Shape Extended(Shape shape, int from, int to, Vector3 arrival, float beyond, float half, Ground ground)
    {
        Vector3 a = shape.Points[from], b = shape.Points[to];
        var along = Vector3.Normalize((b - a) with { Z = 0 });
        // A face lies on the left of its edges: this looks out of the mesh.
        var outwards = new Vector3(along.Y, -along.X, 0);
        half = MathF.Min(half, Vector3.Distance(a, b) / 2);
        var end = arrival + outwards * beyond;
        if (ground.Under(end - along * half) is not { } left || ground.Under(end + along * half) is not { } right) return null;
        Vector3 c = (end - along * half) with { Z = left }, d = (end + along * half) with { Z = right };
        if (Shape.Area(b, a, c) <= 1 || Shape.Area(b, c, d) <= 1) return null;

        int count = shape.Points.Count;
        var bridge = new Shape([a, b, c, d], [new(1, 0, 2), new(1, 2, 3)], []);
        if (bridge.FaceAt(arrival) < 0 || !IsOpen(bridge, shape, ground)) return null;
        return shape with { Points = [.. shape.Points, c, d], Faces = [.. shape.Faces, new(to, from, count), new(to, count, count + 1)] };
    }

    /// Someone can stand everywhere on the bridge, on its own floor, and the mesh does not lie there already.
    static bool IsOpen(Shape bridge, Shape shape, Ground ground)
    {
        var (low, high) = DerivedFields.Extent(bridge);
        for (float x = low.X + 1; x < high.X; x += Sample)
            for (float y = low.Y + 1; y < high.Y; y += Sample)
            {
                var place = new Vector3(x, y, bridge.Points[0].Z);
                int face = bridge.FaceAt(place);
                // Right next to the shared edge, a place is on both sides of it.
                if (face < 0 || Patches.Distance(bridge.Points[0], bridge.Points[1], place) < 2) continue;
                place.Z = bridge.Height(face, place).Value;
                if (Patches.FaceNear(shape, place) >= 0 || ground.Under(place) is not { } floor || MathF.Abs(floor - place.Z) > Ground.Climb || !ground.IsFree(place)) return false;
            }
        return true;
    }
}
