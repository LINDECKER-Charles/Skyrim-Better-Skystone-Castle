using System.IO;
using System.Numerics;
using System.Windows.Media;
using CastleContainers;
using CastleScenery;
using nifly;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;

namespace CastleTests;

/// <summary>Builds models from sources made for the test, and reads them back as the game would.</summary>
public sealed class ImportTests : IDisposable
{
    readonly MiniAssets mini = new();
    readonly MeshReader meshes;
    static readonly Model Crate = MiniAssets.Box(new(-1, 0, -0.5f), new(1, 3, 0.5f));

    public ImportTests()
    {
        meshes = new(mini.Game);
        WriteTable();
        mini.Picture("Work/c.png", 8, 8, (_, _) => Color.FromRgb(200, 100, 50));
        mini.Picture("Work/dark.png", 8, 8, (_, _) => Color.FromRgb(20, 20, 20));
        mini.Material("Stone", """{ "colour": "Work/c.png", "roughness": 0.5, "fallback": "stone", "tile": 32 }""");
        mini.Material("Brass", """{ "colour": "Work/dark.png", "roughness": 0.3, "metalness": 1, "fallback": "stone", "cubemap": "shiny_e", "reflection": 1.2 }""");
        mini.Material("Own", """{ "size": 64 }""");
    }

    public void Dispose() => mini.Dispose();

    [Fact]
    public void An_import_wears_a_material_that_repeats_and_stops_the_player()
    {
        mini.Add("Crate/a.gltf", MiniAssets.Gltf(Crate));
        using var nif = Built("""{ "imports": [{ "model": "Crate/a.gltf", "skin": "Brass", "height": 90, "at": [10, 0, 0], "fallback": "table" }], "hulls": 1, "material": "Metal" }""");
        var shape = Assert.Single(nif.GetShapes());
        var (low, high) = Solid.Bounds(Corners(nif, shape));
        AssertNear(new(-20, -15, 0), low);
        AssertNear(new(40, 15, 90), high);
        var shader = Shader(nif, shape);
        Assert.Equal((1u, 1.2f, true), (shader.GetShaderType(), shader.environmentMapScale, (shader.shaderFlags1 & 1 << 7) != 0));
        Assert.Equal([@"textures\BSC\Brass.dds", @"textures\BSC\Brass_n.dds", "", "", @"textures\shiny_e.dds", @"textures\BSC\Brass_m.dds"], Enumerable.Range(0, 6).Select(i => nif.GetTexturePathByIndex(shape, (uint)i)));

        var hull = Assert.Single(Blocks(nif).OfType<bhkConvexVerticesShape>());
        Assert.Equal(1288358971u, hull.GetMaterial());
        // Every corner lies within every plane: a plane the wrong way round would let the player through.
        Assert.Equal(6, hull.normals.items().Count);
        foreach (var plane in hull.normals.items())
            Assert.All(hull.verts.items(), v => Assert.True(plane.x * v.x + plane.y * v.y + plane.z * v.z + plane.w < 0.001f));
        var solid = Solid.Bounds(MeshReader.Read(File.ReadAllBytes(File_)).Collision);
        AssertNear(new(-20, -15, 0), solid.Low, 1.5f);
        AssertNear(new(40, 15, 90), solid.High, 1.5f);
    }

