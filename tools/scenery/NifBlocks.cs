using System.Text;

namespace CastleScenery;

/// <summary>The blocks of a model, from its bytes: for what the library that reads the rest gives no access to.</summary>
sealed class NifBlocks
{
    readonly byte[] bytes;
    readonly int[] starts;
    readonly string[] texts;

    public NifBlocks(byte[] bytes)
    {
        this.bytes = bytes;
        using var header = AtByte(Array.IndexOf(bytes, (byte)'\n') + 1);
        header.ReadUInt32(); // version
        header.ReadByte(); // endianness
        header.ReadUInt32(); // user version
        var kinds = new string[header.ReadUInt32()];
        header.ReadUInt32(); // stream version
        for (int i = 0; i < 3; i++) header.ReadBytes(header.ReadByte()); // author, export script and tool
        var names = Enumerable.Range(0, header.ReadUInt16()).Select(_ => LongText(header)).ToArray();
        for (int i = 0; i < kinds.Length; i++) kinds[i] = names[header.ReadUInt16() & 0x7FFF];
        Kinds = kinds;
        var sizes = kinds.Select(_ => (int)header.ReadUInt32()).ToArray();
        texts = new string[header.ReadUInt32()];
        header.ReadUInt32(); // longest text
        for (int i = 0; i < texts.Length; i++) texts[i] = LongText(header);
        Skip(header, 4); // groups

        starts = new int[kinds.Length];
        for (int i = 0, at = (int)header.BaseStream.Position; i < kinds.Length; at += sizes[i++]) starts[i] = at;
    }

    /// <summary>The type of each block, by its number.</summary>
    public IReadOnlyList<string> Kinds { get; }

    /// <summary>The numbers of the blocks of a type.</summary>
    public IEnumerable<int> Of(string kind) => Enumerable.Range(0, Kinds.Count).Where(i => Kinds[i] == kind);

    /// <summary>A reader at the start of a block.</summary>
    public BinaryReader At(int block) => AtByte(starts[block]);

    /// <summary>Reads the number of a text, and gives that text. Empty when there is none.</summary>
    public string Text(BinaryReader reader) => reader.ReadInt32() is >= 0 and var number ? texts[number] : "";

    /// <summary>Reads how many items follow, and goes past them.</summary>
    public static void Skip(BinaryReader reader, int width)
    {
        uint count = reader.ReadUInt32(); // Read first: it moves the position too.
        reader.BaseStream.Position += width * count;
    }

    BinaryReader AtByte(int position)
    {
        var reader = new BinaryReader(new MemoryStream(bytes, false));
        reader.BaseStream.Position = position;
        return reader;
    }

    static string LongText(BinaryReader reader) => Encoding.Latin1.GetString(reader.ReadBytes((int)reader.ReadUInt32()));
}
