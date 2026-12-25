using System.Numerics;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>Small pieces that stand on furniture: wholly on it, and with no wall through them.</summary>
public partial class SceneryTests
{
    const string Book = @"meshes\book.nif", Floor = @"meshes\floor.nif";
    /// The desk is 120 by 80 and 80 high, its middle at the origin: its edge towards the east is at 60.
    static readonly Piece Desk = Fixed(new(-60, -40, 0), new(60, 40, 80)) with { Id = "000050", Name = "desk" };

    static readonly Reviews Laid = new(new Dictionary<string, Review> { [Book] = new(Mount.Stands, Lean: 60), [Painting] = new(Mount.Wall, "-Y"), [Sword] = new(Mount.Flat, "+Z", null), [Floor] = new(Mount.Room) });

    static Piece Lying(Mesh mesh, Vector3 at, float turn = 0, string model = Book) => new("000001", "book", model, mesh, at, CastleScenery.Piece.Rotation(0, Radians(turn), 0), 1, true, false, false);

    /// A register, 40 by 60 and 6 high.
    static readonly Mesh Register = Block(new(-20, -30, 0), new(20, 30, 6));

    static string OnDesk(Piece piece, params Piece[] others) => new PlacementCheck(Room().Append(Desk).Concat(others).Append(piece).ToList(), Laid).Problems().SingleOrDefault();

    static void Told(string problem, string found)
    {
        if (problem == null) Assert.Null(found);
        else Assert.Contains(problem, found);
    }

    /// The old check let through whatever had a fifth of its foot on something: here more than three quarters of it are.
    [Theory]
    [InlineData(40, null)] // Up to the edge.
    [InlineData(42, null)] // By a hair.
    [InlineData(48.6f, "reaches over the edge: ")]
    [InlineData(57, "reaches over the edge: 4")]
    [InlineData(-48.6f, "reaches over the edge: ")]
    public void A_book_lies_wholly_on_its_desk(float x, string problem) => Told(problem, OnDesk(Lying(Register, new(x, 0, 80))));

    [Fact]
    public void How_far_it_reaches_is_told()
    {
        string found = OnDesk(Lying(Register, new(48.6f, 0, 80)));
        Assert.Matches(@"reaches over the edge: (19|2\d)% of its foot is in the void, up to [789](\.\d)? units past desk .*, 80 units above what is below", found);
    }

    /// Two of its corners, a small part of the foot, but far out.
    [Fact]
    public void A_book_laid_askew_may_not_leave_a_corner_over_the_void()
    {
        Piece Askew(float x) => Lying(Register, new(x, 0, 80)) with { Turn = CastleScenery.Piece.Rotation(0, 0, Radians(35)) };
        Assert.Contains("reaches over the edge", OnDesk(Askew(42)));
        Assert.Null(OnDesk(Askew(25)));
    }

    /// Over the lid of a chest, a step or the book below, nobody sees a void: a book lies on a smaller one.
    [Theory]
    [InlineData(8, null)]
    [InlineData(20, "reaches over the edge")]
    public void Only_a_real_drop_is_a_void(float drop, string problem)
    {
        var below = Fixed(new(60, -40, 0), new(140, 40, 80 - drop)) with { Id = "000051", Name = "chest" };
        Told(problem, OnDesk(Lying(Register, new(50, 0, 80)), below));
    }

    /// A pit, a stair, the end of a landing: what stands on a floor is not judged.
    [Fact]
    public void A_floor_has_no_edge()
    {
        var landing = Lying(Block(new(-60, -30, 0), new(60, 30, 80)), Vector3.Zero, model: Floor) with { Id = "000052", IsOurs = false };
        Assert.Null(new PlacementCheck(Room().Append(landing).Append(Lying(Register, new(50, 0, 80))).ToList(), Laid).Problems().SingleOrDefault());
        var platform = Fixed(new(-390, -30, 0), new(60, 30, 80));
        Assert.Null(new PlacementCheck(Room().Append(platform).Append(Lying(Register, new(50, 0, 80))).ToList(), Laid).Problems().SingleOrDefault());
    }

    /// Only the foot counts: what is above it may reach out.
    [Fact]
    public void Arms_bellies_and_backs_may_reach_over_the_edge()
    {
        var candlestick = Blocks((new(-8, -8, 0), new(8, 8, 2)), (new(-1, -1, 2), new(1, 1, 30)), (new(-25, -2, 28), new(25, 2, 32)));
        var pot = Blocks((new(-6, -6, 0), new(6, 6, 2)), (new(-14, -14, 4), new(14, 14, 24)));
        var chair = Blocks((new(-20, -20, 0), new(20, 20, 4)), (new(16, -20, 4), new(30, 20, 60)));
        Assert.Null(OnDesk(Lying(candlestick, new(50, 0, 80))));
        Assert.Null(OnDesk(Lying(pot, new(53, 0, 80))));
        Assert.Null(OnDesk(Lying(chair, new(39, 0, 80))));
        Assert.Contains("reaches over the edge", OnDesk(Lying(candlestick, new(57, 0, 80))));
    }

