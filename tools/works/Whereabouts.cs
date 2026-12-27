using System.Text.Json;
using System.Text.RegularExpressions;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Reads out of the plugins where an item comes from: the evidence behind the hints of the empty places (<see cref="Hints"/>). It follows every record that names the item, up to
/// what stands in the world: a reference lying in a cell, a chest, someone who carries it, a list of random loot, a quest. It writes facts, never sentences.</summary>
sealed class Whereabouts
{
    /// <param name="Kind">What names the item: a record type, or "placed".</param>
    /// <param name="Name">EditorID and name of the record.</param>
    /// <param name="Uses">Scripts and properties that hold the item, aliases that make it.</param>
    /// <param name="Places">Where references of the record stand.</param>
    /// <param name="From">What names the record in its turn.</param>
    public sealed record Source(string Kind, string Key, string Name, IReadOnlyList<string> Uses, IReadOnlyList<Spot> Places, int More, IReadOnlyList<Source> From);

    /// <param name="Hold">Of the locations around the cell, the smallest first.</param>
    /// <param name="Near">Out of doors: the nearest place of the map, how far and which way, in units of the game.</param>
    public sealed record Spot(string Ref, string Cell, string World, string Hold, string Near, float[] At, string Flags);

    public sealed record Item(string Key, string Kind, string Name, IReadOnlyList<Spot> Places, int More, IReadOnlyList<Source> From);

    /// A list that half of the game draws from says nothing past its first lines.
    const int MostPlaces = 12, MostSources = 24, Deepest = 6;

