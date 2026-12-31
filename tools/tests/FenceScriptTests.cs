using System.Text.RegularExpressions;
using CastleAudit;
using static CastleTests.FenceGame;

namespace CastleTests;

/// <summary>The fence of the sorting hall, played on the text of the real script: what he cleans, what he charges, and what he never loses.</summary>
public class FenceScriptTests
{
    readonly Box smithy = new("smithy"), armory = new("armory"), other = new("other");

    /// <summary>Two rules share the bin of the smithy; the bin of what no rule takes is one of the rule bins too in some saves.</summary>
    FenceGame Hall(Box otherBin = null) => new([smithy, smithy, null, armory], otherBin ?? other);

    static Stack Stolen(string item, int count = 1, string owner = "Belethor", string faction = null, string carries = null, bool quest = false) =>
        new(item, count) { Owner = owner, Faction = faction, Carries = carries, Quest = quest };

    static Stack Bought(string item, int count = 1) => new(item, count);

    static IEnumerable<Stack> Everything(FenceGame game, params Box[] boxes) => boxes.Append(game.Player).Append(game.Hold).SelectMany(b => b.Stacks);

    [Fact]
    public void Every_stolen_piece_comes_back_clean_to_where_it_was_for_the_price()
    {
        var game = Hall();
        var sword = Stolen("sword", carries: "fire");
        var ingots = Stolen("ingot", 12, owner: null, faction: "Whiterun");
        var ore = Bought("ore", 5);
        smithy.With(ingots, ore);
        armory.With(sword);
        other.With(Stolen("ring"));
        game.Player.With(Stolen("necklace"), Bought("bread", 3));

        game.Talk();

        Assert.Equal(5000 - Price, game.Gold);
        Assert.DoesNotContain(Everything(game, smithy, armory, other), s => s.Stolen);
        Assert.Empty(game.Hold.Stacks);
        Assert.Equal(12, smithy.CountOf("ingot"));
        Assert.Equal(5, smithy.CountOf("ore"));
        Assert.Contains(sword, armory.Stacks);
        Assert.Equal("fire", sword.Carries);
        Assert.Equal(1, other.CountOf("ring"));
        Assert.Equal([1, 3], new[] { game.Player.CountOf("necklace"), game.Player.CountOf("bread") });
        var cleaned = Assert.Single(game.Told, t => t.Message == "Cleaned");
        Assert.Equal(new object[] { 15, Price }, cleaned.Arguments);
    }

    [Fact]
    public void Nothing_stolen_costs_nothing()
    {
        var game = Hall();
        smithy.With(Bought("ingot", 4));
        game.Player.With(Bought("bread"));

        game.Talk();

        Assert.Equal(5000, game.Gold);
        Assert.Equal(["Menu", "Working", "NothingStolen"], game.Messages);
        Assert.Equal(4, smithy.CountOf("ingot"));
    }

    [Fact]
    public void A_player_who_cannot_pay_keeps_everything_as_it_was()
    {
        var game = Hall();
        game.Gold = Price - 1;
        var sword = Stolen("sword");
        armory.With(sword);
        game.Player.With(Stolen("necklace"));

        game.Talk();

        Assert.Equal(Price - 1, game.Gold);
        Assert.Equal(["Menu", "TooPoor"], game.Messages);
        Assert.Contains(sword, armory.Stacks);
        Assert.True(sword.Stolen);
        Assert.Equal(0, armory.StolenTaken + game.Player.StolenTaken);
    }

    [Fact]
    public void Leaving_moves_nothing()
    {
        var game = Hall();
        armory.With(Stolen("sword"));

        game.Talk(Leave);

        Assert.Equal(["Menu"], game.Messages);
        Assert.Equal(5000, game.Gold);
        Assert.True(Assert.Single(armory.Stacks).Stolen);
    }

    [Fact]
    public void He_waits_for_the_cart_to_end_its_sorting()
    {
        var game = Hall();
        game.Sorting = true;
        armory.With(Stolen("sword"));

        game.Talk();

        Assert.Equal(["Menu", "CartBusy"], game.Messages);
        Assert.True(Assert.Single(armory.Stacks).Stolen);
        Assert.Equal(5000, game.Gold);
    }

    /// <summary>A quest item stays as the game wants it. Alone, it is not worth the price.</summary>
    [Fact]
    public void What_he_will_not_touch_goes_back_stolen_and_alone_costs_nothing()
    {
        var game = Hall();
        var letter = Stolen("letter", quest: true);
        game.Player.With(letter);

        game.Talk();

        Assert.Contains(letter, game.Player.Stacks);
        Assert.True(letter.Stolen);
        Assert.Empty(game.Hold.Stacks);
        Assert.Equal(5000, game.Gold);
        var kept = Assert.Single(game.Told, t => t.Message == "Kept");
        Assert.Equal(new object[] { 1 }, kept.Arguments);
        Assert.DoesNotContain("NothingStolen", game.Messages);
    }

