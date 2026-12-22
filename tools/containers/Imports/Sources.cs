using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CastleContainers;

/// <summary>A file of a source.</summary>
/// <param name="Path">Where it goes in the folder of the source. The files that a model names keep their place next to it.</param>
/// <param name="Sha256">Of the file itself, once out of the archive.</param>
/// <param name="Url">Direct link, when the source has no archive.</param>
sealed record SourceFile(string Path, string Sha256, string Url = null);

/// <summary>Something made by someone else, that we may convert and ship.</summary>
/// <param name="Page">Where a person finds it, with its licence.</param>
/// <param name="Licence">SPDX name: one of <see cref="Sources.Licences"/>.</param>
/// <param name="Credit">Line of docs/CREDITS.md.</param>
/// <param name="Archive">Direct link to a zip that holds the files, by their name.</param>
/// <param name="Manual">Why tools/assets.ps1 may not fetch it: someone has to download it from its page.</param>
/// <param name="Note">What to keep in mind when it is used.</param>
sealed record Source(string Title, string Author, string Page, string Licence, string Credit, IReadOnlyList<SourceFile> Files, string Archive = null, string Manual = null, string Note = null);

/// <summary>Manifest of what comes from elsewhere, assets/sources.json, and the folder where tools/assets.ps1 puts the files once their hashes are checked.</summary>
sealed class Sources
{
    /// <summary>The licences that let us convert the files and ship the result, with their page.</summary>
    public static readonly IReadOnlyDictionary<string, (string Name, string Page)> Licences = new Dictionary<string, (string, string)>
    {
        ["CC0-1.0"] = ("CC0 1.0", "https://creativecommons.org/publicdomain/zero/1.0/"),
        ["CC-PDM-1.0"] = ("Public domain", "https://creativecommons.org/publicdomain/mark/1.0/"),
        ["CC-BY-4.0"] = ("CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/"),
    };

    /// <summary>Name that recipes give, in place of a source, to the pictures that our own scripts drew: assets/pictures, versioned.</summary>
    public const string Ours = "pictures";

    readonly IReadOnlyDictionary<string, Source> byName;
    readonly string folder, pictures;

    /// <param name="folder">Where the files are. Null when only the manifest matters.</param>
    /// <param name="pictures">Folder of <see cref="Ours"/>.</param>
    public Sources(IReadOnlyDictionary<string, Source> byName, string folder = null, string pictures = null)
    {
        (this.byName, this.folder, this.pictures) = (byName, folder, pictures);
        if (byName.ContainsKey(Ours)) throw new InvalidOperationException($"sources.json: {Ours} is the name of our own pictures");
        foreach (var (name, source) in byName) Check(name, source);
    }

    public static Sources Load(string assets, string folder = null)
    {
        string file = Path.Combine(assets, "sources.json");
        return new(File.Exists(file) ? JsonSerializer.Deserialize<Dictionary<string, Source>>(File.ReadAllText(file), Recipe.Format) : [], folder, Path.Combine(assets, Ours));
    }

