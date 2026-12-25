namespace CastleTests;

/// <summary>The move dies at each of its calls in turn: every thing of the player's is still somewhere he can reach, and the next visit ends the work.</summary>
public partial class HallMoveTests
{
    sealed class Cut : Exception;

    static readonly string[] Everything = ["axe", "book", "claw", "cuirass", "gold", "Konahrik", "Krosis", "potion", "shield", "Volsung"];

    static Game Furnished()
    {
        var game = new Game();
        game.Add(28, "barrel").Items.AddRange(["gold", "potion"]);
        game.Mannequin("cuirass");
        game.Stand("LA_ArmorHolderScript", "shield");
        game.Stand("LA_DragonClawHolderScript", "claw");
        game.Bust("LA_MaskBust", "Volsung", true);
        game.Bust("dunLabyrinthianMaskBustSCRIPT", "Krosis", true);
        game.Konahrik();
        game.Drop(41, "axe");
        game.Drop(27, "book");
        return game;
    }

    /// What he can still take: in the hall, in the chest or beside it, and on the stands.
    static List<string> Reachable(Game game) => game.Loose.Where(l => l.Name != "scenery").SelectMany(l => l.Items).Concat(game.Chest.Items)
        .Concat(game.Stands.Where(s => s.Script.Has("isPlaced") && Equals(s.Script["isPlaced"], true)).Select(s => (string)s.Script["ClawToPlace"]))
        .Concat(game.Stands.Where(s => s.Script.Has("placed") && Equals(s.Script["placed"], true)).Select(_ => "Konahrik"))
        .Concat(game.Loose.Where(l => l.Worn).Select(l => l.Mask)).ToList();

    [Fact]
    public void A_move_that_dies_anywhere_loses_nothing()
    {
        var whole = Furnished();
        whole.Visit();
        Assert.Equal(Everything, Reachable(whole).Order(StringComparer.OrdinalIgnoreCase));
        for (int call = 1; call <= whole.Frames; call++)
        {
            var game = Furnished();
            game.CutAt = call;
            Assert.Throws<Cut>(game.Visit);
            Assert.True(Everything.Except(Reachable(game)).ToList() is { Count: 0 }, $"cut at call {call}: {string.Join(", ", Everything.Except(Reachable(game)))} lost");
            game.CutAt = 0;
            game.Visit();
            game.Visit();
            Assert.True(Everything.Except(game.Held.Concat(game.BesideTheChest)).ToList() is { Count: 0 }, $"cut at call {call}: {string.Join(", ", Everything.Except(game.Held.Concat(game.BesideTheChest)))} never comes");
            Assert.False(game.Passage.On);
        }
    }
}
