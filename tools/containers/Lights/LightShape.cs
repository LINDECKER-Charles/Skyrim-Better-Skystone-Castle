using System.Numerics;

namespace CastleContainers.Lights;

/// <summary>A model made of light.</summary>
/// <param name="Box">What the crosshair meets and people walk through, as two opposite corners.</param>
sealed record LightModel(IReadOnlyList<LightShape> Shapes, (Vector3 Low, Vector3 High) Box);

/// <summary>A shape that gives its own light: the effect shader draws its texture times the colour of each corner, whatever the lights of the
/// room are.</summary>
/// <param name="Texture">Path from textures\, with the extension.</param>
/// <param name="IsAdded">Added to what is behind it instead of covering it, and drawn from both sides: beams, stars and halos. Black then shows nothing, and the order in which two of them are drawn does not matter.</param>
sealed record LightShape(string Name, string Texture, bool IsAdded, float Brightness = 1)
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

    /// <summary>A picture around its middle.</summary>
    /// <param name="right">From the middle to its right side, seen from the front.</param>
    /// <param name="up">From the middle to its top.</param>
    public void AddSprite(Vector3 middle, Vector3 right, Vector3 up, Region region, Vector3 colour)
    {
        var lowLeft = middle - right - up;
        var (across, height) = (2 * right, 2 * up);
        int a = Add(lowLeft, new(region.Left, region.Bottom), colour), b = Add(lowLeft + across, new(region.Right, region.Bottom), colour);
        int c = Add(lowLeft + across + height, new(region.Right, region.Top), colour), d = Add(lowLeft + height, new(region.Left, region.Top), colour);
        AddTriangle(a, b, c);
        AddTriangle(a, c, d);
    }

    /// <summary>A band of light along a line.</summary>
    /// <param name="side">Half of the width of the band, towards its left.</param>
    /// <param name="profile">Its picture from side to side, the same all along.</param>
    public void AddBand(IReadOnlyList<Vector3> line, Vector3 side, Region profile, Func<int, Vector3> colour)
    {
        float u = (profile.Left + profile.Right) / 2;
        for (int i = 0; i < line.Count; i++)
        {
            int left = Add(line[i] + side, new(u, profile.Top), colour(i)), right = Add(line[i] - side, new(u, profile.Bottom), colour(i));
            if (i == 0) continue;
            AddTriangle(left - 2, right - 2, right);
            AddTriangle(left - 2, right, left);
        }
    }
}

/// <summary>Part of a picture, from 0 to 1, from its top left.</summary>
readonly record struct Region(float Left, float Top, float Right, float Bottom);
