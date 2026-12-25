namespace CastleTests;

/// <summary>What the register of the library beside the Dining Hall does with the books, on the text of its scripts: whatever the player does meanwhile and wherever a script is cut short, no book
/// is lost, and each shelf ends with what it shows.</summary>
public class StudyShelfScriptTests
{
    const string Fill = "Fill the shelves", Empty = "Send them all back";

    public static IEnumerable<object[]> Seeds => Enumerable.Range(1, 30).SelectMany(s => new[] { false, true }.Select(p => new object[] { s, p }));

    /// <summary>What goes wrong only when he does the wrong thing within a few frames does not show in thirty runs.</summary>
    public static IEnumerable<object[]> ManySeeds => Enumerable.Range(1, 150).SelectMany(s => new[] { false, true }.Select(p => new object[] { s, p }));

    static void Stock(StudyShelves game, Random random, int kinds, int most = 4)
    {
        foreach (var item in game.Known.Where(k => k != game.Needed && k != game.Deed).OrderBy(_ => random.Next()).Take(kinds)) game.Spare.Add(item, random.Next(1, most + 1));
    }

    static void IsWhole(StudyShelves game, Dictionary<StudyShelves.Item, int> before)
    {
        Same(before, game.Total());
        Assert.Empty(game.Problems());
    }

    static void Same(Dictionary<StudyShelves.Item, int> one, Dictionary<StudyShelves.Item, int> other) =>
        Assert.Equal(one.OrderBy(i => i.Key.Name).Select(i => (i.Key.Name, i.Value)), other.OrderBy(i => i.Key.Name).Select(i => (i.Key.Name, i.Value)));

