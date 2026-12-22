using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CastleContainers;

/// <summary>A PBR material turned into what the shaders of the game read. File of assets/materials. Every picture is "source/file" of assets/sources.json.</summary>
/// <param name="Colour">Colour picture. Left out: the pictures and colours of the model that is dressed.</param>
/// <param name="Normal">Normal map, green down (DirectX), as the game has it.</param>
/// <param name="NormalUp">The normal map has its green up (OpenGL, glTF).</param>
/// <param name="Roughness">Picture, or a number from 0 to 1; as <paramref name="Metalness"/>.</param>
/// <param name="Glow">What gives light by itself.</param>
/// <param name="Opacity">White where there is something, black where there are holes. Pieces of our own are cut out there, not what a texture set dresses.</param>
/// <param name="Crop">Part of the pictures that is taken: x, y, width and height, as shares of them.</param>
/// <param name="Fallback">Colour texture of the base game that takes its place when a source is missing: path under textures, without the extension.</param>
/// <param name="Size">Width and height of the textures, a power of two. Smaller pictures give smaller textures.</param>
/// <param name="Tint">Multiplies the colour: red, green, blue.</param>
/// <param name="Contrast">How far the colours are from their mean: 1 leaves them, less evens them out.</param>
/// <param name="Repeat">Times the pictures repeat within the texture: smaller stones or boards on a piece of the game, whose own places on the texture cannot change.</param>
/// <param name="Upright">The pictures are laid on their side: boards that lie in them stand on the wall.</param>
/// <param name="Tile">Units covered by one repeat, on a shape without its own places on the texture.</param>
/// <param name="Cubemap">What is reflected: texture of the base game, same form as the fallback. None: no reflection.</param>
/// <param name="Reflection">Strength of the reflection. The game has 0.4 on its polished stone and 1 to 1.5 on its bronze.</param>
/// <param name="Shine">Sharpness of the highlight. Worked out from the roughness when left out.</param>
/// <param name="Specular">Strength of the highlight.</param>
/// <param name="GlowStrength">Strength of the glow.</param>
/// <param name="Flames">The lightest parts of the colour picture give light: the white flames of a chandelier.</param>
/// <param name="Sky">The pictures are panoramas of the whole sky, made round for a <see cref="Dome"/>.</param>
/// <param name="Engraving">The colour picture is a print, whose ink becomes metal in a plain ground.</param>
/// <param name="Inner">A second layer seen through the first: crystal, ice, stained glass, deep polished stone.</param>
sealed record SkinRecipe(string Colour = null, string Normal = null, bool NormalUp = false, Level Roughness = null, Level Metalness = null, string Occlusion = null, string Glow = null,
    string Opacity = null, float[] Crop = null, string Fallback = null, int Size = 1024, float[] Tint = null, float Tile = 128, string Cubemap = null, float Reflection = 1,
    float? Shine = null, float Specular = 1, float GlowStrength = 2, Inner Inner = null, Sky Sky = null, Engraving Engraving = null, Flames Flames = null,
    float Contrast = 1, int Repeat = 1, bool Upright = false, Pattern Pattern = null)
{
    public static SkinRecipe Load(string file)
    {
        var skin = JsonSerializer.Deserialize<SkinRecipe>(File.ReadAllText(file), Recipe.Format);
        Exception Wrong(string what) => new InvalidOperationException($"{Path.GetFileName(file)}: {what}");
        if (!BitOperations.IsPow2(skin.Size) || skin.Size is < 4 or > 4096) throw Wrong("\"size\" is a power of two up to 4096");
        if (skin.Tint is { Length: not 3 } || skin.Inner?.Tint is { Length: not 3 }) throw Wrong("\"tint\" needs three numbers");
        if (skin.Tile <= 0) throw Wrong("\"tile\" must be above zero");
        if (skin.Crop is { } c && (c.Length != 4 || c[0] < 0 || c[1] < 0 || c[2] <= 0 || c[3] <= 0 || c[0] + c[2] > 1.0001f || c[1] + c[3] > 1.0001f)) throw Wrong("\"crop\" needs x, y, width and height, inside the picture that goes from 0 to 1");
        if (skin.Pictures.Any() && skin.Fallback == null) throw Wrong("a material that names pictures needs a \"fallback\", a texture of the base game for who does not have them");
        if (skin.Inner != null && (skin.Inner.Picture == null || skin.Colour == null)) throw Wrong("an inner layer needs a picture, under a material that has a colour picture");
        if (skin.Sky?.Problem is { } astray) throw Wrong(astray);
        if (skin.Engraving != null && (skin.Engraving.Problem != null || skin.Colour == null)) throw Wrong(skin.Engraving.Problem ?? "an engraving needs a \"colour\", the print");
        if (skin.Flames is { } f && (f.Above is not (> 0 and < 1) || f.Tint is { Length: not 3 } || skin.Glow != null || skin.Inner != null)) throw Wrong("\"flames\" need \"above\", between 0 and 1, and three numbers in \"tint\", without a \"glow\" nor an inner layer");
        if (skin.Contrast < 0 || skin.Repeat < 1) throw Wrong("\"contrast\" starts at 0 and \"repeat\", a whole number, at 1");
        if (skin.Pattern is { } drawn && (drawn.Problem != null || skin.Colour == null)) throw Wrong(drawn.Problem ?? "a pattern needs a material that has a colour picture");
        if (skin.Glow != null && skin.Inner != null) throw Wrong("a shape has one shader: it cannot glow and have an inner layer");
        return skin;
    }

    /// <summary>It dresses models in their own pictures, and is no texture by itself.</summary>
    [JsonIgnore] public bool IsOwn => Colour == null;
    [JsonIgnore] public string CubemapPath => Cubemap == null ? null : TexturePath.Of(Cubemap);
    [JsonIgnore] public IEnumerable<string> Pictures => new[] { Colour, Normal, Roughness?.Picture, Metalness?.Picture, Occlusion, Glow, Opacity, Inner?.Picture, Pattern?.Map }.Where(p => p != null);
}

