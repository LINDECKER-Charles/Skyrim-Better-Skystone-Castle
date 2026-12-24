namespace CastleTests;

/// <summary>The map of the Skyshards on the text of its real scripts: what a hold shows once all its Skyshards are found, whatever the preview does and however old the save is.</summary>
public class SkyMapScriptTests
{
    const int Falkreath = 0, Whiterun = 4;

    // ---- A hold turns to gold

    [Fact]
    public void The_last_Skyshard_of_a_hold_turns_that_hold_to_gold_and_no_other()
    {
        var game = new Game();
        game.Enter();
        foreach (int shard in game.Members(Falkreath).Skip(1)) game.Absorb(shard);
        game.Enter();
        Assert.Empty(game.GoldHolds);
        Assert.Empty(game.Notices);

        game.Absorb(game.Members(Falkreath)[0]);
        game.Absorb(game.Members(Whiterun)[0]);
        game.Enter();
        Assert.Equal([Falkreath], game.GoldHolds);
        Assert.Equal([Falkreath], game.WholeHolds);
        Assert.Equal(["Falkreath: every Skyshard is found. Its crystals turn to gold."], game.Notices);
    }

    /// <summary>The player still points at the crystals of the map to travel: the golden ones only stand around them.</summary>
    [Fact]
    public void The_crystals_of_a_golden_hold_stay_on_the_map()
    {
        var game = new Game();
        game.Finish(Whiterun);
        game.Enter();
        Assert.All(game.Crystals.Select((c, i) => (c, i)), c => Assert.Equal(game.Members(Whiterun).Contains(c.i), c.c.On));
    }

    [Fact]
    public void Two_holds_finished_on_one_journey_are_both_told()
    {
        var game = new Game();
        game.Enter();
        game.Finish(Falkreath);
        game.Finish(Whiterun);
        game.Enter();
        Assert.Equal([Falkreath, Whiterun], game.GoldHolds);
        Assert.Equal(2, game.Notices.Count);
    }

    /// <summary>The player is in the room and uses the lectern: that pass reads every absorbed Skyshard again.</summary>
    [Fact]
    public void A_hold_finished_while_the_map_is_loaded_turns_at_the_lectern()
    {
        var game = new Game();
        game.Enter();
        game.Finish(Whiterun);
        Assert.Empty(game.GoldHolds);
        game.Use();
        Assert.Equal([Whiterun], game.GoldHolds);
        Assert.Single(game.Notices);
    }

    // ---- The preview

    [Fact]
    public void A_preview_shows_every_hold_in_gold_and_leaves_as_it_came()
    {
        var game = new Game();
        game.Finish(Falkreath);
        game.Enter();
        game.Preview(true);
        Assert.Equal(Enumerable.Range(0, 9), game.GoldHolds);
        Assert.Equal(Enumerable.Range(0, 9), game.WholeHolds);
        game.Preview(false);
        Assert.Equal([Falkreath], game.GoldHolds);
        Assert.Equal([Falkreath], game.WholeHolds);
        Assert.Equal([Falkreath], game.KnownHolds);
        Assert.Empty(game.Notices);
    }

    /// <summary>What a preview shows is no news, and it does not use up the news of the day the hold is really finished.</summary>
    [Fact]
    public void A_hold_finished_after_a_preview_is_told()
    {
        var game = new Game();
        game.Enter();
        game.Preview(true);
        game.Preview(false);
        Assert.Empty(game.Notices);
        game.Finish(Whiterun);
        game.Enter();
        Assert.Single(game.Notices);
    }

    [Fact]
    public void A_preview_that_ends_in_the_middle_of_a_pass_leaves_no_gold_behind()
    {
        var game = new Game();
        game.Finish(Falkreath);
        game.Enter();
        game.Interruption = () => game.Preview(false);
        game.Preview(true);
        Assert.Null(game.Interruption);
        Assert.Equal([Falkreath], game.GoldHolds);
        Assert.All(game.Crystals.Select((c, i) => (c, i)), c => Assert.Equal(game.Members(Falkreath).Contains(c.i), c.c.On));
    }

    // ---- Saves