    [Theory, MemberData(nameof(Seeds))]
    public void Fill_then_send_back_gives_every_book_back(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 20);
        Stock(game, random, random.Next(1, 200));
        var spare = new Dictionary<StudyShelves.Item, int>(game.Spare.Items);
        int books = spare.Values.Sum();
        game.Do(Fill);
        IsWhole(game, spare);
        Assert.Equal(Math.Min(books, 220), game.OnShelves);
        Assert.Equal(books >= 220 ? books == 220 && game.Said[^1].StartsWith("NoMore") ? "NoMoreMessage 220" : "FullMessage 220" : $"NoMoreMessage {books}", game.Said[^1]);
        game.Do(Empty);
        Same(spare, game.Spare.Items);
        Assert.Equal(0, game.OnShelves);
        Assert.Equal($"BackMessage {Math.Min(books, 220)}", game.Said[^1]);
        Assert.Empty(game.Problems());
        Assert.Empty(game.Player.Items);
    }

    /// <summary>One copy of each title before the second ones.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void Each_title_goes_up_once_before_any_goes_up_twice(bool patched)
    {
        var game = new StudyShelves(3, patched, shelves: 20);
        foreach (var item in game.Known.Take(150)) game.Spare.Add(item, 5);
        game.Do(Fill);
        var up = game.Known.Take(150).Select(k => game.Shelves.Sum(s => s.Inside.Count(k))).ToList();
        Assert.Equal(220, up.Sum());
        Assert.InRange(up.Min(), 1, 1);
        Assert.Equal(2, up.Max());
    }

    [Theory, InlineData(false), InlineData(true)]
    public void What_a_quest_needs_the_deed_and_papers_stay_in_the_chest(bool patched)
    {
        var game = new StudyShelves(1, patched, shelves: 4);
        foreach (var item in new[] { game.Needed, game.Deed, game.Paper, game.ForeignNote, game.Foreign }) game.Spare.Add(item, 1);
        game.Do(Fill);
        Assert.Equal([game.Foreign], game.Shelves.SelectMany(s => s.Inside.Items.Keys));
        Assert.Equal(4, game.Spare.Items.Count);
    }

    /// <summary>His own books stay where he put them, and take their places.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void His_own_books_stay_where_they_are(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 6);
        var his = game.Known.Take(12).ToList();
        foreach (var item in his) game.Player.Add(item, 1);
        for (int i = 0; i < 3; i++) game.Use(game.Shelves[i], his.Skip(4 * i).Take(4).ToDictionary(b => b, _ => 1), 0);
        game.Settle();
        var before = game.Shelves.Take(3).Select(s => s.Standing.ToList()).ToList();
        Assert.Equal(12, before.Sum(b => b.Count));
        Stock(game, random, 80);
        var all = game.Total();
        game.Do(Fill);
        IsWhole(game, all);
        Assert.All(before.Zip(game.Shelves), pair => Assert.All(pair.First, copy => Assert.Contains(copy, pair.Second.Standing)));
        Assert.Equal(66, game.OnShelves);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void It_says_why_nothing_happens(bool patched)
    {
        var game = new StudyShelves(1, patched, shelves: 2) { IsBuilt = false };
        game.Do(Fill);
        Assert.Equal(["NotBuiltMessage"], game.Said);
        game.IsBuilt = true;
        game.Do(Fill);
        Assert.Equal(["Menu 0 22", "NoneMessage"], game.Said[1..]);
        game.Do(Empty);
        Assert.Equal("NothingBackMessage", game.Said[^1]);
        foreach (var item in game.Known.Take(40)) game.Spare.Add(item, 1);
        game.Do(Fill);
        game.Do(Fill);
        Assert.Equal(["Menu 40 22", "FullMessage 22", "Menu 18 0", "AlreadyFullMessage"], game.Said[^4..]);
    }

    /// <summary>Whoever uses the register again during a job is told so, and starts nothing.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void A_second_use_waits_for_the_first(bool patched)
    {
        var game = new StudyShelves(1, patched, shelves: 10);
        foreach (var item in game.Known.Take(100)) game.Spare.Add(item, 1);
        var all = game.Total();
        game.Begin(Fill);
        game.Until(game.Now + 20);
        game.Open(Empty);
        Assert.Equal("BusyMessage", game.Said[^1]);
        game.Settle();
        IsWhole(game, all);
        Assert.Equal("NoMoreMessage 100", game.Said[^1]);
    }

    /// <summary>He walks out: the shelf at hand is finished, the rest waits.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void Whoever_leaves_loses_nothing(int seed, bool patched)
    {
        var game = new StudyShelves(seed, patched, shelves: 40);
        Stock(game, new(seed), 250);
        var all = game.Total();
        foreach (string job in new[] { Fill, Empty })
        {
            game.Attached = true;
            game.Begin(job);
            game.Until(game.Now + new Random(seed).Next(5, 100));
            game.Attached = false;
            game.Settle();
            IsWhole(game, all);
            Assert.StartsWith(job == Fill ? "LeftMessage" : "BackLeftMessage", game.Said[^1]);
        }
    }

    /// <summary>A new version of the mod stops the scripts that it finds at work, whichever they are: the watch takes the shelves up again.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_job_that_is_cut_short_ends_well(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 16);
        Stock(game, random, 120);
        var all = game.Total();
        int cut = 0;
        foreach (string job in new[] { Fill, Empty, Fill })
        {
            game.Begin(job);
            for (int i = 0; i < 3 && game.IsBusy; i++)
            {
                game.Until(game.Now + random.Next(1, 90));
                bool each = random.Next(2) == 0;
                cut += game.Cut(s => each || random.Next(2) == 0);
            }
            game.Settle();
            Assert.False(game.IsBusy);
            Same(all, game.Total());
        }
        Assert.True(cut > 0, "nothing was cut");
        game.Do(Empty);
        game.Do(Fill);
        IsWhole(game, all);
    }

    /// <summary>What the game does alone with the same moves: it loses no book either. Without this, the next test would prove nothing about our scripts.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void The_shelves_of_the_game_lose_no_book_by_themselves(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 12);
        foreach (var item in game.Known.Take(60)) game.Player.Add(item, random.Next(1, 3));
        var all = game.Total();
        for (int i = 0; i < 60; i++)
        {
            Meddle(game, random);
            game.Until(game.Now + random.Next(1, 30));
        }
        game.Settle();
        NoneIsLost(all, game, "his moves");
    }

    static void Meddle(StudyShelves game, Random random)
    {
        var shelf = game.Shelves[random.Next(game.Shelves.Count)];
        if (random.Next(2) == 0 && shelf.Standing.FirstOrDefault() is { } copy) game.Take(copy);
        else game.Use(shelf, game.Player.Items.Keys.Take(random.Next(3)).ToDictionary(b => b, _ => 1), random.Next(3));
    }

    static void NoneIsLost(Dictionary<StudyShelves.Item, int> before, StudyShelves game, string after)
    {
        var now = game.Total();
        Assert.All(before, i => Assert.True(now.GetValueOrDefault(i.Key) >= i.Value, $"{i.Key.Name}: {i.Value} before, {now.GetValueOrDefault(i.Key)} after {after}"));
    }

    /// <summary>He opens the shelves and takes books down while the hands are at work. A book of the game may come twice there, as it does without us; none may go.</summary>
    [Theory, MemberData(nameof(ManySeeds))]
    public void Whatever_he_does_meanwhile_no_book_is_lost(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 12);
        Stock(game, random, 90);
        foreach (var item in game.Known.Take(30)) game.Player.Add(item, 1);
        var all = game.Total();
        int done = 0;
        foreach (string job in new[] { Fill, Empty, Fill, Empty })
        {
            game.Begin(job);
            for (int i = 0; i < 12 && game.IsBusy; i++)
            {
                done++;
                game.Until(game.Now + random.Next(1, 30));
                Meddle(game, random);
            }
            game.Settle();
            NoneIsLost(all, game, job);
            Assert.DoesNotContain(game.Shelves.SelectMany(s => s.Standing), c => c.Blocked);
            Assert.All(game.Shelves, s => Assert.Equal(("", "WaitForBooks"), (s.State, s.Trigger.State)));
        }
        Assert.True(done >= 8, "he did nothing");
    }

    /// <summary>The book return brings more spare books while the shelves fill.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void Books_may_come_in_meanwhile(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 20);
        Stock(game, random, 40);
        game.Begin(Fill);
        for (int i = 0; i < 10; i++)
        {
            game.Until(game.Now + random.Next(1, 25));
            game.Spare.Add(game.Known[random.Next(250)], random.Next(1, 4));
        }
        var all = game.Total();
        game.Settle();
        IsWhole(game, all);
    }

    /// <summary>The script of the game counts a book that the player takes twice: its shelf then holds more than it shows.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_shelf_that_has_lost_count_is_put_right(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 3);
        foreach (var shelf in game.Shelves)
        {
            foreach (var item in game.Known.Take(6)) shelf.Inside.Add(item, random.Next(1, 4));
            foreach (int slot in Enumerable.Range(0, 11).Where(_ => random.Next(2) == 0)) shelf.Write(slot, game.Known[random.Next(12)]);
            shelf.Amount = random.Next(-3, 14);
        }
        Stock(game, random, 40);
        var all = game.Total();
        game.Do(Fill);
        Same(all, game.Total());
        game.Do(Empty);
        Same(all, game.Spare.Items);
        Assert.Empty(game.Problems());
    }

    /// <summary>A copy whose book is gone stands beside one of the same title: it goes, and the other book stays.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_copy_too_many_takes_no_book_with_it(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 3);
        foreach (var shelf in game.Shelves)
        {
            var item = game.Known[random.Next(3)];
            shelf.Inside.Add(item, 1);
            int written = random.Next(4);
            shelf.Write(written, item);
            for (int slot = 0; slot < 4; slot++) game.Stand(shelf, slot, item);
            shelf.Amount = random.Next(0, 6);
        }
        Stock(game, random, 40);
        var all = game.Total();
        game.Do(Fill);
        IsWhole(game, all);
        Assert.Empty(game.Destroyed.Items);
    }

    /// <summary>He opens the shelf that a hand holds, and leaves a book there: he can take every book afterwards, and sees his own.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_shelf_that_he_opens_meanwhile_ends_as_he_left_it(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 1, hands: 1);
        var (his, before) = (game.Known[0], game.Known[1]);
        game.Player.Add(his, 1);
        game.Player.Add(before, 1);
        if (seed % 2 == 0) game.Use(game.Shelves[0], new() { [before] = 1 }, 0);
        game.Settle();
        foreach (var item in game.Known.Skip(2).Take(5)) game.Spare.Add(item, 1);
        var all = game.Total();
        foreach (string job in new[] { Fill, Empty })
        {
            game.Begin(job);
            game.Until(game.Now + random.Next(1, 45));
            game.Use(game.Shelves[0], new() { [his] = 1 }, 0);
            game.Settle();
            IsWhole(game, all);
        }
    }

    /// <summary>What stands on a slot may be another book than the one written down there. He puts that very title back while the shelf empties: it stays.</summary>
    [Theory, MemberData(nameof(Seeds))]
    public void A_book_that_he_puts_back_under_its_old_copy_stays(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 1, hands: 1);
        var shelf = game.Shelves[0];
        for (int slot = 0; slot < 11; slot++)
        {
            shelf.Inside.Add(game.Known[slot], 1);
            shelf.Write(slot, game.Known[slot]);
            game.Stand(shelf, slot, game.Known[(slot + 1) % 11]);
        }
        shelf.Amount = 11;
        var his = game.Known[random.Next(11)];
        game.Player.Add(his, 1);
        var all = game.Total();
        game.Begin(Empty);
        game.Until(game.Now + random.Next(20, 60));
        game.Use(shelf, new() { [his] = 1 }, 0);
        game.Settle();
        Same(all, game.Total());
        Assert.Empty(game.Problems());
    }

    /// <summary>He opens the shelf while its books are being placed, and takes one: those that stood then are given back to him, whichever was taken.</summary>
    [Theory, MemberData(nameof(ManySeeds))]
    public void A_shelf_that_he_opens_half_filled_gives_its_books(int seed, bool patched)
    {
        var random = new Random(seed);
        var game = new StudyShelves(seed, patched, shelves: 1, hands: 1);
        foreach (var item in game.Known.Take(30)) game.Spare.Add(item, 1);
        var his = game.Known[30];
        game.Player.Add(his, 1);
        var all = game.Total();
        int standing = random.Next(1, 11);
        game.Begin(Fill);
        while (game.IsBusy && game.Shelves[0].Standing.Count() < standing) game.Until(game.Now + 1);
        game.Use(game.Shelves[0], seed % 2 == 0 ? [] : new() { [his] = 1 }, 1);
        game.Settle();
        IsWhole(game, all);
    }

    /// <summary>The library as it is: 80 shelves, 880 places. The menu does not wait, and the player sees the first book within a second.</summary>
    [Theory]
    [InlineData(100, false), InlineData(400, false), InlineData(880, false)]
    [InlineData(100, true), InlineData(400, true), InlineData(880, true)]
    public void The_whole_room_does_not_take_long(int books, bool patched)
    {
        var game = new StudyShelves(1, patched, titles: 618);
        for (int i = 0; i < books; i++) game.Spare.Add(game.Known[i % 500], 1);
        for (int i = 0; i < 20; i++) game.Spare.Add(new($"Stranger {i}", Model: @"Mod\Note.nif"), 1);
        game.WalkIn();
        int opening = game.Open("Leave");
        Assert.Equal($"Menu {books} 880", game.Said[^1]);
        double fill = game.Do(Fill), empty = game.Do(Empty);
        Console.WriteLine($"{books} books, {(patched ? "unofficial patch" : "game")}: menu {opening} frames, fill {fill:0.0} s, send back {empty:0.0} s");
        Assert.InRange(opening, 1, 12);
        Assert.InRange(fill, 0.1, 15);
        Assert.InRange(empty, 0.1, 15);
        Assert.Equal($"BackMessage {books}", game.Said[^1]);
        Assert.Empty(game.Problems());
    }
}
