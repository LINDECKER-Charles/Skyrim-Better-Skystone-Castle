using CastleScenery;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Activator = Mutagen.Bethesda.Skyrim.Activator;
using Block = CastleScenery.ShapeOrder.Block;

namespace CastleTests;

/// <summary>Numbers of the shapes in a model, as the Creation Kit gives them, and the alternate textures that go by them.</summary>
public class TextureCheckTests
{
    const string Globe = @"meshes\globe.nif";

    [Fact]
    public void Shapes_are_numbered_through_the_scene_graph_not_the_file()
    {
        // The globe comes last in the file, first under the root.
        var blocks = new[] { Node("Root", 3, 2), Shape("Soil"), Node("Bee", 1), Shape("Sphere") };
        Assert.Equal(new[] { "Sphere", "Soil" }, ShapeOrder.Number(blocks));
    }

    [Fact]
    public void A_particle_system_takes_a_number()
    {
        var blocks = new[] { Node("Root", 1, 2), Shape("Ripples"), Shape("WaterRipple:0") };
        Assert.Equal(new[] { "Ripples", "WaterRipple:0" }, ShapeOrder.Number(blocks));
    }

    [Fact]
    public void A_child_listed_twice_is_numbered_once()
    {
        var blocks = new[] { Node("Root", 1, 1, 2), Shape("INV_1"), Shape("INV") };
        Assert.Equal(new[] { "INV_1", "INV" }, ShapeOrder.Number(blocks));
    }

    [Fact]
    public void A_number_that_points_at_another_shape()
    {
        var result = Check(("Soil", 0));
        Assert.Contains(result.Problems, p => p.Contains("shape 0 of meshes\\globe.nif is 'Sphere', not 'Soil'"));
    }

    [Fact]
    public void A_number_past_the_last_shape()
    {
        Assert.Contains(Check(("Soil", 2)).Problems, p => p.Contains("is missing"));
    }

    [Fact]
    public void Numbers_in_the_order_of_the_scene_graph()
    {
        var result = Check(("Sphere", 0), ("Soil", 1));
        Assert.Empty(result.Problems);
        Assert.Equal(1, result.Checked);
    }

    [Fact]
    public void A_model_that_no_installed_mod_ships_is_skipped_and_said_so()
    {
        var result = Check(@"meshes\elsewhere.nif", ("Soil", 0));
        Assert.Equal(0, result.Checked);
        Assert.Contains(result.Skipped, s => s.Contains(@"meshes\elsewhere.nif"));
    }

    [Fact]
    public void A_model_of_ours_that_was_not_built()
    {
        var result = Check(@"meshes\bsc\glass\glasstemplate.nif", ("Flat 0", 0));
        Assert.Empty(result.Skipped);
        Assert.Contains(result.Problems, p => p.Contains(@"meshes\bsc\glass\glasstemplate.nif is not built"));
    }

    /// An ESL copy of a plugin installed apart is read only for what the mod of the chosen plugin lacks.
    [Fact]
    public void The_files_of_another_copy_of_a_plugin_come_last()
    {
        string root = Directory.CreateTempSubdirectory("bsc-copies-").FullName;
        try
        {
            string Install(string mod, params string[] models)
            {
                Directory.CreateDirectory(Path.Combine(root, mod, "meshes"));
                foreach (string model in models) File.WriteAllText(Path.Combine(root, mod, "meshes", model), mod);
                return Path.Combine(root, mod, "Globes.esp");
            }
            var files = new GameFiles([Install("chosen", "globe.nif")], fallbacks: [Install("copy", "globe.nif", "stand.nif")]);
            Assert.Equal("chosen", System.Text.Encoding.ASCII.GetString(files.Read(@"meshes\globe.nif")));
            Assert.Equal("copy", System.Text.Encoding.ASCII.GetString(files.Read(@"meshes\stand.nif")));
            Assert.False(files.Has(@"meshes\lamp.nif"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    /// The game says nothing of a texture that is not there.
    [Fact]
    public void A_texture_set_that_names_a_missing_file()
    {
        var main = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE);
        main.TextureSets.Add(new TextureSet(FormKey.Factory("000802:BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Skin", Diffuse = @"BSC\Oak.dds", NormalOrGloss = @"BSC\Oak_n.dds" });
        Assert.Empty(TextureCheck.Files(main, _ => true).Problems);
        Assert.Contains(@"textures\bsc\oak_n.dds is in no archive", Assert.Single(TextureCheck.Files(main, path => path == @"textures\bsc\oak.dds").Problems));
    }

    static TextureCheck.Result Check(params (string Name, int Index)[] textures) => Check(Globe, textures);

    static TextureCheck.Result Check(string model, params (string Name, int Index)[] textures)
    {
        var patch = new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle-Globes.esp"), SkyrimRelease.SkyrimSE);
        var cast = new Activator(FormKey.Factory("000801:BetterSkystoneCastle-Globes.esp"), SkyrimRelease.SkyrimSE) { EditorID = "BSC_GLB_GlobeSpot" };
        patch.Activators.Add(cast);
        cast.Model = new Model { File = model.Replace(@"meshes\", ""), AlternateTextures = new() };
        foreach (var (name, index) in textures) cast.Model.AlternateTextures.Add(new AlternateTexture { Name = name, Index = index });
        var models = new Dictionary<string, IReadOnlyList<string>>
        {
            [Globe] = ShapeOrder.Number(new[] { Node("Root", 2, 1), Shape("Soil"), Shape("Sphere") }),
        };
        return TextureCheck.Run(new[] { patch }, path => models.GetValueOrDefault(path));
    }

    static Block Node(string name, params int[] children) => new(name, false, children);

    static Block Shape(string name) => new(name, true, Array.Empty<int>());
}