    /// The names of the file are misleading: "tangent" is the way down of the texture and "bitangent" its way across, in every model of the game.
    [Fact]
    public void Tangents_follow_the_texture_as_in_the_models_of_the_game()
    {
        mini.Add("Crate/a.gltf", MiniAssets.Gltf(Crate));
        using var nif = Built("""{ "imports": [{ "model": "Crate/a.gltf", "skin": "Stone", "height": 90, "fallback": "table" }] }""");
        var plain = Assert.IsType<BSTriShape>(Blocks(nif).OfType<BSTriShape>().Single());
        var (points, uvs, down, across) = (plain.UpdateRawVertices(), plain.UpdateRawUvs(), plain.UpdateRawTangents(), plain.UpdateRawBitangents());
        var faces = new vectorTriangle();
        plain.GetTriangles(faces);
        foreach (var f in faces)
        {
            Vector3 P(int i) => new(points[i].x, points[i].y, points[i].z);
            Vector2 T(int i) => new(uvs[i].u, uvs[i].v);
            var (e1, e2, t1, t2) = (P(f.p2) - P(f.p1), P(f.p3) - P(f.p1), T(f.p2) - T(f.p1), T(f.p3) - T(f.p1));
            float area = t1.X * t2.Y - t2.X * t1.Y;
            var (alongU, alongV) = (Vector3.Normalize((e1 * t2.Y - e2 * t1.Y) / area), Vector3.Normalize((e2 * t1.X - e1 * t2.X) / area));
            Assert.True(Vector3.Dot(alongU, new(across[f.p1].x, across[f.p1].y, across[f.p1].z)) > 0.9f);
            Assert.True(Vector3.Dot(alongV, new(down[f.p1].x, down[f.p1].y, down[f.p1].z)) > 0.9f);
        }
    }

    [Fact]
    public void A_model_without_a_material_of_ours_keeps_its_own_and_its_light_is_set_apart()
    {
        // The glow picture lights the left third of the texture: the two sides of the box that face x.
        mini.Picture("Crate/glow.png", 30, 30, (x, _) => x < 10 ? Colors.White : Colors.Black);
        mini.Picture("Crate/colour.png", 30, 30, (_, _) => Color.FromRgb(0, 200, 0));
        mini.Add("Crate/a.gltf", MiniAssets.Gltf(Crate, material: """ "name": "skin", "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } }, "emissiveTexture": { "index": 1 }, "emissiveFactor": [1, 1, 1] """,
            more: """, "textures": [{ "source": 0 }, { "source": 1 }], "images": [{ "uri": "colour.png" }, { "uri": "glow.png" }]"""));
        using var nif = Built("""{ "imports": [{ "model": "Crate/a.gltf", "skin": "Own", "height": 90, "fallback": "table" }] }""");
        var glowing = nif.GetShapes().Single(s => Shader(nif, s).GetShaderType() == 2);
        var plain = nif.GetShapes().Single(s => Shader(nif, s).GetShaderType() == 0);
        Assert.Equal((4, 8), (Corners(nif, glowing).Count / 3, Corners(nif, plain).Count / 3));
        Assert.Equal(@"textures\BSC\Test\Thing_g.dds", nif.GetTexturePathByIndex(glowing, 2));
        Assert.Equal(@"textures\BSC\Test\Thing.dds", nif.GetTexturePathByIndex(plain, 0));
        Assert.True(File.Exists(Path.Combine(mini.Data, @"textures\BSC\Test\Thing_g.dds")));
    }

    [Fact]
    public void Glass_is_refused_unless_it_is_left_out_or_dressed()
    {
        mini.Add("Lamp/a.gltf", MiniAssets.Gltf(Crate, material: """ "name": "glass", "alphaMode": "BLEND" """));
        const string Lamp = """{ "imports": [{ "model": "Lamp/a.gltf", "skin": "Own", "height": 90, "fallback": "table"MORE }] }""";
        Assert.Contains("see-through", Assert.Throws<InvalidOperationException>(() => Built(Lamp.Replace("MORE", ""))).Message);
        using var dressed = Built(Lamp.Replace("MORE", """, "skins": { "gla": "Stone" }"""));
        Assert.Equal(@"textures\BSC\Stone.dds", dressed.GetTexturePathByIndex(Assert.Single(dressed.GetShapes()), 0));
    }

