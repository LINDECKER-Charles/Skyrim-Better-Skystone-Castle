using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CastleContainers;
using CastleScenery;

namespace CastleTests;

/// <summary>A folder with recipes, a base game of a few textures, and sources made for the test.</summary>
sealed class MiniAssets : IDisposable
{
    readonly Dictionary<string, List<SourceFile>> listed = [];

    public string Folder { get; } = Directory.CreateTempSubdirectory("assets").FullName;
    public string Assets => Path.Combine(Folder, "assets");
    public string Data => Path.Combine(Folder, "built");
    public string Downloads => Path.Combine(Folder, "sources");
    public GameFiles Game { get; }

    public MiniAssets()
    {
        Directory.CreateDirectory(Path.Combine(Assets, "materials"));
        foreach (string texture in new[] { "stone.dds", "stone_n.dds", "plain.dds", "shiny_e.dds" }) Write(Path.Combine("game", "textures", texture), Encoding.ASCII.GetBytes(texture));
        Game = new([], Path.Combine(Folder, "game"));
    }

    public void Dispose() => Directory.Delete(Folder, true);

    public Library Library() => new(Assets, Data, Manifest, Game);

    public Sources Manifest => new(listed.ToDictionary(s => s.Key, s => Sample with { Files = s.Value }), Downloads);

    public static readonly Source Sample = new("Work", "Someone", "https://example.org/work", "CC0-1.0", "Work by Someone", [new("a.png", new string('0', 64))], Manual: "a test");

    public string Material(string name, string json) => Write(Path.Combine("assets", "materials", name + ".json"), Encoding.UTF8.GetBytes(json));

    /// <param name="path">"source/file": the file is written, and its source knows it.</param>
    public string Add(string path, byte[] bytes)
    {
        var parts = path.Split('/', 2);
        Know(path);
        return Write(Path.Combine("sources", parts[0], parts[1]), bytes);
    }

    public string Add(string path, string text) => Add(path, Encoding.UTF8.GetBytes(text));

    /// <summary>The source lists the file, that nobody has downloaded.</summary>
    public void Know(string path)
    {
        var parts = path.Split('/', 2);
        if (!listed.TryGetValue(parts[0], out var files)) listed[parts[0]] = files = [];
        if (files.All(f => f.Path != parts[1])) files.Add(new(parts[1], new string('0', 64)));
    }

    public string Picture(string path, int width, int height, Func<int, int, Color> at) => Add(path, Png(width, height, at));

    public static byte[] Png(int width, int height, Func<int, int, Color> at) => Encoded(new PngBitmapEncoder(), width, height, at);

    public static byte[] Jpeg(int width, int height, Color colour) => Encoded(new JpegBitmapEncoder { QualityLevel = 100 }, width, height, (_, _) => colour);

