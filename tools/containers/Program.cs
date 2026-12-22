using CastleContainers.Charts;
using CastleScenery;

namespace CastleContainers;

/// <summary>Called by tools/containers.ps1:
/// containers build &lt;assets folder&gt; &lt;Data folder&gt; &lt;sources folder&gt; &lt;Skyrim.esm&gt; [&lt;plugins of the DLC&gt;],
/// containers credits &lt;assets folder&gt; &lt;file&gt;,
/// containers list &lt;model file&gt;.</summary>
static class ContainersProgram
{
    static int Main(string[] args) => args switch
    {
        ["build", var assets, var data, var sources, var game, .. var extensions] => Build(assets, data, sources, game, extensions),
        ["credits", var assets, var file] => Credits(assets, file),
        ["list", var model] => List(model),
        _ => Fail("usage: containers build <assets> <Data> <sources> <Skyrim.esm> [<DLC plugins>] | credits <assets> <file> | list <model>"),
    };

    static int Build(string assets, string data, string sources, string game, string[] extensions)
    {
        var files = new GameFiles([game], null, extensions);
        var store = new SkinStore(Path.Combine(sources, "..", "materials"));
        var library = new Library(assets, data, Sources.Load(assets, sources), files, store);
        var (meshes, writer) = (new MeshReader(files), new MeshWriter(files));
        int failures = 0;
        void Try(string recipe, Action build)
        {
            try { build(); }
            catch (Exception problem) when (problem is InvalidOperationException or System.Text.Json.JsonException or IOException)
            {
                Console.Error.WriteLine($"{Path.GetRelativePath(assets, recipe)}: {problem.Message}");
                failures++;
            }
        }

        foreach (var recipe in Outputs.Materials(assets))
            Try(recipe, () =>
            {
                string skin = Path.GetFileNameWithoutExtension(recipe);
                if (library.Recipe(skin).IsOwn) return;
                library.Tiled(skin);
                Console.WriteLine($"built {Library.PathOf(skin)}.dds");
            });
        foreach (var (recipe, built) in Outputs.Of(assets))
            Try(recipe, () =>
            {
                library.Claim(built);
                string file = Path.Combine(data, built);
                if (Outputs.IsTexture(built)) TextureRecipe.Load(recipe).Write(file);
                else
                {
                    var made = library.Settled(Recipe.Load(recipe), built, meshes);
                    writer.Write(Path.GetFileNameWithoutExtension(built), Assembly.Build(made, meshes), file, new(made.Imports, made.Turned, made.Hangings, made.Domes, made.Hulls, library, Outputs.TexturesOf(built)));
                }
                Console.WriteLine($"built {built}");
            });
        foreach (var chart in Outputs.Charts(assets))
            Try(chart, () => ChartFiles.Write(Chart.Load(chart), Land.Read(game), meshes, writer, data, built => Console.WriteLine($"built {built}")));
        foreach (string fallback in library.Fallbacks) Console.WriteLine($"FALLBACK {fallback}");
        store.Clean();
        return failures == 0 ? 0 : 1;
    }

    static int Credits(string assets, string file)
    {
        File.WriteAllText(file, Sources.Credits(Outputs.SourcesOf(assets)));
        return 0;
    }

    /// What a kit holds, for the "only", "without" and "skins" of a recipe.
    static int List(string model)
    {
        foreach (var node in ModelFile.Read(model).Pieces.GroupBy(p => (p.Node, p.Material.Name)))
        {
            var (low, high) = Solid.Bounds(node.SelectMany(p => p.Model.Placed(ModelFile.YUp).Corners));
            var size = high - low;
            Console.WriteLine($"{node.Key.Node} [{node.Key.Name}{(node.First().Material.SeeThrough ? ", see-through" : "")}] {node.Sum(p => p.Model.Triangles)} triangles, {size.X:0.###} x {size.Y:0.###} x {size.Z:0.###}");
        }
        return 0;
    }

    static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }
}

/// <summary>What each recipe of assets/ becomes in Data.</summary>
static class Outputs
{
    /// <returns>Each recipe, and the path of what it builds under Data:
    /// containers/X.json gives meshes\BSC\Containers\X.nif, meshes/A/X.json gives meshes\A\X.nif and textures/A/X.json gives textures\A\X.dds.</returns>
    public static IEnumerable<(string Recipe, string Built)> Of(string assets)
    {
        foreach (var recipe in Recipes(Path.Combine(assets, "containers"), SearchOption.TopDirectoryOnly))
            yield return (recipe, Path.Combine("meshes", "BSC", "Containers", Path.GetFileNameWithoutExtension(recipe) + ".nif"));
        foreach (var (folder, extension) in new[] { ("meshes", ".nif"), ("textures", ".dds") })
            foreach (var recipe in Recipes(Path.Combine(assets, folder), SearchOption.AllDirectories))
                yield return (recipe, Path.Combine(folder, Path.ChangeExtension(Path.GetRelativePath(Path.Combine(assets, folder), recipe), extension)));
    }

    /// <summary>materials/X.json gives textures\BSC\X.dds, and _n, _m, _g, _i as the material needs them.</summary>
    public static IEnumerable<string> Materials(string assets) => Recipes(Path.Combine(assets, "materials"), SearchOption.TopDirectoryOnly);
    /// <summary>Charts: each one becomes the many files that <see cref="ChartFiles.Of"/> lists.</summary>
    public static IEnumerable<string> Charts(string assets) => Recipes(Path.Combine(assets, "charts"), SearchOption.TopDirectoryOnly);

    public static bool IsTexture(string built) => built.EndsWith(".dds", StringComparison.OrdinalIgnoreCase);

    /// <returns>Path under Data, without the extension, of the textures made for a model alone: next to its own name, textures\A\X for meshes\A\X.nif.</returns>
    public static string TexturesOf(string model) => Path.Combine("textures", Path.ChangeExtension(Path.GetRelativePath("meshes", model), null));

    /// <summary>The sources that the recipes use, by name. Fails when one of them is not in the manifest.</summary>
    public static IReadOnlyList<KeyValuePair<string, Source>> SourcesOf(string assets)
    {
        var pictures = Materials(assets).SelectMany(m => SkinRecipe.Load(m).Pictures);
        var models = Of(assets).Where(r => !IsTexture(r.Built)).SelectMany(r => Recipe.Load(r.Recipe).Imports.Select(i => i.Model));
        return Sources.Load(assets).UsedBy(pictures.Concat(models));
    }

    static IEnumerable<string> Recipes(string folder, SearchOption depth) =>
        Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json", depth).OrderBy(f => f, StringComparer.Ordinal) : [];
}