    [Fact]
    public void A_painted_model_has_its_material_on_its_own_places_and_another_one_near_the_floor()
    {
        mini.Add("Crate/a.gltf", MiniAssets.Gltf(Crate));
        using var nif = Built("""{ "imports": [{ "model": "Crate/a.gltf", "skin": "Stone", "height": 90, "fallback": "table", "bake": { "size": 128, "inlay": { "skin": "Brass", "under": 45, "soft": 1 } } }] }""");
        var shape = Assert.Single(nif.GetShapes());
        Assert.Equal(@"textures\BSC\Test\Thing.dds", nif.GetTexturePathByIndex(shape, 0));
        using var picture = Pfim.Pfimage.FromFile(Path.Combine(mini.Data, @"textures\BSC\Test\Thing.dds"));
        Assert.Equal(128, picture.Width);
        var (points, uvs) = (nif.GetVertsForShape(shape), nif.GetUvsForShape(shape));
        var faces = new vectorTriangle();
        shape.GetTriangles(faces);
        foreach (var f in faces)
        {
            int[] corners = [f.p1, f.p2, f.p3];
            float height = corners.Average(i => points[i].z);
            if (MathF.Abs(height - 45) < 5) continue;
            int x = (int)(corners.Average(i => uvs[i].u) * 128), y = (int)(corners.Average(i => uvs[i].v) * 128);
            int red = picture.Data[y * picture.Stride + x * picture.BitsPerPixel / 8 + 2];
            Assert.True(height > 45 ? red > 180 : red < 40, $"{red} at {height}");
        }
    }

    [Theory]
    [InlineData("repeats its texture", 3, 0)]
    [InlineData("no places on a texture", 0, 0)]
    [InlineData("of its texture twice", 1, 1)]
    public void A_model_that_has_not_one_place_per_point_is_not_painted(string why, float scale, float overlap)
    {
        var places = Crate.TextureAt.Select(t => overlap > 0 ? new Vector2(t.X * 3 % 1, t.Y * 2 % 1) : t * scale).ToArray();
        mini.Add("Crate/a.gltf", MiniAssets.Gltf(Crate with { TextureAt = places }));
        Assert.Contains(why, Assert.Throws<InvalidOperationException>(() => Built("""{ "imports": [{ "model": "Crate/a.gltf", "skin": "Stone", "height": 90, "fallback": "table", "bake": { "size": 64 } }] }""")).Message);
    }

    [Fact]
    public void Without_its_source_an_import_is_a_model_of_the_base_game_of_the_same_height()
    {
        mini.Know("Crate/a.gltf");
        var library = mini.Library();
        using var nif = Built("""{ "imports": [{ "model": "Crate/a.gltf", "skin": "Stone", "height": 80, "at": [0, 0, 5], "fallback": "table" }], "hulls": 4 }""", library);
        var (low, high) = Solid.Bounds(Corners(nif, Assert.Single(nif.GetShapes())));
        AssertNear(new(-100, -40, 5), low); // the table is 40 high
        AssertNear(new(100, 40, 85), high);
        Assert.Equal([@"model Crate/a.gltf in meshes\BSC\Test\Thing.nif: table"], library.Fallbacks);
        Assert.NotEmpty(MeshReader.Read(File.ReadAllBytes(File_)).Collision);
    }

    [Fact]
    public void Turned_pieces_and_flats_wear_our_materials_and_a_picture_fits_its_face()
    {
        using var nif = Built("""
            { "turned": [{ "profile": [[0, 0], [20, 0], [20, 40], [0, 40]], "skin": "Brass", "sides": 24 }],
              "flats": [{ "corners": [[0, -30, 0], [60, -30, 0], [60, -30, 90], [30, -30, 120], [0, -30, 90]], "skin": "Stone", "fit": true }] }
            """);
        Assert.Equal(2, nif.GetShapes().Count);
        var flat = nif.GetShapes().Single(s => nif.GetTexturePathByIndex(s, 0) == @"textures\BSC\Stone.dds");
        Assert.Equal(0u, Shader(nif, flat).textureClampMode);
        var (points, uvs) = (nif.GetVertsForShape(flat), nif.GetUvsForShape(flat));
        for (int i = 0; i < points.Count; i++)
        {
            Assert.Equal(points[i].x / 60, uvs[i].u, 3);
            Assert.Equal(1 - points[i].z / 120, uvs[i].v, 3);
        }
        Assert.Single(Blocks(nif).OfType<bhkConvexVerticesShape>());
        AssertNear(new(20, 20, 40), Solid.Bounds(MeshReader.Read(File.ReadAllBytes(File_)).Collision).High, 1.5f);
    }

