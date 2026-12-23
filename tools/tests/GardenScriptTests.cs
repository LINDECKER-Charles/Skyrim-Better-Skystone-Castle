using System.Text.RegularExpressions;

namespace CastleTests;

/// <summary>What the scripts of the Terraced Gardens do with what the player plants, on their own text: nothing is lost, whatever is put in the bag and whenever the game is cut short, and
/// the beds that an earlier version planted go on as they were.</summary>
public class GardenScriptTests
{
    // ---- One bed

    [Fact]
    public void A_bed_is_bare_until_something_is_planted()
    {
        var garden = new Garden();
        Assert.All(garden.Beds, b => Assert.Null(b["Sown"]));
        Assert.Empty(garden.Sprouts);
        garden.Days += 30;
        garden.Settle();
        Assert.Empty(garden.Store.Items);

        garden.Carry(("Wheat", 1));
        garden.Use(garden.Beds[0], puts: [("Wheat", 1)]);
        Assert.Equal("Wheat", garden.GrowsIn(0));
        Assert.Equal((6, 0), (garden.Sprouts.Count, garden.Player.Count("Wheat")));
        Assert.Equal("Planted", garden.Said.Single());
    }

    /// <summary>One bed takes one thing: the others of the same kind, the other plants and what does not grow all come back.</summary>
    [Fact]
    public void What_a_bed_does_not_take_comes_back()
    {
        var garden = new Garden();
        garden.Carry(("Sword", 1), ("Carrot", 9), ("Wheat", 2));
        garden.Use(garden.Beds[0], puts: [("Sword", 1), ("Carrot", 9), ("Wheat", 2)]);
        Assert.Equal("Carrot", garden.GrowsIn(0));
        Assert.Equal((1, 8, 2), (garden.Player.Count("Sword"), garden.Player.Count("Carrot"), garden.Player.Count("Wheat")));
        Assert.Equal("SomeBack 1", garden.Said.Single());
        Assert.Empty(garden.Bag.Items);
    }

    [Fact]
    public void What_does_not_grow_plants_nothing()
    {
        var garden = new Garden();
        garden.Carry(("Sword", 1));
        garden.Use(garden.Beds[0], puts: [("Sword", 1)]);
        Assert.Null(garden.Beds[0]["Sown"]);
        Assert.Equal(1, garden.Player.Count("Sword"));
        Assert.Equal("Refused", garden.Said.Single());
    }

    [Fact]
    public void A_bag_closed_empty_says_nothing()
    {
        var garden = new Garden();
        garden.Use(garden.Beds[0], puts: []);
        Assert.Null(garden.Beds[0]["Sown"]);
        Assert.Empty(garden.Said);
    }

    [Fact]
    public void A_planted_bed_is_planted_again_with_something_else()
    {
        var garden = new Garden { Hired = true };
        garden.Plant(0, "Wheat");
        garden.Days += 3.5;
        garden.Carry(("Carrot", 1));
        garden.Use(garden.Beds[0], answer: 0, puts: [("Carrot", 1)]);
        Assert.Equal("Carrot", garden.GrowsIn(0));
        Assert.Equal((1, 0), (garden.Player.Count("Wheat"), garden.Player.Count("Carrot")));
        Assert.Equal(3 * 3, garden.Store.Count("Wheat"));
        Assert.Equal(6, garden.Sprouts.Count);
        Assert.All(garden.Sprouts, s => Assert.Equal("plant of Carrot", s.Kind));
    }

    [Fact]
    public void A_bed_planted_with_what_it_has_already_costs_nothing()
    {
        var garden = new Garden { Hired = true };
        garden.Plant(0, "Wheat");
        garden.Days += .5;
        garden.Carry(("Wheat", 2));
        garden.Use(garden.Beds[0], answer: 0, puts: [("Wheat", 2)]);
        Assert.Equal(("Wheat", 2), (garden.GrowsIn(0), garden.Player.Count("Wheat")));
        garden.Days += .5;
        garden.Settle();
        Assert.Equal(3, garden.Store.Count("Wheat"));
    }

