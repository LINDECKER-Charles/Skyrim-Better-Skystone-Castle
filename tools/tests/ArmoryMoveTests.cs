using CastleAudit;
using CastleWorks;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;

namespace CastleTests;

/// <summary>What the audit says of the holders of the earlier Deep Armory, as the works write them, then one defect at a time.</summary>
public class ArmoryMoveAuditTests
{
    const int Disabled = 0x800;

    readonly MiniCastle castle = new();
    readonly Cell room;

    public ArmoryMoveAuditTests()
    {
        var plugin = castle.Builder;
        room = plugin.AddCell("DeepArmory", "BSC_DeepArmory", "Deep Armory", castle.Hall);
        var rooms = new RoomWriter(plugin, castle.Plugins[1]);
        var displays = new DisplayWriter(plugin, rooms, room, "deep", default);
        var shelf = new GoodsFactory(plugin).Chest("Shelf", "Shelf", @"BSC\Deep\Shelf.nif", PluginBuilder.Bounds(0, 0, 0, 1, 1, 1));
        var kept = Added(() => Fill("new", 0));
        var retired = Added(() => Fill("old", 2000));
        new ArmoryMoveWriter(plugin, castle.Keys, room).Write(retired, kept, default, new("arrival", "000034:Skyrim.esm", [0, -500, 2]), new("moved", @"BSC\Containers\Spoils.nif", [100, -500, 0]));

        void Fill(string name, float x)
        {
            rooms.PlaceRack(room, "deep", new(name + ":rack", "06A4A3:Skyrim.esm", [x, 0, 40]), default);
            displays.Stand(new(name + ":stand", "089A85:Skyrim.esm", [x, 300, 0]));
            plugin.Place(room, "deep:" + name + ":shelf", shelf, new P3Float(x, 600, 0), default, persistent: true);
        }

        IReadOnlyList<IPlaced> Added(System.Action step)
        {
            var before = room.Persistent.Concat(room.Temporary).ToHashSet();
            step();
            return room.Persistent.Concat(room.Temporary).Where(p => !before.Contains(p)).ToList();
        }
    }

    FormList List(string name) => castle.Main.FormLists.Single(l => l.EditorID == name);
    PlacedObject Named(string editorId) => room.Persistent.OfType<PlacedObject>().Single(p => p.EditorID == editorId);
    IPlaced Of(FormKey key) => room.Persistent.Single(p => p.FormKey == key);

    IReadOnlyList<string> Problems(System.Action<PluginSet, Report> check)
    {
        var report = new Report();
        check(castle.Set(), report);
        return report.Problems;
    }

    void Finds(string text) => Assert.Contains(Problems(ArmoryMoveChecks.Run), p => p.Contains(text));

    [Fact]
    public void What_the_works_write_has_no_problem()
    {
        Assert.Empty(Problems(ArmoryMoveChecks.Run));
        Assert.Empty(Problems(DisplayChecks.Run));
        // Rack and handle, mannequin with its marker and its box, shelf.
        Assert.Equal(6, List(ArmoryMoveWriter.RetiredName).Items.Count);
    }

    /// <summary>A save that filled it keeps it where the version before had it.</summary>
    [Fact]
    public void The_chest_by_the_door_goes_to_its_marker()
    {
        var chest = Named("BSC_DeepArmoryMovedChest");
        Assert.Contains(chest.VirtualMachineAdapter.Scripts, s => s.Name == "BSC_Fixture");
        Assert.Equal(chest.Placement.Position, Of(Assert.Single(chest.LinkedReferences).Reference.FormKey).Placement.Position);
        Assert.Empty(Problems(FixtureChecks.Run));
    }

    [Fact]
    public void A_holder_out_of_sight_that_nobody_empties()
    {
        var items = List(ArmoryMoveWriter.RetiredName).Items;
        items.Remove(items.Single(i => Of(i.FormKey) is PlacedNpc));
        Finds("what the player left there is lost");
        Assert.Contains(Problems(DisplayChecks.Run), p => p.Contains("starts disabled"));
    }

    [Fact]
    public void A_retired_holder_that_still_shows()
    {
        Of(List(ArmoryMoveWriter.RetiredName).Items[0].FormKey).MajorRecordFlagsRaw &= ~Disabled;
        Finds("must start out of sight");
    }

