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

    /// <summary>Every piece of an item there is, clean and stolen.</summary>
    static (int Clean, int Stolen) Told(Box box, string item) =>
        (box.Stacks.Where(s => s.Item == item && !s.Stolen).Sum(s => s.Count), box.Stacks.Where(s => s.Item == item && s.Stolen).Sum(s => s.Count));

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
        Assert.Equal("fire", Assert.Single(armory.Stacks).Carries);
        Assert.Equal(1, other.CountOf("ring"));
        Assert.Equal([1, 3], new[] { game.Player.CountOf("necklace"), game.Player.CountOf("bread") });
        var cleaned = Assert.Single(game.Told, t => t.Message == "Cleaned");
        // One stolen piece on the player; ingot and ore, the sword, the ring in the bins.
        Assert.Equal(new object[] { 1, 4, Price }, cleaned.Arguments);
    }

    /// <summary>His save of 2026-12-31: paid, and every soul gem of the bin still stolen.</summary>
    [Fact]
    public void Stolen_soul_gems_in_a_bin_come_out_clean()
    {
        var game = Hall();
        armory.With(Stolen("petty soul gem", 18, owner: null, faction: "Temple of Mara"), Stolen("common soul gem", 10, owner: "Silus Vesuius"));

        game.Talk();

        Assert.Equal(5000 - Price, game.Gold);
        Assert.Equal((18, 0), Told(armory, "petty soul gem"));
        Assert.Equal((10, 0), Told(armory, "common soul gem"));
        Assert.Empty(game.Hold.Stacks);
    }

    /// <summary>What was stolen from several people makes one heap for the player, and several for the game. In his save, one of two came out clean.</summary>
    [Fact]
    public void One_item_stolen_from_several_people_comes_out_clean_whole()
    {
        var game = Hall();
        armory.With(Stolen("dagger", 2), Stolen("dagger", owner: "Adrianne"), Bought("dagger", 3));
        smithy.With(Stolen("ingot", 7), Stolen("ingot", 5, owner: null, faction: "Whiterun"), Bought("ingot", 30));
        game.Player.With(Stolen("ring"), Stolen("ring", owner: "Adrianne"), Stolen("lockpick", 3), Stolen("lockpick", 80, owner: "Adrianne"), Bought("lockpick", 4));

        game.Talk();

        Assert.Equal((6, 0), Told(armory, "dagger"));
        Assert.Equal((42, 0), Told(smithy, "ingot"));
        Assert.Equal((2, 0), Told(game.Player, "ring"));
        Assert.Equal((87, 0), Told(game.Player, "lockpick"));
        Assert.Equal(85, Assert.Single(game.Told, t => t.Message == "Cleaned").Arguments[0]);
    }

    /// <summary>A soul in a gem the player filled, an enchantment or a temper is on the piece, not on its kind: only a heap of plain goods may be given again as new.</summary>
    [Fact]
    public void What_a_piece_carries_stays_with_it()
    {
        var game = Hall();
        armory.With(Stolen("petty soul gem", 4, carries: "a soul"), Stolen("dagger", 3, carries: "a temper"));
        game.Player.With(Stolen("petty soul gem", 60, carries: "a soul"));

        game.Talk();

        Assert.All(armory.Stacks.Concat(game.Player.Stacks), s => Assert.True(s.Carries != null && !s.Stolen, s.Item));
        Assert.Equal([4, 3, 60], new[] { armory.CountOf("petty soul gem"), armory.CountOf("dagger"), game.Player.CountOf("petty soul gem") });
    }

    [Fact]
    public void A_quest_item_in_a_bin_stays_there_as_it_is()
    {
        var game = Hall();
        var letter = Stolen("letter", quest: true);
        armory.With(letter, Stolen("coal", 4));

        game.Talk();

        Assert.Contains(letter, armory.Stacks);
        Assert.True(letter.Stolen);
        Assert.Equal((4, 0), Told(armory, "coal"));
        Assert.Empty(game.Hold.Stacks);
    }

    [Fact]
    public void What_waits_in_the_cart_is_cleaned_too()
    {
        var game = Hall();
        game.CartBox.With(Stolen("ring"), Stolen("coal", 9));

        game.Talk();

        Assert.Equal((1, 0), Told(game.CartBox, "ring"));
        Assert.Equal((9, 0), Told(game.CartBox, "coal"));
    }

    /// <summary>The game takes a stolen piece off the player as it moves it. What he bought stays on him all along.</summary>
    [Fact]
    public void He_wears_again_what_was_taken_off_him()
    {
        var game = Hall();
        foreach (var piece in new[] { Stolen("cuirass"), Stolen("ring"), Bought("necklace"), Stolen("sword"), Stolen("dagger") })
        {
            piece.Worn = true;
            game.Player.With(piece);
        }
        game.Player.With(Stolen("sword", owner: "Adrianne"));

        game.Talk();

        Assert.Equal(["cuirass", "dagger", "necklace", "ring", "sword"], game.Player.Stacks.Where(s => s.Worn).Select(s => s.Item).Order());
        Assert.DoesNotContain(game.Player.Stacks, s => s.Stolen);
        Assert.Equal(2, game.Player.CountOf("sword"));
    }

    /// <summary>His bins on 2026-12-31: 316 kinds, 2287 pieces, of which 27 of gear, 104 soul gems, and 108 that are alone of their kind.</summary>
    [Fact]
    public void Bins_as_full_as_his_take_less_than_a_minute()
    {
        var game = Hall();
        for (int i = 0; i < 23; i++) game.Types[$"gear {i}"] = 41;
        for (int i = 0; i < 13; i++) game.Types[$"gem {i}"] = 52;
        armory.With([.. Enumerable.Range(0, 23).Select(i => Stolen($"gear {i}", i < 4 ? 2 : 1)), .. Enumerable.Range(0, 13).Select(i => Stolen($"gem {i}", 8))]);
        other.With([.. Enumerable.Range(0, 108).Select(i => Stolen($"single {i}")), .. Enumerable.Range(0, 172).Select(i => Stolen($"heap {i}", 12))]);

        game.Talk();

        Assert.DoesNotContain(Everything(game, armory, other), s => s.Stolen);
        Assert.InRange(game.Frames / ScriptTime.FramesPerSecond, 20, 50);
    }

    [Fact]
    public void Empty_bins_and_nothing_stolen_cost_nothing()
    {
        var game = Hall();
        game.Player.With(Bought("bread"));

        game.Talk();

        Assert.Equal(5000, game.Gold);
        Assert.Equal(["Menu", "Working", "NothingStolen"], game.Messages);
        Assert.Equal(1, game.Player.CountOf("bread"));
    }

    /// <summary>The game says of no piece in a container whether it is stolen: what is in the bins all goes through his hands, and that is what is paid for.</summary>
    [Fact]
    public void Goods_in_the_bins_are_paid_for_even_when_none_was_stolen()
    {
        var game = Hall();
        smithy.With(Bought("ingot", 4));

        game.Talk();

        Assert.Equal(5000 - Price, game.Gold);
        Assert.Equal(4, smithy.CountOf("ingot"));
        Assert.Equal(new object[] { 0, 1, Price }, Assert.Single(game.Told, t => t.Message == "Cleaned").Arguments);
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
        Assert.Equal(0, armory.StolenTaken + game.Player.StolenTaken + armory.Emptied + smithy.Emptied + other.Emptied);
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
        smithy.With(Bought("ingot", 2));
        armory.With(Bought("sword"));

        game.Talk();

        Assert.Equal([1, 1, 1], new[] { smithy.Emptied, armory.Emptied, game.Player.StolenTaken });
        Assert.Equal(0, other.Emptied);
        Assert.Equal(0, game.Player.Emptied);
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

    /// <summary>As in the cart: a piece let go of goes to nobody before it goes back, or the hold would own it. One at a time: the game says that it adds one of a reference, and
    /// of two pieces let go of together one came back stolen in his save.</summary>
    [Fact]
    public void Every_piece_let_go_of_is_alone_and_goes_to_nobody_before_it_goes_back()
    {
        var drops = Regex.Matches(Text, @"(\w+) = \w+\.DropObject\(\w+, 1\)\n(.*?)\n\s*\w+\.AddItem\(\1, 1, True\)", RegexOptions.Singleline);
        Assert.Equal(Regex.Matches(Text, @"\.DropObject\(").Count, drops.Count);
        Assert.NotEmpty(drops);
        Assert.All(drops, d => Assert.Matches($@"\bDisown\({d.Groups[1].Value}\)", d.Groups[2].Value));
    }

    /// <summary>The new goods are there before the old ones go: a visit cut short between the two gives too much, never too little.</summary>
    [Fact]
    public void Goods_given_again_are_there_before_the_old_ones_go() =>
        Assert.Matches(@"akBack\.AddItem\(akItem, Count, True\)\n\s*Hold\.RemoveItem\(akItem, Count, True\)\n", Text);

    /// <summary>The player is never emptied, or all he wears would come off.</summary>
    [Fact]
    public void Only_a_bin_is_emptied_at_once()
    {
        var store = Regex.Match(Text, @"^Int Function CleanStore\(.*?^EndFunction", RegexOptions.Singleline | RegexOptions.Multiline).Value;
        Assert.Single(Regex.Matches(store, @"\.RemoveAllItems\("));
        Assert.Single(Regex.Matches(Text, @"\.RemoveAllItems\("));
    }

    [Fact]
    public void The_bins_he_reads_are_those_of_the_cart()
    {
        var properties = new ScriptSources(Repository.Scripts).PropertiesOf("BSC_SortChest");
        Assert.Equal("ObjectReference[]", properties["RuleBins"]);
        Assert.Equal("ObjectReference", properties["OtherBin"]);
    }
}
