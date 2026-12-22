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
        ((GlobalShort)Castle.Main.Globals.Single(g => g.EditorID == "BSC_BathUndress")).Data = 0;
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
    public void A_patch_that_changes_the_room()
    {
        Castle.Patch.EnumerateMajorRecords<Cell>().Single(c => c.EditorID == "Baths").WaterHeight = 12;
        AssertReported("the patch would change the room");
    }

    PlacedObject InMain(FormKey key) => Castle.Main.EnumerateMajorRecords<PlacedObject>().Single(r => r.FormKey == key);

    PlacedObject InPatch(FormKey key) => Castle.Patch.EnumerateMajorRecords<PlacedObject>().Single(r => r.FormKey == key);

    void AssertReported(string part) => Assert.Contains(themed.Problems(), p => p.Contains(part));
}
