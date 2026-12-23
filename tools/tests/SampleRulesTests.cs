using System.Numerics;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Xunit;

namespace CastleTests;

/// <summary>The contract between the theme files and the stands of the showroom: the limits of a sample, the name of the one at fault, and a stand that
/// comes out right whatever the samples are within these limits.</summary>
public class SampleRulesTests
{
    static readonly Showroom Room = Showroom.Read();

    static readonly Review OnFloor = new(Mount.Stands), OnWall = new(Mount.Wall, "-Y"), Rug = new(Mount.Wall, "+Z", null), Above = new(Mount.Ceiling), Pipe = new(Mount.Span, null, null);

    static string Name(string model) => $@"meshes\sample\{model}.nif";

    /// <summary>A block that stands on its origin, or hangs under it.</summary>
    static (string, Vector3[], Review) Model(string name, Vector3 size, Review review)
    {
        float low = review == OnWall || review == Above ? -size.Z : 0;
        return (Name(name), Solid.Box(new(-size.X / 2, -size.Y / 2, low), new(size.X / 2, size.Y / 2, low + size.Z)).ToArray(), review);
    }

    static StandModels With(params (string, Vector3[], Review)[] models) => MiniModels.Of([.. PileMakerTests.Known, .. models]);

    static PileSource Source(string name, int choice = 0, bool lies = false) => new(FormKey.Null, Name(name), Name(name), 1, lies, 1, choice);

    static IReadOnlyList<PiledPiece> Fill(StandModels models, int stand, params PileSource[] sources) =>
        new PileMaker(models, Room.Stands[stand - 1], Room.Origin, PileMakerTests.Around(Room.Stands[stand - 1])).Fill(sources);

    static float? Alone(StandModels models, int stand, PileSource source) => Fill(models, stand, source).Select(p => (float?)p.Scale).Max();

    public static TheoryData<int> Stands => new(Enumerable.Range(1, Room.Stands.Length));

    // ---- The numbers of the README

    [Theory, MemberData(nameof(Stands))]
    public void What_has_the_size_of_its_place_is_shown_whole(int number) => Assert.All(Places(number, 1), p => Assert.True(p.Scale >= 0.96f, $"{p.Kind}: {p.Scale}"));

    [Theory, MemberData(nameof(Stands))]
    public void What_is_four_times_as_large_is_shown_as_a_model_of_itself(int number) =>
        Assert.All(Places(number, 1 / SampleRules.LeastScale), p => Assert.True(p.Scale >= SampleRules.LeastScale - PileMaker.Step, $"{p.Kind}: {p.Scale}"));

    static IEnumerable<(string Kind, float? Scale)> Places(int number, float times)
    {
        var room = SampleRoom.Of(Room.Stands[number - 1]);
        var kinds = new List<(string, Vector3, Review)> { ("stands", room.Stands, OnFloor), ("lies", room.Lies, Rug) };
        if (room.Hangs is { } hangs) kinds.Add(("hangs", hangs with { Y = 8 }, OnWall));
        if (room.FromCeiling is { } above) kinds.Add(("above", above, Above));
        // On the furniture, it is only shown whole: what is larger goes to the floor.
        if (room.OnTop is { } top && times == 1) kinds.Add(("top", top, OnFloor));
        foreach (var (kind, size, review) in kinds) yield return (kind, Alone(With(Model(kind, size * times, review)), number, Source(kind, lies: review == Rug)));
    }

    // ---- A stand that is right whatever the samples

    /// <summary>Samples drawn at random within the limits: at least three pieces, none ill placed, none over the height of the stand.</summary>
    [Theory, MemberData(nameof(Stands))]
    public void Any_samples_within_the_limits_make_a_right_stand(int number)
    {
        var stand = Room.Stands[number - 1];
        var room = SampleRoom.Of(stand);
        var random = new Random(number);
        for (int draw = 0; draw < 12; draw++)
        {
            var drawn = Enumerable.Range(0, random.Next(SampleRules.Fewest, SampleRules.Most + 1)).Select(i => Draw(i)).ToArray();
            var models = With(drawn.Select(d => Model(d.Name, d.Size, d.Review)).ToArray());
            var sources = drawn.Select((d, i) => Source(d.Name, i, d.Review == Rug)).ToArray();
            string what = $"draw {draw}: " + string.Join(", ", drawn.Select(d => $"{d.Name} {d.Size} {d.Review.Mount}"));

            var made = Fill(models, number, sources);
            Assert.True(made.Count >= 3, $"{made.Count} pieces, {what}");
            var pieces = made.Select(p => new Piece($"pile {p.Number}", "", p.Source.Model, models.Meshes[p.Source.Model], p.Position, Piece.Rotation(p.Turn.X, p.Turn.Y, p.Turn.Z), p.Scale, true, false, false, Parent: "pile")).ToList();
            Assert.True(!new PlacementCheck([.. PileMakerTests.Around(stand), .. pieces], models.Reviews).Problems().Any(), what);
            float top = Room.Origin.Z + stand.Box[5] + 1;
            Assert.All(pieces, p => Assert.True(Solid.Bounds(p.Body).High.Z <= MathF.Max(top, Room.Origin.Z + stand.Rack + 1), $"{p.Model} reaches {Solid.Bounds(p.Body).High.Z}, {what}"));
            string faults = string.Join("; ", SampleRules.Problems("Any.Element", number, stand, sources.Select(s => new SampleRules.Sample(Path.GetFileNameWithoutExtension(s.Model), default, s)).ToList(), models, s => Alone(models, number, s), made));
            Assert.True(faults.Length == 0, $"{faults} -- {what}");
        }

        (string Name, Vector3 Size, Review Review) Draw(int rank)
        {
            // The first one stands: what hangs or lies alone would leave the floor bare.
            int kind = rank == 0 ? 0 : random.Next(room.Hangs != null ? 3 : 2);
            var (most, review) = kind switch { 0 => (room.Stands, OnFloor), 1 => (room.Lies with { Z = 2 }, Rug), _ => (room.Hangs.Value with { Y = 8 }, OnWall) };
            float Side(float full, float least) => MathF.Max(least, full * MathF.Pow(4, (float)random.NextDouble() * 2 - 1));
            return ($"s{rank}", review == OnFloor ? new(Side(most.X, 40), Side(most.Y, 40), Side(most.Z, 46)) : review == Rug ? new(Side(most.X, 60), Side(most.Y, 60), 2) : new(Side(most.X, 40), 8, Side(most.Z, 40)), review);
        }
    }

