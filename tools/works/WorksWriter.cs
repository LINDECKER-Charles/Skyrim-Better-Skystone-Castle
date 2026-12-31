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

    /// <summary>What the works are written from. The files of <c>layouts</c> by default; tests give their own.</summary>
    /// <param name="MeshExists">True for a model that the game or the castle holds. By default, the archives and loose files of the game's Data.</param>
    /// <param name="Elements">Elements of each theme.</param>
    /// <param name="Objects">Statics and lights of this mod that the patches and the themes name.</param>
    public sealed record Inputs(IReadOnlyList<Themes.Theme> Themes = null, Zones Zones = null, Showroom Showroom = null, Func<string, bool> MeshExists = null,
        int Elements = CastleWorks.Themes.Elements, OwnObjects.Data Objects = null);

    /// <param name="masters">Masters of the plugin, in load order. The castle comes last.</param>
    /// <param name="patches">Collection patches: they furnish the same rooms.</param>
    public static void Write(SkyrimMod mod, FormKeyStore keys, IReadOnlyList<ISkyrimModGetter> masters, IReadOnlyList<ISkyrimModGetter> patches, Inputs inputs = null)
    {
        inputs ??= new();
        var themes = inputs.Themes ?? Themes.ReadAll();
        var zones = inputs.Zones ?? Layout.Zones();
        (themes, var room) = (inputs.Showroom ?? Showroom.Read()).TakeOver(themes);
        var masterCache = masters.Cast<ISkyrimModGetter>().ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        // Before the cache of the themes: a theme names them like records of the masters.
        OwnObjects.Write(mod, keys, masterCache, inputs.Objects ?? OwnObjects.Read());
        var cache = masters.Append(mod).Concat(patches).ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var castle = masters[^1];
        var plugin = new PluginBuilder(mod, keys, masterCache, zones);
        var hall = plugin.OwnCell(Rooms.Collections.Cell);
        var wing = plugin.OwnCell(Rooms.Crafting.Cell);

        var sectionWriter = new SectionWriter(plugin, masterCache, castle, hall, Rooms.Collections.OriginIn(hall));
        var sections = Catalog.Sections.Where(s => s.Gates.Length > 0).ToDictionary(s => s.Key, s => sectionWriter.Write(s));
        var merchantWriter = new MerchantWriter(plugin, wing, Rooms.Crafting.OriginIn(wing));
        var merchants = Catalog.Merchants.Where(m => !m.Later).Select(merchantWriter.Write).ToList();
        var rooms = new RoomWriter(plugin, castle);
        rooms.Write(plugin.PlaceHidden(hall, Rooms.Collections.OriginIn(hall), "marker:Gone", "BSC_GoneMarker", true).FormKey);
        // First, for the guests, who only go to the rooms that show.
        var hallRooms = new HallRoomsWriter(plugin, keys, hall);
        var household = WriteHousehold(plugin, keys, rooms, hall, Rooms.Collections.OriginIn(hall), sections, hallRooms);
        // Taken first: its script looks it up by number.
        var controller = keys.Fixed(Themes.ControllerKey, Themes.ControllerId);
        var showroom = new ShowroomWriter(plugin, wing, room);
        showroom.Write();
        showroom.OpenAlcove();
        // After the rooms and the household: what they already decided of a piece wins.
        var gallery = new GalleryWriter(plugin, keys, hall);
        var decor = new CastleDecorWriter(plugin, keys, cache, castle, zones, (name, editorId, disabled) => showroom.PlaceHidden(name, editorId, disabled), Rooms.All,
            Layout.Read<Layout.Room[]>("rooms"), dressed: gallery.Light());
        decor.Write();
        gallery.Write(rooms);
        new HallWingWriter(plugin, hall, GalleryWriter.Room.Read().OriginInCell).Write(HallWingWriter.Plan.Read());
        new WingWriter(plugin, wing).Write(WingWriter.Shell.Read(), WingWriter.ReadRooms());
        // After the wing, whose rooms hold their counters. Not in the quest: a save keeps the merchants it was made with.
        plugin.FormList(keys.Fixed("flst:LaterMerchants", MerchantWriter.LaterId), MerchantWriter.LaterName, Catalog.Merchants.Where(m => m.Later).Select(merchantWriter.Write).ToList());
        var vips = new VipWriter(plugin, wing);
        sections.Add(Catalog.VipQuarters, vips.Write(rooms, sectionWriter));
        // Not one of the sections of the quest: BSC_LaterPurchases holds it.
        var armory = new DeepArmoryWriter(plugin, keys, wing);
        var later = armory.Write(rooms, sectionWriter);
        var gardens = new GardensWriter(plugin, wing, GardensWriter.Room.Read())
            .Write(rooms, sectionWriter, keys.Find("ref:PersonGardener") ?? throw new InvalidOperationException("nobody tends the gardens"), mod.Quests[household]);
        var uniques = Uniques.Read();
        armory.Collect(masters, uniques, Replicas.Read(), room.Models ?? throw new InvalidOperationException("the unique items are placed by the size of their models"));
        var library = new LibraryWriter(plugin, keys).Write(rooms, sectionWriter, wing);
        var arcanaeum = ArcanaeumWriter.Room.Read();
        ArcanaeumWriter.Write(plugin, library.Cell, library.Origin, arcanaeum);
        ArcanaeumWriter.Retire(plugin, hall, Rooms.Collections.OriginIn(hall), library.Cell, library.Origin, arcanaeum);
        var books = Books.Read(uniques);
        BookWriter.Write(plugin, library.Cell, library.Origin, library.Layout.Shelves, library.Layout.Places, books, uniques.Items.SelectMany(i => i.Forms), room.Models, masters);
        StudyShelvesWriter.Write(plugin, rooms, castle, books);
        // After every place that sorts: the show stands over it.
        SortShowWriter.Write(plugin, path => room.Models.Meshes[CastleScenery.GameFiles.ModelPath(path)]);
        // Read by the save as it goes: a new purchase comes last.
        plugin.FormList(keys.Fixed("flst:Later", DeepArmoryWriter.LaterId), DeepArmoryWriter.LaterName, [later, library.Control, .. gardens]);
        var planner = new ThemePlanner(decor, zones, cache, room, inputs.MeshExists ?? MeshIndex.OfGame(), inputs.Elements);
        new ThemeWriter(plugin, decor, showroom, planner, section => section == Catalog.DeepArmory ? later : section == Catalog.GreatLibrary ? library.Control : sections.TryGetValue(section, out var key) ? key
            : throw new InvalidOperationException($"section {section} is not for sale: an element cannot need it")).Write(themes, controller, levels: new DetailWriter(plugin, cache, castle, patches, (showroom.Cell, showroom.Origin), path => DetailWriter.Look.Of(room.Models.Meshes[CastleScenery.GameFiles.ModelPath(path)])),
            rooms: (known, startsOn) => hallRooms.Write(gallery.Chest, known, startsOn));
        var ways = plugin.CutWays();
        rooms.CheckUses();

        mod.Quests.Add(CreateQuest(mod, QuestKey(keys),
            Scripts.Entry("BSC_Works", Scripts.Of("Sections", sections.Values), Scripts.Of("Merchants", merchants), Scripts.Of("Household", household),
                Scripts.Of("Vips", vips.Key), Scripts.Of("FormerSwitch", FormerSwitch), Scripts.Of("AllFree", plugin.AllFree))));
        ConfigMenuWriter.Write(plugin);
        var sign = plugin.Find<IPlacedObjectGetter>(PriceWriter.Sign).Placement.Position;
        PriceWriter.Write(plugin, plugin.CellOf(Exterior.CastleCells[Exterior.GridOf(sign)]), sign);
        CheckWorlds(mod);

        Console.WriteLine($"{sections.Count + 2 + gardens.Count} sections, {Catalog.Merchants.Length} merchants, {themes.Count} themes of {inputs.Elements} elements, {ways.Inside} ways cut inside, {ways.Outside} outside");
        foreach (string model in plugin.Unmeasured.Order(StringComparer.Ordinal))
            Console.WriteLine($"NOTE {model} has no size: people walk through it. Run tools/scenery.ps1 -Solids, then the works again");
    }

    /// The only cells of the world that the works may touch: the persistent one, and those the castle stands on.
    static void CheckWorlds(SkyrimMod mod)
    {
        var strays = mod.Worldspaces.SelectMany(w => w.EnumerateMajorRecords<ICellGetter>()).Where(c => !Exterior.MayHold(c.FormKey)).ToList();
        if (strays.Count > 0) throw new InvalidOperationException($"exterior cells were pulled into the plugin: {string.Join(", ", strays.Select(c => c.FormKey))}");
        var heavy = mod.Worldspaces.SelectMany(w => w.EnumerateMajorRecords<ICellGetter>()).Where(c => c.Landscape != null || c.NavigationMeshes.Count > 0).ToList();
        if (heavy.Count > 0) throw new InvalidOperationException($"the ground or the ways of the world were pulled into the plugin: {string.Join(", ", heavy.Select(c => c.FormKey))}");
    }

    /// <summary>The rooms that do something, and everyone who lives there.</summary>
    /// <returns>Quest of the household.</returns>
    static FormKey WriteHousehold(PluginBuilder plugin, FormKeyStore keys, RoomWriter rooms, Cell office, P3Float officeOrigin, IReadOnlyDictionary<string, FormKey> sections, HallRoomsWriter hall)
    {
        var npcs = new NpcFactory(plugin);
        var people = new PeopleWriter(plugin, rooms, npcs, office, officeOrigin, sections);
        people.Write();
        var guests = new GuestWriter(plugin, rooms, npcs, people, sections);
        guests.Write();
        var served = plugin.Global("glob:Served", "BSC_MealIsServed");
        var council = plugin.Global("glob:Council", "BSC_CouncilCalled");
        var household = new HouseholdWriter(plugin, rooms, people, guests, served, council, new GalleryVisits(plugin, office, GalleryWriter.Room.Read(), served, guests.Rooms.Count, hall));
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
