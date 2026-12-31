using System.Text.RegularExpressions;
using CastleWorks;

namespace CastleTests;

/// <summary>A save made while a theme had hidden the castle's own walls, loaded with the version that no longer has the copies: played on the text of the
/// real scripts. The player stands in one of the rooms, and from before the first script runs until long after the last one, something carries
/// him.</summary>
public class OlderSaveTests
{
    const double Never = double.PositiveInfinity;

    /// <summary>Every zone whose walls a theme could hide, the room that was built again left out: his latest saves are in the forge and in the display hall.</summary>
    public static readonly string[] Zones = Delivered.Read().Where(g => g.Fixture?.Part == CastleDecor.FixturePart.Shell).Select(g => g.Fixture.Value.Zone).Where(z => z != Catalog.DeepArmory).ToArray();

    public static TheoryData<string> EveryZone => new(Zones);

    /// <summary>No script has run yet, and none may for a while: the floor is there with the room.</summary>
    [Theory]
    [MemberData(nameof(EveryZone))]
    public void The_floor_is_there_before_any_script(string room)
    {
        var castle = new Castle(room);
        Assert.False(castle.OwnWallsCarry(room));
        castle.Pass(600);
        Assert.False(castle.Fell);
    }

    [Theory]
    [MemberData(nameof(EveryZone))]
    public void He_loads_inside_a_room_whose_floor_was_a_copy(string room)
    {
        var castle = new Castle(room) { Delay = 3 };
        castle.Load();
        Assert.All(Zones, z => Assert.True(castle.Walls(z).On));
        castle.Pass(60);
        Assert.False(castle.Fell);
        Assert.True(castle.OwnWallsCarry(room));
        Assert.False(castle.Spare(room).On);
        Assert.Equal([Castle.Rug], castle.Decoration);
        // The rooms he has not seen keep theirs: nothing has shown yet that their own walls came back.
        Assert.All(Zones.Where(z => z != room), z => Assert.True(castle.Spare(z).On));
    }

    [Fact]
    public void Each_room_is_handed_over_when_he_comes_in()
    {
        var castle = new Castle(Zones[0]) { Delay = 3 };
        castle.Load();
        foreach (string room in Zones)
        {
            castle.Enter(room);
            castle.Pass(40);
        }
        Assert.False(castle.Fell);
        Assert.All(Zones, z => Assert.True(castle.Walls(z).On && !castle.Spare(z).On));
        Assert.Null(castle.Due); // nothing left to look at
    }

    /// <summary>The game never builds the castle's own walls: both stay on, and he stays up.</summary>
    [Fact]
    public void Walls_that_never_come_keep_the_spare_ones()
    {
        var castle = new Castle("Forge") { Delay = Never };
        castle.Load();
        castle.Pass(3600);
        Assert.False(castle.Fell);
        Assert.True(castle.Spare("Forge").On);
        castle.Delay = 0;
        castle.Pass(40);
        Assert.False(castle.Fell);
        Assert.False(castle.Spare("Forge").On);
    }

    /// <summary>The state of its own that a save gives to a reference: it follows its marker again once the marker is cycled with the calls that wait.</summary>
    [Fact]
    public void Walls_that_do_not_follow_their_marker_are_made_to()
    {
        var castle = new Castle("DisplayHall") { Stuck = { "DisplayHall" } };
        castle.Load();
        castle.Pass(60);
        Assert.False(castle.Fell);
        Assert.True(castle.OwnWallsCarry("DisplayHall"));
        Assert.False(castle.Spare("DisplayHall").On);
    }

    /// <summary>He saves again before the walls came back, and loads that.</summary>
    [Fact]
    public void A_save_made_in_the_middle_of_it()
    {
        var castle = new Castle("Forge") { Delay = 30 };
        castle.Load();
        castle.Pass(5);
        castle.LoadAgain();
        castle.Pass(120);
        Assert.False(castle.Fell);
        Assert.False(castle.Spare("Forge").On);
    }

