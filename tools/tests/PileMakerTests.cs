using System.Numerics;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Noggog;
using Xunit;

namespace CastleTests;

/// <summary>Piles on the stands of <c>showroom.json</c>, with block models: whatever an element brings, its stand shows it well.</summary>
public class PileMakerTests
{
    const string Banner = @"meshes\banner.nif", Statue = @"meshes\statue.nif", Lamp = @"meshes\lamp.nif", Rug = @"meshes\rug.nif", Cup = @"meshes\cup.nif", Unseen = @"meshes\unseen.nif",
        Corner = @"meshes\roomcorner.nif", Wall = @"meshes\roomwall.nif", Pillar = @"meshes\pillar.nif", Slab = @"meshes\slab.nif", Flame = @"meshes\flame.nif", Tower = @"meshes\tower.nif", Tusk = @"meshes\tusk.nif", Cloth = @"meshes\cloth.nif", Rack = @"meshes\rack.nif", Bay = @"meshes\bay.nif", Rail = @"meshes\rail.nif", Drape = @"meshes\drape.nif", Beam = @"meshes\beam.nif", Post = @"meshes\post.nif", Pipe = @"meshes\pipe.nif", Bowl = @"meshes\firepot.nif", Crystal = @"meshes\crystal.nif", Chain = @"meshes\chain.nif",
        Skull = @"meshes\skull.nif", Desk = @"meshes\desk.nif", Table = @"meshes\table.nif", EndTable = @"meshes\endtable.nif", Dais = @"meshes\dais.nif", Ledger = @"meshes\ledger.nif", Floor = @"meshes\floor.nif";

    const string EastWall = @"meshes\eastwall.nif", WestWall = @"meshes\westwall.nif", Thin = @"meshes\thincloth.nif";

    const string Bunch = @"meshes\plants\hangingsage.nif", Crossbar = @"meshes\crossbarbanner.nif", Panel = @"meshes\panelwall.nif", Pelt = @"meshes\pelt.nif", Thinpost = @"meshes\thinpost.nif", Trophy = @"meshes\trophy.nif", Stones = @"meshes\stonewall.nif";

    static readonly Showroom Room = Showroom.Read();

    /// <summary>The furniture of the stands, then one model of each kind.</summary>
    internal static readonly (string Path, Vector3[] Corners, Review Review)[] Known =
    [
        (Banner, Block(new(-40, -2, -160), new(40, 2, 0)), new(Mount.Wall, "-Y")),
        (Statue, Block(new(-30, -30, 0), new(30, 30, 200)), new(Mount.Stands, "+X")),
        (Lamp, Block(new(-50, -50, -120), new(50, 50, 0)), new(Mount.Ceiling)),
        (Tusk, [.. Block(new(-50, -10, 0), new(-20, 10, 150)), .. Block(new(-20, -10, 130), new(50, 10, 160))], new(Mount.Stands)),
        (Cloth, Block(new(-70, -8, -250), new(70, 8, 0)), new(Mount.Hung)),
        (Rug, Block(new(-60, -130, 0), new(60, 130, 2)), new(Mount.Wall, "+Z", null)),
        (Cup, Block(new(-6, -6, 0), new(6, 6, 14)), new(Mount.Stands)),
        (Unseen, Block(new(-30, -30, 0), new(30, 30, 60)), null),
        (Corner, [.. Block(new(-256, -256, -8), new(256, 256, 0)), .. Block(new(240, -256, 0), new(256, 256, 500)), .. Block(new(-256, -256, 0), new(256, -240, 500))], new(Mount.Room)),
        (Wall, [.. Block(new(-256, -256, -8), new(256, 256, 0)), .. Block(new(-256, -256, 0), new(-240, 256, 500))], new(Mount.Room)),
        (Pillar, Block(new(-30, -30, 0), new(30, 30, 500)), new(Mount.Room)),
        (Slab, Block(new(-256, -256, -8), new(256, 256, 0)), new(Mount.Room)),
        (Tower, Block(new(-900, -900, 0), new(900, 900, 5000)), new(Mount.Stands)),
        (Desk, Block(new(-44, -49, 0), new(44, 12, 63.5f)), new(Mount.Stands)),
        (Table, Block(new(-83, -60, 0), new(83, 60, 64.6f)), new(Mount.Stands)),
        (EndTable, Block(new(-20, -20, 0), new(20, 20, 63.5f)), new(Mount.Stands)),
        (Dais, Block(new(-186, -186, -40), new(186, 186, 0)), new(Mount.Room)),
        (Rail, MiniSupports.Rail, new(Mount.Room)), (Drape, Block(new(-400, -50, -280), new(400, 50, 0)), new(Mount.Ceiling)), (Beam, Block(new(-128, -16, -16), new(128, 16, 16)), new(Mount.Hung)), (Post, Block(new(-22, -22, 0), new(22, 22, 441)), new(Mount.Stands)),
        (Chain, Block(new(-6, -6, -200), new(6, 6, 0)), new(Mount.Ceiling)), (Pipe, Block(new(-192, -55, -55), new(577, 55, 55)), new(Mount.Span, null, null)), (Bowl, Block(new(-30, -30, 0), new(30, 30, 70)), new(Mount.Stands)),
        (Rack, MiniSupports.Rack, new(Mount.Stands)), (Bay, MiniSupports.Bay, new(Mount.Room)),
        (Ledger, Block(new(-20, -14, 0), new(20, 14, 6)), new(Mount.Stands)),
        (Skull, [.. Block(new(-40, -30, 40), new(40, 30, 160)), .. Block(new(-6, -6, 0), new(6, 6, 40))], new(Mount.Hung, null, null)),
        (Crystal, Block(new(-131, -76, -19), new(115, 94, 112)), new(Mount.Stands)),
        (Flame, Block(new(-8, -8, 0), new(8, 8, 20)), new(Mount.Free)),
        (Bunch, Block(new(-13, -57, -16), new(14, 15, 5)), new(Mount.Hung, null, null)), (Crossbar, [.. Block(new(-110, -10, 0), new(110, 10, 20)), .. Block(new(-60, -4, -62), new(60, 4, 0))], new(Mount.Room)),
        (Panel, Block(new(-8, -128, 0), new(8, 128, 248)), new(Mount.Room, "-X")),
        (Pelt, Block(new(-95, -7, -96), new(95, 0, 96)), new(Mount.Wall, "-Y")), (Stones, Block(new(-34, -110, 0), new(34, 110, 280)), new(Mount.Room, "-X")), (Thinpost, Block(new(-20, -20, 0), new(20, 20, 236)), new(Mount.Room)), (Trophy, Block(new(-33, -40, -45), new(33, 0, 45)), new(Mount.Wall, "-Y")),
        (Floor, Block(new(-4000, -4000, -20), new(4000, 4000, 0)), new(Mount.Room)),
        (Thin, Block(new(-16, -4, -144), new(16, 0, 112)), new(Mount.Wall, "-Y")), (EastWall, Block(new(128, -112, 0), new(160, 112, 332)), new(Mount.Room, "-X")), (WestWall, Block(new(128, -112, 0), new(160, 112, 332)), new(Mount.Room, "+X")),
    ];