    [Fact]
    public void What_he_will_not_touch_does_not_stop_the_rest()
    {
        var game = Hall();
        game.Player.With(Stolen("letter", quest: true), Stolen("letter", 2));

        game.Talk();

        Assert.Equal(3, game.Player.CountOf("letter"));
        Assert.Equal(1, game.Player.Stacks.Count(s => s.Stolen));
        Assert.Equal(5000 - Price, game.Gold);
        Assert.Equal(["Menu", "Working", "Cleaned", "Kept"], game.Messages);
    }

    [Fact]
    public void Each_bin_is_looked_into_once()
    {
        var game = Hall(otherBin: smithy);

        game.Talk();

        Assert.Equal([1, 1, 1], new[] { smithy.StolenTaken, armory.StolenTaken, game.Player.StolenTaken });
        Assert.Equal(0, other.StolenTaken);
    }

    /// <summary>A game loaded in the middle of his work: the pieces in the hold go back, stolen, to where they came from, before anything else.</summary>
    [Fact]
    public void A_visit_cut_short_loses_nothing()
    {
        var game = Hall();
        var sword = Stolen("sword");
        game.Hold.With(sword);
        game.Fence["Source"] = armory;

        game.Talk(Leave);

        Assert.Contains(sword, armory.Stacks);
        Assert.True(sword.Stolen);
        Assert.Empty(game.Hold.Stacks);
        Assert.Null(game.Fence["Source"]);
    }

    [Fact]
    public void Nobody_else_opens_his_menu()
    {
        var game = Hall();
        game.Talk(Clean, new Box("guard"));
        Assert.Empty(game.Told);
        Assert.Equal("Ready", game.Fence.State);
    }

    [Fact]
    public void His_menu_opens_at_once()
    {
        var game = Hall();
        game.Talk(Leave);
        Assert.InRange(game.MenuFrames, 0, 3);
    }

    // ---- The rules of the sorting cart, which this script shares

    static readonly string Text = Regex.Replace(FenceGame.Source("BSC_Fence"), @";.*$", "", RegexOptions.Multiline);

    /// <summary>As in the cart: a piece let go of goes to nobody before it goes back, or the hold would own it.</summary>
    [Fact]
    public void Every_piece_let_go_of_goes_to_nobody_before_it_goes_back()
    {
        var drops = Regex.Matches(Text, @"(\w+) = \w+\.DropObject\([^\n]*\n(.*?)\n\s*\w+\.AddItem\(\1\b", RegexOptions.Singleline);
        Assert.Equal(Regex.Matches(Text, @"\.DropObject\(").Count, drops.Count);
        Assert.NotEmpty(drops);
        Assert.All(drops, d => Assert.Matches($@"\bPardon\({d.Groups[1].Value}\)[\s\S]*\bDisown\({d.Groups[1].Value}\)", d.Groups[2].Value));
    }

    /// <summary>Nothing goes back without its owner: the pieces return one stack at a time, never all at once.</summary>
    [Fact]
    public void It_never_empties_a_container_at_once() => Assert.DoesNotMatch(@"\bRemoveAllItems\(", Text);

    /// <summary>Once the cart has its own, both must do the same: their code, whatever each one's documentation says.</summary>
    [Fact]
    public void It_lets_go_of_a_piece_as_the_cart_does()
    {
        static string Body(string source) => Regex.Match(source, @"^Function Disown\(ObjectReference akPiece\)\n(?:\{.*?\}\n)?(.*?)^EndFunction", RegexOptions.Singleline | RegexOptions.Multiline) is { Success: true } m ? m.Groups[1].Value : null;
        var cart = Body(FenceGame.Source("BSC_SortChest"));
        Assert.NotNull(Body(FenceGame.Source("BSC_Fence")));
        if (cart != null) Assert.Equal(cart, Body(FenceGame.Source("BSC_Fence")));
    }

    [Fact]
    public void The_bins_he_reads_are_those_of_the_cart()
    {
        var properties = new ScriptSources(Repository.Scripts).PropertiesOf("BSC_SortChest");
        Assert.Equal("ObjectReference[]", properties["RuleBins"]);
        Assert.Equal("ObjectReference", properties["OtherBin"]);
    }
}
