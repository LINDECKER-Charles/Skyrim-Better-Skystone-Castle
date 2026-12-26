using System.Numerics;
using CastleScenery;

namespace CastleTests;

/// <summary>Lamps on the large pieces of a room: made-up walls of 400 by 20 by 300.</summary>
public class LampCheckTests
{
    const string Armory = "BSC_DeepArmory";

    static Piece Wall(float width = 400) => new("000001:Test.esp", "wall", @"meshes\wall.nif",
        new([new MeshPart("wall", [.. Solid.Box(new(-width / 2, 0, 0), new(width / 2, 20, 300))], [], [], "", false, false)], []), Vector3.Zero, Matrix4x4.Identity, 1, true, false, false);

    /// Lamps in a row in front of the middle of the wall, far from its corners.
    static LampCheck.Lamp[] Lamps(int count, float away = 90, float reach = 100) => [.. Enumerable.Range(0, count).Select(i => new LampCheck.Lamp($"lamp{i}", new(i, -away, 150), reach))];

    [Fact]
    public void Seven_lamps_may_reach_one_wall()
    {
        var check = new LampCheck(Armory, [Wall()], Lamps(LampCheck.MostLamps));
        Assert.Empty(check.Problems);
    }

    [Fact]
    public void An_eighth_lamp_is_refused()
    {
        var check = new LampCheck(Armory, [Wall()], Lamps(LampCheck.MostLamps + 1));
        string problem = Assert.Single(check.Problems);
        Assert.Contains("8 lamps reach it, more than 7", problem);
        Assert.Contains("lamp7", problem);
        Assert.EndsWith("8, at most 8 on one of 1 large pieces, 1 with more than 7", check.Line);
    }

    /// <summary>The middle of a wall is far from all of its corners: only the distance to its faces tells.</summary>
    [Fact]
    public void A_lamp_out_of_reach_does_not_count() =>
        Assert.Empty(new LampCheck(Armory, [Wall()], [.. Lamps(LampCheck.MostLamps), .. Lamps(3, away: 98)]).Problems);

    [Fact]
    public void A_small_piece_may_have_more() => Assert.Empty(new LampCheck(Armory, [Wall(width: 190)], Lamps(12)).Problems);

    [Fact]
    public void Another_room_is_told_and_not_refused()
    {
        var check = new LampCheck("00Skystone", [Wall()], Lamps(9));
        Assert.Empty(check.Problems);
        Assert.Contains("1 with more than 7", check.Line);
    }
}
