using System.Numerics;
using CastleScenery;

namespace CastleTests;

/// <summary>One room with a floor, four walls and a ceiling. Each test places one piece in it, well or badly.</summary>
public partial class SceneryTests
{
    /// <summary>People walk under an arch, and not under a table: too low.</summary>
    [Theory]
    [InlineData(300, new[] { -120, -10, 0, -80, 10, 300, 80, -10, 0, 120, 10, 300, -79, -10, 260, 79, 10, 300 })]
    [InlineData(100, new[] { -120, -10, 0, 120, 10, 100 })]
    public void The_feet_of_an_arch_are_measured_apart(float height, int[] expected)
    {
        var corners = new[]
        {
            Solid.Box(new(-120, -10, 0), new(-80, 10, height)), Solid.Box(new(80, -10, 0), new(120, 10, height)), Solid.Box(new(-120, -10, height - 40), new(120, 10, height)),
            Solid.Box(new(-120, -10, 0), new(120, 10, 2)), // The sill, which people step over.
        }.SelectMany(b => b).ToList();
        Assert.Equal(expected, SolidFile.FeetOf(corners));
    }

    /// <summary>Some walls of the game come with a piece of floor, on which people walk, or of vault.</summary>
    [Fact]
    public void The_floor_and_the_vault_that_come_with_a_wall_take_no_room()
    {
        var corners = Solid.Box(new(-100, 0, -2), new(100, 150, 0)).Concat(Solid.Box(new(-100, 140, 0), new(100, 150, 300))).Concat(Solid.Box(new(-100, 20, 300), new(100, 150, 400))).ToList();
        Assert.Equal([-100, 140, -2, 100, 150, 400, -100, 20, 300, 100, 139, 400], SolidFile.FeetOf(corners));
    }

    /// <summary>The collision of some blocks of the game is a front and a back, without ends: nobody passes between them.</summary>
    [Fact]
    public void Two_faces_of_a_block_are_no_feet()
    {
        var corners = Solid.Box(new(-128, -52, 0), new(129, -50, 200)).Concat(Solid.Box(new(-128, 50, 0), new(129, 52, 200))).ToList();
        Assert.Equal([-128, -52, 0, 129, 52, 200], SolidFile.FeetOf(corners));
    }

    const string Shelf = @"meshes\shelf.nif", Painting = @"meshes\painting.nif", Sword = @"meshes\sword.nif", Chandelier = @"meshes\chandelier.nif", Flame = @"meshes\flame.nif", Banner = @"meshes\banner.nif", Coat = @"meshes\coat.nif", Moss = @"meshes\moss.nif", Plinth = @"meshes\plinth.nif", Shield = @"meshes\shield.nif", Spit = @"meshes\spit.nif",
        Leg = @"meshes\leg.nif", Pedestal = @"meshes\pedestal.nif", Staff = @"meshes\staff.nif";
    /// Inner size of the room, and distance from its middle to its walls.
    const float Half = 400, Ceiling = 300;
    static readonly Vector3 Door = new(0, 0, 0);

    static readonly Reviews Seen = new(new Dictionary<string, Review>
    {
        [Shelf] = new(Mount.Stands, "-Y"),
        [Painting] = new(Mount.Wall, "-Y"),
        [Sword] = new(Mount.Flat, "+Z", null),
        [Chandelier] = new(Mount.Ceiling),
        [Flame] = new(Mount.Free),
        [Banner] = new(Mount.Wall, "-Y", Gap: 24),
        [Moss] = new(Mount.Wall, "-Y", Hangs: true),
        [Plinth] = new(Mount.Stands, Stacks: true),
        [Bone] = new(Mount.Hung, Up: null),
        [Pipe] = new(Mount.Span, Up: null),
        [Coat] = new(Mount.Worn, "-Y"),
        [Shield] = new(Mount.Wall, "-Y", Skew: 10),
        [Spit] = new(Mount.Stands, Bears: true),
        [Leg] = new(Mount.Hung, Up: null, Bears: true),
        [Pedestal] = new(Mount.Stands, "-Y"),
        [Staff] = new(Mount.Free),
    });

