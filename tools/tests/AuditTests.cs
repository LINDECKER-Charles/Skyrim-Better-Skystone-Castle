using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleTests;

/// <summary>One defect at a time: each check of the audit must see its own.</summary>
public class AuditTests
{
    static readonly FormKey Nothing = FormKey.Factory("0ABCDE:BetterSkystoneCastle.esp");
    static readonly FormKey Rock = FormKey.Factory("000804:Skyrim.esm");

    /// The castle with its decoration themes: the audit refuses a castle without them.
    readonly MiniThemeAudit themed = new();

    MiniCastle castle => themed.Castle;

    /// Other problems may come with it: one defect can break several rules.
    void Finds(string text) => Assert.Contains(themed.Problems(), p => p.Contains(text));

    [Fact]
    public void A_sound_castle_has_no_problem() => Assert.Empty(themed.Problems());

    // ---- Menus

    /// <summary>The register of the library ran past both sides of the screen.</summary>
    [Fact]
    public void Buttons_wider_than_the_screen()
    {
        castle.Builder.Message("BSC_LongMenu", "What now?", "Register", "Place what I carry", "Bring books, recipes and missing tomes of the crafting wing", "How many of each", "Show or hide the missing ones", "Take every book back", "Leave");
        Finds("BSC_LongMenu: its 6 buttons take");
    }

    [Fact]
    public void A_long_text_over_short_buttons_passes()
    {
        castle.Builder.Message("BSC_LongText", string.Join(' ', Enumerable.Repeat("The text wraps.", 40)), "Register", "Place my books", "Fetch from the wing", "Count", "Show or hide the missing", "Take all back", "Leave");
        Assert.Empty(themed.Problems());
    }

    // ---- Records

    [Fact]
    public void A_link_to_nothing()
    {
        castle.Boards.Base.SetTo(Nothing);
        Finds("-> 0ABCDE:BetterSkystoneCastle.esp does not exist");
    }

    [Fact]
    public void Two_records_with_one_name()
    {
        castle.Bin.EditorID = "BSC_BinOneHanded";
        Finds("2 records are named BSC_BinOneHanded");
    }

    [Fact]
    public void A_persistent_reference_without_its_flag()
    {
        castle.SortChest.MajorRecordFlagsRaw = 0;
        Finds("is in the persistent group without the flag");
    }

    [Fact]
    public void A_flag_in_the_wrong_group()
    {
        castle.Boards.MajorRecordFlagsRaw |= 0x400;
        Finds("is in the temporary group with the persistent flag");
    }

    [Fact]
    public void A_door_that_does_not_lead_back()
    {
        castle.DoorInside.TeleportDestination.Door.SetTo(castle.DoorToCellar.FormKey);
        Finds("which does not lead back");
    }

    [Fact]
    public void A_door_to_nothing()
    {
        castle.DoorInside.TeleportDestination.Door.SetTo(Nothing);
        Finds("leads to a door that does not exist");
    }

    [Fact]
    public void Something_near_the_origin_of_a_room()
    {
        castle.Boards.Placement.Position = new(10, 20, 0);
        Finds("away from the origin of its cell");
    }

    // ---- Scripts

    [Fact]
    public void A_script_without_source()
    {
        castle.Boards.VirtualMachineAdapter.Scripts.Single().Name = "BSC_Gone";
        Finds("no source for BSC_Gone");
    }

    [Fact]
    public void A_script_that_looks_up_a_record_of_another_plugin_that_is_gone()
    {
        castle.Plugins.Single(p => p.ModKey == castle.Deed.FormKey.ModKey).Books.Remove(castle.Deed.FormKey);
        Finds("BSC_Castle looks up 7992BB:SkystoneCastle.esp, which does not exist");
    }

