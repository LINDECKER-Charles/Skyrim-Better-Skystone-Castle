using System.Numerics;
using CastleScenery;

namespace CastleNavmesh;

/// <summary>Draws a room from above with its meshes, to be looked at: floor in dark blue, obstacles in grey, triangles in green with their edges, load doors in
/// yellow, people in red, islands in orange.</summary>
static class TopView
{
    const int Size = 1800;
    /// Heights of the layers, above everything: the picture only tells which one hides the other.
    const float Mesh = 10000, Lines = 10100, Signs = 10200;

    public static void Save(string file, Room room, IReadOnlyList<Shape> meshes)
    {
        var parts = new List<MeshPart>();
        var (low, high) = Solid.Bounds(meshes.SelectMany(m => m.Points));
        // Without what is above the heads: it would hide the room.
        foreach (var (a, b, c) in Enumerable.Range(0, room.Solids.Count / 3).Select(i => (room.Solids[3 * i], room.Solids[3 * i + 1], room.Solids[3 * i + 2])))
        {
            float bottom = MathF.Min(a.Z, MathF.Min(b.Z, c.Z)), top = MathF.Max(a.Z, MathF.Max(b.Z, c.Z));
            if (bottom > high.Z + Ground.Height) continue;
            float above = Math.Clamp((top - low.Z) / 200, 0, 1);
            parts.Add(Part([a, b, c], top - low.Z < 8 ? new(0.10f, 0.14f, 0.35f) : new Vector3(0.25f + 0.35f * above)));
        }

        foreach (var mesh in meshes)
        {
            var colour = mesh.Doors.Count > 0 ? new Vector3(0.10f, 0.40f, 0.15f) : new(0.75f, 0.35f, 0.05f);
            var neighbours = DerivedFields.Neighbours(mesh.Faces);
            for (int i = 0; i < mesh.Faces.Count; i++)
            {
                var corners = Enumerable.Range(0, 3).Select(c => mesh.Points[mesh.Faces[i][c]] with { Z = Mesh }).ToArray();
                parts.Add(Part(corners, mesh.Doors.Any(d => d.Face == i) ? new(0.6f, 0.6f, 0.1f) : colour));
                for (int e = 0; e < 3; e++) parts.Add(Line(corners[e], corners[(e + 1) % 3], neighbours[i][e] == DerivedFields.Border ? new(0.9f, 0.9f, 0.9f) : new(0.05f, 0.2f, 0.08f), neighbours[i][e] == DerivedFields.Border ? 2.5f : 1.2f));
            }
        }
        parts.AddRange(room.Doors.Select(d => Sign(d.Arrival, new(0.65f, 0.6f, 0), 22)));
        parts.AddRange(room.Standers.Where(s => s.IsPerson).Select(s => Sign(s.Place, new(0.65f, 0.05f, 0.05f), 18)));

        var picture = new Picture(Size, Size);
        picture.Draw(parts, new TextureReader(new GameFiles([])), Matrix4x4.Identity, -Vector3.UnitZ, 0, 0, Size);
        picture.Save(file);
    }

    static MeshPart Part(Vector3[] corners, Vector3 colour) => new("", corners, new Vector2[corners.Length], Enumerable.Repeat(colour * 1.8f, corners.Length).ToArray(), "", false, false);

    static MeshPart Line(Vector3 from, Vector3 to, Vector3 colour, float half)
    {
        var side = Vector3.Normalize(Vector3.Cross(to - from, Vector3.UnitZ)) * half;
        (from.Z, to.Z) = (Lines, Lines);
        return Part([from - side, to - side, to + side, from - side, to + side, from + side], colour);
    }

    static MeshPart Sign(Vector3 at, Vector3 colour, float half)
    {
        at.Z = Signs;
        return Part([at + new Vector3(-half, -half, 0), at + new Vector3(half, -half, 0), at + new Vector3(0, half, 0)], colour);
    }
}