    /// <summary>Stands filled with all they can take: the theme stays within what the room may load, and no stand is left empty.</summary>
    [Fact]
    public void Full_stands_stay_within_the_glass_of_a_theme()
    {
        int placed = 0;
        for (int number = 1; number <= Room.Stands.Length; number++)
        {
            int allowed = PileWriter.Allowed(placed, Room.Stands.Length - number);
            var made = new PileMaker(Models, Room.Stands[number - 1], Room.Origin, PileMakerTests.Around(Room.Stands[number - 1]))
                .Fill([Source("vase"), Source("chair", 1), Source("chest", 2), Source("banner", 3), Source("lamp", 4), Source("cup", 5)], limit: allowed);
            Assert.InRange(made.Count, 3, allowed);
            placed += made.Count;
        }
        Assert.InRange(placed, 1, PileWriter.MostGlass);
        Assert.Equal(5, PileWriter.Allowed(195, 0));
    }

    // ---- The sample at fault is named

    static readonly StandModels Models = With(Model("vase", new(60, 60, 90), OnFloor), Model("chair", new(60, 60, 110), OnFloor), Model("chest", new(100, 60, 60), OnFloor), Model("tower", new(900, 900, 4000), OnFloor),
        Model("banner", new(100, 8, 200), OnWall), Model("lamp", new(80, 80, 100), Above), Model("pipe", new(60, 400, 60), Pipe), Model("cup", new(12, 12, 20), OnFloor), Model("coin", new(6, 6, 2), OnFloor), Model("unseen", new(60, 60, 60), null),
        Model("flame", new(20, 20, 30), new(Mount.Free)));

    static readonly SampleRules.Sample[] Good = [Of("vase"), Of("chair", 60), Of("chest", 120)];

    static SampleRules.Sample Of(string model, float x = 0) => new(model + "1", new(x, 0, 0), Source(model));

    static List<string> Judge(int number, params SampleRules.Sample[] samples) =>
        SampleRules.Problems("Dwemer.Console", number, Room.Stands[number - 1], samples, Models, s => Alone(Models, number, s), Fill(Models, number, samples.Where(s => s.Source != null).Select(s => s.Source).ToArray())).ToList();

    [Theory, MemberData(nameof(Stands))]
    public void Good_samples_are_right_on_every_stand(int number) => Assert.Empty(Judge(number, Good));

    [Theory]
    [InlineData("tower", "900 x 900 x 4000")]
    [InlineData("banner", "no wall there")]
    [InlineData("lamp", "only on stands 5, 8 and 14")]
    [InlineData("pipe", "a pipe goes to stands")]
    [InlineData("coin", "finds no place")]
    [InlineData("unseen", "no line in tools/scenery/models")]
    public void A_sample_that_the_stand_cannot_show_is_named(string model, string reason)
    {
        string problem = Assert.Single(Judge(26, [.. Good, Of(model)]));
        Assert.Contains($"sample {model}1 of Dwemer.Console, stand 26 ({model}.nif)", problem);
        Assert.Contains(reason, problem);
    }

    [Fact]
    public void A_light_or_a_flame_over_nothing_is_named()
    {
        Assert.Empty(Judge(4, [.. Good, new("glow", new(0, 0, 80), null, 200), Of("flame")]));
        Assert.Contains("sample glow of Dwemer.Console, stand 4 burns over nothing", Assert.Single(Judge(4, [.. Good, new("glow", new(30, 0, 80), null, 200)])));
        Assert.Contains("sample glow of Dwemer.Console, stand 4 lights 300 around, 256 at most", Assert.Single(Judge(4, [.. Good, new("glow", default, null, 300)])));
        Assert.Contains("sample second of Dwemer.Console, stand 4 is light number 2", Assert.Single(Judge(4, [.. Good, new("glow", default, null, 200), new("second", default, null, 200)])));
    }

    [Fact]
    public void Too_few_too_many_or_twice_the_same_is_told()
    {
        Assert.Contains("names 0 different", Assert.Single(Judge(4)));
        Assert.Contains("names 2 different solid models, 3 to 6 are needed: vase1, chair1", Assert.Single(Judge(4, Good[..2])));
        Assert.Contains("sample again of Dwemer.Console, stand 4 is the model of vase1 again", Assert.Single(Judge(4, [.. Good, Good[0] with { Key = "again" }])));
    }
}
