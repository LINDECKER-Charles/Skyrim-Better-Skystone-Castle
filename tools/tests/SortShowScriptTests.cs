using System.Text.RegularExpressions;

namespace CastleTests;

/// <summary>The show of a sorting, on the text of the real script: whatever happens and in whatever order, everything ends hidden and still, and whoever sorts never waits for it.</summary>
public class SortShowScriptTests
{
    public static IEnumerable<object[]> Seeds => Enumerable.Range(1, 60).Select(s => new object[] { s });

    /// <summary>The cart moved to the middle of the sorting hall in 1.1.0: the marker and the goods start from the places of the plugin, wherever a save left them.</summary>
    [Fact]
    public void The_show_starts_from_the_places_of_the_plugin()
    {
        var stage = new Stage();
        stage.Play();
        stage.Run(1.0);
        Assert.True(stage.Placed);
        Assert.True(stage.Shown > 0);
        stage.End();
        stage.RunToTheEnd();
        stage.IsAtRest();
    }

    [Theory, InlineData(0.0), InlineData(0.4), InlineData(3.0), InlineData(8.0)]
    public void It_lasts_as_long_as_the_sorting_and_long_enough_to_be_seen(double sorting)
    {
        var stage = new Stage();
        stage.Play();
        stage.Run(sorting);
        stage.End();
        double over = stage.RunToTheEnd();
        Assert.InRange(over, 2, sorting + 6);
        Assert.True(stage.Shown >= 4);
        Assert.Equal(1, stage.Closings);
        stage.IsAtRest();
    }

    /// <summary>One after the other, and each one moves from the moment it shows until it fades, always up.</summary>
    [Fact]
    public void The_goods_rise_one_after_the_other()
    {
        var stage = new Stage();
        stage.Play();
        var left = new List<Stage.Good>();
        var high = new Dictionary<Stage.Good, double>();
        // Until the first one leaves again.
        while (stage.Shown <= stage.Goods.Length && stage.Elapsed < 7)
        {
            stage.Run(0.05);
            if (stage.Shown > stage.Goods.Length) break;
            foreach (var good in stage.Goods.Where(g => g.On))
            {
                if (!left.Contains(good)) left.Add(good);
                Assert.True(good.Z >= high.GetValueOrDefault(good));
                high[good] = good.Z;
            }
        }
        Assert.Equal(stage.Goods, left);
        // Where they begin to fade; the last ones are still on their way.
        Assert.All(stage.Goods.Take(4), g => Assert.InRange(high[g] - Stage.Height, 75, 110.5));
        Assert.Equal(0, stage.Pauses);
    }

    /// <summary>The lid does not fall on what still rises, and does not wait after it either: the goods leave six at a time, with a pause before the first one goes again.</summary>
    [Theory, InlineData(0), InlineData(1), InlineData(2), InlineData(3)]
    public void It_closes_when_the_last_of_the_goods_fades(int level)
    {
        for (double sorting = 0; sorting < 11; sorting += 0.17)
        {
            var stage = new Stage { Level = level };
            stage.Play();
            stage.Run(sorting);
            stage.End();
            double said = stage.Now;
            while (stage.Closings == 0 && stage.Next != null) stage.Run(0.01);
            Assert.Equal((1, 0), (stage.Closings, stage.Rising));
            double faded = stage.Goods.Max(g => g.Hidden);
            // On the slowest computers nothing rises: the noises alone, and the time that the last one would have taken.
            if (level < 3) Assert.True(faded > 0 && stage.Now - Math.Max(said, faded) < 0.55, $"{sorting:0.00} s of sorting: it closes {stage.Now - Math.Max(said, faded):0.00} s late");
            else Assert.InRange(stage.Now - said, 0, 2.6 + 2);
            stage.RunToTheEnd();
            Assert.Equal(1, stage.Closings);
            stage.IsAtRest();
        }
    }

    /// <summary>Saved halfway with version 0.3.0, which did not write down which place it was: it ends without a sound, and the next one has it.</summary>
    [Fact]
    public void A_show_that_an_older_version_began()
    {
        var stage = new Stage();
        stage.Play();
        stage.Run(1);
        stage.Show["Here"] = 0;
        stage.End();
        stage.RunToTheEnd();
        Assert.Equal(0, stage.Closings);
        stage.IsAtRest();
        stage.Play();
        stage.End();
        stage.RunToTheEnd();
        Assert.Equal(1, stage.Closings);
    }

