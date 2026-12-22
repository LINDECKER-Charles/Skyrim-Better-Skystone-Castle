using System.Numerics;
using CastleScenery;

namespace CastleContainers;

/// <summary>A model from elsewhere, reduced and dressed for the game.</summary>
/// <param name="Model">"source/file" of assets/sources.json: glb, gltf or obj.</param>
/// <param name="Skin">Material of assets/materials. One without a colour picture keeps the pictures of the model.</param>
/// <param name="Fallback">Model of the base game that takes its place when the source is missing: path under meshes, without the extension.</param>
/// <param name="Skins">Other materials for some of the model's own, by the start of their name.</param>
/// <param name="Only">Nodes to take, by the start of their name: a file may hold a whole kit.</param>
/// <param name="Without">Nodes and materials to leave out, by the start of their name.</param>
/// <param name="Height">Units from its underside to its top. Left out: <paramref name="Scale"/>, in units per metre.</param>
/// <param name="At">Where the middle of its underside goes.</param>
/// <param name="Turn">Degrees around x, then y, then z, once its front faces -Y.</param>
/// <param name="Triangles">At most this many, or a little more where the seams of the texture hold.</param>
/// <param name="Bake">Paints the material on the model's own places on the texture. Left out, the material repeats along the three axes.</param>
sealed record Import(string Model, string Skin, string Fallback, Dictionary<string, string> Skins = null, string[] Only = null, string[] Without = null, float? Height = null,
    float Scale = Import.UnitsPerMetre, float[] At = null, float[] Turn = null, int Triangles = 10000, Bake Bake = null)
{
    public const float UnitsPerMetre = 69.99125f;

    public void Check(string file)
    {
        Exception Wrong(string what) => new InvalidOperationException($"{file}: {what}");
        if (Model == null || Skin == null || Fallback == null) throw Wrong("an import needs a model, a skin, and a \"fallback\", a model of the base game for who does not have the source");
        if (At is { Length: not 3 } || Turn is { Length: not 3 }) throw Wrong("an import needs three numbers in \"at\" and in \"turn\"");
        if (Height <= 0 || Scale <= 0 || Triangles < 12) throw Wrong("an import needs a height or a scale above zero, and 12 triangles or more");
        if (Bake != null && (!BitOperations.IsPow2(Bake.Size) || Bake.Size is < 64 or > 4096)) throw Wrong("the size of a bake is a power of two from 64 to 4096");
        if (Bake?.Inlay is { Skin: null } or { Below: null, Under: null }) throw Wrong("an inlay needs a skin, and \"below\" or \"under\"");
    }

    public string SkinOf(OwnMaterial material) =>
        Skins?.Where(s => material.Name.StartsWith(s.Key, StringComparison.OrdinalIgnoreCase)).OrderByDescending(s => s.Key.Length).Select(s => s.Value).FirstOrDefault() ?? Skin;

    /// <summary>The model turned as the game wants it, at its size and its place.</summary>
    public Model Place(Model model)
    {
        var turned = model.Placed(ModelFile.YUp * Part.Turned(Turn));
        var (low, high) = Solid.Bounds(turned.Corners);
        if (Height != null && high.Z - low.Z < 1e-6f) throw new InvalidOperationException("the model lies flat: give it a scale, not a height");
        var foot = new Vector3((low.X + high.X) / 2, (low.Y + high.Y) / 2, low.Z);
        return turned.Placed(Matrix4x4.CreateTranslation(-foot) * Matrix4x4.CreateScale(Height / (high.Z - low.Z) ?? Scale) * Matrix4x4.CreateTranslation(At is { } at ? new(at[0], at[1], at[2]) : Vector3.Zero));
    }

    /// <summary>The model of the base game that stands in, as high as the import and at the same place. It has a front of its own: the turn is left out.</summary>
    public Part StandIn(MeshReader meshes)
    {
        var part = new Part(Fallback, At ?? [0, 0, 0]);
        if (Height is not { } height) return part;
        var (low, high) = Solid.Bounds(meshes[part.File].Parts.SelectMany(p => p.Corners).DefaultIfEmpty());
        return high.Z - low.Z > 1e-3f ? part with { Scale = height / (high.Z - low.Z) } : part;
    }

    /// <summary>Lays a texture that repeats along the axis that each triangle faces most. Corners are set apart where that changes.</summary>
    public static Model Boxed(Model model, float tile)
    {
        var (corners, normals, uvs, faces, known) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>(), new Dictionary<(int, int), int>());
        for (int f = 0; f < model.Faces.Length; f += 3)
        {
            var facing = Vector3.Cross(model.Corners[model.Faces[f + 1]] - model.Corners[model.Faces[f]], model.Corners[model.Faces[f + 2]] - model.Corners[model.Faces[f]]);
            var size = Vector3.Abs(facing);
            int axis = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2, side = facing[axis] < 0 ? axis + 3 : axis;
            for (int k = 0; k < 3; k++)
            {
                int corner = model.Faces[f + k];
                if (!known.TryGetValue((corner, side), out int id))
                {
                    known[(corner, side)] = id = corners.Count;
                    var p = model.Corners[corner];
                    corners.Add(p);
                    normals.Add(model.Normals[corner]);
                    // Never mirrored: the highlights of the relief would be lit from the wrong side.
                    uvs.Add(side switch { 0 => new(p.Y, -p.Z), 3 => new(-p.Y, -p.Z), 1 => new Vector2(-p.X, -p.Z), 4 => new(p.X, -p.Z), 2 => new(p.X, -p.Y), _ => new(p.X, p.Y) } / tile);
                }
                faces.Add(id);
            }
        }
        return new(corners.ToArray(), normals.ToArray(), uvs.ToArray(), faces.ToArray());
    }
}
