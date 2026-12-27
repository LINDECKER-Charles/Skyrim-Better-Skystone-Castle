using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>Each test breaks one thing of the baths and expects the audit to report it.</summary>
public class BathTests
{
    readonly MiniThemeAudit themed = new();
    MiniCastle Castle => themed.Castle;
    MiniBath Bath => Castle.Bath;

    public BathTests() => Bath.Drain(Castle.Builder, Castle.Hall, Castle.Patch);

    [Fact]
    public void A_pool_drained_with_its_triggers() => Assert.Empty(themed.Problems());

    [Fact]
    public void A_trigger_left_in_a_drained_pool()
    {
        InMain(Bath.DryTrigger.FormKey).EnableParent = null;
        AssertReported("undresses people at");
    }

    [Fact]
    public void A_trigger_of_another_mod_left_in_a_drained_pool()
    {
        InPatch(Bath.OtherTrigger.FormKey).EnableParent = null;
        AssertReported("undresses people at");
    }

    [Fact]
    public void A_trigger_that_the_patch_forgets()
    {
        foreach (var cell in Castle.Patch.EnumerateMajorRecords<Cell>()) cell.Temporary.RemoveAll(r => r.FormKey == Bath.OtherTrigger.FormKey);
        AssertReported("undresses people at");
    }

    [Fact]
    public void A_bath_drained_without_its_trigger()
    {
        Castle.Builder.Borrow(Bath.Pool.FormKey, Bath.Gone);
        AssertReported("undresses people at");
    }

    [Fact]
    public void Water_that_a_purchase_can_hide()
    {
        Castle.Builder.Borrow(Bath.Pool.FormKey, Castle.SectionMarker.FormKey);
        AssertReported("undresses people at");
    }

    /// Off in a new game only: the purchase shows it.
    [Fact]
    public void A_dry_trigger_that_a_purchase_shows()
    {
        InMain(Bath.DryTrigger.FormKey).EnableParent = PluginBuilder.Follow(Castle.SectionMarker.FormKey);
        AssertReported("undresses people at");
    }

    [Fact]
    public void A_dry_trigger_shown_by_what_never_shows()
    {
        InMain(Bath.DryTrigger.FormKey).EnableParent = PluginBuilder.Follow(Bath.Gone, opposite: true);
        AssertReported("undresses people at");
    }

    [Fact]
    public void A_pool_beside_the_trigger()
    {
        Bath.Pool.Placement.Position += new Noggog.P3Float(500, 0, 0);
        AssertReported("undresses people at");
    }

    [Fact]
    public void Water_that_hides_with_its_trigger()
    {
        Castle.Builder.Borrow(Bath.Pool.FormKey, Castle.SectionMarker.FormKey);
        Castle.Builder.Borrow(Bath.Trigger.FormKey, Castle.SectionMarker.FormKey);
        Assert.DoesNotContain(themed.Problems(), p => p.Contains("undresses people at"));
    }

    [Fact]
    public void A_bather_that_scripts_would_not_find()
    {
        var script = Bath.Quest.VirtualMachineAdapter.Scripts.Single();
        Bath.Quest.VirtualMachineAdapter.Scripts.Remove(script);
        Castle.Works.VirtualMachineAdapter.Scripts.Add(script);
        AssertReported("is not where BSC_Bather looks for it");
    }

    [Fact]
    public void A_castle_without_a_bather()
    {
        Castle.Main.Quests.Remove(Bath.Quest.FormKey);
        AssertReported("0 quests with BSC_Bather");
    }

    [Fact]
    public void A_switch_off_from_the_start()
    {
        ((GlobalShort)Switch).Data = 0;
        AssertReported("does not start at 1");
    }

    [Fact]
    public void Someone_else_than_the_player()
    {
        Bath.Quest.Aliases.Single().ForcedReference.SetTo(Castle.Guard);
        AssertReported("is not the player with BSC_BathPeople");
    }

    [Fact]
    public void A_drained_pool_among_the_baths()
    {
        Bath.Pools.Items.Add(Bath.DryPool.FormKey.ToLink<ISkyrimMajorRecordGetter>());
        AssertReported("is gone: people would stay undressed beside it");
    }

