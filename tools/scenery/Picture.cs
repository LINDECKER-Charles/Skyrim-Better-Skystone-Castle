using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using Pfim;

namespace CastleScenery;

/// <summary>Draws models without the game nor a graphics card. Good enough to tell the front of a piece from its back.</summary>
sealed class Picture
{
    static readonly Vector3 Backdrop = new(0.10f, 0.11f, 0.14f);
    readonly int width, height;
    readonly Vector3[] colours;
    readonly float[] depths;

    public Picture(int width, int height)
    {
        (this.width, this.height) = (width, height);
        colours = Enumerable.Repeat(Backdrop, width * height).ToArray();
        depths = Enumerable.Repeat(float.PositiveInfinity, width * height).ToArray();
    }

    /// <summary>Draws a model as someone sees it who looks along a direction, scaled to fill a square.</summary>
    /// <param name="left">Position of the square in the picture.</param>
    /// <param name="turn">Pose of the model.</param>
    public void Draw(IReadOnlyList<MeshPart> parts, TextureReader textures, Matrix4x4 turn, Vector3 sight, int left, int top, int size)
    {
        sight = Vector3.Normalize(sight);
        var right = Vector3.Cross(sight, Vector3.UnitZ);
        right = right.Length() < 0.01f ? Vector3.UnitX : Vector3.Normalize(right); // From above or below, +X stays on the right.
        var up = Vector3.Cross(right, sight);
        Vector3 Seen(Vector3 p)
        {
            p = Vector3.Transform(p, turn);
            return new(Vector3.Dot(p, right), Vector3.Dot(p, up), Vector3.Dot(p, sight));
        }

        var shown = parts.Select(p => (Part: p, Corners: p.Corners.Select(Seen).ToArray())).ToList();
        var (low, high) = Solid.Bounds(shown.SelectMany(p => p.Corners));
        float scale = size * 0.94f / MathF.Max(MathF.Max(high.X - low.X, high.Y - low.Y), 1);
        var centre = (low + high) / 2;
        foreach (var (part, corners) in shown)
        {
            var texture = textures[part.Texture];
            for (int i = 0; i + 2 < corners.Length; i += 3)
            {
                Vector3 Placed(int c) => new(left + size / 2f + (corners[i + c].X - centre.X) * scale, top + size / 2f - (corners[i + c].Y - centre.Y) * scale, corners[i + c].Z);
                var normal = Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]);
                float light = normal.Length() < 1e-9f ? 0 : 0.3f + 0.7f * MathF.Abs(Vector3.Dot(Vector3.Normalize(normal), Vector3.Normalize(new Vector3(0.3f, 0.5f, -1))));
                Fill(Placed(0), Placed(1), Placed(2), part.TextureAt.AsSpan(i, 3), part.Tint[i], texture, light, part.HasHoles, new(left, top, left + size, top + size));
            }
        }
    }

    /// <summary>Draws what someone sees from a place, near things larger than far ones, in broad daylight.</summary>
    /// <param name="at">What they look at: the middle of the frame.</param>
    /// <param name="field">Width of what they see, in degrees.</param>
    public void Look(IReadOnlyList<MeshPart> parts, TextureReader textures, Vector3 eye, Vector3 at, float field, (int Left, int Top, int Right, int Bottom) frame)
    {
        const float Near = 16;
        var sun = Vector3.Normalize(new Vector3(0.4f, 0.7f, 0.9f));
        var sight = Vector3.Normalize(at - eye);
        var right = Vector3.Normalize(Vector3.Cross(sight, Vector3.UnitZ));
        var up = Vector3.Cross(right, sight);
        float scale = (frame.Right - frame.Left) / 2f / MathF.Tan(field * MathF.PI / 360);
        var shape = new List<(Vector3 Seen, Vector2 Texture)>();
        foreach (var part in parts)
        {
            var texture = textures[part.Texture];
            for (int i = 0; i + 2 < part.Corners.Length; i += 3)
            {
                var normal = Vector3.Cross(part.Corners[i + 1] - part.Corners[i], part.Corners[i + 2] - part.Corners[i]);
                float light = normal.Length() < 1e-9f ? 0 : 0.35f + 0.65f * MathF.Abs(Vector3.Dot(Vector3.Normalize(normal), sun));
                // What is behind the eye is cut off: it leaves three corners, four or none.
                shape.Clear();
                for (int c = 0; c < 3; c++)
                {
                    var (one, next) = (Seen(i + c), Seen(i + (c + 1) % 3));
                    if (one.Seen.Z >= Near) shape.Add(one);
                    if (one.Seen.Z >= Near == next.Seen.Z >= Near) continue;
                    float cut = (Near - one.Seen.Z) / (next.Seen.Z - one.Seen.Z);
                    shape.Add((Vector3.Lerp(one.Seen, next.Seen, cut), Vector2.Lerp(one.Texture, next.Texture, cut)));
                }
                for (int c = 1; c + 1 < shape.Count; c++)
                    Fill(Placed(shape[0].Seen), Placed(shape[c].Seen), Placed(shape[c + 1].Seen), [shape[0].Texture, shape[c].Texture, shape[c + 1].Texture], part.Tint[i], texture, light, part.HasHoles, frame);
            }

            (Vector3 Seen, Vector2 Texture) Seen(int corner)
            {
                var p = part.Corners[corner] - eye;
                return (new(Vector3.Dot(p, right), Vector3.Dot(p, up), Vector3.Dot(p, sight)), part.TextureAt[corner]);
            }
        }

        // The depth of a flat face runs straight across the picture as one over the distance.
        Vector3 Placed(Vector3 p) => new((frame.Left + frame.Right) / 2f + p.X / p.Z * scale, (frame.Top + frame.Bottom) / 2f - p.Y / p.Z * scale, -1 / p.Z);
    }

    void Fill(Vector3 a, Vector3 b, Vector3 c, ReadOnlySpan<Vector2> uv, Vector3 tint, Texture texture, float light, bool hasHoles, (int Left, int Top, int Right, int Bottom) frame)
    {
        float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
        if (MathF.Abs(area) < 1e-6f) return;
        int x0 = Math.Max(frame.Left, (int)MathF.Min(a.X, MathF.Min(b.X, c.X))), x1 = Math.Min(frame.Right - 1, (int)MathF.Max(a.X, MathF.Max(b.X, c.X)) + 1);
        int y0 = Math.Max(frame.Top, (int)MathF.Min(a.Y, MathF.Min(b.Y, c.Y))), y1 = Math.Min(frame.Bottom - 1, (int)MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float v = ((x + 0.5f - a.X) * (c.Y - a.Y) - (c.X - a.X) * (y + 0.5f - a.Y)) / area;
                float w = ((b.X - a.X) * (y + 0.5f - a.Y) - (x + 0.5f - a.X) * (b.Y - a.Y)) / area;
                if (v < 0 || w < 0 || v + w > 1) continue;
                float depth = a.Z + v * (b.Z - a.Z) + w * (c.Z - a.Z);
                int at = y * width + x;
                if (depth >= depths[at]) continue;
                var colour = texture.At(uv[0] + v * (uv[1] - uv[0]) + w * (uv[2] - uv[0]));
                if (hasHoles && colour.W < 0.4f) continue;
                depths[at] = depth;
                colours[at] = new Vector3(colour.X, colour.Y, colour.Z) * tint * light;
            }
    }

    public void Save(string file)
    {
        using var packed = new MemoryStream();
        using (var rows = new ZLibStream(packed, CompressionLevel.Fastest, true))
        {
            var row = new byte[1 + 3 * width]; // The first byte stands for "no filter".
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    var c = Vector3.Clamp(colours[y * width + x] * 1.5f, Vector3.Zero, Vector3.One) * 255;
                    (row[3 * x + 1], row[3 * x + 2], row[3 * x + 3]) = ((byte)c.X, (byte)c.Y, (byte)c.Z);
                }
                rows.Write(row);
            }
        }

        using var output = File.Create(file);
        output.Write(stackalloc byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 });
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        (header[8], header[9]) = (8, 2); // depth, colours without transparency
        Write(output, "IHDR", header);
        Write(output, "IDAT", packed.ToArray());
        Write(output, "IEND", Array.Empty<byte>());
    }

    static void Write(Stream output, string kind, byte[] data)
    {
        var chunk = Encoding.ASCII.GetBytes(kind).Concat(data).ToArray();
        var number = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        output.Write(number);
        output.Write(chunk);
        uint sum = uint.MaxValue;
        foreach (byte b in chunk)
        {
            sum ^= b;
            for (int i = 0; i < 8; i++) sum = (sum & 1) != 0 ? sum >> 1 ^ 0xEDB88320 : sum >> 1;
        }
        BinaryPrimitives.WriteUInt32BigEndian(number, ~sum);
        output.Write(number);
    }
}

