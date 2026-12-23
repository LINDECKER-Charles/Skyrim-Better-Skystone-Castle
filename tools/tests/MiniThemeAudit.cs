using CastleAudit;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The smallest castle whose decoration themes pass the audit: <see cref="MiniCastle"/> with two
/// themes of two elements each, in the throne room of <c>00Skystone</c>.</summary>
/// <remarks>
/// Lazz's decoration there: a rug of a family and a plain one, a banner on its post, an idle pile of books, a chandelier with its glow, and a
/// light. Each falls into its layer or fixture. <b>Hunters</b>: <c>HallRug</c> carries the rugs; <c>Dragon</c> hides the chandelier, restyles
/// the banner, keeps its post and relights the light. <b>Imperial</b>: <c>Court</c> carries the red copy of the rug, the plain rug (shared with
/// Hunters), the banner and its post; <c>Senate</c> needs the cellar. The showroom has a stand per rank and the lectern. Every record of a theme
/// lies in its block and has its key in its file.
/// </remarks>
sealed class MiniThemeAudit
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const int Persistent = 0x400, Disabled = 0x800;

    /// <summary>Two themes of two elements, nothing pending.</summary>
    public static readonly ThemeRules Rules = new(2, 2, new Dictionary<string, string>());

    /// <summary>The throne room and the axis of its nave, as <c>zones.json</c> cuts <c>00Skystone</c>.</summary>
    public static readonly P3Float Throne = new(2000, 800, 0), Nave = new(2000, 1750, 400);

    readonly Dictionary<string, uint> mainKeys = new();
    readonly Dictionary<string, Dictionary<string, uint>> themeKeys = new();
    readonly Dictionary<string, uint> next = new();
    readonly SkyrimMod game, lazz;
    readonly Cell keep, keepOverride;
    uint nextLazz = 0x000A00, nextMain = 0x02F000;

    public MiniCastle Castle { get; } = new();
    public SkyrimMod Main => Castle.Main;
    public SkyrimMod Game => game;

    /// <summary>The cell of the catalogues.</summary>
    public Cell Showroom { get; }

    /// <summary>The main plugin's override of the keep, where the castle's pieces are borrowed and the themes place theirs.</summary>
    public Cell KeepOverride => keepOverride;

    // ---- Lazz's decoration in the throne room, and its markers

    public PlacedObject Rug { get; }
    public PlacedObject PlainRug { get; }
    public PlacedObject Banner { get; }
    public PlacedObject Post { get; }
    public PlacedObject Books { get; }
    public PlacedObject Chandelier { get; }
    public PlacedObject Glow { get; }
    public PlacedObject Torch { get; }

    public PlacedObject RugsBuilt { get; }
    public PlacedObject RugsCommon { get; }
    public PlacedObject RugsRed { get; }
    public PlacedObject BannersBuilt { get; }
    public PlacedObject Posts { get; }
    public PlacedObject BooksIdle { get; }
    public PlacedObject NaveBuilt { get; }
    public PlacedObject ThroneLights { get; }

    /// <summary>Today's red copy of <see cref="Rug"/>, in its variant layer.</summary>
    public PlacedObject RedRug { get; }

    /// <summary>A banner of the armory alcoves, placed by the rooms and classified with the castle's pieces.</summary>
    public PlacedObject AlcoveBanner { get; }

    /// <summary>A rug that a room of the works places: neutral, always shown.</summary>
    public PlacedObject WorksRug { get; }

    // ---- The themes

    public PlacedObject Controller { get; }
    public GlobalShort ActiveTheme { get; }
    public FormList Themes { get; }
    public FormList Markers { get; }
    public FormList Fixtures { get; }
    public FormList Idle { get; }
    public FormList StartsOn { get; }
    public PlacedObject Selector { get; }
    public PlacedObject Shells { get; }
    public FormList ShellMarkers { get; }
    public FormList ShellWitnesses { get; }
    public FormList ShellZones { get; }
    public FormList ShellsOutside { get; }

    /// <summary>What turns the piles of the showroom to glass: its controller, the lists of its markers, and the sign of a trial.</summary>
    public PlacedObject Glazier { get; }
    public FormList Casts { get; }
    public FormList Spots { get; }
    public PlacedObject TrialSign { get; }

    public Theme Hunters { get; }
    public Theme Imperial { get; }
    public Element HallRug { get; }
    public Element Dragon { get; }
    public Element Court { get; }
    public Element Senate { get; }

    /// <summary>The copy of <see cref="Banner"/> that <see cref="Dragon"/> restyles, and that of <see cref="Torch"/> it relights.</summary>
    public PlacedObject DragonBanner { get; }
    public PlacedObject DragonTorch { get; }

    /// <summary>Statics and lights of the game that the themes place.</summary>
    public FormKey Bones { get; }
    public FormKey WarmLight { get; }
    public FormKey ShadowLight { get; }
    public FormKey Chair { get; }

    public sealed record Theme(string Key, int Number, string Title, PlacedObject Reference, PlacedObject Set, FormList Elements);

    public sealed record Element(string Theme, string Key, PlacedObject Reference, PlacedObject Marker, FormList Carries, FormList Replaces, FormList Needs,
        PlacedObject Ledger, PlacedObject Sample, PlacedObject Piece, PlacedObject GlassMarker, IReadOnlyList<PlacedObject> Pile, IReadOnlyList<PlacedObject> Glass)
    {
        public ScriptEntry Script => Reference.VirtualMachineAdapter.Scripts.Single();
    }

    public MiniThemeAudit()
    {
        game = (SkyrimMod)Castle.Plugins[0];
        lazz = (SkyrimMod)Castle.Plugins[1];
        CheckUnthemed();
        keep = lazz.EnumerateMajorRecords<Cell>().Single(c => c.EditorID == "00Skystone");
        keepOverride = Main.EnumerateMajorRecords<Cell>().Single(c => c.EditorID == "00Skystone");
        Showroom = AddCell(0x02EFFF, ShowroomChecks.Cell);
        Main.ModHeader.Stats.NextFormID = FormKeyStore.ThemesEnd;

        // The game's and Lazz's models.
        var horn = GameStatic(0x024F20, "Clutter\\Chandelier01.nif");
        var glow = GameStatic(0x000A01, "Effects\\FXGlowFillRoundBright.nif");
        Bones = GameStatic(0x000A02, "Theme\\Bones.nif");
        var torch = GameLight(0x000A10, "TorchLight", 0);
        WarmLight = GameLight(0x000A11, "WarmLight", 0);
        ShadowLight = GameLight(0x000A12, "ShadowLight", Light.Flag.ShadowOmnidirectional);
        Chair = new FormKey(game.ModKey, 0x000A13);
        game.Furniture.Add(new Furniture(Chair, Release) { EditorID = "Chair", Model = new Model { File = "Furniture\\Chair.nif" } });
        var familyRug = LazzStatic(0x82C1AF, "Lazz\\Rugs\\Rug01.nif");
        var redRug = LazzStatic(0x821F68, "Lazz\\Rugs\\RugRed.nif");
        var roundRug = LazzStatic(0x000A50, "Lazz\\Rugs\\RugRound.nif");
        var banner = LazzStatic(0x812C43, "Lazz\\Banners\\LA_BannerSkystone01.nif");
        var post = LazzStatic(0x000A51, "Clutter\\WinterholdBannerPost01.nif");
        var books = LazzStatic(0x000A52, "Clutter\\Books\\BookPile01.nif");

        RugsBuilt = Layer("Carpets", "Built");
        RugsCommon = Layer("Carpets", "Common");
        RugsRed = Layer("Carpets", "Red");
        BannersBuilt = Layer("Heraldry", "Built");
        Posts = Layer("Heraldry", "Posts");
        BooksIdle = Layer("Books", "Common");
        NaveBuilt = FixtureMarker(CastleDecor.FixturePart.Built, "ThroneNave");
        ThroneLights = FixtureMarker(CastleDecor.FixturePart.Lights, "ThroneRoom");

        Rug = Lazz(familyRug, Throne, RugsBuilt);
        PlainRug = Lazz(roundRug, Throne + new P3Float(0, 300, 0), RugsCommon);
        Banner = Lazz(banner, Throne + new P3Float(600, 0, 300), BannersBuilt);
        Post = Lazz(post, Throne + new P3Float(600, 30, 250), Posts);
        Books = Lazz(books, Throne + new P3Float(0, -200, 0), BooksIdle);
        Chandelier = Lazz(horn, Nave, NaveBuilt);
        Glow = Lazz(glow, Nave + new P3Float(0, 0, -30), NaveBuilt);
        Torch = Lazz(torch, Throne + new P3Float(900, 0, 200), ThroneLights);
        RedRug = Castle.Builder.Place(keepOverride, $"kind:Carpets:Red:{Rug.FormKey.ID:X6}", redRug, Throne, default);
        RedRug.EnableParent = PluginBuilder.Follow(RugsRed.FormKey);
        AlcoveBanner = MainPiece("ArmoryWorkshop:banner:west", banner, Throne + new P3Float(-400, 500, 300));
        AlcoveBanner.EnableParent = PluginBuilder.Follow(BannersBuilt.FormKey);
        WorksRug = MainPiece("ArmoryWorkshop:rug", familyRug, Throne + new P3Float(-400, -300, 0));

        // The controller, found by its number.
        ActiveTheme = (GlobalShort)Main.Globals[Castle.Builder.Global("glob:DecorTheme", "BSC_DecorTheme")];
        ActiveTheme.Data = 1;
        Themes = MainList("BSC_Themes");
        Markers = MainList("BSC_ThemeMarkers");
        Fixtures = MainList("BSC_ThemeFixtures");
        Idle = MainList("BSC_ThemeIdleMarkers");
        StartsOn = MainList("BSC_ThemeStartsOn");
        Controller = Put(Castle.Hall, new FormKey(Main.ModKey, ControllerId), PluginBuilder.Marker, MiniCastle.Here, "BSC_DecorThemesRef", persistent: true);
        Controller.VirtualMachineAdapter = Scripts.Attach(ThemeStates.ControllerScript, Scripts.Of("Theme", ActiveTheme.FormKey), Scripts.Of("Themes", Themes.FormKey),
            Scripts.Of("Markers", Markers.FormKey), Scripts.Of("Fixtures", Fixtures.FormKey), Scripts.Of("IdleLayers", Idle.FormKey), Scripts.Of("StartsOn", StartsOn.FormKey),
            Scripts.Of("TryingMessage", Castle.Builder.Message("BSC_ThemeTrying", "For two hours, the castle shows it as if it were yours.")));

        PlainTemplate = Put(Showroom, new FormKey(Main.ModKey, nextMain++), Castle.PlainTemplate.Base.FormKey, MiniCastle.Here, "BSC_ShowroomPlainRef", persistent: true);
        GlassTemplate = Put(Showroom, new FormKey(Main.ModKey, nextMain++), Castle.GlassTemplate.Base.FormKey, MiniCastle.Here, "BSC_ShowroomGlassRef", persistent: true);
        var stone = new AlternateTexture { Name = "Bones:0", Index = 0 };
        stone.NewTexture.SetTo(Main.TextureSets.Single(t => t.EditorID == "BSC_CastStone").FormKey);
        BonesCast = new Static(new FormKey(Main.ModKey, nextMain++), Release) { EditorID = "BSC_CastBones", Model = new Model { File = "Theme\\Bones.nif", AlternateTextures = new() { stone } } };
        Main.Statics.Add(BonesCast);

        Hunters = AddTheme("Hunters", 1, MiniThemeScripts.Pages[0]);
        HallRug = AddElement(Hunters, 0, "HallRug", "Mead-hall runner", 1000, carries: [RugsBuilt, RugsCommon], replaces: []);
        Dragon = AddElement(Hunters, 1, "Dragon", "The hanging dragon", 2000, carries: [Posts], replaces: [NaveBuilt, ThroneLights]);
        DragonBanner = Copy(Dragon, KeyFiles.Restyle, Banner, banner);
        DragonTorch = Copy(Dragon, KeyFiles.Relight, Torch, WarmLight);
        Imperial = AddTheme("Imperial", 2, MiniThemeScripts.Pages[1]);
        Court = AddElement(Imperial, 0, "Court", "Court of the Divines", 1500, carries: [RugsRed, RugsCommon, BannersBuilt, Posts], replaces: []);
        Senate = AddElement(Imperial, 1, "Senate", "Senate benches", 1500, carries: [], replaces: [], needs: [Castle.Section.FormKey]);

        var menu = Castle.Builder.Message("BSC_ThemeSelectorMenu", $"Which theme should the castle follow?\n\n{Hunters.Title}: %.0f of 2\n{Imperial.Title}: %.0f of 2", null,
            Hunters.Title, Imperial.Title, "Leave");
        Selector = Castle.Builder.Place(Showroom, "ref:ThemeSelector", Castle.Builder.Activator("themeSelector", "BSC_ThemeSelector", "Themes", "Choose", "Lectern.nif",
            PluginBuilder.Bounds(-20, -20, 0, 20, 20, 100)), MiniCastle.Here + new P3Float(0, 200, 0), default, persistent: true);
        Selector.EditorID = "BSC_ThemeSelectorRef";
        Selector.VirtualMachineAdapter = Scripts.Attach(ShowroomChecks.SelectorScript, Scripts.Of("Menu", menu));

        Casts = MainList("BSC_ShowroomCasts");
        Fill(Casts, Cast(Hunters, HallRug, Dragon), Cast(Imperial, Court, Senate));
        Spots = MainList("BSC_ShowroomSpots");
        Fill(Spots, Enumerable.Range(0, 2).Select(i => Put(Showroom, new FormKey(Main.ModKey, nextMain++), PluginBuilder.Marker, MiniCastle.Here + new P3Float(400 * i, 400, 0), persistent: true).FormKey).ToArray());
        TrialSign = Put(Showroom, new FormKey(Main.ModKey, nextMain++), PluginBuilder.Marker, MiniCastle.Here, "BSC_ShowroomTrialRef", persistent: true, disabled: true);
        Glazier = Put(Showroom, new FormKey(Main.ModKey, PileWriter.ControllerId), PluginBuilder.Marker, MiniCastle.Here, "BSC_ShowroomRef", persistent: true);
        Glazier.VirtualMachineAdapter = Scripts.Attach(PileWriter.ControllerScript, Scripts.Of("Casts", Casts.FormKey), Scripts.Of("Spots", Spots.FormKey), Scripts.Of("TrialSign", TrialSign.FormKey));

        Shells = Castle.Builder.PlaceHidden(Castle.Hall, MiniCastle.Here, new FormKey(Main.ModKey, ShellWriter.ReferenceId), "BSC_ThemeShellsRef");
        ShellMarkers = MainList("BSC_ShellMarkers");
        ShellWitnesses = MainList("BSC_ShellWitnesses");
        ShellZones = MainList("BSC_ShellZones");
        ShellsOutside = MainList("BSC_ShellsOutside");
        Shells.VirtualMachineAdapter = Scripts.Attach(ShellWriter.Script, Scripts.Of("Markers", ShellMarkers.FormKey), Scripts.Of("Witnesses", ShellWitnesses.FormKey),
            Scripts.Of("Zones", ShellZones.FormKey), Scripts.Of("Outside", ShellsOutside.FormKey), Scripts.Of("World", Exterior.WorldKey),
            Scripts.Of("WhenAway", Castle.Builder.Global("glob:ShellWhenAway", "BSC_ShellWhenAway")));
        // By its real writer, with a room that a theme fills with fog.
        new AirWriter(Castle.Builder, _ => keepOverride, new ISkyrimModGetter[] { Castle.Plugins[0], Castle.Plugins[1] }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>(), (Castle.Hall, MiniCastle.Here))
            .Write([new("00Skystone", "Imperial", Court.Reference.FormKey, new(100, 5000, [90, 80, 70]), null)], new FormKey(Main.ModKey, AirWriter.QuestId));
        FillLists();

        FormKey Cast(Theme theme, params Element[] elements) =>
            ThemeList(theme.Key, "flst:Casts", $"BSC_Theme{theme.Key}Casts", elements.Select(e => e.GlassMarker.FormKey)).FormKey;
    }

    public PlacedObject PlainTemplate { get; }
    public PlacedObject GlassTemplate { get; }

    /// <summary>The bones of the stands, in the stone that turns to glass.</summary>
    public Static BonesCast { get; }

    /// <summary>The air of the keep: the reference that wakes with it, its fog as built and the one of <see cref="Court"/>.</summary>
    public PlacedObject KeepAir => Castle.Placed("BSC_Air_00Skystone");
    public PlacedObject BuiltAir => Castle.Placed("BSC_Air_00Skystone_Bare");
    public PlacedObject CourtAir => Castle.Placed("BSC_Air_00Skystone_Imperial");
    public FormList KeepAirs => Main.FormLists.Single(l => l.EditorID == "BSC_Airs_00Skystone");

    /// <summary>The floor of the throne room, that <see cref="HallRug"/> dresses again once <see cref="DressFloor"/> is called.</summary>
    public sealed record Floor(PlacedObject Original, PlacedObject Twin, PlacedObject Marker, PlacedObject Copy, PlacedObject CopyMarker);

    /// <summary>Adds the walls of a zone: two floors of Lazz's, their marker, and what an element shows instead.</summary>
    public Floor DressFloor()
    {
        var stone = LazzStatic(0x000A53, "Architecture\\Floor01.nif");
        var wood = new Static(ThemeId("Hunters", "stat:shell:Wood:000A53"), Release) { EditorID = "BSC_Wall_Hunters_Wood_Floor01", Model = new Model { File = "architecture\\floor01.nif" } };
        Main.Statics.Add(wood);
        var marker = FixtureMarker(CastleDecor.FixturePart.Shell, "ThroneRoom");
        var original = Lazz(stone, Throne, marker);
        var twin = Put(keepOverride, new FormKey(Main.ModKey, nextMain++), stone, Throne, persistent: true);
        twin.EnableParent = PluginBuilder.Follow(marker.FormKey);
        var copyMarker = Put(Castle.Hall, ThemeId("Hunters", "marker:Shell:ThroneRoom"), PluginBuilder.Marker, MiniCastle.Here, "BSC_ThemeShell_Hunters_ThroneRoom", persistent: true, disabled: true);
        var copy = Put(keepOverride, ThemeId("Hunters", $"reshell:HallRug:{original.FormKey}"), wood.FormKey, Throne, persistent: true);
        copy.EnableParent = PluginBuilder.Follow(copyMarker.FormKey);
        foreach (var (list, item) in new[] { (HallRug.Carries, copyMarker), (HallRug.Replaces, marker), (Markers, marker), (Markers, copyMarker), (Fixtures, marker), (StartsOn, marker), (ShellMarkers, marker), (ShellMarkers, copyMarker), (ShellZones, marker), (ShellZones, marker) })
            list.Items.Add(item.FormKey.ToLink<ISkyrimMajorRecordGetter>());
        foreach (var (name, witness) in new[] { ("Bare", twin), ("Hunters", copy) })
        {
            var one = MainList("BSC_ShellWitnesses_" + name);
            Fill(one, witness.FormKey);
            ShellWitnesses.Items.Add(one.FormKey.ToLink<ISkyrimMajorRecordGetter>());
        }
        return new(original, twin, marker, copy, copyMarker);
    }

    /// <summary>Something of the bare throne room that <see cref="HallRug"/> hides, and its marker.</summary>
    /// <param name="piece">Its base: a fire by default.</param>
    public (PlacedObject Thing, PlacedObject Marker) HideThing(FormKey? piece = null)
    {
        var key = new FormKey(lazz.ModKey, nextLazz);
        var marker = FixtureMarker(CastleDecor.FixturePart.Hidden, "ThroneRoom", key);
        Lazz(piece ?? GameStatic(0x000A14, "Effects\\FXFire.nif"), Throne + new P3Float(-900, 0, 0), marker);
        foreach (var list in new[] { HallRug.Replaces, Markers, Fixtures, StartsOn }) list.Items.Add(marker.FormKey.ToLink<ISkyrimMajorRecordGetter>());
        return (keepOverride.Temporary.OfType<PlacedObject>().Single(p => p.FormKey == key), marker);
    }

    /// <summary>The walls of a zone outside, that <see cref="HallRug"/> dresses again: a tower that is drawn from afar or a wall of the courtyard.</summary>
    /// <param name="Told">The witnesses of the castle's own walls, then those of the copies.</param>
    public sealed record Outside(PlacedObject Wall, PlacedObject Marker, PlacedObject Copy, PlacedObject CopyMarker, FormList Told, FormList CopyTold);

    /// <summary>Adds the outside, one wall in each of its two zones: <c>Skyline</c>, then <c>Courtyard</c>.</summary>
    public (Outside Tower, Outside Court) DressOutside()
    {
        var world = new Worldspace(Exterior.WorldKey, Release) { EditorID = Exterior.World, TopCell = new Cell(Exterior.PersistentCell, Release) };
        var grid = Exterior.GridOf(MiniWorld.Court);
        var court = new Cell(Exterior.CastleCells[grid], Release) { Grid = new CellGrid { Point = grid } };
        var sub = new WorldspaceSubBlock { GroupType = GroupTypeEnum.ExteriorCellSubBlock };
        sub.Items.Add(court);
        var block = new WorldspaceBlock { GroupType = GroupTypeEnum.ExteriorCellBlock };
        block.Items.Add(sub);
        world.SubCells.Add(block);
        Main.Worldspaces.Add(world);
        var stone = LazzStatic(0x000A54, "Architecture\\Tower01.nif");
        var slate = new Static(ThemeId("Hunters", "stat:shell:Slate:000A54"), Release) { EditorID = "BSC_Wall_Hunters_Slate_Tower01", Model = new Model { File = "architecture\\tower01.nif" }, ObjectBounds = PluginBuilder.Bounds(-100, -100, 0, 100, 100, 400) };
        Main.Statics.Add(slate);
        return (Dress("Skyline", MiniWorld.Roof, Persistent | Exterior.FullLod), Dress("Courtyard", MiniWorld.Court, 0));

        Outside Dress(string zone, P3Float at, int flags)
        {
            var marker = FixtureMarker(CastleDecor.FixturePart.Shell, zone);
            var home = flags == 0 ? court : world.TopCell;
            var wall = Put(home, new FormKey(lazz.ModKey, nextLazz++), stone, at, persistent: flags != 0);
            wall.MajorRecordFlagsRaw = flags;
            wall.EnableParent = PluginBuilder.Follow(marker.FormKey);
            var told = wall;
            if (flags == 0)
            {
                told = Put(world.TopCell, new FormKey(Main.ModKey, nextMain++), stone, at, persistent: true);
                told.EnableParent = PluginBuilder.Follow(marker.FormKey);
            }
            var copyMarker = Put(world.TopCell, ThemeId("Hunters", "marker:Shell:" + zone), PluginBuilder.Marker, at, "BSC_ThemeShell_Hunters_" + zone, persistent: true, disabled: true);
            var copy = Put(world.TopCell, ThemeId("Hunters", $"reshell:HallRug:{wall.FormKey}"), slate.FormKey, at, persistent: true);
            copy.MajorRecordFlagsRaw |= flags;
            copy.EnableParent = PluginBuilder.Follow(copyMarker.FormKey);
            foreach (var (list, item) in new[] { (HallRug.Carries, copyMarker), (HallRug.Replaces, marker), (Markers, marker), (Markers, copyMarker), (Fixtures, marker), (StartsOn, marker), (ShellMarkers, marker), (ShellMarkers, copyMarker), (ShellZones, marker), (ShellZones, marker), (ShellsOutside, marker) })
                list.Items.Add(item.FormKey.ToLink<ISkyrimMajorRecordGetter>());
            var lists = new[] { told, copy }.Select((witness, i) =>
            {
                var one = MainList($"BSC_ShellWitnesses_{zone}_{i}");
                Fill(one, witness.FormKey);
                ShellWitnesses.Items.Add(one.FormKey.ToLink<ISkyrimMajorRecordGetter>());
                return one;
            }).ToArray();
            return new(wall, marker, copy, copyMarker, lists[0], lists[1]);
        }
    }

    const uint ControllerId = CastleWorks.Themes.ControllerId;

    /// <summary>What the audit finds, with the rules of two themes of two elements.</summary>
    public IReadOnlyList<string> Problems(string scripts = null) => Run(scripts).Problems;

    public Report Run(string scripts = null) => Audit.Run(Set(scripts), MiniCastle.Sorted, Rules, losses: Losses);

    /// <summary>What the quests of this small game take back: nothing, unless a test says so.</summary>
    public IReadOnlyList<ReplicaChecks.Loss> Losses { get; set; } = [];

    /// <param name="withKeys">False for the audit without the FormID files.</param>
    public PluginSet Set(string scripts = null, bool withKeys = true) =>
        new(Castle.Plugins.Take(2).ToList(), Castle.Plugins.Skip(2).ToList(), new ScriptSources(scripts ?? MiniThemeScripts.Folder), withKeys ? Keys : null);

    public KeyFiles Keys => new(mainKeys, themeKeys.ToDictionary(t => t.Key, t => (IReadOnlyDictionary<string, uint>)t.Value));

    /// <summary>Adds a key to the file of a theme, as if the works had made the record.</summary>
    public void AddKey(string theme, string key, uint id) => (themeKeys.TryGetValue(theme, out var keys) ? keys : themeKeys[theme] = new())[$"theme:{theme}:{key}"] = id;

    /// <summary>Takes a reference out of every cell of the main plugin.</summary>
    public void Remove(IPlacedObjectGetter placed)
    {
        foreach (var cell in Main.EnumerateMajorRecords<Cell>())
        {
            cell.Persistent.RemoveAll(p => p.FormKey == placed.FormKey);
            cell.Temporary.RemoveAll(p => p.FormKey == placed.FormKey);
        }
    }

    /// <summary>A reference of the main plugin placed by hand.</summary>
    public PlacedObject Place(Cell cell, FormKey key, FormKey piece, P3Float at, bool persistent = false) => Put(cell, key, piece, at, persistent: persistent);

    public void RemoveKey(string theme, string key) => themeKeys[theme].Remove($"theme:{theme}:{key}");

    public void AddMainKey(string key, uint id) => mainKeys[key] = id;

    /// <summary>Adds a key to the file of a theme as it is written, without the theme's prefix.</summary>
    public void AddRawKey(string theme, string key, uint id) => themeKeys[theme][key] = id;

    public PlacedObject Placed(FormKey key) => Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == key);

    /// <summary>The override of one of Lazz's pieces, or the piece of the main plugin.</summary>
    public PlacedObject Ours(PlacedObject piece) => Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == piece.FormKey);

    public FormList List(FormKey key) => Main.FormLists[key];

    public static void Give(IHaveVirtualMachineAdapter record, string property, FormKey value) => MiniCastle.Give(record, property, value);

    // ---- The castle as Lazz built it

    /// The themes are built here by hand, one record at a time: a castle that already has a controller would hold two.
    void CheckUnthemed()
    {
        if (Main.EnumerateMajorRecords<PlacedObject>().Any(p => p.VirtualMachineAdapter?.Scripts.Any(s => s.Name == ThemeStates.ControllerScript) == true))
            throw new InvalidOperationException("MiniCastle has decoration themes of its own now: move the tests of the themes onto it");
    }

    Cell AddCell(uint id, string name)
    {
        var cell = new Cell(new FormKey(Main.ModKey, id), Release) { EditorID = name, Flags = Cell.Flag.IsInteriorCell };
        var sub = new CellSubBlock { BlockNumber = (int)id % 100 / 10, GroupType = GroupTypeEnum.InteriorCellSubBlock };
        sub.Cells.Add(cell);
        var block = new CellBlock { BlockNumber = (int)id % 10, GroupType = GroupTypeEnum.InteriorCellBlock };
        block.SubBlocks.Add(sub);
        Main.Cells.Records.Add(block);
        return cell;
    }

    FormKey GameStatic(uint id, string model)
    {
        var still = new Static(new FormKey(game.ModKey, id), Release) { EditorID = Path.GetFileNameWithoutExtension(model), Model = new Model { File = model } };
        game.Statics.Set(still);
        return still.FormKey;
    }

    FormKey GameLight(uint id, string name, Light.Flag flags)
    {
        var light = new Light(new FormKey(game.ModKey, id), Release) { EditorID = name, Radius = 256, Flags = flags };
        game.Lights.Set(light);
        return light.FormKey;
    }

    FormKey LazzStatic(uint id, string model)
    {
        var still = new Static(new FormKey(lazz.ModKey, id), Release) { EditorID = "LA_" + Path.GetFileNameWithoutExtension(model), Model = new Model { File = model } };
        lazz.Statics.Set(still);
        return still.FormKey;
    }

    /// <summary>One of Lazz's pieces, free in his plugin, and the override that puts it under its marker.</summary>
    public PlacedObject Lazz(FormKey piece, P3Float at, PlacedObject marker)
    {
        var placed = Put(keep, new FormKey(lazz.ModKey, nextLazz++), piece, at);
        var borrowed = (PlacedObject)placed.DeepCopy();
        borrowed.EnableParent = PluginBuilder.Follow(marker.FormKey);
        keepOverride.Temporary.Add(borrowed);
        return placed;
    }

    /// <summary>A piece that the rooms of the works place in the keep, under a key of the main file.</summary>
    public PlacedObject MainPiece(string key, FormKey piece, P3Float at, uint? id = null)
    {
        var placed = Put(keepOverride, new FormKey(Main.ModKey, id ?? nextMain++), piece, at);
        mainKeys[key] = placed.FormKey.ID;
        return placed;
    }

    PlacedObject Layer(string kind, string style) => Castle.Builder.PlaceHidden(Castle.Hall, MiniCastle.Here, new CastleDecor.Group(kind, style, "ThroneRoom").Key,
        new CastleDecor.Group(kind, style, "ThroneRoom").EditorId, disabled: true);

    PlacedObject FixtureMarker(CastleDecor.FixturePart part, string zone, FormKey piece = default) =>
        Castle.Builder.PlaceHidden(Castle.Hall, MiniCastle.Here, new CastleDecor.Fixture(part, zone, piece).Key, new CastleDecor.Fixture(part, zone, piece).EditorId);

    FormList MainList(string editorId)
    {
        var list = new FormList(new FormKey(Main.ModKey, nextMain++), Release) { EditorID = editorId };
        Main.FormLists.Add(list);
        return list;
    }

    static PlacedObject Put(Cell cell, FormKey key, FormKey piece, P3Float at, string editorId = null, bool persistent = false, bool disabled = false)
    {
        var placed = new PlacedObject(key, Release) { EditorID = editorId, Placement = new Placement { Position = at } };
        placed.Base.SetTo(piece);
        if (persistent) placed.MajorRecordFlagsRaw |= Persistent;
        if (disabled) placed.MajorRecordFlagsRaw |= Disabled;
        (persistent ? cell.Persistent : cell.Temporary).Add(placed);
        return placed;
    }

    // ---- The themes

    /// <summary>The next FormID of a theme's block, under its key.</summary>
    public FormKey ThemeId(string theme, string key)
    {
        int number = theme == "Hunters" ? 1 : 2;
        if (!next.TryGetValue(theme, out uint id))
        {
            id = FormKeyStore.BlockOf(number).First;
            themeKeys[theme] = new();
        }
        next[theme] = id + 1;
        themeKeys[theme][$"theme:{theme}:{key}"] = id;
        return new FormKey(Main.ModKey, id);
    }

    FormList ThemeList(string theme, string key, string editorId, IEnumerable<FormKey> items)
    {
        var list = new FormList(ThemeId(theme, key), Release) { EditorID = editorId };
        list.Items.AddRange(items.Select(i => i.ToLink<ISkyrimMajorRecordGetter>()));
        Main.FormLists.Add(list);
        return list;
    }

    Theme AddTheme(string key, int number, string title)
    {
        var set = Put(Castle.Hall, ThemeId(key, "marker:Showroom"), PluginBuilder.Marker, MiniCastle.Here, $"BSC_Theme{key}ShowroomMarker", persistent: true, disabled: number != 1);
        var elements = ThemeList(key, "flst:Elements", $"BSC_Theme{key}Elements", []);
        var reference = Put(Castle.Hall, ThemeId(key, "theme"), PluginBuilder.Marker, MiniCastle.Here, $"BSC_Theme{key}Ref", persistent: true);
        reference.VirtualMachineAdapter = Scripts.Attach(ThemeStates.ThemeScript, Scripts.Of("Number", number), Scripts.Of("Title", title), Scripts.Of("Elements", elements.FormKey),
            Scripts.Of("Showroom", set.FormKey), Scripts.Of("ChosenMessage", Castle.Builder.Message($"BSC_Theme{key}Chosen", $"The castle now follows the {title}.")));
        return new Theme(key, number, title, reference, set, elements);
    }

    Element AddElement(Theme theme, int rank, string key, string title, int price, PlacedObject[] carries, PlacedObject[] replaces, FormKey[] needs = null)
    {
        string name = $"BSC_Theme{theme.Key}{key}";
        var marker = Put(Castle.Hall, ThemeId(theme.Key, "marker:" + key), PluginBuilder.Marker, MiniCastle.Here, name + "Marker", persistent: true, disabled: true);
        var lists = new[] { ("Carries", carries.Select(c => c.FormKey)), ("Replaces", replaces.Select(r => r.FormKey)), ("Needs", needs ?? []) }
            .Select(l => ThemeList(theme.Key, $"flst:{l.Item1}{key}", name + l.Item1, l.Item2)).ToArray();
        var reference = Put(Castle.Hall, ThemeId(theme.Key, "ref:" + key), PluginBuilder.Marker, MiniCastle.Here, name + "Ref", persistent: true);
        reference.VirtualMachineAdapter = Scripts.Attach(ThemeStates.ElementScript, Castle.Builder.Priced($"Theme{theme.Key}{key}", title, price, "Bring it in?", "Buy", "Try it for two hours", "Not now")
            .Append(Scripts.Of("Theme", theme.Number)).Append(Scripts.Of("Marker", marker.FormKey)).Append(Scripts.Of("Carries", lists[0].FormKey))
            .Append(Scripts.Of("Replaces", lists[1].FormKey)).Append(Scripts.Of("Needs", lists[2].FormKey)).ToArray());
        theme.Elements.Items.Add(reference.FormKey.ToLink<ISkyrimMajorRecordGetter>());

        var book = Castle.Builder.Activator($"ledger:{theme.Key}{key}", name + "Ledger", title, "Read", "Clutter\\Quest\\TGRBusinessLedger.nif", PluginBuilder.Bounds(-10, -10, 0, 10, 10, 5));
        var stand = MiniCastle.Here + new P3Float(400 * rank, 600, 0);
        var ledger = Put(Showroom, ThemeId(theme.Key, $"showroom:{key}:ledger"), book, stand + new P3Float(0, 0, 80));
        ledger.EnableParent = PluginBuilder.Follow(theme.Set.FormKey);
        ledger.VirtualMachineAdapter = Scripts.Attach("BSC_ThemeStand", Scripts.Of("Element", reference.FormKey),
            Scripts.Of("AlreadyOwned", Castle.Builder.Message($"BSC_ThemeOwned{theme.Key}{key}", "This is already part of the castle.")),
            Scripts.Of("ChangedMessage", Castle.Builder.Message($"BSC_ThemeChanged{theme.Key}{key}", "The castle has been rearranged.")));
        var glassMarker = Put(Showroom, ThemeId(theme.Key, "marker:Glass:" + key), PluginBuilder.Marker, MiniCastle.Here, name + "GlassMarker", persistent: true, disabled: true);
        var (pile, glass) = (new List<PlacedObject>(), new List<PlacedObject>());
        for (int i = 0; i < 4; i++)
        {
            pile.Add(Put(Showroom, ThemeId(theme.Key, $"showroom:{key}:pile:{i}"), Bones, stand + new P3Float(40 * i, 0, 0)));
            pile[i].EnableParent = PluginBuilder.Follow(marker.FormKey);
            glass.Add(Put(Showroom, ThemeId(theme.Key, $"showroom:{key}:glass:{i}"), BonesCast.FormKey, stand + new P3Float(40 * i, 0, 0)));
            glass[i].EnableParent = PluginBuilder.Follow(glassMarker.FormKey);
            glass[i].VirtualMachineAdapter = Scripts.Attach(PileWriter.GlassScript, Scripts.Of("Plain", PlainTemplate.FormKey), Scripts.Of("Glass", GlassTemplate.FormKey));
        }
        var sample = pile[0];
        var piece = Put(keepOverride, ThemeId(theme.Key, $"piece:{key}:bones"), Bones, Throne + new P3Float(200 * rank, 100 * theme.Number, 0));
        piece.EnableParent = PluginBuilder.Follow(marker.FormKey);
        return new Element(theme.Key, key, reference, marker, lists[0], lists[1], lists[2], ledger, sample, piece, glassMarker, pile, glass);
    }

    /// <summary>A restyle or relight copy of one of Lazz's pieces, with a new base, where the original stands.</summary>
    public PlacedObject Copy(Element element, string kind, PlacedObject original, FormKey piece)
    {
        var copy = Put(keepOverride, ThemeId(element.Theme, $"{kind}:{element.Key}:{original.FormKey}"), piece, original.Placement.Position);
        copy.EnableParent = PluginBuilder.Follow(element.Marker.FormKey);
        return copy;
    }

    /// The controller applies the sets, the fixtures, the element markers and the carried layers; the idle layers only on a refresh.
    void FillLists()
    {
        var elements = new[] { HallRug, Dragon, Court, Senate };
        var carried = elements.SelectMany(e => e.Carries.Items.Select(i => i.FormKey)).ToHashSet();
        var fixtures = new[] { NaveBuilt, ThroneLights }.Select(f => f.FormKey).ToList();
        var markers = new[] { Hunters.Set, Imperial.Set }.Select(s => s.FormKey).Concat(fixtures).Concat(elements.Select(e => e.Marker.FormKey)).Concat(carried).ToList();
        Fill(Themes, Hunters.Reference.FormKey, Imperial.Reference.FormKey);
        Fill(Markers, markers.ToArray());
        Fill(Fixtures, fixtures.ToArray());
        Fill(Idle, BooksIdle.FormKey);
        Fill(StartsOn, Hunters.Set.FormKey, NaveBuilt.FormKey, ThroneLights.FormKey);
    }

    static void Fill(FormList list, params FormKey[] items)
    {
        list.Items.Clear();
        list.Items.AddRange(items.Select(i => i.ToLink<ISkyrimMajorRecordGetter>()));
    }
}
