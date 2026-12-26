using System.IO;
using System.Numerics;
using System.Text;
using System.Windows.Media;
using CastleContainers;

namespace CastleTests;

/// <summary>PBR pictures turned into the textures of the game, read back with another decoder than ours.</summary>
public sealed class MaterialTests : IDisposable
{
    readonly MiniAssets mini = new();

    public void Dispose() => mini.Dispose();

    static Color Rgb(int r, int g, int b) => Color.FromRgb((byte)r, (byte)g, (byte)b);

    void Plain(string path, int r, int g, int b, int size = 8) => mini.Picture(path, size, size, (_, _) => Rgb(r, g, b));

    /// Red, green, blue and alpha of a pixel, from 0 to 255.
    static Vector4 Pixel(string file, int x = 0, int y = 0)
    {
        using var image = Pfim.Pfimage.FromFile(file);
        int at = y * image.Stride + x * image.BitsPerPixel / 8;
        return new(image.Data[at + 2], image.Data[at + 1], image.Data[at], image.BitsPerPixel == 32 ? image.Data[at + 3] : 255);
    }

    string Built(string name, string end = "") => Path.Combine(mini.Data, "textures", "BSC", name + end + ".dds");

    static void AssertNear(Vector4 expected, Vector4 found, float gap = 3) =>
        Assert.True(Vector4.Abs(expected - found) is var off && MathF.Max(MathF.Max(off.X, off.Y), MathF.Max(off.Z, off.W)) <= gap, $"expected {expected}, found {found}");

    [Fact]
    public void A_material_becomes_a_colour_a_relief_and_a_mask()
    {
        Plain("Work/c.png", 200, 100, 50);
        Plain("Work/n.png", 128, 128, 255);
        mini.Material("Stone", """{ "colour": "Work/c.png", "normal": "Work/n.png", "roughness": 0.5, "fallback": "stone", "cubemap": "shiny_e" }""");
        var skin = mini.Library().Tiled("Stone");
        AssertNear(new(200, 100, 50, 255), Pixel(Built("Stone")));
        AssertNear(new(128, 128, 255, (0.15f + 0.45f * 0.5f) * 255), Pixel(Built("Stone", "_n")));
        AssertNear(new(64, 64, 64, 255), Pixel(Built("Stone", "_m")), 6); // smooth * smooth, on five bits
        Assert.Equal((@"textures\BSC\Stone.dds", @"textures\shiny_e.dds", false, null), (skin.Colour, skin.CubemapPath, skin.Glows, skin.Cutout));
        Assert.InRange(skin.Shine, 29, 31); // 2 / 0.5^4 - 2
        Assert.False(File.Exists(Built("Stone", "_g")));
    }

    [Fact]
    public void A_metal_is_dimmer_and_reflects_more()
    {
        Plain("Work/c.png", 200, 100, 50);
        foreach (int metal in new[] { 0, 1 }) mini.Material($"Metal{metal}", $$"""{ "colour": "Work/c.png", "roughness": 0.5, "metalness": {{metal}}, "fallback": "stone", "cubemap": "shiny_e" }""");
        var library = mini.Library();
        library.Tiled("Metal0");
        library.Tiled("Metal1");
        Assert.True(Pixel(Built("Metal1")).X < Pixel(Built("Metal0")).X - 50);
        Assert.True(Pixel(Built("Metal1", "_m")).X > Pixel(Built("Metal0", "_m")).X + 50);
    }

    [Fact]
    public void A_relief_with_its_green_up_is_turned_over()
    {
        Plain("Work/c.png", 128, 128, 128);
        Plain("Work/n.png", 128, 200, 230);
        mini.Material("Down", """{ "colour": "Work/c.png", "normal": "Work/n.png", "fallback": "stone" }""");
        mini.Material("Up", """{ "colour": "Work/c.png", "normal": "Work/n.png", "normalUp": true, "fallback": "stone" }""");
        var library = mini.Library();
        library.Tiled("Down");
        library.Tiled("Up");
        float down = Pixel(Built("Down", "_n")).Y, up = Pixel(Built("Up", "_n")).Y;
        Assert.InRange(down, 195, 215);
        Assert.InRange(up, 255 - down - 4, 255 - down + 4);
    }

    [Fact]
    public void Tint_crop_and_occlusion_change_the_colour()
    {
        mini.Picture("Work/c.png", 16, 16, (x, _) => x < 8 ? Rgb(255, 0, 0) : Rgb(0, 200, 200));
        mini.Picture("Work/o.png", 16, 16, (_, y) => y < 8 ? Rgb(255, 255, 255) : Rgb(0, 0, 0));
        mini.Material("Half", """{ "colour": "Work/c.png", "occlusion": "Work/o.png", "crop": [0.5, 0, 0.5, 1], "tint": [1, 0.5, 1], "size": 8, "fallback": "stone" }""");
        mini.Library().Tiled("Half");
        AssertNear(new(0, 100, 200, 255), Pixel(Built("Half"), 4, 2));
        AssertNear(new(0, 0, 0, 255), Pixel(Built("Half"), 4, 6));
    }