    [Fact]
    public void Without_its_sound_it_still_ends()
    {
        var stage = new Stage { IsMute = true };
        stage.Play();
        stage.End();
        stage.RunToTheEnd();
        stage.IsAtRest();
    }

    /// <summary>The sorting was cut by a script error: nobody says that it is over.</summary>
    [Fact]
    public void It_stops_by_itself()
    {
        var stage = new Stage();
        stage.Play();
        Assert.InRange(stage.RunToTheEnd(), 10, 15);
        Assert.Equal(0, stage.Closings);
        stage.IsAtRest();
        stage.End();
        Assert.Null(stage.Next);
        // And it starts again the next time.
        stage.Play();
        stage.End();
        stage.RunToTheEnd();
        Assert.Equal(1, stage.Closings);
    }

    [Fact]
    public void A_long_sorting_that_asks_again_keeps_it_going()
    {
        var stage = new Stage();
        for (int i = 0; i < 60; i++) { stage.Play(); stage.Run(0.5); }
        Assert.Contains(stage.Goods, g => g.On);
        stage.End();
        Assert.InRange(stage.RunToTheEnd(), 30, 36);
        Assert.Equal(1, stage.Closings);
        stage.IsAtRest();
    }

    /// <summary>However often it is asked for, the next step comes.</summary>
    [Fact]
    public void Asking_again_and_again_does_not_put_it_off()
    {
        var stage = new Stage();
        for (int i = 0; i < 200; i++) { stage.Play(); stage.Run(0.02); }
        Assert.True(stage.Shown >= 4);
    }

    [Fact]
    public void The_end_without_a_beginning_does_nothing()
    {
        var stage = new Stage();
        stage.End();
        Assert.Null(stage.Next);
        stage.IsAtRest();
    }

    [Fact]
    public void Nothing_happens_without_the_marker()
    {
        var stage = new Stage { IsMissing = true };
        stage.Play();
        stage.End();
        Assert.Null(stage.Next);
    }

    [Fact]
    public void Nothing_shows_in_an_empty_room()
    {
        var stage = new Stage { PlayerIsHere = false };
        stage.Play();
        stage.RunToTheEnd();
        Assert.Equal((0, 0), (stage.Shown, stage.Noises));
        stage.IsAtRest();
    }

    /// <summary>The player takes the door in the middle; the game tells the marker so, or not.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void Leaving_the_room_ends_it(bool told)
    {
        for (double when = 0; when < 7; when += 0.13)
        {
            var stage = new Stage();
            stage.Play();
            stage.Run(when);
            stage.WalkOut(told);
            stage.RunToTheEnd();
            stage.IsAtRest();
            stage.PlayerIsHere = true;
            stage.Play();
            stage.End();
            stage.RunToTheEnd();
            Assert.Equal(1, stage.Closings);
            stage.IsAtRest();
        }
    }

    /// <summary>Its next step was lost, with goods in the air: the visit after that hides them, and so does asking for it again.</summary>
    [Fact]
    public void A_show_that_lost_its_step_comes_back()
    {
        Stage Lost()
        {
            var stage = new Stage();
            stage.Play();
            stage.Run(2);
            stage.Next = null;
            return stage;
        }
        var visited = Lost();
        visited.Show.Call("OnCellAttach");
        visited.IsAtRest();
        var asked = Lost();
        asked.Run(5);
        asked.Play();
        asked.End();
        asked.RunToTheEnd();
        asked.IsAtRest();
    }

    /// <summary>All of it at once, in the middle of a step too: the game lets another script in at each of its answers.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void Whatever_happens_it_ends_at_rest(int seed)
    {
        var random = new Random(seed);
        var stage = new Stage { Level = random.Next(4), LoadsIn = random.Next(3) * 0.4 };
        for (int i = 0; i < 60; i++)
        {
            if (random.Next(3) == 0) stage.Meanwhile = (random.Next(1, 25), () => Something(stage, random));
            else Something(stage, random);
            stage.Run(random.NextDouble() * 1.5);
        }
        stage.Meanwhile = null;
        stage.End();
        stage.RunToTheEnd();
        stage.IsAtRest();
    }

    static void Something(Stage stage, Random random)
    {
        switch (random.Next(6))
        {
            case 0 or 1: stage.Play(); break;
            case 2 or 3: stage.End(); break;
            case 4: stage.WalkOut(random.Next(2) == 0); break;
            default:
                if (!stage.PlayerIsHere) { stage.PlayerIsHere = true; stage.Show.Call("OnCellAttach"); }
                break;
        }
    }