    [Fact]
    public void Pieces_and_faces_of_one_material_are_drawn_as_one_shape()
    {
        const string Face = """{ "corners": [[0, Y, 0], [60, Y, 0], [60, Y, 90]], "skin": "Stone" }""", Rod = """{ "profile": [[4, 0], [4, 40]], "skin": "Brass", "at": [X, 0, 0] }""";
        using var nif = Built($$"""{ "turned": [{{Rod.Replace("X", "0")}}, {{Rod.Replace("X", "50")}}], "flats": [{{Face.Replace("Y", "0")}}, {{Face.Replace("Y", "-5")}}] }""");
        Assert.Equal([2, 128], nif.GetShapes().Select(s => Corners(nif, s).Count / 3).Order());
        Assert.Equal(2, Blocks(nif).OfType<bhkConvexVerticesShape>().Count()); // but each rod stops the player by itself
    }

    [Fact]
    public void Nothing_collides_with_a_turned_piece_that_is_not_solid()
    {
        using var nif = Built("""{ "turned": [{ "profile": [[4, 0], [4, 40]], "skin": "Stone", "solid": false }] }""");
        Assert.Empty(Blocks(nif).OfType<bhkRigidBody>());
    }

    [Fact]
    public void A_piece_of_the_game_wears_our_material_where_the_recipe_says_so()
    {
        using var nif = Built("""{ "parts": [{ "mesh": "table", "at": [0, 0, 0], "skins": { "OAK": "Brass" } }, { "mesh": "table", "at": [200, 0, 0] }] }""");
        Assert.Equal([@"textures\BSC\Brass.dds", @"textures\oak.dds"], nif.GetShapes().Select(s => nif.GetTexturePathByIndex(s, 0)).Order());
    }

    [Theory]
    [InlineData("""{ "imports": [{ "skin": "Stone", "fallback": "table" }] }""")]
    [InlineData("""{ "imports": [{ "model": "Work/a.gltf", "fallback": "table" }] }""")]
    [InlineData("""{ "imports": [{ "model": "Work/a.gltf", "skin": "Stone" }] }""")]
    [InlineData("""{ "imports": [{ "model": "Work/a.gltf", "skin": "Stone", "fallback": "table", "at": [1, 2] }] }""")]
    [InlineData("""{ "imports": [{ "model": "Work/a.gltf", "skin": "Stone", "fallback": "table", "turn": [90] }] }""")]
    [InlineData("""{ "imports": [{ "model": "Work/a.gltf", "skin": "Stone", "fallback": "table", "height": 0 }] }""")]
    [InlineData("""{ "imports": [{ "model": "Work/a.gltf", "skin": "Stone", "fallback": "table", "triangles": 3 }] }""")]
    [InlineData("""{ "imports": [{ "model": "Work/a.gltf", "skin": "Stone", "fallback": "table", "bake": { "size": 1000 } }] }""")]
    [InlineData("""{ "imports": [{ "model": "Work/a.gltf", "skin": "Stone", "fallback": "table", "bake": { "inlay": { "skin": "Brass" } } }] }""")]
    [InlineData("""{ "turned": [{ "profile": [[1, 0]], "skin": "Stone" }] }""")]
    [InlineData("""{ "turned": [{ "profile": [[-1, 0], [1, 0]], "skin": "Stone" }] }""")]
    [InlineData("""{ "turned": [{ "profile": [[1, 0], [1, 5]] }] }""")]
    [InlineData("""{ "turned": [{ "profile": [[1, 0], [1, 5]], "skin": "Stone", "sides": 2 }] }""")]
    [InlineData("""{ "turned": [{ "profile": [[1, 0], [1, 5]], "skin": "Stone", "at": [0, 0] }] }""")]
    [InlineData("""{ "flats": [{ "corners": [[0, 0, 0], [1, 0, 0], [1, 0, 1]] }] }""")]
    [InlineData("""{ "flats": [{ "corners": [[0, 0, 0], [1, 0, 0], [1, 0, 1]], "texture": "stone", "skin": "Stone" }] }""")]
    [InlineData("""{ "flats": [{ "corners": [[0, 0, 0], [1, 0, 0], [1, 0, 1]], "skin": "Stone", "fit": true, "tile": 5 }] }""")]
    [InlineData("""{ "glows": [{ "size": [10, 10] }] }""")]
    [InlineData("""{ "imports": [], "hulls": 4 }""")]
    [InlineData("""{ "turned": [{ "profile": [[1, 0], [1, 5]], "skin": "Stone" }], "hulls": 65 }""")]
    public void A_faulty_recipe_is_refused(string json) => Assert.Throws<InvalidOperationException>(() => Loaded(json));

