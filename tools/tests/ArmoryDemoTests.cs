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
    readonly DeepArmoryWriter.Shaft shaft = Layout.Read<DeepArmoryWriter.Shaft>("deeparmory");
    readonly ArmoryDemoWriter.Entries entries = Layout.Read<ArmoryDemoWriter.Entries>("deeparmory-demo");

    // ---- The entries, in the real room

    [Fact]
    public void Every_place_of_the_room_has_its_show_piece()
    {
        var shown = ArmoryDemoWriter.Resolve(shaft, entries);
        foreach (var place in shaft.Racks.Concat(shaft.Storage).Concat(shaft.Cases).Concat(shaft.Mannequins))
        {
            var piece = Assert.Single(shown, s => s.Piece.Key == place.Key).Piece;
            Assert.Equal(place.At[0], piece.At[0], 3);
            Assert.Equal(place.At[1], piece.At[1], 3);
            Assert.Equal(place.Rotation.Z, piece.Rotation.Z, 3);
        }
        foreach (var plaque in shaft.Plaques)
            Assert.Equal(["left", "right", "shield"], shown.Where(s => s.Piece.Key.StartsWith(plaque.Key + ":")).Select(s => s.Piece.Key[(plaque.Key.Length + 1)..]).Order());
        Assert.Empty(shown.GroupBy(s => s.Piece.Key).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    /// <summary>A rack, each part of a plaque, a case with a rack inside and a mannequin show what the player gives them: each hides its own piece meanwhile.</summary>
    [Fact]
    public void Every_place_that_shows_what_the_player_gives_it_has_a_marker_of_its_own()
    {
        var held = ArmoryDemoWriter.Resolve(shaft, entries).Where(s => s.Holder != null).Select(s => s.Holder).ToList();
        int withRack = shaft.Cases.Count(c => c.Base != ArmoryDemoWriter.FlatCase);
        Assert.Equal(shaft.Racks.Length + 3 * shaft.Plaques.Length + withRack + shaft.Mannequins.Length, held.Count);
        Assert.Equal(held.Count, held.Distinct().Count());
    }

    [Fact]
    public void A_plaque_over_a_mannequin_has_the_arms_of_its_armor()
    {
        var shown = ArmoryDemoWriter.Resolve(shaft, entries).ToDictionary(s => s.Piece.Key, s => Path.GetFileNameWithoutExtension(s.Piece.Base));
        var over = shaft.Plaques.Where(p => p.Key.StartsWith("plaque:over:")).ToList();
        Assert.NotEmpty(over);
        Assert.All(over, p => Assert.Equal("PlaqueShield" + shown["stand:" + p.Key["plaque:over:".Length..]]["Suit".Length..], shown[p.Key + ":shield"]));
    }

    /// <summary>The plainest metals hang by the entrance, the rarest in the deepest vault.</summary>
    [Fact]
    public void The_deepest_armor_is_the_finest()
    {
        var shown = ArmoryDemoWriter.Resolve(shaft, entries);
        string[] plain = ["Steel", "Bonemold", "Elven", "Dwarven"];
        float top = shown.Max(s => s.Piece.At[2]);
        var statues = shown.Where(s => Path.GetFileNameWithoutExtension(s.Piece.Base).StartsWith("Statue")).ToList();
        Assert.Equal(plain.Order(), statues.Select(s => Path.GetFileNameWithoutExtension(s.Piece.Base)["Statue".Length..]).Order());
        Assert.All(statues, s => Assert.True(s.Piece.At[2] > shaft.Mannequins.Max(m => m.At[2])));
        var suits = shown.Select(s => Path.GetFileNameWithoutExtension(s.Piece.Base)).Where(n => n.StartsWith("Suit")).Distinct().ToList();
        Assert.True(suits.IndexOf("SuitSteel") < suits.IndexOf("SuitDaedric") && suits.IndexOf("SuitDaedric") < suits.IndexOf("SuitDragonbone"));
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
        var hung = ArmoryDemoWriter.Resolve(shaft, entries).Where(s => Path.GetFileName(s.Piece.Base).StartsWith("Rack")).Select(s => s.Piece.Base).ToList();
        Assert.Equal(hung.Count, hung.Distinct().Count());
    }

    [Fact]
    public void A_piece_of_the_room_that_the_demo_stands_on_and_that_is_gone()
    {
        var set = entries.Sets[0];
        var less = shaft with { Pieces = shaft.Pieces.Where(p => p.Key != set.On).ToArray() };
        Assert.Contains(set.On, Assert.Throws<InvalidOperationException>(() => ArmoryDemoWriter.Resolve(less, entries)).Message);
    }

    // ---- The audit, on a room with one or two places of each kind

    /// <summary>The smallest Deep Armory: racks, a plaque, glass cases, mannequins, shelves, a chest and their show pieces, by the real writer.</summary>
    sealed class Room
    {
        readonly MiniCastle castle = new();
        public Cell Cell { get; }
        public SkyrimMod Main => castle.Main;

        public Room()
        {
            var plugin = castle.Builder;
            Cell = plugin.AddCell("DeepArmory", "BSC_DeepArmory", "Deep Armory", castle.Hall);
            Layout.Piece rack0 = new("w:a:0", "06A4A3:Skyrim.esm", [0, 0, 40]), rack1 = new("w:a:1", "06A4A3:Skyrim.esm", [44, 0, 40]),
                plaque = new("plaque:over:a:0", "", [0, 300, 180]), sword = new("case:0", "0C5891:Skyrim.esm", [0, 600, 0]), dagger = new("case:1", "0C5893:Skyrim.esm", [0, 700, 0]), flat = new("case:2", "0C5892:Skyrim.esm", [0, 800, 0]),
                stand0 = new("stand:a:0", "089A85:Skyrim.esm", [900, 0, 0], [0, 0, 90]), stand1 = stand0 with { Key = "stand:a:1", At = [900, 300, 0] },
                shelf = new("w:end:0", @"BSC\Deep\Shelf.nif", [500, 0, 0], [0, 0, 90]), shelf1 = shelf with { Key = "w:end:1", At = [500, 200, 0] };
            foreach (var rack in new[] { rack0, rack1 }) Handle(rack.Key, "06A4A4", rack);
            foreach (var (part, handle) in new[] { ("shield", "0E49CB"), ("left", "0E49C9"), ("right", "0E49CD") }) Handle($"{plaque.Key}:{part}", handle, plaque);
            foreach (var glass in new[] { sword, dagger, flat }) plugin.Place(Cell, "deep", glass, default);
            Handle(sword.Key + ":rack", "0E946D", sword);
            Handle(dagger.Key + ":rack", "0D5081", dagger);
            foreach (var stand in new[] { stand0, stand1 }) plugin.PlacePerson(Cell, "deep:" + stand.Key, null, stand.Object, stand.Position + new P3Float(0, 0, ArmoryDemoWriter.OnBase), stand.Rotation.Z, disabled: false);
            Fill("BSC_Shelf", shelf, shelf1);
            Fill("BSC_DeepBooks", new Layout.Piece("chest", @"BSC\Deep\Chest.nif", [500, 400, 0]));

            var shaft = new DeepArmoryWriter.Shaft(null, [new("floor", "00003B:Skyrim.esm", [0, 500, 0], [0, 0, 180])], [shelf, shelf1], [], [rack0, rack1], [plaque], [sword, dagger, flat], [stand0, stand1], []);
            var entries = new ArmoryDemoWriter.Entries(["Iron"], ["Sword", "Axe"], new() { [shelf.Base] = ["Front", "FrontOther"] }, ["Iron"], ["Iron"],
                new() { [sword.Base] = ["CaseSword"], [dagger.Base] = ["CaseDagger"], [flat.Base] = ["Laid"] }, [new("heap", "floor", "Heap", [0, 100, 5])]);
            new ArmoryDemoWriter(plugin, castle.Keys, Cell).Write(ArmoryDemoWriter.Resolve(shaft, entries), default);

            void Handle(string key, string handle, Layout.Piece at) =>
                plugin.Place(Cell, "deep:handle:" + key, FormKey.Factory(handle + ":Skyrim.esm"), at.Position, at.Rotation, persistent: true, disabled: true);
            void Fill(string kind, params Layout.Piece[] places)
            {
                var box = plugin.Add(new Container(plugin.Key("cont:" + kind), SkyrimRelease.SkyrimSE) { EditorID = kind });
                foreach (var place in places) plugin.Place(Cell, "deep", place, default, box.FormKey, persistent: true);
            }
        }

        IEnumerable<PlacedObject> All(string model) => Cell.Temporary.OfType<PlacedObject>().Where(r => Main.Statics.TryGetValue(r.Base.FormKey, out var item) && item.EditorID == "BSC_Static_" + model);
        public PlacedObject Of(string model) => All(model).First();
        public PlacedObject Marker(string name) => Cell.Persistent.OfType<PlacedObject>().Single(r => r.EditorID == name);
        public FormList List(string name) => Main.FormLists.Single(l => l.EditorID == name);
        public Quest Quest => Main.Quests.Single(q => q.EditorID == "BSC_ArmoryDemoQuest");

        /// <summary>Takes every show piece away whose model starts like this.</summary>
        public int Empty(string start)
        {
            var gone = Cell.Temporary.OfType<PlacedObject>().Where(r => Main.Statics.TryGetValue(r.Base.FormKey, out var item) && item.EditorID?.StartsWith("BSC_Static_" + start) == true).ToList();
            foreach (var piece in gone) Cell.Temporary.Remove(piece);
            return gone.Count;
        }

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
    [InlineData("PlaqueLeftIron")]
    [InlineData("CaseSword")]
    [InlineData("CaseDagger")]
    [InlineData("Laid")]
    [InlineData("SuitIron")]
    public void A_place_without_its_show_piece(string model)
    {
        room.Cell.Temporary.Remove(room.Of(model));
        Finds("has 0 show pieces, not one");
    }

    /// <summary>A kind that nothing fills any more is found all the same: the places are read from the room, not from what was written.</summary>
    [Theory]
    [InlineData("Front", 2)]
    [InlineData("Rack", 2)]
    [InlineData("Plaque", 3)]
    [InlineData("Case", 2)]
    [InlineData("Laid", 1)]
    [InlineData("Suit", 2)]
    public void A_whole_kind_without_its_show_pieces(string start, int places)
    {
        Assert.Equal(places, room.Empty(start));
        Assert.Equal(places, room.Problems().Count(p => p.Contains("has 0 show pieces, not one")));
    }

    /// <summary>A chest shows what it is for by itself, and only the kinds of the list do.</summary>
    [Fact]
    public void A_new_kind_of_container_without_a_show_piece()
    {
        room.Main.Containers.Single(c => c.EditorID == "BSC_DeepBooks").EditorID = "BSC_DeepBarrels";
        Finds("BSC_DeepBarrels");
        Finds("has 0 show pieces, not one");
    }

    [Fact]
    public void Every_kind_that_looks_full_by_itself_is_in_the_room() =>
        Assert.Equal(ArmoryDemoChecks.LookFull.Order(StringComparer.Ordinal), shaft.Chests.Select(c => "BSC_Deep" + c.Kind).Distinct().Order(StringComparer.Ordinal));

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
        var area = room.Main.FormLists.First(l => l.EditorID.StartsWith("BSC_ArmoryDemoArea_"));
        area.Items.RemoveAt(1);
        area.Items.RemoveAt(0);
        Finds("lists 8 places, but not exactly the 9 racks and mannequins of BSC_DeepArmory");
        Finds("holds 10 markers, not one for everything else then the 8 of BSC_ArmoryDemoAreas");
    }

    [Fact]
    public void Two_racks_with_the_marker_of_each_other()
    {
        var area = room.Main.FormLists.First(l => l.EditorID.StartsWith("BSC_ArmoryDemoArea_"));
        area.Items.Reverse(1, 3);
        Finds("has 0 show pieces, not one");
    }

    [Theory]
    [InlineData("BSC_ArmoryDemoMarkers")]
    [InlineData("BSC_ArmoryDemoAreas")]
    public void A_list_that_is_missing(string name)
    {
        room.Main.FormLists.Remove(room.List(name).FormKey);
        Finds($"the list {name} is missing");
    }

    [Fact]
    public void An_area_that_lost_a_place()
    {
        var area = room.Main.FormLists.First(l => l.EditorID.StartsWith("BSC_ArmoryDemoArea_"));
        area.Items.RemoveAt(0);
        Finds("not places and markers two by two");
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
        Assert.Equal([ArmoryDemoWriter.QuestId, ArmoryDemoWriter.MarkersId, ArmoryDemoWriter.AreasId], new ScriptSources(Repository.Scripts).LookedUpBy("BSC_ArmoryDemo").Order());

    /// <summary>The things of the player are never touched: the script only turns its own markers on and off, and makes a mannequin transparent. Hiding one, the script of
    /// the game would take it for a new one.</summary>
    [Fact]
    public void The_script_gives_moves_and_takes_nothing()
    {
        string code = Regex.Replace(Regex.Replace(Script, @"\{.*?\}", "", RegexOptions.Singleline), ";[^\n]*", "");
        Assert.DoesNotMatch(new Regex(@"\.(AddItem|RemoveItem|RemoveAllItems|EquipItem|UnequipItem|PlaceAtMe|PlaceActorAtMe|MoveTo|SetPosition|Delete|Activate|DropObject)\b", RegexOptions.IgnoreCase), code);
        Assert.Equal(["akMarker.Disable()", "akMarker.Enable()"], Regex.Matches(code, @"\w+\.(?:Enable|Disable)(?:NoWait)?\(\w*\)").Select(m => m.Value).Order());
        Assert.Equal(["Body.SetAlpha(0.0)", "Body.SetAlpha(1.0)"], Regex.Matches(code, @"\w+\.SetAlpha\(.*?\)").Select(m => m.Value).Order());
    }

    /// <summary>A pass that was overtaken stops: the room must not follow the answer before last.</summary>
    [Fact]
    public void A_pass_stops_when_the_menu_asks_again() => Assert.Contains("If Asked || Mine != Round\n\t\t\t\t\tReturn", Script);

    [Fact]
    public void No_variable_relies_on_an_initial_value() =>
        Assert.Empty(Regex.Matches(Script, @"^(?!\s)\w+(?:\[\])? (\w+) *=", RegexOptions.Multiline));
}
