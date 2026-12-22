using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;

namespace CastleContainers;

/// <summary>Reads a glTF 2.0 file, .gltf or .glb: its nodes, triangles, materials and pictures. No skin, no animation, no compression.</summary>
sealed class GltfReader
{
    /// Nodes one in another: beyond this, the file holds a loop.
    const int Deepest = 64;
    const uint Binary = 0x46546C67;
    readonly string folder;
    readonly JsonElement root;
    readonly ReadOnlyMemory<byte>[] buffers;
    readonly List<ModelPart> pieces = [];
    readonly Dictionary<int, OwnMaterial> materials = [];

    public GltfReader(string file)
    {
        folder = Path.GetDirectoryName(Path.GetFullPath(file));
        var bytes = File.ReadAllBytes(file);
        ReadOnlyMemory<byte> json = bytes, inside = default;
        if (bytes.Length > 20 && BinaryPrimitives.ReadUInt32LittleEndian(bytes) == Binary)
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12));
            json = bytes.AsMemory(20, length);
            if (bytes.Length > 28 + length) inside = bytes.AsMemory(28 + length);
        }
        root = JsonDocument.Parse(json).RootElement;
        if (root.TryGetProperty("extensionsRequired", out var required) && required.GetArrayLength() > 0)
            throw new InvalidOperationException($"it needs {required}: export it again without compression");
        if (root.TryGetProperty("extensionsUsed", out var used) && used.EnumerateArray().Any(e => e.GetString() == "KHR_texture_transform"))
            throw new InvalidOperationException("it moves its textures (KHR_texture_transform), which is not read");
        buffers = root.GetProperty("buffers").EnumerateArray().Select(b => b.TryGetProperty("uri", out var uri) ? Linked(uri.GetString()) : inside).ToArray();
    }

    public IReadOnlyList<ModelPart> Read()
    {
        foreach (var node in root.GetProperty("scenes")[Int(root, "scene", 0)].GetProperty("nodes").EnumerateArray()) Visit(node.GetInt32(), Matrix4x4.Identity, "", 0);
        return pieces;
    }

    void Visit(int id, Matrix4x4 above, string holder, int depth)
    {
        if (depth > Deepest) throw new InvalidOperationException("its nodes hold each other");
        var node = root.GetProperty("nodes")[id];
        var place = Local(node) * above;
        string name = holder + (holder == "" ? "" : "/") + (node.TryGetProperty("name", out var own) ? own.GetString() : "");
        if (node.TryGetProperty("mesh", out var mesh))
            foreach (var primitive in root.GetProperty("meshes")[mesh.GetInt32()].GetProperty("primitives").EnumerateArray())
                if (Int(primitive, "mode", 4) == 4) pieces.Add(new(name, Material(Int(primitive, "material", -1)), Triangles(primitive, place)));
        if (node.TryGetProperty("children", out var children)) foreach (var child in children.EnumerateArray()) Visit(child.GetInt32(), place, name, depth + 1);
    }

    Model Triangles(JsonElement primitive, Matrix4x4 place)
    {
        var attributes = primitive.GetProperty("attributes");
        float[] Attribute(string name, int width) => !attributes.TryGetProperty(name, out var id) ? null
            : Numbers(id.GetInt32(), out int found) is var numbers && found == width ? numbers : throw new InvalidOperationException($"{name} does not have {width} numbers for each corner");
        static Vector3[] Triples(float[] n) => Enumerable.Range(0, n.Length / 3).Select(i => new Vector3(n[3 * i], n[3 * i + 1], n[3 * i + 2])).ToArray();
        var corners = Triples(Attribute("POSITION", 3) ?? throw new InvalidOperationException("a shape has no corners"));
        var normals = Attribute("NORMAL", 3) is { } known ? Triples(known) : new Vector3[corners.Length];
        var uvs = Attribute("TEXCOORD_0", 2) is { } t ? Enumerable.Range(0, t.Length / 2).Select(i => new Vector2(t[2 * i], t[2 * i + 1])).ToArray() : new Vector2[corners.Length];
        var faces = primitive.TryGetProperty("indices", out var indices) ? Indices(indices.GetInt32()) : Enumerable.Range(0, corners.Length).ToArray();
        var model = Model.Checked(corners, normals, uvs, faces).Placed(place);
        if (place.GetDeterminant() < 0) for (int i = 0; i < faces.Length; i += 3) (faces[i], faces[i + 1]) = (faces[i + 1], faces[i]); // A mirror turns the triangles inside out.
        return model;
    }

    OwnMaterial Material(int id)
    {
        if (id < 0) return OwnMaterial.None;
        if (materials.TryGetValue(id, out var known)) return known;
        var material = root.GetProperty("materials")[id];
        var pbr = material.TryGetProperty("pbrMetallicRoughness", out var given) ? given : default;
        string alpha = material.TryGetProperty("alphaMode", out var mode) ? mode.GetString() : "OPAQUE";
        var (colour, glow) = (Floats(pbr, "baseColorFactor") ?? [1, 1, 1, 1], Floats(material, "emissiveFactor") ?? [0, 0, 0]);
        return materials[id] = new(material.TryGetProperty("name", out var name) ? name.GetString() : "", map => Picture(material, pbr, map),
            new(colour[0], colour[1], colour[2]), Float(pbr, "metallicFactor", 1), Float(pbr, "roughnessFactor", 1), new(glow[0], glow[1], glow[2]),
            alpha == "BLEND", alpha == "MASK" ? Float(material, "alphaCutoff", 0.5f) : null);
    }

    byte[] Picture(JsonElement material, JsonElement pbr, string map)
    {
        var (holder, name) = map switch
        {
            "colour" => (pbr, "baseColorTexture"), "metalRough" => (pbr, "metallicRoughnessTexture"),
            "normal" => (material, "normalTexture"), "occlusion" => (material, "occlusionTexture"), "glow" => (material, "emissiveTexture"),
            _ => throw new ArgumentOutOfRangeException(nameof(map), map, null),
        };
        if (holder.ValueKind != JsonValueKind.Object || !holder.TryGetProperty(name, out var used)) return null;
        if (Int(used, "texCoord", 0) != 0) throw new InvalidOperationException($"{name} has places of its own on the texture, which are not read");
        var image = root.GetProperty("images")[root.GetProperty("textures")[used.GetProperty("index").GetInt32()].GetProperty("source").GetInt32()];
        return (image.TryGetProperty("bufferView", out var view) ? View(view.GetInt32(), out _) : Linked(image.GetProperty("uri").GetString())).ToArray();
    }

    /// A file may only name files next to it: it comes from the web.
    ReadOnlyMemory<byte> Linked(string uri)
    {
        if (uri.StartsWith("data:")) return Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]);
        string path = Path.GetFullPath(Path.Combine(folder, Uri.UnescapeDataString(uri)));
        return path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? File.ReadAllBytes(path) : throw new InvalidOperationException($"it names {uri}, outside its folder");
    }

    ReadOnlyMemory<byte> View(int id, out int stride)
    {
        var view = root.GetProperty("bufferViews")[id];
        stride = Int(view, "byteStride", 0);
        return buffers[view.GetProperty("buffer").GetInt32()].Slice(Int(view, "byteOffset", 0), view.GetProperty("byteLength").GetInt32());
    }

    /// The bytes of an accessor, once its size is known to fit: a wrong count must not take all the memory.
    ReadOnlyMemory<byte> Data(JsonElement accessor, int each, out int stride)
    {
        if (accessor.TryGetProperty("sparse", out _)) throw new InvalidOperationException("it has sparse accessors, which are not read");
        var data = View(accessor.GetProperty("bufferView").GetInt32(), out stride)[Int(accessor, "byteOffset", 0)..];
        if (stride == 0) stride = each;
        int count = accessor.GetProperty("count").GetInt32();
        if (count <= 0 || stride < 0 || (count - 1L) * stride + each > data.Length) throw new InvalidOperationException("an accessor goes past the end of its buffer");
        return data;
    }

    float[] Numbers(int id, out int width)
    {
        var accessor = root.GetProperty("accessors")[id];
        width = accessor.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, var other => throw new InvalidOperationException($"{other} is not read") };
        int kind = accessor.GetProperty("componentType").GetInt32(), size = kind switch { 5120 or 5121 => 1, 5122 or 5123 => 2, 5125 or 5126 => 4, _ => throw new InvalidOperationException($"numbers of type {kind} are not read") };
        bool shares = accessor.TryGetProperty("normalized", out var n) && n.GetBoolean();
        var data = Data(accessor, size * width, out int stride).Span;
        var numbers = new float[accessor.GetProperty("count").GetInt32() * width];
        for (int i = 0; i < numbers.Length; i++)
        {
            var at = data[(i / width * stride + i % width * size)..];
            numbers[i] = kind switch
            {
                5120 => (sbyte)at[0] / (shares ? 127f : 1), 5121 => at[0] / (shares ? 255f : 1),
                5122 => BinaryPrimitives.ReadInt16LittleEndian(at) / (shares ? 32767f : 1), 5123 => BinaryPrimitives.ReadUInt16LittleEndian(at) / (shares ? 65535f : 1),
                5125 => BinaryPrimitives.ReadUInt32LittleEndian(at), _ => BinaryPrimitives.ReadSingleLittleEndian(at),
            };
        }
        return numbers;
    }

    /// Numbers of 32 bits do not fit in a float beyond 16 million.
    int[] Indices(int id)
    {
        var accessor = root.GetProperty("accessors")[id];
        if (accessor.GetProperty("componentType").GetInt32() != 5125) return Numbers(id, out _).Select(n => (int)n).ToArray();
        var data = Data(accessor, 4, out int stride);
        return Enumerable.Range(0, accessor.GetProperty("count").GetInt32()).Select(i => BinaryPrimitives.ReadInt32LittleEndian(data.Span[(i * stride)..])).ToArray();
    }

    static int Int(JsonElement element, string name, int otherwise) => element.TryGetProperty(name, out var value) ? value.GetInt32() : otherwise;

    static float Float(JsonElement element, string name, float otherwise) => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value.GetSingle() : otherwise;

    static float[] Floats(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value.EnumerateArray().Select(v => v.GetSingle()).ToArray() : null;

    static Matrix4x4 Local(JsonElement node)
    {
        if (Floats(node, "matrix") is { } m) return new(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
        var place = Matrix4x4.Identity;
        if (Floats(node, "scale") is { } s) place *= Matrix4x4.CreateScale(s[0], s[1], s[2]);
        if (Floats(node, "rotation") is { } r) place *= Matrix4x4.CreateFromQuaternion(new(r[0], r[1], r[2], r[3]));
        if (Floats(node, "translation") is { } t) place *= Matrix4x4.CreateTranslation(t[0], t[1], t[2]);
        return place;
    }
}