    [Fact]
    public void Loading_again_changes_nothing_and_says_nothing()
    {
        var game = new Game();
        game.Enter();
        game.Finish(Falkreath);
        for (int i = 0; i < 4; i++) game.Enter();
        Assert.Equal([Falkreath], game.GoldHolds);
        Assert.Single(game.Notices);
    }

    /// <summary>The save has the zones with none of the new variables, the marker of the finished hold already on, and golden crystals that it has never seen.</summary>
    [Fact]
    public void A_save_where_a_hold_was_already_whole_gets_its_gold_without_a_word()
    {
        var game = new Game();
        game.Finish(Whiterun);
        game.OlderEnter();
        Assert.Empty(game.GoldHolds);
        Assert.Equal([Whiterun], game.WholeHolds);
        game.Enter();
        Assert.Equal([Whiterun], game.GoldHolds);
        Assert.Empty(game.Notices);
        game.Finish(Falkreath);
        game.Enter();
        Assert.Equal(["Falkreath: every Skyshard is found. Its crystals turn to gold."], game.Notices);
    }

    /// <summary>A save gives a new variable zero, whatever its first value says: that must be the first value.</summary>
    [Fact]
    public void The_new_variables_start_as_a_save_leaves_them()
    {
        var zone = new Game().Zones[0];
        Assert.Equal((false, 0), ((bool)zone["Finished"], (int)zone["Told"]));
    }

    [Fact]
    public void A_patch_without_the_golden_crystals_still_lights_its_map()
    {
        var game = new Game { HasGolds = false };
        game.Finish(Falkreath);
        game.Use();
        Assert.Equal([Falkreath], game.WholeHolds);
        Assert.Empty(game.GoldHolds);
        Assert.Empty(game.Notices);
        Assert.Equal(game.Members(Falkreath).Length, game.Crystals.Count(c => c.On));
    }

    // ---- Time

    /// <summary>One call for the gold of a hold, and none more on the crystals than before.</summary>
    [Fact]
    public void A_pass_touches_each_crystal_and_each_gold_once()
    {
        var game = new Game();
        game.Finish(Falkreath);
        game.Enter();
        Assert.All(game.Crystals, c => Assert.Equal(1, c.Touched));
        Assert.All(game.Golds, g => Assert.Equal(1, g.Touched));
    }

    [Fact]
    public void The_lectern_answers_before_the_map_changes()
    {
        var game = new Game();
        game.Finish(Falkreath);
        game.Use();
        Assert.Equal(0, game.TouchedWhenTold);
        Assert.InRange(game.WaitedForMessage, 0, 5);
    }

    /// <summary>The same names as in the menu, which the map cannot ask without SkyUI.</summary>
    [Fact]
    public void The_holds_have_the_names_of_the_menu()
    {
        var game = new Game();
        var menu = new Papyrus.Instance(Source("BSC_MenuPages"), game);
        Assert.Equal((object[])menu.Call("HoldTitles"), Enumerable.Range(0, 9).Select(i => game.Map.Call("HoldTitle", i)));
    }

    static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc"));

    /// <summary>The map, its nine holds and their 108 crystals, and what the game does of them.</summary>
    sealed class Game : Papyrus.IHost
    {
        public sealed class Reference
        {
            public bool On;
            public int Touched;
        }

        sealed record List(System.Collections.Generic.List<object> Items);

        static readonly int[] Sizes = [10, 15, 8, 12, 18, 10, 8, 12, 15];

        readonly object player = new(), guide = new();
        readonly object[] shards = Enumerable.Range(0, Sizes.Sum()).Select(i => (object)$"shard {i}").ToArray();
        readonly List absorbed = new([]);
        readonly Dictionary<Papyrus.Instance, bool> known = [];
        readonly Reference[] wholes = Sizes.Select(_ => new Reference()).ToArray();
        readonly ScriptTime time = new();
        bool previewing;

