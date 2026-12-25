namespace CastleTests;

/// <summary>The script dies at each of its calls in turn, as it closes the rooms and as it sweeps them: everything is still there, once, and the next visit ends the work.</summary>
public partial class HallRoomsSweepTests
{
    sealed class Cut : Exception;

    /// Takes a thing out of the world before it lays it down: one that dies in between loses it.
    const string TakesFirst = "Function Lay(ObjectReference akPiece)\n\takPiece.Disable()\n\takPiece.MoveTo(Chest)\n\takPiece.Enable()\n\tLaid += 1\nEndFunction\n\n";

    static readonly string[] Behind = ["arrows", "bow", "follower", "gold", "sword"], Elsewhere = ["axe", "guest", "mannequin", "scenery"];

    /// Everything open, with things and people in rooms and in a passage that are about to close, and others that no wall hides.
    static Game Furnished(Func<string, string> edit)
    {
        var game = new Game(edit);
        game.Settle(All);
        game.Lay("sword", 41, Banquet);
        game.Lay("bow", 41, BetweenDollsAndBooks);
        game.Lay("arrows", 42, (1522, 1622));
        game.Lay("gold", 32, (-1745, 0));
        game.Lay("follower", 43, (1745, 0));
        game.Lay("axe", 41, Court);
        game.Lay("guest", 43, Court);
        game.Lay("mannequin", 43, Banquet);
        game.Lay("scenery", 41, Banquet, id: 0x05001234);
        return game;
    }

    static string[] Names(IEnumerable<Thing> things) => things.Select(t => t.Name).Order(StringComparer.Ordinal).ToArray();

    /// Nothing is out of the world, and what no wall hides never moved. Said of every moment, whatever is still to be carried.
    static void AllThere(Game game, string when)
    {
        Assert.True(game.Things.All(t => !t.Gone), $"{when}: {string.Join(", ", Names(game.Things.Where(t => t.Gone)))} lost");
        Assert.True(Names(game.Things).SequenceEqual(Behind.Concat(Elsewhere).Order(StringComparer.Ordinal)), $"{when}: not the same things");
        Assert.True(game.Things.Where(t => Elsewhere.Contains(t.Name)).All(t => t.MovedTo == null), $"{when}: something moved that no wall hides");
    }

    static void AllCame(Game game, string when)
    {
        AllThere(game, when);
        var stuck = game.Things.Where(t => Behind.Contains(t.Name) && t.MovedTo == null);
        Assert.True(!stuck.Any(), $"{when}: {string.Join(", ", Names(stuck))} stays behind a wall");
        Assert.True(game.Things.Single(t => t.Name == "follower").MovedTo is string at && at == game.Entrance, $"{when}: the follower is not at the entrance");
    }

    [Fact]
    public void A_script_that_dies_anywhere_loses_nothing() => Cuts(null);

    static void Cuts(Func<string, string> edit)
    {
        var whole = Furnished(edit);
        int before = whole.Asked;
        whole.Settle();
        int settled = whole.Asked;
        whole.Visit();
        AllCame(whole, "without a cut");
        Assert.True(settled > before && whole.Asked > settled + Behind.Length);
        for (int call = before + 1; call <= whole.Asked; call++)
        {
            string when = call <= settled ? $"cut at call {call - before} of the load" : $"cut at call {call - settled} of the visit";
            var game = Furnished(edit);
            game.CutAt = call;
            Assert.Throws<Cut>(() =>
            {
                game.Settle();
                game.Visit();
            });
            AllThere(game, when);
            game.CutAt = 0;
            // A script only dies with its saved game: the load comes again. A visit that was cut must not need it.
            if (call <= settled) game.Settle();
            game.IsHere = false;
            game.Visit();
            AllCame(game, when);
            int moved = game.Beside.Count();
            game.Visit();
            Assert.Equal(moved, game.Beside.Count());
        }
    }
}
