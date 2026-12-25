using System.Numerics;
using CastleScenery;
using CastleWorks;
using Bay = CastleWorks.DeepArmoryWriter.Bay;

namespace CastleTests;

/// <summary>The unique items share the places of the Deep Armory: each one has its own, in the part of the collection that it belongs to, and nothing overlaps nor leaves its bay.</summary>
public class UniquePackerTests
{
    /// Its back edge is at x 1000: it looks towards -X, so its own +Y is +X.
    static readonly float[] East = [0, 0, 90];

    [Fact]
    public void Everything_has_a_place_inside_its_bay_and_apart_from_the_rest()
    {
        Bay wall = new("w", "wall", "men", [1000, 0, 0], [256, 24, 230], East, 30), table = new("t", "case", "men", [0, 0, 80], [110, 44, 40]);
        var lots = Enumerable.Range(0, 9).Select(i => Arm($"sword{i}", 20, 80 + i)).Concat(Enumerable.Range(0, 12).Select(i => Small($"ring{i}", 8))).ToList();
        var result = UniquePacker.Fill([wall, table], lots);
        Assert.Empty(result.Left);
        Assert.Equal(lots.Count, result.Placed.Count);
        var boxes = result.Placed.Select(p => (p.Bay, Box: Box(p, lots))).ToList();
        foreach (var (bay, (low, high)) in boxes)
            if (bay == "w") Assert.True(low.X >= 1000 - 24 && high.X < 1000 && low.Y >= -128 && high.Y <= 128 && low.Z >= 30 && high.Z <= 260, $"{low} {high}");
            else Assert.True(low.X >= -55 && high.X <= 55 && low.Y >= -44 && high.Y <= 0 && MathF.Abs(low.Z - 80) < 0.01f, $"{low} {high}");
        for (int i = 0; i < boxes.Count; i++)
            for (int j = 0; j < i; j++)
                Assert.False(Overlap(boxes[i].Box, boxes[j].Box), $"{i} and {j}");
    }

    [Fact]
    public void An_item_stays_in_its_part_of_the_collection()
    {
        var result = UniquePacker.Fill([new("w", "wall", "nord", [0, 0, 0], [256, 24, 260])], [Arm("sword", 20, 80)]);
        Assert.Empty(result.Placed);
        Assert.Equal("sword", Assert.Single(result.Left).Key);
    }

    [Fact]
    public void A_great_relic_stands_alone_and_the_others_share_the_wall()
    {
        var result = UniquePacker.Fill([new("w", "wall", "men", [0, 0, 0], [256, 24, 260]), new("n", "niche", "men", [500, 0, 0], [80, 40, 160])], [Arm("common", 20, 80), Arm("great", 20, 80, tier: 1)]);
        Assert.Equal([("common", "w"), ("great", "n")], result.Placed.Select(p => (p.Item.Key, p.Bay)).Order());
    }

    /// <summary>What a bay asks for goes there, and nothing is refused elsewhere while there is room.</summary>
    [Fact]
    public void A_bay_gets_what_it_asks_for()
    {
        Bay plain = new("plain", "wall", "men", [0, 0, 0], [256, 24, 260]), shields = new("shields", "wall", "men", [500, 0, 0], [256, 24, 260], Holds: ["shield"]),
            guild = new("guild:w", "wall", "men", [900, 0, 0], [256, 24, 260]);
        var result = UniquePacker.Fill([shields, guild, plain], [Arm("sword", 20, 80), Arm("shield", 50, 50, family: "shield"), Arm("thief", 20, 80, origin: "guild")]);
        Assert.Equal([("shield", "shields"), ("sword", "plain"), ("thief", "guild:w")], result.Placed.Select(p => (p.Item.Key, p.Bay)).Order());
        Assert.Empty(UniquePacker.Fill([shields], [Arm("sword", 20, 80)]).Left);
        // Both ask for arms: those of the guild still go to the wall of the guild.
        var arms = UniquePacker.Fill([plain with { Holds = ["arms"] }, guild with { Holds = ["arms"] }], [Arm("sword", 20, 80), Arm("thief", 20, 80, origin: "guild")]);
        Assert.Equal([("sword", "plain"), ("thief", "guild:w")], arms.Placed.Select(p => (p.Item.Key, p.Bay)).Order());
    }

    /// <summary>A place that names an item is for it alone, even when something else could stand there.</summary>
    [Fact]
    public void A_place_keeps_what_it_names()
    {
        var relics = new[] { Arm("first", 20, 80, tier: 1), Arm("second", 20, 80, tier: 1) };
        var result = UniquePacker.Fill([new("n", "niche", "men", [0, 0, 0], [80, 40, 160]), new("m", "niche", "men", [200, 0, 0], [80, 40, 100], Holds: ["second"])], relics);
        Assert.Equal([("first", "n"), ("second", "m")], result.Placed.Select(p => (p.Item.Key, p.Bay)).Order());
    }

    /// <summary>A few things spread over the walls: none is crammed while the next one is empty.</summary>
    [Fact]
    public void Two_walls_share_what_there_is()
    {
        var result = UniquePacker.Fill([new("a", "wall", "men", [0, 0, 0], [256, 24, 140]), new("b", "wall", "men", [500, 0, 0], [256, 24, 140])], Enumerable.Range(0, 10).Select(i => Arm($"s{i}", 20, 80)).ToList());
        Assert.All(result.Placed.GroupBy(p => p.Bay), g => Assert.InRange(g.Count(), 4, 6));
        Assert.Equal(2, result.Placed.Select(p => p.Bay).Distinct().Count());
    }

