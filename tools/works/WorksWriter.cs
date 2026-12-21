using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Adds the works to a plugin that does not hold them.</summary>
static class WorksWriter
{
    /// <param name="masters">Masters of the plugin, in load order. The castle comes last.</param>
    /// <param name="patches">Collection patches: they furnish the same rooms.</param>
    public static void Write(SkyrimMod mod, FormKeyStore keys, IReadOnlyList<ISkyrimModGetter> masters, IReadOnlyList<ISkyrimModGetter> patches)
    {
        var quest = keys["quest"];
        if (quest.ID != FormKeyStore.First) throw new InvalidOperationException("BSC_Works looks for its quest under the first FormID");

        var masterCache = masters.Cast<ISkyrimModGetter>().ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var cache = masters.Append(mod).Concat(patches).ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var plugin = new PluginBuilder(mod, keys, masterCache);
        var hall = plugin.OwnCell(Rooms.Collections.Cell);
        var hallOrigin = DecorWriter.OriginOf(Rooms.Collections, hall);
        var wing = plugin.OwnCell(Rooms.Crafting.Cell);

        var sectionWriter = new SectionWriter(plugin, masterCache, masters[^1], hall, hallOrigin);
        var sections = Catalog.Sections.Select(sectionWriter.Write).ToList();
        var merchantWriter = new MerchantWriter(plugin, wing, DecorWriter.OriginOf(Rooms.Crafting, wing), new FreeSpace(wing, patches, cache));
        var merchants = Catalog.Merchants.Select(merchantWriter.Write).ToList();
        var bookBounds = mod.Activators.Single(a => a.EditorID == "BSC_CollectionRegister").ObjectBounds.DeepCopy();
        var decorWriter = new DecorWriter(plugin, cache, patches, hall, hallOrigin, bookBounds);
        foreach (var rooms in Rooms.All) decorWriter.Write(rooms);

        mod.Quests.Add(CreateQuest(mod, quest,
            Scripts.Entry("BSC_Works", Scripts.Of("Sections", sections), Scripts.Of("Merchants", merchants),
                Scripts.Of("Decors", decorWriter.Paid), Scripts.Of("Slots", decorWriter.Slots), Scripts.Of("AllFree", plugin.AllFree))));
        if (mod.Worldspaces.Any(w => w.SubCells.Count > 0)) throw new InvalidOperationException("exterior cells were pulled into the plugin");

        Console.WriteLine($"{sections.Count} sections, {merchants.Count} merchants, {decorWriter.Paid.Count} paid styles, {decorWriter.Slots.Count} slots in {Rooms.All.Sum(h => h.Rooms.Length)} rooms");
    }

    /// The quest of the configuration menu already has the right shape: started with the game, one alias on the player.
    static Quest CreateQuest(SkyrimMod mod, FormKey key, ScriptEntry script)
    {
        var quest = new Quest(key, SkyrimRelease.SkyrimSE);
        quest.DeepCopyIn(mod.Quests.Single(q => q.EditorID == "BSC_ConfigMenuQuest"), new Quest.TranslationMask(true) { FormKey = false });
        quest.EditorID = "BSC_WorksQuest";
        quest.VirtualMachineAdapter.Scripts.Clear();
        quest.VirtualMachineAdapter.Scripts.Add(script);
        var alias = quest.VirtualMachineAdapter.Aliases.Single();
        alias.Property.Object.SetTo(key);
        alias.Scripts.Clear();
        alias.Scripts.Add(Scripts.Entry("BSC_WorksLoader"));
        return quest;
    }
}