    static readonly Dictionary<string, Mesh> Models = new()
    {
        [Shelf] = Block(new(-40, -15, 0), new(40, 15, 120)),
        [Painting] = Block(new(-30, -2, -20), new(30, 2, 20)),
        [Sword] = Block(new(-5, -40, -1), new(5, 40, 1)),
        [Chandelier] = Block(new(-30, -30, -80), new(30, 30, 0)),
        [Flame] = Block(new(-5, -5, 0), new(5, 5, 10)),
        [Banner] = Block(new(-30, -2, -20), new(30, 2, 20)),
        [Moss] = Block(new(-30, -2, -60), new(30, 2, 0)),
        [Plinth] = Blocks((new(-50, -30, 0), new(50, -26, 4)), (new(-50, 26, 0), new(50, 30, 4)), (new(-50, -26, 0), new(-46, 26, 4)), (new(46, -26, 0), new(50, 26, 4)), (new(-44, -24, 5), new(44, 24, 38))),
        [Bone] = Block(new(-10, -10, -40), new(10, 10, 0)),
        [Pipe] = Block(new(-100, -10, -10), new(100, 10, 10)),
        [Coat] = Block(new(-20, -10, 10), new(20, 10, 110)),
        // Its back runs ten degrees askew, as on the shield of Ysgramor.
        [Shield] = MiniModels.MeshOf(Solid.Box(new(-30, -2, -20), new(30, 2, 20)).Select(p => Vector3.Transform(p, Matrix4x4.CreateRotationZ(10 * MathF.PI / 180))).ToArray()),
        [Spit] = Blocks((new(-100, -5, 0), new(-90, 5, 200)), (new(90, -5, 0), new(100, 5, 200)), (new(-100, -1, 200), new(100, 1, 202))),
        [Leg] = Block(new(-10, -10, -40), new(10, 10, 0)),
        [Pedestal] = Blocks((new(-20, -15, 0), new(20, 15, 5)), (new(-20, 5, 0), new(20, 15, 100))),
        [Staff] = Block(new(-3, -3, 0), new(3, 3, 140)),
        [@"meshes\new.nif"] = Block(new(-5, -5, 0), new(5, 5, 10)),
    };

    [Fact]
    public void A_shelf_with_its_back_to_the_wall_is_fine() => Assert.Null(Placement(Shelf, new(0, Half - 15, 0)));

    /// <summary>The staff of a pedestal made for it stands before its back plate: nothing hides the pedestal. The same staff on the floor in front does.</summary>
    [Theory, InlineData(0, true), InlineData(-20, false)]
    public void What_a_pedestal_holds_does_not_hide_it(float forward, bool isFine) => Assert.Equal(isFine, new PlacementCheck([.. Room(), Piece(Pedestal, new(0, 0, 0)),
        Piece(Staff, new(0, forward, 5)) with { Id = "000002" }], Seen).Problems().All(p => !p.Contains("shows its back")));

    /// <summary>A skeleton stands on its legs: what touches them is held. Any other bone on the floor holds nothing.</summary>
    [Theory, InlineData(Leg, true), InlineData(Bone, false)]
    public void A_leg_on_the_ground_holds_the_skeleton(string under, bool isHeld) => Assert.Equal(isHeld, new PlacementCheck([.. Room(), Piece(under, new(0, 0, 40)),
        Piece(Bone, new(22, 0, 60)) with { Id = "000002" }], Seen).Problems().All(p => !p.Contains("hangs in the air")));

    [Fact]
    public void A_shelf_that_faces_the_wall_shows_its_back() => Assert.Contains("shows its back", Placement(Shelf, new(0, Half - 15, 0), z: 180));

    [Fact]
    public void A_shelf_on_its_side_leans() => Assert.Contains("leans", Placement(Shelf, new(0, 0, 40), y: 90));

    /// Its foot is wider than the rim of the one below: few of the rays cast down from it meet that rim.
    [Theory, InlineData(0, 38, null), InlineData(45, 38, "floats"), InlineData(0, 60, "floats")]
    public void A_plinth_stands_on_its_like(float turn, float height, string problem)
    {
        var below = Piece(Plinth, new(0, 0, 0), z: 30);
        var said = new PlacementCheck([.. Room(), below, Piece(Plinth, new(0, 0, height), z: 30 + turn) with { Id = "000002" }], Seen).Problems().SingleOrDefault();
        if (problem == null) Assert.Null(said); else Assert.Contains(problem, said);
    }

