using CastleAudit;

namespace CastleTests;

/// <summary>None written for an array: what the compiler accepts and the game refuses. The lines come from the log of a player, then from what the compiler makes of others.</summary>
public class NoneListTests
{
    static IReadOnlyList<NoneLists.Place> Find(string body, string other = "") => NoneLists.Find(new Dictionary<string, string>
    {
        ["Mine"] = "ScriptName Mine Extends Quest\r\n{None = here}\r\nInt[] Bought\r\nForm Last\r\nObjectReference[] Property Doors Auto\r\n" + body.Replace("|", "\r\n") + "\r\n",
        ["Tally"] = "ScriptName Tally Hidden\nFunction Join(Int[] akSums, Int aiPlace, Form[] akBefore) Global\nEndFunction\nFunction Say(String asText, Form akWhat) Global\nEndFunction\n" + other,
    });

    [Theory]
    [InlineData("Function A()|Bought = None ; a new version|EndFunction")]
    [InlineData("Function A()|If Bought|EndIf|Bought = None|EndFunction")]
    [InlineData("Function A()|Self.Doors = None|EndFunction")]
    [InlineData("Function A()|Form[] All = None|EndFunction")]
    [InlineData("Function A(Form[] akAll = None)|EndFunction")]
    [InlineData("Int[] Function A()|Return None|EndFunction")]
    [InlineData("Int[] Function A() Global|If True|Return (None)|EndIf|EndFunction")]
    [InlineData("Function A(Int[] akSums)|Tally.Join(akSums, 0, None)|EndFunction")]
    [InlineData("Function A(Int[] akSums)|Tally.Join(akSums, B(1, 2), None)|EndFunction")]
    [InlineData("Function A(Tally akTally, Int[] akSums)|akTally.Join(akSums, 0, none)|EndFunction")]
    [InlineData("Function A(Int[] akSums)|If akSums == None|EndIf|EndFunction")]
    [InlineData("Function A(Int[] akSums)|If None != akSums|EndIf|EndFunction")]
    [InlineData("Function A()|B(None as Form[])|EndFunction")]
    public void None_for_a_list_is_found(string body)
    {
        var place = Assert.Single(Find(body));
        Assert.Equal(("Mine", "A"), (place.Script, place.Function));
        Assert.Contains("None", place.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Function A()|Last = None|EndFunction")]
    [InlineData("Function A()|Form[] Bag = new Form[2]|Bag[0] = None|If Bag[1] == None|EndIf|EndFunction")]
    [InlineData("Form Function A()|Return None|EndFunction")]
    [InlineData("Int[] Function A()|Int[] Nothing|Return Nothing|EndFunction")]
    [InlineData("Function A()|Tally.Say(\"None, really\", None)|EndFunction")]
    [InlineData("Function A()|Form Bought = None|Bought = None|EndFunction")]
    [InlineData("Function A()|Tally.Say(\"Bought = None\", Last) ; Bought = None|EndFunction")]
    [InlineData("Function A(Int[] akSums)|If !akSums|EndIf|EndFunction")]
    public void None_for_something_else_is_not(string body) => Assert.Empty(Find(body));

    /// <summary>The same name in two scripts: the one that the call names is judged.</summary>
    [Fact]
    public void A_function_is_judged_in_its_own_script()
    {
        Assert.Empty(Find("Function Join(Int[] akSums, Int aiPlace, Form akBefore)|EndFunction|Function A(Int[] akSums)|Join(akSums, 0, None)|EndFunction"));
        Assert.Single(Find("Function Join(Int[] akSums, Int aiPlace, Form akBefore)|EndFunction|Function A(Int[] akSums)|Tally.Join(akSums, 0, None)|EndFunction"));
    }

    [Fact]
    public void The_line_is_the_one_of_the_file() => Assert.Equal(9, Assert.Single(Find("{A comment|of two lines}|Function A()|Bought = None|EndFunction")).Line);

    /// <summary>The two that remain belong to the Great Library, and the audit names them. No other may come.</summary>
    [Fact]
    public void Our_scripts_write_none() =>
        Assert.DoesNotContain(new ScriptSources(Repository.Scripts).NoneLists, p => p.Script != "BSC_Library" || p.Function is not ("KnownSections" or "KnownPapers"));
}
