extern alias navmesh;
using System.Text.RegularExpressions;
using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleTests;

/// <summary>The Skyshard Arcanaeum, its map and its journeys: one defect at a time, as in <see cref="AuditTests"/>.</summary>
public sealed class ArcanaeumAuditTests : IDisposable
{
    readonly MiniThemeAudit themed = new();
    readonly string scripts = Directory.CreateTempSubdirectory("bsc-arcanaeum-").FullName;

    MiniCastle castle => themed.Castle;

    public void Dispose() => Directory.Delete(scripts, true);

    void Finds(string text) => Assert.Contains(themed.Problems(), p => p.Contains(text));

    /// With another BSC_Hall than ours.
    void FindsWith(string text, string replacement, string problem)
    {
        foreach (var file in Directory.GetFiles(Repository.Scripts, "*.psc")) File.Copy(file, Path.Combine(scripts, Path.GetFileName(file)), true);
        string hall = Path.Combine(scripts, "BSC_Hall.psc"), source = File.ReadAllText(hall);
        Assert.Contains(text, source);
        File.WriteAllText(hall, source.Replace(text, replacement));
        Assert.Contains(castle.Problems(scripts), p => p.Contains(problem));
    }

    static void Move(PlacedObject placed, float x, float y, float z) => placed.Placement.Position += new P3Float(x, y, z);

    // ---- The storeys

    /// Square floors at the given heights, in one mesh with a door.
    void Floors(params float[] heights)
    {
        var points = heights.SelectMany(z => new System.Numerics.Vector3[] { new(0, 0, z), new(400, 0, z), new(400, 400, z), new(0, 400, z) }).ToList();
        var faces = heights.SelectMany((_, i) => new navmesh::CastleNavmesh.Face[] { new(4 * i, 4 * i + 1, 4 * i + 2), new(4 * i, 4 * i + 2, 4 * i + 3) }).ToList();
        castle.Library.NavigationMeshes.Add(navmesh::CastleNavmesh.MeshRecords.New(new FormKey(castle.Main.ModKey, 0x0008FF), castle.Library.FormKey, new(points, faces, [new(0, castle.SkyDoor.FormKey)])));
    }

    [Fact]
    public void People_who_reach_every_storey()
    {
        Floors(-48, 0, 352, 744);
        Assert.DoesNotContain(themed.Problems(), p => p.Contains("people cannot walk"));
    }

    [Theory]
    [InlineData(352)]
    [InlineData(744)]
    public void A_gallery_that_nobody_can_walk_to(float missing)
    {
        Floors([.. new float[] { -48, 0, 344, 352, 744 }.Where(z => z != missing)]);
        Finds($"people cannot walk from the door of BSC_GreatLibrary to its floor at {missing}");
    }

    // ---- The room

    [Fact]
    public void An_arcanaeum_without_its_entrance()
    {
        castle.Library.Persistent.Remove(castle.Entrance);
        Finds("the entrance of the arcanaeum, 0F0060, is not in BSC_GreatLibrary");
        Finds("does not bring the player back to the arcanaeum");
    }

    [Fact]
    public void An_entrance_in_another_room()
    {
        castle.Library.Persistent.Remove(castle.Entrance);
        castle.Refuge.Persistent.Add(castle.Entrance);
        Finds("the entrance of the arcanaeum, 0F0060, is not in BSC_GreatLibrary");
        Finds("does not bring the player back to the arcanaeum");
    }

    [Fact]
    public void An_entrance_that_is_no_arrival_marker()
    {
        castle.Entrance.Base.SetTo(PluginBuilder.Marker);
        Finds("is no arrival marker: nothing tells which way to look");
        Finds("does not bring the player back to the arcanaeum");
    }

    [Fact]
    public void An_entrance_that_scripts_cannot_find_from_afar()
    {
        castle.Entrance.MajorRecordFlagsRaw &= ~0x400;
        Finds("the entrance of the arcanaeum, must be persistent");
    }

    [Fact]
    public void An_entrance_that_the_script_does_not_look_for()
    {
        FindsWith("0x0F0060", "0x00095F", "BSC_Hall.Arcanaeum does not look for 0F0060");
        FindsWith("0x0F0060", "0x00095F", "does not bring the player back to the arcanaeum");
    }

    [Fact]
    public void A_map_hidden_at_the_start()
    {
        castle.SkyMap.MajorRecordFlagsRaw |= 0x800;
        Finds("must show from the start and follow nothing: the arcanaeum is always open");
    }

