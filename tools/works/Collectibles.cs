using System.Numerics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CastleScenery;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using nifly;
using Vector3 = System.Numerics.Vector3;

namespace CastleWorks;

/// <summary>What the pieces of a collection mod are, from <c>layouts/collectibles/&lt;Patch&gt;.json</c>: numbers and paths read once from the player's own copy of the mod, so that
/// writing its patch needs neither the mod nor its models. Written by <c>works collectibles</c>, never by hand.</summary>
/// <param name="Plugin">The plugin of the mod.</param>
/// <param name="Items">In the order of their FormIDs.</param>
sealed record Collectibles(string Plugin, Collectibles.Item[] Items)
{
    /// <summary>What a shape of a model is, for the cast of its piece. The rule was checked against the casts of the first patches, chosen one by one by eye.</summary>
    public enum Kind
    {
        /// <summary>Pale stone on the cast.</summary>
        Solid,

        /// <summary>Seen through, or bending what is behind it: a gem. Pale stone too, or the empty place would look like the piece.</summary>
        Glass,

        /// <summary>Nothing but reflections, added to what is behind them: the wall of a jar, a globe or a bottle. It keeps its own look, for in stone it would hide what it holds.</summary>
        Wall,

        /// <summary>A plant or an insect cut out by its texture. In stone or in glass it would be a card, so it goes.</summary>
        Leaf,

        /// <summary>Light added to what is behind it: a shine, a halo, coloured water, bubbles. It goes too.</summary>
        Glow,

        /// <summary>A picture on a flat pane, that only its texture cuts out. In glass the whole pane would show, so it goes, by its name.</summary>
        Card,

        /// <summary>Particles, an effect shader or no vertex normals: no script turns it to glass, so it is hidden by its name.</summary>
        Opaque,
    }

    /// <param name="Name">Of the block, empty when it has none.</param>
    public sealed record Shape(string Name, Kind Kind = Kind.Solid)
    {
        /// <summary>True when the cast does without it.</summary>
        [JsonIgnore] public bool Goes => Kind is Kind.Leaf or Kind.Glow or Kind.Card or Kind.Opaque;
    }

    /// <param name="Texture">The texture set of the mod that the item puts on that shape.</param>
    public sealed record Skin(string Shape, int Index, string Texture);

    /// <param name="Id">Its FormID in the plugin, six digits.</param>
    /// <param name="Mesh">As its record writes it: letter for letter, the case and the signs of the file included.</param>
    /// <param name="Low">Lowest corner of what shows of the model, glows left out, in its own frame: the bounds of the record are often wrong, some are empty.</param>
    /// <param name="Shapes">Every shape in the order of the Creation Kit, which numbers them for the alternate textures.</param>
    /// <param name="Moves">What moves by itself: <c>turns</c>, <c>shines</c>, <c>particles</c>, <c>behaviour</c>.</param>
    /// <param name="Loose">Nothing for the crosshair to meet: no collision.</param>
    /// <param name="Hide">Names that the cast hides: those of its opaque shapes, and of those that look odd in glass (<see cref="GlassShapes.Shape.Odd"/>).</param>
    /// <param name="Left">Such shapes that no name reaches: they stay on the cast.</param>
    /// <param name="Foot">Its height, when there is nothing between it and shapes that the author left further down (<see cref="Mesh.Foot"/>). They go into the pedestal.</param>
    /// <param name="Shown">The scales at which the mod itself places the item.</param>
    public sealed record Item(string Id, string EditorId, string Name, string Mesh, float[] Low, float[] High, Shape[] Shapes, Skin[] Skins = null, string[] Moves = null, bool Loose = false,
        string[] Hide = null, string[] Left = null, float[] Shown = null, float? Foot = null)
    {
        [JsonIgnore] public Vector3 Bottom => new(Low[0], Low[1], Low[2]);
        [JsonIgnore] public Vector3 Top => new(High[0], High[1], High[2]);
        [JsonIgnore] public Vector3 Size => Top - Bottom;
    }

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Those of a patch, by the end of its name.</summary>
    public static Collectibles Read(string patch)
    {
        using var file = typeof(Collectibles).Assembly.GetManifestResourceStream($"collectibles/{patch}.json") ?? throw new InvalidOperationException($"nothing measured for {patch}: run works collectibles");
        return Parse(file);
    }

    public static Collectibles Parse(Stream file) => JsonSerializer.Deserialize<Collectibles>(file, Options);

