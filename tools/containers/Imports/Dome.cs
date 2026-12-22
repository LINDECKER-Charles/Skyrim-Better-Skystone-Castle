using System.Numerics;

namespace CastleContainers;

/// <summary>A dome of sky seen from inside, that gives its own light: its middle at the origin. Its picture is round, the zenith in its middle and +y at its
/// top, so that it has no seam and no pinch: a material with a "sky" is such a picture. Nothing collides with it.</summary>
/// <param name="Skin">Material of assets/materials, whose colour is the picture.</param>
/// <param name="Reach">How far down it goes, in degrees from the zenith: 90 is the horizon. The same as the one of the "sky" of the material.</param>
/// <param name="Brightness">1 shows the picture as it is.</param>
sealed record Dome(string Skin, float Radius, float Reach = 104, float Brightness = 1)
{
    const int Rings = 16, Sides = 48;
    /// Radius of the picture on its texture: its last pixel is not mixed with the opposite edge.
    public const float Edge = 0.499f;

    public void Check(string file)
    {
        if (Skin == null || Radius <= 0 || Brightness <= 0) throw new InvalidOperationException($"{file}: a dome needs a skin, and a radius and a brightness above zero");
        if (Reach is not (> 0 and < 180)) throw new InvalidOperationException($"{file}: the \"reach\" of a dome goes from 0 to 180 degrees, neither of them");
    }

    public Model Shape()
    {
        var (corners, uvs, faces) = (new List<Vector3>(), new List<Vector2>(), new List<int>());
        for (int ring = 0; ring <= Rings; ring++)
            for (int side = 0; side <= Sides; side++)
            {
                float down = (float)ring / Rings, around = side * MathF.Tau / Sides, fromZenith = down * Reach * MathF.PI / 180;
                corners.Add(Radius * new Vector3(MathF.Sin(fromZenith) * MathF.Sin(around), MathF.Sin(fromZenith) * MathF.Cos(around), MathF.Cos(fromZenith)));
                uvs.Add(new(0.5f + Edge * down * MathF.Sin(around), 0.5f - Edge * down * MathF.Cos(around)));
                if (ring == 0 || side == 0) continue;
                int here = corners.Count - 1, above = here - Sides - 1;
                if (ring > 1) faces.AddRange([above - 1, here, above]);
                faces.AddRange([above - 1, here - 1, here]);
            }
        return new(corners.ToArray(), corners.Select(c => -Vector3.Normalize(c)).ToArray(), uvs.ToArray(), faces.ToArray());
    }
}

/// <summary>How a panorama of the whole sky (longitude across, latitude down) becomes the round picture of a dome.</summary>
/// <param name="Reach">How far down the picture goes, in degrees from the zenith.</param>
/// <param name="Elevation">Height above the horizon of +y, in degrees, where the middle of the panorama goes.</param>
/// <param name="Roll">Degrees by which the panorama is turned around its own middle: 90 stands its equator upright.</param>
/// <param name="Fade">Degrees from the zenith between which the picture goes dark. Never when left out.</param>
sealed record Sky(float Reach = 104, float Elevation = 0, float Roll = 0, float[] Fade = null)
{
    public string Problem => Reach is not (> 0 and < 180) ? "the \"reach\" of a sky goes from 0 to 180 degrees, neither of them"
        : Fade is { } f && (f.Length != 2 || f[0] < 0 || f[0] >= f[1]) ? "the \"fade\" of a sky needs two angles, the smaller one first" : null;

    /// <summary>The round picture. Four places are looked at for each pixel: the stars are small.</summary>
    public Raster Round(Raster panorama, int size)
    {
        var round = new Raster(size, size);
        Work.Rows(size, y =>
        {
            for (int x = 0; x < size; x++)
            {
                var sum = Vector4.Zero;
                foreach (var (dx, dy) in new[] { (0.25f, 0.25f), (0.75f, 0.25f), (0.25f, 0.75f), (0.75f, 0.75f) }) sum += At(panorama, new Vector2(x + dx, y + dy) / size);
                round.Pixels[y * size + x] = sum / 4;
            }
        });
        return round;
    }

    Vector4 At(Raster panorama, Vector2 uv)
    {
        var from = (uv - new Vector2(0.5f)) / Dome.Edge;
        float fromZenith = from.Length() * Reach;
        float light = Fade is { } f ? Math.Clamp((f[1] - fromZenith) / (f[1] - f[0]), 0, 1) : 1;
        if (fromZenith > 180 || light <= 0) return Vector4.UnitW;
        var (sin, cos) = MathF.SinCos(Radians(fromZenith));
        var side = from.LengthSquared() < 1e-12f ? Vector2.Zero : Vector2.Normalize(from);
        var towards = new Vector3(sin * side.X, -sin * side.Y, cos);

        var (lift, height) = MathF.SinCos(Radians(Elevation));
        var (tilt, flat) = MathF.SinCos(Radians(Roll));
        var middle = new Vector3(0, height, lift);
        var (right, up) = (Vector3.UnitX, new Vector3(0, -lift, height));
        var (across, above) = (flat * right + tilt * up, flat * up - tilt * right);
        float longitude = MathF.Atan2(Vector3.Dot(towards, across), Vector3.Dot(towards, middle)), latitude = MathF.Asin(Math.Clamp(Vector3.Dot(towards, above), -1, 1));
        // The panorama closes on itself across, never up and down.
        float down = Math.Clamp(0.5f - latitude / MathF.PI, 0.5f / panorama.Height, 1 - 0.5f / panorama.Height);
        var colour = panorama.At(new(0.5f + longitude / MathF.Tau, down)) * (light * light * (3 - 2 * light));
        return colour with { W = 1 };
    }

    static float Radians(float degrees) => degrees * MathF.PI / 180;
}