    static readonly StandModels Models = MiniModels.Of(Known);

    static Vector3[] Block(Vector3 low, Vector3 high) => Solid.Box(low, high).ToArray();

    static PileSource Source(string model, int count = 1, bool lies = false) => new(FormKey.Null, model, model, count, lies, 1);

    static Piece Put(string model, P3Float at, float turn = 0, float scale = 1) =>
        new(model, Path.GetFileNameWithoutExtension(model), model, Models.Meshes[model], new(at.X, at.Y, at.Z), Piece.Rotation(0, 0, turn), scale, true, false, false);

    internal static IReadOnlyList<Piece> Around(Stand stand)
    {
        var ledger = stand.LedgerAt(Room.Origin);
        var furniture = stand.Display switch { Display.Dais => EndTable, Display.Table => Table, _ => Desk };
        var pieces = new List<Piece> { Put(Floor, Room.Origin), Put(Ledger, ledger.Position, ledger.Rotation.Z, stand.LedgerScale), Put(furniture, Room.Origin + stand.Furniture.Position, stand.Furniture.Rotation.Z) };
        void Add(string model, float x, float y, float z, float scale = 1) => pieces.Add(Put(model, Room.Origin + stand.Position + Geometry.Rotated(new P3Float(x, y, z), stand.Rotation), stand.Rotation.Z, scale));
        float size = stand.IsOnWall ? 1 : .83f;
        if (stand.Display == Display.Dais) Add(Dais, 0, stand.Back - 187 * size, 10, size);
        if (stand.Display == Display.Table) foreach (int side in new[] { -1, 1 }) Add(EndTable, side * 128, 0, 0);
        if (stand.IsOnWall) Add(Bay, 0, stand.Back, 0);
        if (stand.Rack > 0) Add(stand.IsOnWall ? Rail : Rack, 0, stand.Back - (stand.IsOnWall ? 44 : 0), stand.IsOnWall ? stand.Rack : 0);
        return pieces;
    }

    static PileMaker On(int stand) => new(Models, Room.Stands[stand - 1], Room.Origin, Around(Room.Stands[stand - 1]));

    static IReadOnlyList<PiledPiece> Fill(int stand, params PileSource[] sources) => On(stand).Fill(sources);

