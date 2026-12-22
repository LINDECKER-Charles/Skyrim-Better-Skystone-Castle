using System.Text.Json;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>The bounds of the models that the theme files name by their path, which no record of the game gives. Written by
/// <c>tools/scenery.ps1 -Solids</c> from the models. What people bump into is another matter: see <see cref="Solids"/>.</summary>
sealed class Sizes
{
    readonly IReadOnlyDictionary<string, short[]> models;

    /// <param name="models">By path under meshes, in lower case with backslashes: <c>[x0, y0, z0, x1, y1, z1]</c>.</param>
    public Sizes(IReadOnlyDictionary<string, short[]> models) => this.models = new Dictionary<string, short[]>(models, StringComparer.OrdinalIgnoreCase);

    /// <summary>The ones of <c>layouts/sizes.json</c>.</summary>
    public static Sizes Read()
    {
        using var file = typeof(Sizes).Assembly.GetManifestResourceStream("sizes.json") ?? throw new InvalidOperationException("sizes.json is missing from the tool");
        return new(JsonSerializer.Deserialize<Dictionary<string, short[]>>(file));
    }

    /// <summary>Null for a model that the file does not name.</summary>
    public ObjectBounds Of(string model) => models.TryGetValue(Solids.PathOf(model), out var b) ? PluginBuilder.Bounds(b[0], b[1], b[2], b[3], b[4], b[5]) : null;
}
