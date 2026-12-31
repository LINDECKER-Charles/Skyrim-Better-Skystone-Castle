using System.Text.RegularExpressions;
using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>What the configuration menu tells the player, how long he waits for it, and that he can change nothing with it.</summary>
public class MenuPageTests
{
    static readonly string[] Themes = CastleWorks.Themes.ReadAll().Select(t => t.Title).ToArray();
    static readonly string[] Player = ["Overview", "Castle", "Household", "VIP Quarters", "Collections", "Gardens", .. Themes, "Settings"];
    static readonly string[] Developer = ["Developer", "Castle Progress", "Staff", .. Themes.Select(t => "Dev: " + t)];

    public static IEnumerable<object[]> PlayerPages => Player.Select(p => new object[] { p });

    static MenuGame Counted(bool full = true, bool patches = true)
    {
        var game = new MenuGame(full, patches);
        game.Count();
        game.Changes.Clear();
        return game;
    }

    // ---- Which pages

    [Fact]
    public void The_pages_follow_the_switch_each_time_the_menu_opens()
    {
        var game = new MenuGame();
        Assert.Equal(Player, game.Pages);
        game.Dev.Value = 1;
        game.OpenMenu();
        Assert.Equal([.. Player, .. Developer], game.Pages);
        game.Dev.Value = 0;
        game.OpenMenu();
        Assert.Equal(Player, game.Pages);
    }

    [Fact]
    public void The_menu_opens_on_the_overview()
    {
        var game = Counted();
        game.Open("Overview");
        var overview = game.Lines.Select(l => (l.Text, l.Value)).ToList();
        game.OpenMenu();
        Assert.Equal(overview, game.Lines.Select(l => (l.Text, l.Value)));
    }

    /// <summary>A list of pages that is still on the screen while the switch goes back to 0.</summary>
    [Fact]
    public void A_page_of_the_developer_is_not_drawn_without_the_switch()
    {
        var game = Counted();
        foreach (var page in Developer)
        {
            game.Open(page);
            Assert.DoesNotContain(game.Lines, l => l.Kind == "toggle");
        }
    }

    // ---- Nothing is given, taken nor made free

    [Theory, MemberData(nameof(PlayerPages))]
    public void The_player_changes_nothing(string page)
    {
        foreach (var game in new[] { Counted(), Counted(full: false) })
            foreach (string todo in new[] { "OnOptionSelect", "OnOptionDefault", "OnOptionHighlight" })
            {
                game.Open(page);
                var allowed = game.Lines.Where(l => page == "Settings" && l.Text is "Level of detail" or "Price level" or "Replicas cost" or "Undress in the baths" or "Refresh the decorations" || page == "VIP Quarters" && l.Value.StartsWith("Follower")).Select(l => l.Option).ToList();
                int first = 256 * (1 + Array.IndexOf(game.Pages, page));
                foreach (int option in Enumerable.Range(first, 128).Except(todo == "OnOptionSelect" ? allowed : []))
                {
                    game.Menu.Call(todo, option);
                    Assert.True(game.Changes.Count == 0, $"{page}: {todo} on {game.Lines.FirstOrDefault(l => l.Option == option)} did {string.Join(", ", game.Changes)}");
                }
            }
    }

    /// <summary>The test above would see it: the same clicks, on the pages of the developer.</summary>
    [Fact]
    public void The_developer_gives_and_takes_back()
    {
        var game = Counted(full: false);
        game.Dev.Value = 1;
        game.OpenMenu();
        game.Open("Castle Progress");
        game.Select("Stables");
        Assert.Equal(1, ((MenuGame.Setting)game.Section("Stables")["Owned"]).Value);
        game.Select("Stables");
        Assert.Equal(0, ((MenuGame.Setting)game.Section("Stables")["Owned"]).Value);
        game.Open("Developer");
        Assert.Contains(game.Lines, l => l.Text == "Everything is free" && l.Kind == "toggle");
        game.Open("Dev: " + Themes[1]);
        Assert.Contains(game.Lines, l => l.Text == "Own the whole theme");
        Assert.Equal(31, game.Lines.Count(l => l.Kind == "toggle"));
    }

    [Fact]
    public void The_player_never_hears_of_the_switch()
    {
        foreach (var script in new[] { "BSC_ConfigMenu", "BSC_MenuPages" })
            Assert.DoesNotContain(Regex.Matches(File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")), "\"[^\"\r\n]*\"").Select(m => m.Value), s => (s.Contains("BSC_") || s.Contains("console")) && !s.StartsWith("\"Prices read 0"));
        var game = Counted();
        foreach (var page in Player)
        {
            game.Open(page);
            Assert.DoesNotContain(game.Lines, l => l.Text.Contains("Developer") || l.Text.Contains("free") || l.Text.StartsWith("Fill the"));
            Assert.DoesNotContain(game.Lines.Where(l => l.Kind == "text" && !l.Grey), l => game.Tell(l).Contains("BSC_"));
        }
    }

