using System.Text.RegularExpressions;
using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>The registers at the entrance of the Collection Hall and of the Deep Armory, on the text of the real scripts, with chests as large as the ones of the plugins.</summary>
public class MasterRegisterTests
{
    static readonly string[] Titles = ["More Colorful Collectibles", "HP Lovecraft Books", "World of Ducky", "Golden Egg Treasure Hunt", "Additional Hearthfire Dolls", "Skyrim's Unique Treasures",
        "BadGremlins Collection", "Immersive Stolen Goods", "100 Demon Skulls", "Additional Cheese"];

    [Fact]
    public void Everything_carried_goes_to_its_collection()
    {
        var room = new Room();
        room.Carry(room.Of(0, 3), room.Of(2, 5), room.Of(5, 1), [new("Cheese")]);
        room.Use(0);

        Assert.Equal(["Cheese"], room.Bag.Select(i => i.Name));
        Assert.Equal([3, 0, 5, 0, 0, 1, 0, 0, 0, 0], room.Chests.Select(c => c.Count));
        Assert.Equal("9 new pieces are on display.\\n\\nMore Colorful Collectibles: 3\\nWorld of Ducky: 5\\nSkyrim's Unique Treasures: 1", room.Report);
        Assert.All(Enumerable.Range(0, room.Vaults.Length), v => Assert.Equal(room.Chests[v].Count, room.Shown(v)));
    }

    [Fact]
    public void The_show_starts_behind_the_menu_and_ends_before_the_report()
    {
        var room = new Room();
        room.Carry(room.Of(1, 1));
        room.Use(0);
        Assert.Equal(["Menu", "Play 983874", "Begin Collection Hall", "Finish", "End 983874", "Box"], room.Log.Where(l => !l.StartsWith("Step", StringComparison.Ordinal)).Select(l => l.Split(':')[0]));
    }

