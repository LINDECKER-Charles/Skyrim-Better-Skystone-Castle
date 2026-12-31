using System.Text.RegularExpressions;

namespace CastleTests;

/// <summary>What the sorting cart stores stays the player's: a container owns what it drops, and gear it owned was stolen once in a bin (1.0.1).</summary>
public class SortChestScriptTests
{
    static string Source(string script) => Regex.Replace(File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n"), ";[^\n]*", "");

    static string Body(string source, string function)
    {
        var match = Regex.Match(source, $@"^Function {function}\(.*?^EndFunction$", RegexOptions.Multiline | RegexOptions.Singleline);
        Assert.True(match.Success, $"{function} not found");
        return match.Value;
    }

    /// <summary>In every script: a piece is given back to nobody between the moment it is dropped and the moment it goes into a container.</summary>
    [Fact]
    public void No_dropped_piece_is_stored_with_the_owner_that_dropped_it()
    {
        var drops = Directory.GetFiles(Repository.Scripts, "*.psc")
            .SelectMany(f => Regex.Matches(Source(Path.GetFileNameWithoutExtension(f)), @"(\w+) = \w+\.DropObject\([^\n]*\n(.*?)\n\s*\w+\.AddItem\(\1\b", RegexOptions.Singleline)
                .Select(m => (Script: Path.GetFileNameWithoutExtension(f), Piece: m.Groups[1].Value, Between: m.Groups[2].Value)))
            .ToList();
        Assert.NotEmpty(drops);
        Assert.All(drops, d => Assert.Matches($@"\bDisown\({d.Piece}\)", d.Between));
        // Nothing else drops: a new DropObject is a new place to check.
        var all = Directory.GetFiles(Repository.Scripts, "*.psc").Sum(f => Regex.Matches(Source(Path.GetFileNameWithoutExtension(f)), @"\.DropObject\(").Count);
        Assert.Equal(drops.Count, all);
    }

    /// <summary>Only the owner a container gave is taken away: what belongs to a person or a faction stays stolen, the cart launders nothing.</summary>
    [Fact]
    public void A_piece_that_somebody_owns_keeps_its_owner()
    {
        string disown = Body(Source("BSC_SortChest"), "Disown");
        Assert.Matches(new Regex(@"If !akPiece\.GetActorOwner\(\) && !akPiece\.GetFactionOwner\(\)\n\s*akPiece\.SetActorOwner\(None\)\n\s*EndIf"), disown);
        Assert.Single(Regex.Matches(disown, @"SetActorOwner|SetFactionOwner"));
    }

    /// <summary>The gear marked up to 1.0.1 is cleaned in its bins once, the first time the cart is there, and no activation sorts at the same time.</summary>
    [Fact]
    public void The_bins_are_cleaned_once_with_the_cart_closed()
    {
        string source = Source("BSC_SortChest");
        string load = Regex.Match(source, @"^Event OnLoad\(\).*?^EndEvent$", RegexOptions.Multiline | RegexOptions.Singleline).Value;
        Assert.Matches(new Regex(@"If !Cleaned\n\s*GoToState\(""Sorting""\)\n\s*BlockActivation\(True\)\n\s*CleanBins\(\)\n\s*BlockActivation\(False\)\n\s*GoToState\(""Ready""\)\n\s*EndIf"), load);
        string clean = Body(source, "CleanBins");
        Assert.Matches(new Regex(@"Cleaned = True\nEndFunction$"), clean);
        // Every bin that can receive gear, each once: the rules of armor and weapons, and the bin of the rest.
        Assert.Contains("RuleTypes[Index] == TypeArmor || RuleTypes[Index] == TypeWeapon", clean);
        Assert.Contains("CleanBin(OtherBin)", clean);
        // A piece goes back to the bin it was in, plain or enchanted.
        Assert.Contains("Hand(Item, Count, Self, akBin, akBin)", Body(source, "CleanBin"));
    }

    /// <summary>No transfer of the mod asks the game to forget who owns what it moves: a stolen item never comes out clean for free. The fence, who is paid for it, does not either: in a save of
    /// 2026-12-31 the game had kept every owner all the same.</summary>
    [Fact]
    public void Every_transfer_keeps_the_owner()
    {
        var calls = Directory.GetFiles(Repository.Scripts, "*.psc")
            .SelectMany(f => Regex.Matches(Source(Path.GetFileNameWithoutExtension(f)), @"RemoveAllItems\(([^\n]*)\)[ \t]*$", RegexOptions.Multiline).Select(m => (Script: Path.GetFileNameWithoutExtension(f), Arguments: m.Groups[1].Value)))
            .ToList();
        Assert.NotEmpty(calls);
        Assert.Equal(10, calls.Count);
        Assert.All(calls, c => Assert.Matches(@"^[^,]+, True(, (True|False))?$", c.Arguments));
    }
}
