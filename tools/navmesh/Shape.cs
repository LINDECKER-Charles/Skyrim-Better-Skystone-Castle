using System.Numerics;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleNavmesh;

/// <summary>Three corners, by the number of their point, counterclockwise from above.</summary>
readonly record struct Face(int A, int B, int C)
{
    public int this[int corner] => corner switch { 0 => A, 1 => B, _ => C };
}

/// <summary>The triangle on which someone who comes through a load door arrives.</summary>
readonly record struct DoorFace(int Face, FormKey Door);

/// <summary>What a navigation mesh is made of, before anything is worked out from it.</summary>
sealed record Shape(IReadOnlyList<Vector3> Points, IReadOnlyList<Face> Faces, IReadOnlyList<DoorFace> Doors)
{
    public static Shape Of(INavigationMeshDataGetter data) => new(
        data.Vertices.Select(p => new Vector3(p.X, p.Y, p.Z)).ToList(),
        data.Triangles.Select(t => new Face(t.Vertices.X, t.Vertices.Y, t.Vertices.Z)).ToList(),
        data.DoorTriangles.Select(d => new DoorFace(d.TriangleBeforeDoor, d.Door.FormKey)).ToList());

    /// <summary>The face above or below a place, the nearest in height when several floors lie over each other. -1 when there is none.</summary>
    public int FaceAt(Vector3 place)
    {
        (int best, float distance) = (-1, float.PositiveInfinity);
        for (int i = 0; i < Faces.Count; i++)
            if (Height(i, place) is { } height && MathF.Abs(height - place.Z) < distance) (best, distance) = (i, MathF.Abs(height - place.Z));
        return best;
    }

    /// <summary>Height of a face at a place. Null when the place is beside it.</summary>
    public float? Height(int face, Vector3 place)
    {
        const float Rim = 0.001f;
        var (a, b, c) = (Points[Faces[face].A], Points[Faces[face].B], Points[Faces[face].C]);
        float area = Area(a, b, c);
        if (MathF.Abs(area) < 1e-3f) return null;
        float u = Area(place, b, c) / area, v = Area(a, place, c) / area, w = 1 - u - v;
        return u < -Rim || v < -Rim || w < -Rim ? null : u * a.Z + v * b.Z + w * c.Z;
    }

    public float Area(Face face) => Area(Points[face.A], Points[face.B], Points[face.C]) / 2;

    /// <summary>Twice the area as seen from above, negative when the corners turn clockwise.</summary>
    public static float Area(Vector3 a, Vector3 b, Vector3 c) => (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
}
