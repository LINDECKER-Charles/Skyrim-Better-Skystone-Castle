using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Takes the works out of a plugin, so that they can be written again on rooms that have changed since.</summary>
static class WorksRemover
{
    public static bool IsWork(FormKey key, ModKey mod) => key.ModKey == mod && key.ID >= FormKeyStore.First;

    /// <summary>True for a condition on a purchase.</summary>
    public static bool IsOurs(IConditionGetter condition, ModKey mod) => condition.Data is IGetGlobalValueConditionDataGetter data && IsWork(data.Global.Link.FormKey, mod);

    /// <returns>Number of records removed.</returns>
    public static int Remove(SkyrimMod mod)
    {
        var works = mod.EnumerateMajorRecords().Select(r => r.FormKey).Where(k => IsWork(k, mod.ModKey)).ToHashSet();
        if (works.Count == 0) return 0;

        // References of the castle that the works changed: without them, they are what their master says.
        var gone = works.ToHashSet();
        foreach (var placed in mod.EnumerateMajorRecords<ICell>().SelectMany(c => c.Persistent.Concat(c.Temporary)))
        {
            bool follows = placed.EnableParent != null && works.Contains(placed.EnableParent.Reference.FormKey);
            if (placed.FormKey.ModKey != mod.ModKey && (follows || CastleReferences.IsNamed(placed))) gone.Add(placed.FormKey);
            else if (follows) placed.EnableParent = null;
            if (placed is IPlacedObject { NavigationDoorLink: { } link } door && works.Contains(link.NavMesh.FormKey)) door.NavigationDoorLink = null;
        }

        // Navigation meshes of the castle that lead to a door of the works, and the map that names the ones of our rooms: tools/navmesh writes them again.
        gone.UnionWith(mod.EnumerateMajorRecords<INavigationMeshGetter>().Where(m => m.FormKey.ModKey != mod.ModKey && m.Data?.DoorTriangles.Any(d => works.Contains(d.Door.FormKey)) == true).Select(m => m.FormKey));
        gone.UnionWith(mod.NavigationMeshInfoMaps.Where(m => m.MapInfos.Any(i => works.Contains(i.NavigationMesh.FormKey))).Select(m => m.FormKey));

        // Packages of the castle that wait for a section.
        gone.UnionWith(mod.Packages.Where(p => p.FormKey.ModKey != mod.ModKey && p.Conditions.Any(c => IsOurs(c, mod.ModKey))).Select(p => p.FormKey));

        // Cells of other plugins that only hold works were copied here for them.
        var borrowed = mod.EnumerateMajorRecords<ICell>().Where(c => c.FormKey.ModKey != mod.ModKey)
            .Where(c => c.Persistent.Concat(c.Temporary).Any() && c.Persistent.Concat(c.Temporary).All(r => gone.Contains(r.FormKey))).Select(c => c.FormKey).ToHashSet();
        gone.UnionWith(borrowed);

        // One by one in the cells: Remove does not look into the persistent cell of a worldspace.
        foreach (var cell in mod.EnumerateMajorRecords<ICell>())
        {
            cell.Persistent.RemoveAll(r => gone.Contains(r.FormKey));
            cell.Temporary.RemoveAll(r => gone.Contains(r.FormKey));
        }
        foreach (var world in mod.Worldspaces)
        {
            if (world.TopCell != null && borrowed.Contains(world.TopCell.FormKey)) world.TopCell = null;
            foreach (var subBlock in world.SubCells.SelectMany(b => b.Items)) subBlock.Items.RemoveAll(c => borrowed.Contains(c.FormKey));
            foreach (var block in world.SubCells) block.Items.RemoveAll(s => s.Items.Count == 0);
            world.SubCells.RemoveAll(b => b.Items.Count == 0);
        }
        mod.Remove(gone);
        foreach (var block in mod.Cells.Records) block.SubBlocks.RemoveAll(s => s.Cells.Count == 0);
        mod.Cells.Records.RemoveAll(b => b.SubBlocks.Count == 0);
        foreach (var world in mod.Worldspaces.Where(w => w.FormKey.ModKey != mod.ModKey && w.TopCell == null && w.SubCells.Count == 0).Select(w => w.FormKey).ToList()) mod.Worldspaces.Remove(world);

        var left = mod.EnumerateMajorRecords().Where(r => IsWork(r.FormKey, mod.ModKey)).ToList();
        if (left.Count > 0) throw new InvalidOperationException($"still there: {string.Join(", ", left.Take(5))}");
        return works.Count;
    }

    static void RemoveAll<T>(this Noggog.IExtendedList<T> list, Predicate<T> match)
    {
        for (int i = list.Count - 1; i >= 0; i--)
            if (match(list[i])) list.RemoveAt(i);
    }
}
