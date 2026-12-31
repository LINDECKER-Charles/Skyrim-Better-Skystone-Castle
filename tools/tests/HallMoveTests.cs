using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>What the audit says of the closing of the Display Hall, as the works write it, then one defect at a time.</summary>
public class HallMoveAuditTests
{
    const int Disabled = 0x800, Persistent = 0x400;

    readonly MiniCastle castle = new();

    public HallMoveAuditTests()
    {
        var plugin = castle.Builder;
        if (castle.Hall.Persistent.Concat(castle.Hall.Temporary).All(p => p.FormKey.ID != Rooms.Collections.Anchor))
            castle.Hall.Persistent.Add(new PlacedObject(new FormKey(castle.Main.ModKey, Rooms.Collections.Anchor), SkyrimRelease.SkyrimSE) { MajorRecordFlagsRaw = Persistent, Placement = new() { Position = MiniCastle.Here } });
        var writer = new HallMoveWriter(plugin, castle.Keys);
        var chest = writer.WriteChest(castle.Hall, MiniCastle.Here, new("moved", @"BSC\Containers\Spoils.nif", [100, 0, 0]));
        var entrance = plugin.Place(castle.Hall, castle.Keys.Fixed("gallery:entrance", GalleryWriter.EntranceId), PluginBuilder.Heading, MiniCastle.Here, default, 1, persistent: true);
        entrance.VirtualMachineAdapter = Scripts.Attach(GalleryWriter.Script, Scripts.Of("Chest", chest));
        plugin.Place(castle.Hall, "door:in", PluginBuilder.Heading, MiniCastle.Here, default, 1, GalleryWriter.ArmoryDoor, persistent: true);
        var outside = plugin.Place((Cell)plugin.CellOf(castle.Plugins[1].EnumerateMajorRecords<ICellGetter>().Single(c => c.EditorID == "00SkystoneArmory").FormKey), "door:out", PluginBuilder.Heading, MiniCastle.DisplayDoorway, default, 1, GalleryWriter.ArmoryDoorOutside, persistent: true);
        writer.Write(chest, outside, castle.Hall);
    }

    PlacedObject Of(uint id) => castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey.ID == id);
    PlacedObject Chest => castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.EditorID == "BSC_GalleryMovedChest");
    PlacedObject Former => castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == HallMoveWriter.OldDoor);

    IReadOnlyList<string> Problems()
    {
        var report = new Report();
        HallMoveChecks.Run(castle.Set(), report);
        return report.Problems;
    }

    void Finds(string text) => Assert.Contains(Problems(), p => p.Contains(text));

    [Fact]
    public void What_the_works_write_has_no_problem() => Assert.Empty(Problems());

    [Fact]
    public void Nobody_empties_the_display_hall()
    {
        Of(HallMoveWriter.MoveId).VirtualMachineAdapter = null;
        Finds("what the player left in the Display Hall stays there");
    }

    [Fact]
    public void Nobody_empties_the_former_hall()
    {
        Of(GalleryWriter.EntranceId).VirtualMachineAdapter = null;
        Finds("wakes up in the void");
    }

    [Fact]
    public void Two_chests()
    {
        Of(GalleryWriter.EntranceId).VirtualMachineAdapter = Scripts.Attach(GalleryWriter.Script, Scripts.Of("Chest", Of(HallMoveWriter.PassageId).FormKey));
        Finds("do not fill the same chest");
    }

    [Fact]
    public void An_empty_chest_that_shows()
    {
        Chest.MajorRecordFlagsRaw &= ~Disabled;
        Finds("start out of sight");
    }

    [Fact]
    public void No_chest()
    {
        castle.Hall.Persistent.Remove(Chest);
        Finds("has no chest of the gallery");
    }

    /// <summary>Whatever the script does or not, a save that holds things in the hall must find its door.</summary>
    [Fact]
    public void A_passage_closed_from_the_start()
    {
        Of(HallMoveWriter.PassageId).MajorRecordFlagsRaw |= Disabled;
        Finds("would be sealed in");
    }

    [Fact]
    public void Two_doors_on_the_stairs()
    {
        Of(HallMoveWriter.VisitId).MajorRecordFlagsRaw &= ~Disabled;
        Finds("the gallery has its own door on the stairs");
    }

    [Fact]
    public void No_way_out_by_the_stairs()
    {
        castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey == HallMoveWriter.OldStairsDoor).EnableParent = null;
        Finds("must be able to leave that way");
    }

    [Fact]
    public void A_former_door_that_no_longer_opens()
    {
        Former.EnableParent = PluginBuilder.Follow(Of(HallMoveWriter.PassageId).FormKey, opposite: true);
        Finds("one visit empties the hall");
    }

    [Fact]
    public void Two_doors_at_once()
    {
        castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.EditorID == GalleryWriter.ArmoryDoorOutside).EnableParent = null;
        Finds("to the gallery must show while");
    }

    [Fact]
    public void A_door_beside_the_doorway()
    {
        Former.Placement.Position += new P3Float(200, 0, 0);
        Finds("does not stand in the doorway");
    }

    [Fact]
    public void A_collection_out_of_reach_of_the_entrance()
    {
        castle.Piece.Placement.Position = MiniCastle.Here + new P3Float(0, HallMoveChecks.Reach + 100, 0);
        Finds("taken for a thing of the former hall");
    }
}