    /// <summary>One line for each item, to read what a new version of the mod changes.</summary>
    public string Text()
    {
        var text = new StringBuilder().Append("{\n  \"plugin\": ").Append(JsonSerializer.Serialize(Plugin, Options)).Append(",\n  \"items\": [\n");
        for (int i = 0; i < Items.Length; i++) text.Append("    ").Append(JsonSerializer.Serialize(Items[i], Options)).Append(i < Items.Length - 1 ? ",\n" : "\n");
        return text.Append("  ]\n}\n").ToString();
    }

    // ---- Measuring

    /// <summary>Reads the items of a collection mod: its misc items, or the misc items and food whose EditorID <paramref name="only"/> matches whole.</summary>
    /// <param name="files">Models of the game and of the mod.</param>
    /// <param name="only">A regular expression: a mod of food has no misc item, and some of its items are not collectibles (the cut halves of a cheese).</param>
    public static Collectibles Measure(ISkyrimModGetter mod, GameFiles files, string only = null) =>
        new(mod.ModKey.FileName, Chosen(mod, only)
            .Select(i => Measure(i, files, mod.EnumerateMajorRecords<IPlacedObjectGetter>().Where(r => r.Base.FormKey == i.FormKey).Select(r => r.Scale ?? 1).Distinct().Order().ToArray())).ToArray());

    /// <summary>The items of the mod that <see cref="Measure(ISkyrimModGetter, GameFiles, string)"/> reads, in the order of their FormIDs.</summary>
    public static IReadOnlyList<IItemGetter> Chosen(ISkyrimModGetter mod, string only = null)
    {
        var pattern = only is null ? null : new Regex($"^(?:{only})$", RegexOptions.CultureInvariant);
        IEnumerable<IItemGetter> items = pattern is null ? mod.MiscItems : mod.MiscItems.Cast<IItemGetter>().Concat(mod.Ingestibles);
        return [.. items.Where(i => i.FormKey.ModKey == mod.ModKey && (pattern is null || pattern.IsMatch(i.EditorID ?? ""))).OrderBy(i => i.FormKey.ID)];
    }

    static Item Measure(IItemGetter thing, GameFiles files, float[] shown)
    {
        var item = (IModeledGetter)thing;
        string name = (thing as Mutagen.Bethesda.Plugins.Aspects.INamedGetter)?.Name;
        if (item.Model?.File.GivenPath is not { } mesh) throw new InvalidOperationException($"{item} has no model");
        string path = GameFiles.ModelPath(mesh);
        var bytes = files.Read(path) ?? throw new InvalidOperationException($"{item}: {path} is in none of the folders");
        var model = MeshReader.Read(bytes);
        if (model.Body.Count == 0) throw new InvalidOperationException($"{item}: nothing shows of {path}");
        var (low, high) = Solid.Bounds(model.Body);
        var (shapes, moves) = Look(bytes);
        var nodes = GlassShapes.Read(bytes);
        var wrong = Wrong([]);
        // The first object of a name is the one that goes: a name that only reaches the glass before the light hides nothing worth hiding.
        var hide = wrong.Select(s => s.Name).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Where(n => Wrong([n]).Count < wrong.Count).ToArray();
        var left = Wrong(hide).Select(s => $"{s.Name} ({s.Opaque ?? s.Odd})").ToArray();
        var skins = item.Model.AlternateTextures?.Select(t => new Skin(t.Name, t.Index, t.NewTexture.FormKey.ToString())).ToArray();
        return new($"{thing.FormKey.ID:X6}", thing.EditorID, name, mesh, Rounded(low), Rounded(high), shapes, skins is { Length: > 0 } ? skins : null, Some(moves), model.Collision.Count == 0,
            Some(hide), Some(left), Some(shown), model.Foot is { } foot ? MathF.Round(foot, 3) : null);

        List<GlassShapes.Shape> Wrong(string[] names) => GlassShapes.After(nodes, names) is var after ? [.. after.Opaque, .. after.Odd] : null;

        static T[] Some<T>(T[] found) => found.Length > 0 ? found : null;

        static float[] Rounded(Vector3 corner) => [MathF.Round(corner.X, 3), MathF.Round(corner.Y, 3), MathF.Round(corner.Z, 3)];
    }

