using System.Numerics;
using CastleAudit;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleTests;

/// <summary>What the works write for the unique items passes the audit, and a defect in any of it is found.</summary>
public class UniqueWriterTests
{
    readonly MiniThemeAudit themed = new();
    readonly SkyrimMod main;

    public UniqueWriterTests()
    {
        main = themed.Castle.Main;
        MiniUniques.Write(themed.Castle);
    }

    IReadOnlyList<string> Problems() => themed.Problems();
    void Finds(string text) => Assert.Contains(Problems(), p => p.Contains(text));
    FormList List(string name) => main.FormLists.Single(l => l.EditorID == name);
    PlacedObject Placed(string name) => main.EnumerateMajorRecords<PlacedObject>().Single(r => r.EditorID == name);

    [Fact]
    public void What_the_works_write_has_no_problem() => Assert.True(Problems().Count == 0, string.Join("\n", Problems()));

    [Fact]
    public void Each_place_holds_the_item_and_its_versions()
    {
        var list = List("BSC_Unique_men_Items").Items.Select(i => i.FormKey).ToList();
        Assert.Equal([List("BSC_UniqueRecords_Blade").FormKey, MiniUniques.Rock, MiniUniques.Duck], list);
        Assert.Equal([list[0], MiniUniques.Sword, MiniUniques.MagicSword], List("BSC_Unique_men_Variants").Items.Select(i => i.FormKey));
        Assert.Equal([MiniUniques.Duck], List("BSC_Unique_men_Uncounted").Items.Select(i => i.FormKey));
    }

    [Fact]
    public void A_place_shows_the_piece_or_its_cast()
    {
        var piece = main.EnumerateMajorRecords<PlacedObject>().Single(r => r.Base.FormKey == main.Activators.Single(a => a.EditorID == "BSC_Unique_Blade").FormKey);
        var spot = main.EnumerateMajorRecords<PlacedObject>().Single(r => r.Base.FormKey == main.Activators.Single(a => a.EditorID == "BSC_Unique_BladeSpot").FormKey);
        Assert.Equal((piece.FormKey, EnableParent.Flag.SetEnableStateToOppositeOfParent), (spot.EnableParent.Reference.FormKey, spot.EnableParent.Flags));
        Assert.Equal((piece.Placement.Position, piece.Placement.Rotation), (spot.Placement.Position, spot.Placement.Rotation));
    }

    /// <summary>Off, the room is as it was, and the scripts still find what they look up: nothing to show.</summary>
    [Fact]
    public void Off_it_shows_nothing_and_still_passes()
    {
        var off = new MiniThemeAudit();
        MiniUniques.Write(off.Castle, enabled: false);
        Assert.Empty(off.Problems());
        Assert.Empty(off.Castle.Main.FormLists.Single(l => l.EditorID == "BSC_UniqueVaults").Items);
        Assert.DoesNotContain(off.Castle.Main.Activators, a => a.EditorID.StartsWith("BSC_Unique_"));
    }

    [Fact]
    public void A_room_that_is_too_small_is_refused()
    {
        var refused = Assert.Throws<InvalidOperationException>(() => MiniUniques.Write(new MiniThemeAudit().Castle, walls: 0));
        Assert.Contains("blade (wall", refused.Message);
    }

    // ---- The registers of the sections

    FormList SectionList(string end) => main.FormLists.First(l => l.EditorID.StartsWith("BSC_Section_", StringComparison.Ordinal) && l.EditorID.EndsWith(end, StringComparison.Ordinal));

    [Fact]
    public void A_section_that_forgets_one_of_its_pieces()
    {
        SectionList("_men").Items.RemoveAt(0);
        Finds("belongs to no section");
    }

    [Fact]
    public void A_section_that_claims_what_the_chest_does_not_take()
    {
        SectionList("_men").Items.Add(FormKey.Factory("0000FF:Skyrim.esm").ToLink<ISkyrimMajorRecordGetter>());
        Finds("which does not take it");
    }

    [Fact]
    public void A_section_whose_register_never_empties_the_bag_of_a_piece()
    {
        SectionList("_Records").Items.Clear();
        Finds("its Records do not hold it");
    }

    [Fact]
    public void A_section_with_a_chest_and_no_part()
    {
        SectionList("_Parts").Items.RemoveAt(0);
        Finds("not one part for each");
    }

    [Fact]
    public void A_register_that_the_entrance_does_not_know()
    {
        List("BSC_UniqueSections").Items.Clear();
        Finds("does not list exactly");
    }

    [Fact]
    public void A_version_that_no_place_holds()
    {
        List("BSC_Unique_men_Variants").Items.RemoveAt(2);
        Finds("its Variants are not each list of Items followed by its records");
    }

    [Fact]
    public void An_item_that_fills_two_places()
    {
        List("BSC_UniqueRecords_Blade").Items.Add(MiniUniques.Rock.ToLink<ISkyrimMajorRecordGetter>());
        Finds($"{MiniUniques.Rock} fills two places");
    }

