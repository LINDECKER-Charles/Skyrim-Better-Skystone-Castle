using System.IO;
using System.Numerics;
using System.Text;
using CastleContainers;
using CastleScenery;

namespace CastleTests;

/// <summary>Reads, places, reduces and wraps models from elsewhere: what is wrong in a file is refused with its name.</summary>
public sealed class ModelTests : IDisposable
{
    readonly MiniAssets mini = new();

    public void Dispose() => mini.Dispose();

    static readonly Model Crate = MiniAssets.Box(new(-1, 0, -0.5f), new(1, 3, 0.5f));

    static void AssertNear(Vector3 expected, Vector3 found, float gap = 0.01f) => Assert.True(Vector3.Distance(expected, found) < gap, $"expected {expected}, found {found}");

    ModelFile Read(string name, string text) => ModelFile.Read(mini.Add("Work/" + name, text));

    static Import Of(float? height = null, float[] at = null, float[] turn = null, int triangles = 10000) => new("Work/a.gltf", "Stone", "table", Height: height, At: at, Turn: turn, Triangles: triangles);

    [Fact]
    public void The_front_of_a_model_turns_to_the_front_of_the_game()
    {
        // A mark on the front (+z), to the right of who looks at the model (+x), near the top (+y).
        var mark = new Model([new(2, 5, 1), new(3, 5, 1), new(3, 6, 1)], [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ], new Vector2[3], [0, 1, 2]);
        var turned = mark.Placed(ModelFile.YUp);
        AssertNear(new(2, -1, 5), turned.Corners[0]);
        AssertNear(-Vector3.UnitY, turned.Normals[0]);
        AssertNear(-Vector3.UnitY, Vector3.Normalize(Vector3.Cross(turned.Corners[1] - turned.Corners[0], turned.Corners[2] - turned.Corners[0])));
    }

    [Fact]
    public void An_import_stands_where_it_is_put_at_the_height_asked()
    {
        var (low, high) = Solid.Bounds(Of(height: 90, at: [10, 20, 30]).Place(Crate).Corners);
        AssertNear(new(-20, 5, 30), low); // 2 wide, 3 high and 1 deep, 30 times as large
        AssertNear(new(40, 35, 120), high);
        (low, high) = Solid.Bounds(Of(height: 90, turn: [0, 0, 90]).Place(Crate).Corners);
        AssertNear(new(30, 60, 90), high - low);
    }

    [Fact]
    public void An_import_keeps_its_size_in_metres_when_nothing_is_asked() =>
        Assert.Equal(3 * 69.99125f, Solid.Bounds(Of().Place(Crate).Corners).High.Z, 2);

    [Fact]
    public void A_gltf_reads_the_same_as_text_and_as_binary()
    {
        string text = MiniAssets.Gltf(Crate);
        var bytes = Encoding.UTF8.GetBytes(text.PadRight((text.Length + 3) / 4 * 4));
        using var stream = new MemoryStream();
        using (var glb = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            glb.Write("glTF"u8);
            glb.Write(2);
            glb.Write(20 + bytes.Length);
            glb.Write(bytes.Length);
            glb.Write("JSON"u8);
            glb.Write(bytes);
        }
        var one = Assert.Single(Read("a.gltf", text).Pieces);
        var other = Assert.Single(ModelFile.Read(mini.Add("Work/a.glb", stream.ToArray())).Pieces);
        Assert.Equal(("thing", "skin"), (one.Node, one.Material.Name));
        Assert.Equal(Crate.Corners, one.Model.Corners);
        Assert.Equal(Crate.TextureAt, one.Model.TextureAt);
        Assert.Equal(one.Model.Corners, other.Model.Corners);
        Assert.Equal(one.Model.Faces, other.Model.Faces);
    }

    [Fact]
    public void An_obj_reads_the_same_as_a_gltf()
    {
        var found = Assert.Single(Read("a.obj", MiniAssets.Obj(Crate)).Pieces);
        Assert.Equal(("thing", "skin"), (found.Node, found.Material.Name));
        Assert.Equal(Crate.Solid(), found.Model.Solid());
        for (int i = 0; i < Crate.Faces.Length; i++)
            Assert.True(Vector2.Distance(Crate.TextureAt[Crate.Faces[i]], found.Model.TextureAt[found.Model.Faces[i]]) < 1e-5f);
    }

