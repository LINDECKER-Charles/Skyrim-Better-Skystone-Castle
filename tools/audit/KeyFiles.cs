using System.Text.Json;
using Mutagen.Bethesda.Plugins;

namespace CastleAudit;

/// <summary>The FormIDs that the works handed out: <c>tools/works/formkeys.json</c>, and <c>formkeys/&lt;Theme&gt;.json</c> next to it for each
/// decoration theme. A plugin does not say which key a record has; these files do, for the copies of the themes, the room pieces that are
/// decoration, and the blocks of FormIDs.</summary>
sealed class KeyFiles
{
    public const string Folder = "formkeys", ThemePrefix = "theme:";

    public const string Restyle = "restyle", Relight = "relight";

    /// <param name="themes">By theme key, which names the file.</param>
    public KeyFiles(IReadOnlyDictionary<string, uint> main, IReadOnlyDictionary<string, IReadOnlyDictionary<string, uint>> themes)
    {
        Main = main;
        Themes = themes;
        Names = main.Concat(themes.Values.SelectMany(t => t)).GroupBy(p => p.Value).ToDictionary(g => g.Key, g => g.First().Key);
    }

    public IReadOnlyDictionary<string, uint> Main { get; }

    /// <summary>By theme key.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, uint>> Themes { get; }

    /// <summary>Key of each FormID, whichever file holds it.</summary>
    public IReadOnlyDictionary<uint, string> Names { get; }

    /// <param name="mainFile">The main file; the theme files are read from the folder next to it.</param>
    public static KeyFiles Load(string mainFile)
    {
        if (!File.Exists(mainFile)) throw new InvalidOperationException($"{mainFile}: no such file of FormIDs");
        string folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(mainFile)), Folder);
        var themes = Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*.json").ToDictionary(Path.GetFileNameWithoutExtension, Read, StringComparer.Ordinal)
            : new Dictionary<string, IReadOnlyDictionary<string, uint>>();
        return new(Read(mainFile), themes);
    }

    static IReadOnlyDictionary<string, uint> Read(string file) =>
        JsonSerializer.Deserialize<Dictionary<string, uint>>(File.ReadAllText(file)) ?? throw new InvalidOperationException($"{file} holds no FormID");

    /// <summary>A copy that an element puts where one of the castle's pieces stands: <c>theme:&lt;T&gt;:restyle:&lt;E&gt;:&lt;FormKey&gt;</c>, or
    /// <c>relight</c>.</summary>
    public sealed record Copy(string Theme, string Element, string Kind, uint Id, FormKey Original);

    /// <summary>Copies of one kind, <see cref="Restyle"/> or <see cref="Relight"/>, in every theme file.</summary>
    public IEnumerable<Copy> Copies(string kind)
    {
        foreach (var (theme, keys) in Themes)
            foreach (var (key, id) in keys)
                if (key.Split(':', 5) is ["theme", var t, var k, var element, var original] && t == theme && k == kind && FormKey.TryFactory(original, out var formKey))
                    yield return new Copy(theme, element, kind, id, formKey);
    }
}
