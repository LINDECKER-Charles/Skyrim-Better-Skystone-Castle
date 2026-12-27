using CastleAudit;
using CastleScenery;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>What the audit says of the rooms of the hall that may close, one defect at a time, on what the real writer placed.</summary>
public class HallRoomsAuditTests
{
    readonly MiniCastle castle = new();
    readonly MiniHall hall;

    public HallRoomsAuditTests() => hall = new(castle);

    IReadOnlyList<string> Problems(Action<PluginSet, Report> check = null)
    {
        var report = new Report();
        (check ?? HallRoomsChecks.Run)(castle.Set(), report);
        return report.Problems;
    }

    void Finds(string text) => Assert.Contains(Problems(), p => p.Contains(text));

    /// The checks of the visits.
    void Sees(string text) => Assert.Contains(Problems(VisitChecks.Run), p => p.Contains(text));

    static void Move(PlacedObject piece, float x, float y) => piece.Placement.Position += new P3Float(x, y, 0);

    static void Hide(PlacedObject piece) => piece.MajorRecordFlagsRaw |= 0x800;

    [Fact]
    public void What_the_writer_places_has_no_problem()
    {
        Assert.Empty(Problems());
        Assert.Empty(Problems(VisitChecks.Run));
    }

    [Fact]
    public void A_castle_without_these_rooms_has_no_problem()
    {
        var report = new Report();
        HallRoomsChecks.Run(new MiniCastle().Set(), report);
        Assert.Empty(report.Problems);
    }

    // ---- What the script finds

    [Fact]
    public void A_script_that_would_not_run()
    {
        Hide(hall.Reference);
        Finds("its script would not run");
    }

    [Fact]
    public void Rooms_out_of_order()
    {
        var rooms = hall.List("BSC_HallRooms").Items;
        (rooms[0], rooms[1]) = (rooms[1], rooms[0]);
        Finds("the rooms of the hall are not in the order of the plan");
        Finds("the marker of the room");
    }

    [Fact]
    public void Doorways_out_of_order()
    {
        var doorways = hall.List("BSC_HallDoorways").Items;
        (doorways[0], doorways[1]) = (doorways[1], doorways[0]);
        Finds("the doorways of the hall are not in the order of the plan");
        Finds("the marker of the doorway");
    }

    [Theory]
    [InlineData("BSC_HallVisited")]
    [InlineData("BSC_HallLayers")]
    [InlineData("BSC_HallPairs")]
    [InlineData("BSC_HallPairs_west")]
    public void A_list_that_lost_something(string list)
    {
        hall.List(list).Items.RemoveAt(0);
        Assert.Contains("side by side", Assert.Throws<InvalidOperationException>(() => Problems()).Message);
        Assert.Contains(castle.Problems(), p => p.Contains("the check of the rooms of the hall stopped"));
    }

    [Fact]
    public void A_list_that_another_one_took_the_place_of()
    {
        var other = castle.Builder.FormList("Other", "BSC_OtherRooms", hall.List("BSC_HallRooms").Items.Select(i => i.FormKey).ToList());
        MiniCastle.Give(hall.Reference, "Rooms", other);
        Finds("Rooms of BSC_HallRooms is");
    }

    [Fact]
    public void A_room_that_guests_avoid_at_first()
    {
        ((GlobalShort)castle.Main.Globals.Single(g => g.EditorID == "BSC_HallShows_west")).Data = 0;
        Finds("does not start at 1");
    }

    [Fact]
    public void No_chest_for_what_is_left_behind()
    {
        MiniCastle.Give(hall.Reference, "Chest", MiniCastle.Gravel);
        Finds("has no chest");
    }

    // ---- The markers

    [Theory]
    [InlineData("BSC_HallRoom_west")]
    [InlineData("BSC_HallDoorway_court_west")]
    public void A_marker_that_starts_off(string marker)
    {
        Hide(hall.Placed(marker));
        Finds("starts off");
    }

    [Theory]
    [InlineData("BSC_HallRoom_west")]
    [InlineData("BSC_HallPair_west_HallOn")]
    public void A_marker_that_follows_another(string marker)
    {
        hall.Placed(marker).EnableParent = PluginBuilder.Follow(hall.On.FormKey);
        Finds("is not a persistent XMarker that follows nothing");
    }

