using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>One defect at a time: each check of the audit must see its own.</summary>
public class AuditTests
{
    static readonly FormKey Nothing = FormKey.Factory("0ABCDE:BetterSkystoneCastle.esp");

    readonly MiniCastle castle = new();

    /// Other problems may come with it: one defect can break several rules.
    void Finds(string text) => Assert.Contains(castle.Problems(), p => p.Contains(text));

    [Fact]
    public void A_sound_castle_has_no_problem() => Assert.Empty(castle.Problems());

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
        castle.Bin.EditorID = "BSC_BinWeapons";
        Finds("2 records are named BSC_BinWeapons");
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
        MiniCastle.Give(castle.Section, "Shown", castle.PaidRug.FormKey);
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
    public void A_plain_template_that_is_not_made_of_stone()
    {
        castle.Main.Statics.Single(s => s.EditorID == "BSC_PlainTemplate").Model.AlternateTextures[0].NewTexture.SetTo(castle.Glass.FormKey);
        Finds("does not wear BSC_CastStone");
    }

    [Fact]
    public void A_glass_template_without_glass()
    {
        castle.Main.Statics.Single(s => s.EditorID == "BSC_GlassTemplate").Model.AlternateTextures = null;
        Finds("wears no texture of ours");
    }

    [Fact]
    public void Glass_that_would_be_taken_for_stone()
    {
        castle.Glass.Diffuse = "Stone.dds";
        Finds("the glass would be made plain again");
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
        var elsewhere = new Cell(FormKey.Factory("000830:BetterSkystoneCastle-Ducks.esp"), SkyrimRelease.SkyrimSE) { EditorID = "Attic", Flags = Cell.Flag.IsInteriorCell };
        castle.Patch.Cells.Records[0].SubBlocks[0].Cells.Add(elsewhere);
        elsewhere.Temporary.Add(castle.Spot.Duplicate(FormKey.Factory("000831:BetterSkystoneCastle-Ducks.esp")));
        Finds("BSC_GlassTemplateRef is not in the room of every empty place");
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
        Finds("Sword goes to BSC_BinMagicRef, not to BSC_BinWeaponsRef");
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
        Audit.Run(castle.Set(), new[] { MiniCastle.Room }, new[] { ("Goose", "Misc") }).Problems);

    void AddRule(int type, FormKey bin)
    {
        MiniCastle.Property<ScriptIntListProperty>(castle.SortChest, "RuleTypes").Data.Add(type);
        MiniCastle.Property<ScriptIntListProperty>(castle.SortChest, "RuleTraits").Data.Add(0);
        MiniCastle.Property<ScriptObjectListProperty>(castle.SortChest, "RuleFilters").Objects.Add(new ScriptObjectProperty());
        MiniCastle.Property<ScriptObjectListProperty>(castle.SortChest, "RuleBins").Objects.Add(new ScriptObjectProperty { Object = bin.ToLink<ISkyrimMajorRecordGetter>() });
    }

    // ---- Purchases, rooms, locks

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
        castle.Works.VirtualMachineAdapter.Scripts.Single().Properties.RemoveAll(p => p.Name == "Decors");
        Finds("the quest does not list every purchase");
    }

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
        MiniCastle.Give(castle.Boards, "Purchase", castle.Placed("BSC_DecorRedRef").FormKey);
        Finds("offers something else");
    }

    [Fact]
    public void Two_purchases_paid_for_at_once()
    {
        MiniCastle.Give(castle.Placed("BSC_DecorRedRef"), "Owned", MiniCastle.Property<ScriptObjectProperty>(castle.Section, "Owned").Object.FormKey);
        Finds("two purchases share their global variable");
    }

    [Fact]
    public void An_offer_that_does_not_say_its_price()
    {
        castle.Main.Messages.Single(m => m.EditorID == "BSC_OfferSectionCellar").Description = "Dig it?";
        Finds("does not fit BSC_Section");
    }

    [Fact]
    public void A_room_without_ledger()
    {
        castle.Ledger.EditorID = "BSC_AtticDecorRegister";
        Finds("some rooms have no ledger, or two of them");
    }

    [Fact]
    public void A_menu_without_the_right_buttons()
    {
        castle.Main.Messages.Single(m => m.EditorID == "BSC_MenuCarpets").MenuButtons.RemoveAt(0);
        Finds("BSC_HallCarpetsSlotRef: the buttons do not match the choices");
    }

    [Fact]
    public void A_style_for_sale_that_shows_nothing()
    {
        castle.PaidRug.EnableParent = null;
        Finds("style 1 has 0 pieces for 1");
    }

    [Fact]
    public void A_ledger_that_leads_nowhere()
    {
        MiniCastle.Property<ScriptObjectListProperty>(castle.Ledger, "Slots").Objects.Clear();
        Finds("the ledgers do not lead to the slots of the quest");
        Finds("a style can be paid for but no room offers it");
    }

    [Fact]
    public void More_slots_than_a_script_can_hold()
    {
        var slots = castle.Works.VirtualMachineAdapter.Scripts.Single().Properties.OfType<ScriptObjectListProperty>().Single(p => p.Name == "Slots").Objects;
        for (int i = 0; i < 128; i++) slots.Add(slots[0].DeepCopy());
        Finds("129 slots: a script array holds 128");
    }

    [Fact]
    public void A_style_without_its_marker()
    {
        MiniCastle.Property<ScriptObjectListProperty>(castle.Slot, "Shown").Objects.RemoveAt(1);
        Finds("one marker per style is needed");
    }

    [Fact]
    public void A_room_that_starts_with_a_paid_style()
    {
        var styles = MiniCastle.Property<ScriptObjectListProperty>(castle.Slot, "Styles").Objects;
        (styles[0], styles[1]) = (styles[1], styles[0]);
        Finds("the first style must be free");
    }

    [Fact]
    public void A_room_that_starts_bare()
    {
        castle.BuiltRug.EnableParent = null;
        Finds("nothing is shown at the start");
    }

    [Fact]
    public void Two_styles_at_once()
    {
        castle.Placed("BSC_HallCarpetsRedMarker").MajorRecordFlagsRaw = 0x400;
        Finds("style 1 is in the wrong state at the start");
    }

    [Fact]
    public void A_style_shown_while_another_is_chosen()
    {
        castle.PaidRug.EnableParent.Flags = EnableParent.Flag.SetEnableStateToOppositeOfParent;
        Finds("style 1 is shown when it should not");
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

    [Fact]
    public void A_broken_check_does_not_hide_the_others()
    {
        castle.Main.Quests.Clear();
        castle.Bin.EditorID = "BSC_BinWeapons";
        Finds("the check of the purchases stopped: no BSC_WorksQuest");
        Finds("2 records are named BSC_BinWeapons");
    }
}