    [Fact]
    public void Holes_glow_and_inner_layer_have_their_own_textures()
    {
        Plain("Work/c.png", 90, 90, 90);
        Plain("Work/g.png", 255, 120, 0);
        mini.Picture("Work/o.png", 8, 8, (x, _) => x < 4 ? Rgb(0, 0, 0) : Rgb(255, 255, 255));
        mini.Material("Net", """{ "colour": "Work/c.png", "opacity": "Work/o.png", "glow": "Work/g.png", "fallback": "stone" }""");
        mini.Material("Deep", """{ "colour": "Work/c.png", "inner": { "picture": "Work/g.png", "cover": 0.25 }, "fallback": "stone" }""");
        var library = mini.Library();
        var net = library.Tiled("Net");
        Assert.Equal((true, 0.5f), (net.Glows, net.Cutout));
        Assert.True(Pixel(Built("Net"), 0).W <= 2 && Pixel(Built("Net"), 7).W >= 253);
        AssertNear(new(255, 120, 0, 255), Pixel(Built("Net", "_g")), 6);
        Assert.Equal(@"textures\BSC\Deep_i.dds", library.Tiled("Deep").InnerLayer);
        AssertNear(new(90, 90, 90, 64), Pixel(Built("Deep")));
        AssertNear(new(255, 120, 0, 255), Pixel(Built("Deep", "_i")));
    }

    /// The panorama says where it was looked at: red goes round once with the longitude, green goes down with the latitude.
    [Fact]
    public void A_panorama_becomes_a_round_sky_that_has_no_seam()
    {
        mini.Picture("Work/sky.png", 256, 128, (x, y) => Rgb((int)(127.5f + 127 * MathF.Cos((x - 127.5f) / 256 * MathF.Tau)), y * 2, 0));
        mini.Material("Sky", """{ "colour": "Work/sky.png", "fallback": "stone", "size": 256, "sky": { "reach": 120, "fade": [100, 118] } }""");
        mini.Library().Tiled("Sky");
        static int At(float degrees) => (int)(128 + 127.5f * degrees / 120);
        AssertNear(new(255, 128, 0, 255), Pixel(Built("Sky"), 128, 256 - At(90)), 6); // +y, on the horizon: the middle of the panorama
        AssertNear(new(0, 128, 0, 255), Pixel(Built("Sky"), 128, At(90)), 6); // behind: its two edges
        AssertNear(new(127, 128, 0, 255), Pixel(Built("Sky"), At(90), 128), 6);
        Assert.InRange(Pixel(Built("Sky"), 128, 128).Y, 0, 4); // the zenith: the top of the panorama
        AssertNear(new(0, 0, 0, 255), Pixel(Built("Sky"), 128, 1), 1);
        for (int x = 110; x < 146; x++) Assert.True(MathF.Abs(Pixel(Built("Sky"), x, At(60)).X - Pixel(Built("Sky"), x + 1, At(60)).X) < 8, "a seam where the panorama closes");
    }

    [Fact]
    public void A_sky_is_lifted_and_rolled_around_the_middle_of_its_panorama()
    {
        mini.Picture("Work/sky.png", 256, 128, (_, y) => Math.Abs(y - 63.5f) < 6 ? Rgb(255, 255, 255) : Rgb(0, 0, 0));
        mini.Material("Upright", """{ "colour": "Work/sky.png", "fallback": "stone", "size": 256, "sky": { "reach": 90, "roll": 90 } }""");
        mini.Material("Lifted", """{ "colour": "Work/sky.png", "fallback": "stone", "size": 256, "sky": { "reach": 90, "elevation": 90 } }""");
        var library = mini.Library();
        library.Tiled("Upright");
        library.Tiled("Lifted");
        foreach (int y in new[] { 10, 128, 245 }) Assert.True(Pixel(Built("Upright"), 128, y).X > 250); // its equator goes from +y to -y through the zenith
        Assert.True(Pixel(Built("Upright"), 60, 128).X < 5);
        Assert.True(Pixel(Built("Lifted"), 128, 128).X > 250 && Pixel(Built("Lifted"), 60, 128).X > 250 && Pixel(Built("Lifted"), 128, 60).X < 5);
    }

