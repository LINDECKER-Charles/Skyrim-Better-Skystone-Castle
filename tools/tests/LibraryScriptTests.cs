using System.Text.RegularExpressions;
using CastleWorks;

namespace CastleTests;

/// <summary>What the scripts of the Great Library do with the books, on their own text: nothing is lost, nothing comes twice, whatever is dropped and whenever the game is cut short.</summary>
public class LibraryScriptTests
{
    /// <summary>Titles that the drop of a test holds in one or several copies, among other things.</summary>
    static void Fill(Shelves game, Random random, int kinds)
    {
        foreach (var item in game.Everything.OrderBy(_ => random.Next()).Take(kinds)) game.Return.Add(item, random.Next(4) == 0 ? random.Next(2, 6) : 1);
    }

    public static IEnumerable<object[]> Seeds => Enumerable.Range(1, 40).Select(s => new object[] { s });

    [Theory, MemberData(nameof(Seeds))]
    public void Everything_that_is_dropped_finds_its_place(int seed)
    {
        var random = new Random(seed);
        var game = new Shelves(late: seed % 2 == 0);
        foreach (var item in game.Everything.OrderBy(_ => random.Next()).Take(random.Next(40))) game.Player.Add(item, random.Next(1, 3));
        for (int round = 0; round < 3; round++)
        {
            Fill(game, random, random.Next(1, 90));
            var (all, dropped, carried) = (game.Total(), game.Return.Items.ToList(), game.Player.Items.ToDictionary());
            var held = game.Titles.Where(t => t.Records.Any(r => game.VaultOf(t).Count(r) > 0)).ToHashSet();
            game.Drop();
            game.IsWhole(all);
            Assert.Empty(game.Return.Items);
            foreach (var (item, count) in dropped)
            {
                int back = game.Player.Count(item) - carried.GetValueOrDefault(item);
                if (!item.IsBook || item.InMuseum) Assert.Equal(count, back);
                else Assert.Equal(0, back);
                if (item.Title is { } title) held.Add(title);
            }
            Assert.Equal(held, game.Titles.Where(t => game.VaultOf(t).Items.Keys.Any(t.Records.Contains)).ToHashSet());
        }
    }

    /// <summary>The game answers about one call of a script a frame: one for each book that moves, and what it takes to read the plugin and the chests, which does not grow with the books.</summary>
    [Fact]
    public void A_full_bag_of_books_costs_one_call_a_book()
    {
        var (few, many, alone) = (CallsFor(20, 3), CallsFor(300, 3), CallsFor(300, 1));
        // The two copies in excess leave together: how many there are, then the move.
        Assert.InRange(few.Sorting - 3 * 20, 1, 200);
        // Besides, the show of the sorting is asked for again every forty moves: two calls.
        Assert.InRange(many.Sorting - few.Sorting, 3 * 280, 3 * 280 + 5 + 2 * (2 * 280 / 40));
        Assert.InRange(alone.Sorting - 300, 1, 200);
        // Each book then shows by itself, on the thread of its chest, and each of the seven chests looks once more at what it holds.
        Assert.InRange(many.Events, 280, 2 * 280 + 7 * 5);

        static (int Sorting, int Events) CallsFor(int books, int copies)
        {
            var game = new Shelves(titles: 280, papers: 60) { QuestRuns = false };
            foreach (var item in game.Titles.Select(t => t.Records[0]).Concat(game.Papers).Take(books)) game.Return.Add(item, copies);
            game.WalkIn(); // each empty place is told so, once
            var (calls, events) = (game.Calls, game.CallsOfEvents);
            game.Drop();
            Assert.Equal(books, game.Shelved + (int)game.Library["Filed"]);
            events = game.CallsOfEvents - events;
            return (game.Calls - calls - events, events);
        }
    }

    /// <summary>The library as it is, 618 titles: the register opens before the player notices, however many books are there, and so do the pages of its count.</summary>
    [Theory, InlineData(0), InlineData(618)]
    public void The_register_opens_at_once(int books)
    {
        var game = new Shelves(titles: 618, papers: 380) { QuestRuns = false };
        foreach (var item in game.Titles.Select(t => t.Records[0]).Take(books)) game.Return.Add(item, 1);
        game.WalkIn();
        game.Return.Script.Call("OnCellAttach"); // the return sorts what it holds, then learns where the rest will go
        var opening = game.Open();
        Assert.Equal($"Menu {Math.Max(books - 1, 0)} 617", game.Said[^1]); // one does not count
        Assert.InRange(opening.Frames, 1, 10);

        var counting = game.Open("Count the titles");
        Assert.StartsWith("TomesPage", game.Said[^1]);
        Assert.InRange(counting.Frames, 1, 60);
    }

    /// <summary>What he carries is on its shelf within two seconds, however full the library is.</summary>
    [Theory, InlineData(0), InlineData(300), InlineData(610)]
    public void The_register_does_not_make_him_wait_for_its_answer(int books)
    {
        var game = new Shelves(titles: 618, papers: 380) { QuestRuns = false };
        foreach (var item in game.Titles.Select(t => t.Records[0]).Take(books)) game.Return.Add(item, 1);
        game.WalkIn();
        game.Drop();
        game.Return.Script.Call("OnCellAttach");
        foreach (var item in game.Titles.Select(t => t.Records[0]).Skip(books).Take(5)) game.Player.Add(item, 1);
        for (int i = 0; i < 150; i++) game.Player.Add(new($"Junk {i}", 90000 + i, IsBook: false), 1);
        var all = game.Total();
        var time = game.Open("Only the missing ones");
        Assert.Equal("Stored 5 0 0", game.Said[^1]);
        Assert.InRange(time.Frames, 1, 2 * ScriptTime.FramesPerSecond);
        game.IsWhole(all);
    }

    /// <summary>A save made before the chests kept their count: they count once, then never again.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void The_register_counts_right_in_an_older_save(bool settled)
    {
        var game = new Shelves(titles: 618, papers: 380) { QuestRuns = false };
        foreach (var title in game.Titles) game.Return.Add(title.Records[0], 1);
        game.Drop();
        game.ForgetTheCount();
        // The return is told of the load, two seconds later: the chests have counted by the time the player opens the register, the first time included.
        if (settled) game.Return.Script.Call("OnUpdate");
        var opening = game.Open();
        Assert.Equal("Menu 617 617", game.Said[^1]);
        if (settled) Assert.InRange(opening.Frames, 1, 10);
    }

    /// <summary>The game is closed in the middle: the rest of that sorting never runs. The next load finishes it.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_sorting_that_is_cut_is_finished_after_the_load(int seed)
    {
        var random = new Random(seed);
        var game = new Shelves();
        Fill(game, random, 70);
        var all = game.Total();
        game.CutAt = game.Calls + random.Next(3, 160);
        try { game.Drop(); }
        catch (Shelves.Cut) { }
        game.CutAt = null;
        game.IsWhole(all, settled: false);
        game.Load();
        game.IsWhole(all);
        Assert.Empty(game.Return.Items);
    }

