using System.Text.Json;
using System.Text.RegularExpressions;
using Mutagen.Bethesda.Plugins;

namespace CastleWorks;

/// <summary>Gives every record of the works the same FormID from one run to the next: a save knows them by that number.</summary>
/// <remarks>
/// The main file holds the keys of the framework, in <see cref="First"/>..<see cref="MainLast"/>, and the few that scripts look up
/// (<see cref="LookedUp"/> and above). Each decoration theme has a file of its own, <c>formkeys/&lt;Key&gt;.json</c> next to the main one, and a
/// block of <see cref="ThemeBlock"/> FormIDs: every key in it starts with <c>theme:&lt;Key&gt;:</c>. A theme scope (<see cref="For"/>) prefixes
/// the names it is given and allocates in its block, so the same writing code serves the main file and the themes. Lookups of an existing
/// key reach every file; a scope never creates a key of another file.
/// </remarks>
sealed class FormKeyStore
{
    /// <summary>Everything from here on belongs to the works.</summary>
    public const uint First = 0x020000;

    /// <summary>Last FormID of the main file's block.</summary>
    public const uint MainLast = 0x02FFFF;

    /// <summary>First FormID of theme 1's block. Theme <c>n</c> starts at <c>ThemesFirst + (n - 1) * ThemeBlock</c>.</summary>
    public const uint ThemesFirst = 0x030000;

    public const uint ThemeBlock = 0x8000;

    public const int MaxThemes = 3;

    /// <summary>First FormID after the theme blocks. The plugin's next FormID never goes below it, so the Creation Kit never allocates in a
    /// theme block, not even in a part of it that is still unused.</summary>
    public const uint ThemesEnd = ThemesFirst + MaxThemes * ThemeBlock;

    /// <summary>From here on, FormIDs that a script looks up by number: each one is chosen in the code, never given by the store.</summary>
    public const uint LookedUp = 0x0F0000;

    /// <summary>The block of a light patch: the number that the game keeps of its FormIDs has three digits.</summary>
    public const uint PatchFirst = 0x800, PatchLast = 0xFFF;

    /// <summary>Folder of the keys of the patches that the works write, one file each, in <see cref="Folder"/>.</summary>
    public const string Patches = "patches";

    /// <summary>Folder of the theme files, next to the main file.</summary>
    public const string Folder = "formkeys";

    const string ThemePrefix = "theme:";

    static readonly Regex ThemeKey = new("^[A-Z][A-Za-z]+$", RegexOptions.CultureInvariant);

    /// <summary>One file of keys and the block it allocates in.</summary>
    sealed class KeyFile(string path, string theme, SortedDictionary<string, uint> ids)
    {
        public string Path { get; } = path;

        /// <summary>Null for the main file.</summary>
        public string Theme { get; } = theme;

        public SortedDictionary<string, uint> Ids { get; } = ids;

        /// <summary>Unknown for a theme file read from disk until <see cref="FormKeyStore.For"/> names its number, when the file is empty.</summary>
        public (uint First, uint Last)? Block { get; set; }

        /// <summary>Where the numbers of this file begin.</summary>
        public uint Start => Block is var (first, _) ? first : First;

        public string Prefix => Theme == null ? "" : ThemePrefix + Theme + ":";

        public uint Next => Theme == null
            ? Ids.Values.Where(id => id < LookedUp).DefaultIfEmpty(Start - 1).Max() + 1
            : Block is var (first, _) ? Ids.Values.DefaultIfEmpty(first - 1).Max() + 1 : throw new InvalidOperationException($"theme {Theme} has no block yet");
    }

    /// <summary>What every scope of one store shares.</summary>
    sealed class Files(ModKey mod, KeyFile main)
    {
        public ModKey Mod { get; } = mod;
        public KeyFile Main { get; } = main;
        public Dictionary<string, KeyFile> Themes { get; } = new(StringComparer.Ordinal);
        public HashSet<string> Used { get; } = new(StringComparer.Ordinal);
        public HashSet<string> Reserved { get; } = new(StringComparer.Ordinal);
    }

