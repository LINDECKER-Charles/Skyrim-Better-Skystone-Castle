using System.Numerics;
using nifly;

namespace CastleScenery;

/// <summary>Reads the models of the game.</summary>
sealed class MeshReader
{
    const uint Hidden = 1;
    const uint Swaying = 1 << 29;
    const ushort Blended = 1, Tested = 0x200;
    readonly GameFiles files;
    readonly Dictionary<string, Mesh> known = new();

    public MeshReader(GameFiles files) => this.files = files;

    /// <summary>Models already read, by their path as <see cref="GameFiles.ModelPath"/> writes it: made-up rooms. Any other is missing.</summary>
    public MeshReader(IReadOnlyDictionary<string, Mesh> models) : this(new GameFiles([])) => known = new(models);

    /// <returns>An empty mesh when the file is missing or shows nothing.</returns>
    public Mesh this[string path]
    {
        get
        {
            if (!known.TryGetValue(path, out var mesh)) known[path] = mesh = files.Read(path) is { } bytes ? Read(bytes) : Mesh.Empty;
            return mesh;
        }
    }

    public static Mesh Read(byte[] bytes)
    {
        using var nif = new NifFile(new vectoruchar(bytes));
        var blocks = new NifBlocks(bytes);
        var cloth = new ClothReader(blocks);
        var parts = nif.GetShapes().Where(s => IsShown(nif, s)).Select(s => ReadPart(nif, s, cloth)).Where(p => p != null).ToList();
        var (collision, layers) = CollisionReader.Read(blocks, nif);
        return new(parts, collision, layers);
    }

    /// <summary>Place of an object in the frame of the model.</summary>
    public static MatTransform Place(NifFile nif, NiAVObject item)
    {
        var place = item.GetTransformToParent();
        for (var node = nif.GetParentNode(item); node != null; node = nif.GetParentNode(node))
            if (nif.GetParentNode(node) != null) place = node.GetTransformToParent().ComposeTransforms(place);
        return place;
    }

    /// <summary>Whether the game draws a shape: neither hidden nor for the Creation Kit alone, and with a material. A few models of the game keep a hull without
    /// one, such as the dragon bones of Dragonborn: nothing shows of it.</summary>
    public static bool IsShown(NifFile nif, NiShape shape)
    {
        if (!shape.HasShaderProperty()) return false;
        for (NiAVObject item = shape; item != null; item = nif.GetParentNode(item))
            if ((item.flags & Hidden) != 0 || item.name?.get()?.StartsWith("EditorMarker", StringComparison.OrdinalIgnoreCase) == true) return false;
        return true;
    }

    static MeshPart ReadPart(NifFile nif, NiShape shape, ClothReader cloth)
    {
        var triangles = new vectorTriangle();
        shape.GetTriangles(triangles);
        var points = nif.GetVertsForShape(shape);
        if (points == null || points.Count == 0 || triangles.Count == 0) return null;

        var place = Place(nif, shape);
        // The bones of a cloth say where it hangs. A shape whose bones never move, a suit or a pelt, is drawn as the file keeps it.
        var poses = cloth.Poses((int)nif.GetHeader().GetBlockID(shape));
        if (poses != null && poses[0].Length != points.Count) throw new InvalidOperationException($"{shape.name?.get()}: its cloth has {poses[0].Length} points, and its shape {points.Count}");
        var placed = poses?[0] ?? points.Select(p => place.ApplyTransform(p)).Select(p => new System.Numerics.Vector3(p.x, p.y, p.z)).ToArray();
        var uvs = nif.GetUvsForShape(shape);
        var order = triangles.SelectMany(t => new[] { (int)t.p1, t.p2, t.p3 }).ToArray();
        var tints = Tints(nif, shape);
        var alpha = nif.GetAlphaProperty(shape);
        return new(shape.name?.get() ?? "", order.Select(i => placed[i]).ToArray(),
            order.Select(i => uvs != null && i < uvs.Count ? new System.Numerics.Vector2(uvs[i].u, uvs[i].v) : default).ToArray(),
            order.Select(i => tints != null && i < tints.Count ? new System.Numerics.Vector3(tints[i].r, tints[i].g, tints[i].b) : System.Numerics.Vector3.One).ToArray(),
            TexturePath(nif.GetTexturePathByIndex(shape, 0)), alpha != null && (alpha.flags & Tested) != 0, IsGlow(alpha), IsLeaf(nif, shape),
            poses?.Select(p => order.Select(i => p[i]).ToArray()).ToList());
    }

    /// <summary>Colours of the points of a shape. Null when it has none.</summary>
    public static vectorColor4 Tints(NifFile nif, NiShape shape)
    {
        if (!shape.HasVertexColors()) return null;
        var header = nif.GetHeader();
        // By block and not by name: several shapes of a model can share one.
        return header.GetBlockById(header.GetBlockID(shape)) is BSTriShape plain ? plain.UpdateRawColors() : nif.GetColorsForShape(shape.name.get());
    }

    /// Added to the picture instead of covering it: destination blend factor "one".
    static bool IsGlow(NiAlphaProperty alpha) => alpha != null && (alpha.flags & Blended) != 0 && ((alpha.flags >> 5) & 15) == 0;

    static bool IsLeaf(NifFile nif, NiShape shape) => nif.GetHeader().GetBlockById(shape.ShaderPropertyRef().index) is BSLightingShaderProperty lit && (lit.shaderFlags2 & Swaying) != 0;

    static string TexturePath(string written)
    {
        if (string.IsNullOrEmpty(written)) return "";
        string path = written.Replace('/', '\\').ToLowerInvariant();
        int start = path.IndexOf(@"textures\", StringComparison.Ordinal);
        return start < 0 ? @"textures\" + path : path[start..];
    }
}