    /// <summary>The container is locked while it is sorted, but a script or a follower may still put something in: nobody has looked at it, so nobody moves it.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void What_comes_in_meanwhile_stays_for_the_next_time(int seed)
    {
        var random = new Random(seed);
        var game = new Shelves();
        Fill(game, random, 70);
        var late = new[] { game.Sword, game.Needed, game.Museum }.Where(i => game.Return.Count(i) == 0).ToList();
        var all = game.Total();
        foreach (var item in late) all[item] = all.GetValueOrDefault(item) + 1;
        game.ArrivesAt = (game.Calls + random.Next(8, 150), late);
        game.Drop();
        Assert.Null(game.ArrivesAt);
        game.IsWhole(all);
        Assert.All(late, i => Assert.Equal(1, game.Return.Count(i) + game.Player.Count(i)));
        Assert.DoesNotContain(game.Needed.Title.Records, r => game.VaultOf(game.Needed.Title).Count(r) > 0);
        game.Drop();
        game.IsWhole(all);
        Assert.Empty(game.Return.Items);
    }

    /// <summary>The player loads his game and opens the return at once, before the library has looked at what the last sorting left there.</summary>
    [Fact]
    public void Nothing_is_sorted_under_the_hands_of_the_player()
    {
        var game = new Shelves();
        game.Return.Add(game.Titles[0].Records[0], 1);
        game.OpenFor = 5;
        game.WhileOpen = () =>
        {
            Assert.DoesNotContain(game.Titles, t => t.On);
            game.Return.Add(game.Titles[10 + game.OpenFor].Records[0], 1);
        };
        game.Load();
        Assert.Equal((0, 6), (game.OpenFor, game.Shelved));
        Assert.Empty(game.Return.Items);
        game.IsWhole(game.Total());
    }

    /// <summary>The sign needs a moment to close: a game loaded then does not undo a sorting that is over.</summary>
    [Fact]
    public void A_sorting_that_is_over_says_so_whatever_comes_after()
    {
        var game = new Shelves { LoadsWithTheSign = true };
        game.Return.Add(game.Titles[0].Records[0], 1);
        game.Drop();
        Assert.Equal("Sorted 1 0 0 0", game.Said[^1]);
    }

    /// <summary>A save made in the middle brings the sorting back as well: the one of the load and the old one then run side by side.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_sorting_that_goes_on_after_a_load_takes_nothing_twice(int seed)
    {
        var random = new Random(seed);
        var game = new Shelves();
        Fill(game, random, 70);
        var all = game.Total();
        var titles = game.Return.Items.Keys.Select(i => i.Title).Where(t => t != null).ToHashSet();
        game.LoadAt = game.Calls + random.Next(3, 160);
        game.Drop();
        if (game.LoadAt != null) game.Load();
        game.IsWhole(all);
        Assert.Empty(game.Return.Items);
        Assert.All(titles, t => Assert.Contains(game.VaultOf(t).Items.Keys, t.Records.Contains));
    }

    [Fact]
    public void The_register_takes_one_of_each_missing_title_and_leaves_the_rest()
    {
        var game = new Shelves();
        var (plain, twice, favorite, worn, needed, paper) = (game.Titles[0].Records[0], game.Titles[1].Records[0], game.Titles[3].Records[0], game.Titles[4].Records[0], game.Needed, game.Papers[0]);
        foreach (var item in new[] { plain, favorite, worn, needed, paper, game.Museum, game.Unknown, game.Sword }) game.Player.Add(item, 1);
        game.Player.Add(twice, 3);
        game.Favorites.Add(favorite);
        game.Worn.Add(worn);
        var all = game.Total();
        game.Choose("Only the missing ones");
        game.IsWhole(all);
        Assert.Equal([game.Museum, needed, worn, favorite, twice, game.Unknown, game.Sword], game.Player.Items.Keys.OrderBy(i => i.Order));
        Assert.Equal(2, game.Player.Count(twice));
        Assert.Equal("Stored 2 1 1", game.Said[^1]);
    }

    // ---- All my books

    /// <summary>What he may miss stays with him, and he is told why; everything else goes, whatever the number of copies.</summary>
    [Fact]
    public void All_his_books_go_in_one_go()
    {
        var game = new Shelves();
        var (plain, twice, there, favorite, worn, paper) = (game.Titles[0].Records[0], game.Titles[3].Records[0], game.Titles[4].Records[0], game.Titles[8].Records[0], game.Titles[9].Records[0], game.Papers[0]);
        game.Return.Add(there, 1);
        game.Drop();
        foreach (var item in new[] { plain, there, worn, game.Needed, game.Counted, game.Museum, game.Tome, game.Sword }) game.Player.Add(item, 1);
        foreach (var item in new[] { favorite, game.Displayed, game.Unknown }) game.Player.Add(item, 2);
        foreach (var item in new[] { twice, paper }) game.Player.Add(item, 4);
        game.Favorites.Add(favorite);
        game.Worn.Add(worn);
        var all = game.Total();
        game.Choose("Place all my books");
        game.IsWhole(all);
        Assert.Equal(new[] { favorite, worn, game.Needed, game.Counted, game.Museum, game.Displayed, game.Tome, game.Sword }.ToHashSet(), game.Player.Items.Keys.ToHashSet());
        Assert.Equal((2, 2), (game.Player.Count(favorite), game.Player.Count(game.Displayed)));
        Assert.True(plain.Title.On && twice.Title.On);
        Assert.Equal((3, 3, 1, 2), (game.Spare.Count(twice), game.Spare.Count(paper), game.Spare.Count(there), game.Spare.Count(game.Unknown)));
        Assert.Equal(@"Books and papers put away: 12\nOn the shelves: 2\nIn the cabinets: 1\nAmong the spare books: 9\n\n"
            + @"Still with me: 9\nNeeded by a quest: 2\nFavorites: 3\nFor the Deep Armory or the Collection Hall: 3\nSpell tomes to read: 1", game.Said[^1]);
        Assert.Empty(game.Opened);
    }

    [Theory, MemberData(nameof(Seeds))]
    public void Every_book_that_he_gives_is_counted_once(int seed)
    {
        var random = new Random(seed);
        var game = new Shelves(late: seed % 2 == 0) { Extender = seed % 3 != 0, HasPatch = seed % 5 != 0, KnowsTheSpell = seed % 4 == 0 };
        for (int round = 0; round < 3; round++)
        {
            foreach (var item in game.Everything.Append(game.Needed).Append(game.Counted).OrderBy(_ => random.Next()).Take(random.Next(1, 90))) game.Player.Add(item, random.Next(1, 6));
            foreach (var item in game.Player.Items.Keys.OrderBy(_ => random.Next()).Take(3)) game.Favorites.Add(item);
            if (!game.HasPatch) game.Player.Items.Remove(game.Displayed); // a book like any other
            var (all, carried) = (game.Total(), game.Player.Items.ToDictionary());
            game.Choose("Place all my books");
            game.IsWhole(all);
            int books = carried.Where(c => c.Key.IsBook).Sum(c => c.Value), kept = game.Player.Items.Where(c => c.Key.IsBook).Sum(c => c.Value);
            Assert.Equal((books - kept, kept), (game.Shelved + (int)game.Library["Filed"] + (int)game.Library["Spared"], game.Left));
            foreach (var (item, count) in carried.Where(c => !c.Key.IsBook || c.Key.InMuseum || game.Favorites.Contains(c.Key) || c.Key == game.Needed || c.Key == game.Counted)) Assert.Equal(count, game.Player.Count(item));
            // Nothing is left to give.
            int spare = game.Spare.Items.Values.Sum();
            game.Choose("Place all my books");
            Assert.Equal((kept, spare), (game.Left, game.Spare.Items.Values.Sum()));
        }
    }