    readonly Dictionary<FormKey, ISkyrimMajorRecordGetter> records = new();
    readonly Dictionary<FormKey, HashSet<FormKey>> namedBy = new();
    readonly Dictionary<FormKey, List<Placed>> placedOf = new();
    readonly Dictionary<FormKey, Placed> placed = new();
    /// <summary>A place is told by what the map of the game shows, not by the marks that a mod puts on its own pieces.</summary>
    static readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase) { "Skyrim.esm", "Update.esm", "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm" };
    readonly List<(IWorldspaceGetter World, P3Float At, string Name)> marks = [];

    sealed record Placed(IPlacedGetter Ref, ICellGetter Cell, IWorldspaceGetter World);

    /// <param name="mods">In load order: the last one that writes a record wins.</param>
    public Whereabouts(IReadOnlyList<ISkyrimModGetter> mods)
    {
        foreach (var mod in mods)
        {
            foreach (var cell in mod.Cells.Records.SelectMany(b => b.SubBlocks).SelectMany(b => b.Cells)) Visit(cell, null);
            foreach (var world in mod.Worldspaces)
            {
                records[world.FormKey] = world;
                if (world.TopCell != null) Visit(world.TopCell, world);
                foreach (var cell in world.SubCells.SelectMany(b => b.Items).SelectMany(b => b.Items)) Visit(cell, world);
            }
            foreach (var record in mod.EnumerateMajorRecords<ISkyrimMajorRecordGetter>().Where(r => r is not (IPlacedGetter or ICellGetter or IWorldspaceGetter or ILandscapeGetter or INavigationMeshGetter or IRaceGetter)))
                records[record.FormKey] = record;
        }
        foreach (var one in placed.Values)
        {
            if (BaseOf(one.Ref) is { } what) (placedOf.TryGetValue(what, out var all) ? all : placedOf[what] = []).Add(one);
            if (one.Ref is IPlacedObjectGetter { MapMarker: { Name.String: { Length: > 0 } name } } mark && Known.Contains(mark.FormKey.ModKey.FileName.String)) marks.Add((one.World, mark.Placement.Position, name));
            // What only a reference says: the owner, the lock and what its script holds.
            if (one.Ref is IHaveVirtualMachineAdapterGetter { VirtualMachineAdapter: { } scripts }) foreach (var link in scripts.EnumerateFormLinks()) Name(link.FormKey, one.Ref.FormKey);
        }
        foreach (var record in records.Values) foreach (var link in record.EnumerateFormLinks()) Name(link.FormKey, record.FormKey);
    }

    void Visit(ICellGetter cell, IWorldspaceGetter world)
    {
        // A later plugin that only adds to a cell repeats its record: the names stay.
        if (!records.TryGetValue(cell.FormKey, out var known) || cell.Name?.String != null || (known as ICellGetter)?.Name?.String == null) records[cell.FormKey] = cell;
        foreach (var one in cell.Persistent.Concat(cell.Temporary)) placed[one.FormKey] = new(one, cell, world);
    }

    void Name(FormKey item, FormKey by)
    {
        if (item.IsNull || item == by) return;
        (namedBy.TryGetValue(item, out var all) ? all : namedBy[item] = []).Add(by);
    }

    static FormKey? BaseOf(IPlacedGetter one) => one switch { IPlacedObjectGetter o => o.Base.FormKey, IPlacedNpcGetter n => n.Base.FormKey, _ => null };

    public IEnumerable<Item> Of(IEnumerable<FormKey> items) => items.Distinct().Select(key =>
    {
        records.TryGetValue(key, out var record);
        // A list of references names places already: each stands where it is.
        return placed.TryGetValue(key, out var one)
            ? new Item(key.ToString(), "placed", NameOf(records.GetValueOrDefault(BaseOf(one.Ref) ?? default), key), [SpotOf(one)], 0, Sources(key, [key], 1))
            : new Item(key.ToString(), KindOf(record), NameOf(record, key), Spots(key), Extra(key), Sources(key, [key], 1));
    });

    IReadOnlyList<Source> Sources(FormKey item, HashSet<FormKey> path, int depth)
    {
        if (depth > Deepest || !namedBy.TryGetValue(item, out var all)) return [];
        var found = new List<Source>();
        foreach (var by in all.OrderBy(k => k.ToString(), StringComparer.Ordinal))
        {
            if (path.Contains(by)) continue;
            if (placed.TryGetValue(by, out var one))
            {
                found.Add(new("placed", by.ToString(), NameOf(records.GetValueOrDefault(BaseOf(one.Ref) ?? default), by), UsesOf(one.Ref, item), [SpotOf(one)], 0, []));
                continue;
            }
            var record = records[by];
            // Only what can hand an item over is followed up. The rest names it, and that is all.
            bool goesOn = record is ILeveledItemGetter or IContainerGetter or INpcGetter or IOutfitGetter or ILeveledNpcGetter or IFormListGetter;
            found.Add(new(KindOf(record), by.ToString(), NameOf(record, by), UsesOf(record, item), record is IQuestGetter ? [] : Spots(by), record is IQuestGetter ? 0 : Extra(by),
                goesOn ? Sources(by, [.. path, by], depth + 1) : []));
            if (found.Count == MostSources) break;
        }
        return found;
    }

    IReadOnlyList<Spot> Spots(FormKey what) => placedOf.TryGetValue(what, out var all) ? all.Take(MostPlaces).Select(SpotOf).ToList() : [];
    int Extra(FormKey what) => placedOf.TryGetValue(what, out var all) ? Math.Max(0, all.Count - MostPlaces) : 0;

    Spot SpotOf(Placed one)
    {
        var at = (one.Ref as IPlacedObjectGetter)?.Placement?.Position ?? (one.Ref as IPlacedNpcGetter)?.Placement?.Position ?? default;
        var cell = (ICellGetter)records[one.Cell.FormKey];
        var flags = new List<string>();
        if ((one.Ref.MajorRecordFlagsRaw & PluginBuilder.DisabledFlag) != 0) flags.Add("disabled");
        if (one.Ref is IPlacedObjectGetter { EnableParent: { } parent }) flags.Add("follows " + parent.Reference.FormKey);
        if (one.Ref is IPlacedObjectGetter { Lock: { } locked }) flags.Add("locked " + locked.Level);
        return new(one.Ref.FormKey.ToString(), NameOf(cell, cell.FormKey), one.World == null ? null : one.World.Name?.String ?? one.World.EditorID, HoldOf(cell), one.World == null ? null : Near(one.World, at),
            [at.X, at.Y, at.Z], flags.Count == 0 ? null : string.Join(", ", flags));
    }

    string HoldOf(ICellGetter cell)
    {
        var names = new List<string>();
        for (var at = cell.Location.FormKey; !at.IsNull && records.TryGetValue(at, out var found) && found is ILocationGetter place && names.Count < 8; at = place.ParentLocation.FormKey)
            names.Add(place.Name?.String ?? place.EditorID);
        return names.Count == 0 ? null : string.Join(" < ", names);
    }

    static readonly string[] Winds = ["east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east"];

    /// The two nearest: the first may be a camp that nobody knows.
    string Near(IWorldspaceGetter world, P3Float at)
    {
        var near = marks.Where(m => m.World?.FormKey == world.FormKey).Select(m => (m.Name, X: at.X - m.At.X, Y: at.Y - m.At.Y)).OrderBy(m => m.X * m.X + m.Y * m.Y).Take(2).ToList();
        return near.Count == 0 ? null : string.Join("; ", near.Select(m => $"{MathF.Sqrt(m.X * m.X + m.Y * m.Y):0} {Winds[((int)MathF.Round(MathF.Atan2(m.Y, m.X) / (MathF.PI / 4)) + 8) % 8]} of {m.Name}"));
    }

    IReadOnlyList<string> UsesOf(IMajorRecordGetter record, FormKey item)
    {
        var uses = new List<string>();
        if (record is IHaveVirtualMachineAdapterGetter { VirtualMachineAdapter: { } held })
        {
            foreach (var script in held.Scripts) Add(script);
            if (held is IQuestAdapterGetter quest)
            {
                if (quest.FileName is { Length: > 0 }) uses.AddRange(quest.Fragments.Count > 0 && uses.Count > 0 ? ["fragments " + quest.FileName] : []);
                foreach (var alias in quest.Aliases) foreach (var script in alias.Scripts) Add(script, $"alias {alias.Property.Alias}: ");
            }
        }
        if (record is IQuestGetter { Aliases: { } aliases })
            foreach (var alias in aliases.Where(a => a.EnumerateFormLinks().Any(l => l.FormKey == item)))
                uses.Add($"alias {alias.ID} {alias.Name}{(alias.CreateReferenceToObject?.Object.FormKey == item ? $" made at {HolderOf(aliases, alias.CreateReferenceToObject.AliasID)} ({alias.CreateReferenceToObject.Create})" : "")}{(alias.Flags?.HasFlag(QuestAlias.Flag.QuestObject) == true ? ", quest object" : "")}");
        return uses;

        void Add(IScriptEntryGetter script, string before = "")
        {
            foreach (var property in script.Properties.Where(p => p.EnumerateFormLinks().Any(l => l.FormKey == item))) uses.Add($"{before}{script.Name}.{property.Name}");
        }
    }

    /// The alias that a quest gives an item to, and the one reference or person that fills it, when the record names it.
    string HolderOf(IEnumerable<IQuestAliasGetter> aliases, int id)
    {
        if (aliases.FirstOrDefault(a => a.ID == id) is not { } holder) return $"alias {id}";
        string who = holder.ForcedReference is { IsNull: false } forced
            ? placed.TryGetValue(forced.FormKey, out var one) ? $"{NameOf(records.GetValueOrDefault(BaseOf(one.Ref) ?? default), forced.FormKey)}, {Where(SpotOf(one))}" : forced.FormKey.ToString()
            : holder.UniqueActor is { IsNull: false } actor ? NameOf(records.GetValueOrDefault(actor.FormKey), actor.FormKey) : null;
        return $"alias {id} {holder.Name}{(who == null ? "" : $" = {who}")}";

        static string Where(Spot spot) => $"{spot.Cell} {spot.Near} [{spot.Hold}]";
    }

    static string KindOf(IMajorRecordGetter record) => record == null ? "unknown" : record.Registration.Name;

    static string NameOf(IMajorRecordGetter record, FormKey key)
    {
        string name = record is IDialogResponsesGetter line ? line.Responses.FirstOrDefault()?.Text?.String : (record as Mutagen.Bethesda.Plugins.Aspects.INamedGetter)?.Name;
        return record?.EditorID is { } id ? name is { Length: > 0 } ? $"{id} \"{name}\"" : id : name is { Length: > 0 } ? $"\"{name}\"" : key.ToString();
    }

    static readonly Regex Key = new(@"[0-9A-F]{6}:[^""\r\n]+?\.es[mpl]", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>Every FormKey that a file names, whatever the file.</summary>
    public static IReadOnlyList<FormKey> KeysIn(string text) => Key.Matches(text).Select(m => FormKey.Factory(m.Value)).Distinct().ToList();

    public static void Write(string output, string items, IReadOnlyList<ISkyrimModGetter> mods)
    {
        var known = mods.Select(m => m.ModKey).ToHashSet();
        var keys = KeysIn(File.ReadAllText(items)).Where(k => known.Contains(k.ModKey)).ToList();
        var found = new Whereabouts(mods).Of(keys).ToList();
        File.WriteAllText(output, JsonSerializer.Serialize(found, new JsonSerializerOptions
        {
            WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        }).ReplaceLineEndings("\n") + "\n");
        Console.WriteLine($"{found.Count} items, {found.Count(i => i.Places.Count == 0 && i.From.Count == 0)} that nothing names");
    }
}
