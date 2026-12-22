using System.Numerics;

namespace CastleContainers;

/// <summary>A material as a model file describes it.</summary>
/// <param name="Picture">Bytes of a picture: "colour", "metalRough", "normal", "occlusion" or "glow". Null when it has none.</param>
/// <param name="Colour">Multiplies the colour picture; <paramref name="Metal"/>, <paramref name="Rough"/> and <paramref name="Glow"/> do the same to theirs.</param>
/// <param name="SeeThrough">Drawn as glass is: the tool does not handle it.</param>
/// <param name="Cutout">Alpha, from 0 to 1, below which it is cut out.</param>
sealed record OwnMaterial(string Name, Func<string, byte[]> Picture, Vector3 Colour, float Metal, float Rough, Vector3 Glow, bool SeeThrough = false, float? Cutout = null)
{
    public static readonly OwnMaterial None = Named("");

    public static OwnMaterial Named(string name) => new(name, _ => null, new(0.6f), 0, 0.6f, Vector3.Zero);
}

/// <summary>Triangles of one node and one material of a model file.</summary>
/// <param name="Node">Names of the node and of the ones that hold it, with / between them.</param>
sealed record ModelPart(string Node, OwnMaterial Material, Model Model);

/// <summary>A model from elsewhere, as it was written: y up, its front to +z. Whatever is wrong in the file is an <see cref="InvalidOperationException"/>: it comes from the web.</summary>
sealed record ModelFile(IReadOnlyList<ModelPart> Pieces)
{
    /// Turns y up, front to +z, into z up, front to -y.
    public static readonly Matrix4x4 YUp = new(1, 0, 0, 0, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1);

    public static ModelFile Read(string file)
    {
        try
        {
            var read = new ModelFile(Path.GetExtension(file).ToLowerInvariant() switch
            {
                ".glb" or ".gltf" => new GltfReader(file).Read(),
                ".obj" => ObjReader.Read(file),
                var other => throw new InvalidOperationException($"{other} is not read, only glb, gltf and obj"),
            });
            return read.Pieces.Count > 0 ? read : throw new InvalidOperationException("it holds no triangle");
        }
        catch (Exception problem) when (problem is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException or FormatException or IndexOutOfRangeException
            or KeyNotFoundException or OverflowException or System.Text.Json.JsonException)
        {
            throw new InvalidOperationException($"{Path.GetFileName(file)} cannot be read: {problem.Message}", problem);
        }
    }

    /// <param name="only">Starts of the names of the nodes to take. All of them when null.</param>
    /// <param name="without">Starts of the names of the nodes and of the materials to leave out.</param>
    public ModelFile Taken(string[] only, string[] without)
    {
        static bool Starts(string name, string start) => name.StartsWith(start, StringComparison.OrdinalIgnoreCase);
        static bool Under(ModelPart piece, string start) => piece.Node.Split('/').Any(name => Starts(name, start));
        foreach (string start in only ?? []) if (!Pieces.Any(p => Under(p, start))) throw new InvalidOperationException($"no node starts with {start}");
        foreach (string start in without ?? []) if (!Pieces.Any(p => Under(p, start) || Starts(p.Material.Name, start))) throw new InvalidOperationException($"no node nor material starts with {start}");
        var taken = Pieces.Where(p => (only == null || only.Any(s => Under(p, s))) && without?.Any(s => Under(p, s) || Starts(p.Material.Name, s)) != true).ToList();
        return taken.Count > 0 ? new(taken) : throw new InvalidOperationException("nothing of the model is left");
    }
}
