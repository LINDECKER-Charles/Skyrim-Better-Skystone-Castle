using System.Text.Json;
using Mutagen.Bethesda.Plugins;

namespace CastleWorks;

/// <summary>Gives every record of the works the same FormID from one run to the next: a save knows them by that number.</summary>
sealed class FormKeyStore
{
    /// <summary>Everything from here on belongs to the works.</summary>
    public const uint First = 0x020000;

    /// <summary>From here on, FormIDs that a script looks up by number: each one is chosen in the code, never given by the store.</summary>
    public const uint LookedUp = 0x0F0000;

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

    public uint Next => ids.Values.Where(id => id < LookedUp).DefaultIfEmpty(First - 1).Max() + 1;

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

    /// <summary>Record that a script finds by its FormID: the number cannot depend on the order in which the records are written.</summary>
    public FormKey Fixed(string name, uint id)
    {
        if (id < LookedUp) throw new InvalidOperationException($"{name}: {id:X6} is not in the range of the FormIDs that scripts look up");
        if (ids.FirstOrDefault(p => p.Value == id && p.Key != name) is { Key: { } other }) throw new InvalidOperationException($"{name}: {id:X6} belongs to {other}");
        if (ids.TryGetValue(name, out var known) && known != id) throw new InvalidOperationException($"{name} already has {known:X6}");
        ids[name] = id;
        return this[name];
    }

    public void Save() => File.WriteAllText(file, JsonSerializer.Serialize(ids, new JsonSerializerOptions { WriteIndented = true }).ReplaceLineEndings("\n") + "\n");
}