    static (Shape[] Shapes, string[] Moves) Look(byte[] model)
    {
        using var nif = new NifFile(new vectoruchar(model));
        var header = nif.GetHeader();
        var shapes = nif.GetShapes().ToDictionary(s => (int)header.GetBlockID(s));
        var found = ShapeOrder.Places(nif).Select(id => shapes.TryGetValue(id, out var shape) ? new Shape(shape.name?.get() ?? "", KindOf(nif, shape))
            : new Shape((header.GetBlockById((uint)id) as NiObjectNET)?.name?.get() ?? "", Kind.Opaque)).ToArray();

        var moves = new SortedSet<string>(StringComparer.Ordinal);
        for (uint id = 0; id < header.GetNumBlocks(); id++)
        {
            string type = header.GetBlockById(id)?.GetBlockName() ?? "";
            if (type is "NiTransformController" or "NiMultiTargetTransformController") moves.Add("turns");
            else if (type.StartsWith("BSLightingShaderProperty", StringComparison.Ordinal) && type.EndsWith("Controller", StringComparison.Ordinal)
                || type.StartsWith("BSEffectShaderProperty", StringComparison.Ordinal) && type.EndsWith("Controller", StringComparison.Ordinal)) moves.Add("shines");
            else if (type.Contains("ParticleSystem", StringComparison.Ordinal)) moves.Add("particles");
            else if (type == "BSBehaviorGraphExtraData") moves.Add("behaviour");
        }
        return (found, moves.ToArray());
    }

    /// <summary>Textures of what is cut out leaf by leaf, or insect by insect. A nest or a mushroom has a body, though the game keeps it with the plants.</summary>
    static readonly Regex Growing = new(@"\\(plants|trees|grass|ferns|shrubs|flutterbies)\\(?!\w*(nest|mushroom|driftwood))|leaf|flower|butterfl|moth|petal|ivy|fx(bee|firefly)\w*\.dds",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static Kind KindOf(NifFile nif, NiShape shape)
    {
        const uint Refracts = 1 << 15;
        const int Blended = 1, Tested = 0x200, One = 0;
        string diffuse = nif.GetTexturePathByIndex(shape, 0) ?? "";
        var lit = nif.GetHeader().GetBlockById(shape.ShaderPropertyRef().index) as BSLightingShaderProperty;
        if (lit == null || !shape.HasNormals()) return Kind.Opaque;
        if ((lit.shaderFlags1 & Refracts) != 0) return Kind.Glass;
        if (nif.GetAlphaProperty(shape) is not { } alpha) return lit.alpha < 1 ? Kind.Glass : Kind.Solid;
        if ((alpha.flags & Blended) != 0 && ((alpha.flags >> 5) & 15) == One) return Path.GetFileName(diffuse).Equals("black.dds", StringComparison.OrdinalIgnoreCase) ? Kind.Wall : Kind.Glow;
        if ((alpha.flags & Tested) != 0) return Growing.IsMatch(diffuse) ? Kind.Leaf : Kind.Solid;
        return (alpha.flags & Blended) == 0 ? Kind.Solid : GlassShapes.IsCard(nif, shape) ? Kind.Card : Kind.Glass;
    }

    /// <summary>Everything that <see cref="KindOf"/> looks at, to judge it by eye.</summary>
    public static IEnumerable<string> Detail(byte[] model)
    {
        using var nif = new NifFile(new vectoruchar(model));
        var header = nif.GetHeader();
        var shapes = nif.GetShapes().ToDictionary(s => (int)header.GetBlockID(s));
        int number = 0;
        foreach (int id in ShapeOrder.Places(nif))
        {
            if (!shapes.TryGetValue(id, out var shape))
            {
                yield return $"{number++} '{(header.GetBlockById((uint)id) as NiObjectNET)?.name?.get()}' {header.GetBlockById((uint)id).GetBlockName()}";
                continue;
            }
            var shader = header.GetBlockById(shape.ShaderPropertyRef().index);
            var lit = shader as BSLightingShaderProperty;
            var alpha = nif.GetAlphaProperty(shape);
            yield return $"{number++} '{shape.name?.get()}' {KindOf(nif, shape)} {shader?.GetBlockName()} type {lit?.GetShaderType()} opacity {lit?.alpha} {(shape.HasNormals() ? "" : "NO NORMALS ")}"
                + $"{(MeshReader.IsShown(nif, shape) ? "" : "HIDDEN ")}{(alpha == null ? "" : $"blend {alpha.flags & 1} src {(alpha.flags >> 1) & 15} dst {(alpha.flags >> 5) & 15} test {(alpha.flags >> 9) & 1} > {alpha.threshold} ")}"
                + $"verts {shape.GetNumVertices()} {(lit == null ? (shader as BSEffectShaderProperty)?.sourceTexture?.get() : nif.GetTexturePathByIndex(shape, 0))}";
        }
        var others = new SortedSet<string>(StringComparer.Ordinal);
        for (uint id = 0; id < header.GetNumBlocks(); id++) if (header.GetBlockById(id)?.GetBlockName() is { } type && (type.Contains("Controller") || type.Contains("Billboard") || type.Contains("Behavior"))) others.Add(type);
        if (others.Count > 0) yield return "   " + string.Join(", ", others);
    }
}
