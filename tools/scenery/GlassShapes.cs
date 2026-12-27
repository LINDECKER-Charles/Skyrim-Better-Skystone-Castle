using nifly;
using Vector3 = System.Numerics.Vector3;

namespace CastleScenery;

/// <summary>What powerofthree's Papyrus Extender makes of a model: SetShaderType changes the lit shapes that have vertex normals, and only
/// them; ToggleChildNode hides the first object of a name, with everything under it (read in its source, version 6.5.2).</summary>
static class GlassShapes
{
    const uint Hidden = 1;
    const ushort Blended = 1, Tested = 0x200;

    /// How thin a card is for its length, and how many faces draw it at most.
    const float Thin = .02f;
    const int FewFaces = 8;

    /// <param name="Name">Name of the node or of the shape, empty when it has none.</param>
    /// <param name="Shows">False for what the model itself hides: a flag, or an editor marker.</param>
    /// <param name="Shape">Null for a node.</param>
    /// <param name="Children">Numbers of the nodes and shapes right under it.</param>
    public sealed record Node(string Name, bool Shows, Shape Shape, IReadOnlyList<int> Children);

    /// <param name="Opaque">Why it cannot turn to glass, or null when it can.</param>
    /// <param name="Type">Shader type of a lit shape, -1 for the others.</param>
    /// <param name="Opacity">Opacity of its material.</param>
    /// <param name="IsCard">A picture on a flat pane, cut out by how opaque its texture is and by nothing else: the glass has its own texture, and shows the whole pane.</param>
    /// <param name="Colour">How far its points are from grey, from 0 to 1. The game multiplies the texture by them, that of the glass too: a red gem gives a red glass.</param>
    public sealed record Shape(string Name, string Opaque, int Type = -1, float Opacity = 1, bool IsCard = false, float Colour = 0)
    {
        /// <summary>From here on, the colour is seen on the glass. The phials of a crate of poisons, that the player saw red and green, are at 0.72 and 0.81; gilding and skin stay under 0.45.</summary>
        public const float Coloured = .45f;

        /// <summary>Why it would not look like the rest of the cast once it is glass, or null.</summary>
        public string Odd => IsCard ? "a flat pane that only its texture cuts out" : Colour > Coloured ? $"painted by its points, {Colour:0.00} away from grey" : null;
    }

    /// <returns>The shape whose material SetShaderType copies when the model is its template, or null: the first one lit with that shader type.</returns>
    public static Shape Copied(IReadOnlyList<Node> nodes, int type) => Walk(nodes).Order.Select(i => nodes[i].Shape).FirstOrDefault(s => s?.Type == type);

    /// <param name="nodes">The root first.</param>
    /// <param name="names">Names to hide, as ToggleChildNode is called.</param>
    public static GlassCheck.Leftover After(IReadOnlyList<Node> nodes, IReadOnlyList<string> names)
    {
        var (order, under) = Walk(nodes);
        var (hidden, unknown) = (new HashSet<int>(), new List<string>());
        foreach (string name in names)
        {
            // The names of the engine ignore case.
            int first = order.FindIndex(i => string.Equals(nodes[i].Name, name, StringComparison.OrdinalIgnoreCase));
            if (first < 0) unknown.Add(name);
            else hidden.UnionWith(under[order[first]]);
        }
        var gone = new HashSet<int>(order.Where(i => !nodes[i].Shows).SelectMany(i => under[i]));
        var showing = order.Where(i => nodes[i].Shape != null && !gone.Contains(i)).ToList();
        return new(showing.Where(i => !hidden.Contains(i) && nodes[i].Shape.Opaque != null).Select(i => nodes[i].Shape).ToList(), unknown,
            showing.Where(i => hidden.Contains(i) && nodes[i].Shape.Opaque == null).Select(i => nodes[i].Name).ToList(),
            showing.Where(i => !hidden.Contains(i) && nodes[i].Shape is { Opaque: null, Odd: not null }).Select(i => nodes[i].Shape).ToList());
    }