    [Theory, InlineData(0, 6), InlineData(1, 6), InlineData(2, 3), InlineData(3, 0)]
    public void A_weak_computer_shows_less_and_hears_as_much(int level, int goods)
    {
        var stage = new Stage { Level = level };
        stage.Play();
        stage.Run(6);
        stage.End();
        stage.RunToTheEnd();
        Assert.Equal(goods, stage.Goods.Count(g => g.WasOn));
        Assert.True(stage.Noises >= 3);
        Assert.Equal(1, stage.Closings);
        stage.IsAtRest();
    }

    /// <summary>A model that is slow to come: it is never moved without it, and still goes away.</summary>
    [Theory, InlineData(0.7), InlineData(1.8), InlineData(60)]
    public void A_model_that_comes_late_is_not_moved_before(double late)
    {
        var stage = new Stage { LoadsIn = late };
        stage.Play();
        stage.Run(3);
        stage.End();
        stage.RunToTheEnd();
        stage.IsAtRest();
    }

    // ---- The sorting cart

    [Fact]
    public void The_cart_begins_once_closed_and_ends_before_it_reports()
    {
        var stage = new Stage { Items = 3, MenuStaysFor = 4 };
        stage.Sort();
        string log = string.Join(" ", stage.Log.Where(l => l is "Closed" or "Play" or "End" or "Report"));
        Assert.Equal("Closed Play End Report", log);
        Assert.Equal(0, stage.Items);
    }

    [Fact]
    public void An_empty_cart_shows_nothing()
    {
        var stage = new Stage();
        stage.Sort();
        stage.RunToTheEnd();
        Assert.Equal((0, 0, 0), (stage.Shown, stage.Noises, stage.Closings));
    }

    /// <summary>What the show adds to a sorting: next to nothing, because everything it does runs on its own thread.</summary>
    [Theory, InlineData(1), InlineData(30), InlineData(300)]
    public void The_sorting_takes_no_longer(int items)
    {
        int With(bool missing)
        {
            var stage = new Stage { Items = items, IsMissing = missing };
            stage.Sort();
            return stage.Time.Frames;
        }
        Assert.InRange(With(missing: false) - With(missing: true), 0, 2 + items / 40);
        // Against the script as it was: asking how much there is, and a few instructions a time.
        var plain = new Stage { Items = items, Before = true };
        plain.Sort();
        Assert.InRange(With(missing: false) - plain.Time.Frames, 0, 3 + items / 40);
    }

    /// <summary>One step leaves time to the other scripts, and to the next one.</summary>
    [Fact]
    public void A_step_is_short()
    {
        var stage = new Stage();
        stage.Play();
        stage.Run(12);
        Assert.InRange(stage.LongestStep, 1, 20);
    }
}

/// <summary>A room with the marker of a show and its goods, and the clock of the game.</summary>
sealed class Stage : Papyrus.IHost
{
    public const double Height = 100;

    /// <summary>The marker went back to its place in the plugin: a save of 0.3 to 1.1.0-essai.2 keeps the cart show 256 units north of the cart.</summary>
    public bool Placed;
    const double Start = 20;

    public sealed class Good(int number)
    {
        public int Number { get; } = number;
        public bool On, WasOn, Fading;
        public double Since, Hidden, X, Y, Z = Height;
        public (double X, double Y, double Z, double Speed)? Goal;
    }

    sealed record Thing(string Name);

    static readonly string ShowText = Read("BSC_SortShow"), ChestText = Read("BSC_SortChest");

    readonly Papyrus.Instance chest;
    readonly object room = new Thing("Room"), away = new Thing("Away"), player = new Thing("Player"), noise = new Thing("Noise"), closing = new Thing("Closing"), gleam = new Thing("Gleam"),
        source = new Thing("Source"), message = new Thing("Message");
    int calls, step;

    public Stage()
    {
        Show = new(ShowText, this);
        Goods = Enumerable.Range(0, 6).Select(i => new Good(i)).ToArray();
        Show["Goods"] = Goods.ToArray<object>();
        Show["Noises"] = Goods.Select(_ => noise).ToArray();
        (Show["Gleam"], Show["Source"], Show["Reach"], Show["Rise"]) = (gleam, source, 34.0, 110.0);
        chest = new([Regex.Replace(ChestText, @"State Sorting.*?EndState", "", RegexOptions.Singleline),
            "Int Function Store(Form akItem, ObjectReference akSource)\nakSource.RemoveItem(akItem)\nReturn 1\nEndFunction"], this);
        (chest["SortedMessage"], chest["UnsortedMessage"]) = (message, message);
    }

