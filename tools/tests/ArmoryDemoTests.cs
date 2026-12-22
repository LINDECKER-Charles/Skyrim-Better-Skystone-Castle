using System.Text.RegularExpressions;
using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>Show pieces of the Deep Armory: where their entries put them in the real room, and what the audit says when one is missing, could be taken, or
/// would not be hidden.</summary>
public sealed class ArmoryDemoTests
{
    static readonly FormKey RackHandle = FormKey.Factory("06A4A4:Skyrim.esm");

    readonly DeepArmoryWriter.Shaft shaft = Layout.Read<DeepArmoryWriter.Shaft>("deeparmory");
    readonly ArmoryDemoWriter.Entries entries = Layout.Read<ArmoryDemoWriter.Entries>("deeparmory-demo");

    // ---- The entries, in the real room

    [Fact]
    public void Every_rack_and_every_shelf_has_its_show_piece()
    {
        var shown = ArmoryDemoWriter.Resolve(shaft, entries);
        foreach (var place in shaft.Racks.Concat(shaft.Storage))
        {
            var piece = Assert.Single(shown, s => s.Piece.Key == place.Key).Piece;
            Assert.Equal(place.At, piece.At);
            Assert.Equal(place.Rotation.Z, piece.Rotation.Z, 3);
        }
        Assert.Equal(shaft.Racks.Length, shown.Count(s => s.Rack != null));
        Assert.Empty(shown.GroupBy(s => s.Piece.Key).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    [Fact]
    public void Every_show_piece_has_a_recipe_without_collision_and_every_recipe_is_shown()
    {
        var folder = Path.Combine(Repository.Tools, "..", "assets", "meshes", "BSC", "Demo");
        var used = ArmoryDemoWriter.Resolve(shaft, entries).Select(s => Path.GetFileNameWithoutExtension(s.Piece.Base)).Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(Directory.GetFiles(folder, "*.json").Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal), used);
        // A rack counts what touches it to know whether it is free, and the player uses racks and shelves through the show pieces.
        Assert.All(Directory.GetFiles(folder, "*.json"), f => Assert.Matches(@"""collision"": \[\]", File.ReadAllText(f)));
    }

    [Fact]
    public void The_two_floors_of_racks_never_repeat_a_weapon()
    {
        var hung = ArmoryDemoWriter.Resolve(shaft, entries).Where(s => s.Rack != null).Select(s => s.Piece.Base).ToList();
        Assert.Equal(hung.Count, hung.Distinct().Count());
    }

    [Fact]
    public void A_piece_of_the_room_that_the_demo_stands_on_and_that_is_gone()
    {
        var set = entries.Sets[0];
        var less = shaft with { Pieces = shaft.Pieces.Where(p => p.Key != set.On).ToArray() };
        Assert.Contains(set.On, Assert.Throws<InvalidOperationException>(() => ArmoryDemoWriter.Resolve(less, entries)).Message);
    }

    // ---- The audit, on a room of two racks, two shelves and a chest

    /// <summary>The smallest Deep Armory: its two racks, its shelves, its chest and its show pieces, by the real writer.</summary>
    sealed class Room
    {
        readonly MiniCastle castle = new();
        public Cell Cell { get; }
        public SkyrimMod Main => castle.Main;

        public Room()
        {
            var plugin = castle.Builder;
            Cell = plugin.AddCell("DeepArmory", "BSC_DeepArmory", "Deep Armory", castle.Hall);
            Layout.Piece rack0 = new("w:a:0", "06A4A3:Skyrim.esm", [0, 0, 40]), rack1 = new("w:a:1", "06A4A3:Skyrim.esm", [44, 0, 40]), shelf = new("w:end:0", @"BSC\Deep\Shelf.nif", [500, 0, 0], [0, 0, 90]), shelf1 = shelf with { Key = "w:end:1", At = [500, 200, 0] };
            var box = plugin.Add(new Container(plugin.Key("cont:Shelf"), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Shelf" });
            foreach (var rack in new[] { rack0, rack1 }) plugin.Place(Cell, "deep:handle:" + rack.Key, RackHandle, rack.Position, rack.Rotation, persistent: true, disabled: true);
            foreach (var place in new[] { shelf, shelf1 }) plugin.Place(Cell, "deep", place, default, box.FormKey, persistent: true);
            var chest = plugin.Add(new Container(plugin.Key("cont:Chest"), SkyrimRelease.SkyrimSE) { EditorID = "BSC_Chest" });
            plugin.Place(Cell, "deep", new("chest", @"BSC\Deep\Chest.nif", [500, 400, 0]), default, chest.FormKey, persistent: true);
            var shaft = new DeepArmoryWriter.Shaft(null, [new("floor", "00003B:Skyrim.esm", [0, 500, 0], [0, 0, 180])], [shelf, shelf1], [], [rack0, rack1], [], [], [], []);
            var entries = new ArmoryDemoWriter.Entries(["Iron"], ["Sword", "Axe"], new() { [shelf.Base] = ["Front", "FrontOther"] }, [new("heap", "floor", "Heap", [0, 100, 5])]);
            new ArmoryDemoWriter(plugin, castle.Keys, Cell).Write(ArmoryDemoWriter.Resolve(shaft, entries), default);
        }

        public PlacedObject Of(string model) => Cell.Temporary.OfType<PlacedObject>().Single(r => Main.Statics.TryGetValue(r.Base.FormKey, out var item) && item.EditorID == "BSC_Static_" + model);
        public PlacedObject Marker(string name) => Cell.Persistent.OfType<PlacedObject>().Single(r => r.EditorID == name);
        public FormList List(string name) => Main.FormLists.Single(l => l.EditorID == name);
        public Quest Quest => Main.Quests.Single(q => q.EditorID == "BSC_ArmoryDemoQuest");

        /// <summary>What the audit says of the show pieces: the room itself is too small for the other checks.</summary>
        public IReadOnlyList<string> Problems()
        {
            var report = new Report();
            ArmoryDemoChecks.Run(castle.Set(), report);
            return report.Problems;
        }
    }

    readonly Room room = new();

    void Finds(string text) => Assert.Contains(room.Problems(), p => p.Contains(text));

    [Fact]
    public void A_sound_demo_has_no_problem() => Assert.Empty(room.Problems());

    [Fact]
    public void A_set_stands_in_the_axes_of_the_piece_it_is_placed_from()
    {
        // Turned half round: 100 ahead of the piece is 100 behind in the room.
        var heap = room.Of("Heap").Placement;
        Assert.Equal(400, heap.Position.Y, 2);
        Assert.Equal(MathF.PI, heap.Rotation.Z, 3);
    }

    [Theory]
    [InlineData("RackIronAxe")]
    [InlineData("Front")]
    public void A_place_without_its_show_piece(string model)
    {
        room.Cell.Temporary.Remove(room.Of(model));
        Finds("has 0 show pieces, not one");
    }

    /// <summary>The chest of the room has no show piece: its model shows what it holds. One on a chest of the kind asks for one on each.</summary>
    [Fact]
    public void A_show_piece_on_some_containers_of_a_kind_only()
    {
        var heap = room.Of("Heap");
        heap.Placement.Position = new P3Float(500, 400, 0);
        Assert.Empty(room.Problems());
        room.Of("Front").Placement.Position = new P3Float(500, 200, 0);
        Finds("has 0 show pieces, not one");
        Finds("has 2 show pieces, not one");
    }

    [Fact]
    public void A_show_piece_that_left_its_rack()
    {
        room.Of("RackIronSword").Placement.Position += new P3Float(10, 0, 0);
        Finds("has 0 show pieces, not one");
    }

    [Fact]
    public void A_show_piece_that_can_be_taken()
    {
        room.Of("RackIronSword").Base.SetTo(FormKey.Factory("000801:Skyrim.esm"));
        Finds("is not scenery: the player could take or open it");
    }

    [Fact]
    public void A_show_piece_on_a_model_with_its_collision()
    {
        room.Main.Statics.Single(s => s.EditorID == "BSC_Static_Heap").Model.File = @"Clutter\GoldPile.nif";
        Finds("is a show piece on a model of the game");
    }

    [Fact]
    public void A_show_piece_that_nothing_hides()
    {
        room.Of("Heap").EnableParent = null;
        Finds("is a show piece that no marker of BSC_ArmoryDemo hides");
    }

    [Fact]
    public void A_show_piece_that_shows_while_the_option_is_off()
    {
        room.Of("Heap").EnableParent.Flags |= EnableParent.Flag.SetEnableStateToOppositeOfParent;
        Finds("shows while the option is off");
    }

    [Theory]
    [InlineData("BSC_ArmoryDemoMarker")]
    [InlineData("BSC_ArmoryDemo_w_a_1")]
    public void A_marker_that_starts_enabled(string name)
    {
        room.Marker(name).MajorRecordFlagsRaw &= ~0x800;
        Finds("or the room fills itself");
    }

    [Fact]
    public void A_rack_that_the_script_does_not_know()
    {
        room.List("BSC_ArmoryDemoRacks").Items.RemoveAt(1);
        Finds("but not exactly the 2 of BSC_DeepArmory");
        Finds("3 markers for 1 racks");
    }

    [Fact]
    public void Markers_that_are_not_in_the_order_of_the_racks()
    {
        room.List("BSC_ArmoryDemoMarkers").Items.Reverse(1, 2);
        Finds("has 0 show pieces, not one");
    }

    [Theory]
    [InlineData("BSC_ArmoryDemoMarkers")]
    [InlineData("BSC_ArmoryDemoRacks")]
    public void A_list_that_is_missing(string name)
    {
        room.Main.FormLists.Remove(room.List(name).FormKey);
        Finds($"the list {name} is missing");
    }

    [Fact]
    public void A_demo_without_its_quest()
    {
        room.Main.Quests.Remove(room.Quest.FormKey);
        Finds("0 quests carry BSC_ArmoryDemo, not one");
    }

    // ---- The script

    static string Script => File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_ArmoryDemo.psc")).ReplaceLineEndings("\n");

    [Fact]
    public void The_script_looks_for_the_records_of_the_writer() =>
        Assert.Equal([ArmoryDemoWriter.QuestId, ArmoryDemoWriter.MarkersId, ArmoryDemoWriter.RacksId], new ScriptSources(Repository.Scripts).LookedUpBy("BSC_ArmoryDemo").Order());

    /// <summary>The things of the player are never touched: the script only turns its own markers on and off.</summary>
    [Fact]
    public void The_script_gives_moves_and_takes_nothing()
    {
        string code = Regex.Replace(Regex.Replace(Script, @"\{.*?\}", "", RegexOptions.Singleline), ";[^\n]*", "");
        Assert.DoesNotMatch(new Regex(@"\.(AddItem|RemoveItem|RemoveAllItems|EquipItem|UnequipItem|PlaceAtMe|PlaceActorAtMe|MoveTo|SetPosition|Delete|Activate|DropObject)\b", RegexOptions.IgnoreCase), code);
        Assert.Equal(["akMarker.Disable()", "akMarker.Enable()"], Regex.Matches(code, @"\w+\.(?:Enable|Disable)(?:NoWait)?\(\w*\)").Select(m => m.Value).Order());
    }

    [Fact]
    public void No_variable_relies_on_an_initial_value() =>
        Assert.Empty(Regex.Matches(Script, @"^(?!\s)\w+(?:\[\])? (\w+) *=", RegexOptions.Multiline));
}