    /// <summary>Unless a save comes with an option of those pages still on: every price would read 0, and nothing would say why.</summary>
    [Theory, InlineData(true, -1, "Free prices"), InlineData(false, 0, "Previews"), InlineData(false, 1, "Previews"), InlineData(false, 2, "Previews"), InlineData(true, 1, "Free prices, previews")]
    public void An_option_left_on_is_told_in_the_settings(bool free, int preview, string said)
    {
        var game = Counted(full: false);
        game.Free.Value = free ? 1 : 0;
        if (preview >= 0) game.Previews[preview].Value = 1;
        game.Open("Settings");
        var line = game.Lines.Single(l => l.Text == "Left on");
        Assert.Equal(said, line.Value);
        Assert.Contains("set BSC_DevMenu to 1", game.Tell(line));
        Assert.InRange(game.Info.Length, 1, 220);
        game.Select("Left on");
        Assert.Empty(game.Changes);
    }

    [Fact]
    public void The_settings_are_the_detail_the_prices_the_baths_and_the_repair()
    {
        var game = Counted();
        game.Open("Settings");
        Assert.Equal(["Level of detail", "Price level", "Replicas cost", "Undress in the baths", "Refresh the decorations", "Changes"], game.Lines.Where(l => l.Kind is not ("header" or "empty")).Select(l => l.Text));
        game.Select("Undress in the baths");
        Assert.Equal(0, game.Bath.Value);
        game.Select("Refresh the decorations");
        Assert.Contains("BSC_Works.RegisterForSingleUpdate", game.Changes);
    }

    /// <summary>A click goes down one level, and from the lowest back to everything. The castle is only asked to follow: the menu is open.</summary>
    [Fact]
    public void The_level_of_detail_turns_and_the_castle_follows_later()
    {
        var game = Counted();
        game.Open("Settings");
        Assert.Equal("High King's Splendor (full)", game.ValueOf("Level of detail"));
        foreach (var (level, name) in new[] { (1, "Jarl's Comfort (high)"), (2, "Thane's Measure (medium)"), (3, "Hearth and Bread (low)"), (0, "High King's Splendor (full)") })
        {
            game.Changes.Clear();
            game.Select("Level of detail");
            Assert.Equal(level, game.Detail.Value);
            Assert.All(game.Changes, c => Assert.True(c.EndsWith("Setting.SetValueInt") || c == "BSC_Works.RegisterForSingleUpdate", c));
            Assert.Contains("BSC_Works.RegisterForSingleUpdate", game.Changes);
            game.Open("Settings");
            Assert.Equal(name, game.ValueOf("Level of detail"));
            Assert.Equal("When the menu closes", game.ValueOf("Changes"));
        }
    }

    /// <summary>One click is one step dearer. The prices of the pages follow at once, and nothing waits for the menu to close.</summary>
    [Fact]
    public void The_level_of_the_prices_turns_and_the_pages_follow_at_once()
    {
        var game = Counted(full: false);
        game.Open("Settings");
        Assert.Equal("High (as made)", game.ValueOf("Price level"));
        foreach (var (level, name, hall, merchant) in new[] { (1, "Very high (double)", 30000, 6000), (2, "Low (a quarter)", 3750, 750), (3, "Medium (half)", 7500, 1500), (0, "High (as made)", 15000, 3000) })
        {
            game.Open("Settings");
            game.Changes.Clear();
            game.Select("Price level");
            Assert.Equal(level, game.Prices.Value);
            Assert.Contains($"the Dining Hall is {hall} gold", game.Info);
            Assert.All(game.Changes, c => Assert.EndsWith("Setting.SetValueInt", c));
            game.Open("Settings");
            Assert.Equal((name, "None"), (game.ValueOf("Price level"), game.ValueOf("Changes")));
            Assert.InRange(game.Tell(game.Lines.Single(l => l.Text == "Price level")).Length, 1, 220);
            game.Open("Castle");
            Assert.Equal($"{hall} gold", game.ValueOf("Dining Hall"));
            Assert.Equal($"{merchant} gold", game.ValueOf(Catalog.Merchants[0].Title));
        }
    }

