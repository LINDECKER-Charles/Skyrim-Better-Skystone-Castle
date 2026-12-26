using CastleScenery;
using Mutagen.Bethesda.Plugins;

namespace CastleWorks;

/// <summary>The models of the game and of the castle, as the stands of the showroom need them: their shape, what someone saw of them, and what
/// they become as glass.</summary>
/// <param name="Meshes">By path, <c>meshes\</c> included, in lower case.</param>
/// <param name="Reviews">Which way each model faces and what holds it. A model that nobody has looked at is never piled.</param>
/// <param name="Shapes">Names of the shapes of a model, numbered as alternate textures number them. Null when no plugin has it.</param>
/// <param name="Nodes">What the script that makes glass finds in a model.</param>
sealed record StandModels(MeshReader Meshes, Reviews Reviews, Func<string, IReadOnlyList<string>> Shapes, Func<string, IReadOnlyList<GlassShapes.Node>> Nodes)
{
    /// <summary>What to do for a model to be glass from end to end.</summary>
    /// <param name="Model">The model to show: the same, or the same lamp put out when the lit one cannot be glass.</param>
    /// <param name="Shapes">Its shapes, in the order of the alternate textures.</param>
    /// <param name="Hidden">Names of what stays opaque, to hide.</param>
    public sealed record Cast(string Model, IReadOnlyList<string> Shapes, IReadOnlyList<string> Hidden);

    /// <summary>End of the file of a lit lamp: the game names the same one put out without it.</summary>
    const string Lit = "on.nif";

    /// <summary>Things of a quest that the castle holds and that nobody would buy: the sick vine of Peryite among the flowers. And two pieces of the Deep Armory that a
    /// stand of the showroom would take for its own, a shield whose picture goes coarse at the size of a stand, and a skull with antlers.</summary>
    static readonly string[] Unfit = ["da13vinegiantcluster01.nif", "orcishshield.nif", "deerskullhornsstatic.nif"];

    readonly Dictionary<string, Cast> casts = new();

    StandModels(StandModels other) => (Meshes, Reviews, Shapes, Nodes, casts) = (other.Meshes, other.Reviews, other.Shapes, other.Nodes, new()); // Not what it found.

    /// <param name="plugins">Plugins of the base game, then the castle: their archives and loose files are next to them.</param>
    /// <param name="ours">Folder of our own built files, for the stands themselves.</param>
    public static StandModels Of(IEnumerable<string> plugins, string ours)
    {
        var files = new GameFiles(plugins, ours);
        return new(new MeshReader(files), CastleScenery.Reviews.Load(Path.Combine(AppContext.BaseDirectory, "models.json")),
            model => files.Read(model) is { } bytes ? ShapeOrder.Number(bytes) : null, model => files.Read(model) is { } bytes ? GlassShapes.Read(bytes) : null);
    }

    /// <summary>Why a model never goes on a stand, null when it may.</summary>
    public string WhyNot(string model) =>
        Unfit.Contains(Path.GetFileName(model)) ? "not a thing to sell" :
        Reviews[model] == null ? "no line in tools/scenery/models" : Meshes[model].Parts.Count == 0 ? "nothing to see in it" : CastOf(model) == null ? "cannot be glass" : null;

    /// <summary>Null for a model that cannot be glass from end to end: a flame, a light, or one whose opaque shapes share a name.</summary>
    public Cast CastOf(string model)
    {
        if (!casts.TryGetValue(model, out var cast)) casts[model] = cast = Make(model) ?? (model.EndsWith(Lit) ? Make(model[..^Lit.Length] + ".nif") : null);
        return cast;
    }

    Cast Make(string model)
    {
        if (Shapes(model) is not { Count: > 0 } shapes || Nodes(model) is not { Count: > 0 } nodes) return null;
        var hidden = GlassShapes.After(nodes, []).Opaque.Select(s => s.Name).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var left = GlassShapes.After(nodes, hidden);
        // What goes with a flame is a part of it. A model that would lose most of itself is not shown as glass.
        int glass = nodes.Count(n => n.Shape is { Opaque: null } && n.Shows) - left.AlsoHidden.Count;
        return left.Opaque.Count > 0 || glass <= left.AlsoHidden.Count ? null : new(model, shapes, hidden);
    }
}