    [Fact]
    public void A_holder_in_use_without_its_place()
    {
        var items = List(ArmoryMoveWriter.KeptName).Items;
        items.RemoveAt(1);
        items.RemoveAt(0);
        Finds("has no marker in BSC_ArmoryKept");
    }

    [Fact]
    public void A_chest_of_the_unique_items_has_a_marker_of_its_own()
    {
        var items = List(ArmoryMoveWriter.KeptName).Items;
        var chest = (PlacedObject)Of(items[0].FormKey);
        var spot = items[1].FormKey;
        items.RemoveAt(1);
        items.RemoveAt(0);
        chest.VirtualMachineAdapter = Scripts.Attach(UniqueChecks.VaultScript);
        chest.LinkedReferences.Clear();
        Finds("has no marker in BSC_ArmoryKept");

        var link = new LinkedReferences();
        link.Reference.SetTo(spot);
        chest.LinkedReferences.Add(link);
        Assert.DoesNotContain(Problems(ArmoryMoveChecks.Run), p => p.Contains("has no marker"));
    }

    [Fact]
    public void A_marker_that_would_send_a_piece_elsewhere()
    {
        var spot = (PlacedObject)Of(List(ArmoryMoveWriter.KeptName).Items[1].FormKey);
        spot.Placement.Position += new P3Float(0, 50, 0);
        Finds("is not where its marker");
    }

    [Fact]
    public void No_chest_to_put_things_in()
    {
        room.Persistent.Remove(Named("BSC_DeepArmoryMovedChest"));
        Finds("has no chest");
    }

    [Fact]
    public void No_script_at_all()
    {
        Named("BSC_DeepArmoryMove").VirtualMachineAdapter = null;
        Finds("stays there");
    }
}

/// <summary>The move itself, played on the text of the real script: whatever the earlier room held is in the chest or in a holder that stays, once.</summary>
public class ArmoryMoveTests
{
    sealed class Cut : Exception;

    /// <summary>It dies at each of its calls in turn: every thing is still where it was, or in the chest.</summary>
    [Fact]
    public void Stopped_at_any_call_it_destroys_nothing()
    {
        var whole = Furnished();
        whole.Move.Call("OnCellAttach");
        var everything = Held(whole);
        Assert.Equal(6, everything.Count);
        for (int call = 1; call <= whole.Calls; call++)
        {
            var game = Furnished();
            game.CutAt = call;
            Assert.Throws<Cut>(() => game.Move.Call("OnCellAttach"));
            Assert.Equal(everything, Held(game));
        }

        static Game Furnished()
        {
            var game = new Game();
            game.OldShelf.Items.AddRange(["gold", "potion"]);
            game.OldBody.Items.Add("cuirass");
            game.OldBody.Script["ArmorSlot01"] = "cuirass";
            game.NewRack.Script["PlayersDroppedWeapon"] = game.Drop(41, "axe");
            game.Drop(27, "book");
            return game;
        }

        static List<string> Held(Game game) => new[] { game.Chest, game.OldShelf, game.OldBody, game.NewShelf, game.NewBody }.Concat(game.Loose).SelectMany(t => t.Items).Order(StringComparer.Ordinal).ToList();
    }

    [Fact]
    public void Everything_left_in_the_earlier_room_reaches_the_chest()
    {
        var game = new Game();
        game.OldShelf.Items.AddRange(["gold", "potion"]);
        game.OldBody.Items.Add("cuirass");
        game.OldBody.Script["ArmorSlot01"] = "cuirass";
        game.NewShelf.Items.Add("sword kept");
        game.NewBody.Items.Add("suit kept");
        var hung = game.Drop(41, "hung on a rack that stays");
        game.NewRack.Script["PlayersDroppedWeapon"] = hung;
        game.Drop(41, "hung on a retired rack");
        game.Drop(27, "book in a flat case");
        game.Drop(26, "ring on the floor");
        game.Drop(31, "torch on the floor");

        game.Move.Call("OnCellAttach");

        Assert.Equal(["book in a flat case", "cuirass", "gold", "hung on a rack that stays", "hung on a retired rack", "potion", "ring on the floor", "torch on the floor"], game.Chest.Items.Order(StringComparer.Ordinal));
        Assert.True(game.Chest.On);
        Assert.Equal(["sword kept"], game.NewShelf.Items);
        Assert.Equal(["suit kept"], game.NewBody.Items);
        Assert.Null(game.OldBody.Script["ArmorSlot01"]);
        Assert.Null(game.NewRack.Script["PlayersDroppedWeapon"]);
        Assert.True(game.NewRack.On);
        Assert.False(game.OldShelf.On || game.OldBody.On);
        Assert.Equal(game.Spot.At, game.NewShelf.At);
        Assert.Contains(game.Loose, l => l.Items[0] == "scenery of the mod");
    }