    /// <summary>Materials, free, gold, and back: the recipes follow the global at once, so nothing waits for the menu to close.</summary>
    [Fact]
    public void What_replicas_cost_turns_and_the_bench_follows_at_once()
    {
        var game = Counted(full: false);
        game.Open("Settings");
        Assert.Equal("Materials", game.ValueOf("Replicas cost"));
        foreach (var (cost, name) in new[] { (1, "Free"), (2, "Gold"), (0, "Materials") })
        {
            game.Changes.Clear();
            game.Select("Replicas cost");
            Assert.Equal(cost, game.ReplicaCost.Value);
            Assert.All(game.Changes, c => Assert.EndsWith("Setting.SetValueInt", c));
            Assert.Contains("Replica Workbench", game.Info);
            game.Open("Settings");
            Assert.Equal((name, "None"), (game.ValueOf("Replicas cost"), game.ValueOf("Changes")));
            Assert.InRange(game.Tell(game.Lines.Single(l => l.Text == "Replicas cost")).Length, 1, 220);
        }
    }

    /// <summary>A value that no choice has, from the console: the menu shows the materials, and the next click goes to Free.</summary>
    [Fact]
    public void A_cost_that_is_no_choice_reads_as_the_materials()
    {
        var game = Counted(full: false);
        game.ReplicaCost.Value = 7;
        game.Open("Settings");
        Assert.Equal("Materials", game.ValueOf("Replicas cost"));
        game.Select("Replicas cost");
        Assert.Equal(1, game.ReplicaCost.Value);
    }

    /// <summary>A plugin without the setting: the line is greyed out, and a click changes nothing.</summary>
    [Fact]
    public void Without_the_setting_the_line_is_greyed_out()
    {
        var game = Counted(full: false);
        game.ForgetReplicaCost();
        game.Open("Settings");
        var line = game.Lines.Single(l => l.Text == "Replicas cost");
        Assert.Equal(("Not ready yet", true), (line.Value, line.Grey));
    }

    [Theory, MemberData(nameof(PlayerPages))]
    public void A_page_opens_at_once_whatever_the_prices(string page)
    {
        var game = Counted(full: false);
        game.Prices.Value = 2;
        Assert.InRange(game.Open(page).Frames, 0, 45);
    }

    /// <summary>The people of a save where the menu told 0 of 0, and the same count once more after the next load.</summary>
    [Fact]
    public void A_count_that_an_earlier_version_kept_wrong_is_made_again()
    {
        var game = Counted();
        game.Works["Bought"] = new object[] { 18, 18, 6, 6, 0, 0 };
        game.LoadGame();
        game.Open("Overview");
        Assert.Equal($"{People.All.Count()} of {People.All.Count()}", game.ValueOf("People hired"));
    }

    [Fact]
    public void A_bed_is_selected_to_end_a_stay()
    {
        var game = Counted();
        game.Leave(4);
        game.Open("VIP Quarters");
        Assert.Equal(20, game.Lines.Count(l => l.Kind == "text"));
        Assert.Equal(("Free", true), game.Lines.Where(l => l.Text == "Bed 5").Select(l => (l.Value, l.Grey)).Single());
        Assert.Equal("Follower 20", game.ValueOf("Bed 20"));
        game.Select("Bed 12");
        Assert.Null(game.OwnerOf(11));
        Assert.Equal(18, Enumerable.Range(0, 20).Count(b => game.OwnerOf(b) != null));
    }

    // ---- What the pages say

    [Fact]
    public void A_whole_castle_is_told_whole()
    {
        var game = Counted();
        game.Open("Overview");
        Assert.All(game.Lines.Where(l => l.Kind == "text"), l => Assert.False(l.Grey, l.Text));
        Assert.Equal(
            ["Skystone Castle: Yours", "Sections built: 18 of 18", $"Merchants hired: {Catalog.Merchants.Length} of {Catalog.Merchants.Length}", $"People hired: {People.All.Count()} of {People.All.Count()}", "Guests staying: 10 of 10", "Followers housed: 20 of 20",
                "Expedition: None under way", $"Theme: {Themes[0]}", "Elements owned: 30 of 30", "Unique items: 323 of 323", "Replicas: 6 of 6", "Books: 605 of 605", "Papers: 346 of 346", "Collections of other mods: 780 of 780", "Skyshards: 108 of 108", "Beds planted: 52 of 52"],
            game.Lines.Where(l => l.Kind == "text").Select(l => $"{l.Text}: {l.Value}"));
    }

    [Fact]
    public void An_empty_castle_says_what_is_missing()
    {
        var game = Counted(full: false, patches: false);
        game.Open("Overview");
        Assert.Equal("0 of 18", game.ValueOf("Sections built"));
        foreach (string line in new[] { "Guests staying", "Followers housed", "Unique items", "Replicas", "Books", "Papers" }) Assert.Equal("Not built yet", game.ValueOf(line));
        foreach (string line in new[] { "Collections of other mods", "Skyshards" }) Assert.Equal("Patch not installed", game.ValueOf(line));
        Assert.All(game.Lines, l => Assert.Equal(l.Value == "Not built yet", l.Grey));
        game.Open("VIP Quarters");
        Assert.Equal("Not built yet", game.ValueOf("VIP Quarters"));
        game.Open("Castle");
        Assert.Equal("15000 gold", game.ValueOf("Dining Hall"));
        game.Open("Household");
        Assert.Contains(game.Lines, l => l.Value == "Needs Company Hall");
        Assert.Equal(2, game.Lines.Count(l => l.Text == "Rooms" && l.Value == "Not built yet"));
    }