    [Fact]
    public void Nothing_to_give_has_its_own_words()
    {
        var game = new Shelves();
        game.Player.Add(game.Sword, 1);
        game.Choose("Place all my books");
        Assert.Equal("I carry no book.", game.Said[^1]);
        Assert.Empty(game.Show);
        game.Player.Add(game.Museum, 1);
        game.Choose("Place all my books");
        Assert.Equal(@"Still with me: 1\nFor the Deep Armory or the Collection Hall: 1", game.Said[^1]);
        Assert.Equal((1, 1), (game.Player.Count(game.Museum), game.Player.Count(game.Sword)));
    }

    /// <summary>Without Papyrus Extender nothing tells that a quest of another mod marks a book: only the hand of the player takes it from his bag.</summary>
    [Fact]
    public void A_book_that_nobody_can_answer_for_stays()
    {
        var game = new Shelves { Extender = false };
        game.Player.Add(game.Unknown, 2);
        game.Player.Add(game.Titles[0].Records[0], 2);
        game.Choose("Place all my books");
        Assert.Equal((2, 1), (game.Player.Count(game.Unknown), game.Spare.Count(game.Titles[0].Records[0])));
        Assert.EndsWith(@"Still with me: 2\nFrom other mods, and a quest may need them (the book return takes them): 2", game.Said[^1]);
        game.Player.Clear();
        game.Return.Add(game.Unknown, 2);
        game.Drop();
        Assert.Equal(2, game.Spare.Count(game.Unknown));
    }

    /// <summary>The spare books are there to be sold. A tome of the game leaves one of its kind on its shelf, closed; nothing would keep the one of another mod.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void A_tome_is_neither_read_nor_sold_unread(bool knows)
    {
        var game = new Shelves { KnowsTheSpell = knows };
        game.Player.Add(game.Tome, 1);
        game.Player.Add(game.Lesson, 3);
        game.Choose("Place all my books");
        Assert.Equal((true, 2), (game.Lesson.Title.On, game.Spare.Count(game.Lesson)));
        Assert.Equal((knows ? 0 : 1, knows ? 1 : 0), (game.Player.Count(game.Tome), game.Spare.Count(game.Tome)));
        Assert.Empty(game.Opened);
    }

    /// <summary>The game takes the deed of the castle for a book. Sold with the spare books, it would no longer tell whose castle this is.</summary>
    [Fact]
    public void The_deed_of_the_castle_is_no_book_to_give()
    {
        var game = new Shelves();
        game.Player.Add(game.Deed, 1);
        game.Player.Add(game.Unknown, 1);
        game.Choose("Place all my books");
        Assert.Equal((1, 0, 1), (game.Player.Count(game.Deed), game.Spare.Count(game.Deed), game.Spare.Count(game.Unknown)));
        game.Player.Items.Clear();
        game.Return.Add(game.Deed, 1);
        game.Drop();
        Assert.Equal((1, 0), (game.Player.Count(game.Deed), game.Spare.Count(game.Deed)));
    }

    /// <summary>What a collection of another mod shows does not go among the spare books, neither from his bag nor from the return, nor from the crafting wing. Without the patch, it is a book like any other.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void A_book_of_a_collection_is_for_the_hall(bool installed)
    {
        var game = new Shelves { HasPatch = installed };
        game.Return.Add(game.Displayed, 1);
        game.Workshop.Add(game.Displayed, 1);
        game.Drop();
        game.Choose("Fetch from the wing");
        Assert.Equal((installed ? 1 : 0, installed ? 1 : 0), (game.Player.Count(game.Displayed), game.Workshop.Count(game.Displayed)));
        game.Choose("Place all my books");
        Assert.Equal(installed ? 0 : 2, game.Spare.Count(game.Displayed));
    }

    /// <summary>He closes the game in the middle, or loads a save made there: what has not gone is in his bag, and the next time takes it.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_gift_that_is_cut_leaves_the_rest_with_him(int seed)
    {
        var random = new Random(seed);
        var game = new Shelves(late: seed % 2 == 0);
        foreach (var item in game.Everything.OrderBy(_ => random.Next()).Take(70)) game.Player.Add(item, random.Next(1, 4));
        game.Open(); // the chests have counted: what comes next is the sorting
        var all = game.Total();
        int at = game.Calls + random.Next(20, 160);
        if (seed % 4 < 2) game.CutAt = at;
        else game.LoadAt = at;
        try { game.Choose("Place all my books"); }
        catch (Shelves.Cut) { }
        bool closed = game.CutAt != null;
        game.CutAt = null;
        game.IsWhole(all, settled: false);
        if (closed) game.Load();
        else Assert.Equal("The sorting was cut short: the other books are still with me.", game.Said[^1]);
        game.IsWhole(all);
        Assert.Equal(game.Shows.Count(s => s == "Play"), game.Shows.Count(s => s == "End"));
        game.Choose("Place all my books");
        game.IsWhole(all);
        Assert.All(game.Player.Items.Keys, i => Assert.True(!i.IsBook || i.InMuseum || i == game.Tome));
    }

    /// <summary>The register does not answer a second time while it is at work; the library itself refuses whoever would come another way.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void Two_at_once_take_nothing_twice(int seed)
    {
        var random = new Random(seed);
        var game = new Shelves();
        foreach (var item in game.Everything.OrderBy(_ => random.Next()).Take(70)) game.Player.Add(item, random.Next(1, 4));
        game.Open();
        var (all, answered) = (game.Total(), new List<object>());
        game.Meanwhile = (game.Calls + random.Next(20, 160), () => answered.Add(game.Library.Call("TakeAllFrom", game.Player)));
        game.Choose("Place all my books");
        Assert.Equal([false], answered);
        game.IsWhole(all);
        Assert.StartsWith("Books and papers put away", game.Said[^1]);
        Assert.Equal(["Play", "End"], game.Shows);
    }