    /// <summary>What stands there once filled: the furniture, the wall behind it, and the pile.</summary>
    static IReadOnlyList<Piece> Filled(int stand, IReadOnlyList<PiledPiece> made) => [.. Around(Room.Stands[stand - 1]), .. made.Select(PieceOf)];

    static IEnumerable<string> Problems(IReadOnlyList<Piece> pieces) => new PlacementCheck(pieces, Models.Reviews).Problems();

    static Piece PieceOf(PiledPiece p) => new(p.Number.ToString(), "", p.Source.Model, Models.Meshes[p.Source.Model], p.Position, Piece.Rotation(p.Turn.X, p.Turn.Y, p.Turn.Z), p.Scale, true, false, false, Parent: "pile");

    /// <summary>One stand of each kind and of each side of the room.</summary>
    public static TheoryData<int> Sides => new(1, 3, 5, 8, 12, 14, 17, 18, 20, 21, 27, 29, 30);

    [Theory, MemberData(nameof(Sides))]
    public void A_pile_holds_on_its_stand_and_shows_its_front(int number)
    {
        var stand = Room.Stands[number - 1];
        var made = Fill(number, Source(Banner, 9), Source(Statue, 2), Source(Lamp, 3), Source(Rug, 4, lies: true), Source(Cup, 20));

        Assert.True(made.Count >= PileMaker.Poor, $"{made.Count}");
        Assert.Equal(stand.IsOnWall, made.Any(p => p.Source.Model == Banner));
        Assert.Equal(stand.Rack > 0, made.Any(p => p.Source.Model == Lamp));
        if (!stand.IsOnWall || stand.Rack == 0) Assert.Contains(made, p => p.Source.Model == Statue);
        Assert.Empty(Problems(Filled(number, made)));
        var visitor = Vector3.TransformNormal(-Vector3.UnitY, Piece.Rotation(0, 0, stand.Rotation.Z));
        foreach (var piece in made)
        {
            var (low, high) = Solid.Bounds(PieceOf(piece).Body);
            var box = new Geometry.Footprint(new(low.X, low.Y, low.Z), new(high.X, high.Y, high.Z));
            Assert.True(stand.Holds(box, Room.Origin), $"{piece} leaves its box");
            // People walk over the rugs only.
            Assert.True(piece.Source.Model == Rug || Showroom.Inside(box, stand.BuiltIn(Room.Origin)), $"{piece} stands in the way");
            if (piece.Source.Model is Banner or Statue)
                Assert.True(Vector3.Dot(Vector3.TransformNormal(Models.Reviews[piece.Source.Model].FrontAxis.Value, PieceOf(piece).Turn), visitor) > 0.99f, $"{piece} turns its back");
        }
    }

    [Theory, MemberData(nameof(Sides))]
    public void Nothing_covers_the_ledger(int number)
    {
        var stand = Room.Stands[number - 1];
        var ledger = stand.LedgerAt(Room.Origin).Position;
        var towards = Vector3.TransformNormal(-Vector3.UnitY, Piece.Rotation(0, 0, stand.Rotation.Z));
        var pile = new Space(Fill(number, Source(Statue, 9), Source(Cup, 50), Source(Tower)).Select((p, i) => (i, PieceOf(p).Body)));
        foreach (float height in new[] { 8f, 20, 40 })
            Assert.True(float.IsInfinity(pile.Cast(new Vector3(ledger.X, ledger.Y, ledger.Z + height), towards).Distance), $"at {height}");
    }

    /// <summary>Nor stands before it, at any height that the visitor would not step over.</summary>
    [Theory, MemberData(nameof(Sides))]
    public void Nothing_stands_where_the_ledger_is_read(int number)
    {
        var stand = Room.Stands[number - 1];
        var ledger = stand.LedgerAt(Room.Origin).Position;
        var back = Matrix4x4.Transpose(Piece.Rotation(0, 0, stand.Rotation.Z));
        foreach (var made in Fill(number, Source(Statue, 9), Source(Cup, 50), Source(Tower), Source(Rug, 3, lies: true)))
        {
            var (low, high) = Solid.Bounds(PieceOf(made).Body.Select(p => Vector3.Transform(p - new Vector3(ledger.X, ledger.Y, 0), back)));
            Assert.False(low.X < 40 && high.X > -40 && low.Y < -40 && high.Z > 14 && low.Z < 150, $"{made} from {low} to {high}");
        }
    }

    static bool Lies(PiledPiece rug) => MathF.Abs(Vector3.TransformNormal(Vector3.UnitZ, PieceOf(rug).Turn).Z) > 0.9f;

