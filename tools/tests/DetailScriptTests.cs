using System.Text.RegularExpressions;

namespace CastleTests;

/// <summary>The levels of detail, on the text of the real scripts: whatever happens and in whatever order, the castle ends as the theme, what is owned of it and the
/// level ask, which is worked out apart (<see cref="MiniDetail.Wants"/>).</summary>
public class DetailScriptTests
{
    const string Controller = "BSC_DecorThemes", Detail = "BSC_Detail", PlaceScript = "BSC_LibraryPlace", Glass = "BSC_Glass";

    public static IEnumerable<object[]> Seeds => Enumerable.Range(1, 40).Select(s => new object[] { s });

    // ---- The markers

    [Theory, MemberData(nameof(Seeds))]
    public void Whatever_happens_the_castle_ends_as_asked(int seed) => Play(seed);

    /// <summary>Forty things in any order; some of them come in the middle of the one before.</summary>
    static void Play(int seed, Func<string, string, string> edit = null)
    {
        var random = new Random(seed);
        var game = new MiniDetail(seed, isOlderSave: seed % 2 == 0, edit: edit);
        game.Load();
        for (int i = 0; i < 40; i++)
        {
            int kind = random.Next(4);
            if (kind == 0)
            {
                // The game is saved in the middle and loaded. The call that was running is gone, or goes on: before the pass that follows the load, or long after it.
                int goesOn = random.Next(3);
                var at = goesOn < 2 ? MiniDetail.Moment.Turning : new[] { MiniDetail.Moment.Thinking, MiniDetail.Moment.Darkening, MiniDetail.Moment.Stepping }[random.Next(3)];
                game.Interruption = (random.Next(at is MiniDetail.Moment.Thinking or MiniDetail.Moment.Darkening ? 2 : 12), at, () =>
                {
                    game.BeginLoad();
                    if (random.Next(2) == 0) game.Write(random.Next(4), random.Next(1, 4), game.Elements[random.Next(game.Elements.Count)]);
                    if (goesOn == 0) throw new MiniDetail.Cut();
                    if (goesOn == 1) return;
                    game.FinishLoad();
                    if (random.Next(2) == 0) Something(game, random);
                });
            }
            try { Something(game, random); }
            catch (MiniDetail.Cut) { game.FinishLoad(); }
            game.Interruption = null;
            game.IsAsWanted();
        }
    }

    static void Something(MiniDetail game, Random random)
    {
        var element = game.Elements[random.Next(game.Elements.Count)];
        switch (random.Next(10))
        {
            case 0 or 1 or 2: game.ChooseLevel(random.Next(4)); break;
            case 3 or 4: game.ChooseTheme(random.Next(1, 4)); break;
            case 5: game.Buy(element); break;
            case 6: game.TakeBack(element); break;
            case 7: game.Try(element); break;
            case 8: game.WaitHours(random.Next(1, 4)); break;
            default:
                game.Controller.Call("RequestRefresh");
                game.CloseMenu();
                break;
        }
    }

    /// <summary>A load closes the sign. The pass that it cut must not close the one that other works have opened since.</summary>
    [Fact]
    public void A_pass_from_before_a_load_leaves_the_sign_to_others() => Foreign(null);

