using System.Numerics;
using CastleScenery;
using nifly;
using Vector3 = System.Numerics.Vector3;

namespace CastleContainers;

/// <summary>Writes an assembly as one model, so that the player points at one thing. Pieces that share a material become one shape.</summary>
sealed class MeshWriter
{
    /// Game units per Havok unit, and thickness of the skin that Havok keeps around a shape.
    const float Scale = 69.99125f, Skin = 0.01f;
    /// Value of the fixed containers of the game.
    const uint FixedWithCollision = 0x82;
    /// Room in a shape for corners, and for faces: both are numbered on 16 bits.
    const int MostOfEach = 65000;
    const string CollisionName = "Collision";
    readonly GameFiles files;

    public MeshWriter(GameFiles files) => this.files = files;

    public void Write(string name, Assembly assembly, string file)
    {
        using var nif = new NifFile();
        nif.CreateNamedBSFadeNode(NiVersion.getSSE(), name);
        using var flags = new BSXFlags { name = new NiStringRef("BSX"), integerData = FixedWithCollision };
        nif.AssignExtraData(nif.GetRootNode(), (NiExtraData)flags.Clone());
        foreach (var (low, high) in assembly.Boxes) AddCollision(nif, low, high, assembly.Material);
        foreach (var sameModel in assembly.Placed.GroupBy(p => p.Part.File))
        {
            using var source = new NifFile(new vectoruchar(files.Read(sameModel.Key)));
            foreach (var shape in source.GetShapes().Where(s => MeshReader.IsShown(source, s)))
            {
                string shapeName = shape.name?.get() ?? "";
                var places = sameModel.Where(p => Assembly.Keeps(p.Part, shapeName)).Select(p => p.Place).ToList();
                if (places.Count > 0) AddShapes(nif, source, shape, places);
            }
        }
        RemoveLeftovers(nif);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        if (nif.Save(file) != 0) throw new InvalidOperationException($"cannot write {file}");
    }

    /// What came along with the shapes: their nodes, the bones of the bows and books, and the blocks that nothing refers to any more.
    static void RemoveLeftovers(NifFile nif)
    {
        var header = nif.GetHeader();
        for (uint id = header.GetNumBlocks() - 1; id > 0; id--)
            if (header.GetBlockById(id) is NiNode node && !node.name.get().StartsWith(CollisionName)) header.DeleteBlock(id);
        for (bool again = true; again;)
        {
            again = false;
            for (uint id = header.GetNumBlocks() - 1; id > 0; id--)
                if (!header.IsBlockReferenced(id, false))
                {
                    header.DeleteBlock(id);
                    again = true;
                }
        }
    }

    static void AddShapes(NifFile nif, NifFile source, NiShape shape, IReadOnlyList<Matrix4x4> places)
    {
        if (shape.GetBlockName() != "BSTriShape") throw new InvalidOperationException($"{shape.name.get()} is a {shape.GetBlockName()}, that changes with the character who wears it: use the model of the item on the ground");
        int each = Math.Max(1, MostOfEach / (int)Math.Max(shape.GetNumVertices(), shape.GetNumTriangles()));
        for (int first = 0; first < places.Count; first += each)
            AddShape(nif, source, shape, places.Skip(first).Take(each).ToList());
    }

