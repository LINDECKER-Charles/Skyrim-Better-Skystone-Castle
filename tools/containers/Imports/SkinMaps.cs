using System.Numerics;

namespace CastleContainers;

/// <summary>What a point of a surface is made of, as the PBR pictures say.</summary>
readonly record struct Texel(Vector3 Colour, float Metal, float Rough, float Occlusion, Vector3 Normal, Vector3 Glow, float Opacity);

/// <summary>The pictures of a material, read.</summary>
sealed class SkinMaps
{
    readonly Raster colour, normal, rough, metal, metalRough, occlusion, glow, opacity;
    readonly OwnMaterial own;
    readonly DrawnPattern pattern;
    readonly Vector3 mean;
    readonly bool normalUp, masked;
    readonly Vector3 tint;

    /// <param name="read">Bytes of a picture that the recipe names.</param>
    /// <param name="own">Material of the model, used where the recipe names no picture.</param>
    /// <param name="laid">Pictures of the material that the pattern of the recipe lays in.</param>
    public SkinMaps(SkinRecipe recipe, Func<string, byte[]> read, OwnMaterial own = null, SkinMaps laid = null)
    {
        (Recipe, this.own) = (recipe, own ?? OwnMaterial.None);
        Raster Named(string picture) => picture == null ? null : Sized(Raster.Read(read(picture), picture));
        Raster Owned(string map) => own?.Picture(map) is { } bytes ? Sized(Raster.Read(bytes, $"{map} of {own.Name}")) : null;
        Raster Sized(Raster picture)
        {
            var taken = recipe.Crop == null ? picture : picture.Cropped(recipe.Crop);
            return recipe.Sky == null ? taken.Towards(Math.Max(4, recipe.Size / recipe.Repeat)) : recipe.Sky.Round(taken, recipe.Size);
        }

        (colour, occlusion, glow, opacity) = (Named(recipe.Colour) ?? Owned("colour"), Named(recipe.Occlusion) ?? Owned("occlusion"), Named(recipe.Glow) ?? Owned("glow"), Named(recipe.Opacity));
        (normal, normalUp) = recipe.Normal != null ? (Named(recipe.Normal), recipe.NormalUp) : (Owned("normal"), true);
        (rough, metal) = (Named(recipe.Roughness?.Picture), Named(recipe.Metalness?.Picture));
        if (recipe.Roughness == null || recipe.Metalness == null) metalRough = Owned("metalRough");
        masked = opacity == null && this.own.Cutout != null;
        tint = (recipe.Tint is { } t ? new Vector3(t[0], t[1], t[2]) : Vector3.One) * (recipe.Colour == null ? this.own.Colour : Vector3.One);
        InnerLayer = Named(recipe.Inner?.Picture)?.Map(c => c * (recipe.Inner.Tint is { } i ? new Vector4(i[0], i[1], i[2], 1) : Vector4.One));
        if (recipe.Contrast != 1 && colour != null) mean = Rgb(colour.Mean());
        if (recipe.Pattern is { } drawn) pattern = new(drawn, Raster.Read(read(drawn.Map), drawn.Map).Towards(recipe.Size), laid);
        Glows = pattern?.Glows == true || glow != null || recipe.Flames != null || this.own.Glow != Vector3.Zero && recipe.IsOwn;
        MeanRough = rough?.Mean().X ?? recipe.Roughness?.Number ?? (metalRough?.Mean().Y ?? 1) * this.own.Rough;
    }

    public SkinRecipe Recipe { get; }
    public Raster InnerLayer { get; }
    public bool Glows { get; }
    public bool HasHoles => opacity != null || masked;
    /// Alpha below which it is cut out.
    public float Cutout => masked ? own.Cutout.Value : 0.5f;
    public float MeanRough { get; }

    /// <summary>Width of the textures: a power of two that holds the largest picture, within what the recipe asks.</summary>
    public int Size => Math.Min(Recipe.Size, (int)BitOperations.RoundUpToPowerOf2((uint)new[] { colour, normal, metalRough, rough, metal, glow, opacity }.Where(r => r != null)
        .Select(r => Math.Max(r.Width, r.Height) * Recipe.Repeat).Append(pattern?.Width ?? 4).Max()));

    /// <summary>Its relief and its highlight are the same everywhere: a texture of four pixels says it all.</summary>
    public bool IsSmooth => normal == null && metalRough == null && rough == null && metal == null && occlusion == null && Recipe.Engraving == null && pattern == null;

    public Texel At(Vector2 uv)
    {
        var at = uv * Recipe.Repeat;
        var plain = Repeated(Recipe.Upright ? new(at.Y, at.X) : at);
        if (Recipe.Upright) plain = plain with { Normal = new(plain.Normal.Y, plain.Normal.X, plain.Normal.Z) };
        if (Recipe.Engraving is { } e)
        {
            float line = e.LineAt(plain.Colour);
            plain = plain with { Colour = Vector3.Lerp(new(e.Ground[0], e.Ground[1], e.Ground[2]), new(e.Line[0], e.Line[1], e.Line[2]), line), Metal = line };
        }
        return pattern == null ? plain : pattern.Over(plain, uv, 1f / Size);
    }

    Texel Repeated(Vector2 uv)
    {
        var c = colour?.At(uv) ?? Vector4.One;
        if (Recipe.Contrast != 1) c = new(mean + (Rgb(c) - mean) * Recipe.Contrast, c.W);
        var mr = metalRough?.At(uv) ?? Vector4.One; // glTF: green is the roughness and blue the metalness.
        var n = normal == null ? Vector3.UnitZ : Rgb(normal.At(uv)) * 2 - Vector3.One;
        if (normalUp) n.Y = -n.Y;
        return new(Vector3.Clamp(Rgb(c) * tint, Vector3.Zero, Vector3.One), metal?.At(uv).X ?? Recipe.Metalness?.Number ?? mr.Z * own.Metal, rough?.At(uv).X ?? Recipe.Roughness?.Number ?? mr.Y * own.Rough,
            occlusion?.At(uv).X ?? 1, n, GlowAt(uv), opacity?.At(uv).X ?? (masked ? c.W : 1));
    }

    /// <summary>The light that a point gives, from 0 to 1.</summary>
    public float BrightnessAt(Vector2 uv) => At(uv).Glow is var g ? MathF.Max(g.X, MathF.Max(g.Y, g.Z)) : 0;

    Vector3 GlowAt(Vector2 uv)
    {
        if (Recipe.Flames is { } flames) return flames.Light(colour == null ? Vector3.One : Rgb(colour.At(uv)));
        if (glow == null && !(own.Glow != Vector3.Zero && Recipe.IsOwn)) return Vector3.Zero;
        var given = glow == null ? Vector3.One : Rgb(glow.At(uv));
        return Vector3.Clamp(Recipe.Glow == null ? given * own.Glow : given, Vector3.Zero, Vector3.One);
    }

    static Vector3 Rgb(Vector4 c) => new(c.X, c.Y, c.Z);
}
