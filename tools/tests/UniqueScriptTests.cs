using System.Text.RegularExpressions;

namespace CastleTests;

/// <summary>What the scripts of the unique items decide, run on their own text: which record fills a place, which one comes back, what stays with the player, and
/// how much is counted.</summary>
public sealed class UniqueScriptTests
{
    readonly Skyrim game = new();

    // ---- One place, several records

    [Fact]
    public void Any_record_of_an_item_fills_its_place()
    {
        game.Give(Skyrim.Chillrend46);
        Assert.Equal(1, game.StoreAll());
        Assert.Equal([Skyrim.Chillrend46.Name], game.Chest.Select(t => t.Form.Name));
        Assert.Equal(["Chillrend"], game.Shown);
    }

    /// <summary>The very thing that was placed, with what a smith and an enchanter did to it: it is moved, never made again.</summary>
    [Fact]
    public void The_thing_that_was_placed_is_the_one_that_comes_back()
    {
        var mine = game.Give(Skyrim.Chillrend40, "tempered, legendary");
        game.Activate("Chillrend");
        Assert.Same(mine, Assert.Single(game.Chest));
        Assert.True(game.TakeBack("Chillrend"));
        Assert.Same(mine, Assert.Single(game.Bag));
        Assert.Empty(game.Shown);
    }

    [Fact]
    public void A_second_record_of_the_same_item_stays_with_the_player()
    {
        game.Give(Skyrim.Chillrend40);
        game.Give(Skyrim.Chillrend46);
        Assert.Equal(1, game.StoreAll());
        Assert.Single(game.Bag);
        Assert.Equal(0, game.StoreAll());
    }

    /// <summary>Two records put in the chest by hand: the place empties with the last one.</summary>
    [Fact]
    public void A_place_stays_full_while_one_of_its_records_is_there()
    {
        game.PutInChest(Skyrim.Chillrend40);
        game.PutInChest(Skyrim.Chillrend46);
        Assert.Equal(1, game.Count());
        game.TakeBack("Chillrend");
        Assert.Equal(["Chillrend"], game.Shown);
        game.TakeBack("Chillrend");
        Assert.Empty(game.Shown);
        Assert.Equal(0, game.Count());
    }

    [Fact]
    public void What_has_no_place_here_shows_nothing()
    {
        game.PutInChest(new("Sweet Roll"));
        Assert.Empty(game.Shown);
        Assert.Equal(0, game.Count());
    }

    /// <summary>A game was loaded: what each piece shows is read again from the chest alone.</summary>
    [Fact]
    public void The_chest_alone_says_what_shows()
    {
        game.PutInChest(Skyrim.Chillrend46);
        game.PutInChest(Skyrim.Claw);
        game.ForgetPieces();
        game.Vault.Call("Prepare");
        Assert.Equal(["Chillrend", "Claw"], game.Shown.Order());
    }

    // ---- Replicas

    [Fact]
    public void A_replica_fills_the_place_and_counts()
    {
        var copy = game.Give(Skyrim.HornCopy);
        game.Activate("Horn");
        Assert.Equal(["Horn"], game.Shown);
        Assert.Equal((1, Skyrim.HornCopy.Name), (game.Count(), game.HornLabel));
        Assert.True(game.TakeBack("Horn"));
        Assert.Same(copy, Assert.Single(game.Bag));
        Assert.Empty(game.Shown);
        Assert.Equal(0, game.Count());
    }

    [Fact]
    public void The_original_goes_before_its_replica()
    {
        game.Give(Skyrim.HornCopy);
        game.Give(Skyrim.Horn);
        game.Activate("Horn");
        Assert.Equal([Skyrim.Horn], game.Chest.Select(t => t.Form));
        Assert.Equal([Skyrim.HornCopy], game.Bag.Select(t => t.Form));
        Assert.Equal(Skyrim.Horn.Name, game.HornLabel);
    }

