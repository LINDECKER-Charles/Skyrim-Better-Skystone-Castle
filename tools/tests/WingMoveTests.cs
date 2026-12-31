using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace CastleTests;

/// <summary>What the player left lying about in the crafting wing of 1.0, once it is rebuilt with new walls: played on the text of the real scripts.</summary>
public class WingMoveTests
{
    static readonly WingWriter.Shell Shell = WingWriter.Shell.Read();
    static readonly (double X, double Y, double Z) Arrival = (Shell.Move.Arrival[0], Shell.Move.Arrival[1], Shell.Move.Arrival[2]);

    /// <summary>What lies in the smithy, the enchanting room, the kitchen and the middle of the sorting hall of 1.0.</summary>
    static Game Furnished()
    {
        var game = new Game();
        game.Drop(41, "axe", 9728, 8704, 0);
        game.Drop(27, "book", 6144, 8704, 0);
        game.Drop(32, "gold", 7400, 9900, 64);
        game.Drop(26, "ring", 8192, 8704, 0);
        return game;
    }

    static readonly string[] Everything = ["axe", "book", "gold", "ring"];

    [Fact]
    public void What_lay_about_is_by_the_entrance()
    {
        var game = Furnished();
        game.Visit();
        Assert.Equal(Everything, game.Laid);
        Assert.Equal(true, game.Move["Done"]);
        Assert.Equal("What lay about in the crafting wing is by the entrance of the sorting hall.", Assert.Single(game.Said));
        Assert.Equal(4, game.Things.Where(t => game.Laid.Contains(t.Name)).Select(t => t.At).Distinct().Count());
        Assert.False(game.Scenery.Moved);
    }

    [Fact]
    public void It_works_once()
    {
        var game = Furnished();
        game.Visit();
        var later = game.Drop(41, "bow", 8704, 9216, 0);
        game.Visit();
        Assert.False(later.Moved);
        Assert.Single(game.Said);
    }

    [Fact]
    public void Whoever_left_nothing_there_hears_nothing()
    {
        var game = new Game();
        game.Visit();
        Assert.Empty(game.Said);
        Assert.Equal(true, game.Move["Done"]);
    }

    /// <summary>The move dies at each of its calls in turn: nothing goes into anything, so each thing is where it was or by the entrance, and the next visit ends the work.</summary>
    [Fact]
    public void A_move_that_dies_anywhere_loses_nothing()
    {
        var whole = Furnished();
        whole.Visit();
        for (int call = 1; call <= whole.Calls; call++)
        {
            var game = Furnished();
            game.CutAt = call;
            Assert.Throws<Game.Cut>(game.Visit);
            Assert.Equal(Everything, game.Things.Where(t => t.On).Select(t => t.Name).Intersect(Everything).Order());
            game.CutAt = 0;
            game.Visit();
            Assert.Equal(Everything, game.Laid);
        }
    }

    [Fact]
    public void Leaving_in_the_middle_is_taken_up_again()
    {
        var game = Furnished();
        game.After("MoveTo", () => game.Leave());
        game.Visit();
        Assert.Equal(false, game.Move["Done"]);
        game.Visit();
        Assert.Equal(Everything, game.Laid);
        Assert.Equal(2, game.Said.Count);
    }

    /// <summary>A save made inside: he may stand where a wall is now.</summary>
    [Fact]
    public void Whoever_loads_inside_stands_at_the_entrance_again()
    {
        var game = Furnished();
        game.Inside = true;
        game.Move.Call("Loaded");
        Assert.Equal(Arrival, game.Player.At);
        Assert.Equal(Everything, game.Laid);

        game.Player.At = (6144, 8704, 0);
        game.Move.Call("Loaded");
        Assert.Equal((6144, 8704, 0), game.Player.At); // once is enough
    }

    /// <summary>As long as something is left to carry, each load goes on with it, and leaves him where he saved: he walked there in the rooms of today.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void A_move_that_is_not_done_takes_him_to_the_entrance_once(bool firstLoadInside)
    {
        var game = Furnished();
        game.Drop(41, "bow", 8704, 9216, 0).Undrawn = true;
        game.Inside = firstLoadInside;
        if (!firstLoadInside) game.Player.At = (-9000, 0, 0);
        game.Move.Call("Loaded");
        Assert.Equal(firstLoadInside ? Arrival : (-9000, 0, 0), game.Player.At);
        Assert.Equal(false, game.Move["Done"]);

        (game.Inside, game.Player.At) = (true, (6144, 8704, 0));
        game.Move.Call("Loaded");
        Assert.Equal((6144, 8704, 0), game.Player.At);
        Assert.Equal(Everything, game.Laid); // and the move goes on
    }