    static byte[] Encoded(BitmapEncoder encoder, int width, int height, Func<int, int, Color> at)
    {
        var bytes = Enumerable.Range(0, width * height).SelectMany(i => at(i % width, i / width) is var c ? new[] { c.B, c.G, c.R, c.A } : null).ToArray();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, bytes, 4 * width)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    /// <summary>A glTF of one node, one shape and one material, with its numbers inside.</summary>
    /// <param name="node">More fields of the node, each with a comma before it.</param>
    /// <param name="material">Fields of the material.</param>
    /// <param name="more">More fields of the file, each with a comma before it.</param>
    public static string Gltf(Model model, string node = "", string material = "\"name\": \"skin\"", string more = "")
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        foreach (var p in model.Corners.Concat(model.Normals)) { writer.Write(p.X); writer.Write(p.Y); writer.Write(p.Z); }
        foreach (var t in model.TextureAt) { writer.Write(t.X); writer.Write(t.Y); }
        foreach (int i in model.Faces) writer.Write(i);
        int n = model.Corners.Length;
        return $$"""
            { "asset": { "version": "2.0" }, "scenes": [{ "nodes": [0] }], "nodes": [{ "name": "thing", "mesh": 0{{node}} }],
              "meshes": [{ "primitives": [{ "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 3, "material": 0 }] }], "materials": [{ {{material}} }],
              "accessors": [{ "bufferView": 0, "componentType": 5126, "count": {{n}}, "type": "VEC3" }, { "bufferView": 1, "componentType": 5126, "count": {{n}}, "type": "VEC3" },
                { "bufferView": 2, "componentType": 5126, "count": {{n}}, "type": "VEC2" }, { "bufferView": 3, "componentType": 5125, "count": {{model.Faces.Length}}, "type": "SCALAR" }],
              "bufferViews": [{ "buffer": 0, "byteLength": {{12 * n}} }, { "buffer": 0, "byteOffset": {{12 * n}}, "byteLength": {{12 * n}} },
                { "buffer": 0, "byteOffset": {{24 * n}}, "byteLength": {{8 * n}} }, { "buffer": 0, "byteOffset": {{32 * n}}, "byteLength": {{4 * model.Faces.Length}} }],
              "buffers": [{ "byteLength": {{stream.Length}}, "uri": "data:application/octet-stream;base64,{{Convert.ToBase64String(stream.ToArray())}}" }]{{more}} }
            """;
    }

    /// <summary>A box with its own normals, whose six sides share out the texture: three across, two down.</summary>
    public static Model Box(Vector3 low, Vector3 high)
    {
        var (corners, normals, uvs) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>());
        var solid = Solid.Box(low, high).ToList();
        for (int i = 0; i < solid.Count; i += 3)
        {
            var out_ = Vector3.Normalize(Vector3.Cross(solid[i + 1] - solid[i], solid[i + 2] - solid[i]));
            int axis = MathF.Abs(out_.X) > 0.5f ? 0 : MathF.Abs(out_.Y) > 0.5f ? 1 : 2;
            var cell = new Vector2(axis, out_[axis] > 0 ? 0 : 1);
            for (int k = 0; k < 3; k++)
            {
                var share = (solid[i + k] - low) / (high - low);
                corners.Add(solid[i + k]);
                normals.Add(out_);
                uvs.Add((cell + new Vector2(0.1f) + 0.8f * new Vector2(share[(axis + 1) % 3], share[(axis + 2) % 3])) / new Vector2(3, 2));
            }
        }
        return new(corners.ToArray(), normals.ToArray(), uvs.ToArray(), Enumerable.Range(0, corners.Count).ToArray());
    }

    /// <summary>A square of cells in the plane z = 0, facing +z, lifted by <paramref name="height"/>.</summary>
    public static Model Grid(int cells, Func<float, float, float> height)
    {
        var corners = new List<Vector3>();
        var faces = new List<int>();
        for (int y = 0; y <= cells; y++)
            for (int x = 0; x <= cells; x++) corners.Add(new(x, y, height(x, y)));
        for (int y = 0; y < cells; y++)
            for (int x = 0; x < cells; x++)
            {
                int at = y * (cells + 1) + x;
                faces.AddRange([at, at + 1, at + cells + 2, at, at + cells + 2, at + cells + 1]);
            }
        return new(corners.ToArray(), Model.Smooth(corners.ToArray(), faces.ToArray()), corners.Select(p => new Vector2(p.X, cells - p.Y) / cells).ToArray(), faces.ToArray());
    }

    public static string Obj(Model model)
    {
        var text = new StringBuilder("o thing\nusemtl skin\n");
        string N(float v) => v.ToString(CultureInfo.InvariantCulture);
        foreach (var p in model.Corners) text.Append($"v {N(p.X)} {N(p.Y)} {N(p.Z)}\n");
        foreach (var t in model.TextureAt) text.Append($"vt {N(t.X)} {N(1 - t.Y)}\n");
        foreach (var n in model.Normals) text.Append($"vn {N(n.X)} {N(n.Y)} {N(n.Z)}\n");
        for (int i = 0; i < model.Faces.Length; i += 3) text.Append("f " + string.Join(' ', model.Faces.Skip(i).Take(3).Select(f => $"{f + 1}/{f + 1}/{f + 1}")) + "\n");
        return text.ToString();
    }

    string Write(string path, byte[] bytes)
    {
        string file = Path.Combine(Folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllBytes(file, bytes);
        return file;
    }
}