/// <summary>The move itself, played on the text of the real scripts, with the stands of the castle and of the game as they behave.</summary>
public partial class HallMoveTests
{
    [Fact]
    public void Everything_left_in_the_display_hall_reaches_the_chest()
    {
        var game = new Game();
        game.Add(28, "barrel").Items.AddRange(["gold", "potion"]);
        var body = game.Mannequin("cuirass");
        game.Stand("LA_ArmorHolderScript", "shield");
        game.Stand("LA_WeaponHolderScript", "sword");
        game.Stand("LA_GemHolderScript", "gem");
        game.Stand("LA_DragonClawHolderScript", "claw");
        game.Stand("LA_WeaponHolderScript", "never set down", placed: false);
        game.Drop(41, "axe hung on a rack");
        game.Drop(27, "book on a table");

        game.Visit();

        Assert.Equal(["claw", "cuirass", "gem", "gold", "potion", "shield", "sword"], game.Held);
        Assert.Equal(["axe hung on a rack", "book on a table"], game.BesideTheChest);
        Assert.True(game.Chest.On);
        Assert.False(game.Passage.On);
        Assert.Null(body.Script["ArmorSlot01"]);
        Assert.Null(game.Loose[0].MovedTo);
        Assert.All(game.Stands, s => Assert.False(s.Shown.On));
    }

    /// <summary>By number: light first, then heavy.</summary>
    [Theory]
    [InlineData(0, null)]
    [InlineData(1, "DLC2MKMiraakMask1L")]
    [InlineData(2, "DLC2MKMiraakMask2L")]
    [InlineData(3, "DLC2MKMiraakMask3L")]
    [InlineData(4, "DLC2MKMiraakMask1H")]
    [InlineData(5, "DLC2MKMiraakMask2H")]
    [InlineData(6, "DLC2MKMiraakMask3H")]
    public void The_mask_of_Miraak_that_was_set_down_comes_back(int number, string mask)
    {
        var game = new Game();
        game.Miraak(number);
        game.Visit();
        Assert.Equal(mask == null ? [] : [mask], game.Held);
    }

    /// <summary>A bust does not tell whether it wears its mask: neither is one lost, nor one made.</summary>
    [Theory]
    [InlineData("LA_MaskBust", true)]
    [InlineData("LA_MaskBust", false)]
    [InlineData("dunLabyrinthianMaskBustSCRIPT", true)]
    [InlineData("dunLabyrinthianMaskBustSCRIPT", false)]
    public void The_bust_of_a_priest_gives_back_what_it_wears(string script, bool worn)
    {
        var game = new Game();
        var bust = game.Bust(script, "Volsung", worn);
        game.Visit();
        Assert.Equal(worn ? ["Volsung"] : [], game.Held);
        Assert.False(bust.Worn);
        Assert.Equal(worn, game.Chest.On);
    }

    /// <summary>Two busts of one mask, one of them bare, and the same mask in a barrel.</summary>
    [Fact]
    public void Masks_that_are_alike_are_counted_one_by_one()
    {
        var game = new Game();
        game.Add(28, "barrel").Items.Add("Volsung");
        game.Bust("LA_MaskBust", "Volsung", true);
        game.Bust("LA_MaskBust", "Volsung", false);
        game.Visit();
        Assert.Equal(["Volsung", "Volsung"], game.Held);
    }

    /// <summary>With the unofficial patch, a bust that this patch gave no chest destroys the mask instead of handing it over.</summary>
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    [InlineData(false, 2)]
    public void A_bust_that_destroys_its_mask_loses_none(bool worn, int others)
    {
        var game = new Game();
        var bust = game.Bust("dunLabyrinthianMaskBustSCRIPT", "Volsung", worn);
        bust.Destroys = true;
        game.Add(28, "barrel").Items.AddRange(Enumerable.Repeat("Volsung", others));
        game.Visit();
        Assert.Equal(others + (worn ? 1 : 0), game.Held.Count());
        Assert.False(bust.Worn);
        Assert.False(game.Passage.On);
    }

