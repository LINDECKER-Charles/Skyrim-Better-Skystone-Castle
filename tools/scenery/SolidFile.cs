using System.Numerics;
using System.Text.Json;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Writes <c>tools/works/layouts/solids.json</c>: how much room each piece of the themes takes, from the collision of its model. The works
/// read this file instead of the models, and lay a box that people walk around. Beside it, <c>sizes.json</c> has the bounds of what is seen of
/// each model that a theme names by its path: no record of the game gives them.</summary>
static class SolidFile
{
    /// <summary>Measures the model of every piece that the theme files place, and writes the file again, one model per line.</summary>
    /// <param name="themes">The theme files.</param>
    /// <returns>Models found nowhere: they are left out.</returns>
    public static IReadOnlyList<string> Update(string file, IEnumerable<string> themes, IReadOnlyList<ISkyrimModGetter> mods, Func<string, Mesh> meshes)
    {
        var cache = mods.ToImmutableLinkCache();
        var lost = new List<string>();
        SortedDictionary<string, int[]> measured = new(StringComparer.Ordinal), sizes = new(StringComparer.Ordinal);
        foreach (string piece in themes.SelectMany(PiecesOf).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string written = piece.EndsWith(".nif", StringComparison.OrdinalIgnoreCase) ? piece
                : FormKey.TryFactory(piece, out var key) && cache.TryResolve<ISkyrimMajorRecordGetter>(key, out var record) && record is IModeledGetter { Model: { } model } and not ILightGetter ? model.File.GivenPath : null;
            if (written == null) continue; // A light, a sound, or a base that the works refuse.
            string path = GameFiles.ModelPath(written);
            var mesh = meshes(path);
            if (mesh.Parts.Count == 0 && mesh.Collision.Count == 0) lost.Add(path);
            else
            {
                measured[path[@"meshes\".Length..]] = FeetOf(mesh.Collision);
                if (written == piece) sizes[path[@"meshes\".Length..]] = BoundsOf(mesh.Parts.Count > 0 ? mesh.Parts.SelectMany(p => p.Corners).ToList() : mesh.Collision);
            }
        }
        Write(file, measured);
        Write(Path.Combine(Path.GetDirectoryName(file), "sizes.json"), sizes);
        Console.WriteLine($"solids: {measured.Count} models, {measured.Values.Count(b => b == null)} that one walks through; {sizes.Count} named by their path");
        return lost;
    }

    static void Write(string file, SortedDictionary<string, int[]> models) =>
        File.WriteAllText(file, models.Count == 0 ? "{}\n" : "{\n" + string.Join(",\n", models.Select(m => $"  {JsonSerializer.Serialize(m.Key)}: {(m.Value == null ? "null" : $"[{string.Join(", ", m.Value)}]")}")) + "\n}\n");

    /// <summary>The bounds of a collision, or those of each foot of an arch, one after the other. Last, when there is one, what hangs over the way beside
    /// them: it starts higher than they do.</summary>
    public static int[] FeetOf(IReadOnlyList<Vector3> collision)
    {
        if (collision.Count == 0) return null;
        var feet = Solid.Feet(collision);
        return [.. feet.Concat(Solid.Overhead(collision, feet) is { } above ? [above] : []).SelectMany(f => BoundsOf([f.Low, f.High]))];
    }

    /// Rounded outwards. Null without a corner.
    static int[] BoundsOf(IReadOnlyList<Vector3> corners)
    {
        if (corners.Count == 0) return null;
        var (low, high) = Solid.Bounds(corners);
        return [Down(low.X), Down(low.Y), Down(low.Z), -Down(-high.X), -Down(-high.Y), -Down(-high.Z)];

        static int Down(float value) => (int)MathF.Floor(value + 0.01f);
    }

    /// <summary>The bases of the pieces of a theme file: those that stand in the castle, not the samples of the showroom.</summary>
    static IEnumerable<string> PiecesOf(string file)
    {
        using var theme = JsonDocument.Parse(File.ReadAllText(file));
        return theme.RootElement.GetProperty("elements").EnumerateArray().Where(e => e.TryGetProperty("pieces", out _))
            .SelectMany(e => e.GetProperty("pieces").EnumerateArray()).Select(p => p.GetProperty("base").GetString()).ToList();
    }
}