    /// <summary>The quest of a save of 1.0.1 lists the six merchants it was made with, whatever the plugin says now: the fence, hired since, is offered, counted,
    /// applied, given and taken back all the same.</summary>
    [Fact]
    public void A_save_made_before_the_fence_offers_him_with_the_merchants()
    {
        var game = Counted(full: false);
        var fence = Catalog.Merchants.Single(m => m.Later);
        var hired = (Papyrus.Instance)Assert.Single(game.LaterMerchants.Items);
        Assert.Equal(6, ((object[])game.Works["Merchants"]).Length);
        Assert.DoesNotContain(hired, (object[])game.Works["Merchants"]);
        game.Open("Castle");
        Assert.Equal($"{fence.Price} gold", game.ValueOf(fence.Title));
        game.Open("Overview");
        Assert.Equal($"0 of {Catalog.Merchants.Length}", game.ValueOf("Merchants hired"));

        var waiting = new object[128];
        game.Works.Call("CollectAll", waiting, true);
        Assert.Contains(hired, waiting);
        game.Works.Call("SetAllOwned", true);
        Assert.Equal(1, ((MenuGame.Setting)hired["Owned"]).Value);
        game.Dev.Value = 1;
        game.OpenMenu();
        game.Open("Castle Progress");
        Assert.Contains(game.Lines, l => l.Text == fence.Title && l.Kind == "toggle");
        game.Select("Take all merchants back");
        Assert.Equal(0, ((MenuGame.Setting)hired["Owned"]).Value);
    }

    [Fact]
    public void Each_part_of_a_collection_has_its_line()
    {
        var game = Counted();
        game.Take(game.CollectionVaults[2], game.In(game.CollectionVaults[2])[0]);
        game.Take(game.CollectionVaults[2], game.In(game.CollectionVaults[2])[0]);
        game.Take(game.BookVaults[0], game.In(game.BookVaults[0])[0]);
        game.Open("Collections");
        Assert.Equal("45 of 47", game.ValueOf("World of Ducky"));
        Assert.Equal("162 of 162", game.ValueOf("Skyrim's Unique Treasures"));
        Assert.Equal("78 of 79", game.ValueOf("Histories and Chronicles"));
        Assert.Equal("604 of 605", game.ValueOf("Books"));
        Assert.Equal("58 of 58", game.ValueOf("Men and Guilds"));
        Assert.Equal("18 of 18", game.ValueOf("Whiterun"));
    }

    /// <summary>What comes and goes afterwards is counted as it does: the page never reads a chest.</summary>
    [Fact]
    public void The_counts_follow_the_chests()
    {
        var game = Counted(full: false);
        foreach (string section in new[] { Catalog.DeepArmory, Catalog.GreatLibrary }) ((MenuGame.Setting)game.Section(section)["Owned"]).Value = 1;
        var vault = game.UniqueVaults[0];
        var entries = ((MenuGame.List)vault["Items"]).Items;
        void Says(int uniques, int replicas)
        {
            game.Open("Overview");
            Assert.Equal(($"{uniques} of 323", $"{replicas} of 6"), (game.ValueOf("Unique items"), game.ValueOf("Replicas")));
        }
        Says(0, 0);
        var item = (MenuGame.Item)entries[10];
        game.Put(vault, item);
        Says(1, 0);
        game.Put(vault, (MenuGame.Item)entries[0]); // it does not count
        Says(1, 0);
        game.Put(vault, (MenuGame.Item)entries[1]); // one side of a choice, then the other
        Says(2, 0);
        game.Put(vault, (MenuGame.Item)entries[2]);
        Says(2, 0);
        game.Take(vault, (MenuGame.Item)entries[1]);
        Says(2, 0);
        var replica = (MenuGame.Item)((MenuGame.List)vault["Replicas"]).Items[0];
        game.Put(vault, replica);
        Says(3, 1);
        game.Take(vault, replica);
        game.Take(vault, item);
        Says(1, 0);
    }