    /// <summary>He made the replica to leave it here, and to take the original where it is wanted: only he can tell.</summary>
    [Fact]
    public void The_player_who_carries_both_chooses()
    {
        game.Give(Skyrim.HornCopy);
        game.Give(Skyrim.Horn);
        game.Chosen = 2;
        game.Activate("Horn");
        Assert.Empty(game.Chest);
        game.Chosen = 1;
        game.Activate("Horn");
        Assert.Equal([Skyrim.HornCopy], game.Chest.Select(t => t.Form));
        Assert.Equal([Skyrim.Horn], game.Bag.Select(t => t.Form));
        Assert.Equal(["Which", "Which"], game.Said);
        Assert.Equal((1, Skyrim.HornCopy.Name), (game.Count(), game.HornLabel));
    }

    [Fact]
    public void Nothing_is_asked_with_one_of_them()
    {
        game.Give(Skyrim.HornCopy);
        game.Activate("Horn");
        game.TakeBack("Horn");
        game.Give(Skyrim.Chillrend40);
        game.Give(Skyrim.Chillrend46);
        game.Activate("Chillrend");
        Assert.DoesNotContain("Which", game.Said);
    }

    // ---- Where to find what is missing

    [Fact]
    public void An_empty_place_says_where_to_look()
    {
        game.HintsCome();
        game.Activate("Claw");
        game.Activate("Horn");
        Assert.Equal(["Hint Claw", "Hint Horn"], game.Said);
        game.Give(Skyrim.Claw);
        game.Activate("Claw");
        Assert.Equal(2, game.Said.Count);
    }

