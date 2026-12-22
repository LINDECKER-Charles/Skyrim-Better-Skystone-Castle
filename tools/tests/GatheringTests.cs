using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>People that a global gathers: someone must set it, and the war council calls the company of the war table.</summary>
public class GatheringTests
{
    readonly MiniCastle castle = new();

    void Finds(string text) => Assert.Contains(castle.Problems(), p => p.Contains(text));

    void Remove(PlacedObject placed, string property) => placed.VirtualMachineAdapter.Scripts.Single().Properties.RemoveAll(p => p.Name == property);

    [Fact]
    public void A_gathering_that_nobody_calls()
    {
        Remove(castle.Council.Council, "Called");
        Finds("BSC_PackCouncil");
        Finds("which no script sets");
    }

    /// The castle sets its own globals: a package of the castle that we restrict keeps its conditions.
    [Fact]
    public void A_global_of_the_castle_is_not_ours_to_set()
    {
        var data = new GetGlobalValueConditionData { RunOnTypeIndex = -1 };
        data.Global.Link.SetTo(new FormKey(ModKey.FromFileName("SkystoneCastle.esp"), 0x000999));
        castle.Council.Gathering.Conditions.Add(new ConditionFloat { Data = data });
        Assert.DoesNotContain(castle.Problems(), p => p.Contains("which no script sets"));
    }

    /// The table service holds its global on the script of the quest itself, not on an alias.
    [Fact]
    public void A_global_that_a_quest_sets()
    {
        WaitForTheWaitress();
        Assert.DoesNotContain(castle.Problems(), p => p.Contains("which no script sets"));
    }

    [Fact]
    public void A_global_that_the_quest_no_longer_sets()
    {
        WaitForTheWaitress();
        castle.Household.TableService.VirtualMachineAdapter!.Scripts.Single().Properties.RemoveAll(p => p.Name == "Called");
        Finds("which no script sets");
    }

    void WaitForTheWaitress()
    {
        var called = castle.Household.TableService.VirtualMachineAdapter!.Scripts.Single().Properties.OfType<ScriptObjectProperty>().Single(p => p.Name == "Called");
        castle.Council.Gathering.Conditions.Add(PackageCondition.GlobalIs(called.Object.FormKey, 1));
    }

    [Fact]
    public void A_council_that_calls_fewer_adventurers()
    {
        MiniCastle.Property<ScriptObjectListProperty>(castle.Council.Council, "Company").Objects.Clear();
        Finds("does not call the adventurers of the war table");
    }

    [Fact]
    public void A_council_with_nowhere_to_arrive()
    {
        Remove(castle.Council.Council, "Arrival");
        Finds("does not say where the adventurers arrive");
    }

    [Fact]
    public void A_council_that_cannot_send_them_back()
    {
        castle.Main.Messages.Single(m => m.EditorID == "BSC_MenuCouncil").MenuButtons.RemoveAt(0);
        Finds("its menu does not have 2 buttons");
    }
}