    [Theory]
    [InlineData(40, null)]
    [InlineData(48, "reaches over the edge: ")] // One foot of the three hangs in the air.
    public void Each_foot_of_a_tripod_stands_on_something(float x, string problem)
    {
        var tripod = Blocks((new(-14, -14, 0), new(-8, -8, 20)), (new(-14, 8, 0), new(-8, 14, 20)), (new(12, -3, 0), new(18, 3, 20)), (new(-14, -14, 20), new(18, 14, 24)));
        Told(problem, OnDesk(Lying(tripod, new(x, 0, 80))));
    }

    /// Its lower side is on the desk, and the rest of its cover rises over the edge.
    [Fact]
    public void A_book_may_lean_over_the_edge()
    {
        Piece Leaning(Vector3 at) => Lying(Block(new(-30, -10, 0), new(0, 10, 3)), at, turn: 50);
        var tip = Leaning(Vector3.Zero).Body.MinBy(p => p.Z);
        var leaning = Leaning(new(56 - tip.X, 0, 80 - tip.Z));
        Assert.True(Solid.Bounds(leaning.Body) is var (low, high) && high.X > 70 && high.Z - low.Z > 20);
        Assert.Null(OnDesk(leaning));
    }

    /// Weapons, and what a wall holds, have no foot; and furniture is no small piece.
    [Fact]
    public void Only_small_pieces_that_stand_are_judged()
    {
        Assert.Null(OnDesk(Lying(Models[Sword], new(58, 0, 81), model: Sword) with { Turn = CastleScenery.Piece.Rotation(0, 0, Radians(90)) }));
        Assert.Null(OnDesk(Lying(Block(new(-71, -20, 0), new(71, 20, 6)), new(0, 0, 80))));
        Assert.Contains("reaches over the edge", OnDesk(Lying(Block(new(-69, -20, 0), new(69, 20, 6)), new(0, 0, 80))));
    }

    /// Where the castle's own book reaches over the edge, the copy that a style or a level of detail puts in its place may too.
    [Fact]
    public void What_replaces_a_piece_of_the_castle_may_reach_as_far()
    {
        var place = new Vector3(50, 0, 80);
        var castle = new PlacementCheck(Room().Append(Desk).Append(Lying(Register, place) with { IsOurs = false }).ToList(), Laid);
        var ours = new PlacementCheck(Room().Append(Desk).Append(Lying(Register, place)).ToList(), Laid);
        Assert.Empty(ours.Problems(accepted: castle.Accepted([place])));
        Assert.Single(ours.Problems(accepted: castle.Accepted([place with { X = 55 }])));
    }

    /// The faces of an arch close nothing: nothing is ever inside it.
    [Theory]
    [InlineData(0, true, "run through: ")]
    [InlineData(2, true, "run through: ")]
    [InlineData(9.5f, true, null)] // It only brushes it.
    [InlineData(12, true, null)] // Behind it.
    [InlineData(0, false, null)] // Furniture and its doors: a book lies in a case.
    public void No_wall_goes_through_a_small_piece(float x, bool isWall, string problem)
    {
        var sheet = Lying(new([new MeshPart("arch", [new(x, -60, 0), new(x, 60, 0), new(x, 0, 200)], new Vector2[3], new Vector3[3], "", true, false)], []), Vector3.Zero, model: isWall ? Floor : Book) with { Id = "000053", IsOurs = false };
        var crystal = Lying(Block(new(-10, -10, 0), new(10, 10, 40)), Vector3.Zero);
        Told(problem, new PlacementCheck(Room().Append(sheet).Append(crystal).ToList(), Laid).Problems().SingleOrDefault());
    }
}

/// <summary>What only the player's progress shows, on a made-up room: judged in states that can exist.</summary>
public class SceneryProgressTests
{
    readonly ThemedRoom room = new();
    readonly FormKey table, vase;

    public SceneryProgressTests()
    {
        table = room.Block("table", new(-60, -60, 0), new(60, 60, 100));
        vase = room.Block("vase", new(-10, -10, 0), new(10, 10, 30));
    }

    (IReadOnlyList<string> Problems, int Found) Judge(Func<Piece, bool> judged = null)
    {
        var judge = new CellJudge(room.Reader(), ThemedRoom.Cell, ThemedRoom.Seen, CollisionLayers.Everything, judged);
        return (judge.Problems().Where(p => !p.Contains("cannot walk")).ToList(), judge.ProgressPieces);
    }