    /// <summary>The room may tell the script that he is there before the load does: he still leaves the wall he saved in.</summary>
    [Fact]
    public void A_visit_that_begins_before_the_load_is_heard_of_changes_nothing()
    {
        var game = Furnished();
        game.Drop(41, "bow", 8704, 9216, 0).Undrawn = true;
        game.Visit();
        Assert.Equal(true, game.Move["Posted"]);
        (game.Inside, game.Player.At) = (true, (6144, 8704, 0));
        game.Move.Call("Loaded");
        Assert.Equal(Arrival, game.Player.At);
    }

    [Fact]
    public void Whoever_loads_elsewhere_stays_there()
    {
        var game = Furnished();
        game.Player.At = (-9000, 0, 0);
        game.Move.Call("Loaded");
        Assert.Equal((-9000, 0, 0), game.Player.At);
        Assert.Empty(game.Laid);
    }

    [Fact]
    public void People_come_to_the_entrance_and_mannequins_stay()
    {
        var game = new Game();
        var (follower, body) = (game.Person("follower", 9728, 9728, 0), game.Person("mannequin", 9216, 10240, 0));
        body.IsMannequin = true;
        game.Visit();
        Assert.Equal(Arrival, follower.At);
        Assert.False(body.Moved);
    }

    /// <summary>The apothecary's stall in 1.0.1, where a save keeps him, and the one of today.</summary>
    static readonly (double X, double Y, double Z) Former = (7174, 9868, 0), Stall = (6776, 9755, 0);

    [Fact]
    public void A_keeper_goes_to_his_post_and_a_follower_to_the_entrance()
    {
        var game = new Game();
        var follower = game.Person("follower", 9728, 9728, 0);
        var keeper = game.Keeper(1, Former, Stall);
        game.Visit();
        Assert.Equal(Stall, keeper.At);
        Assert.Equal(1, keeper.Told);
        Assert.Equal(Arrival, follower.At);
    }

    /// <summary>He leaves as soon as the keeper is sent: the move is not done, and the keeper is at his post all the same.</summary>
    [Fact]
    public void A_keeper_is_never_sent_to_the_entrance()
    {
        var game = new Game();
        var keeper = game.Keeper(1, Former, Stall);
        game.After("EvaluatePackage", () => game.Leave());
        game.Visit();
        Assert.Equal(Stall, keeper.At);
    }

    /// <summary>His save of 2026-12-31: the move was never done, five merchants of six stood where their stalls used to be. The next load puts everyone at his post, wherever the player is,
    /// and only once: afterwards their packages keep them there.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void A_load_puts_every_keeper_at_his_post_once(bool done)
    {
        var game = new Game();
        game.Move["Done"] = done;
        var stalls = Enumerable.Range(0, 7).Select(i => (X: 6000.0 + 300 * i, Y: 9000.0, Z: 0.0)).ToList();
        var keepers = stalls.Select((stall, i) => game.Keeper(i, Former, stall)).ToList();
        var follower = game.Person("follower", Arrival.X, Arrival.Y, Arrival.Z);
        game.Player.At = (-9000, 0, 0);
        game.Move.Call("Loaded");
        Assert.Equal(stalls, keepers.Select(k => k.At));
        Assert.All(keepers, k => Assert.Equal(1, k.Told));
        Assert.Equal(Arrival, follower.At);
        Assert.Equal(true, game.Move["Posted"]);

        keepers[0].At = Arrival;
        game.Move.Call("Loaded");
        game.Visit();
        Assert.Equal(Arrival, keepers[0].At);
        Assert.Empty(game.Said);
    }

    /// <summary>A keeper the game does not find, as with a plugin older than the script, leaves the others to go to their posts.</summary>
    [Fact]
    public void A_missing_keeper_stops_nobody()
    {
        var game = new Game();
        var keeper = game.Keeper(3, Former, (9189, 10392, 0));
        game.Move.Call("Loaded");
        Assert.Equal((9189, 10392, 0), keeper.At);
        Assert.Equal(true, game.Move["Posted"]);
    }