    /// The patch of the Skyshards is not among the plugins of these tests: only its name can be checked.
    [Theory]
    [InlineData("BetterSkystoneCastle-Skyshards.esp", 0)]
    [InlineData("BetterSkystoneCastle-Skyshard.esp", 4)]
    public void A_patch_of_ours_with_a_misspelled_name(string name, int problems)
    {
        string root = Directory.CreateTempSubdirectory("bsc-patch-").FullName, scripts = Path.Combine(root, "scripts", "Source");
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "plugins", "BetterSkystoneCastle-Skyshards"));
            Directory.CreateDirectory(scripts);
            foreach (var file in Directory.GetFiles(Repository.Scripts, "*.psc"))
                File.WriteAllText(Path.Combine(scripts, Path.GetFileName(file)), File.ReadAllText(file).Replace("BetterSkystoneCastle-Skyshards.esp", name));
            var report = Audit.Run(new PluginSet(castle.Plugins.Take(2).ToList(), castle.Plugins.Skip(2).ToList(), new ScriptSources(scripts)), MiniCastle.Sorted);
            Assert.Equal(problems, report.Problems.Count(p => p.StartsWith("BSC_SkyshardMap looks up") && p.EndsWith("no plugin of ours has that name")));
            Assert.Equal(problems == 0, report.Notes.Any(n => n.Contains(name) && n.Contains("not checked")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void A_property_the_script_does_not_have()
    {
        castle.Boards.VirtualMachineAdapter.Scripts.Single().Properties.Add(Scripts.Of("Price2", 3));
        Finds("BSC_WorksOffer has no property Price2");
    }

    [Fact]
    public void A_property_of_another_type()
    {
        var properties = castle.Section.VirtualMachineAdapter.Scripts.Single().Properties;
        properties.RemoveAll(p => p.Name == "Title");
        properties.Add(Scripts.Of("Title", 3));
        Finds("BSC_Section.Title is String, given Int");
    }

    [Fact]
    public void A_property_that_holds_the_wrong_record()
    {
        MiniCastle.Give(castle.Section, "Offer", castle.Bin.FormKey);
        Finds("BSC_Section.Offer wants Message");
    }

    [Fact]
    public void A_property_that_points_to_a_temporary_reference()
    {
        MiniCastle.Give(castle.Section, "Shown", castle.Boards.FormKey);
        Finds("which is not persistent");
    }

    [Fact]
    public void A_script_on_the_wrong_kind_of_record()
    {
        castle.Works.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_WorksLoader"));
        Finds("BSC_WorksLoader does not extend Quest");
    }

    [Fact]
    public void A_property_that_holds_a_record_that_does_not_exist()
    {
        MiniCastle.Give(castle.Section, "Shown", Nothing);
        Finds($"BSC_Section.Shown: {Nothing} does not exist");
    }

    [Fact]
    public void A_list_property_left_empty()
    {
        MiniCastle.Property<ScriptObjectListProperty>(castle.Section, "Doors").Objects.Clear();
        Finds("BSC_Section.Doors is empty");
    }

    [Fact]
    public void Scripts_of_an_alias_that_is_gone()
    {
        castle.Works.VirtualMachineAdapter.Aliases.Add(new QuestFragmentAlias { Property = new ScriptObjectProperty { Object = castle.Works.FormKey.ToLink<ISkyrimMajorRecordGetter>(), Alias = 3 } });
        Finds("scripts of an alias it does not have");
    }

    // ---- Collections

    [Fact]
    public void Lists_that_no_longer_line_up()
    {
        castle.Pieces.Items.Clear();
        Finds("BSC_DUCK_Items has 1 entries, BSC_DUCK_Pieces has 0");
    }

    [Fact]
    public void A_list_without_its_partner()
    {
        castle.Pieces.EditorID = "BSC_DUCK_Things";
        Finds("BSC_DUCK_Pieces is missing");
    }

    [Fact]
    public void A_piece_that_shows_another_item()
    {
        castle.Items.Items[0] = castle.Bin.FormKey.ToLink<ISkyrimMajorRecordGetter>();
        Finds("shows another item");
    }

    [Fact]
    public void A_piece_shown_from_the_start()
    {
        castle.Piece.MajorRecordFlagsRaw = 0x400;
        Finds("must be persistent and start hidden");
    }

    /// <summary>The fault of 0.4.0: the piece goes to its new place, its cast stays in the wall.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_cast_that_does_not_follow_the_marker_of_its_piece(bool elsewhere)
    {
        castle.Builder.Fix(castle.Hall, castle.Piece, "audit:piece:spot");
        if (elsewhere) Exhibits.Link(castle.Spot, castle.Builder.Fix(castle.Hall, castle.Builder.Place(castle.Hall, "audit:other", castle.Bin.FormKey, MiniCastle.Here, default, persistent: true), "audit:other:spot"));
        Finds("stays where a save has it, while its piece goes to");
    }

    [Fact]
    public void A_cast_that_follows_the_marker_of_its_piece()
    {
        castle.Builder.Fix(castle.Hall, castle.Piece, "audit:piece:spot");
        Assert.True(Exhibits.Lead(castle.Spot, castle.Piece));
        Assert.DoesNotContain(themed.Problems(), p => p.Contains("stays where a save has it"));
    }

    [Fact]
    public void A_piece_without_its_spot()
    {
        castle.Spot.EnableParent = null;
        Finds("0 spots for");
    }

    [Fact]
    public void A_piece_moved_without_its_spot()
    {
        castle.Piece.Placement.Position += new Noggog.P3Float(0, 0, 5);
        Finds("is not where its piece is");
    }

    [Fact]
    public void A_spot_that_stays_behind_its_piece()
    {
        castle.Spot.EnableParent.Flags = 0;
        Finds("would stay behind its piece");
    }

    [Fact]
    public void A_spot_that_looks_like_its_piece()
    {
        castle.Base("BSC_DUCK_Spot").Model.AlternateTextures = null;
        Finds("is not a cast of its piece");
    }

    [Fact]
    public void A_spot_that_fills_another_chest()
    {
        MiniCastle.Give(castle.Base("BSC_DUCK_Spot"), "Vault", castle.Piece.FormKey);
        Finds("takes another item, or fills another chest");
    }

    [Fact]
    public void A_spot_with_another_name()
    {
        castle.Base("BSC_DUCK_Spot").Name = "Goose";
        Finds("has another name than its piece");
    }

    [Fact]
    public void A_spot_that_can_be_pushed_around()
    {
        castle.Spot.MajorRecordFlagsRaw = 0;
        Finds("can be pushed around");
    }

    [Fact]
    public void A_template_that_passes_for_a_cleared_shape()
    {
        castle.Main.Statics.Single(s => s.EditorID == "BSC_PlainTemplate").Model.AlternateTextures[0].NewTexture.SetTo(castle.Clear.FormKey);
        Finds("BSC_PlainTemplateRef wears the diffuse of BSC_CastClear");
    }

    [Fact]
    public void Clear_without_a_diffuse()
    {
        castle.Clear.Diffuse = null;
        Finds("BSC_CastClear has no diffuse");
    }

    [Fact]
    public void A_glass_template_without_glass()
    {
        castle.Main.Statics.Single(s => s.EditorID == "BSC_GlassTemplate").Model.AlternateTextures = null;
        Finds("wears no texture of ours");
    }

    [Fact]
    public void A_template_that_starts_hidden()
    {
        castle.GlassTemplate.MajorRecordFlagsRaw |= 0x800;
        Finds("BSC_GlassTemplateRef can be hidden");
    }

    [Fact]
    public void A_template_that_follows_a_piece()
    {
        castle.PlainTemplate.EnableParent = PluginBuilder.Follow(castle.Piece.FormKey);
        Finds("BSC_PlainTemplateRef can be hidden");
    }

    [Fact]
    public void A_template_in_another_room_than_the_spots()
    {
        Attic().Temporary.Add(castle.Spot.Duplicate(Ducks(0x831)));
        Finds("BSC_GlassTemplateRef is not in the room of every empty place");
    }

    /// <summary>The cheese cellar of the crafting wing: its casts are given the templates of the wing, since those of the hall are not loaded there.</summary>
    [Fact]
    public void Spots_of_another_room_given_its_templates()
    {
        var attic = Attic();
        var cast = castle.Base("BSC_DUCK_Spot").Duplicate(Ducks(0x832));
        cast.EditorID = "BSC_DUCK_AtticSpot";
        castle.Patch.Activators.Add(cast);
        var spot = castle.Spot.Duplicate(Ducks(0x831));
        spot.Base.SetTo(cast.FormKey);
        spot.EditorID = "BSC_DUCK_AtticSpotRef";
        attic.Temporary.Add(spot);
        PlacedObject Template(PlacedObject of, uint id)
        {
            var copy = of.Duplicate(Ducks(id));
            copy.EditorID = of.EditorID.Replace("BSC_", "BSC_Attic");
            attic.Persistent.Add(copy);
            return copy;
        }
        var (plain, glass) = (Template(castle.PlainTemplate, 0x833), Template(castle.GlassTemplate, 0x834));
        void Given(FormKey given, FormKey other) => cast.VirtualMachineAdapter = Scripts.Attach("BSC_CollectionSpot",
            [.. castle.Base("BSC_DUCK_Spot").VirtualMachineAdapter.Scripts.Single().Properties.Select(p => p.DeepCopy()), Scripts.Of("PlainTemplate", given), Scripts.Of("GlassTemplate", other)]);

        Given(plain.FormKey, glass.FormKey);
        Assert.DoesNotContain(themed.Problems(), p => p.Contains("room of") || p.Contains("template") || p.Contains("copies"));
        Given(castle.PlainTemplate.FormKey, glass.FormKey);
        Finds("is not in the room of Skyrim.PlacedObject BSC_DUCK_AtticSpotRef");
        Given(glass.FormKey, glass.FormKey);
        Finds("which is not one of BSC_PlainTemplate");
        cast.VirtualMachineAdapter = Scripts.Attach("BSC_CollectionSpot", Scripts.Of("GlassTemplate", glass.FormKey));
        Finds("is given no template as Plain");
    }

    Cell Attic()
    {
        var attic = new Cell(Ducks(0x830), SkyrimRelease.SkyrimSE) { EditorID = "Attic", Flags = Cell.Flag.IsInteriorCell };
        castle.Patch.Cells.Records[0].SubBlocks[0].Cells.Add(attic);
        return attic;
    }

    static FormKey Ducks(uint id) => new(ModKey.FromFileName("BetterSkystoneCastle-Ducks.esp"), id);

    [Theory]
    [InlineData("BSC_MCC_RLGCarouselClownSpot", @"RLG\CarossellClown02.nif", @"RLG\CarossellClown03.nif")]
    [InlineData("BSC_Unique_GhostbladeSpot", @"bsc\uniques\arms\draugrsword.nif", @"bsc\uniques\arms\draugrbattleaxe.nif")]
    [InlineData("BSC_Unique_DrainspellBowSpot", @"weapons\draugr\draugrbowskinned.nif", @"weapons\draugr\draugrmagicbowskinned.nif")]
    [InlineData("BSC_Unique_JarMothSpot", @"BSC\Casts\Jar.nif", @"critters\moths\mothlunarinjar.nif")]
    public void A_cast_with_the_mesh_of_another_piece_unless_it_is_a_named_sibling(string name, string sibling, string another)
    {
        var cast = castle.Base("BSC_DUCK_Spot");
        cast.Model.File = sibling;
        Finds("is not a cast of its piece");
        cast.EditorID = name;
        Assert.Empty(themed.Problems());
        cast.Model.File = another;
        Finds("is not a cast of its piece");
    }

    [Fact]
    public void A_shape_to_hide_without_its_cast()
    {
        castle.HiddenShapes.VirtualMachineAdapter = Scripts.Attach("BSC_HiddenShapes",
            Scripts.Of("Casts", new[] { castle.Base("BSC_DUCK_Spot").FormKey }), Scripts.Of("Shapes", new[] { "Glow:0", "Soil" }));
        Finds("has 1 casts for 2 shapes to hide");
    }

    [Fact]
    public void A_shape_hidden_twice()
    {
        var spot = castle.Base("BSC_DUCK_Spot").FormKey;
        castle.HiddenShapes.VirtualMachineAdapter = Scripts.Attach("BSC_HiddenShapes", Scripts.Of("Casts", new[] { spot, spot }), Scripts.Of("Shapes", new[] { "Glow:0", "Glow:0" }));
        Finds("hides Glow:0 of");
    }

    [Fact]
    public void More_shapes_to_hide_than_a_script_array_holds()
    {
        castle.HiddenShapes.VirtualMachineAdapter = Scripts.Attach("BSC_HiddenShapes", Scripts.Of("Casts", Enumerable.Repeat(castle.Base("BSC_DUCK_Spot").FormKey, 129)),
            Scripts.Of("Shapes", Enumerable.Range(0, 129).Select(i => $"Glow:{i}")));
        Finds("has 129 entries: a Papyrus array holds 128");
    }

    [Fact]
    public void A_shape_to_hide_without_a_name()
    {
        castle.HiddenShapes.VirtualMachineAdapter = Scripts.Attach("BSC_HiddenShapes",
            Scripts.Of("Casts", new[] { castle.Base("BSC_DUCK_Spot").FormKey }), Scripts.Of("Shapes", new[] { "" }));
        Finds("hides a shape without a name");
    }

    [Fact]
    public void Shapes_to_hide_of_something_that_is_not_an_empty_place()
    {
        castle.HiddenShapes.VirtualMachineAdapter = Scripts.Attach("BSC_HiddenShapes",
            Scripts.Of("Casts", new[] { castle.Base("BSC_DUCK_Piece").FormKey }), Scripts.Of("Shapes", new[] { "Glow:0" }));
        Finds("which is not an empty place");
    }

    [Fact]
    public void A_list_of_shapes_that_the_casts_do_not_find()
    {
        castle.ChestMarker.LinkedReferences.Clear();
        Finds("the marker of its chest is not linked to it");
    }

    [Fact]
    public void A_glass_piece_and_its_templates()
    {
        void Given(FormKey plain, FormKey glass) => castle.PlainTemplate.VirtualMachineAdapter = Scripts.Attach("BSC_GlassPiece", Scripts.Of("Plain", plain), Scripts.Of("Glass", glass));
        Given(castle.PlainTemplate.FormKey, castle.GlassTemplate.FormKey);
        Assert.DoesNotContain(themed.Problems(), p => p.Contains("copies") || p.Contains("is given no template") || p.Contains("is not in the room of"));
        Given(castle.GlassTemplate.FormKey, castle.GlassTemplate.FormKey);
        Finds("which is not one of BSC_PlainTemplate");
        castle.PlainTemplate.VirtualMachineAdapter = Scripts.Attach("BSC_GlassPiece", Scripts.Of("Plain", castle.PlainTemplate.FormKey));
        Finds("is given no template as Glass");
        Given(castle.PlainTemplate.FormKey, castle.GlassTemplate.FormKey);
        castle.Hall.Persistent.Remove(castle.GlassTemplate);
        castle.Main.EnumerateMajorRecords<Cell>().Single(c => c.EditorID == "BSC_SkyshardRoom").Persistent.Add(castle.GlassTemplate);
        Finds("is not in the room of");
        castle.GlassTemplate.EnableParent = PluginBuilder.Follow(castle.Piece.FormKey);
        Finds("could copy nothing from it");
    }

    [Fact]
    public void Lights_in_another_order_than_the_shards()
    {
        var lights = castle.Patch.FormLists.Single(l => l.EditorID == "BSC_SKY_Lights").Items;
        (lights[0], lights[1]) = (lights[1], lights[0]);
        Finds("BSC_SKY_Shards, entry 0: ShardYard01 lights BSC_SKY_LitYard02");
    }

    // ---- Sorting

    [Fact]
    public void Rule_arrays_of_different_lengths()
    {
        MiniCastle.Property<ScriptIntListProperty>(castle.SortChest, "RuleTraits").Data.Add(0);
        Finds("the rule arrays have 2, 3, 2 and 2 entries");
    }

    [Fact]
    public void A_rule_behind_a_wider_one()
    {
        MiniCastle.Property<ScriptIntListProperty>(castle.SortChest, "RuleTraits").Data[0] = -1;
        Finds("rule 1 is never reached: rule 0 takes everything before it");
    }

    [Fact]
    public void Rules_of_one_type_that_are_not_together()
    {
        AddRule(32, castle.SortChest.FormKey);
        AddRule(41, castle.SortChest.FormKey);
        Finds("rules of type 41 are not contiguous");
    }

    [Fact]
    public void An_item_in_the_wrong_container()
    {
        var bins = MiniCastle.Property<ScriptObjectListProperty>(castle.SortChest, "RuleBins").Objects;
        (bins[0], bins[1]) = (bins[1], bins[0]);
        Finds("Sword goes to BSC_BinEnchantedWeaponsRef, not to BSC_BinOneHandedRef");
    }

    [Fact]
    public void A_container_no_rule_fills()
    {
        MiniCastle.Give(castle.SortChest, "OtherBin", MiniCastle.Property<ScriptObjectListProperty>(castle.SortChest, "RuleBins").Objects[0].Object.FormKey);
        Finds("no rule fills");
    }

    [Fact]
    public void A_container_that_empties_itself()
    {
        castle.Bin.Flags |= Container.Flag.Respawns;
        Finds("the container respawns");
    }

    [Fact]
    public void A_rule_that_leads_to_no_container()
    {
        MiniCastle.Give(castle.SortChest, "OtherBin", castle.SectionMarker.FormKey);
        Finds("which is not a container of the wing");
    }

    [Fact]
    public void A_sorting_chest_without_script()
    {
        castle.SortChest.VirtualMachineAdapter = null;
        Finds("0 sorting chests");
    }

    [Fact]
    public void An_example_that_is_not_in_the_game() => Assert.Contains("sorting example Goose is not an item of the game",
        Audit.Run(themed.Set(), new[] { ("Goose", "Misc") }, MiniThemeAudit.Rules).Problems);

    void AddRule(int type, FormKey bin)
    {
        MiniCastle.Property<ScriptIntListProperty>(castle.SortChest, "RuleTypes").Data.Add(type);
        MiniCastle.Property<ScriptIntListProperty>(castle.SortChest, "RuleTraits").Data.Add(0);
        MiniCastle.Property<ScriptObjectListProperty>(castle.SortChest, "RuleFilters").Objects.Add(new ScriptObjectProperty());
        MiniCastle.Property<ScriptObjectListProperty>(castle.SortChest, "RuleBins").Objects.Add(new ScriptObjectProperty { Object = bin.ToLink<ISkyrimMajorRecordGetter>() });
    }

    // ---- Purchases, locks

    [Fact]
    public void A_quest_that_scripts_would_not_find()
    {
        castle.Main.Quests.Remove(castle.Works);
        var moved = (Quest)castle.Works.Duplicate(FormKey.Factory("02FFFF:BetterSkystoneCastle.esp"));
        castle.Main.Quests.Add(moved);
        Finds("the quest is not where BSC_Works looks for it");
    }

    [Fact]
    public void A_purchase_the_quest_does_not_list()
    {
        castle.Works.VirtualMachineAdapter.Scripts.Single().Properties.RemoveAll(p => p.Name == "Sections");
        Finds("the quest does not list every purchase");
    }

    [Fact]
    public void A_section_added_later_is_listed_apart()
    {
        SellLater(castle.Section.FormKey);
        Finds("a purchase is listed twice");
        MiniCastle.Property<ScriptObjectListProperty>(castle.Works, "Sections").Objects.RemoveAll(o => o.Object.FormKey == castle.Section.FormKey);
        // The list itself is looked up by a script of its own.
        Assert.All(themed.Problems(), p => Assert.Contains("no script looks it up", p));
    }

    [Fact]
    public void Something_sold_later_that_is_not_a_purchase()
    {
        SellLater(castle.SortChest.FormKey);
        Finds("the quest does not list every purchase");
    }

    void SellLater(FormKey purchase) => castle.Main.FormLists.Add(new FormList(new FormKey(castle.Main.ModKey, DeepArmoryWriter.LaterId), SkyrimRelease.SkyrimSE)
    {
        EditorID = DeepArmoryWriter.LaterName, Items = new() { purchase.ToLink<ISkyrimMajorRecordGetter>() },
    });

    [Fact]
    public void A_section_built_from_the_start()
    {
        castle.SectionMarker.MajorRecordFlagsRaw = 0x400;
        Finds("Cellar starts built");
    }

    [Fact]
    public void A_section_paid_from_the_start()
    {
        ((GlobalShort)castle.Main.Globals.Single(g => g.EditorID == "BSC_OwnsSectionCellar")).Data = 1;
        Finds("Cellar starts paid for");
    }

    [Fact]
    public void Boards_that_appear_once_paid_for()
    {
        castle.Boards.EnableParent.Flags = 0;
        Finds("would show once paid for");
    }

    [Fact]
    public void A_section_that_cannot_be_bought()
    {
        castle.Boards.VirtualMachineAdapter = null;
        Finds("Cellar cannot be bought");
    }

    [Fact]
    public void Boards_that_sell_something_else()
    {
        MiniCastle.Give(castle.Boards, "Purchase", themed.HallRug.Reference.FormKey);
        Finds("offers something else");
    }

    [Fact]
    public void Two_purchases_paid_for_at_once()
    {
        MiniCastle.Give(themed.HallRug.Reference, "Owned", MiniCastle.Property<ScriptObjectProperty>(castle.Section, "Owned").Object.FormKey);
        Finds("two purchases share their global variable");
    }

    [Fact]
    public void An_offer_that_does_not_say_its_price()
    {
        castle.Main.Messages.Single(m => m.EditorID == "BSC_OfferSectionCellar").Description = "Dig it?";
        Finds("does not fit BSC_Section");
    }

    [Fact]
    public void A_section_that_closes_something_else_than_a_door()
    {
        MiniCastle.Property<ScriptObjectListProperty>(castle.Section, "Doors").Objects[0].Object.SetTo(castle.SortChest.FormKey);
        Finds("which is not a door between two rooms");
    }

    [Fact]
    public void A_door_closed_by_two_sections()
    {
        var sections = castle.Works.VirtualMachineAdapter.Scripts.Single().Properties.OfType<ScriptObjectListProperty>().Single(p => p.Name == "Sections").Objects;
        sections.Add(sections[0].DeepCopy());
        Finds("belongs to two sections");
        Finds("a purchase is listed twice");
    }

    // ---- Household

    [Fact]
    public void Someone_who_is_there_before_being_hired()
    {
        castle.Household.Cook.MajorRecordFlagsRaw = 0x400;
        Finds("Cook is there before being hired");
    }

    [Fact]
    public void Someone_hired_who_sends_another()
    {
        MiniCastle.Give(castle.Household.CookHired, "Shown", castle.Household.Guest.FormKey);
        Finds("hiring Cook shows someone else");
    }

    [Fact]
    public void Someone_without_a_contract()
    {
        castle.Household.Contract.VirtualMachineAdapter = null;
        Finds("Cook does not have one contract");
    }

    [Fact]
    public void Someone_whose_page_nothing_takes_off_the_boards()
    {
        castle.Household.CookHired.LinkedReferences.Clear();
        Finds("Cook has no marker that takes the page off the boards");
    }

    [Theory, InlineData(false), InlineData(true)]
    public void A_page_that_stays_on_the_boards_once_they_are_hired(bool follows)
    {
        castle.Household.Contract.EnableParent = follows ? PluginBuilder.Follow(castle.Household.PageGone.FormKey) : null;
        Finds("Cook still has a page on the boards once hired");
    }

    /// <summary>The contract goes, and the sheet of paper stays on the board: it follows nothing, or stands elsewhere.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void A_page_that_is_still_seen_once_they_are_hired(bool elsewhere)
    {
        if (elsewhere) castle.Household.Page.Placement.Position += new P3Float(200, 0, 0);
        else castle.Household.Page.EnableParent = null;
        Finds("Cook still has a page to see on the boards once hired");
    }

    [Fact]
    public void A_page_that_nobody_can_read()
    {
        castle.Household.PageGone.MajorRecordFlagsRaw &= ~0x800;
        Finds("Cook cannot be hired: the page is off the boards from the start");
    }

    [Fact]
    public void Accounts_that_call_people_nowhere()
    {
        castle.Household.Accounts.LinkedReferences.Clear();
        Finds("has nowhere to call people to");
    }

    [Fact]
    public void Someone_hired_whom_the_accounts_forget()
    {
        castle.Main.FormLists[castle.Household.Hired[0]].Items.Clear();
        Finds("does not name everyone for hire once");
    }

    [Fact]
    public void Someone_hired_whom_the_accounts_name_twice()
    {
        var items = castle.Main.FormLists[castle.Household.Hired[0]].Items;
        castle.Main.FormLists[castle.Household.Hired[1]].Items.AddRange(items.ToList());
        Finds("does not name everyone for hire once");
        Finds("has 1 buttons, not 2");
    }

    [Fact]
    public void Someone_who_waits_for_quarters_without_a_word()
    {
        castle.Household.CookHired.VirtualMachineAdapter.Scripts.Single().Properties.RemoveAll(p => p.Name == "NoQuartersMessage");
        Finds("Cook waits for quarters without a word");
    }

    [Fact]
    public void A_person_for_hire_the_works_do_not_list()
    {
        castle.Household.Quest.VirtualMachineAdapter.Scripts.Single().Properties.RemoveAll(p => p.Name == "Staff");
        Finds("the quest does not list every purchase");
    }

    [Fact]
    public void A_guest_who_is_there_before_being_invited()
    {
        castle.Household.Guest.MajorRecordFlagsRaw = 0x400;
        Finds("is there before being invited");
    }

    [Fact]
    public void A_guest_who_is_also_for_hire()
    {
        MiniCastle.Property<ScriptObjectListProperty>(castle.Household.GuestRoom, "Guests").Objects[0].Object.SetTo(castle.Household.Cook.FormKey);
        Finds("is hired or invited in two ways");
        Finds("alias Guest is nobody of the household");
    }

    [Fact]
    public void Rents_that_do_not_line_up_with_the_guests()
    {
        MiniCastle.Property<ScriptIntListProperty>(castle.Household.GuestRoom, "Rents").Data.Add(10);
        Finds("rents, spendings, tips, gifts or messages do not line up with the guests");
    }

    [Theory]
    [InlineData("Spendings")]
    [InlineData("Tips")]
    public void A_guest_who_may_spend_nobody_knows_how_much(string amounts)
    {
        MiniCastle.Property<ScriptIntListProperty>(castle.Household.GuestRoom, amounts).Data.Clear();
        Finds("rents, spendings, tips, gifts or messages do not line up with the guests");
    }

    [Fact]
    public void Food_and_drink_sold_by_someone_who_cannot_be_hired()
    {
        castle.Household.Quest.VirtualMachineAdapter.Scripts.Single().Properties.OfType<ScriptObjectListProperty>().Single(p => p.Name == "Caterers").Objects[0].Object.SetTo(castle.Household.Guest.FormKey);
        Finds("nobody who can be hired sells food and drink to the guests");
    }

    [Fact]
    public void A_guest_who_does_not_say_who_they_are()
    {
        MiniCastle.Property<ScriptObjectListProperty>(castle.Household.GuestRoom, "LivingMessages").Objects.Clear();
        Finds("rents, spendings, tips, gifts or messages do not line up with the guests");
    }

    [Fact]
    public void A_guest_without_a_day_of_their_own()
    {
        castle.Household.Quest.Aliases.Clear();
        Finds("has no day of their own");
    }

    [Fact]
    public void A_guest_with_nothing_to_do_at_night()
    {
        castle.Household.Stroll.ScheduleHour = 8;
        Finds("alias Guest has nothing to do at some hours");
    }

    [Fact]
    public void An_alias_that_takes_the_number_saves_know_for_someone_else()
    {
        castle.Household.Quest.Aliases[0].ID = 7;
        Finds("alias Guest takes number 7, which saves know as Server");
    }

    [Fact]
    public void An_alias_that_saves_know_under_another_number()
    {
        castle.Household.Quest.Aliases[0].Name = "Server";
        Finds("alias Server is number 50, saves know it as number 7");
    }

    [Fact]
    public void Two_aliases_of_the_household_with_one_number()
    {
        var twin = new QuestAlias { ID = 50, Name = "Twin", Flags = QuestAlias.Flag.Optional };
        twin.ForcedReference.SetTo(castle.Household.Guest.FormKey);
        castle.Household.Quest.Aliases.Add(twin);
        Finds("two aliases of BSC_HouseholdQuest are number 50");
    }

    [Fact]
    public void A_waitress_under_another_number_than_saves_know()
    {
        castle.Household.Waitress.ID = 2;
        Finds("alias Waitress is number 2, saves know it as number 1");
    }

    [Fact]
    public void An_alias_of_the_table_service_put_before_the_ones_saves_know()
    {
        var extra = new QuestAlias { ID = 0, Name = "Extra", Flags = QuestAlias.Flag.Optional };
        extra.ForcedReference.SetTo(castle.Household.Cook.FormKey);
        castle.Household.TableService.Aliases.Add(extra);
        Finds("alias Extra takes number 0, which saves know as Server");
    }

    [Fact]
    public void A_table_service_with_someone_who_cannot_be_hired()
    {
        castle.Household.TableService.VirtualMachineAdapter.Scripts.Single().Properties.OfType<ScriptObjectListProperty>().Single(p => p.Name == "Staff").Objects[0].Object
            .SetTo(castle.Household.Kitchen.FormKey);
        Finds("lists someone who cannot be hired");
    }

    [Fact]
    public void A_waitress_who_is_nobody_for_hire()
    {
        castle.Household.Waitress.ForcedReference.SetTo(castle.Household.Guest.FormKey);
        Finds("alias Waitress waits at the tables, and is nobody for hire");
    }

    [Fact]
    public void Drinks_that_do_not_line_up_with_their_prices()
    {
        castle.Household.TableService.VirtualMachineAdapter.Aliases[0].Scripts[0].Properties.OfType<ScriptIntListProperty>().Single().Data.Add(5);
        Finds("the lists of BSC_Waitress do not line up");
    }

    [Fact]
    public void A_table_service_where_its_script_does_not_look()
    {
        var other = castle.Builder.Add(new Quest(castle.Builder.Key("quest:Elsewhere"), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Elsewhere", VirtualMachineAdapter = new QuestAdapter() });
        other.VirtualMachineAdapter.Scripts.Add(castle.Household.TableService.VirtualMachineAdapter.Scripts[0].DeepCopy());
        Finds("BSC_Elsewhere");
        Finds("is not where BSC_TableService looks for it");
    }

    [Fact]
    public void Someone_the_household_could_not_start_without()
    {
        castle.Household.Quest.Aliases[0].Flags = 0;
        Finds("alias Guest would keep the household from starting");
    }

    [Fact]
    public void A_stroll_to_a_place_the_game_may_not_know()
    {
        castle.Household.Table.MajorRecordFlagsRaw = 0;
        Finds("which is not a persistent reference");
    }

    [Fact]
    public void A_service_that_needs_someone_who_cannot_be_hired()
    {
        MiniCastle.Property<ScriptObjectListProperty>(castle.Household.Kitchen, "Workers").Objects[0].Object.SetTo(castle.Household.GuestRoom.FormKey);
        Finds("needs someone who cannot be hired");
    }

    [Theory]
    [InlineData("NobodyMessage", "does not say who is missing")]
    [InlineData("NotYetMessage", "does not say when it can be used again")]
    public void A_service_that_refuses_without_a_word(string message, string problem)
    {
        castle.Household.Kitchen.VirtualMachineAdapter.Scripts.Single().Properties.RemoveAll(p => p.Name == message);
        Finds(problem);
    }

    [Theory]
    [InlineData("BSC_MenuCook", "has 2 buttons, not 3")]
    [InlineData("BSC_MenuRoom", "has 2 buttons, not 3")]
    [InlineData("BSC_MenuKitchen", "has 1 buttons, not 2")]
    [InlineData("BSC_MenuRegister", "has 1 buttons, not 2")]
    [InlineData("BSC_MenuWaitress", "has 3 buttons, not 4")]
    [InlineData("BSC_MenuDrinks", "has 1 buttons, not 2")]
    public void A_menu_with_a_button_missing(string menu, string problem)
    {
        castle.Main.Messages.Single(m => m.EditorID == menu).MenuButtons.RemoveAt(0);
        Finds(problem);
    }

    [Theory]
    [InlineData("RoomTitles")]
    [InlineData("Names")]
    [InlineData("Trades")]
    [InlineData("GiftNames")]
    public void A_guest_register_that_does_not_line_up_with_the_rooms(string list)
    {
        MiniCastle.Property<ScriptStringListProperty>(castle.Household.Register, list).Data.Add("one too many");
        Finds("the lists of the guest register do not line up with the guest rooms");
    }

    [Fact]
    public void A_guest_register_that_gives_a_guest_another_name()
    {
        MiniCastle.Property<ScriptStringListProperty>(castle.Household.Register, "Names").Data[0] = "Someone";
        Finds("gives the name Someone to");
    }

    [Fact]
    public void A_guest_register_whose_wings_leave_rooms_out()
    {
        MiniCastle.Property<ScriptIntListProperty>(castle.Household.Register, "WingStarts").Data[0] = 1;
        Finds("the wings of the guest register do not split the rooms");
    }

    [Fact]
    public void A_guest_register_of_another_household()
    {
        MiniCastle.Give(castle.Household.Register, "Household", castle.Household.Kitchen.FormKey);
        Finds("reads the rooms of another household");
    }

    [Fact]
    public void Two_guest_registers()
    {
        castle.Household.Kitchen.VirtualMachineAdapter = castle.Household.Register.VirtualMachineAdapter.DeepCopy();
        Finds("2 guest registers, not one");
    }

    [Fact]
    public void A_dish_without_a_price()
    {
        MiniCastle.Property<ScriptIntListProperty>(castle.Household.Kitchen, "Prices").Data.Clear();
        Finds("the lists of BSC_Kitchen do not line up");
    }

    [Fact]
    public void A_meal_served_from_the_start()
    {
        castle.Placed("BSC_Soup").MajorRecordFlagsRaw = 0x400;
        Finds("a meal is served from the start");
    }

    [Fact]
    public void A_seat_without_its_plate()
    {
        castle.Household.Plate.EnableParent = null;
        Finds("some plates are missing");
    }

    // ---- Beds

    /// The waitress sleeps near the table of the household, where the cook may own beds.
    void SleepNearTheTable()
    {
        var night = castle.Builder.Add(PackageFactory.Sleep(castle.Builder.Key("pack:Night"), "BSC_PackNight", PackageArea.Near(castle.Household.Table.FormKey, 300),
            Schedule.Between(22, 6)));
        castle.Household.Waitress.PackageData.Add(night.ToLink<IPackageGetter>());
    }

    void AddBed(string name, int places, float away = 0)
    {
        var bed = castle.Builder.Add(new Furniture(castle.Builder.Key("furn:" + name), SkyrimRelease.SkyrimSE) { EditorID = "BSC_" + name, Flags = (Furniture.Flag)0x80000000 });
        bed.Markers = new(Enumerable.Range(0, places).Select(_ => new FurnitureMarker { Enabled = true }));
        var at = castle.Household.Table.Placement!.Position;
        castle.Builder.Place(castle.Hall, "bed:" + name, bed.FormKey, new(at.X + away, at.Y, at.Z), default).Owner.SetTo(castle.Household.Cook.Base.FormKey);
    }

    [Fact]
    public void Someone_for_hire_who_has_a_bed_of_their_own()
    {
        SleepNearTheTable();
        AddBed("Bed", 1);
        Assert.DoesNotContain(themed.Problems(), p => p.Contains("places of theirs to lie down"));
    }

    [Fact]
    public void Someone_for_hire_who_sleeps_where_there_is_no_bed_of_theirs()
    {
        SleepNearTheTable();
        AddBed("FarBed", 1, away: 400);
        Finds("1 people for hire sleep near BSC_Table");
        Finds("with 0 places of theirs to lie down");
    }

    [Fact]
    public void Someone_for_hire_whose_only_furniture_is_a_seat()
    {
        SleepNearTheTable();
        AddBed("Chair", 1);
        castle.Main.Furniture.Single(f => f.EditorID == "BSC_Chair").Flags = (Furniture.Flag)0x40000000;
        Finds("with 0 places of theirs to lie down");
    }

    // ---- VIP Quarters

    /// <summary>A save of the first builds keeps the plates turned towards the wall.</summary>
    [Fact]
    public void A_plate_that_nothing_turns_back()
    {
        castle.Vips.Plaque.LinkedReferences.Clear();
        castle.Vips.Plaque.VirtualMachineAdapter.Scripts.RemoveAll(s => s.Name == "BSC_Fixture");
        Finds("the plate of bed 1 stays where a save has it");
    }

    [Fact]
    public void A_hold_that_another_mod_outranks()
    {
        castle.Vips.Hold.Priority = 99;
        Finds("the hold of the VIP Quarters has the priority 99");
    }

    [Fact]
    public void A_hold_without_a_place_for_each_bed()
    {
        castle.Vips.Hold.Aliases.RemoveAt(1);
        Finds("the hold of the VIP Quarters does not have one alias per bed");
    }

    [Fact]
    public void A_hold_that_needs_someone_to_start()
    {
        castle.Vips.Hold.Aliases[0].Flags = QuestAlias.Flag.StoresText;
        Finds("Held01 would keep the quest from starting");
    }

    [Fact]
    public void A_hold_with_another_package_than_the_script_knows()
    {
        castle.Vips.Hold.Aliases[0].PackageData[0] = castle.Vips.Stay.ToLink<IPackageGetter>();
        Finds("Held01 does not have the package that BSC_VipQuarters looks for");
    }

    [Theory, InlineData(0, "would keep someone who is on the road with the player"), InlineData(1, "would keep someone who was told to follow")]
    public void A_hold_that_keeps_them_whatever_happens(int condition, string problem)
    {
        castle.Vips.Held.Conditions.RemoveAt(condition);
        Finds("the hold of the VIP Quarters " + problem);
    }

    [Fact]
    public void A_hold_that_leads_elsewhere()
    {
        castle.Vips.Lead(castle.Vips.Held, castle.Household.Table.FormKey);
        Finds("the hold of the VIP Quarters sends them out of the room");
    }

    [Fact]
    public void A_tome_that_can_be_taken()
    {
        castle.Vips.Book.Flags = 0;
        Finds("the tome of the VIP Quarters can be taken");
    }

    [Fact]
    public void A_tome_that_would_be_sold_or_sorted()
    {
        castle.Vips.Book.Keywords = [castle.Household.Cook.FormKey.ToLink<IKeywordGetter>()];
        Finds("the tome of the VIP Quarters has keywords");
    }

    [Fact]
    public void A_tome_of_another_spell()
    {
        ((BookSpell)castle.Vips.Book.Teaches).Spell.SetTo(castle.Vips.Power);
        Finds("the tome of the VIP Quarters is no book of the aimed spell");
    }

    [Fact]
    public void No_tome()
    {
        castle.Vips.Tome.VirtualMachineAdapter = null;
        Finds("0 tomes in the VIP Quarters, not one");
    }

    [Fact]
    public void Plates_that_do_not_line_up_with_the_beds()
    {
        castle.Vips.House<ScriptObjectListProperty>("Plaques").Objects.RemoveAt(0);
        Finds("the plates or the nights of the VIP Quarters do not line up with the beds");
    }

    [Fact]
    public void A_bed_without_an_alias()
    {
        castle.Vips.Quest.Aliases.RemoveAt(0);
        Finds("bed 1 of the VIP Quarters has no alias for its owner");
    }

    [Fact]
    public void Beds_whose_aliases_are_not_in_order()
    {
        castle.Vips.Quest.Aliases.Reverse(0, 2);
        Finds("are not the first aliases of their quest, in order");
    }

    [Fact]
    public void Nobody_to_talk_about()
    {
        castle.Vips.Quest.Aliases.RemoveAt(2);
        Finds("the VIP Quarters have no alias for the one they talk about");
    }

    [Fact]
    public void A_bed_the_quest_could_not_start_without()
    {
        castle.Vips.Owner.Flags = QuestAlias.Flag.StoresText;
        Finds("bed 1 of the VIP Quarters would keep the quest from starting");
    }

    [Fact]
    public void A_bed_taken_from_the_start()
    {
        castle.Vips.Owner.ForcedReference.SetTo(castle.Household.Guest.FormKey);
        Finds("bed 1 of the VIP Quarters is taken from the start");
    }

    [Fact]
    public void A_bed_that_nothing_brings_its_owner_to()
    {
        castle.Vips.Quest.VirtualMachineAdapter.Aliases[0].Scripts.Clear();
        Finds("bed 1 of the VIP Quarters: nothing brings its owner there");
    }

    [Fact]
    public void Two_owners_with_one_night()
    {
        castle.Vips.Owner.PackageData[0] = castle.Vips.Quest.Aliases[1].PackageData[0];
        Finds("bed 1 of the VIP Quarters: its owner does not sleep there, then stay in the room");
    }

    [Fact]
    public void An_owner_with_nothing_to_do_by_day()
    {
        castle.Vips.Stay.ScheduleHour = 8;
        Finds("bed 1 of the VIP Quarters: its owner has nothing to do at some hours");
    }

    [Fact]
    public void An_owner_who_leaves_the_player_on_the_road()
    {
        castle.Vips.Stay.Conditions.Clear();
        Finds("bed 2 of the VIP Quarters: its owner would leave the player on the road");
    }

    [Fact]
    public void An_owner_sent_out_of_the_room()
    {
        castle.Vips.Lead(castle.Vips.Stay, castle.Household.Table.FormKey);
        Finds("bed 1 of the VIP Quarters: its owner is sent out of the room");
    }

    [Fact]
    public void A_bed_that_belongs_to_the_player()
    {
        castle.Vips.Beds[0].Owner.Clear();
        Finds("bed 1 of the VIP Quarters belongs to someone else");
    }

    [Fact]
    public void A_follower_who_arrives_somewhere_else()
    {
        castle.Vips.House<ScriptObjectListProperty>("Spots").Objects[0].Object.SetTo(castle.Household.Table.FormKey);
        Finds("bed 1 of the VIP Quarters leads out of the room");
    }

    [Fact]
    public void A_plate_over_another_bed()
    {
        castle.Vips.House<ScriptObjectListProperty>("Plaques").Objects.Reverse();
        Finds("bed 1 of the VIP Quarters has the plate of another bed");
    }

    [Theory]
    [InlineData("BSC_MenuVip1", "cannot name Vip01")]
    [InlineData("BSC_VipSent", "cannot name Chosen")]
    public void A_text_that_names_an_alias_of_no_quest(string message, string problem)
    {
        castle.Main.Messages.Single(m => m.EditorID == message).Quest.Clear();
        Finds(problem);
    }

    [Fact]
    public void An_alias_that_does_not_keep_its_name()
    {
        castle.Vips.Owner.Flags = QuestAlias.Flag.Optional;
        Finds("cannot name Vip01");
    }

    [Fact]
    public void A_plate_with_a_button_missing()
    {
        castle.Main.Messages.Single(m => m.EditorID == "BSC_MenuVip1").MenuButtons.RemoveAt(0);
        Finds("bed 1 of the VIP Quarters: its menu does not have 3 buttons");
    }

    /// <summary>What goes wrong with a spell shows nowhere in game: it leaves the hand, and nothing happens, or the companion takes offence.</summary>
    [Theory]
    [InlineData("gone", "the aimed spell of the VIP Quarters is not there")]
    [InlineData("power gone", "the power of the VIP Quarters is not there")]
    [InlineData("on the player", "the aimed spell of the VIP Quarters is not cast the way it should be")]
    [InlineData("two deliveries", "the aimed spell of the VIP Quarters is not cast the way it should be")]
    [InlineData("power aimed", "the power of the VIP Quarters is not cast the way it should be")]
    [InlineData("no script", "the aimed spell of the VIP Quarters does not run BSC_VipAiming")]
    [InlineData("power without script", "the power of the VIP Quarters does not run BSC_VipSending")]
    [InlineData("too short", "the aimed spell of the VIP Quarters ends before its script answers")]
    [InlineData("hostile", "the aimed spell of the VIP Quarters is hostile")]
    [InlineData("power hostile", "the power of the VIP Quarters is hostile")]
    [InlineData("painful", "the aimed spell of the VIP Quarters angers whoever it hits")]
    [InlineData("no projectile", "the aimed spell of the VIP Quarters has no projectile")]
    [InlineData("loud", "the aimed spell of the VIP Quarters makes a noise")]
    [InlineData("no hand", "the aimed spell of the VIP Quarters fits in no hand")]
    [InlineData("dear", "the aimed spell of the VIP Quarters costs magicka")]
    [InlineData("absorbed", "the aimed spell of the VIP Quarters can be absorbed")]
    [InlineData("conditions", "the aimed spell of the VIP Quarters has conditions")]
    [InlineData("same name", "the aimed spell of the VIP Quarters has the name of the power")]
    [InlineData("silent refusal", "the aimed spell of the VIP Quarters has nothing to say with 0F0303")]
    public void A_sending_that_does_not_work(string defect, string expected)
    {
        var (vips, main) = (castle.Vips, castle.Main);
        switch (defect)
        {
            case "gone": main.Spells.Remove(vips.Aimed.FormKey); break;
            case "power gone": vips.Power.Effects.Clear(); break;
            case "on the player": vips.Aimed.TargetType = vips.AimedEffect.TargetType = TargetType.Self; break;
            case "two deliveries": vips.AimedEffect.TargetType = TargetType.TargetActor; break;
            case "power aimed": vips.Power.TargetType = TargetType.Aimed; break;
            case "no script": vips.AimedEffect.VirtualMachineAdapter.Scripts.Clear(); break;
            case "power without script": vips.PowerEffect.VirtualMachineAdapter = null; break;
            case "too short": vips.Aimed.Effects[0].Data.Duration = 0; break;
            case "hostile": vips.AimedEffect.Flags |= MagicEffect.Flag.Hostile; break;
            case "power hostile": vips.PowerEffect.Flags |= MagicEffect.Flag.Detrimental; break;
            case "painful": vips.AimedEffect.Flags = 0; break;
            case "no projectile": vips.AimedEffect.Projectile.Clear(); break;
            case "loud": vips.Projectile.SoundLevel = (uint)SoundLevel.Loud; break;
            case "no hand": vips.Aimed.EquipmentType.Clear(); break;
            case "dear": vips.Aimed.BaseCost = 40; break;
            case "absorbed": vips.Aimed.Flags = SpellDataFlag.ManualCostCalc; break;
            case "conditions": vips.AimedEffect.Conditions.Add(PackageCondition.NotFollowing()); break;
            case "same name": vips.Aimed.Name = vips.Power.Name; break;
            case "silent refusal": main.Messages.Remove(new FormKey(main.ModKey, 0x0F0303)); break;
        }
        Finds(expected);
    }

    [Fact]
    public void Quarters_that_no_section_opens()
    {
        MiniCastle.Give(castle.Vips.Section, "House", castle.Household.Quest.FormKey);
        Finds("no section opens the VIP Quarters");
    }

    [Fact]
    public void Quarters_built_from_the_start()
    {
        castle.Placed("BSC_VipShown").MajorRecordFlagsRaw = 0x400;
        Finds("VIP Quarters starts built");
    }

    // ---- Boxes without a model

    [Fact]
    public void A_click_box_without_a_model()
    {
        castle.AddClickBox();
        Finds("a click box without a model");
    }

    [Fact]
    public void A_click_box_on_a_layer_the_crosshair_goes_through()
    {
        castle.AddClickBox().CollisionLayer = 12;
        Finds("a click box on layer 12 (L_TRIGGER) cannot be pointed at");
    }

    [Fact]
    public void A_click_box_without_a_layer()
    {
        castle.AddClickBox().CollisionLayer = null;
        Finds("a click box without a collision layer");
    }

    [Fact]
    public void A_click_box_that_is_not_a_box()
    {
        castle.AddClickBox().Primitive.Type = PlacedPrimitive.TypeEnum.Sphere;
        Finds("a click box of type Sphere");
    }

    [Fact]
    public void A_named_activator_without_a_model_nor_a_box()
    {
        castle.AddClickBox().Primitive = null;
        Finds("BSC_ClickCook has a name but neither a model nor a box");
    }

    [Fact]
    public void A_box_clicked_through_its_script_alone()
    {
        var box = castle.AddClickBox();
        castle.Main.Activators.Single(a => a.EditorID == "BSC_ClickCook").Name = null;
        box.VirtualMachineAdapter = Scripts.Attach("BSC_Usable");
        box.CollisionLayer = 12;
        Finds("cannot be pointed at");
    }

    [Fact]
    public void A_box_on_a_layer_that_is_not_in_the_masters()
    {
        castle.AddClickBox().CollisionLayer = 77;
        Finds("layer 77 (no such layer)");
    }

    [Fact]
    public void An_enter_trigger_without_a_layer_is_sound() => Assert.Empty(ProblemsWithWater(water => { }));

    [Fact]
    public void An_enter_trigger_on_the_trigger_layer_is_sound() => Assert.Empty(ProblemsWithWater(water => water.CollisionLayer = 12));

    [Fact]
    public void An_enter_trigger_on_the_layer_of_click_boxes()
    {
        var problems = ProblemsWithWater(water => water.CollisionLayer = 15);
        Assert.Contains(problems, p => p.Contains("an enter trigger on layer 15 (L_NONCOLLIDABLE): the player never enters it"));
        Assert.Contains(problems, p => p.Contains("the crosshair stops on it"));
    }

    [Fact]
    public void An_enter_trigger_with_a_name() =>
        Assert.Contains(ProblemsWithWater(water => castle.Main.Activators.Single(a => a.EditorID == "BSC_Water").Name = "Water"), p => p.Contains("an enter trigger whose base has a name"));

    /// No script of ours handles OnTriggerEnter yet: the real sources, and one more.
    IReadOnlyList<string> ProblemsWithWater(Action<PlacedObject> change)
    {
        var folder = Directory.CreateTempSubdirectory("bsc-scripts-").FullName;
        try
        {
            foreach (var file in Directory.GetFiles(MiniThemeScripts.Folder, "*.psc")) File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            File.WriteAllText(Path.Combine(folder, "BSC_TestWater.psc"), "ScriptName BSC_TestWater Extends ObjectReference\r\nEvent OnTriggerEnter(ObjectReference akActionRef)\r\nEndEvent\r\n");
            var water = castle.Builder.PlaceBox(castle.Hall, "box:water", castle.Builder.BoxActivator("water", "BSC_Water", null, null, new(100, 100, 50)), MiniCastle.Here, new(100, 100, 50), 0, BoxLayer.Enter);
            water.CollisionLayer = null;
            water.VirtualMachineAdapter = Scripts.Attach("BSC_TestWater");
            change(water);
            return themed.Problems(folder);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // ---- Fixtures

    [Fact]
    public void A_fixture_stands_on_its_place()
    {
        castle.Builder.Fix(castle.Hall, castle.Page, "box:page:spot");
        Assert.Empty(themed.Problems());
        Assert.Equal("BSC_Fixture", castle.Page.VirtualMachineAdapter.Scripts.Last().Name);
    }

    /// The keys of the guest rooms carry BSC_Fixture next to BSC_GuestRoom.
    [Fact]
    public void A_guest_room_brought_back_to_its_place()
    {
        castle.Builder.Fix(castle.Hall, castle.Household.GuestRoom, "room:spot");
        Assert.Empty(themed.Problems());
    }

    [Fact]
    public void A_fixture_away_from_its_place()
    {
        var spot = castle.Builder.Fix(castle.Hall, castle.Page, "box:page:spot");
        spot.Placement.Rotation = new(0, 0, MathF.PI / 2);
        Finds("but BSC_Fixture moves it to");
    }

    [Fact]
    public void A_fixture_without_a_place()
    {
        castle.Builder.Fix(castle.Hall, castle.Page, "box:page:spot");
        castle.Page.LinkedReferences.Clear();
        Finds("BSC_Fixture without a linked reference");
    }

    // ---- Counters

    [Fact]
    public void A_contract_on_its_counter_beside_the_register()
    {
        SetCounter(register: new(-30, 0, 63), contract: new(20, 0, 60));
        Assert.DoesNotContain(themed.Problems(), p => p.Contains("counter") || p.Contains("lies on the register"));
    }

    /// <summary>Version 0.3.0: half of each contract hung over the edge.</summary>
    [Fact]
    public void A_contract_over_the_edge_of_its_counter()
    {
        SetCounter(register: new(-30, 0, 63), contract: new(20, -25, 60));
        Finds("does not lie wholly on a counter");
    }

    [Fact]
    public void A_register_over_the_edge_of_its_counter()
    {
        SetCounter(register: new(-30, -20, 63), contract: new(20, 0, 60));
        Finds("does not lie wholly on a counter");
    }

    [Fact]
    public void A_contract_on_the_register()
    {
        SetCounter(register: new(-30, 0, 63), contract: new(5, 0, 60));
        Finds("the contract of a merchant, lies on the register");
    }

    /// <summary>The counter of the enchanter stands on a slant in its round tower: boxes square to the world around the register and the contract met
    /// there, though both lie apart along the counter.</summary>
    [Fact]
    public void A_contract_beside_the_register_on_a_counter_on_a_slant()
    {
        SetCounter(register: new(-30, 0, 63), contract: new(20, 0, 60), turn: MathF.PI / 4);
        Assert.DoesNotContain(themed.Problems(), p => p.Contains("counter") || p.Contains("lies on the register"));
    }

    [Fact]
    public void A_register_over_the_edge_of_a_counter_on_a_slant()
    {
        SetCounter(register: new(-30, -20, 63), contract: new(20, 0, 60), turn: MathF.PI / 4);
        Finds("does not lie wholly on a counter");
    }

    /// <summary>The fence's ledger is no register of the works, and an inkwell lies beside it: the contract keeps clear of whatever lies on its counter.</summary>
    [Fact]
    public void A_contract_on_an_inkwell_of_its_counter()
    {
        SetCounter(register: new(-30, 0, 63), contract: new(20, 0, 60), inkwell: new(25, 5, 60));
        Finds("on the same counter");
    }

    [Fact]
    public void A_contract_beside_an_inkwell_of_its_counter()
    {
        SetCounter(register: new(-30, 0, 63), contract: new(20, 0, 60), inkwell: new(45, 5, 60));
        Assert.DoesNotContain(themed.Problems(), p => p.Contains("counter") || p.Contains("lies on the register"));
    }

    /// A counter 160 long, 60 deep and 60 high, in the hall, turned clockwise by <paramref name="turn"/> with what lies on it: the places are
    /// given in its own frame.
    void SetCounter(P3Float register, P3Float contract, float turn = 0, P3Float? inkwell = null)
    {
        var plugin = castle.Builder;
        var here = new P3Float(5000, 5000, 0);
        var turning = new P3Float(0, 0, turn);
        P3Float On(P3Float at) => here + new P3Float(at.X * MathF.Cos(turn) + at.Y * MathF.Sin(turn), -at.X * MathF.Sin(turn) + at.Y * MathF.Cos(turn), at.Z);
        FormKey Thing(string name, ObjectBounds bounds) => plugin.Activator("counter:" + name, "BSC_Test" + name, name, "Use", @"Clutter\Books\Book01.nif", bounds);
        var merchant = plugin.PlaceHidden(castle.Hall, here, "ref:MerchantTest", "BSC_MerchantTestRef");
        merchant.VirtualMachineAdapter = Scripts.Attach("BSC_Merchant");
        plugin.Place(castle.Hall, "counter", Thing("Counter", PluginBuilder.Bounds(-80, -30, 0, 80, 30, 60)), here, turning);
        plugin.Place(castle.Hall, "counter:register", Thing("Register", PluginBuilder.Bounds(-31, -20, -3, 31, 20, 3)), On(register), turning).VirtualMachineAdapter = Scripts.Attach("BSC_StewardRegister");
        plugin.Place(castle.Hall, "counter:contract", Thing("Contract", PluginBuilder.Bounds(-9, -14, 0, 9, 14, 4)), On(contract), turning).VirtualMachineAdapter =
            Scripts.Attach("BSC_WorksOffer", Scripts.Of("Purchase", merchant.FormKey));
        if (inkwell is { } ink) plugin.Place(castle.Hall, "counter:inkwell", Thing("Inkwell", PluginBuilder.Bounds(-3, -3, 0, 3, 3, 8)), On(ink), turning);
    }

    // ---- Vendors

    [Fact]
    public void A_list_of_exclusions_without_its_flag()
    {
        castle.Vendor.VendorBuySellList.SetTo(castle.ExclusionsList);
        Finds("its buy/sell list VendorItemsMisc only excludes");
    }

    [Fact]
    public void A_list_of_exclusions_with_its_flag_trades_everything_else()
    {
        castle.Vendor.VendorBuySellList.SetTo(castle.ExclusionsList);
        castle.Vendor.VendorValues.NotSellBuy = true;
        castle.Wares.Entries.Add(MiniCastle.Entry(Rock));
        Assert.Empty(themed.Problems());
    }

    [Fact]
    public void An_item_of_the_stock_that_the_list_refuses()
    {
        castle.Stock.Items.Add(MiniCastle.Stocked(Rock, 2));
        Finds("BSC_VendorArmory 010042:BetterSkystoneCastle.esp: Rock in BSC_StockArmory, 1 of 1 item(s) fail VendorItemsWeapons: Rock");
    }

    [Fact]
    public void A_leveled_list_of_another_trade()
    {
        var rocks = new LeveledItem(FormKey.Factory("000843:Skyrim.esm"), SkyrimRelease.SkyrimSE) { EditorID = "LItemRocks", Entries = new() { MiniCastle.Entry(Rock) } };
        var heaps = new LeveledItem(FormKey.Factory("000844:Skyrim.esm"), SkyrimRelease.SkyrimSE) { EditorID = "LItemHeaps", Entries = new() { MiniCastle.Entry(rocks.FormKey) } };
        castle.Plugins[0].LeveledItems.Add(rocks);
        castle.Plugins[0].LeveledItems.Add(heaps);
        castle.Stock.Items.Add(MiniCastle.Stocked(heaps.FormKey, 1));
        Finds("LItemHeaps in BSC_StockArmory, 1 of 1 item(s) fail VendorItemsWeapons: Rock");
    }

    [Fact]
    public void A_list_of_the_trade_with_a_stray_item_is_only_noted()
    {
        castle.Wares.Entries.Add(MiniCastle.Entry(Rock));
        var report = themed.Run();
        Assert.Empty(report.Problems);
        Assert.Contains(report.Notes, n => n.Contains("never shown") && n.Contains("LItemSwords in BSC_StockArmory, 1 of 2 item(s) fail VendorItemsWeapons: Rock"));
        Assert.Contains(report.Notes, n => n.Contains("LItemSwords in BSC_StockArmory, 1 of 2 item(s) out of the trade of the Armory: Rock (Misc)"));
    }

    [Fact]
    public void An_item_that_a_list_of_exclusions_names()
    {
        castle.Vendor.VendorBuySellList.SetTo(castle.ExclusionsList);
        castle.Vendor.VendorValues.NotSellBuy = true;
        castle.Plugins[0].Weapons.Single(w => w.EditorID == "Sword").Keywords.Add(FormKey.Factory("0FF9FB:Skyrim.esm").ToLink<IKeywordGetter>());
        Finds("LItemSwords in BSC_StockArmory, 1 of 1 item(s) fail VendorItemsMisc (everything not in it): Sword");
    }

    /// Mirabeth buys everything but keys: her list lets anything through, and only her trade tells that weapons are not hers to sell.
    [Fact]
    public void Goods_of_another_trade_at_a_merchant_who_buys_everything()
    {
        castle.Vendor.EditorID = "BSC_VendorTreasury";
        castle.Vendor.VendorBuySellList.SetTo(castle.ExclusionsList);
        castle.Vendor.VendorValues.NotSellBuy = true;
        Finds("BSC_VendorTreasury 010042:BetterSkystoneCastle.esp: LItemSwords in BSC_StockArmory, 1 of 1 item(s) out of the trade of the Treasury: Sword (OneHanded)");
    }

    [Fact]
    public void A_merchant_of_no_room()
    {
        castle.Vendor.EditorID = "BSC_VendorStable";
        Finds("a vendor of no room of the wing");
    }

    [Fact]
    public void A_broken_check_does_not_hide_the_others()
    {
        castle.Main.Quests.Clear();
        castle.Bin.EditorID = "BSC_BinOneHanded";
        Finds("the check of the purchases stopped: no BSC_WorksQuest");
        Finds("2 records are named BSC_BinOneHanded");
    }
}
