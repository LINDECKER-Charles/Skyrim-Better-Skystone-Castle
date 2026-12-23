using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Activator = Mutagen.Bethesda.Skyrim.Activator;

namespace CastleTests;

/// <summary>The Skyshard Arcanaeum as the works write it: the room and its flags in the main plugin, the crystals in the patch of the Skyshards. The records that a
/// save or a script knows keep their FormIDs, however many times it is written.</summary>
public class ArcanaeumWriterTests
{
    const SkyrimRelease Release = SkyrimRelease.SkyrimSE;
    const int Disabled = 0x800;

    /// Where the anchor of the hall puts the origin of its rooms, and where the arcanaeum is from there.
    static readonly P3Float Halls = new(8192, 8192, 8192), Middle = ArcanaeumWriter.Room.Read().OriginIn(Halls);

    readonly SkyrimMod game = new(ModKey.FromFileName("Skyrim.esm"), Release);
    readonly SkyrimMod main = new(ModKey.FromFileName("BetterSkystoneCastle.esp"), Release);
    readonly SkyrimMod patch = new(ModKey.FromFileName(ShardMapWriter.Patch + ".esp"), Release);
    readonly Cell hall;

    public ArcanaeumWriterTests()
    {
        game.Statics.Add(new Static(PluginBuilder.Marker, Release) { EditorID = "XMarker" });
        hall = AddCell(main, new FormKey(main.ModKey, 0x800), Rooms.Collections.Cell);
        Place(main, hall, Rooms.Collections.Anchor, null).Placement.Position = Halls + Rooms.Collections.AnchorAt;
        main.Activators.Add(new Activator(new FormKey(main.ModKey, 0x1033), Release) { EditorID = "BSC_SkyCapitalYard", Name = "Yard" });
        FillPatch();
    }

    // ---- The room

    static readonly Layout.Piece At = new("somewhere", "00003B:Skyrim.esm", [1, 2, 3]);

    static ArcanaeumWriter.Room Small(params string[] flags) =>
        new([0, 6000, 0], At with { Key = "entrance" }, At with { Key = "door" }, At with { Key = "map", Scale = 2 }, [At with { Key = "shelf" }], flags.Select(f => At with { Key = f, Base = null }).ToArray(), [At with { Key = "light" }]);

    void WriteRoom(ArcanaeumWriter.Room room) =>
        ArcanaeumWriter.Write(new PluginBuilder(main, new FormKeyStore("no such file", main.ModKey), new ISkyrimModGetter[] { game }.ToImmutableLinkCache<ISkyrimMod, ISkyrimModGetter>()), hall, Halls, room);

    [Fact]
    public void What_the_scripts_and_the_audit_look_up_has_its_own_FormID_and_is_always_loaded()
    {
        WriteRoom(Small("Yard"));
        foreach (var (id, name) in new[] { (0x0F0040u, "BSC_ArcanaeumEntrance"), (0x0F0041u, "BSC_ArcanaeumMap"), (0x0F0042u, "BSC_ArcanaeumDoor") })
        {
            var placed = Assert.Single(hall.Persistent, r => r.FormKey == new FormKey(main.ModKey, id));
            Assert.Equal(name, placed.EditorID);
            Assert.Equal(Halls + new P3Float(1, 6002, 3), placed.Placement.Position);
        }
    }

    [Fact]
    public void The_flag_of_a_capital_takes_the_journey_that_the_plugin_already_has()
    {
        WriteRoom(Small("Yard"));
        var flag = Assert.Single(hall.Persistent.Concat(hall.Temporary).OfType<PlacedObject>(), r => r.EditorID == "BSC_SkyCapitalYardRef");
        Assert.Equal(new FormKey(main.ModKey, 0x1033), flag.Base.FormKey);
    }

    [Fact]
    public void A_flag_that_leads_nowhere_is_refused() => Assert.Contains("Nowhere", Assert.Throws<InvalidOperationException>(() => WriteRoom(Small("Yard", "Nowhere"))).Message);

    [Fact]
    public void A_journey_without_its_flag_is_refused() => Assert.Contains("Yard", Assert.Throws<InvalidOperationException>(() => WriteRoom(Small())).Message);

    // ---- The crystals

    static readonly ShardMapWriter.Map TwoShards = new(At with { Key = "stand", Base = null }, [Spot("Yard01", 0), Spot("Yard02", 20)], [At with { Key = "Yard:l" }, At with { Key = "Yard:r" }], [At with { Key = "Yard", Base = null }]);

    static Layout.Piece Spot(string name, float x) => new(name, null, [x, 0, 12]);