    /// <summary>The variables that this version adds are empty in a save of an older one. The page says that it counts, then what is there: never a zero that is not true.</summary>
    [Fact]
    public void A_save_of_an_older_version_never_tells_a_false_number()
    {
        var game = new MenuGame();
        game.Open("Overview");
        foreach (string line in new[] { "Unique items", "Replicas", "Books", "Papers", "Collections of other mods" }) Assert.Equal("Counting...", game.ValueOf(line));
        game.Open("Collections");
        Assert.All(game.Lines.Where(l => l.Text is "World of Ducky" or "Ancient Nords" or "Books"), l => Assert.Equal("Counting...", l.Value));
        Assert.DoesNotContain(game.Lines, l => l.Value.StartsWith("0 of"));
        game.Count();
        game.Open("Overview");
        Assert.DoesNotContain(game.Lines, l => l.Value == "Counting...");
    }

    // ---- From the loading of a game to the count

    /// <summary>Nothing but the pass of the works after a load reads the chests.</summary>
    [Fact]
    public void A_game_that_is_loaded_is_counted_by_the_works()
    {
        var game = new MenuGame();
        game.LoadGame();
        Assert.Contains("BSC_Works.RegisterForSingleUpdate", game.Changes);
        game.Open("Overview");
        Assert.Equal("Counting...", game.ValueOf("Unique items"));
        Assert.Contains("close the menu for a few seconds", game.Tell(game.Lines.Single(l => l.Text == "Unique items")));
        game.Works.Call("OnUpdate");
        game.Open("Overview");
        Assert.DoesNotContain(game.Lines, l => l.Value == "Counting...");
        // A pass that no load asked for reads nothing again.
        game.CollectionVaults[0]["Kept"] = null;
        game.Works.Call("OnUpdate");
        game.Open("Overview");
        Assert.Equal("Counting...", game.ValueOf("Collections of other mods"));
    }

    /// <summary>A patch may have gone since the last load: what was found then says nothing.</summary>
    [Fact]
    public void The_patches_are_looked_for_after_each_load()
    {
        var game = Counted();
        game.LoadGame();
        game.Open("Collections");
        Assert.Equal(["Counting...", "Counting..."], new[] { "World of Ducky", "Skyshards" }.Select(game.ValueOf));
    }

    /// <summary>The save was made while a chest read its lists: that reading never comes back.</summary>
    [Fact]
    public void A_reading_that_a_save_has_cut_is_made_again()
    {
        var game = Counted();
        game.BookVaults[3]["Reading"] = true;
        game.Open("Overview");
        Assert.Equal("Counting...", game.ValueOf("Books"));
        game.Count();
        game.Open("Overview");
        Assert.Equal("605 of 605", game.ValueOf("Books"));
    }

    // ---- Two scripts at once

    [Fact]
    public void A_shelf_that_reads_its_lists_is_not_told()
    {
        var game = Counted();
        var vault = game.BookVaults[2];
        string told = null;
        game.LoadGame();
        game.Meanwhile((target, asked) => target == vault && asked == "GetContainerForms", () => { game.Open("Overview"); told = game.ValueOf("Books"); });
        vault.Call("Learn");
        Assert.Equal("Counting...", told);
        game.Open("Overview");
        Assert.Equal("605 of 605", game.ValueOf("Books"));
    }

    [Fact]
    public void An_item_that_comes_while_its_chest_is_read_is_counted()
    {
        var game = new MenuGame(full: false);
        foreach (var (vault, item) in new[] { game.CollectionVaults[2], game.UniqueVaults[0] }.Select(v => (v, (MenuGame.Item)((MenuGame.List)v["Items"]).Items[10])))
        {
            game.Meanwhile((target, asked) => target == vault && asked == "GetContainerForms", () => game.Put(vault, item));
            vault.Call("ReadChest");
            Assert.Equal(1, vault.Call("KnownHeld"));
        }
    }

    /// <summary>The second reading runs whole while the first one waits for the game.</summary>
    [Fact]
    public void Two_readings_of_a_chest_at_once_agree()
    {
        var game = Counted();
        foreach (var vault in game.UniqueVaults)
        {
            var alone = vault.Call("KnownHeld");
            game.Meanwhile((target, asked) => target == vault && asked == "GetContainerForms", () => vault.Call("ReadChest"));
            vault.Call("ReadChest");
            Assert.Equal(alone, vault.Call("KnownHeld"));
        }
    }

    [Fact]
    public void A_part_that_is_being_counted_is_never_told_empty()
    {
        var game = new MenuGame();
        var part = game.Section("HerbGallery");
        (part["Counted"], part["Planted"], part["BedCount"]) = (false, 0, 0); // a save of an older version
        string told = null;
        game.Meanwhile((_, asked) => asked == "BSC_GardenBed", () => { game.Open("Gardens"); told = game.ValueOf("Herb Gallery"); });
        part.Call("CountPlanted");
        Assert.Equal("10 of 10", told);
    }