    readonly Files files;
    readonly KeyFile own;

    /// <param name="file">Main file of the keys. The theme files are read from the <see cref="Folder"/> next to it, when there is one.</param>
    public FormKeyStore(string file, ModKey mod)
    {
        files = new Files(mod, new KeyFile(file, null, Read(file)) { Block = (First, MainLast) });
        own = files.Main;
        if (files.Main.Ids.Keys.FirstOrDefault(k => k.StartsWith(ThemePrefix, StringComparison.Ordinal)) is { } stray)
            throw new InvalidOperationException($"{file}: {stray} belongs in the file of its theme");
        if (files.Main.Ids.FirstOrDefault(p => p.Value is < First or (> MainLast and < LookedUp)) is { Key: { } outside, Value: var id })
            throw new InvalidOperationException($"{file}: {outside} has {id:X6}, outside {First:X6}..{MainLast:X6}");

        string folder = FolderOf(file);
        if (Directory.Exists(folder))
            foreach (var path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
                files.Themes.Add(Path.GetFileNameWithoutExtension(path), LoadTheme(path));
        var twice = AllFiles.SelectMany(f => f.Ids).GroupBy(p => p.Value).FirstOrDefault(g => g.Count() > 1);
        if (twice != null) throw new InvalidOperationException($"{twice.Key:X6} is given to {string.Join(" and ", twice.Select(p => p.Key))}");
    }

    FormKeyStore(Files files, KeyFile own) => (this.files, this.own) = (files, own);

    /// <summary>The keys of a patch that the works write: one file, all in the block of a light plugin, without themes.</summary>
    /// <param name="file">In the folder <see cref="Patches"/>. A key that is there stays there: a number that a version was published with never serves again.</param>
    public static FormKeyStore OfPatch(string file, ModKey patch)
    {
        var keys = new KeyFile(file, null, Read(file)) { Block = (PatchFirst, PatchLast) };
        if (keys.Ids.FirstOrDefault(p => p.Value is < PatchFirst or > PatchLast) is { Key: { } outside, Value: var id }) throw new InvalidOperationException($"{file}: {outside} has {id:X6}, which no light plugin can hold");
        if (keys.Ids.GroupBy(p => p.Value).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidOperationException($"{file}: {twice.Key:X6} is given to {string.Join(" and ", twice.Select(p => p.Key))}");
        return new FormKeyStore(new Files(patch, keys), keys);
    }

    bool IsPatch => files.Main.Start == PatchFirst;

    /// <summary>Folder of the theme files that goes with a main file.</summary>
    public static string FolderOf(string mainFile) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(mainFile)), Folder);

    /// <summary>The block of theme <paramref name="number"/>, 1 to <see cref="MaxThemes"/>.</summary>
    public static (uint First, uint Last) BlockOf(int number) =>
        number is >= 1 and <= MaxThemes ? (ThemesFirst + (uint)(number - 1) * ThemeBlock, ThemesFirst + (uint)number * ThemeBlock - 1)
            : throw new InvalidOperationException($"there is no theme {number}: themes are numbered 1 to {MaxThemes}");

    /// <summary>Number of the theme whose block holds <paramref name="id"/>, or 0.</summary>
    public static int ThemeOf(uint id) => id is >= ThemesFirst and < ThemesEnd ? (int)((id - ThemesFirst) / ThemeBlock) + 1 : 0;

    /// <summary>Theme of this scope, or null for the main store.</summary>
    public string Theme => own.Theme;

    /// <summary>What this scope puts before every name it is given: <c>theme:&lt;Key&gt;:</c>, or nothing for the main store.</summary>
    public string Prefix => own.Prefix;

    /// <summary>Next FormID this scope gives: the highest of its file + 1, or the first of its block. The main file ignores the numbers that
    /// scripts look up.</summary>
    public uint Next => own.Next;