    /// <summary>The script of a save of 0.2.0 has none of the new variables, and its register no property for the second menu.</summary>
    [Fact]
    public void A_register_of_an_earlier_version_does_it_all()
    {
        var game = new Shelves();
        foreach (var title in game.Titles.Take(10)) game.Return.Add(title.Records[0], 1);
        game.Drop();
        game.ComeFromAnEarlierVersion();
        game.ForgetTheCount();
        foreach (var item in new[] { game.Displayed, game.Unknown, game.Titles[20].Records[0] }) game.Player.Add(item, 2);
        var all = game.Total();
        game.Choose("Place all my books");
        game.IsWhole(all);
        Assert.Equal((2, 2, 1), (game.Player.Count(game.Displayed), game.Spare.Count(game.Unknown), game.Spare.Count(game.Titles[20].Records[0])));
        game.Open("Count the titles");
        Assert.StartsWith("TomesPage", game.Said[^1]);
        Assert.Equal(["Menu", "BooksPage", "TomesPage", "StoredMessage", "BroughtMessage", "NothingMessage", "BusyMessage", "ReturnedMessage", "Workshop", "WorkshopTomes"],
            new CastleAudit.ScriptSources(Repository.Scripts).PropertiesOf("BSC_LibraryRegister").Keys.ToHashSet());
    }

    /// <summary>Back shows the first row again, and nothing else happens.</summary>
    [Fact]
    public void The_second_menu_leads_back()
    {
        var game = new Shelves();
        game.Player.Add(game.Titles[0].Records[0], 1);
        game.Open("Back");
        Assert.Equal(["Menu 0 59", "More", "Menu 0 59"], game.Said);
        Assert.Equal(1, game.Player.Count(game.Titles[0].Records[0]));
    }

    [Fact]
    public void Both_menus_open_at_once()
    {
        var game = new Shelves(titles: 618, papers: 380) { QuestRuns = false };
        foreach (var title in game.Titles) game.Return.Add(title.Records[0], 1);
        game.WalkIn();
        game.Return.Script.Call("OnCellAttach");
        for (int i = 0; i < 300; i++) game.Player.Add(new($"Junk {i}", 90000 + i, IsBook: false), 1);
        Assert.InRange(game.Open().Frames, 1, 10);
        Assert.InRange(game.Open("Back").Frames, 2, 14); // three menus
    }

    /// <summary>A bag of three hundred things. The junk costs no question to the game, and a book five at most: is it a favorite, worn, how many, one to the shelf, the rest to the spare books.</summary>
    [Theory, InlineData(0, 300, 2), InlineData(60, 240, 8), InlineData(300, 0, 35)]
    public void A_full_bag_does_not_take_for_ever(int books, int junk, int seconds)
    {
        // Each shelf shows its book on the thread of its chest: he does not wait for that.
        var game = new Shelves(titles: 618, papers: 380, late: true) { QuestRuns = false };
        game.WalkIn();
        game.Return.Script.Call("OnCellAttach");
        foreach (var title in game.Titles.Take(books)) game.Player.Add(title.Records[0], 3);
        for (int i = 0; i < junk; i++) game.Player.Add(new($"Junk {i}", 90000 + i, IsBook: false), 1);
        var all = game.Total();
        var time = game.Open("Place all my books");
        game.IsWhole(all);
        Assert.Equal((books, 2 * books), (game.Shelved, (int)game.Library["Spared"]));
        Assert.True(time.Frames <= seconds * ScriptTime.FramesPerSecond, $"{time.Frames} frames");
    }

    /// <summary>Once for each work that moves something, and never left running.</summary>
    [Fact]
    public void The_show_goes_with_the_sorting()
    {
        var game = new Shelves();
        game.Open();
        game.Choose("Only the missing ones");
        game.Choose("Fetch from the wing");
        Assert.Empty(game.Show);
        game.Return.Add(game.Titles[0].Records[0], 2);
        game.Drop();
        Assert.Equal(["Play", "End"], game.Shows);
        game.Player.Add(game.Titles[3].Records[0], 2);
        game.Choose("Only the missing ones");
        game.Choose("Place all my books");
        game.Workshop.Add(game.Unknown, 1);
        game.Choose("Fetch from the wing");
        Assert.Equal(Enumerable.Repeat(new[] { "Play", "End" }, 4).SelectMany(s => s), game.Shows);
    }

    /// <summary>The show stops by itself after eleven seconds: a long sorting asks for it again well before that.</summary>
    [Fact]
    public void The_show_lasts_as_long_as_the_sorting()
    {
        var game = new Shelves(titles: 280) { QuestRuns = false };
        foreach (var title in game.Titles.Take(200)) game.Player.Add(title.Records[0], 1);
        game.Open();
        game.Choose("Place all my books");
        Assert.InRange(game.Show.Count(s => s == "Play"), 5, 20);
        Assert.Equal(["Play", "End"], game.Shows);
    }

    [Fact]
    public void The_books_of_the_crafting_wing_come_and_nothing_else()
    {
        var game = new Shelves();
        foreach (var item in new[] { game.Titles[0].Records[0], game.Museum, game.Unknown, game.Sword }) game.Workshop.Add(item, 2);
        game.Recipes.Add(game.Papers[1], 2);
        var all = game.Total();
        game.Choose("Fetch from the wing");
        game.IsWhole(all);
        Assert.Equal([game.Museum, game.Sword], game.Workshop.Items.Keys.OrderBy(i => i.Order));
        Assert.Empty(game.Player.Items);
        Assert.Equal((1, 2, 1), (game.Spare.Count(game.Titles[0].Records[0]), game.Spare.Count(game.Unknown), game.Spare.Count(game.Papers[1])));
    }

    /// <summary>The player likes his bookcases of tomes as they are: one of each missing title leaves them, whichever of them holds it.</summary>
    [Fact]
    public void The_bookcases_of_the_crafting_wing_keep_what_the_library_has()
    {
        var game = new Shelves();
        var (there, missing, both) = (game.Titles[20].Records[0], game.Titles[21].Records[0], game.Titles[23].Records[0]);
        game.Return.Add(there, 1);
        game.Drop();
        game.Tomes[0].Add(there, 2);
        game.Tomes[0].Add(missing, 3);
        game.Tomes[0].Add(game.Unknown, 1);
        foreach (var bin in game.Tomes) bin.Add(both, 1);
        var all = game.Total();
        game.Choose("Fetch from the wing");
        game.IsWhole(all);
        Assert.Equal((2, 2, 1), (game.Tomes[0].Count(there), game.Tomes[0].Count(missing), game.Tomes[0].Count(game.Unknown)));
        Assert.Equal(1, game.Tomes.Sum(b => b.Count(both)));
        Assert.Empty(game.Spare.Items);
        Assert.Equal("Brought 2 0 0", game.Said[^1]);
    }

    /// <summary>A line of a quest is only said to who carries it, and nothing marks it: Papyrus Extender does not tell.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void What_a_quest_looks_for_stays_with_the_player(bool extender)
    {
        var game = new Shelves { Extender = extender };
        game.Player.Add(game.Counted, 1);
        game.Choose("Only the missing ones");
        Assert.Equal(("Stored 0 0 1", 1), (game.Said[^1], game.Player.Count(game.Counted)));
        game.Place(game.Counted.Title);
        Assert.Equal("Needed", game.Said[^1]);
        game.Player.Clear();
        game.Return.Add(game.Counted, 1);
        game.Drop();
        Assert.Equal(1, game.Player.Count(game.Counted));
        game.QuestRuns = false;
        game.Choose("Only the missing ones");
        Assert.True(game.Counted.Title.On);
    }