    [Fact]
    public void The_ink_of_a_print_becomes_metal_in_a_plain_ground()
    {
        mini.Picture("Work/print.png", 16, 16, (x, _) => x < 8 ? Rgb(20, 20, 20) : Rgb(240, 230, 200));
        mini.Material("Chart", """{ "colour": "Work/print.png", "roughness": 0.4, "fallback": "stone", "cubemap": "shiny_e", "engraving": { "line": [0.8, 0.6, 0.2], "ground": [0, 0.1, 0.2] } }""");
        mini.Library().Tiled("Chart");
        AssertNear(new(0.55f * 204, 0.55f * 153, 0.55f * 51, 255), Pixel(Built("Chart"), 2, 8), 4);
        AssertNear(new(0, 26, 51, 255), Pixel(Built("Chart"), 13, 8), 4);
        Assert.True(Pixel(Built("Chart", "_m"), 2, 8).X > Pixel(Built("Chart", "_m"), 13, 8).X + 60);
    }

    [Fact]
    public void A_relief_that_is_the_same_everywhere_takes_four_pixels()
    {
        Plain("Work/c.png", 90, 90, 90, 64);
        Plain("Work/n.png", 128, 128, 255, 64);
        mini.Material("Print", """{ "colour": "Work/c.png", "roughness": 0.9, "fallback": "stone", "size": 64 }""");
        mini.Material("Carved", """{ "colour": "Work/c.png", "normal": "Work/n.png", "roughness": 0.9, "fallback": "stone", "size": 64 }""");
        var library = mini.Library();
        library.Tiled("Print");
        library.Tiled("Carved");
        AssertNear(new(128, 128, 255, (0.15f + 0.45f * 0.1f) * 255), Pixel(Built("Print", "_n")));
        Assert.True(new FileInfo(Built("Print", "_n")).Length < 1000 && new FileInfo(Built("Carved", "_n")).Length > 4000);
    }

    [Fact]
    public void Without_its_source_a_material_is_a_texture_of_the_base_game()
    {
        mini.Know("Work/c.png");
        mini.Material("Stone", """{ "colour": "Work/c.png", "fallback": "stone", "cubemap": "shiny_e" }""");
        mini.Material("Plain", """{ "colour": "Work/c.png", "glow": "Work/c.png", "fallback": "plain" }""");
        var library = mini.Library();
        var skin = library.Tiled("Stone");
        library.Tiled("Plain");
        Assert.Equal((true, null, false), (skin.IsFallback, skin.CubemapPath, skin.Glows));
        Assert.Equal("stone.dds", File.ReadAllText(Built("Stone")));
        Assert.Equal("stone_n.dds", File.ReadAllText(Built("Stone", "_n")));
        AssertNear(new(0, 0, 0, 255), Pixel(Built("Stone", "_m")));
        AssertNear(new(128, 128, 255, 51), Pixel(Built("Plain", "_n"))); // it has none in the game
        AssertNear(new(0, 0, 0, 255), Pixel(Built("Plain", "_g")));
        Assert.Equal(["material Stone: stone", "material Plain: plain"], library.Fallbacks);
    }

    [Theory]
    [InlineData("""{ "colour": "Work/c.png" }""")] // no fallback
    [InlineData("""{ "colour": "Work/c.png", "fallback": "nothing" }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "cubemap": "nothing" }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "size": 100 }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "size": 8192 }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "tint": [1, 1] }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "tile": 0 }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "crop": [0.5, 0, 0.6, 1] }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "roughness": 2 }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "ruffness": 1 }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "inner": { "depth": 5 } }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "glow": "Work/c.png", "inner": { "picture": "Work/c.png" } }""")]
    [InlineData("""{ "colour": "Work/unknown.png", "fallback": "stone" }""")]
    [InlineData("""{ "colour": "Work/text.png", "fallback": "stone" }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "sky": { "reach": 180 } }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "sky": { "fade": [90, 80] } }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "engraving": { "line": [1, 1, 1] } }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "engraving": { "line": [1, 1, 1], "ground": [0, 0, 0], "ink": 0.8 } }""")]
    [InlineData("""{ "size": 64 }""")] // only dresses models
    public void A_faulty_material_is_refused(string json)
    {
        Plain("Work/c.png", 1, 2, 3);
        mini.Add("Work/text.png", "not a picture");
        mini.Material("Faulty", json);
        Assert.True(Record.Exception(() => mini.Library().Tiled("Faulty")) is InvalidOperationException or System.Text.Json.JsonException);
    }

    [Fact]
    public void Two_recipes_never_write_the_same_file()
    {
        var library = mini.Library();
        library.Claim(@"textures\BSC\Clear.dds");
        Assert.Throws<InvalidOperationException>(() => library.Claim(@"textures\bsc\clear.dds"));
    }

