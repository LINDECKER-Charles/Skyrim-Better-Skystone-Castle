using System.Text.Json;
using CastleScenery;

namespace CastleContainers;

/// <summary>Materials of assets/materials and models of the sources, each one read, and written, once.</summary>
/// <param name="data">Folder of the game's data, where the textures are written.</param>
/// <param name="store">Keeps the textures of the materials from one build to the next. Null: they are made each time.</param>
sealed class Library(string assets, string data, Sources sources, GameFiles files, SkinStore store = null)
{
    readonly Dictionary<string, SkinRecipe> recipes = [];
    readonly Dictionary<string, SkinMaps> maps = [];
    readonly Dictionary<string, GameSkin> tiled = [];
    readonly Dictionary<string, GameSkin> own = [];
    readonly Dictionary<string, ModelFile> models = [];
    readonly HashSet<string> claimed = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>What was made from the base game because a source is missing.</summary>
    public List<string> Fallbacks { get; } = [];

    public string Data => data;

    /// <summary>Path of the textures of a material under Data, without the extension: the texture sets of the plugin name them.</summary>
    public static string PathOf(string skin) => $@"textures\BSC\{skin}";

    /// <summary>Refuses to write a file twice.</summary>
    public void Claim(string built)
    {
        if (!claimed.Add(built)) throw new InvalidOperationException($"two recipes build {built}: rename one of them");
    }

    public SkinRecipe Recipe(string skin) => Of(recipes, skin, () =>
    {
        string file = Path.Combine(assets, "materials", skin + ".json");
        var recipe = File.Exists(file) ? SkinRecipe.Load(file) : throw new InvalidOperationException($"assets/materials has no {skin}");
        foreach (string texture in new[] { recipe.CubemapPath, recipe.Fallback == null ? null : TexturePath.Of(recipe.Fallback) })
            if (texture != null && !files.Has(texture)) throw new InvalidOperationException($"{skin}: {texture} is not a texture of the base game");
        return recipe;
    });

    /// <summary>The material that the pattern of another one lays in, or null.</summary>
    SkinRecipe LaidIn(string skin) => Recipe(skin).Pattern?.Skin is not { } laid ? null :
        Recipe(laid) is { IsOwn: false, Pattern: null } plain ? plain : throw new InvalidOperationException($"{skin}: its pattern lays in {laid}, which needs a colour picture and no pattern of its own");

    /// <summary>Pictures of the material, and of the one that its pattern lays in.</summary>
    IEnumerable<string> Pictures(string skin) => Recipe(skin).Pictures.Concat(LaidIn(skin)?.Pictures ?? []);

    public bool Has(string skin) => Pictures(skin).All(sources.Has);

    public byte[] Read(string picture) => sources.Read(picture);

    public SkinMaps Maps(string skin) => Of(maps, skin, () => new(Recipe(skin), sources.Read, null, LaidIn(skin) == null ? null : Maps(Recipe(skin).Pattern.Skin)));

    /// <summary>A material that repeats, or the texture of the base game in its place.</summary>
    public GameSkin Tiled(string skin) => Of(tiled, skin, () =>
    {
        var recipe = Recipe(skin);
        if (recipe.IsOwn) throw new InvalidOperationException($"{skin} has no colour picture: it can only dress a model that has its own");
        Claim(PathOf(skin) + ".dds");
        if (Has(skin))
        {
            GameSkin Make(string folder) => GameSkin.Tiled(PathOf(skin), Maps(skin), folder);
            return store == null ? Make(data) : store.Get(PathOf(skin), recipe, Pictures(skin).Select(sources.HashOf).Append(JsonSerializer.Serialize(LaidIn(skin))), Make, data);
        }
        Fallbacks.Add($"material {skin}: {recipe.Fallback}");
        return GameSkin.InPlaceOf(PathOf(skin), recipe, files, data);
    });

    /// <summary>The pictures of a model from elsewhere, turned into textures once, under the name of the first model that shows them: eight paintings have one frame.</summary>
    /// <param name="path">Where they go when they are not there yet, under Data and without the extension.</param>
    public GameSkin Own(string model, string skin, OwnMaterial material, string path) => Of(own, $"{model}|{material.Name}|{skin}", () =>
    {
        Claim(path + ".dds");
        return GameSkin.Tiled(path, new(Recipe(skin), null, material), data);
    });

    /// <summary>A recipe whose missing models are replaced by the ones of the base game that stand in for them.</summary>
    public Recipe Settled(Recipe recipe, string built, MeshReader meshes)
    {
        foreach (var import in recipe.Imports) if (!files.Has(GameFiles.ModelPath(import.Fallback + ".nif"))) throw new InvalidOperationException($"{import.Fallback} is not a model of the base game");
        var missing = recipe.Imports.Where(i => !sources.Has(i.Model)).ToList();
        foreach (var import in missing) Fallbacks.Add($"model {import.Model} in {built}: {import.Fallback}");
        return missing.Count == 0 ? recipe : recipe with { Imports = recipe.Imports.Except(missing).ToList(), Parts = [.. recipe.Parts, .. missing.Select(i => i.StandIn(meshes))] };
    }

    public ModelFile Model(string path) => Of(models, path, () => ModelFile.Read(sources.PathOf(path)));

    static T Of<T>(Dictionary<string, T> known, string name, Func<T> make) => known.TryGetValue(name, out var value) ? value : known[name] = make();
}