    [Fact]
    public void Everything_on_the_shelves_comes_back()
    {
        var game = new Shelves { QuestRuns = false };
        foreach (var title in game.Titles) game.Return.Add(title.Records[^1], 1);
        game.Drop();
        Assert.Equal(game.Titles.Count - 1, game.Library.Call("CountHeld")); // one does not count
        var all = game.Total();
        game.Choose("Take all back");
        game.IsWhole(all);
        Assert.Equal(game.Titles.Select(t => t.Records[^1]).ToHashSet(), game.Player.Items.Keys.ToHashSet());
        Assert.Equal(0, game.Library.Call("CountHeld"));
    }

    [Fact]
    public void The_missing_books_show_when_asked_and_count_for_nothing()
    {
        var game = new Shelves();
        game.Return.Add(game.Titles[0].Records[0], 1);
        game.Drop();
        game.Choose("Show or hide the missing");
        Assert.All(game.Titles, t => Assert.True(t.On));
        Assert.Equal(1, game.Library.Call("CountHeld"));
        game.Choose("Show or hide the missing");
        Assert.Equal([game.Titles[0]], game.Titles.Where(t => t.On));
    }

    [Fact]
    public void The_preview_of_the_menu_fills_the_shelves_and_gives_nothing()
    {
        var game = new Shelves();
        game.Library.Call("Ask", true);
        game.Library.Call("OnUpdate");
        Assert.All(game.Titles, t => Assert.True(t.On));
        Assert.Empty(game.Total());
        game.Library.Call("Ask", false);
        game.Library.Call("OnUpdate");
        Assert.DoesNotContain(game.Titles, t => t.On);
    }

    [Fact]
    public void The_register_tells_each_section()
    {
        var game = new Shelves { QuestRuns = false };
        foreach (var title in game.Titles) game.Return.Add(title.Records[0], 1);
        game.Return.Add(game.Papers[0], 1);
        game.Drop();
        game.Choose("Count the titles");
        var told = game.Said[^2..].SelectMany(s => s.Split(' ')[1..].Select(int.Parse)).ToList();
        Assert.Equal(game.Sections.Select(s => s.Count(t => t.Counts)).Append(1), told); // the paper last
    }

    [Theory, InlineData(true), InlineData(false)]
    public void A_place_takes_the_book_that_the_player_carries(bool extender)
    {
        var game = new Shelves { Extender = extender };
        var title = game.Titles.First(t => t.Records.Length > 1);
        game.Place(title);
        Assert.Equal("NotCarried", game.Said[^1]);
        game.Player.Add(title.Records[1], 1);
        game.Favorites.Add(title.Records[1]); // asked for by hand
        game.Place(title);
        Assert.True(title.On);
        Assert.Equal(1, game.VaultOf(title).Count(title.Records[1]));

        game.Player.Add(game.Needed, 1);
        game.Place(game.Needed.Title);
        Assert.Equal("Needed", game.Said[^1]);
        Assert.Equal(1, game.Player.Count(game.Needed));
    }