    /// <summary>The beds are looked at from the last to the first.</summary>
    [Fact]
    public void A_bed_that_is_cleared_during_the_count_is_counted_again()
    {
        var game = new MenuGame();
        var part = game.Section("HerbGallery");
        var beds = ((MenuGame.List)part["Beds"]).Items.Cast<Papyrus.Instance>().ToArray();
        game.Meanwhile((target, asked) => target == beds[0] && asked == "BSC_GardenBed", () => { beds[5]["Sown"] = null; part.Call("Forget"); });
        part.Call("Forget");
        part.Call("CountPlanted");
        Assert.Equal(9, part.Call("CountPlanted"));
    }

    // ---- What changes after the count

    [Fact]
    public void A_Skyshard_absorbed_since_is_told()
    {
        var game = Counted(full: false);
        game.Absorb(0);
        game.Open("Collections");
        Assert.Equal(("1 of 108", "1 of 10"), (game.ValueOf("Skyshards"), game.ValueOf("Falkreath")));
    }

    /// <summary>Anyone opens a cabinet. The papers are counted again a moment later, away from the menu.</summary>
    [Fact]
    public void The_papers_follow_the_cabinets()
    {
        var game = Counted();
        game.Take(game.Cabinet, game.In(game.Cabinet)[0]);
        Assert.Equal(1, game.Awaited);
        game.Open("Overview");
        Assert.Equal("Counting...", game.ValueOf("Papers"));
        game.Works.Call("OnUpdateGameTime");
        foreach (string page in new[] { "Overview", "Collections" })
        {
            game.Open(page);
            Assert.Equal("345 of 346", game.ValueOf("Papers"));
        }
    }

    [Fact]
    public void A_paper_filed_while_the_cabinets_are_read_is_not_forgotten()
    {
        var game = Counted(full: false);
        var library = game.Library;
        var paper = game.Routes.Items.OfType<MenuGame.Item>().Last();
        game.Meanwhile((target, asked) => target == game.Cabinet && asked == "GetContainerForms", () => game.Put(game.Cabinet, paper));
        library.Call("CountPapers");
        Assert.Equal([-1, 0], (object[])library.Call("KnownPapers"));
        library.Call("CountPapers");
        Assert.Equal([1, 346], (object[])library.Call("KnownPapers"));
    }

    // ---- Who owns the castle

    /// <summary>Only the sign at the gate knows for sure, and it is only found from there.</summary>
    [Theory, InlineData("Key", true), InlineData("Deed", true), InlineData("", true), InlineData("", false)]
    public void The_owner_who_left_the_key_in_a_chest_is_still_the_owner(string carried, bool lived)
    {
        var game = Counted(full: false);
        game.Carried.RemoveAll(i => carried == "" || !i.Name.StartsWith(carried));
        foreach (string section in lived && carried == "" ? new[] { "DiningHall" } : ["Stables", "GuardHouse", "Gatehouse"]) ((MenuGame.Setting)game.Section(section)["Owned"]).Value = 1;
        game.Open("Overview");
        Assert.Equal(lived ? "Yours" : "Not yours yet", game.ValueOf("Skystone Castle"));
    }

    [Fact]
    public void A_missing_patch_is_named()
    {
        var game = Counted(full: false, patches: false);
        game.Open("Collections");
        Assert.Contains("BetterSkystoneCastle-WorldOfDucky.esp", game.Tell(game.Lines.Single(l => l.Text == "World of Ducky")));
        Assert.Contains("BetterSkystoneCastle-Skyshards.esp", game.Tell(game.Lines.Single(l => l.Text == "Skyshards")));
    }

    [Fact]
    public void Nobody_is_sent_to_a_hall_that_is_not_built()
    {
        var game = Counted(full: false);
        var guard = People.Guards.First(g => g.Quarters == null);
        string Told() { game.Open("Household"); return game.Tell(game.Lines.Single(l => l.Text == guard.Title)); }
        Assert.EndsWith("First build the Company Hall.", Told());
        ((MenuGame.Setting)game.Section("CompanyHall")["Owned"]).Value = 1;
        Assert.StartsWith("To hire, activate the page", Told());
    }

    /// <summary>A patch just added to a save: its chest is there before its script.</summary>
    [Fact]
    public void A_patch_whose_script_is_late_is_waited_for()
    {
        var game = new MenuGame { Late = 5 };
        game.Count();
        game.Open("Collections");
        Assert.Equal("47 of 47", game.ValueOf("World of Ducky"));
    }

    [Fact]
    public void The_preview_does_not_change_the_counts()
    {
        var game = Counted(full: false);
        ((MenuGame.Setting)game.Menu["PreviewAll"]).Value = 1;
        game.Open("Overview");
        Assert.Equal("0 of 780", game.ValueOf("Collections of other mods"));
    }

