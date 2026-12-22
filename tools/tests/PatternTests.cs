using System.IO;
using System.Numerics;
using System.Windows.Media;
using CastleContainers;

namespace CastleTests;

/// <summary>Drawings of ours laid into a material, and the ways to fit its pictures to the walls of the game.</summary>
public sealed class PatternTests : IDisposable
{
    readonly MiniAssets mini = new();

    public void Dispose() => mini.Dispose();

    static Color Rgb(int r, int g, int b) => Color.FromRgb((byte)r, (byte)g, (byte)b);

    void Plain(string path, int r, int g, int b) => mini.Picture(path, 8, 8, (_, _) => Rgb(r, g, b));

    Vector4 Pixel(string name, int x, int y)
    {
        using var image = Pfim.Pfimage.FromFile(Path.Combine(mini.Data, "textures", "BSC", name + ".dds"));
        int at = y * image.Stride + x * image.BitsPerPixel / 8;
        return new(image.Data[at + 2], image.Data[at + 1], image.Data[at], image.BitsPerPixel == 32 ? image.Data[at + 3] : 255);
    }

    static void AssertNear(Vector4 expected, Vector4 found, float gap = 4) =>
        Assert.True(Vector4.Abs(expected - found) is var off && MathF.Max(MathF.Max(off.X, off.Y), MathF.Max(off.Z, off.W)) <= gap, $"expected {expected}, found {found}");

    GameSkin Built(string name, string json)
    {
        mini.Material(name, json);
        return mini.Library().Tiled(name);
    }

    [Fact]
    public void A_pattern_shows_the_other_material_where_it_is_red_and_dims_what_it_shades()
    {
        Plain("Work/stone.png", 200, 200, 200);
        Plain("Work/gold.png", 200, 100, 0);
        mini.Picture("Work/map.png", 32, 32, (x, y) => Rgb(x < 16 ? 255 : 0, 128, y < 16 ? 255 : 0));
        mini.Material("Gold", """{ "colour": "Work/gold.png", "metalness": 0, "fallback": "stone" }""");
        Built("Laid", """{ "colour": "Work/stone.png", "fallback": "stone", "pattern": { "map": "Work/map.png", "skin": "Gold" } }""");
        AssertNear(new(200, 100, 0, 255), Pixel("Laid", 6, 6));
        AssertNear(new(200, 200, 200, 255), Pixel("Laid", 24, 6));
        AssertNear(new(0, 0, 0, 255), Pixel("Laid", 24, 24));
        Assert.True(Pixel("Laid_n", 6, 6) is { X: > 122 and < 134, Y: > 122 and < 134 }); // level: no relief of its own
    }

    [Fact]
    public void The_height_of_a_pattern_leans_the_relief_the_way_the_game_reads_it()
    {
        Plain("Work/stone.png", 200, 200, 200);
        mini.Picture("Work/across.png", 64, 64, (x, _) => Rgb(0, Math.Min(x, 63 - x) * 8, 255));
        mini.Picture("Work/down.png", 64, 64, (_, y) => Rgb(0, Math.Min(y, 63 - y) * 8, 255));
        foreach (string way in new[] { "across", "down" }) Built(way, $$"""{ "colour": "Work/stone.png", "fallback": "stone", "pattern": { "map": "Work/{{way}}.png", "relief": 32 } }""");
        // It climbs to the right, then goes down: the light side is the one that faces left. One pixel up for each pixel: 45 degrees.
        Assert.InRange(Pixel("across_n", 16, 32).X, 30, 46);
        Assert.InRange(Pixel("across_n", 48, 32).X, 210, 226);
        Assert.InRange(Pixel("down_n", 32, 16).Y, 30, 46); // green down
        Assert.InRange(Pixel("down_n", 32, 48).Y, 210, 226);
    }

    [Fact]
    public void What_a_pattern_lays_in_may_give_light()
    {
        Plain("Work/stone.png", 90, 90, 90);
        mini.Picture("Work/map.png", 16, 16, (x, _) => Rgb(x < 8 ? 255 : 0, 128, 255));
        var skin = Built("Runes", """{ "colour": "Work/stone.png", "fallback": "stone", "pattern": { "map": "Work/map.png", "glow": [1, 0.5, 0] } }""");
        Assert.True(skin.Glows);
        AssertNear(new(255, 128, 0, 255), Pixel("Runes_g", 2, 8), 8);
        AssertNear(new(0, 0, 0, 255), Pixel("Runes_g", 13, 8), 8);
    }

    [Fact]
    public void Pictures_repeat_stand_up_and_even_out()
    {
        mini.Picture("Work/halves.png", 32, 32, (x, _) => x < 16 ? Rgb(200, 200, 200) : Rgb(100, 100, 100));
        mini.Picture("Work/lean.png", 32, 32, (_, _) => Rgb(218, 128, 218));
        Built("Twice", """{ "colour": "Work/halves.png", "fallback": "stone", "size": 32, "repeat": 2 }""");
        Built("Standing", """{ "colour": "Work/halves.png", "normal": "Work/lean.png", "fallback": "stone", "upright": true }""");
        Built("Even", """{ "colour": "Work/halves.png", "fallback": "stone", "contrast": 0.5 }""");
        AssertNear(new(200, 200, 200, 255), Pixel("Twice", 4, 4));
        AssertNear(new(100, 100, 100, 255), Pixel("Twice", 12, 4));
        AssertNear(new(200, 200, 200, 255), Pixel("Twice", 20, 4));
        AssertNear(new(200, 200, 200, 255), Pixel("Standing", 24, 6));
        AssertNear(new(100, 100, 100, 255), Pixel("Standing", 24, 24));
        Assert.True(Pixel("Standing_n", 8, 8) is { X: < 134, Y: > 210 });
        AssertNear(new(175, 175, 175, 255), Pixel("Even", 6, 6));
        AssertNear(new(125, 125, 125, 255), Pixel("Even", 24, 6));
    }

    [Fact]
    public void Without_the_pictures_of_what_is_laid_in_the_base_game_stands_in()
    {
        Plain("Work/stone.png", 90, 90, 90);
        Plain("Work/map.png", 255, 128, 255);
        mini.Know("Work/gold.png");
        mini.Material("Gold", """{ "colour": "Work/gold.png", "fallback": "plain" }""");
        Assert.True(Built("Laid", """{ "colour": "Work/stone.png", "fallback": "stone", "pattern": { "map": "Work/map.png", "skin": "Gold" } }""").IsFallback);
    }

    [Theory]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "pattern": { "skin": "Plain" } }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "pattern": { "map": "Work/c.png", "repeat": 0 } }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "pattern": { "map": "Work/c.png", "glow": [1] } }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "pattern": { "map": "Work/c.png", "skin": "Unknown" } }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "pattern": { "map": "Work/c.png", "skin": "Wrong" } }""")] // it would lay itself in
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "repeat": 0 }""")]
    [InlineData("""{ "colour": "Work/c.png", "fallback": "stone", "contrast": -1 }""")]
    public void A_faulty_pattern_is_refused(string json)
    {
        Plain("Work/c.png", 1, 2, 3);
        mini.Material("Plain", """{ "colour": "Work/c.png", "fallback": "stone" }""");
        Assert.IsType<InvalidOperationException>(Record.Exception(() => Built("Wrong", json)));
    }
}
