using System.Numerics;
using System.Text;

namespace CastleContainers.Charts;

/// <summary>A picture being painted: red, green and blue, 1 being the brightest that a texture holds. It is written as BC7 with its smaller
/// copies: dark blues show bands in the older formats.</summary>
sealed class Canvas
{
    public int Width { get; }
    public int Height { get; }
    readonly Vector3[] pixels;

    public Canvas(int width, int height)
    {
        (Width, Height, pixels) = (width, height, new Vector3[width * height]);
    }

    public Vector3 this[int x, int y]
    {
        get => pixels[y * Width + x];
        set => pixels[y * Width + x] = value;
    }

    /// <summary>Paints every pixel, many rows at once.</summary>
    public Canvas Paint(Func<int, int, Vector3> colour)
    {
        Parallel.For(0, Height, y =>
        {
            for (int x = 0; x < Width; x++) this[x, y] = colour(x, y);
        });
        return this;
    }

    Canvas Halved()
    {
        var half = new Canvas(Math.Max(4, Width / 2), Math.Max(4, Height / 2));
        return half.Paint((x, y) => (this[2 * x, 2 * y] + this[2 * x + 1, 2 * y] + this[2 * x, 2 * y + 1] + this[2 * x + 1, 2 * y + 1]) / 4);
    }

    public void Write(string file)
    {
        if (Width % 4 != 0 || Height % 4 != 0) throw new InvalidOperationException($"{file}: a picture needs a width and a height that are multiples of 4");
        var levels = new List<Canvas> { this };
        while (levels[^1].Width % 8 == 0 && levels[^1].Height % 8 == 0) levels.Add(levels[^1].Halved());

        using var bytes = new MemoryStream();
        using (var dds = new BinaryWriter(bytes, Encoding.ASCII, leaveOpen: true))
        {
            dds.Write(Encoding.ASCII.GetBytes("DDS "));
            dds.Write(124);
            dds.Write(0x1 | 0x2 | 0x4 | 0x1000 | 0x20000 | 0x80000); // caps, height, width, pixel format, mipmap count, linear size
            dds.Write(Height);
            dds.Write(Width);
            dds.Write(Width * Height);
            dds.Write(0); // depth
            dds.Write(levels.Count);
            for (int i = 0; i < 11; i++) dds.Write(0);
            dds.Write(32);
            dds.Write(0x4); // the format is named by four letters
            dds.Write(Encoding.ASCII.GetBytes("DX10"));
            for (int i = 0; i < 5; i++) dds.Write(0);
            dds.Write(0x1000 | 0x8 | 0x400000); // a texture with mipmaps
            for (int i = 0; i < 4; i++) dds.Write(0);
            foreach (int field in new[] { 98, 3, 0, 1, 0 }) dds.Write(field); // BC7, two dimensions, no flag, one picture
            foreach (var level in levels) dds.Write(level.Packed());
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllBytes(file, bytes.ToArray());
    }

    byte[] Packed()
    {
        var packed = new byte[Width * Height];
        Parallel.For(0, Height / 4, row =>
        {
            var block = new Vector3[16];
            for (int column = 0; column < Width / 4; column++)
            {
                for (int i = 0; i < 16; i++) block[i] = Vector3.Clamp(this[4 * column + i % 4, 4 * row + i / 4], Vector3.Zero, Vector3.One) * 255;
                Bc7.Pack(block, packed.AsSpan((row * (Width / 4) + column) * 16, 16));
            }
        });
        return packed;
    }
}

/// <summary>The one mode of BC7 that suits smooth pictures: two colours for a block of 4 x 4, and sixteen steps between them.</summary>
static class Bc7
{
    static readonly int[] Weights = [0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64];

    /// <param name="pixels">Sixteen opaque colours, from 0 to 255.</param>
    public static void Pack(ReadOnlySpan<Vector3> pixels, Span<byte> block)
    {
        var (first, last) = Ends(pixels);
        var (a, aBit) = Quantized(first);
        var (b, bBit) = Quantized(last);
        var (from, to) = (Whole(a, aBit), Whole(b, bBit));
        Span<int> steps = stackalloc int[16];
        for (int i = 0; i < 16; i++) steps[i] = Nearest(pixels[i], from, to);
        if (steps[0] >= 8) // The first step is written without its highest bit.
        {
            (a, b, aBit, bBit) = (b, a, bBit, aBit);
            for (int i = 0; i < 16; i++) steps[i] = 15 - steps[i];
        }

        UInt128 bits = 1 << 6;
        int at = 7;
        void Put(int value, int count)
        {
            bits |= (UInt128)(uint)value << at;
            at += count;
        }
        Put(a.R, 7); Put(b.R, 7); Put(a.G, 7); Put(b.G, 7); Put(a.B, 7); Put(b.B, 7);
        Put(127, 7); Put(127, 7); // opaque
        Put(aBit, 1); Put(bBit, 1);
        Put(steps[0], 3);
        for (int i = 1; i < 16; i++) Put(steps[i], 4);
        for (int i = 0; i < 16; i++) block[i] = (byte)(bits >> (8 * i) & 0xFF);
    }

    /// The two ends of the colours along the line that they spread on.
    static (Vector3 First, Vector3 Last) Ends(ReadOnlySpan<Vector3> pixels)
    {
        var (low, high, mean) = (pixels[0], pixels[0], Vector3.Zero);
        foreach (var p in pixels) (low, high, mean) = (Vector3.Min(low, p), Vector3.Max(high, p), mean + p / 16);
        var axis = high - low;
        if (axis.LengthSquared() < 0.01f) return (mean, mean);
        for (int round = 0; round < 4; round++)
        {
            var next = Vector3.Zero;
            foreach (var p in pixels) next += Vector3.Dot(p - mean, axis) * (p - mean);
            if (next.LengthSquared() < 1e-6f) break;
            axis = Vector3.Normalize(next);
        }
        axis = Vector3.Normalize(axis);
        var (least, most) = (float.MaxValue, float.MinValue);
        foreach (var p in pixels) (least, most) = (MathF.Min(least, Vector3.Dot(p - mean, axis)), MathF.Max(most, Vector3.Dot(p - mean, axis)));
        return (mean + least * axis, mean + most * axis);
    }

    /// Seven bits for each colour, and a lowest bit that the three share: the one that comes closest. The alpha of the block shares it too,
    /// 254 or 255: none of these pictures is cut out.
    static ((int R, int G, int B) Colour, int Bit) Quantized(Vector3 colour)
    {
        var (even, odd) = (Seven(colour, 0), Seven(colour, 1));
        return Vector3.DistanceSquared(Whole(even, 0), colour) < Vector3.DistanceSquared(Whole(odd, 1), colour) ? (even, 0) : (odd, 1);
    }

    static (int R, int G, int B) Seven(Vector3 colour, int bit)
    {
        int Of(float value) => Math.Clamp((int)MathF.Round((value - bit) / 2), 0, 127);
        return (Of(colour.X), Of(colour.Y), Of(colour.Z));
    }

    static Vector3 Whole((int R, int G, int B) colour, int bit) => new(colour.R * 2 + bit, colour.G * 2 + bit, colour.B * 2 + bit);

    static int Nearest(Vector3 pixel, Vector3 from, Vector3 to)
    {
        var (best, least) = (0, float.MaxValue);
        for (int i = 0; i < 16; i++)
        {
            float off = Vector3.DistanceSquared(pixel, Vector3.Lerp(from, to, Weights[i] / 64f));
            if (off < least) (best, least) = (i, off);
        }
        return best;
    }
}