    [Fact]
    public void A_shelf_above_the_floor_floats() => Assert.Contains("floats", Placement(Shelf, new(0, Half - 15, 20)));

    /// The author of a bottled ship forgot three sails 20 units under the bottle.
    [Theory, InlineData(20, "floats: 20 units under it"), InlineData(0, null)]
    public void A_ship_does_not_stand_on_the_sails_left_under_its_bottle(float height, string problem)
    {
        MeshPart Part(Vector3 low, Vector3 high) => Block(low, high).Parts[0];
        var ship = new Mesh([Part(new(-12, -12, 0), new(12, 12, 30)), Part(new(-8, -8, 4), new(8, 8, 26)), Part(new(-3, -3, -20), new(3, 3, -10))], []);
        var said = new PlacementCheck([.. Room(), Piece(Shelf, new(0, 0, height)) with { Mesh = ship }], Seen).Problems().SingleOrDefault();
        if (problem == null) Assert.Null(said); else Assert.Contains(problem, said);
    }

    /// The bottled fishes stand on their jar, not on the cork that floats above it.
    [Theory, InlineData(-20, -10, 0f), InlineData(-40, -5, null)]
    public void The_foot_is_that_of_the_bigger_part(float low, float high, float? foot) =>
        Assert.Equal(foot, new Mesh([Block(new(-12, -12, 0), new(12, 12, 30)).Parts[0], Block(new(-3, -3, low), new(3, 3, high)).Parts[0]], []).Foot);

    [Fact]
    public void A_painting_on_the_wall_is_fine() => Assert.Null(Placement(Painting, new(0, Half - 2, 150)));

    [Fact]
    public void A_painting_in_the_middle_of_the_room_hangs_in_the_air() => Assert.Contains("hangs in the air", Placement(Painting, new(0, 0, 150)));

    /// <summary>The shield of Ysgramor: its axes were square to the wall, and its back was not.</summary>
    [Theory, InlineData(0, false), InlineData(10, true), InlineData(20, false)]
    public void A_shield_made_askew_is_turned_until_its_back_lies_on_the_wall(float turn, bool isFlush)
    {
        var said = Placement(Shield, new(0, Half - 6, 150), z: turn);
        if (isFlush) Assert.Null(said); else Assert.Contains("10 degrees askew", said);
    }

    /// Both hang 20 units from the wall.
    [Fact]
    public void A_banner_on_its_post_may_hang_further_from_the_wall_than_a_painting()
    {
        var place = new Vector3(0, Half - 22, 150);
        Assert.Null(Placement(Banner, place));
        Assert.Contains("hangs in the air", Placement(Painting, place));
    }

    [Theory]
    [InlineData(0, Half - 2, 150, true)] // On the wall.
    [InlineData(0, 0, Ceiling, true)] // From the ceiling.
    [InlineData(0, 0, Ceiling - 30, false)]
    public void Moss_hangs_from_a_wall_or_from_the_ceiling(float x, float y, float height, bool held)
    {
        if (held) Assert.Null(Placement(Moss, new(x, y, height)));
        else Assert.Contains("hangs in the air", Placement(Moss, new(x, y, height)));
    }

    [Fact]
    public void A_painting_that_faces_the_wall_is_refused() => Assert.NotNull(Placement(Painting, new(0, Half - 2, 150), z: 180));

    [Theory]
    [InlineData(0, 0, 1, 0)] // Lies on the floor.
    [InlineData(0, Half - 1, 150, 90)] // Flat against the wall.
    public void A_sword_on_its_flat_side_is_fine(float x, float y, float height, float turn) => Assert.Null(Placement(Sword, new(x, y, height), x: turn));

    [Fact]
    public void A_sword_in_the_middle_of_the_room_hangs_in_the_air() => Assert.Contains("hangs in the air", Placement(Sword, new(0, 0, 150)));

