using System.Numerics;
using CastleScenery;
using CastleWorks;

namespace CastleTests;

/// <summary>What a level of detail takes away leaves nothing in the air, and costs less than the level before.</summary>
public partial class SceneryTests
{
    /// The table is the castle's or ours: what stood on it is judged all the same.
    static IReadOnlyList<string> Loosened(Piece[] whole, params Piece[] thinned)
    {
        var room = Room().Select((p, i) => p with { Id = $"wall{i}" }).ToList();
        var placed = new PlacementCheck([.. room, .. whole], Seen);
        return placed.Loosened(placed.With([.. room, .. thinned]));
    }

    static readonly Piece Table = Block(Shelf, "table", new(0, 0, 0), new(100, 100, 70)) with { Position = new(4, 0, 0) }, Bowl = Block(Coat, "bowl", new(40, 40, 70), new(60, 60, 80)) with { Position = new(1, 0, 0) },
        Cup = Block(Coat, "cup", new(80, 80, 70), new(85, 85, 80)) with { Position = new(2, 0, 0) };

    [Fact]
    public void A_bowl_does_not_stay_without_its_table() => Assert.Contains("nothing holds it any more", Assert.Single(Loosened([Table, Bowl, Cup], Bowl)));

    [Fact]
    public void A_cup_goes_and_the_bowl_stays_on_its_table() => Assert.Empty(Loosened([Table, Bowl, Cup], Table, Bowl));

    /// The table floats a little, as some of the castle's do: the bowl on it was all that it touched.
    [Fact]
    public void A_table_is_not_held_by_its_bowl()
    {
        var table = Block(Shelf, "table", new(0, 0, 8), new(100, 100, 70)) with { Position = new(4, 0, 0) };
        Assert.Empty(Loosened([table, Bowl], table));
    }

    /// The banner hangs 10 units from its wall and brushes a stack of books. In the middle of the room, that stack is all it has.
    [Theory]
    [InlineData(Half - 12, 0)]
    [InlineData(0, 1)]
    public void A_banner_is_held_by_its_wall_and_not_by_the_books_under_it(float y, int problems)
    {
        var banner = Piece(Banner, new(0, y, 100));
        var books = Block(Shelf, "books", new(-10, y - 4, 60), new(10, y + 4, 80)) with { Position = new(7, 0, 0) };
        Assert.Equal(problems, Loosened([books, banner], banner).Count);
    }

    [Fact]
    public void Dust_holds_nothing()
    {
        var dust = Block(@"meshes\effects\beam.nif", "dust", new(0, 0, 0), new(100, 100, 100)) with { Position = new(5, 0, 0) };
        var door = Block(Coat, "door", new(40, 40, 50), new(60, 60, 90)) with { Position = new(6, 0, 0) };
        Assert.Empty(Loosened([dust, door], door));
    }

    /// A copy has another number: it is compared with the piece on its spot.
    [Fact]
    public void A_copy_needs_what_its_original_stood_on() =>
        Assert.Contains("nothing holds it any more", Assert.Single(Loosened([Table, Bowl], Bowl with { Id = "copy", Position = Bowl.Position })));

    /// The castle is as Lazz built it: only what a level changes counts.
    [Fact]
    public void What_floated_already_is_no_news()
    {
        var floating = Block(Coat, "floating", new(200, 200, 100), new(220, 220, 120)) with { Position = new(3, 0, 0) };
        Assert.Empty(Loosened([Table, Cup, floating], Table, floating));
    }

    static LevelBudget.Count Costs(int references, int shapes, int lights = 2, int shadows = 1) => new(references, shapes, shapes * 10L, lights, shadows);

    static IReadOnlyList<string> Budget(params LevelBudget.Count[] counts)
    {
        var budget = new LevelBudget();
        budget.Add("Room", new ThemeState.Theme(1), counts);
        return budget.Problems;
    }

    [Fact]
    public void A_level_may_cost_the_same_or_less() => Assert.Empty(Budget(Costs(9, 20), Costs(9, 12), Costs(5, 12, shadows: 0)));

    [Fact]
    public void A_level_that_costs_more_is_a_problem() => Assert.Contains("Room in Theme1: level 2 costs more than level 1", Assert.Single(Budget(Costs(9, 20), Costs(8, 12), Costs(8, 13))));

    [Fact]
    public void A_level_that_puts_out_a_light_is_a_problem() => Assert.Contains("level 1 has 1 lights, and level 0 2", Assert.Single(Budget(Costs(9, 20), Costs(9, 20, lights: 1))));

    /// <summary>What a version publishes behind the markers of the levels: read from its plugin, it is what the next one must keep.</summary>
    [Fact]
    public void What_a_version_publishes_is_read_from_its_plugin()
    {
        var levels = new MiniLevels();
        var published = Detail.Published(levels.Themes.Main);
        Assert.Equal((1, 5, 2), (published.Count(p => p.Value == 1), published.Count(p => p.Value == 2), published.Count(p => p.Value == 3)));
        Assert.Equal(1, published[levels.Dust.FormKey]);
    }
}
