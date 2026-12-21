using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Takes the works out of a plugin, so that they can be written again on rooms that have changed since.</summary>
static class WorksRemover
{
    public static bool IsWork(FormKey key, ModKey mod) => key.ModKey == mod && key.ID >= FormKeyStore.First;

    /// <returns>Number of records removed.</returns>
    public static int Remove(SkyrimMod mod)
    {
        var works = mod.EnumerateMajorRecords().Select(r => r.FormKey).Where(k => IsWork(k, mod.ModKey)).ToHashSet();
        if (works.Count == 0) return 0;

        // Cells of other plugins that only hold works were copied here for them.
        var cells = mod.EnumerateMajorRecords<ICell>().Where(c => c.FormKey.ModKey != mod.ModKey).ToList();
        var borrowed = cells.Where(c => c.Persistent.Concat(c.Temporary).Any() && c.Persistent.Concat(c.Temporary).All(r => works.Contains(r.FormKey))).Select(c => c.FormKey).ToHashSet();

        foreach (var cell in mod.EnumerateMajorRecords<ICell>())
        {
            cell.Persistent.RemoveAll(r => works.Contains(r.FormKey));
            cell.Temporary.RemoveAll(r => works.Contains(r.FormKey));
            foreach (var placed in cell.Persistent.Concat(cell.Temporary).OfType<PlacedObject>())
                if (placed.EnableParent != null && works.Contains(placed.EnableParent.Reference.FormKey)) placed.EnableParent = null;
        }
        RemoveFrom(mod.Quests, r => works.Contains(r.FormKey));
        RemoveFrom(mod.Globals, r => works.Contains(r.FormKey));
        RemoveFrom(mod.Messages, r => works.Contains(r.FormKey));
        RemoveFrom(mod.Activators, r => works.Contains(r.FormKey));

        foreach (var block in mod.Cells.Records)
        {
            foreach (var sub in block.SubBlocks) sub.Cells.RemoveAll(c => borrowed.Contains(c.FormKey));
            block.SubBlocks.RemoveAll(s => s.Cells.Count == 0);
        }
        mod.Cells.Records.RemoveAll(b => b.SubBlocks.Count == 0);
        RemoveFrom(mod.Worldspaces, w => w.TopCell != null && borrowed.Contains(w.TopCell.FormKey) && w.SubCells.Count == 0);

        var left = mod.EnumerateMajorRecords().Where(r => IsWork(r.FormKey, mod.ModKey)).ToList();
        if (left.Count > 0) throw new InvalidOperationException($"still there: {string.Join(", ", left.Take(5))}");
        return works.Count;
    }

    static void RemoveFrom<T>(IGroup<T> group, Func<T, bool> match) where T : class, IMajorRecordInternal
    {
        foreach (var key in group.Where(match).Select(r => r.FormKey).ToList()) group.Remove(key);
    }

    static void RemoveAll<T>(this Noggog.IExtendedList<T> list, Predicate<T> match)
    {
        for (int i = list.Count - 1; i >= 0; i--)
            if (match(list[i])) list.RemoveAt(i);
    }
}