    /// <summary>What the player may do next: neither turns a wall off, nor asks again for what is done.</summary>
    [Theory]
    [InlineData("theme")]
    [InlineData("take back")]
    [InlineData("refresh")]
    public void What_the_menu_does_leaves_the_walls_alone(string what)
    {
        var castle = new Castle("Forge") { Delay = 3 };
        castle.Load();
        castle.Pass(60);
        if (what == "theme") castle.Theme = 2;
        else if (what == "take back") castle.Owned = false;
        else castle.Controller.Call("RequestRefresh");
        castle.TurnedOff.Clear();
        castle.Controller.Call("Apply");
        castle.Pass(60);
        Assert.False(castle.Fell);
        Assert.All(Zones, z => Assert.True(castle.Walls(z).On));
        Assert.DoesNotContain(castle.TurnedOff, Zones.Contains);
        Assert.Equal(what switch { "theme" => [Castle.OtherRug], "refresh" => [Castle.Rug], _ => [] }, castle.Decoration);
    }

    /// <summary>A theme had put out the lights of a room, or hidden one thing of it, and does not any more: they come back, and what the save holds of each is mended, even
    /// though the save was made while the version before was changing the walls.</summary>
    [Fact]
    public void What_no_theme_hides_any_more_shows_again()
    {
        var castle = new Castle("Forge");
        Assert.False(castle.Lamps.On);
        castle.Load();
        castle.Pass(60);
        Assert.True(castle.Lamps is { On: true, Mended: true });
        castle.Theme = 2;
        castle.Controller.Call("Apply");
        Assert.True(castle.Lamps.On);
    }

    /// <summary>In a new game no wall was ever off: the spare ones go at once, wherever they are.</summary>
    [Fact]
    public void A_new_game_has_no_spare_walls()
    {
        var castle = new Castle("Forge", isNew: true);
        castle.Controller.Call("Apply");
        Assert.All(Zones, z => Assert.True(castle.Walls(z).On && !castle.Spare(z).On));
        Assert.False(castle.Fell);
        castle.Load();
        castle.Pass(60);
        Assert.False(castle.Fell);
        Assert.All(Zones, z => Assert.True(castle.Walls(z).On));
    }

    /// <summary>The room was built again around whoever saved in it: he leaves it before any other thing is done, once, on the first load.</summary>
    [Theory]
    [InlineData("BSC_DeepArmory", true)]
    [InlineData("BSC_Showroom", true)]
    [InlineData("Forge", false)]
    public void Whoever_saved_in_a_rebuilt_room_leaves_it_first(string room, bool leaves)
    {
        var castle = new Castle(room);
        castle.Load();
        Assert.Equal(leaves ? "out of " + room : room, castle.Room);
        Assert.Equal(leaves ? 0 : null, castle.TurnedBeforeLeaving);
        castle.Pass(60);
        castle.Enter("BSC_DeepArmory");
        castle.LoadAgain();
        Assert.Equal("BSC_DeepArmory", castle.Room);
    }

    /// <summary>The Skyshard Arcanaeum was the north end of the Collection Hall: whoever saved there goes to the library, where it is now, and only he. Anyone else in
    /// that cell leaves by the door of the gallery.</summary>
    [Theory]
    [InlineData("BSC_CollectionHall", 8192, 13891, "the library")] // its entrance
    [InlineData("BSC_CollectionHall", 9300, 14500, "the library")] // its east side
    [InlineData("BSC_CollectionHall", 8192, 9000, "out of BSC_CollectionHall")] // the rest of that hall was built again elsewhere in its cell
    [InlineData("BSC_CollectionHall", 24576, 14500, "out of BSC_CollectionHall")]
    [InlineData("Forge", 8192, 15300, "Forge")]
    public void Whoever_saved_in_the_former_arcanaeum_finds_the_new_one(string room, float x, float y, string now)
    {
        var castle = new Castle(room) { At = [x, y, 8192] };
        castle.Load();
        Assert.Equal(now, castle.Room);
        castle.Pass(60);
        castle.Enter("BSC_CollectionHall");
        castle.LoadAgain();
        Assert.Equal("BSC_CollectionHall", castle.Room);
        Assert.Equal(1, castle.Emptied);
    }

