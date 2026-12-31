namespace CastleTests;

/// <summary>A bag full of stacks is emptied into the ten chests of the collections, the nine of the hall and the cheese cellar, by the real scripts: every single thing is counted before and after, whatever stops the work or comes in the middle.</summary>
public class BagTests
{
    sealed class Cut : Exception;

    const int Chests = 10;

    /// <summary>For each chest: a stack of three, a single piece, one that a quest needs, a favorite, a piece that is worn, and one whose place is taken. Then what has no place here.</summary>
    static Room Packed()
    {
        var room = new Room();
        for (int chest = 0; chest < Chests; chest++)
        {
            var mine = room.Of(chest, 13);
            room.Carry(mine[1], mine[1], mine[1], mine[2]);
            room.Carry(mine[3], mine[3], mine[5], mine[5], mine[8], mine[9], mine[9]);
            room.Marked.Add(mine[3]);
            room.Favorites.Add(mine[5]);
            room.Worn.Add(mine[8]);
            room.Chests[chest].Add(mine[9]);
        }
        foreach (var thing in Room.Junk(4)) room.Carry(thing, thing);
        return room;
    }

    static Dictionary<Room.Item, int> Everything(Room room) => room.Bag.Concat(room.Chests.SelectMany(c => c)).GroupBy(i => i).ToDictionary(g => g.Key, g => g.Count());

    static IEnumerable<string> Changes(Dictionary<Room.Item, int> before, Room room)
    {
        var after = Everything(room);
        return before.Keys.Union(after.Keys).Where(i => before.GetValueOrDefault(i) != after.GetValueOrDefault(i)).Select(i => $"{i.Name}: {before.GetValueOrDefault(i)} then {after.GetValueOrDefault(i)}");
    }

    static string Named(IEnumerable<Room.Item> items) => string.Join(", ", items.Order().Select(i => i.Name));

    /// What he keeps, whatever happens: what a quest needs, his favorites, what he wears.
    static void KeepsHisOwn(Room room, string when)
    {
        var his = room.Marked.Concat(room.Favorites).Concat(room.Worn).ToHashSet();
        Assert.True(!room.Chests.SelectMany(c => c).Any(his.Contains), $"{when}: something of his own went to a chest");
    }

    /// One of each new piece is in its chest, beside the one that was there.
    static void IsPlaced(Room room, string when, int chests = Chests)
    {
        for (int chest = 0; chest < Chests; chest++)
        {
            var mine = room.Of(chest, 13);
            Room.Item[] expected = chest < chests ? [mine[1], mine[2], mine[9]] : [mine[9]];
            Assert.True(expected.ToHashSet().SetEquals(room.Chests[chest]), $"{when}, chest {chest}: {Named(room.Chests[chest])}");
        }
    }

    [Fact]
    public void One_of_each_goes_and_the_rest_stays()
    {
        var room = Packed();
        var before = Everything(room);
        room.Use(0);
        Assert.Empty(Changes(before, room));
        KeepsHisOwn(room, "whole");
        IsPlaced(room, "whole");
        Assert.All(room.Chests, c => Assert.Equal(3, c.Count));
    }

    /// <summary>The same with a bag that holds more kinds of things than any chest knows: the function reads the other list then.</summary>
    [Fact]
    public void A_larger_bag_gives_the_same()
    {
        var (small, large) = (Packed(), Packed());
        large.Carry(Room.Junk(400)[4..]);
        var before = Everything(large);
        small.Use(0);
        large.Use(0);
        Assert.Empty(Changes(before, large));
        for (int chest = 0; chest < Chests; chest++) Assert.Equal(small.Chests[chest].Count, large.Chests[chest].Count);
        KeepsHisOwn(large, "large");
        IsPlaced(large, "large");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stopped_at_any_call_it_loses_nothing_and_is_taken_up_again(bool large)
    {
        var whole = Prepared();
        whole.Use(0);
        // Every call of a small bag; a large one only has more of the same.
        for (int call = 1; call <= whole.Calls; call += large ? 7 : 1)
        {
            var room = Prepared();
            var before = Everything(room);
            int last = call;
            room.Before = now => { if (now == last) throw new Cut(); };
            Assert.Throws<Cut>(() => room.Use(0));
            string when = $"stopped at call {call}";
            Assert.True(!Changes(before, room).Any(), $"{when}: {string.Join(", ", Changes(before, room))}");
            KeepsHisOwn(room, when);

            room.Before = null;
            room.Load();
            room.Use(0);
            Assert.True(!Changes(before, room).Any(), $"{when}, then again: {string.Join(", ", Changes(before, room))}");
            KeepsHisOwn(room, when);
            IsPlaced(room, when);
        }

        Room Prepared()
        {
            var room = Packed();
            if (large) room.Carry(Room.Junk(120)[4..]);
            return room;
        }
    }

    /// <summary>A save stopped the sweep, the game goes on with it, and he uses the register again meanwhile; or the register of one collection.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Two_at_once_lose_nothing(bool section)
    {
        var whole = Packed();
        whole.Use(0);
        for (int call = 1; call <= whole.Calls; call++)
        {
            var room = Packed();
            var before = Everything(room);
            int moment = call;
            room.Before = now =>
            {
                if (now != moment) return;
                room.Before = null;
                if (section) room.Section(moment % Chests);
                else
                {
                    room.Load();
                    room.Use(0);
                }
            };
            room.Use(0);
            string when = $"another one at call {call}";
            Assert.True(!Changes(before, room).Any(), $"{when}: {string.Join(", ", Changes(before, room))}");
            KeepsHisOwn(room, when);
            IsPlaced(room, when);
        }
    }

    /// <summary>A save of an earlier version remembers seven patches: the register looks for them all again.</summary>
    [Fact]
    public void A_save_with_the_former_list_reaches_every_chest()
    {
        var room = Packed();
        room.KeepSeven();
        var before = Everything(room);
        room.Use(0);
        Assert.Empty(Changes(before, room));
        KeepsHisOwn(room, "former list");
        IsPlaced(room, "former list");
    }

    /// <summary>A sweep that such a save stopped goes on with its seven: what belongs to the later chests stays in the bag, for the next time.</summary>
    [Fact]
    public void A_sweep_of_an_earlier_version_goes_on_with_its_own_list()
    {
        var room = Packed();
        var before = Everything(room);
        room.Resume(7);
        Assert.Empty(Changes(before, room));
        KeepsHisOwn(room, "seven");
        IsPlaced(room, "seven", chests: 6);
        room.Use(0);
        Assert.Empty(Changes(before, room));
        IsPlaced(room, "then all");
    }
}
