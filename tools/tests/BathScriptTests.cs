namespace CastleTests;

/// <summary>Runs the real scripts of the baths: who is undressed in the water, by whom, and that everyone gets their clothes back whatever way they leave.</summary>
public class BathScriptTests
{
    static readonly string[] Dressed = ["Boots", "Cuirass", "Gauntlets"];

    /// <summary>With or without the other mod, with its trigger or without: one spell undresses a guest, and only one.</summary>
    [Theory]
    [InlineData("Absent", 1, 0)]
    [InlineData("Off", 1, 0)]
    [InlineData("Live", 0, 1)]
    public void A_guest_in_the_bath_of_the_company_hall(string other, int byCastle, int byOther)
    {
        var game = new BathGame(Enum.Parse<BathGame.Other>(other));
        var guest = game.Someone("Guest");
        game.Take(guest, BathGame.Hall, BathGame.HallFloor);
        game.Wait(10);
        Assert.True(guest.IsDressed);
        game.Walk(guest, BathGame.HallPool);
        game.Wait(120);
        Assert.Equal((byCastle, byOther), (guest.ByCastle, guest.ByOther));
        Assert.False(guest.IsDressed);
        game.Walk(guest, BathGame.HallFloor);
        Assert.True(guest.IsDressed);
    }

    [Theory]
    [InlineData("Absent")]
    [InlineData("Off")]
    [InlineData("Live")]
    public void A_follower_taken_out_of_the_water_by_a_door(string other)
    {
        var game = new BathGame(Enum.Parse<BathGame.Other>(other));
        var follower = game.Someone("Follower");
        foreach (var who in new[] { game.Player, follower }) game.Take(who, BathGame.Hall, BathGame.HallPool);
        game.Wait(5);
        Assert.False(follower.IsDressed);
        foreach (var who in new[] { game.Player, follower }) game.Take(who, BathGame.Dining, 0);
        game.Wait(10);
        Assert.True(follower.IsDressed);
        Assert.Equal(Dressed, game.Worn);
    }

    /// <summary>They go on with their day while the player is elsewhere: whichever room he meets them in, they are dressed.</summary>
    [Theory]
    [InlineData(BathGame.Hall, BathGame.HallFloor)]
    [InlineData(BathGame.Dining, 0)]
    public void A_guest_who_left_the_bath_unseen(string next, double floor)
    {
        var game = new BathGame();
        var guest = game.Someone("Guest");
        game.Take(game.Player, BathGame.Hall, BathGame.HallFloor);
        game.Take(guest, BathGame.Hall, BathGame.HallPool);
        game.Take(game.Player, BathGame.Road, 5000);
        game.Wait(600);
        BathGame.Wander(guest, next, floor);
        game.Wait(600);
        game.Take(game.Player, next, floor);
        game.Wait(6);
        Assert.True(guest.IsDressed);
    }

    /// <summary>The trigger of the castle is still there: ours stays out of it, in a save where the new property is empty too.</summary>
    [Fact]
    public void A_guest_in_the_bath_of_the_dining_hall()
    {
        var game = new BathGame();
        var guest = game.Someone("Guest");
        game.Take(guest, BathGame.Dining, BathGame.DiningPool);
        Assert.Equal((1, false), (guest.ByCastle, guest.IsDressed));
        game.Walk(guest, BathGame.DiningFloor);
        Assert.True(guest.IsDressed);
    }

    [Fact]
    public void Nobody_undresses_in_a_fight()
    {
        var game = new BathGame();
        var guest = game.Someone("Guest");
        guest.Fights = true;
        game.Take(guest, BathGame.Hall, BathGame.HallPool);
        Assert.True(guest.IsDressed);
    }

    /// <summary>On foot, by a door, by the map: the player is dressed again, with the same pieces. The save knows one bath only.</summary>
    [Theory]
    [InlineData(BathGame.Hall, BathGame.HallPool, BathGame.Hall, BathGame.HallFloor)]
    [InlineData(BathGame.Hall, BathGame.HallPool, BathGame.Dining, 0)]
    [InlineData(BathGame.Hall, BathGame.HallPool, BathGame.Road, 5000)]
    [InlineData(BathGame.Dining, BathGame.DiningPool, BathGame.Dining, BathGame.DiningFloor)]
    [InlineData(BathGame.Dining, BathGame.DiningPool, BathGame.Hall, BathGame.HallFloor)]
    [InlineData(BathGame.Dining, BathGame.DiningPool, BathGame.Road, 5000)]
    public void The_player_in_a_bath(string cell, double water, string next, double floor)
    {
        var game = new BathGame();
        game.Take(game.Player, cell, water);
        game.Wait(3);
        Assert.Empty(game.Worn);
        Assert.Equal(1, game.Rests);
        game.Wait(60);
        Assert.Empty(game.Worn);
        if (next == cell) game.Walk(game.Player, floor);
        else game.Take(game.Player, next, floor);
        game.Wait(3);
        Assert.Equal(Dressed, game.Worn);
    }

    [Fact]
    public void The_player_from_one_bath_to_the_other()
    {
        var game = new BathGame();
        game.Take(game.Player, BathGame.Dining, BathGame.DiningPool);
        game.Wait(3);
        game.Take(game.Player, BathGame.Hall, BathGame.HallFloor);
        game.Wait(3);
        Assert.Equal(Dressed, game.Worn);
        game.Walk(game.Player, BathGame.HallPool);
        game.Wait(3);
        Assert.Empty(game.Worn);
    }

    /// <summary>A jump in the water is no way out: the brim is higher than the box.</summary>
    [Fact]
    public void The_player_at_the_edge()
    {
        var game = new BathGame();
        game.Take(game.Player, BathGame.Hall, BathGame.HallPool);
        game.Wait(3);
        game.Player.Z = -326;
        game.Wait(3);
        Assert.Empty(game.Worn);
        game.Walk(game.Player, BathGame.HallFloor);
        game.Wait(3);
        Assert.Equal(Dressed, game.Worn);
        game.Wait(60);
        Assert.Equal(Dressed, game.Worn);
    }

    [Fact]
    public void A_player_who_would_rather_keep_their_clothes()
    {
        var game = new BathGame { Wanted = false };
        game.Take(game.Player, BathGame.Hall, BathGame.HallPool);
        game.Wait(5);
        Assert.Equal(Dressed, game.Worn);
        game.Wanted = true;
        game.Wait(3);
        Assert.Empty(game.Worn);
        game.Wanted = false;
        game.Wait(3);
        Assert.Equal(Dressed, game.Worn);
    }
}
