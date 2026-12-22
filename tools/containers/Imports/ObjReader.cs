using System.Globalization;
using System.Numerics;

namespace CastleContainers;

/// <summary>Reads a Wavefront model: its triangles, their groups and the names of their materials. The pictures of the materials are not looked for.</summary>
static class ObjReader
{
    sealed class Part
    {
        public readonly List<Vector3> Corners = [], Normals = [];
        public readonly List<Vector2> TextureAt = [];
        public readonly List<int> Faces = [];
        public readonly Dictionary<(int, int, int), int> Known = [];
    }

    public static IReadOnlyList<ModelPart> Read(string file)
    {
        var (points, normals, uvs) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>());
        var parts = new Dictionary<(string Node, string Material), Part>();
        var (node, material) = ("", "");
        foreach (var line in File.ReadLines(file))
        {
            var words = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2) continue;
            switch (words[0])
            {
                case "v": points.Add(new(Number(words[1]), Number(words[2]), Number(words[3]))); break;
                case "vn": normals.Add(new(Number(words[1]), Number(words[2]), Number(words[3]))); break;
                case "vt": uvs.Add(new(Number(words[1]), 1 - Number(words[2]))); break; // The file counts from the bottom of the picture.
                case "o" or "g": node = words[1]; break;
                case "usemtl": material = words[1]; break;
                case "f":
                    if (!parts.TryGetValue((node, material), out var part)) parts[(node, material)] = part = new();
                    var corners = words[1..].Select(word => Corner(part, word)).ToArray();
                    for (int i = 2; i < corners.Length; i++) part.Faces.AddRange([corners[0], corners[i - 1], corners[i]]);
                    break;
            }
        }
        return parts.Select(p => new ModelPart(p.Key.Node, OwnMaterial.Named(p.Key.Material),
            Model.Checked(p.Value.Corners.ToArray(), p.Value.Normals.ToArray(), p.Value.TextureAt.ToArray(), p.Value.Faces.ToArray()))).ToList();

        int Corner(Part part, string word)
        {
            var ids = word.Split('/');
            // Counted from 1, or back from the last one when negative.
            int Id(int i, int count) => i >= ids.Length || ids[i] == "" ? -1 : int.Parse(ids[i], CultureInfo.InvariantCulture) is var n && n < 0 ? count + n : n - 1;
            var (point, uv, normal) = (Id(0, points.Count), Id(1, uvs.Count), Id(2, normals.Count));
            if (part.Known.TryGetValue((point, uv, normal), out int known)) return known;
            part.Corners.Add(points[point]);
            part.TextureAt.Add(uv < 0 ? default : uvs[uv]);
            part.Normals.Add(normal < 0 ? default : normals[normal]);
            return part.Known[(point, uv, normal)] = part.Corners.Count - 1;
        }
    }

    static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
}