    /// <summary>His save of 2026-12-31: the cart and the fence had let go of 78 pieces and put them into bins. Each visit pulled some of them out again, on the floor by the entrance, and the
    /// move was never done.</summary>
    [Fact]
    public void What_went_into_a_bin_stays_there()
    {
        var game = Furnished();
        var stored = Enumerable.Range(0, 78).Select(i => game.DropInto("BSC_BinHeavyArmorRef", i % 2 == 0 ? 26 : 41, $"stored {i}", 8200, 8300, -370)).ToList();
        game.Visit();
        Assert.All(stored, s => Assert.Equal(("BSC_BinHeavyArmorRef", false), (s.PutInto, s.Moved)));
        Assert.Equal(Everything, game.Laid);
        Assert.Equal(true, game.Move["Done"]);

        var later = game.Drop(41, "bow", 8704, 9216, 0);
        game.Visit();
        Assert.False(later.Moved);
    }

    /// <summary>What the game has not drawn yet is neither moved nor forgotten: the next visit carries it.</summary>
    [Fact]
    public void A_piece_that_is_not_drawn_yet_waits_for_the_next_visit()
    {
        var game = Furnished();
        var late = game.Drop(41, "bow", 8704, 9216, 0);
        late.Undrawn = true;
        game.Visit();
        Assert.False(late.Moved);
        Assert.Equal(false, game.Move["Done"]);
        late.Undrawn = false;
        game.Visit();
        Assert.True(late.Moved);
        Assert.Equal(true, game.Move["Done"]);
    }

    [Fact]
    public void Without_SKSE_nothing_moves_and_it_says_so()
    {
        var game = Furnished();
        game.Skse = 0;
        game.Visit();
        Assert.Empty(game.Laid);
        Assert.Contains("SKSE64", Assert.Single(game.Said));
        game.Skse = 2;
        game.Visit();
        Assert.Equal(Everything, game.Laid);
    }

    [Fact]
    public void Its_messages_hold_on_a_line() =>
        Assert.All(System.Text.RegularExpressions.Regex.Matches(Game.Source("BSC_WingMove"), @"Notification\(""([^""]+)""\)").Select(m => m.Groups[1].Value), text => Assert.InRange(text.Length, 1, 100));

    /// <summary>The square that the script spares is the one that the works leave free.</summary>
    [Fact]
    public void The_script_spares_the_square_of_the_works() =>
        Assert.Contains($"East > {WingMoveWriter.Box:0}.0 || North < 0.0 || North > {WingMoveWriter.Box:0}.0", Game.Source("BSC_WingMove"));