    [Theory]
    [InlineData(Ceiling, true)]
    [InlineData(Ceiling - 50, false)]
    public void A_chandelier_needs_a_ceiling(float height, bool isHeld) => Assert.Equal(isHeld, Placement(Chandelier, new(0, 0, height)) == null);

    [Theory]
    [InlineData(0, 0, "is inside")] // In the middle of the block.
    [InlineData(60, 0, null)] // Next to it.
    [InlineData(0, 120, null)] // On top of it.
    public void A_piece_may_not_be_sunk_into_another(float x, float height, string problem)
    {
        var room = Room().Append(Fixed(new(-50, -50, 0), new(50, 50, 120))).Append(Piece(Shelf, new(x * 2, 0, height)));
        var found = new PlacementCheck(room.ToList(), Seen).Problems().SingleOrDefault();
        if (problem == null) Assert.Null(found); else Assert.Contains(problem, found);
    }

    [Fact]
    public void A_piece_may_not_cover_what_the_castle_put_there()
    {
        var room = Room().Append(Fixed(new(-5, -5, 0), new(5, 5, 10))).Append(Piece(Shelf, new(0, 0, 0)));
        Assert.Contains("covers wall", new PlacementCheck(room.ToList(), Seen).Problems().Single());
    }

    /// The pieces of a suit lie in one another, and a coat ends above the ground.
    [Fact]
    public void A_suit_on_its_stand_is_fine_as_long_as_it_is_upright()
    {
        var room = Room().Append(Piece(Coat, new(0, 0, 0))).Append(Piece(Coat, new(0, 0, 0)) with { Id = "another" });
        Assert.Empty(new PlacementCheck(room.ToList(), Seen).Problems());
        Assert.Contains("leans", Placement(Coat, new(0, 0, 40), y: 90));
    }

    /// The rib of a vault is a sheet: nothing is inside it.
    [Theory]
    [InlineData(0, "cut: ")]
    [InlineData(40, null)]
    public void A_suit_is_not_cut_by_what_stands_around_it(float x, string problem)
    {
        var sheet = Fixed(new(x - 0.1f, -100, 0), new(x + 0.1f, 100, 200));
        var found = new PlacementCheck(Room().Append(sheet).Append(Piece(Coat, new(-5, 0, 0))).ToList(), Seen).Problems().SingleOrDefault();
        if (problem == null) Assert.Null(found); else Assert.Contains(problem, found);
    }

    [Fact]
    public void Nothing_holds_a_flame() => Assert.Null(Placement(Flame, new(0, 0, 150)));

    [Fact]
    public void A_model_that_nobody_has_looked_at_is_refused() => Assert.Contains("nobody has looked at", Placement(@"meshes\new.nif", new(0, 0, 0)));

    /// <summary>The trigger of a shield plaque has a review, and no triangle at all.</summary>
    [Fact]
    public void A_piece_without_any_triangle_is_not_judged_against_a_wall()
    {
        var trigger = Piece(Painting, new(0, 0, 150)) with { Mesh = MiniModels.MeshOf([]) };
        Assert.Empty(trigger.Body);
        Assert.Empty(new PlacementCheck(Room().Append(trigger).ToList(), Seen).Problems());
    }

    [Fact]
    public void Pieces_of_the_castle_are_not_judged() =>
        Assert.Empty(new PlacementCheck(Room().Append(Piece(Shelf, new(0, 0, 90)) with { IsOurs = false }).ToList(), Seen).Problems());

    [Fact]
    public void A_piece_is_judged_once()
    {
        var check = new PlacementCheck(Room().Append(Piece(Shelf, new(0, 0, 90))).ToList(), Seen);
        var known = new HashSet<string>();
        Assert.Single(check.Problems(known));
        Assert.Empty(check.Problems(known));
    }

