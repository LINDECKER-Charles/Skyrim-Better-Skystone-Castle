using nifly;

namespace CastleScenery;

/// <summary>What powerofthree's Papyrus Extender makes of a model: SetShaderType changes the lit shapes that have vertex normals, and only
/// them; ToggleChildNode hides the first object of a name, with everything under it (read in its source, version 6.5.2).</summary>
static class GlassShapes
{
    const uint Hidden = 1;

    /// <param name="Name">Name of the node or of the shape, empty when it has none.</param>
    /// <param name="Shows">False for what the model itself hides: a flag, or an editor marker.</param>
    /// <param name="Shape">Null for a node.</param>
    /// <param name="Children">Numbers of the nodes and shapes right under it.</param>
    public sealed record Node(string Name, bool Shows, Shape Shape, IReadOnlyList<int> Children);

    /// <param name="Opaque">Why it cannot turn to glass, or null when it can.</param>
    /// <param name="Type">Shader type of a lit shape, -1 for the others.</param>
    /// <param name="Opacity">Opacity of its material.</param>
    public sealed record Shape(string Name, string Opaque, int Type = -1, float Opacity = 1);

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
            showing.Where(i => hidden.Contains(i) && nodes[i].Shape.Opaque == null).Select(i => nodes[i].Name).ToList());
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
        return lit == null ? new(name, opaque) : new(name, opaque, (int)lit.GetShaderType(), lit.alpha);
    }
}