    [Fact]
    public void Something_else_than_water_among_the_baths()
    {
        Bath.Pools.Items.Add(Bath.Trigger.FormKey.ToLink<ISkyrimMajorRecordGetter>());
        AssertReported("is not the water of a bath");
    }

    [Fact]
    public void Water_that_scripts_would_not_find()
    {
        Bath.Pool.MajorRecordFlagsRaw = 0;
        AssertReported("is not persistent: scripts would not find it");
    }

    [Fact]
    public void A_bath_outside()
    {
        Bath.AddOutside(located: true);
        Assert.Empty(themed.Problems());
    }

    [Fact]
    public void A_bath_outside_the_castle()
    {
        Bath.AddOutside(located: false);
        AssertReported("is out of the location where BSC_BathPeople frees people");
    }

    /// The location of the rooms does not hold the one of the grounds.
    [Fact]
    public void People_freed_in_the_rooms_only()
    {
        Bath.AddOutside(located: true);
        Bath.Quest.VirtualMachineAdapter.Aliases.Single().Scripts.Single().Properties.OfType<ScriptObjectProperty>().Single(p => p.Name == "Castle")
            .Object.SetTo(Bath.Rooms);
        AssertReported("is out of the location where BSC_BathPeople frees people");
    }

    [Fact]
    public void A_bath_that_nobody_watches()
    {
        Bath.Watch.VirtualMachineAdapter = null;
        AssertReported("no box of ours over");
    }

    [Fact]
    public void A_watch_beside_the_bath()
    {
        Bath.Watch.Placement.Position += new Noggog.P3Float(500, 0, 0);
        AssertReported("no box of ours over");
    }

    [Fact]
    public void A_watch_that_a_switch_of_the_castle_stops()
    {
        Bath.Watch.EnableParent = PluginBuilder.Follow(Castle.DoorToCellar.FormKey);
        AssertReported("no box of ours over");
    }

    [Fact]
    public void A_bath_without_a_switch()
    {
        Castle.Main.Globals.Remove(Switch.FormKey);
        AssertReported("the global BSC_BathUndress is missing");
    }

    [Fact]
    public void A_switch_that_scripts_would_not_find()
    {
        Castle.Main.Globals.Remove(Switch.FormKey);
        Castle.Builder.Global("elsewhere", "BSC_BathUndress", 1);
        Assert.Contains(themed.Problems(), p => p.Contains("BSC_BathUndress") && p.Contains("is not where BSC_Bather looks for it"));
    }

    [Fact]
    public void A_bather_without_water()
    {
        Bath.Box.VirtualMachineAdapter = null;
        AssertReported("no BSC_BathWater: nothing undresses the player");
    }

    [Fact]
    public void A_bather_that_looks_in_another_room()
    {
        MiniCastle.Give(Bath.Quest, "BathCell", Castle.Keep.FormKey);
        AssertReported("but BSC_Bather looks for the player in");
    }

    [Fact]
    public void Water_without_a_box()
    {
        Bath.Box.Primitive = null;
        AssertReported("has no box to walk into");
    }

    [Fact]
    public void A_bath_that_a_switch_of_the_castle_stops()
    {
        Bath.Box.EnableParent = PluginBuilder.Follow(Castle.DoorToCellar.FormKey);
        AssertReported("the bath would stop with it");
    }

    [Fact]
    public void Water_higher_than_the_bather_believes()
    {
        Bath.Box.Placement.Position += new Noggog.P3Float(0, 0, 20);
        AssertReported("where BSC_Bather believes the water to be");
    }

    [Fact]
    public void A_brim_under_the_water()
    {
        Bath.Quest.VirtualMachineAdapter.Scripts.Single().Properties.OfType<ScriptFloatProperty>().Single(p => p.Name == "Brim").Data = -1000;
        AssertReported("would be dressed again in the water");
    }

