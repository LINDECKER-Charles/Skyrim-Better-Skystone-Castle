using CastleScenery;

namespace CastleContainers;

/// <summary>Called by tools/containers.ps1: containers &lt;folder of the recipes&gt; &lt;folder of the models&gt; &lt;plugins of the base game&gt;.</summary>
static class ContainersProgram
{
    static int Main(string[] args)
    {
        var files = new GameFiles(args[2..]);
        var (meshes, writer) = (new MeshReader(files), new MeshWriter(files));
        int failures = 0;
        foreach (var recipe in Directory.GetFiles(args[0], "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            string name = Path.GetFileNameWithoutExtension(recipe);
            try
            {
                writer.Write(name, Assembly.Build(Recipe.Load(recipe), meshes), Path.Combine(args[1], name + ".nif"));
                Console.WriteLine($"built {name}");
            }
            catch (Exception problem) when (problem is InvalidOperationException or System.Text.Json.JsonException)
            {
                Console.Error.WriteLine($"{name}: {problem.Message}");
                failures++;
            }
        }
        return failures == 0 ? 0 : 1;
    }
}
