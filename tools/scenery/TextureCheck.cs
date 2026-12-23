using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Alternate textures of our records: each one names a shape and gives its number, which the game goes by. The number must be
/// the one of that shape in <see cref="ShapeOrder"/>, in the model as the mod that ships it has it; a mesh replacer of the player is
/// not looked at.</summary>
static class TextureCheck
{
    public sealed record Result(int Checked, IReadOnlyList<string> Skipped, IReadOnlyList<string> Problems);

    /// <summary>The texture sets of a plugin: every file they name is there, of the game, of the castle or of our build. Nothing else would say so: the
    /// game draws a missing texture in purple, or a flat wall.</summary>
    /// <param name="exists">True for a path under textures\ that some archive or folder has.</param>
    public static Result Files(ISkyrimModGetter plugin, Func<string, bool> exists)
    {
        var sets = plugin.TextureSets.ToList();
        var problems = sets.SelectMany(s => FilesOf(s).Where(t => !exists(t)).Select(t => $"{s.EditorID} ({s.FormKey}): {t} is in no archive nor folder")).ToList();
        return new(sets.Count, [], problems);
    }

    /// <summary>The files that a texture set names, as <see cref="TexturePath"/> writes them.</summary>
    public static IEnumerable<string> FilesOf(ITextureSetGetter set) =>
        new[] { set.Diffuse, set.NormalOrGloss, set.EnvironmentMaskOrSubsurfaceTint, set.GlowOrDetailMap, set.Height, set.Environment, set.Multilayer, set.BacklightMaskOrSpecular }
            .Where(t => t != null).Select(t => TexturePath(t.GivenPath)).Distinct();

    /// <summary>A texture as the files are looked up: under textures, in lower case.</summary>
    public static string TexturePath(string texture)
    {
        string path = texture.Replace('/', '\\').ToLowerInvariant();
        return path.StartsWith(@"textures\") ? path : @"textures\" + path;
    }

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