    [Fact]
    public void An_expedition_tells_where_it_is_and_when_it_ends()
    {
        var game = Counted();
        (game.Table["Destination"], game.Table["BackAt"]) = (2, 11.5);
        game.Open("Overview");
        var line = game.Lines.Single(l => l.Text == "Expedition");
        Assert.Equal("36 hours left", line.Value);
        Assert.StartsWith("Dwemer ruin.", game.Tell(line));
        game.Now = 11.47;
        game.Open("Overview");
        Assert.Equal("1 hour left", game.ValueOf("Expedition"));
        game.Now = 12;
        game.Open("Overview");
        Assert.Equal("back any moment", game.ValueOf("Expedition"));
        Assert.Empty(game.Changes);
        Assert.Equal(2, game.Table["Destination"]);
    }

    /// <summary>SkyUI cuts what is longer. A line that can be selected tells where to go.</summary>
    [Theory, MemberData(nameof(PlayerPages))]
    public void Every_line_is_short_and_explained(string page)
    {
        foreach (var game in new[] { Counted(), Counted(full: false), Counted(full: false, patches: false), new MenuGame() })
        {
            game.Open(page);
            Assert.Equal(game.Lines.Count, game.Lines.Select(l => l.Option).Distinct().Count());
            foreach (var line in game.Lines.Where(l => l.Kind is not ("header" or "empty")))
            {
                Assert.True(line.Text.Length <= 45 && line.Value.Length <= 28 && line.Text.Length + line.Value.Length <= 62, $"{page}: {line.Text} | {line.Value}");
                if (!line.Grey) Assert.True(game.Tell(line).Length is > 0 and <= 220, $"{page}: {line.Text} tells {game.Info}");
            }
        }
    }

    [Fact]
    public void Every_section_says_where_its_boards_are()
    {
        var game = Counted(full: false);
        game.Open("Castle");
        var gardens = Catalog.Terraces.Skip(1).Select(k => Catalog.Sections.Single(s => s.Key == k).Title).ToHashSet();
        foreach (var section in Catalog.Sections)
            Assert.Equal(gardens.Contains(section.Title), game.Tell(game.Lines.Single(l => l.Text == section.Title)).Contains("on its building site"));
    }

    // ---- How long the player waits

    /// <summary>In frames, 60 to a second, SkyUI's own work left out: it is the same for every page of every mod.</summary>
    [Theory, MemberData(nameof(PlayerPages))]
    public void A_page_opens_at_once(string page)
    {
        foreach (var game in new[] { Counted(), Counted(full: false) }) Assert.InRange(game.Open(page).Frames, 0, 45);
    }

    /// <summary>The works count again about a second after a purchase, before the player can be on a page.</summary>
    [Fact]
    public void A_purchase_is_counted_before_the_menu_opens()
    {
        var game = Counted();
        game.Section("Stables").Call("StartOver");
        game.Works.Call("OnUpdateGameTime");
        Assert.InRange(game.Open("Overview").Frames, 0, 45);
        Assert.Equal("17 of 18", game.ValueOf("Sections built"));
    }

    /// <summary>Buying asks the works for that count.</summary>
    [Fact]
    public void Buying_asks_for_a_new_count()
    {
        var game = Counted(full: false);
        var merchant = (Papyrus.Instance)((object[])game.Works["Merchants"])[0];
        (merchant["Price"], merchant["Shown"], merchant["Keeper"]) = (0, new MenuGame.Shelf(0), new MenuGame.Shelf(1));
        Assert.Equal(true, merchant.Call("Buy"));
        Assert.Equal(1, game.Awaited);
        game.Works.Call("OnUpdateGameTime");
        game.Open("Overview");
        Assert.Equal($"1 of {Catalog.Merchants.Length}", game.ValueOf("Merchants hired"));
    }

    [Fact]
    public void Ending_a_contract_asks_for_a_new_count()
    {
        var game = Counted();
        var person = game.Person(0);
        (person["Shown"], person["Who"]) = (new MenuGame.Shelf(0), new MenuGame.Follower("Guard"));
        person["DismissMessage"] = MenuGame.Say("Dismiss");
        person.Call("Dismiss");
        Assert.Equal(1, game.Awaited);
        game.Works.Call("OnUpdateGameTime");
        game.Open("Overview");
        Assert.Equal($"{People.All.Count() - 1} of {People.All.Count()}", game.ValueOf("People hired"));
    }

    /// <summary>A menu opened within that second counts by itself: it never shows an old number.</summary>
    [Fact]
    public void A_menu_opened_right_after_a_purchase_counts_by_itself_once()
    {
        var game = Counted();
        game.Section("Stables").Call("StartOver");
        game.Open("Overview");
        Assert.Equal("17 of 18", game.ValueOf("Sections built"));
        Assert.InRange(game.Open("Overview").Frames, 0, 45);
        var theme = (Papyrus.Instance)game.Themes[0];
        ((Papyrus.Instance)((MenuGame.List)theme["Elements"]).Items[3]).Call("SetOwned", false);
        game.Open("Overview");
        Assert.Equal("29 of 30", game.ValueOf("Elements owned"));
    }