    /// <summary>Where things are laid, a hundred of them: in the square, inside the round tower of the sorting hall, out of the way of whoever comes in, and on no piece of the wing
    /// but a rug.</summary>
    [Fact]
    public void What_is_laid_lies_on_free_floor_of_the_box()
    {
        var game = new Game();
        for (int i = 0; i < 100; i++) game.Drop(41, $"sword {i:000}", 9728, 8704, 0);
        game.Visit();
        var laid = game.Things.Where(t => t.Name.StartsWith("sword", StringComparison.Ordinal)).Select(t => t.At).ToList();
        Assert.Equal(100, laid.Distinct().Count());
        var (corner, tower) = (Shell.Move.Laid, Shell.Rooms["sorting"]);
        // Only the dressing can take the floor: a piece of the shell is architecture, placed at the middle of the room it closes, on the floor it brings.
        var pieces = WingWriter.ReadRooms().SelectMany(r => r.Pieces)
            .Where(p => p.At[2] is > -20 and < 100 && !p.Key.Contains("rug", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.All(laid, at =>
        {
            Assert.InRange(at.X - corner[0], 10, WingMoveWriter.Box - 10);
            Assert.InRange(at.Y - corner[1], 10, WingMoveWriter.Box - 10);
            Assert.True(Math.Sqrt(Math.Pow(at.X - tower[0] * 512.0, 2) + Math.Pow(at.Y - tower[1] * 512.0, 2)) < 768, $"{at} is out of the tower");
            Assert.True(Math.Sqrt(Math.Pow(at.X - Arrival.X, 2) + Math.Pow(at.Y - Arrival.Y, 2)) > 128, $"{at} is in the way of whoever comes in");
            Assert.DoesNotContain(pieces, p => Math.Abs(p.At[0] - at.X) < 60 && Math.Abs(p.At[1] - at.Y) < 60);
        });
    }

    sealed class Game() : LooseMoveGame("BSC_WingMove", WingMoveWriter.MoveId, Arrival, (Shell.Move.Laid[0], Shell.Move.Laid[1], Shell.Move.Laid[2]))
    {
        /// <summary>The numbers that the script looks up, in the order of <see cref="WingMoveWriter.Keepers"/>.</summary>
        static readonly IReadOnlyList<uint> KeeperIds = new ScriptSources(Repository.Scripts).LookedUpIn(WingMoveWriter.Script, "Keepers"),
            PostIds = new ScriptSources(Repository.Scripts).LookedUpIn(WingMoveWriter.Script, "Posts");

        readonly Dictionary<int, Thing> found = [];

        /// <param name="index">In <see cref="WingMoveWriter.Keepers"/>. The game finds no other keeper, and no other post.</param>
        public Thing Keeper(int index, (double X, double Y, double Z) at, (double X, double Y, double Z) stall)
        {
            var (id, post) = ((int)KeeperIds[index], (int)PostIds[index]);
            found[post] = new Thing($"post {index}") { Id = Ours + post, At = stall };
            return found[id] = Person(WingMoveWriter.Keepers[index], at.X, at.Y, at.Z, Ours + id);
        }

        protected override bool Answers(object target, string function, object[] arguments, out object answer)
        {
            switch (target, function)
            {
                case (Papyrus.Library { Name: "BSC_Hall" }, "PluginName"): answer = "BetterSkystoneCastle.esp"; return true;
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile") when (string)arguments[1] == "BetterSkystoneCastle.esp" && KeeperIds.Concat(PostIds).Contains((uint)(int)arguments[0]):
                    answer = found.GetValueOrDefault((int)arguments[0]);
                    return true;
                default: answer = null; return false;
            }
        }
    }
}

/// <summary>What the audit says of the move, as the works write it, then one defect at a time.</summary>
public class WingMoveAuditTests
{
    readonly MiniCastle castle = new();
    readonly Cell room;

    public WingMoveAuditTests()
    {
        room = castle.Builder.AddCell("CraftingWing", Rooms.Crafting.Cell, "Crafting Wing", castle.Hall);
        new WingMoveWriter(castle.Builder, room).Write(new([0, -500, 0], [100, -400, 0]));
        var ids = new ScriptSources(Repository.Scripts).LookedUpIn(WingMoveWriter.Script, "Keepers");
        for (int i = 0; i < WingMoveWriter.Keepers.Count; i++) room.Persistent.Add(Keeper(WingMoveWriter.Keepers[i], ids[i], i));
        new PostWriter(castle.Builder, room).Write();
    }

    PlacedNpc Keeper(string editorId, uint id, int number)
    {
        var npc = new Npc(new FormKey(castle.Main.ModKey, 0x01F000 + (uint)number), SkyrimRelease.SkyrimSE) { EditorID = $"Npc{number}" };
        npc.Packages.Add(StayAtEditorLocation);
        if (!castle.Main.Npcs.ContainsKey(npc.FormKey)) castle.Main.Npcs.Add(npc);
        var person = new PlacedNpc(new FormKey(castle.Main.ModKey, id), SkyrimRelease.SkyrimSE)
        {
            EditorID = editorId, MajorRecordFlagsRaw = 0x400, Placement = new Placement { Position = new(300 * number, 200, 0), Rotation = new(0, 0, number) },
        };
        person.Base.SetTo(npc.FormKey);
        return person;
    }

    static readonly IFormLinkGetter<IPackageGetter> StayAtEditorLocation = FormKey.Factory("025BFC:Skyrim.esm").ToLink<IPackageGetter>();

    PlacedNpc Fence => room.Persistent.OfType<PlacedNpc>().Single(p => p.EditorID == FenceWriter.PersonId);

    Package PackageOf(PlacedNpc person) => castle.Main.Packages[castle.Main.Npcs[person.Base.FormKey].Packages.Single().FormKey];

    PlacedObject Move => castle.Main.EnumerateMajorRecords<PlacedObject>().Single(p => p.FormKey.ID == WingMoveWriter.MoveId);

    IReadOnlyList<string> Problems()
    {
        var report = new Report();
        WingMoveChecks.Run(castle.Set(), report);
        return report.Problems;
    }

    [Fact]
    public void What_the_works_write_has_no_problem() => Assert.Empty(Problems());

    [Fact]
    public void Nobody_gathers_what_lies_about()
    {
        Move.VirtualMachineAdapter = null;
        Assert.Contains("0 references carry BSC_WingMove", Assert.Single(Problems()));
    }

    [Fact]
    public void Two_gather_it()
    {
        var other = castle.Builder.Place(room, "other", PluginBuilder.Heading, default, default, persistent: true);
        other.VirtualMachineAdapter = Move.VirtualMachineAdapter.DeepCopy();
        Assert.Contains("2 references carry BSC_WingMove", Assert.Single(Problems()));
    }

    [Fact]
    public void The_script_looks_elsewhere()
    {
        var other = castle.Builder.Place(room, "other", PluginBuilder.Heading, default, default, persistent: true);
        (other.VirtualMachineAdapter, Move.VirtualMachineAdapter) = (Move.VirtualMachineAdapter, null);
        Assert.Contains("is not where BSC_WingMove looks for it", Assert.Single(Problems()));
    }

    [Fact]
    public void A_keeper_that_is_gone()
    {
        room.Persistent.Remove(room.Persistent.Single(p => p.EditorID == FenceWriter.PersonId));
        Assert.Contains($"{FenceWriter.PersonId} is no person kept in", Assert.Single(Problems()));
    }

    /// <summary>The fence of an earlier replay, under another number: the script would send him to the entrance.</summary>
    [Fact]
    public void A_keeper_that_the_script_does_not_look_up()
    {
        room.Persistent.Remove(Fence);
        room.Persistent.Add(Keeper(FenceWriter.PersonId, 0x02FF00, WingMoveWriter.Keepers.Count - 1));
        Assert.Contains($"does not look up {FenceWriter.PersonId}", Assert.Single(Problems()));
    }

    /// <summary>As they were until 2026-12-31: <c>DefaultStayAtEditorLocation</c>, which means the place that a save remembers.</summary>
    [Fact]
    public void A_keeper_who_stays_where_the_save_first_met_him()
    {
        var npc = castle.Main.Npcs[Fence.Base.FormKey];
        npc.Packages.Clear();
        npc.Packages.Add(StayAtEditorLocation);
        Assert.Contains($"{FenceWriter.PersonId} does not keep to his post", Assert.Single(Problems()));
    }

    [Fact]
    public void A_keeper_who_wanders_about_his_post()
    {
        PackageOf(Fence).Data.Values.OfType<PackageDataLocation>().Single().Location.Radius = 500;
        Assert.Contains($"{FenceWriter.PersonId} does not keep to his post", Assert.Single(Problems()));
    }

    [Fact]
    public void A_keeper_who_leaves_his_post_at_night()
    {
        PackageOf(Fence).ScheduleHour = 8;
        Assert.Contains($"{FenceWriter.PersonId} does not keep to his post", Assert.Single(Problems()));
    }

    [Fact]
    public void A_keeper_whose_post_is_gone()
    {
        room.Persistent.Remove(room.Persistent.Single(p => p.FormKey.ID == PostWriter.FirstId));
        Assert.Contains($"{WingMoveWriter.Keepers[0]} has no post", Assert.Single(Problems()));
    }

    [Fact]
    public void A_stall_that_moved_without_its_post()
    {
        Fence.Placement.Position += new Noggog.P3Float(64, 0, 0);
        Assert.Contains($"of {FenceWriter.PersonId} is not where he stands", Assert.Single(Problems()));
    }

    /// <summary>What the game reads to keep someone in place: the vanilla package of the same use (C00JorrvaskrFightBrillStayPut), on his marker.</summary>
    [Fact]
    public void His_package_is_the_one_of_the_game_on_his_marker()
    {
        var package = PackageOf(Fence);
        Assert.Equal(FormKey.Factory("016FAA:Skyrim.esm"), package.PackageTemplate.FormKey);
        Assert.Equal([0, 2, 4], package.Data.Keys.Select(k => (int)k).Order());
        var place = Assert.IsType<PackageDataLocation>(package.Data[0]).Location;
        Assert.Equal((0u, PostWriter.FirstId + 6), (place.Radius, Assert.IsType<LocationTarget>(place.Target).Link.FormKey.ID));
    }

    [Fact]
    public void Things_laid_nowhere()
    {
        MiniCastle.Give(Move, "Chest", FormKey.Factory("000801:Skyrim.esm"));
        Assert.Contains("has no place in its room", Assert.Single(Problems()));
    }

    [Fact]
    public void Things_laid_at_a_place_that_is_not_kept()
    {
        var place = room.Persistent.OfType<PlacedObject>().Single(p => p.EditorID == "BSC_CraftingWingLaid");
        room.Persistent.Remove(place);
        place.MajorRecordFlagsRaw &= ~0x400;
        room.Temporary.Add(place);
        Assert.Contains("has no place in its room", Assert.Single(Problems()));
    }
}