    /// <summary>It may hold a mask or not: nobody knows, so nothing closes, and the chest gets nothing for free.</summary>
    [Fact]
    public void A_bust_that_does_not_answer_keeps_the_hall_open()
    {
        var game = new Game();
        game.Bust("LA_MaskBust", "Volsung", true).Deaf = true;
        game.Visit();
        Assert.Empty(game.Held);
        Assert.True(game.Passage.On);
        Assert.Contains(game.Said, s => s.Contains("stays open"));
    }

    /// <summary>The unofficial patch keeps the mask of Konahrik in a chest of its own: that one moves, and no second one is made.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void The_mask_of_Konahrik_comes_from_where_it_is(bool? keptByThePatch)
    {
        var game = new Game();
        if (keptByThePatch != null) game.KonahrikChest = new("chest of the unofficial patch");
        if (keptByThePatch == true) game.KonahrikChest.Items.Add("Konahrik");
        game.Konahrik();
        game.Visit();
        Assert.Equal(["Konahrik"], game.Held);
        Assert.Empty(game.KonahrikChest?.Items ?? []);
    }

    [Fact]
    public void An_empty_hall_closes_without_a_chest()
    {
        var game = new Game();
        game.Visit();
        Assert.False(game.Chest.On);
        Assert.False(game.Passage.On);
        Assert.Contains(game.Said, s => s.Contains("is empty"));
    }

    /// <summary>The game answers one question per frame: what the real hall holds must be dealt with in 40 seconds, at 60 frames each.</summary>
    [Fact]
    public void A_visit_takes_less_than_a_minute()
    {
        const int Activators = 675, Containers = 50, Mannequins = 36, Scenery = 250;
        var game = new Game();
        for (int i = 0; i < Activators; i++) game.Add(24, "stand of the castle");
        for (int i = 0; i < Containers; i++) game.Add(28, "barrel");
        for (int i = 0; i < Mannequins; i++) game.Mannequin($"suit {i}");
        for (int i = 0; i < Scenery; i++) game.Loose.Add(new("scenery") { Type = 41, Id = game.Loose[0].Id });
        for (int i = 0; i < 10; i++) game.Drop(41, $"axe {i}");
        game.Visit();
        Assert.Equal(true, game.Move["Done"]);
        Assert.Equal(10, game.BesideTheChest.Count());
        Assert.InRange(game.Frames, Activators, 2400);
    }

    /// <summary>He walked in, saw an empty hall and nothing that says why, and left at once: the door went on leading there.</summary>
    [Fact]
    public void Whoever_walks_in_is_told_to_wait()
    {
        var game = new Game();
        game.Drop(41, "axe");
        game.Drop(41, "bow");
        game.After("MoveTo", game.Leave);
        game.Visit();
        Assert.Contains("I wait here", game.Said[0]);
        Assert.Contains(game.Said, s => s.Contains("I left too early"));
        Assert.Contains(game.Said, s => s.Contains("up the stairs of the main hall"));
        Assert.DoesNotContain(game.Said, s => s.Contains("is empty"));
        game.Said.Clear();
        game.Visit();
        Assert.Contains(game.Said, s => s.Contains("the same door leads to the gallery"));
        Assert.DoesNotContain(game.Said, s => s.Contains("too early"));
        game.Said.Clear();
        game.Visit();
        Assert.Empty(game.Said);
    }

    /// <summary>A line of the screen holds about this much: the rest would run past its edge.</summary>
    [Fact]
    public void Messages_hold_on_a_line() =>
        Assert.All(System.Text.RegularExpressions.Regex.Matches(Game.Source("BSC_HallMove") + Game.Source("BSC_LastVisit") + Game.Source("BSC_GalleryEntrance"), @"Notification\(""([^""]+)""\)").Select(m => m.Groups[1].Value), m => Assert.InRange(m.Length, 1, 105));

    [Fact]
    public void It_runs_once()
    {
        var game = new Game();
        game.Visit();
        game.Drop(41, "laid down since");
        game.Visit();
        Assert.Empty(game.BesideTheChest);
    }

    /// <summary>The door stays as long as the hall is not empty.</summary>
    [Fact]
    public void A_visit_cut_short_is_taken_up_again()
    {
        var game = new Game();
        game.Drop(41, "axe");
        game.Drop(41, "bow");
        game.After("MoveTo", game.Leave);
        game.Visit();
        Assert.Single(game.BesideTheChest);
        Assert.True(game.Passage.On);
        game.Visit();
        Assert.Equal(["axe", "bow"], game.BesideTheChest);
        Assert.False(game.Passage.On);
    }

