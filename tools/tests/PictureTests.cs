using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using CastleScenery;

namespace CastleTests;

/// <summary>What <see cref="Picture.Look"/> draws of blocks before the eyes.</summary>
public class PictureTests
{
    const int Size = 100;
    static readonly Vector3 Red = new(1, 0, 0), Green = new(0, 1, 0);

    [Fact]
    public void Near_things_hide_far_ones_and_look_larger()
    {
        // The same block twice, straight ahead then four times as far on the right.
        var (near, far) = (Block(new(0, 200, 0), Red), Block(new(300, 800, 0), Green));
        var seen = Look(near, far, Block(new(0, 1200, 0), Green));
        Assert.Equal("red", seen(50, 50));
        int Width(string colour) => Enumerable.Range(0, Size).Count(x => seen(x, 50) == colour);
        Assert.InRange(Width("red"), 3 * Width("green"), 6 * Width("green"));
    }

    [Fact]
    public void What_is_behind_the_eyes_is_not_drawn_and_what_passes_by_them_is_cut()
    {
        var seen = Look(Block(new(0, -200, 0), Red));
        Assert.All(Enumerable.Range(0, Size), x => Assert.Equal("nothing", seen(x, 50)));
        // A floor under the eyes that starts behind them.
        seen = Look(ThemedRoom.Mesh(Solid.Box(new(-500, -500, -60), new(500, 5000, -50)).ToArray()).Parts[0]);
        Assert.Equal(("nothing", "white"), (seen(50, 20), seen(50, 95)));
    }

    static MeshPart Block(Vector3 at, Vector3 tint)
    {
        var part = ThemedRoom.Mesh(Solid.Box(at - new Vector3(20), at + new Vector3(20)).ToArray()).Parts[0];
        return part with { Tint = Enumerable.Repeat(tint, part.Corners.Length).ToArray() };
    }

    /// From the origin towards the north.
    static Func<int, int, string> Look(params MeshPart[] parts)
    {
        var picture = new Picture(Size, Size);
        picture.Look(parts, new TextureReader(null), Vector3.Zero, Vector3.UnitY, 90, (0, 0, Size, Size));
        string file = Path.Combine(Path.GetTempPath(), $"bsc-look-{Guid.NewGuid()}.png");
        try
        {
            picture.Save(file);
            var rows = Rows(File.ReadAllBytes(file));
            return (x, y) =>
            {
                var (r, g, b) = (rows[y * (1 + 3 * Size) + 1 + 3 * x], rows[y * (1 + 3 * Size) + 2 + 3 * x], rows[y * (1 + 3 * Size) + 3 + 3 * x]);
                return r > 60 && g > 60 && b > 60 ? "white" : r > 60 ? "red" : g > 60 ? "green" : "nothing";
            };
        }
        finally { File.Delete(file); }
    }

    /// The rows of a picture as <see cref="Picture.Save"/> writes it: one block of data, no filter.
    static byte[] Rows(byte[] png)
    {
        int at = 8;
        while (System.Text.Encoding.ASCII.GetString(png, at + 4, 4) != "IDAT") at += 12 + BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
        using var packed = new ZLibStream(new MemoryStream(png, at + 8, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at))), CompressionMode.Decompress);
        using var rows = new MemoryStream();
        packed.CopyTo(rows);
        return rows.ToArray();
    }
}
