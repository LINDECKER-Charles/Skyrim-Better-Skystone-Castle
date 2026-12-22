using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace CastleScenery;

/// <summary>Reads, straight from the bytes of a model of Skyrim SE, where its textures lie on its shapes, and nothing else: thousands of models a second,
/// where the full reader needs a tenth of a second each. Shapes that bend, older formats and shaders of light are left out.</summary>
static class TextureLayout
{
    const uint SkyrimSE = 100;

    public readonly record struct Shape(string Texture, Vector3[] Corners, Vector2[] TextureAt);

    /// <returns>Empty when the file is of another format.</returns>
    public static IReadOnlyList<Shape> Of(byte[] model)
    {
        int at = Array.IndexOf(model, (byte)'\n') + 1;
        at += 4 + 1 + 4; // version, order of the bytes, version of the game
        int blocks = Int(ref at);
        if (UInt(ref at) != SkyrimSE) return [];
        for (int i = 0; i < 3; i++) at += 1 + model[at]; // author and tools
        var kinds = new string[BinaryPrimitives.ReadUInt16LittleEndian(model.AsSpan(at))];
        at += 2;
        for (int i = 0; i < kinds.Length; i++) kinds[i] = Text(ref at);
        var kindOf = new int[blocks];
        for (int i = 0; i < blocks; i++, at += 2) kindOf[i] = BinaryPrimitives.ReadUInt16LittleEndian(model.AsSpan(at)) & 0x7FFF;
        var starts = new int[blocks + 1];
        for (int i = 0; i < blocks; i++) starts[i + 1] = starts[i] + Int(ref at);
        int strings = Int(ref at);
        at += 4;
        for (int i = 0; i < strings; i++) at += 4 + BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(at));
        at += 4 + 4 * BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(at)); // groups
        int first = at;

        var found = new List<Shape>();
        for (int block = 0; block < blocks; block++)
            if (kinds[kindOf[block]] is "BSTriShape" or "BSLODTriShape" or "BSMeshLODTriShape" or "BSSubIndexTriShape" && Read(first + starts[block]) is { } shape) found.Add(shape);
        return found;

        Shape? Read(int at)
        {
            Named(ref at);
            at += 4 + 12 + 36; // flags, place, turn
            float scale = Float(ref at);
            at += 4 + 16; // collision, bounds
            int skin = Int(ref at), shader = Int(ref at);
            at += 4;
            ulong layout = BinaryPrimitives.ReadUInt64LittleEndian(model.AsSpan(at));
            at += 8;
            int triangles = BinaryPrimitives.ReadUInt16LittleEndian(model.AsSpan(at)), points = BinaryPrimitives.ReadUInt16LittleEndian(model.AsSpan(at + 2)), size = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(at + 4));
            at += 8;
            const ulong HasTexture = 2ul << 44;
            if (size == 0 || skin >= 0 || (layout & HasTexture) == 0 || TextureOf(shader) is not var (texture, repeat)) return null;
            int stride = (int)(layout & 0xF) * 4, uv = (int)(layout >> 8 & 0xF) * 4, faces = at + stride * points;
            var (corners, places) = (new Vector3[3 * triangles], new Vector2[3 * triangles]);
            for (int i = 0; i < corners.Length; i++)
            {
                int point = at + stride * BinaryPrimitives.ReadUInt16LittleEndian(model.AsSpan(faces + 2 * i));
                corners[i] = new Vector3(BinaryPrimitives.ReadSingleLittleEndian(model.AsSpan(point)), BinaryPrimitives.ReadSingleLittleEndian(model.AsSpan(point + 4)), BinaryPrimitives.ReadSingleLittleEndian(model.AsSpan(point + 8))) * scale;
                places[i] = new Vector2((float)BinaryPrimitives.ReadHalfLittleEndian(model.AsSpan(point + uv)), (float)BinaryPrimitives.ReadHalfLittleEndian(model.AsSpan(point + uv + 2))) * repeat;
            }
            return new(texture, corners, places);
        }

        (string Texture, Vector2 Repeat)? TextureOf(int shader)
        {
            if (shader < 0 || kinds[kindOf[shader]] != "BSLightingShaderProperty") return null;
            int at = first + starts[shader] + 4; // its type
            Named(ref at);
            at += 8 + 8; // flags, shift of the texture
            var repeat = new Vector2(Float(ref at), Float(ref at));
            int set = Int(ref at);
            if (set < 0 || kinds[kindOf[set]] != "BSShaderTextureSet") return null;
            at = first + starts[set] + 4;
            string texture = Text(ref at).Trim();
            return texture == "" ? null : (TextureCheck.TexturePath(texture[Math.Max(0, texture.IndexOf(@"textures\", StringComparison.OrdinalIgnoreCase))..]), repeat);
        }

        void Named(ref int at)
        {
            at += 4;
            at += 4 + 4 * BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(at)) + 4; // what hangs on it, its clock
        }

        int Int(ref int at) => BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan((at += 4) - 4));
        uint UInt(ref int at) => BinaryPrimitives.ReadUInt32LittleEndian(model.AsSpan((at += 4) - 4));
        float Float(ref int at) => BinaryPrimitives.ReadSingleLittleEndian(model.AsSpan((at += 4) - 4));
        string Text(ref int at)
        {
            int length = Int(ref at);
            return Encoding.Latin1.GetString(model, (at += length) - length, length).TrimEnd('\0');
        }
    }
}