    /// <summary>A stand of nothing but rugs shows some of them upright, on the wall.</summary>
    [Fact]
    public void Rugs_hang_on_the_wall_too()
    {
        var made = Fill(6, Source(Rug, 9, lies: true), Source(Rug, 4, lies: true) with { Skin = "other" });
        Assert.True(made.Count(p => !Lies(p)) >= 2 && made.Any(Lies), string.Join(", ", made.Select(Lies)));
        Assert.Empty(Problems(Filled(6, made)));
        Assert.All(Fill(6, Source(Rug, 9, lies: true), Source(Banner)).Where(p => p.Source.Model == Rug), p => Assert.True(Lies(p)));
        Assert.All(Fill(3, Source(Rug, 9, lies: true)), p => Assert.True(Lies(p)));
    }

    /// <summary>One sees the whole room from its door: in its middle, only the rack of the lamps is taller than the furniture.</summary>
    [Fact]
    public void Nothing_tall_stands_in_the_middle_of_the_room()
    {
        foreach (var (stand, number) in Room.Stands.Select((s, i) => (s, i + 1)).Where(s => !s.s.IsOnWall && s.s.Rack == 0))
            Assert.All(Fill(number, Source(Tower, 3), Source(Statue, 3), Source(Pillar, 3)), p => Assert.True(Solid.Bounds(PieceOf(p).Body).High.Z <= 143, $"{stand.Key}: {p}"));
        Assert.Equal(2, Room.Stands.Count(s => s.Rack > 0 && !s.IsOnWall));
    }

    /// <summary>A cup on the floor looks lost: small things stay on the furniture.</summary>
    [Theory, MemberData(nameof(Sides))]
    public void Small_things_are_not_left_on_the_floor(int number) =>
        Assert.All(Fill(number, Source(Statue), Source(Cup, 50)).Where(p => p.Source.Model == Cup), p => Assert.True(PieceOf(p).Position.Z > 60, $"{p}"));

    /// <summary>What stands on one side stands on the other: two tusks lean towards each other.</summary>
    [Theory, InlineData(21), InlineData(12), InlineData(29)]
    public void Two_tusks_make_an_arch(int number)
    {
        var stand = Room.Stands[number - 1];
        var back = Matrix4x4.Transpose(Piece.Rotation(0, 0, stand.Rotation.Z));
        var origin = Room.Origin + stand.Position;
        var tusks = Fill(number, Source(Tusk, 2)).Select(p => PieceOf(p).Body.Select(v => Vector3.Transform(v - new Vector3(origin.X, origin.Y, origin.Z), back)).ToList())
            .Select(points => (Middle: points.Average(p => p.X), Lean: points.Where(p => p.Z > points.Max(q => q.Z) - 5).Average(p => p.X) - points.Where(p => p.Z < points.Min(q => q.Z) + 5).Average(p => p.X)))
            .Where(t => MathF.Abs(t.Middle) > 40).ToList();
        Assert.True(tusks.Count >= 2);
        Assert.All(tusks, t => Assert.True(t.Middle * t.Lean < 0, $"{t}"));
        Assert.Equal(0, tusks.Take(2).Sum(t => t.Middle), 2f);
    }

    /// <summary>A drape as wide as a hall hangs from the rail of a wall, from pier to pier.</summary>
    [Fact]
    public void A_drape_hangs_under_the_rail_of_a_wall()
    {
        int number = Array.FindIndex(Room.Stands, s => s.IsOnWall && s.Rack > 0) + 1;
        var made = Fill(number, Source(Drape, 8), Source(Statue));
        var (low, high) = Solid.Bounds(PieceOf(Assert.Single(made, p => p.Source.Model == Drape)).Body);
        Assert.InRange(MathF.Max(high.X - low.X, high.Y - low.Y), 200, 304);
        Assert.Empty(Problems(Filled(number, made)));
    }

    /// <summary>A beam lies on two posts of the same height, or stays away: on the floor it would look dropped.</summary>
    [Fact]
    public void A_beam_crowns_two_posts()
    {
        var made = Fill(21, Source(Post, 4), Source(Beam, 9));
        Assert.True(PieceOf(Assert.Single(made, p => p.Source.Model == Beam)).Position.Z > 200);
        Assert.Empty(Problems(Filled(21, made)));
        Assert.DoesNotContain(Fill(12, Source(Beam, 9), Source(Statue)), p => p.Source.Model == Beam);
    }

    /// <summary>A pipe stands upright by the wall, and never lies about.</summary>
    [Fact]
    public void Pipes_stand_by_the_wall_in_pairs()
    {
        var made = Fill(21, Source(Pipe, 18), Source(Statue));
        Assert.Equal(2, made.Count(p => p.Source.Model == Pipe && Solid.Bounds(PieceOf(p).Body) is var (low, high) && high.Z - low.Z > 200));
        Assert.Empty(Problems(Filled(21, made)));
        Assert.DoesNotContain(Fill(12, Source(Pipe, 18), Source(Statue)), p => p.Source.Model == Pipe);
    }

