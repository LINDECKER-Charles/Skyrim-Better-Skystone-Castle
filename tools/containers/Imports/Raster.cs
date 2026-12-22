using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CastleContainers;

/// <summary>A picture in memory: four numbers per pixel, from 0 to 1, as they are written in the file (no conversion to linear light).</summary>
sealed class Raster(int width, int height, Vector4[] pixels)
{
    public int Width => width;
    public int Height => height;
    public Vector4[] Pixels => pixels;

    public Raster(int width, int height) : this(width, height, new Vector4[width * height]) { }

    /// <summary>One colour everywhere, as small as a texture can be.</summary>
    public static Raster Plain(Vector4 colour) => new(4, 4, Enumerable.Repeat(colour, 16).ToArray());

    /// <summary>Reads a PNG, JPEG or TIFF, of 8 or 16 bits, with the decoder of Windows.</summary>
    public static Raster Read(byte[] file, string name)
    {
        try
        {
            using var stream = new MemoryStream(Bare(file));
            var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
            var flat = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            var bytes = new byte[flat.PixelWidth * flat.PixelHeight * 4];
            flat.CopyPixels(bytes, flat.PixelWidth * 4, 0);
            var pixels = new Vector4[flat.PixelWidth * flat.PixelHeight];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Vector4(bytes[4 * i + 2], bytes[4 * i + 1], bytes[4 * i], bytes[4 * i + 3]) / 255;
            return new(flat.PixelWidth, flat.PixelHeight, pixels);
        }
        // Everything that the decoder says of a damaged file, or of one that is no picture.
        catch (Exception problem) when (problem is NotSupportedException or FormatException or IOException or ArgumentException or OverflowException or System.Runtime.InteropServices.COMException)
        {
            throw new InvalidOperationException($"{name} is not a picture that can be read: {problem.Message}", problem);
        }
    }

    /// A JPEG without its notes (EXIF, Photoshop, colour profile): the decoder of Windows refuses the whole picture when it does not like one of them.
    static byte[] Bare(byte[] file)
    {
        if (file is not [0xFF, 0xD8, ..]) return file;
        var bare = new List<byte>(file.Length) { 0xFF, 0xD8 };
        int at = 2;
        while (at + 4 <= file.Length && file[at] == 0xFF && file[at + 1] != 0xDA)
        {
            int end = Math.Min(file.Length, at + 2 + (file[at + 2] << 8 | file[at + 3]));
            bool isNote = file[at + 1] is >= 0xE1 and <= 0xED or 0xFE; // 0xEE says how the colours are written.
            if (!isNote) bare.AddRange(file.AsSpan(at, end - at));
            at = end;
        }
        bare.AddRange(file.AsSpan(at));
        return bare.ToArray();
    }

    /// <summary>Colour at a place of the texture, that repeats, between the four nearest pixels.</summary>
    public Vector4 At(Vector2 uv)
    {
        float x = (uv.X - MathF.Floor(uv.X)) * width - 0.5f, y = (uv.Y - MathF.Floor(uv.Y)) * height - 0.5f;
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        Vector4 Pixel(int px, int py) => pixels[(py + height) % height * width + (px + width) % width];
        return Vector4.Lerp(Vector4.Lerp(Pixel(x0, y0), Pixel(x0 + 1, y0), x - x0), Vector4.Lerp(Pixel(x0, y0 + 1), Pixel(x0 + 1, y0 + 1), x - x0), y - y0);
    }

    /// <param name="part">x, y, width and height, as shares of the picture.</param>
    public Raster Cropped(float[] part)
    {
        int left = (int)MathF.Round(part[0] * width), top = (int)MathF.Round(part[1] * height);
        int across = Math.Clamp((int)MathF.Round(part[2] * width), 1, width - left), down = Math.Clamp((int)MathF.Round(part[3] * height), 1, height - top);
        var cropped = new Raster(across, down);
        for (int y = 0; y < down; y++) Array.Copy(pixels, (top + y) * width + left, cropped.Pixels, y * across, across);
        return cropped;
    }

    /// <summary>Half the size, each pixel the mean of four.</summary>
    /// <param name="mean">What becomes of the mean: a normal gets its length back.</param>
    public Raster Half(Func<Vector4, Vector4> mean = null)
    {
        var half = new Raster(Math.Max(1, width / 2), Math.Max(1, height / 2));
        Work.Rows(half.Height, y =>
        {
            for (int x = 0; x < half.Width; x++)
            {
                int x1 = Math.Min(2 * x + 1, width - 1), y1 = Math.Min(2 * y + 1, height - 1);
                var sum = (pixels[2 * y * width + 2 * x] + pixels[2 * y * width + x1] + pixels[y1 * width + 2 * x] + pixels[y1 * width + x1]) / 4;
                half.Pixels[y * half.Width + x] = mean == null ? sum : mean(sum);
            }
        });
        return half;
    }

    /// <summary>Halved while it stays at least as large as asked, both ways: what is left to shrink is less than half.</summary>
    public Raster Towards(int size)
    {
        var picture = this;
        while (picture.Width >= 2 * size && picture.Height >= 2 * size) picture = picture.Half();
        return picture;
    }

    public Raster Map(Func<Vector4, Vector4> change)
    {
        var changed = new Raster(width, height);
        Work.Rows(height, y => { for (int i = y * width; i < (y + 1) * width; i++) changed.Pixels[i] = change(pixels[i]); });
        return changed;
    }

    public Vector4 Mean()
    {
        var sum = Vector4.Zero;
        foreach (var pixel in pixels) sum += pixel;
        return sum / pixels.Length;
    }

    /// <summary>Normal written in a pixel, given back its length.</summary>
    public static Vector4 Unit(Vector4 pixel)
    {
        var n = new Vector3(pixel.X, pixel.Y, pixel.Z) * 2 - Vector3.One;
        n = n.LengthSquared() < 1e-8f ? Vector3.UnitZ : Vector3.Normalize(n);
        return new(n * 0.5f + new Vector3(0.5f), pixel.W);
    }
}

/// <summary>Shares the work between some of the processors: the player may be in the game meanwhile.</summary>
static class Work
{
    static readonly ParallelOptions Some = new() { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 3) };
    public static void Rows(int count, Action<int> row) => Parallel.For(0, count, Some, row);
}
