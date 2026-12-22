using Mutagen.Bethesda;
using Mutagen.Bethesda.Archives;

namespace CastleScenery;

/// <summary>Meshes and textures of the plugins, by path. Archives are read before loose files: a retexture installed by the player must
/// not change what the checks see.</summary>
sealed class GameFiles
{
    readonly Dictionary<string, IArchiveFile> archived = new(StringComparer.OrdinalIgnoreCase);
    readonly List<string> folders = new();

    /// <param name="plugins">Paths of the plugins. Their archives and loose files are the ones next to them.</param>
    /// <param name="ours">Folder of our own built files.</param>
    public GameFiles(IEnumerable<string> plugins, string ours = null)
    {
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
        if (archived.TryGetValue(path, out var file)) return file.GetBytes();
        var loose = folders.Select(f => Path.Combine(f, path)).FirstOrDefault(File.Exists);
        return loose == null ? null : File.ReadAllBytes(loose);
    }

    public bool Has(string path) => archived.ContainsKey(path) || folders.Any(f => File.Exists(Path.Combine(f, path)));

    /// <summary>Path of a model as records write it, completed and in lower case.</summary>
    public static string ModelPath(string model)
    {
        string path = model.Replace('/', '\\').ToLowerInvariant();
        return path.StartsWith(@"meshes\") ? path : @"meshes\" + path;
    }

    static bool HoldsScenery(string archive) => !archive.Contains("Voices") && !archive.Contains("Sounds") && !archive.Contains("Animations");

    void Index(string archive)
    {
        foreach (var file in Archive.CreateReader(GameRelease.SkyrimSE, archive).Files) archived[file.Path.ToString().Replace('/', '\\')] = file;
    }
}