    static string Read(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc"));

    public Papyrus.Instance Show { get; }
    public Good[] Goods { get; }
    public bool IsMissing { get; set; }
    public bool PlayerIsHere { get; set; } = true;
    public int Level { get; set; }

    /// <summary>Seconds that a model needs to appear.</summary>
    public double LoadsIn { get; set; }
    public double Now { get; private set; } = Start;
    public double Elapsed => Now - Start;

    /// <summary>When the next step comes.</summary>
    public double? Next { get; set; }
    public int Shown { get; private set; }
    public int Noises { get; private set; }
    public int Closings { get; private set; }

    /// <summary>What was still on its way up when it closed.</summary>
    public int Rising { get; private set; }

    /// <summary>Without the sound of version 0.3.1.</summary>
    public bool IsMute { get; set; }

    /// <summary>Times that something stopped on its way up.</summary>
    public int Pauses { get; private set; }
    public int LongestStep { get; private set; }

    /// <summary>Runs in the middle of a step, that many answers of the game later.</summary>
    public (int In, Action Do)? Meanwhile { get; set; }

    public int Items { get; set; }
    public int MenuStaysFor { get; set; }

    /// <summary>The cart sorts as it did before there was a show.</summary>
    public bool Before { get; set; }
    public List<string> Log { get; } = [];
    public ScriptTime Time { get; } = new();

    public void Play() => Show.Call("Play", 0x0F0340);

    public void End() => Show.Call("End", 0x0F0340);

    public void Sort() => chest.Call("OnActivate", player);

    public void WalkOut(bool told)
    {
        PlayerIsHere = false;
        foreach (var good in Goods) good.Hidden = 0;
        if (told) Show.Call("OnCellDetach");
    }

    public void Run(double seconds)
    {
        double until = Now + seconds;
        while (Next is { } next && next <= until)
        {
            Pass(Math.Max(next, Now) - Now);
            Next = null;
            Step();
        }
        Pass(until - Now);
    }

    /// <returns>Seconds since the stage was made.</returns>
    public double RunToTheEnd()
    {
        for (int i = 0; Next != null; i++)
        {
            Assert.True(i < 500, "the show never ends");
            Run(0.1);
        }
        return Elapsed;
    }

    public void IsAtRest()
    {
        Assert.All(Goods, g => Assert.False(g.On, $"{g.Number} stays in the air"));
        Assert.Null(Next);
        Assert.Equal(0, Show["Step"]);
    }

    void Step()
    {
        step = 0;
        Show.Call("OnUpdate");
        LongestStep = Math.Max(LongestStep, step);
    }

    void Pass(double seconds)
    {
        const double slice = 0.01;
        for (; seconds > 1e-9; seconds -= slice)
        {
            double time = Math.Min(slice, seconds);
            Now += time;
            foreach (var good in Goods.Where(g => g.On && !g.Fading && Now - g.Since > 0.8 && g.Goal == null)) Pauses++;
            foreach (var good in Goods.Where(g => g.On && g.Goal != null))
            {
                var (x, y, z, speed) = good.Goal.Value;
                double left = Math.Sqrt(Math.Pow(x - good.X, 2) + Math.Pow(y - good.Y, 2) + Math.Pow(z - good.Z, 2)), share = left <= speed * time ? 1 : speed * time / left;
                (good.X, good.Y, good.Z) = (good.X + (x - good.X) * share, good.Y + (y - good.Y) * share, good.Z + (z - good.Z) * share);
                if (share == 1) good.Goal = null;
            }
        }
    }

    bool HasModel(Good good) => good.On && PlayerIsHere && Now - good.Since >= LoadsIn;

    public void Spend(int instructions) => Time.Ran(instructions);

    public object Call(object target, string function, object[] arguments)
    {
        Time.Asked(function);
        // What the game answers at once lets nobody in.
        if (function is not ("GetFormFromFile" or "PluginName" or "Level" or "EnableNoWait" or "DisableNoWait" or "RegisterForSingleUpdate" or "UnregisterForUpdate" or "Play" or "End" or "Cos" or "Sin" or "Sqrt" or "Cart"))
        {
            calls++;
            step++;
            if (Meanwhile is var (left, act))
            {
                Meanwhile = left > 1 ? (left - 1, act) : null;
                if (left <= 1) act();
            }
        }
        return (target, function) switch
        {
            (Papyrus.Library { Name: "BSC_SortShow" }, _) => OfTheShow(function, arguments),
            (Papyrus.Library { Name: "BSC_Hall" }, "PluginName") => "BetterSkystoneCastle.esp",
            (Papyrus.Library { Name: "BSC_Detail" }, "Level") => Level,
            (Papyrus.Library { Name: "Math" }, "Cos") => Math.Cos((double)arguments[0] * Math.PI / 180),
            (Papyrus.Library { Name: "Math" }, "Sin") => Math.Sin((double)arguments[0] * Math.PI / 180),
            (Papyrus.Library { Name: "Math" }, "Sqrt") => Math.Sqrt((double)arguments[0]),
            (Papyrus.Library { Name: "Game" }, "GetFormFromFile") => IsMissing ? null : (int)arguments[0] switch { 0x0F0340 => Show, 0x0F0350 => IsMute ? null : closing, _ => throw new NotSupportedException($"{arguments[0]:X}") },
            (Papyrus.Library { Name: "Game" }, "GetPlayer") => player,
            (Papyrus.Library { Name: "Utility" }, "GetCurrentRealTime") => Now,
            (Papyrus.Library { Name: "Utility" }, "Wait") => null,
            (Papyrus.Library { Name: "UI" }, "IsMenuOpen") => MenuStaysFor-- > 0 || Closed(),
            (Papyrus.Instance, "GetNumItems") => Items,
            (Papyrus.Instance, "GetNthForm") => "Item",
            (Papyrus.Instance, "RemoveItem") => Items--,
            (Papyrus.Instance, "BlockActivation" or "GoToState") => null,
            (Papyrus.Instance, "GetParentCell") => room,
            (Papyrus.Instance, "MoveToMyEditorLocation") => Placed = true,
            (Papyrus.Instance, "GetPositionX" or "GetPositionY") => 0.0,
            (Papyrus.Instance, "GetPositionZ") => Height,
            (Papyrus.Instance, "RegisterForSingleUpdate") => Next = Now + (double)arguments[0],
            (Papyrus.Instance, "UnregisterForUpdate") => Next = null,
            (Thing { Name: "Player" }, "GetParentCell") => PlayerIsHere ? room : away,
            (Thing { Name: "Noise" }, "Play") => Heard(ref arguments[0], () => Noises++),
            (Thing { Name: "Closing" }, "Play") => Heard(ref arguments[0], () => (Closings, Rising) = (Closings + 1, Goods.Count(g => g.On && !g.Fading))),
            (Thing { Name: "Gleam" }, "Play") => arguments[1] is > 0.0 ? null : throw new InvalidOperationException("a gleam without an end"),
            (Thing { Name: "Message" }, "Show") => Logged("Report"),
            (Good good, _) => Handle(good, function, arguments),
            _ => throw new NotSupportedException($"{target}.{function}"),
        };
    }

    object OfTheShow(string function, object[] arguments)
    {
        if (function != "Cart" && !Before) Log.Add(function);
        return Before && function != "Cart" ? null : Show.Call(function, arguments);
    }

    bool Closed()
    {
        Log.Add("Closed");
        return false;
    }

    object Logged(string what)
    {
        Log.Add(what);
        return 0;
    }

    object Heard(ref object from, Action count)
    {
        Assert.Same(source, from);
        count();
        return 1;
    }

    object Handle(Good good, string function, object[] arguments)
    {
        switch (function)
        {
            case "MoveToMyEditorLocation":
                Assert.True(!good.On && Now - good.Hidden > 0.9, "it jumps under the eyes of the player");
                (good.X, good.Y, good.Z, good.Goal) = (0, 0, Height, null);
                return null;
            case "EnableNoWait":
                Assert.True(Placed, "the goods leave from where a save left the marker");
                Assert.True((bool)arguments[0]);
                (good.On, good.WasOn, good.Fading, good.Since) = (true, true, false, Now);
                Shown++;
                return null;
            case "DisableNoWait":
                if (good.On && (bool)arguments.FirstOrDefault(false)) good.Hidden = Now;
                (good.On, good.Fading) = (false, true);
                return null;
            case "StopTranslation":
                good.Goal = null;
                return null;
            case "Is3DLoaded":
                return HasModel(good);
            case "TranslateTo":
                Assert.True(!good.On || HasModel(good) || !PlayerIsHere, "moved without its model");
                good.Goal = ((double)arguments[0], (double)arguments[1], (double)arguments[2], (double)arguments[6]);
                return null;
            default: throw new NotSupportedException(function);
        }
    }
}