    /// <returns>Nodes and shapes in the order the engine meets them, and what each one holds, itself included.</returns>
    static (List<int> Order, Dictionary<int, List<int>> Under) Walk(IReadOnlyList<Node> nodes)
    {
        var order = new List<int>();
        var under = new Dictionary<int, List<int>>();
        Visit(0, []);
        return (order, under);

        void Visit(int id, IReadOnlyList<int> parents)
        {
            if (id < 0 || id >= nodes.Count || under.ContainsKey(id)) return;
            order.Add(id);
            under[id] = [id];
            foreach (int parent in parents) under[parent].Add(id);
            foreach (int child in nodes[id].Children) Visit(child, [.. parents, id]);
        }
    }

    public static IReadOnlyList<Node> Read(byte[] model)
    {
        using var nif = new NifFile(new vectoruchar(model));
        var header = nif.GetHeader();
        var shapes = nif.GetShapes().ToDictionary(s => header.GetBlockID(s));
        var nodes = new List<Node>();
        for (uint id = 0; id < header.GetNumBlocks(); id++)
        {
            var block = header.GetBlockById(id);
            var item = block as NiAVObject;
            string name = item?.name?.get() ?? "";
            var children = new List<int>();
            if (block is NiNode node)
            {
                using var listed = new vectoruint32();
                node.childRefs.GetIndices(listed);
                children.AddRange(listed.Where(c => c != uint.MaxValue).Select(c => (int)c));
            }
            bool shows = item == null || ((item.flags & Hidden) == 0 && !name.StartsWith("EditorMarker", StringComparison.OrdinalIgnoreCase));
            nodes.Add(new(name, shows, shapes.TryGetValue(id, out var shape) ? Describe(nif, shape, name)
                : block?.GetBlockName().Contains("ParticleSystem") == true ? new(name, "particles") : null, children));
        }
        return nodes;
    }

    static Shape Describe(NifFile nif, NiShape shape, string name)
    {
        var header = nif.GetHeader();
        var lit = header.GetBlockById(header.GetBlockID(nif.GetShader(shape))) as BSLightingShaderProperty;
        string opaque = !shape.HasNormals() ? "no vertex normals" : lit == null ? "effect shader" : null;
        return lit == null ? new(name, opaque) : new(name, opaque, (int)lit.GetShaderType(), lit.alpha, IsCard(nif, shape), ColourOf(nif, shape));
    }

    /// <returns>Whether a shape is a <see cref="Shape.IsCard"/>.</returns>
    public static bool IsCard(NifFile nif, NiShape shape)
    {
        // Light added to what is behind it draws no pane.
        if (nif.GetAlphaProperty(shape) is not { } alpha || (alpha.flags & Blended) == 0 || (alpha.flags & Tested) != 0 || ((alpha.flags >> 5) & 15) == 0 || shape.GetNumTriangles() > FewFaces) return false;
        var corners = nif.GetVertsForShape(shape).Select(p => new Vector3(p.x, p.y, p.z)).ToList();
        // Its widest face gives the plane.
        var faces = new vectorTriangle();
        shape.GetTriangles(faces);
        var normals = faces.Select(f => Vector3.Cross(corners[f.p2] - corners[f.p1], corners[f.p3] - corners[f.p1])).ToList();
        if (normals.All(n => n.Length() == 0)) return false;
        var across = Vector3.Normalize(normals.MaxBy(n => n.Length()));
        var (low, high) = Solid.Bounds(corners);
        return corners.Max(p => Vector3.Dot(p, across)) - corners.Min(p => Vector3.Dot(p, across)) <= Thin * (high - low).Length();
    }

    static float ColourOf(NifFile nif, NiShape shape) =>
        MeshReader.Tints(nif, shape) is { Count: > 0 } tints ? tints.Average(t => MathF.Max(t.r, MathF.Max(t.g, t.b)) - MathF.Min(t.r, MathF.Min(t.g, t.b))) : 0;
}