    [Theory]
    [InlineData(true, 3 * 2)]
    [InlineData(false, 3)]
    public void A_bed_that_is_cleared_gives_back_what_was_planted_and_keeps_what_was_ripe(bool hired, int kept)
    {
        var garden = new Garden { Hired = hired };
        garden.Plant(0, "Wheat");
        garden.Days += 2.2;
        garden.Parts[0].Call("Uproot", garden.Player);
        garden.Deliver();
        Assert.Null(garden.Beds[0]["Sown"]);
        Assert.Empty(garden.Sprouts);
        Assert.Equal((1, kept), (garden.Player.Count("Wheat"), garden.Store.Count("Wheat")));
    }

    [Fact]
    public void Leaving_the_menu_of_a_planted_bed_changes_nothing()
    {
        var garden = new Garden { Hired = true };
        garden.Plant(0, "Wheat");
        garden.Use(garden.Beds[0], answer: 2);
        Assert.Equal("Wheat", garden.GrowsIn(0));
        Assert.Empty(garden.Player.Items);
    }

    /// <summary>Without a gardener a ripe bed is picked first, and only then can it be changed.</summary>
    [Fact]
    public void A_ripe_bed_that_nobody_tends_is_picked()
    {
        var garden = new Garden();
        garden.Plant(0, "Nirnroot");
        garden.Days += 9;
        garden.Use(garden.Beds[0], answer: 1);
        Assert.Equal((1, "Nirnroot"), (garden.Player.Count("Nirnroot"), garden.GrowsIn(0)));
        garden.Use(garden.Beds[0], answer: 1);
        Assert.Equal((2, null), (garden.Player.Count("Nirnroot"), garden.Beds[0]["Sown"]));
    }

    // ---- A whole part

    /// <summary>Each thing fills a bed, in the order of the beds; the planted ones are left alone.</summary>
    [Fact]
    public void The_plan_plants_every_bare_bed()
    {
        var garden = new Garden();
        garden.Plant(2, "Nirnroot");
        garden.Carry(("Wheat", 5), ("Sword", 2), ("Carrot", 20));
        garden.Consult(0, answer: 0, puts: [("Wheat", 5), ("Sword", 2), ("Carrot", 20)]);
        Assert.Equal(["Wheat", "Wheat", "Nirnroot", "Wheat", "Wheat", "Wheat", .. Enumerable.Repeat("Carrot", 7)], Enumerable.Range(0, Garden.BedsOfAPart).Select(garden.GrowsIn));
        Assert.All(garden.Beds.Skip(Garden.BedsOfAPart), b => Assert.Null(b["Sown"]));
        Assert.Equal((0, 2, 13), (garden.Player.Count("Wheat"), garden.Player.Count("Sword"), garden.Player.Count("Carrot")));
        Assert.Equal("SomeBack 12", garden.Said.Single());
    }

    [Fact]
    public void Fewer_things_than_beds_leave_the_others_bare()
    {
        var garden = new Garden();
        garden.Carry(("Wheat", 2));
        garden.Consult(0, answer: 0, puts: [("Wheat", 2)]);
        Assert.Equal(2, garden.Beds.Count(b => b["Sown"] != null));
        Assert.Equal("Planted", garden.Said.Single());
    }

    [Fact]
    public void The_plan_of_a_full_part_says_so_and_opens_nothing()
    {
        var garden = new Garden();
        for (int i = 0; i < Garden.BedsOfAPart; i++) garden.Plant(i, "Wheat");
        garden.Consult(0, answer: 0, puts: [("Carrot", 1)]);
        Assert.Equal((0, "Full"), (garden.Opened, garden.Said.Single()));
    }

    [Fact]
    public void The_plan_clears_every_bed_of_its_part()
    {
        var garden = new Garden();
        for (int i = 0; i < garden.Beds.Count; i++) garden.Plant(i, i % 2 == 0 ? "Wheat" : "Carrot");
        garden.Consult(0, answer: 2);
        Assert.Equal(garden.Beds.Skip(Garden.BedsOfAPart), garden.Beds.Where(b => b["Sown"] != null));
        Assert.Equal((7, 6), (garden.Player.Count("Wheat"), garden.Player.Count("Carrot")));
    }