    /// <summary>A trophy behind a tall piece hangs on the wall or is left out: it never hangs on the piece.</summary>
    [Fact]
    public void Nothing_hangs_on_what_stands_before_the_wall()
    {
        var stand = Room.Stands[20];
        foreach (var made in new[] { Fill(21, Source(Statue, 9), Source(Banner)), Fill(21, Source(Tusk, 9), Source(Banner), Source(Statue)), Fill(21, Source(Skull, 9) with { Choice = 0 }, Source(Banner), Source(Statue)) })
            Assert.All(made.Where(p => p.Source.Model == Banner), p => Assert.InRange(Room.Origin.X + stand.Position.X + stand.Back - p.Position.X, 0, 40));
    }

    /// <summary>An element of large crystals alone: its table shows three of them all the same, smaller than another stand would.</summary>
    [Theory, InlineData(16), InlineData(18), InlineData(20)]
    public void A_table_shows_three_pieces_of_a_single_large_model(int number)
    {
        var made = Fill(number, Source(Crystal));
        Assert.True(made.Count >= 3, $"{made.Count} pieces");
        Assert.Empty(Problems(Filled(number, made)));
    }

    /// <summary>The lamp that it bears in the castle is another piece.</summary>
    [Fact]
    public void A_chain_does_not_end_in_the_air() => Assert.All(Fill(5, Source(Chain, 40), Source(Lamp), Source(Statue)), p => Assert.NotEqual(Chain, p.Source.Model));

    /// <summary>Every theme has bowls and candelabra: the stands would all look the same.</summary>
    [Fact]
    public void One_bowl_is_enough_beside_what_tells_the_element()
    {
        var bowl = Source(Bowl, 30) with { Choice = 0 };
        Assert.Single(Fill(12, bowl, Source(Statue), Source(Tusk), Source(Cup)), p => p.Source.Model == Bowl);
        Assert.True(Fill(12, bowl).Count(p => p.Source.Model == Bowl) >= 3);
    }

    /// <summary>What hangs in the middle keeps one on each side.</summary>
    [Fact]
    public void A_wall_is_filled_evenly()
    {
        var made = Fill(11, Source(Banner, 9)).Where(p => p.Source.Model == Banner).ToList();
        Assert.True(made.Count >= 3);
        Assert.Equal(0, made.Sum(p => p.Position.Y - Room.Origin.Y - Room.Stands[10].Position.Y), 1f);
    }

    /// <summary>An element that only lights the lamps of the castle again hangs those of its theme: the posts would hold nothing.</summary>
    [Fact]
    public void The_arms_of_a_rack_are_never_bare()
    {
        var made = On(8).Fill([Source(Statue, 4), Source(Tusk), Source(Cup), Source(Skull)], [Source(Lamp, 3)]);
        Assert.Contains(made, p => p.Source.Model == Lamp);
        Assert.Empty(Problems(Filled(8, made)));
    }

    /// <summary>A sconce of the room that hangs badly is for the audit to tell, not a reason to leave the stand beside it empty.</summary>
    [Fact]
    public void What_is_wrong_with_the_room_does_not_empty_a_stand()
    {
        var stand = Room.Stands[9];
        var loose = Put(Banner, Room.Origin + stand.Position + new P3Float(0, 0, 330));
        var made = new PileMaker(Models, stand, Room.Origin, [.. Around(stand), loose]).Fill([Source(Banner, 9), Source(Statue)]);
        Assert.True(made.Count >= PileMaker.Poor);
    }

    /// <summary>Nothing holds it upright on a floor.</summary>
    [Fact]
    public void Cloth_that_hung_from_a_beam_does_not_stand() => Assert.All(Fill(21, Source(Cloth, 9), Source(Statue)), p => Assert.Equal(Statue, p.Source.Model));

    /// <summary>With its cloth, a beam is no longer thin: it stood beside a desk on that cloth, like a hammock.</summary>
    [Fact]
    public void A_beam_with_its_cloth_does_not_stand_beside_a_desk()
    {
        Assert.All(Room.Stands.Select((s, i) => (s, i + 1)).Where(s => s.s.Display != Display.Dais), s => Assert.DoesNotContain(Fill(s.Item2, Source(Crossbar, 9), Source(Statue)), p => p.Source.Model == Crossbar));
        Assert.Contains(Fill(12, Source(Pillar, 9)), p => p.Source.Model == Pillar);
    }

    /// <summary>Lying on a floor or on a table, they look dropped. A skull does lie there.</summary>
    [Theory, MemberData(nameof(Sides))]
    public void Herbs_tied_to_dry_do_not_lie_about(int number) =>
        Assert.DoesNotContain(Fill(number, Source(Bunch, 9) with { Choice = 0 }, Source(Skull), Source(Statue)), p => p.Source.Model == Bunch);

