using System.Text.RegularExpressions;

namespace CastleTests;

/// <summary>What the scripts of the Terraced Gardens do with what the player plants, on their own text: nothing is lost, whatever is put in the bag and whenever the game is cut short, and
/// the player picks real plants, which the count of the gardener ignores. The beds that an earlier version planted keep their crop.</summary>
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
        Assert.Equal((0, 0), (garden.Sprouts.Count, garden.Player.Count("Wheat")));
        Assert.Equal("Planted", garden.Said.Single());
    }

    // ---- What grows there

    /// <summary>One thing plants the three spots, on their own soil, with the plant of the game: a day later, as in Hearthfire.</summary>
    [Fact]
    public void Three_plants_come_up_a_day_after_planting()
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        Assert.Equal([true, true, true, false], garden.Turned.Take(4));
        garden.Later(.9);
        garden.Enter();
        Assert.Empty(garden.Sprouts);
        garden.Later(.1);
        garden.Enter();
        Assert.Equal([(0, "flora of Wheat"), (1, "flora of Wheat"), (2, "flora of Wheat")], garden.Sprouts.Select(s => (s.Spot, s.Kind)));
        Assert.All(garden.Sprouts, s => Assert.True(s.Shown));
        Assert.Equal([true, true, true, false], garden.Turned.Take(4));
    }

    /// <summary>The game wakes the bed up when the player waits or sleeps in the room.</summary>
    [Fact]
    public void They_come_up_beside_a_player_who_waits()
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        garden.Wait(1.1);
        Assert.Equal(3, garden.Sprouts.Count);
        garden.PickAll();
        garden.Wait(2);
        Assert.All(garden.Sprouts, s => Assert.True(s.Picked));
        garden.Wait(1.1);
        Assert.Equal((3, 0), (garden.Sprouts.Count, garden.Sprouts.Count(s => s.Picked)));
    }

    [Fact]
    public void What_was_picked_grows_again_after_three_days()
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        garden.Later(1);
        garden.Enter();
        garden.PickAll();
        garden.Later(2.9);
        garden.Enter();
        Assert.All(garden.Sprouts, s => Assert.True(s.Picked));
        garden.Later(.1);
        garden.Enter();
        Assert.Equal((3, 0), (garden.Sprouts.Count, garden.Sprouts.Count(s => s.Picked)));
        garden.Later(40);
        garden.Enter();
        Assert.Equal(3, garden.Sprouts.Count);
    }

    /// <summary>Clearing a bed and planting the same there at once is no way to pick it sooner.</summary>
    [Fact]
    public void The_same_planted_again_takes_a_day_too()
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        garden.Later(1);
        garden.Enter();
        garden.Beds[0].Call("Uproot", garden.Player);
        garden.Beds[0].Call("Sow", garden.CropOf("Wheat"));
        garden.Deliver();
        Assert.Empty(garden.Sprouts);
        garden.Later(1);
        garden.Enter();
        Assert.Equal(3, garden.Sprouts.Count);
    }

    [Fact]
    public void A_cleared_bed_shows_bare_soil()
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        garden.Later(1);
        garden.Enter();
        garden.Use(garden.Beds[0], answer: 1);
        Assert.Empty(garden.Sprouts);
        Assert.All(garden.Turned, Assert.False);
        Assert.Equal((1, "Cleared"), (garden.Player.Count("Wheat"), garden.Said.Last()));
    }

    /// <summary>Nothing is placed in a room where the player is not; what has to go does.</summary>
    [Fact]
    public void A_bed_far_away_waits_for_the_player()
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        garden.Away = true;
        garden.Later(5);
        garden.Load();
        Assert.Empty(garden.Sprouts);
        garden.Enter();
        Assert.Equal(3, garden.Sprouts.Count);
        garden.Away = true;
        garden.TakeBack(0);
        Assert.Empty(garden.Sprouts);
    }

    /// <summary>The soil of a bed is what the player points at: it does what its bed does.</summary>
    [Fact]
    public void The_soil_answers_for_its_bed()
    {
        var garden = new Garden();
        garden.Carry(("Carrot", 1));
        garden.Use(garden.Soils[3 * 4 + 2], puts: [("Carrot", 1)]);
        Assert.Equal(("Carrot", 1), (garden.GrowsIn(4), garden.Beds.Count(b => b["Sown"] != null)));
        garden.Soils[3 * 4].Call("OnActivate", garden.Store);
        Assert.Equal(1, garden.Opened);
    }

    /// <summary>A soil may show after its bed: it reads there how it should look.</summary>
    [Fact]
    public void A_soil_that_shows_late_looks_as_its_bed_says()
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        garden.Turned[1] = false;
        garden.Soils[1].Call("OnLoad");
        Assert.True(garden.Turned[1]);
    }

    /// <summary>What the player picks is the business of the game: the gardener brings in as much, on the same days.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Picking_the_plants_does_not_change_what_the_gardener_brings_in(bool picks)
    {
        var garden = new Garden { Hired = true };
        garden.Plant(0, "Wheat");
        for (int day = 0; day < 7; day++)
        {
            garden.Later(1);
            garden.Enter();
            if (picks) garden.PickAll();
        }
        garden.Settle();
        Assert.Equal((7 * 3, "Wheat"), (garden.Store.Count("Wheat"), garden.GrowsIn(0)));
        Assert.Equal(picks ? 3 * 3 : 0, garden.Picked);
    }

    [Fact]
    public void Nothing_is_kept_without_a_gardener()
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        garden.Later(9);
        garden.Settle();
        garden.Consult(0, answer: 1);
        Assert.Empty(garden.Store.Items);
        Assert.Equal(1, garden.Player.Count("Wheat"));
    }

    /// <summary>A gardener who is hired late brings in the days since the planting, two weeks of them at most.</summary>
    [Theory]
    [InlineData(5.5, 5)]
    [InlineData(40, 14)]
    public void A_gardener_hired_late_finds_what_has_grown(double before, int harvests)
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        garden.Later(before);
        garden.Enter();
        garden.PickAll();
        garden.Settle();
        Assert.Empty(garden.Store.Items);
        garden.Hired = true;
        garden.Settle();
        Assert.Equal(harvests * 3, garden.Store.Count("Wheat"));
    }

    // ---- What comes back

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
        garden.Later(1);
        garden.Enter();
        Assert.Equal(["flora of Carrot", "flora of Carrot", "flora of Carrot"], garden.Sprouts.Select(s => s.Kind));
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
    [InlineData(false, 0)]
    public void A_bed_that_is_cleared_gives_back_what_was_planted_and_keeps_what_the_gardener_had(bool hired, int kept)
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
        garden.Consult(0, answer: 1);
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
            else garden.Consult(random.Next(2), random.Next(2), puts);
            Assert.Empty(garden.Bag.Items);
            Assert.Equal(before, garden.Total());
            garden.Later(1.5);
            garden.Enter();
            Assert.Equal(3 * garden.Beds.Count(b => b["Sown"] != null), garden.Sprouts.Count);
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

    // ---- A save of the first version, whose beds showed six plants that only opened their menu

    /// <summary>The crop stays, already grown, wherever the player is when the save is loaded. Nothing goes to the store for it, and no day of the gardener is lost.</summary>
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    public void A_bed_of_an_older_save_keeps_its_crop(bool away, int settledBefore)
    {
        var garden = new Garden { Hired = true, Away = away };
        garden.WasPlanted(0, "Wheat", days: 2.4);
        garden.WasPlanted(20, "Nirnroot", days: .3);
        if (settledBefore == 1) garden.Settle();
        double picked = (double)garden.Beds[0]["PickedAt"];
        garden.Load();
        Assert.DoesNotContain(garden.Sprouts, s => s.Kind.StartsWith("plant"));
        garden.Enter();
        Assert.Equal(["flora of Wheat", "flora of Wheat", "flora of Wheat", "flora of Nirnroot", "flora of Nirnroot", "flora of Nirnroot"], garden.Sprouts.OrderBy(s => s.Spot).Select(s => s.Kind));
        Assert.Equal((picked, settledBefore * 2 * 3), ((double)garden.Beds[0]["PickedAt"], garden.Store.Count("Wheat")));
        Assert.Equal((0, 0), (garden.Player.Items.Count, garden.Said.Count));
        Assert.Equal(24, garden.Beds.Count(b => b["Sown"] == null));
        Assert.Equal(6, garden.Turned.Count(t => t));

        garden.Settle();
        Assert.Equal(2 * 3, garden.Store.Count("Wheat"));
        garden.Later(.6);
        garden.Settle();
        Assert.Equal(3 * 3, garden.Store.Count("Wheat"));
    }

    /// <summary>It happens once: the plants that took their place live like any other.</summary>
    [Fact]
    public void The_plants_of_an_older_save_are_replaced_once()
    {
        var garden = new Garden();
        garden.WasPlanted(0, "Wheat", days: 2);
        garden.Load();
        garden.PickAll();
        var sprouts = garden.Sprouts.ToList();
        garden.Load();
        garden.Later(2.9);
        garden.Load();
        garden.Enter();
        Assert.Equal(sprouts, garden.Sprouts);
        garden.Later(.1);
        garden.Enter();
        Assert.Equal((3, 0), (garden.Sprouts.Count, garden.Sprouts.Count(s => s.Picked)));
    }

    /// <summary>A bed that the player never saw since it was planted holds no plant yet.</summary>
    [Fact]
    public void A_bed_of_an_older_save_that_never_showed_grows_too()
    {
        var garden = new Garden { Away = true };
        garden.WasPlanted(0, "Wheat", days: 2, standing: 0);
        garden.Load();
        Assert.Empty(garden.Sprouts);
        garden.Enter();
        Assert.Equal(3, garden.Sprouts.Count);
    }

    /// <summary>Saved while the first version placed its plants: the running call is lost, some stand, and the last one is known of no bed.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void An_older_save_made_in_the_middle_of_a_planting(int standing)
    {
        var garden = new Garden();
        garden.WasPlanted(0, "Wheat", days: 0, standing);
        garden.Beds[0]["Busy"] = true;
        var lost = garden.Lose("Wheat");
        garden.Load();
        lost.Call("OnLoad");
        Assert.Equal(["flora of Wheat", "flora of Wheat", "flora of Wheat"], garden.Sprouts.Select(s => s.Kind));
    }

    /// <summary>Saved while this version replaces them, at any point: the next load goes to the end, without a plant too many.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_replacement_that_is_cut_goes_on_at_the_next_load(int seed)
    {
        var garden = new Garden();
        garden.WasPlanted(0, "Wheat", days: 2.5);
        garden.CutAt = garden.Calls + seed;
        try { garden.Load(); }
        catch (Garden.Cut) { }
        garden.CutAt = null;
        garden.Load();
        Assert.Equal([(0, "flora of Wheat", true), (1, "flora of Wheat", true), (2, "flora of Wheat", true)], garden.Sprouts.Select(s => (s.Spot, s.Kind, s.Shown)));
        Assert.Equal((0, 0), (garden.Player.Items.Count, garden.Store.Items.Count));
    }

    /// <summary>Saved between the last plant that went and the note that nothing stands there: the bed is not taken for one that has grown.</summary>
    [Fact]
    public void A_bed_that_was_just_emptied_when_the_game_was_saved_grows_again()
    {
        var garden = new Garden();
        garden.Plant(0, "Wheat");
        garden.Later(1);
        garden.Enter();
        foreach (var sprout in garden.Sprouts.ToList()) garden.Remove(sprout);
        garden.Beds[0]["Plants"] = null;
        garden.Later(3);
        garden.Load();
        garden.Enter();
        Assert.Equal(3, garden.Sprouts.Count);
    }

    [Fact]
    public void A_bed_of_an_older_save_is_cleared_and_planted_again()
    {
        var garden = new Garden();
        garden.WasPlanted(0, "Wheat", days: .5);
        garden.WasPlanted(1, "Wheat", days: .5);
        garden.Carry(("Carrot", 1));
        garden.Use(garden.Beds[0], answer: 0, puts: [("Carrot", 1)]);
        garden.Use(garden.Beds[1], answer: 1);
        Assert.Equal(("Carrot", null), (garden.GrowsIn(0), garden.GrowsIn(1)));
        Assert.Empty(garden.Sprouts);
        Assert.Equal((2, 0), (garden.Player.Count("Wheat"), garden.Store.Items.Count));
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

        /// <summary>A plant that stands in a bed: one of the game, or one of the six of the first version.</summary>
        /// <param name="spot">Number of its soil; below 0 for the first version.</param>
        public sealed class Sprout(string kind, int number, int spot)
        {
            public string Kind { get; } = kind;
            public int Number { get; } = number;
            public int Spot { get; } = spot;
            public bool Shown { get; set; }
            public bool Picked { get; set; }
        }

        sealed record List(params object[] Items);
        sealed record Text(string Name);
        sealed class Setting { public int Value { get; set; } }
        sealed class Marker { public bool Off { get; set; } }

        static readonly (string Item, int Yield)[] Grown = [("Wheat", 3), ("Carrot", 3), ("Nirnroot", 1), ("Leek", 3), ("Jazbay", 2)];

        readonly Papyrus.Instance gardens, bag, gardener;
        readonly List<Papyrus.Instance> plans = [];
        readonly Dictionary<string, Papyrus.Instance> crops = [], libraries = [];
        readonly Dictionary<object, Sprout> plants = [];
        readonly HashSet<Papyrus.Instance> updates = [];
        readonly Dictionary<Papyrus.Instance, double> alarms = [];
        readonly List spots, flora;
        readonly List<Setting> owned = [];
        (string Item, int Count)[] puts = [];
        int answer, sprouts;
        bool open;

        /// <summary>The soils of the beds, three for each, and whether each one is turned over.</summary>
        public List<Papyrus.Instance> Soils { get; } = [];
        public bool[] Turned { get; }

        /// <summary>The player is somewhere else: nothing shows.</summary>
        public bool Away { get; set; }

        /// <summary>Plants of the game that the player picked.</summary>
        public int Picked { get; private set; }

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
                var beds = Enumerable.Range(0, BedsOfAPart).Select(_ => new Papyrus.Instance([Source("BSC_Usable"), Source("BSC_GardenBed")], this)).ToList();
                foreach (var bed in beds) (bed["Gardens"], bed["Part"], bed["Height"]) = (gardens, part, 41.0);
                owned.Add(new() { Value = bought ? 1 : 0 });
                (part["Owned"], part["Shown"], part["Beds"]) = (owned[number], new Marker { Off = !bought }, new List([.. beds]));
                Beds.AddRange(beds);
                Parts.Add(part);
                var plan = new Papyrus.Instance([Source("BSC_Usable"), Source("BSC_GardenPlan")], this);
                (plan["Part"], plan["Menu"]) = (part, new Text("?plan"));
                plans.Add(plan);
            }
            (gardens["Parts"], gardens["Gardener"], gardens["Store"]) = (new List([.. Parts]), gardener, Store);
            foreach (var bed in Beds)
                for (int spot = 0; spot < 3; spot++)
                {
                    Soils.Add(new(Source("BSC_GardenSoil"), this));
                    Soils[^1]["Bed"] = bed;
                }
            Turned = new bool[Soils.Count];
            spots = new([.. Beds.SelectMany((bed, i) => Soils.GetRange(3 * i, 3).Prepend(bed))]);
            flora = new([.. Grown.Select(g => "flora of " + g.Item)]);
        }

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

        public Papyrus.Instance CropOf(string item) => crops[item];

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
        /// <param name="standing">How many of its six plants were there.</param>
        public void WasPlanted(int bed, string item, double days, int standing = 6)
        {
            var sprouts = Enumerable.Range(0, 6).Select(i => i < standing ? (object)Lose(item) : null).ToArray();
            (Beds[bed]["Sown"], Beds[bed]["Standing"], Beds[bed]["Plants"], Beds[bed]["Busy"], Beds[bed]["PickedAt"]) =
                (crops[item], standing == 6 ? crops[item] : null, standing == 0 ? null : sprouts, false, Days - days);
        }

        /// <summary>A plant of the first version that no bed knows.</summary>
        public Papyrus.Instance Lose(string item)
        {
            var plant = new Papyrus.Instance(Source("BSC_GardenPlant"), this);
            plants[plant] = new("plant of " + item, sprouts++, -1) { Shown = true };
            return plant;
        }

        public void Remove(Sprout sprout) => plants.Remove(plants.Single(p => p.Value == sprout).Key);

        /// <summary>Time goes by, elsewhere.</summary>
        public void Later(double days) => Days += days;

        /// <summary>Time goes by while the player waits in the room.</summary>
        public void Wait(double days)
        {
            Days += days;
            foreach (var bed in alarms.Where(a => a.Value <= Days).Select(a => a.Key).ToList())
            {
                alarms.Remove(bed);
                bed.Call("OnUpdateGameTime");
            }
            Deliver();
        }

        /// <summary>The player comes in: everything shows.</summary>
        public void Enter()
        {
            Away = false;
            foreach (var thing in Beds.Concat(Soils)) thing.Call("OnLoad");
            Deliver();
        }

        /// <summary>A game is loaded: the works apply every purchase.</summary>
        public void Load()
        {
            updates.Clear();
            foreach (var part in Parts) part.Call("Apply");
            Deliver();
        }

        /// <summary>The player picks what can be picked.</summary>
        public void PickAll()
        {
            foreach (var sprout in plants.Values.Where(p => p.Spot >= 0 && p.Shown && !p.Picked))
            {
                sprout.Picked = true;
                Picked++;
            }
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
            "bsc_gardensoil" => value is Papyrus.Instance soil && Soils.Contains(soil) ? value : null,
            "formlist" => value as List,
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
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return (int)arguments[0] switch { 0x0F0090 => bag, 0x0F0091 => spots, 0x0F0092 => flora, var other => throw new NotSupportedException($"{other:X6}") };
                case (Papyrus.Library { Name: "BSC_Hall" }, "PluginName"): return "BetterSkystoneCastle.esp";
                case (Papyrus.Library { Name: "Utility" }, "GetCurrentGameTime"): return Days;
                case (Papyrus.Library { Name: "Utility" }, "Wait"):
                    if (open) Close();
                    return null;
                case (Papyrus.Library { Name: "UI" }, "IsMenuOpen"): return open && (string)arguments[0] == "ContainerMenu";
                case (Papyrus.Library { Name: "Math" }, "Floor"): return (int)Math.Floor(Convert.ToDouble(arguments[0]));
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
                case (_, "Delete"): plants.Remove(target); return null;
                case (_, "EnableNoWait" or "DisableNoWait") when plants.TryGetValue(target, out var sprout): sprout.Shown = function[0] == 'E'; return null;
                // Deleted already: the game still knows the reference.
                case (Papyrus.Instance, "DisableNoWait"): return null;
                case (_, "SetScale") when plants.ContainsKey(target): return null;
                case (Papyrus.Instance soil, "PlaceAtMe"):
                    Assert.False(Away);
                    var grown = new object();
                    plants[grown] = new((string)arguments[0], sprouts++, Soils.IndexOf(soil));
                    return grown;
                case (Papyrus.Instance soil, "PlayAnimation"): Turned[Soils.IndexOf(soil)] = (string)arguments[0] == "PlayAnim02"; return null;
                case (Papyrus.Instance, "Is3DLoaded"): return !Away;
                case (Papyrus.Instance bed, "RegisterForSingleUpdateGameTime"): alarms[bed] = Days + Convert.ToDouble(arguments[0]) / 24; return null;
                case (Papyrus.Instance bed, "Activate") when Beds.Contains(bed): return bed.Call("OnActivate", arguments[0]);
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