    static void Check(string name, Source source)
    {
        Exception Wrong(string what) => new InvalidOperationException($"sources.json, {name}: {what}");
        static bool IsLink(string text) => Uri.TryCreate(text, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
        if (name.AsSpan().IndexOfAny("/\\:") >= 0 || name is "" or "." or "..") throw Wrong("its name is the name of a folder");
        if (string.IsNullOrWhiteSpace(source.Title) || string.IsNullOrWhiteSpace(source.Author) || string.IsNullOrWhiteSpace(source.Credit)) throw Wrong("title, author and credit are needed");
        if (source.Licence == null || !Licences.ContainsKey(source.Licence)) throw Wrong($"{source.Licence ?? "no licence"} is not a licence that lets us ship it: {string.Join(", ", Licences.Keys)}");
        if (!IsLink(source.Page)) throw Wrong("\"page\" is the https address where a person finds it");
        if (source.Files is not { Count: > 0 }) throw Wrong("it lists no file");
        foreach (var file in source.Files)
        {
            if (string.IsNullOrEmpty(file.Path) || file.Path.Contains('\\') || file.Path.Contains(':') || file.Path.Split('/').Any(p => p is "" or "." or "..")) throw Wrong($"{file.Path} is not a path inside its folder, with /");
            if (file.Sha256 is not { Length: 64 } || !file.Sha256.All(char.IsAsciiHexDigitLower)) throw Wrong($"{file.Path} needs its SHA-256, 64 digits in lower case");
            if (source.Manual == null && !IsLink(source.Archive ?? file.Url)) throw Wrong($"{file.Path} needs a direct https link, or the source an \"archive\" or the reason why it is fetched by hand in \"manual\"");
        }
    }

    /// <param name="path">"source/file", as recipes write it.</param>
    (string Name, Source Source, string File) Find(string path)
    {
        var parts = path.Split('/', 2);
        if (!byName.TryGetValue(parts[0], out var source)) throw new InvalidOperationException($"{path}: assets/sources.json has no source {parts[0]}");
        return parts.Length == 2 && source.Files.Any(f => f.Path == parts[1]) ? (parts[0], source, parts[1]) : throw new InvalidOperationException($"{path}: assets/sources.json does not list this file of {parts[0]}");
    }

    /// <summary>File of one of our own pictures, or null for the path of a source. Always there: git holds it.</summary>
    string OwnPicture(string path)
    {
        if (!path.StartsWith(Ours + "/", StringComparison.Ordinal)) return null;
        string name = path[(Ours.Length + 1)..], file = pictures == null ? null : Path.Combine(pictures, name);
        return name != Path.GetFileName(name) || !File.Exists(file) ? throw new InvalidOperationException($"{path}: assets/{Ours} has no such file") : file;
    }

    /// <summary>Whether every file of the source is there: a model without one of its pictures would be half dressed.</summary>
    public bool Has(string path) => OwnPicture(path) != null || Find(path) is var (name, source, _) && source.Files.All(f => File.Exists(Path.Combine(folder, name, f.Path)));

    /// <summary>Where the file is on the disk.</summary>
    public string PathOf(string path) => OwnPicture(path) ?? (Find(path) is var (name, _, file) ? Path.Combine(folder, name, file) : null);

    public string HashOf(string path) => OwnPicture(path) is { } own ? Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(own))) : Find(path) is var (_, source, file) ? source.Files.First(f => f.Path == file).Sha256 : null;

    public byte[] Read(string path) => File.ReadAllBytes(PathOf(path));

    /// <summary>Name and entry of the sources that the recipes use, by name.</summary>
    public IReadOnlyList<KeyValuePair<string, Source>> UsedBy(IEnumerable<string> paths) =>
        paths.Where(p => OwnPicture(p) == null).Select(p => Find(p).Name).Distinct().Order(StringComparer.OrdinalIgnoreCase).Select(n => KeyValuePair.Create(n, byName[n])).ToList();

    /// <summary>Text of docs/CREDITS.md.</summary>
    public static string Credits(IEnumerable<KeyValuePair<string, Source>> used)
    {
        var text = new StringBuilder("""
            # Credits

            Generated from [`assets/sources.json`](../assets/sources.json) by `tools/containers.ps1 -Credits`: do not edit it by hand.

            Some textures and models of the mod are made from the works below. All of them were converted for the game: resized, recoloured, combined with others,
            or reduced to fewer triangles. Their authors do not endorse the mod.

            | Work | Author | Licence | Credit |
            |---|---|---|---|

            """.ReplaceLineEndings("\n"));
        static string Cell(string value) => value.Replace("|", "\\|").ReplaceLineEndings(" ");
        foreach (var (_, source) in used)
            text.Append($"| [{Cell(source.Title)}]({source.Page}) | {Cell(source.Author)} | [{Licences[source.Licence].Name}]({Licences[source.Licence].Page}) | {Cell(source.Credit)} |\n");
        return text.ToString();
    }
}
