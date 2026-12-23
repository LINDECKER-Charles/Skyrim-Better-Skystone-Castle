using CastleWorks;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>Each test breaks the switch of the developer's pages and expects the audit to report it.</summary>
public class ConfigMenuAuditTests
{
    readonly MiniCastle castle = new();

    GlobalShort Switch => (GlobalShort)castle.Main.Globals.Single(g => g.EditorID == "BSC_DevMenu");

    void Finds(string text) => Assert.Contains(castle.Problems(), p => p.Contains(text));

    [Fact]
    public void A_switch_that_is_off()
    {
        Assert.Equal(ConfigMenuWriter.SwitchId, Switch.FormKey.ID);
        Assert.DoesNotContain(castle.Problems(), p => p.Contains("BSC_DevMenu"));
    }

    [Fact]
    public void A_switch_that_was_left_on()
    {
        Switch.Data = 1;
        Finds("does not start at 0");
    }

    [Fact]
    public void A_switch_that_is_missing()
    {
        castle.Main.Globals.Remove(Switch.FormKey);
        Finds("the global BSC_DevMenu is missing");
    }

    [Fact]
    public void A_switch_that_scripts_would_not_find()
    {
        castle.Main.Globals.Remove(Switch.FormKey);
        castle.Builder.Global("elsewhere", "BSC_DevMenu");
        Finds("is not where BSC_Additions looks for it");
    }
}
