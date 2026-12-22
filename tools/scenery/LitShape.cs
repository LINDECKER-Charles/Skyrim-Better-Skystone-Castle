using System.Numerics;
using nifly;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;

namespace CastleScenery;

/// <summary>One shape of a model with all that its look depends on: where its texture lies, how it is lit, the files it wears.</summary>
/// <param name="Number">The one that alternate textures go by, see <see cref="ShapeOrder"/>.</param>
/// <param name="Corners">Three per triangle, in the frame of the model.</param>
/// <param name="Normals">Of the corners, in the frame of the model. Null when the shape has none.</param>
/// <param name="Slots">Its textures, by their place in a texture set: paths under textures\, empty when there is none.</param>
sealed record LitShape(int Number, string Name, Vector3[] Corners, Vector2[] TextureAt, Vector3[] Normals, LitShape.Finish Look, string[] Slots)
{
    public const int Diffuse = 0, Normal = 1, Glow = 2, Cube = 4, Mask = 5;

    /// <summary>Its shader.</summary>
    /// <param name="IsEffect">Drawn without light: a glow, a flame, a beam, water, the sky.</param>
    /// <param name="Kind">Type of a lit shader: 1 reflects a cube map, 2 glows.</param>
    /// <param name="IsDecal">Drawn over what it lies on, never against it.</param>
    /// <param name="IsBlended">Seen through, wholly or in part.</param>
    /// <param name="IsBlack">Its vertex colours, that the texture is multiplied by, leave nothing of it.</param>
    public sealed record Finish(bool IsEffect = false, uint Kind = 0, bool IsDecal = false, bool IsDoubleSided = false, bool IsBlended = false, bool HasHoles = false,
        bool IsModelSpace = false, bool HasTangents = true, bool IsBlack = false);

    const uint ReflectingShader = 1, GlowingShader = 2;

    /// <summary>What a corner may lose of its colour before nothing is left of it.</summary>
    const float Black = 0.02f;

    /// <summary>The slots that its shader reads: without the file, the game draws purple, a flat wall or a chrome.</summary>
    public IEnumerable<int> Read => Look.IsEffect ? [Diffuse]
        : Look.Kind switch { ReflectingShader => [Diffuse, Normal, Cube], GlowingShader => [Diffuse, Normal, Glow], _ => [Diffuse, Normal] };

    public bool Uses(int slot) => Read.Contains(slot) || (slot == Mask && Look.Kind == ReflectingShader);

    /// <summary>The shape with the textures of a set instead of its own: every slot changes, those that the set leaves empty too.</summary>
    public LitShape Wearing(string[] slots) => this with { Slots = slots };

    /// <summary>The shapes of a model that show, without the particles.</summary>
    public static IReadOnlyList<LitShape> Of(byte[] model)
    {
        using var nif = new NifFile(new vectoruchar(model));
        var header = nif.GetHeader();
        var numbers = ShapeOrder.Places(nif).Select((block, number) => (block, number)).ToDictionary(p => p.block, p => p.number);
        return nif.GetShapes().Where(s => MeshReader.IsShown(nif, s)).Select(s => Read1(nif, header, s, numbers.GetValueOrDefault((int)header.GetBlockID(s), -1))).Where(s => s != null).ToList();
    }

    static LitShape Read1(NifFile nif, NiHeader header, NiShape shape, int number)
    {
        const uint OnModel = 1 << 12, Decal = 1u << 26, MovingDecal = 1u << 27, TwoSides = 1 << 4, Tinted = 1 << 5;
        const ushort Blended = 1, Tested = 0x200;
        using var triangles = new vectorTriangle();
        shape.GetTriangles(triangles);
        var points = nif.GetVertsForShape(shape);
        // Without a material, the game draws nothing.
        if (points == null || points.Count == 0 || triangles.Count == 0 || !shape.HasShaderProperty()) return null;

        var place = MeshReader.Place(nif, shape);
        var placed = points.Select(p => place.ApplyTransform(p)).Select(p => new Vector3(p.x, p.y, p.z)).ToArray();
        var order = triangles.SelectMany(t => new[] { (int)t.p1, t.p2, t.p3 }).ToArray();
        var uvs = nif.GetUvsForShape(shape);
        var normals = shape.HasNormals() ? nif.GetNormalsForShape(shape) : null;
        var turned = normals?.Select(n => place.ApplyTransformToDir(n)).Select(n => new Vector3(n.x, n.y, n.z)).ToArray();
        var alpha = nif.GetAlphaProperty(shape);
        // By block: the shader that the shape itself gives is not of its real type.
        var block = header.GetBlockById(shape.ShaderPropertyRef().index);
        var (lit, effect) = (block as BSLightingShaderProperty, block as BSEffectShaderProperty);
        // Water and sky have shaders of their own: only their place counts.
        var (first, second) = lit != null ? (lit.shaderFlags1, lit.shaderFlags2) : effect != null ? (effect.shaderFlags1, effect.shaderFlags2) : (0u, 0u);
        var scale = lit?.uvScale ?? effect?.uvScale ?? new nifly.Vector2(1, 1);
        var tints = (second & Tinted) != 0 ? MeshReader.Tints(nif, shape) : null;
        var look = new Finish(lit == null, lit?.GetShaderType() ?? 0, (first & (Decal | MovingDecal)) != 0, (second & TwoSides) != 0, alpha != null && (alpha.flags & Blended) != 0,
            alpha != null && (alpha.flags & Tested) != 0, (first & OnModel) != 0, shape.HasTangents(), tints is { Count: > 0 } && tints.All(t => MathF.Max(t.r, MathF.Max(t.g, t.b)) < Black));
        return new(number, shape.name?.get() ?? "", order.Select(i => placed[i]).ToArray(),
            order.Select(i => uvs != null && i < uvs.Count ? new Vector2(uvs[i].u * scale.u, uvs[i].v * scale.v) : default).ToArray(),
            turned != null && turned.Length == placed.Length ? order.Select(i => turned[i]).ToArray() : null, look,
            Enumerable.Range(0, 8).Select(slot => Path(lit == null ? (slot == 0 ? effect?.sourceTexture?.get() : null) : nif.GetTexturePathByIndex(shape, (uint)slot))).ToArray());
    }

    static string Path(string written)
    {
        string path = (written ?? "").Trim().Replace('/', '\\').ToLowerInvariant();
        if (path == "") return "";
        int start = path.IndexOf(@"textures\", StringComparison.Ordinal);
        return start < 0 ? @"textures\" + path : path[start..];
    }
}