    /// One shape that holds the model at each of its places.
    static void AddShape(NifFile nif, NifFile source, NiShape shape, IReadOnlyList<Matrix4x4> places)
    {
        var inModel = MeshReader.Place(source, shape);
        var (corners, normals, uvs) = (source.GetVertsForShape(shape), source.GetNormalsForShape(shape), source.GetUvsForShape(shape));
        var colours = MeshReader.Tints(source, shape);
        var faces = new vectorTriangle();
        shape.GetTriangles(faces);

        var (allCorners, allNormals, allUvs, allColours, allFaces) = (new vectorVector3(), new vectorVector3(), new vectorVector2(), new vectorColor4(), new vectorTriangle());
        foreach (var place in places)
        {
            int start = allCorners.Count;
            foreach (var p in corners) allCorners.Add(Moved(inModel.ApplyTransform(p), place));
            foreach (var n in normals) allNormals.Add(Turned(inModel.ApplyTransformToDir(n), place));
            foreach (var uv in uvs) allUvs.Add(uv);
            if (colours != null) foreach (var c in colours) allColours.Add(c);
            foreach (var f in faces) allFaces.Add(new Triangle((ushort)(f.p1 + start), (ushort)(f.p2 + start), (ushort)(f.p3 + start)));
        }

        // The copy brings the material of the shape along. Only its geometry is replaced.
        var header = nif.GetHeader();
        var copy = (BSTriShape)header.GetBlockById(header.GetBlockID(nif.CloneShape(shape, $"{shape.name.get()} {nif.GetShapes().Count}", source)));
        nif.GetShader(copy).controllerRef.Clear(); // The glow of a soul gem beats with a clock of the model it comes from.
        if (copy.IsSkinned()) // Bows bend and books open. Here they are at rest.
        {
            nif.DeleteSkinning(copy);
            nif.GetShader(copy).SetSkinned(false);
        }
        copy.Create(NiVersion.getSSE(), allCorners, allFaces, allUvs, allNormals);
        copy.SetTransformToParent(new MatTransform());
        if (colours != null)
        {
            copy.SetVertexColors(true);
            nif.SetColorsForShape(copy, allColours);
        }
        nif.CalcTangentsForShape(copy);
        copy.UpdateBounds();
        nif.SetParentNode(copy, nif.GetRootNode());
    }

    static nifly.Vector3 Moved(nifly.Vector3 p, Matrix4x4 place)
    {
        var q = Vector3.Transform(new(p.x, p.y, p.z), place);
        return new(q.X, q.Y, q.Z);
    }

    static nifly.Vector3 Turned(nifly.Vector3 n, Matrix4x4 place)
    {
        var q = Vector3.Normalize(Vector3.TransformNormal(new(n.x, n.y, n.z), place));
        return new(q.X, q.Y, q.Z);
    }

    /// A fixed box, on a node of its own: a node holds one collision.
    static void AddCollision(NifFile nif, Vector3 low, Vector3 high, Material material)
    {
        var header = nif.GetHeader();
        var (centre, half) = ((low + high) / 2, (high - low) / 2 / Scale);
        var place = new MatTransform { translation = new nifly.Vector3(centre.X, centre.Y, centre.Z) };
        var node = nif.AddNode($"{CollisionName} {header.GetNumBlocks()}", place, nif.GetRootNode());

        using var shape = new bhkBoxShape { radius = Skin, dimensions = new nifly.Vector3(half.X - Skin, half.Y - Skin, half.Z - Skin) };
        shape.SetMaterial((uint)material);
        using var body = new bhkRigidBody
        {
            shapeRef = new NiBlockRefbhkShape(Add(header, shape)),
            collisionFilter = Fixed(), collisionFilterCopy = Fixed(),
            collisionResponse = hkResponseType.RESPONSE_SIMPLE_CONTACT, processContactCallbackDelay = 0xFFFF,
            linearDamping = 0.099609375f, angularDamping = 0.049804688f, timeFactor = 1, gravityFactor = 1, friction = 0.5f, restitution = 0.4f,
            maxLinearVelocity = 104.4f, maxAngularVelocity = 31.57f, penetrationDepth = 0.15f,
            motionSystem = 5, deactivatorType = 1, solverDeactivation = 1, qualityType = 0, numShapeKeysInContactPointProps = 3,
            mass = 0, rollingFrictionMult = 0, broadPhaseType = 1, unkInt1 = 0x80000000,
        };
        using var collision = new bhkCollisionObject { flags = 129 };
        collision.bodyRef.index = Add(header, body);
        collision.targetRef.index = header.GetBlockID(node);
        node.collisionRef.index = Add(header, collision);
    }

    /// The model frees its blocks, and so does the garbage collector with the ones created here: the model gets a copy.
    static uint Add(NiHeader header, NiObject block) => header.AddBlock(block.Clone());

    static HavokFilter Fixed() => new() { layer = 1 };
}