    /// <summary>What he lays down later is his business.</summary>
    [Fact]
    public void It_runs_once()
    {
        var game = new Game();
        game.Move.Call("OnCellAttach");
        game.Drop(41, "laid down since");
        game.Move.Call("OnCellAttach");
        Assert.Empty(game.Chest.Items);
        Assert.False(game.Chest.On);
    }

    /// <summary>He left before the floor was gone through: the next visit does it.</summary>
    [Fact]
    public void A_visit_cut_short_is_taken_up_again()
    {
        var game = new Game { Attached = false };
        game.OldShelf.Items.Add("gold");
        game.Drop(41, "on the floor");
        game.Move.Call("OnCellAttach");
        Assert.Equal(["gold"], game.Chest.Items);
        game.Attached = true;
        game.Move.Call("OnCellAttach");
        Assert.Equal(["gold", "on the floor"], game.Chest.Items);
    }

    /// <summary>He leaves while the floor is gone through, and the game no longer counts what the room holds: the next visit takes the rest.</summary>
    [Fact]
    public void A_departure_in_the_middle_leaves_nothing_behind()
    {
        var game = new Game { LeavesAfter = 1 };
        game.Drop(41, "axe");
        game.Drop(41, "bow");
        game.Drop(26, "ring");
        game.Move.Call("OnCellAttach");
        Assert.Single(game.Chest.Items);
        game.Attached = true;
        game.Move.Call("OnCellAttach");
        Assert.Equal(["axe", "bow", "ring"], game.Chest.Items.Order(StringComparer.Ordinal));
    }

    /// <summary>An earlier version hid the empty mannequins under its show pieces.</summary>
    [Fact]
    public void A_mannequin_made_invisible_shows_again()
    {
        var game = new Game();
        game.NewBody.Alpha = 0;
        game.Move.Call("OnCellAttach");
        Assert.Equal(1, game.NewBody.Alpha);
    }

    /// <summary>A save made inside stands on a floor that is gone.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_save_made_inside_wakes_up_at_the_door(bool inside)
    {
        var game = new Game();
        game.Player.Inside = inside;
        game.OldShelf.Items.Add("gold");
        game.Move.Call("Loaded");
        Assert.Equal(inside, game.Player.At == Game.Door);
        Assert.Equal(inside, game.Chest.Items.Count == 1);
        Assert.Equal(inside, game.Follower.At == Game.Door);
    }

    /// <summary>A mannequin, a rack or a container of the game, or something that lies about.</summary>
    sealed class Thing(string name, Papyrus.IHost host = null, string script = null)
    {
        public string Name => name;
        public List<string> Items { get; } = [];
        public bool On { get; set; } = true;
        public double Alpha { get; set; } = 1;
        public string At { get; set; } = "somewhere";
        public bool Inside { get; set; } = true;
        public int Id { get; init; } = 0x05000900;
        public int Type { get; init; }
        /// <summary>Its own variables, when it has the script of the game: those that ours writes.</summary>
        public Papyrus.Instance Script { get; } = script == null ? null : new(script, host);
    }

    sealed class Game : Papyrus.IHost
    {
        public const string Door = "the door";
        const int Ours = 0x05;
        sealed record List(params object[] Items);
        sealed record Room;
        static readonly Room Armory = new();

        static readonly string Body = "ScriptName MannequinActivatorSCRIPT\n" + string.Join('\n', Enumerable.Range(1, 10).Select(i => $"Form Property ArmorSlot{i:00} Auto"));
        const string Rack = "ScriptName WeaponRackActivateSCRIPT\nObjectReference Property PlayersDroppedWeapon Auto";

