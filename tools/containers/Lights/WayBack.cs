using System.Numerics;

namespace CastleContainers.Lights;

/// <summary>The star that waits out in the world, where a journey lands the player, to bring them back: a crystal under a beam that shows it from
/// afar, its middle at the origin. The player points at it and walks through it. Its one picture is painted here too.</summary>
static class WayBack
{
    public const string Model = @"meshes\BSC\Sky\WayBack.nif", Picture = @"textures\BSC\Sky\Lights.dds";

    /// Places of the lights in their picture, a little inside so that the smaller copies do not mix them.
    static readonly Region Star = Cell(0, 0, 2), Halo = Cell(2, 0, 2), Ring = Cell(0, 2, 2), Beam = Cell(2, 2, 1), Thread = Cell(3, 2, 1), Plain = new(0.80f, 0.80f, 0.95f, 0.95f);

    static readonly Vector3 Ice = new(0.42f, 0.66f, 1), Light = Vector3.Lerp(Ice, Vector3.One, 0.25f);

    /// Length of the thread under the crystal, down to the ring on the ground, and of the beam above it.
    const float Foot = 90, Sky = 1400;

    public static void Write(MeshWriter writer, string data, Action<string> built)
    {
        Lights().Write(Path.Combine(data, Picture));
        built(Picture);
        writer.Write(Path.GetFileNameWithoutExtension(Model), Build(), Path.Combine(data, Model));
        built(Model);
    }

    public static LightModel Build()
    {
        string texture = Picture;
        var gem = new LightShape("Gem", texture, false, 1.6f);
        AddGem(gem, 9, 24);
        var glow = new LightShape("Glow", texture, true, 1.2f);
        foreach (var side in new[] { Vector3.UnitX, Vector3.UnitY })
        {
            glow.AddSprite(Vector3.Zero, side * 46, Vector3.UnitZ * 46, Halo, Ice * 0.55f);
            glow.AddSprite(Vector3.Zero, side * 62, Vector3.UnitZ * 62, Star, Light * 0.8f);
            glow.AddBand([new(0, 0, Sky), new(0, 0, Sky / 2), Vector3.Zero], side * 14, Beam, i => Ice * (0.22f * i));
        }
        // The thread dies away towards its foot.
        foreach (var side in new[] { Vector3.UnitX, Vector3.UnitY })
            glow.AddBand([Vector3.Zero, Vector3.Zero - Foot * 0.5f * Vector3.UnitZ, Vector3.Zero - Foot * Vector3.UnitZ], side * 6, Thread, i => Ice * 0.8f * (1 - 0.38f * i));
        glow.AddSprite(new(0, 0, 2 - Foot), Vector3.UnitX * 44, Vector3.UnitY * 44, Ring, Ice * 0.8f);
        return new([gem, glow], (new(-16, -16, -30), new(16, 16, 30)));
    }

    /// Six sides, two points, each face its own shade.
    static void AddGem(LightShape shape, float radius, float half)
    {
        var plain = (new Vector2(Plain.Left, Plain.Top) + new Vector2(Plain.Right, Plain.Bottom)) / 2;
        for (int side = 0; side < 6; side++)
        {
            Vector3 Edge(int i) => new(radius * MathF.Cos(i * MathF.PI / 3), radius * MathF.Sin(i * MathF.PI / 3), half * 0.25f);
            foreach (int end in new[] { 1, -1 })
            {
                var corners = new[] { Edge(side), Edge(side + 1), new Vector3(0, 0, end * half) };
                if (end < 0) (corners[0], corners[1]) = (corners[1], corners[0]);
                float shade = (side % 3) switch { 0 => 1, 1 => 0.72f, _ => 0.5f } * (end > 0 ? 1 : 0.7f);
                var ids = corners.Select(c => shape.Add(c, plain, Light * shade)).ToArray();
                shape.AddTriangle(ids[0], ids[1], ids[2]);
            }
        }
    }

    static Region Cell(int column, int row, int size)
    {
        const float Quarter = 0.25f, Inside = 0.008f;
        return new(column * Quarter + Inside, row * Quarter + Inside, (column + size) * Quarter - Inside, (row + size) * Quarter - Inside);
    }

    /// <summary>A star with four rays, a halo, a ring, two profiles of bands and plain white.</summary>
    static Canvas Lights() => new Canvas(1024, 1024).Paint((x, y) =>
    {
        var at = new Vector2(x + 0.5f, y + 0.5f) / 1024;
        Vector2 In(Region r) => new((at.X - r.Left) / (r.Right - r.Left) * 2 - 1, (at.Y - r.Top) / (r.Bottom - r.Top) * 2 - 1);
        static float Fade(float edge) => Smooth((1 - edge) / 0.25f);
        float light = 0;
        if (at.X < 0.5f && at.Y < 0.5f)
        {
            var p = In(Star);
            float off = p.Length();
            float Ray(Vector2 q) => MathF.Exp(-MathF.Abs(q.Y) / (0.012f + 0.030f * MathF.Max(0, 1 - MathF.Abs(q.X)))) * MathF.Pow(MathF.Max(0, 1 - MathF.Abs(q.X)), 2.2f);
            var turned = new Vector2(p.X + p.Y, p.X - p.Y) * 0.7071f;
            light = (MathF.Exp(-off * off / 0.0062f) + 0.34f * MathF.Exp(-off / 0.13f) + 0.75f * (Ray(p) + Ray(new(p.Y, p.X))) + 0.20f * (Ray(turned * 1.9f) + Ray(new Vector2(turned.Y, turned.X) * 1.9f))) * Fade(off);
        }
        else if (at.Y < 0.5f)
        {
            float off = In(Halo).Length();
            light = MathF.Exp(-off * off / 0.10f) * Fade(off);
        }
        else if (at.X < 0.5f)
        {
            float off = In(Ring).Length();
            light = (0.9f * Line((off - 0.80f) * 60, 1) + 0.55f * Line((off - 0.66f) * 60, 0.5f) + 0.28f * MathF.Exp(-MathF.Abs(off - 0.80f) / 0.06f)) * Fade(off);
        }
        else if (at.Y < 0.75f)
        {
            float off = MathF.Abs(In(at.X < 0.75f ? Beam : Thread).Y);
            light = at.X < 0.75f ? (0.55f * MathF.Exp(-off * off / 0.10f) + 0.45f * MathF.Exp(-off * off / 0.006f)) * Fade(off) : (MathF.Exp(-off * off / 0.030f) + 0.22f * MathF.Exp(-off / 0.3f)) * Fade(off);
        }
        else if (at.X > 0.77f && at.Y > 0.77f) light = 1;
        return Vector3.One * MathF.Min(light, 1);
    });

    /// A line of light: 1 within its width, soft on its sides.
    static float Line(float distance, float width) => Smooth(1 - (MathF.Abs(distance) - width * 0.5f) / (width * 0.9f));

    static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