    [Theory]
    [InlineData(90, true)]
    [InlineData(0, false)]
    public void What_the_castle_lets_float_may_be_replaced(float height, bool isAccepted)
    {
        var place = new Vector3(0, 0, height);
        var castle = new PlacementCheck(Room().Append(Piece(Shelf, place) with { IsOurs = false }).ToList(), Seen);
        var accepted = castle.Accepted(new[] { place, new Vector3(1, 1, 1) });
        Assert.Equal(isAccepted ? new[] { place } : Array.Empty<Vector3>(), accepted);
        Assert.Empty(new PlacementCheck(Room().Append(Piece(Shelf, place)).ToList(), Seen).Problems(accepted: accepted));
    }

    [Theory]
    [InlineData(.3f, true)]
    [InlineData(2, false)]
    public void What_replaces_a_floating_piece_may_lie_a_little_higher(float lift, bool isAccepted)
    {
        var castle = new PlacementCheck(Room().Append(Piece(Shelf, new(0, 0, 90)) with { IsOurs = false }).ToList(), Seen);
        var ours = new Vector3(0, 0, 90 + lift);
        var problems = new PlacementCheck(Room().Append(Piece(Shelf, ours)).ToList(), Seen).Problems(accepted: castle.Accepted(new[] { ours }));
        Assert.Equal(isAccepted, !problems.Any());
    }

    [Fact]
    public void A_chain_may_end_between_two_blocks_of_a_ceiling()
    {
        var room = Room().Where((_, i) => i != 1).Append(Fixed(new(-Half, -Half, Ceiling), new(-1, Half, Ceiling + 20))).Append(Fixed(new(1, -Half, Ceiling), new(Half, Half, Ceiling + 20)));
        Assert.Empty(new PlacementCheck(room.Append(Piece(Chandelier, new(0, 0, Ceiling))).ToList(), Seen).Problems());
    }

    [Fact]
    public void A_shelf_near_the_door_is_within_reach() => Assert.Empty(Reach(Piece(Shelf, new(0, 200, 0))));

    [Fact]
    public void A_room_without_a_door_may_only_be_empty()
    {
        Assert.Empty(ReachCheck.Problems(Room().ToList(), Room().ToList(), []));
        var room = Room().Append(Piece(Shelf, new(0, 200, 0))).ToList();
        Assert.Contains("cannot walk from any of its doors", ReachCheck.Problems(room, room, []).Distinct().Single());
    }

