using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace CastleScenery;

/// <summary>Writes <c>tools/works/layouts/shells.json</c>: the models that make the walls, floors, ceilings and pillars, and the shapes of each. The
/// themes dress them again with other textures; the works read this file instead of the models.</summary>
static class ShellFile
{
    /// <summary>Folders of the models that rooms are built with.</summary>
    static readonly Regex Building = new(@"^(_byoh|dlc0\d)?\\?(architecture|dungeons)\\|^lazz\\(castle|snowelf|spinademul)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>What stands in those folders without being part of the building.</summary>
    static readonly Regex Furnishing = new(@"clutter|chandelier|lantern|sconce|banner|rug|ingot|leaves|shield|bust|mural", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    sealed record Shape(string Name, string Texture, string Reflects = null, bool Glows = false);

    /// <summary>Reads each model that the file names, and writes the file again, one model per line.</summary>
    /// <returns>Number of models found nowhere, whose line stays as it was.</returns>
    public static int Update(string file, GameFiles files)
    {
        var models = Read(file);
        int missing = 0;
        foreach (string model in models.Keys.ToList())
            if (files.Read(GameFiles.ModelPath(model)) is { } bytes) models[model] = ShapeOrder.Skins(bytes).Select(s => new Shape(s.Name, s.Texture, s.Reflects, s.Glows)).ToArray();
            else
            {
                missing++;
                Console.WriteLine($"PROBLEM {model} is in no plugin");
            }
        File.WriteAllText(file, "{\n" + string.Join(",\n", models.Select(m => $"  {JsonSerializer.Serialize(m.Key, Options)}: {JsonSerializer.Serialize(m.Value, Options)}")) + "\n}\n");
        Console.WriteLine($"shells: {models.Count} models, {models.Values.Sum(s => s.Length)} shapes, {models.Values.SelectMany(s => s).Select(s => s.Texture).Distinct().Count()} textures");
        return missing;
    }

    /// <summary>Statics of the castle's cells and of ours whose model comes from a folder of buildings and that the file does not name.</summary>
    public static IEnumerable<(string Model, int Count)> Unnamed(string file, IReadOnlyList<ISkyrimModGetter> mods)
    {
        var known = Read(file);
        var cache = mods.ToImmutableLinkCache();
        return mods.TakeLast(1).Concat(mods.Where(m => m.ModKey.Name is "SkystoneCastle" or SceneReader.MainName)).DistinctBy(m => m.ModKey)
            .SelectMany(m => m.EnumerateMajorRecords<IPlacedObjectGetter>())
            .Select(p => cache.TryResolve<IStaticGetter>(p.Base.FormKey, out var piece) ? piece.Model?.File.GivenPath : null).Where(m => m != null)
            .Select(m => GameFiles.ModelPath(m)[@"meshes\".Length..]).Where(m => Building.IsMatch(m) && !Furnishing.IsMatch(m) && !known.ContainsKey(m))
            .GroupBy(m => m).Select(g => (g.Key, g.Count())).OrderByDescending(g => g.Item2).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
    }

    static SortedDictionary<string, Shape[]> Read(string file) => new(JsonSerializer.Deserialize<Dictionary<string, Shape[]>>(File.ReadAllText(file), Options), StringComparer.Ordinal);
}
