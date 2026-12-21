using System.Numerics;
using CastleContainers;
using CastleScenery;
using nifly;
using Vector3 = System.Numerics.Vector3;

namespace CastleTests;

/// <summary>Builds containers from made-up models, and reads them back as the game would.</summary>
public sealed class ContainersTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("containers").FullName;
    readonly GameFiles files;
    readonly MeshReader meshes;

    public ContainersTests()
    {
        files = new(Array.Empty<string>(), folder);
        meshes = new(files);
        WriteModel("table", ("top", new(-50, -20, 0), new(50, 20, 40)));
        WriteModel("rod", ("rod", new(-1, -30, -1), new(1, 10, 1)), ("BloodRod", new(-9, -9, -9), new(9, 9, 9)));
    }

    public void Dispose() => Directory.Delete(folder, true);

    [Fact]
    public void A_piece_without_a_height_falls_onto_the_ones_before_it()
    {
        var (low, high) = Built(new Part("table", new float[] { 0, 0, 0 }), new Part("rod", new float[] { 10, 0 }));
        AssertNear(new(-50, -20, 0), low);
        AssertNear(new(50, 20, 42), high);
    }

    [Fact]
    public void A_piece_beside_the_others_falls_to_the_floor() =>
        AssertNear(new(101, 20, 40), Built(new Part("table", new float[] { 0, 0, 0 }), new Part("rod", new float[] { 100, 0 })).High);

    [Fact]
    public void A_piece_is_turned_then_put_by_the_middle_of_its_underside()
    {
        // Upright, twice as large: 80 high and 4 wide.
        var (low, high) = Built(new Part("rod", new float[] { 5, 6, 7 }, new float[] { 90, 0, 0 }, 2));
        AssertNear(new(3, 4, 7), low);
        AssertNear(new(7, 8, 87), high);
    }

    [Fact]
    public void Turns_go_the_same_way_as_in_the_game()
    {
        var part = new Part("rod", new float[] { 0, 0, 0 }, new float[] { 0, 0, 90 });
        AssertNear(Vector3.TransformNormal(Vector3.UnitY, Piece.Rotation(0, 0, MathF.PI / 2)), Vector3.TransformNormal(Vector3.UnitY, part.Pose));
    }

    [Fact]
    public void Copies_of_a_model_become_one_shape_and_blood_is_left_out()
    {
        var mesh = Written(new(new[] { new Part("rod", new float[] { 0, 0, 0 }), new Part("rod", new float[] { 20, 0, 0 }), new Part("rod", new float[] { 40, 0, 0 }) }));
        Assert.Equal(3 * 12 * 3, Assert.Single(mesh.Parts).Corners.Length);
    }

    [Fact]
    public void Unwanted_shapes_are_left_out()
    {
        WriteModel("pair", ("lid", new(0, 0, 0), new(1, 1, 1)), ("box", new(0, 0, 0), new(9, 9, 9)));
        Assert.StartsWith("box", Assert.Single(Written(new(new[] { new Part("pair", new float[] { 0, 0, 0 }, Without: new[] { "Lid" }) })).Parts).Name);
    }

    [Fact]
    public void One_box_around_everything_stops_the_player_by_default()
    {
        var (low, high) = Solid.Bounds(Written(new(new[] { new Part("table", new float[] { 0, 0, 0 }) })).Collision);
        AssertNear(new(-50, -20, 0), low, Skin);
        AssertNear(new(50, 20, 40), high, Skin);
    }

    [Fact]
    public void The_boxes_of_the_recipe_stop_the_player()
    {
        var mesh = Written(new(new[] { new Part("table", new float[] { 0, 0, 0 }) }, new[] { new float[] { -50, -20, 0, 0, 20, 40 }, new float[] { 0, -20, 0, 50, 20, 90 } }));
        Assert.Equal(2 * 12 * 3, mesh.Collision.Count);
        AssertNear(new(50, 20, 90), Solid.Bounds(mesh.Collision).High, Skin);
    }

    [Fact]
    public void A_floor_sounds_like_stone_when_the_recipe_says_so()
    {
        Written(new(new[] { new Part("table", new float[] { 0, 0, 0 }) }, Material: Material.Stone));
        using var nif = new NifFile(new vectoruchar(File.ReadAllBytes(Path.Combine(folder, "built.nif"))));
        var header = nif.GetHeader();
        var box = Assert.Single(Enumerable.Range(0, (int)header.GetNumBlocks()).Select(i => header.GetBlockById((uint)i)).OfType<bhkBoxShape>());
        Assert.Equal(3741512247, box.GetMaterial());
    }

    [Fact]
    public void A_model_that_does_not_exist_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => Built(new Part("nothing", new float[] { 0, 0, 0 })));

    [Theory]
    [InlineData("""{ "parts": [] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table" }] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0] }] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0, 0], "turn": [90] }] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0, 0] }], "collision": [[0, 0, 0]] }""")]
    [InlineData("""{ "parts": [{ "mesh": "table", "at": [0, 0], "trun": [90, 0, 0] }] }""")]
    public void A_faulty_recipe_is_refused(string text)
    {
        string file = Path.Combine(folder, "faulty.json");
        File.WriteAllText(file, text);
        Assert.ThrowsAny<Exception>(() => Recipe.Load(file));
    }

    /// Recipes and reviews are written by hand, far from each other.
    [Fact]
    public void Every_recipe_reads_well_and_someone_has_looked_at_its_model()
    {
        var reviews = Reviews.Load(Path.Combine(Repository.Tools, "scenery", "models.json"));
        var recipes = Directory.GetFiles(Path.Combine(Repository.Tools, "..", "assets", "containers"), "*.json");
        Assert.NotEmpty(recipes);
        Assert.All(recipes, file =>
        {
            Recipe.Load(file);
            string model = GameFiles.ModelPath($@"bsc\containers\{Path.GetFileNameWithoutExtension(file)}.nif");
            Assert.True(reviews[model] is { Mount: Mount.Stands, Front: "-Y" } or { Mount: Mount.Room }, $"{model} needs its line in models.json");
        });
    }

    (Vector3 Low, Vector3 High) Built(params Part[] parts) => Assembly.Build(new(parts), meshes).Boxes.Single();

    Mesh Written(Recipe recipe)
    {
        string file = Path.Combine(folder, "built.nif");
        new MeshWriter(files).Write("built", Assembly.Build(recipe, meshes), file);
        return MeshReader.Read(File.ReadAllBytes(file));
    }

    void WriteModel(string name, params (string Name, Vector3 Low, Vector3 High)[] shapes)
    {
        using var nif = new NifFile();
        nif.CreateNamedBSFadeNode(NiVersion.getSSE(), name);
        foreach (var shape in shapes)
        {
            var (corners, normals, uvs, faces) = (new vectorVector3(), new vectorVector3(), new vectorVector2(), new vectorTriangle());
            foreach (var corner in Solid.Box(shape.Low, shape.High))
            {
                corners.Add(new nifly.Vector3(corner.X, corner.Y, corner.Z));
                normals.Add(new nifly.Vector3(0, 0, 1));
                uvs.Add(new nifly.Vector2(0, 0));
            }
            for (int i = 0; i < corners.Count; i += 3) faces.Add(new Triangle((ushort)i, (ushort)(i + 1), (ushort)(i + 2)));
            nif.CreateShapeFromData(shape.Name, corners, faces, uvs, normals);
        }
        Directory.CreateDirectory(Path.Combine(folder, "meshes"));
        nif.Save(Path.Combine(folder, "meshes", name + ".nif"));
    }

    /// Havok keeps a skin of 0.7 units around a box, that the box itself leaves room for.
    const float Skin = 1.5f;

    static void AssertNear(Vector3 expected, Vector3 found, float gap = 0.05f) => Assert.True(Vector3.Distance(expected, found) < gap, $"expected {expected}, found {found}");
}