    /// <summary>The neck of the pelt came out over the rail of the panel.</summary>
    [Theory, InlineData(21), InlineData(25), InlineData(27)]
    public void What_hangs_on_a_panel_stays_under_its_rail(int number)
    {
        var made = Fill(number, Source(Panel), Source(Pelt, 3));
        float top = Solid.Bounds(PieceOf(Assert.Single(made, p => p.Source.Model == Panel)).Body).High.Z;
        var pelts = made.Where(p => p.Source.Model == Pelt).ToList();
        Assert.NotEmpty(pelts);
        Assert.All(pelts, p => Assert.True(Solid.Bounds(PieceOf(p).Body).High.Z < top - 10, $"{p} under {top}"));
    }

    /// <summary>A trophy hung half beside its post. On the wall behind the post, it holds.</summary>
    [Theory, InlineData(21), InlineData(25), InlineData(27)]
    public void Nothing_hangs_on_a_post_that_is_thinner(int number)
    {
        var stand = Room.Stands[number - 1];
        var back = Matrix4x4.Transpose(Piece.Rotation(0, 0, stand.Rotation.Z));
        (Vector3 Low, Vector3 High) Box(PiledPiece p) => Solid.Bounds(PieceOf(p).Body.Select(v => Vector3.Transform(v, back)));
        var made = Fill(number, Source(Stones), Source(Thinpost, 4), Source(Trophy, 9));
        var posts = made.Where(p => p.Source.Model == Thinpost).Select(Box).ToList();
        Assert.Equal(2, posts.Count);
        foreach (var trophy in made.Where(p => p.Source.Model == Trophy).Select(Box))
            Assert.DoesNotContain(posts, post => trophy.High.Y < post.High.Y && trophy.Low.X < post.High.X && post.Low.X < trophy.High.X);
    }

    [Fact]
    public void What_the_theme_file_chose_comes_first()
    {
        Assert.Equal(Statue, Fill(12, Source(Tusk), Source(Statue))[0].Source.Model);
        Assert.Equal(Tusk, Fill(12, Source(Tusk) with { Choice = 0 }, Source(Statue))[0].Source.Model);
    }

    /// <summary>What hung on a chain lies down, instead of standing on its tip.</summary>
    [Fact]
    public void A_skull_lies_down()
    {
        foreach (int number in new[] { 12, 25 })
        {
            var made = Fill(number, Source(Skull));
            Assert.NotEmpty(made);
            Assert.All(made, p => Assert.True(MathF.Abs(Vector3.TransformNormal(Vector3.UnitZ, Piece.Rotation(p.Turn.X, p.Turn.Y, p.Turn.Z)).Z) < 0.1f, $"{p}"));
        }
    }

    /// <summary>Two themes that bring the same things do not show the same ones.</summary>
    [Fact]
    public void What_another_theme_shows_comes_last()
    {
        var sources = Enumerable.Range(0, 12).Select(i => Source(i < 6 ? Statue : Cup, 12 - i) with { Skin = $"{i:00}" }).ToArray();
        IReadOnlyList<PiledPiece> Pile(IReadOnlySet<string> elsewhere) => new PileMaker(Models, Room.Stands[17], Room.Origin, Around(Room.Stands[17])).Fill(sources, null, elsewhere);
        var first = Pile(new HashSet<string>()).Select(p => p.Source.Skin).ToHashSet();
        Assert.Empty(Pile(first).Take(4).Where(p => first.Contains(p.Source.Skin)));
    }

    [Fact]
    public void A_single_model_still_fills_its_stand()
    {
        foreach (var (stand, model) in new[] { (12, Statue), (16, Cup), (3, Statue) }) Assert.True(Fill(stand, Source(model)).Count >= 4, model);
        // On a wall, one great cloth between two others: a fourth would hang before them.
        Assert.True(Fill(10, Source(Banner)).Count >= 3 && Fill(5, Source(Lamp)).Count >= 3 && Fill(6, Source(Rug, lies: true)).Count >= 3);
    }

    [Fact]
    public void Small_things_come_in_number() => Assert.True(Fill(16, Source(Cup), Source(Cup) with { Skin = "other" }, Source(Cup) with { Skin = "third" }).Count > PileMaker.OnDesk);

    [Fact]
    public void Nobody_piles_a_model_that_nobody_has_looked_at() => Assert.Empty(Fill(12, Source(Unseen, 100)));

    [Fact]
    public void What_cannot_be_glass_is_left_out()
    {
        var models = Models with { Nodes = model => model == Statue ? [new("", true, new("", "effect shader"), [])] : Models.Nodes(model) };
        var made = new PileMaker(models, Room.Stands[17], Room.Origin, Around(Room.Stands[17])).Fill([Source(Statue, 100), Source(Cup)]);
        Assert.All(made, p => Assert.Equal(Cup, p.Source.Model));
        Assert.NotEmpty(made);
    }