        public Game()
        {
            (OldBody, NewBody, NewRack) = (new("old body", this, Body), new("new body", this, Body), new("new rack", this, Rack) { On = false });
            Move = new(File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_ArmoryMove.psc")), this);
            Move["Retired"] = new List(OldShelf, OldBody);
            Move["Kept"] = new List(NewShelf, Spot, NewBody, Spot, NewRack, Spot);
            Move["Chest"] = Chest;
            Loose.Add(new("scenery") { Type = 41, Id = (Ours << 24) + 0x20001 });
            Loose[0].Items.Add("scenery of the mod");
        }

        public Papyrus.Instance Move { get; }
        public Thing Chest { get; } = new("chest") { On = false };
        public Thing OldShelf { get; } = new("old shelf");
        public Thing NewShelf { get; } = new("new shelf");
        public Thing Spot { get; } = new("spot") { At = "its new place" };
        public Thing OldBody { get; }
        public Thing NewBody { get; }
        public Thing NewRack { get; }
        public Thing Player { get; } = new("player");
        public Thing Follower { get; } = new("follower") { Type = 43 };
        public List<Thing> Loose { get; } = [];
        public bool Attached { get; set; } = true;
        /// <summary>How many pieces are picked up before the player is gone; none: he stays.</summary>
        public int LeavesAfter { get; init; }
        public int Calls { get; private set; }
        /// <summary>The script dies at that call; none: it goes on.</summary>
        public int CutAt { get; set; }

        /// <summary>A reference made by the game has a number of its own, that starts with FF.</summary>
        public Thing Drop(int type, string item)
        {
            var thing = new Thing(item) { Type = type, Id = unchecked((int)0xFF000800) + Loose.Count };
            thing.Items.Add(item);
            Loose.Add(thing);
            return thing;
        }

        /// The game knows the references of a room only while it is there.
        IEnumerable<Thing> OfType(object type) => !Attached ? [] : Loose.Append(Follower).Where(l => l.Type == (int)type);

        /// The two scripts of the game that ours looks into, and people, mannequins among them.
        public object Cast(object value, string type) => value is not Thing thing ? value
            : type.EndsWith("SCRIPT") ? (thing == NewRack) == type.StartsWith("Weapon") ? thing.Script : null
            : type == "Actor" && thing != OldBody && thing != NewBody && thing != Follower ? null
            : value;

        public object Call(object target, string function, object[] arguments)
        {
            if (++Calls == CutAt) throw new Cut();
            if (target is Papyrus.Instance scripted && new[] { OldBody, NewBody, NewRack }.FirstOrDefault(t => t.Script == scripted) is { } owner) target = owner;
            switch (target, function)
            {
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
                case (Papyrus.Library { Name: "Utility" }, "Wait"): return null;
                case (Papyrus.Library { Name: "Debug" }, "Notification"): return null;
                case (Papyrus.Library { Name: "Math" }, "Abs"): return Math.Abs(Convert.ToDouble(arguments[0]));
                case (Papyrus.Instance, "GetParentCell"): return Armory;
                case (Papyrus.Instance, "GetFormID"): return (Ours << 24) + ArmoryMoveWriter.MoveId.ToString().Length;
                case (List list, "GetSize"): return list.Items.Length;
                case (List list, "GetAt"): return list.Items[(int)arguments[0]];
                case (Room, "IsAttached"): return Attached;
                case (Room, "GetNumRefs"): return OfType(arguments[0]).Count();
                case (Room, "GetNthRef"): return OfType(arguments[1]).ElementAtOrDefault((int)arguments[0]);
                case (Thing thing, "GetParentCell"): return thing.Inside ? Armory : null;
                case (Thing thing, "GetNumItems"): return thing.Items.Count;
                case (Thing thing, "GetFormID"): return thing.Id;
                case (Thing thing, "IsDisabled"): return !thing.On;
                case (Thing thing, "Enable" or "Disable"): thing.On = function == "Enable"; return null;
                case (Thing thing, "GetDistance"): return thing.At == ((Thing)arguments[0]).At ? 0.0 : 500.0;
                case (Thing, "GetAngleZ"): return 0.0;
                case (Thing thing, "SetAlpha"): thing.Alpha = Convert.ToDouble(arguments[0]); return null;
                case (Thing thing, "MoveTo"): thing.At = arguments[0] is Thing to ? to.At : Door; return null;
                case (Thing thing, "IsPlayerTeammate"): return thing == Follower;
                case (Thing thing, "RemoveAllItems"):
                    ((Thing)arguments[0]).Items.AddRange(thing.Items);
                    thing.Items.Clear();
                    return null;
                case (Thing chest, "AddItem"):
                    var piece = (Thing)arguments[0];
                    Assert.True(Loose.Remove(piece), $"{piece.Name} is taken twice");
                    chest.Items.AddRange(piece.Items);
                    if (LeavesAfter > 0 && chest.Items.Count == LeavesAfter) Attached = false;
                    return null;
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
