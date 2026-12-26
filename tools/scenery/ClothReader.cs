using System.Numerics;

namespace CastleScenery;

/// <summary>Reads how the animation that a model holds moves the shapes that its bones carry: the cloth of a banner. The points that such a shape keeps in the file are those of
/// the hand that made it, not where the game draws them: a banner of the base game is kept slanting a hundred units out of its wall, and hangs straight down.</summary>
sealed class ClothReader
{
    /// How many moments an animation is cut into. Those of the game last 2.5 seconds in a strong wind and 10 in a still room.
    const int Steps = 40;
    /// What a file writes for "no such value".
    const float None = -1e30f;
    const uint Loops = 0;
    /// Where someone sits: named as a node, and it is none.
    const string Seat = "BSFurnitureMarkerNode";

    sealed record Node(string Name, Stance Still, int Controller);

    readonly NifBlocks blocks;
    readonly Dictionary<int, Node> nodes = new();
    readonly Dictionary<int, int> parents = new();
    readonly List<(float From, float To, Dictionary<string, Move> Moves)> sequences = new();

    public ClothReader(NifBlocks blocks)
    {
        this.blocks = blocks;
        if (!blocks.Kinds.Contains("NiSkinInstance") && !blocks.Kinds.Contains("BSDismemberSkinInstance")) return;
        for (int i = 0; i < blocks.Kinds.Count; i++)
        {
            if (!blocks.Kinds[i].EndsWith("Node", StringComparison.Ordinal) || blocks.Kinds[i] == Seat) continue;
            using var block = blocks.At(i);
            nodes[i] = ReadNode(block);
            foreach (int child in Many(block, b => b.ReadInt32())) if (child >= 0) parents[child] = i;
        }
        ReadSequences();
    }

    /// <summary>The points of a shape at each moment of the animation, in the frame of the model.</summary>
    /// <returns>Null when no bone of the shape moves: a suit, a pelt, a creature that stands still.</returns>
    /// <exception cref="InvalidOperationException">Its bones move, and it is kept in a way that is not read here.</exception>
    public IReadOnlyList<Vector3[]> Poses(int shape)
    {
        if (sequences.Count == 0 || SkinOf(shape) is not (var instance and >= 0)) return null;
        using var block = blocks.At(instance);
        var (data, partition, _) = (block.ReadInt32(), block.ReadInt32(), block.ReadInt32());
        var bones = Many(block, b => b.ReadInt32());
        var moving = bones.SelectMany(Line).Select(n => nodes[n].Name).ToHashSet();
        var played = sequences.Where(s => s.Moves.Keys.Any(moving.Contains)).ToList();
        if (played.Count == 0) return null;
        var skin = ReadSkin(data, partition, bones.Count);
        return played.SelectMany(s => Moments(s.From, s.To).Select(time => skin.Posed(bones.Select(b => Place(b, s.Moves, time)).ToList()))).ToList();
    }

    static IEnumerable<float> Moments(float from, float to) => Enumerable.Range(0, Steps + 1).Select(i => from + (to - from) * i / Steps);

    /// A node and those that carry it, up to the one that all the others hang from, whose place is that of the model.
    IEnumerable<int> Line(int node)
    {
        for (; parents.TryGetValue(node, out int parent); node = parent) yield return node;
    }

    Matrix4x4 Place(int bone, Dictionary<string, Move> moves, float time) => Line(bone)
        .Aggregate(Matrix4x4.Identity, (place, node) => place * (moves.TryGetValue(nodes[node].Name, out var move) ? move.At(time) : nodes[node].Still).Matrix);

    int SkinOf(int shape)
    {
        if (!blocks.Kinds[shape].EndsWith("TriShape", StringComparison.Ordinal)) return -1;
        using var block = blocks.At(shape);
        ReadNode(block);
        // The shapes of the older format keep their points elsewhere.
        block.BaseStream.Position += blocks.Kinds[shape] == "NiTriShape" ? 4 : 16;
        return block.ReadInt32();
    }

    Skin ReadSkin(int data, int partition, int bones)
    {
        if (partition < 0) throw new InvalidOperationException("the points of an animated cloth are not in its skin partition");
        var from = new List<Matrix4x4>();
        using (var block = blocks.At(data))
        {
            block.BaseStream.Position += 52; // from the skin to the root
            uint count = block.ReadUInt32();
            bool hasWeights = block.ReadByte() != 0;
            for (uint i = 0; i < count; i++)
            {
                var (turn, at, scale) = (Turn(block), Point(block), block.ReadSingle());
                from.Add(new Stance(at, turn, scale).Matrix);
                block.BaseStream.Position += 16; // bounds
                int held = block.ReadUInt16();
                if (hasWeights) block.BaseStream.Position += 6 * held;
            }
        }
        if (from.Count != bones) throw new InvalidOperationException("an animated cloth does not say where each of its bones stands");

        using var kept = blocks.At(partition);
        kept.ReadUInt32(); // partitions
        var (length, width) = (kept.ReadUInt32(), kept.ReadUInt32());
        ulong layout = kept.ReadUInt64();
        int weights = (int)(layout >> 28 & 15) * 4;
        if (width == 0 || weights == 0) throw new InvalidOperationException("the points of an animated cloth are not in its skin partition");
        var (points, holds) = (new List<Vector3>(), new List<(int, float)[]>());
        for (uint i = 0; i < length / width; i++)
        {
            byte[] point = kept.ReadBytes((int)width);
            points.Add(new(BitConverter.ToSingle(point, 0), BitConverter.ToSingle(point, 4), BitConverter.ToSingle(point, 8)));
            holds.Add(Enumerable.Range(0, 4).Select(k => ((int)point[weights + 8 + k], (float)BitConverter.ToHalf(point, weights + 2 * k))).ToArray());
        }
        return new(points, holds, from);
    }