    /// <summary>The ribs of a dragon, reviewed as a piece of a room: a desk has no corner to build with them.</summary>
    [Fact]
    public void Architecture_stands_beside_a_desk_too()
    {
        var made = Fill(12, Source(Pillar, 4));
        Assert.True(made.Count >= PileMaker.Poor);
        Assert.Empty(Problems(Filled(12, made)));
    }

    /// <summary>Smoke cannot be glass: before it is bought, its stand would be empty.</summary>
    [Fact]
    public void An_element_of_smoke_alone_borrows_the_lamps()
    {
        var models = Models with { Nodes = model => model == Tower ? [new("", true, new("", "effect shader"), [])] : Models.Nodes(model) };
        PileMaker On(int stand) => new(models, Room.Stands[stand - 1], Room.Origin, Around(Room.Stands[stand - 1]));
        var smoke = On(28);
        Assert.True(smoke.Fill([Source(Tower, 9)], [Source(Cup), Source(Statue)]).Count >= PileMaker.Poor);
        Assert.True(smoke.HasBorrowed);
        // A theme may have a single lamp to lend: glass needs three pieces all the same.
        Assert.True(On(28).Fill([Source(Tower, 9)], [Source(Statue)]).Count(p => p.Source.Model == Statue) >= 3);
        var solid = On(28);
        Assert.DoesNotContain(solid.Fill([Source(Tower, 9), Source(Statue, 4)], [Source(Tusk)]), p => p.Source.Model == Tusk);
        var unseen = On(28);
        Assert.Empty(unseen.Fill([Source(Unseen)], [Source(Statue)]));
    }

    /// <summary>The audit counts the panels of a ceiling, but the visitor sees a bare platform under them.</summary>
    [Fact]
    public void A_platform_with_nothing_but_a_ceiling_borrows_the_lamps()
    {
        PileMaker On(int stand) => new(Models, Room.Stands[stand - 1], Room.Origin, Around(Room.Stands[stand - 1]));
        var platform = On(28);
        Assert.Contains(platform.Fill([Source(Lamp, 9)], [Source(Statue)]), p => p.Source.Model == Statue);
        Assert.True(platform.HasBorrowed);
    }

    [Fact]
    public void What_is_too_large_stands_there_as_a_model()
    {
        var tower = Fill(30, Source(Tower))[0];
        Assert.InRange(tower.Scale * 5000, 60, 140);
    }

    [Theory, InlineData(21), InlineData(25), InlineData(27)]
    public void A_platform_starts_with_a_corner_of_the_room(int number)
    {
        var made = Fill(number, Source(Slab, 50), Source(Wall, 30), Source(Corner, 4), Source(Pillar, 2), Source(Statue));
        Assert.Equal(Corner, made[0].Source.Model);
        Assert.Contains(made, p => p.Source.Model == Pillar);
        Assert.Contains(made, p => p.Source.Model == Statue);
        Assert.True(!made.Any(p => p.Source.Model is Slab or Wall), string.Join(", ", made.Select(p => $"{p.Source.Model} {p.Position} {p.Scale}")));

        // Its walls stand behind and on the left of the visitor; he looks in from the front.
        var turn = Piece.Rotation(0, 0, Room.Stands[number - 1].Rotation.Z);
        var corner = PieceOf(made[0]);
        var (low, high) = Solid.Bounds(corner.Body);
        var shell = new Space(new[] { (0, corner.Body) });
        float Far(Vector3 side) => shell.Cast((low + high) / 2, Vector3.TransformNormal(side, turn)).Distance;
        Assert.True(float.IsInfinity(Far(-Vector3.UnitY)) && float.IsInfinity(Far(Vector3.UnitX)));
        Assert.True(Far(Vector3.UnitY) < 300 && Far(-Vector3.UnitX) < 300);
    }

    /// <summary>One cloth used to hang in small before the great one: thinner than the play between two boxes, it met nothing.</summary>
    [Fact]
    public void A_thin_cloth_never_hangs_before_another()
    {
        var hung = Fill(2, Source(Thin, 9), Source(Statue)).Where(p => p.Source.Model == Thin).Select(p => Solid.Bounds(PieceOf(p).Body)).ToList();
        Assert.NotEmpty(hung);
        Assert.DoesNotContain(hung, one => hung.Any(other => other != one && one.Low.X < other.High.X && other.Low.X < one.High.X && one.Low.Z < other.High.Z && other.Low.Z < one.High.Z));
    }