    /// <summary>He goes out while a bust answers: its mask is his, once, and the hall waits for him.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leaving_while_a_bust_answers_neither_loses_nor_makes_a_mask(bool worn)
    {
        var game = new Game();
        game.Bust("LA_MaskBust", "Volsung", worn);
        game.Bust("LA_MaskBust", "Krosis", true);
        game.After("Activate", game.Leave);
        game.Visit();
        Assert.True(game.Passage.On);
        Assert.Single(game.Held);
        game.Visit();
        Assert.Equal(worn ? ["Krosis", "Volsung"] : ["Krosis"], game.Held);
        Assert.False(game.Passage.On);
    }

    /// <summary>He goes out and comes back at once: the room is attached whenever the script looks, but half of the count was made of nothing.</summary>
    [Fact]
    public void Leaving_and_coming_back_meanwhile_proves_nothing()
    {
        var game = new Game();
        game.After("GetNumRefs", () => game.Move.Call("OnCellDetach"));
        game.Visit();
        Assert.True(game.Passage.On);
        Assert.Equal(false, game.Move["Done"]);
    }

    /// <summary>The save that the game makes on arrival, loaded while the sweep runs: the older sweep stops, the newer one takes over.</summary>
    [Fact]
    public void Two_sweeps_at_once_take_nothing_twice()
    {
        var game = new Game();
        foreach (string item in new[] { "axe", "bow", "mace" }) game.Drop(41, item);
        game.Stand("LA_WeaponHolderScript", "sword");
        game.After("MoveTo", () =>
        {
            game.Move["Busy"] = false; // as after its ten seconds
            game.Move.Call("Loaded");
        });
        game.Visit();
        Assert.Equal(["axe", "bow", "mace"], game.BesideTheChest);
        Assert.Equal(["sword"], game.Held);
        Assert.False(game.Passage.On);
    }

    /// <summary>The door never closes on the player: both ways out are on during the visit and after it, until he is out.</summary>
    [Fact]
    public void Both_ways_out_stay_until_he_has_left()
    {
        var game = new Game();
        game.Drop(41, "axe");
        game.Enter();
        Assert.Equal(true, game.Move["Done"]);
        Assert.True(game.Passage.On);
        Assert.True(game.OtherWayOut.On);
        game.Leave();
        Assert.False(game.Passage.On);
        Assert.False(game.OtherWayOut.On);
    }