    /// <summary>The game answers about one call of a script a frame: a bag full of everything must not take a minute.</summary>
    [Fact]
    public void Planting_takes_few_calls()
    {
        var garden = new Garden(others: 100);
        var all = garden.Everything.Select(i => (i, 3)).ToArray();
        garden.Carry(all);
        int before = garden.Calls;
        garden.Consult(0, answer: 0, puts: all);
        Assert.Equal(Garden.BedsOfAPart, garden.Beds.Count(b => b["Sown"] != null));
        Assert.InRange(garden.CallsOfPlanting - before, 1, 260);
    }

    // ---- The gardener

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5.7, 5)]
    [InlineData(60, 14)]
    public void The_gardener_brings_in_a_harvest_a_day(double away, int harvests)
    {
        var garden = new Garden { Hired = true };
        garden.Plant(0, "Wheat");
        garden.Plant(20, "Nirnroot");
        garden.Days += away;
        garden.Settle();
        garden.Settle();
        Assert.Equal((3 * harvests, harvests), (garden.Store.Count("Wheat"), garden.Store.Count("Nirnroot")));
        Assert.Equal(("Wheat", "Nirnroot"), (garden.GrowsIn(0), garden.GrowsIn(20)));
    }

    // ---- Nothing is lost

    public static IEnumerable<object[]> Seeds => Enumerable.Range(1, 60).Select(s => new object[] { s });

    [Theory, MemberData(nameof(Seeds))]
    public void Whatever_is_put_in_the_bag_is_planted_or_comes_back(int seed)
    {
        var random = new Random(seed);
        var garden = new Garden();
        garden.Fill(random);
        var before = garden.Total();
        for (int round = 0; round < 6; round++)
        {
            var puts = garden.Handful(random);
            if (random.Next(2) == 0) garden.Use(garden.Beds[random.Next(garden.Beds.Count)], random.Next(3), puts);
            else garden.Consult(random.Next(2), random.Next(3), puts);
            Assert.Empty(garden.Bag.Items);
            Assert.Equal(before, garden.Total());
            Assert.Equal(6 * garden.Beds.Count(b => b["Sown"] != null), garden.Sprouts.Count);
        }
    }

    /// <summary>The game is closed in the middle: the rest of the script never runs. What was left in the bag comes back the next time it opens.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_planting_that_is_cut_loses_nothing(int seed)
    {
        var random = new Random(seed);
        var garden = new Garden();
        garden.Fill(random);
        var before = garden.Total();
        garden.CutAt = garden.Calls + seed;
        try { garden.Consult(0, answer: 0, garden.Handful(random)); }
        catch (Garden.Cut) { }
        garden.CutAt = null;
        garden.Use(garden.Beds[^1], puts: []);
        Assert.Empty(garden.Bag.Items);
        var after = garden.Total();
        Assert.All(before, i => Assert.InRange(after.GetValueOrDefault(i.Key), i.Value, int.MaxValue));
    }

    /// <summary>The player closes the bag and turns to another bed at once: that one is planted, and what was meant for the first comes back.</summary>
    [Fact]
    public void A_bag_opened_again_at_once_plants_for_the_last_one()
    {
        var garden = new Garden();
        garden.Carry(("Wheat", 1), ("Carrot", 1));
        garden.WhenClosed = () => garden.Use(garden.Beds[1], puts: [("Carrot", 1)]);
        garden.Use(garden.Beds[0], puts: [("Wheat", 1)]);
        Assert.Equal((null, "Carrot"), (garden.Beds[0]["Sown"], garden.GrowsIn(1)));
        Assert.Equal((1, 0), (garden.Player.Count("Wheat"), garden.Bag.Items.Count));
    }

    /// <summary>Both closed the bag, and the first one wakes up before the last: what is in there is not for it.</summary>
    [Fact]
    public void The_first_one_does_not_plant_what_was_meant_for_the_last()
    {
        var garden = new Garden();
        garden.Carry(("Wheat", 1), ("Carrot", 1));
        garden.WhenClosed = () =>
        {
            garden.WhenClosed = () => throw new Garden.Cut();
            Assert.Throws<Garden.Cut>(() => garden.Use(garden.Beds[1], puts: [("Carrot", 1)]));
        };
        garden.Use(garden.Beds[0], puts: [("Wheat", 1)]);
        Assert.Null(garden.Beds[0]["Sown"]);
        Assert.Equal((1, 1), (garden.Player.Count("Wheat"), garden.Bag.Count("Carrot")));
    }

    // ---- What was bought

    [Fact]
    public void A_part_is_bare_when_it_is_bought_and_that_is_how_it_stays()
    {
        var garden = new Garden(bought: false);
        Assert.True((bool)garden.Parts[0].Call("IsUpToDate"));
        garden.Buy(0);
        Assert.All(garden.Beds, b => Assert.Null(b["Sown"]));
        Assert.True((bool)garden.Parts[0].Call("IsUpToDate"));
        garden.Plant(0, "Wheat");
        Assert.True((bool)garden.Parts[0].Call("IsUpToDate"));
    }

    [Fact]
    public void A_part_that_is_taken_back_leaves_its_plants_in_the_store()
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        garden.TakeBack(0);
        Assert.Null(garden.Beds[0]["Sown"]);
        Assert.Equal(1, garden.Store.Count("Wheat"));
        Assert.True((bool)garden.Parts[0].Call("IsUpToDate"));
    }

    // ---- A save of the version of 2026-12-23, whose parts were planted when they were bought

    [Fact]
    public void A_bed_of_an_older_save_goes_on_with_what_it_grew()
    {
        var garden = new Garden { Hired = true };
        garden.WasPlanted(0, "Wheat", days: 2.4);
        var sprouts = garden.Sprouts.ToList();
        Assert.True((bool)garden.Parts[0].Call("IsUpToDate"));
        garden.Parts[0].Call("Apply");
        garden.Beds[0].Call("OnLoad");
        garden.Deliver();
        Assert.Equal(sprouts, garden.Sprouts);
        garden.Settle();
        Assert.Equal(2 * 3, garden.Store.Count("Wheat"));
        garden.Days += .6;
        garden.Settle();
        Assert.Equal(3 * 3, garden.Store.Count("Wheat"));

        garden.Consult(0, answer: 2);
        Assert.Empty(garden.Sprouts);
        Assert.Equal(1, garden.Player.Count("Wheat"));
    }

    [Fact]
    public void A_bed_of_an_older_save_is_planted_again()
    {
        var garden = new Garden();
        garden.WasPlanted(0, "Wheat", days: .5);
        garden.Carry(("Carrot", 1));
        garden.Use(garden.Beds[0], answer: 0, puts: [("Carrot", 1)]);
        Assert.Equal("Carrot", garden.GrowsIn(0));
        Assert.Equal(6, garden.Sprouts.Count);
        Assert.All(garden.Sprouts, s => Assert.Equal("plant of Carrot", s.Kind));
    }

    /// <summary>A save gives a variable its value back by its name and its type: another one starts empty, and the plants of the bed would stay there for ever.</summary>
    [Fact]
    public void A_bed_keeps_the_variables_that_a_save_knows()
    {
        string bed = File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_GardenBed.psc")).ReplaceLineEndings("\n");
        foreach (var variable in new[] { "BSC_Crop Sown", "BSC_Crop Standing", "ObjectReference[] Plants", "Bool Busy", "Float PickedAt" }) Assert.Contains($"\n{variable}\n", bed);
        foreach (var property in new[] { "BSC_Gardens Property Gardens Auto", "BSC_GardenPart Property Part Auto", "Float Property Height Auto" }) Assert.Contains($"\n{property}\n", bed);
        Assert.Equal(3, Regex.Matches(bed, @"\bProperty \w+ Auto$", RegexOptions.Multiline).Count);
    }

    // ---- The game

    /// <summary>Two parts of the gardens, their store, the bag, and a player who fills it.</summary>
    sealed class Garden : Papyrus.IHost
    {
        /// <summary>The game is closed here.</summary>
        public sealed class Cut : Exception;

        public const int BedsOfAPart = 13;

        public sealed class Chest(string name)
        {
            public string Name { get; } = name;
            public Dictionary<string, int> Items { get; } = [];
            public int Count(string item) => Items.GetValueOrDefault(item);
            public void Add(string item, int count) => Items[item] = Count(item) + count;
        }

        /// <summary>One of the six plants of a bed.</summary>
        public sealed record Sprout(string Kind, int Number);

        sealed record List(params object[] Items);
        sealed record Text(string Name);
        sealed class Setting { public int Value { get; set; } }
        sealed class Marker { public bool Off { get; set; } }

        static readonly (string Item, int Yield)[] Grown = [("Wheat", 3), ("Carrot", 3), ("Nirnroot", 1), ("Leek", 3), ("Jazbay", 2)];

        readonly Papyrus.Instance gardens, bag, gardener;
        readonly List<Papyrus.Instance> plans = [];
        readonly Dictionary<string, Papyrus.Instance> crops = [], libraries = [];
        readonly Dictionary<Papyrus.Instance, Sprout> plants = [];
        readonly HashSet<Papyrus.Instance> updates = [];
        readonly List<Setting> owned = [];
        (string Item, int Count)[] puts = [];
        int answer, sprouts;
        bool open;

        /// <param name="others">How many things that do not grow there are, besides the sword.</param>
        public Garden(bool bought = true, int others = 3)
        {
            Everything = [.. Enumerable.Range(0, others).Select(i => $"Thing {i}"), "Sword", .. Grown.Select(g => g.Item)];
            foreach (var (item, yield) in Grown)
            {
                var crop = crops[item] = new(Source("BSC_Crop"), this);
                (crop["Item"], crop["Yield"], crop["Plant"], crop["Size"]) = (item, yield, "plant of " + item, 1.0);
            }
            gardener = new("Bool Hired\nBool Function IsOwned()\nReturn Hired\nEndFunction", this);
            gardens = new(Source("BSC_Gardens"), this);
            bag = new(Source("BSC_GardenBag"), this);
            (bag["Items"], bag["Crops"]) = (new List([.. Grown.Select(g => g.Item)]), new List([.. Grown.Select(g => crops[g.Item])]));
            foreach (string message in new[] { "Planted", "SomeBack", "Refused", "Full", "Cleared" }) bag[message + "Message"] = new Text(message);
            bag["BedMenu"] = new Text("?bed");

            for (int number = 0; number < 2; number++)
            {
                var part = new Papyrus.Instance([Source("BSC_Purchase"), Source("BSC_Section"), Source("BSC_GardenPart")], this);
                var beds = Enumerable.Range(0, BedsOfAPart).Select(_ => new Papyrus.Instance([Place, Source("BSC_Usable"), Source("BSC_GardenBed")], this)).ToList();
                foreach (var bed in beds) (bed["Gardens"], bed["Part"], bed["Height"]) = (gardens, part, 41.0);
                owned.Add(new() { Value = bought ? 1 : 0 });
                (part["Owned"], part["Shown"], part["Beds"]) = (owned[number], new Marker { Off = !bought }, new List([.. beds]));
                Beds.AddRange(beds);
                Parts.Add(part);
                var plan = new Papyrus.Instance([Source("BSC_Usable"), Source("BSC_GardenPlan")], this);
                (plan["Gardens"], plan["Part"], plan["Menu"], plan["NothingMessage"]) = (gardens, part, new Text("?plan"), new Text("Nothing"));
                plans.Add(plan);
            }
            (gardens["Parts"], gardens["Gardener"], gardens["Store"]) = (new List([.. Parts]), gardener, Store);
        }

        /// Where a reference stands: the game knows it, no script says it.
        const string Place = "Float Property X Auto\nFloat Property Y Auto\nFloat Property Z Auto";

        /// The machine knows no states: only the one that a script starts in answers. The others are there to ignore a second click.
        static string Source(string script) => Regex.Replace(File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n"), @"^State \w+\n.*?^EndState$", "", RegexOptions.Multiline | RegexOptions.Singleline);

        public List<string> Everything { get; }
        public List<Papyrus.Instance> Beds { get; } = [];
        public List<Papyrus.Instance> Parts { get; } = [];
        public Chest Player { get; } = new("Player");
        public Chest Store { get; } = new("Store");
        public Chest Bag { get; } = new("Bag");
        public List<string> Said { get; } = [];
        public double Days { get; set; } = 100;
        public int Opened { get; private set; }
        public int Calls { get; private set; }
        public int CallsOfPlanting { get; private set; }
        public int? CutAt { get; set; }

        /// <summary>What the player does as soon as the bag is closed, before the script sees it.</summary>
        public Action WhenClosed { get; set; }

        public bool Hired { set => gardener["Hired"] = value; }

        /// <summary>The plants that stand in the beds, in the order in which they came.</summary>
        public IReadOnlyList<Sprout> Sprouts => plants.Values.OrderBy(p => p.Number).ToList();

        public string GrowsIn(int bed) => (string)(Beds[bed]["Sown"] as Papyrus.Instance)?["Item"];

        /// <summary>By item, what the chests hold and what the beds were planted with. The harvests come on top.</summary>
        public SortedDictionary<string, int> Total() => new(new[] { Player, Store, Bag }.SelectMany(c => c.Items).Concat(Beds.Where(b => b["Sown"] != null).Select(b => KeyValuePair.Create((string)((Papyrus.Instance)b["Sown"])["Item"], 1)))
            .GroupBy(i => i.Key).ToDictionary(g => g.Key, g => g.Sum(i => i.Value)));

        public void Carry(params (string Item, int Count)[] items)
        {
            foreach (var (item, count) in items) Player.Add(item, count);
        }

        public void Fill(Random random) => Carry([.. Everything.Select(i => (i, random.Next(1, 9)))]);

        /// <summary>Some of what the player carries.</summary>
        public (string, int)[] Handful(Random random) => [.. Player.Items.Where(_ => random.Next(2) == 0).Select(i => (i.Key, random.Next(1, i.Value + 1))).OrderBy(_ => random.Next())];

        /// <param name="answer">Button that the player presses, if he is asked.</param>
        /// <param name="puts">What he puts in the bag, if it opens.</param>
        public void Use(Papyrus.Instance thing, int answer = 2, (string, int)[] puts = null)
        {
            (this.answer, this.puts) = (answer, puts ?? []);
            thing.Call("OnActivate", Player);
            Deliver();
        }

        public void Consult(int part, int answer, (string, int)[] puts = null) => Use(plans[part], answer, puts);

        public void Plant(int bed, string item)
        {
            Beds[bed].Call("Sow", crops[item]);
            Deliver();
        }

        /// <summary>What a save of the first version holds for a bed.</summary>
        public void WasPlanted(int bed, string item, double days)
        {
            var standing = Enumerable.Range(0, 6).Select(_ => (object)Grow("plant of " + item)).ToArray();
            (Beds[bed]["Sown"], Beds[bed]["Standing"], Beds[bed]["Plants"], Beds[bed]["Busy"], Beds[bed]["PickedAt"]) = (crops[item], crops[item], standing, false, Days - days);
        }

        public void Settle() => gardens.Call("Settle");

        public void Buy(int part) => Change(part, 1);

        public void TakeBack(int part) => Change(part, 0);

        void Change(int part, int value)
        {
            owned[part].Value = value;
            Parts[part].Call("Apply");
            Deliver();
        }

        public void Deliver()
        {
            while (updates.FirstOrDefault() is { } next)
            {
                updates.Remove(next);
                next.Call("OnUpdate");
            }
        }

        Papyrus.Instance Grow(string kind)
        {
            var plant = new Papyrus.Instance(Source("BSC_GardenPlant"), this);
            plants[plant] = new(kind, sprouts++);
            return plant;
        }

        Chest Of(object holder) => holder as Chest ?? (holder == bag ? Bag : throw new InvalidOperationException($"{holder} holds nothing"));

        static void Move(string item, int count, Chest from, Chest to)
        {
            count = Math.Min(count, from.Count(item));
            if (count == 0) return;
            if ((from.Items[item] -= count) == 0) from.Items.Remove(item);
            to?.Add(item, count);
        }

        /// The player fills the bag, then closes it.
        void Close()
        {
            open = false;
            foreach (var (item, count) in puts) Move(item, count, Player, Bag);
            puts = [];
            var next = WhenClosed;
            WhenClosed = null;
            next?.Invoke();
        }

        public object Cast(object value, string type) => type.ToLowerInvariant() switch
        {
            "bsc_gardenbed" => value is Papyrus.Instance bed && Beds.Contains(bed) ? value : null,
            "bsc_gardenpart" => value is Papyrus.Instance part && Parts.Contains(part) ? value : null,
            "bsc_gardenplant" => value is Papyrus.Instance plant && plants.ContainsKey(plant) ? value : null,
            "bsc_crop" => value is Papyrus.Instance crop && crops.ContainsValue(crop) ? value : null,
            "bsc_gardenbag" => value == bag ? value : null,
            _ => throw new NotSupportedException($"as {type}"),
        };

        public object Call(object target, string function, object[] arguments)
        {
            if (target is Papyrus.Library { Name: "BSC_GardenBag" } library)
            {
                if (!libraries.TryGetValue(library.Name, out var script)) libraries[library.Name] = script = new(Source(library.Name), this);
                return script.Call(function, arguments);
            }
            Calls++;
            if (CutAt == Calls) throw new Cut();
            switch (target, function)
            {
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return (int)arguments[0] == 0x0F0090 ? bag : throw new NotSupportedException($"{arguments[0]:X6}");
                case (Papyrus.Library { Name: "BSC_Hall" }, "PluginName"): return "BetterSkystoneCastle.esp";
                case (Papyrus.Library { Name: "Utility" }, "GetCurrentGameTime"): return Days;
                case (Papyrus.Library { Name: "Utility" }, "Wait"):
                    if (open) Close();
                    return null;
                case (Papyrus.Library { Name: "UI" }, "IsMenuOpen"): return open && (string)arguments[0] == "ContainerMenu";
                case (Papyrus.Library { Name: "Math" }, "Floor"): return (int)Math.Floor(Convert.ToDouble(arguments[0]));
                case (Papyrus.Library { Name: "Math" }, "Cos"): return Math.Cos(Convert.ToDouble(arguments[0]) * Math.PI / 180);
                case (Papyrus.Library { Name: "Math" }, "Sin"): return Math.Sin(Convert.ToDouble(arguments[0]) * Math.PI / 180);
                case (List list, "GetSize"): return list.Items.Length;
                case (List list, "GetAt"): return list.Items[(int)arguments[0]];
                case (List list, "Find"): return Array.IndexOf(list.Items, arguments[0]);
                case (Setting setting, "GetValueInt"): return setting.Value;
                case (Marker marker, "IsDisabled"): return marker.Off;
                case (Marker marker, "EnableNoWait" or "DisableNoWait"): marker.Off = function[0] == 'D'; return null;
                case (Text { Name: "?bed" or "?plan" }, "Show"): return answer;
                case (Text text, "Show"):
                    if (CallsOfPlanting == 0) CallsOfPlanting = Calls;
                    Said.Add(string.Join(" ", arguments.Prepend(text.Name)));
                    return 0;
                case (Papyrus.Instance plant, "Delete"): plants.Remove(plant); return null;
                case (Papyrus.Instance plant, "SetScale" or "SetPosition" or "SetAngle" or "EnableNoWait" or "DisableNoWait") when plants.ContainsKey(plant): return null;
                case (Papyrus.Instance, "PlaceAtMe"): return Grow((string)arguments[0]);
                case (Papyrus.Instance, "GetAngleZ"): return 90.0;
                case (Papyrus.Instance, "Is3DLoaded"): return true;
                case (Papyrus.Instance, "GoToState"): return null;
                case (Papyrus.Instance bed, "RegisterForSingleUpdate"): updates.Add(bed); return null;
                case (Papyrus.Instance, "Activate") when target == bag:
                    Assert.Empty(Bag.Items);
                    Opened++;
                    open = true;
                    return null;
                case (_, "GetNumItems"): return Of(target).Items.Count;
                case (_, "GetContainerForms"): return Of(target).Items.Keys.ToArray<object>();
                case (_, "GetItemCount"): return Of(target).Count((string)arguments[0]);
                case (_, "AddItem"): Of(target).Add((string)arguments[0], (int)arguments[1]); return null;
                case (_, "RemoveItem"): Move((string)arguments[0], (int)arguments[1], Of(target), arguments.Length < 4 ? null : Of(arguments[3])); return null;
                case (_, "RemoveAllItems"):
                    foreach (var (item, count) in Of(target).Items.ToList()) Move(item, count, Of(target), Of(arguments[0]));
                    return null;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