    [Theory]
    [InlineData("""{ "turned": [{ "profile": [[1, 0], [1, 5]], "skin": "Nothing" }] }""", "assets/materials has no Nothing")]
    [InlineData("""{ "turned": [{ "profile": [[1, 0], [1, 5]], "skin": "Own" }] }""", "no colour picture")]
    [InlineData("""{ "imports": [{ "model": "Work/c.png", "skin": "Stone", "fallback": "nothing" }] }""", "not a model of the base game")]
    [InlineData("""{ "imports": [{ "model": "Work/nothing.gltf", "skin": "Stone", "fallback": "table" }] }""", "does not list this file")]
    public void What_a_recipe_names_has_to_exist(string json, string why) => Assert.Contains(why, Assert.Throws<InvalidOperationException>(() => Built(json)).Message);

    string File_ => Path.Combine(mini.Data, @"meshes\BSC\Test\Thing.nif");

    Recipe Loaded(string json)
    {
        string file = Path.Combine(mini.Folder, "recipe.json");
        File.WriteAllText(file, json);
        return Recipe.Load(file);
    }

    NifFile Built(string json, Library library = null)
    {
        const string Name = @"meshes\BSC\Test\Thing.nif";
        library ??= mini.Library();
        var recipe = library.Settled(Loaded(json), Name, meshes);
        new MeshWriter(mini.Game).Write("Thing", Assembly.Build(recipe, meshes), File_, new(recipe.Imports, recipe.Turned, recipe.Hulls, library, Outputs.TexturesOf(Name)));
        return new(new vectoruchar(File.ReadAllBytes(File_)));
    }

    static IEnumerable<NiObject> Blocks(NifFile nif) => Enumerable.Range(0, (int)nif.GetHeader().GetNumBlocks()).Select(i => nif.GetHeader().GetBlockById((uint)i));

    static BSLightingShaderProperty Shader(NifFile nif, NiShape shape) => Assert.IsType<BSLightingShaderProperty>(nif.GetHeader().GetBlockById(nif.GetHeader().GetBlockID(nif.GetShader(shape))));

    static List<Vector3> Corners(NifFile nif, NiShape shape)
    {
        var (points, faces) = (nif.GetVertsForShape(shape), new vectorTriangle());
        shape.GetTriangles(faces);
        return faces.SelectMany(f => new[] { f.p1, f.p2, f.p3 }).Select(i => new Vector3(points[i].x, points[i].y, points[i].z)).ToList();
    }

    void WriteTable()
    {
        using var nif = new NifFile();
        nif.CreateNamedBSFadeNode(NiVersion.getSSE(), "table");
        var (corners, normals, uvs, faces) = (new vectorVector3(), new vectorVector3(), new vectorVector2(), new vectorTriangle());
        foreach (var corner in Solid.Box(new(-50, -20, 0), new(50, 20, 40)))
        {
            corners.Add(new nifly.Vector3(corner.X, corner.Y, corner.Z));
            normals.Add(new nifly.Vector3(0, 0, 1));
            uvs.Add(new nifly.Vector2(0, 0));
        }
        for (int i = 0; i < corners.Count; i += 3) faces.Add(new Triangle((ushort)i, (ushort)(i + 1), (ushort)(i + 2)));
        var shape = nif.CreateShapeFromData("top", corners, faces, uvs, normals);
        nif.SetTextureSlot(shape, @"textures\oak.dds", 0);
        Directory.CreateDirectory(Path.Combine(mini.Folder, "game", "meshes"));
        nif.Save(Path.Combine(mini.Folder, "game", "meshes", "table.nif"));
    }

    static void AssertNear(Vector3 expected, Vector3 found, float gap = 0.05f) => Assert.True(Vector3.Distance(expected, found) < gap, $"expected {expected}, found {found}");
}