        public Game()
        {
            Crystals = shards.Select(_ => new Reference()).ToArray();
            Golds = Sizes.Select(_ => new Reference()).ToArray();
            Map = new(Source("BSC_SkyshardMap"), this);
            (Map["Shards"], Map["Lights"], Map["AbsorbedShards"]) = (new List([.. shards]), new List([.. Crystals]), absorbed);
            Zones = Sizes.Select((size, i) =>
            {
                var zone = new Papyrus.Instance(Source("BSC_SkyZone"), this);
                (zone["Members"], zone["WholeMarker"]) = (Enumerable.Range(Sizes.Take(i).Sum(), size).Cast<object>().ToArray(), wholes[i]);
                known[zone] = false;
                return zone;
            }).ToArray();
        }

        public Papyrus.Instance Map { get; }
        public Papyrus.Instance[] Zones { get; }
        public Reference[] Crystals { get; }
        public Reference[] Golds { get; }
        public bool HasGolds { get; set; } = true;
        public List<string> Notices { get; } = [];

        /// <summary>Comes once, in the middle of the first crystals that a pass shows.</summary>
        public Action Interruption { get; set; }

        /// <summary>When the lectern spoke: what the pass had already changed, and how many frames the player had waited.</summary>
        public int TouchedWhenTold { get; private set; } = -1;
        public int WaitedForMessage { get; private set; }

        public IEnumerable<int> GoldHolds => Enumerable.Range(0, 9).Where(i => Golds[i].On);
        public IEnumerable<int> WholeHolds => Enumerable.Range(0, 9).Where(i => wholes[i].On);
        public IEnumerable<int> KnownHolds => Enumerable.Range(0, 9).Where(i => known[Zones[i]]);

        public int[] Members(int hold) => ((object[])Zones[hold]["Members"]).Cast<int>().ToArray();

        public void Absorb(int shard) => absorbed.Items.Add(shards[shard]);

        public void Finish(int hold)
        {
            foreach (int shard in Members(hold)) Absorb(shard);
        }

        public void Enter() => Map.Call("OnLoad");
        public void Use() => Map.Call("OnActivate", player);

        public void Preview(bool on)
        {
            previewing = on;
            Map.Call("Refresh");
        }

        /// <summary>Comes in with the version before the golden crystals: the map is lit, and nothing knows of them.</summary>
        public void OlderEnter()
        {
            HasGolds = false;
            Enter();
            HasGolds = true;
            foreach (var zone in Zones) (zone["Finished"], zone["Told"]) = (false, 0);
        }

        public void Spend(int instructions) => time.Ran(instructions);

        public object Call(object target, string function, object[] arguments)
        {
            time.Asked(function);
            switch (target, function)
            {
                case (Papyrus.Library { Name: "BSC_Hall" }, "SignUp"): return null;
                case (Papyrus.Library { Name: "BSC_Hall" }, "IsPreviewing"): return previewing;
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return player;
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"):
                    Assert.Equal("BetterSkystoneCastle-Skyshards.esp", arguments[1]);
                    return arguments[0] switch
                    {
                        0xBDF => guide,
                        0xBDC => new List([.. Zones]),
                        0xFE1 => HasGolds ? new List([.. Golds]) : null,
                        _ => throw new NotSupportedException($"{arguments[0]:X}"),
                    };
                case (Papyrus.Library { Name: "Debug" }, "Notification"):
                    Notices.Add((string)arguments[0]);
                    return null;
                case (List list, "GetSize"): return list.Items.Count;
                case (List list, "GetAt"): return list.Items[(int)arguments[0]];
                case (List list, "Find"): return list.Items.IndexOf(arguments[0]);
                case (_, "Show") when target == guide:
                    (TouchedWhenTold, WaitedForMessage) = (Crystals.Concat(Golds).Concat(wholes).Sum(r => r.Touched), time.Frames);
                    return 0;
                case (Papyrus.Instance zone, "EnableNoWait" or "DisableNoWait"):
                    known[zone] = function == "EnableNoWait";
                    return null;
                case (Reference reference, "EnableNoWait" or "DisableNoWait"):
                    (reference.On, reference.Touched) = (function == "EnableNoWait", reference.Touched + 1);
                    if (Interruption is { } interruption && Array.IndexOf(Crystals, reference) >= 0)
                    {
                        Interruption = null;
                        interruption();
                    }
                    return null;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
