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
    public sealed record Shape(string Name, string Opaque);

    /// <param name="nodes">The root first.</param>
    /// <param name="names">Names to hide, as ToggleChildNode is called.</param>
    public static GlassCheck.Leftover After(IReadOnlyList<Node> nodes, IReadOnlyList<string> names)
    {
        var order = new List<int>();
        var under = new Dictionary<int, List<int>>();
        Visit(0, []);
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
            nodes.Add(new(name, shows, shapes.TryGetValue(id, out var shape) ? new(name, WhyOpaque(nif, shape))
                : block?.GetBlockName().Contains("ParticleSystem") == true ? new(name, "particles") : null, children));
        }
        return nodes;
    }

    static string WhyOpaque(NifFile nif, NiShape shape)
    {
        var header = nif.GetHeader();
        if (!shape.HasNormals()) return "no vertex normals";
        return header.GetBlockById(header.GetBlockID(nif.GetShader(shape))) is BSLightingShaderProperty ? null : "effect shader";
    }
}