    /// The show stops by itself about 11 seconds after it was last asked for.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_show_lasts_as_long_as_the_placing(bool armory)
    {
        var room = new Room(armory);
        foreach (int chest in Enumerable.Range(0, 6)) room.Carry(room.Of(chest, chest == 0 ? 50 : 30));
        room.Use(0);
        int waited = 0, longest = 0;
        foreach (string line in room.Log)
            if (line.StartsWith("Play", StringComparison.Ordinal)) waited = 0;
            else if (line == "Step") longest = Math.Max(longest, ++waited);
        Assert.InRange(longest, 30, 40);
        // Seven seconds at most: the harness only gives the least that the game needs.
        Assert.InRange(room.Shows.Zip(room.Shows.Skip(1), (one, next) => next - one).Max(), 1, 7 * ScriptTime.FramesPerSecond);
        Assert.Single(room.Log.Where(l => l.StartsWith("Play", StringComparison.Ordinal)).Distinct());
        Assert.Equal("End " + room.Log.First(l => l.StartsWith("Play", StringComparison.Ordinal))[5..], room.Log.Last(l => l.StartsWith("End", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_second_copy_stays_and_is_told()
    {
        var room = new Room();
        var duck = room.Of(2, 1)[0];
        room.Carry([duck, duck]);
        room.Use(0);
        Assert.Equal("1 new piece is on display.\\n\\nWorld of Ducky: 1", room.Report);
        Assert.Equal([duck], room.Bag);

        room.Use(0);
        Assert.Equal([duck], room.Bag);
        Assert.Single(room.Chests[2]);
        Assert.Equal("Nothing new to place.\\n\\nStill with me:\\n1 already on display here", room.Report);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void What_is_worn_a_favorite_or_needed_by_a_quest_stays(bool armory)
    {
        var room = new Room(armory);
        var (worn, favorite, needed, free) = (room.Of(0, 4)[0], room.Of(0, 4)[1], room.Of(3, 1)[0], room.Of(3, 2)[1]);
        room.Carry(worn, favorite, needed, free);
        room.Worn.Add(worn);
        room.Favorites.Add(favorite);
        room.Marked.Add(needed);
        room.Use(0);
        Assert.Equal([worn, favorite, needed], room.Bag);
        Assert.Contains("1 new piece is on display.", room.Report);
        Assert.EndsWith("Still with me:\\n1 that a quest needs\\n2 worn or marked as favorites", room.Report);
    }

    /// The register of a collection has the same guards, and says it too.
    [Fact]
    public void The_register_of_one_collection_leaves_the_same_things()
    {
        var room = new Room();
        var mine = room.Of(5, 4);
        room.Carry(mine);
        room.Worn.Add(mine[0]);
        room.Favorites.Add(mine[1]);
        room.Marked.Add(mine[2]);
        room.Section(5);
        Assert.Equal(mine[..3], room.Bag);
        Assert.Equal(["Stored 1", "Note Still with me, a quest needs them: 1", "Note Still with me, worn or marked as favorites: 2"], room.Log);
    }

    [Fact]
    public void One_room_never_takes_what_belongs_to_the_other()
    {
        var (hall, armory) = (new Room(), new Room(armory: true));
        var foreign = armory.Of(1, 3);
        hall.Carry(foreign);
        hall.Use(0);
        Assert.Equal(foreign, hall.Bag);
        Assert.Equal(["Menu", "Nothing"], hall.Log);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void With_nothing_to_place_it_says_so_without_a_show(bool armory)
    {
        var room = new Room(armory);
        room.Carry(Room.Junk(300));
        var time = room.Use(0);
        Assert.Equal(["Menu", "Nothing"], room.Log);
        Assert.InRange(time.Frames, 0, 15);
    }

    [Fact]
    public void Without_any_patch_it_names_the_mods_instead_of_a_menu()
    {
        var room = new Room(installed: []);
        var time = room.Use(0);
        Assert.DoesNotContain("Menu", room.Log);
        Assert.All(Titles, t => Assert.Contains(t, room.Report));
        Assert.InRange(time.Frames, 0, 20);
    }

    [Fact]
    public void Only_the_installed_collections_count()
    {
        var room = new Room(installed: [1, 4]);
        room.Carry(room.Of(0, 2), room.Of(1, 2), room.Of(4, 1));
        room.Use(0);
        Assert.Equal(room.Of(0, 2), room.Bag);
        room.Use(1);
        Assert.Equal("Collection Hall: 3 of 114 pieces on display.\\n\\nHP Lovecraft Books: 2 of 73\\nAdditional Hearthfire Dolls: 1 of 41", room.Report);
    }

    /// <summary>What came after the map of the Skyshards, which is no chest.</summary>
    [Fact]
    public void The_collections_of_the_reading_room_count_like_the_others()
    {
        var room = new Room();
        room.Carry(room.Of(6, 3), room.Of(7, 2), room.Of(8, 100));
        room.Use(0);
        Assert.Equal([0, 0, 0, 0, 0, 0, 3, 2, 100, 0], room.Chests.Select(c => c.Count));
        Assert.Equal("105 new pieces are on display.\\n\\nBadGremlins Collection: 3\\nImmersive Stolen Goods: 2\\n100 Demon Skulls: 100", room.Report);
        room.Use(1);
        Assert.StartsWith("Collection Hall: 105 of 780 pieces on display.", room.Report);
    }

    /// <summary>A save made before 0.4.0 holds a list of seven patches: it must not hide the three that came after.</summary>
    [Fact]
    public void The_list_of_an_earlier_version_hides_no_collection()
    {
        var room = new Room();
        room.KeepSeven();
        room.Carry(room.Of(0, 1), room.Of(6, 2), room.Of(8, 4));
        room.Use(0);
        Assert.Equal([1, 0, 0, 0, 0, 0, 2, 0, 4, 0], room.Chests.Select(c => c.Count));
        room.Use(1);
        Assert.StartsWith("Collection Hall: 7 of 780 pieces on display.", room.Report);
    }

    /// The first seconds after a load: the works have not looked for the patches yet, and no chest has counted.
    [Fact]
    public void Right_after_a_load_it_finds_the_chests_by_itself()
    {
        var room = new Room(known: false);
        room.Carry(room.Of(3, 7));
        room.Use(0);
        Assert.Equal(7, room.Chests[3].Count);
        room.Use(1);
        Assert.Contains("Golden Egg Treasure Hunt: 7 of 50", room.Report);
    }

    /// A chest filled by the version before: nothing that this one added to its script has a value yet.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_chest_of_an_older_save_goes_on_from_what_it_holds(bool armory)
    {
        var room = new Room(armory);
        room.Chests[2].AddRange(room.Of(2, 4));
        room.Carry(room.Of(2, 6));
        room.Load();
        room.Use(0);
        Assert.Equal(room.Of(2, 6).Order(), room.Chests[2].Order());
        Assert.Equal(room.Of(2, 4).Order(), room.Bag.Order());
        Assert.Contains("2 new pieces are on display.", room.Report);
        Assert.Contains("4 already on display here", room.Report);
    }

    // ---- One piece of work at a time

    [Fact]
    public void A_second_activation_is_refused_and_nothing_is_done_twice()
    {
        var room = new Room();
        room.Carry(room.Of(0, 5));
        room.Meanwhile = ("RemoveItem", () => room.Master.Call("OnActivate", room.Player));
        room.Use(0);
        Assert.Equal(1, room.Log.Count(l => l == "Busy"));
        Assert.Equal(1, room.Log.Count(l => l.StartsWith("Play", StringComparison.Ordinal)));
        Assert.Equal(5, room.Chests[0].Count);
        Assert.Empty(room.Bag);

        room.Use(3);
        Assert.Equal("Menu", room.Log[^1]);
    }

    /// A save made in the middle, whose script never came back: what had moved is on display, the rest is with the player, and the register works.
    [Fact]
    public void A_save_in_the_middle_loses_nothing_and_blocks_nothing()
    {
        var room = new Room();
        var mine = room.Of(0, 5);
        room.Carry(mine);
        room.Meanwhile = ("RemoveItem", () => throw new OperationCanceledException());
        Assert.Throws<OperationCanceledException>(() => room.Use(0));
        Assert.Equal(mine.Order(), room.Bag.Concat(room.Chests[0]).Order());

        room.Load();
        room.Use(0);
        Assert.Equal(5, room.Chests[0].Count);
        Assert.DoesNotContain("Busy", room.Log);
    }

    [Fact]
    public void Only_the_player_opens_it()
    {
        var room = new Room();
        room.Master.Call("OnActivate", "A guest");
        Assert.Empty(room.Log);
    }

    [Fact]
    public void The_lectern_opens_the_same_menu()
    {
        var room = new Room();
        var stand = new Papyrus.Instance(Room.Source("BSC_RegisterStand"), room);
        stand["Register"] = room.Master;
        room.Choice = 3;
        stand.Call("OnActivate", room.Player);
        Assert.Equal(["Menu"], room.Log);
    }

    // ---- The missing pieces

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_missing_pieces_show_then_hide_in_every_collection(bool armory)
    {
        var room = new Room(armory);
        room.Carry(room.Of(0, 2));
        room.Use(0);
        room.Vaults[4].Call("ToggleMissing"); // one of them alone, by its own register

        room.Use(2);
        Assert.All(Enumerable.Range(0, room.Vaults.Length), v => Assert.Equal(room.Size(v), room.Shown(v)));
        room.Use(2);
        Assert.Equal([2, .. new int[room.Vaults.Length - 1]], Enumerable.Range(0, room.Vaults.Length).Select(room.Shown));
        Assert.Equal(2, room.Chests[0].Count);
    }

    /// Otherwise the register would hide nothing, and nobody would know why.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hiding_ends_the_preview_of_the_menu_too(bool armory)
    {
        var room = new Room(armory) { Preview = 1 };
        room.Use(2);
        Assert.Equal(0, room.Preview);
        Assert.All(Enumerable.Range(0, room.Vaults.Length), v => Assert.Equal(0, room.Shown(v)));
    }

    // ---- The Deep Armory

    [Fact]
    public void The_armory_places_each_part_and_counts_an_item_once_whatever_its_records()
    {
        var room = new Room(armory: true);
        var (level, other, _) = room.Levels(1);
        room.Carry([level, other, .. room.Of(1, 2), .. room.Of(4, 1)]);
        room.Use(0);
        Assert.Equal("4 new pieces are on display.\\n\\nAncient Nords: 3\\nDragons and their Priests: 1", room.Report);
        Assert.Equal([other], room.Bag);
    }

    [Fact]
    public void The_original_takes_the_place_of_its_replica_which_comes_back()
    {
        var room = new Room(armory: true);
        var (original, _, replica) = room.Levels(5);
        room.Carry(replica);
        room.Use(0);
        Assert.Equal([replica], room.Chests[5]);

        room.Carry(original);
        room.Use(0);
        Assert.Equal([original], room.Chests[5]);
        Assert.Equal([replica], room.Bag);

        room.Use(0);
        Assert.Equal([original], room.Chests[5]);
        Assert.EndsWith("Still with me:\\n1 already on display here", room.Report);
    }

    /// The sweep of the room and the registers of its parts do the same thing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_register_of_each_part_would_have_placed_the_same(bool armory)
    {
        var (all, each) = (new Room(armory), new Room(armory));
        foreach (var room in new[] { all, each })
        {
            var mixed = Enumerable.Range(0, room.Vaults.Length).SelectMany(v => room.Of(v, 12)).ToArray();
            room.Carry([.. mixed, .. mixed.Where((_, i) => i % 5 == 0), .. Room.Junk(20)]);
            if (armory) for (int v = 0; v < room.Vaults.Length; v++) room.Carry(room.Levels(v).Replica, room.Levels(v).Other);
            room.Worn.UnionWith(mixed.Where((item, i) => item.IsArmor && i % 3 == 0));
            room.Marked.UnionWith(mixed.Where((_, i) => i % 11 == 0));
        }
        all.Use(0);
        for (int v = 0; v < each.Vaults.Length; v++) each.Section(v);
        Assert.Equal(each.Chests.Select(c => string.Join(',', c.Select(i => i.Name).Order())), all.Chests.Select(c => string.Join(',', c.Select(i => i.Name).Order())));
        Assert.Equal(each.Bag.Select(i => i.Name).Order(), all.Bag.Select(i => i.Name).Order());
    }

    // ---- The sections of the Deep Armory

    [Fact]
    public void A_section_takes_what_it_shows_and_leaves_the_rest()
    {
        var room = new Room(armory: true);
        room.Carry([.. room.Of(0, 8), .. room.Of(3, 8), .. Room.Junk(5)]);
        room.Use(0, section: 1);
        Assert.Equal([2, 0, 0, 2, 0, 0], room.Chests.Select(c => c.Count));
        Assert.Equal(17, room.Bag.Count);
        Assert.Equal("4 new pieces are on display.", room.Report); // no word of the chests

        room.Use(2, section: 1);
        Assert.StartsWith("Section 1: 4 of ", room.Report);
    }

    [Fact]
    public void A_section_gives_back_what_it_shows_alone()
    {
        var room = new Room(armory: true);
        room.Carry([.. room.Of(0, 8), .. room.Of(3, 8)]);
        room.Use(0);
        Assert.Empty(room.Bag);
        room.Use(1, section: 1);
        Assert.Equal([room.Of(0, 8)[1], room.Of(0, 8)[5], room.Of(3, 8)[1], room.Of(3, 8)[5]], room.Bag.Order());
        Assert.Equal(12, room.Chests.Sum(c => c.Count));
        Assert.Equal("Returned", room.Log[^1]);
    }

    [Fact]
    public void A_section_leaves_what_is_worn_or_needed()
    {
        var room = new Room(armory: true);
        var mine = room.Of(2, 13);
        room.Carry(mine[0], mine[4], mine[8], mine[12]);
        room.Worn.Add(mine[0]);
        room.Marked.Add(mine[4]);
        room.Use(0, section: 0);
        Assert.Equal([mine[0], mine[4]], room.Bag);
        Assert.EndsWith("Still with me:\\n1 that a quest needs\\n1 worn or marked as favorites", room.Report);
    }

    [Fact]
    public void The_register_of_the_entrance_tells_how_far_each_section_is()
    {
        var room = new Room(armory: true);
        room.Carry([.. room.Of(0, 8), .. room.Of(3, 5)]);
        room.Use(0);
        room.Use(1);
        string[] lines = room.Report.Split("\\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal($"Deep Armory: 13 of {Enumerable.Range(0, room.Vaults.Length).Sum(room.Size)} pieces on display.", lines[0]);
        Assert.Equal([4, 3, 3, 3], lines[1..].Select(l => int.Parse(Regex.Match(l, @": (\d+) of").Groups[1].Value)));
        Assert.Equal(Enumerable.Range(0, room.Vaults.Length).Sum(room.Size), lines[1..].Sum(l => int.Parse(Regex.Match(l, @"of (\d+)").Groups[1].Value)));
    }

    /// <summary>A choice counts for one, once a side is complete, and what is left out never counts: the sections add up to what the chests say.</summary>
    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 0 })]
    [InlineData(new[] { 0, 4 })]
    [InlineData(new[] { 8 })]
    [InlineData(new[] { 0, 4, 8, 12 })]
    public void The_sections_count_a_choice_as_the_chest_does(int[] held)
    {
        var room = new Room(armory: true);
        var mine = room.Of(1, 13);
        room.Choose(1, [mine[0], mine[4]], [mine[8]], mine[12]);
        room.Chests[1].AddRange(held.Select(i => mine[i]));
        room.Vaults[1].Call("ReadChest");
        var parts = room.Sections.Select(s => (object[])s.Call("Count")).ToList();
        Assert.Equal((int)room.Vaults[1].Call("CountHeld"), parts.Sum(p => (int)p[0]));
        Assert.Equal(Enumerable.Range(0, room.Vaults.Length).Sum(v => (int)room.Vaults[v].Call("CountTotal")), parts.Sum(p => (int)p[1]));
        Assert.Equal(held.Contains(8) || held.Contains(4) ? 1 : 0, (int)((object[])room.Sections[0].Call("Count"))[0]);
    }

    /// The game dies, or is saved, in the middle: each thing is with the player or in its chest.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_section_that_stops_anywhere_loses_nothing(int button)
    {
        Room Filled()
        {
            var room = new Room(armory: true);
            room.Carry([.. room.Of(0, 8), .. room.Of(3, 8)]);
            if (button == 1) room.Use(0);
            return room;
        }
        var whole = Filled();
        int before = whole.Calls;
        whole.Use(button, section: 1);
        for (int cut = 1; cut <= whole.Calls - before; cut++)
        {
            var room = Filled();
            room.Before = call => { if (call == before + cut) throw new OperationCanceledException(); };
            Assert.Throws<OperationCanceledException>(() => room.Use(button, section: 1));
            Assert.Equal(16, room.Bag.Concat(room.Chests.SelectMany(c => c)).Distinct().Count());
        }
    }

    // ---- How long it takes

    [Fact]
    public void The_menu_of_a_section_opens_at_once_and_its_buttons_answer_soon()
    {
        var room = new Room(armory: true);
        room.Carry([.. Room.Junk(300), .. room.Of(0, 40)]);
        for (int v = 1; v < room.Vaults.Length; v++) room.Chests[v].AddRange(room.Of(v, 40));
        Assert.InRange(room.Use(3, section: 0).Frames, 0, 5);
        Assert.InRange(room.Use(0, section: 0).Frames, 0, 6 * ScriptTime.FramesPerSecond);
        room.Use(2, section: 0); // no chest had counted yet
        Assert.InRange(room.Use(2, section: 0).Frames, 0, 2 * ScriptTime.FramesPerSecond);
        Assert.InRange(room.Use(1, section: 0).Frames, 0, 15 * ScriptTime.FramesPerSecond);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_menu_opens_at_once(bool armory)
    {
        var room = new Room(armory);
        room.Carry([.. Room.Junk(300), .. room.Of(0, 40)]);
        Assert.InRange(room.Use(3).Frames, 0, 5);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void The_other_buttons_answer_soon(bool armory, bool known)
    {
        var room = new Room(armory, known: known);
        room.Carry([.. Room.Junk(300), .. room.Of(0, 40)]);
        for (int v = 0; v < room.Vaults.Length; v++) room.Chests[v].AddRange(room.Of(v, 40)); // no chest has counted since the load
        foreach (var section in room.Sections) section.Call("OnCellAttach"); // as he comes in
        Assert.InRange(room.Use(1).Frames, 0, (armory ? 6 : 5) * ScriptTime.FramesPerSecond); // chests that never counted, before Prepare did: later the count is kept, in the save too
        Assert.InRange(room.Use(1).Frames, 0, armory ? 2 * ScriptTime.FramesPerSecond : 20); // by section, the armory counts what its chests know
        Assert.InRange(room.Use(2).Frames, 0, 25 * ScriptTime.FramesPerSecond); // every piece of the room, under the loading sign
    }

    /// The register of one collection reads the whole bag too.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_register_of_one_collection_is_no_slower_for_a_full_bag(bool armory)
    {
        var room = new Room(armory);
        room.Carry(Room.Junk(300));
        int nothing = room.Section(1).Frames;
        room.Carry(room.Of(1, 10));
        Assert.InRange(nothing, 0, 2 * ScriptTime.FramesPerSecond);
        Assert.InRange(room.Section(1).Frames, 0, 4 * ScriptTime.FramesPerSecond);
    }

    /// 300 stacks, ten of which go in each chest: the player empties his bag after a long journey. He sees the show meanwhile.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Three_hundred_stacks_take_a_few_seconds(bool armory)
    {
        var room = new Room(armory);
        int pieces = 10 * room.Vaults.Length;
        room.Carry([.. Room.Junk(300 - pieces), .. Enumerable.Range(0, room.Vaults.Length).SelectMany(v => room.Of(v, 10))]);
        var time = room.Use(0);
        Assert.Equal(pieces, room.Chests.Sum(c => c.Count));
        Assert.InRange(time.Frames, 0, (armory ? 12 : 8) * ScriptTime.FramesPerSecond);
        Assert.Contains(room.Log, l => l.StartsWith("Step", StringComparison.Ordinal)); // the sign lives on
    }

    [Fact]
    public void The_same_300_stacks_all_with_a_place()
    {
        var room = new Room();
        room.Carry([.. Enumerable.Range(0, room.Vaults.Length).SelectMany(v => room.Of(v, 50)).Take(300)]);
        int carried = room.Bag.Count;
        var time = room.Use(0);
        Assert.Equal(carried, room.Chests.Sum(c => c.Count));
        Assert.InRange(time.Frames, 0, 20 * ScriptTime.FramesPerSecond);
    }
}

/// <summary>Where the two registers stand: whoever comes in sees them, wherever he comes from.</summary>
public class MasterRegisterPlaceTests
{
    static readonly GalleryWriter.Room Hall = GalleryWriter.Room.Read();
    static readonly DeepArmoryWriter.Shaft Armory = DeepArmoryWriter.Read();

    public static TheoryData<string> Doors => new("stairs", "armory", "deep");

    [Theory]
    [MemberData(nameof(Doors))]
    public void Whoever_comes_in_sees_the_register_and_its_open_book(string door)
    {
        var (arrival, register) = door switch { "stairs" => (Hall.Arrival, Hall.Register), "armory" => (Hall.Armory, Hall.Register), _ => (Armory.Arrival, Armory.Register) };
        var way = register.Lectern.Position - arrival.Position;
        Assert.InRange(MathF.Sqrt(way.X * way.X + way.Y * way.Y), 150, 700);
        // The view of the game is about 80 degrees wide on a wide screen.
        Assert.InRange(Apart(MathF.Atan2(way.X, way.Y), arrival.Rotation.Z), 0, 38);
        // The lectern shows its book at -Y, half a turn from its angle: to the stairs of the castle first. Whoever comes from the Deep Armory has read the other one, and sees this one from the side.
        Assert.InRange(Apart(MathF.Atan2(-way.X, -way.Y), register.Lectern.Rotation.Z + MathF.PI), 0, door switch { "stairs" => 45, "armory" => 90, _ => 60 });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_book_lies_on_the_lectern(bool armory)
    {
        var (lectern, book) = armory ? (Armory.Register.Lectern, Armory.Register.Book) : (Hall.Register.Lectern, Hall.Register.Book);
        var up = Geometry.Rotated(new(0, 0, 1), book.Rotation);
        var front = Geometry.Rotated(new(0, -1, 0), lectern.Rotation);
        Assert.InRange(up.Z, .8f, .95f);
        Assert.InRange((up.X * front.X + up.Y * front.Y) / MathF.Sqrt(up.X * up.X + up.Y * up.Y), .99f, 1.01f); // it leans to the reader
        var away = book.Position - lectern.Position;
        Assert.InRange(MathF.Sqrt(away.X * away.X + away.Y * away.Y), 0, 6);
        Assert.InRange(away.Z, 97, 101);
    }

    /// Worked out for each lectern, and written by hand for these two.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_book_lies_the_same_way(bool armory)
    {
        var (lectern, book) = armory ? (Armory.Register.Lectern, Armory.Register.Book) : (Hall.Register.Lectern, Hall.Register.Book);
        var (position, rotation, scale) = Lectern.Book(lectern.Position, lectern.Rotation.Z, lectern.Scale);
        Assert.InRange((position - book.Position).Magnitude, 0, .1f);
        Assert.Equal(book.Scale, scale, 3);
        Assert.All(new[] { rotation.X - book.Rotation.X, rotation.Y - book.Rotation.Y, rotation.Z - book.Rotation.Z }, a => Assert.InRange(MathF.Abs(MathF.IEEERemainder(a, 2 * MathF.PI)), 0, .01f));
    }

    static float Apart(float one, float other) => MathF.Abs(MathF.IEEERemainder(one - other, 2 * MathF.PI)) / Geometry.Degree;
}

/// <summary>What the audit says of the register of the Collection Hall. The one of the Deep Armory is checked with its items (<see cref="UniqueWriterTests"/>).</summary>
public class HallRegisterAuditTests
{
    readonly MiniCastle castle = new();

    public HallRegisterAuditTests()
    {
        MiniUniques.AddMessages(castle);
        castle.Builder.Place(castle.Hall, "entrance", PluginBuilder.Heading, MiniCastle.Here, default, 1, GalleryWriter.Script, persistent: true);
    }

    IReadOnlyList<string> Problems()
    {
        var report = new Report();
        MasterRegisterChecks.Run(castle.Set(), report);
        return report.Problems;
    }

    [Fact]
    public void The_gallery_has_one()
    {
        Assert.Equal(["0 registers of a whole room carry BSC_CollectionMaster, not one"], Problems());
        MiniUniques.Register.Write(castle.Builder, castle.Hall, "gallery", MiniCastle.Here, GalleryWriter.RegisterName, "Register", "collection", "Nothing", "BSC_CollectionMaster");
        Assert.Empty(Problems());
    }

    /// <summary>It was turned after it was published: a save keeps the book as it was, and only a marker brings it there. What stands on it stays: the goods of the sorting show go by its place.</summary>
    [Theory, InlineData(0), InlineData(1)]
    public void A_book_that_changed_place_has_its_marker(int moved)
    {
        var book = (MiniUniques.Register with { Moved = moved }).Write(castle.Builder, castle.Hall, "gallery", MiniCastle.Here, GalleryWriter.RegisterName, "Register", "collection", "Nothing", "BSC_CollectionMaster");
        Assert.Equal(moved > 0, book.VirtualMachineAdapter.Scripts.Any(s => s.Name == "BSC_Fixture"));
        var markers = book.LinkedReferences.Select(l => castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == l.Reference.FormKey)).ToList();
        Assert.Equal(moved, markers.Count);
        Assert.All(markers, m => Assert.Equal((book.Placement.Position, book.Placement.Rotation), (m.Placement.Position, m.Placement.Rotation)));
    }

    /// <summary>Where 0.3.0 put it: seven records of the sorting show stand over it, and would all need a marker too.</summary>
    [Fact]
    public void The_book_of_the_hall_turns_on_the_spot() => Assert.Equal(new(115.48f, -2360.48f, 98.92f), GalleryWriter.Room.Read().Register.Book.Position);
}

/// <summary>The register of one part of the armory, in a save of 0.2.0 that has it on the floor: the scripts and the records of this version, played together.</summary>
public class SectionRegisterOlderSaveTests
{
    [Fact]
    public void It_goes_up_on_its_lectern_and_still_opens()
    {
        var castle = new MiniCastle();
        MiniUniques.Write(castle);
        var placed = castle.Main.EnumerateMajorRecords<PlacedObject>().ToList();
        var (book, stand) = (placed.Single(p => p.EditorID == "BSC_Unique_men_Register"), placed.Single(p => p.EditorID == "BSC_Unique_men_RegisterStand"));
        var spot = placed.Single(p => p.FormKey == book.LinkedReferences.Single().Reference.FormKey);
        var save = new Save(spot.Placement) { At = stand.Placement.Position, Turn = stand.Placement.Rotation };

        save.Book(book.VirtualMachineAdapter.Scripts.Select(s => s.Name)).Load();
        Assert.Equal((book.Placement.Position, book.Placement.Rotation), (save.At, save.Turn));
        Assert.InRange(save.At.Z - stand.Placement.Position.Z, 80, 90);

        save.Touch(stand.VirtualMachineAdapter.Scripts.Single().Name);
        save.Touch(null);
        Assert.Equal(["Menu 3 of 55", "Menu 3 of 55"], save.Shown);

        int moves = save.Moves;
        save.Load(); // it is where it should be: nothing moves again
        Assert.Equal((1, 1), (moves, save.Moves));
    }

    /// <summary>The book as the save has it. Its scripts are those of the record; each event goes to all of them, as in the game.</summary>
    sealed class Save(Placement spot) : Papyrus.IHost
    {
        const string Player = "Player", Spot = "Spot", Menu = "Menu", Chest = "Chest";

        readonly List<Papyrus.Instance> scripts = [];

        public P3Float At { get; set; }
        public P3Float Turn { get; set; }
        public int Moves { get; private set; }
        public List<string> Shown { get; } = [];

        public Save Book(IEnumerable<string> names)
        {
            foreach (string name in names)
            {
                var script = new Papyrus.Instance(name == "BSC_UniqueLedger" ? [Ledger("BSC_CollectionLedger"), Ledger(name)] : [Ledger(name)], this);
                if (name == "BSC_UniqueLedger") (script["Vault"], script["Menu"]) = (Chest, Menu);
                scripts.Add(script);
            }
            return this;
        }

        public void Load() => Send("OnLoad");

        /// <summary>The player activates the lectern of that script, or the book itself.</summary>
        public void Touch(string stand)
        {
            if (stand == null) Send("OnActivate", Player);
            else new Papyrus.Instance([Ledger(stand)], this) { ["Register"] = this }.Call("OnActivate", Player);
        }

        void Send(string name, params object[] arguments)
        {
            foreach (var script in scripts) script.Call(name, arguments);
        }

        // The harness has no states: that of a register that is not at work.
        static string Ledger(string script) => Regex.Replace(File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n"), @"^State Busy\n.*?^EndState$", "", RegexOptions.Multiline | RegexOptions.Singleline);

        public object Call(object target, string function, object[] arguments)
        {
            switch (target, function)
            {
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
                case (Papyrus.Library { Name: "Math" }, "abs" or "Abs"): return Math.Abs(Convert.ToDouble(arguments[0]));
                case (Papyrus.Instance, "GetLinkedRef"): return Spot;
                case (Papyrus.Instance, "GetDistance"): return (double)(At - spot.Position).Magnitude;
                case (Papyrus.Instance, "GetAngleZ"): return (double)(Turn.Z / Geometry.Degree);
                case (Spot, "GetAngleZ"): return (double)(spot.Rotation.Z / Geometry.Degree);
                case (Papyrus.Instance, "MoveTo"): (At, Turn, Moves) = (spot.Position, spot.Rotation, Moves + 1); return null;
                case (Papyrus.Instance, "GoToState" or "OnLoad" or "OnActivate"): return null; // the scripts that do not handle an event
                case (Save, "Activate"): Send("OnActivate", arguments[0]); return null;
                case (Chest, "CountHeld"): return 3;
                case (Chest, "CountTotal"): return 55;
                case (Menu, "Show"): Shown.Add($"Menu {arguments[0]} of {arguments[1]}"); return 3; // leave
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}

/// <summary>One of the two rooms: its chests, nine in the hall and six in the armory, what the player carries, and its register.</summary>
sealed class Room : Papyrus.IHost
{
    /// <param name="IsArmor">Only some of the things on show can be worn.</param>
    public sealed record Item(string Name, bool IsArmor = false) : IComparable<Item> { public int CompareTo(Item other) => string.CompareOrdinal(Name, other?.Name); }
    sealed class Piece { public bool On; }
    sealed class List(IEnumerable<object> items) { public object[] Items { get; } = items.ToArray(); }
    sealed record Text(string Name);
    sealed record Setting(string Name);
    sealed record Sign;

    static readonly int[] HallSizes = [96, 73, 47, 50, 41, 162, 78, 33, 100, 100], ArmorySizes = [60, 55, 55, 55, 55, 55];
    static readonly string[] Patches = ["MoreColorfulCollectibles", "LovecraftBooks", "WorldOfDucky", "GoldenEggs", "HearthfireDolls", "UniqueTreasures", "BadGremlins", "StolenGoods", "DemonSkulls", "AdditionalCheese"];

    /// <summary>Of the Skyshards, among the patches: the chests after it are one further than in <see cref="Patches"/>.</summary>
    const int MapRank = 6, Ranks = 11;

    readonly bool armory;
    readonly int[] installed;
    readonly Dictionary<string, Papyrus.Instance> libraries = [];
    readonly Papyrus.Instance works;
    readonly Item[][] items;
    readonly List vaultList;
    readonly Dictionary<object, List<Item>> chests = new(ReferenceEqualityComparer.Instance);
    ScriptTime time;
    bool telling;

    /// <param name="installed">Numbers of the patches that are there: all of them by default.</param>
    /// <param name="known">The works have looked for them since the load.</param>
    public Room(bool armory = false, int[] installed = null, bool known = true)
    {
        (this.armory, this.installed) = (armory, installed ?? [.. Enumerable.Range(0, Patches.Length)]);
        works = new(Source("BSC_Works"), this);
        works["Session"] = 1;
        var sizes = armory ? ArmorySizes : HallSizes;
        items = sizes.Select((size, v) => Enumerable.Range(0, armory ? size + 2 : size).Select(i => new Item($"{(armory ? "Unique" : Patches[v])} {v}.{i:000}", i % 4 == 0)).ToArray()).ToArray();
        Vaults = items.Select(mine =>
        {
            string[] chain = armory ? ["BSC_CollectionVault", "BSC_UniqueVault"] : ["BSC_CollectionVault"];
            var vault = new Papyrus.Instance(chain.Select(Source).ToArray(), this);
            object[] entries = mine;
            if (armory)
            {
                // As the items of the game: one has a second level and a replica.
                var levels = new List(mine[^3..]);
                entries = [.. mine[..^3], levels];
                (vault["Variants"], vault["Replicas"], vault["Uncounted"], vault["Choices"]) = (new List([levels, .. levels.Items]), new List([mine[^1]]), new List([]), new List([]));
            }
            (vault["Items"], vault["Pieces"]) = (new List(entries), new List(entries.Select(_ => new Piece())));
            chests[vault] = [];
            return vault;
        }).ToArray();
        vaultList = new(Vaults);
        if (known) works.Call("KeepPatches", [Enumerable.Range(0, Ranks).Select(rank => rank == MapRank ? null : Patch(rank < MapRank ? rank : rank - 1)).ToArray()]);

        Master = new(armory ? [Source("BSC_CollectionMaster"), Source("BSC_UniqueMaster")] : [Source("BSC_CollectionMaster")], this);
        if (armory) Master["Records"] = new List(items.SelectMany(i => i));
        // Each one shows a part of every chest, as those of the room do.
        if (armory) Sections = [.. Enumerable.Range(0, SectionCount).Select(s =>
        {
            var parts = Vaults.Select(v => new List(((List)v["Items"]).Items.Where((_, i) => i % SectionCount == s))).ToList();
            return new Papyrus.Instance([Source("BSC_CollectionMaster"), Source("BSC_UniqueMaster"), Source("BSC_SectionRegister")], this)
            {
                ["Holders"] = vaultList, ["Parts"] = new List(parts), ["Records"] = new List(parts.SelectMany(p => p.Items).SelectMany(i => i is List levels ? levels.Items : [i])),
                ["Menu"] = new Text("Menu"), ["NothingMessage"] = new Text("Nothing"), ["BusyMessage"] = new Text("Busy"), ["ReturnedMessage"] = new Text("Returned"),
            };
        })];
        (Master["Menu"], Master["NothingMessage"], Master["BusyMessage"]) = (new Text("Menu"), new Text("Nothing"), new Text("Busy"));
    }

    public static string Source(string script) =>
        Regex.Replace(File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n"), @"^(?:Auto )?State \w+\n.*?^EndState$", "", RegexOptions.Multiline | RegexOptions.Singleline);

    public string Player => "Player";
    public const int SectionCount = 4;

    public Papyrus.Instance Master { get; }
    /// <summary>The registers of the sections of the Deep Armory.</summary>
    public Papyrus.Instance[] Sections { get; } = [];
    public Papyrus.Instance[] Vaults { get; }
    public List<Item> Bag { get; } = [];
    public IReadOnlyList<List<Item>> Chests => Vaults.Select(v => chests[v]).ToList();
    public HashSet<Item> Worn { get; } = [];
    public HashSet<Item> Favorites { get; } = [];
    public HashSet<Item> Marked { get; } = [];
    public int Preview { get; set; }
    public int Choice { get; set; }
    public List<string> Log { get; } = [];
    public string Report { get; private set; }

    /// <summary>When the show was asked for, then let go, in frames.</summary>
    public List<int> Shows { get; } = [];

    /// <summary>What happens once, right after the first call of a function.</summary>
    public (string Function, Action Do)? Meanwhile { get; set; }

    /// <summary>What happens before each call of the game, by its number since the room was made. It may throw: the script dies there.</summary>
    public Action<int> Before { get; set; }
    public int Calls { get; private set; }

    public static Item[] Junk(int count) => Enumerable.Range(0, count).Select(i => new Item($"Junk {i}")).ToArray();

    /// <summary>The first items of a chest, without its item of several records.</summary>
    public Item[] Of(int vault, int count) => items[vault][..Math.Min(count, items[vault].Length)];

    public (Item Original, Item Other, Item Replica) Levels(int vault) => (items[vault][^3], items[vault][^2], items[vault][^1]);

    public void Carry(params Item[][] all) => Bag.AddRange(all.SelectMany(i => i));
    public void Carry(params Item[] all) => Bag.AddRange(all);
    public int Shown(int vault) => ((List)Vaults[vault]["Pieces"]).Items.Cast<Piece>().Count(p => p.On);
    public int Size(int vault) => ((List)Vaults[vault]["Pieces"]).Items.Length;
    /// <summary>A quest gives one side or the other, and one more thing does not count.</summary>
    public void Choose(int vault, Item[] first, Item[] second, Item apart) =>
        (Vaults[vault]["Choices"], Vaults[vault]["Uncounted"]) = (new List([new List([new List(first), new List(second)])]), new List([apart]));
    public void Load() => works["Session"] = (int)works["Session"] + 1;

    /// <summary>What a version before 0.4.0 left in the save, on the numbers of this load: seven patches, the map last.</summary>
    public void KeepSeven() => works.Call("KeepPatches", [Enumerable.Range(0, 7).Select(rank => rank == MapRank ? null : Patch(rank)).ToArray()]);

    /// <summary>The player activates the register and takes that button.</summary>
    /// <param name="section">The one of a section, instead of the one of the entrance.</param>
    public ScriptTime Use(int choice, int? section = null)
    {
        Choice = choice;
        Log.Clear();
        time = new();
        try { (section is { } s ? Sections[s] : Master).Call("OnActivate", Player); }
        finally { spent = time; time = null; }
        return spent;
    }

    ScriptTime spent;

    /// <summary>A sweep that goes on with the list of chests it had, as one that a save stopped halfway.</summary>
    public void Resume(int ranks) => Master.Call("Sweep", Player, Enumerable.Range(0, ranks).Select(rank => rank == MapRank ? null : Patch(rank < MapRank ? rank : rank - 1)).ToArray(), null);

    /// <summary>First button of the register of one collection.</summary>
    public ScriptTime Section(int vault)
    {
        var ledger = new Papyrus.Instance(armory ? [Source("BSC_CollectionLedger"), Source("BSC_UniqueLedger")] : [Source("BSC_CollectionLedger")], this);
        (ledger["Vault"], ledger["StoredMessage"], ledger["NothingToStoreMessage"]) = (Vaults[vault], new Text("Stored"), new Text("Nothing"));
        if (armory) ledger["LeftMessage"] = new Text("Left");
        time = new();
        ledger.Call("Handle", 0, Player);
        (spent, time) = (time, null);
        return spent;
    }

    /// <param name="number">Of the chest, not its rank. Below 0: none.</param>
    object Patch(int number) => number >= 0 && installed.Contains(number) && !armory ? Vaults[number] : null;

    List<Item> Held(object holder) => holder is Papyrus.Instance vault ? chests[vault] : Bag;

    void Move(Item item, object from, object to)
    {
        if (!Held(from).Remove(item)) return;
        Held(to).Add(item);
        // The game tells the chest apart: nobody waits for the answers that it asks for then, but its instructions come out of the same frames.
        telling = true;
        if (to is Papyrus.Instance chest) chest.Call("OnItemAdded", item, 1, null, null);
        if (from is Papyrus.Instance left) left.Call("OnItemRemoved", item, 1, null, null);
        telling = false;
    }

    // ---- The game

    public void Spend(int instructions) => time?.Ran(instructions);

    public object Cast(object value, string type) => type.ToLowerInvariant() switch
    {
        "formlist" => value as List,
        "armor" => value is Item { IsArmor: true } ? value : null,
        "weapon" or "ammo" or "light" => null,
        "globalvariable" => value as Setting,
        "bsc_progress" => value as Sign,
        "bsc_works" => value == works ? value : null,
        "bsc_collectionvault" => Vaults.Contains(value) ? value : null,
        "bsc_uniquevault" => armory && Vaults.Contains(value) ? value : null,
        "bsc_sectionregister" => Sections.Contains(value) ? value : null,
        "bsc_skyshardmap" or "bsc_replicapiece" => null,
        "objectreference" => value as Piece ?? (Vaults.Contains(value) ? value : null),
        _ => throw new NotSupportedException($"{value} as {type}"),
    };

    public object Call(object target, string function, object[] arguments)
    {
        if (target is not Papyrus.Library { Name: var name } || !name.StartsWith("BSC_", StringComparison.Ordinal)) if (!telling && target is not Sign) time?.Asked(function);
        Before?.Invoke(++Calls);
        var answer = Answer(target, function, arguments);
        if (Meanwhile is { } other && other.Function == function)
        {
            Meanwhile = null;
            other.Do();
        }
        return answer;
    }

    object Answer(object target, string function, object[] arguments)
    {
        switch (target, function)
        {
            case (Papyrus.Library { Name: "BSC_SortShow" }, "Play" or "End"): Log.Add($"{function} {arguments[0]}"); if (time != null) Shows.Add(time.Frames); return null;
            case (Papyrus.Library library, _) when library.Name.StartsWith("BSC_", StringComparison.Ordinal):
                if (!libraries.TryGetValue(library.Name, out var script)) libraries[library.Name] = script = new(Source(library.Name), this);
                return script.Call(function, arguments);
            case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
            case (Papyrus.Library { Name: "Game" }, "IsObjectFavorited"): return Favorites.Contains(arguments[0]);
            case (Papyrus.Library { Name: "Game" }, "IsPluginInstalled"): return installed.Any(p => (string)arguments[0] == PluginOf(p));
            case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return Find((int)arguments[0], (string)arguments[1]);
            case (Papyrus.Library { Name: "Debug" }, "MessageBox"): Log.Add("Box"); Report = (string)arguments[0]; return null;
            case (Papyrus.Library { Name: "Debug" }, "Notification"): Log.Add("Note " + arguments[0]); return null;
            case (Papyrus.Library { Name: "SKSE" }, "GetPluginVersion"): return 6;
            case (Papyrus.Library { Name: "PO3_SKSEFunctions" }, "GetQuestItems"): return Marked.Where(Bag.Contains).ToArray<object>();
            case (Papyrus.Library { Name: "Math" }, "Abs"): return Math.Abs(Convert.ToDouble(arguments[0]));
            case (Papyrus.Library { Name: "Utility" }, "CreateBoolArray"): return Fill((int)arguments[0], arguments.Length > 1 ? arguments[1] : false);
            case (Papyrus.Library { Name: "Utility" }, "CreateIntArray"): return Fill((int)arguments[0], arguments.Length > 1 ? arguments[1] : 0);
            case (Papyrus.Library { Name: "Utility" }, "CreateFormArray"): return Fill((int)arguments[0], null);
            case (Papyrus.Library { Name: "Utility" }, "ResizeFormArray"): return ((object[])arguments[0])[..(int)arguments[1]];
            case (List list, "GetSize"): return list.Items.Length;
            case (List list, "GetAt"): return list.Items.ElementAtOrDefault((int)arguments[0]);
            case (List list, "Find"): return Array.IndexOf(list.Items, arguments[0]);
            case (List list, "ToArray"): return list.Items.ToArray();
            case (Setting, "GetValueInt"): return Preview;
            case (Setting, "SetValueInt"): Preview = (int)arguments[0]; return null;
            case (Text { Name: "Menu" }, "Show"): Log.Add("Menu"); return Choice;
            case (Text text, "Show"): Log.Add(string.Join(' ', [text.Name, .. arguments])); return 0;
            case (Sign, "Begin"): Log.Add("Begin " + arguments[0]); return null;
            case (Sign, "Finish"): Log.Add(function); return null;
            case (Sign, "Step"): Log.Add("Step"); return null;
            case (Piece piece, "EnableNoWait" or "DisableNoWait"): piece.On = function[0] == 'E'; return null;
            case (Papyrus.Instance register, "Activate"): return register.Call("OnActivate", arguments[0]);
            case (Papyrus.Instance, "Is3DLoaded"): return true;
            case (Papyrus.Instance, "GetLinkedRef"): return null;
            case (Papyrus.Instance register, "GetBaseObject"): return new Text($"Section {Array.IndexOf(Sections, register)}");
            case (Text text, "GetName"): return text.Name;
            case (Papyrus.Instance chest, "GetNumItems"): return chests[chest].Distinct().Count();
            case (Papyrus.Instance chest, "GetNthForm"): return chests[chest].Distinct().ElementAtOrDefault((int)arguments[0]);
            case (string, "IsEquipped"): return Worn.Contains(arguments[0]);
            case (_, "GetContainerForms"): return Held(target).Distinct().ToArray<object>();
            case (_, "GetItemCount"): return Held(target).Count(i => arguments[0] is List list ? list.Items.Contains(i) : i.Equals(arguments[0]));
            case (_, "RemoveItem"): Move((Item)arguments[0], target, arguments[3]); return null;
            default: throw new NotSupportedException($"{target}.{function}");
        }
    }

    static object[] Fill(int count, object with) => Enumerable.Repeat(with, count).ToArray();

    static string PluginOf(int patch) => $"BetterSkystoneCastle-{Patches[patch]}.esp";

    object Find(int id, string plugin)
    {
        if (plugin != "BetterSkystoneCastle.esp") return id == 0x000800 ? Patch(Array.FindIndex(Patches, p => plugin == $"BetterSkystoneCastle-{p}.esp")) : null;
        return id switch
        {
            0x02033E => works,
            0x000862 or 0x0F0052 => new Setting("Preview"),
            0x0F0002 => new Sign(),
            0x0F0051 => vaultList,
            0x0F03B0 => new List(Sections),
            0x0F0053 => new List([]),
            0x0F0075 or 0x0F0077 => null,
            _ => throw new NotSupportedException($"{id:X6}"),
        };
    }
}