/// <summary>The layer under the surface, that slides with the eye: multilayer parallax of the game.</summary>
/// <param name="Picture">Its colour.</param>
/// <param name="Depth">Thickness of what lies above it. The game has 5 to 500.</param>
/// <param name="Refraction">How much the relief of the surface bends it. The game has 0.2 to 1.</param>
/// <param name="Repeat">How many times it repeats for one of the surface.</param>
/// <param name="Cover">Share of the surface colour, from 0 to 1, that hides it: alpha of the colour texture.</param>
sealed record Inner(string Picture, float Depth = 50, float Refraction = 0.3f, float Repeat = 1, float Cover = 0.5f, float[] Tint = null);

/// <summary>The part of the colour picture that gives light by itself.</summary>
/// <param name="Above">Its darkest channel is above this, from 0 to 1.</param>
/// <param name="Tint">Colour of the light: red, green, blue. The one of a candle when left out.</param>
sealed record Flames(float Above, float[] Tint = null)
{
    public Vector3 Light(Vector3 colour) => MathF.Min(colour.X, MathF.Min(colour.Y, colour.Z)) < Above ? Vector3.Zero : Tint is { } t ? new(t[0], t[1], t[2]) : new(1, 0.72f, 0.38f);
}

/// <summary>Turns a print into metal lines in a plain ground.</summary>
/// <param name="Line">Colour of the metal: red, green, blue.</param>
/// <param name="Ground">Colour of what lies between the lines.</param>
/// <param name="Ink">How dark the print is, from 0 to 1, where it is all ink.</param>
/// <param name="Paper">How light it is where there is no ink.</param>
sealed record Engraving(float[] Line, float[] Ground, float Ink = 0.35f, float Paper = 0.75f)
{
    [JsonIgnore] public string Problem => Line is not { Length: 3 } || Ground is not { Length: 3 } ? "an engraving needs three numbers in \"line\" and in \"ground\"" : Ink >= Paper ? "the \"ink\" of an engraving is darker than its \"paper\"" : null;

    /// <returns>1 in the middle of a line, 0 between them.</returns>
    public float LineAt(Vector3 print) => Math.Clamp((Paper - Vector3.Dot(print, new(0.3f, 0.59f, 0.11f))) / (Paper - Ink), 0, 1);
}

/// <summary>A picture, or one number for the whole of it.</summary>
[JsonConverter(typeof(Reader))]
sealed record Level(string Picture, float Number)
{
    sealed class Reader : JsonConverter<Level>
    {
        public override Level Read(ref Utf8JsonReader json, Type type, JsonSerializerOptions options) => json.TokenType switch
        {
            JsonTokenType.String => new(json.GetString(), 0),
            JsonTokenType.Number when json.GetSingle() is >= 0 and <= 1 and var number => new(null, number),
            _ => throw new JsonException("a picture or a number from 0 to 1 is expected"),
        };

        public override void Write(Utf8JsonWriter json, Level value, JsonSerializerOptions options)
        {
            if (value.Picture != null) json.WriteStringValue(value.Picture);
            else json.WriteNumberValue(value.Number);
        }
    }
}
