using System.Numerics;
using System.Text;
using nifly;
using Quaternion = System.Numerics.Quaternion;
using Vector3 = System.Numerics.Vector3;

namespace CastleScenery;

/// <summary>Reads the collision of a model from its bytes: the library that reads the rest does not give access to these blocks.
/// Shapes that are not known here are left out, and the model then counts as one the player walks through.</summary>
sealed class CollisionReader
{
    /// Game units per Havok unit.
    const float Scale = 69.99125f;
    readonly byte[] bytes;
    readonly string[] kinds;
    readonly int[] starts;

    CollisionReader(byte[] bytes)
    {
        this.bytes = bytes;
        using var header = At((int)Array.IndexOf(bytes, (byte)'\n') + 1);
        header.ReadUInt32(); // version
        header.ReadByte(); // endianness
        header.ReadUInt32(); // user version
        kinds = new string[header.ReadUInt32()];
        header.ReadUInt32(); // stream version
        for (int i = 0; i < 3; i++) header.ReadBytes(header.ReadByte()); // author, export script and tool
        var names = Enumerable.Range(0, header.ReadUInt16()).Select(_ => LongText(header)).ToArray();
        for (int i = 0; i < kinds.Length; i++) kinds[i] = names[header.ReadUInt16() & 0x7FFF];
        var sizes = kinds.Select(_ => (int)header.ReadUInt32()).ToArray();
        uint texts = header.ReadUInt32();
        header.ReadUInt32(); // longest text
        for (uint i = 0; i < texts; i++) LongText(header);
        Skip(header, 4); // groups

        starts = new int[kinds.Length];
        for (int i = 0, at = (int)header.BaseStream.Position; i < kinds.Length; at += sizes[i++]) starts[i] = at;
    }

    /// <returns>Corners, three per triangle, and the collision layer of each triangle.</returns>
    public static (IReadOnlyList<Vector3> Corners, IReadOnlyList<int> Layers) Read(byte[] bytes, NifFile nif)
    {
        var reader = new CollisionReader(bytes);
        var found = new List<Vector3>();
        var layers = new List<int>();
        for (uint i = 0; i < reader.kinds.Length; i++)
        {
            if (reader.kinds[i] != "bhkCollisionObject") continue;
            using var block = reader.At(reader.starts[i]);
            int owner = block.ReadInt32();
            block.ReadUInt16(); // flags
            int body = block.ReadInt32();
            if (body < 0 || owner < 0 || !reader.kinds[body].StartsWith("bhkRigidBody")) continue;
            var place = nif.GetHeader().GetBlockById((uint)owner) is NiAVObject item && nif.GetParentNode(item) != null ? MeshReader.Place(nif, item) : null;
            var corners = reader.Body(body).ToList();
            layers.AddRange(Enumerable.Repeat(reader.Layer(body), corners.Count / 3));
            foreach (var corner in corners)
            {
                var p = corner * Scale;
                if (place != null)
                {
                    var q = place.ApplyTransform(new nifly.Vector3(p.X, p.Y, p.Z));
                    p = new(q.x, q.y, q.z);
                }
                found.Add(p);
            }
        }
        return (found, layers);
    }

    /// Collision layer of a rigid body: the first byte of its filter, right after its shape.
    int Layer(int id)
    {
        using var block = At(starts[id]);
        block.ReadInt32(); // shape
        return block.ReadByte();
    }

    /// Triangles of a rigid body, in Havok units. Only the kind that ends with a T has a place of its own.
    IEnumerable<Vector3> Body(int id)
    {
        using var block = At(starts[id]);
        var shape = Shape(block.ReadInt32()).ToList();
        if (kinds[id] != "bhkRigidBodyT") return shape;
        block.BaseStream.Position += 48; // filter, broad phase, contact response
        var at = Point(block);
        block.ReadSingle();
        var turn = new Quaternion(block.ReadSingle(), block.ReadSingle(), block.ReadSingle(), block.ReadSingle());
        return shape.Select(p => Vector3.Transform(p, turn) + at).ToList();
    }

