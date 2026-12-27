using CastleAudit;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleTests;

/// <summary>The smallest set of plugins that passes every check of the audit once decoration themes are added (<see cref="MiniThemeAudit"/>,
/// <see cref="AddThemes"/>): a game with a few items, a castle with a cellar, our plugin with one section, a small household, two beds for followers, one sorting chest, a collection of one piece with the templates of its glass,
/// the arcanaeum with its map, one light and one flag, the refuge that the observatory became, two shards whose crystals stand on the map, a page to click and a merchant of weapons.
/// A test breaks one thing and expects to see it reported.</summary>
sealed class MiniCastle
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const int Persistent = 0x400, Disabled = 0x800, HeldInPlace = 0x20000000;

    /// Far enough from the origin of the cell.
    public static readonly P3Float Here = new(8192, 8192, 0);

    public static readonly FormKey RockQuest = FormKey.Factory("00080B:Skyrim.esm"), OtherQuest = FormKey.Factory("00080D:Skyrim.esm");

    /// <summary>What replicas are made of, the bench they are made at, and a crown with a power.</summary>
    public static readonly FormKey Gravel = FormKey.Factory("00080E:Skyrim.esm"), Bench = FormKey.Factory("00080F:Skyrim.esm"), Crown = FormKey.Factory("000810:Skyrim.esm");

    public static readonly (string Item, string Bin)[] Sorted = { ("Sword", "OneHanded"), ("MagicSword", "EnchantedWeapons"), ("Rock", "Misc") };

    readonly SkyrimMod game = new(ModKey.FromFileName("Skyrim.esm"), Release);
    readonly SkyrimMod castle = new(ModKey.FromFileName("SkystoneCastle.esp"), Release);
    readonly FormKey works;
    readonly FormKeyStore keys;

    /// <summary>FormIDs of the works, by key.</summary>
    public FormKeyStore Keys => keys;

    /// Wrote the works of the castle, and can write more.
    public PluginBuilder Builder { get; }

    public SkyrimMod Main { get; } = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), Release);
    public SkyrimMod Patch { get; } = new(ModKey.FromFileName("BetterSkystoneCastle-Ducks.esp"), Release);

    public Cell Hall { get; }

    /// <summary>The castle's keep: the one decorated cell.</summary>
    public Cell Keep { get; }
    public PlacedObject DoorInside { get; private set; }
    public PlacedObject DoorToCellar { get; private set; }
    public Book Deed { get; private set; }

    /// In the cellar, the guard with an enable parent of the castle.
    public FormKey Lamp { get; private set; }
    public FormKey Bed { get; private set; }
    public FormKey Guard { get; private set; }

    /// Sends the people of the castle to the cellar.
    public FormKey Habit { get; private set; }

    /// Out in the world, far from its persistent cell.
    public FormKey Sentry { get; private set; }

    public Quest Works { get; private set; }
    public MiniHousehold Household { get; private set; }
    public MiniCouncil Council { get; private set; }
    public MiniVips Vips { get; private set; }
    public MiniGardens Gardens { get; private set; }

    /// <summary>A plant of the game, and what another one gives in place of the real thing.</summary>
    public Tree GardenTree { get; }
    public MiscItem HiddenHarvest { get; }

    public MiniBath Bath { get; private set; }
    public PlacedObject Section { get; private set; }
    public PlacedObject SectionMarker { get; private set; }
    public PlacedObject Boards { get; private set; }
    public PlacedObject SortChest { get; private set; }
    public Container Bin { get; private set; }
    public FormList Items { get; private set; }
    public FormList Pieces { get; private set; }
    public PlacedObject Piece { get; private set; }
    public PlacedObject Spot { get; private set; }
    public PlacedObject ChestMarker { get; private set; }
    public PlacedObject HiddenShapes { get; private set; }
    public TextureSet Glass { get; private set; }
    public TextureSet Clear { get; private set; }
    public PlacedObject PlainTemplate { get; private set; }
    public PlacedObject GlassTemplate { get; private set; }
    /// The arcanaeum, in the hall.
    public PlacedObject Entrance { get; private set; }
    public PlacedObject SkyMap { get; private set; }
    public PlacedObject SkyDoor { get; private set; }
    public Cell Library { get; }

    /// <summary>The bookcase of the library that empties the one of the former arcanaeum, and that one.</summary>
    public PlacedObject MovedBookcase { get; private set; }
    public PlacedObject FormerBookcase { get; private set; }

    /// <summary>The flag of a capital on the map.</summary>
    public PlacedObject SkyCapital { get; private set; }

    /// <summary>What is left of the observatory, and the marker by which a script knows it.</summary>
    public Cell Refuge { get; private set; }
    public PlacedObject RefugeMarker { get; private set; }

    /// The copy of the library that the patch places its crystals in.
    public Cell ShardRoom { get; private set; }

    /// First shard: the crystal its map lights, and what stands for it until then.
    public PlacedObject ShardLight { get; private set; }
    public PlacedObject ShardMissing { get; private set; }

    /// <summary>What lights up with the only hold of the yard: when one of its shards is found, and when both are.</summary>
    public PlacedObject ShardZone { get; private set; }
    public PlacedObject ShardWhole { get; private set; }

    /// <summary>The golden crystals of the hold.</summary>
    public PlacedObject ShardGold { get; private set; }

    /// <summary>The candlestick of <see cref="ShardZone"/>.</summary>
    public PlacedObject ShardZoneLight { get; private set; }

    /// <summary>Where the first shard takes the player, and the star that brings them back.</summary>
    public PlacedObject ShardLanding { get; private set; }
    public PlacedObject SkyStar { get; private set; }

    /// Invisible click trigger over a page.
    public PlacedObject Page { get; private set; }

    public Faction Vendor { get; private set; }
    public Container Stock { get; private set; }

    /// Leveled list of the stock, beside its gold: a sword.
    public LeveledItem Wares { get; private set; }

    /// What the merchant of weapons buys and sells, and what a general store does not.
    public FormList WeaponsList { get; private set; }
    public FormList ExclusionsList { get; private set; }

    public MiniCastle()
    {
        AddItems();
        foreach (var sound in SortShowWriter.Taken) game.SoundMarkers.Add(new SoundMarker(sound, Release) { EditorID = $"Sound{sound.ID:X6}" });
        foreach (var sound in SortShowWriter.Copied) game.SoundDescriptors.Add(new SoundDescriptor(sound, Release) { EditorID = $"Sound{sound.ID:X6}" });
        game.SoundOutputModels.Add(new SoundOutputModel(SortShowWriter.Around, Release) { EditorID = "Around" });
        game.EffectShaders.Add(new EffectShader(SortShowWriter.Gleam, Release) { EditorID = "Gleam" });
        AddLayers();
        // Before the builder reads the masters: the themes, when added, find their bases there.
        MiniThemes.AddBases(game, castle);
        MiniBooks.AddBooks(game);
        (GardenTree, HiddenHarvest) = MiniGardens.AddPlants(game, Gravel, Id(game, 0x000805));
        game.Worldspaces.Add(new Worldspace(Exterior.WorldKey, Release) { EditorID = Exterior.World });
        game.MiscItems.Add(new MiscItem(Id(game, 0x00000F), Release) { EditorID = "Gold001" });
        game.Statics.Add(new Static(PluginBuilder.Marker, Release) { EditorID = "XMarker" });
        game.Statics.Add(new Static(FormKey.Factory("000034:Skyrim.esm"), Release) { EditorID = "XMarkerHeading" });
        game.Packages.Add(new Package(PackageFactory.SandboxTemplate, Release) { EditorID = "Sandbox" });
        game.Packages.Add(new Package(PackageFactory.SleepTemplate, Release) { EditorID = "Sleep" });
        game.Packages.Add(new Package(PackageFactory.PatrolTemplate, Release) { EditorID = "Patrol" });
        var keep = Keep = AddCell(castle, 0x000900, "00Skystone", Cell.Flag.IsInteriorCell);
        AddCastle(keep);
        MiniStudy.AddShelves(game, castle, keep);
        AddDisplayHall();

        Hall = AddCell(Main, 0x000800, "BSC_CollectionHall", Cell.Flag.IsInteriorCell);
        Library = AddCell(Main, 0x000830, "BSC_GreatLibrary", Cell.Flag.IsInteriorCell);
        AddHallDoors(keep);
        // Never saved, so never read: the FormIDs start afresh.
        keys = new FormKeyStore("no such file", Main.ModKey);
        works = new FormKey(Main.ModKey, WorksWriter.QuestId);
        Builder = new PluginBuilder(Main, keys, new ISkyrimModGetter[] { game, castle }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>());
        AddWorks();
        Bath.AddWorks(Builder, Hall, Main);
        AddSorting();
        AddCollection();
        AddGlass();
        AddArcanaeum();
        AddShards();
        AddHints();
        AddPage();
        AddVendor();
        Progress = ProgressWriter.Write(Main, keys);
        AddShows();
    }

    /// <summary>Loading sign of the works, by its real writer.</summary>
    public Quest Progress { get; }

    /// <summary>Writes two small themes with the real writers, over decoration of the keep. Not part of the castle by default:
    /// <see cref="MiniThemeAudit"/> builds its own themes by hand on the same castle, one record at a time.</summary>
    /// <param name="hunters">The file of the first theme, <see cref="MiniThemes.HuntersJson"/> by default.</param>
    /// <param name="hidden">False when no earlier version hid anything: the walls then follow no marker.</param>
    public MiniThemes AddThemes(string hunters = null, bool hidden = true) => new(Builder, keys, game, castle, Main, Keep, Hall, Section.FormKey, hunters, hidden);

    /// <summary>What the audit finds in the plugins as they are now.</summary>
    /// <param name="scripts">Papyrus sources, the real ones by default.</param>
    public IReadOnlyList<string> Problems(string scripts = null) => Audit.Run(Set(scripts), Sorted).Problems;

    /// <summary>All the plugins, masters first.</summary>
    public IReadOnlyList<SkyrimMod> Plugins => new[] { game, castle, Main, Patch };

    public PlacedObject Placed(string name) => Plugins.SelectMany(m => m.EnumerateMajorRecords<PlacedObject>()).Single(p => p.EditorID == name);

    public Activator Base(string name) => Patch.Activators.Single(a => a.EditorID == name);

    public PluginSet Set(string scripts = null)
    {
        AddShows();
        return new(new ISkyrimModGetter[] { game, castle }, new ISkyrimModGetter[] { Main, Patch }, new ScriptSources(scripts ?? Repository.Scripts));
    }

    /// <summary>The works write the shows of the sortings last: a test that adds a place that sorts gets its show too. Once only, so that a test may break it.</summary>
    public void AddShows()
    {
        var sorting = Main.EnumerateMajorRecords<IPlacedObjectGetter>().Select(p => p.EditorID).ToHashSet();
        var places = SortShowWriter.Places.Where(p => sorting.Contains(p.Source) && shown.Add(p.Key)).ToList();
        SortShowWriter.Write(Builder, _ => new([new MeshPart("Good", [new(-9, -9, -9), new(9, 9, 9), new(9, -9, 9)], [], [], "", false, false)], []), places);
    }

    readonly HashSet<string> shown = [];

    public static T Property<T>(IHaveVirtualMachineAdapter record, string name) where T : ScriptProperty =>
        record.VirtualMachineAdapter.Scripts.Single().Properties.OfType<T>().Single(p => p.Name == name);

    /// <summary>Points a property somewhere else.</summary>
    public static void Give(IHaveVirtualMachineAdapter record, string property, FormKey value) => Property<ScriptObjectProperty>(record, property).Object.SetTo(value);

    static FormKey Id(SkyrimMod mod, uint id) => new(mod.ModKey, id);

    // ---- The game and the castle

    void AddItems()
    {
        game.Weapons.Add(new Weapon(Id(game, 0x000801), Release) { EditorID = "Sword", Model = new() { File = "sword.nif" } });
        var magic = new Weapon(Id(game, 0x000802), Release) { EditorID = "MagicSword", Model = new() { File = "sword.nif" } };
        var spark = new ObjectEffect(Id(game, 0x000803), Release) { EditorID = "Spark" };
        game.ObjectEffects.Add(spark);
        magic.ObjectEffect.SetTo(spark);
        game.Weapons.Add(magic);
        game.MiscItems.Add(new MiscItem(Id(game, 0x000804), Release) { EditorID = "Rock", Model = new() { File = "rock.nif" } });
        game.MiscItems.Add(new MiscItem(Id(game, 0x000805), Release) { EditorID = "Duck", Model = new() { File = "duck.nif" } });
        game.MiscItems.Add(new MiscItem(Id(game, 0x000813), Release) { EditorID = "WoodenDuck", Model = new() { File = "duck.nif" } });
        game.Keywords.Add(new Keyword(Id(game, 0x0914E9), Release) { EditorID = "VendorItemClutter" });
        game.MiscItems.Add(new MiscItem(Gravel, Release) { EditorID = "Gravel", Value = 5 });
        var carpenter = new Keyword(Id(game, 0x000811), Release) { EditorID = "BuildsHouses" };
        game.Keywords.Add(carpenter);
        game.Furniture.Add(new Furniture(Bench, Release)
        {
            EditorID = "CarpentersBench", Model = new() { File = "bench.nif" }, Keywords = [carpenter.ToLink<IKeywordGetter>()], VirtualMachineAdapter = Scripts.Attach("BuildsHouse"),
            WorkbenchData = new() { BenchType = WorkbenchData.Type.CreateObject },
        });
        var house = new ConstructibleObject(Id(game, 0x000812), Release) { EditorID = "HouseRecipe" };
        house.WorkbenchKeyword.SetTo(carpenter);
        game.ConstructibleObjects.Add(house);
        var crown = new Armor(Crown, Release) { EditorID = "Crown", Value = 5000, ArmorRating = 23, WorldModel = new GenderedItem<ArmorModel>(new() { Model = new() { File = "crown.nif" } }, null) };
        crown.ObjectEffect.SetTo(spark);
        game.Armors.Add(crown);
        // A quest that holds the rock while it runs.
        var search = new Quest(RockQuest, Release) { EditorID = "Search" };
        var held = new QuestAlias { Flags = QuestAlias.Flag.QuestObject, CreateReferenceToObject = new() };
        held.CreateReferenceToObject.Object.SetTo(Id(game, 0x000804));
        search.Aliases.Add(held);
        // The one that takes it back, and another that does the same.
        foreach (var taker in new[] { search, new Quest(OtherQuest, Release) { EditorID = "OtherSearch" } })
        {
            foreach (ushort stage in new ushort[] { 10, 20 }) taker.Stages.Add(new QuestStage { Index = stage });
            if (taker != search) game.Quests.Add(taker);
        }
        game.Quests.Add(search);
        game.Containers.Add(new Container(Id(game, 0x00080C), Release) { EditorID = "PlayerHouseChest", Model = new() { File = "chest.nif" }, ObjectBounds = PluginBuilder.Bounds(-30, -20, 0, 30, 20, 40) });
        game.SoundDescriptors.Add(new SoundDescriptor(Id(game, 0x000806), Release) { EditorID = "Gulp" });
        // A chest that opens and closes.
        foreach (uint sound in new[] { 0x03C86Du, 0x03C870u }) game.SoundDescriptors.Add(new SoundDescriptor(Id(game, sound), Release) { EditorID = $"Chest{sound:X6}" });
        game.Keywords.Add(new Keyword(Id(game, 0x000807), Release) { EditorID = "Restores" });
        game.Doors.Add(new Door(Id(game, 0x000808), Release) { EditorID = "OakDoor" });
        game.Npcs.Add(new Npc(Id(game, 0x000809), Release) { EditorID = "Nord", Name = MiniHousehold.GuestName });
        game.LeveledItems.Add(new LeveledItem(Id(game, 0x00080A), Release) { EditorID = "Trinkets" });
        // What the journeys look up, to bring the followers back.
        game.Quests.Add(new Quest(Id(game, 0x0750BA), Release) { EditorID = "DialogueFollower" });
        // What the VIP Quarters look up, to know an animal.
        game.Keywords.Add(new Keyword(Id(game, 0x013798), Release) { EditorID = "ActorTypeAnimal" });
        // What a follower with a mod of his own is given and loses when he is told farewell.
        foreach (var (id, name) in new[] { (0x05C84Cu, "DismissedFollowerFaction"), (0x0BD738u, "CurrentHireling") }) game.Factions.Add(new Faction(Id(game, id), Release) { EditorID = name });
        // What the loading sign looks up: the black screen of the game, and the location of the castle.
        foreach (var (id, name) in new[] { (0x0F756Du, "FadeToBlackImod"), (0x0F756Eu, "FadeToBlackHoldImod"), (0x0F756Fu, "FadeToBlackBackImod") })
            game.ImageSpaceAdapters.Add(new ImageSpaceAdapter(Id(game, id), Release) { EditorID = name });
        castle.Locations.Add(new Location(Id(castle, 0x3EEDE2), Release) { EditorID = "00SkystoneExtLocation" });
    }

    /// The layers of Skyrim.esm that boxes are checked against, with their index and FormID, and only the pairs that matter here.
    void AddLayers()
    {
        var layers = new[] { (0x08876D, 12u, "L_TRIGGER"), (0x088770, 15u, "L_NONCOLLIDABLE"), (0x08877F, 30u, "L_CHARCONTROLLER"), (0x088789, 40u, "L_ITEMPICKER") }
            .ToDictionary(l => l.Item3, l => new CollisionLayer(Id(game, (uint)l.Item1), Release) { EditorID = l.Item3, Name = l.Item3, Index = l.Item2, CollidesWith = new() });
        foreach (var (layer, other) in new[] { ("L_TRIGGER", "L_CHARCONTROLLER"), ("L_NONCOLLIDABLE", "L_ITEMPICKER"), ("L_CHARCONTROLLER", "L_TRIGGER"), ("L_ITEMPICKER", "L_NONCOLLIDABLE") })
            layers[layer].CollidesWith.Add(layers[other].ToLink<ICollisionLayerGetter>());
        foreach (var layer in layers.Values) game.CollisionLayers.Add(layer);
    }

    static Cell AddCell(SkyrimMod mod, uint id, string name, Cell.Flag flags) => AddCell(mod, new Cell(Id(mod, id), Release) { EditorID = name, Flags = flags });

    /// In the block and sub-block of its FormID, where Mutagen looks for it when a reference of the cell is overridden.
    internal static Cell AddCell(SkyrimMod mod, Cell cell)
    {
        int id = (int)cell.FormKey.ID;
        var block = mod.Cells.Records.FirstOrDefault(b => b.BlockNumber == id % 10);
        if (block == null) mod.Cells.Records.Add(block = new CellBlock { BlockNumber = id % 10, GroupType = GroupTypeEnum.InteriorCellBlock });
        var sub = block.SubBlocks.FirstOrDefault(b => b.BlockNumber == id % 100 / 10);
        if (sub == null) block.SubBlocks.Add(sub = new CellSubBlock { BlockNumber = id % 100 / 10, GroupType = GroupTypeEnum.InteriorCellSubBlock });
        sub.Cells.Add(cell);
        return cell;
    }

    /// <summary>In the armory, where the castle has its door to the Display Hall.</summary>
    public static readonly P3Float DisplayDoorway = new(-1789, 1024, 248);

    /// The hall that the gallery replaces, and the door of the armory that leads to it.
    void AddDisplayHall()
    {
        AddCell(castle, HallMoveWriter.DisplayHall.ID, "00SkystoneDisplay", Cell.Flag.IsInteriorCell);
        AddCell(castle, 0x00090E, "00SkystoneArmory", Cell.Flag.IsInteriorCell).Persistent.Add(new PlacedObject(HallMoveWriter.OldDoor, Release)
        {
            MajorRecordFlagsRaw = Persistent, Placement = new() { Position = DisplayDoorway }, TeleportDestination = new() { Position = new(100, 200, 300) },
        });
        AddCell(castle, 0x00090F, "00SkystoneStairs", Cell.Flag.IsInteriorCell).Persistent.Add(new PlacedObject(HallMoveWriter.OldStairsDoor, Release) { MajorRecordFlagsRaw = Persistent, Placement = new() { Position = Here } });
    }

    /// The yard is outside. The keep and the cellar are inside, behind one another.
    void AddCastle(Cell keep)
    {
        var yard = AddCell(castle, 0x000901, "Yard", 0);
        var cellar = AddCell(castle, 0x000902, "Cellar", Cell.Flag.IsInteriorCell);
        Connect(AddDoor(castle, yard, 0x000910, "YardDoor"), AddDoor(castle, keep, 0x000911, "KeepDoor"));
        DoorToCellar = AddDoor(castle, keep, 0x000912, "DoorToCellar");
        Connect(DoorToCellar, AddDoor(castle, cellar, 0x000913, "CellarDoor"));
        Lamp = Place(castle, cellar, 0x000930, "CellarLamp", PluginBuilder.Marker, false).FormKey;
        var guard = new PlacedNpc(Id(castle, 0x000931), Release) { MajorRecordFlagsRaw = Persistent, EnableParent = PluginBuilder.Follow(DoorToCellar.FormKey) };
        cellar.Persistent.Add(guard);
        Guard = guard.FormKey;
        Bed = Place(castle, cellar, 0x000932, "CellarBed", PluginBuilder.Marker, false).FormKey;
        Habit = Id(castle, 0x000934);
        castle.Packages.Add(PackageFactory.Sandbox(Habit, "CellarHabit", PackageArea.NearEditorLocation(500), conditions: PackageCondition.NotFollowing()));
        Bath = new MiniBath(castle, AddCell(castle, 0x000906, "Baths", Cell.Flag.IsInteriorCell), Here);
        AddWorld();
        AddSale(Yard = yard);
    }

    void AddWorld()
    {
        var hills = new Cell(Id(castle, 0x000904), Release) { EditorID = "Hills", Grid = new CellGrid { Point = new(1, 1) } };
        var sentry = new PlacedNpc(Id(castle, 0x000933), Release) { Placement = new Placement { Position = Here } };
        hills.Temporary.Add(sentry);
        Sentry = sentry.FormKey;
        var sub = new WorldspaceSubBlock { GroupType = GroupTypeEnum.ExteriorCellSubBlock };
        sub.Items.Add(hills);
        var block = new WorldspaceBlock { GroupType = GroupTypeEnum.ExteriorCellBlock };
        block.Items.Add(sub);
        var world = new Worldspace(Id(castle, 0x000903), Release) { EditorID = "World", TopCell = new Cell(Id(castle, 0x000905), Release) };
        world.SubCells.Add(block);
        castle.Worldspaces.Add(world);
    }

    /// <summary>The one that sells the castle.</summary>
    public PlacedObject Sign { get; private set; }

    /// <summary>The cell of the castle where it stands.</summary>
    public Cell Yard { get; private set; }

    /// What BSC_Castle looks up by FormID.
    void AddSale(Cell yard)
    {
        Deed = new Book(Id(castle, 0x7992BB), Release) { EditorID = "Deed" };
        castle.Books.Add(Deed);
        castle.Keys.Add(new Key(Id(castle, 0x7992BC), Release) { EditorID = "HouseKey" });
        castle.Messages.Add(new Message(Id(castle, 0x7992BD), Release) { EditorID = "SaleQuestion", Description = "Buy it?" });
        Sign = Place(castle, yard, 0x7992C1, "SaleSign", Id(game, 0x000808), false);
        Sign.VirtualMachineAdapter = Scripts.Attach("LA_ForSale", Scripts.Of("cost", 60000), Scripts.Of("MainMenu", Id(castle, 0x7992BD)));
    }

    void AddHallDoors(Cell keep)
    {
        var outside = AddCell(Main, new Cell(keep.FormKey, Release) { EditorID = keep.EditorID, Flags = keep.Flags });
        DoorInside = AddDoor(Main, Hall, 0x000811, "BSC_CollectionHallDoorInside");
        Connect(AddDoor(Main, outside, 0x000810, "BSC_HallDoorOutside"), DoorInside);
    }

    PlacedObject AddDoor(SkyrimMod mod, Cell cell, uint id, string name) => Place(mod, cell, id, name, Id(game, 0x000808), true);

    static void Connect(PlacedObject one, PlacedObject other)
    {
        one.TeleportDestination = new TeleportDestination { Position = Here };
        one.TeleportDestination.Door.SetTo(other);
        other.TeleportDestination = new TeleportDestination { Position = Here };
        other.TeleportDestination.Door.SetTo(one);
    }

    static PlacedObject Place(SkyrimMod mod, Cell cell, uint id, string name, FormKey piece, bool persistent)
    {
        var placed = new PlacedObject(Id(mod, id), Release) { EditorID = name, Placement = new Placement { Position = Here } };
        placed.Base.SetTo(piece);
        if (persistent) placed.MajorRecordFlagsRaw |= Persistent;
        (persistent ? cell.Persistent : cell.Temporary).Add(placed);
        return placed;
    }

    // ---- The works: one section, and the people of the castle

    void AddWorks()
    {
        Section = Builder.PlaceHidden(Hall, Here, "ref:Cellar", "BSC_SectionCellarRef");
        SectionMarker = Builder.PlaceHidden(Hall, Here, "marker:Cellar", "BSC_SectionCellarMarker", true);
        Section.VirtualMachineAdapter = Scripts.Attach("BSC_Section", Builder.Priced("SectionCellar", "Cellar", 100, "Dig it?", "Build it", "Not now")
            .Append(Scripts.Of("Shown", SectionMarker.FormKey)).Append(Scripts.Of("Doors", new[] { DoorToCellar.FormKey })).ToArray());
        Boards = PlaceNew("boards", "Boards across the cellar", persistent: false);
        Boards.EnableParent = PluginBuilder.Follow(SectionMarker.FormKey, opposite: true);
        Boards.VirtualMachineAdapter = Scripts.Attach("BSC_WorksOffer", Scripts.Of("Purchase", Section.FormKey));

        Household = new MiniHousehold(Builder, Hall, Here, Id(game, 0x000809), Id(game, 0x00080A), Id(game, 0x000804), Section.FormKey);
        Council = new MiniCouncil(Builder, Hall, Here, Household);
        Vips = new MiniVips(Builder, Hall, Here, Household.Quest.FormKey);
        Gardens = new MiniGardens(Builder, Hall, Here, Household.CookHired.FormKey, DoorInside.FormKey, Gravel, Id(game, 0x000805));
        Works = new Quest(works, Release) { EditorID = "BSC_WorksQuest", VirtualMachineAdapter = new QuestAdapter() };
        Works.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_Works", Scripts.Of("Sections", new[] { Section.FormKey, Vips.Section.FormKey }.Concat(Gardens.Sections.Select(s => s.FormKey))),
            Scripts.Of("Household", Household.Quest.FormKey), Scripts.Of("Vips", Vips.Quest.FormKey), Scripts.Of("AllFree", Builder.AllFree)));
        Main.Quests.Add(Works);
        ConfigMenuWriter.Write(Builder);
        PriceWriter.Write(Builder, Builder.CellOf(Yard.FormKey), Here);
    }

    PlacedObject PlaceNew(string name, string title, bool persistent) =>
        Builder.Place(Hall, "ref:" + name, Builder.Activator(name, "BSC_" + name.Replace(":", ""), title, null, "thing.nif", PluginBuilder.Bounds(-1, -1, -1, 1, 1, 1)), Here, default, persistent: persistent);

    // ---- The sorting chest: enchanted weapons, other weapons, everything else

    void AddSorting()
    {
        Bin = new Container(Id(Main, 0x010010), Release) { EditorID = "BSC_BinEnchantedWeapons" };
        Main.Containers.Add(Bin);
        Main.Containers.Add(new Container(Id(Main, 0x010011), Release) { EditorID = "BSC_BinOneHanded" });
        Main.Containers.Add(new Container(Id(Main, 0x010012), Release) { EditorID = "BSC_BinMisc" });
        var bins = Main.Containers.Where(b => b.EditorID.StartsWith("BSC_Bin")).Select((bin, i) => Place(Main, Hall, 0x010020 + (uint)i, bin.EditorID + "Ref", bin.FormKey, true).FormKey).ToList();

        SortChest = Place(Main, Hall, 0x010030, "BSC_SortChestRef", Bin.FormKey, true);
        SortChest.VirtualMachineAdapter = Scripts.Attach("BSC_SortChest", Numbers("RuleTypes", 41, 41), Numbers("RuleTraits", 1, -1),
            Scripts.Of("RuleFilters", new[] { FormKey.Null, FormKey.Null }), Scripts.Of("RuleBins", new[] { bins[0], bins[1] }), Scripts.Of("OtherBin", bins[2]),
            Scripts.Of("DrinkSound", Id(game, 0x000806)), Scripts.Of("RestoreKeywords", new[] { Id(game, 0x000807) }));
    }

    static ScriptIntListProperty Numbers(string name, params int[] values)
    {
        var property = new ScriptIntListProperty { Name = name, Flags = ScriptProperty.Flag.Edited };
        property.Data.AddRange(values);
        return property;
    }

    // ---- The collection: one duck, its chest, its cast

    void AddCollection()
    {
        var room = new Cell(Hall.FormKey, Release) { EditorID = Hall.EditorID, Flags = Hall.Flags };
        ShardRoom = new Cell(Library.FormKey, Release) { EditorID = Library.EditorID, Flags = Library.Flags };
        var sub = new CellSubBlock { GroupType = GroupTypeEnum.InteriorCellSubBlock };
        sub.Cells.Add(room);
        sub.Cells.Add(ShardRoom);
        var block = new CellBlock { GroupType = GroupTypeEnum.InteriorCellBlock };
        block.SubBlocks.Add(sub);
        Patch.Cells.Records.Add(block);

        var duck = Id(game, 0x000805);
        var stone = new TextureSet(Id(Main, 0x000820), Release) { EditorID = "BSC_CastStone", Diffuse = "stone.dds" };
        Main.TextureSets.Add(stone);
        Items = new FormList(Id(Patch, 0x000804), Release) { EditorID = "BSC_DUCK_Items" };
        Pieces = new FormList(Id(Patch, 0x000805), Release) { EditorID = "BSC_DUCK_Pieces" };
        Patch.FormLists.Add(Items);
        Patch.FormLists.Add(Pieces);

        var chest = new Container(Id(Patch, 0x000806), Release) { EditorID = "BSC_DUCK_ChestBase" };
        Patch.Containers.Add(chest);
        var vault = Place(Patch, room, 0x000800, "BSC_DUCK_Chest", chest.FormKey, true);
        vault.VirtualMachineAdapter = Scripts.Attach("BSC_CollectionVault", Scripts.Of("Items", Items.FormKey), Scripts.Of("Pieces", Pieces.FormKey));

        var shown = Duck(0x000808, "BSC_DUCK_Piece", "BSC_CollectionPiece", duck, vault.FormKey);
        Piece = Place(Patch, room, 0x000809, "BSC_DUCK_PieceRef", shown.FormKey, true);
        Piece.MajorRecordFlagsRaw |= Disabled;
        var cast = Duck(0x00080A, "BSC_DUCK_Spot", "BSC_CollectionSpot", duck, vault.FormKey);
        cast.Model.AlternateTextures = new() { new AlternateTexture { Name = "Duck:0", Index = 0 } };
        cast.Model.AlternateTextures[0].NewTexture.SetTo(stone);
        Spot = Place(Patch, room, 0x00080B, "BSC_DUCK_SpotRef", cast.FormKey, false);
        Spot.MajorRecordFlagsRaw |= HeldInPlace;
        Spot.EnableParent = PluginBuilder.Follow(Piece.FormKey, opposite: true);
        ChestMarker = Place(Patch, room, 0x00080C, "BSC_DUCK_ChestSpot", PluginBuilder.Heading, true);
        // Its lock to the south, where people come from.
        vault.Placement.Rotation = ChestMarker.Placement.Rotation = new(0, 0, MathF.PI);
        Link(vault, ChestMarker);
        HiddenShapes = Place(Patch, room, 0x00080D, "BSC_DUCK_HiddenShapes", PluginBuilder.Marker, true);
        HiddenShapes.VirtualMachineAdapter = Scripts.Attach("BSC_HiddenShapes", Scripts.Of("Casts", new[] { cast.FormKey }), Scripts.Of("Shapes", new[] { "Glow:0" }));
        Link(ChestMarker, HiddenShapes);

        Items.Items.Add(duck.ToLink<ISkyrimMajorRecordGetter>());
        Pieces.Items.Add(Piece.FormKey.ToLink<ISkyrimMajorRecordGetter>());
    }

    static void Link(PlacedObject from, PlacedObject to)
    {
        var link = new LinkedReferences();
        link.Reference.SetTo(to);
        from.LinkedReferences.Add(link);
    }

    /// The two references that the glass of the casts is copied from.
    void AddGlass()
    {
        Glass = new TextureSet(Id(Main, 0x000821), Release) { EditorID = "BSC_Glass", Diffuse = "glass.dds" };
        Main.TextureSets.Add(Glass);
        Clear = new TextureSet(Id(Main, 0x000826), Release) { EditorID = "BSC_CastClear", Diffuse = @"BSC\Clear.dds" };
        Main.TextureSets.Add(Clear);
        PlainTemplate = Template(0x000822, "BSC_PlainTemplate", Main.TextureSets.Single(t => t.EditorID == "BSC_CastStone"));
        GlassTemplate = Template(0x000824, "BSC_GlassTemplate", Glass);
    }

    PlacedObject Template(uint id, string name, TextureSet skin)
    {
        var shape = new AlternateTexture { Name = "Shape:0", Index = 0 };
        shape.NewTexture.SetTo(skin);
        var template = new Static(Id(Main, id), Release) { EditorID = name, Model = new Model { File = "template.nif", AlternateTextures = new() { shape } } };
        Main.Statics.Add(template);
        return Place(Main, Hall, id + 1, name + "Ref", template.FormKey, true);
    }

    /// Two shards out in the world. Each one has a crystal on the map, and another piece that stands for it while it is missing.
    void AddShards()
    {
        var yard = castle.EnumerateMajorRecords<Cell>().Single(c => c.EditorID == "Yard");
        var shards = new FormList(Id(Patch, 0x000810), Release) { EditorID = "BSC_SKY_Shards" };
        var lights = new FormList(Id(Patch, 0x000811), Release) { EditorID = "BSC_SKY_Lights" };
        var absorbed = new FormList(Id(castle, 0x000923), Release) { EditorID = "AbsorbedShards" };
        castle.FormLists.Add(absorbed);
        Place(Patch, ShardRoom, 0x000817, "BSC_SKY_MapStand", PluginBuilder.Marker, true).VirtualMachineAdapter =
            Scripts.Attach("BSC_SkyshardMap", Scripts.Of("Shards", shards.FormKey), Scripts.Of("Lights", lights.FormKey), Scripts.Of("AbsorbedShards", absorbed.FormKey));
        var outside = new Cell(Id(castle, 0x000905), Release);
        Patch.Worldspaces.Add(new Worldspace(Id(castle, 0x000903), Release) { EditorID = "World", TopCell = outside });
        for (uint i = 1; i <= 2; i++)
        {
            var shard = Place(castle, yard, 0x000920 + i, $"ShardYard0{i}", PluginBuilder.Marker, true);
            shards.Items.Add(shard.FormKey.ToLink<ISkyrimMajorRecordGetter>());
            var landing = Place(Patch, outside, 0x0008B0 + i, $"BSC_SKY_LandingYard0{i}", FormKey.Factory("000034:Skyrim.esm"), true);
            // To the west of the shard, looking east.
            landing.Placement = new Placement { Position = shard.Placement.Position - new P3Float(200, 0, 20), Rotation = new(0, 0, 1.5707964f) };
            var lit = Journey(new Activator(Id(Patch, 0x0008A0 + i), Release) { EditorID = $"BSC_SKY_TravelYard0{i}", Name = $"Skyshard {i}" }, Patch, "BSC_ShardTravel", landing.FormKey,
                Scripts.Of("Shard", shard.FormKey), Scripts.Of("AbsorbedShards", absorbed.FormKey), Scripts.Of("NotFoundMessage", Confirm));
            if (i == 1) ShardLanding = landing;
            var light = OnMap(Patch, ShardRoom, 0x000820 + i, $"BSC_SKY_LitYard0{i}", lit.FormKey, i * 30, 0, true);
            light.MajorRecordFlagsRaw |= Disabled;
            var dull = new Activator(Id(Patch, 0x0008C0 + i), Release)
            {
                EditorID = $"BSC_SKY_MissingYard0{i}", Name = lit.Name.String, Model = new Model { File = "spot.nif" }, ObjectBounds = PluginBuilder.Bounds(-3, -3, 0, 3, 3, 13),
                VirtualMachineAdapter = Scripts.Attach("BSC_MissingShard", Scripts.Of("NotFoundMessage", Confirm)),
            };
            Patch.Activators.Add(dull);
            var missing = OnMap(Patch, ShardRoom, 0x000840 + i, $"BSC_SKY_MissingYard0{i}Ref", dull.FormKey, i * 30, 0, false);
            missing.EnableParent = PluginBuilder.Follow(light.FormKey, opposite: true);
            lights.Items.Add(light.FormKey.ToLink<ISkyrimMajorRecordGetter>());
            if (i == 1) (ShardLight, ShardMissing) = (light, missing);
        }
        Patch.FormLists.Add(shards);
        Patch.FormLists.Add(lights);

        var candle = new Static(Id(Patch, 0x000814), Release) { EditorID = "BSC_SKY_Candle", Model = new Model { File = "candle.nif" }, ObjectBounds = PluginBuilder.Bounds(-5, -5, 0, 5, 5, 30) };
        Patch.Statics.Add(candle);
        ShardWhole = ZoneMarker(0x000862, "BSC_SKY_WholeYard", candle, out _);
        var known = ZoneMarker(0x000860, "BSC_SKY_KnownYard", candle, out var zoneLight);
        known.VirtualMachineAdapter = Scripts.Attach("BSC_SkyZone", Scripts.Of("Members", new[] { 0, 1 }), Scripts.Of("WholeMarker", ShardWhole.FormKey));
        (ShardZone, ShardZoneLight) = (known, zoneLight);
        var zones = new FormList(Id(Patch, 0x000815), Release) { EditorID = "BSC_SKY_Zones" };
        zones.Items.Add(known.FormKey.ToLink<ISkyrimMajorRecordGetter>());
        Patch.FormLists.Add(zones);

        var shape = new Static(Id(Patch, 0x000816), Release) { EditorID = "BSC_SKY_GoldShardsYard", Model = new Model { File = ShardMapWriter.GoldModel("Yard") } };
        Patch.Statics.Add(shape);
        ShardGold = Place(Patch, ShardRoom, 0x000863, "BSC_SKY_GoldYard", shape.FormKey, true);
        ShardGold.Placement.Position = SkyMap.Placement.Position;
        ShardGold.MajorRecordFlagsRaw |= Disabled;
        var golds = new FormList(Id(Patch, 0x000FE1), Release) { EditorID = "BSC_SKY_Golds" };
        golds.Items.Add(ShardGold.FormKey.ToLink<ISkyrimMajorRecordGetter>());
        Patch.FormLists.Add(golds);
        FitGold();
    }

    /// <summary>Makes the gold of the hold again where its crystals are now, as the works do.</summary>
    public void FitGold() => Patch.Statics.Single(s => s.FormKey == ShardGold.Base.FormKey).ObjectBounds =
        ShardMapWriter.GoldBoundsAround(ShardRoom.Persistent.Where(r => r.EditorID?.StartsWith("BSC_SKY_LitYard") == true).Select(r => r.Placement.Position - SkyMap.Placement.Position));

    /// <summary>A hidden marker with a piece that follows it.</summary>
    PlacedObject ZoneMarker(uint id, string name, Static piece, out PlacedObject shown)
    {
        var marker = Place(Patch, ShardRoom, id, name, PluginBuilder.Marker, true);
        marker.MajorRecordFlagsRaw |= Disabled;
        shown = Place(Patch, ShardRoom, id + 0x10, name + "Light", piece.FormKey, false);
        shown.EnableParent = PluginBuilder.Follow(marker.FormKey);
        return marker;
    }

    /// <summary>Where the duck and the shards are, by the real writer.</summary>
    public static readonly Hints.Book DuckHints = new("Ducks", new() { ["000805"] = new("On the pond.", "the pond", 0) }, "C00"),
        YardHints = new("Skyshards", new() { ["Yard01"] = new("Behind the barn.", "the barn", 0), ["Yard02"] = new("On the roof.", "the roof", 1) }, "900");

    void AddHints()
    {
        Hints.WriteCollection(Patch, DuckHints, Hints.WriteLink(Builder));
        Hints.WriteShards(Patch, YardHints);
    }

    void AddPage()
    {
        game.Activators.Add(new Activator(PluginBuilder.ClickTrigger, Release)
        {
            EditorID = "WeaponRackCOAMidACTIVATORPlayerHouse", Model = new Model { File = @"Clutter\WeaponRack\WRPlaqueShieldTrigger01.nif" }, ObjectBounds = PluginBuilder.Bounds(-15, 0, -20, 15, 16, 20),
        });
        var page = Builder.Activator("page", "BSC_PageCook", "Cook", "Read", PluginBuilder.ClickTrigger);
        Page = Builder.Place(Hall, "box:page", page, Here, default, 0.68f);
    }

    /// <summary>Places a box without a model that the player would click, on the layer of the click boxes of the base game.</summary>
    public PlacedObject AddClickBox()
    {
        var box = Builder.PlaceBox(Hall, "box:click", Builder.BoxActivator("click", "BSC_ClickCook", "Cook", "Read", new P3Float(10, 6, 14)), Here, new P3Float(10, 6, 14), 0, BoxLayer.Enter);
        box.CollisionLayer = 15;
        return box;
    }

    /// A merchant of weapons: the sword passes its list, the gold is its money.
    void AddVendor()
    {
        var weapon = new Keyword(Id(game, 0x000840), Release) { EditorID = "VendorItemWeapon" };
        game.Keywords.Add(weapon);
        game.Keywords.Add(new Keyword(FormKey.Factory("0FF9FB:Skyrim.esm"), Release) { EditorID = "VendorNoSale" });
        game.Keywords.Add(new Keyword(FormKey.Factory("0914EF:Skyrim.esm"), Release) { EditorID = "VendorItemKey" });
        game.Weapons.Single(w => w.EditorID == "Sword").Keywords = new() { weapon.ToLink<IKeywordGetter>() };
        WeaponsList = new FormList(Id(game, 0x000841), Release) { EditorID = "VendorItemsWeapons" };
        WeaponsList.Items.Add(weapon.ToLink<ISkyrimMajorRecordGetter>());
        ExclusionsList = new FormList(FormKey.Factory("06CB48:Skyrim.esm"), Release) { EditorID = "VendorItemsMisc" };
        ExclusionsList.Items.Add(FormKey.Factory("0FF9FB:Skyrim.esm").ToLink<ISkyrimMajorRecordGetter>());
        ExclusionsList.Items.Add(FormKey.Factory("0914EF:Skyrim.esm").ToLink<ISkyrimMajorRecordGetter>());
        game.FormLists.Add(WeaponsList);
        game.FormLists.Add(ExclusionsList);
        Wares = new LeveledItem(Id(game, 0x000842), Release) { EditorID = "LItemSwords", Entries = new() };
        Wares.Entries.Add(Entry(Id(game, 0x000801)));
        game.LeveledItems.Add(Wares);

        Stock = new Container(Id(Main, 0x010040), Release) { EditorID = "BSC_StockArmory", Items = new() };
        Stock.Items.Add(Stocked(Wares.FormKey, 1));
        Stock.Items.Add(Stocked(Id(game, 0x00000F), 100));
        Main.Containers.Add(Stock);
        var chest = Place(Main, Hall, 0x010041, "BSC_StockArmoryRef", Stock.FormKey, true);
        Vendor = new Faction(Id(Main, 0x010042), Release)
        {
            EditorID = "BSC_VendorArmory", Flags = Faction.FactionFlag.Vendor | Faction.FactionFlag.CanBeOwner, VendorValues = new VendorValues { EndHour = 24 },
        };
        Vendor.VendorBuySellList.SetTo(WeaponsList);
        Vendor.MerchantContainer.SetTo(chest);
        Main.Factions.Add(Vendor);
    }

    public static LeveledItemEntry Entry(FormKey item)
    {
        var entry = new LeveledItemEntry { Data = new LeveledItemEntryData { Level = 1, Count = 1 } };
        entry.Data.Reference.SetTo(item);
        return entry;
    }

    public static ContainerEntry Stocked(FormKey item, int count)
    {
        var entry = new ContainerEntry { Item = new ContainerItem { Count = count } };
        entry.Item.Item.SetTo(item);
        return entry;
    }

    /// At x, y on the map, in units of the hall, on a hill of its relief.
    PlacedObject OnMap(SkyrimMod mod, Cell room, uint id, string name, FormKey piece, float x, float y, bool persistent)
    {
        var placed = Place(mod, room, id, name, piece, persistent);
        placed.Placement.Position = SkyMap.Placement.Position + new P3Float(x, y, 3);
        return placed;
    }

    Activator Duck(uint id, string name, string script, FormKey item, FormKey vault)
    {
        var activator = new Activator(Id(Patch, id), Release)
        {
            EditorID = name, Name = "Duck", Model = new Model { File = "duck.nif" }, VirtualMachineAdapter = Scripts.Attach(script, Scripts.Of("Item", item), Scripts.Of("Vault", vault)),
        };
        Patch.Activators.Add(activator);
        return activator;
    }

    // ---- The Skyshard Arcanaeum, in the library, and the refuge that the observatory became

    void AddArcanaeum()
    {
        var chart = new Static(FormKey.Factory("070BB9:Skyrim.esm"), Release) { EditorID = "CivilWarMap01", Model = new Model { File = "map.nif" }, ObjectBounds = PluginBuilder.Bounds(-68, -50, 0, 68, 50, 5) };
        game.Statics.Add(chart);
        glow = new Light(Id(game, 0x000880), Release) { EditorID = "CandleGlow", Radius = 256 };
        game.Lights.Add(glow);
        Entrance = Place(Main, Library, 0x0F0060, "BSC_ArcanaeumEntrance", SkyTravelChecks.Heading, true);
        SkyMap = Place(Main, Library, 0x0F0061, "BSC_ArcanaeumMap", chart.FormKey, false);
        SkyMap.Placement.Position = Here + new P3Float(0, 4000, 11);
        SkyMap.Scale = 2.35f;
        SkyDoor = AddDoor(Main, Library, 0x000831, "BSC_GreatLibraryDoorInside");
        Connect(AddDoor(Main, Hall, 0x000832, "BSC_GreatLibraryDoorOutside"), SkyDoor);
        FormerBookcase = Place(Main, Hall, 0x000833, "BSC_FormerBookcase", Bin.FormKey, true);
        FormerBookcase.Placement.Position = new(Here.X, ArcanaeumChecks.FormerLine + 500, Here.Z);
        MovedBookcase = Place(Main, Library, ArcanaeumWriter.MoveId, "BSC_ArcanaeumMoved", Bin.FormKey, true);
        foreach (var bookcase in new[] { FormerBookcase, MovedBookcase }) bookcase.MajorRecordFlagsRaw |= Disabled;
        MovedBookcase.VirtualMachineAdapter = Scripts.Attach(ArcanaeumWriter.MoveScript, Scripts.Of("Retired", Builder.FormList("ArcanaeumRetired", ArcanaeumWriter.RetiredName, [FormerBookcase.FormKey])));
        if (!Hall.Persistent.Any(p => p.FormKey.ID == 0x00095F)) Place(Main, Hall, 0x00095F, "BSC_HallEntrance", SkyTravelChecks.Heading, true);
        AddMapLight(0x001011);

        Refuge = AddCell(Main, 0x001000, "BSC_SkyshardRoom", Cell.Flag.IsInteriorCell);
        RefugeMarker = Place(Main, Refuge, 0x001009, "BSC_SkyRoomEntrance", PluginBuilder.Marker, true);
        Place(Main, Refuge, 0x001012, "BSC_SkyRoomLight", glow.FormKey, false);
        AddJourneys();
    }

    Light glow;

    /// <summary>A light over the map.</summary>
    public PlacedObject AddMapLight(uint id)
    {
        var light = Place(Main, Library, id, $"BSC_MapLight{id:X}", glow.FormKey, false);
        light.Placement.Position = SkyMap.Placement.Position + new P3Float(0, 0, 200);
        return light;
    }

    /// <summary>A wall of the arcanaeum, from the middle of its map.</summary>
    public PlacedObject AddRoomPiece(uint id, P3Float away)
    {
        var wall = Place(Main, Library, id, $"BSC_RoomPiece{id:X}", SkyMap.Base.FormKey, false);
        wall.Placement.Position = SkyMap.Placement.Position + away;
        return wall;
    }

    /// <summary>A book of the game that lies on the map.</summary>
    public PlacedObject AddRoomBook(uint id)
    {
        var book = new Book(Id(game, 0x000881), Release) { EditorID = "RitualBook", Model = new Model { File = "book.nif" }, ObjectBounds = PluginBuilder.Bounds(-5, -5, 0, 5, 5, 2) };
        game.Books.Add(book);
        var placed = Place(Main, Library, id, $"BSC_RoomBook{id:X}", book.FormKey, false);
        placed.Placement.Position = SkyMap.Placement.Position + new P3Float(0, 0, 20);
        return placed;
    }

    /// <summary>A quest of the game whose objective waits for one of these.</summary>
    public void CountInQuest(FormKey item)
    {
        var data = new GetItemCountConditionData();
        data.ItemOrList.Link.SetTo(item);
        var target = new QuestObjectiveTarget();
        target.Conditions.Add(new ConditionFloat { ComparisonValue = 1, Data = data });
        var objective = new QuestObjective { Index = 10 };
        objective.Targets.Add(target);
        var quest = new Quest(Id(game, 0x000882), Release) { EditorID = "Ritual" };
        quest.Objectives.Add(objective);
        game.Quests.Add(quest);
    }

    /// <summary>What a journey asks before it leaves.</summary>
    FormKey Confirm => Id(Main, 0x001030);

    /// A flag of the map, and the star that brings back those who left from it: hidden, it starts in the refuge.
    void AddJourneys()
    {
        Main.Messages.Add(new Message(Confirm, Release) { EditorID = "BSC_SkyTravelConfirm", Description = "To the Yard, to Skyshard 1 or to Skyshard 2?" });
        var star = new Activator(Id(Main, 0x001031), Release)
        {
            EditorID = "BSC_SkyReturnStar", Name = "Arcanaeum", Model = new Model { File = "star.nif" },
            VirtualMachineAdapter = Scripts.Attach("BSC_SkyReturn", Scripts.Of("ConfirmMessage", Confirm), Scripts.Of("CannotTravelMessage", Confirm)),
        };
        Main.Activators.Add(star);
        SkyStar = Place(Main, Refuge, 0x001032, "BSC_SkyReturnStarRef", star.FormKey, true);
        SkyStar.MajorRecordFlagsRaw |= Disabled;
        var gate = Place(castle, castle.EnumerateMajorRecords<Cell>().Single(c => c.EditorID == "Yard"), 0x000924, "Gate", FormKey.Factory("000034:Skyrim.esm"), true);
        var capital = Journey(new Activator(Id(Main, 0x001033), Release) { EditorID = "BSC_SkyCapitalYard", Name = "Yard" }, Main, "BSC_SkyTravel", gate.FormKey);
        SkyCapital = OnMap(Main, Library, 0x001034, "BSC_SkyCapitalYardRef", capital.FormKey, -60, 0, false);
    }

    Activator Journey(Activator activator, SkyrimMod mod, string script, FormKey destination, params ScriptProperty[] more)
    {
        activator.Model = new Model { File = "crystalYard.nif" };
        activator.ObjectBounds = new ObjectBounds { First = new(-5, -5, 0), Second = new(5, 5, 10) };
        activator.VirtualMachineAdapter = Scripts.Attach(script, more.Concat(new[]
        {
            Scripts.Of("Destination", destination), Scripts.Of("WayBack", SkyStar.FormKey), Scripts.Of("ConfirmMessage", Confirm), Scripts.Of("CannotTravelMessage", Confirm),
        }).ToArray());
        mod.Activators.Add(activator);
        return activator;
    }
}

