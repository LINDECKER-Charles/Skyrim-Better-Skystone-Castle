using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleNavmesh;

/// <summary>Records of the meshes: new ones for our cells, and copies of the ones of the castle with one more door.</summary>
static class MeshRecords
{
    const int Compressed = 0x40000;

    public static NavigationMesh New(FormKey key, FormKey cell, Shape shape) => new(key, SkyrimRelease.SkyrimSE)
    {
        MajorRecordFlagsRaw = Compressed,
        Data = DerivedFields.Data(shape, cell),
    };

    /// <summary>Adds the triangles that a shape has more than a mesh, at the end, and joins them to it. The rest of the mesh stays as it was.</summary>
    public static void Extend(NavigationMeshData data, Shape shape)
    {
        int points = data.Vertices.Count, faces = data.Triangles.Count;
        data.Vertices.AddRange(shape.Points.Skip(points).Select(p => new P3Float(p.X, p.Y, p.Z)));
        var neighbours = DerivedFields.Neighbours(shape.Faces);
        for (int i = 0; i < faces; i++)
        {
            var triangle = data.Triangles[i];
            if (neighbours[i][0] >= faces) triangle.EdgeLink_0_1 = neighbours[i][0];
            if (neighbours[i][1] >= faces) triangle.EdgeLink_1_2 = neighbours[i][1];
            if (neighbours[i][2] >= faces) triangle.EdgeLink_2_0 = neighbours[i][2];
        }
        for (int i = faces; i < shape.Faces.Count; i++) data.Triangles.Add(DerivedFields.Triangle(shape.Faces[i], neighbours[i]));
        if (shape.Faces.Count > faces) DerivedFields.Measure(data);
    }

    /// <summary>True when a mesh is the one of its master with, at most, triangles and doors added at the end: what <see cref="Extend"/> writes, and not what
    /// someone drew in the Creation Kit.</summary>
    public static bool IsExtension(INavigationMeshDataGetter mesh, INavigationMeshDataGetter master) =>
        mesh.Vertices.Take(master.Vertices.Count).SequenceEqual(master.Vertices)
        && mesh.Triangles.Take(master.Triangles.Count).Select(t => t.Vertices).SequenceEqual(master.Triangles.Select(t => t.Vertices));
}