    [Fact]
    public void A_second_bath_that_undresses_people_itself()
    {
        Bath.AddSecond(Castle.Builder);
        Assert.Empty(themed.Problems());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Two_triggers_over_the_second_bath(bool castles)
    {
        Bath.AddSecond(Castle.Builder);
        Bath.AddTriggerOverSecond(castles);
        AssertReported("both undress people in");
    }

    [Fact]
    public void A_second_bath_drained_under_its_box()
    {
        Bath.AddSecond(Castle.Builder);
        Bath.SecondPool.EnableParent = PluginBuilder.Follow(Bath.Gone);
        AssertReported("undresses people at");
    }

    [Fact]
    public void A_second_bath_higher_than_its_mark()
    {
        Bath.AddSecond(Castle.Builder);
        Bath.Surface.Placement.Position -= new Noggog.P3Float(0, 0, 20);
        AssertReported("where BSC_Bather believes the water to be");
    }

    /// The bather would look for the player in the first bath only.
    [Fact]
    public void A_second_bath_without_its_mark()
    {
        Bath.AddSecond(Castle.Builder);
        foreach (var cell in Castle.Main.EnumerateMajorRecords<Cell>()) cell.Persistent.RemoveAll(r => r.FormKey == Bath.Surface.FormKey);
        AssertReported("but BSC_Bather looks for the player in");
    }

    /// A save would have its racks elsewhere than a new game.
    [Fact]
    public void Racks_taken_elsewhere_than_where_they_stand()
    {
        var plugin = Castle.Builder;
        var here = new Noggog.P3Float(300, 300, 0);
        var pieces = Enumerable.Range(0, 3).Select(i => plugin.Place(Castle.Hall, $"rack:{i}", PluginBuilder.Heading, here, default, persistent: true)).ToList();
        plugin.PlaceHidden(Castle.Hall, default, plugin.Fixed("pool:racks", BathWriter.RacksId), "BSC_PoolRacks").VirtualMachineAdapter =
            Scripts.Attach("BSC_PoolRacks", Scripts.Of("Supports", [pieces[0].FormKey]), Scripts.Of("Racks", [pieces[1].FormKey]), Scripts.Of("Spots", [pieces[2].FormKey]), Scripts.Of("Bath", pieces[2].FormKey));
        Assert.DoesNotContain(themed.Problems(), p => p.Contains("where the script takes it"));
        pieces[1].Placement.Position += new Noggog.P3Float(0, 5, 0);
        Assert.Single(themed.Problems(), p => p.Contains("where the script takes it"));
    }

    /// What BSC_BathPeople and BSC_Bather look up in Diziet's mod, which the castle does without everywhere else in these tests.
    [Fact]
    public void Records_of_the_other_mod_that_are_not_what_scripts_believe()
    {
        var other = new SkyrimMod(ModKey.FromFileName("dz_undress_common.esp"), SkyrimRelease.SkyrimSE);
        other.Spells.Add(new Spell(new FormKey(other.ModKey, 0x000801), SkyrimRelease.SkyrimSE));
        other.Spells.Add(new Spell(new FormKey(other.ModKey, 0x000800), SkyrimRelease.SkyrimSE));
        var set = new PluginSet([.. Castle.Plugins.Take(2), other], Castle.Plugins.Skip(2).ToList(), new ScriptSources(Repository.Scripts));
        var problems = Audit.Run(set, MiniCastle.Sorted).Problems.Where(p => p.Contains(":dz_undress_common.esp")).ToList();
        Assert.Equal(4, problems.Count);
        Assert.Contains(problems, p => p.StartsWith("BSC_BathPeople looks up 000800:dz_undress_common.esp as MagicEffect, but it is "));
        Assert.Contains("BSC_Bather looks up 000819:dz_undress_common.esp, which does not exist", problems);
    }

    [Fact]
    public void A_patch_that_changes_the_room()
    {
        Castle.Patch.EnumerateMajorRecords<Cell>().Single(c => c.EditorID == "Baths").WaterHeight = 12;
        AssertReported("the patch would change the room");
    }

    Global Switch => Castle.Main.Globals.Single(g => g.EditorID == "BSC_BathUndress");

    PlacedObject InMain(FormKey key) => Castle.Main.EnumerateMajorRecords<PlacedObject>().Single(r => r.FormKey == key);

    PlacedObject InPatch(FormKey key) => Castle.Patch.EnumerateMajorRecords<PlacedObject>().Single(r => r.FormKey == key);

    void AssertReported(string part) => Assert.Contains(themed.Problems(), p => p.Contains(part));
}