    [Fact]
    public void Nodes_place_their_model_and_a_mirror_does_not_turn_it_inside_out()
    {
        var moved = Read("a.gltf", MiniAssets.Gltf(Crate, node: """, "translation": [5, 0, 0], "scale": [-1, 1, 1]""")).Pieces[0].Model;
        AssertNear(new(4, 0, -0.5f), Solid.Bounds(moved.Corners).Low);
        for (int i = 0; i < moved.Faces.Length; i += 3)
        {
            var (a, b, c) = (moved.Corners[moved.Faces[i]], moved.Corners[moved.Faces[i + 1]], moved.Corners[moved.Faces[i + 2]]);
            Assert.True(Vector3.Dot(Vector3.Cross(b - a, c - a), moved.Normals[moved.Faces[i]]) > 0);
            Assert.True(Vector3.Dot(a - new Vector3(5, 1.5f, 0), moved.Normals[moved.Faces[i]]) > 0);
        }
    }

    [Fact]
    public void The_material_of_a_gltf_says_its_colours_its_holes_and_its_glass()
    {
        OwnMaterial Of(string json) => Read("a.gltf", MiniAssets.Gltf(Crate, material: json)).Pieces[0].Material;
        var brass = Of(""" "name": "brass", "pbrMetallicRoughness": { "baseColorFactor": [1, 0.5, 0.25, 1], "roughnessFactor": 0.3 }, "emissiveFactor": [0, 1, 0] """);
        Assert.Equal((new Vector3(1, 0.5f, 0.25f), 1f, 0.3f, Vector3.UnitY, false, null), (brass.Colour, brass.Metal, brass.Rough, brass.Glow, brass.SeeThrough, brass.Cutout));
        Assert.True(Of(""" "alphaMode": "BLEND" """).SeeThrough);
        Assert.Equal(0.25f, Of(""" "alphaMode": "MASK", "alphaCutoff": 0.25 """).Cutout);
    }

    public static TheoryData<string> Faults => new(Faulty.Keys);

    static readonly Dictionary<string, Func<(string Name, string Text)>> Faulty = new()
    {
        ["a format that is not read"] = () => ("a.fbx", "FBX"),
        ["not a gltf"] = () => ("a.gltf", "hello"),
        ["an empty gltf"] = () => ("a.gltf", "{}"),
        ["a gltf that needs a compression"] = () => ("a.gltf", MiniAssets.Gltf(Crate, more: """, "extensionsRequired": ["KHR_draco_mesh_compression"]""")),
        ["textures that move"] = () => ("a.gltf", MiniAssets.Gltf(Crate, more: """, "extensionsUsed": ["KHR_texture_transform"]""")),
        ["nodes that hold each other"] = () => ("a.gltf", MiniAssets.Gltf(Crate, node: """, "children": [0]""")),
        ["a scale of zero"] = () => ("a.gltf", MiniAssets.Gltf(Crate, node: """, "scale": [1, 0, 1]""")),
        ["more corners than the buffer has"] = () => ("a.gltf", MiniAssets.Gltf(Crate).Replace("\"count\": 36", "\"count\": 2000000000")),
        ["fewer than no corner"] = () => ("a.gltf", MiniAssets.Gltf(Crate).Replace("\"count\": 36", "\"count\": -1")),
        ["a buffer out of its folder"] = () => ("a.gltf", MiniAssets.Gltf(Crate).Replace("data:application/octet-stream;base64,", "../../secret.bin?")),
        ["a buffer that is not there"] = () => ("a.gltf", MiniAssets.Gltf(Crate).Replace("data:application/octet-stream;base64,", "none")),
        ["a triangle of a corner that is not there"] = () => ("a.gltf", MiniAssets.Gltf(Crate with { Faces = [0, 1, 99] })),
        ["a corner that is nowhere"] = () => ("a.gltf", MiniAssets.Gltf(Crate with { Corners = Crate.Corners.Select((p, i) => i == 0 ? new(float.NaN) : p).ToArray() })),
        ["an empty obj"] = () => ("a.obj", "# nothing\n"),
        ["an obj with a corner that is not there"] = () => ("a.obj", "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 7\n"),
        ["an obj with words for numbers"] = () => ("a.obj", "v a b c\n"),
        ["an obj with half a corner"] = () => ("a.obj", "v 1 2\n"),
    };

