using System.Text.RegularExpressions;
using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>The loading sign: its quest, what the audit says when it is broken, and the rules its script and its callers keep.</summary>
public sealed class ProgressTests
{
    readonly MiniCastle castle = new();

    static readonly ScriptSources Sources = new(Repository.Scripts);

    void Finds(string text) => Assert.Contains(castle.Problems(), p => p.Contains(text));

    static string Text(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n");

    /// <summary>Body of a function or an event, comments left out.</summary>
    static string Body(string script, string name) => Regex.Replace(
        Regex.Match(Text(script), $@"^[^;\n]*\b(?:Function|Event) {name}\([^\n]*\n(.*?)^End(?:Function|Event)", RegexOptions.Multiline | RegexOptions.Singleline).Groups[1].Value, ";[^\n]*", "");

    [Fact]
    public void A_sound_sign_has_no_problem()
    {
        Assert.Equal(ProgressWriter.QuestId, castle.Progress.FormKey.ID);
        Assert.DoesNotContain(castle.Problems(), p => p.Contains("BSC_Progress"));
    }

    [Fact]
    public void A_sign_that_is_missing()
    {
        castle.Main.Quests.Remove(castle.Progress.FormKey);
        Finds("0 quests carry BSC_Progress, not one");
    }

    [Fact]
    public void A_sign_where_its_script_does_not_look()
    {
        castle.Works.VirtualMachineAdapter.Scripts.Add(Scripts.Entry("BSC_Progress"));
        Finds("2 quests carry BSC_Progress, not one");
        Finds("is not where BSC_Progress looks for it");
    }

    [Fact]
    public void A_sign_that_does_not_start_with_the_game()
    {
        castle.Progress.Flags &= ~Quest.Flag.StartGameEnabled;
        Finds("does not start with the game");
    }

    /// <summary>Whatever a caller opens, it closes in the same function: the watch is for accidents only.</summary>
    [Fact]
    public void Every_sign_that_is_opened_is_closed_in_the_same_function()
    {
        int opened = 0;
        foreach (var file in Directory.GetFiles(Repository.Scripts, "*.psc").Where(f => Path.GetFileNameWithoutExtension(f) != "BSC_Progress"))
            foreach (Match body in Regex.Matches(File.ReadAllText(file).ReplaceLineEndings("\n"), @"^[^;\n]*\b(?:Function|Event) (\w+)\([^\n]*\n(.*?)^End(?:Function|Event)", RegexOptions.Multiline | RegexOptions.Singleline))
            {
                int begins = Regex.Matches(body.Groups[2].Value, @"\w\.Begin\(").Count;
                opened += begins;
                Assert.True(begins == Regex.Matches(body.Groups[2].Value, @"\w\.Finish\(\)").Count, $"{Path.GetFileName(file)}: {body.Groups[1].Value} opens and closes a different number of signs");
                if (begins > 0) Assert.False(Regex.IsMatch(body.Groups[2].Value[body.Groups[2].Value.IndexOf(".Begin(", StringComparison.Ordinal)..], @"^\s*Return\b", RegexOptions.Multiline), $"{Path.GetFileName(file)}: {body.Groups[1].Value} may return with its sign open");
            }
        Assert.True(opened > 0);
    }

    /// <summary>A save keeps the modifier: a loaded game takes off all three, before anything else has a chance to fail.</summary>
    [Fact]
    public void A_loaded_game_never_keeps_the_screen_black()
    {
        Assert.Contains("RemoveAll()", Body("BSC_Progress", "Loaded"));
        foreach (var modifier in new[] { "ToBlack", "Hold", "Back" }) Assert.Contains(modifier + "().Remove()", Body("BSC_Progress", "RemoveAll"));
        var loader = Body("BSC_WorksLoader", "OnPlayerLoadGame");
        Assert.InRange(loader.IndexOf("Sign.Loaded()", StringComparison.Ordinal), 0, loader.IndexOf("BSC_Works).Loaded()", StringComparison.Ordinal));
    }

    /// <summary>The black screen that stays is only put on after a check that the sign still owns the screen.</summary>
    [Fact]
    public void The_screen_only_stays_black_for_a_sign_that_still_stands() =>
        Assert.Matches(new Regex(@"Utility\.Wait\([^\n]*\n(?:\s*Silent = 0\n)?\s*If Mine == Turn && Dark == Black\n\s*ToBlack\(\)\.PopTo\(Hold\(\)\)"), Body("BSC_Progress", "Darken"));

    /// <summary>Instances that a save already holds start every new variable at 0, False or None, whatever the source says.</summary>
    [Theory]
    [InlineData("BSC_Progress", "")]
    [InlineData("BSC_Works", "")]
    [InlineData("BSC_CollectionVault", "ShowingMissing")]
    public void No_variable_relies_on_an_initial_value(string script, string old)
    {
        var given = Regex.Matches(Text(script), @"^(?!\s)\w+(?:\[\])? (\w+) *=", RegexOptions.Multiline).Select(m => m.Groups[1].Value).Where(v => v != old);
        Assert.Empty(given);
    }

    /// <summary>Their numbers are fixed: other writers give them, the menu and the works read them.</summary>
    [Fact]
    public void The_records_of_later_versions_are_looked_up_by_their_numbers() =>
        Assert.Equal([0x0F000Au, 0x0F000Bu], Sources.LookedUpBy("BSC_Additions").Order());
}
