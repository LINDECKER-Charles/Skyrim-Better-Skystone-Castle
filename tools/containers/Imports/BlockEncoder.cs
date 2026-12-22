using System.Numerics;
using System.Text;

namespace CastleContainers;

enum BlockFormat
{
    /// Colour alone, half a byte per pixel.
    BC1,
    /// Colour and alpha, one byte per pixel.
    BC7,
}

/// <summary>Writes the textures of the game: compressed by blocks of 4 x 4 pixels, with all their mipmaps.</summary>
static class BlockEncoder
{
    /// <param name="mean">What becomes of the mean of four pixels in a mipmap: <see cref="Raster.Unit"/> for normals.</param>
    public static void Write(string file, Raster picture, BlockFormat format, Func<Vector4, Vector4> mean = null)
    {
        if (picture.Width < 4 || picture.Height < 4 || !BitOperations.IsPow2(picture.Width) || !BitOperations.IsPow2(picture.Height))
            throw new InvalidOperationException($"{file}: {picture.Width} x {picture.Height} is not made of powers of two, from 4");
        var levels = new List<Raster> { picture };
        while (levels[^1].Width > 1 || levels[^1].Height > 1) levels.Add(levels[^1].Half(mean));
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        using var dds = new BinaryWriter(File.Create(file));
        Header(dds, picture, format, levels.Count);
        foreach (var level in levels) dds.Write(Encode(level, format));
    }

    static int BlockBytes(BlockFormat format) => format == BlockFormat.BC7 ? 16 : 8;

    static void Header(BinaryWriter dds, Raster picture, BlockFormat format, int levels)
    {
        dds.Write(Encoding.ASCII.GetBytes("DDS "));
        dds.Write(124);
        dds.Write(0x1 | 0x2 | 0x4 | 0x1000 | 0x20000 | 0x80000); // caps, height, width, pixel format, mipmap count, linear size
        dds.Write(picture.Height);
        dds.Write(picture.Width);
        dds.Write(picture.Width / 4 * (picture.Height / 4) * BlockBytes(format));
        dds.Write(0);
        dds.Write(levels);
        for (int i = 0; i < 11; i++) dds.Write(0);
        dds.Write(32);
        dds.Write(0x4); // the format is named by four letters
        dds.Write(Encoding.ASCII.GetBytes(format == BlockFormat.BC1 ? "DXT1" : "DX10"));
        for (int i = 0; i < 5; i++) dds.Write(0);
        dds.Write(0x1000 | 0x8 | 0x400000); // a texture, with mipmaps
        for (int i = 0; i < 4; i++) dds.Write(0);
        if (format != BlockFormat.BC7) return;
        dds.Write(98); // BC7, colours as they are written
        dds.Write(3); // two dimensions
        dds.Write(0);
        dds.Write(1);
        dds.Write(0);
    }

    static byte[] Encode(Raster level, BlockFormat format)
    {
        int across = Math.Max(1, (level.Width + 3) / 4), down = Math.Max(1, (level.Height + 3) / 4), each = BlockBytes(format);
        var bytes = new byte[across * down * each];
        Work.Rows(down, y =>
        {
            Span<Vector4> block = stackalloc Vector4[16];
            for (int x = 0; x < across; x++)
            {
                for (int i = 0; i < 16; i++)
                    block[i] = Vector4.Clamp(level.Pixels[Math.Min(4 * y + i / 4, level.Height - 1) * level.Width + Math.Min(4 * x + i % 4, level.Width - 1)], Vector4.Zero, Vector4.One) * 255;
                var into = bytes.AsSpan((y * across + x) * each, each);
                if (format == BlockFormat.BC1) Bc1(block, into);
                else Bc7(block, into);
            }
        });
        return bytes;
    }

    /// The two ends of the segment that runs through the colours of a block.
    static (Vector4 Low, Vector4 High) Segment(ReadOnlySpan<Vector4> block)
    {
        var mean = Vector4.Zero;
        foreach (var c in block) mean += c;
        mean /= 16;
        var axis = Vector4.Zero;
        foreach (var c in block) if ((c - mean).LengthSquared() > axis.LengthSquared()) axis = c - mean;
        if (axis.LengthSquared() < 1e-6f) return (mean, mean);
        for (int turn = 0; turn < 6; turn++) // The main axis, by powers of the covariance.
        {
            var next = Vector4.Zero;
            foreach (var c in block) next += Vector4.Dot(c - mean, axis) * (c - mean);
            if (next.LengthSquared() < 1e-9f) break;
            axis = Vector4.Normalize(next);
        }
        axis = Vector4.Normalize(axis);
        float low = float.MaxValue, high = float.MinValue;
        foreach (var c in block)
        {
            float at = Vector4.Dot(c - mean, axis);
            (low, high) = (MathF.Min(low, at), MathF.Max(high, at));
        }
        return (Clamped(mean + low * axis), Clamped(mean + high * axis));
    }

    static Vector4 Clamped(Vector4 c) => Vector4.Clamp(c, Vector4.Zero, new(255));

    /// Best ends for the weights chosen, by least squares. False when all the weights are the same.
    static bool Refit(ReadOnlySpan<Vector4> block, ReadOnlySpan<float> weights, out Vector4 low, out Vector4 high)
    {
        float aa = 0, ab = 0, bb = 0;
        Vector4 a = Vector4.Zero, b = Vector4.Zero;
        for (int i = 0; i < 16; i++)
        {
            float t = weights[i], s = 1 - t;
            (aa, ab, bb) = (aa + s * s, ab + s * t, bb + t * t);
            a += s * block[i];
            b += t * block[i];
        }
        float d = aa * bb - ab * ab;
        (low, high) = (Vector4.Zero, Vector4.Zero);
        if (MathF.Abs(d) < 1e-4f) return false;
        low = Clamped((bb * a - ab * b) / d);
        high = Clamped((aa * b - ab * a) / d);
        return true;
    }