    [Fact]
    public void An_item_that_counts_apart_without_a_place()
    {
        List("BSC_Unique_men_Uncounted").Items.Add(MiniUniques.MagicSword.ToLink<ISkyrimMajorRecordGetter>());
        Finds("counts apart, but has no place in it");
    }

    [Fact]
    public void A_choice_with_one_side()
    {
        List("BSC_UniqueChoice_Either").Items.RemoveAt(1);
        Finds("is a choice between 1 sides");
    }

    [Fact]
    public void A_chest_that_the_menu_does_not_count()
    {
        List("BSC_UniqueVaults").Items.Clear();
        Finds("BSC_UniqueVaults lists 0 chests");
    }

    [Fact]
    public void A_chest_without_a_register()
    {
        Placed("BSC_Unique_men_Register").VirtualMachineAdapter = null;
        Finds("has 0 registers");
    }

    [Fact]
    public void A_room_without_its_general_register()
    {
        Placed("BSC_ArmoryRegisterRef").VirtualMachineAdapter = null;
        Finds("0 registers of a whole room carry BSC_UniqueMaster");
    }

    [Fact]
    public void A_general_register_whose_lectern_opens_nothing()
    {
        Placed("BSC_ArmoryRegisterStandRef").VirtualMachineAdapter = null;
        Finds("BSC_ArmoryRegisterRef has 0 lecterns that open it");
    }

    [Fact]
    public void A_general_register_with_a_button_that_its_script_does_not_know()
    {
        main.Messages.Single(m => m.EditorID == "BSC_ArmoryRegisterMenu").MenuButtons.RemoveAt(1);
        Finds("does not have the 4 buttons");
    }

    [Fact]
    public void A_register_without_its_lectern()
    {
        MiniCastle.Give(Placed("BSC_Unique_men_RegisterStand"), "Register", Placed("BSC_ArmoryRegisterRef").FormKey);
        Finds("BSC_Unique_men_Register has 0 lecterns that open it");
    }

    /// <summary>As in 0.2.0.</summary>
    [Fact]
    public void A_register_on_the_floor()
    {
        var register = Placed("BSC_Unique_men_Register");
        register.Placement.Position = Placed("BSC_Unique_men_RegisterStand").Placement.Position;
        Finds("BSC_Unique_men_Register does not lie on its lectern");
    }

    [Fact]
    public void A_register_that_an_older_save_would_leave_on_the_floor()
    {
        Placed("BSC_Unique_men_Register").VirtualMachineAdapter.Scripts.RemoveAll(s => s.Name == "BSC_Fixture");
        Finds("BSC_Unique_men_Register stays where a save of 0.2.0 has it");
    }

    [Fact]
    public void A_register_that_does_not_lie_on_its_desk()
    {
        var register = Placed("BSC_Unique_men_Register");
        register.Placement.Rotation = new(0, 0, register.Placement.Rotation.Z);
        Finds("does not lie on the desk of");
    }

    /// <summary>Only what a place of an earlier version held needs a marker.</summary>
    [Theory]
    [InlineData("Rock", true), InlineData("Blade", false)]
    public void A_piece_whose_place_moved_brings_an_older_save_along(string item, bool follows)
    {
        var piece = main.EnumerateMajorRecords<PlacedObject>().Single(r => r.Base.FormKey == main.Activators.Single(a => a.EditorID == "BSC_Unique_" + item).FormKey);
        Assert.Equal(follows, piece.VirtualMachineAdapter?.Scripts.Any(s => s.Name == "BSC_Fixture") == true);
        // Its cast is frozen by its script: the save keeps that one too.
        var cast = main.EnumerateMajorRecords<PlacedObject>().Single(r => r.EnableParent?.Reference.FormKey == piece.FormKey);
        Assert.Equal(piece.LinkedReferences.Select(l => l.Reference.FormKey), cast.LinkedReferences.Select(l => l.Reference.FormKey));
        if (!follows) return;
        var spot = main.EnumerateMajorRecords<PlacedObject>().Single(r => r.FormKey == piece.LinkedReferences.Single().Reference.FormKey);
        Assert.Equal((piece.Placement.Position, piece.Placement.Rotation), (spot.Placement.Position, spot.Placement.Rotation));
    }

    [Fact]
    public void An_item_that_the_general_register_does_not_know()
    {
        Assert.Equal([MiniUniques.Sword, MiniUniques.MagicSword, MiniUniques.Rock, MiniUniques.Duck], List("BSC_UniqueEveryRecord").Items.Select(i => i.FormKey));
        List("BSC_UniqueEveryRecord").Items.RemoveAt(1);
        Finds($"BSC_ArmoryRegisterRef does not know {MiniUniques.MagicSword}");
    }

    [Fact]
    public void An_item_that_the_general_register_would_look_for_in_vain()
    {
        List("BSC_UniqueEveryRecord").Items.Add(MiniCastle.Gravel.ToLink<ISkyrimMajorRecordGetter>());
        Finds($"BSC_ArmoryRegisterRef looks for {MiniCastle.Gravel}, which has no place");
    }