/// <summary>Colours of a texture. A missing one is plain grey.</summary>
sealed class Texture
{
    public static readonly Texture Plain = new(1, 1, new[] { new Vector4(0.6f, 0.6f, 0.6f, 1) });
    readonly int width, height;
    readonly Vector4[] colours;

    public Texture(int width, int height, Vector4[] colours) => (this.width, this.height, this.colours) = (width, height, colours);

    public Vector4 At(Vector2 at) => colours[(int)((at.Y - MathF.Floor(at.Y)) * height) % height * width + (int)((at.X - MathF.Floor(at.X)) * width) % width];
}

sealed class TextureReader
{
    readonly GameFiles files;
    readonly Dictionary<string, Texture> known = new() { [""] = Texture.Plain };

    public TextureReader(GameFiles files) => this.files = files;

    public Texture this[string path]
    {
        get
        {
            if (!known.TryGetValue(path, out var texture)) known[path] = texture = files.Read(path) is { } bytes ? Read(bytes) : Texture.Plain;
            return texture;
        }
    }

    static Texture Read(byte[] bytes)
    {
        using var image = Pfimage.FromStream(new MemoryStream(bytes));
        int step = image.Format switch { ImageFormat.Rgba32 => 4, ImageFormat.Rgb24 => 3, ImageFormat.Rgb8 => 1, _ => 0 };
        if (step == 0) return Texture.Plain;
        var colours = new Vector4[image.Width * image.Height];
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                int at = y * image.Stride + x * step;
                float Channel(int c) => image.Data[at + Math.Min(c, step - 1)] / 255f;
                colours[y * image.Width + x] = new(Channel(2), Channel(1), Channel(0), step == 4 ? Channel(3) : 1);
            }
        return new(image.Width, image.Height, colours);
    }
}