    /// <summary>The return hands it back, whatever put it there.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void What_a_quest_still_needs_never_goes_on_a_shelf(bool extender)
    {
        var game = new Shelves { Extender = extender };
        game.Return.Add(game.Needed, 1);
        game.Drop();
        Assert.Equal(1, game.Player.Count(game.Needed));
        game.QuestRuns = false;
        game.Player.Clear();
        game.Return.Add(game.Needed, 1);
        game.Drop();
        Assert.True(game.Needed.Title.On);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void A_book_is_read_from_a_copy_and_taken_for_real(bool takes)
    {
        var game = new Shelves { TakesWhatHeReads = takes };
        var title = game.Titles.First(t => t.Records.Length > 1);
        game.Return.Add(title.Records[1], 1);
        game.Drop();
        game.Player.Add(title.Records[1], 1); // the one that a quest holds, it may be: nobody touches it
        var all = game.Total();
        game.Activate(title, tome: false);
        game.IsWhole(all);
        Assert.Equal([title.Records[1]], game.Opened);
        Assert.Equal(takes ? 2 : 1, game.Player.Count(title.Records[1]));
        Assert.False(game.HasLostFromHisBag);
        Assert.Equal(!takes, title.On);
        Assert.Equal(takes ? 0 : 1, game.CopiesGone);
    }

    [Theory, InlineData(0), InlineData(1)]
    public void A_spell_tome_is_never_opened(int answer)
    {
        var game = new Shelves { Answer = answer };
        var title = game.Titles[0];
        game.Return.Add(title.Records[0], 1);
        game.Drop();
        game.Activate(title, tome: true);
        Assert.Empty(game.Opened);
        Assert.Equal(1 - answer, game.Player.Count(title.Records[0]));
    }

    [Fact]
    public void A_book_that_only_the_preview_shows_gives_nothing()
    {
        var game = new Shelves();
        game.Activate(game.Titles[0], tome: false);
        Assert.Equal("NotOwned", game.Said[^1]);
        Assert.Empty(game.Opened);
    }

    /// <summary>A small library: seven chests, thirteen sections, titles of one to three records, two cabinets, and what does not belong there.</summary>
    sealed class Shelves : Papyrus.IHost
    {
        /// <summary>The game is closed here.</summary>
        public sealed class Cut : Exception;

        public sealed record Item(string Name, int Order, bool IsBook = true, bool InMuseum = false)
        {
            public Title Title { get; set; }
            public bool Equals(Item other) => ReferenceEquals(this, other);
            public override int GetHashCode() => Order;
        }

        /// <summary>The book on its shelf.</summary>
        public sealed class Title(int number, Item[] records, bool counts)
        {
            public int Number { get; } = number;
            public Item[] Records { get; } = records;
            public bool Counts { get; } = counts;
            public bool On { get; set; }
        }

        public sealed class Chest(string name)
        {
            public string Name { get; } = name;
            public Dictionary<Item, int> Items { get; } = [];
            public Papyrus.Instance Script { get; set; }
            public int Count(Item item) => Items.GetValueOrDefault(item);
            public void Add(Item item, int count) => Items[item] = Count(item) + count;
            public void Clear() => Items.Clear();
        }

        sealed record List(params object[] Items);
        sealed record Text(string Name);
        sealed record Copy(Item Item);
        sealed class Quest;
        sealed class Setting { public int Value { get; set; } }

        const int Vaults = 7, FirstPage = 8, SecondPage = 5;

        readonly Dictionary<string, Papyrus.Instance> libraries = [];
        readonly List<Chest> vaults = [], cabinets = [];
        readonly Dictionary<Papyrus.Instance, Chest> scripted = [];
        readonly List vaultList, routes, guards, counted;
        readonly Setting preview = new();
        readonly Quest quest = new();
        readonly Papyrus.Instance works;
        readonly Queue<Action> events = [];
        readonly bool late;
        readonly Papyrus.Instance patch;
        readonly Text more = new("More");
        readonly Queue<string> presses = [];
        int inEvent;

        /// <param name="late">The events of the chests come after the whole sorting, not at once.</param>
        public Shelves(int titles = 60, int papers = 12, bool late = false)
        {
            this.late = late;
            int order = 0;
            Museum = new("Unique book", order++, InMuseum: true);
            Titles = Enumerable.Range(0, titles).Select(i =>
            {
                var title = new Title(i, Enumerable.Range(0, titles < 100 && i % 5 == 2 ? 3 : 1).Select(v => new Item($"Book {i}.{v}", 100 + 10 * (titles - i) + v)).ToArray(), i != 1);
                foreach (var record in title.Records) record.Title = title;
                return title;
            }).ToList();
            Papers = Enumerable.Range(0, papers).Select(i => new Item($"Paper {i}", 10000 + i)).ToList();
            Unknown = new("Book of another mod", 20000);
            Sword = new("Sword", 20001, IsBook: false);
            Needed = Titles[5].Records[0];
            Displayed = new("Book of a collection", 20020, InMuseum: true);
            Tome = new("Spell tome of another mod", 20021);
            Everything = [.. Titles.SelectMany(t => t.Records), .. Papers, Museum, Displayed, Unknown, Tome, Sword, .. Enumerable.Range(0, 5).Select(i => new Item($"Thing {i}", 20002 + i, IsBook: false)), .. Enumerable.Range(0, 5).Select(i => new Item($"Strange book {i}", 20010 + i))];
            Counted = Titles[6].Records[0];
            Everything.Remove(Needed);
            Everything.Remove(Counted);

            // As in the catalogue: the sections follow one another, and so do the chests.
            Sections = Enumerable.Range(0, FirstPage + SecondPage).Select(s => Titles.Where(t => t.Number * (FirstPage + SecondPage) / titles == s).ToList()).ToList();
            var ofVault = Enumerable.Range(0, Vaults).Select(v => Sections.Where((_, s) => s * Vaults / Sections.Count == v).ToList()).ToList();
            foreach (var parts in ofVault)
            {
                var chest = new Chest("Vault " + vaults.Count) { Script = new([Source("BSC_LibraryChest"), Source("BSC_LibraryVault")], this) };
                scripted[chest.Script] = chest;
                chest.Script["Titles"] = new List([.. parts.SelectMany(p => p).SelectMany(t => t.Records.Prepend<object>(t))]);
                chest.Script["Firsts"] = new List([.. parts.Select(p => p[0])]);
                chest.Script["Uncounted"] = new List([.. parts.SelectMany(p => p).Where(t => !t.Counts)]);
                vaults.Add(chest);
            }
            cabinets.AddRange([new("Letters"), new("Maps")]);
            vaultList = new([.. vaults.Select(v => v.Script)]);
            routes = new([Museum, .. vaults.Zip(ofVault).SelectMany(v => v.Second.SelectMany(p => p).SelectMany(t => t.Records).Prepend<object>(v.First.Script)),
                .. cabinets.SelectMany((c, i) => Papers.Where((_, p) => p % cabinets.Count == i).Prepend<object>(c))]);
            guards = new(new List(quest), Needed);
            counted = new(new List(quest), Counted);

            patch = new("FormList Property Items Auto", this) { ["Items"] = new List(Displayed, Sword) };
            Library = new(Source("BSC_Library"), this);
            works = new("Int Property Session Auto", this);
            Return.Script = new([Source("BSC_LibraryChest"), Source("BSC_LibraryDrop")], this);
            Return.Script["SortedMessage"] = new Text("Sorted");
            scripted[Return.Script] = Return;
            Register = new(Source("BSC_LibraryRegister"), this);
            Register["Workshop"] = new List(Workshop, Recipes);
            Register["WorkshopTomes"] = new List([.. Tomes]);
            Register["Menu"] = new Text("Menu");
            foreach (string message in new[] { "Stored", "Brought", "Nothing", "Busy", "Returned" }) Register[message + "Message"] = new Text(message);
            foreach (string page in new[] { "BooksPage", "TomesPage" }) Register[page] = new Text(page);
        }

        /// The machine knows no states: only the one that a script starts in answers. The others are there to ignore a second click.
        static string Source(string script) => Regex.Replace(File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n"), @"^State \w+\n.*?^EndState$", "", RegexOptions.Multiline | RegexOptions.Singleline);

        public List<Title> Titles { get; }
        public List<List<Title>> Sections { get; }
        public List<Item> Papers { get; }
        public List<Item> Everything { get; }
        public Item Museum { get; }
        /// <summary>The Collection Hall shows it, by the patch of another mod.</summary>
        public Item Displayed { get; }
        public Item Unknown { get; }
        /// <summary>What the sign of the castle gives to who buys it.</summary>
        public Item Deed { get; } = new("Castle Deed", 20022);
        /// <summary>Unknown to the library too, and it teaches a spell.</summary>
        public Item Tome { get; }
        /// <summary>A spell tome that has its place on a shelf.</summary>
        public Item Lesson => Titles[10].Records[0];
        public Item Sword { get; }

        /// <summary>A quest marks it, and runs.</summary>
        public Item Needed { get; }
        /// <summary>The same quest looks for it, and marks nothing.</summary>
        public Item Counted { get; }
        public bool QuestRuns { get; set; } = true;
        public bool Extender { get; set; } = true;
        public bool HasPatch { get; set; } = true;
        /// <summary>The player has learned the spell of <see cref="Tome"/>.</summary>
        public bool KnowsTheSpell { get; set; }
        public Chest Player { get; } = new("Player");
        public Chest Return { get; } = new("Return");
        public Chest Spare { get; } = new("Spare");
        public Chest Workshop { get; } = new("Workshop");
        public Chest Recipes { get; } = new("Recipes");
        public Chest[] Tomes { get; } = [new("Alteration"), new("Other tomes")];
        public Papyrus.Instance Library { get; }
        Papyrus.Instance Register { get; }
        public HashSet<Item> Favorites { get; } = [];
        public HashSet<Item> Worn { get; } = [];
        public List<string> Said { get; } = [];
        public List<Item> Opened { get; } = [];
        public int CopiesGone { get; private set; }
        public bool TakesWhatHeReads { get; set; }
        public int Answer { get; set; }
        public int Calls { get; set; }
        public int CallsOfEvents { get; private set; }
        public int? CutAt { get; set; }
        public int? LoadAt { get; set; }
        public (int Call, IReadOnlyList<Item> Items)? ArrivesAt { get; set; }
        /// <summary>Someone else does something in the middle of the work.</summary>
        public (int Call, Action Does)? Meanwhile { get; set; }
        /// <summary>What the show of the sorting was told, in order.</summary>
        public List<string> Show { get; } = [];
        /// <summary>The same, a show that is asked for again as it goes being one.</summary>
        public IEnumerable<string> Shows => Show.Where((s, i) => i == 0 || s != Show[i - 1]);
        /// <summary>Half seconds that the player still spends in the container, and what he does meanwhile.</summary>
        public int OpenFor { get; set; }
        public Action WhileOpen { get; set; }
        public bool LoadsWithTheSign { get; set; }
        public bool HasLostFromHisBag { get; private set; }
        public int Shelved => (int)Library["Shelved"];

        public Chest VaultOf(Title title) => vaults.Single(v => ((List)v.Script["Titles"]).Items.Contains(title));

        IEnumerable<Chest> Chests => [Player, Return, Spare, Workshop, Recipes, .. Tomes, .. vaults, .. cabinets];

        public Dictionary<Item, int> Total() => Chests.SelectMany(c => c.Items).GroupBy(i => i.Key).ToDictionary(g => g.Key, g => g.Sum(i => i.Value));

        /// <summary>Nothing is lost nor made, no place holds a book twice, and the shelves show what the chests hold.</summary>
        public void IsWhole(Dictionary<Item, int> before, bool settled = true)
        {
            Assert.Equal(before.OrderBy(b => b.Key.Order), Total().OrderBy(b => b.Key.Order));
            foreach (var title in Titles)
            {
                int copies = title.Records.Sum(VaultOf(title).Count);
                Assert.InRange(copies, 0, 1);
                if (settled) Assert.True(title.On == copies > 0, $"book {title.Number} {(title.On ? "shows without being there" : "is there and does not show")}");
            }
            if (settled) Assert.Equal(Titles.Count(t => t.Counts && t.Records.Any(r => VaultOf(t).Count(r) > 0)), Library.Call("CountHeld"));
            foreach (var cabinet in cabinets) Assert.All(cabinet.Items, i => Assert.Equal(1, i.Value));
            Assert.All(vaults.Concat(cabinets).Append(Spare), c => Assert.DoesNotContain(c.Items.Keys, i => !i.IsBook || i.InMuseum));
        }

        public void Drop()
        {
            Return.Script.Call("OnActivate", Player);
            Deliver();
        }

        /// <summary>The player activates the register and presses these buttons, one after the other, then leaves. They are named as the records name them: a script that
        /// takes one for another does something else than what is written on it.</summary>
        /// <returns>What he has waited for.</returns>
        public ScriptTime Open(params string[] buttons)
        {
            var time = Time = new();
            Press(buttons);
            Time = null;
            Deliver();
            return time;
        }

        void Press(params string[] buttons)
        {
            foreach (string button in buttons)
            {
                if (!BookWriter.MenuButtons.Contains(button)) presses.Enqueue(BookWriter.MenuButtons[3]);
                presses.Enqueue(button);
            }
            Register.Call("OnActivate", Player);
            Assert.Empty(presses);
        }

        /// <summary>The row that shows, and the button that he presses there.</summary>
        int Pressed(string[] row)
        {
            int button = Array.IndexOf(row, presses.TryDequeue(out string next) ? next : "Leave");
            Assert.True(button >= 0, $"{next} is not in the row {string.Join(" | ", row)}");
            return button;
        }

        /// <summary>As the script finds its variables in a save of 0.2.0, whose shelves were counted.</summary>
        public void ComeFromAnEarlierVersion()
        {
            (Library["Collected"], Library["CollectedSession"], Library["ShowMoves"]) = (null, 0, 0);
            foreach (string left in new[] { "LeftAsFavorites", "LeftForDisplay", "LeftToRead", "LeftUnknown" }) Library[left] = 0;
        }

        /// <summary>As the script finds its variables in a save made before they existed.</summary>
        public void ForgetTheCount()
        {
            foreach (var vault in vaults) (vault.Script["HeldCount"], vault.Script["TotalCount"], vault.Script["HeldIn"], vault.Script["TotalIn"]) = (0, 0, null, null);
        }

        ScriptTime Time { get; set; }

        public void Spend(int instructions) => Time?.Ran(instructions);

        public void Choose(string button)
        {
            Press(button);
            Deliver();
        }

        /// <summary>Copies of books that the last sorting left with the player.</summary>
        public int Left => new[] { "LeftForQuests", "LeftAsFavorites", "LeftForDisplay", "LeftToRead", "LeftUnknown" }.Sum(l => (int)Library[l]);

        public void Place(Title title)
        {
            var place = new Papyrus.Instance(Source("BSC_LibraryPlace"), this);
            place["Vault"] = VaultOf(title).Script;
            place["Shelved"] = title;
            place["NotCarriedMessage"] = new Text("NotCarried");
            place["NeededMessage"] = new Text("Needed");
            place.Call("OnActivate", Player);
            Deliver();
        }

        public void Activate(Title title, bool tome)
        {
            var book = new Papyrus.Instance(Source("BSC_LibraryBook").Replace("RecordOf(Self)", "RecordOf(Shelf)").Replace("Bool Property IsTome Auto", "Bool Property IsTome Auto\nObjectReference Shelf"), this);
            book["Shelf"] = title;
            book["Vault"] = VaultOf(title).Script;
            book["IsTome"] = tome;
            book["TomeMenu"] = new Text("Tome");
            book["NotOwnedMessage"] = new Text("NotOwned");
            book.Call("OnActivate", Player);
            Deliver();
        }

        /// <summary>What BSC_WorksLoader does once a save is loaded, and the updates that it asks for.</summary>
        public void Load()
        {
            LoadAt = null;
            works["Session"] = (int)works["Session"] + 1;
            Library.Call("Loaded");
            Return.Script.Call("OnUpdate");
            WalkIn(); // the player saved in the library
        }

        public void WalkIn()
        {
            foreach (var vault in vaults) vault.Script.Call("OnLoad");
            Deliver();
        }

        void Deliver()
        {
            while (events.TryDequeue(out var next)) Run(next);
        }

        void Run(Action happens)
        {
            int before = Calls;
            inEvent++;
            happens();
            inEvent--;
            if (inEvent == 0) CallsOfEvents += Calls - before;
        }

        Chest Of(object holder) => holder as Chest ?? scripted[(Papyrus.Instance)holder];

        void Move(Item item, int count, Chest from, Chest to)
        {
            count = Math.Min(count, from.Count(item));
            if (count == 0) return;
            if ((from.Items[item] -= count) == 0) from.Items.Remove(item);
            to.Add(item, count);
            Happens(to, "OnItemAdded");
            Happens(from, "OnItemRemoved");

            void Happens(Chest chest, string name)
            {
                if (!vaults.Contains(chest)) return;
                var there = vaults.IndexOf(chest);
                Action happens = () => vaults[there].Script.Call(name, item, count, null, null);
                if (late) events.Enqueue(happens);
                else Run(happens);
            }
        }

        public object Cast(object value, string type) => type.ToLowerInvariant() switch
        {
            "book" => value is Item { IsBook: true } ? value : null,
            "objectreference" => value is Item or List ? null : value,
            "formlist" => value as List,
            "quest" => value as Quest,
            "message" => value as Text,
            "bsc_collectionvault" => value == patch ? value : null,
            "globalvariable" => value as Setting,
            "bsc_library" => value == Library ? value : null,
            "bsc_libraryvault" => value is Papyrus.Instance script && scripted.TryGetValue(script, out var chest) && vaults.Contains(chest) ? value : null,
            "bsc_librarydrop" => value == Return.Script ? value : null,
            _ => throw new NotSupportedException($"as {type}"),
        };

        public object Call(object target, string function, object[] arguments)
        {
            if (target is Papyrus.Library library && library.Name.StartsWith("BSC_") && library.Name is not ("BSC_Works" or "BSC_Progress" or "BSC_Hall" or "BSC_SortShow"))
            {
                if (!libraries.TryGetValue(library.Name, out var script)) libraries[library.Name] = script = new(Source(library.Name), this);
                return script.Call(function, arguments);
            }
            Calls++;
            Time?.Asked(function);
            if (CutAt == Calls) throw new Cut();
            if (LoadAt == Calls) Load();
            if (ArrivesAt is { } arrival && arrival.Call == Calls)
            {
                foreach (var item in arrival.Items) Return.Add(item, 1);
                ArrivesAt = null;
            }
            if (Meanwhile is { } other && other.Call == Calls)
            {
                Meanwhile = null;
                other.Does();
            }
            switch (target, function)
            {
                case (Papyrus.Library { Name: "BSC_SortShow" }, "BookReturn"): return 0x0F0341;
                case (Papyrus.Library { Name: "BSC_SortShow" }, "Play" or "End"):
                    Assert.Equal(0x0F0341, arguments[0]);
                    Show.Add(function);
                    return null;
                case (Papyrus.Library { Name: "Debug" }, "MessageBox" or "Notification"): Said.Add((string)arguments[0]); return null;
                case (Papyrus.Library { Name: "Game" }, "IsPluginInstalled"): return HasPatch && (string)arguments[0] == "BetterSkystoneCastle-LovecraftBooks.esp";
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile") when (string)arguments[1] == "SkystoneCastle.esp":
                    Assert.Equal(0x7992BB, arguments[0]);
                    return Deed;
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile") when (string)arguments[1] != "BetterSkystoneCastle.esp":
                    Assert.True(HasPatch, "a record of a plugin that is not there writes to the log of the game");
                    return patch;
                case (Item item, "GetSpell"): return item == Tome || item == Lesson ? "a spell" : null;
                case (Chest, "HasSpell"): return KnowsTheSpell;
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
                case (Papyrus.Library { Name: "Game" }, "IsObjectFavorited"): return Favorites.Contains(arguments[0]);
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"):
                    return (int)arguments[0] switch
                    {
                        0x0F0070 => Library, 0x0F0071 => vaultList, 0x0F0072 => preview, 0x0F0073 => routes, 0x0F0074 => Spare, 0x0F0075 => guards, 0x0F0077 => counted, 0x0F0076 => Return.Script,
                        (int)BookWriter.MoreId => more,
                        0x0F0053 => new List(), var id => throw new NotSupportedException($"{id:X6}"),
                    };
                case (Papyrus.Library { Name: "SKSE" }, "GetPluginVersion"): return Extender ? 6 : -1;
                case (Papyrus.Library { Name: "PO3_SKSEFunctions" }, "GetQuestItems"): return QuestRuns && Of(arguments[0]).Count(Needed) > 0 ? new object[] { Needed } : [];
                case (Papyrus.Library { Name: "BSC_Works" }, "Get"): return works;
                case (Papyrus.Library { Name: "BSC_Progress" }, "Get"): return LoadsWithTheSign ? "the sign" : null;
                case ("the sign", "Begin" or "Step"): return null;
                case ("the sign", "Finish"):
                    LoadsWithTheSign = false;
                    Load();
                    return null;
                case (Papyrus.Library { Name: "BSC_Hall" }, "PluginName"): return "BetterSkystoneCastle.esp";
                case (Papyrus.Library { Name: "Utility" }, "Wait"):
                    if (OpenFor == 0) return null;
                    WhileOpen();
                    OpenFor--;
                    return null;
                case (Papyrus.Library { Name: "UI" }, "IsMenuOpen"): return OpenFor > 0 && (string)arguments[0] == "ContainerMenu";
                case (Papyrus.Library { Name: "Utility" }, _) when Regex.IsMatch(function, "^Create(Bool|Int|Form)Array$"):
                    return Enumerable.Repeat(arguments.Length > 1 ? arguments[1] : function switch { "CreateBoolArray" => false, "CreateIntArray" => 0, _ => null }, (int)arguments[0]).ToArray();
                case (List list, "GetSize"): return list.Items.Length;
                case (List list, "GetAt"): return list.Items.ElementAtOrDefault((int)arguments[0]);
                case (List list, "Find"): return Array.IndexOf(list.Items, arguments[0]);
                case (List list, "ToArray"): return list.Items.ToArray();
                case (Quest, "IsRunning"): return QuestRuns;
                case (Quest, "IsCompleted"): return false;
                case (Setting setting, "GetValueInt"): return setting.Value;
                case (Setting setting, "SetValueInt"): setting.Value = (int)arguments[0]; return null;
                case (Text text, "Show"):
                    Said.Add(string.Join(" ", arguments.Prepend(text.Name)));
                    return text == more ? Pressed(BookWriter.MoreButtons) : text.Name == "Menu" ? Pressed(BookWriter.MenuButtons) : Answer;
                case (Title title, "EnableNoWait" or "DisableNoWait"): title.On = function[0] == 'E'; return null;
                case (Copy copy, "Activate"):
                    Opened.Add(copy.Item);
                    if (TakesWhatHeReads) Player.Add(copy.Item, 1);
                    return null;
                case (Copy, "Delete"): CopiesGone++; return null;
                case (Copy, "DisableNoWait"): return null;
                case (Papyrus.Instance, "PlaceAtMe"): return new Copy((Item)arguments[0]);
                case (Papyrus.Instance, "GetLinkedRef"): return null;
                case (Papyrus.Instance chest, "RegisterForSingleUpdate") when scripted.TryGetValue(chest, out var asked) && vaults.Contains(asked):
                    events.Enqueue(() => chest.Call("OnUpdate"));
                    return null;
                case (Papyrus.Instance, "BlockActivation" or "GoToState" or "RegisterForSingleUpdate"): return null;
                case (Papyrus.Instance, "IsRunning" or "Is3DLoaded"): return true;
                case (_, "IsEquipped"): return Worn.Contains(arguments[0]);
                case (_, "GetNumItems"): return Of(target).Items.Count;
                case (_, "GetContainerForms"): return Of(target).Items.Keys.ToArray<object>();
                case (_, "GetItemCount"): return Of(target).Count((Item)arguments[0]);
                case (_, "RemoveItem"):
                    // Nobody receives it.
                    HasLostFromHisBag |= arguments.Length < 4 && Of(target) == Player;
                    Move((Item)arguments[0], (int)arguments[1], Of(target), arguments.Length < 4 ? new("Nowhere") : Of(arguments[3]));
                    return null;
                case (_, "RemoveAllItems"):
                    foreach (var (item, count) in Of(target).Items.ToList()) Move(item, count, Of(target), Of(arguments[0]));
                    return null;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