    [Fact]
    public void Each_Skyshard_has_a_hidden_crystal_and_a_splinter_that_shows_until_then()
    {
        Assert.True(ShardMapWriter.Furnish(patch, main, TwoShards));
        var room = Assert.Single(patch.EnumerateMajorRecords<Cell>());
        Assert.Equal(hall.FormKey, room.FormKey);
        var lights = Items("Lights").Select(k => (PlacedObject)room.Persistent.Single(r => r.FormKey == k)).ToList();
        Assert.Equal(new[] { "BSC_SKY_LitYard01", "BSC_SKY_LitYard02" }, lights.Select(l => l.EditorID));
        for (int i = 0; i < lights.Count; i++)
        {
            Assert.Equal(Middle + new P3Float(20 * i, 0, 12), lights[i].Placement.Position);
            Assert.Equal(Disabled, lights[i].MajorRecordFlagsRaw & Disabled);
            var splinter = Assert.Single(room.Temporary.OfType<PlacedObject>(), r => r.EnableParent?.Reference.FormKey == lights[i].FormKey);
            Assert.True(splinter.EnableParent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent));
            Assert.Equal(lights[i].Placement.Position, splinter.Placement.Position);
            var says = patch.Activators.Single(a => a.FormKey == splinter.Base.FormKey);
            Assert.Equal(patch.Activators.Single(a => a.FormKey == lights[i].Base.FormKey).Name.String, says.Name.String);
            Assert.Equal("BSC_MissingShard", Assert.Single(says.VirtualMachineAdapter.Scripts).Name);
        }
    }

    [Fact]
    public void A_hold_keeps_its_members_and_shows_its_candles_then_its_great_crystal()
    {
        ShardMapWriter.Furnish(patch, main, TwoShards);
        var room = patch.EnumerateMajorRecords<Cell>().Single();
        var known = (PlacedObject)room.Persistent.Single(r => r.FormKey == Assert.Single(Items("Zones")));
        Assert.Equal(new[] { 0, 1 }, known.VirtualMachineAdapter.Scripts.Single().Properties.OfType<ScriptIntListProperty>().Single().Data);
        var whole = known.VirtualMachineAdapter.Scripts.Single().Properties.OfType<ScriptObjectProperty>().Single(p => p.Name == "WholeMarker").Object.FormKey;
        Assert.Equal(2, room.Temporary.OfType<PlacedObject>().Count(r => r.EnableParent?.Reference.FormKey == known.FormKey));
        Assert.Single(room.Temporary.OfType<PlacedObject>(), r => r.EnableParent?.Reference.FormKey == whole);
    }

    [Fact]
    public void Written_again_it_is_the_same_and_the_journeys_keep_their_FormIDs()
    {
        var journeys = patch.Activators.Select(a => a.FormKey).ToList();
        ShardMapWriter.Furnish(patch, main, TwoShards);
        Assert.Subset(patch.Activators.Select(a => a.FormKey).ToHashSet(), journeys.ToHashSet());
        var (records, places) = Written();
        ShardMapWriter.Furnish(patch, main, TwoShards);
        Assert.Equal(records, Written().Records);
        Assert.Equal(places, Written().Places);

        (List<string> Records, List<P3Float> Places) Written() => (patch.EnumerateMajorRecords().Select(r => $"{r.FormKey} {r.EditorID}").ToList(), patch.EnumerateMajorRecords<PlacedObject>().Select(p => p.Placement.Position).ToList());
    }

    [Fact]
    public void Nothing_stays_of_the_former_observatory()
    {
        ShardMapWriter.Furnish(patch, main, TwoShards);
        Assert.DoesNotContain(patch.EnumerateMajorRecords<Cell>(), c => c.EditorID == "BSC_SkyshardRoom");
        Assert.Empty(patch.Statics);
        Assert.DoesNotContain(patch.Messages, m => (m.Name?.String + m.Description?.String).Contains("bservatory") || m.Description?.String?.Contains("stars can") == true);
    }

    [Fact]
    public void More_candlesticks_than_their_block_holds_are_refused() =>
        Assert.Contains("25 candlesticks, 24 at most", Assert.Throws<InvalidOperationException>(() => ShardMapWriter.Furnish(patch, main, TwoShards with { Known = Enumerable.Repeat(TwoShards.Known[0], 25).ToArray() })).Message);

    [Fact]
    public void A_layout_that_forgets_a_Skyshard_is_refused() =>
        Assert.Contains("Yard02", Assert.Throws<InvalidOperationException>(() => ShardMapWriter.Furnish(patch, main, TwoShards with { Crystals = TwoShards.Crystals[..1] })).Message);

    [Fact]
    public void A_patch_that_changes_what_it_did_not_place_is_refused()
    {
        var theirs = new PlacedObject(FormKey.Factory("000999:Skyrim.esm"), Release) { Placement = new Placement() };
        patch.EnumerateMajorRecords<Cell>().Single().Temporary.Add(theirs);
        Assert.Contains("did not place", Assert.Throws<InvalidOperationException>(() => ShardMapWriter.Furnish(patch, main, TwoShards)).Message);
    }

    [Fact]
    public void Any_other_patch_is_left_alone() => Assert.False(ShardMapWriter.Furnish(new SkyrimMod(ModKey.FromFileName("BetterSkystoneCastle-Ducks.esp"), Release), main));

    // ---- The real layouts

    [Fact]
    public void The_nine_holds_have_their_flag_their_candles_and_their_crystal()
    {
        var (room, map) = (ArcanaeumWriter.Room.Read(), ShardMapWriter.Map.Read());
        var holds = room.Capitals.Select(c => c.Key).Order().ToList();
        Assert.Equal(9, holds.Count);
        Assert.Equal(108, map.Crystals.Length);
        Assert.Equal(holds, map.Whole.Select(w => w.Key).Order());
        Assert.Equal(holds, map.Known.Select(k => k.Key.Split(':')[0]).Distinct().Order());
        Assert.Equal(holds, map.Crystals.Select(c => c.Key.TrimEnd("0123456789".ToCharArray())).Distinct().Order());
    }

    /// The game draws few lights on one mesh, and each is one more for the hall.
    [Fact]
    public void The_room_has_eight_lights_at_most() => Assert.InRange(ArcanaeumWriter.Room.Read().Lights.Length, 1, 8);

    // ---- A patch as its first version left it: two Skyshards of one hold, in a room of its own

    void FillPatch()
    {
        var room = AddCell(patch, new FormKey(main.ModKey, 0x1000), "BSC_SkyshardRoom");
        patch.Statics.Add(new Static(Id(0x801), Release) { EditorID = "BSC_SKY_Star" });
        foreach (string name in new[] { "ConfirmYard01", "ConfirmYard02", "NotFound", "Guide" })
            patch.Messages.Add(new Message(Id(0x810 + (uint)patch.Messages.Count), Release) { EditorID = "BSC_SKY_" + name, Name = "Skyshard Observatory", Description = "The stars can carry me." });
        var stand = new Activator(Id(0x820), Release) { EditorID = "BSC_SKY_Map" };
        patch.Activators.Add(stand);
        Place(patch, room, 0x821, "BSC_SKY_MapStand", stand.FormKey).VirtualMachineAdapter = Scripts.Attach("BSC_SkyshardMap", Scripts.Of("ProgressMessage", Id(0x810)));

        var lights = new List<FormKey>();
        for (uint i = 0; i < 2; i++)
        {
            var journey = new Activator(Id(0x830 + i), Release) { EditorID = $"BSC_SKY_TravelYard0{i + 1}", Name = $"Skyshard near Yard {i + 1}" };
            patch.Activators.Add(journey);
            lights.Add(Place(patch, room, 0x840 + i, $"BSC_SKY_LitYard0{i + 1}", journey.FormKey).FormKey);
        }
        var known = Place(patch, room, 0x850, "BSC_SKY_KnownYard", PluginBuilder.Marker);
        known.VirtualMachineAdapter = Scripts.Attach("BSC_SkyZone", Scripts.Of("WholeMarker", Id(0x851)), Scripts.Of("Members", new[] { 0, 1 }));
        List(0x860, "Shards", lights);
        List(0x861, "Lights", lights);
        List(0x862, "Zones", [known.FormKey]);
    }

    FormKey Id(uint id) => new(patch.ModKey, id);

    IReadOnlyList<FormKey> Items(string list) => patch.FormLists.Single(l => l.EditorID == "BSC_SKY_" + list).Items.Select(i => i.FormKey).ToList();

    void List(uint id, string name, IEnumerable<FormKey> items)
    {
        var list = new FormList(Id(id), Release) { EditorID = "BSC_SKY_" + name };
        list.Items.AddRange(items.Select(i => i.ToLink<ISkyrimMajorRecordGetter>()));
        patch.FormLists.Add(list);
    }

    static Cell AddCell(SkyrimMod mod, FormKey key, string name) => MiniCastle.AddCell(mod, new Cell(key, Release) { EditorID = name, Flags = Cell.Flag.IsInteriorCell });

    static PlacedObject Place(SkyrimMod mod, Cell cell, uint id, string name, FormKey piece = default)
    {
        var placed = new PlacedObject(new FormKey(mod.ModKey, id), Release) { EditorID = name, Placement = new Placement(), MajorRecordFlagsRaw = (int)PluginBuilder.PersistentFlag };
        placed.Base.SetTo(piece);
        cell.Persistent.Add(placed);
        return placed;
    }
}