    [Fact]
    public void A_material_is_encoded_again_only_when_something_changed()
    {
        Plain("Work/c.png", 10, 20, 30);
        mini.Material("Stone", """{ "colour": "Work/c.png", "fallback": "stone", "roughness": 0.5, "cubemap": "shiny_e" }""");
        var recipe = mini.Library().Recipe("Stone");
        var store = new SkinStore(Path.Combine(mini.Folder, "store"));
        int made = 0;
        GameSkin Get(SkinRecipe of, string hash) => store.Get(@"textures\BSC\Stone", of, [hash], folder =>
        {
            made++;
            return GameSkin.Tiled(@"textures\BSC\Stone", new(of, mini.Manifest.Read), folder);
        }, mini.Data);
        var first = Get(recipe, "a");
        byte[] bytes = File.ReadAllBytes(Built("Stone"));
        File.Delete(Built("Stone"));
        Assert.Equal(first.ByPictures, Get(recipe, "a").ByPictures);
        Assert.Equal(bytes, File.ReadAllBytes(Built("Stone")));
        Assert.Equal(1, made);
        Get(recipe, "b");
        Get(recipe with { Roughness = new(null, 0.6f) }, "b");
        Assert.Equal(3, made);
    }

    /// An antivirus reads what has just been written, and its folder cannot be renamed until it is done.
    [Fact]
    public void A_material_still_open_elsewhere_is_kept_a_moment_later()
    {
        Plain("Work/c.png", 10, 20, 30);
        mini.Material("Stone", """{ "colour": "Work/c.png", "fallback": "stone" }""");
        var store = new SkinStore(Path.Combine(mini.Folder, "store"));
        bool closed = false;
        store.Get(@"textures\BSC\Stone", mini.Library().Recipe("Stone"), ["a"], folder =>
        {
            var skin = GameSkin.Tiled(@"textures\BSC\Stone", new(mini.Library().Recipe("Stone"), mini.Manifest.Read), folder);
            var open = File.OpenRead(Directory.GetFiles(folder, "*.dds", SearchOption.AllDirectories)[0]);
            // A thread of its own: with every test at work, the shared ones may come back seconds later.
            new Thread(() => { Thread.Sleep(300); closed = true; open.Dispose(); }) { IsBackground = true }.Start();
            return skin;
        }, mini.Data);
        Assert.True(closed);
        Assert.True(File.Exists(Built("Stone")));
    }

    [Fact]
    public void A_picture_is_read_even_when_its_notes_are_damaged()
    {
        var clean = MiniAssets.Jpeg(16, 16, Rgb(200, 100, 50));
        byte[] note = [0xFF, 0xED, 0, 12, .. "Photosho"u8, 0xFF, 0xFF];
        var picture = Raster.Read([.. clean[..2], .. note, .. clean[2..]], "damaged");
        AssertNear(new(200, 100, 50, 255), picture.Pixels[0] * 255);
    }

    [Theory]
    [InlineData(nameof(BlockFormat.BC7), 38)]
    [InlineData(nameof(BlockFormat.BC1), 30)]
    public void An_encoded_picture_reads_back_close_to_what_it_was(string format, double least)
    {
        var picture = new Raster(64, 64);
        for (int i = 0; i < picture.Pixels.Length; i++)
        {
            float x = i % 64 / 63f, y = i / 64 / 63f;
            picture.Pixels[i] = new(x, y, 0.5f + 0.4f * MathF.Sin(9 * x + 5 * y), format == nameof(BlockFormat.BC7) ? 1 - 0.5f * x : 1);
        }
        string file = Path.Combine(mini.Folder, "picture.dds");
        BlockEncoder.Write(file, picture, Enum.Parse<BlockFormat>(format));
        double error = 0;
        using (var image = Pfim.Pfimage.FromFile(file))
        {
            Assert.Equal((64, 64, 6), (image.Width, image.Height, image.MipMaps.Length));
            int each = image.BitsPerPixel / 8;
            for (int i = 0; i < picture.Pixels.Length; i++)
            {
                int at = i / 64 * image.Stride + i % 64 * each;
                var off = picture.Pixels[i] * 255 - new Vector4(image.Data[at + 2], image.Data[at + 1], image.Data[at], each == 4 ? image.Data[at + 3] : 255);
                error += off.LengthSquared() / 4;
            }
        }
        double quality = 10 * Math.Log10(255 * 255 / (error / picture.Pixels.Length));
        Assert.True(quality > least, $"{quality:0.0} dB");
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(12, 8)]
    public void A_picture_that_is_not_made_of_powers_of_two_is_not_encoded(int width, int height) =>
        Assert.Throws<InvalidOperationException>(() => BlockEncoder.Write(Path.Combine(mini.Folder, "odd.dds"), new Raster(width, height), BlockFormat.BC7));
}
