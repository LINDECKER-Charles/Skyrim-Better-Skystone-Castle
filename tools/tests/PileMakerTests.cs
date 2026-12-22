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
        Corner = @"meshes\roomcorner.nif", Wall = @"meshes\roomwall.nif", Pillar = @"meshes\pillar.nif", Slab = @"meshes\slab.nif", Flame = @"meshes\flame.nif", Tower = @"meshes\tower.nif", Swag = @"meshes\swag.nif",
        Skull = @"meshes\skull.nif", Desk = @"meshes\desk.nif", Stage = @"meshes\stage.nif", Ledger = @"meshes\ledger.nif", Floor = @"meshes\floor.nif";

    static readonly Showroom Room = Showroom.Read();

    static readonly StandModels Models = MiniModels.Of(
        (Banner, Block(new(-40, -2, -160), new(40, 2, 0)), new(Mount.Wall, "-Y")),
        (Statue, Block(new(-30, -30, 0), new(30, 30, 200)), new(Mount.Stands, "+X")),
        (Lamp, Block(new(-50, -50, -120), new(50, 50, 0)), new(Mount.Ceiling)),
        (Swag, Block(new(-40, -500, -200), new(40, 500, 0)), new(Mount.Ceiling)),
        (Rug, Block(new(-60, -130, 0), new(60, 130, 2)), new(Mount.Wall, "+Z", null)),
        (Cup, Block(new(-6, -6, 0), new(6, 6, 14)), new(Mount.Stands)),
        (Unseen, Block(new(-30, -30, 0), new(30, 30, 60)), null),
        (Corner, [.. Block(new(-256, -256, -8), new(256, 256, 0)), .. Block(new(240, -256, 0), new(256, 256, 500)), .. Block(new(-256, -256, 0), new(256, -240, 500))], new(Mount.Room)),
        (Wall, [.. Block(new(-256, -256, -8), new(256, 256, 0)), .. Block(new(-256, -256, 0), new(-240, 256, 500))], new(Mount.Room)),
        (Pillar, Block(new(-30, -30, 0), new(30, 30, 500)), new(Mount.Room)),
        (Slab, Block(new(-256, -256, -8), new(256, 256, 0)), new(Mount.Room)),
        (Tower, Block(new(-900, -900, 0), new(900, 900, 5000)), new(Mount.Stands)),
        (Desk, Block(new(-64, -45, 0), new(64, 45, 63.5f)), new(Mount.Stands)),
        (Stage, [.. Block(new(-240, -350, 0), new(240, 54, 10)), .. Block(new(-240, 54, 0), new(240, 69, 412)), .. Block(new(-240, -210, 412), new(240, 69, 420)), .. Block(new(-226, -344, 10), new(-174, -302, 97.4f))], new(Mount.Stands)),
        (Booth, [.. Block(new(-180, 54, 0), new(180, 69, 392)), .. Block(new(-180, -120, 392), new(180, 69, 400))], new(Mount.Stands)),
        (Ledger, Block(new(-20, -14, 0), new(20, 14, 6)), new(Mount.Stands)),
        (Skull, [.. Block(new(-40, -30, 40), new(40, 30, 160)), .. Block(new(-6, -6, 0), new(6, 6, 40))], new(Mount.Hung, null, null)),
        (Flame, Block(new(-8, -8, 0), new(8, 8, 20)), new(Mount.Free)),
        (Floor, Block(new(-4000, -4000, -20), new(4000, 4000, 0)), new(Mount.Room)));

    const string Booth = @"meshes\booth.nif";

    static Vector3[] Block(Vector3 low, Vector3 high) => Solid.Box(low, high).ToArray();

    static PileSource Source(string model, int count = 1, bool lies = false) => new(FormKey.Null, model, model, count, lies, 1);

    static Piece Put(string model, P3Float at, float turn = 0, float scale = 1) =>
        new(model, Path.GetFileNameWithoutExtension(model), model, Models.Meshes[model], new(at.X, at.Y, at.Z), Piece.Rotation(0, 0, turn), scale, true, false, false);

    static IReadOnlyList<Piece> Around(Stand stand)
    {
        var (at, turn) = (Room.Origin + stand.Desk.Position, stand.Desk.Rotation.Z);
        var ledger = stand.LedgerAt(Room.Origin);
        var pieces = new List<Piece> { Put(Floor, Room.Origin), Put(Ledger, ledger.Position, ledger.Rotation.Z, Stand.LedgerScale), Put(stand.IsStage ? Stage : Desk, at, turn) };
        if (!stand.IsStage) pieces.Add(Put(Booth, at, turn));
        return pieces;
    }

    static IReadOnlyList<PiledPiece> Fill(int stand, params PileSource[] sources) => new PileMaker(Models, Room.Stands[stand - 1], Room.Origin, Around(Room.Stands[stand - 1]), []).Fill(sources);

    static Piece PieceOf(PiledPiece p) => new(p.Number.ToString(), "", p.Source.Model, Models.Meshes[p.Source.Model], p.Position, Piece.Rotation(p.Turn.X, p.Turn.Y, p.Turn.Z), p.Scale, true, false, false, Parent: "pile");

    /// <summary>One stand of each side of the room, desks then stages.</summary>
    public static TheoryData<int> Sides => new(1, 8, 14, 21, 24, 29);

    [Theory, MemberData(nameof(Sides))]
    public void A_pile_holds_on_its_stand_and_shows_its_front(int number)
    {
        var stand = Room.Stands[number - 1];
        var made = Fill(number, Source(Banner, 9), Source(Statue, 2), Source(Lamp, 3), Source(Rug, 4, lies: true), Source(Cup, 20));

        Assert.True(made.Count >= PileMaker.OnDesk, $"{made.Count}");
        Assert.Equal(new[] { Banner, Cup, Lamp, Rug, Statue }.Where(m => m != Cup || made.Any(p => p.Source.Model == Cup)), made.Select(p => p.Source.Model).Distinct().Order(StringComparer.Ordinal));
        Assert.Empty(new PlacementCheck([.. Around(stand), .. made.Select(PieceOf)], Models.Reviews).Problems());
        var visitor = Vector3.TransformNormal(-Vector3.UnitY, Piece.Rotation(0, 0, stand.Desk.Rotation.Z));
        foreach (var piece in made)
        {
            var (low, high) = Solid.Bounds(PieceOf(piece).Body);
            Assert.True(stand.Holds(new(new(low.X, low.Y, low.Z), new(high.X, high.Y, high.Z)), Room.Origin), $"{piece} leaves its box");
            if (piece.Source.Model is Banner or Statue)
                Assert.True(Vector3.Dot(Vector3.TransformNormal(Models.Reviews[piece.Source.Model].FrontAxis.Value, PieceOf(piece).Turn), visitor) > 0.99f, $"{piece} turns its back");
        }
    }

    [Theory, MemberData(nameof(Sides))]
    public void Nothing_covers_the_ledger(int number)
    {
        var stand = Room.Stands[number - 1];
        var ledger = stand.LedgerAt(Room.Origin).Position;
        var towards = Vector3.TransformNormal(-Vector3.UnitY, Piece.Rotation(0, 0, stand.Desk.Rotation.Z));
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
        var back = Matrix4x4.Transpose(Piece.Rotation(0, 0, stand.Desk.Rotation.Z));
        foreach (var made in Fill(number, Source(Statue, 9), Source(Cup, 50), Source(Tower), Source(Rug, 3, lies: true)))
        {
            var (low, high) = Solid.Bounds(PieceOf(made).Body.Select(p => Vector3.Transform(p - new Vector3(ledger.X, ledger.Y, 0), back)));
            Assert.False(low.X < 40 && high.X > -40 && low.Y < -40 && high.Z > 14 && low.Z < 150, $"{made} from {low} to {high}");
        }
    }

    /// <summary>A brazier before the desk hides the ledger. Its flame goes with it, and the one at the side stays.</summary>
    [Fact]
    public void A_sample_before_the_ledger_is_left_out_with_its_flame()
    {
        var stand = Room.Stands[3];
        var at = Room.Origin + stand.Desk.Position;
        Piece Sample(string id, string model, P3Float from, float scale) => Put(model, at + from, scale: scale) with { Id = id };
        var maker = new PileMaker(Models, stand, Room.Origin, Around(stand),
            [(Source(Statue), Sample("front", Statue, new(0, -130, 0), 0.25f)), (Source(Flame), Sample("flame", Flame, new(0, -130, 50), 1)), (Source(Statue), Sample("side", Statue, new(110, -130, 0), 0.5f))]);
        Assert.Equal(["front", "flame"], maker.LeftOut.Select(l => l.Sample.Id));
        Assert.Contains("stands before the ledger", maker.LeftOut[0].Problem);
    }

    /// <summary>A stand of nothing but rugs shows some of them upright, on the panel.</summary>
    [Fact]
    public void Rugs_hang_on_the_panel_too()
    {
        var stand = Room.Stands[2];
        var made = Fill(3, Source(Rug, 9, lies: true), Source(Rug, 4, lies: true) with { Skin = "other" });
        var ways = made.Select(p => MathF.Abs(Vector3.TransformNormal(Vector3.UnitZ, PieceOf(p).Turn).Z) > 0.9f).ToList();
        Assert.True(ways.Count(lies => !lies) >= 2 && ways.Contains(true), string.Join(", ", ways));
        Assert.Empty(new PlacementCheck([.. Around(stand), .. made.Select(PieceOf)], Models.Reviews).Problems());
        Assert.All(Fill(3, Source(Rug, 9, lies: true), Source(Banner)).Where(p => p.Source.Model == Rug), p => Assert.True(MathF.Abs(Vector3.TransformNormal(Vector3.UnitZ, PieceOf(p).Turn).Z) > 0.9f));
    }

    /// <summary>What hung on a chain lies down on a stage, instead of standing on its tip.</summary>
    [Fact]
    public void A_skull_lies_down()
    {
        foreach (int number in new[] { 3, 25 })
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
        IReadOnlyList<PiledPiece> Pile(IReadOnlySet<string> elsewhere) => new PileMaker(Models, Room.Stands[17], Room.Origin, Around(Room.Stands[17]), []).Fill(sources, null, elsewhere);
        var first = Pile(new HashSet<string>()).Select(p => p.Source.Skin).ToHashSet();
        Assert.Empty(Pile(first).Take(4).Where(p => first.Contains(p.Source.Skin)));
    }

    /// <summary>What this file lays by hand is for elements that exist, in the box of their stand and away from the ledger.</summary>
    [Fact]
    public void The_samples_laid_by_hand_belong_to_elements()
    {
        var themes = Themes.ReadAll();
        foreach (var (theme, elements) in Room.Samples)
            foreach (var (element, samples) in elements)
            {
                Assert.Contains(themes.Single(t => t.Key == theme).Elements, e => e.Key == element);
                Assert.Equal(samples.Length, samples.Select(s => s.Key).Distinct().Count());
                Assert.All(samples, s => Assert.True(s.At is { Length: 3 } && (MathF.Abs(s.At[0]) >= 20 || s.At[1] >= -60 || s.Base.Contains("Runner")), $"{theme}.{element}.{s.Key}"));
            }
    }

    [Fact]
    public void A_single_model_still_fills_its_stand()
    {
        foreach (string model in new[] { Banner, Statue, Cup }) Assert.True(Fill(3, Source(model)).Count >= 4, model);
        Assert.True(Fill(3, Source(Lamp)).Count >= 3 && Fill(3, Source(Rug, lies: true)).Count >= 3);
    }

    [Fact]
    public void Small_things_come_in_number() => Assert.True(Fill(3, Source(Cup), Source(Cup) with { Skin = "other" }, Source(Cup) with { Skin = "third" }).Count > PileMaker.OnDesk);

    [Fact]
    public void Nobody_piles_a_model_that_nobody_has_looked_at() => Assert.Empty(Fill(3, Source(Unseen, 100)));

    [Fact]
    public void What_cannot_be_glass_is_left_out()
    {
        var models = Models with { Nodes = model => model == Statue ? [new("", true, new("", "effect shader"), [])] : Models.Nodes(model) };
        var made = new PileMaker(models, Room.Stands[2], Room.Origin, Around(Room.Stands[2]), []).Fill([Source(Statue, 100), Source(Cup)]);
        Assert.All(made, p => Assert.Equal(Cup, p.Source.Model));
        Assert.NotEmpty(made);
    }

    /// <summary>The samples come from the theme files, written for other stands: one that floats is left out, and the pile shows the same model
    /// where it holds. Their order does not matter: a cup may come before the one it stands on.</summary>
    [Fact]
    public void A_sample_that_floats_is_left_out()
    {
        var stand = Room.Stands[2];
        var at = Room.Origin + stand.Desk.Position;
        Piece Sample(string id, string model, P3Float from) => Put(model, at + from) with { Id = id };
        var maker = new PileMaker(Models, stand, Room.Origin, Around(stand),
            [(Source(Cup), Sample("upper", Cup, new(50, 0, 78)) with { Scale = 0.6f }), (Source(Cup), Sample("lower", Cup, new(50, 0, 63.5f))), (Source(Lamp), Sample("lamp", Lamp, new(0, -20, 300)))]);
        Assert.Equal("lamp", Assert.Single(maker.LeftOut).Sample.Id);
        var lamp = maker.Fill([Source(Lamp)])[0];
        Assert.Empty(new PlacementCheck([.. Around(stand), PieceOf(lamp)], Models.Reviews).Problems());
    }

    /// <summary>The ribs of a dragon, reviewed as a piece of a room: a booth has no corner to build with them.</summary>
    [Fact]
    public void Architecture_stands_in_a_booth_too()
    {
        var made = Fill(12, Source(Pillar, 4));
        Assert.True(made.Count >= PileMaker.Poor);
        Assert.Empty(new PlacementCheck([.. Around(Room.Stands[11]), .. made.Select(PieceOf)], Models.Reviews).Problems());
    }

    /// <summary>It stays, for the check of the scenery to ask for its line: leaving it out would hide what is missing.</summary>
    [Fact]
    public void A_sample_that_nobody_has_looked_at_stays()
    {
        var stand = Room.Stands[2];
        var maker = new PileMaker(Models, stand, Room.Origin, Around(stand), [(Source(Unseen), Put(Unseen, Room.Origin + stand.Desk.Position + new P3Float(120, -20, 300)))]);
        Assert.Empty(maker.LeftOut);
        Assert.NotEmpty(maker.Fill([Source(Banner)]));
    }

    /// <summary>Smoke cannot be glass: before it is bought, its stand would be empty.</summary>
    [Fact]
    public void An_element_of_smoke_alone_borrows_the_lamps()
    {
        var models = Models with { Nodes = model => model == Tower ? [new("", true, new("", "effect shader"), [])] : Models.Nodes(model) };
        PileMaker On(int stand) => new(models, Room.Stands[stand - 1], Room.Origin, Around(Room.Stands[stand - 1]), []);
        var smoke = On(28);
        Assert.True(smoke.Fill([Source(Tower, 9)], [Source(Lamp), Source(Statue)]).Count >= PileMaker.Poor);
        Assert.True(smoke.HasBorrowed);
        // A theme may have a single lamp to lend: glass needs three pieces all the same.
        Assert.True(On(28).Fill([Source(Tower, 9)], [Source(Lamp)]).Count(p => p.Source.Model == Lamp) >= 3);
        var solid = On(28);
        Assert.DoesNotContain(solid.Fill([Source(Tower, 9), Source(Statue, 4)], [Source(Lamp)]), p => p.Source.Model == Lamp);
        var unseen = On(28);
        Assert.Empty(unseen.Fill([Source(Unseen)], [Source(Lamp)]));
    }

    /// <summary>The audit counts the panels of a ceiling, but the visitor sees a bare stage under them.</summary>
    [Fact]
    public void A_stage_with_nothing_but_a_ceiling_borrows_the_lamps()
    {
        PileMaker On(int stand) => new(Models, Room.Stands[stand - 1], Room.Origin, Around(Room.Stands[stand - 1]), []);
        var stage = On(28);
        Assert.Contains(stage.Fill([Source(Lamp, 9)], [Source(Statue)]), p => p.Source.Model == Statue);
        Assert.True(stage.HasBorrowed);
        var booth = On(5);
        booth.Fill([Source(Lamp, 9)], [Source(Statue)]);
        Assert.False(booth.HasBorrowed);
    }

    /// <summary>Whatever way its model is made.</summary>
    [Fact]
    public void A_swag_spans_its_stand()
    {
        var made = Fill(14, Source(Swag, 8));
        Assert.True(made.Count >= 3, $"{made.Count}");
        Assert.All(made.Take(3), p =>
        {
            var (low, high) = Solid.Bounds(PieceOf(p).Body);
            Assert.True(high.X - low.X > 172 && high.X - low.X > 3 * (high.Y - low.Y), $"{p}");
        });
    }

    [Fact]
    public void What_is_too_large_stands_there_as_a_model()
    {
        var tower = Fill(30, Source(Tower))[0];
        Assert.InRange(tower.Scale * 5000, 60, 380);
    }

    [Theory, InlineData(21), InlineData(25), InlineData(30)]
    public void A_stage_starts_with_a_corner_of_the_room(int number)
    {
        var made = Fill(number, Source(Slab, 50), Source(Wall, 30), Source(Corner, 4), Source(Pillar, 2), Source(Statue));
        Assert.Equal(Corner, made[0].Source.Model);
        Assert.Contains(made, p => p.Source.Model == Pillar);
        Assert.Contains(made, p => p.Source.Model == Statue);
        Assert.DoesNotContain(made, p => p.Source.Model is Slab or Wall);

        // Its walls stand behind and on the left of the visitor; he looks in from the front.
        var turn = Piece.Rotation(0, 0, Room.Stands[number - 1].Desk.Rotation.Z);
        var corner = PieceOf(made[0]);
        var (low, high) = Solid.Bounds(corner.Body);
        var shell = new Space(new[] { (0, corner.Body) });
        float Far(Vector3 side) => shell.Cast((low + high) / 2, Vector3.TransformNormal(side, turn)).Distance;
        Assert.True(float.IsInfinity(Far(-Vector3.UnitY)) && float.IsInfinity(Far(Vector3.UnitX)));
        Assert.True(Far(Vector3.UnitY) < 300 && Far(-Vector3.UnitX) < 300);
    }

    [Fact]
    public void Without_a_corner_a_wall_will_do() => Assert.Equal(Wall, Fill(21, Source(Slab, 50), Source(Wall, 30))[0].Source.Model);

    [Fact]
    public void Samples_of_the_theme_file_count_in_the_pile()
    {
        var stand = Room.Stands[0];
        var at = Room.Origin + stand.Desk.Position;
        var samples = Enumerable.Range(0, PileMaker.OnDesk).Select(i => (Source(Cup), Put(Cup, at + new P3Float(-150 + 14 * i, -150, 0)))).ToList();
        Assert.Empty(new PileMaker(Models, stand, Room.Origin, Around(stand), samples).Fill([Source(Statue, 9)]));
        Assert.NotEmpty(new PileMaker(Models, stand, Room.Origin, Around(stand), samples.Take(3)).Fill([Source(Statue, 9)]));
    }

    /// <summary>A sample that the check refuses is for the author of the theme: the pile beside it stands all the same.</summary>
    [Fact]
    public void A_bad_sample_does_not_empty_the_stand()
    {
        var stand = Room.Stands[0];
        var floating = (Source(Cup), Put(Cup, Room.Origin + stand.Desk.Position + new P3Float(-150, -150, 200)));
        Assert.True(new PileMaker(Models, stand, Room.Origin, Around(stand), [floating]).Fill([Source(Statue, 9)]).Count >= 2);
    }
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

    [Fact]
    public void A_missing_model_is_no_glass() => Assert.Null(With().CastOf("none.nif"));
}
