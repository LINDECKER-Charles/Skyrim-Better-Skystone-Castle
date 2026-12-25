using CastleWorks;

namespace CastleTests;

/// <summary>The rooms of the Collection Hall that show with the installed patches, on the text of the real scripts, against <see cref="HallPlan"/>.</summary>
public class HallRoomsScriptTests(Xunit.Abstractions.ITestOutputHelper output)
{
    const string Script = "BSC_HallRooms", Controller = "BSC_DecorThemes", Loader = "BSC_WorksLoader";

    static readonly HallPlan Plan = HallPlan.Read();

    /// <summary>The same plan once everything it draws is built: the script knows its tables already.</summary>
    static HallPlan Built => Plan with { Rooms = Plan.Rooms.Select(r => r with { New = false }).ToList() };

    static IEnumerable<HashSet<string>> EverySet => Enumerable.Range(0, 1 << Plan.Patches.Count).Select(set => Plan.Patches.Where((_, i) => (set >> i & 1) == 1).ToHashSet());

    static MiniDetail Castle(HallPlan plan, IEnumerable<string> patches, int seed = 1, bool isOlderSave = false, Func<string, string, string> edit = null)
    {
        var game = new MiniDetail(seed, isOlderSave: isOlderSave, places: 0, edit: edit, hall: plan);
        game.Patches.UnionWith(patches);
        return game;
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Every_set_of_patches_shows_its_rooms(bool whole) => Sets(whole ? Built : Plan);

    static void Sets(HallPlan plan, Func<string, string, string> edit = null)
    {
        foreach (var patches in EverySet)
        {
            var game = Castle(plan, patches, edit: edit);
            game.Load();
            game.HallIsAsWanted();
            game.IsAsWanted();
            int before = game.Walled;
            game.Load();
            Assert.Equal(before, game.Walled); // nothing left to do
        }
    }

    public static IEnumerable<object[]> Seeds => Enumerable.Range(1, 60).Select(s => new object[] { s });

    /// <summary>Forty things in any order: patches come and go, the player goes in and out, themes and levels change; some of them, and saves that are loaded, come in the middle of the one before.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void Whatever_happens_the_hall_ends_as_asked(int seed) => Play(seed);

    static void Play(int seed, Func<string, string, string> edit = null)
    {
        var random = new Random(seed);
        var game = Castle(seed % 3 == 0 ? Built : Plan, Plan.Patches.Where(_ => random.Next(2) == 0), seed, seed % 2 == 0, edit);
        game.Load();
        Look(game);
        for (int i = 0; i < 40; i++)
        {
            int kind = random.Next(5);
            if (kind < 2)
            {
                int goesOn = random.Next(3);
                var at = new[] { MiniDetail.Moment.Asking, MiniDetail.Moment.Walling, MiniDetail.Moment.Turning }[random.Next(3)];
                game.Interruption = (random.Next(8), at, () =>
                {
                    game.BeginLoad();
                    if (goesOn == 0) throw new MiniDetail.Cut();
                    if (goesOn == 1) return;
                    game.FinishLoad();
                });
            }
            else if (kind == 2) game.Interruption = (random.Next(6), MiniDetail.Moment.Asking, () =>
            {
                game.Enter(Other(game), waits: true);
                // Some only look in.
                if (random.Next(2) == 0) game.Interruption = (random.Next(3), MiniDetail.Moment.Asking, () => game.Enter(Other(game), waits: true));
            });
            try { Something(game, random); }
            catch (MiniDetail.Cut) { game.FinishLoad(); }
            game.Interruption = null;
            game.Deliver();
            Look(game);
        }
    }

    static MiniDetail.Room Other(MiniDetail game) => game.Where == MiniDetail.Collections ? MiniDetail.Hall : MiniDetail.Collections;

    static void Look(MiniDetail game)
    {
        game.HallIsAsWanted();
        game.IsAsWanted();
    }

    static void Something(MiniDetail game, Random random)
    {
        switch (random.Next(8))
        {
            case 0 or 1 or 2:
                // The game is closed, and opened again with other patches.
                foreach (string patch in Plan.Patches.Where(_ => random.Next(3) == 0).ToList())
                    if (!game.Patches.Remove(patch)) game.Patches.Add(patch);
                game.Load();
                break;
            case 3 or 4 or 5: game.Enter(Other(game)); break;
            case 6: game.ChooseLevel(random.Next(4)); break;
            default: game.ChooseTheme(random.Next(1, 4)); break;
        }
    }

    [Fact]
    public void A_patch_that_comes_and_goes()
    {
        var game = Castle(Plan, ["HearthfireDolls"]);
        game.Load();
        game.Patches.Add("LovecraftBooks");
        game.Load();
        Look(game);
        game.Patches.Clear();
        game.Load();
        Look(game);
        Assert.All(game.RoomMarkers, m => Assert.False(m.On));
        game.Patches.Add("UniqueTreasures");
        game.Load();
        Look(game);
        Assert.Equal(["banquet", "treasury"], game.RoomMarkers.Where(m => m.On).Select(m => m.Name));
    }

    /// <summary>He loads a save made in a room whose patch is gone: it stays until he is out of the hall.</summary>
    [Fact]
    public void Nothing_closes_while_he_is_there() => Stay(null);

    static void Stay(Func<string, string, string> edit)
    {
        var game = Castle(Plan, Plan.Patches, edit: edit);
        game.Load();
        game.Enter(MiniDetail.Collections);
        game.Patches.Clear();
        game.Patches.Add("GoldenEggs");
        game.Load();
        Assert.All(game.RoomMarkers.Concat(game.DoorwayMarkers), m => Assert.True(m.On));
        game.Enter(MiniDetail.Hall);
        Look(game);
        Assert.Equal(["east", "southeast"], game.RoomMarkers.Where(m => m.On).Select(m => m.Name));
    }

    /// <summary>What a layer had in a room hung on the marker of that layer, and the save may hold it as hidden: every marker is cycled once.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_save_of_an_older_version_follows(int seed) => Older(seed);

    static void Older(int seed, Func<string, string, string> edit = null)
    {
        var game = Castle(Plan, Plan.Patches.Take(seed % 7), seed, true, edit);
        game.Load();
        Look(game);
        foreach (var element in game.Elements) game.Buy(element);
        Look(game);
    }

    /// <summary>The menus wait for none of it, and yet a door may not be long to close: the design said 94 frames.</summary>
    [Fact]
    public void It_takes_two_seconds_at_most()
    {
        var (rooms, decorations) = (0, 0);
        foreach (var patches in EverySet.Where((_, i) => i % 7 == 0))
        {
            int Longest(Func<string, string, string> edit)
            {
                var game = Castle(Built, patches, edit: edit);
                game.Load();
                return game.Stacks.Where(s => s.Name == "the walls").Max(s => s.Time.Frames);
            }
            rooms = Math.Max(rooms, Longest((script, text) => script == Script ? text.Replace("Themes.Apply()", "Unlit = False") : text));
            decorations = Math.Max(decorations, Longest(null));
        }
        output.WriteLine($"{rooms} frames for the rooms, {decorations} with the pass of the decorations that follows");
        Assert.InRange(rooms, 30, 2 * ScriptTime.FramesPerSecond);
    }

    public static TheoryData<string, string, string, string> Broken => new()
    {
        { "sets", Script, "Seconds[Index] < 0\n\t\t\tShows[Before", "True\n\t\t\tShows[Before" },
        { "sets", Script, "\t\t\tWhile OnTheWay >= 0\n", "\t\t\tWhile False\n" },
        { "sets", Script, "\tAll[5] = 3 ; northeast", "\tAll[5] = 2 ; northeast" },
        { "sets", Script, "IsTold(akShows, One[Index]) && IsTold(akShows, Other[Index])", "IsTold(akShows, Other[Index])" },
        { "sets", Script, "SetValueInt(Shows[Index] as Int)", "SetValueInt(1)" },
        { "stay", Script, "!abOn && Hall.IsAttached() || aiRun", "aiRun" },
        { "stay", Script, "\tIf Late\n", "\tIf False\n" },
        { "play", Script, "Mine == Run && AreAs(DoorwaysOn, Opens)", "True" },
        { "play", Script, " || Marker.IsDisabled() == abOn)", ")" },
        { "play", Script, "\t\t\t\t\tUnlit = True\n", "" },
        { "play", Script, "\t\tIf IsOn(Room) ;", "\t\tIf True ;" },
        { "play", Controller, "\t\tHallRooms.MarkPairs(All, Wanted)\n", "" },
        { "older", Controller, "Release = 6", "Release = 5" },
    };

    [Theory, MemberData(nameof(Broken))]
    public void A_broken_rule_is_found(string check, string script, string rule, string broken)
    {
        string Edit(string name, string text)
        {
            if (name != script) return text;
            Assert.Contains(rule, text);
            return text.Replace(rule, broken);
        }
        Action run = check switch
        {
            "sets" => () => Sets(Built, Edit),
            "stay" => () => Stay(Edit),
            "play" => () => { for (int seed = 1; seed <= 60; seed++) Play(seed, Edit); },
            "older" => () => { for (int seed = 1; seed <= 60; seed++) Older(seed, Edit); },
            _ => throw new ArgumentException(check),
        };
        var failure = Record.Exception(run);
        Assert.True(failure != null, "nothing noticed");
        Assert.False(failure is Xunit.Sdk.ContainsException, "the rule is not written that way any more");
    }

    // ---- The tables

    /// <summary>Whether a thing lies behind a wall, over the whole hall, against the plan itself.</summary>
    [Fact]
    public void What_lies_behind_a_wall_is_told_by_its_place()
    {
        var plan = Built;
        var game = Castle(plan, []);
        game.Load();
        game.Walls.Call("Greet");
        var (inside, outside) = (0, 0);
        foreach (var patches in new string[][] { [], ["LovecraftBooks"], ["LovecraftBooks", "UniqueTreasures"], ["BadGremlins"], [.. plan.Patches] })
        {
            game.Patches.Clear();
            game.Patches.UnionWith(patches);
            game.Load();
            var shown = plan.Shown(patches.ToHashSet());
            for (float x = -5000; x < 2700; x += 37)
                for (float y = -3900; y < 4000; y += 41)
                {
                    // On an edge, either answer will do.
                    var depths = plan.Rooms.Where(r => !shown.Contains(r.Key)).Select(r => r.Inside.Depth(x, y)).Concat(plan.Doorways.Where(d => !HallPlan.IsOpen(d, shown)).Select(d => Depth(d, x, y))).DefaultIfEmpty(-1000).Max();
                    if (MathF.Abs(depths) < 1) continue;
                    Assert.True(depths > 0 == (bool)game.Walls.Call("IsInside", new MiniDetail.Dropped(x, y)), $"{x}, {y} with {string.Join(", ", patches)}");
                    if (depths > 0) inside++;
                    else outside++;
                }
        }
        Assert.True(inside > 5000 && outside > 5000);
    }

    /// <summary>How far a point is inside the passage.</summary>
    static float Depth(HallPlan.Doorway doorway, float x, float y)
    {
        var (sin, cos) = MathF.SinCos(doorway.Turn * MathF.PI / 180);
        var (dx, dy) = (x - doorway.At[0], y - doorway.At[1]);
        return MathF.Min(doorway.Depth / 2 - MathF.Abs(dx * sin + dy * cos), doorway.Width / 2 - MathF.Abs(dx * cos - dy * sin));
    }

    [Fact]
    public void Every_doorway_runs_along_an_axis() => Assert.All(Plan.Doorways, d => Assert.Equal(0, d.Turn % 90));
}
