using System.Numerics;
using System.Text.Json.Serialization;

namespace CastleContainers;

/// <summary>A drawing of ours carved or laid into a material that repeats: gold fillets in marble, bronze in basalt, runes in slate. It covers the texture once.</summary>
/// <param name="Map">Picture. Red: how much of the other material shows. Green: the height, black deep and white high. Blue: the light that reaches the place, white for all of it.</param>
/// <param name="Skin">Material that is laid in. Left out: the first one is only carved.</param>
/// <param name="Relief">Pixels of the texture between the lowest and the highest place.</param>
/// <param name="Repeat">Times the material that is laid in repeats for one of the texture.</param>
/// <param name="Glow">Light that the laid in part gives by itself: red, green, blue.</param>
sealed record Pattern(string Map, string Skin = null, float Relief = 0, int Repeat = 1, float[] Glow = null)
{
    [JsonIgnore] public string Problem =>
        Map == null ? "a pattern needs a \"map\"" :
        Repeat < 1 ? "the \"repeat\" of a pattern is a whole number, from 1" :
        Glow is { Length: not 3 } ? "the \"glow\" of a pattern needs three numbers" : null;
}

/// <summary>A pattern whose drawing is read.</summary>
/// <param name="map">Its drawing.</param>
/// <param name="laid">Pictures of the material that is laid in. Null: there is none.</param>
sealed class DrawnPattern(Pattern pattern, Raster map, SkinMaps laid)
{
    public int Width => Math.Max(map.Width, map.Height);
    public bool Glows => pattern.Glow != null;

    /// <param name="plain">What the first material is made of there.</param>
    /// <param name="step">Distance between two pixels of the texture that is made.</param>
    public Texel Over(Texel plain, Vector2 uv, float step)
    {
        var here = map.At(uv);
        var made = laid == null || here.X <= 0 ? plain : Mixed(plain, laid.At(uv * pattern.Repeat), here.X);
        // Three rows of three places: a height written on eight bits is a staircase, seen from too near.
        float Height(int x, int y) => map.At(uv + new Vector2(x, y) * step).Y;
        float across = 0, down = 0;
        if (pattern.Relief != 0)
            for (int side = -1; side <= 1; side++)
            {
                float weight = side == 0 ? 0.25f : 0.125f;
                across += weight * (Height(1, side) - Height(-1, side));
                down += weight * (Height(side, 1) - Height(side, -1));
            }
        var normal = made.Normal - new Vector3(across, down, 0) * pattern.Relief;
        var glow = Glows ? Vector3.Clamp(new Vector3(pattern.Glow[0], pattern.Glow[1], pattern.Glow[2]) * here.X, Vector3.Zero, Vector3.One) : Vector3.Zero;
        return made with { Normal = Vector3.Normalize(normal), Occlusion = made.Occlusion * here.Z, Glow = Vector3.Max(made.Glow, glow) };
    }

    static Texel Mixed(Texel a, Texel b, float share) => new(Vector3.Lerp(a.Colour, b.Colour, share), float.Lerp(a.Metal, b.Metal, share), float.Lerp(a.Rough, b.Rough, share),
        float.Lerp(a.Occlusion, b.Occlusion, share), Vector3.Lerp(a.Normal, b.Normal, share), Vector3.Lerp(a.Glow, b.Glow, share), a.Opacity);
}