    static readonly int[] Weights4 = [0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64];

    /// Mode 6 of BC7: one segment, 7 bits per channel and one shared by the channels of an end, 16 steps.
    static void Bc7(ReadOnlySpan<Vector4> block, Span<byte> into)
    {
        var (low, high) = Segment(block);
        Span<int> steps = stackalloc int[16], best = stackalloc int[16];
        Span<float> weights = stackalloc float[16];
        var (bestLow, bestHigh, bestP, least) = (Vector4.Zero, Vector4.Zero, 0, float.MaxValue);
        for (int turn = 0; turn < 3; turn++)
        {
            bool better = false;
            for (int p = 0; p < 4; p++)
            {
                var (a, b) = (Ends(low, p & 1), Ends(high, p >> 1));
                float error = Steps(block, a * 2 + new Vector4(p & 1), b * 2 + new Vector4(p >> 1), steps);
                if (error >= least) continue;
                (bestLow, bestHigh, bestP, least, better) = (a, b, p, error, true);
                steps.CopyTo(best);
            }
            if (!better) break;
            for (int i = 0; i < 16; i++) weights[i] = Weights4[best[i]] / 64f;
            if (!Refit(block, weights, out low, out high)) break;
        }
        if (best[0] >= 8) // The first step is written on 3 bits: its highest one must be zero.
        {
            (bestLow, bestHigh, bestP) = (bestHigh, bestLow, bestP >> 1 | (bestP & 1) << 1);
            for (int i = 0; i < 16; i++) best[i] = 15 - best[i];
        }
        UInt128 bits = 1u << 6;
        int at = 7;
        for (int c = 0; c < 4; c++)
        {
            bits |= (UInt128)(uint)bestLow[c] << at;
            bits |= (UInt128)(uint)bestHigh[c] << at + 7;
            at += 14;
        }
        bits |= (UInt128)(uint)(bestP & 1) << 63 | (UInt128)(uint)(bestP >> 1) << 64;
        at = 65;
        for (int i = 0; i < 16; i++)
        {
            bits |= (UInt128)(uint)best[i] << at;
            at += i == 0 ? 3 : 4;
        }
        for (int i = 0; i < 16; i++) into[i] = (byte)(bits >> 8 * i);
    }

    static Vector4 Ends(Vector4 c, int p)
    {
        var half = (c - new Vector4(p)) / 2;
        return Vector4.Clamp(new(MathF.Round(half.X), MathF.Round(half.Y), MathF.Round(half.Z), MathF.Round(half.W)), Vector4.Zero, new(127));
    }

    /// Nearest of the 16 steps for each pixel, and the error left.
    static float Steps(ReadOnlySpan<Vector4> block, Vector4 a, Vector4 b, Span<int> steps)
    {
        var along = b - a;
        float length = along.LengthSquared(), error = 0;
        for (int i = 0; i < 16; i++)
        {
            int guess = length < 1e-6f ? 0 : Math.Clamp((int)MathF.Round(Vector4.Dot(block[i] - a, along) / length * 15), 0, 15);
            float least = float.MaxValue;
            for (int s = Math.Max(0, guess - 1); s <= Math.Min(15, guess + 1); s++)
            {
                float off = (block[i] - (a + along * (Weights4[s] / 64f))).LengthSquared();
                if (off < least) (least, steps[i]) = (off, s);
            }
            error += least;
        }
        return error;
    }

    static void Bc1(ReadOnlySpan<Vector4> pixels, Span<byte> into)
    {
        Span<Vector4> block = stackalloc Vector4[16];
        for (int i = 0; i < 16; i++) block[i] = pixels[i] with { W = 0 };
        var (low, high) = Segment(block);
        Span<float> weights = stackalloc float[16];
        float least = float.MaxValue;
        for (int turn = 0; turn < 3; turn++)
        {
            ushort first = Pack(high), second = Pack(low);
            if (first < second) (first, second) = (second, first);
            uint steps = 0;
            float error = 0;
            var (a, b) = (Unpack(first), Unpack(second));
            for (int i = 0; i < 16; i++)
            {
                float near = float.MaxValue;
                int pick = 0;
                for (int s = 0; s < (first == second ? 1 : 4); s++) // Equal ends change the meaning of the steps: only the first is safe.
                {
                    float t = s switch { 0 => 0, 1 => 1, 2 => 1 / 3f, _ => 2 / 3f };
                    float off = (block[i] - Vector4.Lerp(a, b, t)).LengthSquared();
                    if (off < near) (near, pick, weights[i]) = (off, s, 1 - t);
                }
                error += near;
                steps |= (uint)pick << 2 * i;
            }
            if (error >= least) break;
            least = error;
            BitConverter.TryWriteBytes(into, first);
            BitConverter.TryWriteBytes(into[2..], second);
            BitConverter.TryWriteBytes(into[4..], steps);
            if (!Refit(block, weights, out low, out high)) break;
        }
    }

    static ushort Pack(Vector4 c) => (ushort)((int)MathF.Round(c.X * 31 / 255) << 11 | (int)MathF.Round(c.Y * 63 / 255) << 5 | (int)MathF.Round(c.Z * 31 / 255));

    static Vector4 Unpack(ushort c)
    {
        int r = c >> 11, g = c >> 5 & 63, b = c & 31;
        return new(r << 3 | r >> 2, g << 2 | g >> 4, b << 3 | b >> 2, 0);
    }
}
