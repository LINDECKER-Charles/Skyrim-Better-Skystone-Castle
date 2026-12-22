using System.Text;
using System.Text.Json;

namespace CastleContainers;

/// <summary>A texture of one colour, written as the game's own textures are: DXT5 (BC3), without mipmaps.</summary>
/// <param name="Size">Width and height in pixels, multiples of 4.</param>
/// <param name="Colour">Red, green, blue and alpha, from 0 to 255.</param>
sealed record TextureRecipe(int[] Size, int[] Colour)
{
    const int Block = 16, Header = 128;

    public static TextureRecipe Load(string file)
    {
        var recipe = JsonSerializer.Deserialize<TextureRecipe>(File.ReadAllText(file), Recipe.Format);
        if (recipe.Size is not { Length: 2 } || recipe.Size.Any(s => s < 4 || s % 4 != 0)) throw new InvalidOperationException($"{file}: \"size\" needs a width and a height, multiples of 4");
        if (recipe.Colour is not { Length: 4 } || recipe.Colour.Any(c => c is < 0 or > 255)) throw new InvalidOperationException($"{file}: \"colour\" needs red, green, blue and alpha, from 0 to 255");
        return recipe;
    }

    public void Write(string file)
    {
        var (width, height) = (Size[0], Size[1]);
        int blocks = width / 4 * (height / 4);
        using var bytes = new MemoryStream(Header + blocks * Block);
        using (var dds = new BinaryWriter(bytes, Encoding.ASCII, leaveOpen: true))
        {
            dds.Write(Encoding.ASCII.GetBytes("DDS "));
            dds.Write(124);
            dds.Write(0x1 | 0x2 | 0x4 | 0x1000 | 0x20000 | 0x80000); // caps, height, width, pixel format, mipmap count, linear size
            dds.Write(height);
            dds.Write(width);
            dds.Write(blocks * Block);
            dds.Write(0); // depth
            dds.Write(1); // mipmaps: the picture alone
            for (int i = 0; i < 11; i++) dds.Write(0);
            dds.Write(32);
            dds.Write(0x4); // the format is named by four letters
            dds.Write(Encoding.ASCII.GetBytes("DXT5"));
            for (int i = 0; i < 5; i++) dds.Write(0);
            dds.Write(0x1000); // a texture
            for (int i = 0; i < 4; i++) dds.Write(0);
            for (int i = 0; i < blocks; i++) WriteBlock(dds);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllBytes(file, bytes.ToArray());
    }

    /// Both ends of the alpha and of the colour are the colour itself, and every pixel takes the first end.
    void WriteBlock(BinaryWriter dds)
    {
        dds.Write((byte)Colour[3]);
        dds.Write((byte)Colour[3]);
        dds.Write(new byte[6]);
        ushort colour = (ushort)((Colour[0] >> 3) << 11 | (Colour[1] >> 2) << 5 | Colour[2] >> 3);
        dds.Write(colour);
        dds.Write(colour);
        dds.Write(0);
    }
}