    /// <summary>The plugin's next FormID: past every theme block, and past every key that is not looked up.</summary>
    public uint NextFormID => IsPatch ? own.Next : Math.Max(ThemesEnd, AllFiles.SelectMany(f => f.Ids.Values).Where(id => id < LookedUp).DefaultIfEmpty(0u).Max() + 1);

    /// <summary>Keys of every file that this run neither asked for nor reserved: their records are no longer written.</summary>
    public IReadOnlyList<string> Unused => AllFiles.SelectMany(f => f.Ids.Keys).Where(k => !files.Used.Contains(k) && !files.Reserved.Contains(k)).ToList();

    IEnumerable<KeyFile> AllFiles => files.Themes.Values.Prepend(files.Main);

    /// <summary>Keys of the main file, as <see cref="Save"/> would write them.</summary>
    public IReadOnlyDictionary<string, uint> MainIds => files.Main.Ids;

    /// <summary>Keys of each theme file, by theme key, with their prefix.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, uint>> ThemeIds =>
        files.Themes.ToDictionary(t => t.Key, t => (IReadOnlyDictionary<string, uint>)t.Value.Ids, StringComparer.Ordinal);

    /// <summary>The FormID of a record written in this run. Each name is asked for once.</summary>
    /// <param name="name">Without the prefix of the scope.</param>
    public FormKey this[string name]
    {
        get
        {
            string full = own.Prefix + name;
            if (!files.Used.Add(full)) throw new InvalidOperationException($"two records are named {full}");
            return new FormKey(files.Mod, IdOf(full));
        }
    }

    /// <summary>The name as the file of this scope already spells it, whatever its case, or the name itself when it has no number yet: a
    /// mesh that a new layout spells otherwise keeps the FormID that it was published with.</summary>
    /// <param name="name">Without the prefix of the scope.</param>
    public string Spelling(string name)
    {
        string full = own.Prefix + name;
        if (own.Ids.ContainsKey(full)) return name;
        string known = own.Ids.Keys.FirstOrDefault(k => string.Equals(k, full, StringComparison.OrdinalIgnoreCase));
        return known == null ? name : known[own.Prefix.Length..];
    }

    /// <summary>Keeps a FormID without writing its record, so that it is never handed out to anything else: a group nobody shows yet, a
    /// mesh that may come. Its record may still be written later in the run, under the same name.</summary>
    /// <param name="name">Without the prefix of the scope.</param>
    public FormKey Reserve(string name)
    {
        string full = own.Prefix + name;
        files.Reserved.Add(full);
        return new FormKey(files.Mod, IdOf(full));
    }

    /// <summary>The FormID of an existing key, in whichever file holds it, without asking for its record. Null when no file has it.</summary>
    /// <param name="fullName">With its prefix, whatever the scope.</param>
    public FormKey? Find(string fullName) =>
        FileOf(fullName, create: false) is { } file && file.Ids.TryGetValue(fullName, out var id) ? new FormKey(files.Mod, id) : null;

    /// <summary>Record that a script finds by its FormID: the number cannot depend on the order in which the records are written.</summary>
    public FormKey Fixed(string name, uint id)
    {
        Pin(name, id);
        return this[name];
    }

    /// <summary>Gives a name its number before the writer of its record asks for it, by <see cref="this[string]"/>.</summary>
    public void Pin(string name, uint id)
    {
        if (own.Theme != null) throw new InvalidOperationException($"{name}: only the main file holds FormIDs that scripts look up");
        if (IsPatch ? id is < PatchFirst or > PatchLast : id < LookedUp) throw new InvalidOperationException($"{name}: {id:X6} is not in the range of the FormIDs that scripts look up");
        if (AllFiles.SelectMany(f => f.Ids).FirstOrDefault(p => p.Value == id && p.Key != name) is { Key: { } other }) throw new InvalidOperationException($"{name}: {id:X6} belongs to {other}");
        if (files.Main.Ids.TryGetValue(name, out var known) && known != id) throw new InvalidOperationException($"{name} already has {known:X6}");
        files.Main.Ids[name] = id;
    }