    /// <summary>Two walls of one shape that have a face on opposite sides.</summary>
    [Theory, InlineData(EastWall, -1), InlineData(WestWall, 1)]
    public void A_wall_with_a_single_side_shows_it(string model, int side)
    {
        var stand = Room.Stands[20];
        var wall = Fill(21, Source(model))[0];
        var visitor = Vector3.TransformNormal(-Vector3.UnitY, Piece.Rotation(0, 0, stand.Rotation.Z));
        Assert.Equal(model, wall.Source.Model);
        Assert.True(Vector3.Dot(Vector3.TransformNormal(side * Vector3.UnitX, Piece.Rotation(wall.Turn.X, wall.Turn.Y, wall.Turn.Z)), visitor) > 0.99f);
    }

    /// <summary>The floor of the piece and the top of the platform in one plane would flicker.</summary>
    [Fact]
    public void A_bit_of_room_stands_clear_of_the_top_of_its_platform()
    {
        var (made, dais) = (Fill(21, Source(Corner))[0], Around(Room.Stands[20]).Single(p => p.Model == Dais));
        Assert.InRange(Solid.Bounds(PieceOf(made).Body).Low.Z - Solid.Bounds(dais.Body).High.Z, PileMaker.OverDais - 0.5f, PileMaker.OverDais + 0.5f);
    }

    [Fact]
    public void Without_a_corner_a_wall_will_do() => Assert.Equal(Wall, Fill(21, Source(Slab, 50), Source(Wall, 30))[0].Source.Model);
}

/// <summary>What the stands do with a model for it to turn to glass.</summary>
public class StandModelsTests
{
    static StandModels With(params (string Path, GlassShapes.Node[] Nodes)[] models) =>
        MiniModels.Of() with { Shapes = path => models.Any(m => m.Path == path) ? ["Body", "Flame"] : null, Nodes = path => models.FirstOrDefault(m => m.Path == path).Nodes };

    static GlassShapes.Node Shape(string name, string opaque = null) => new(name, true, new(name, opaque), []);

    static GlassShapes.Node Root(int children) => new("Scene", true, null, Enumerable.Range(1, children).ToList());

    [Fact]
    public void A_flame_is_hidden_by_name()
    {
        var cast = With(("lamp.nif", [Root(2), Shape("Body"), Shape("Flame", "effect shader")])).CastOf("lamp.nif");
        Assert.Equal(["Flame"], cast.Hidden);
        Assert.Equal("lamp.nif", cast.Model);
        Assert.Equal(["Body", "Flame"], cast.Shapes);
    }

    /// <summary>Hiding a name reaches the first shape only.</summary>
    [Fact]
    public void A_lit_lamp_that_cannot_be_glass_is_shown_put_out()
    {
        GlassShapes.Node[] lit = [Root(3), Shape("Body"), Shape("Flame", "effect shader"), Shape("Flame", "effect shader")];
        Assert.Null(With(("lampon.nif", lit)).CastOf("lampon.nif"));
        Assert.Equal("lamp.nif", With(("lampon.nif", lit), ("lamp.nif", [Root(1), Shape("Body")])).CastOf("lampon.nif").Model);
    }

    [Fact]
    public void Nothing_but_a_flame_is_no_glass() => Assert.Null(With(("fire.nif", [Root(1), Shape("Flame", "particles")])).CastOf("fire.nif"));

    /// <summary>The castle holds it, so a stand of its plants would take it: the same model under another name goes on.</summary>
    [Fact]
    public void The_sick_vine_of_a_quest_is_not_for_sale()
    {
        var review = new Review(Mount.Stands); Vector3[] block = [.. Solid.Box(new(-9, -9, 0), new(9, 9, 60))];
        var models = MiniModels.Of(("clutter/quest/da13vinegiantcluster01.nif", block, review), ("clutter/quest/vine.nif", block, review));
        Assert.Equal("not a thing to sell", models.WhyNot(GameFiles.ModelPath("clutter/quest/da13vinegiantcluster01.nif")));
        Assert.Null(models.WhyNot(GameFiles.ModelPath("clutter/quest/vine.nif")));
    }

    /// <summary>A model that the Deep Armory places has a line, which is all that a stand asks for: the showroom keeps what it showed.</summary>
    [Theory]
    [InlineData("armor/orcish/orcishshield.nif")]
    [InlineData("clutter/bones/deerskullhornsstatic.nif")]
    public void A_piece_known_for_the_armory_alone_is_not_for_sale(string model) =>
        Assert.Equal("not a thing to sell", MiniModels.Of((model, [.. Solid.Box(new(-9, -9, 0), new(9, 9, 60))], new Review(Mount.Stands))).WhyNot(GameFiles.ModelPath(model)));

    [Fact]
    public void A_missing_model_is_no_glass() => Assert.Null(With().CastOf("none.nif"));
}
