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

    /// <summary>Writes every patch into a folder: as it is, or with its rooms put right and the Skyshards on their map (<see cref="ShardMapWriter"/>).</summary>
    public static void Write(IEnumerable<string> patches, ISkyrimModGetter castle, ISkyrimModGetter main, IReadOnlyList<ModKey> masters, string folder)
    {
        foreach (string file in patches)
        {
            var patch = SkyrimMod.CreateFromBinary(file, SkyrimRelease.SkyrimSE);
            bool furnished = ShardMapWriter.Furnish(patch, main);
            var changed = Follow(patch, castle, main);
            string output = Path.Combine(folder, Path.GetFileName(file));
            if (!furnished && changed.Count == 0)
            {
                File.Copy(file, output, true);
                continue;
            }
            var known = patch.ModHeader.MasterReferences.Select(m => m.Master).ToList();
            patch.WriteToBinary(output, new BinaryWriteParameters
            {
                MastersListOrdering = new MastersListOrderingByLoadOrder(masters.Concat(known).Append(main.ModKey).Distinct()),
                NextFormID = NextFormIDOption.NoCheck,
            });
            var lost = known.Except(MastersOf(output)).ToList();
            if (lost.Count > 0) throw new InvalidOperationException($"{patch.ModKey} would lose the master(s) {string.Join(", ", lost)}");
            if (changed.Count > 0) Console.WriteLine($"{patch.ModKey}: {changed.Count} room(s) as in the main plugin: {string.Join(", ", changed.Select(c => c.EditorID ?? c.FormKey.ToString()))}");
        }
    }

    static List<ModKey> MastersOf(string file)
    {
        using var mod = SkyrimMod.CreateFromBinaryOverlay(file, SkyrimRelease.SkyrimSE);
        return mod.ModHeader.MasterReferences.Select(m => m.Master).ToList();
    }
}