    /// <summary>The scope of a theme: every name gets the prefix <c>theme:&lt;Key&gt;:</c> and its FormID in the theme's block.</summary>
    /// <param name="theme">Key of the theme, which names its file. Never changes once delivered.</param>
    /// <param name="number">1 to <see cref="MaxThemes"/>. Gives the block. Never changes once delivered.</param>
    public FormKeyStore For(string theme, int number)
    {
        if (!ThemeKey.IsMatch(theme ?? "")) throw new InvalidOperationException($"\"{theme}\" is not a theme key");
        var block = BlockOf(number);
        if (files.Themes.Values.FirstOrDefault(f => f.Theme != theme && f.Block == block) is { } other) throw new InvalidOperationException($"themes {other.Theme} and {theme} both have number {number}");
        if (!files.Themes.TryGetValue(theme, out var file))
            files.Themes.Add(theme, file = new KeyFile(Path.Combine(FolderOf(files.Main.Path), theme + ".json"), theme, new(StringComparer.Ordinal)));
        if (file.Block is { } known && known != block) throw new InvalidOperationException($"theme {theme} already has the block {known.First:X6}..{known.Last:X6}");
        file.Block = block;
        return new FormKeyStore(files, file);
    }

    /// <summary>Writes every file that holds keys. A theme that has none gets no file.</summary>
    public void Save()
    {
        Write(files.Main);
        foreach (var theme in files.Themes.Values.Where(f => f.Ids.Count > 0)) Write(theme);
    }

    uint IdOf(string full)
    {
        var file = FileOf(full, create: true);
        if (file.Ids.TryGetValue(full, out var id)) return id;
        if (file != own) throw new InvalidOperationException($"{full}: a new key belongs to the scope of its file, {(file.Theme == null ? "the main one" : "theme " + file.Theme)}");
        id = file.Next;
        if (file.Block is var (_, last) && id > last) throw new InvalidOperationException($"no FormID left for {full}: the block of {file.Theme ?? "the main file"} is full");
        file.Ids[full] = id;
        return id;
    }

    KeyFile FileOf(string full, bool create)
    {
        if (!full.StartsWith(ThemePrefix, StringComparison.Ordinal)) return files.Main;
        int end = full.IndexOf(':', ThemePrefix.Length);
        string theme = end < 0 ? "" : full[ThemePrefix.Length..end];
        if (files.Themes.TryGetValue(theme, out var file)) return file;
        return create ? throw new InvalidOperationException($"{full}: theme \"{theme}\" has no block. Ask for its scope first") : null;
    }

    static KeyFile LoadTheme(string path)
    {
        string theme = Path.GetFileNameWithoutExtension(path);
        if (!ThemeKey.IsMatch(theme)) throw new InvalidOperationException($"{path}: \"{theme}\" is not a theme key");
        var file = new KeyFile(path, theme, Read(path));
        if (file.Ids.Keys.FirstOrDefault(k => !k.StartsWith(file.Prefix, StringComparison.Ordinal)) is { } stray) throw new InvalidOperationException($"{path}: {stray} does not start with {file.Prefix}");
        var numbers = file.Ids.Values.Select(ThemeOf).Distinct().ToList();
        if (numbers.Contains(0) || numbers.Count > 1) throw new InvalidOperationException($"{path}: its FormIDs must all lie in one theme block");
        if (numbers.Count == 1) file.Block = BlockOf(numbers[0]);
        return file;
    }

    static SortedDictionary<string, uint> Read(string file) => File.Exists(file)
        ? new(JsonSerializer.Deserialize<Dictionary<string, uint>>(File.ReadAllText(file)), StringComparer.Ordinal)
        : new(StringComparer.Ordinal);

    static void Write(KeyFile file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file.Path)));
        File.WriteAllText(file.Path, JsonSerializer.Serialize(file.Ids, new JsonSerializerOptions { WriteIndented = true }).ReplaceLineEndings("\n") + "\n");
    }
}
