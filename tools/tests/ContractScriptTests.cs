namespace CastleTests;

/// <summary>The pages of the boards and the castle accounts, played on the text of the real scripts: who can be hired has a page, who is hired is in the accounts.</summary>
public class ContractScriptTests
{
    [Fact]
    public void A_page_goes_with_the_hiring_and_comes_back_with_the_end_of_the_contract()
    {
        var game = new ContractGame();
        var guard = game.Guard;
        Assert.True(guard.HasPage);
        guard.ReadPage(accept: true);
        Assert.True(guard.IsHired && guard.Around);
        Assert.False(guard.HasPage);

        game.OpenAccounts(0, 1, ContractGame.EndContract, 0);
        Assert.False(guard.IsHired || guard.Around);
        Assert.True(guard.HasPage);
        Assert.Equal([guard], game.Forgotten);
    }

    [Theory, InlineData(false, 5000), InlineData(true, 0)]
    public void Someone_who_is_not_hired_in_the_end_keeps_their_page(bool accept, int gold)
    {
        var game = new ContractGame { Gold = gold };
        game.Guard.ReadPage(accept);
        Assert.True(game.Guard.HasPage);
        Assert.False(game.Guard.IsHired);
        Assert.Equal(gold, game.Gold);
    }

    /// <summary>A save made before: they are hired, and the marker of their page is where the plugin leaves it.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void People_already_hired_lose_their_page_at_the_next_load(bool withThePlayer)
    {
        var game = new ContractGame();
        (game.Guard.IsHired, game.Guard.Around, game.Guard.Teammate) = (true, true, withThePlayer);
        Assert.False(game.Guard.IsUpToDate);
        game.Load();
        Assert.False(game.Guard.HasPage);
        Assert.True(game.Guard.IsUpToDate && game.Guard.Around);
        Assert.Equal(5000, game.Gold);
        Assert.True(game.Cook.HasPage);
    }

    /// <summary>The section where they work is taken back: they are away, but paid for. Nobody offers them for hire a second time.</summary>
    [Fact]
    public void Someone_whose_section_is_closed_is_still_hired()
    {
        var game = new ContractGame();
        game.Guard.ReadPage(accept: true);
        game.HasSection = false;
        game.Load();
        Assert.False(game.Guard.Around);
        Assert.False(game.Guard.HasPage);
        game.HasSection = true;
        game.Load();
        Assert.True(game.Guard.Around);
    }

    [Fact]
    public void Death_ends_the_contract_when_the_accounts_come_in_sight()
    {
        var game = new ContractGame();
        game.Guard.ReadPage(accept: true);
        game.Cook.ReadPage(accept: true);
        game.Guard.Dead = true;
        Assert.False(game.Guard.IsUpToDate);
        game.EnterHall();
        Assert.False(game.Guard.IsHired);
        Assert.True(game.Guard.HasPage && game.Guard.IsUpToDate);
        Assert.True(game.Guard.Around); // the body stays, with what it carries
        Assert.True(game.Cook.IsHired && !game.Cook.HasPage);
    }

    [Fact]
    public void Death_ends_the_contract_at_a_load_too()
    {
        var game = new ContractGame();
        game.Guard.ReadPage(accept: true);
        game.Guard.Dead = true;
        game.Load();
        Assert.True(game.Guard.HasPage && !game.Guard.IsHired);
    }

    /// <summary>Paid for once more: alive, at work, and nothing of what was left on them is lost.</summary>
    [Fact]
    public void Someone_who_died_can_be_hired_again()
    {
        var game = new ContractGame();
        game.Guard.ReadPage(accept: true);
        game.Guard.Dead = true;
        game.Guard.Bag.Add("sword of the player");
        game.EnterHall();
        game.Guard.ReadPage(accept: true);
        Assert.True(game.Guard.IsHired && game.Guard.Around && !game.Guard.Dead && !game.Guard.HasPage);
        Assert.Equal("post", game.Guard.Place);
        Assert.Equal(["sword of the player"], game.Gifts);
        Assert.Equal(5000 - 2 * ContractGame.Price, game.Gold);
    }

    [Fact]
    public void The_dead_do_not_come_back_for_whoever_cannot_pay()
    {
        var game = new ContractGame { Gold = 0 };
        (game.Guard.Dead, game.Guard.Around) = (true, true);
        game.Guard.Bag.Add("sword of the player");
        game.Guard.ReadPage(accept: true);
        Assert.True(game.Guard.Dead && game.Guard.HasPage);
        Assert.Single(game.Guard.Bag);
        Assert.Empty(game.Gifts);
    }

    // ---- The castle accounts

    [Fact]
    public void The_accounts_call_the_one_who_was_chosen()
    {
        var game = new ContractGame();
        game.Guard.ReadPage(accept: true);
        game.Cook.ReadPage(accept: true);
        game.OpenAccounts(0, 0, ContractGame.SendFor);
        Assert.Equal("meeting", game.Cook.Place);
        Assert.Equal("post", game.Guard.Place);
        Assert.Equal(["Trades", "Guards", "Menu of Cook"], game.Asked);
    }

    [Fact]
    public void Someone_who_follows_the_player_is_not_dismissed()
    {
        var game = new ContractGame();
        game.Guard.ReadPage(accept: true);
        game.Guard.Teammate = true;
        game.OpenAccounts(0, 1, ContractGame.EndContract);
        Assert.True(game.Guard.IsHired && !game.Guard.HasPage);
        Assert.Equal("Following", game.Asked[^1]);
    }

    [Theory, InlineData(new[] { 4 }, 1), InlineData(new[] { 0, 2 }, 2), InlineData(new[] { 0, 1, 2 }, 3), InlineData(new[] { 0, 1, ContractGame.EndContract, 1 }, 4)]
    public void Leaving_the_accounts_changes_nothing(int[] answers, int menus)
    {
        var game = new ContractGame();
        game.Guard.ReadPage(accept: true);
        game.OpenAccounts(answers);
        Assert.Equal(menus, game.Asked.Count);
        Assert.True(game.Guard.IsHired && !game.Guard.HasPage);
        Assert.Equal("post", game.Guard.Place);
    }
}
