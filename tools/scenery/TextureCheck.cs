using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Alternate textures of our records: each one names a shape and gives its number, which the game goes by. The number must be
/// the one of that shape in <see cref="ShapeOrder"/>, in the model as the mod that ships it has it; a mesh replacer of the player is
/// not looked at.</summary>
static class TextureCheck
{
    public sealed record Result(int Checked, IReadOnlyList<string> Skipped, IReadOnlyList<string> Problems);

    /// <param name="ours">Our plugins.</param>
    /// <param name="shapes">Numbered shapes of a model, by its path under meshes\, or null when no plugin has it.</param>
    public static Result Run(IEnumerable<ISkyrimModGetter> ours, Func<string, IReadOnlyList<string>> shapes)
    {
        int count = 0;
        var (skipped, problems) = (new List<string>(), new List<string>());
        foreach (var record in ours.SelectMany(m => m.EnumerateMajorRecords()).OfType<IModeledGetter>())
        {
            if (record.Model is not { AlternateTextures.Count: > 0 } model) continue;
            string label = $"{((IMajorRecordGetter)record).EditorID} ({((IMajorRecordGetter)record).FormKey})";
            string path = GameFiles.ModelPath(model.File.GivenPath);
            if (shapes(path) is not { } order)
            {
                if (GameFiles.IsOurs(path)) problems.Add($"{label}: {path} is not built, tools/build.ps1 makes it");
                else skipped.Add($"{label}: {path} is in no plugin it needs, the mod that ships it is not installed");
                continue;
            }
            count++;
            foreach (var texture in model.AlternateTextures)
            {
                string found = texture.Index >= 0 && texture.Index < order.Count ? order[texture.Index] : null;
                if (found != texture.Name)
                    problems.Add($"{label}: shape {texture.Index} of {path} is {(found == null ? "missing" : $"'{found}'")}, not '{texture.Name}' (shapes: {string.Join(", ", order.Select((n, i) => $"{i} {n}"))})");
            }
        }
        return new(count, skipped, problems);
    }
}