    /// <summary>However he came back, by a command or a mod.</summary>
    [Fact]
    public void Whoever_comes_back_to_a_closed_hall_can_leave_it()
    {
        var game = new Game();
        game.Visit();
        game.Enter();
        Assert.True(game.Passage.On);
        Assert.True(game.OtherWayOut.On);
        game.Leave();
        Assert.False(game.Passage.On);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_save_made_inside_empties_the_hall_as_it_loads(bool inside)
    {
        var game = new Game();
        game.Player.Room = inside ? game.Closed : null;
        game.Drop(41, "axe");
        game.Move.Call("Loaded");
        Assert.Equal(inside ? ["axe"] : [], game.BesideTheChest);
        Assert.Equal(inside, game.OtherWayOut.On);
        game.Leave();
        Assert.Equal(!inside, game.Passage.On);
    }

    /// <summary>A new game closes the hall unseen. Whatever does not look like one leaves it open: the game has gone on, the character has grown, or he has the key.</summary>
    [Theory]
    [InlineData(1.33, 0.001, 1, false, false)]
    [InlineData(1.6, 0.001, 1, false, true)]
    [InlineData(1.33, 1.0, 1, false, true)]
    [InlineData(1.33, 0.001, 2, false, true)]
    [InlineData(1.33, 0.001, 1, true, true)]
    [InlineData(214.0, 90.0, 42, true, true)]
    [InlineData(214.0, 90.0, 42, false, true)]
    public void Only_a_new_game_closes_the_hall_unseen(double day, double played, int level, bool owned, bool open)
    {
        var game = new Game { Day = day, Played = played, Level = level, Owned = owned };
        game.Move.Call("OnInit");
        Assert.Equal(open, game.Passage.On);
        Assert.Equal(!open, game.Move["Done"]);
        game.Move.Call("Loaded");
        Assert.Equal(open, game.Passage.On);
    }

    /// <summary>A game that never had this mod, saved in the hall, with what a real one held there: 35 things lying about, 14 dressed mannequins, 4 stands and a chest.</summary>
    [Fact]
    public void A_game_that_never_had_the_mod_loses_nothing()
    {
        var game = new Game { Day = 214, Played = 90, Level = 42, Owned = true };
        for (int i = 0; i < 35; i++) game.Drop(i % 2 == 0 ? 41 : 26, $"thing {i}");
        for (int i = 0; i < 14; i++) game.Mannequin($"suit {i}");
        for (int i = 0; i < 4; i++) game.Stand("LA_ArmorHolderScript", $"shield {i}");
        game.Add(28, "chest").Items.Add("gold");
        game.Player.Room = game.Closed;

        game.Move.Call("OnInit");

        Assert.Equal(35, game.BesideTheChest.Count());
        Assert.Equal(19, game.Held.Count());
        Assert.True(game.Passage.On);
        Assert.True(game.OtherWayOut.On);
        game.Leave();
        Assert.False(game.Passage.On);
    }

    /// <summary>Without SKSE64 the room looks empty, whatever it holds.</summary>
    [Fact]
    public void Without_SKSE_the_hall_stays_open_and_says_why()
    {
        var game = new Game { Skse = 0 };
        game.Drop(41, "axe");
        game.Visit();
        Assert.True(game.Passage.On);
        Assert.Equal(false, game.Move["Done"]);
        Assert.Contains(game.Said, s => s.Contains("SKSE64"));
        game.Skse = 2;
        game.Visit();
        Assert.Equal(["axe"], game.BesideTheChest);
        Assert.False(game.Passage.On);
    }

    /// <summary>A light plugin has FE for number, and three digits of its own: ours places scenery, the others what the player brought.</summary>
    [Theory]
    [InlineData(0xFE001900, true)]
    [InlineData(0xFE002900, false)]
    [InlineData(0xFF000900, true)]
    [InlineData(0x00013900, true)]
    [InlineData(0x80013900, true)]
    [InlineData(0x04013900, false)]
    [InlineData(0x05013900, false)]
    public void What_the_player_brought_is_told_by_its_number(long number, bool brought)
    {
        var game = new Game { LightPatch = unchecked((int)0xFE002800) };
        var piece = new Thing("piece") { Type = 41, Id = unchecked((int)number) };
        game.Loose.Add(piece);
        game.Visit();
        Assert.Equal(brought, piece.MovedTo == game.Chest);
    }

    /// <summary>Every patch that has records of its own is known, by a record that it has. The one of the baths only changes those of others.</summary>
    [Fact]
    public void Every_patch_of_ours_is_known_as_ours()
    {
        string root = Path.Combine(Repository.Scripts, "..", "..", "plugins");
        var known = System.Text.RegularExpressions.Regex.Matches(Game.Source("BSC_LastVisit"), @"= LightOf\(""(\w+)""(?:, 0x(\w+))?\)").ToDictionary(m => m.Groups[1].Value, m => (m.Groups[2].Success ? m.Groups[2].Value : "800").PadLeft(6, '0'));
        foreach (string folder in Directory.GetDirectories(root, "BetterSkystoneCastle-*"))
        {
            string patch = Path.GetFileName(folder)["BetterSkystoneCastle-".Length..];
            var records = Directory.EnumerateFiles(folder, "*.yaml", SearchOption.AllDirectories).SelectMany(File.ReadLines).Where(l => l.Contains("FormKey: ") && l.EndsWith($":BetterSkystoneCastle-{patch}.esp")).ToList();
            if (records.Count == 0) Assert.DoesNotContain(patch, known.Keys);
            else Assert.Contains(records, r => r.Contains($"FormKey: {known[patch]}:"));
        }
    }

    /// <summary>What the script cannot take, whatever the reason, stays there with the door open.</summary>
    [Fact]
    public void What_cannot_be_carried_keeps_the_hall_open()
    {
        var game = new Game();
        game.Drop(41, "stuck").Stuck = true;
        game.Drop(41, "axe");
        game.Visit();
        Assert.True(game.Passage.On);
        Assert.Contains(game.Said, s => s.Contains("stays open"));
        game.Loose.RemoveAll(l => l.Stuck);
        game.Visit();
        Assert.False(game.Passage.On);
    }

    /// <summary>Followers, guests, bodies: all but the mannequins and the player.</summary>
    [Fact]
    public void Nobody_stays_behind()
    {
        var game = new Game();
        var follower = game.Add(43, "follower");
        var guest = game.Add(43, "guest");
        var body = game.Mannequin("cuirass");
        game.Loose.Add(game.Player);
        game.Visit();
        Assert.Equal(game.EntranceRef, follower.MovedTo);
        Assert.Equal(game.EntranceRef, guest.MovedTo);
        Assert.Null(body.MovedTo);
        Assert.Null(game.Player.MovedTo);
        Assert.Empty(guest.Items);
    }

    /// <summary>The gallery and the floors of the former hall share a cell: only what lies on those floors was left behind.</summary>
    [Fact]
    public void The_entrance_only_gathers_what_lies_on_the_former_floors()
    {
        var game = new Game();
        game.Drop(41, "axe of the former hall").Away = 20000;
        game.Drop(41, "axe shown in the gallery").Away = 3000;
        var (left, near) = (game.Add(43, "left behind"), game.Add(43, "near"));
        (left.Away, near.Away) = (20000, 300);
        game.Entrance.Call("OnCellAttach");
        Assert.Equal(["axe of the former hall"], game.BesideTheChest);
        Assert.NotNull(left.MovedTo);
        Assert.Null(near.MovedTo);

        game.Drop(41, "laid down since").Away = 20000;
        game.Entrance.Call("OnCellAttach");
        Assert.Single(game.BesideTheChest);
    }

    /// <summary>Whoever comes in arrives 150 units east of the chest and 20 north of it; the plants begin 320 north.</summary>
    [Fact]
    public void What_is_laid_leaves_the_way_in_clear()
    {
        var game = new Game();
        for (int i = 0; i < 60; i++) game.Drop(41, $"sword {i}").Away = 20000;
        game.Entrance.Call("OnCellAttach");
        var first = game.Loose.Where(l => l.MovedTo == game.Chest).ToArray();
        for (int i = 0; i < 60; i++) game.Drop(41, $"axe {i}");
        game.Visit();
        var laid = game.Loose.Where(l => l.MovedTo == game.Chest).ToArray();
        Assert.Equal((60, 120), (first.Length, laid.Length));
        Assert.Equal(laid.Length, laid.Select(l => l.At).Distinct().Count());
        Assert.All(laid, l => Assert.True(Math.Sqrt(Math.Pow(l.At.X - 150, 2) + Math.Pow(l.At.Y - 20, 2)) > 60 && l.At.Y < 320, $"{l.At}"));
    }

    [Fact]
    public void The_former_floors_are_not_forgotten_when_he_leaves_meanwhile()
    {
        var game = new Game();
        game.Drop(41, "axe").Away = 20000;
        game.After("GetNumRefs", () => game.Entrance.Call("OnCellDetach"));
        game.Entrance.Call("OnCellAttach");
        Assert.Equal(false, game.Entrance["Done"]);
        game.Entrance.Call("OnCellAttach");
        Assert.Equal(["axe"], game.BesideTheChest);
        Assert.Equal(true, game.Entrance["Done"]);
    }

    /// <summary>A stand, a container, a person, or something that lies about.</summary>
    sealed class Thing(string name)
    {
        public string Name => name;
        public List<string> Items { get; } = [];
        public bool On { get; set; } = true;
        public int Type { get; init; }
        public int Id { get; init; } = 0x05000900;
        public object Room { get; set; }
        /// <summary>A bust that takes the mask back without handing it over, or that does nothing. A thing that does not move.</summary>
        public bool Destroys { get; set; }
        public bool Deaf { get; set; }
        public bool Stuck { get; set; }
        /// <summary>From the entrance of the gallery.</summary>
        public double Away { get; set; } = 10;
        public object MovedTo { get; set; }
        /// <summary>From what it was moved to.</summary>
        public (double X, double Y, double Z) At { get; set; }
        public string ScriptName { get; init; }
        public Papyrus.Instance Script { get; set; }
        /// <summary>What a stand of the castle shows while something is set on it.</summary>
        public Thing Shown { get; init; }
        public bool Worn { get; set; }
        public string Mask { get; init; }
    }

    sealed class Game : Papyrus.IHost
    {
        const int Ours = 0x05, Castle = 0x04;
        static readonly string Body = "ScriptName MannequinActivatorSCRIPT\n" + string.Join('\n', Enumerable.Range(1, 10).Select(i => $"Form Property ArmorSlot{i:00} Auto"));

        sealed record Cell;

        public Game()
        {
            Closed = new Cell();
            Move = Read("BSC_HallMove", MoveRef);
            Entrance = Read("BSC_GalleryEntrance", EntranceRef);
            Loose.Add(new("scenery") { Type = 41, Id = (Castle << 24) + 0x20001 });
            Loose[0].Items.Add("scenery of the castle");
        }

        Papyrus.Instance Read(string script, Thing carrier)
        {
            var instance = new Papyrus.Instance([Source("BSC_LastVisit"), Source(script)], this) { ["Chest"] = Chest };
            carrier.Script = instance;
            return instance;
        }

        internal static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc"));

        public object Closed { get; }
        public Thing MoveRef { get; } = new("move");
        public Thing EntranceRef { get; } = new("entrance");
        public Papyrus.Instance Move { get; }
        public Papyrus.Instance Entrance { get; }
        public Thing Chest { get; } = new("chest") { On = false };
        public Thing Passage { get; } = new("passage");
        public Thing OtherWayOut { get; } = new("other way out") { On = false };
        public Thing KonahrikChest { get; set; }
        public int LightPatch { get; init; }
        public int Skse { get; set; } = 2;
        public double Day { get; init; } = 214;
        public double Played { get; init; } = 90;
        public int Level { get; init; } = 42;
        public bool Owned { get; init; } = true;
        public Thing Player { get; } = new("player") { Type = 43 };
        public List<Thing> Loose { get; } = [];
        public List<string> Said { get; } = [];
        /// <summary>What was asked of the game: each question waits for the next frame.</summary>
        public int Frames { get; private set; }
        public IEnumerable<Thing> Stands => Loose.Where(l => l.Shown != null);
        public IEnumerable<string> Held => Chest.Items.Order(StringComparer.Ordinal);
        /// <summary>What was carried as it is.</summary>
        public IEnumerable<string> BesideTheChest => Loose.Where(l => l.MovedTo == Chest).Select(l => l.Name).Order(StringComparer.Ordinal);
        bool attached = true;
        (string Function, Action Then) interruption;

        /// <summary>The script dies there, as one that a loaded game did not bring back: the calls that are left, this one not made. None: it goes on.</summary>
        public int CutAt { get; set; }

        /// <summary>Something that happens during the sweep, once, after the first call of a function.</summary>
        public void After(string function, Action then) => interruption = (function, then);

        public void Enter()
        {
            (attached, Player.Room) = (true, Closed);
            Move.Call("OnCellAttach");
        }

        public void Leave()
        {
            (attached, Player.Room) = (false, null);
            Move.Call("OnCellDetach");
        }

        public void Visit()
        {
            Enter();
            Leave();
        }

        public Thing Add(int type, string name)
        {
            var thing = new Thing(name) { Type = type };
            Loose.Add(thing);
            return thing;
        }

        public Thing Drop(int type, string item)
        {
            var thing = new Thing(item) { Type = type, Id = unchecked((int)0xFF000800) + Loose.Count };
            thing.Items.Add(item);
            Loose.Add(thing);
            return thing;
        }

        public Thing Mannequin(string wears)
        {
            var body = new Thing("mannequin") { Type = 43, ScriptName = "MannequinActivatorSCRIPT", Script = new(Body, this) };
            body.Items.Add(wears);
            body.Script["ArmorSlot01"] = wears;
            Loose.Add(body);
            return body;
        }

        static string Stub(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, "..", "Stubs", script + ".psc"));

        public void Stand(string script, string item, bool placed = true)
        {
            var stand = new Thing(script) { Type = 24, ScriptName = script, Script = new(Stub(script), this), Shown = new("shown " + item) { On = placed } };
            (stand.Script["ClawToPlace"], stand.Script["isPlaced"]) = (item, placed);
            Loose.Add(stand);
        }

        public void Miraak(int number)
        {
            var stand = new Thing("Miraak") { Type = 24, ScriptName = "LA_DBMaskHolderScript", Script = new(Stub("LA_DBMaskHolderScript"), this), Shown = new("shown mask") { On = number > 0 } };
            foreach (string mask in from kind in "LH" from level in "123" select $"DLC2MKMiraakMask{level}{kind}") stand.Script[mask] = mask;
            stand.Script["isPlaced"] = number;
            Loose.Add(stand);
        }

        public Thing Bust(string script, string mask, bool worn)
        {
            var bust = new Thing(script) { Type = 24, ScriptName = script, Mask = mask, Worn = worn, Script = new($"ScriptName {script}\nArmor Property myMask Auto", this) };
            bust.Script["myMask"] = mask;
            Loose.Add(bust);
            return bust;
        }

        public void Konahrik()
        {
            var stand = new Thing("Konahrik") { Type = 24, ScriptName = "dunLabyrinthianUltraMaskBustSCRIPT", Script = new("ScriptName dunLabyrinthianUltraMaskBustSCRIPT\nArmor Property ArmorDragonPriestMaskUltraHelmet Auto\nBool Property placed Auto", this), Shown = new("shown mask") };
            (stand.Script["ArmorDragonPriestMaskUltraHelmet"], stand.Script["placed"]) = ("Konahrik", true);
            Loose.Add(stand);
        }

        // What was carried to the gallery is no longer in the room.
        IEnumerable<Thing> OfType(object type) => attached && Skse > 0 ? Loose.Where(l => l.Type == (int)type && l.MovedTo == null) : [];

        public object Cast(object value, string type) => value switch
        {
            Thing thing when type == "ObjectReference" || type == "Form" => thing,
            Thing thing when type == "Actor" => thing.Type == 43 ? thing : null,
            Thing thing when type is "BSC_HallMove" || type.EndsWith("Script", StringComparison.OrdinalIgnoreCase) || type == "LA_MaskBust" => string.Equals(thing.ScriptName, type, StringComparison.OrdinalIgnoreCase) ? thing.Script : null,
            _ => value,
        };

        Thing Owner(Papyrus.Instance script) => Loose.Append(MoveRef).Append(EntranceRef).Single(t => t.Script == script);

        public object Call(object target, string function, object[] arguments)
        {
            if (CutAt > 0 && --CutAt == 0) throw new Cut();
            var answer = Answer(target, function, arguments);
            Frames++;
            if (interruption.Function != function) return answer;
            var then = interruption.Then;
            interruption = default;
            then();
            return answer;
        }

        object Answer(object target, string function, object[] arguments)
        {
            if (target is Papyrus.Instance scripted) target = Owner(scripted);
            var thing = target as Thing;
            var other = arguments.FirstOrDefault() is Papyrus.Instance given ? Owner(given) : arguments.FirstOrDefault();
            switch (target, function)
            {
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"):
                    return (int)arguments[0] switch { (int)HallMoveWriter.PassageId => Passage, (int)HallMoveWriter.MoveId => MoveRef, (int)HallMoveWriter.VisitId => OtherWayOut, (int)GalleryWriter.EntranceId => EntranceRef,
                        0x03B9F3 => KonahrikChest, 0x800 or 0x804 => LightPatch != 0 && (string)arguments[1] == "BetterSkystoneCastle-GoldenEggs.esp" ? new Thing("patch") { Id = LightPatch } : null, 0x3EEDE2 => new Thing("castle") { Id = (Castle << 24) + 0x3EEDE2 }, var id => throw new NotSupportedException($"{id:X}") };
                case (Papyrus.Library { Name: "BSC_Hall" }, "PluginName"): return "BetterSkystoneCastle.esp";
                case (Papyrus.Library { Name: "BSC_HallMove" }, _): return Move.Call(function, arguments);
                case (Papyrus.Library { Name: "Game" }, "GetRealHoursPassed"): return Played;
                case (Papyrus.Library { Name: "Utility" }, "GetCurrentGameTime"): return Day;
                case (Papyrus.Library { Name: "Utility" }, "Wait"): return null;
                case (Papyrus.Library { Name: "SKSE" }, "GetVersion"): return Skse;
                case (Papyrus.Library { Name: "BSC_Castle" }, "IsOwned"): return Owned;
                case (Papyrus.Library { Name: "Debug" }, "Notification"): Said.Add((string)arguments[0]); return null;
                case (Cell, "IsAttached"): return attached;
                case (Cell, "GetNumRefs"): return OfType(arguments[0]).Count();
                case (Cell, "GetNthRef"): return OfType(arguments[1]).ElementAtOrDefault((int)arguments[0]);
                case (Thing, "GetParentCell"): return thing == Player ? Player.Room : Closed;
                case (Thing, "GetNumItems"): return thing.Items.Count;
                case (Thing, "GetFormID"): return thing.Id;
                case (Thing, "IsDisabled"): return !thing.On;
                case (Thing, "IsDeleted"): return false;
                case (Thing, "Enable" or "Disable" or "DisableNoWait"): thing.On = function == "Enable"; return null;
                case (Thing, "GetLevel"): return Level;
                case (Thing, "SetMotionType"): return null;
                case (Thing, "RegisterForSingleUpdate"): thing.Script.Call("OnUpdate"); return null;
                case (Thing, "GetLinkedRef"): return thing.Shown;
                case (Thing, "GetDistance"): return thing.Away;
                case (Thing, "MoveTo"):
                    Assert.Null(thing.MovedTo);
                    if (!thing.Stuck) thing.MovedTo = other;
                    if (arguments.Length > 3) thing.At = (Convert.ToDouble(arguments[1]), Convert.ToDouble(arguments[2]), Convert.ToDouble(arguments[3]));
                    return null;
                case (Thing, "GetItemCount"): return thing.Items.Count(i => Equals(i, arguments[0]));
                case (Thing, "RemoveItem"):
                    for (int i = 0; i < (int)arguments[1]; i++) Assert.True(thing.Items.Remove((string)arguments[0]), $"no {arguments[0]} to take");
                    if (arguments.Length > 3) ((Thing)arguments[3]).Items.Add((string)arguments[0]);
                    return null;
                case (Thing, "RemoveAllItems"):
                    ((Thing)arguments[0]).Items.AddRange(thing.Items);
                    thing.Items.Clear();
                    return null;
                case (Thing, "Activate"):
                    // As dunLabyrinthianMaskBustSCRIPT does, whoever activates it.
                    var hand = (Thing)other;
                    if (thing.Deaf) return false;
                    if (thing.Worn && thing.Destroys) { }
                    else if (thing.Worn) hand.Items.Add(thing.Mask);
                    else if (!hand.Items.Remove(thing.Mask)) return false;
                    thing.Worn = !thing.Worn;
                    return true;
                case (Thing, "AddItem"): thing.Items.AddRange(Enumerable.Repeat((string)arguments[0], (int)arguments[1])); return null;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
