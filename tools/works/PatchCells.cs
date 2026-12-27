using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Keeps the rooms of our patches as the main plugin leaves them. A patch that adds a piece to a room carries the record of that room and
/// loads last: an older copy would take back the fog that a theme needs.</summary>
static class PatchCells
{
    /// What a room is, without what stands in it.
    static readonly Cell.TranslationMask Room = new(true)
    {
        Persistent = false, Temporary = false, NavigationMeshes = false, Landscape = false,
        Timestamp = false, UnknownGroupData = false, PersistentTimestamp = false, PersistentUnknownGroupData = false, TemporaryTimestamp = false, TemporaryUnknownGroupData = false,
        FormVersion = false, Version2 = false, VersionControl = false,
    };

    /// <param name="before">The plugins that say what the rooms are, the last one winning: the castle, then our main plugin.</param>
    /// <returns>The rooms that the patch described otherwise.</returns>
    public static IReadOnlyList<ICellGetter> Follow(ISkyrimMod patch, params ISkyrimModGetter[] before)
    {
        var rooms = new Dictionary<FormKey, ICellGetter>();
        foreach (var cell in before.SelectMany(m => m.EnumerateMajorRecords<ICellGetter>())) rooms[cell.FormKey] = cell;
        var changed = new List<ICellGetter>();
        foreach (var cell in patch.EnumerateMajorRecords<Cell>().ToList())
        {
            if (!rooms.TryGetValue(cell.FormKey, out var room) || cell.Equals(room, Room)) continue;
            cell.DeepCopyIn(room, out _, Room);
            changed.Add(cell);
        }
        return changed;
    }

    /// <summary>Writes every patch into a folder: as it is, or with its rooms put right, the Skyshards on their map (<see cref="ShardMapWriter"/>) and its casts beside their pieces (<see cref="Exhibits.LeadAll"/>).</summary>
    public static void Write(IEnumerable<string> patches, ISkyrimModGetter castle, ISkyrimModGetter main, IReadOnlyList<ModKey> masters, string folder)
    {
        foreach (string file in patches)
        {
            var patch = SkyrimMod.CreateFromBinary(file, SkyrimRelease.SkyrimSE);
            bool furnished = ShardMapWriter.Furnish(patch, main);
            var changed = Follow(patch, castle, main);
            int led = Exhibits.LeadAll(patch);
            bool hinted = Hints.Write(patch, main.ModKey);
            string output = Path.Combine(folder, Path.GetFileName(file));
            if (!furnished && changed.Count == 0 && led == 0 && !hinted)
            {
                File.Copy(file, output, true);
                continue;
            }
            var known = patch.ModHeader.MasterReferences.Select(m => m.Master).ToList();
            Save(patch, masters.Concat(known).Append(main.ModKey), output);
            var lost = known.Except(MastersOf(output)).ToList();
            if (lost.Count > 0) throw new InvalidOperationException($"{patch.ModKey} would lose the master(s) {string.Join(", ", lost)}");
            if (led > 0) Console.WriteLine($"{patch.ModKey}: {led} casts follow the marker of their piece");
            if (changed.Count > 0) Console.WriteLine($"{patch.ModKey}: {changed.Count} room(s) as in the main plugin: {string.Join(", ", changed.Select(c => c.EditorID ?? c.FormKey.ToString()))}");
        }
    }

    /// <summary>Writes the collections that have a layout (<see cref="CollectionWriter"/>) into the same folder, with their FormIDs.</summary>
    /// <param name="before">The game, the castle, then our main plugin.</param>
    /// <param name="keys">Folder of their FormIDs, one file for each.</param>
    public static void WriteCollections(IEnumerable<(CollectionLayout Layout, Collectibles Mod)> collections, IReadOnlyList<ISkyrimModGetter> before, string keys, string folder)
    {
        foreach (var (layout, mod) in collections)
        {
            var own = FormKeyStore.OfPatch(Path.Combine(keys, layout.Patch + ".json"), ModKey.FromFileName(layout.Plugin));
            Hints.Reserve(own, layout.Patch);
            var patch = CollectionWriter.Write(layout, mod, before, own);
            Hints.Write(patch, before[^1].ModKey);
            Save(patch, before.Select(m => m.ModKey).Append(ModKey.FromFileName(mod.Plugin)), Path.Combine(folder, layout.Plugin));
            own.Save();
            Console.WriteLine($"{layout.Plugin}: {layout.Pieces.Length} pieces of {mod.Plugin}, {own.Unused.Count} FormIDs no longer used, next {own.NextFormID:X6}");
        }
    }

    static void Save(SkyrimMod patch, IEnumerable<ModKey> order, string output) => patch.WriteToBinary(output, new BinaryWriteParameters
    {
        MastersListOrdering = new MastersListOrderingByLoadOrder(order.Distinct()),
        NextFormID = NextFormIDOption.NoCheck,
    });

    static List<ModKey> MastersOf(string file)
    {
        using var mod = SkyrimMod.CreateFromBinaryOverlay(file, SkyrimRelease.SkyrimSE);
        return mod.ModHeader.MasterReferences.Select(m => m.Master).ToList();
    }
}