    [Theory]
    [InlineData("BSC_HallPair_west_HallOn", true)]
    [InlineData("BSC_HallPair_west_HallOff", false)]
    public void A_pair_that_does_not_start_as_its_layer(string marker, bool off)
    {
        if (off) Hide(hall.Placed(marker));
        else hall.Placed(marker).MajorRecordFlagsRaw &= ~0x800;
        Finds("does not start as");
    }

    [Fact]
    public void Two_pairs_for_one_layer()
    {
        var layers = hall.List("BSC_HallLayers_west").Items;
        layers[1] = layers[0];
        Finds("2 markers stand for");
    }

    // ---- What the player fills

    /// The collection of the dolls, and what it places in the hall: a chest that shows what it holds, or a plain one.
    IReadOnlyList<string> WithChest(string patch, P3Float at, string script = "BSC_CollectionVault", float turn = 90)
    {
        var plugin = PatchOf(patch);
        var box = new Container(new FormKey(plugin.ModKey, 0x801), SkyrimRelease.SkyrimSE) { EditorID = "BSC_TEST_ChestBase" };
        plugin.Containers.Add(box);
        var chest = new PlacedObject(new FormKey(plugin.ModKey, 0x800), SkyrimRelease.SkyrimSE) { EditorID = "BSC_TEST_Chest", Placement = new Placement { Position = at, Rotation = new(0, 0, turn * MathF.PI / 180) }, VirtualMachineAdapter = script == null ? null : Scripts.Attach(script) };
        chest.Base.SetTo(box);
        return With(plugin, chest);
    }

    static SkyrimMod PatchOf(string patch) => new(ModKey.FromFileName($"BetterSkystoneCastle-{patch}.esp"), SkyrimRelease.SkyrimSE);

    IReadOnlyList<string> With(SkyrimMod plugin, PlacedObject piece)
    {
        var cell = MiniCastle.AddCell(plugin, new Cell(castle.Hall.FormKey, SkyrimRelease.SkyrimSE) { EditorID = castle.Hall.EditorID, Flags = castle.Hall.Flags });
        cell.Persistent.Add(piece);
        var small = castle.Set();
        var report = new Report();
        HallRoomsChecks.Run(new PluginSet(small.Masters, [.. small.Ours, plugin], small.Sources), report);
        return report.Problems;
    }

    /// The passage between the dolls and Lovecraft, further from both rooms than anything that belongs to one.
    static P3Float DeepPassage => MiniCastle.Here + new P3Float(-1522, 796, 0);

    [Fact]
    public void The_chest_of_a_collection_stands_in_its_own_room() => Assert.Empty(WithChest("HearthfireDolls", hall.MiddleOf("west")));

    [Fact]
    public void The_chest_of_a_collection_shows_its_lock_to_who_comes_in() =>
        Assert.Contains("turns its back to whoever comes into the room west", Assert.Single(WithChest("HearthfireDolls", hall.MiddleOf("west"), turn: 270)));

    [Fact]
    public void Any_chest_may_stand_where_nothing_closes() => Assert.Empty(WithChest("HearthfireDolls", hall.MiddleOf("court"), null));

    [Theory]
    [InlineData("HearthfireDolls", "east", "BSC_CollectionVault")] // of another collection
    [InlineData("HearthfireDolls", "west", null)]                  // shows nothing: no register gives back what is in it
    public void A_chest_that_a_wall_would_hide(string patch, string room, string script) =>
        Assert.Contains(WithChest(patch, hall.MiddleOf(room), script), p => p.Contains("a container of BetterSkystoneCastle-") && p.Contains($"stands in the room {room}"));

    /// Beyond the middle of the room of the dolls, that people come into walking west.
    IReadOnlyList<string> WithLectern(float turn)
    {
        var plugin = PatchOf("HearthfireDolls");
        var lectern = new PlacedObject(new FormKey(plugin.ModKey, 0x800), SkyrimRelease.SkyrimSE) { Placement = new Placement { Position = hall.MiddleOf("west"), Rotation = new(0, 0, turn * MathF.PI / 180) } };
        lectern.Base.SetTo(Lectern.Model);
        return With(plugin, lectern);
    }

    [Theory]
    [InlineData(270)]
    [InlineData(230)]
    [InlineData(310)]
    public void A_lectern_that_shows_its_book_to_who_comes_in(float turn) => Assert.Empty(WithLectern(turn));