    /// A vase to find, that hangs 40 units over the floor.
    [Fact]
    public void What_the_player_finds_is_judged()
    {
        var hidden = room.Place(vase, new(200, 0, 40), disabled: true);
        room.List("BSC_Pieces", [hidden]);
        var (problems, found) = Judge();
        Assert.Equal(1, found);
        Assert.Contains(problems, p => p.Contains("floats") && p.Contains(hidden.ToString()));
    }

    [Fact]
    public void What_follows_a_marker_that_a_script_turns_on_is_judged()
    {
        var marker = room.Marker("BSC_Hired", false);
        room.Place(vase, new(200, 0, 40), marker);
        room.Place(PluginBuilder.Marker, Vector3.Zero, scripts: Scripts.Attach("BSC_Contract", Scripts.Of("Marker", marker)));
        Assert.Contains(Judge().Problems, p => p.Contains("floats"));
    }

    /// A record of a version that came out is never deleted, only hidden: nothing brings it back.
    [Fact]
    public void What_nothing_brings_back_is_not_judged()
    {
        room.Place(vase, new(200, 0, 40), disabled: true);
        room.Place(vase, new(200, 0, 80), room.Marker("BSC_GivenUp", false));
        var (problems, found) = Judge();
        Assert.Empty(problems);
        Assert.Equal(0, found);
    }

    /// The cast shows until its book is found: they never stand together. What stays there is run into.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_cast_gives_way_to_what_it_stands_for(bool isCast, bool sunk)
    {
        var real = room.Place(vase, new(200, 0, 0), disabled: true, editorId: "BSC_Real");
        room.List("BSC_Pieces", [real]);
        room.Place(table, new(200, 0, 0), isCast ? real : null, opposite: isCast);
        Assert.Equal(sunk, Judge().Problems.Any(p => p.Contains("sunk")));
    }

    /// Two dishes of one kitchen take the same place, one meal after the other; each rests on the tray that comes with any of them.
    [Fact]
    public void Two_things_that_take_turns_may_share_a_place_and_rest_on_a_third()
    {
        var (tray, one, other) = (room.Marker("BSC_Tray", false), room.Marker("BSC_DishA", false), room.Marker("BSC_DishB", false));
        room.List("BSC_Meals", [tray, one, other]);
        room.Place(table, new(200, 0, 0), tray);
        room.Place(vase, new(200, 0, 100), one);
        room.Place(vase, new(200, 0, 100), other);
        var (problems, found) = Judge();
        Assert.Empty(problems);
        Assert.Equal(3, found);
    }

    /// A room whose models are not all looked at yet: a book over the edge of its table is wrong whatever its model.
    [Fact]
    public void What_is_left_out_of_the_judgement_may_not_reach_over_an_edge_either()
    {
        var unknown = room.Block("unknown", new(-10, -10, 0), new(10, 10, 30));
        room.Place(table, new(200, 0, 0));
        room.Place(unknown, new(200, 0, 100));
        var over = room.Place(unknown, new(255, 0, 100));
        var found = room.Place(unknown, new(145, 0, 100), disabled: true);
        room.List("BSC_Pieces", [found]);
        room.Place(vase, new(-200, 0, 40)); // It floats: not what is asked here.
        var problems = Judge(_ => false).Problems;
        Assert.Equal(2, problems.Count);
        Assert.All(new[] { over, found }, p => Assert.Contains(problems, t => t.Contains("reaches over the edge") && t.Contains(p.ToString())));
    }

    /// Goods thrown from one chest to another fly.
    [Fact]
    public void What_flies_in_a_sorting_show_is_not_judged()
    {
        var good = room.Place(vase, new(200, 0, 150), disabled: true);
        var goods = new ScriptObjectListProperty { Name = "Goods" };
        goods.Objects.Add(new ScriptObjectProperty { Object = good.ToLink<ISkyrimMajorRecordGetter>() });
        room.Place(PluginBuilder.Marker, Vector3.Zero, scripts: Scripts.Attach("BSC_SortShow", goods));
        Assert.Equal(0, Judge().Found);
    }

    [Fact]
    public void Only_one_thing_shows_when_asked()
    {
        var (one, other) = (room.Marker("BSC_One", false), room.Marker("BSC_Other", false));
        room.List("BSC_Pieces", [one, other]);
        var (first, second) = (room.Place(vase, new(200, 0, 0), one), room.Place(vase, new(-200, 0, 0), other));
        var reader = room.Reader();
        IReadOnlySet<FormKey> Shown(string state) => reader.Shown(ThemedRoom.Cell, ThemeState.Parse(state)).Select(r => r.FormKey).ToHashSet();
        Assert.True(Shown("Found").IsSupersetOf([first, second]));
        Assert.True(Shown($"Found:{one}").Contains(first) && !Shown($"Found:{one}").Contains(second));
        Assert.False(Shown("Bare").Overlaps([first, second]));
        Assert.Equal($"Found:{one}", ThemeState.Parse($"Found:{one}").ToString());
    }
}
