using System.Collections.Concurrent;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Archives;

namespace CastleScenery;

/// <summary>Meshes and textures of the plugins, by path. Archives are read before loose files: a retexture installed by the player must
/// not change what the checks see. Of two archives that have a file, the one of the later plugin wins, as in the game.</summary>
sealed class GameFiles
{
    readonly Dictionary<string, IArchiveFile> archived = new(StringComparer.OrdinalIgnoreCase);
    readonly List<string> folders = new(), archives = new();
    readonly GameFiles fallback;
    readonly ConcurrentDictionary<string, string> played = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Folders of the mods of a player, the one that wins first. Their loose models are read before everything but our own: a room as that player sees it,
    /// and not as the game alone makes it. Empty most of the time.</summary>
    public static IReadOnlyList<string> Played { get; set; } = [];

    /// <param name="plugins">Paths of the plugins. Their archives and loose files are the ones next to them.</param>
    /// <param name="ours">Folder of our own built files.</param>
    /// <param name="fallbacks">Other copies of the plugins, installed apart: their files are read only when none of the plugins has the file.</param>
    public GameFiles(IEnumerable<string> plugins, string ours = null, IEnumerable<string> fallbacks = null)
    {
        if (fallbacks?.Any() == true) fallback = new(fallbacks);
        foreach (var plugin in plugins)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(plugin));
            foreach (var archive in Directory.GetFiles(folder, Path.GetFileNameWithoutExtension(plugin) + "*.bsa").Where(HoldsScenery)) Index(archive);
            if (!folders.Contains(folder)) folders.Add(folder);
        }
        if (ours != null) folders.Add(ours);
    }

    /// <returns>Null when no plugin has the file.</returns>
    public byte[] Read(string path)
    {
        if (PlayedCopy(path) is { } copy) return File.ReadAllBytes(copy);
        if (archived.TryGetValue(path, out var file)) return file.GetBytes();
        var loose = folders.Select(f => Path.Combine(f, path)).FirstOrDefault(File.Exists);
        return loose != null ? File.ReadAllBytes(loose) : fallback?.Read(path);
    }

    public bool Has(string path) => PlayedCopy(path) != null || archived.ContainsKey(path) || folders.Any(f => File.Exists(Path.Combine(f, path))) || fallback?.Has(path) == true;

    /// <returns>Null when no mod of <see cref="Played"/> has the model.</returns>
    string PlayedCopy(string path) =>
        Played.Count == 0 || !path.StartsWith(@"meshes\", StringComparison.OrdinalIgnoreCase) || IsOurs(path.ToLowerInvariant()) ? null
        : played.GetOrAdd(path, p => Played.Select(f => Path.Combine(f, p)).FirstOrDefault(File.Exists) ?? "") is { Length: > 0 } copy ? copy : null;

    /// <summary>True for a file of the archives: a loose one may be a texture mod of the player.</summary>
    public bool IsArchived(string path) => archived.ContainsKey(path);

    /// <summary>Paths of the files that the archives hold: those of the game and of the mods, none of ours.</summary>
    public IEnumerable<string> Archived => archived.Keys;

    /// <summary>Tells one set of archives from another, by their names and sizes.</summary>
    public string ArchiveKey => string.Join('|', archives.Order(StringComparer.Ordinal));

    /// <summary>A texture that our own build makes.</summary>
    /// <param name="path">As <see cref="TextureCheck.TexturePath"/> gives it.</param>
    public static bool IsOwnTexture(string path) => path.StartsWith(@"textures\bsc\");

    /// <summary>Path of a model as records write it, completed and in lower case.</summary>
    public static string ModelPath(string model)
    {
        string path = model.Replace('/', '\\').ToLowerInvariant();
        return path.StartsWith(@"meshes\") ? path : @"meshes\" + path;
    }

    /// <summary>A model that our own build makes: missing, the build is at fault, not a mod that is not installed.</summary>
    /// <param name="path">As <see cref="ModelPath"/> gives it.</param>
    public static bool IsOurs(string path) => path.StartsWith(@"meshes\bsc\");

    static bool HoldsScenery(string archive) => !archive.Contains("Voices") && !archive.Contains("Sounds") && !archive.Contains("Animations");

    void Index(string archive)
    {
        archives.Add($"{Path.GetFileName(archive)}:{new FileInfo(archive).Length}");
        foreach (var file in Archive.CreateReader(GameRelease.SkyrimSE, archive).Files) archived[file.Path.ToString().Replace('/', '\\')] = file;
    }
}