    [Theory]
    [InlineData(90)]
    [InlineData(0.5f)]
    [InlineData(179)]
    [InlineData(359)]
    [InlineData(185)]
    [InlineData(200)] // seen, but from the side
    [InlineData(340)]
    public void A_lectern_that_hides_its_book_from_who_comes_in(float turn) => Assert.Contains(WithLectern(turn), p => p.Contains("does not show its book to whoever comes into the room west"));

    /// The one of the whole hall is an activator. At its place, seen from the stairs of the castle, the main way in, then from the door of the armory.
    IReadOnlyList<string> WithMaster(float turn)
    {
        var plugin = PatchOf("HearthfireDolls");
        var lectern = new PlacedObject(new FormKey(plugin.ModKey, 0x800), SkyrimRelease.SkyrimSE)
        {
            Placement = new Placement { Position = hall.Reference.Placement.Position + new P3Float(112, -2357, 0), Rotation = new(0, 0, turn * MathF.PI / 180) }, VirtualMachineAdapter = Scripts.Attach("BSC_RegisterStand"),
        };
        return With(plugin, lectern);
    }

    [Fact]
    public void The_lectern_of_the_hall_that_shows_its_book_from_the_stairs() => Assert.Empty(WithMaster(345));

    [Theory]
    [InlineData(315, "does not show its book to whoever comes into the room exhibition by stairs")] // that of 0.4.2
    [InlineData(20, "turns its back to whoever comes into the room exhibition by armory")]
    public void The_lectern_of_the_hall_that_is_turned_away(float turn, string problem) => Assert.Contains(problem, Assert.Single(WithMaster(turn)));

    [Fact]
    public void A_lectern_with_its_back_to_a_doorway_that_leads_round()
    {
        var plugin = PatchOf("LovecraftBooks");
        var lectern = new PlacedObject(new FormKey(plugin.ModKey, 0x800), SkyrimRelease.SkyrimSE)
        {
            Placement = new Placement { Position = hall.Reference.Placement.Position + new P3Float(-1049, 1467, 0), Rotation = new(0, 0, 43 * MathF.PI / 180) },
        };
        lectern.Base.SetTo(Lectern.Model);
        Assert.Contains("turns its back to whoever comes into the room northwest by banquetWest", Assert.Single(With(plugin, lectern)));
    }

    [Fact]
    public void A_chest_in_a_doorway_that_closes() => Assert.Contains(WithChest("HearthfireDolls", DeepPassage), p => p.Contains("stands in the doorway westNorth"));

    [Theory]
    [InlineData("WeaponRackActivateSCRIPT")]
    [InlineData("MannequinActivatorSCRIPT")]
    [InlineData("LA_MaskBust")]
    [InlineData("BSC_CollectionVault", "BSC_SortChestRef")] // even one that shows what it holds: the main plugin never goes
    public void A_stand_of_the_main_plugin_in_a_room_that_closes(string script, string like = null)
    {
        var thing = hall.Things["west"];
        thing.VirtualMachineAdapter = Scripts.Attach(script);
        if (like != null) thing.Base.SetTo(hall.Placed(like).Base.FormKey);
        Finds("stands in the room west: what the player puts there would stay behind a wall");
    }

    // ---- What stands in the rooms

    [Fact]
    public void A_thing_that_stays_when_its_room_closes()
    {
        hall.Things["west"].EnableParent = null;
        Finds("is in the room west and does not go with it");
    }

    [Fact]
    public void A_thing_of_a_layer_that_stays_when_its_room_closes()
    {
        hall.Layered["west"].EnableParent = PluginBuilder.Follow(hall.On.FormKey);
        Finds("is in the room west and does not go with it");
    }

    [Fact]
    public void A_thing_that_goes_with_another_room()
    {
        hall.Things["west"].Placement.Position = hall.MiddleOf("east");
        Finds("is in the room east and goes with the room west");
    }

    [Fact]
    public void A_thing_of_the_court_that_goes_with_a_room()
    {
        hall.Things["west"].Placement.Position = hall.MiddleOf("court");
        Finds("is in a part of the hall that never closes and goes with the room west");
    }

    [Fact]
    public void A_thing_that_shows_in_a_closed_room()
    {
        hall.Things["west"].EnableParent = PluginBuilder.Follow(hall.Placed("BSC_HallRoom_west").FormKey, opposite: true);
        Finds("shows once the room west is closed");
    }

    // ---- The walls

