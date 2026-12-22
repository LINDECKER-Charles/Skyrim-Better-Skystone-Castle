using nifly;

namespace CastleScenery;

/// <summary>Numbers the shapes of a model as the Creation Kit numbers them for the alternate textures of a record: depth first through the
/// scene graph from the root, children in the order of their node, particle systems counted. This is not the order of the blocks in the
/// file. A child that a node lists twice is counted where it is first met.</summary>
static class ShapeOrder
{
    /// <param name="Name">Name of the block, empty when it has none.</param>
    /// <param name="Counts">A shape or a particle system: it takes a number.</param>
    /// <param name="Children">Blocks listed by this one when it is a node.</param>
    public sealed record Block(string Name, bool Counts, IReadOnlyList<int> Children);

    /// <returns>Names of the numbered blocks, the first one at index 0.</returns>
    public static IReadOnlyList<string> Number(IReadOnlyList<Block> blocks) => Order(blocks).Select(id => blocks[id].Name).ToList();

    /// <returns>Places in the file of the numbered blocks, the first one at index 0.</returns>
    static IReadOnlyList<int> Order(IReadOnlyList<Block> blocks)
    {
        var order = new List<int>();
        var met = new HashSet<int>();
        void Visit(int id)
        {
            if (id < 0 || id >= blocks.Count || !met.Add(id)) return;
            if (blocks[id].Counts) order.Add(id);
            foreach (int child in blocks[id].Children) Visit(child);
        }
        if (blocks.Count > 0) Visit(0);
        return order;
    }

    public static IReadOnlyList<string> Number(byte[] model)
    {
        using var nif = new NifFile(new vectoruchar(model));
        return Number(Blocks(nif));
    }

    /// <summary>The numbered shapes of a model with what each one wears: the diffuse, without folder nor extension, and the cube map that its shader reflects.</summary>
    /// <returns>For each number: the name, the texture ("" for a particle system), the path of the cube map under textures or null, and whether it glows.</returns>
    public static IReadOnlyList<(string Name, string Texture, string Reflects, bool Glows)> Skins(byte[] model)
    {
        const uint EnvironmentMap = 1, GlowMap = 2;
        using var nif = new NifFile(new vectoruchar(model));
        var header = nif.GetHeader();
        var shapes = nif.GetShapes().ToDictionary(s => (int)header.GetBlockID(s));
        var blocks = Blocks(nif);
        return Order(blocks).Select(id =>
        {
            if (!shapes.TryGetValue(id, out var shape)) return (blocks[id].Name, "", null, false);
            string texture = Path.GetFileNameWithoutExtension((nif.GetTexturePathByIndex(shape, 0) ?? "").Replace('/', '\\')).ToLowerInvariant();
            // By block: the shader that the shape itself gives is not of its real type.
            uint kind = shape.HasShaderProperty() && header.GetBlockById(shape.ShaderPropertyRef().index) is BSLightingShaderProperty shader ? shader.GetShaderType() : 0;
            string cube = kind == EnvironmentMap ? (nif.GetTexturePathByIndex(shape, 4) ?? "").Replace('/', '\\').ToLowerInvariant() : "";
            return (blocks[id].Name, texture, cube == "" ? null : cube.StartsWith(@"textures\") ? cube[@"textures\".Length..] : cube, kind == GlowMap);
        }).ToList();
    }

    /// <summary>Places in the file of the numbered blocks of an open model, the first one at index 0.</summary>
    public static IReadOnlyList<int> Places(NifFile nif) => Order(Blocks(nif));

    static List<Block> Blocks(NifFile nif)
    {
        var header = nif.GetHeader();
        var shapes = nif.GetShapes().Select(s => (int)header.GetBlockID(s)).ToHashSet();
        var blocks = new List<Block>();
        for (uint id = 0; id < header.GetNumBlocks(); id++)
        {
            var block = header.GetBlockById(id);
            var children = new List<int>();
            if (block is NiNode node)
            {
                using var listed = new vectoruint32();
                node.childRefs.GetIndices(listed);
                children.AddRange(listed.Where(c => c != uint.MaxValue).Select(c => (int)c));
            }
            bool counts = shapes.Contains((int)id) || block?.GetBlockName().Contains("Particle") == true;
            blocks.Add(new((block as NiObjectNET)?.name?.get() ?? "", counts, children));
        }
        return blocks;
    }
}
