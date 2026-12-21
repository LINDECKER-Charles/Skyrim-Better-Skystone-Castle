using System.Text.Json;
using Mutagen.Bethesda.Plugins;

namespace CastleWorks;

/// <summary>Gives every record of the works the same FormID from one run to the next: a save knows them by that number.</summary>
sealed class FormKeyStore
{
    /// <summary>Everything from here on belongs to the works.</summary>
    public const uint First = 0x020000;

    readonly string file;
    readonly ModKey mod;
    readonly SortedDictionary<string, uint> ids;
    readonly HashSet<string> used = new();

    public FormKeyStore(string file, ModKey mod)
    {
        this.file = file;
        this.mod = mod;
        ids = File.Exists(file)
            ? new(JsonSerializer.Deserialize<Dictionary<string, uint>>(File.ReadAllText(file)), StringComparer.Ordinal)
            : new(StringComparer.Ordinal);
    }

    public uint Next => ids.Count == 0 ? First : ids.Values.Max() + 1;

    public IReadOnlyList<string> Unused => ids.Keys.Where(k => !used.Contains(k)).ToList();

    public FormKey this[string name]
    {
        get
        {
            if (!used.Add(name)) throw new InvalidOperationException($"two records are named {name}");
            if (!ids.TryGetValue(name, out var id)) ids[name] = id = Next;
            return new FormKey(mod, id);
        }
    }

    public void Save() => File.WriteAllText(file, JsonSerializer.Serialize(ids, new JsonSerializerOptions { WriteIndented = true }).ReplaceLineEndings("\n") + "\n");
}