/// <summary>Two themes of two elements over the keep of <see cref="MiniCastle"/>, written by the real writers: banners on posts and a horn
/// chandelier in the west of the keep, a shield and three lights in the east, a rug in each half, and the cellar for sale.</summary>
/// <remarks>Hunters: <c>Banners</c> carries the west heraldry, posts and rugs, and hides the west chandelier as built only; <c>Lights</c>
/// relights the east. Imperial: <c>Court</c> carries the same west rugs and restyles the east shield, its banner family left out;
/// <c>Cellar</c> places a piece in the cellar, so it needs that section.</remarks>
sealed class MiniThemes
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;

    public static readonly FormKey Banner = FormKey.Factory("812C43:SkystoneCastle.esp"), Shield = FormKey.Factory("817D55:SkystoneCastle.esp"),
        Post = FormKey.Factory("10967C:Skyrim.esm"), Rug = FormKey.Factory("900001:SkystoneCastle.esp"), Horn = FormKey.Factory("024F20:Skyrim.esm"),
        Lamp = FormKey.Factory("900010:SkystoneCastle.esp"), Candle = FormKey.Factory("0C82C7:Skyrim.esm"), Standard = FormKey.Factory("097ED9:Skyrim.esm"),
        Lectern = FormKey.Factory("0F4B4B:Skyrim.esm"), Desk = FormKey.Factory("0D70EC:Skyrim.esm"), Floor = FormKey.Factory("900020:SkystoneCastle.esp"),
        Wall = FormKey.Factory("900021:SkystoneCastle.esp");

    /// <summary>The models of the walls of the keep.</summary>
    public static readonly string[] Walls = [@"keep\floor.nif", @"keep\wall.nif"];

    public const string ZonesJson = """
        {"zones": [
          {"key": "KeepWest", "cell": "00Skystone", "boxes": [[-5000, -5000, -5000, 1000, 5000, 5000]]},
          {"key": "KeepEast", "cell": "00Skystone"},
          {"key": "Vault", "cell": "Cellar", "section": "Cellar"},
          {"key": "Showroom", "cell": "BSC_Showroom", "themed": false}
        ], "sets": {"Keep": ["KeepWest", "KeepEast"]}}
        """;

    public const string ShowroomJson = """
        {"pieces": [
           {"key": "floor", "base": "BSC\\Showroom\\Floor.nif", "at": [0, 0, 0]},
           {"key": "bay", "base": "BSC\\Showroom\\Bay.nif", "at": [-300, 769, 0]},
           {"key": "bay2", "base": "BSC\\Showroom\\Bay.nif", "at": [300, 769, 0]},
           {"key": "rail", "base": "BSC\\Showroom\\Rail.nif", "at": [300, 725, 232]}],
         "stands": [
           {"key": "stand:01", "base": "0D70EC:Skyrim.esm", "at": [-300, 700, 0], "ledger": [-300, 674, 65.8, 0], "box": [-474, 478, 0, -126, 769, 340], "isOnWall": true},
           {"key": "stand:02", "base": "0D70EC:Skyrim.esm", "at": [300, 700, 0], "ledger": [300, 674, 65.8, 0], "box": [126, 478, 0, 474, 769, 340], "isOnWall": true, "rack": 232}],
         "selector": {"key": "selector", "base": "0F4B4B:Skyrim.esm", "at": [-150, -560, 0], "turn": [0, 0, 270]},
         "dressing": [[-1000, 700, 400, 1000, 760, 600]]}
        """;

    public const string HuntersJson = """
        {"key": "Hunters", "number": 1, "title": "Hall of the Dragon Hunters", "text": "Trophies.", "elements": [
          {"key": "Banners", "title": "Banners", "price": 1000, "text": "Red banners.", "castle": ["Heraldry.Built@KeepWest", "Heraldry.Posts@KeepWest", "Carpets@KeepWest"],
           "replaces": ["Fixture.Built@KeepWest"], "sample": [{"key": "banner", "base": "812C43:SkystoneCastle.esp", "at": [0, 53, 300], "scale": 0.5}]},
          {"key": "Lights", "title": "Lights", "price": 2000, "text": "Amber light.", "relight": [{"to": "0C82C7:Skyrim.esm", "base": "900010:SkystoneCastle.esp", "zones": "KeepEast"}],
           "sample": [{"key": "horn", "base": "024F20:Skyrim.esm", "at": [0, -20, 230]}]}
        ], "dressing": [{"key": "banner", "base": "812C43:SkystoneCastle.esp", "at": [8192, 8922, 500]}]}
        """;

    public const string ImperialJson = """
        {"key": "Imperial", "number": 2, "title": "Imperial Court", "text": "Gold.", "elements": [
          {"key": "Court", "title": "Court", "price": 1000, "text": "Rugs and standards.", "castle": ["Carpets@KeepWest"],
           "restyle": [{"kind": "Heraldry", "zones": "KeepEast", "families": [null, ["097ED9:Skyrim.esm"]], "scale": 1.1}]},
          {"key": "Cellar", "title": "Cellar", "price": 2000, "text": "A standard below.", "pieces": [{"key": "standard", "base": "097ED9:Skyrim.esm", "at": [8192, 8192, 0], "cell": "Cellar"}]}
        ]}
        """;

    public MiniThemes(PluginBuilder builder, FormKeyStore keys, SkyrimMod game, SkyrimMod castle, SkyrimMod main, Cell keep, Cell like, FormKey cellar, string hunters = null, bool hidden = true)
    {
        Place(keep, Banner, new(0, 0, 300));
        Place(keep, Post, new(0, 4, 300));
        Place(keep, Horn, new(0, 0, 450));
        Place(keep, Rug, new(500, 0, 0));
        Place(keep, Shield, new(2000, 0, 300));
        Place(keep, Rug, new(2000, 0, 0));
        WestLamp = Place(keep, Lamp, new(200, 0, 200));
        EastLamps = [Place(keep, Lamp, new(2000, 100, 200)), Place(keep, Lamp, new(2200, 100, 200))];
        EastLamps[0].Radius = 64;
        Floors = [Place(keep, Floor, new(0, 0, 0)), Place(keep, Floor, new(256, 0, 0)), Place(keep, Wall, new(0, 256, 0)), Place(keep, Wall, new(256, 256, 0)), Place(keep, Floor, new(2000, 0, 0))];
        Floors[1].Scale = 1.5f;
        Floors[1].Placement.Rotation = new(0, 0, 1);

        // The version before hid the walls of the west, the lights of the east and the lamp of the west, and a wall that is gone since.
        Delivered = !hidden ? [] :
        [
            new("BSC_Shell_KeepWest", 0, [.. Floors.Take(4).Select(f => f.FormKey), new(castle.ModKey, 0x0FFFFE)]),
            new("BSC_Lights_KeepEast", 0, EastLamps.Select(l => l.FormKey).ToList()),
            new($"BSC_Hidden_KeepWest_{WestLamp.FormKey.ID:X6}", 0, [WestLamp.FormKey]),
        ];
        Zones = CastleWorks.Zones.Parse(ZonesJson);
        Showroom = CastleWorks.Showroom.Parse(ShowroomJson) with { Models = Models };
        Themes = [CastleWorks.Themes.Parse(hunters ?? HuntersJson), CastleWorks.Themes.Parse(ImperialJson)];
        Showroom = Showroom.TakeOver(Themes).Room; // The planner still judges the samples of the theme files themselves.
        var cache = Cache = new ISkyrimModGetter[] { game, castle, main }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>();
        var showroom = new ShowroomWriter(builder, like, Showroom);
        showroom.Write();
        ShowroomCell = showroom.Cell.FormKey;
        Decor = new CastleDecorWriter(builder, keys, cache, castle, Zones, (name, editorId, disabled) => showroom.PlaceHidden(name, editorId, disabled), [], [], wallModels: Walls);
        Decor.Write();
        Planner = new ThemePlanner(Decor, Zones, cache, Showroom, _ => true, Elements);
        Writer = new ThemeWriter(builder, Decor, showroom, Planner, s => s == "Cellar" ? cellar : throw new InvalidOperationException($"no section {s}"));
        Writer.Write(Themes, keys.Fixed(CastleWorks.Themes.ControllerKey, CastleWorks.Themes.ControllerId), Delivered);
    }

    /// <summary>The bases that the themes and the decoration of the keep use.</summary>
    public static void AddBases(SkyrimMod game, SkyrimMod castle)
    {
        Static(castle, Banner, @"lazz\castle\la_bannerskystonered.nif");
        Static(castle, Shield, @"lazz\castle\la_shieldskystonered.nif");
        Static(game, Post, @"architecture\winterhold\winterholdbannerpost01.nif");
        Static(castle, Rug, @"lazz\rugs\la_rugbig.nif");
        Static(game, Horn, @"clutter\candles\candlehornchandelier01.nif");
        Static(game, Standard, @"clutter\banners\civilwarbannerimp01.nif");
        Static(game, Lectern, @"furniture\noble\noblelectern01.nif");
        Static(game, Desk, @"furniture\noble\nobledesk01.nif");
        Static(castle, Floor, @"Keep\Floor.nif");
        Static(castle, Wall, @"Keep\Wall.nif");
        castle.Lights.Add(new Light(Lamp, Release) { EditorID = "Lamp", Radius = 300 });
        game.Lights.Add(new Light(Candle, Release) { EditorID = "Candle", Radius = 256 });
    }

    public const int Elements = 2;

    /// <summary>The same models as shapes, for the piles of the stands. The rug lies in the keep, so it lies on its stand.</summary>
    public static StandModels Models => MiniModels.Of(
        (@"lazz\castle\la_bannerskystonered.nif", [.. Solid.Box(new(-40, -2, -100), new(40, 2, 100))], new(Mount.Wall, "-Y")),
        (@"lazz\castle\la_shieldskystonered.nif", [.. Solid.Box(new(-30, -4, -30), new(30, 4, 30))], new(Mount.Wall, "-Y")),
        (@"architecture\winterhold\winterholdbannerpost01.nif", [.. Solid.Box(new(-60, -4, -4), new(60, 4, 4))], new(Mount.Wall, "-Y")),
        (@"lazz\rugs\la_rugbig.nif", [.. Solid.Box(new(-120, -60, 0), new(120, 60, 2))], new(Mount.Wall, "+Z", null)),
        (@"clutter\candles\candlehornchandelier01.nif", [.. Solid.Box(new(-60, -60, -80), new(60, 60, 0))], new(Mount.Ceiling)),
        (@"clutter\banners\civilwarbannerimp01.nif", [.. Solid.Box(new(-40, -2, -200), new(40, 2, 0))], new(Mount.Wall, "-Y")),
        (@"BSC\Showroom\Floor.nif", [.. Solid.Box(new(-2000, -2000, -20), new(2000, 2000, 0))], new(Mount.Room)),
        (@"BSC\Showroom\Rail.nif", MiniSupports.Rail, new(Mount.Room)), (@"BSC\Showroom\Bay.nif", MiniSupports.Bay, new(Mount.Room)),
        (@"furniture\noble\nobledesk01.nif", [.. Solid.Box(new(-64, -45, 0), new(64, 45, 63.5f))], new(Mount.Stands)),
        (@"Clutter\Quest\TGRBusinessLedger.nif", [.. Solid.Box(new(-20, -14, 0), new(20, 14, 6))], new(Mount.Stands)));

    /// <summary>What an older save may hold as hidden.</summary>
    public IReadOnlyList<Delivered.Group> Delivered { get; }

    public Zones Zones { get; }
    public ILinkCache Cache { get; }
    public Showroom Showroom { get; }
    public FormKey ShowroomCell { get; }
    public IReadOnlyList<Themes.Theme> Themes { get; }
    public CastleDecorWriter Decor { get; }
    public ThemePlanner Planner { get; }
    public ThemeWriter Writer { get; }
    public PlacedObject WestLamp { get; }
    public PlacedObject[] EastLamps { get; }

    /// <summary>Two floors and two walls of the west, then the floor of the east.</summary>
    public PlacedObject[] Floors { get; }

    static void Static(SkyrimMod mod, FormKey key, string model) =>
        mod.Statics.Add(new Static(key, Release) { EditorID = Path.GetFileNameWithoutExtension(model), Model = new Model { File = model }, ObjectBounds = PluginBuilder.Bounds(-10, -10, 0, 10, 10, 20) });

    uint next = 0x000A00;

    PlacedObject Place(Cell cell, FormKey piece, P3Float at)
    {
        var placed = new PlacedObject(new FormKey(cell.FormKey.ModKey, next++), Release) { Placement = new Placement { Position = at } };
        placed.Base.SetTo(piece);
        cell.Temporary.Add(placed);
        return placed;
    }
}