    /// <summary>A save made before its item had a replica: its place, and its piece, still name the item alone.</summary>
    [Fact]
    public void A_place_of_an_older_save_knows_its_item_and_its_replica()
    {
        game.HintsCome();
        game.PlacesAreOlder("Horn", Skyrim.Horn);
        game.Activate("Horn");
        Assert.Equal(["Hint Horn"], game.Said);
        var copy = game.Give(Skyrim.HornCopy);
        game.Activate("Horn");
        Assert.Same(copy, Assert.Single(game.Chest));
        Assert.True(game.TakeBack("Horn"));
        Assert.Same(copy, Assert.Single(game.Bag));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 3)]
    public void Without_a_hint_the_place_says_what_it_always_said(bool come, int kept)
    {
        if (come) game.HintsCome(kept);
        game.Activate("Horn");
        Assert.Equal(["NotCarried"], game.Said);
    }

    /// <summary>By the register: the replica comes back, nothing is lost, and the place never empties.</summary>
    [Fact]
    public void The_original_takes_the_place_of_the_replica()
    {
        var copy = game.Give(Skyrim.HornCopy);
        game.StoreAll();
        var original = game.Give(Skyrim.Horn, "engraved");
        Assert.Equal(1, game.StoreAll());
        Assert.Same(original, Assert.Single(game.Chest));
        Assert.Same(copy, Assert.Single(game.Bag));
        Assert.Equal(["Horn"], game.Shown);
        Assert.Equal((1, Skyrim.Horn.Name), (game.Count(), game.HornLabel));
        Assert.Equal(0, game.StoreAll());
        Assert.Same(original, Assert.Single(game.Chest));
    }

    /// <summary>The empty place cannot be activated while the replica shows, but a script may still ask.</summary>
    [Fact]
    public void By_hand_too_the_original_takes_the_place_of_the_replica()
    {
        game.PutInChest(Skyrim.HornCopy);
        game.Give(Skyrim.Horn);
        game.Activate("Horn");
        Assert.Equal([Skyrim.Horn], game.Chest.Select(t => t.Form));
        Assert.Equal([Skyrim.HornCopy], game.Bag.Select(t => t.Form));
    }

    [Fact]
    public void A_second_replica_changes_nothing()
    {
        game.PutInChest(Skyrim.HornCopy);
        game.Give(Skyrim.HornCopy);
        Assert.Equal(0, game.StoreAll());
        game.Activate("Horn");
        Assert.Single(game.Chest);
        Assert.Single(game.Bag);
        Assert.Empty(game.Said);
    }

    /// <summary>What the quest still wants stays with the player, and the replica stays on display.</summary>
    [Fact]
    public void An_original_that_a_quest_needs_does_not_replace_its_replica()
    {
        game.PutInChest(Skyrim.HornCopy);
        game.Give(Skyrim.Horn);
        game.Need(Skyrim.Horn);
        Assert.Equal(0, game.StoreAll());
        Assert.Equal([Skyrim.HornCopy], game.Chest.Select(t => t.Form));
        Assert.Equal([Skyrim.Horn], game.Bag.Select(t => t.Form));
    }

    [Fact]
    public void An_original_that_is_worn_stays_worn()
    {
        game.PutInChest(Skyrim.HornCopy);
        game.Give(Skyrim.Horn);
        game.Worn.Add(Skyrim.Horn);
        Assert.Equal(0, game.StoreAll());
        Assert.Equal([Skyrim.HornCopy], game.Chest.Select(t => t.Form));
    }

    /// <summary>Both put in the chest by hand: the place says the original, and gives each of them back.</summary>
    [Fact]
    public void Both_in_the_chest_come_back_one_after_the_other()
    {
        game.PutInChest(Skyrim.HornCopy);
        game.PutInChest(Skyrim.Horn);
        Assert.Equal((1, Skyrim.Horn.Name), (game.Count(), game.HornLabel));
        game.TakeBack("Horn");
        Assert.Equal(Skyrim.HornCopy.Name, game.HornLabel);
        game.TakeBack("Horn");
        Assert.Equal([Skyrim.Horn, Skyrim.HornCopy], game.Bag.Select(t => t.Form));
        Assert.Empty(game.Shown);
    }

    /// <summary>A loaded game: the name is read again from the chest.</summary>
    [Fact]
    public void A_loaded_piece_says_what_it_is()
    {
        game.PutInChest(Skyrim.HornCopy);
        game.HornPiece["OriginalName"] = "Horn of old";
        game.HornPiece.Call("OnLoad");
        Assert.Equal(Skyrim.HornCopy.Name, game.HornLabel);
        game.TakeBack("Horn");
        Assert.Equal("Horn of old", game.HornLabel);
    }

    // ---- Quests

    /// <summary>The extender reads the mark of the inventory; without it the quest that marks the item tells.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_item_that_a_quest_needs_stays_on_the_player(bool extender)
    {
        game.Extender = extender;
        game.Give(Skyrim.Claw);
        game.Give(Skyrim.Ring);
        game.Need(Skyrim.Claw);
        Assert.Equal(1, game.StoreAll());
        Assert.Equal(1, game.Vault["LeftForQuests"]);
        game.Activate("Claw");
        Assert.Equal([Skyrim.Claw], game.Bag.Select(t => t.Form));
        Assert.Equal(["Needed"], game.Said);

        game.NeedNothing();
        game.Activate("Claw");
        Assert.Empty(game.Bag);
        Assert.Equal(["Claw", "Ring"], game.Shown.Order());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void One_level_of_an_item_may_go_while_a_quest_needs_another(bool extender)
    {
        game.Extender = extender;
        game.Give(Skyrim.Chillrend40);
        game.Give(Skyrim.Chillrend46);
        game.Need(Skyrim.Chillrend46);
        Assert.Equal(1, game.StoreAll());
        Assert.Equal([Skyrim.Chillrend46], game.Bag.Select(t => t.Form));
    }

    /// <summary>No quest is known to mark it: without the extender nobody can tell that it is free.</summary>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void An_item_of_an_unknown_quest_needs_the_extender(bool extender, int stored)
    {
        game.Extender = extender;
        game.Give(Skyrim.Sword);
        Assert.Equal(stored, game.StoreAll());
        Assert.Equal(1 - stored, game.Bag.Count);
    }

    /// <summary>The quest of the Attunement Sphere never takes its mark back: the player may still place it himself.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_item_of_a_completed_quest_goes_by_hand_only(bool extender)
    {
        game.Extender = extender;
        game.Give(Skyrim.Claw);
        game.Need(Skyrim.Claw);
        game.Complete();
        Assert.Equal(0, game.StoreAll());
        game.Activate("Claw");
        Assert.Equal(["Claw"], game.Shown);
    }

    /// <summary>The one function that takes something from the player asks about quests first, whoever calls it.</summary>
    [Fact]
    public void Nothing_is_taken_without_asking_about_quests()
    {
        var scripts = Directory.GetFiles(Repository.Scripts, "BSC_Unique*.psc").Append(Path.Combine(Repository.Scripts, "BSC_QuestItems.psc")).ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => Regex.Replace(File.ReadAllText(f), ";[^\n]*", ""));
        var takes = scripts.SelectMany(s => Regex.Matches(s.Value, @"\w+\.(?:RemoveItem|RemoveAllItems|DropObject|UnequipItem)\(", RegexOptions.IgnoreCase).Select(m => (s.Key, m.Value))).ToList();
        Assert.Equal([("BSC_UniqueSpot", "Player.RemoveItem("), ("BSC_UniqueVault", "akActor.RemoveItem(")], takes.Order());
        // The place itself only takes a replica, that no quest holds.
        Assert.Contains("Player.RemoveItem(Copy, 1, False, Chest)", scripts["BSC_UniqueSpot"]);
        Assert.Matches(new Regex(@"If BSC_QuestItems\.IsNeeded\(Record, akForQuests, abByHand\)\s+Answer = Needed\s+ElseIf [^\n]*\n\s*akActor\.RemoveItem\("), scripts["BSC_UniqueVault"]);
    }

    // ---- Worn and favorite

    [Fact]
    public void What_is_worn_or_a_favorite_only_goes_by_hand()
    {
        game.Give(Skyrim.Chillrend40);
        game.Give(Skyrim.Ring);
        game.Worn.Add(Skyrim.Chillrend40);
        game.Favorites.Add(Skyrim.Ring);
        Assert.Equal(0, game.StoreAll());
        Assert.Equal(0, game.Vault["LeftForQuests"]);
        game.Activate("Chillrend");
        game.Activate("Ring");
        Assert.Empty(game.Bag);
        Assert.Empty(game.Said);
    }

    [Fact]
    public void A_place_whose_item_is_not_carried_says_so()
    {
        game.Activate("Claw");
        Assert.Equal(["NotCarried"], game.Said);
    }

    // ---- Suits

    [Fact]
    public void A_suit_goes_and_comes_back_at_once_even_worn()
    {
        game.Give(Skyrim.Hood);
        game.Give(Skyrim.Boots);
        game.Give(Skyrim.Ring);
        game.Worn.Add(Skyrim.Hood);
        game.Suit.Call("Handle", 0, Skyrim.Player);
        Assert.Equal(["Boots", "Hood"], game.Shown.Order());
        Assert.Equal([Skyrim.Ring], game.Bag.Select(t => t.Form));
        game.Suit.Call("Handle", 1, Skyrim.Player);
        Assert.Empty(game.Shown);
        Assert.Equal(3, game.Bag.Count);
    }

    [Fact]
    public void A_suit_keeps_back_the_piece_that_a_quest_needs()
    {
        game.Give(Skyrim.Hood);
        game.Give(Skyrim.Boots);
        game.Need(Skyrim.Boots);
        game.Suit.Call("Handle", 0, Skyrim.Player);
        Assert.Equal([Skyrim.Boots], game.Bag.Select(t => t.Form));
        Assert.Equal(["Needed"], game.Said);
    }

    // ---- The count

    /// <summary>Ten places: the star or the black star count for one, the key for nothing.</summary>
    [Fact]
    public void Items_that_a_quest_gives_one_of_count_for_one()
    {
        Assert.Equal(8, game.Vault.Call("CountTotal"));
        game.PutInChest(Skyrim.Star);
        Assert.Equal(1, game.Count());
        game.PutInChest(Skyrim.BlackStar);
        Assert.Equal(1, game.Count());
        game.PutInChest(Skyrim.Key);
        Assert.Equal(1, game.Count());
        Assert.Equal(["BlackStar", "Key", "Star"], game.Shown.Order());
    }

    /// <summary>A suit against a ring: the suit counts once it is whole, and both together never count for two.</summary>
    [Fact]
    public void A_choice_counts_once_one_of_its_sides_is_complete()
    {
        game.Choose([[Skyrim.Hood, Skyrim.Boots], [Skyrim.Ring]], [[Skyrim.Star], [Skyrim.BlackStar]]);
        Assert.Equal(6, game.Vault.Call("CountTotal"));
        game.PutInChest(Skyrim.Hood);
        Assert.Equal(0, game.Count());
        game.PutInChest(Skyrim.Boots);
        Assert.Equal(1, game.Count());
        game.PutInChest(Skyrim.Ring);
        Assert.Equal(1, game.Count());
        foreach (var item in new[] { Skyrim.Chillrend40, Skyrim.Claw, Skyrim.Sword, Skyrim.Star, Skyrim.BlackStar, Skyrim.Key, Skyrim.HornCopy }) game.PutInChest(item);
        Assert.Equal(6, game.Count());
    }

    [Fact]
    public void The_count_reaches_the_total()
    {
        foreach (var item in new[] { Skyrim.Chillrend40, Skyrim.Claw, Skyrim.Ring, Skyrim.Sword, Skyrim.Hood, Skyrim.Boots, Skyrim.BlackStar, Skyrim.HornCopy }) game.PutInChest(item);
        Assert.Equal(game.Vault.Call("CountTotal"), game.Count());
    }

    /// <summary>The largest part of the Deep Armory, 140 places: its chest has counted before the player reaches the register, the first time that a game is loaded included.</summary>
    [Fact]
    public void The_register_opens_at_once()
    {
        game.Fill(130);
        game.Choose([[Skyrim.Hood, Skyrim.Boots], [Skyrim.Ring]], [[Skyrim.Star], [Skyrim.BlackStar]], [[Skyrim.Claw], [Skyrim.Sword]]);
        game.PutInChest(Skyrim.Claw);
        game.Vault.Call("Prepare");
        Assert.InRange(game.Open().Frames, 1, 10);
        Assert.Equal("Menu 1 135", game.Said[^1]);

        game.PutInChest(Skyrim.Ring);
        Assert.InRange(game.Open().Frames, 1, 30);
        Assert.Equal("Menu 2 135", game.Said[^1]);
    }

    /// <summary>The preview shows everything and counts nothing.</summary>
    [Fact]
    public void A_preview_gives_nothing_and_counts_nothing()
    {
        game.PutInChest(Skyrim.Claw);
        game.Previewing = true;
        game.Vault.Call("RefreshFor", [null]);
        Assert.Equal(10, game.Shown.Count());
        Assert.Equal(1, game.Count());
        Assert.False(game.TakeBack("Ring"));
        Assert.Empty(game.Bag);

        game.Previewing = false;
        game.Vault.Call("RefreshFor", [null]);
        Assert.Equal(["Claw"], game.Shown);
    }

    /// <summary>A piece taken during the preview goes on showing, as the others do.</summary>
    [Fact]
    public void A_piece_taken_during_the_preview_still_shows()
    {
        game.PutInChest(Skyrim.Chillrend40);
        game.Previewing = true;
        game.Vault.Call("RefreshFor", [null]);
        game.TakeBack("Chillrend");
        Assert.Contains("Chillrend", game.Shown);
        Assert.Equal(0, game.Count());
    }

    [Theory]
    [InlineData("BSC_UniqueVault")]
    [InlineData("BSC_UniqueSpot")]
    [InlineData("BSC_Uniques")]
    public void No_variable_relies_on_an_initial_value(string script) =>
        Assert.Empty(Regex.Matches(Skyrim.Source(script), @"^(?!\s)\w+(?:\[\])? (\w+) *=", RegexOptions.Multiline));

    /// <summary>The scripts that the delivered patches and the saves use know nothing of the unique items.</summary>
    [Fact]
    public void The_scripts_of_the_collections_do_not_know_the_unique_items() =>
        Assert.All(Directory.GetFiles(Repository.Scripts, "BSC_Collection*.psc"), f => Assert.DoesNotContain("Unique", File.ReadAllText(f)));

    /// <summary>One chest, its places, a player, his quests: what the scripts ask of the game, and nothing more.</summary>
    sealed class Skyrim : Papyrus.IHost
    {
        public sealed record Item(string Name);
        public sealed class Thing(Item form, string mark)
        {
            public Item Form { get; } = form;
            public string Mark { get; } = mark;
        }
        sealed class List(params object[] items) { public object[] Items { get; } = items; }
        sealed class Piece(string name) { public string Name { get; } = name; public bool On { get; set; } public string Label { get; set; } }
        sealed class Mission { public bool Runs { get; set; } public bool Done { get; set; } }
        sealed class Text(string name) { public string Name { get; } = name; }
        sealed class Setting { }

        public static readonly Item Chillrend40 = new("Chillrend 40"), Chillrend46 = new("Chillrend 46"), Claw = new("Claw"), Ring = new("Ring"), Sword = new("Sword"),
            Hood = new("Hood"), Boots = new("Boots"), Star = new("Star"), BlackStar = new("Black Star"), Key = new("Key"),
            Horn = new("Horn"), HornCopy = new("Replica of the Horn");
        public static readonly object Player = "the player";

        readonly Dictionary<string, Papyrus.Instance> libraries = [];
        List items, pieces;
        readonly List guards;
        readonly Mission quest = new();
        readonly Dictionary<string, object> entries;
        readonly HashSet<Item> marked = [];

        public Skyrim()
        {
            var chillrend = new List(Chillrend46, Chillrend40);
            var horn = new List(Horn, HornCopy);
            entries = new() { ["Chillrend"] = chillrend, ["Claw"] = Claw, ["Ring"] = Ring, ["Sword"] = Sword, ["Hood"] = Hood, ["Boots"] = Boots, ["Star"] = Star, ["BlackStar"] = BlackStar, ["Key"] = Key, ["Horn"] = horn };
            items = new(entries.Values.ToArray());
            pieces = new(entries.Keys.Select(k => (object)new Piece(k)).ToArray());
            guards = new(new List(quest), Claw, Chillrend46, Boots, new List(), Sword);
            Vault = new([Source("BSC_CollectionVault"), Source("BSC_UniqueVault")], this);
            Vault["Items"] = items;
            Vault["Pieces"] = pieces;
            Vault["Variants"] = new List(chillrend, Chillrend46, Chillrend40, horn, Horn, HornCopy);
            Vault["Replicas"] = new List(HornCopy);
            HornPiece = new(Source("BSC_ReplicaPiece"), this);
            HornPiece["Item"] = horn;
            HornPiece["Vault"] = Vault;
            HornPiece["OriginalName"] = Horn.Name;
            HornPiece["ReplicaName"] = HornCopy.Name;
            Vault["Uncounted"] = new List(Key);
            Vault["Choices"] = new List(new List(new List(Star), new List(BlackStar)));
            Suit = new(Source("BSC_UniqueSuit"), this);
            Suit["Vault"] = Vault;
            Suit["Suit"] = new List(Hood, Boots);
            foreach (string message in new[] { "Nothing", "Needed" }) Suit[message + "Message"] = new Text(message);
            Vault.Call("Prepare");
        }

        public static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc")).ReplaceLineEndings("\n");

        public Papyrus.Instance Vault { get; }
        public Papyrus.Instance Suit { get; }

        /// <summary>The script that names the piece of the horn, and the name it gave.</summary>
        public Papyrus.Instance HornPiece { get; }
        public string HornLabel => pieces.Items.Cast<Piece>().Single(p => p.Name == "Horn").Label;
        public List<Thing> Bag { get; } = [];
        public List<Thing> Chest { get; } = [];
        public HashSet<Item> Worn { get; } = [];
        public HashSet<Item> Favorites { get; } = [];
        public List<string> Said { get; } = [];
        public bool Extender { get; set; } = true;

        /// <summary>What he answers when he is asked which one goes in.</summary>
        public int Chosen { get; set; }

        sealed class Marker { public Papyrus.Instance Hints { get; set; } }
        readonly Marker chestSpot = new();
        static readonly object HintLink = new();

        /// <summary>The version that has the hints, or one that knows only the first ones.</summary>
        public void HintsCome(int known = int.MaxValue)
        {
            chestSpot.Hints = new(Source("BSC_HintList"), this);
            chestSpot.Hints["Hints"] = new List(entries.Keys.Take(known).Select(k => (object)new Text("Hint " + k)).ToArray());
        }

        public void PlacesAreOlder(string place, Item item) => entries[place] = item;
        public bool Previewing { get; set; }
        public IEnumerable<string> Shown => pieces.Items.Cast<Piece>().Where(p => p.On).Select(p => p.Name);

        public Thing Give(Item item, string mark = "")
        {
            var thing = new Thing(item, mark);
            Bag.Add(thing);
            return thing;
        }

        public void PutInChest(Item item) => Move(Give(item), Bag, Chest);

        /// <summary>The quest marks these items, and runs.</summary>
        public void Need(Item item)
        {
            marked.Add(item);
            quest.Runs = true;
        }

        /// <summary>The quest is over, but runs on and keeps its mark.</summary>
        public void Complete() => quest.Done = true;

        public void NeedNothing()
        {
            marked.Clear();
            quest.Runs = false;
        }

        /// <summary>Another version of the mod, found when a game is loaded: the chest learns its lists again.</summary>
        public void Choose(params Item[][][] choices)
        {
            Vault["Choices"] = new List(choices.Select(c => new List(c.Select(s => new List(s)).ToArray())).ToArray());
            Vault["Kinds"] = null;
        }

        /// <summary>That many more places, for things that the player does not have.</summary>
        public void Fill(int places)
        {
            var more = Enumerable.Range(0, places).Select(i => new Item($"Far {i}")).ToList();
            Vault["Items"] = items = new([.. items.Items, .. more]);
            Vault["Pieces"] = pieces = new([.. pieces.Items, .. more.Select(m => new Piece(m.Name))]);
        }

        /// <summary>The player activates the register, and leaves.</summary>
        /// <returns>What he has waited for.</returns>
        public ScriptTime Open()
        {
            var ledger = new Papyrus.Instance([Source("BSC_CollectionLedger"), Source("BSC_UniqueLedger")], this);
            ledger["Vault"] = Vault;
            ledger["Menu"] = new Text("Menu");
            var time = Time = new();
            ledger.Call("OnActivate", Player);
            Time = null;
            return time;
        }

        ScriptTime Time { get; set; }

        public void Spend(int instructions) => Time?.Ran(instructions);

        public int StoreAll() => (int)Vault.Call("StoreFrom", Player);
        public int Count() => (int)Vault.Call("CountHeld");
        public bool TakeBack(string place) => (bool)Vault.Call("ReturnTo", entries[place], Player);

        /// <summary>What a loaded game leaves of the pieces, and of what the chest remembers of them.</summary>
        public void ForgetPieces()
        {
            foreach (Piece piece in pieces.Items) piece.On = false;
            Vault["States"] = null;
        }

        /// <summary>The player activates the empty place.</summary>
        public void Activate(string place)
        {
            var spot = new Papyrus.Instance([Source("BSC_CollectionSpot"), Source("BSC_UniqueSpot")], this);
            spot["Item"] = entries[place];
            spot["Vault"] = Vault;
            spot["NeededMessage"] = new Text("Needed");
            spot["NotCarriedMessage"] = new Text("NotCarried");
            spot.Call("OnActivate", Player);
        }

        List<Thing> Of(object holder) => holder == Player ? Bag : Chest;

        void Move(Thing thing, List<Thing> from, List<Thing> to)
        {
            from.Remove(thing);
            to.Add(thing);
            Worn.Remove(thing.Form);
            if (to == Chest) Vault.Call("OnItemAdded", thing.Form, 1, null, null);
            if (from == Chest) Vault.Call("OnItemRemoved", thing.Form, 1, null, null);
        }

        public object Cast(object value, string type) => type.ToLowerInvariant() switch
        {
            "formlist" => value as List,
            "quest" => value as Mission,
            "keyword" => value,
            "message" => value as Text,
            "bsc_hintlist" => value,
            "bsc_uniquevault" => value == Vault ? value : null,
            "objectreference" => value as Piece,
            "bsc_replicapiece" => value is Piece { Name: "Horn" } ? HornPiece : null,
            "globalvariable" => value as Setting,
            _ => throw new NotSupportedException($"as {type}"),
        };

        public object Call(object target, string function, object[] arguments)
        {
            if (target is not Papyrus.Library { Name: var name } || !name.StartsWith("BSC_")) Time?.Asked(function); // ours answer by their own text
            switch (target, function)
            {
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
                case (Papyrus.Library { Name: "Game" }, "IsObjectFavorited"): return Favorites.Contains(arguments[0]);
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return (int)arguments[0] switch { 0x0F04A0 => HintLink, 0x0F04A1 => new Text("Which"), 0x0F0052 => new Setting(), 0x0F0053 => guards, 0x0F0075 or 0x0F0077 => null, var id => throw new NotSupportedException($"{id:X6}") };
                case (Papyrus.Library { Name: "SKSE" }, "GetPluginVersion"): return Extender ? 6 : -1;
                case (Papyrus.Library { Name: "PO3_SKSEFunctions" }, "GetQuestItems"): return Extender ? marked.Where(m => Of(arguments[0]).Any(t => t.Form == m)).ToArray<object>() : throw new InvalidOperationException("the extender is not there");
                case (Papyrus.Library { Name: "BSC_Works" or "BSC_Progress" }, "Get"): return null;
                case (Papyrus.Library { Name: "Utility" }, _) when Regex.IsMatch(function, "^Create(Bool|Int)Array$"):
                    return Enumerable.Repeat(arguments.Length > 1 ? arguments[1] : function == "CreateBoolArray" ? false : 0, (int)arguments[0]).ToArray();
                case (Papyrus.Library library, _) when library.Name.StartsWith("BSC_"):
                    if (!libraries.TryGetValue(library.Name, out var script)) libraries[library.Name] = script = new(Source(library.Name), this);
                    return script.Call(function, arguments);
                case (List list, "GetSize"): return list.Items.Length;
                case (List list, "GetAt"): return list.Items.ElementAtOrDefault((int)arguments[0]);
                case (List list, "Find"): return Array.IndexOf(list.Items, arguments[0]);
                case (List list, "ToArray"): return list.Items.ToArray();
                case (_, "GetContainerForms"): return Of(target).Select(t => t.Form).Distinct().ToArray<object>();
                case (Mission mission, "IsRunning"): return mission.Runs;
                case (Mission mission, "IsCompleted"): return mission.Done;
                case (Setting, "GetValueInt"): return Previewing ? 1 : 0;
                case (Text { Name: "Menu" }, "Show"): Said.Add($"Menu {string.Join(' ', arguments)}"); return 3;
                case (Papyrus.Instance, "GoToState"): return null;
                case (Text text, "Show"): Said.Add(text.Name); return text.Name == "Which" ? Chosen : 0;
                case (Marker marker, "GetLinkedRef"): return arguments[0] == HintLink ? marker.Hints : null;
                case (Piece piece, "EnableNoWait" or "DisableNoWait"): piece.On = function[0] == 'E'; return null;
                case (Papyrus.Instance named, "SetDisplayName") when named == HornPiece: pieces.Items.Cast<Piece>().Single(p => p.Name == "Horn").Label = (string)arguments[0]; return null;
                case (string, "IsEquipped"): return Worn.Contains(arguments[0]);
                case (_, "GetItemCount"): return Of(target).Count(t => arguments[0] is List list ? list.Items.Contains(t.Form) : t.Form == arguments[0]);
                case (_, "RemoveItem"): Move(Of(target).First(t => t.Form == arguments[0]), Of(target), Of(arguments[3])); return null;
                case (Papyrus.Instance, "GetNumItems"): return Chest.Select(t => t.Form).Distinct().Count();
                case (Papyrus.Instance, "GetNthForm"): return Chest.Select(t => t.Form).Distinct().ElementAtOrDefault((int)arguments[0]);
                case (Papyrus.Instance chest, "GetDistance") when chest == Vault: return 0.0; // the chest is where its marker stands
                case (Papyrus.Instance or Marker, "GetAngleZ"): return 0.0; // and turned as it is
                case (Papyrus.Library { Name: "Math" }, "abs"): return Math.Abs(Convert.ToDouble(arguments[0]));
                case (Papyrus.Instance chest, "GetLinkedRef") when chest == Vault: return chestSpot;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
