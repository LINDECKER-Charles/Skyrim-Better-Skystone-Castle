using System.Text.Json;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>How much room the pieces of the themes take: the bounds of the collision of each model. Written by <c>tools/scenery.ps1 -Solids</c>
/// from the models, so that the works need none at hand.</summary>
sealed class Solids
{
    readonly IReadOnlyDictionary<string, float[]> models;
    readonly HashSet<string> unknown = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="models">By path under meshes, in lower case with backslashes: <c>[x0, y0, z0, x1, y1, z1]</c>, twice for an arch, once for each foot, once more for what hangs over the way beside them, or null for a model that one walks through.</param>
    public Solids(IReadOnlyDictionary<string, float[]> models) => this.models = new Dictionary<string, float[]>(models, StringComparer.OrdinalIgnoreCase);

    /// <summary>The ones of <c>layouts/solids.json</c>.</summary>
    public static Solids Read()
    {
        using var file = typeof(Solids).Assembly.GetManifestResourceStream("solids.json") ?? throw new InvalidOperationException("solids.json is missing from the tool");
        return new(JsonSerializer.Deserialize<Dictionary<string, float[]>>(file));
    }

    /// <summary>Models asked for that the file does not name, and that no record gives bounds to: nobody walks around them.</summary>
    public IReadOnlyCollection<string> Unknown => unknown;

    /// <summary>What a piece takes, in its own axes: a box, or one for each foot of an arch, then what hangs over the way beside them, which starts higher.
    /// None when one walks through it. A model that the file does not name takes the bounds of its record.</summary>
    public IReadOnlyList<(P3Float Low, P3Float High)> Of(IMajorRecordGetter piece)
    {
        if (piece is ILightGetter) return [];
        string model = (piece as IModeledGetter)?.Model?.File.GivenPath is { } path ? PathOf(path) : null;
        if (model != null && models.TryGetValue(model, out var corners))
            return (corners ?? []).Chunk(6).Select(c => (new P3Float(c[0], c[1], c[2]), new P3Float(c[3], c[4], c[5]))).ToList();
        if (piece is IObjectBoundedGetter { ObjectBounds: { } bounds } && (bounds.First != P3Int16.Origin || bounds.Second != P3Int16.Origin))
            return [(new(bounds.First.X, bounds.First.Y, bounds.First.Z), new(bounds.Second.X, bounds.Second.Y, bounds.Second.Z))];
        if (model != null) unknown.Add(model);
        return [];
    }

    /// <summary>A model as these files name it: under meshes, in lower case, with backslashes.</summary>
    public static string PathOf(string model)
    {
        string path = model.Replace('/', '\\').ToLowerInvariant();
        return path.StartsWith(@"meshes\", StringComparison.Ordinal) ? path[@"meshes\".Length..] : path;
    }
}