    /// <summary>Small things fill the front of a case before its back, and the next case before that.</summary>
    [Fact]
    public void Cases_share_the_small_things()
    {
        var cases = Enumerable.Range(0, 4).Select(i => new Bay($"c{i}", "case", "men", [500 * i, 0, 80], [240, 45, 45])).ToList();
        var result = UniquePacker.Fill(cases, Enumerable.Range(0, 24).Select(i => Small($"r{i}", 12)).ToList());
        Assert.All(result.Placed.GroupBy(p => p.Bay), g => Assert.InRange(g.Count(), 3, 9));
        Assert.Equal(4, result.Placed.Select(p => p.Bay).Distinct().Count());
    }

    [Fact]
    public void Fixed_places_take_one_thing_each()
    {
        var stand = new Bay("s", "stand", "men", [0, 0, 0], [200, 60, 140], Spots: [[-50, -30, 12], [50, -30, 12]]);
        var suits = new[] { "a", "b", "c" }.Select(k => new UniquePacker.Lot("suit:" + k, "men", 2, ["stand"], null, [Shown(k, "cuirass", 60, 30, 128, mesh: @"BSC\Uniques\Worn\X.nif")])).ToList();
        var result = UniquePacker.Fill([stand], suits);
        Assert.Equal([-50, 50], result.Placed.Select(p => (int)p.At.X).Order());
        Assert.All(result.Placed, p => Assert.Equal(12, p.At.Z, 0.01f));
        Assert.Single(result.Left);
    }

    /// <summary>On the leaning top of a stand, a piece touches it with its whole underside, smaller when the bay says so.</summary>
    [Theory]
    [InlineData(1), InlineData(.5f)]
    public void What_stands_on_a_leaning_top_leans_with_it(float scale)
    {
        var bay = new Bay("p", "pedestal", "men", [0, 0, 100], [40, 40, 40], Lean: 12, Scale: scale);
        var placed = UniquePacker.Fill([bay], [new("skull", "men", 2, ["case"], null, [Shown("skull", "relic", 20, 20, 10)])]).Placed.Single();
        Assert.Equal(scale, placed.Scale);
        foreach (float y in new[] { -10f, 10 })
        {
            var foot = Vector3.Transform(new Vector3(0, y, 0) * placed.Scale, placed.Turn) + placed.At;
            // The top comes down towards the visitor, who stands at -Y, from its back edge at y 0.
            Assert.Equal(100 + foot.Y * MathF.Tan(12 * MathF.PI / 180), foot.Z, .01f);
        }
        Assert.True(placed.At.Y < 0 && placed.At.Z < 100);
    }

    /// <summary>A ring never hangs on a wall, a shield never lies on a table.</summary>
    [Fact]
    public void A_thing_is_never_held_in_a_way_that_it_has_not()
    {
        var ring = Small("ring", 8);
        Assert.Single(UniquePacker.Fill([new("w", "wall", "men", [0, 0, 0], [256, 24, 260])], [ring]).Left);
        var shield = new UniquePacker.Lot("shield", "men", 2, ["wall"], [Shown("shield", "shield", 40, 10, 40)], null);
        Assert.Single(UniquePacker.Fill([new("p", "pedestal", "men", [0, 0, 90], [80, 80, 80])], [shield]).Left);
    }

    static UniquePacker.Lot Arm(string key, float wide, float high, int tier = 2, string family = "sword", string origin = "men") =>
        new(key, "men", tier, ["wall"], [Shown(key, family, wide, 5, high, tier, origin)], [Shown(key, family, high, wide, 5, tier, origin)]);

    static UniquePacker.Lot Small(string key, float size) => new(key, "men", 3, ["case"], null, [Shown(key, "ring", size, size, 3)]);

    static UniquePacker.Shown Shown(string key, string family, float x, float y, float z, int tier = 2, string origin = "men", string mesh = null) =>
        new(new(key, key, ["000001:Skyrim.esm"], "000001:Skyrim.esm", family, origin, "men", tier, Set: mesh == null ? null : key, Mesh: mesh), key, Matrix4x4.Identity, 1, new(-x / 2, -y / 2, 0), new(x / 2, y / 2, z));

    static (Vector3 Low, Vector3 High) Box(UniquePacker.Placed placed, IEnumerable<UniquePacker.Lot> lots)
    {
        var lot = lots.Single(l => l.Key == placed.Item.Key);
        var body = (placed.Bay == "w" ? lot.Hangs : lot.Lies).Single();
        var corners = from x in new[] { body.Low.X, body.High.X } from y in new[] { body.Low.Y, body.High.Y } from z in new[] { body.Low.Z, body.High.Z } select Vector3.Transform(new(x, y, z), placed.Turn) + placed.At;
        return Solid.Bounds(corners);
    }

    static bool Overlap((Vector3 Low, Vector3 High) a, (Vector3 Low, Vector3 High) b) =>
        a.Low.X < b.High.X && b.Low.X < a.High.X && a.Low.Y < b.High.Y && b.Low.Y < a.High.Y && a.Low.Z < b.High.Z && b.Low.Z < a.High.Z;
}
