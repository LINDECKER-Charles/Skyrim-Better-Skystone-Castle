using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace CastleWorks;

/// <summary>Adds the works to a plugin that does not hold them.</summary>
static class WorksWriter
{
    /// <summary>BSC_Works looks its quest up by this FormID. The one of the first version of the works stays unused: a save remembers the
    /// properties of a quest that runs, not the ones of its plugin.</summary>
    public const uint QuestId = 0x02033E;

    /// <param name="masters">Masters of the plugin, in load order. The castle comes last.</param>
    /// <param name="patches">Collection patches: they furnish the same rooms.</param>
    public static void Write(SkyrimMod mod, FormKeyStore keys, IReadOnlyList<ISkyrimModGetter> masters, IReadOnlyList<ISkyrimModGetter> patches)
    {
        var masterCache = masters.Cast<ISkyrimModGetter>().ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var cache = masters.Append(mod).Concat(patches).ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var castle = masters[^1];
        var plugin = new PluginBuilder(mod, keys, masterCache);
        var hall = plugin.OwnCell(Rooms.Collections.Cell);
        var wing = plugin.OwnCell(Rooms.Crafting.Cell);

        var sectionWriter = new SectionWriter(plugin, masterCache, castle, hall, Rooms.Collections.OriginIn(hall));
        var sections = Catalog.Sections.Select(sectionWriter.Write).ToList();
        var merchantWriter = new MerchantWriter(plugin, wing, Rooms.Crafting.OriginIn(wing), new FreeSpace(wing, patches, cache));
        var merchants = Catalog.Merchants.Select(merchantWriter.Write).ToList();
        var showroom = new ShowroomWriter(plugin, wing);
        var kinds = new KindWriter(plugin, cache, castle, showroom);
        showroom.Write(kinds.Controllers);
        kinds.Write();

        mod.Quests.Add(CreateQuest(mod, QuestKey(keys),
            Scripts.Entry("BSC_Works", Scripts.Of("Sections", sections), Scripts.Of("Merchants", merchants), Scripts.Of("Decors", kinds.Controllers.Values),
                Scripts.Of("AllFree", plugin.AllFree))));
        if (mod.Worldspaces.Any(w => w.SubCells.Count > 0)) throw new InvalidOperationException("exterior cells were pulled into the plugin");

        Console.WriteLine($"{sections.Count} sections, {merchants.Count} merchants, {kinds.Controllers.Count} kinds of decoration");
    }

    public static FormKey QuestKey(FormKeyStore keys) =>
        keys["works"] is { ID: QuestId } key ? key : throw new InvalidOperationException($"BSC_Works looks for its quest under {QuestId:X6}");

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
