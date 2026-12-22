using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleWorks;

/// <summary>Adds the works to a plugin that does not hold them.</summary>
static class WorksWriter
{
    /// <summary>BSC_Works looks its quest up by this FormID. The one of the first version of the works stays unused: a save remembers the
    /// properties of a quest that runs, not the ones of its plugin.</summary>
    public const uint QuestId = 0x02033E;

    /// LA_SS_NPCs, which the people of the castle followed.
    static readonly FormKey FormerSwitch = FormKey.Factory("938EE9:SkystoneCastle.esp");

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
        var sections = Catalog.Sections.Where(s => s.Gates.Length > 0).ToDictionary(s => s.Key, s => sectionWriter.Write(s));
        var merchantWriter = new MerchantWriter(plugin, wing, Rooms.Crafting.OriginIn(wing), new FreeSpace(wing, patches, cache));
        var merchants = Catalog.Merchants.Select(merchantWriter.Write).ToList();
        var rooms = new RoomWriter(plugin, castle);
        rooms.Write(plugin.PlaceHidden(hall, Rooms.Collections.OriginIn(hall), "marker:Gone", "BSC_GoneMarker", true).FormKey);
        var household = WriteHousehold(plugin, keys, rooms, hall, Rooms.Collections.OriginIn(hall), sections);
        var showroom = new ShowroomWriter(plugin, wing);
        var kinds = new KindWriter(plugin, cache, castle, showroom);
        showroom.Write(kinds.Controllers);
        kinds.Write();
        var vips = new VipWriter(plugin, wing);
        sections.Add(Catalog.VipQuarters, vips.Write(rooms, sectionWriter));
        rooms.CheckUses();

        mod.Quests.Add(CreateQuest(mod, QuestKey(keys),
            Scripts.Entry("BSC_Works", Scripts.Of("Sections", sections.Values), Scripts.Of("Merchants", merchants), Scripts.Of("Decors", kinds.Controllers.Values),
                Scripts.Of("Household", household), Scripts.Of("Vips", vips.Key), Scripts.Of("FormerSwitch", FormerSwitch), Scripts.Of("AllFree", plugin.AllFree))));
        if (mod.Worldspaces.Any(w => w.SubCells.Count > 0)) throw new InvalidOperationException("exterior cells were pulled into the plugin");

        Console.WriteLine($"{sections.Count} sections, {merchants.Count} merchants, {kinds.Controllers.Count} kinds of decoration");
    }

    /// <summary>The rooms that do something, and everyone who lives there.</summary>
    /// <returns>Quest of the household.</returns>
    static FormKey WriteHousehold(PluginBuilder plugin, FormKeyStore keys, RoomWriter rooms, Cell office, P3Float officeOrigin, IReadOnlyDictionary<string, FormKey> sections)
    {
        var npcs = new NpcFactory(plugin);
        var people = new PeopleWriter(plugin, rooms, npcs, office, officeOrigin, sections);
        people.Write();
        var guests = new GuestWriter(plugin, rooms, npcs, people, sections);
        guests.Write();
        var served = plugin.Global("glob:Served", "BSC_MealIsServed");
        var council = plugin.Global("glob:Council", "BSC_CouncilCalled");
        var household = new HouseholdWriter(plugin, rooms, people, guests, served, council);
        household.Write();
        guests.WriteRegister(household.Key);
        var services = new ServiceWriter(plugin, rooms, people, served, household.Key, office, officeOrigin);
        services.Write();
        new TableServiceWriter(plugin, rooms, people, keys.Fixed("tableservice", TableServiceWriter.QuestId)).Write(services.Kitchen,
            // The six beds of the Underkeep are taken; the Gatehouse has three, and only the envoy sleeps there.
            household.Sleep("Gatehouse", "beds", 23, 6), services.TooPoor);
        CouncilWriter.Write(plugin, rooms, people, council);
        return household.Key;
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
