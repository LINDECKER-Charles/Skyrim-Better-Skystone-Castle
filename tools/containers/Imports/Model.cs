using System.Numerics;

namespace CastleContainers;

/// <summary>Triangles with a normal and a place on the texture per corner: three numbers of <paramref name="Faces"/> per triangle, counterclockwise from outside.</summary>
sealed record Model(Vector3[] Corners, Vector3[] Normals, Vector2[] TextureAt, int[] Faces)
{
    public int Triangles => Faces.Length / 3;

    public Model Placed(Matrix4x4 place)
    {
        if (!Matrix4x4.Invert(place, out var back)) throw new InvalidOperationException("a scale of zero flattens it");
        var turn = Matrix4x4.Transpose(back); // A normal stays square to a surface that is stretched one way.
        return this with { Corners = Corners.Select(p => Vector3.Transform(p, place)).ToArray(), Normals = Normals.Select(n => Vector3.Normalize(Vector3.TransformNormal(n, turn))).ToArray() };
    }

    /// <summary>Only the corners that some of the triangles use.</summary>
    public Model Only(IEnumerable<int> faces)
    {
        var (kept, at) = (new List<int>(), new Dictionary<int, int>());
        var numbered = faces.Select(i =>
        {
            if (at.TryGetValue(i, out int known)) return known;
            kept.Add(i);
            return at[i] = kept.Count - 1;
        }).ToArray();
        return new(kept.Select(i => Corners[i]).ToArray(), kept.Select(i => Normals[i]).ToArray(), kept.Select(i => TextureAt[i]).ToArray(), numbered);
    }

    /// <summary>The triangles of these numbers.</summary>
    public Model Picked(IEnumerable<int> triangles) => Only(triangles.SelectMany(f => new[] { Faces[3 * f], Faces[3 * f + 1], Faces[3 * f + 2] }));

    /// <summary>Cut into models small enough for a shape, whose corners and triangles are numbered on 16 bits.</summary>
    public IEnumerable<Model> Pieces(int most) =>
        Corners.Length <= most && Triangles <= most ? [this] : Faces.Chunk(most / 3 * 3).Select(faces => Only(faces));

    /// <summary>Corner of each triangle in turn, three by three.</summary>
    public IEnumerable<Vector3> Solid() => Faces.Select(i => Corners[i]);

    public static Model Join(IReadOnlyList<Model> models)
    {
        int start = 0;
        var faces = new List<int>();
        foreach (var model in models)
        {
            faces.AddRange(model.Faces.Select(i => i + start));
            start += model.Corners.Length;
        }
        return new(models.SelectMany(m => m.Corners).ToArray(), models.SelectMany(m => m.Normals).ToArray(), models.SelectMany(m => m.TextureAt).ToArray(), faces.ToArray());
    }

    /// <summary>A model read from a file: refused when its numbers make no sense, and given normals when it has none.</summary>
    public static Model Checked(Vector3[] corners, Vector3[] normals, Vector2[] uvs, int[] faces)
    {
        if (faces.Length == 0 || faces.Length % 3 != 0) throw new InvalidOperationException("its corners do not make triangles");
        if (faces.Any(i => i < 0 || i >= corners.Length)) throw new InvalidOperationException("a triangle names a corner that is not there");
        if (corners.Any(p => !float.IsFinite(p.X + p.Y + p.Z)) || uvs.Any(t => !float.IsFinite(t.X + t.Y))) throw new InvalidOperationException("a corner is nowhere");
        if (normals.Length != corners.Length || uvs.Length != corners.Length) throw new InvalidOperationException("some corners have no normal or no place on the texture");
        return new(corners, normals.Any(n => !(n.LengthSquared() > 1e-6f)) ? Smooth(corners, faces) : normals, uvs, faces);
    }

    /// <summary>Normals from the triangles around each place, by their area and shared by the corners that lie there.</summary>
    public static Vector3[] Smooth(Vector3[] corners, int[] faces)
    {
        var sums = new Dictionary<Vector3, Vector3>();
        for (int i = 0; i < faces.Length; i += 3)
        {
            var across = Vector3.Cross(corners[faces[i + 1]] - corners[faces[i]], corners[faces[i + 2]] - corners[faces[i]]);
            for (int c = 0; c < 3; c++) sums[corners[faces[i + c]]] = sums.GetValueOrDefault(corners[faces[i + c]]) + across;
        }
        return corners.Select(p => sums.GetValueOrDefault(p) is var n && n.LengthSquared() > 0 ? Vector3.Normalize(n) : Vector3.UnitZ).ToArray();
    }
}