    /// Triangles of a shape, in Havok units.
    IEnumerable<Vector3> Shape(int id)
    {
        if (id < 0 || id >= kinds.Length) return Array.Empty<Vector3>();
        using var block = At(starts[id]);
        switch (kinds[id])
        {
            case "bhkMoppBvTreeShape":
                return Shape(block.ReadInt32()).ToList();
            case "bhkListShape" or "bhkConvexListShape":
                return Enumerable.Range(0, (int)block.ReadUInt32()).Select(_ => block.ReadInt32()).ToList().SelectMany(Shape).ToList();
            case "bhkTransformShape" or "bhkConvexTransformShape":
                int inner = block.ReadInt32();
                block.BaseStream.Position += 16; // material, radius, unused
                var m = Enumerable.Range(0, 16).Select(_ => block.ReadSingle()).ToArray();
                var move = new Matrix4x4(m[0], m[1], m[2], 0, m[4], m[5], m[6], 0, m[8], m[9], m[10], 0, m[12], m[13], m[14], 1);
                return Shape(inner).Select(p => Vector3.Transform(p, move)).ToList();
            case "bhkBoxShape":
                block.BaseStream.Position += 16; // material, radius, unused
                var half = Point(block);
                return Solid.Box(-half, half).ToList();
            case "bhkSphereShape":
                block.ReadUInt32(); // material
                var radius = new Vector3(block.ReadSingle());
                return Solid.Box(-radius, radius).ToList();
            case "bhkCapsuleShape":
                block.ReadUInt32(); // material
                var thick = new Vector3(block.ReadSingle());
                block.BaseStream.Position += 8;
                var one = Point(block);
                block.ReadSingle();
                var other = Point(block);
                return Solid.Box(Vector3.Min(one, other) - thick, Vector3.Max(one, other) + thick).ToList();
            case "bhkConvexVerticesShape":
                block.BaseStream.Position += 32; // material, radius, two properties
                return Solid.Hull(Points(block)).ToList();
            case "bhkCompressedMeshShape":
                block.BaseStream.Position += 52; // target, user data, radii and scales
                return Compressed(block.ReadInt32()).ToList();
            default:
                return Array.Empty<Vector3>();
        }
    }

    IEnumerable<Vector3> Compressed(int id)
    {
        using var block = At(starts[id]);
        block.BaseStream.Position += 20 + 32 + 2; // widths of the indices, error, bounds, kinds of welding and material
        for (int i = 0; i < 3; i++) Skip(block, 4); // materials, by width
        Skip(block, 8); // materials
        block.ReadUInt32(); // named materials
        var moves = Enumerable.Range(0, (int)block.ReadUInt32()).Select(_ =>
        {
            var at = Point(block);
            block.ReadSingle();
            return (At: at, Turn: new Quaternion(block.ReadSingle(), block.ReadSingle(), block.ReadSingle(), block.ReadSingle()));
        }).ToList();

        var big = Points(block);
        for (uint i = block.ReadUInt32(); i > 0; i--)
        {
            for (int corner = 0; corner < 3; corner++) yield return big[block.ReadUInt16()];
            block.BaseStream.Position += 6; // material, welding
        }

        for (uint i = block.ReadUInt32(); i > 0; i--)
        {
            var origin = Point(block);
            block.BaseStream.Position += 4 + 4 + 2; // fourth coordinate, material, reference
            var move = moves[block.ReadUInt16()];
            var packed = Shorts(block);
            var points = Enumerable.Range(0, packed.Length / 3)
                .Select(v => Vector3.Transform(origin + new Vector3(packed[3 * v], packed[3 * v + 1], packed[3 * v + 2]) / 1000, move.Turn) + move.At).ToArray();
            var indices = Shorts(block);
            var strips = Shorts(block);
            Shorts(block); // welding
            int at = 0;
            foreach (int length in strips)
            {
                for (int v = at; v + 2 < at + length; v++) for (int corner = 0; corner < 3; corner++) yield return points[indices[v + corner]];
                at += length;
            }
            for (; at + 2 < indices.Length; at += 3) for (int corner = 0; corner < 3; corner++) yield return points[indices[at + corner]];
        }
    }

    BinaryReader At(int position)
    {
        var reader = new BinaryReader(new MemoryStream(bytes, false));
        reader.BaseStream.Position = position;
        return reader;
    }

    static string LongText(BinaryReader reader) => Encoding.Latin1.GetString(reader.ReadBytes((int)reader.ReadUInt32()));

    static void Skip(BinaryReader reader, int width)
    {
        uint count = reader.ReadUInt32(); // Read first: it moves the position too.
        reader.BaseStream.Position += width * count;
    }

    static Vector3 Point(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    static List<Vector3> Points(BinaryReader reader) => Enumerable.Range(0, (int)reader.ReadUInt32()).Select(_ =>
    {
        var point = Point(reader);
        reader.ReadSingle();
        return point;
    }).ToList();

    static ushort[] Shorts(BinaryReader reader) => Enumerable.Range(0, (int)reader.ReadUInt32()).Select(_ => reader.ReadUInt16()).ToArray();
}