    [Fact]
    public void A_door_that_follows_something()
    {
        castle.SkyDoor.EnableParent = PluginBuilder.Follow(castle.Piece.FormKey);
        Finds("must show from the start and follow nothing: a star may bring the player behind it");
    }

    [Fact]
    public void An_arcanaeum_without_its_map()
    {
        castle.Library.Temporary.Remove(castle.SkyMap);
        Finds("the map of the arcanaeum, 0F0061, is not in BSC_GreatLibrary");
        Finds("does not stand on the map of the arcanaeum");
    }

    [Fact]
    public void Another_map_than_the_one_of_the_game()
    {
        castle.SkyMap.Base.SetTo(castle.PlainTemplate.Base.FormKey);
        Finds("does not show the war map of the game");
    }

    [Fact]
    public void A_map_of_another_size()
    {
        castle.SkyMap.Scale = null;
        Finds("is shown at scale 1, not 2.35");
    }

    [Fact]
    public void A_map_that_leans()
    {
        castle.SkyMap.Placement.Rotation = new(0.1f, 0, 0);
        Finds("does not lie flat");
    }

    [Fact]
    public void Too_many_lights_on_the_map()
    {
        for (uint id = 0x001020; id < 0x001027; id++) castle.AddMapLight(id);
        Finds("is reached by 8 lights, more than 7");
    }

    [Fact]
    public void A_light_too_short_to_reach_the_map()
    {
        for (uint id = 0x001020; id < 0x001027; id++) castle.AddMapLight(id).Radius = -200;
        Assert.Empty(themed.Problems());
    }

    [Fact]
    public void Too_many_lights_on_another_piece_of_the_room()
    {
        var wall = castle.AddRoomPiece(0x001029, new P3Float(700, 0, 0));
        for (uint id = 0x001020; id < 0x001028; id++) castle.AddMapLight(id).Placement.Position = wall.Placement.Position + new P3Float(0, 0, 100);
        Finds($"{wall} is reached by 8 lights, more than 7");
        wall.Placement.Position += new P3Float(0, 0, 2000);
        Assert.Empty(themed.Problems());
    }

    [Fact]
    public void Something_to_take_that_a_quest_counts()
    {
        var book = castle.AddRoomBook(0x001028);
        Assert.Empty(themed.Problems());
        castle.CountInQuest(book.Base.FormKey);
        Finds("can be taken, and a quest counts how many the player holds");
    }

    [Fact]
    public void A_library_without_a_way_out()
    {
        castle.Library.Persistent.Remove(castle.SkyDoor);
        Finds("no door leads out of BSC_GreatLibrary");
    }

    [Fact]
    public void A_locked_door()
    {
        castle.SkyDoor.Lock = new LockData();
        Finds("BSC_GreatLibraryDoorInside");
        Finds("is locked: a star may bring the player behind it");
    }

    // ---- The room that it left

    /// <summary>Whoever saved there is in the void: a script tells by the place alone, so nothing else may stand there.</summary>
    [Fact]
    public void Something_where_the_former_arcanaeum_was()
    {
        var chair = castle.Builder.Place(castle.Hall, "chair", castle.SkyMap.Base.FormKey, new(8192, ArcanaeumChecks.FormerLine + 100, 8192), default);
        Finds($"{chair} stands in the corner of BSC_CollectionHall where the former arcanaeum was");
        chair.Placement.Position = new(8192, ArcanaeumChecks.FormerLine - 100, 8192);
        Assert.Empty(themed.Problems());
        chair.Placement.Position = new(ArcanaeumChecks.FormerSide + 100, ArcanaeumChecks.FormerLine + 100, 8192);
        Assert.Empty(themed.Problems());
    }

    [Fact]
    public void A_script_that_does_not_know_the_hall() => FindsWith("0x00095F", "0x00095E", "a save made in the former arcanaeum would leave the player in the void");

    [Fact]
    public void A_former_bookcase_that_nobody_empties()
    {
        var other = castle.Builder.Place(castle.Hall, "case", castle.Bin.FormKey, castle.FormerBookcase.Placement.Position, default, persistent: true, disabled: true);
        Finds($"{other} was a bookcase of the former arcanaeum");
    }

    [Fact]
    public void A_former_bookcase_that_is_gone()
    {
        castle.Hall.Persistent.Remove(castle.FormerBookcase);
        Finds("which is not a persistent bookcase of the former arcanaeum");
    }