    [Fact]
    public void A_bed_that_is_cleared_is_no_longer_planted()
    {
        var game = Counted();
        var bed = (Papyrus.Instance)((MenuGame.List)game.Section("HerbGallery")["Beds"]).Items[2];
        bed["Sown"] = null;
        bed["Part"] = game.Section("HerbGallery");
        ((Papyrus.Instance)bed["Part"]).Call("Forget");
        game.Open("Gardens");
        Assert.Equal("9 of 10", game.ValueOf("Herb Gallery"));
        game.Open("Overview");
        Assert.Equal("51 of 52", game.ValueOf("Beds planted"));
        foreach (string change in new[] { "Sown = akCrop", "Sown = None" })
            Assert.Contains(change + "\n\tPart.Forget()", File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_GardenBed.psc")).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void The_accounts_are_those_of_the_household()
    {
        var game = Counted();
        var household = (Papyrus.Instance)game.Works["Household"];
        game.Open("Household");
        Assert.Equal($"{household.Call("DailyRents")} gold", game.ValueOf("Rents"));
        Assert.Equal($"{household.Call("DailySales")} gold", game.ValueOf("Food and drink"));
        Assert.Equal("Guest 7.1", game.Lines.Last(l => l.Text == "Room 3").Value);
    }

    // ---- Titles that the scripts write again

    static string[] Written(string function, string script = "BSC_MenuPages") => Regex.Matches(
        Regex.Match(File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")), $@"Function {function}\(\) Global(.*?)EndFunction", RegexOptions.Singleline).Groups[1].Value, @"Titles\[(\d+)\] = ""([^""]+)""")
        .Select((m, i) => int.Parse(m.Groups[1].Value) == i ? m.Groups[2].Value : throw new InvalidOperationException($"{function}: {m.Value} is not in order")).ToArray();

    [Fact]
    public void The_titles_are_those_of_the_plugins()
    {
        var uniques = Uniques.Read();
        Assert.Equal(uniques.Strata.Where(s => uniques.Items.Any(i => i.Stratum == s.Key)).Select(s => s.Title), Written("PartTitles"));
        Assert.Equal(Books.Read(uniques).Sections.Select(s => s.Title), Written("ShelfTitles"));
        Assert.Equal(Services.Expeditions.Select(e => e.Name), Written("DestinationTitles"));
    }

    /// <summary>The holds are named by their markers alone, and the collections by their patches.</summary>
    [Fact]
    public void The_holds_and_the_collections_are_those_of_the_patches()
    {
        string Text(string patch, string kind, string record) => File.ReadAllText(Directory.GetFiles(Path.Combine(Repository.Plugins, "BetterSkystoneCastle-" + patch), "*", SearchOption.AllDirectories).Single(f => f.Contains(kind) && Path.GetFileName(f).StartsWith(record)));
        string map = string.Join("\n", Directory.GetFiles(Path.Combine(Repository.Plugins, "BetterSkystoneCastle-Skyshards"), "*.yaml", SearchOption.AllDirectories).Select(File.ReadAllText));
        var names = Regex.Matches(map, @"FormKey: (\w{6}):BetterSkystoneCastle-Skyshards\.esp\r?\n(?:  \w+: .*\r?\n)*?  EditorID: BSC_SKY_Known(\w+)").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        var order = Regex.Matches(Text("Skyshards", "FormLists", "BSC_SKY_Zones"), @"- (\w{6}):").Select(m => names[m.Groups[1].Value]);
        Assert.Equal(order, Written("HoldTitles").Select(t => t.Replace(" ", "")));

        string tally = File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_Tally.psc"));
        var patches = Regex.Matches(tally, @"Return ""(BetterSkystoneCastle-\w+)\.esp""").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(Written("CollectionTitles", "BSC_Tally").Count(t => t != "Skyshards"), patches.Count);
        // Those that the works write are known by what was measured of their mod, before their text is there.
        var measured = Directory.GetFiles(Path.Combine(Repository.Tools, "works", "layouts", "collectibles"), "*.json").Select(f => "BetterSkystoneCastle-" + Path.GetFileNameWithoutExtension(f));
        Assert.Equal(Directory.GetDirectories(Repository.Plugins, "BetterSkystoneCastle-*").Select(Path.GetFileName).Where(p => p is not ("BetterSkystoneCastle-Skyshards" or "BetterSkystoneCastle-BathUndressing"))
            .Union(measured).Order(), patches.Order());
    }
}