    [Theory, MemberData(nameof(Faults))]
    public void A_faulty_model_is_refused_by_its_name(string fault)
    {
        var (name, text) = Faulty[fault]();
        Assert.StartsWith(name + " cannot be read", Assert.Throws<InvalidOperationException>(() => Read(name, text)).Message);
    }

    [Fact]
    public void Parts_are_taken_and_left_out_by_the_start_of_their_names()
    {
        var kit = new ModelFile([new("kit/pipe_01", OwnMaterial.Named("metal"), Crate), new("kit/pipe_02", OwnMaterial.Named("Glass"), Crate), new("kit/valve", OwnMaterial.Named("metal"), Crate)]);
        Assert.Equal(["kit/pipe_01", "kit/pipe_02"], kit.Taken(["Pipe"], null).Pieces.Select(p => p.Node));
        Assert.Equal(["kit/pipe_01", "kit/valve"], kit.Taken(null, ["glass"]).Pieces.Select(p => p.Node));
        Assert.Equal(["kit/pipe_01"], kit.Taken(["pipe"], ["pipe_02"]).Pieces.Select(p => p.Node));
        Assert.Throws<InvalidOperationException>(() => kit.Taken(["lamp"], null));
        Assert.Throws<InvalidOperationException>(() => kit.Taken(null, ["lamp"]));
        Assert.Throws<InvalidOperationException>(() => kit.Taken(null, ["kit"]));
    }

    [Fact]
    public void A_reduced_model_keeps_its_shape_its_edges_and_the_seams_of_its_texture()
    {
        var full = MiniAssets.Grid(60, (x, y) => 4 * MathF.Sin(x / 9) * MathF.Cos(y / 9));
        var reduced = Decimator.Reduce(full, 800);
        Assert.InRange(reduced.Triangles, 1, 800);
        Assert.Equal(Solid.Bounds(full.Corners).Low.X, Solid.Bounds(reduced.Corners).Low.X);
        Assert.Equal(60, Solid.Bounds(reduced.Corners).High.Y);
        Assert.All(reduced.Corners, p => Assert.True(MathF.Abs(p.Z - 4 * MathF.Sin(p.X / 9) * MathF.Cos(p.Y / 9)) < 1e-3f)); // corners are kept, never moved
        Assert.All(Enumerable.Range(0, reduced.Corners.Length), i => Assert.True(Vector2.Distance(reduced.TextureAt[i], new(reduced.Corners[i].X / 60, 1 - reduced.Corners[i].Y / 60)) < 1e-4f));
        // The middle of each triangle is still near the surface.
        for (int i = 0; i < reduced.Faces.Length; i += 3)
        {
            var middle = (reduced.Corners[reduced.Faces[i]] + reduced.Corners[reduced.Faces[i + 1]] + reduced.Corners[reduced.Faces[i + 2]]) / 3;
            Assert.True(MathF.Abs(middle.Z - 4 * MathF.Sin(middle.X / 9) * MathF.Cos(middle.Y / 9)) < 0.5f);
        }
    }

    [Fact]
    public void A_small_model_is_left_alone() => Assert.Same(Crate, Decimator.Reduce(Crate, 12));

    [Fact]
    public void A_large_model_is_cut_into_pieces_that_a_shape_can_number()
    {
        var large = MiniAssets.Grid(200, (_, _) => 0); // 80,000 triangles
        var pieces = large.Pieces(65535).ToList();
        Assert.True(pieces.Count > 1);
        Assert.All(pieces, p => Assert.True(p.Corners.Length <= 65535 && p.Triangles <= 65535));
        Assert.Equal(large.Solid(), pieces.SelectMany(p => p.Solid()));
    }