    /// <summary>The bookcase that takes what the former arcanaeum held is new too, and only this load asks for it.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(4, 1)]
    [InlineData(3600, 0)] // its script never comes: the rest of the load goes on
    public void The_bookcase_is_awaited(double scripted, int emptied)
    {
        var castle = new Castle("Forge") { Scripted = scripted };
        castle.Load();
        castle.Pass(60);
        Assert.Equal(emptied, castle.Emptied);
        Assert.True(castle.OwnWallsCarry("Forge"));
        Assert.False(castle.Fell);
    }

    /// <summary>A purchase that has no script yet when the works look at it would leave its door open.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(7, 7)]
    [InlineData(int.MaxValue, 50)]
    public void The_later_purchases_are_awaited(int late, int waited)
    {
        var additions = new Additions(late);
        new Papyrus.Instance(File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_Works.psc")), additions).Call("AwaitAdditions");
        Assert.Equal(waited, additions.Waited);
    }

    /// <summary>Two purchases, the second of which gets its script after a number of waits.</summary>
    sealed class Additions(int late) : Papyrus.IHost
    {
        public int Waited { get; private set; }

        public object Cast(object value, string type) => type == "BSC_Purchase" && Equals(value, "purchase 1") && Waited < late ? null : value;

        public object Call(object target, string function, object[] arguments) => (target, function) switch
        {
            (Papyrus.Library { Name: "BSC_Additions" }, "LaterPurchases") => "later",
            (Papyrus.Library { Name: "BSC_Additions" }, "LaterMerchants") => null,
            ("later", "GetSize") => 2,
            ("later", "GetAt") => $"purchase {arguments[0]}",
            (Papyrus.Library { Name: "Utility" }, "Wait") => ++Waited,
            _ => throw new NotSupportedException($"{target}.{function}"),
        };
    }

    /// <summary>The showroom is smaller than it was: he may load in what is now rock, or under the floor. Only the room counts, never the place in it.</summary>
    [Theory]
    [InlineData(-1582, 1860, 0)] // a stand along the former west wall
    [InlineData(1582, 1860, 0)]
    [InlineData(0, 2860, 0)] // behind the hearth
    [InlineData(0, 400, 0)] // still in the room
    [InlineData(-1582, 1860, -9000)] // he already fell
    public void He_leaves_the_showroom_from_any_place_in_it(float x, float y, float z)
    {
        var castle = new Castle("BSC_Showroom") { At = [x, y, z] };
        castle.Load();
        Assert.Equal(("out of BSC_Showroom", 0), (castle.Room, castle.TurnedBeforeLeaving));
        castle.Pass(60);
        Assert.False(castle.Fell);
    }

    /// <summary>Rooms that he has not visited yet keep their spare walls; away from the castle, the script only asks where he is.</summary>
    [Fact]
    public void Away_from_the_castle_nothing_is_looked_at()
    {
        var castle = new Castle("Forge");
        castle.Load();
        castle.Pass(60);
        castle.Enter(Castle.Away);
        castle.Looks = 0;
        castle.Pass(120);
        Assert.Equal(0, castle.Looks);
        castle.Enter("ThroneRoom");
        castle.Pass(60);
        Assert.False(castle.Fell);
        Assert.False(castle.Spare("ThroneRoom").On);
    }

    sealed class Castle : Papyrus.IHost
    {
        public const string Rug = "Rug", OtherRug = "The rug of another theme", Away = "Whiterun";
        const string PluginName = "BetterSkystoneCastle.esp";

        sealed record List(params object[] Items);
        public sealed record Marker(string Name, string Zone, bool IsSpare)
        {
            public bool On { get; set; }
            public double Since { get; set; } = double.NegativeInfinity;

            /// <summary>Turned on with the call that waits: what follows it catches up with it.</summary>
            public bool Mended { get; set; }
        }
        sealed record Wall(Marker Marker);
        sealed record Door(string Room);
        sealed record WayOut(string Room);

        static readonly object Player = "the player", ThemeGlobal = "the theme", Showroom = "a set", Bookcase = "the bookcase";

        readonly Dictionary<string, Marker> walls, spares;
        readonly Marker rug = new(Rug, null, false) { On = true }, other = new(OtherRug, null, false);
        readonly Dictionary<int, object> byNumber;
        readonly Papyrus.Instance shells, loader;

        public Castle(string room, bool isNew = false)
        {
            Room = room;
            string[] all = [.. Zones, Catalog.DeepArmory];
            walls = all.ToDictionary(z => z, z => new Marker(z, z, false) { On = isNew });
            spares = Zones.ToDictionary(z => z, z => new Marker("spare " + z, z, true) { On = true });
            shells = new(Source("BSC_ThemeShells"), this);
            shells["Markers"] = new List(walls.Values.ToArray<object>());
            shells["Witnesses"] = Told(Zones.Select(z => walls[z]));
            Controller = new(Source("BSC_DecorThemes"), this);
            Controller["Markers"] = new List(rug, other, Lamps);
            Controller["Fixtures"] = Controller["StartsOn"] = new List(Lamps);
            Controller["IdleLayers"] = new List();
            Controller["Theme"] = ThemeGlobal;
            Controller["Themes"] = new List(ThemeOf(rug), ThemeOf(other));
            if (isNew) (rug.On, Lamps.On) = (false, true);
            else
            {
                // As the version before leaves them: the markers of the copies are gone from the plugin, hence None; and it was at work when the game was saved.
                Controller["Applied"] = walls.Values.Cast<object>().Append(null).Append(rug).Append(null).Append(Lamps).ToArray();
                Controller["AppliedOn"] = walls.Values.Select(_ => (object)false).Append(true).Append(true).Append(true).Append(false).ToArray();
                Controller["Refreshed"] = 3;
                Controller["Busy"] = true;
            }
            loader = new(Source("BSC_WorksLoader"), this);
            byNumber = new()
            {
                [(int)ShellWriter.ReferenceId] = shells, [(int)Themes.ControllerId] = Controller, [(int)ShellWriter.SparesId] = new List(spares.Values.ToArray<object>()),
                [(int)ShellWriter.SpareWitnessesId] = Told(spares.Values), [(int)ShellWriter.WaysOutId] = new List(ShellWriter.Rebuilt.SelectMany(r => new object[] { new Door(r), new WayOut(r) }).ToArray()),
                [0x00095F] = new Door("BSC_CollectionHall"), [(int)ArcanaeumWriter.EntranceId] = new Door("the library"), [0x0F0064] = Bookcase,
            };
            Look();
        }

        static List Told(IEnumerable<Marker> markers) => new(markers.Select(m => (object)new List(Enumerable.Range(0, ShellWriter.Witnesses).Select(_ => (object)new Wall(m)).ToArray())).ToArray());

        Papyrus.Instance ThemeOf(Marker shown)
        {
            var element = new Papyrus.Instance("ObjectReference Property Marker Auto\nFormList Property Carries Auto\nFormList Property Replaces Auto", this);
            element["Marker"] = shown;
            var theme = new Papyrus.Instance("FormList Property Elements Auto\nObjectReference Property Showroom Auto", this);
            (theme["Elements"], theme["Showroom"]) = (new List(element), Showroom);
            return theme;
        }

        static string Source(string script) => File.ReadAllText(Path.Combine(Repository.Scripts, script + ".psc"));

        public Papyrus.Instance Controller { get; }

        /// <summary>How often the bookcases of the former arcanaeum were emptied.</summary>
        public int Emptied { get; private set; }
        public string Room { get; private set; }
        public int Theme { get; set; } = 1;

        /// <summary>Where he stood in the room when he saved, from its origin.</summary>
        public float[] At { get; init; } = [0, 0, 0];

        public bool Owned { get; set; } = true;

        /// <summary>Seconds between a marker turned on and the models of its walls.</summary>
        public double Delay { get; set; }

        /// <summary>Zones whose castle walls keep the state of the save until their marker is turned on with the call that waits.</summary>
        public HashSet<string> Stuck { get; } = [];
        public double Now { get; private set; }

        /// <summary>When <c>BSC_ThemeShells</c> looks again.</summary>
        public double? Due { get; private set; }
        public bool Fell { get; private set; }

        /// <summary>Pieces whose model was asked for.</summary>
        public int Looks { get; set; }

        /// <summary>Markers turned on or off before he was moved; null while he was not.</summary>
        public int? TurnedBeforeLeaving { get; private set; }
        int turns;
        public HashSet<string> TurnedOff { get; } = [];
        public IEnumerable<string> Decoration => new[] { rug, other }.Where(m => m.On).Select(m => m.Name);

        /// <summary>The lights of a room that the version before had put out.</summary>
        public Marker Lamps { get; } = new("Lamps", null, false);

        public Marker Walls(string zone) => walls[zone];
        public Marker Spare(string zone) => spares[zone];
        public bool OwnWallsCarry(string zone) => HasModel(walls[zone]);

        /// <summary>The game is loaded: the event of the loader, then the pass of the works a second later.</summary>
        public void Load()
        {
            Look();
            loader.Call("OnPlayerLoadGame");
            Controller.Call("Loaded");
            Pass(1);
            Controller.Call("Apply");
        }

        /// <summary>Everything is built again with the room; what was asked for later is asked for still.</summary>
        public void LoadAgain()
        {
            foreach (var marker in walls.Values.Concat(spares.Values)) marker.Since = double.NegativeInfinity;
            Load();
        }

        /// <summary>A door: what is on in the room is built while the screen is dark.</summary>
        public void Enter(string room)
        {
            Room = room;
            foreach (var marker in walls.Values.Concat(spares.Values).Where(m => m.Zone == room)) marker.Since = double.NegativeInfinity;
            Look();
        }

        public void Pass(double seconds)
        {
            for (double end = Now + seconds; Now < end;)
            {
                Now += .5;
                Look();
                if (Due > Now || Due == null) continue;
                Due = null;
                shells.Call("OnUpdate");
            }
        }

        /// <summary>When what this version adds gets its scripts.</summary>
        public double Scripted { get; init; }

        public object Cast(object value, string type) => value == Bookcase && Now < Scripted ? null : value;

        bool HasModel(Marker marker) => marker.On && Room == marker.Zone && (marker.IsSpare || !Stuck.Contains(marker.Zone)) && Now - marker.Since >= Delay;

        void Look()
        {
            if (spares.TryGetValue(Room, out var spare) && !HasModel(spare) && !HasModel(walls[Room])) Fell = true;
        }

        void Turn(Marker marker, bool on, bool waits)
        {
            turns++;
            if (!on) TurnedOff.Add(marker.Name);
            else if (waits && !marker.On) marker.Mended = true;
            if (marker.On != on)
            {
                (marker.On, marker.Since) = (on, Now);
                if (on && waits && marker.Zone != null && !marker.IsSpare) Stuck.Remove(marker.Zone);
            }
            Look();
        }

        public object Call(object target, string function, object[] arguments)
        {
            Look();
            switch (target, function)
            {
                case (Papyrus.Library { Name: "BSC_ThemeShells" }, "Get"): return shells;
                case (Papyrus.Library { Name: "BSC_DecorThemes" }, "Get"): return Controller;
                case (Papyrus.Library { Name: "BSC_Hall" }, "PluginName"): return PluginName;
                case (Papyrus.Library { Name: "BSC_Hall" }, "LeaveFormerArcanaeum"): return new Papyrus.Instance(Source("BSC_Hall"), this).Call(function);
                case (Papyrus.Library { Name: "BSC_ArcanaeumMove" }, "Fetch"): return new Papyrus.Instance(Source("BSC_ArcanaeumMove"), this).Call(function);
                case (string, "Take") when target == Bookcase: Emptied++; return null;
                case (Papyrus.Library { Name: "BSC_Travel" }, "MovePartyTo") when arguments[0] is Door to: Room = to.Room; return null;
                case (Papyrus.Library { Name: "BSC_Hall" }, "IsInCastle"): return Room != Away;
                case (Papyrus.Library { Name: "BSC_Progress" or "BSC_ArmoryDemo" or "BSC_Atmosphere" or "BSC_Uniques" or "BSC_ArmoryMove" or "BSC_Library" }, "Get"): return null;
                case (Papyrus.Library { Name: "BSC_Showroom" }, "Loaded"): return null; // Of glass alone.
                case (Papyrus.Library { Name: "BSC_Detail" }, _): return new Papyrus.Instance(Source("BSC_Detail"), this).Call(function, arguments);
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile") when (int)arguments[0] is >= 0x0F00B0 and <= 0x0F00BF: return null; // Before the levels of detail.
                case (Papyrus.Library { Name: "Game" }, "GetFormFromFile"): return byNumber[(int)arguments[0]];
                case (Papyrus.Library { Name: "Game" }, "GetPlayer"): return Player;
                case (Papyrus.Library { Name: "Utility" }, "GetCurrentGameTime"): return 0.0;
                case (Papyrus.Library { Name: "Utility" }, "Wait"):
                    // The rest of the game goes on meanwhile, but no other call of this script.
                    for (double end = Now + Convert.ToDouble(arguments[0]); Now < end; Look()) Now += .5;
                    return null;
                case (Papyrus.Library { Name: "Utility" }, _) when Regex.IsMatch(function, "^Create(Bool|Int|Form)Array$"):
                    return Enumerable.Repeat(arguments.Length > 1 ? arguments[1] : function switch { "CreateBoolArray" => false, "CreateIntArray" => 0, _ => null }, (int)arguments[0]).ToArray();
                case (Papyrus.Instance caller, "RegisterForSingleUpdate") when caller == shells: Due = Now + Convert.ToDouble(arguments[0]); return null;
                case (Papyrus.Instance caller, "GetOwningQuest") when caller == loader: return "the works";
                case ("the works", "Loaded"): return null; // Load does what it does.
                case (Papyrus.Library { Name: "BSC_HallMove" or "BSC_ShaftMove" or "BSC_WingMove" }, "Get"): return null; // HallMoveTests, ShaftMoveTests and WingMoveTests play them.
                case (Papyrus.Library { Name: "BSC_HallRooms" }, "Get"): return null; // HallRoomsScriptTests plays it.
                case (Papyrus.Instance, "IsOwned"): return Owned;
                case (string, "GetValueInt") when target == ThemeGlobal: return Theme;
                case (string, "GetParentCell") when target == Player: return Room;
                case (string, "GetPositionX" or "GetPositionY" or "GetPositionZ") when target == Player: return At[function[^1] - 'X'];
                case (string, "MoveTo") when target == Player && arguments[0] is WayOut way: (Room, TurnedBeforeLeaving) = ("out of " + way.Room, turns); return null;
                case (Door door, "GetParentCell"): return door.Room;
                case (List list, "GetSize"): return list.Items.Length;
                case (List list, "GetAt"): return list.Items.ElementAtOrDefault((int)arguments[0]);
                case (List list, "ToArray"): return list.Items.ToArray();
                case (Marker marker, "IsDisabled"): return !marker.On;
                case (Marker marker, "EnableNoWait" or "DisableNoWait"): Turn(marker, function == "EnableNoWait", false); return null;
                case (Marker marker, "Enable" or "Disable"): Turn(marker, function == "Enable", true); return null;
                case (Wall wall, "Is3DLoaded"): Looks++; return HasModel(wall.Marker);
                default: throw new NotSupportedException($"{target}.{function}");
            }
        }
    }
}