    [Fact]
    public void An_item_that_both_rooms_would_take()
    {
        themed.Castle.Items.Items[0] = MiniUniques.Rock.ToLink<ISkyrimMajorRecordGetter>();
        Finds($"{MiniUniques.Rock} has a place in the Deep Armory and in");
    }

    [Fact]
    public void A_record_that_the_scripts_would_not_find()
    {
        List("BSC_UniqueQuestItems").EditorID = "BSC_Else";
        Finds("BSC_UniqueQuestItems is not where BSC_QuestItems looks for it");
    }

    [Fact]
    public void An_item_of_a_quest_that_nothing_guards()
    {
        List("BSC_UniqueQuestItems").Items.Clear();
        Finds("the register would take it");
    }

    [Fact]
    public void A_guard_without_its_quest()
    {
        List("BSC_UniqueQuestItems").Items.RemoveAt(0);
        Finds("no quest comes before it");
    }

    [Fact]
    public void A_sample_of_the_glass_that_can_be_hidden()
    {
        Placed("BSC_UniqueGlassRef").MajorRecordFlagsRaw |= 0x800;
        Finds("BSC_UniqueGlassRef can be hidden");
    }
}

/// <summary>Three items of the small game in a room of the small castle: a blade of two versions, a stone that a quest marks, a duck that does not count, and a choice between two of them.</summary>
static class MiniUniques
{
    public static readonly FormKey Sword = FormKey.Factory("000801:Skyrim.esm"), MagicSword = FormKey.Factory("000802:Skyrim.esm"), Rock = FormKey.Factory("000804:Skyrim.esm"), Duck = FormKey.Factory("000813:Skyrim.esm");

    static readonly StandModels Models = MiniModels.Of(("sword.nif", [.. Solid.Box(new(-5, -40, -2), new(5, 40, 2))], null), ("rock.nif", [.. Solid.Box(new(-6, -6, 0), new(6, 6, 9))], null),
        ("duck.nif", [.. Solid.Box(new(-8, -4, 0), new(8, 4, 12))], null));

    /// <summary>The register of a whole room.</summary>
    public static MasterRegister Register { get; } = new(new("register:lectern", Lectern.Model.ToString(), [200, 200, 0]), new("register:book", null, [200, 200, 99]));

    /// <summary>What the Collection Hall has, made by hand in the real plugin.</summary>
    public static void AddMessages(MiniCastle castle)
    {
        uint id = 0x001100;
        foreach (string name in new[] { "Stored", "Nothing", "Returned", "NotOwned", "NotCarried" })
            castle.Main.Messages.Add(new Message(new(castle.Main.ModKey, id++), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Collection" + name, Description = name });
        castle.Main.Activators.Add(new Activator(new(castle.Main.ModKey, id), SkyrimRelease.SkyrimSE) { EditorID = "BSC_CollectionRegister", Model = new() { File = "register.nif" } });
    }

    public static void Write(MiniCastle castle, bool enabled = true, int walls = 1)
    {
        AddMessages(castle);
        var look = new Uniques.Look("+Z", "-Y");
        var catalogue = new Uniques.Catalogue(enabled, [new("men", "Men")], new() { ["sword"] = new(look, new("+X", "+Z"), ["wall"]), ["other"] = new(null, new("+Y", "+Z"), ["case"]) }, new(),
        [
            new("blade", "Blade", ["000801:Skyrim.esm", "000802:Skyrim.esm"], "000802:Skyrim.esm", "sword", "men", "men", 2, Pair: "either", Theme: "war"),
            new("rock", "Rock", ["000804:Skyrim.esm"], "000804:Skyrim.esm", "other", "men", "men", 3, Pair: "either", QuestItem: true, Theme: "war"),
            new("duck", "Duck", ["000813:Skyrim.esm"], "000813:Skyrim.esm", "other", "men", "men", 3, Optional: true, Theme: "war"),
        ], Themes: [new("war", "The War")]).Checked();
        var room = new DeepArmoryWriter.Shaft(null, [], [], [], [], [], [], [], [], Glass: [0, 0, -300],
            Bays: [.. Enumerable.Range(0, walls).Select(i => new DeepArmoryWriter.Bay($"w{i}", "wall", "war", [300 * i, 500, 0], [200, 24, 200])), new("t", "case", "war", [0, 900, 80], [100, 40, 40], Moved: 2)],
            Desks: [new("war", [400, 400, 0])], Coffers: [new("men", [500, 400, 0], Moved: 2)], Register: Register);
        new UniqueWriter(castle.Builder, castle.Hall, MiniCastle.Here, catalogue, Models, item => item == Rock ? [MiniCastle.RockQuest] : null, HintsOf(catalogue)).Write(room);
    }

    public static Hints.Book HintsOf(Uniques.Catalogue catalogue) => new(Hints.Uniques, catalogue.Items.ToDictionary(i => i.Key, i => new Hints.Hint($"{i.Name}: under the bridge.", "the bridge")));
}
