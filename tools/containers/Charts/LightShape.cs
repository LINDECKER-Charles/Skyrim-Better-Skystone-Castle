using System.Numerics;

namespace CastleContainers.Charts;

/// <summary>A shape that gives its own light: the effect shader draws its texture times the colour of each corner, whatever the lights of the
/// room are. Nothing collides with it.</summary>
/// <param name="Texture">Path from textures\, with the extension.</param>
/// <param name="IsAdded">Added to what is behind it instead of covering it: beams, stars and halos. Black then shows nothing, and the order in which two of them are drawn does not matter.</param>
/// <param name="HasTwoSides">Also drawn from behind.</param>
/// <param name="Cutout">Alpha below which the texture is cut out, 0 for never.</param>
sealed record LightShape(string Name, string Texture, bool IsAdded, bool HasTwoSides = true, float Brightness = 1, byte Cutout = 0)
{
    public List<Vector3> Corners { get; } = new();
    public List<Vector2> TextureAt { get; } = new();
    public List<Vector3> Colours { get; } = new();
    /// Three corners each, counterclockwise seen from the front.
    public List<int> Triangles { get; } = new();

    public int Add(Vector3 corner, Vector2 at, Vector3 colour)
    {
        Corners.Add(corner);
        TextureAt.Add(at);
        Colours.Add(colour);
        return Corners.Count - 1;
    }

    public void AddTriangle(int a, int b, int c) => Triangles.AddRange([a, b, c]);

    /// <summary>A picture between four corners.</summary>
    /// <param name="lowLeft">Seen from the front.</param>
    /// <param name="across">From its left side to its right side.</param>
    /// <param name="up">From its foot to its top.</param>
    public void AddPicture(Vector3 lowLeft, Vector3 across, Vector3 up, Region region, Vector3 colour, Vector3? colourAtTop = null)
    {
        var top = colourAtTop ?? colour;
        int a = Add(lowLeft, new(region.Left, region.Bottom), colour), b = Add(lowLeft + across, new(region.Right, region.Bottom), colour);
        int c = Add(lowLeft + across + up, new(region.Right, region.Top), top), d = Add(lowLeft + up, new(region.Left, region.Top), top);
        AddTriangle(a, b, c);
        AddTriangle(a, c, d);
    }

    /// <summary>A picture around its middle.</summary>
    public void AddSprite(Vector3 middle, Vector3 right, Vector3 up, Region region, Vector3 colour) => AddPicture(middle - right - up, 2 * right, 2 * up, region, colour);

    /// <summary>A band of light along a line.</summary>
    /// <param name="side">For each point, half of the width of the band, towards its left.</param>
    /// <param name="profile">Its picture from side to side, the same all along.</param>
    public void AddBand(IReadOnlyList<Vector3> line, Func<int, Vector3> side, Region profile, Func<int, Vector3> colour)
    {
        float u = (profile.Left + profile.Right) / 2;
        for (int i = 0; i < line.Count; i++)
        {
            int left = Add(line[i] + side(i), new(u, profile.Top), colour(i)), right = Add(line[i] - side(i), new(u, profile.Bottom), colour(i));
            if (i == 0) continue;
            AddTriangle(left - 2, right - 2, right);
            AddTriangle(left - 2, right, left);
        }
    }
}

/// <summary>Part of a picture, from 0 to 1, from its top left.</summary>
readonly record struct Region(float Left, float Top, float Right, float Bottom)
{
    public static readonly Region All = new(0, 0, 1, 1);
}
