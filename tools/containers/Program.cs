using CastleContainers.Charts;
using CastleScenery;

namespace CastleContainers;

/// <summary>Called by tools/containers.ps1: containers &lt;assets folder&gt; &lt;Data folder&gt; &lt;plugins of the base game&gt;.</summary>
static class ContainersProgram
{
    static int Main(string[] args)
    {
        var files = new GameFiles(args[2..]);
        var (meshes, writer) = (new MeshReader(files), new MeshWriter(files));
        int failures = 0;
        void Build(string recipe, Action build)
        {
            try
            {
                build();
            }
            catch (Exception problem) when (problem is InvalidOperationException or System.Text.Json.JsonException)
            {
                Console.Error.WriteLine($"{Path.GetRelativePath(args[0], recipe)}: {problem.Message}");
                failures++;
            }
        }
        foreach (var (recipe, built) in Outputs.Of(args[0]))
            Build(recipe, () =>
            {
                string file = Path.Combine(args[1], built);
                if (Outputs.IsTexture(built)) TextureRecipe.Load(recipe).Write(file);
                else writer.Write(Path.GetFileNameWithoutExtension(built), Assembly.Build(Recipe.Load(recipe), meshes), file);
                Console.WriteLine($"built {built}");
            });
        foreach (var chart in Outputs.Charts(args[0]))
            Build(chart, () => ChartFiles.Write(Chart.Load(chart), Land.Read(args[2]), meshes, writer, args[1], built => Console.WriteLine($"built {built}")));
        return failures == 0 ? 0 : 1;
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

    /// <summary>Charts: each one becomes the many files that <see cref="ChartFiles.Of"/> lists.</summary>
    public static IEnumerable<string> Charts(string assets) => Recipes(Path.Combine(assets, "charts"), SearchOption.TopDirectoryOnly);

    public static bool IsTexture(string built) => built.EndsWith(".dds", StringComparison.OrdinalIgnoreCase);

    static IEnumerable<string> Recipes(string folder, SearchOption depth) =>
        Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json", depth).OrderBy(f => f, StringComparer.Ordinal) : [];
}