    [Fact]
    public void Every_side_of_a_closed_doorway_has_its_wall()
    {
        foreach (var doorway in hall.Plan.ClosingDoorways.Where(d => !hall.Plan.IsNew(d)))
            foreach (string room in hall.Plan.Faces(doorway))
            {
                string key = hall.Plan.Closing(doorway, room).Key;
                var wall = hall.Piece(key == doorway.Wall ? "gallery:" + key : key);
                Move(wall, 10, 0);
                Finds($"{doorway.Key}: no wall closes it on the side of {room}");
                Move(wall, -10, 0);
            }
        Assert.Empty(Problems());
    }

    /// <summary>The wall of honour was there before the doorway: it comes back whole when the doorway closes, and is not hung twice.</summary>
    [Fact]
    public void A_wall_that_was_there_before_its_doorway_comes_back_with_what_hangs_on_it()
    {
        var doorway = hall.Plan.ClosingDoorways.Single(d => d.Wall != null);
        var marker = hall.Placed("BSC_HallDoorway_exhibition_connecting").FormKey;
        Assert.All(doorway.Walls["exhibition"].With.Prepend(doorway.Wall), key =>
        {
            var piece = hall.Piece("gallery:" + key);
            Assert.Equal(marker, piece.EnableParent?.Reference.FormKey);
            Assert.True(piece.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent));
            Assert.Equal(0, piece.MajorRecordFlagsRaw & 0x800);
        });
        Assert.Null(castle.Keys.Find("hall:wall:exhibitionWest:exhibition"));
    }

    /// <summary>What tells the game which rooms to draw shows with none of them.</summary>
    [Fact]
    public void A_room_marker_and_a_portal_follow_nothing() => Assert.All([HallWingWriter.RoomMarker, HallWingWriter.PortalMarker], marker =>
    {
        hall.Things["west"].Base.SetTo(marker);
        Assert.True(HallRoomsWriter.IsMarker(hall.Things["west"]));
        hall.Things["west"].EnableParent = null;
        Assert.Empty(Problems());
    });

    [Fact]
    public void A_wall_that_shows_while_the_doorway_is_open()
    {
        hall.Piece("hall:wall:courtWest:court").EnableParent = PluginBuilder.Follow(hall.Placed("BSC_HallDoorway_court_west").FormKey);
        Finds("courtWest: no wall closes it on the side of court");
    }

    [Fact]
    public void An_arch_that_stays_in_the_wall()
    {
        foreach (string piece in hall.Plan.Doorways.Single(d => d.Key == "courtWest").Pieces) hall.Piece("gallery:" + piece).EnableParent = null;
        Finds("courtWest: its arch does not follow it");
    }

    /// <summary>The panel above an arch, the lid and the sides of a passage: they would stand behind the wall that closes it, or be seen from the next room.</summary>
    [Fact]
    public void What_completes_an_arch_follows_its_doorway()
    {
        var lids = GalleryWriter.Room.Read().Pieces.Where(p => p.Key.Contains(":lid") || p.Key.Contains(":side") || p.Key.EndsWith(":above", StringComparison.Ordinal)).ToList();
        int count = 0;
        foreach (var doorway in hall.Plan.ClosingDoorways)
            foreach (var piece in lids.Where(p => doorway.Has(p.Key)))
            {
                Assert.Equal(hall.Placed($"BSC_HallDoorway_{string.Join('_', doorway.Rooms)}").FormKey, hall.Piece("gallery:" + piece.Key).EnableParent?.Reference.FormKey);
                count++;
            }
        Assert.True(count >= 16, $"{count} pieces");
    }

    [Fact]
    public void A_wall_that_people_walk_into()
    {
        castle.Hall.Temporary.Remove(hall.Piece("hall:box:courtWest"));
        Finds("courtWest: people would walk into its wall");
    }

    [Fact]
    public void A_box_that_stays_when_the_doorway_opens()
    {
        hall.Piece("hall:box:courtWest").EnableParent = null;
        Finds("courtWest: people would walk into its wall, or never through it");
    }

    [Fact]
    public void A_box_narrower_than_the_passage()
    {
        hall.Piece("hall:box:courtWest").Primitive.Bounds *= new P3Float(.3f, 1, 1);
        Finds("courtWest: the box that keeps people out does not fill the passage");
    }

    // ---- The guests

    [Fact]
    public void A_visit_that_does_not_wait_for_its_room()
    {
        hall.Visit.Conditions.Clear();
        Sees("to west of the hall and waits for no room to show");
    }

    [Fact]
    public void A_visit_that_waits_for_another_room()
    {
        hall.Visit.Conditions.Clear();
        hall.Visit.Conditions.Add(PackageCondition.GlobalIs(castle.Main.Globals.Single(g => g.EditorID == "BSC_HallShows_east").FormKey, 1));
        Sees("to west of the hall and waits for east to show");
    }

    [Fact]
    public void A_visit_through_two_rooms()
    {
        hall.Stops[1].Placement.Position = hall.MiddleOf("east");
        Sees("leads through several rooms of the hall");
    }

    [Fact]
    public void A_visit_with_nothing_else_to_see_when_its_room_is_closed()
    {
        castle.Household.Tour.ScheduleHour = 14;
        Sees("has nowhere to go at 10:00 in the hall when that room does not show");
    }

    /// The first package that may run is the one that does: the tour would hide the visit, and nothing would come after it.
    [Fact]
    public void A_visit_that_the_tour_hides()
    {
        var visit = hall.Day[0];
        hall.Day.RemoveAt(0);
        hall.Day.Insert(hall.Day.ToList().FindIndex(p => p.FormKey == castle.Household.Tour.FormKey) + 1, visit);
        Sees("has nowhere to go at 10:00");
    }

    [Fact]
    public void A_visit_that_waits_for_a_global_out_of_the_list_of_the_hall()
    {
        Assert.DoesNotContain(Problems(GatheringChecks.Run), p => p.Contains("which no script sets"));
        var other = castle.Builder.Global("glob:elsewhere", "BSC_HallShows_elsewhere", 1);
        hall.Visit.Conditions.Add(PackageCondition.GlobalIs(other, 1));
        Assert.Contains(Problems(GatheringChecks.Run), p => p.Contains("which no script sets"));
    }

    // ---- What the other checks make of a pair

    /// <summary>For the levels of detail and the themes, what stands in a room still belongs to its layer.</summary>
    [Fact]
    public void A_pair_stands_for_its_layer()
    {
        var plugins = castle.Set();
        var piece = hall.Layered["west"];
        Assert.Equal(hall.Placed("BSC_HallPair_west_HallOn").FormKey, piece.EnableParent.Reference.FormKey);
        Assert.Equal(hall.On.FormKey, plugins.ParentOf(piece));
        Assert.Equal(hall.Layered.Values.Select(p => p.FormKey).Order(Comparer), plugins.Followers[hall.On.FormKey].Select(p => p.FormKey).Order(Comparer));
        Assert.Null(hall.Read().Decides(hall.Things["west"].EnableParent));
        Assert.Equal(hall.On.FormKey, hall.Read().Decides(piece.EnableParent));
    }

    static readonly Comparer<FormKey> Comparer = Comparer<FormKey>.Create((a, b) => a.ID.CompareTo(b.ID));

    // ---- The states of the scenery

    [Theory]
    [InlineData(null, true, true, true)]
    [InlineData("", false, false, false)]
    [InlineData("west", true, false, true)]
    [InlineData("banquet,treasury", false, true, false)]
    public void A_state_shows_some_rooms(string shown, bool west, bool banquet, bool layered)
    {
        var (rooms, wanted) = (hall.Read(), new Dictionary<FormKey, bool> { [hall.On.FormKey] = true, [hall.Off.FormKey] = false });
        rooms.Apply(wanted, shown);
        Assert.Equal(west, wanted[hall.Placed("BSC_HallRoom_west").FormKey]);
        Assert.Equal(west, wanted[hall.Placed("BSC_HallDoorway_court_west").FormKey]);
        Assert.Equal(banquet, wanted[hall.Placed("BSC_HallDoorway_banquet_treasury").FormKey]);
        Assert.Equal(banquet, wanted[hall.Placed("BSC_HallRoom_banquet").FormKey]);
        Assert.Equal(layered, wanted[hall.Placed("BSC_HallPair_west_HallOn").FormKey]);
        Assert.False(wanted[hall.Placed("BSC_HallPair_west_HallOff").FormKey]);
    }

    [Fact]
    public void A_state_with_an_unknown_room_is_refused() =>
        Assert.Throws<InvalidOperationException>(() => hall.Read().Apply(new Dictionary<FormKey, bool>(), "cellar"));
}