    /// What the model does by itself, over and over: its idle sequences, and what a node plays. The pages of a book, the soil of a garden or the bellows of a forge wait for the player,
    /// and the graph that says when is not in the file.
    void ReadSequences()
    {
        var (always, end) = (new Dictionary<string, Move>(), 0f);
        foreach (var node in blocks.Kinds.Contains("BSBehaviorGraphExtraData") ? [] : nodes.Values.ToList())
        {
            if (node.Controller < 0 || blocks.Kinds[node.Controller] != "NiTransformController") continue;
            using var block = blocks.At(node.Controller);
            block.BaseStream.Position += 18; // next one, flags, frequency, phase, start
            float stop = block.ReadSingle();
            block.ReadInt32(); // target
            if (ReadMove(block.ReadInt32(), node.Name) is not { } move) continue;
            always[node.Name] = move;
            end = MathF.Max(end, stop);
        }
        foreach (int i in blocks.Of("NiControllerSequence"))
        {
            using var block = blocks.At(i);
            string kind = blocks.Text(block);
            uint count = block.ReadUInt32();
            block.ReadUInt32();
            var moves = new Dictionary<string, Move>(always);
            for (uint k = 0; k < count; k++)
            {
                int interpolator = block.ReadInt32();
                block.BaseStream.Position += 5; // controller, priority
                string name = blocks.Text(block);
                block.BaseStream.Position += 16; // property, controller type, two names
                if (ReadMove(interpolator, name) is { } move) moves[name] = move;
            }
            block.BaseStream.Position += 8; // weight, text keys
            var (cycle, _, from, to) = (block.ReadUInt32(), block.ReadSingle(), block.ReadSingle(), block.ReadSingle());
            if (cycle == Loops && to > from && kind.Contains("Idle", StringComparison.Ordinal) && moves.Count > 0) sequences.Add((from, MathF.Max(to, end), moves));
        }
        if (sequences.Count == 0 && always.Count > 0) sequences.Add((0, end, always));
    }

    /// <returns>Null when it moves no node.</returns>
    Move ReadMove(int interpolator, string name)
    {
        if (interpolator < 0 || blocks.Kinds[interpolator] != "NiTransformInterpolator" || nodes.Values.FirstOrDefault(n => n.Name == name) is not { } node) return null;
        using var block = blocks.At(interpolator);
        var at = Point(block);
        var (turn, scale) = (Turned(block), block.ReadSingle());
        var still = new Stance(at.X > None ? at : node.Still.At, float.IsNormal(turn.LengthSquared()) ? turn : node.Still.Turn, scale > None ? scale : node.Still.Scale);
        int data = block.ReadInt32();
        if (data < 0) return new(still, null, null, null, null);

        const uint Curved = 2, Tensed = 3, ByAxis = 4;
        using var keys = blocks.At(data);
        List<(float, Quaternion)> turns = null;
        List<IReadOnlyList<(float, float)>> angles = null;
        uint count = keys.ReadUInt32(), kind = count > 0 ? keys.ReadUInt32() : 0;
        if (kind == ByAxis) angles = Enumerable.Range(0, 3).Select(_ => (IReadOnlyList<(float, float)>)Keys(keys, b => b.ReadSingle())).ToList();
        else if (count > 0)
            turns = Enumerable.Range(0, (int)count).Select(_ =>
            {
                float time = keys.ReadSingle();
                var turn = Turned(keys);
                if (kind == Tensed) keys.BaseStream.Position += 12;
                return (time, turn);
            }).ToList();
        return new(still, turns, angles, Keys(keys, Point), Keys(keys, b => b.ReadSingle()));

        static List<(float, T)> Keys<T>(BinaryReader block, Func<BinaryReader, T> read)
        {
            uint count = block.ReadUInt32(), kind = count > 0 ? block.ReadUInt32() : 0;
            return Enumerable.Range(0, (int)count).Select(key =>
            {
                var (time, value) = (block.ReadSingle(), read(block));
                if (kind == Curved) for (int way = 0; way < 2; way++) read(block); // in and out
                if (kind == Tensed) block.BaseStream.Position += 12;
                return (time, value);
            }).ToList();
        }
    }

    Node ReadNode(BinaryReader block)
    {
        string name = blocks.Text(block);
        NifBlocks.Skip(block, 4); // extra data
        int controller = block.ReadInt32();
        block.ReadUInt32(); // flags
        var (at, turn, scale) = (Point(block), Turn(block), block.ReadSingle());
        block.ReadInt32(); // collision
        return new(name, new(at, turn, scale), controller);
    }

    static List<T> Many<T>(BinaryReader block, Func<BinaryReader, T> read) => Enumerable.Range(0, (int)block.ReadUInt32()).Select(_ => read(block)).ToList();

    static Vector3 Point(BinaryReader block) => new(block.ReadSingle(), block.ReadSingle(), block.ReadSingle());

    static Quaternion Turned(BinaryReader block)
    {
        var (w, x, y, z) = (block.ReadSingle(), block.ReadSingle(), block.ReadSingle(), block.ReadSingle());
        return Quaternion.Normalize(new(x, y, z, w));
    }

    /// The file keeps a turn by rows, for points written in columns.
    static Quaternion Turn(BinaryReader block)
    {
        var m = Enumerable.Range(0, 9).Select(_ => block.ReadSingle()).ToArray();
        return Quaternion.CreateFromRotationMatrix(new(m[0], m[3], m[6], 0, m[1], m[4], m[7], 0, m[2], m[5], m[8], 0, 0, 0, 0, 1));
    }
}