    [Fact]
    public void A_library_without_the_bookcase_that_empties_them()
    {
        castle.MovedBookcase.VirtualMachineAdapter = null;
        Finds("what the player left in the former arcanaeum stays there");
    }

    [Fact]
    public void The_script_and_the_audit_draw_the_same_corner() => Assert.Contains($"GetPositionY() < {ArcanaeumChecks.FormerLine:0}.0 || Player.GetPositionX() > {ArcanaeumChecks.FormerSide:0}.0", File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_Hall.psc")));

    /// <summary>The lectern keeps, in a save, the crystals that it found: under its former number it would light those of the former room.</summary>
    [Theory]
    [InlineData(0xD30)] // the lectern
    [InlineData(0xD42)] // a hold that is whole
    [InlineData(0xD50)] // a crystal
    [InlineData(0xE2F)] // a splinter
    [InlineData(0xEC7)] // a great crystal
    public void A_number_of_the_former_room_that_serves_again(uint id)
    {
        castle.ShardRoom.Temporary.Add(new PlacedObject(new FormKey(castle.Patch.ModKey, id), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Again", Placement = new Placement { Position = MiniCastle.Here }, Base = new FormLinkNullable<IPlaceableObjectGetter>(castle.SkyMap.Base.FormKey) });
        Finds("BSC_Again");
        Finds("has the number of a piece of the former arcanaeum");
    }

    // ---- The refuge

    [Fact]
    public void A_door_that_still_leads_to_the_observatory()
    {
        var inside = new PlacedObject(FormKey.Factory("001007:BetterSkystoneCastle.esp"), SkyrimRelease.SkyrimSE)
        {
            EditorID = "BSC_SkyRoomDoorInside", MajorRecordFlagsRaw = 0xC00, Placement = new Placement { Position = MiniCastle.Here }, TeleportDestination = new TeleportDestination(),
        };
        inside.Base.SetTo(castle.DoorInside.Base.FormKey);
        inside.TeleportDestination.Door.SetTo(castle.DoorInside);
        castle.Refuge.Persistent.Add(inside);
        castle.DoorInside.TeleportDestination.Door.SetTo(inside);
        Finds("BSC_SkyRoomDoorInside");
        var problems = themed.Problems();
        foreach (string door in new[] { "BSC_SkyRoomDoorInside", "BSC_CollectionHallDoorInside" }) Assert.Contains(problems, p => p.Contains(door) && p.Contains("still opens on the former observatory"));
    }

    [Fact]
    public void Something_to_use_in_the_refuge()
    {
        castle.SkyStar.EnableParent = PluginBuilder.Follow(castle.RefugeMarker.FormKey);
        Finds("can be used in the former observatory");
        castle.SkyStar.EnableParent = null;
        Assert.Empty(themed.Problems());
        castle.SkyStar.MajorRecordFlagsRaw &= ~0x800;
        Finds("can be used in the former observatory");
    }

    [Fact]
    public void Someone_or_a_patch_in_the_refuge()
    {
        var room = MiniCastle.AddCell(castle.Patch, new Cell(castle.Refuge.FormKey, SkyrimRelease.SkyrimSE) { EditorID = castle.Refuge.EditorID, Flags = castle.Refuge.Flags });
        room.Temporary.Add(new PlacedNpc(new FormKey(castle.Patch.ModKey, 0x0008FF), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Lost", Placement = new Placement { Position = MiniCastle.Here } });
        Finds("BSC_Lost");
        Finds("can be used in the former observatory");
    }

    [Fact]
    public void A_refuge_that_the_script_does_not_know()
    {
        castle.Refuge.Persistent.Remove(castle.RefugeMarker);
        Finds("a save made in the observatory would keep the player there");
    }

    [Fact]
    public void A_script_that_looks_for_another_refuge() => FindsWith("0x001009", "0x00100A", "a save made in the observatory would keep the player there");

    // ---- The map

    [Fact]
    public void A_crystal_off_the_map()
    {
        Move(castle.ShardLight, 0, 118, 0);
        Finds("BSC_SKY_LitYard01");
        Finds("does not stand on the map of the arcanaeum");
    }

    /// <summary>The bounds of its static, at the size it is shown at: 159.8 on each side.</summary>
    [Fact]
    public void A_crystal_near_the_edge_of_the_map()
    {
        Move(castle.ShardLight, 129, 0, 0);
        Move(castle.ShardMissing, 129, 0, 0);
        castle.FitGold();
        Assert.Empty(themed.Problems());
        Move(castle.ShardLight, 1, 0, 0);
        Finds("does not stand on the map of the arcanaeum");
    }

    [Fact]
    public void A_map_turned_with_what_stands_on_it()
    {
        castle.SkyMap.Placement.Rotation = new(0, 0, MathF.PI / 2);
        Assert.Empty(themed.Problems());
        Move(castle.ShardLight, 95, 0, 0);
        Finds("does not stand on the map of the arcanaeum");
    }

    [Theory]
    [InlineData(-3.9f, true)]
    [InlineData(-4.5f, false)]
    [InlineData(9.5f, true)]
    [InlineData(11, false)]
    public void A_crystal_above_or_below_the_relief(float moved, bool stands)
    {
        Move(castle.ShardLight, 0, 0, moved);
        Move(castle.ShardMissing, 0, 0, moved);
        castle.FitGold();
        if (stands) Assert.Empty(themed.Problems());
        else Finds("does not stand on the map of the arcanaeum");
    }

    [Fact]
    public void A_crystal_in_another_room()
    {
        castle.ShardRoom.Persistent.Remove(castle.ShardLight);
        castle.Refuge.Persistent.Add(castle.ShardLight);
        Finds("does not stand on the map of the arcanaeum");
    }

    [Fact]
    public void Two_crystals_too_close()
    {
        foreach (var placed in new[] { castle.ShardLight, castle.ShardMissing }) Move(placed, 22.4f, 0, 0);
        castle.FitGold();
        Assert.Empty(themed.Problems());
        foreach (var placed in new[] { castle.ShardLight, castle.ShardMissing }) Move(placed, 0.2f, 0, 5);
        Finds("is 7.4 away from");
    }

    [Fact]
    public void A_crystal_against_a_flag()
    {
        castle.SkyCapital.Placement.Position = castle.ShardLight.Placement.Position + new P3Float(-6.1f, 0, 0);
        Assert.Empty(themed.Problems());
        Move(castle.SkyCapital, 0.2f, 0, 0);
        Finds("is 5.9 away from");
    }

    [Fact]
    public void A_flag_beside_the_map()
    {
        Move(castle.SkyCapital, -100, 0, 0);
        Finds("BSC_SkyCapitalYardRef");
        Finds("does not stand on the map of the arcanaeum");
    }

    [Fact]
    public void A_flag_that_follows_something()
    {
        castle.SkyCapital.EnableParent = PluginBuilder.Follow(castle.Piece.FormKey);
        Finds("the map is always lit");
    }

    [Fact]
    public void A_flag_hidden_at_the_start()
    {
        castle.SkyCapital.MajorRecordFlagsRaw |= 0x800;
        Finds("the map is always lit");
    }

    // ---- The missing ones

    [Fact]
    public void A_crystal_without_its_missing_twin()
    {
        castle.ShardRoom.Temporary.Remove(castle.ShardMissing);
        Finds("0 pieces follow");
    }

    [Fact]
    public void Two_twins_for_one_crystal()
    {
        castle.Placed("BSC_SKY_MissingYard02Ref").EnableParent = PluginBuilder.Follow(castle.ShardLight.FormKey, opposite: true);
        Finds("2 pieces follow");
        Finds("0 pieces follow");
    }

    [Fact]
    public void A_missing_twin_that_shows_with_its_crystal()
    {
        castle.ShardMissing.EnableParent = PluginBuilder.Follow(castle.ShardLight.FormKey);
        Finds("not until then");
    }

    [Fact]
    public void A_missing_twin_beside_its_crystal()
    {
        Move(castle.ShardMissing, 1, 0, 0);
        Finds("BSC_SKY_MissingYard01Ref");
        Finds("is not where");
    }

    [Fact]
    public void A_missing_twin_in_another_room()
    {
        castle.ShardRoom.Temporary.Remove(castle.ShardMissing);
        castle.Refuge.Temporary.Add(castle.ShardMissing);
        Finds("is not where");
    }

    [Fact]
    public void A_missing_twin_with_the_name_of_another()
    {
        castle.Base("BSC_SKY_MissingYard01").Name = "Skyshard 2";
        Finds("is named \"Skyshard 2\", and its Skyshard \"Skyshard 1\"");
    }

    [Fact]
    public void A_missing_twin_without_its_script()
    {
        castle.Base("BSC_SKY_MissingYard01").VirtualMachineAdapter = null;
        Finds("its base has no BSC_MissingShard");
    }

    [Fact]
    public void A_missing_twin_without_its_message()
    {
        MiniCastle.Give(castle.Base("BSC_SKY_MissingYard01"), "NotFoundMessage", FormKey.Null);
        Finds("BSC_MissingShard is not given its NotFoundMessage");
    }

    [Fact]
    public void A_missing_twin_of_nothing()
    {
        castle.ShardMissing.EnableParent = null;
        Finds("stands for no Skyshard of the lists");
    }

    [Fact]
    public void A_crystal_that_the_lists_forget()
    {
        foreach (string list in new[] { "BSC_SKY_Shards", "BSC_SKY_Lights" }) castle.Patch.FormLists.Single(l => l.EditorID == list).Items.RemoveAt(1);
        Finds("BSC_SKY_LitYard02");
        Finds("stands for no Skyshard of the lists");
    }

    // ---- The lists and the holds

    [Fact]
    public void Lights_and_shards_of_different_lengths()
    {
        castle.Patch.FormLists.Single(l => l.EditorID == "BSC_SKY_Lights").Items.RemoveAt(1);
        Finds("BSC_SKY_Shards has 2 entries, BSC_SKY_Lights has 1");
    }

    [Fact]
    public void More_shards_than_a_Papyrus_array_holds()
    {
        var shards = castle.Patch.FormLists.Single(l => l.EditorID == "BSC_SKY_Shards");
        var lights = castle.Patch.FormLists.Single(l => l.EditorID == "BSC_SKY_Lights");
        while (shards.Items.Count <= 128)
        {
            shards.Items.Add(shards.Items[0]);
            lights.Items.Add(lights.Items[0]);
        }
        Finds("BSC_SKY_Shards has 129 entries: BSC_SkyshardMap lights 128 at most");
    }

    [Fact]
    public void A_shard_that_counts_in_no_hold()
    {
        MiniCastle.Property<ScriptIntListProperty>(castle.ShardZone, "Members").Data.RemoveAt(1);
        Finds("BSC_SKY_LitYard02 counts in 0 zones of BSC_SKY_Zones, not in one");
    }

    [Fact]
    public void A_hold_that_counts_a_shard_past_the_list()
    {
        MiniCastle.Property<ScriptIntListProperty>(castle.ShardZone, "Members").Data.Add(2);
        Finds("counts Skyshard 2, and BSC_SKY_Lights has 2");
    }

    [Fact]
    public void A_hold_that_counts_the_shard_of_another()
    {
        castle.ShardZone.EditorID = "BSC_SKY_KnownGarden";
        Finds("counts BSC_SKY_LitYard01, of another hold");
    }

    [Fact]
    public void A_hold_without_its_script()
    {
        castle.ShardZone.VirtualMachineAdapter = null;
        Finds("has no BSC_SkyZone");
    }

    [Fact]
    public void Gold_that_no_list_gives()
    {
        castle.Patch.FormLists.Remove(castle.Patch.FormLists.Single(l => l.EditorID == "BSC_SKY_Golds"));
        Finds("has no BSC_SKY_Golds");
    }

    [Fact]
    public void Gold_under_a_number_that_the_map_does_not_look_up()
    {
        var golds = castle.Patch.FormLists.Single(l => l.EditorID == "BSC_SKY_Golds");
        castle.Patch.FormLists.Remove(golds);
        var moved = new FormList(new FormKey(castle.Patch.ModKey, 0xFE0), SkyrimRelease.SkyrimSE) { EditorID = "BSC_SKY_Golds" };
        moved.Items.AddRange(golds.Items);
        castle.Patch.FormLists.Add(moved);
        Finds("is not where BSC_SkyshardMap looks for it");
    }

    [Fact]
    public void A_hold_without_its_gold()
    {
        castle.Patch.FormLists.Single(l => l.EditorID == "BSC_SKY_Golds").Items.Clear();
        Finds("BSC_SKY_Zones has 1 entries, BSC_SKY_Golds has 0");
    }

    [Fact]
    public void The_gold_of_another_hold()
    {
        castle.ShardGold.EditorID = "BSC_SKY_GoldGarden";
        Finds("stands where the gold of Yard is looked for");
    }

    [Fact]
    public void Gold_that_shows_from_the_start()
    {
        castle.ShardGold.MajorRecordFlagsRaw &= ~0x800;
        Finds("only the map shows it");
    }

    /// <summary>A save whose hold was whole already has that marker on: what follows it now would never show.</summary>
    [Fact]
    public void Gold_that_follows_the_marker_of_the_hold()
    {
        castle.ShardGold.EnableParent = PluginBuilder.Follow(castle.ShardWhole.FormKey);
        Finds("only the map shows it");
    }

    [Fact]
    public void Gold_with_the_crystals_of_another_hold()
    {
        castle.Patch.Statics.Single(s => s.FormKey == castle.ShardGold.Base.FormKey).Model.File = ShardMapWriter.GoldModel("Garden");
        Finds("not the crystals of Yard");
    }

    [Fact]
    public void Gold_that_is_no_static()
    {
        castle.ShardGold.Base.SetTo(castle.ShardLight.Base.FormKey);
        Finds("shows no static");
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Gold_turned_or_resized(bool turned)
    {
        if (turned) castle.ShardGold.Placement.Rotation = new(0, 0, .1f);
        else castle.ShardGold.Scale = 1.1f;
        Finds("neither turned nor resized");
    }

    [Theory, InlineData(3, 0, 0), InlineData(0, -3, 0), InlineData(0, 0, 3)]
    public void Gold_beside_its_crystals(float x, float y, float z)
    {
        Move(castle.ShardGold, x, y, z);
        Finds("some would stay violet");
    }

    [Fact]
    public void A_whole_hold_that_starts_lit()
    {
        castle.ShardWhole.MajorRecordFlagsRaw &= ~0x800;
        Finds("BSC_SKY_WholeYard");
        Finds("only its Skyshards light it");
    }

    [Fact]
    public void A_shard_light_that_starts_shown()
    {
        castle.ShardLight.MajorRecordFlagsRaw &= ~0x800;
        Finds("must be persistent, start hidden and follow nothing");
    }

    [Fact]
    public void A_hold_that_lights_nothing()
    {
        castle.ShardZoneLight.EnableParent = PluginBuilder.Follow(castle.ShardWhole.FormKey);
        Finds("BSC_SKY_KnownYard");
        Finds("lights nothing in the arcanaeum");
    }

    [Fact]
    public void A_hold_that_puts_its_light_out()
    {
        castle.ShardZoneLight.EnableParent = PluginBuilder.Follow(castle.ShardZone.FormKey, opposite: true);
        Finds("lights nothing in the arcanaeum");
    }

    [Fact]
    public void A_hold_without_a_marker_for_the_whole()
    {
        MiniCastle.Give(castle.ShardZone, "WholeMarker", FormKey.Null);
        Finds("has no marker for a hold that is whole");
    }

    // ---- Journeys

    Activator Crystal => castle.Base("BSC_SKY_TravelYard01");

    [Fact]
    public void A_journey_that_does_not_ask()
    {
        MiniCastle.Give(Crystal, "ConfirmMessage", FormKey.Null);
        Finds("BSC_ShardTravel is not given its ConfirmMessage");
    }

    [Fact]
    public void A_journey_that_asks_without_a_place()
    {
        castle.Main.Messages.Single(m => m.EditorID == "BSC_SkyTravelConfirm").Description = "Shall I go?";
        Finds("does not say that the journey leads to Skyshard 1");
        Finds("does not say that the journey leads to Yard");
    }

    [Fact]
    public void A_journey_without_a_name()
    {
        Crystal.Name = null;
        Finds("nothing tells where it leads");
    }

    [Fact]
    public void Two_shards_with_the_same_name()
    {
        Crystal.Name = "Skyshard 2";
        Finds("another Skyshard is called \"Skyshard 2\" too");
    }

    [Fact]
    public void A_crystal_that_leads_nowhere()
    {
        Crystal.VirtualMachineAdapter = null;
        Finds("BSC_SKY_LitYard01");
        Finds("leads nowhere");
    }

    [Fact]
    public void A_crystal_that_asks_about_another_shard()
    {
        MiniCastle.Give(Crystal, "Shard", castle.Placed("ShardYard02").FormKey);
        Finds("BSC_SKY_LitYard01");
        Finds("asks whether");
    }

    [Fact]
    public void A_crystal_with_a_list_of_its_own()
    {
        MiniCastle.Give(Crystal, "AbsorbedShards", castle.Patch.FormLists.Single(l => l.EditorID == "BSC_SKY_Shards").FormKey);
        Finds("looks for its Skyshard in another list than the map");
    }

    [Fact]
    public void Two_shards_with_one_landing()
    {
        MiniCastle.Give(Crystal, "Destination", castle.Placed("BSC_SKY_LandingYard02").FormKey);
        Finds("another Skyshard leads to");
    }

    [Fact]
    public void The_audit_turns_pieces_like_the_scenery_check()
    {
        // North, turned a quarter around z then a quarter around x: east first, and east stays where it is around x.
        var north = System.Numerics.Vector3.TransformNormal(System.Numerics.Vector3.UnitY, Placing.Turning(new(MathF.PI / 2, 0, MathF.PI / 2)));
        Assert.True((north - System.Numerics.Vector3.UnitX).Length() < 0.001f, north.ToString());
    }

    [Fact]
    public void A_journey_to_a_marker_of_the_map()
    {
        castle.Placed("Gate").Base.SetTo(PluginBuilder.Marker);
        Finds("which is no arrival marker");
    }

    [Fact]
    public void A_landing_far_from_its_shard()
    {
        castle.ShardLanding.Placement.Position = castle.ShardLanding.Placement.Position - new P3Float(1000, 0, 0);
        Finds("BSC_SKY_LandingYard01");
        Finds("is 1200 away from");
    }

    [Fact]
    public void A_landing_far_above_its_shard()
    {
        castle.ShardLanding.Placement.Position = castle.ShardLanding.Placement.Position + new P3Float(0, 0, 900);
        Finds("880 above it");
    }

    [Fact]
    public void A_landing_that_turns_its_back()
    {
        castle.ShardLanding.Placement.Rotation = new(0, 0, 4.712389f);
        Finds("BSC_SKY_LandingYard01");
        Finds("does not face");
    }

    [Fact]
    public void A_landing_that_starts_hidden()
    {
        castle.ShardLanding.MajorRecordFlagsRaw |= 0x800;
        Finds("which starts hidden");
    }

    [Fact]
    public void A_landing_that_is_not_out_in_the_world()
    {
        castle.Patch.Worldspaces.Clear();
        castle.ShardRoom.Persistent.Add(castle.ShardLanding);
        Finds("is not in the persistent cell of a world");
    }

    [Fact]
    public void A_patch_that_changes_the_world()
    {
        castle.Patch.Worldspaces.Single().Name = "Elsewhere";
        Finds("it would undo them");
    }

    [Fact]
    public void A_star_that_shows_before_the_first_journey()
    {
        castle.SkyStar.MajorRecordFlagsRaw &= ~0x800;
        Finds("it waits for the first journey");
    }

    [Fact]
    public void A_star_that_brings_nobody_back()
    {
        castle.Main.Activators.Single(a => a.EditorID == "BSC_SkyReturnStar").VirtualMachineAdapter = null;
        Finds("its base has no BSC_SkyReturn");
    }

    [Fact]
    public void A_star_that_still_keeps_its_place()
    {
        castle.Main.Activators.Single(a => a.EditorID == "BSC_SkyReturnStar").VirtualMachineAdapter.Scripts.Single().Properties.Add(Scripts.Of("Entrance", castle.Entrance.FormKey));
        Finds("BSC_SkyReturn has no property Entrance");
    }
}

/// <summary>The rescue of the saves made in the former observatory, on the text of our real scripts.</summary>
public sealed class ObservatoryRescueTests
{
    static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc"));

    /// The game: the cell where the player is, and the records that the plugin has.
    sealed class Game(string cell, params int[] records) : Papyrus.IHost
    {
        sealed record Marker(int Id);

        public int? MovedTo { get; private set; }

        /// Where the followers are looked for, and where they are taken.
        public (object From, int To)? Fetched { get; private set; }

        public object Call(object target, string function, object[] arguments) => (target, function) switch
        {
            (Papyrus.Library { Name: "Game" }, "GetFormFromFile") => records.Contains((int)arguments[0]) ? new Marker((int)arguments[0]) : null,
            (Papyrus.Library { Name: "Game" }, "GetPlayer") => "the player",
            (Papyrus.Library { Name: "BSC_Travel" }, "FetchFollowers") => Fetched = (arguments[0], ((Marker)arguments[1]).Id),
            ("the player", "GetParentCell") => cell,
            ("the player", "MoveTo") => MovedTo = ((Marker)arguments[0]).Id,
            (Marker { Id: 0x001009 }, "GetParentCell") => "the refuge",
            _ => throw new NotSupportedException(function),
        };
    }

    [Theory]
    [InlineData("the refuge", 0x0F0060, new[] { 0x001009, 0x0F0060 })]
    [InlineData("elsewhere", null, new[] { 0x001009, 0x0F0060 })]
    [InlineData("the refuge", null, new[] { 0x001009 })]
    [InlineData("the refuge", null, new[] { 0x0F0060 })]
    public void Only_a_player_in_the_refuge_is_brought_to_the_arcanaeum(string cell, int? moved, int[] records)
    {
        var game = new Game(cell, records);
        new Papyrus.Instance(Source("BSC_Hall"), game).Call("LeaveObservatory");
        Assert.Equal(moved, game.MovedTo);
        // The one who waits there is fetched from anywhere, as soon as there is somewhere to go.
        Assert.Equal(records.Length == 2 ? ("the refuge", 0x0F0060) : null, game.Fetched);
    }

    /// The game: who is in the refuge while it is loaded, and who DialogueFollower knows, by name, with the cell where they are.
    sealed class Followers((string Name, string Cell, bool Teammate)[] around, params (string Name, string Cell, bool Teammate)?[] known) : Papyrus.IHost
    {
        public List<string> Moved { get; } = [];

        public object Call(object target, string function, object[] arguments) => (target, function) switch
        {
            (Papyrus.Library { Name: "Game" }, "GetPlayer") => ("the player", "the refuge", true),
            (Papyrus.Library { Name: "Game" }, "GetFormFromFile") => "DialogueFollower",
            ("the refuge", "GetNumRefs") => around.Length,
            ("the refuge", "GetNthRef") => around[(int)arguments[0]],
            ("DialogueFollower", "GetNumAliases") => known.Length,
            ("DialogueFollower", "GetNthAlias") => new[] { (int)arguments[0] },
            (int[] slot, "GetReference") => known[slot[0]],
            (ValueTuple<string, string, bool> who, "IsPlayerTeammate") => who.Item3,
            (ValueTuple<string, string, bool> who, "GetParentCell") => who.Item2,
            (ValueTuple<string, string, bool> who, "MoveTo") => Move(who.Item1, arguments[0]),
            _ => throw new NotSupportedException(function),
        };

        object Move(string who, object where)
        {
            Assert.Equal("the arcanaeum", where);
            Moved.Add(who);
            return null;
        }
    }

    static List<string> Fetch(object from, Followers game)
    {
        new Papyrus.Instance(Source("BSC_Travel"), game).Call("FetchFollowers", from, "the arcanaeum");
        return game.Moved;
    }

    [Fact]
    public void Every_follower_beside_the_player_leaves_the_refuge() =>
        Assert.Equal(["Lydia", "Jenassa"], Fetch("the refuge", new([("Jenassa", "the refuge", true), ("the player", "the refuge", true), ("a rat", "the refuge", false), ("Lydia", "the refuge", true)])));

    [Fact]
    public void From_afar_only_the_followers_left_in_the_refuge_are_fetched() =>
        Assert.Equal(["Lydia"], Fetch("the refuge", new([], ("Lydia", "the refuge", true), null, ("Meeko", "Whiterun", true), ("Jenassa", null, true))));

    /// Someone out in the world may be in no cell: they would be taken for those of a room that is not loaded.
    [Fact]
    public void Nobody_is_fetched_from_nowhere() => Assert.Empty(Fetch(null, new([], ("Jenassa", null, true))));

    /// <summary>The update that a loaded game asks for, and the one of a save that meets the mod. A save made in the first Collection Hall knows no theme: nothing
    /// else brings him back from the void.</summary>
    [Fact]
    public void The_works_look_for_the_player_first()
    {
        string works = Source("BSC_Works");
        Assert.Matches(new Regex(@"Event OnUpdate\(\)\s+BSC_Hall\.LeaveObservatory\(\)\s+(;[^\n]*\s+)*BSC_Hall\.BringPlayerBack\(\)\s+Bool Whole = Everything\s+If Whole\s+AwaitAdditions\(\)\s+EndIf\s+Apply\(\)"), works);
        Assert.Matches(new Regex(@"Event OnInit\(\)[^E]+Everything = True\s+RegisterForSingleUpdate\("), works);
        Assert.Matches(new Regex(@"Function Loaded\(\)(?:(?!EndFunction)[\s\S])+RegisterForSingleUpdate\("), works);
    }
}