    [Fact]
    public void Hulls_cover_the_model_and_leave_its_hollow_free()
    {
        // Two pillars and what they hold.
        var arch = new[] { MiniAssets.Box(new(0, 0, 0), new(10, 10, 60)), MiniAssets.Box(new(50, 0, 0), new(60, 10, 60)), MiniAssets.Box(new(0, 0, 60), new(60, 10, 70)) }.SelectMany(b => b.Solid()).ToList();
        static bool Inside(List<Vector3> hull, Vector3 p, float gap) => Hulls.Sides(hull).All(n => Vector3.Dot(n, p) <= hull.Max(c => Vector3.Dot(n, c)) + gap);
        var one = Assert.Single(Hulls.Cover(arch, 1));
        Assert.True(Inside(one, new(30, 5, 30), 0));
        var several = Hulls.Cover(arch, 6);
        Assert.InRange(several.Count, 3, 6);
        Assert.All(arch, p => Assert.Contains(several, h => Inside(h, p, 0.5f)));
        Assert.DoesNotContain(several, h => Inside(h, new(30, 5, 20), 0));
    }

    [Fact]
    public void A_hull_has_one_side_per_plane_facing_outwards()
    {
        var sides = Hulls.Sides(Hulls.Cover(Crate.Solid().ToList(), 1)[0]);
        Assert.Equal(6, sides.Count);
        Assert.All(new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ }, n => Assert.Contains(sides, s => Vector3.Dot(s, n) > 0.999f));
    }

    [Fact]
    public void A_repeated_texture_stands_upright_and_is_never_mirrored()
    {
        var boxed = Import.Boxed(Crate, 2);
        for (int i = 0; i < boxed.Faces.Length; i += 3)
        {
            var (a, b, c) = (boxed.Faces[i], boxed.Faces[i + 1], boxed.Faces[i + 2]);
            var (ab, ac) = (boxed.TextureAt[b] - boxed.TextureAt[a], boxed.TextureAt[c] - boxed.TextureAt[a]);
            Assert.True(ab.X * ac.Y - ab.Y * ac.X < 0, "mirrored"); // counterclockwise on the model, whose texture counts down
            Assert.Equal(Vector3.Distance(boxed.Corners[a], boxed.Corners[b]) / 2, ab.Length(), 3);
            if (MathF.Abs(boxed.Normals[a].Z) < 0.5f) Assert.Equal(-(boxed.Corners[c].Z - boxed.Corners[a].Z) / 2, ac.Y, 3);
        }
    }

    [Fact]
    public void A_turned_piece_has_its_sides_outwards_and_closes_on_its_axis()
    {
        var cone = new Turned([[0, 0], [10, 0], [0, 20]], "Stone", 12, At: [100, 0, 5]).Shape(64);
        Assert.Equal(24, cone.Triangles); // a fan below and one above
        var (low, high) = Solid.Bounds(cone.Corners);
        AssertNear(new(90, -10, 5), low);
        AssertNear(new(110, 10, 25), high);
        var middle = new Vector3(100, 0, 10);
        for (int i = 0; i < cone.Faces.Length; i += 3)
        {
            var (a, b, c) = (cone.Corners[cone.Faces[i]], cone.Corners[cone.Faces[i + 1]], cone.Corners[cone.Faces[i + 2]]);
            var across = Vector3.Cross(b - a, c - a);
            Assert.True(Vector3.Dot(across, a - middle) > 0, "inside out");
            Assert.True(Vector3.Dot(across, cone.Normals[cone.Faces[i]]) > 0, "its light comes from behind");
        }
        var lying = Solid.Bounds(new Turned([[5, 0], [5, 80]], "Stone", 16, Turn: [90, 0, 0]).Shape(64).Corners);
        AssertNear(new(10, 80, 10), lying.High - lying.Low, 0.2f);
    }
}