    static void Foreign(Func<string, string, string> edit)
    {
        var game = new MiniDetail(edit: edit);
        game.Load();
        game.Interruption = (0, MiniDetail.Moment.Darkening, () =>
        {
            game.BeginLoad();
            game.OpenSign();
        });
        game.Controller.Call("Apply");
        Assert.Null(game.Interruption);
        Assert.False(game.SignIsClosed);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Only_what_changes_is_touched_and_the_sign_counts_it(bool isOlderSave) => Count(isOlderSave);

    static void Count(bool isOlderSave = true, Func<string, string, string> edit = null)
    {
        var game = new MiniDetail(3, isOlderSave: isOlderSave, edit: edit);
        foreach (var element in game.Elements) game.Buy(element);
        game.CloseMenu();
        foreach (int level in new[] { 1, 3, 2, 0, 3, 3, 0, 1, 2, 2 })
        {
            var before = game.All.ToDictionary(m => m, m => m.On);
            var (turned, announced, stepped) = (game.Turned, game.Announced, game.Stepped);
            game.ChooseLevel(level);
            game.IsAsWanted();
            int changed = before.Count(m => m.Key.On != m.Value);
            Assert.Equal((changed, changed, changed, 0), (game.Turned - turned, game.Announced - announced, game.Stepped - stepped, game.Useless));
        }
    }

    /// <summary>The bare castle too: what stands whatever is owned follows the level.</summary>
    [Fact]
    public void Each_level_shows_what_the_design_says()
    {
        Design(null);
    }

    static void Design(Func<string, string, string> edit)
    {
        var game = new MiniDetail(5, edit: edit);
        string Shown(string kind) => string.Concat(game.All.Where(m => m.On && m.Name.StartsWith(kind + " ")).Select(m => m.Name[^1]).Order());
        game.CloseMenu();
        Assert.Equal(("012", ""), (Shown("Always"), Shown("A")));
        foreach (var element in game.Elements) game.Buy(element);
        string layers = Shown("Layer"), books = string.Concat(layers.Where(c => c < '0' + MiniDetail.Books)), others = layers[books.Length..];
        Assert.True(books.Length > 0 && others.Length > 0);
        var expected = new[] { (layers, "", "", "", "012"), (others, books, books, books, "12"), ("", layers, layers, "", "2"), ("", layers, "", "", "") };
        for (int level = 3; level >= 0; level--)
        {
            game.ChooseLevel(level);
            Assert.Equal(expected[level], (Shown("Layer"), Shown("A"), Shown("B"), Shown("C"), Shown("Always")));
        }
    }

    /// <summary>A save made before the levels, and a plugin without their records: the castle of before, and nothing is asked of None.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void Without_a_level_nothing_changes(bool hasRecords)
    {
        var game = new MiniDetail(2, hasRecords, isOlderSave: true);
        var before = game.All.ToDictionary(m => m, m => m.On);
        game.Load();
        game.ChooseTheme(1);
        if (!hasRecords) game.ChooseLevel(3);
        game.IsAsWanted();
        Assert.Equal((0, 0), (game.Turned, game.Level));
        Assert.All(before, m => Assert.Equal(m.Value, m.Key.On));
        Assert.False(game.ListensToDoors);
    }

    [Theory, InlineData(-1), InlineData(4), InlineData(int.MaxValue)]
    public void An_absurd_level_is_the_full_one(int level) => Absurd(level, null);

    static void Absurd(int level, Func<string, string, string> edit)
    {
        var game = new MiniDetail(2, isOlderSave: true, edit: edit);
        game.LevelRecord.Value = level; // from the console
        game.CloseMenu();
        game.IsAsWanted();
        Assert.Equal(0, game.Turned);
        game.ChooseLevel(2);
        game.ChooseLevel(level);
        Assert.Equal(0, game.LevelRecord.Value);
        game.IsAsWanted();
    }

    /// <summary>Lists that do not agree: nobody knows which set is whose, and a layer without its sets would leave a hole.</summary>
    [Fact]
    public void Lists_that_do_not_line_up_thin_nothing() => Crooked(null);

    static void Crooked(Func<string, string, string> edit)
    {
        var game = new MiniDetail(5, edit: (script, text) => (edit?.Invoke(script, text) ?? text) is var now && script == Detail ? now.Replace("0x0F00B4", "0x0F00B5") : now);
        foreach (var element in game.Elements) game.Buy(element);
        var layers = game.All.Where(m => m.Name.StartsWith("Layer")).Where(m => m.On).ToList();
        game.ChooseLevel(3);
        Assert.All(layers, m => Assert.True(m.On));
    }

    // ---- The glass of the library

    static void IsGlassAsAsked(MiniDetail game)
    {
        bool shows = game.Level < 3 || !game.Extender;
        Assert.All(game.Places, p => Assert.Equal(p.Enabled && shows, p.Visible));
    }

    /// <summary>The room is left in memory or not, and the game that is loaded tells the places or not.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void The_glass_follows_the_level_from_the_next_visit_on(int seed) => Visit(seed);

    static void Visit(int seed, Func<string, string, string> edit = null)
    {
        var random = new Random(seed);
        var game = new MiniDetail(seed, isOlderSave: seed % 2 == 0, edit: edit) { LoadTellsPlaces = seed % 3 != 0 };
        bool inMemory = false;
        for (int i = 0; i < 40; i++)
        {
            switch (random.Next(6))
            {
                case 0 or 1: game.ChooseLevel(random.Next(2) * 3); break;
                case 2:
                    game.Load();
                    inMemory = game.Where == MiniDetail.Library;
                    break;
                case 3:
                    var place = game.Places[random.Next(game.Places.Count)];
                    if (game.Where == MiniDetail.Library) game.SetBook(place, place.Enabled);
                    break;
                default:
                    if (game.Where == MiniDetail.Library) game.Enter(MiniDetail.Hall);
                    else
                    {
                        game.Enter(MiniDetail.Library, inMemory && random.Next(2) == 0);
                        inMemory = true;
                    }
                    break;
            }
            if (game.Where == MiniDetail.Library) IsGlassAsAsked(game);
        }
    }

    [Fact]
    public void A_hidden_place_still_takes_its_book()
    {
        var game = new MiniDetail();
        game.Enter(MiniDetail.Library);
        game.ChooseLevel(3);
        Assert.All(game.Places, p => Assert.False(p.Visible));
        game.Activate(game.Places[0]);
        Assert.Equal("NotCarried", game.Said[^1]);
    }

    /// <summary>The list of the Extender may leave out the places whose book stands: such a place never stays unseen below the lowest level.</summary>
    [Fact]
    public void A_place_that_was_not_asked_comes_back_all_the_same() => Forgotten(null);

    static void Forgotten(Func<string, string, string> edit)
    {
        var game = new MiniDetail(edit: edit) { FindsOnlyEnabled = true };
        game.Enter(MiniDetail.Library);
        game.ChooseLevel(3);
        game.SetBook(game.Places[0], true);
        game.ChooseLevel(0);
        game.SetBook(game.Places[0], false);
        Assert.True(game.Places[0].Visible);
    }

    /// <summary>Told once, after the works, when he picks the level; not at each load, nor by the menu while it is open.</summary>
    [Fact]
    public void Without_the_extender_he_is_told_once() => Tell(null);

    static void Tell(Func<string, string, string> edit)
    {
        var game = new MiniDetail(edit: edit) { Extender = false };
        game.ChooseLevel(2);
        Assert.Empty(game.Said);
        game.ChooseLevel(3);
        Assert.Equal(["The glass stays"], game.Said);
        game.Load();
        game.Enter(MiniDetail.Library);
        game.ChooseLevel(3);
        game.ChooseTheme(2);
        IsGlassAsAsked(game);
        Assert.Single(game.Said);
        // It is installed later: the glass goes, and nobody has to choose again.
        game.Extender = true;
        game.Load();
        IsGlassAsAsked(game);
        Assert.Single(game.Said);
        game.ChooseLevel(0);
        IsGlassAsAsked(game);

        // With it, there is nothing to say. Then it is taken out of a game whose glass it had hidden: none of its functions may be asked for.
        game = new MiniDetail(edit: edit);
        game.Enter(MiniDetail.Library);
        game.ChooseLevel(3);
        Assert.Empty(game.Said);
        game.Extender = false;
        game.Load();
        IsGlassAsAsked(game);
        game.ChooseLevel(0);
        IsGlassAsAsked(game);
    }

    // ---- What it costs

    /// <summary>The library as it is, 618 places. Above the lowest level no script of a place runs when the room loads, and the controller listens to no door.</summary>
    [Theory, InlineData(0), InlineData(2)]
    public void A_visit_costs_nothing_above_the_lowest_level(int level) => Free(level, null);

    static void Free(int level, Func<string, string, string> edit)
    {
        var game = new MiniDetail(places: 618, edit: edit);
        game.ChooseLevel(level);
        game.Load();
        game.Stacks.Clear();
        game.Enter(MiniDetail.Library);
        Assert.Empty(game.Stacks);
    }

    /// <summary>With as many markers as the castle has, and its three themes whole: what a pass spends on the level when there is none.</summary>
    [Fact]
    public void The_full_level_adds_nothing_worth_measuring_to_a_pass()
    {
        Assert.InRange(FramesOf(null) - FramesOf((script, text) => script == Controller ? text.Replace("\tMarkDetail(All, Wanted, Level)\n", "") : text), 1, 3);

        static int FramesOf(Func<string, string, string> edit)
        {
            var game = new MiniDetail(perTheme: 150, edit: edit);
            game.Load();
            game.Stacks.Clear();
            game.CloseMenu();
            return Assert.Single(game.Stacks).Time.Frames;
        }
    }

    /// <summary>All the scripts of the game share the hundred instructions of a frame. The chests of the library spend 580 frames of them at the first visit after a load, and 130
    /// to 320 at the next ones: with every place empty, the lowest level adds about half of that. A full library has no place to hide.</summary>
    [Fact]
    public void A_visit_at_the_lowest_level_stays_short()
    {
        var game = new MiniDetail(places: 618);
        game.ChooseLevel(3);
        game.Load();
        game.Stacks.Clear();
        game.Enter(MiniDetail.Library);
        Assert.InRange(Frames(game), 1, 300);
        IsGlassAsAsked(game);
        game.Enter(MiniDetail.Hall);
        game.Stacks.Clear();
        game.Enter(MiniDetail.Library);
        Assert.InRange(Frames(game), 1, 150);
        game.Enter(MiniDetail.Hall);
        game.Load();
        game.Stacks.Clear();
        game.Enter(MiniDetail.Library);
        Assert.InRange(Frames(game), 1, 150); // no second round after a load
        Assert.All(game.Stacks, s => Assert.InRange(s.Time.Frames, 0, 5)); // each place on its own
        IsGlassAsAsked(game);

        static int Frames(MiniDetail game) => game.Stacks.Sum(s => s.Instructions) / ScriptTime.InstructionsPerFrame;
    }

    /// <summary>The menu writes a number and closes: no message, no marker, no place.</summary>
    [Fact]
    public void Choosing_a_level_keeps_no_menu_waiting()
    {
        var game = new MiniDetail(places: 618);
        game.Enter(MiniDetail.Library);
        game.ChooseLevel(3);
        Assert.Equal(0, game.Stacks.First(s => s.Name == "SetLevel").Time.Frames);
    }

    // ---- What is said, and the names that nothing else checks

    [Fact]
    public void Each_level_has_a_name_and_a_line()
    {
        var detail = new Papyrus.Instance(File.ReadAllText(Path.Combine(Repository.Scripts, Detail + ".psc")), new MiniDetail());
        Assert.Equal(["High King's Splendor (full)", "Jarl's Comfort (high)", "Thane's Measure (medium)", "Hearth and Bread (low)"], Enumerable.Range(0, 4).Select(l => (string)detail.Call("Name", l)));
        var lines = Enumerable.Range(0, 4).Select(l => (string)detail.Call("Describe", l)).ToList();
        Assert.Equal(4, lines.Distinct().Count());
        Assert.All(lines, l => Assert.InRange(l.Length, 40, 260)); // the longest line of the menu today
        Assert.Contains("Papyrus Extender", lines[3]);
        Assert.Equal((lines[0], "High King's Splendor (full)"), ((string)detail.Call("Describe", 7), (string)detail.Call("Name", -1)));
    }

    /// <summary>MeshWriter names a shape of glass after its rank: a glass book is one shape, so all of them have the name that the script hides.</summary>
    [Fact]
    public void Every_glass_book_has_the_shape_that_the_script_hides()
    {
        Assert.Contains("$\"Glass {nif.GetShapes().Count}\"", File.ReadAllText(Path.Combine(Repository.Tools, "containers", "MeshWriter.cs")));
        Assert.Contains("ToggleChildNode(akPlace, \"Glass 0\", ", File.ReadAllText(Path.Combine(Repository.Scripts, Glass + ".psc")));
        var recipes = Directory.GetFiles(Path.Combine(Repository.Meshes, "Books"), "Glass*.json");
        Assert.Equal(25, recipes.Length);
        Assert.All(recipes, r => Assert.Single(System.Text.Json.JsonDocument.Parse(File.ReadAllText(r)).RootElement.GetProperty("parts").EnumerateArray()));
    }

    [Fact]
    public void No_variable_of_the_controller_relies_on_an_initial_value() =>
        Assert.Equal(["Refreshed"], Regex.Matches(File.ReadAllText(Path.Combine(Repository.Scripts, Controller + ".psc")), @"^(?!\s)\w+(?:\[\])? (\w+) *=", RegexOptions.Multiline).Select(m => m.Groups[1].Value));

    // ---- Each rule broken on purpose: the check above that watches it must fail

    public static TheoryData<string, string, string, string> Broken => new()
    {
        // The level counts after what the elements show.
        { "castle", Controller, "\tMarkDetail(All, Wanted, Level)\n", "" },
        { "castle", Controller, "akWanted[Layer] = False\n", "\n" },
        { "castle", Controller, "akWanted, aiLevel <= Index)", "akWanted, aiLevel < Index)" },
        { "castle", Controller, "If aiLevel < 3\n", "If aiLevel < 4\n" },
        { "castle", Controller, "If aiLevel == 1\n\t\t\t\tMarkOne", "If aiLevel == 2\n\t\t\t\tMarkOne" },
        { "castle", Controller, "Index = Rest.Length ;", ";" },
        { "castle", Controller, "Layer >= 0 && akWanted[Layer]", "Layer >= 0" },
        { "design", Controller, "aiLevel <= Index", "aiLevel == 0" },
        // At level 0 as well, the markers that start on are asked to stay on.
        { "design", Controller, "Form[] Always = ToArray(BSC_Detail.Always())", "Form[] Always = ToArray(None)" },
        // A load in the middle.
        { "castle", Controller, "\t\t\takWas[Index] = abOn\n", "" },
        { "castle", Controller, "\tApplied = All\n\tAppliedOn = Was\n\tToggle(All, Was, Wanted, False, akSign, aiRun)", "\tToggle(All, Was, Wanted, False, akSign, aiRun)\n\tApplied = All\n\tAppliedOn = Was" },
        { "castle", Controller, "\t\t\tIf aiRun != Run\n\t\t\t\tReturn\n\t\t\tEndIf\n", "" },
        { "castle", Controller, "While Index > 0 && aiRun == Run", "While Index > 0" },
        { "castle", Controller, "Run += 1", "Run += 0" },
        { "castle", Controller, "\tIf aiRun != Run\n\t\tReturn\n\tEndIf\n\t; Cycling", "\t; Cycling" },
        { "castle", Controller, "\tIf aiRun != Run\n\t\tReturn ; darkening", "\tIf False\n\t\tReturn ; darkening" },
        { "sign", Controller, "If Sign && aiRun == Run", "If Sign" },
        { "count", Controller, "If akWanted[Index] == abOn && akWas[Index] != abOn", "If akWanted[Index] == abOn" },
        { "absurd", Detail, "If Value < 0 || Value > 3", "If Value < 0 && Value > 3" },
        { "absurd", Detail, "aiLevel = 0\n", "\n" },
        { "crooked", Controller, "Half.Length != Layers.Length", "Half.Length == -1" },
        // The glass.
        { "glass", Controller, "\t\tFollowLevel(Level)\n", "" },
        { "glass", Controller, "GlassDue = True ;", ";" },
        { "glass", Controller, "\t\tGlassDue = True\n\t\tUnsaid", "\t\tUnsaid" },
        { "glass", Controller, "\t\tRegisterForMenu(\"Loading Menu\")\n", "" },
        { "glass", PlaceScript, "\t\t\tBSC_Glass.ShowBook(Self, False)\n", "" },
        { "glass", PlaceScript, "GoToState(\"Unseen\")", "GoToState(\"\")" },
        { "glass", Glass, "\"Glass 0\", !abShown", "\"Glass 0\", True" },
        { "forgotten", PlaceScript, "\t\tIf BSC_Detail.HidesBooks()\n", "\t\tIf True\n" },
        { "told", Controller, "\t\tUnsaid = False\n", "" },
        { "told", Controller, "Unsaid = AtLowest && !BSC_Glass.IsSupported()", "Unsaid = AtLowest" },
        { "told", Controller, "If (aiLevel == 3) != AtLowest", "If aiLevel == 3 || AtLowest" },
        { "told", Glass, "If IsSupported() && akPlace.Is3DLoaded()", "If akPlace.Is3DLoaded()" },
        // What runs each time the room loads.
        { "free", PlaceScript, "Event OnUpdate()\n", "Event OnLoad()\n\tFollow()\nEndEvent\n\nEvent OnUpdate()\n" },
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
            "castle" => () => { for (int seed = 1; seed <= 40; seed++) Play(seed, Edit); },
            "glass" => () => { for (int seed = 1; seed <= 40; seed++) Visit(seed, Edit); },
            "sign" => () => Foreign(Edit),
            "count" => () => Count(edit: Edit),
            "design" => () => Design(Edit),
            "absurd" => () => Absurd(4, Edit),
            "crooked" => () => Crooked(Edit),
            "forgotten" => () => Forgotten(Edit),
            "told" => () => Tell(Edit),
            "free" => () => Free(0, Edit),
            _ => throw new ArgumentException(check),
        };
        var failure = Record.Exception(run);
        Assert.True(failure != null, "nothing noticed");
        Assert.False(failure is Xunit.Sdk.ContainsException, "the rule is not written that way any more");
    }
}
