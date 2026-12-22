using System.Numerics;
using CastleScenery;

namespace CastleContainers;

/// <summary>Textures of the game made from a material, and the numbers of the shader that go with them.</summary>
sealed class GameSkin
{
    /// Path of the textures under Data, without the extension.
    readonly string path;

    public SkinRecipe Recipe { get; }
    /// <summary>A texture of the base game stands in for a source that is missing.</summary>
    public bool IsFallback { get; }
    public Shader ByPictures { get; }
    public float Shine => ByPictures.Shine;
    /// <summary>Alpha below which it is cut out. Null: it has no holes.</summary>
    public float? Cutout => ByPictures.Cutout;
    public string CubemapPath => IsFallback ? null : Recipe.CubemapPath;
    public string Colour => path + ".dds";
    public string Normals => path + "_n.dds";
    public string Mask => path + "_m.dds";
    public string InnerLayer => Recipe.Inner != null && !IsFallback ? path + "_i.dds" : null;
    public string Glow => path + "_g.dds";
    public bool Glows => ByPictures.Glows;

    GameSkin(string path, SkinRecipe recipe, bool isFallback, Shader shader) => (this.path, Recipe, IsFallback, ByPictures) = (path, recipe, isFallback, shader);

    // The exponent of a highlight as sharp as that roughness, within what the game's own models use.
    GameSkin(string path, SkinMaps maps) : this(path, maps.Recipe, false,
        new(maps.Recipe.Shine ?? Math.Clamp(2 / MathF.Pow(MathF.Max(maps.MeanRough, 0.1f), 4) - 2, 20, 400), maps.Glows, maps.HasHoles ? maps.Cutout : null)) { }

    /// <summary>The material as it is, to repeat along a surface or to lie on the places that a model has on it.</summary>
    /// <param name="data">Folder of the game's data, where the textures are written.</param>
    public static GameSkin Tiled(string path, SkinMaps maps, string data)
    {
        int size = maps.Size;
        return Painted(path, maps, size, (x, y) => maps.At(new((x + 0.5f) / size, (y + 0.5f) / size)), data, maps.IsSmooth);
    }

    /// <param name="at">What each pixel is made of.</param>
    /// <param name="isSmooth">The relief and the highlight are the same everywhere: four pixels hold them.</param>
    public static GameSkin Painted(string path, SkinMaps maps, int size, Func<int, int, Texel> at, string data, bool isSmooth = false)
    {
        var skin = new GameSkin(path, maps);
        var (diffuse, normal, mask, glow) = (new Raster(size, size), new Raster(size, size), new Raster(size, size), new Raster(size, size));
        Work.Rows(size, y =>
        {
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                var t = at(x, y);
                float smooth = 1 - Math.Clamp(t.Rough, 0, 1), shade = MathF.Pow(t.Occlusion, 0.8f);
                // A metal has no colour of its own under a light: it is dimmed, and what it shows comes from the reflection and the highlight.
                diffuse.Pixels[i] = new(t.Colour * (1 - 0.45f * t.Metal) * shade, maps.Recipe.Inner?.Cover ?? t.Opacity);
                float shine = float.Lerp(0.15f + 0.45f * smooth, 0.35f + 0.65f * smooth, t.Metal) * shade;
                normal.Pixels[i] = Raster.Unit(new(t.Normal * 0.5f + new Vector3(0.5f), shine));
                mask.Pixels[i] = new(new Vector3(float.Lerp(smooth * smooth, 0.4f + 0.6f * smooth, t.Metal) * shade), 1);
                glow.Pixels[i] = new(t.Glow, 1);
            }
        });
        BlockEncoder.Write(Path.Combine(data, skin.Colour), diffuse, BlockFormat.BC7);
        BlockEncoder.Write(Path.Combine(data, skin.Normals), isSmooth ? Raster.Plain(normal.Pixels[0]) : normal, BlockFormat.BC7, Raster.Unit);
        if (skin.CubemapPath != null) BlockEncoder.Write(Path.Combine(data, skin.Mask), mask, BlockFormat.BC1);
        if (skin.Glows) BlockEncoder.Write(Path.Combine(data, skin.Glow), glow, BlockFormat.BC1);
        if (skin.InnerLayer != null) BlockEncoder.Write(Path.Combine(data, skin.InnerLayer), Square(maps.InnerLayer, maps.Recipe.Size), BlockFormat.BC7);
        return skin;
    }

    /// <summary>The same textures, made before.</summary>
    /// <param name="shader">What the pictures said of the shader then: <see cref="Shader"/>.</param>
    public static GameSkin Again(string path, SkinRecipe recipe, Shader shader) => new(path, recipe, false, shader);

    /// <summary>What the shader takes from the pictures.</summary>
    public sealed record Shader(float Shine, bool Glows, float? Cutout);

    /// <summary>The texture of the base game, under the names of the material: the texture sets of the plugin, which cannot know, find something under each of them.</summary>
    public static GameSkin InPlaceOf(string path, SkinRecipe recipe, GameFiles files, string data)
    {
        var skin = new GameSkin(path, recipe, true, new(80, false, null));
        string colour = TexturePath.Of(recipe.Fallback), normals = TexturePath.Of(recipe.Fallback + "_n");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(data, skin.Colour)));
        File.WriteAllBytes(Path.Combine(data, skin.Colour), files.Read(colour) ?? throw new InvalidOperationException($"{colour} is not a texture of the base game"));
        if (files.Read(normals) is { } relief) File.WriteAllBytes(Path.Combine(data, skin.Normals), relief);
        else BlockEncoder.Write(Path.Combine(data, skin.Normals), Raster.Plain(new(0.5f, 0.5f, 1, 0.2f)), BlockFormat.BC7);
        if (recipe.Cubemap != null) BlockEncoder.Write(Path.Combine(data, skin.Mask), Raster.Plain(new(0, 0, 0, 1)), BlockFormat.BC1);
        if (recipe.Glow != null) BlockEncoder.Write(Path.Combine(data, skin.Glow), Raster.Plain(new(0, 0, 0, 1)), BlockFormat.BC1);
        if (recipe.Inner != null) BlockEncoder.Write(Path.Combine(data, path + "_i.dds"), Raster.Plain(new(0, 0, 0, 1)), BlockFormat.BC7);
        return skin;
    }

    static Raster Square(Raster picture, int most)
    {
        int size = Math.Min(most, (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(4, Math.Max(picture.Width, picture.Height))));
        var square = new Raster(size, size);
        Work.Rows(size, y => { for (int x = 0; x < size; x++) square.Pixels[y * size + x] = picture.At(new((x + 0.5f) / size, (y + 0.5f) / size)); });
        return square;
    }
}