    [Fact]
    public void A_shelf_behind_a_wall_is_out_of_reach()
    {
        var wall = Fixed(new(-Half, 250, 0), new(Half, 260, Ceiling));
        Assert.Contains("out of reach", Assert.Single(Reach(Piece(Shelf, new(0, 380, 0)), wall)));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Boards_may_hide_a_shelf_until_they_are_bought_away(bool stay, int problems)
    {
        // The player walks around them, but not behind.
        var room = Room().Append(Piece(Shelf, new(0, 385, 0))).ToList();
        var boards = Fixed(new(-60, 330, 0), new(60, 340, Ceiling)) with { Id = "000002" };
        var before = room.Append(boards).Append(Fixed(new(-70, 330, 0), new(-60, Half, Ceiling))).Append(Fixed(new(60, 330, 0), new(70, Half, Ceiling))).ToList();
        Assert.Equal(problems, ReachCheck.Problems(before, stay ? before : before.Where(p => p != boards).ToList(), new[] { Door }).Distinct().Count());
    }

    /// Two leaves with a seam between them, against the wall at the end of a passage: aiming at the middle of the door meets the wall.
    [Fact]
    public void A_double_door_against_a_wall_is_within_reach()
    {
        var leaves = Solid.Box(new(-57, -1, 3), new(-3, 1, 184)).Concat(Solid.Box(new(3, -1, 3), new(57, 1, 184))).ToArray();
        var door = new Piece("000001", "door", @"meshes\door.nif", new(Array.Empty<MeshPart>(), leaves), new(0, Half - 4, 0), Matrix4x4.Identity, 1, true, true, true);
        Assert.Empty(Reach(door, Fixed(new(-90, 200, 0), new(-70, Half, Ceiling)), Fixed(new(70, 200, 0), new(90, Half, Ceiling))));
    }

    [Fact]
    public void A_shelf_on_a_step_too_high_to_climb_is_out_of_reach()
    {
        var dais = Fixed(new(-Half, 150, 0), new(Half, Half, 200));
        Assert.Contains("out of reach", Assert.Single(Reach(Piece(Shelf, new(0, 385, 200)), dais)));
    }

    [Fact]
    public void A_shelf_without_collision_cannot_be_used()
    {
        var shelf = Piece(Shelf, new(0, 200, 0));
        Assert.Contains("cannot be used", Assert.Single(Reach(shelf with { Mesh = shelf.Mesh with { Collision = Array.Empty<Vector3>() } })));
    }

    /// models.json and each file of the models folder beside it, by their own author.
    public static TheoryData<string> ModelFiles()
    {
        var folder = Path.Combine(Repository.Tools, "scenery");
        var files = new TheoryData<string> { "models.json" };
        if (Directory.Exists(Path.Combine(folder, Reviews.Folder)))
            foreach (var file in Directory.GetFiles(Path.Combine(folder, Reviews.Folder), "*.json").Order(StringComparer.Ordinal)) files.Add(Path.GetRelativePath(folder, file));
        return files;
    }

    [Theory]
    [MemberData(nameof(ModelFiles))]
    public void Every_reviewed_model_reads_as_a_sound_line(string name)
    {
        var file = Path.Combine(Repository.Tools, "scenery", name);
        var reviews = Reviews.Load(Path.Combine(Repository.Tools, "scenery", "models.json"));
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
        var names = json.RootElement.EnumerateObject().Select(p => p.Name).ToList();
        Assert.Equal(names.Distinct(), names);
        Assert.All(names, n => Assert.Equal(GameFiles.ModelPath(n), n));
        Assert.All(names.Select(n => (Name: n, Review: reviews[n])), r =>
        {
            Assert.True(r.Review.FrontAxis != null || r.Review.Mount is not (Mount.Wall or Mount.Flat), $"{r.Name} needs a front");
            Assert.True(r.Review.UpAxis == null || r.Review.FrontAxis is not { } front || Vector3.Dot(front, r.Review.UpAxis.Value) == 0, $"{r.Name}: front and up on the same axis");
        });
    }

    static string Placement(string model, Vector3 at, float x = 0, float y = 0, float z = 0) =>
        new PlacementCheck(Room().Append(Piece(model, at, x, y, z)).ToList(), Seen).Problems().SingleOrDefault();

    static IReadOnlyList<string> Reach(params Piece[] pieces) => new ReachCheck(Room().Concat(pieces).ToList()).Problems(new[] { Door }).ToList();

    static Piece Piece(string model, Vector3 at, float x = 0, float y = 0, float z = 0) =>
        new("000001", Path.GetFileNameWithoutExtension(model), model, Models[model], at, CastleScenery.Piece.Rotation(Radians(x), Radians(y), Radians(z)), 1, true, true, false);

    static float Radians(float degrees) => degrees * MathF.PI / 180;

    static IEnumerable<Piece> Room()
    {
        const float Thick = 20;
        yield return Fixed(new(-Half, -Half, -Thick), new(Half, Half, 0));
        yield return Fixed(new(-Half, -Half, Ceiling), new(Half, Half, Ceiling + Thick));
        yield return Fixed(new(-Half - Thick, -Half, 0), new(-Half, Half, Ceiling));
        yield return Fixed(new(Half, -Half, 0), new(Half + Thick, Half, Ceiling));
        yield return Fixed(new(-Half, -Half - Thick, 0), new(Half, -Half, Ceiling));
        yield return Fixed(new(-Half, Half, 0), new(Half, Half + Thick, Ceiling));
    }

    static Piece Fixed(Vector3 low, Vector3 high) => new("", "wall", "", Block(low, high), Vector3.Zero, Matrix4x4.Identity, 1, false, false, false);

    static Mesh Block(Vector3 low, Vector3 high) => Blocks((low, high));

    static Mesh Blocks(params (Vector3 Low, Vector3 High)[] boxes)
    {
        var corners = boxes.SelectMany(b => Solid.Box(b.Low, b.High)).ToArray();
        return new(new[] { new MeshPart("block", corners, new Vector2[corners.Length], Enumerable.Repeat(Vector3.One, corners.Length).ToArray(), "", false, false) }, corners);
    }
}
