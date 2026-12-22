using Mutagen.Bethesda;
using Mutagen.Bethesda.Archives;
using Mutagen.Bethesda.Installs;

namespace CastleWorks;

/// <summary>The models that a theme may name by path: those of the archives and loose files of some folders.</summary>
sealed class MeshIndex
{
    readonly HashSet<string> archived = new(StringComparer.OrdinalIgnoreCase);
    readonly string[] folders;

    MeshIndex(string[] folders)
    {
        this.folders = folders;
        foreach (string archive in folders.SelectMany(f => Directory.GetFiles(f, "*.bsa")))
            foreach (var file in Archive.CreateReader(GameRelease.SkyrimSE, archive).Files)
            {
                string path = file.Path.Replace('/', '\\');
                if (path.StartsWith(@"meshes\", StringComparison.OrdinalIgnoreCase)) archived.Add(path);
            }
    }

    /// <param name="folders">The game's Data, the folder of the castle: their archives and their loose files.</param>
    public static Func<string, bool> Of(params string[] folders) => new MeshIndex(folders.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()).Has;

    /// <summary>As <see cref="Of"/>, read on the first model asked for: a run whose themes name no model never opens an archive.</summary>
    public static Func<string, bool> Lazily(params string[] folders) => Lazily(() => Of(folders));

    /// <summary>The game's Data, as the install tells it, read on the first model asked for.</summary>
    /// <exception cref="InvalidOperationException">No game installed.</exception>
    public static Func<string, bool> OfGame() => Lazily(() => GameLocations.TryGetDataFolder(GameRelease.SkyrimSE, out var data) ? Of(data.Path)
        : throw new InvalidOperationException("the game's Data cannot be found, to check the models of the themes"));

    static Func<string, bool> Lazily(Func<Func<string, bool>> make)
    {
        var index = new Lazy<Func<string, bool>>(make);
        return model => index.Value(model);
    }

    /// <param name="model">Under meshes, with or without that folder in front.</param>
    public bool Has(string model)
    {
        string path = model.Replace('/', '\\');
        if (!path.StartsWith(@"meshes\", StringComparison.OrdinalIgnoreCase)) path = @"meshes\" + path;
        return archived.Contains(path) || folders.Any(f => File.Exists(Path.Combine(f, path)));
    }
}
